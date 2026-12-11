using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>How a Picker row's right column reads (it also says so in words, never by colour alone).</summary>
    public enum PickerTone { Normal, Good, Warn, Muted }

    /// <summary>One row of a <see cref="Picker"/> (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md B.5).</summary>
    public sealed class PickerItem
    {
        /// <summary>Returned to onPick.</summary>
        public string Id = "";
        /// <summary>The title is shown as typed (rich text off: names come from files); <see cref="Right"/> may hold rich text (stars).</summary>
        public string Title = "", Second = "", Right = "";
        public PickerTone Tone = PickerTone.Normal;
        /// <summary>The header text; items arrive in display order, grouped.</summary>
        public string Group = "";
        public bool Enabled = true;
        public string DisabledWhy = "";
        public bool IsNew;
        public string SearchWords = "";
        /// <summary>Rich text for the preview pane, built when the cursor first lands on the row.</summary>
        public Func<string>? Preview;
        /// <summary>(Beyond B.5) A line of text in its group, not a row to choose ("Beat a duelist to borrow their deck here.").</summary>
        public bool IsNote;
    }

    /// <summary>What a <see cref="Picker"/> shows (spec B.5).</summary>
    public sealed class PickerSpec
    {
        /// <summary><see cref="Id"/> keys the saved sort (PlayerPrefs "picker.sort.&lt;id&gt;"); <see cref="Empty"/> is the line with no items.</summary>
        public string Id = "", Title = "", CurrentId = "", Empty = "";
        /// <summary>Where the cursor starts when nothing is current (no tick): a row's id (the editor's Deck menu: its first enabled row). "": the first row.</summary>
        public string StartId = "";
        public IReadOnlyList<PickerItem> Items = Array.Empty<PickerItem>();
        /// <summary>The sorts the chip steps through (the first is the default); each orders the items (groups are kept by the order it returns).</summary>
        public IReadOnlyList<(string name, Func<IReadOnlyList<PickerItem>, IReadOnlyList<PickerItem>> order)>? Sorts;
        public bool PreviewPane = true;
        /// <summary>A second button in the preview (Shift+Enter). Not used in P1.</summary>
        public (string label, Action<string> act)? Second;
        /// <summary>With no items: a button in the preview's place ("New deck").</summary>
        public (string label, Action act)? EmptyAction;
        /// <summary>(Beyond B.5) The word the header counts in ("86 decks").</summary>
        public string Noun = "items";
    }

    /// <summary>
    /// The Picker (spec B): a list opened from a select box over the screen, grouped, the current item ticked and in view,
    /// searchable by typing past 12 rows, with a preview. Mouse, keyboard and controller (spec B.3); the ends stop. While it's
    /// open nothing under it acts: it sits on its own canvas over every screen (a dim that closes it on a click), takes every
    /// key, keeps the UI's selection off the buttons under it, marks itself the screen in front for the d-pad (ArrowNav), and
    /// <see cref="AnyOpen"/> tells the controller's handlers and the screens' own keys to wait. A choice closes it, then calls
    /// onPick; Esc, B, the × and the dim close it with no change (onClose).
    /// </summary>
    public static class Picker
    {
        internal static PickerView? View;
        internal static int ClosedFrame = -10;

        /// <summary>The open Picker's root (the controller's Highlight style: the Picker reads the pad itself; null when closed).</summary>
        public static RectTransform? Root => View != null && View.IsOpen ? View.Root : null;

        /// <summary>For checks (`-padmutant a:pickermark`): the cursor's mark stays drawn under the on-screen keyboard (JAK-109 off).</summary>
        internal static bool DebugKeepMark;
        /// <summary>For checks: the open Picker's cursor mark is drawn now.</summary>
        internal static bool DebugMarkShown => View != null && View.IsOpen && View.MarkShown;

        /// <summary>A Picker is open (or closed this frame or the last: the key that closed it is its own).</summary>
        public static bool AnyOpen => (View != null && View.IsOpen) || (PadKeyboard.IsOpen && !PadKeyboard.DebugNoModal) || Time.frameCount - (PadKeyboard.DebugNoModal ? ClosedFrame : Math.Max(ClosedFrame, PadKeyboard.ClosedFrame)) <= 1;

        /// <summary>
        /// Opens <paramref name="spec"/> over the screen <paramref name="parent"/> is on (on a canvas of its own beside that
        /// screen's, so the screen may be redrawn under it). <paramref name="onPick"/> runs after it has closed;
        /// <paramref name="onClose"/> when it closes without a choice.
        /// </summary>
        public static void Open(RectTransform parent, PickerSpec spec, Action<string> onPick, Action? onClose = null)
        {
            var owner = OwnerOf(parent);
            if (View == null || View.transform != owner)
            {
                if (View != null && View.IsOpen) View.Cancel(silent: true);
                if (!owner.TryGetComponent<PickerView>(out var view)) view = owner.gameObject.AddComponent<PickerView>();
                View = view;
            }
            // (P2) Over the screen it opens from: a screen drawn above the Picker's own 32 (the tag setup's 34) keeps it in front.
            var parentCanvas = parent.GetComponentInParent<Canvas>(true);
            View.SortOrder = Mathf.Max(32, parentCanvas != null ? parentCanvas.rootCanvas.sortingOrder + 1 : 32);
            View.Show(spec, onPick, onClose);
        }

        /// <summary>Closes the open Picker with no change (its onClose runs).</summary>
        public static void Close()
        {
            if (View != null && View.IsOpen) View.Cancel();
        }

        /// <summary>The object that owns the screen's top canvas (the Picker's canvas goes beside it).</summary>
        private static Transform OwnerOf(RectTransform parent)
        {
            var canvas = parent.GetComponentInParent<Canvas>(true);
            var top = canvas != null ? canvas.rootCanvas.transform : parent.root;
            return top.parent != null ? top.parent : top;
        }

        /// <summary>
        /// The closed control (spec B.1): a well with the label (Subhead strong, one line shrinking to the floor), a divider and
        /// a right segment ("▾"); the whole box opens the list. Returns the box; its label is the child named "Label".
        /// </summary>
        public static RectTransform SelectBox(RectTransform parent, float x, float y, float w, float h, string label,
            Action open, string tip, float segment = 44, string segmentLabel = "▾")
        {
            var T = UiTheme.Current;
            var box = Ui.Box(parent, x, y, w, h);
            box.name = "SelectBox";
            Ui.Image(box, T.Well);
            var edge = box.gameObject.AddComponent<Outline>();
            edge.effectColor = T.TextFaint;
            edge.effectDistance = new Vector2(1, -1);
            Ui.Clickable(box, () => { if (!AnyOpen) open(); }, style: HoverStyle.Button);
            var focus = Ui.Focusable(box); // Enter on a focused box opens it (Clickable's submit)
            focus.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            var tipOn = box.gameObject.AddComponent<TipOnHover>();
            tipOn.Title = tip;
            var labelBox = Ui.Box(box, 14, 0, Mathf.Max(10, w - segment - 22), h);
            labelBox.name = "Label";
            var text = Ui.Text(labelBox, label, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
            text.supportRichText = true;
            Typography.Strong(text);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = UiTheme.Floor;
            text.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
            // One line always: a long label shrinks to the Floor, then is cut (best fit alone wrapped it across the box's edge).
            Ui.OneLine(text);
            Ui.Image(Ui.Box(box, w - segment, 6, 1, h - 12), T.TextFaint).raycastTarget = false;
            var glyph = Ui.Text(Ui.Box(box, w - segment, 0, segment, h), segmentLabel, segmentLabel.Length > 2 ? TextRole.Label : TextRole.Subhead, T.TextSoft);
            glyph.font = Typography.Font(Face.Condensed);
            glyph.raycastTarget = false;
            return box;
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------------

        /// <summary>The open Picker's rows top to bottom: "# GROUP n", "✓ title · second · right" (✓ on the current one, right without markup), "- line".</summary>
        public static List<string> DebugRows() => View != null && View.IsOpen ? View.DebugRows() : new List<string>();

        /// <summary>The title of the row under the cursor ("" when shut or on none).</summary>
        public static string DebugCursor => View != null && View.IsOpen ? View.CursorTitle : "";

        /// <summary>Types into the search as the keyboard does ('\b' is Backspace).</summary>
        public static void DebugType(string text) { if (View != null && View.IsOpen) View.Type(text); }

        /// <summary>The centre on screen of the row titled <paramref name="title"/>, when it's in view (null otherwise, or shut).</summary>
        public static Vector2? DebugRowOnScreen(string title) => View != null && View.IsOpen ? View.RowOnScreen(title) : null;

        /// <summary>The list's scroll (layout px from its top).</summary>
        public static float DebugScrollY => View != null && View.IsOpen ? View.ScrollY : -1;

        /// <summary>The panel's rect on the screen (pixels, origin bottom-left); null when shut.</summary>
        public static Rect? DebugPanelOnScreen => View != null && View.IsOpen ? View.PanelOnScreen : null;

        /// <summary>A point on the dim outside the panel (screen pixels).</summary>
        public static Vector2 DebugOutsideOnScreen => View != null && View.IsOpen ? View.OutsideOnScreen : Vector2.zero;

        /// <summary>The row pitch (layout px between two item rows' tops), 0 with fewer than two.</summary>
        public static float DebugPitch => View != null && View.IsOpen ? View.Pitch : 0;

        /// <summary>The sort shown ("" with none), the search text, the preview's text, the open spec's id, the header's count.</summary>
        public static string DebugSort => View != null && View.IsOpen ? View.SortName : "";
        public static string DebugQuery => View != null && View.IsOpen ? View.Query : "";
        public static string DebugPreview => View != null && View.IsOpen ? View.PreviewText : "";
        public static string DebugSpecId => View != null && View.IsOpen ? View.SpecId : "";
        public static string DebugFooter => View != null && View.IsOpen ? View.FooterText : "";

        /// <summary>Whether the search row shows.</summary>
        public static bool DebugSearchShown => View != null && View.IsOpen && View.SearchShown;

        /// <summary>The texts drawn in the list (for checks of overflow): each row's Texts.</summary>
        public static List<Text> DebugTexts() => View != null && View.IsOpen ? View.Texts() : new List<Text>();

        /// <summary>(P2) Whether the row under the cursor can be chosen (false when shut or on none).</summary>
        public static bool DebugCursorEnabled => View != null && View.IsOpen && View.CursorEnabled;

        /// <summary>(P2) The centre on screen of the preview's second button (null when shut or there's none).</summary>
        public static Vector2? DebugSecondOnScreen => View != null && View.IsOpen ? View.SecondOnScreen : null;

        /// <summary>(P2) The footer's keyboard and pad wordings' widths at full size and the room they have (zeros when shut).</summary>
        public static (float keys, float pad, float room) DebugFooterWidths => View != null && View.IsOpen ? View.FooterWidths() : (0, 0, 0);

        /// <summary>(P2) The open Picker's title ("" when shut).</summary>
        public static string DebugTitle => View != null && View.IsOpen ? View.Title : "";
    }

    /// <summary>The open Picker's screen and its input (one per owner object, reused).</summary>
    internal sealed class PickerView : MonoBehaviour
    {
        private enum Kind { Header, Item, Note }

        private sealed class Row
        {
            public Kind Kind;
            public PickerItem? Item;
            public string Text = "";
            public int Count;
            public RectTransform Rt = null!;
            public float Top, Height;
        }

        private const float ItemPitch = 44, ItemHeight = 42, HeaderHeight = 36, NoteHeight = 44, Page = 15, SearchAbove = 12;
        private const float HeaderH = 64, SearchH = 56, FooterH = 52, MaxListH = 660, MinPanelH = 320;

        private PickerSpec _spec = new PickerSpec();
        private Action<string>? _onPick;
        private Action? _onClose;
        private GameObject? _canvas;
        private RectTransform? _root, _panel, _viewport, _content, _mark, _previewArea;
        private ScrollRect? _scroll;
        private Text? _count, _search, _sortChip, _footer, _previewTitle, _previewBody;
        private Button? _choose, _second;
        private readonly List<Row> _rows = new List<Row>();
        private List<PickerItem> _ordered = new List<PickerItem>();
        private readonly Dictionary<PickerItem, string> _previews = new Dictionary<PickerItem, string>();
        private int _cursor = -1, _openFrame = -10, _sort;
        private float _listW, _listH;
        private string _query = "";
        private bool _searchShown, _hasSorts;
        private readonly ArrowNav _nav = new ArrowNav();
        private readonly System.Text.StringBuilder _typed = new System.Text.StringBuilder();
        private GameObject? _restoreSelection;
        private int _restoreAt = -1;
        private string? _legendBefore;
        private int _holdDir;
        private float _holdStart, _nextRepeat;

        public bool IsOpen { get; private set; }
        public RectTransform? Root => _root;
        public string SpecId => _spec.Id;
        public string Query => _query;
        public bool SearchShown => _searchShown;
        public string SortName => _hasSorts ? _spec.Sorts![_sort].name : "";
        public string FooterText => _footer != null ? _footer.text : "";
        public string PreviewText => _previewBody != null ? _previewBody.text : "";
        public string Title => _spec.Title;
        /// <summary>(P2) The canvas order it opens at (set by <see cref="Picker.Open"/>: above the screen it opens over).</summary>
        public int SortOrder { get; set; } = 32;

        // ---- Open / close -----------------------------------------------------------------------------------------------------

        public void Show(PickerSpec spec, Action<string> onPick, Action? onClose)
        {
            if (IsOpen) Cancel(silent: true);
            _spec = spec;
            _onPick = onPick;
            _onClose = onClose;
            _query = "";
            _typed.Clear();
            _previews.Clear();
            _holdDir = 0;
            _hasSorts = spec.Sorts != null && spec.Sorts.Count > 0;
            _sort = 0;
            if (_hasSorts && spec.Id.Length > 0)
                _sort = Mathf.Clamp(PlayerPrefs.GetInt(SortKey(spec.Id), 0), 0, spec.Sorts!.Count - 1);
            _ordered = Ordered();
            int selectable = spec.Items.Count(i => !i.IsNote);
            _searchShown = selectable > SearchAbove;
            BuildFrame();
            Fill(keepId: spec.CurrentId, centre: true);
            IsOpen = true;
            _openFrame = Time.frameCount;
            // The UI's selection leaves the screen under it (Enter or the pad's A mustn't press its Duel!); back after.
            var events = EventSystem.current;
            if (events != null)
            {
                var selected = events.currentSelectedGameObject;
                _restoreSelection = selected != null && _root != null && !selected.transform.IsChildOf(_root) ? selected : null;
                events.SetSelectedGameObject(null);
            }
            _restoreAt = -1;
            ListenForText(true);
#if ENABLE_INPUT_SYSTEM
            _legendBefore = ControllerSupport.Legend;
            ControllerSupport.Legend = PadWords();
#endif
            _nav.Read(_root!, _panel!); // the screen in front for the d-pad from now
        }

        /// <summary>Closed with no change: Esc, B, the ×, a click on the dim.</summary>
        public void Cancel(bool silent = false)
        {
            if (!IsOpen) return;
            var onClose = _onClose;
            Shut();
            if (!silent) onClose?.Invoke();
        }

        private void Choose(PickerItem item)
        {
            if (!IsOpen || item.IsNote) return;
            if (!item.Enabled) return; // its preview says why
            var onPick = _onPick;
            Shut();
            onPick?.Invoke(item.Id);
        }

        private void Shut()
        {
            IsOpen = false;
            Picker.ClosedFrame = Time.frameCount;
            ListenForText(false);
#if ENABLE_INPUT_SYSTEM
            ControllerSupport.Legend = _legendBefore;
#endif
            if (_canvas != null) Destroy(_canvas);
            _canvas = null;
            _root = _panel = _viewport = _content = _mark = _previewArea = null;
            _rows.Clear();
            _cursor = -1;
            _restoreAt = Time.frameCount + 2;
        }

        private void OnDestroy()
        {
            ListenForText(false);
            if (IsOpen) Picker.ClosedFrame = Time.frameCount;
            IsOpen = false;
        }

        private static string SortKey(string id) => "picker.sort." + id;

        private List<PickerItem> Ordered()
        {
            if (!_hasSorts) return _spec.Items.ToList();
            return _spec.Sorts![_sort].order(_spec.Items).ToList();
        }

        // ---- The frame --------------------------------------------------------------------------------------------------------

        /// <summary>The panel, sized to the whole (unfiltered) list once: typing doesn't resize it.</summary>
        private void BuildFrame()
        {
            var T = UiTheme.Current;
            _choose = _second = null; // (P2) the last Picker's buttons went with its canvas
            _root = Ui.Overlay(transform, "Picker", SortOrder);
            _canvas = _root.parent.gameObject;
            // The dim: a click on it closes with no change (it also keeps every click off the screen under it).
            var dim = Ui.Stretched("Dim", _root, Vector2.zero, Vector2.one);
            Ui.Image(dim, T.Scrim.WithAlpha(0.55f));
            Ui.Clickable(dim, () => Cancel());

            float contentH = 0;
            foreach (var r in Layout(_ordered, "")) contentH += r.Height;
            if (_spec.Items.Count == 0) contentH = NoteHeight;
            float searchH = _searchShown || _hasSorts ? SearchH : 0;
            _listH = Mathf.Clamp(contentH, ItemPitch, MaxListH);
            float panelH = HeaderH + searchH + _listH + 8 + FooterH + 20;
            if (panelH < MinPanelH) { _listH += MinPanelH - panelH; panelH = MinPanelH; }
            float panelW = _spec.PreviewPane ? 1120 : 720;
            _listW = _spec.PreviewPane ? 680 : 688;
            var panel = Ui.Box(_root, (1920 - panelW) / 2, Mathf.Round((1080 - panelH) / 2), panelW, panelH);
            panel.name = "PickerPanel";
            _panel = panel;
            Ui.Image(panel, T.PanelDeep);
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = T.Focus;
            outline.effectDistance = new Vector2(2, -2);

            // Header: the title, the count, the ×.
            var title = Ui.Text(Ui.Box(panel, 24, 0, 600, HeaderH), _spec.Title, TextRole.Title, T.Gold, TextAnchor.MiddleLeft);
            Typography.Strong(title);
            Ui.OneLine(title, UiTheme.Floor);
            _count = Ui.Text(Ui.Box(panel, panelW - 360, 0, 220, HeaderH), "", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            var close = Ui.BoxButton(panel, panelW - 64, 8, 48, 48, "×", () => Cancel(), TextRole.Heading);
            close.targetGraphic.color = T.Button;
            close.name = "PickerClose";

            // Search and sort.
            float y = HeaderH;
            if (searchH > 0)
            {
                if (_searchShown)
                {
                    var box = Ui.Box(panel, 24, y + 6, 520, 44);
                    box.name = "PickerSearch";
                    Ui.Image(box, T.Well);
                    _search = Ui.Text(Ui.Box(box, 12, 0, 496, 44), "", TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                    _search.supportRichText = false;
                }
                if (_hasSorts)
                {
                    var chip = Ui.Box(panel, 560, y + 6, 260, 44);
                    chip.name = "PickerSort";
                    Ui.Image(chip, T.Button);
                    Ui.Clickable(chip, () => StepSort(+1), right: () => StepSort(-1), style: HoverStyle.Button);
                    _sortChip = Ui.Text(chip, "", TextRole.Label, T.Text);
                    _sortChip.font = Typography.Font(Face.Condensed);
                }
                y += searchH;
            }

            // The list.
            var viewport = Ui.Box(panel, 16, y, _listW, _listH);
            viewport.name = "PickerList";
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // an invisible catcher for the wheel
            viewport.gameObject.AddComponent<RectMask2D>();
            _viewport = viewport;
            var content = Ui.Rect("Rows", viewport);
            content.anchorMin = content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            _content = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = ItemPitch / WheelPerTick(); // one wheel notch, one row
            _scroll = scroll;

            // The preview.
            if (_spec.PreviewPane)
            {
                var area = Ui.Box(panel, 712, y, 392, _listH);
                area.name = "PickerPreview";
                Ui.Image(area, T.Panel);
                _previewArea = area;
                _previewTitle = Ui.Text(Ui.Box(area, 24, 12, 344, 40), "", TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(_previewTitle);
                float bodyH = Mathf.Max(24, _listH - 56 - 52 - 28 - (_spec.Second != null && _spec.Items.Count > 0 ? 60 : 0));
                _previewBody = Ui.Text(Ui.Box(area, 24, 56, 344, bodyH), "", TextRole.Small, T.TextBody, TextAnchor.UpperLeft);
                _previewBody.supportRichText = true;
                _previewBody.resizeTextForBestFit = true;
                _previewBody.resizeTextMinSize = UiTheme.Floor;
                _previewBody.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
                if (_spec.Items.Count == 0 && _spec.EmptyAction is { } empty)
                {
                    var act = empty.act;
                    var b = Ui.BoxButton(area, 24, _listH - 52 - 16, 344, 52, empty.label, () => { Cancel(silent: true); act(); }, TextRole.Label);
                    b.targetGraphic.color = T.Primary;
                }
                else if (_spec.Items.Count > 0)
                {
                    _choose = Ui.BoxButton(area, 24, _listH - 52 - 16, 344, 52, "Choose", ChooseCursor, TextRole.Label);
                    _choose.targetGraphic.color = T.Primary;
                    _choose.name = "PickerChoose";
                    // The second action (P2's "Build as a new deck"): above Choose; Shift+Enter, the pad's Y.
                    if (_spec.Second is { } second)
                    {
                        _second = Ui.BoxButton(area, 24, _listH - 52 - 16 - 60, 344, 52, second.label, SecondCursor, TextRole.Label);
                        _second.targetGraphic.color = T.Button;
                        _second.name = "PickerSecond";
                    }
                }
            }

            // The footer's hint.
            _footer = Ui.Text(Ui.Box(panel, 24, y + _listH + 8, panelW - 48, FooterH), "", TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            _footer.resizeTextForBestFit = true;
            _footer.resizeTextMinSize = UiTheme.Floor;
            _footer.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            _root.SetAsLastSibling();
        }

        /// <summary>The UI module's scroll per wheel notch (6 by default), so a notch moves one row whatever it's set to.</summary>
        private static float WheelPerTick()
        {
#if ENABLE_INPUT_SYSTEM
            if (EventSystem.current?.currentInputModule is UnityEngine.InputSystem.UI.InputSystemUIInputModule module && module.scrollDeltaPerTick > 0.001f)
                return module.scrollDeltaPerTick;
#endif
            return 1;
        }

        /// <summary>The rows the items make with this search: headers with their counts, the items, notes; no match, one line.</summary>
        private List<Row> Layout(List<PickerItem> items, string query)
        {
            var rows = new List<Row>();
            bool filtering = query.Length > 0;
            var shown = filtering ? items.Where(i => !i.IsNote && Matches(i, query)).ToList() : items;
            string group = "\u0001";
            for (int i = 0; i < shown.Count; i++)
            {
                var item = shown[i];
                if (item.Group != group)
                {
                    group = item.Group;
                    if (group.Length > 0)
                    {
                        int n = shown.Skip(i).TakeWhile(x => x.Group == group).Count(x => !x.IsNote);
                        rows.Add(new Row { Kind = Kind.Header, Text = group, Count = n, Height = HeaderHeight });
                    }
                }
                rows.Add(new Row { Kind = item.IsNote ? Kind.Note : Kind.Item, Item = item, Text = item.Title, Height = item.IsNote ? NoteHeight : ItemPitch });
            }
            if (filtering && shown.Count == 0)
                rows.Add(new Row { Kind = Kind.Note, Text = $"Nothing matches \"{query}\". Backspace or Esc clears it.", Height = NoteHeight });
            else if (items.Count == 0)
                rows.Add(new Row { Kind = Kind.Note, Text = _spec.Empty.Length > 0 ? _spec.Empty : "Nothing to choose.", Height = NoteHeight });
            return rows;
        }

        private static bool Matches(PickerItem item, string query) =>
            item.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
            || item.Second.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
            || item.SearchWords.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The list drawn again (a search, a sort): the cursor stays on <paramref name="keepId"/> when shown, else the first row.</summary>
        private void Fill(string keepId, bool centre)
        {
            var T = UiTheme.Current;
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            _mark = null;
            _rows.Clear();
            _rows.AddRange(Layout(_ordered, _query));
            float scale = _listW / 680f;
            float y = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                row.Top = y;
                if (row.Kind == Kind.Header)
                {
                    var header = Ui.Box(_content, 0, y, _listW, HeaderHeight);
                    header.name = "PickerHeader";
                    var text = Ui.Text(Ui.Box(header, 12, 4, _listW - 24, HeaderHeight - 6), $"{Esc(row.Text)}  <color={T.TextDimHex}>{row.Count}</color>", TextRole.Small, T.Gold, TextAnchor.LowerLeft);
                    text.supportRichText = true;
                    Typography.Strong(text);
                    row.Rt = header;
                }
                else if (row.Kind == Kind.Note)
                {
                    var note = Ui.Box(_content, 0, y, _listW, NoteHeight - 2);
                    note.name = "PickerNote";
                    var text = Ui.Plain(Ui.Text(Ui.Box(note, 40 * scale, 0, _listW - 48 * scale, NoteHeight - 2), "", TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft), row.Item?.Title ?? row.Text);
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = UiTheme.Floor;
                    text.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
                    row.Rt = note;
                }
                else DrawItem(row, y, scale, T);
                y += row.Height;
            }
            _content.sizeDelta = new Vector2(_listW, y);
            if (_count != null)
            {
                int all = _spec.Items.Count(i => !i.IsNote), shown = _rows.Count(r => r.Kind == Kind.Item);
                _count.text = _query.Length > 0 ? $"{shown} of {all} {_spec.Noun}" : $"{all} {_spec.Noun}";
            }
            if (_search != null)
            {
                _search.text = _query.Length > 0 ? _query + "|" : "Type to search";
                _search.color = _query.Length > 0 ? T.Text : T.TextFaint;
                if (_query.Length > 0) { _search.font = Typography.Font(Face.Body); _search.fontStyle = FontStyle.Normal; }
                else Typography.Italic(_search);
            }
            if (_sortChip != null && _hasSorts) _sortChip.text = $"Sort: {_spec.Sorts![_sort].name}";
            UpdateFooter(force: true);

            int at = _rows.FindIndex(r => r.Kind == Kind.Item && r.Item!.Id == keepId && keepId.Length > 0);
            if (at < 0 && _spec.StartId.Length > 0) at = _rows.FindIndex(r => r.Kind == Kind.Item && r.Item!.Id == _spec.StartId);
            if (at < 0) at = _rows.FindIndex(r => r.Kind == Kind.Item);
            _cursor = -1;
            _content.anchoredPosition = Vector2.zero;
            if (at >= 0)
            {
                if (centre)
                {
                    var r = _rows[at];
                    _content.anchoredPosition = new Vector2(0, Mathf.Clamp(r.Top + r.Height / 2 - _listH / 2, 0, Mathf.Max(0, y - _listH)));
                }
                MoveCursor(at, scroll: !centre);
            }
            else ShowPreview(null);
        }

        /// <summary>A rich-text-safe group name ("&lt;" can't start a tag; legacy Text has no escape for it, so it becomes "(").</summary>
        private static string Esc(string s) => s.Replace("<", "(");

        private void DrawItem(Row row, float y, float scale, UiTheme T)
        {
            var item = row.Item!;
            bool current = item.Id.Length > 0 && item.Id == _spec.CurrentId;
            var rt = Ui.Box(_content!, 0, y, _listW, ItemHeight);
            rt.name = "PickerRow";
            Ui.Image(rt, current ? T.RowSelected : T.RowB);
            row.Rt = rt;
            Color ink = item.Enabled ? T.Text : T.TextFaint;
            if (current)
            {
                var tick = Ui.Text(Ui.Box(rt, 8 * scale, 0, 28, ItemHeight), "✓", TextRole.Body, T.Good);
                tick.raycastTarget = false;
            }
            float titleX = 40 * scale, titleW = 300 * scale;
            if (item.IsNew)
            {
                var tag = Ui.Box(rt, titleX, (ItemHeight - 20) / 2, 46, 20);
                Ui.Image(tag, Ui.Hex("#2F8F4A")).raycastTarget = false;
                Typography.Strong(Ui.Text(tag, "NEW", TextRole.Caption, Color.white));
                titleX += 52;
                titleW -= 52;
            }
            var title = Ui.Plain(Ui.Text(Ui.Box(rt, titleX, 0, titleW, ItemHeight), "", TextRole.Body, ink, TextAnchor.MiddleLeft), item.Title);
            Ui.OneLine(title, UiTheme.Floor);
            if (item.Second.Length > 0)
            {
                var second = Ui.Plain(Ui.Text(Ui.Box(rt, 346 * scale, 0, 130 * scale, ItemHeight), "", TextRole.Small, item.Enabled ? T.TextMuted : T.TextFaint, TextAnchor.MiddleLeft), item.Second);
                Ui.OneLine(second, UiTheme.Floor);
            }
            var rightText = item.Enabled ? item.Right : (item.Right.Length > 0 ? item.Right : item.DisabledWhy);
            if (rightText.Length > 0)
            {
                Color tone = !item.Enabled ? T.TextFaint : item.Tone switch
                {
                    PickerTone.Good => T.Good,
                    PickerTone.Warn => T.Warn,
                    PickerTone.Muted => T.TextMuted,
                    _ => T.TextSoft,
                };
                var right = Ui.Text(Ui.Box(rt, 480 * scale, 0, _listW - 480 * scale - 8, ItemHeight), rightText, TextRole.Small, tone, TextAnchor.MiddleRight);
                right.supportRichText = true;
                Ui.OneLine(right, UiTheme.Floor);
            }
            int index = _rows.IndexOf(row);
            Ui.Clickable(rt, () => Choose(item), hover: () =>
            {
                // (A pointer resting where the list opened isn't a hover; nor is the list moving under a resting one while the keys drive.)
                if (Time.frameCount - _openFrame > 2 && InputMode.Pointer && IsOpen) MoveCursor(index, scroll: false);
            }, style: HoverStyle.Row);
        }

        // ---- The cursor and the preview ------------------------------------------------------------------------------------

        private void MoveCursor(int at, bool scroll)
        {
            if (_content == null || at < 0 || at >= _rows.Count || _rows[at].Kind != Kind.Item) return;
            bool moved = at != _cursor;
            _cursor = at;
            var row = _rows[at];
            ArrowNav.Mark(ref _mark, _content, row.Rt, 2);
            if (scroll && _viewport != null)
            {
                float top = row.Top, bottom = row.Top + row.Height, view = _listH;
                if (at > 0 && _rows[at - 1].Kind == Kind.Header) top = _rows[at - 1].Top; // its header comes into view with it
                float y = _content.anchoredPosition.y;
                if (top < y) y = top;
                else if (bottom > y + view) y = bottom - view;
                _content.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _content.sizeDelta.y - view)));
            }
            if (moved || _previewTitle != null && _previewTitle.text.Length == 0) ShowPreview(row.Item);
        }

        private void ShowPreview(PickerItem? item)
        {
            if (_previewTitle == null || _previewBody == null) return;
            var T = UiTheme.Current;
            if (item == null)
            {
                Ui.Plain(_previewTitle, "");
                _previewBody.text = _spec.Items.Count == 0 ? (_spec.Empty.Length > 0 ? _spec.Empty : "") : "";
                if (_choose != null) _choose.gameObject.SetActive(false);
                return;
            }
            Ui.Plain(_previewTitle, item.Title);
            _previewTitle.resizeTextForBestFit = false;
            _previewTitle.fontSize = UiTheme.Size(TextRole.Subhead);
            Ui.OneLine(_previewTitle, UiTheme.Floor);
            if (!_previews.TryGetValue(item, out var body))
            {
                try { body = item.Preview?.Invoke() ?? ""; }
                catch (Exception e) { body = ""; Debug.LogWarning($"picker: a preview failed: {e.Message}"); }
                _previews[item] = body;
            }
            if (!item.Enabled && item.DisabledWhy.Length > 0) body = (body.Length > 0 ? body + "\n\n" : "") + $"<color={T.WarnHex}>{item.DisabledWhy}</color>";
            _previewBody.text = body;
            if (_choose != null)
            {
                _choose.gameObject.SetActive(true);
                _choose.targetGraphic.color = item.Enabled ? T.Primary : T.ButtonOff;
            }
            // (P2) The second button is off on a row that can't be chosen, as Choose is.
            if (_second != null) _second.targetGraphic.color = item.Enabled ? T.Button : T.ButtonOff;
        }

        private PickerItem? CursorItem => _cursor >= 0 && _cursor < _rows.Count && _rows[_cursor].Kind == Kind.Item ? _rows[_cursor].Item : null;
        public string CursorTitle => CursorItem?.Title ?? "";
        public bool CursorEnabled => CursorItem?.Enabled == true;
        public Vector2? SecondOnScreen => _second != null && _second.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, _second.transform.TransformPoint(((RectTransform)_second.transform).rect.center)) : (Vector2?)null;

        private void ChooseCursor()
        {
            if (CursorItem is PickerItem item) Choose(item);
            // Nothing to choose: Enter (the pad's A) is the empty list's own action ("New deck"), as its button is.
            else if (_spec.Items.Count == 0 && _spec.EmptyAction is { } empty) { Cancel(silent: true); empty.act(); }
        }

        /// <summary>The second action on the row under the cursor (it closes the Picker first, as a choice does).</summary>
        private void SecondCursor()
        {
            if (!IsOpen || _spec.Second is not { } second || CursorItem is not PickerItem item || !item.Enabled) return;
            Shut();
            second.act(item.Id);
        }

        private List<int> Selectable() => Enumerable.Range(0, _rows.Count).Where(i => _rows[i].Kind == Kind.Item).ToList();

        /// <summary>The cursor <paramref name="steps"/> rows on (headers and notes skipped), stopping at the ends.</summary>
        private void Step(int steps)
        {
            var list = Selectable();
            if (list.Count == 0) return;
            int at = list.IndexOf(_cursor);
            if (at < 0) at = steps > 0 ? -1 : list.Count;
            MoveCursor(list[Mathf.Clamp(at + steps, 0, list.Count - 1)], scroll: true);
        }

        /// <summary>To the first row of the next group (+1), or of this group / the one before (-1); the ends stop.</summary>
        private void JumpGroup(int delta)
        {
            var starts = new List<int>();
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].Kind == Kind.Item && (i == 0 || _rows[i - 1].Kind == Kind.Header || (starts.Count == 0)))
                    starts.Add(i);
            if (starts.Count == 0) return;
            int cur = Math.Max(_cursor, 0);
            int target;
            if (delta > 0) target = starts.Where(s => s > cur).DefaultIfEmpty(-1).First();
            else
            {
                int mine = starts.Where(s => s <= cur).DefaultIfEmpty(starts[0]).Last();
                target = mine < cur ? mine : starts.Where(s => s < cur).DefaultIfEmpty(-1).Last();
            }
            if (target < 0) return;
            MoveCursor(target, scroll: true);
            // A group jump shows the group from its header down (as far as the list goes).
            if (_content != null && target > 0 && _rows[target - 1].Kind == Kind.Header)
                _content.anchoredPosition = new Vector2(0, Mathf.Clamp(_rows[target - 1].Top, 0, Mathf.Max(0, _content.sizeDelta.y - _listH)));
        }

        private void StepSort(int delta)
        {
            if (!_hasSorts || !IsOpen) return;
            int n = _spec.Sorts!.Count;
            _sort = (_sort + delta + n) % n;
            if (_spec.Id.Length > 0) { PlayerPrefs.SetInt(SortKey(_spec.Id), _sort); PlayerPrefs.Save(); }
            var keep = CursorItem?.Id ?? _spec.CurrentId;
            _ordered = Ordered();
            Fill(keep, centre: true);
        }

        public void Type(string text)
        {
            if (!IsOpen || !_searchShown) return;
            var q = _query;
            foreach (var ch in text)
            {
                if (ch == '\b') { if (q.Length > 0) q = q.Substring(0, q.Length - 1); }
                else if (!char.IsControl(ch) && q.Length < 40) q += ch;
            }
            SetQuery(q);
        }

        private void SetQuery(string q)
        {
            if (q == _query) return;
            var keep = CursorItem?.Id ?? _spec.CurrentId;
            _query = q;
            Fill(keep, centre: false);
            if (_content != null && _query.Length > 0) { _content.anchoredPosition = Vector2.zero; var first = _rows.FindIndex(r => r.Kind == Kind.Item); if (first >= 0) MoveCursor(first, scroll: true); }
        }

        // ---- Each frame -----------------------------------------------------------------------------------------------------

        private void Update()
        {
            if (!IsOpen)
            {
                RestoreSelection();
                return;
            }
            if (_root == null || _panel == null)
            {
                // Destroyed from outside (its owner went): closed, with what it took back.
                IsOpen = false;
                Picker.ClosedFrame = Time.frameCount;
                ListenForText(false);
#if ENABLE_INPUT_SYSTEM
                ControllerSupport.Legend = _legendBefore;
#endif
                _rows.Clear();
                _cursor = -1;
                return;
            }
            // Nothing under it keeps the UI's selection (its own buttons included: the keys are read here).
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null) events.SetSelectedGameObject(null);
            // The on-screen keyboard over it (C4a) owns the pad and the keys; the physical typing it takes is not also ours.
            if (PadKeyboard.Busy) { _typed.Clear(); _holdDir = 0; return; }
            _nav.Read(_root, _panel); // the screen in front: the d-pad is this list's (ControllerSupport's highlight)
            UpdateFooter();
            if (Time.frameCount == _openFrame) { _typed.Clear(); return; } // the press that opened it doesn't act in it
            ReadInput();
        }

        /// <summary>The cursor's mark scaled away while the on-screen keyboard is over the Picker (one highlight: JAK-109).</summary>
        private bool _markHidden;

        /// <summary>
        /// In the Highlight style, while the on-screen keyboard is up over the Picker (its search, X), the keyboard's frame is the
        /// one highlight: the Picker's own cursor mark is hidden, and shown again when it closes. The Cursor style is as before.
        /// </summary>
        private void LateUpdate()
        {
            bool hide = IsOpen && PadKeyboard.IsOpen && PadSettings.Style == PadStyle.Highlight && !Picker.DebugKeepMark;
            if (hide)
            {
                if (_mark != null && _mark.localScale != Vector3.zero) _mark.localScale = Vector3.zero;
                _markHidden = true;
            }
            else if (_markHidden)
            {
                if (_mark != null) _mark.localScale = Vector3.one;
                _markHidden = false;
            }
        }

        /// <summary>For checks: the cursor's mark is drawn now (active, shown, not scaled away).</summary>
        internal bool MarkShown => _mark != null && _mark.gameObject.activeInHierarchy && _mark.lossyScale.x > 0.001f
                                   && (!_mark.TryGetComponent<KeyFrame>(out var frame) || frame.Shown);

        private void RestoreSelection()
        {
            if (_restoreAt < 0 || Time.frameCount < _restoreAt) return;
            _restoreAt = -1;
            var events = EventSystem.current;
            var go = _restoreSelection;
            _restoreSelection = null;
            if (events != null && go != null && go.activeInHierarchy && events.currentSelectedGameObject == null) events.SetSelectedGameObject(go);
        }

        private void ReadInput()
        {
            bool pageUp = false, pageDown = false, home = false, end = false, enter = false, esc = false, back = false;
            bool groupNext = false, groupPrev = false, sortNext = false, sortPrev = false, secondAct = false;
            int held = 0;
            bool ctrl = false;
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k) || !k.enabled) continue;
                bool c = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed || k.leftMetaKey.isPressed || k.rightMetaKey.isPressed;
                bool shift = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                ctrl |= c;
                if (c && k.upArrowKey.wasPressedThisFrame) groupPrev = true;
                if (c && k.downArrowKey.wasPressedThisFrame) groupNext = true;
                if (!c && k.upArrowKey.isPressed) held = -1;
                if (!c && k.downArrowKey.isPressed) held = +1;
                if (k.tabKey.wasPressedThisFrame) { if (shift) groupPrev = true; else groupNext = true; }
                pageUp |= k.pageUpKey.wasPressedThisFrame;
                pageDown |= k.pageDownKey.wasPressedThisFrame;
                home |= k.homeKey.wasPressedThisFrame;
                end |= k.endKey.wasPressedThisFrame;
                if ((k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && shift) secondAct = true;
                else enter |= k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                esc |= k.escapeKey.wasPressedThisFrame;
                if (k.backspaceKey.wasPressedThisFrame) _typed.Append('\b');
                if (k.f2Key.wasPressedThisFrame) { if (shift) sortPrev = true; else sortNext = true; }
            }
            if (UnityEngine.InputSystem.Gamepad.current is UnityEngine.InputSystem.Gamepad pad && pad.enabled)
            {
                if (pad.dpad.up.isPressed) held = -1;
                else if (pad.dpad.down.isPressed) held = +1;
                // The Highlight style: the left stick past half tilt steps the list too, with the same repeat (the Cursor
                // style's stick moves the pointer).
                else if (PadSettings.Style == PadStyle.Highlight && PadFocus.StickDirection(pad.leftStick.ReadValue()) is Vector2Int sd && sd.y != 0)
                    held = sd.y > 0 ? -1 : +1;
                groupPrev |= ControllerSupport.WasPressed(PadAction.PagePrev);
                groupNext |= ControllerSupport.WasPressed(PadAction.PageNext);
                pageUp |= ControllerSupport.WasPressed(PadAction.Ask);
                pageDown |= ControllerSupport.WasPressed(PadAction.CheckField);
                back |= ControllerSupport.WasPressed(PadAction.Back);
                sortNext |= ControllerSupport.WasPressed(PadAction.Terms);
                secondAct |= ControllerSupport.WasPressed(PadAction.Extra);
                // A is this list's Enter while the d-pad drives (aimed with the stick, A clicks the row under the cursor).
                enter |= ControllerSupport.HighlightMode && ControllerSupport.WasPressed(PadAction.Select);
                // X on a list with a search row opens the on-screen keyboard (Highlight style, C4a).
                if (_searchShown && PadSettings.Style == PadStyle.Highlight && PadFocus.Owns && ControllerSupport.WasPressed(PadAction.RightClick)
                    && PadKeyboard.OpenText("Type to search", () => _query, q => SetQuery(q.Length > 40 ? q.Substring(0, 40) : q), 40)) return;
            }
