using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-214 rows (docs/dev/PALETTES-SPEC-2026-12-29.md, part B): the board in Ink black. They set the palette
    /// themselves (never the saved setting), run on staged boards in a stage of their own (INK), and put the palette, the window,
    /// the layout, the tempo, Hit effects, Reduced motion and the check's decision back on every exit path. Colours are read
    /// from what is drawn (the graphics, and screen pixels where a row says so), not from <see cref="BoardTheme"/>.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The palette's `-boardmutant` names and the row each must fail.</summary>
        private static readonly (string name, string rows)[] BoardInkMutantNames =
        {
            ("inkground", "INK-1"), ("inklog", "INK-2"), ("inkwaiting", "INK-3"), ("inkflash", "INK-4"), ("inkhitlight", "INK-4"),
            ("inkhurt", "INK-4"), ("inkdanger", "INK-4"), ("inkdialog", "INK-5"), ("inkglass", "INK-5"), ("inkedge", "INK-6"),
            ("inklive", "INK-7"), ("inkwrong", "INK-7"), ("inkunpainted", "INK-7"), ("inkpress", "INK-8"), ("inkheld", "INK-8"),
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
            string mutant = BoardView.DebugStage1Mutant; // (put back at the end: `inklive` is let go after its row)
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
            BoardView.DebugStage1Mutant = mutant;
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

            // ==== INK-7: a palette change with a board up repaints it at once, to what each palette builds ========================
            // First of all, before this stage changes the palette: the board and what is opened here are still as the run's own
            // palette built them, so "back again" is compared with that and not with an earlier repaint.
            {
                var home = UiTheme.Palette;
                var away = home == Palette.Classic ? Palette.InkBlack : Palette.Classic;
                var two = new ChoiceSet { Title = "Choose an effect", Prompt = new OptionPrompt() };
                two.Choices.Add(new Choice { Label = "One." });
                two.Choices.Add(new Choice { Label = "Two." });
                var moving = new HashSet<string>(); // what changes colour by itself (a pulse, a glint): not compared across time
                static string PathOf(Transform t) => t.parent == null || t.GetComponent<Canvas>() is { isRootCanvas: true } ? t.name : PathOf(t.parent) + "/" + t.name;
                Dictionary<string, Color> Colours()
                {
                    var map = new Dictionary<string, Color>();
                    var seen = new Dictionary<string, int>();
                    foreach (var (graphic, color) in _view.DebugColors())
                    {
                        // (The plate's hit and mood lights take their colour from the palette every frame, dark or lit: INK-4 reads those.)
                        if (graphic.name is "Mood" or "HitGlow") continue;
                        var path = PathOf(graphic.transform);
                        seen[path] = seen.TryGetValue(path, out int n) ? n + 1 : 1;
                        map[$"{path}#{seen[path]}"] = color;
                    }
                    return map;
                }
                static bool SameColour(Color a, Color b) => BoardPaint.Same(a, b) && Mathf.Abs(a.a - b.a) < 0.003f;
                IEnumerator Open()
                {
                    _view.ShowChoices(two, false);
                    _view.Dialogs.SetHidden(false);
                    if (_view.GearRows().Count == 0) _view.ToggleGear();
                    yield return Wait(0.4f);
                    var last = Colours();
                    for (int i = 0; i < 6; i++)
                    {
                        yield return Wait(0.13f);
                        var now = Colours();
                        foreach (var kv in now) if (!last.TryGetValue(kv.Key, out var was) || !SameColour(was, kv.Value)) moving.Add(kv.Key);
                        last = now;
                    }
                }
                IEnumerator Close()
                {
                    if (_view.GearRows().Count > 0) _view.ToggleGear();
                    _view.ShowChoices(null, false);
                    yield return null;
                    yield return null;
                }
                int Edges() => _view.GetComponentsInChildren<PaneEdgeMesh>(true).Count(m => m.enabled);
                // The differences between two readings (outside what moves), and how many were compared.
                (int wrong, int compared, string first) Differ(Dictionary<string, Color> want, Dictionary<string, Color> got)
                {
                    int wrong = 0, compared = 0;
                    string first = "";
                    foreach (var key in want.Keys.Union(got.Keys))
                    {
                        if (moving.Contains(key)) continue;
                        compared++;
                        bool a = want.TryGetValue(key, out var w), b = got.TryGetValue(key, out var g);
                        if (a && b && SameColour(w, g)) continue;
                        wrong++;
                        if (first.Length == 0) first = $" ({key}: want {(a ? $"{InkHex(w)} at {w.a:0.00}" : "none")}, is {(b ? $"{InkHex(g)} at {g.a:0.00}" : "none")})";
                    }
                    return (wrong, compared, first);
                }

                _view.DevPanel = false;
                _view.Render(StageBoard(4, 0, Ygo.Engine.Phase.Main1, 8000, 8000));
                _view.DebugResetLp(8000, 8000);
                // A speech bubble of the stage before goes first: it would be in one reading and not in the next.
                var quiet = Time.unscaledTime + 15;
                while (Time.unscaledTime < quiet && _view.DebugColors().Any(c => c.graphic.name == "Bubble")) yield return null;
                yield return Open();
                var asked = _view.Prompt.Current;
                var root = _view.Dialogs.Root;
                // There and back in one frame, so nothing animated moves between the readings.
                var homeBuilt = Colours();
                int homeEdges = Edges();
                UiTheme.Palette = away;
                var awayLive = Colours();
                int awayEdges = Edges();
                var staleAway = BoardPaint.DebugStale(home == Palette.Classic ? BoardTheme.Classic : BoardTheme.InkBlack);
                UiTheme.Palette = home;
                var homeBack = Colours();
                var staleHome = BoardPaint.DebugStale(home == Palette.Classic ? BoardTheme.InkBlack : BoardTheme.Classic);
                bool kept = _view.Prompt.Current == asked && _view.Dialogs.Root == root;
                int changed = homeBuilt.Count(kv => awayLive.TryGetValue(kv.Key, out var c) && !SameColour(kv.Value, c));
                // The same things built in the other palette, then taken home.
                yield return Close();
                UiTheme.Palette = away;
                yield return Wait(0.2f);
                yield return Open();
                var awayBuilt = Colours();
                int awayBuiltEdges = Edges();
                UiTheme.Palette = home;
                var homeLive = Colours();
                var back = Differ(homeBuilt, homeBack);
                var live = Differ(awayBuilt, awayLive);
                var taken = Differ(homeBuilt, homeLive);
                int classicEdges = home == Palette.Classic ? homeEdges : awayEdges;
                Report($"INK-7 a decision and the gear menu up, built in {home}: to {away} {changed} of {homeBuilt.Count} graphics repaint (want 40 or more); back in {home} {back.wrong} differ from how it was built{back.first}; "
                       + $"repainted to {away} {live.wrong} differ from the same built in {away}{live.first}; built in {away} and repainted to {home} {taken.wrong} differ from the same built in {home}{taken.first} "
                       + $"({live.compared} compared, {moving.Count} that move left out); registered but left behind {staleAway.Count + staleHome.Count}{(staleAway.Concat(staleHome).FirstOrDefault() is { } s0 ? $" ({s0})" : "")}; "
                       + $"edges: {classicEdges} in Classic (want 0), {awayEdges} repainted and {awayBuiltEdges} built in {away}; the decision {(kept ? "untouched" : "REBUILT")}",
                    changed >= 40 && back.wrong == 0 && live.wrong == 0 && taken.wrong == 0 && live.compared > 300 && staleAway.Count == 0 && staleHome.Count == 0
                    && classicEdges == 0 && awayEdges == awayBuiltEdges && kept);
                // And as a player does it, some frames apart: every pane has its edge again.
                UiTheme.Palette = Palette.InkBlack;
                yield return Wait(0.2f);
                int inkEdges = Edges();
                UiTheme.Palette = Palette.Classic;
                yield return Wait(0.2f);
                yield return Shot("ink-back-to-classic");
                UiTheme.Palette = Palette.InkBlack;
                yield return Wait(0.2f);
                int again = Edges();
                Report($"INK-7 Ink black, Classic, Ink black some frames apart: {again} pane edges (want the {inkEdges} from before)", again == inkEdges && again > 0);
                yield return Shot("ink-gear");
                // What is still navy in Ink black, for a reader (not a row: some of it is art or a gameplay colour).
                var navy = _view.DebugColors().Select(c => c.graphic).OfType<Image>()
                    .Where(g => g.sprite == null && g.color.a > 0.5f && g.color.b - g.color.r > 0x10 / 255f && g.color.b < 0x60 / 255f)
                    .Select(g => $"{(g.transform.parent != null ? g.transform.parent.name + "/" : "")}{g.name} {InkHex(g.color)}").Distinct().ToList();
                Debug.Log($"board check: INK note, dark blue fills left in Ink black: {(navy.Count > 0 ? string.Join(", ", navy) : "none")}");
                yield return Close();
            }

            // ==== INK-8: a control pressed when the palette changes, and an edge that follows a pressed control ===================
            // The edged controls that move (drawn at 0.97 while pressed): the decision list's rows and small buttons, and the
            // summon form's position and zone chips. Pin and Details have an edge and no hover, so they never move. The list's are
            // built once and kept, so an edge can come to them after their hover's effect.
            {
                // (`inklive` is INK-7's: the board follows the palette again from here, else no later row could start in Classic.)
                if (BoardView.DebugStage1Mutant == "inklive") BoardView.DebugStage1Mutant = "";
                UiTheme.Palette = Palette.Classic;
                _view.DevPanel = true;
                var list = new ChoiceSet { Title = "Choose an effect", Mode = ChoiceMode.Multi, Min = 1, Max = 2, Prompt = new OptionPrompt() };
                for (int i = 0; i < 3; i++) list.Choices.Add(new Choice { Label = $"Effect {i + 1}." });
                _view.ShowChoices(list, false);
                _view.Dialogs.SetHidden(true);
                yield return Wait(0.3f);
                var press = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                var hovers = _view.GetComponentsInChildren<UiHover>().Where(h => h.isActiveAndEnabled && h.Moves && h.Style == HoverStyle.Button
                    && h.Fill is Image && (h.Gate == null || h.Gate.IsInteractable())).ToList();
                // As on a board that was never in Ink black: no edge there yet, so the hover's effect comes first and the edge after
                // it. (INK-7 has just been in Ink black, and an edge once made is kept, switched off.)
                foreach (var h in hovers) if (h.Fill!.TryGetComponent<PaneEdgeMesh>(out var made)) DestroyImmediate(made);
                var rest = hovers.Select(h => h.Fill!.color).ToList();
                foreach (var h in hovers) h.OnPointerDown(press);
                yield return Wait(0.1f);
                // Pressed as the palette changes there and back: each ends at rest in its own colour.
                UiTheme.Palette = Palette.InkBlack;
                yield return null;
                var edged = hovers.Where(h => h.Fill!.TryGetComponent<PaneEdgeMesh>(out var m) && m.enabled).ToList();
                int after = edged.Count(h => { var effects = h.Fill!.GetComponents<BaseMeshEffect>().ToList(); return effects.FindIndex(e => e is PaneEdgeMesh) > effects.FindIndex(e => e is HoverMesh); });
                foreach (var h in hovers) h.OnPointerDown(press);
                // The mesh as the graphic makes it: its fill, then its effects in their order.
                static (Rect fill, Rect edge) Drawn(Graphic g)
                {
                    using var vh = new VertexHelper();
                    var r = g.rectTransform.rect;
                    foreach (var p in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) })
                        vh.AddVert(p, g.color, Vector2.zero);
                    vh.AddTriangle(0, 1, 2);
                    vh.AddTriangle(2, 3, 0);
                    foreach (var effect in g.GetComponents<IMeshModifier>()) effect.ModifyMesh(vh);
                    Rect Bounds(int from, int to)
                    {
                        var v = new UIVertex();
                        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                        for (int i = from; i < to; i++) { vh.PopulateUIVertex(ref v, i); min = Vector2.Min(min, v.position); max = Vector2.Max(max, v.position); }
                        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                    }
                    return (Bounds(0, 4), vh.currentVertCount > 4 ? Bounds(4, vh.currentVertCount) : default);
                }
                int off = 0, pressed = 0;
                string firstOff = "";
                foreach (var h in edged)
                {
                    var (fill, edge) = Drawn(h.Fill!);
                    if (fill.width < h.Fill!.rectTransform.rect.width * 0.99f) pressed++;
                    if (Mathf.Abs(fill.xMin - edge.xMin) < 0.05f && Mathf.Abs(fill.xMax - edge.xMax) < 0.05f && Mathf.Abs(fill.yMin - edge.yMin) < 0.05f && Mathf.Abs(fill.yMax - edge.yMax) < 0.05f) continue;
                    off++;
                    if (firstOff.Length == 0) firstOff = $" ({h.name}: fill {fill.width:0.0} wide, edge {edge.width:0.0})";
                }
                yield return Shot("ink-pressed-list");
                foreach (var h in hovers) h.OnPointerUp(press);
                yield return Wait(0.4f);
                var left = BoardPaint.DebugStale(BoardTheme.Classic); // let go in Ink black: none may rest in Classic's colour
                UiTheme.Palette = Palette.Classic;
                yield return Wait(0.4f);
                int stuck = 0;
                string firstStuck = "";
                for (int i = 0; i < hovers.Count; i++)
                {
                    if (hovers[i] == null || BoardPaint.Same(hovers[i].Fill!.color, rest[i])) continue;
                    stuck++;
                    if (firstStuck.Length == 0) firstStuck = $" ({hovers[i].name}: {InkHex(rest[i])} -> {InkHex(hovers[i].Fill!.color)})";
                }
                Report($"INK-8 {hovers.Count} controls pressed in Classic as the palette changes: {edged.Count} get an edge (want 3 or more), {after} of them after the hover's effect (want all), {pressed} of them are drawn smaller when pressed again, "
                       + $"{off} edges off their fill{firstOff}; let go in Ink black {left.Count} keep Classic's colour{(left.Count > 0 ? $" ({left[0]})" : "")}; back in Classic {stuck} not in their own colour{firstStuck}", edged.Count >= 3 && after == edged.Count && pressed == edged.Count && off == 0 && left.Count == 0 && stuck == 0);
                _view.ShowChoices(null, false);
                yield return null;
            }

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
                _view.React(0, "hit", "");
                Color peak = Color.clear, hit = Color.clear, hurt = Color.clear, danger = Color.clear;
                static Color Stronger(Color a, Color b) => b.a > a.a ? b : a;
                bool shot = false;
                var until = Time.unscaledTime + 1.5f;
                while (Time.unscaledTime < until)
                {
                    var flash = _view.GetComponentsInChildren<Image>().FirstOrDefault(g => g.name == "Flash");
                    if (flash != null) peak = Stronger(peak, flash.color);
                    var lights = _view.DebugPlateLights(0);
                    hit = Stronger(hit, lights.hit);
                    hurt = Stronger(hurt, lights.mood);
                    if (!shot && flash != null && flash.color.a > 0.2f) { shot = true; yield return Shot("ink-flash"); }
                    else yield return null;
                }
                // Low LP, once the hit's own light is over: the danger pulse.
                _view.Render(StageBoard(5, 1, Ygo.Engine.Phase.BattleStart, 800, 8000), deferTurnDisplay: true);
                _view.DebugResetLp(800, 8000);
                yield return Wait(2.2f);
                until = Time.unscaledTime + 1.2f;
                while (Time.unscaledTime < until) { danger = Stronger(danger, _view.DebugPlateLights(0).mood); yield return null; }
                // The colours as drawn, each counted at the strongest it is ever drawn (section 6), whatever this one's own was.
                var lit = new[] { ("the field's flash", peak, 0.45f), ("the plate's hit light", hit, 0.5f), ("its hurt glow", hurt, 0.45f), ("its low LP pulse", danger, 0.32f) }
                    .Select(p => (name: p.Item1, color: p.Item2, share: InkRedShare(BoardPaint.Keep(p.Item2, p.Item3)))).ToList();
                Report($"INK-4 Ink black, a hit of 5000 on you, then 800 LP, as drawn: {string.Join(", ", lit.Select(p => $"{p.name} {InkHex(p.color)} up to {p.color.a:0.00}, red {p.share:0.000}"))} "
                       + "of its linear light over black (want each seen, red under 0.8)", peak.a > 0.2f && lit.All(p => p.color.a > 0.05f && p.share < 0.8f));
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
                    var pane = box.GetComponent<Image>().color;
                    if (InkMax(spot) > PanelMax) bad.Add($"{name}: its pane is {InkHex(spot)} on the screen");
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
                Report($"INK-5 Ink black: decision dialogs, pane on the screen and words: {string.Join("; ", notes)} (want at most 0x18 on the screen, headers 0x1C, words 4.5:1)"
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
                // The winner's band and the buttons under it: one edge round both. It is as see-through as the band (0.8).
                var won = StageBoard(6, 0, Ygo.Engine.Phase.Main1, 8000, 8000);
                won.Winner = 0;
                _view.Render(won);
                _view.SetResultButtons(new List<(string, Action)> { ("Rematch", () => { }), ("New matchup", () => { }), ("Menu", () => { }) });
                yield return Wait(0.4f);
                yield return new WaitForEndOfFrame();
                // A line from the inside (first) to the outside (last): one pixel, or shared by two when it falls between them.
                // Worked out from what is measured inside and outside it, so no mat can pass for it.
                bool Lined(IReadOnlyList<Color> px)
                {
                    static bool Close(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.025f && Mathf.Abs(a.g - b.g) < 0.025f && Mathf.Abs(a.b - b.b) < 0.025f;
                    var inside = px[0];
                    var line = Color.Lerp(inside, want, 0.8f);
                    for (int k = 1; k + 2 < px.Count; k++)
                    {
                        float c = Mathf.Clamp01((px[k].b - inside.b) / Mathf.Max(0.01f, line.b - inside.b));
                        if (Close(px[k], Color.Lerp(inside, line, c)) && Close(px[k + 1], Color.Lerp(line, px[k + 2], c))) return true;
                    }
                    return false;
                }
                bool Across(int x, int y, bool inwardUp) { var p = Block(x, y - 4, 1, 9); return Lined(inwardUp ? p.Reverse().ToList() : p.ToList()); }
                bool Along(int x, int y, bool inwardRight) { var p = Block(x - 4, y, 9, 1); return Lined(inwardRight ? p.Reverse().ToList() : p.ToList()); }
                var band = ScreenRect(_view.DebugBand);
                var row = _view.DebugBandRow != null ? ScreenRect(_view.DebugBandRow) : default;
                var sides = new[]
                {
                    ("left", Along(Mathf.RoundToInt(band.xMin), (int)band.center.y, true)), ("right", Along(Mathf.RoundToInt(band.xMax), (int)band.center.y, false)),
                    ("top", Across((int)Mathf.Lerp(band.xMin, band.xMax, 0.1f), Mathf.RoundToInt(band.yMax), false)),
                    ("left of the buttons", Along(Mathf.RoundToInt(row.xMin), (int)row.center.y, true)),
                    ("right of the buttons", Along(Mathf.RoundToInt(row.xMax), (int)row.center.y, false)),
                    ("bottom of the buttons", Across((int)Mathf.Lerp(row.xMin, row.xMax, 0.1f), Mathf.RoundToInt(row.yMin), true)),
                };
                var missing = sides.Where(e => !e.Item2).Select(e => e.Item1).ToList();
                Report($"INK-6 Ink black: the winner's band and its buttons have one edge round them ({(missing.Count == 0 ? "all sides seen" : "NOT seen: " + string.Join(", ", missing))})", missing.Count == 0);
                yield return Shot("ink-winner");
                _view.SetResultButtons(null);
                _view.Render(StageBoard(6, 0, Ygo.Engine.Phase.Main1, 8000, 8000));
            }
            Destroy(read);
        }
    }
}
