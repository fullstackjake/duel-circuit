using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// What the Board display setting changes on the board itself (JAK-96, docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md part C;
    /// numbers from the design note's sections F and G): the labels' size, the turn header pill, the action tags' word, the
    /// redraw when the setting changes, and the checks' reads. Classic (every switch off) builds none of it: the board is
    /// exactly as it was.
    /// </summary>
    public sealed partial class BoardView
    {
        // ---- Label size (design note F) --------------------------------------------------------------------------------------

        /// <summary>Large labels are drawn (Board display's Label size; the check's mutant `leakclassic` draws them in Classic too).</summary>
        internal static bool LargeLabelsShown => BoardDisplay.LargeLabels || DebugStage1Mutant == "leakclassic";

        /// <summary>
        /// A board label's size: the role's (Standard), or with Large labels 18 for Caption and Small (Body's size; other roles
        /// unchanged). A base size, never a multiplier. The check's mutant `smalllabels` ignores Large.
        /// </summary>
        public static int LabelSize(TextRole role)
        {
            int size = UiTheme.Size(role);
            if (!LargeLabelsShown || DebugStage1Mutant == "smalllabels") return size;
            return role is TextRole.Caption or TextRole.Small ? LargeLabel : size;
        }

        /// <summary>The Large labels' size (Body's, 12 px at 1280x720).</summary>
        public const int LargeLabel = 18;

        /// <summary>
        /// The duel log's size: Small times Card text size (as before); with Large labels the larger of 18 and that, never the
        /// product (design note F's table: 18, 19, 22). The check's mutant `doublescale` multiplies.
        /// </summary>
        private static int LogFontSize()
        {
            int reading = UiTheme.Size(TextRole.Small, reading: true);
            if (!LargeLabelsShown) return reading;
            if (DebugStage1Mutant == "doublescale") return Mathf.RoundToInt(LabelSize(TextRole.Small) * FxSettings.TextScale);
            return Mathf.Max(LabelSize(TextRole.Small), reading);
        }

        /// <summary>The log has been given its reading size (its first line): a redraw keeps it in step.</summary>
        private bool _logSized;
        /// <summary>Whether the last render deferred the turn display (a duel step's, its batch playing): a redraw does the same.</summary>
        private bool _lastRenderDeferred;

        /// <summary>The Board display switches the board was last drawn with (Changed redraws only when they differ).</summary>
        private BoardDisplay.Switches _drawnAs;

        /// <summary>The board's labels that follow Label size (besides the decision panel's, the log and the piles'): each with its role.</summary>
        private readonly List<(Text text, TextRole role, string name)> _sizedLabels = new List<(Text, TextRole, string)>();

        /// <summary>Sizes <paramref name="t"/> by <see cref="LabelSize"/> and keeps it in step when the setting changes.</summary>
        private Text SizedLabel(Text t, TextRole role, string name)
        {
            t.fontSize = LabelSize(role);
            PlaceWaiting(t);
            _sizedLabels.RemoveAll(l => l.text == null);
            _sizedLabels.Add((t, role, name));
            return t;
        }

        /// <summary>
        /// The waiting line's place: at Large its taller plate would touch the Chain chip above it, so it sits 3 lower
        /// (Standard: where it always was, y = -2 Row - 50).
        /// </summary>
        private void PlaceWaiting(Text t)
        {
            if (t != _waiting) return;
            var rt = t.rectTransform;
            // (`-boardmutant classicdrift`: 6 lower in Classic, a change only S3-0's stored dump sees.)
            float drift = DebugStage1Mutant == "classicdrift" && !LargeLabelsShown ? 6 : 0;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -2 * Row - 50 - drift - (LargeLabelsShown && LabelSize(TextRole.Small) > UiTheme.Size(TextRole.Small) ? 3 : 0));
        }

        // ---- Action word (spec part C) -------------------------------------------------------------------------------------

        /// <summary>
        /// The action tag's word for cards built now: "TARGET" while the decision on screen asks you to pick cards (a card or a
        /// target selection), "CAN PLAY" otherwise. The check's mutant `alwaysplay` keeps "CAN PLAY".
        /// </summary>
        private string ActionWordNow() => DebugStage1Mutant != "alwaysplay" && PicksCards(Prompt?.Current) ? "TARGET" : "CAN PLAY";

        /// <summary>A decision that picks cards (not a chain's "activate this?", which is a card you can play).</summary>
        internal static bool PicksCards(ChoiceSet? set) =>
            set != null && !set.IsChain && set.Prompt is SelectCardPrompt or TributePrompt or SelectUnselectPrompt or SumPrompt;

        // ---- Redraw on Board display's Changed -------------------------------------------------------------------------------

        private bool _displayHooked;

        private void HookBoardDisplay()
        {
            if (_displayHooked) return;
            _displayHooked = true;
            BoardDisplay.Changed += OnBoardDisplayChanged;
            _drawnAs = BoardDisplay.Current;
            HookPalette(); // the Colors setting repaints it too (BoardView.Palette, JAK-214)
        }

        private void OnDestroy()
        {
            if (_displayHooked) BoardDisplay.Changed -= OnBoardDisplayChanged;
            UnhookPalette();
            _displayHooked = false;
        }

        private void OnBoardDisplayChanged()
        {
            if (this == null || _field == null) return; // (a board already gone)
            if (DebugStage1Mutant == "noredraw") return; // (the check's mutant: a change in Settings waits for the next render)
            // Changed comes with every save, also one that draws nothing new (the chooser's Classic on a Classic board): then the
            // board stays as it is (a redraw would drop a hovered hand card's lift under the pointer).
            if (BoardDisplay.Current.Same(_drawnAs)) return;
            ApplyBoardDisplay();
        }

        /// <summary>
        /// Draws the board again as Board display says now (its Changed event; checks call it after setting an override): every
        /// label's size, the decision panel's rows, the log, the pill, and the cards (their plates, tags and set labels). Every
        /// value a switch touches is set again, so a trip to Clear and back to Classic leaves the board as it was.
        /// </summary>
        public void ApplyBoardDisplay()
        {
            _drawnAs = BoardDisplay.Current;
            _sizedLabels.RemoveAll(l => l.text == null);
            foreach (var (text, role, _) in _sizedLabels)
            {
                text.fontSize = LabelSize(role);
                PlaceWaiting(text);
            }
            if (_log != null)
            {
                if (_logSized) _log.fontSize = LogFontSize();
                FitLog();
            }
            Prompt?.Relayout();
            RefreshHeaderPill();
            // Redrawn the way the last render was: in a duel step's batch still playing, the turn shown (ring, header, pill)
            // and a held hit chip stay the banners' and the numbers' (as a mid-batch render). A redraw already held for a
            // pressed card keeps its own flag and draws with the new look on release.
            if (_lastBoard != null && _renderPending == null) Render(_lastBoard, deferTurnDisplay: _lastRenderDeferred && Fx != null && Fx.Busy);
        }

        // ---- The turn header pill (design note G) ----------------------------------------------------------------------------

        private RectTransform? _pill;
        private Image? _pillFill, _pillGlint;
        private Text? _pillText;
        private CanvasGroup? _pillGroup;
        private Color _pillFillColor;

        /// <summary>The pill's words box: at most 340 wide (the pill 372, from x 1408: clear of the opponent's widest hand, 1383).</summary>
        private const float PillTextRoom = 340;
        /// <summary>The pill's light edge and the dark rim outside it (layout units; at 1280x720 1.3 and 1.7 px, so the rim always fills most of a pixel row).</summary>
        internal const float PillEdge = 2, PillRimWidth = 2.5f;

        /// <summary>
        /// The pill's shape inside <paramref name="pill"/> (34 high): the dark rim just outside, then the fill with its light edge.
        /// Also the first-run chooser's look-alike. Returns the fill's image. (`-boardmutant dimpill`: a thin edge near the
        /// fill's own colour and no rim.)
        /// </summary>
        internal static Image PillLook(RectTransform pill, bool blue)
        {
            var rim = Ui.Stretched("Rim", pill, Vector2.zero, Vector2.one);
            rim.offsetMin = -PillRimWidth * Vector2.one;
            rim.offsetMax = PillRimWidth * Vector2.one;
            var dark = Ui.Image(rim, Color.white);
            dark.sprite = SlabTextures.RoundRect(17 + PillRimWidth, 0, BoardTheme.PillRim);
            dark.type = Image.Type.Sliced;
            dark.raycastTarget = false;
            dark.enabled = DebugStage1Mutant != "dimpill";
            var fill = Ui.Image(Ui.Stretched("Fill", pill, Vector2.zero, Vector2.one), Color.white);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            fill.sprite = PillSprite(blue);
            return fill;
        }

        private static Sprite PillSprite(bool blue)
        {
            var fill = blue ? BoardTheme.PillBlue : BoardTheme.PillRed;
            if (DebugStage1Mutant == "dimpill") return SlabTextures.RoundRect(17, 0, fill, Color.Lerp(fill, blue ? BoardTheme.PillBlueEdge : BoardTheme.PillRedEdge, 0.35f), 1.5f);
            return SlabTextures.RoundRect(17, 0, fill, blue ? BoardTheme.PillBlueEdge : BoardTheme.PillRedEdge, PillEdge);
        }

        /// <summary>The pill is drawn: Board display's Turn header, in the play layout (not attract mode). Mutants: `leakclassic` always, `nopill` never.</summary>
        private bool PillWanted =>
            _headerRt != null && _playLayout && !_attract && DebugStage1Mutant != "nopill"
            && (BoardDisplay.TurnHeader || DebugStage1Mutant == "leakclassic");

        /// <summary>Builds or removes the pill as the setting and the layout say, and writes its words.</summary>
        private void RefreshHeaderPill()
        {
            if (!PillWanted)
            {
                if (_pill != null)
                {
                    _pill.gameObject.SetActive(false); // gone this frame (Destroy waits for the frame's end)
                    Destroy(_pill.gameObject);
                }
                _pill = null;
                _pillFill = _pillGlint = null;
                _pillText = null;
                _pillGroup = null;
                return;
            }
            if (_pill == null) BuildPill();
            UpdateHeaderPill();
        }

        private void BuildPill()
        {
            // In the top bar, right of the opponent's hand's widest reach and left of History: right edge at canvas x 1780.
            var rt = Ui.Rect("TurnPill", _headerRt);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0.5f);
            rt.anchoredPosition = new Vector2(-140, 0);
            rt.sizeDelta = new Vector2(200, 34);
            _pillGroup = rt.gameObject.AddComponent<CanvasGroup>();
            _pillGroup.blocksRaycasts = false;
            _pillGroup.interactable = false;
            _pillFill = PillLook(rt, blue: true); // (UpdateHeaderPill sets the seat's colour)
            // Brightness only, under the words: the pulse's glint (alpha 0.18 at its peak keeps white words at 4.5:1 on red).
            _pillGlint = Ui.Image(Ui.Stretched("Glint", rt, Vector2.zero, Vector2.one), new Color(1, 1, 1, 0));
            _pillGlint.sprite = SlabTextures.RoundRect(17, 0, Color.white);
            _pillGlint.type = Image.Type.Sliced;
            _pillGlint.raycastTarget = false;
            var words = Ui.Stretched("Words", rt, Vector2.zero, Vector2.one);
            words.offsetMin = new Vector2(16, 0);
            words.offsetMax = new Vector2(-16, 0);
            _pillText = Ui.Text(words, "", 20, Color.white);
            _pillText.font = Typography.Font(Face.CondensedBold);
            _pillText.horizontalOverflow = HorizontalWrapMode.Overflow; // one line: the fit below has made it fit
            _pillText.verticalOverflow = VerticalWrapMode.Overflow;
            _pillText.supportRichText = false; // a name is shown as typed
            _pill = rt;
            _pillFillColor = Color.clear;
        }

        /// <summary>The pill's words and colour from the shown turn (the ring's), or the board's under the mutant `pillearly`.</summary>
        private void UpdateHeaderPill()
        {
            if (_pill == null || _pillText == null || _pillFill == null || _pillGroup == null) return;
            int turn = _shownTurn, player = _shownTurnPlayer;
            ushort phase = _shownPhase;
            if (DebugStage1Mutant == "pillearly" && _lastBoard != null) { turn = _lastBoard.Turn; player = _lastBoard.TurnPlayer; phase = _lastBoard.Phase; }
            _pillGroup.alpha = turn == 0 ? 0 : 1; // no turn shown yet: built, not seen
            var (text, size, width) = HeaderPillWords(turn, player, phase);
            if (_pillText.text != text) _pillText.text = text;
            if (_pillText.fontSize != size) _pillText.fontSize = size;
            var wantSize = new Vector2(Mathf.Min(372, Mathf.Ceil(width) + 32), 34);
            if (_pill.sizeDelta != wantSize) _pill.sizeDelta = wantSize;
            bool blue = BannerBlue(player);
            var fill = blue ? BoardTheme.PillBlue : BoardTheme.PillRed;
            if (fill != _pillFillColor)
            {
                _pillFillColor = fill;
                _pillFill.sprite = PillSprite(blue);
            }
        }

        /// <summary>
        /// The pill's words for a turn (design note G): "Turn 6 · Your turn · Main Phase 1", "Turn 6 · Mika's turn · Draw Phase",
        /// "Turn 34 / 40 · ...", "Turn 1 · Your turn" before the first phase; at 20, shrinking to 16 to fit 340, then the name
        /// cut with "…". The same naming as the turn banner (<see cref="TurnBannerWords"/>) and the plate's turn tag.
        /// </summary>
        internal (string text, int size, float width) HeaderPillWords(int turn, int player, ushort phase)
        {
            var font = Typography.Font(Face.CondensedBold);
            string head = TurnText(turn), name = "", who;
            if (HumanSeat >= 0 && player == HumanSeat)
            {
                who = YourSideTurn(player); // "Your turn", or a tag partner's "Ryo's turn"
                const string Suffix = "'s turn";
                if (who != "Your turn" && who.EndsWith(Suffix, StringComparison.Ordinal)) { name = who.Substring(0, who.Length - Suffix.Length); who = Suffix; }
            }
            else
            {
                var shown = PlayerName(player).Trim();
                // A replay of your own duel: your seat's recorded name is "You", and that is still your turn.
                if (shown == "You") who = "Your turn";
                else if (shown.Length == 0) who = "";
                else { name = shown; who = "'s turn"; }
            }
            string phaseName = phase == 0 ? "" : Phase.Name(phase);
            string Join(string n)
            {
                var parts = new List<string>(3) { head };
                if (n.Length + who.Length > 0) parts.Add(n + who);
                if (phaseName.Length > 0) parts.Add(phaseName);
                return string.Join(" · ", parts);
            }
            var full = Join(name);
            for (int size = 20; size >= 16; size--)
            {
                float w = Ui.LineWidth(full, font, size);
                if (w <= PillTextRoom) return (full, size, w);
            }
            // Still too wide at 16: the turn and "'s turn · <phase>" stay whole, the name loses letters from its end.
            string cut = name;
            while (cut.Length > 0)
            {
                cut = cut.Substring(0, cut.Length >= 2 && char.IsLowSurrogate(cut[cut.Length - 1]) ? cut.Length - 2 : cut.Length - 1);
                var trimmed = cut.TrimEnd();
                while (trimmed.Length > 0 && (char.IsPunctuation(trimmed[trimmed.Length - 1]) || char.IsWhiteSpace(trimmed[trimmed.Length - 1]))) trimmed = trimmed.Substring(0, trimmed.Length - 1);
                var s = Join(trimmed + "…");
                float w = Ui.LineWidth(s, font, 16);
                if (w <= PillTextRoom || trimmed.Length == 0) return (s, 16, w);
            }
            var last = Join(name.Length > 0 ? "…" : "");
            return (last, 16, Ui.LineWidth(last, font, 16));
        }

        /// <summary>The ring's pulse, on the pill: 1 + 0.05 g about its right edge (none when calm), and its glint at 0.18 g.</summary>
        private void PulseHeaderPill(float g, bool grow)
        {
            if (_pill == null || _pillGlint == null) return;
            var scale = Vector3.one * (grow ? 1 + 0.05f * g : 1);
            if (_pill.localScale != scale) _pill.localScale = scale;
            _pillGlint.color = new Color(1, 1, 1, 0.18f * g);
        }

        /// <summary>For checks: the turn header pill (null: off or not built): its words, fill colour, rect on screen and alpha.</summary>
        public (string text, Color fill, Rect screen, float alpha)? DebugHeaderPill =>
            _pill != null && _pillText != null && _pillGroup != null && _pill.gameObject.activeInHierarchy
                ? (_pillText.text, _pillFillColor, ScreenRect(_pill), _pillGroup.alpha) : null;

        /// <summary>For checks: the pill's words' font size and line count, its scale and its glint's alpha now.</summary>
        public (int fontSize, int lines, float scale, float glint)? DebugHeaderPillLook =>
            _pill != null && _pillText != null && _pillGlint != null
                ? (_pillText.fontSize, Mathf.Max(1, _pillText.cachedTextGenerator.lineCount), _pill.localScale.x, _pillGlint.color.a) : null;

        /// <summary>For checks: the top bar's title box and its three buttons (Menu, History, gear) on screen.</summary>
        public List<(string what, Rect rect)> DebugHeaderObstacles()
        {
            var list = new List<(string, Rect)>();
            if (_headerTitle != null && _headerTitle.gameObject.activeInHierarchy) list.Add(("title", ScreenRect(_headerTitle.rectTransform)));
            int i = 0;
            foreach (var b in _headerRt.GetComponentsInChildren<Button>())
                list.Add(($"button{i++}{(b.name.Length > 0 ? " " + b.name : "")}", ScreenRect((RectTransform)b.transform)));
            return list;
        }

        // ---- Checks' reads -------------------------------------------------------------------------------------------------

        /// <summary>
        /// For checks: every board label that follows Label size, as drawn now: the pile labels ("pile {seat}:{name}", their
        /// plate on screen), the decision panel's Detail and Status (while the panel shows), the waiting line, the log (once it
        /// has lines) and each hint while it is up.
        /// </summary>
        public IReadOnlyList<(string name, int fontSize, Rect screen, string text)> DebugLabels
        {
            get
            {
                var list = new List<(string, int, Rect, string)>();
                foreach (var pile in DebugPiles())
                    if (pile.label != null) list.Add(($"pile {pile.name}", pile.label.fontSize, pile.labelRect, pile.label.text));
                if (Prompt != null && _promptRoot.gameObject.activeInHierarchy)
                {
                    var (detail, status) = Prompt.DebugLabelTexts;
                    list.Add(("Detail", detail.fontSize, ScreenRect(detail.rectTransform), detail.text));
                    list.Add(("Status", status.fontSize, ScreenRect(status.rectTransform), status.text));
                }
                if (_waiting != null && _waiting.gameObject.activeInHierarchy)
                {
                    var plate = Ui.HintPlateOf(_waiting);
                    var r = plate != null && plate.gameObject.activeInHierarchy ? ScreenRect(plate.rectTransform) : ScreenRect(_waiting.rectTransform);
                    list.Add(("Waiting", _waiting.fontSize, r, _waiting.text));
                }
                if (_log != null && _logSized && _log.gameObject.activeInHierarchy) list.Add(("Log", _log.fontSize, ScreenRect(_log.rectTransform), _log.text));
                _sizedLabels.RemoveAll(l => l.text == null);
                foreach (var (text, _, name) in _sizedLabels)
                    if (text != _waiting && text.gameObject.activeInHierarchy) list.Add((name, text.fontSize, ScreenRect(text.rectTransform), text.text));
                return list;
            }
        }

        /// <summary>For checks: the role each listed label follows (pile labels Caption, Detail and Status Caption, the log Small).</summary>
        public static TextRole DebugLabelRole(string name) =>
            name.StartsWith("pile ", StringComparison.Ordinal) || name is "Detail" or "Status" or "Keys" or "Hint moments" ? TextRole.Caption : TextRole.Small;

        /// <summary>For checks: the size the log should be at now (design note F's table).</summary>
        public static int DebugLogSizeWanted =>
            BoardDisplay.LargeLabels ? Mathf.Max(LargeLabel, UiTheme.Size(TextRole.Small, reading: true)) : UiTheme.Size(TextRole.Small, reading: true);

        /// <summary>For checks: a line of the log (so the log has its reading size and a Log entry in <see cref="DebugLabels"/>).</summary>
        public void DebugLogLine(string line) => AppendLog(line);

        // Names of moving parts (motes, pulses, particles, glints): left out of the dump, so a still board dumps the same.
        private static readonly string[] MovingParts = { "Mote", "Pulse", "Ripple", "Glint", "Glow", "Halo", "Spark", "Shine", "Effects", "Burst", "Flash", "HomeHit" };
        private static readonly Vector3[] DumpCorners = new Vector3[4];

        /// <summary>
        /// For checks: one line per drawn thing on the board (each graphic shown: its path from the board's canvas, its rect in
        /// canvas units rounded, its colour, its text and font size, its picture's name), sorted. Moving parts are left out
        /// (<see cref="MovingParts"/>), and a waiting line's animated dots read "...": two boards that look the same dump the same.
        /// </summary>
        public string DebugDump()
        {
            if (_canvas == null) return "";
            var canvasRt = (RectTransform)_canvas;
            var lines = new List<string>();
            var path = new StringBuilder();
            foreach (var g in canvasRt.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || !g.gameObject.activeInHierarchy) continue;
                if (Moving(g.transform, canvasRt)) continue;
                var groupAlpha = 1f;
                foreach (var cg in g.GetComponentsInParent<CanvasGroup>()) groupAlpha *= cg.alpha;
                if (groupAlpha <= 0.001f) continue;
                path.Clear();
                for (var t = g.transform; t != null && t != canvasRt; t = t.parent) path.Insert(0, "/" + t.name);
                g.rectTransform.GetWorldCorners(DumpCorners);
                // A hand card lifted by the pointer (or the pad) is a moving part of its own: dumped where it rests in the fan.
                if (g.GetComponentInParent<HandLift>() is HandLift lift && lift.DebugRestingPose(out var resting))
                    for (int i = 0; i < 4; i++) DumpCorners[i] = resting.MultiplyPoint3x4(lift.transform.InverseTransformPoint(DumpCorners[i]));
                var a = canvasRt.InverseTransformPoint(DumpCorners[0]);
                var b = canvasRt.InverseTransformPoint(DumpCorners[2]);
                var line = new StringBuilder();
                line.Append(path).Append(FormattableString.Invariant($" [{Mathf.RoundToInt(a.x)},{Mathf.RoundToInt(a.y)},{Mathf.RoundToInt(b.x)},{Mathf.RoundToInt(b.y)}]"));
                line.Append(" #").Append(ColorUtility.ToHtmlStringRGBA(g.color));
                if (groupAlpha < 0.999f) line.Append(FormattableString.Invariant($" a{groupAlpha:0.00}"));
                switch (g)
                {
                    case Text text:
                        line.Append(" \"").Append(HintPlateFollower.Measured(text.text ?? "")).Append("\" ").Append(text.fontSize);
                        if (text.font != null) line.Append(' ').Append(text.font.name);
                        break;
                    case RawImage raw when raw.texture != null:
                        line.Append(" tex ").Append(raw.texture.name);
                        break;
                    case Image image when image.sprite != null:
                        line.Append(" sprite ").Append(image.sprite.name).Append(FormattableString.Invariant($" {image.sprite.rect.width:0}x{image.sprite.rect.height:0}"));
                        break;
                }
                lines.Add(line.ToString());
            }
            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines);
        }

        private static bool Moving(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
                foreach (var m in MovingParts)
                    if (t.name.IndexOf(m, StringComparison.Ordinal) >= 0) return true;
            return false;
        }
    }
}
