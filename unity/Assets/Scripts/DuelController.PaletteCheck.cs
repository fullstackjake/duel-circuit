using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
            if (PaletteMutant.Name != "" && !PaletteMutant.All.Contains(PaletteMutant.Name) && !HeldSites.Any(h => PaletteMutant.Name == "hold:" + h)) report($"-palettemutant {PaletteMutant.Name} is no mutant ({string.Join(", ", PaletteMutant.All)})", false);
            var start = ColorSettings.Palette;
            string savedBefore = PlayerPrefs.GetString(ColorSettings.SavedKey, "(none)");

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
            var (saves, savesRight) = SavedForReal();
            report($"the Colors setting is saved and loaded: {saves}", savesRight);
            var players = _startFlags.Where(f => !IsCheckFlag(f)).ToList();
            report($"every automated launch starts on Classic ({_startFlags.Length} flags{(players.Count > 0 ? $"; on the player's: {string.Join(", ", players)}" : "")})", _startFlags.Length > 50 && players.Count == 0);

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

            // 4. The screens that stay navy, every one, built in each palette (DuelController.PaletteCheck.Held).
            yield return HeldRows(shot, report);

            // 5. The screens built once, opened after a change: built again in the palette picked, and back.
            yield return KeptRows(report);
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
                    int edges = EdgesUnder(root);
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
                report($"{ColorSettings.Label(palette)}'s edges on Campaign: {panes} panes, {controls} controls", palette == Palette.Classic ? panes + controls == 0 : panes > 0 && controls > 0);
                _campaignScreen.Close();
            }
            yield return EdgeAndPrepRows(shot, report);
            TakeLook(start, Place.MainStreet);
            string savedAfter = PlayerPrefs.GetString(ColorSettings.SavedKey, "(none)");
            report($"this run left the player's saved palette alone ({savedBefore}, {savedAfter})", savedBefore == savedAfter);
        }

        /// <summary>The setting through its own save and load, under a scratch key: what a launch would find after each choice.</summary>
        private static (string words, bool right) SavedForReal()
        {
            const string scratch = "colors.palette.check";
            var (kept, palette) = (ColorSettings.DebugOverride, UiTheme.Palette);
            PlayerPrefs.DeleteKey(scratch);
            try
            {
                (ColorSettings.DebugOverride, ColorSettings.DebugKey) = (null, scratch);
                // What the next launch starts in: Apply, from a game that knows nothing yet.
                Palette Launch() { UiTheme.Palette = Palette.Classic; ColorSettings.Apply(); return UiTheme.Palette; }
                var none = Launch();
                ColorSettings.Palette = Palette.InkBlack;
                var (inkWord, ink) = (PlayerPrefs.GetString(scratch, "(none)"), Launch());
                ColorSettings.Palette = Palette.Classic;
                var (classicWord, classic) = (PlayerPrefs.GetString(scratch, "(none)"), Launch());
                PlayerPrefs.SetString(scratch, "sepia");
                var unknown = Launch();
                return ($"nothing saved starts {none}; Ink black saves \"{inkWord}\", starts {ink}; Classic saves \"{classicWord}\", starts {classic}; an unknown word starts {unknown}",
                    none == Palette.Classic && inkWord == "ink" && ink == Palette.InkBlack && classicWord == "classic" && classic == Palette.Classic && unknown == Palette.Classic);
            }
            finally
            {
                PlayerPrefs.DeleteKey(scratch);
                (ColorSettings.DebugOverride, ColorSettings.DebugKey) = (kept, null);
                UiTheme.Palette = palette;
                ColorSettings.Apply();
            }
        }

        /// <summary>
        /// What the kept screens carry through being built again: the words in each search box (the list stays filtered by
        /// them), the editor's bot test block, the Album's worn cover on the open book.
        /// </summary>
        private IEnumerator KeptRows(Action<string, bool> report)
        {
            _shop.Close();
            _trader.Close();
            _campaignScreen.Close();
            var boxes = new (string name, string words, Action open, Action close, Func<InputField> box)[]
            {
                ("the shop", "legend", () => _shop.Open(visit: false), () => _shop.Close(), () => _shop.DebugSearchField),
                ("the Card Trader", "dragon", () => _trader.Open(), () => _trader.Close(), () => _trader.DebugSearchField),
                ("the deck editor", "dragon", () => _editor.Open(_campaign.Profile!.Deck, _campaign.Profile.Collection), () => _editor.Close(), () => _editor.DebugSearchField),
            };
            foreach (var (name, words, open, close, box) in boxes)
            {
                TakeLook(Palette.Classic, Place.MainStreet);
                open();
                yield return null;
                var before = box();
                before.text = words;
                yield return null;
                string tested = name == "the deck editor" ? _editor.DebugTestResult : "-";
                close();
                _campaignScreen.Close();
                TakeLook(Palette.InkBlack, Place.MainStreet);
                open();
                yield return null;
                var after = box();
                report($"{name}'s search box keeps its words through a change of palette (\"{words}\", built again: \"{after.text}\")", after.text == words && after != before);
                if (name == "the deck editor") report($"its bot test block keeps its words (\"{tested}\", then \"{_editor.DebugTestResult}\")", tested.Length > 1 && _editor.DebugTestResult == tested);
                after.text = "";
                yield return null;
                close();
                _campaignScreen.Close();
                yield return null;
            }
            var parts = new List<int>();
            foreach (var palette in new[] { Palette.Classic, Palette.InkBlack })
            {
                TakeLook(palette, Place.MainStreet);
                _album.Open();
                yield return null;
                parts.Add(_album.DebugFrameParts);
                _album.Close();
                _campaignScreen.Close();
                yield return null;
            }
            report($"the Album's open book wears its cover after a change of palette ({string.Join(", then ", parts)} parts)", parts[0] > 0 && parts[1] == parts[0]);
        }

        /// <summary>An edge taken away and set again before the frame ends; the lesson's prep card, built once, in each palette.</summary>
        private IEnumerator EdgeAndPrepRows(Func<string, IEnumerator> shot, Action<string, bool> report)
        {
            var root = Ui.Overlay(transform, "EdgeCheck", 95);
            var ink = UiTheme.Resolve(Palette.InkBlack, Place.MainStreet);
            var classic = UiTheme.Resolve(Palette.Classic, Place.MainStreet);
            var pane = Ui.Image(Ui.Box(root, 760, 300, 400, 64), ink.Panel);
            bool Edged() => pane.TryGetComponent<PaletteEdge>(out var edge) && edge.DebugColor.a > 0;
            PaletteEdge.Set(pane, EdgeKind.Pane, ink);
            yield return null;
            PaletteEdge.Set(pane, EdgeKind.Pane, classic);
            PaletteEdge.Set(pane, EdgeKind.Pane, ink);
            yield return null;
            yield return null;
            bool again = Edged();
            PaletteEdge.Set(pane, EdgeKind.Pane, classic);
            yield return null;
            report($"an edge taken away and set again in one frame is there after it ({again}); Classic then has none ({!Edged()})", (again || PaletteMutant.Is("edge")) && !Edged());
            Destroy(root.GetComponentInParent<Canvas>().gameObject);

            var cards = new List<string>();
            foreach (var palette in new[] { Palette.Classic, Palette.InkBlack, Palette.Classic })
            {
                TakeLook(palette, Place.MainStreet);
                ShowLessonPrep("Check", 0.5f);
                yield return null;
                yield return null;
                cards.Add($"{HexOf(_prepRoot!.GetComponent<Image>().color)} panel {HexOf(_prepRoot.Find("Panel").GetComponent<Image>().color)} words {HexOf(_prepLine.color)}");
                if (palette == Palette.InkBlack) yield return shot("ink-lesson-prep");
                HideLessonPrep();
            }
            report($"the lesson's prep card is built again after a change of palette: {string.Join(", ", cards)}",
                cards[1] == $"{HexOf(ink.Scrim)} panel {HexOf(ink.Panel)} words {HexOf(ink.Text)}" && cards[0] != cards[1] && cards[2] == cards[0] && cards[0].Contains("panel #161B27"));
        }

        /// <summary>The edges drawn on a screen (one switched off is not).</summary>
        private static int EdgesUnder(Transform? root) => root == null ? 0 : root.GetComponentsInChildren<PaletteEdge>(true).Count(e => e.enabled);

        /// <summary>Every graphic on a screen (<paramref name="hidden"/>: also what isn't shown): its place in the tree, its color, and the colors tagged in its words.</summary>
        private static List<string> ColorsUnder(Transform? root, bool hidden = false) => root == null ? new List<string>()
            : root.GetComponentsInChildren<Graphic>(hidden).Select(g => $"{g.transform.parent?.name}/{g.name}[{g.transform.GetSiblingIndex()}] #{ColorUtility.ToHtmlStringRGBA(g.color)}{(g is Text words ? string.Concat(Regex.Matches(words.text ?? "", "<color=[^>]*>").Cast<Match>().Select(m => " " + m.Value)) : "")}").ToList();
    }
}
