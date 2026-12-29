using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-214 rows (docs/dev/PALETTES-SPEC-2026-12-29.md, part B): the board in Ink black. They set the palette
    /// themselves (never the saved setting), run on staged boards after the hit effects' rows, and put the palette, the window,
    /// the layout, the tempo, Hit effects, Reduced motion and the check's decision back on every exit path. Colours are read
    /// from what is drawn (the graphics, and screen pixels where a row says so), not from <see cref="BoardTheme"/>.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The palette's `-boardmutant` names and the row each must fail.</summary>
        private static readonly (string name, string rows)[] BoardInkMutantNames =
        {
            ("inkground", "INK-1"), ("inklog", "INK-2"), ("inkwaiting", "INK-3"), ("inkflash", "INK-4"), ("inkdialog", "INK-5"),
            ("inkedge", "INK-6"), ("inklive", "INK-7"),
        };

        // ---- Contrast (WCAG 2.x), for these rows only ------------------------------------------------------------------------

        private static float InkLinear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        private static float InkLuminance(Color c) => 0.2126f * InkLinear(c.r) + 0.7152f * InkLinear(c.g) + 0.0722f * InkLinear(c.b);
        private static Color InkOver(Color top, Color ground) =>
            new Color(Mathf.Lerp(ground.r, top.r, top.a), Mathf.Lerp(ground.g, top.g, top.a), Mathf.Lerp(ground.b, top.b, top.a), 1);
        private static float InkRatio(Color text, Color ground)
        {
            float a = InkLuminance(InkOver(text, ground)), b = InkLuminance(ground);
            return (Mathf.Max(a, b) + 0.05f) / (Mathf.Min(a, b) + 0.05f);
        }
        /// <summary>Red's share of a tint over black, in linear light (as WCAG's red flash counts it).</summary>
        private static float InkRedShare(Color tint)
        {
            var c = InkOver(tint, Color.black);
            float r = InkLinear(c.r), sum = r + InkLinear(c.g) + InkLinear(c.b);
            return sum <= 0 ? 0 : r / sum;
        }
        private static string InkHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        private static float InkMax(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b));

        private IEnumerator BoardInkRows(string folder, Action<string, bool> report)
        {
            var palette0 = UiTheme.Palette;
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo, roll0 = _view.LifePointRollTime;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden, ignore0 = BoardView.DebugIgnorePointer;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            var display0 = BoardDisplay.Override;
            int hiddenSeat0 = _view.HiddenSeat;
            var pending = _view.Prompt.Current;
            _paused = true; // the check's duel holds still under the staged boards
            BoardView.DebugIgnorePointer = true;
            string mutant = BoardView.DebugStage1Mutant;
            BoardTheme.DebugBreakInk(mutant);
            if (mutant.Length > 0) Debug.Log($"board check: INK rows run with mutant \"{mutant}\"");
            var rows = Stage1Flat(BoardInkBody(folder, report));
            while (true)
            {
                object? current;
                try
                {
                    if (!rows.MoveNext()) break;
                    current = rows.Current;
                }
                catch (Exception ex)
                {
                    report($"INK rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows' exceptions are caught above).
            _view.Fx.Clear();
            FlashLimiter.Shared.Reset();
            UiTheme.Palette = palette0;
            BoardTheme.DebugBreakInk("");
            _view.Fx.Tempo = tempo0;
            _view.LifePointRollTime = roll0;
            FxSettings.ReducedMotionOverride = reduced0;
            BoardDisplay.Override = display0;
            _view.ApplyBoardDisplay();
            _view.HiddenSeat = hiddenSeat0;
            if (_view.LogOpen) _view.ToggleLog();
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.Render(_board);
            _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            _view.ShowChoices(pending, false);
            _view.Dialogs.SetHidden(hidden0);
            BoardView.DebugIgnorePointer = ignore0;
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"INK rows put the palette and the window back ({UiTheme.Palette}, {Screen.width}x{Screen.height}, started {palette0}, {width0}x{height0})",
                UiTheme.Palette == palette0 && Screen.width == width0 && Screen.height == height0);
        }

        private IEnumerator BoardInkBody(string folder, Action<string, bool> Report)
        {
            const float PanelMax = 0x18 / 255f + 0.0005f;
            var brightMat = Ui.Hex("#BFBFBF"); // a white picture mat as the mat draws it: the worst ground under a see-through pane
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-{name}.png"));
                yield return null;
            }
            IEnumerator Wait(float seconds)
            {
                var until = Time.unscaledTime + seconds;
                while (Time.unscaledTime < until) yield return null;
            }
            IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            // The brightest channel of each pixel block, read back from the screen (call after WaitForEndOfFrame).
            var read = new Texture2D(8, 8, TextureFormat.RGB24, false);
            Color[] Block(int x, int y, int w, int h)
            {
                x = Mathf.Clamp(x, 0, Screen.width - w);
                y = Mathf.Clamp(y, 0, Screen.height - h);
                if (read.width != w || read.height != h) read.Reinitialize(w, h);
                read.ReadPixels(new Rect(x, y, w, h), 0, 0);
                read.Apply();
                return read.GetPixels();
            }
            Color Brightest(Color[] px) => px.OrderByDescending(InkMax).First();
            static Rect ScreenRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            }

            yield return Resize(1920, 1080);
            FxSettings.ReducedMotionOverride = false;
            var bold = BoardDisplay.Switches.Classic;
            bold.GentleHits = false;
            BoardDisplay.Override = bold;
            _view.ApplyBoardDisplay();
            _view.Fx.Clear();
            _view.ShowChoices(null, false);
            UiTheme.Palette = Palette.InkBlack;
            _view.DevPanel = true;
            _view.Render(StageBoard(4, 0, Ygo.Engine.Phase.Main1, 8000, 8000));
            _view.DebugResetLp(8000, 8000);
            yield return Wait(0.6f);

            // ==== INK-1: the black ground is black on the screen, and the side panes are near black ===============================
            {
                yield return new WaitForEndOfFrame();
                // In play the mat (art) covers the whole canvas behind the clear top bar, so the declared ground spot is the
                // developer layout's top bar, between its title and its right end.
                var band = ScreenRect(_view.DebugHeaderBand.rectTransform);
                var ground = Brightest(Block((int)Mathf.Lerp(band.xMin, band.xMax, 0.9f), (int)band.center.y - 4, 8, 8));
                var side = ScreenRect(_view.DebugSidePane.rectTransform);
                var sideSpot = Brightest(Block((int)side.xMin + 3, (int)Mathf.Lerp(side.yMin, side.yMax, 0.4f), 4, 8));
                var log = ScreenRect(_view.DebugLogPane.rectTransform);
                var logSpot = Brightest(Block((int)log.xMin + 3, (int)log.center.y, 4, 8));
                var canvas = _view.DebugGround.color;
                Report($"INK-1 Ink black, developer layout: the top bar's empty spot is {InkHex(ground)} on the screen (want max channel 0), the canvas behind "
                       + $"the mat {InkHex(canvas)} (want #000000); side pane {InkHex(sideSpot)}, log pane {InkHex(logSpot)} (want at most 0x18)",
                    InkMax(ground) <= 0 && InkMax(canvas) <= 0 && InkMax(sideSpot) <= PanelMax && InkMax(logSpot) <= PanelMax);
                yield return Shot("ink-developer");
            }

            // ==== INK-2: the log's words on its pane ==============================================================================
            {
                Color pane = _view.DebugLogPane.color, words = _view.DebugLogText.color;
                float ratio = InkRatio(words, pane);
                Report($"INK-2 Ink black: the log's words {InkHex(words)} on its pane {InkHex(pane)} are {ratio:0.00}:1 (want 4.5 to 16)", pane.a >= 1 && ratio >= 4.5f && ratio <= 16);
            }

            // ==== INK-3: the waiting line on its plate, over the ground and over the brightest mat ================================
            {
                _view.DevPanel = false;
                yield return Wait(0.3f);
                var plate = Ui.HintPlateOf(_view.DebugWaitingText);
                Color words = _view.DebugWaitingText.color, fill = plate != null ? plate.color : Color.clear;
                float onBlack = InkRatio(words, InkOver(fill, Color.black)), onMat = InkRatio(words, InkOver(fill, brightMat));
                Report($"INK-3 Ink black: the waiting line {InkHex(words)} on its plate {InkHex(fill)} at {fill.a:0.00} is {onBlack:0.00}:1 over the ground and "
                       + $"{onMat:0.00}:1 over the brightest mat (want 4.5 to 16)", plate != null && Mathf.Min(onBlack, onMat) >= 4.5f && Mathf.Max(onBlack, onMat) <= 16);
            }

            // ==== INK-4: the hit's full-field flash, and the plate's red lights ===================================================
            {
                var fx = _view.Fx;
                fx.Tempo = 1;
                _view.LifePointRollTime = 0.7f;
                fx.Clear();
                FlashLimiter.Shared.Reset();
                _view.Render(StageBoard(5, 1, Ygo.Engine.Phase.BattleStart, 8000, 8000), deferTurnDisplay: true);
                _view.DebugResetLp(8000, 8000);
                yield return Wait(0.3f);
                FlashLimiter.Shared.Reset();
                _view.Render(StageBoard(5, 1, Ygo.Engine.Phase.BattleStart, 3000, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 5000) });
                Color peak = Color.clear;
                bool shot = false;
                var until = Time.unscaledTime + 1.5f;
                while (Time.unscaledTime < until)
                {
                    var flash = _view.GetComponentsInChildren<Image>().FirstOrDefault(g => g.name == "Flash");
                    if (flash != null && flash.color.a > peak.a) peak = flash.color;
                    if (!shot && flash != null && flash.color.a > 0.2f) { shot = true; yield return Shot("ink-flash"); }
                    else yield return null;
                }
                var B = BoardTheme.Current;
                // Counted at 0.45, the strongest the flash is ever drawn (section 6), whatever this hit's own was.
                float share = InkRedShare(BoardPaint.Keep(peak, 0.45f));
                var plates = new[] { ("hit", B.PlateHitFlash, 0.5f), ("hurt", B.PlateHurtGlow, 0.45f), ("danger", B.PlateDangerPulse, 0.32f) }
                    .Select(p => (p.Item1, share: InkRedShare(BoardPaint.Keep(p.Item2, p.Item3)))).ToList();
                Report($"INK-4 Ink black: a hit of 5000 on you flashes the field {InkHex(peak)} at up to {peak.a:0.00}; at 0.45 over black red is {share:0.000} of its linear light "
                       + $"(want under 0.8); the plate's lights {string.Join(", ", plates.Select(p => $"{p.Item1} {p.share:0.000}"))} (want under 0.8)",
                    peak.a > 0.2f && share < 0.8f && plates.All(p => p.share < 0.8f));
                fx.Clear();
                _view.Render(StageBoard(5, 1, Ygo.Engine.Phase.Main1, 8000, 8000));
                _view.DebugResetLp(8000, 8000);
            }

            // ==== INK-5: the decision dialogs' panes and words ====================================================================
            {
                var cards = _library.Load(_pickDeck[0]).Main.Distinct().Take(4).ToList();
                ChoiceSet Cards(string title, Prompt prompt, ChoiceMode mode)
                {
                    var set = new ChoiceSet { Title = title, Detail = "A staged decision: the check answers nothing.", Mode = mode, Min = 1, Max = 2, Prompt = prompt };
                    for (int i = 0; i < cards.Count; i++)
                        set.Choices.Add(new Choice { Label = _cardPack!.Get(cards[i])?.Name ?? "", Card = new CardRef(cards[i], 0, Location.Deck, (uint)i) });
                    return set;
                }
                var options = new ChoiceSet { Title = "Choose an effect", Prompt = new OptionPrompt() };
                options.Choices.Add(new Choice { Label = "Increase the Level of the monster by 1." });
                options.Choices.Add(new Choice { Label = "Special Summon 1 monster from your hand." });
                var yesNo = new ChoiceSet { Title = "Use the effect?", Detail = "A staged question: the check presses no button on it.", Prompt = new YesNoPrompt(),
                    Choices = { new Choice { Label = "Yes" }, new Choice { Label = "No" } } };
                var chain = Cards("You can activate a card or effect", new ChainPrompt { Player = 0 }, ChoiceMode.Single);
                chain.IsChain = true;
                var staged = new (string name, ChoiceSet set)[]
                {
                    ("options", options), ("yesno", yesNo), ("picker", Cards("Select the card(s) to add from your Deck to your hand", new SelectCardPrompt { Min = 1, Max = 2 }, ChoiceMode.Multi)),
                    ("chain", chain),
                };
                var bad = new List<string>();
                var notes = new List<string>();
                foreach (var (name, set) in staged)
                {
                    _view.ShowChoices(set, false);
                    _view.Dialogs.SetHidden(false);
                    yield return Wait(0.4f);
                    var root = _view.Dialogs.Root;
                    var box = root != null ? root.Find("Box") as RectTransform : null;
                    if (box == null) { bad.Add($"{name}: no dialog box"); continue; }
                    yield return new WaitForEndOfFrame();
                    var r = ScreenRect(box);
                    var spot = Brightest(Block((int)r.xMin + 5, (int)r.yMin + 5, 6, 6));
                    // The fill is at most 0x18. It is a little see-through (the site's alpha, kept by the design) over the
                    // dialog's own bright outline, so on the screen it may be brighter by that much and no more.
                    var pane = box.GetComponent<Image>().color;
                    float most = InkMax(pane) * pane.a + (1 - pane.a) + 0.5f / 255f;
                    if (InkMax(pane) > PanelMax) bad.Add($"{name}: its pane's fill is {InkHex(pane)}");
                    if (InkMax(spot) > most) bad.Add($"{name}: its pane is {InkHex(spot)} on the screen (at most 0x{Mathf.RoundToInt(most * 255):X2})");
                    // Its other panes (the header, the tab not picked, the text's ground) and its plain buttons.
                    foreach (var part in new[] { ("Header", 0x1C), ("Tab1", 0x1C), ("Body", 0x18) })
                        if (box.Find(part.Item1) is Transform t && t.GetComponent<Image>() is Image img && !(part.Item1 == "Header" && name == "chain") // (a chain's header is blue on purpose)
                            && InkMax(img.color) > part.Item2 / 255f + 0.0005f) bad.Add($"{name}: {part.Item1} is {InkHex(img.color)}");
                    float least = 99;
                    foreach (var button in box.GetComponentsInChildren<Button>())
                    {
                        var label = button.GetComponentInChildren<Text>();
                        if (label == null || button.targetGraphic == null || !button.interactable) continue;
                        least = Mathf.Min(least, InkRatio(label.color, button.targetGraphic.color));
                    }
                    foreach (Transform child in box)
                        if (child.GetComponent<Text>() is Text words && words.text.Length > 0) least = Mathf.Min(least, InkRatio(words.color, InkOver(pane, brightMat)));
                    if (least < 4.5f) bad.Add($"{name}: words at {least:0.00}:1");
                    notes.Add($"{name} fill {InkHex(pane)} at {pane.a:0.00}, {InkHex(spot)} on the screen, least contrast {least:0.0}:1");
                    yield return Shot($"ink-dialog-{name}");
                }
                Report($"INK-5 Ink black: decision dialogs, pane on the screen and words: {string.Join("; ", notes)} (want fills at most 0x18, headers 0x1C, words 4.5:1)"
                       + (bad.Count > 0 ? $"; WRONG: {string.Join("; ", bad)}" : ""), bad.Count == 0);
            }

            // ==== INK-6: a pane on black has a visible edge =======================================================================
            {
                _view.ShowChoices(null, false);
                if (!_view.LogOpen) _view.ToggleLog();
                yield return Wait(0.3f);
                yield return new WaitForEndOfFrame();
                var log = ScreenRect(_view.DebugLogPane.rectTransform);
                var edge = Brightest(Block(Mathf.RoundToInt(log.xMin) - 1, (int)log.center.y, 3, 2));
                // The mat beside it is art and may be brighter: the edge's own pixel is looked for, not the brightest.
                var want = Ui.Hex("#2A2E37");
                bool seen = Block(Mathf.RoundToInt(log.xMin) - 1, (int)log.center.y, 3, 2)
                    .Any(p => Mathf.Abs(p.r - want.r) < 0.012f && Mathf.Abs(p.g - want.g) < 0.012f && Mathf.Abs(p.b - want.b) < 0.012f);
                int edges = _view.GetComponentsInChildren<PaneEdgeMesh>(true).Count(m => m.enabled);
                Report($"INK-6 Ink black: the open log's left edge is drawn in {InkHex(want)} ({(seen ? "seen" : $"NOT seen, brightest there {InkHex(edge)}")}); {edges} edges on the board", seen);
                yield return Shot("ink-play-log");
                _view.ToggleLog();
            }

            // ==== INK-7: a palette change with a board up repaints it at once, and back again to exactly what it was ==============
            {
                var options = new ChoiceSet { Title = "Choose an effect", Prompt = new OptionPrompt() };
                options.Choices.Add(new Choice { Label = "One." });
                options.Choices.Add(new Choice { Label = "Two." });
                _view.ShowChoices(options, false);
                _view.ToggleGear();
                yield return Wait(0.3f);
                var asked = _view.Prompt.Current;
                var root = _view.Dialogs.Root;
                // Three changes in one frame, so nothing animated moves between the readings.
                UiTheme.Palette = Palette.Classic;
                var staleClassic = BoardPaint.DebugStale(BoardTheme.InkBlack);
                int classicEdges = _view.GetComponentsInChildren<PaneEdgeMesh>(true).Count(m => m.enabled);
                var before = _view.DebugColors();
                UiTheme.Palette = Palette.InkBlack;
                var staleInk = BoardPaint.DebugStale(BoardTheme.Classic);
                var ink = _view.DebugColors();
                UiTheme.Palette = Palette.Classic;
                var after = _view.DebugColors();
                UiTheme.Palette = Palette.InkBlack;
                int changed = 0, wrong = 0;
                string first = "";
                bool same = before.Count == after.Count && before.Count == ink.Count;
                for (int i = 0; same && i < before.Count; i++)
                {
                    if (before[i].color != ink[i].color) changed++;
                    if (before[i].graphic == after[i].graphic && before[i].color == after[i].color) continue;
                    wrong++;
                    if (first.Length == 0) first = $"{before[i].graphic.name} {InkHex(before[i].color)} -> {InkHex(after[i].color)}";
                }
                bool kept = _view.Prompt.Current == asked && _view.Dialogs.Root == root;
                Report($"INK-7 Classic, Ink black, Classic with a decision and the gear menu up: {changed} of {before.Count} graphics repainted (want 40 or more), "
                       + $"{wrong} not back to their colour{(first.Length > 0 ? $" ({first})" : "")}; still Classic in Ink black: {staleInk.Count}{(staleInk.Count > 0 ? $" ({staleInk[0]})" : "")}; "
                       + $"still Ink black in Classic: {staleClassic.Count}{(staleClassic.Count > 0 ? $" ({staleClassic[0]})" : "")}; edges in Classic {classicEdges} (want 0); the decision {(kept ? "untouched" : "REBUILT")}",
                    same && changed >= 40 && wrong == 0 && staleInk.Count == 0 && staleClassic.Count == 0 && classicEdges == 0 && kept);
                // And as a player does it, some frames apart: every pane has its edge again.
                int inkEdges = _view.GetComponentsInChildren<PaneEdgeMesh>(true).Count(m => m.enabled);
                UiTheme.Palette = Palette.Classic;
                yield return Wait(0.2f);
                yield return Shot("ink-back-to-classic");
                UiTheme.Palette = Palette.InkBlack;
                yield return Wait(0.2f);
                int again = _view.GetComponentsInChildren<PaneEdgeMesh>(true).Count(m => m.enabled);
                Report($"INK-7 Ink black, Classic, Ink black some frames apart: {again} pane edges (want the {inkEdges} from before)", again == inkEdges && again > 0);
                yield return Shot("ink-gear");
                // What is still navy in Ink black, for a reader (not a row: some of it is art or a gameplay colour).
                var navy = _view.DebugColors().Select(c => c.graphic).OfType<Image>()
                    .Where(g => g.sprite == null && g.color.a > 0.5f && g.color.b - g.color.r > 0x10 / 255f && g.color.b < 0x60 / 255f)
                    .Select(g => $"{(g.transform.parent != null ? g.transform.parent.name + "/" : "")}{g.name} {InkHex(g.color)}").Distinct().ToList();
                Debug.Log($"board check: INK note, dark blue fills left in Ink black: {(navy.Count > 0 ? string.Join(", ", navy) : "none")}");
                if (_view.GearRows().Count > 0) _view.ToggleGear();
                _view.ShowChoices(null, false);
            }
            Destroy(read);
        }
    }
}