#else
            ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.UpArrow)) groupPrev = true;
            if (ctrl && Input.GetKeyDown(KeyCode.DownArrow)) groupNext = true;
            if (!ctrl && Input.GetKey(KeyCode.UpArrow)) held = -1;
            if (!ctrl && Input.GetKey(KeyCode.DownArrow)) held = +1;
            pageUp = Input.GetKeyDown(KeyCode.PageUp);
            pageDown = Input.GetKeyDown(KeyCode.PageDown);
            home = Input.GetKeyDown(KeyCode.Home);
            end = Input.GetKeyDown(KeyCode.End);
            enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            esc = Input.GetKeyDown(KeyCode.Escape);
            if (Input.GetKeyDown(KeyCode.Backspace)) _typed.Append('\b');
            if (Input.inputString.Length > 0) _typed.Append(Input.inputString.Replace("\b", ""));
#endif
            // Typing: letters, digits and space go to the search (lists past 12 rows); Backspace edits.
            if (_typed.Length > 0)
            {
                var typed = _typed.ToString();
                _typed.Clear();
                if (_searchShown) Type(typed);
            }
            if (esc)
            {
                if (_query.Length > 0) SetQuery("");
                else Cancel();
                return;
            }
            if (back) { Cancel(); return; }
            if (enter) { ChooseCursor(); return; }
            if (secondAct) { SecondCursor(); return; }
            if (sortNext) StepSort(+1);
            if (sortPrev) StepSort(-1);
            bool keys = false;
            if (groupNext) { JumpGroup(+1); keys = true; }
            if (groupPrev) { JumpGroup(-1); keys = true; }
            if (pageDown) { Step((int)Page); keys = true; }
            if (pageUp) { Step(-(int)Page); keys = true; }
            if (home) { Step(-100000); keys = true; }
            if (end) { Step(+100000); keys = true; }
            // Up / Down (the d-pad): a step on the press, then held, 0.40 s and 10 steps/s (20/s past 1.2 s in a list of 40 or more).
            float now = Time.unscaledTime;
            if (held != _holdDir)
            {
                _holdDir = held;
                if (held != 0)
                {
                    Step(held);
                    keys = true;
                    _holdStart = now;
                    _nextRepeat = now + 0.40f;
                }
            }
            else if (held != 0 && now >= _nextRepeat)
            {
                Step(held);
                keys = true;
                float rate = Selectable().Count >= 40 && now - _holdStart >= 1.2f ? 20 : 10;
                _nextRepeat = Mathf.Max(_nextRepeat + 1f / rate, now);
            }
            if (keys) InputMode.KeysUsed(); // the gold frame shows, a resting mouse's hover doesn't move the cursor
        }

        /// <summary>The footer's hint: the keyboard's words, or the pad's while the controller is in use (written when that changes).</summary>
        private void UpdateFooter(bool force = false)
        {
            if (_footer == null) return;
            bool pad = false;
#if ENABLE_INPUT_SYSTEM
            pad = ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive;
#endif
            if (!force && pad == _footerPad && PadSettings.Style == _footerStyle) return;
            _footerPad = pad;
            _footerStyle = PadSettings.Style;
            _footer.text = pad ? PadWords() : KeyWords();
        }

        private string KeyWords() => "Enter choose" + (_spec.Second != null ? " · Shift+Enter " + _spec.Second.Value.label.ToLowerInvariant() : "") + " · Esc close"
                                     + (_searchShown ? " · type to search" : "") + (_hasSorts ? " · F2 sort" : "") + " · Tab group · PgUp/PgDn page";

        /// <summary>(P2) The footer's two wordings' widths at its full size (Small), and the room it has (layout px).</summary>
        public (float keys, float pad, float room) FooterWidths()
        {
            if (_footer == null) return (0, 0, 0);
            int size = UiTheme.Size(TextRole.Small);
            return (Ui.LineWidth(KeyWords(), _footer.font, size), Ui.LineWidth(PadWords(), _footer.font, size), _footer.rectTransform.rect.width);
        }
        private bool _footerPad;
        private PadStyle _footerStyle;

        private string PadWords() => "A  choose  ·  B  close" + (_searchShown && PadSettings.Style == PadStyle.Highlight ? "  ·  X  type" : "") + (_spec.Second != null ? "  ·  Y  " + _spec.Second.Value.label.ToLowerInvariant() : "")
                                     + "  ·  LB/RB  group  ·  LT/RT  page" + (_hasSorts ? "  ·  View  sort" : "");

        // ---- Typing -------------------------------------------------------------------------------------------------------------

        private bool _listening;

        private void ListenForText(bool on)
        {
#if ENABLE_INPUT_SYSTEM
            if (on == _listening) return;
            _listening = on;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k)) continue;
                if (on) k.onTextInput += OnText;
                else k.onTextInput -= OnText;
            }
#endif
        }

        private void OnText(char ch)
        {
            if (!IsOpen || char.IsControl(ch)) return;
            _typed.Append(ch);
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------------

        public List<string> DebugRows() => _rows.Select(r =>
        {
            if (r.Kind == Kind.Header) return $"# {r.Text} {r.Count}";
            if (r.Kind == Kind.Note) return $"- {r.Item?.Title ?? r.Text}";
            var i = r.Item!;
            var right = System.Text.RegularExpressions.Regex.Replace(i.Enabled ? i.Right : (i.Right.Length > 0 ? i.Right : i.DisabledWhy), "<.*?>", "");
            return $"{(i.Id.Length > 0 && i.Id == _spec.CurrentId ? "✓ " : "")}{(i.IsNew ? "NEW " : "")}{i.Title} · {i.Second} · {right}";
        }).ToList();

        public Vector2? RowOnScreen(string title)
        {
            var row = _rows.FirstOrDefault(r => r.Kind == Kind.Item && r.Item!.Title == title);
            if (row == null || row.Rt == null || _viewport == null) return null;
            var p = RectTransformUtility.WorldToScreenPoint(null, row.Rt.TransformPoint(row.Rt.rect.center));
            var v = ScreenRect(_viewport);
            return v.Contains(p) ? p : (Vector2?)null;
        }

        public float ScrollY => _content != null ? _content.anchoredPosition.y : -1;

        public Rect? PanelOnScreen => _panel != null ? ScreenRect(_panel) : (Rect?)null;

        public Vector2 OutsideOnScreen
        {
            get
            {
                if (_panel == null) return Vector2.zero;
                var r = ScreenRect(_panel);
                return new Vector2(Mathf.Max(4, r.xMin / 2), Mathf.Max(4, r.center.y));
            }
        }

        public float Pitch
        {
            get
            {
                var items = _rows.Where(r => r.Kind == Kind.Item).Take(2).ToList();
                return items.Count < 2 ? 0 : items[1].Top - items[0].Top;
            }
        }

        public List<Text> Texts() => _panel != null ? _panel.GetComponentsInChildren<Text>(false).ToList() : new List<Text>();

        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var a = RectTransformUtility.WorldToScreenPoint(null, c[0]);
            var b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }
    }
}
