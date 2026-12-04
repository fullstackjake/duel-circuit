using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Scorebook (JAK-57, docs/dev/CAREER-SPEC-2026-12-01.md sections 8.5 and 9.1-9.2): the Career tab (who you are, your
    /// numbers, the 14 bests) and the Accomplishments tab (the in-duel feats and the career lines). It only reads: the save's
    /// <see cref="CareerStats"/>, the campaign's <see cref="Accomplishments"/> and the rest of the save for the read-outs. It
    /// pays nothing and writes nothing (wearing a title is the Locker's). Mouse, Tab / arrows / Page Up-Down / Esc, or a
    /// controller (LB/RB switch tabs, the d-pad scrolls, B closes).
    /// </summary>
    public sealed partial class ScorebookScreen : MonoBehaviour
    {
        public const string TabCareer = "career", TabList = "accomplishments";

        // Copy (docs/dev/CAREER-COPY-2026-12-01.md), pasted as written.
        public const string FrameTitle = "Gus's Scorebook", CareerTabLabel = "Career", ListTabLabel = "Accomplishments", CloseLabel = "Close";
        public const string Footer = "Free play, replays, lessons and duels you watch don't count.";
        public const string MoreBelow = "More below";

        private CampaignState _state = null!;
        private ICardDataProvider? _cards;
        private RectTransform? _root;
        private string _tab = TabCareer;
        private string? _focusId;
        private int _openedFrame = -10, _closedFrame = -10;

        /// <summary>Esc seen this frame: the book closes in LateUpdate, so every screen under it reads that Esc while it's still covered.</summary>
        private bool _closePending;

        /// <summary>
        /// The book closed this frame or the last (Esc, Close, the pad's B through DuelController.ControllerBack): a screen under it
        /// skips this frame's Esc or Back, as the unlock cards skip the frame a card appears on.
        /// </summary>
        public bool ClosedThisFrame => Time.frameCount - _closedFrame <= 1;
        private readonly ArrowNav _nav = new ArrowNav();

        // The scrolling area of the open tab (the Career's right page, the list), and its "More below".
        private RectTransform? _viewport, _content;
        private ScrollRect? _scroll;
        private GameObject? _moreBelow;

        // Every one-line text and every wrapped text drawn (for DebugOverflow), and every figure (for checks).
        private readonly List<Text> _oneLines = new List<Text>(), _wrapped = new List<Text>();
        private readonly List<(string key, Text text)> _figures = new List<(string, Text)>();

        /// <summary>The screen closed (Close, Esc, B): whoever opened it takes over.</summary>
        public event Action? Closed;

        /// <summary>"Gus's board ›" on the Accomplishments tab: the owner opens the Bounties board (the screen stays as it is).</summary>
        public event Action? BountiesClicked;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        /// <summary>The tab showing ("career" or "accomplishments").</summary>
        public string Tab => _tab;

        public void Init(CampaignState state, ICardDataProvider cards)
        {
            _state = state;
            _cards = cards;
            if (_root == null)
            {
                _root = Ui.Overlay(transform, "Scorebook", 16);
                _root.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Opens on a tab ("career" or "accomplishments"); <paramref name="focusId"/> (an accomplishment's id) opens the list
        /// scrolled to that row, drawn in the Good colour for 1.5 s.
        /// </summary>
        public void Open(string tab = "career", string? focusId = null)
        {
            if (_root == null) return;
            _focusId = string.IsNullOrEmpty(focusId) ? null : focusId;
            _tab = _focusId != null || IsListTab(tab) ? TabList : TabCareer;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _openedFrame = Time.frameCount;
            _closePending = false;
            _savedDecks = null; // the deck files are read once an opening (ScorebookScreen.Career's "formerly")
            _nav.Used = false;
            Build();
        }

        public void Close()
        {
            _closePending = false;
            if (!IsOpen) return;
            _closedFrame = Time.frameCount;
            StopAllCoroutines();
            _root!.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private static bool IsListTab(string tab) =>
            tab != null && (tab.Equals(TabList, StringComparison.OrdinalIgnoreCase) || tab.Equals("acc", StringComparison.OrdinalIgnoreCase)
                            || tab.Equals("list", StringComparison.OrdinalIgnoreCase));

        /// <summary>The campaign's accomplishments (CampaignState loads them beside the Road).</summary>
        private Accomplishments Acc => _state?.Career ?? Accomplishments.Empty;

        /// <summary>The save shown; a blank, already back-filled record when there's no save (nothing to count yet).</summary>
        private Profile Shown => _state?.Profile ?? Blank;
        private static readonly Profile Blank = new Profile { Career = { BackfillDone = true } };

        private void SwitchTab(string tab)
        {
            if (!IsOpen) return;
            _tab = IsListTab(tab) ? TabList : TabCareer;
            _focusId = null;
            Build();
        }

        // ---- The frame ---------------------------------------------------------------------------------------------

        private void Build()
        {
            if (_root == null) return;
            StopAllCoroutines();
            for (int i = _root.childCount - 1; i >= 0; i--) DestroyImmediate(_root.GetChild(i).gameObject);
            _oneLines.Clear();
            _wrapped.Clear();
            _figures.Clear();
            _viewport = _content = null;
            _scroll = null;
            _moreBelow = null;
            _rows.Clear();
            var T = UiTheme.Current;
            // The whole screen is the book's page; the header band on top (as the Locker's frame).
            Ui.Image(Ui.Stretched("Scrim", _root, Vector2.zero, Vector2.one), T.Scrim.WithAlpha(0.88f));
            Ui.Image(Ui.Box(_root, 0, 0, 1920, 1080), T.Panel);
            Ui.Image(Ui.Box(_root, 0, 0, 1920, 90), T.PanelDeep);
            Line(_root, 40, 18, 600, 50, FrameTitle, TextRole.Title, T.Text, strong: true);
            var career = Ui.BoxButton(_root, 760, 24, 170, 44, CareerTabLabel, () => SwitchTab(TabCareer), TextRole.Label);
            career.targetGraphic.color = _tab == TabCareer ? T.TabOn : T.Button;
            var list = Ui.BoxButton(_root, 940, 24, 240, 44, ListTabLabel, () => SwitchTab(TabList), TextRole.Label);
            list.targetGraphic.color = _tab == TabList ? T.TabOn : T.Button;
            Ui.BoxButton(_root, 1740, 24, 140, 44, CloseLabel, Close, TextRole.Label);
            TopStrip(Shown);
            if (_tab == TabList) BuildList();
            else BuildCareer();
            Canvas.ForceUpdateCanvases();
            UpdateMoreBelow();
        }

        // ---- Text helpers: one line (shrink, then "…"), wrapped (shrink, then "…"), figures --------------------------

        /// <summary>
        /// A one-line text in a box: its role's size, shrunk to <paramref name="min"/> (default: the role's own) to fit, then cut
        /// with "…". Bold, italic and tabular digits go on before it's fitted, so the fit is for the face it draws in.
        /// </summary>
        private Text Line(RectTransform parent, float x, float y, float w, float h, string s, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool plain = false, TextRole? min = null, bool strong = false, bool italic = false,
            bool counter = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), "", role, color, anchor);
            if (plain) Ui.Plain(t, s);
            else { t.supportRichText = true; t.text = s; }
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (strong) Typography.Strong(t);
            if (italic) Typography.Italic(t);
            if (counter) Typography.Counter(t);
            int least = UiTheme.Size(min ?? role);
            Ui.OneLine(t, least);
            // Tabular digits draw wider than the font's own measure: one size down at a time while they don't fit.
            if (counter)
                while (t.fontSize > least && TabularDigits.PreferredWidth(t) > w) t.fontSize--;
            _oneLines.Add(t);
            return t;
        }

        /// <summary>A figure (the figure font, tabular digits) on one line.</summary>
        private Text Figure(RectTransform parent, float x, float y, float w, float h, string key, string s, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.MiddleRight)
        {
            var t = Line(parent, x, y, w, h, s, role, color, anchor, min: TextRole.Caption, counter: true);
            if (key.Length > 0) _figures.Add((key, t));
            return t;
        }

        /// <summary>A wrapped text in a box: its role's size down to <paramref name="min"/> until it fits the box's height, then cut with "…".</summary>
        private Text Wrap(RectTransform parent, float x, float y, float w, float h, string s, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft, TextRole min = TextRole.Caption, bool italic = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), s, role, color, anchor);
            t.supportRichText = true;
            if (italic) Typography.Italic(t);
            float Height(string text, int size)
            {
                var settings = t.GetGenerationSettings(new Vector2(w, 0));
                settings.resizeTextForBestFit = false;
                settings.fontSize = size;
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                return FitGen.GetPreferredHeight(text, settings) / Mathf.Max(0.01f, t.pixelsPerUnit);
            }
            int least = UiTheme.Size(min);
            for (int size = UiTheme.Size(role); size >= least; size--)
                if (Height(s, size) <= h) { t.fontSize = size; _wrapped.Add(t); return t; }
            t.fontSize = least;
            int n = s.Length;
            while (n > 1 && Height(s.Substring(0, n).TrimEnd() + "…", least) > h) n--;
            t.text = s.Substring(0, n).TrimEnd() + "…";
            _wrapped.Add(t);
            return t;
        }

        private static readonly TextGenerator FitGen = new TextGenerator();

        /// <summary>A heading in capitals (the spec's Caption headings: PLAY STYLE, RECORDS...).</summary>
        private Text Caption(RectTransform parent, float x, float y, float w, string s)
        {
            return Line(parent, x, y, w, 24, s, TextRole.Caption, UiTheme.Current.Gold, strong: true);
        }

        /// <summary>One of Gus's margin notes: italic, soft.</summary>
        private Text Margin(RectTransform parent, float x, float y, float w, float h, string s)
        {
            return h > 30 ? Wrap(parent, x, y, w, h, s, TextRole.Caption, UiTheme.Current.Quote, italic: true)
                          : Line(parent, x, y, w, h, s, TextRole.Caption, UiTheme.Current.Quote, italic: true);
        }

        internal static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

        internal static string Percent(int part, int whole) => whole <= 0 ? "0%" : $"{Mathf.RoundToInt(100f * part / whole)}%";

        /// <summary>"2026-12-03" as "3 Dec 2026" ("" when it doesn't read).</summary>
        internal static string Day(string date, bool year = true)
        {
            if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return "";
            return Day(d, year);
        }

        internal static string Day(DateTime d, bool year = true) =>
            d.ToString(year ? "d MMM yyyy" : "d MMM", CultureInfo.InvariantCulture);

        // ---- The scrolling area ---------------------------------------------------------------------------------------

        /// <summary>A scrolling area at x, y, w, h: a masked viewport, a content column (height set by the caller), a scrollbar, a bottom fade and "More below".</summary>
        private RectTransform Scroller(RectTransform parent, float x, float y, float w, float h)
        {
            var T = UiTheme.Current;
            _viewport = Ui.Box(parent, x, y, w, h);
            Ui.Image(_viewport, T.Scrim.WithAlpha(0.001f)); // catches the wheel
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = Ui.Rect("Content", _viewport);
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.offsetMin = new Vector2(0, -h);
            _content.offsetMax = new Vector2(-ScrollbarRoom, 0);
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40;
            _scroll.onValueChanged.AddListener(_ => UpdateMoreBelow());
            var bar = Ui.Box(parent, x + w - 10, y, 10, h);
            Ui.Image(bar, T.Well);
            var handle = Ui.Stretched("Handle", Ui.Stretched("Area", bar, Vector2.zero, Vector2.one), Vector2.zero, Vector2.one);
            var handleImage = Ui.Image(handle, T.Button);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            _scroll.verticalScrollbar = scrollbar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            // The bottom fade and "More below", over the content, shown while there's more under the fold.
            var fade = Ui.Box(parent, x, y + h - 36, w - ScrollbarRoom, 36);
            _moreBelow = fade.gameObject;
            for (int i = 0; i < 4; i++)
                Ui.Image(Ui.Box(fade, 0, i * 9, w - ScrollbarRoom, 9), T.Panel.WithAlpha(0.25f + 0.22f * i)).raycastTarget = false;
            Line(fade, 0, 8, w - ScrollbarRoom - 12, 26, MoreBelow, TextRole.Caption, T.TextSoft, TextAnchor.MiddleRight, strong: true);
            return _content;
        }

        private const float ScrollbarRoom = 16;

        /// <summary>Sets the content's height (the area scrolls when it's taller than the viewport) and goes to the top.</summary>
        private void ContentHeight(float height)
        {
            if (_content == null || _viewport == null) return;
            float h = Mathf.Max(height, _viewport.rect.height);
            _content.offsetMin = new Vector2(0, -h);
            _content.offsetMax = new Vector2(-ScrollbarRoom, 0);
            _content.anchoredPosition = Vector2.zero;
            if (_scroll != null) _scroll.verticalScrollbar.gameObject.SetActive(height > _viewport.rect.height + 1);
        }

        private float ScrollRoom => _content == null || _viewport == null ? 0 : Mathf.Max(0, _content.rect.height - _viewport.rect.height);

        private void ScrollTo(float y)
        {
            if (_content == null) return;
            var p = _content.anchoredPosition;
            p.y = Mathf.Clamp(y, 0, ScrollRoom);
            _content.anchoredPosition = p;
            if (_scroll != null) _scroll.velocity = Vector2.zero;
            UpdateMoreBelow();
        }

        private void ScrollBy(float pixels)
        {
            if (_content == null) return;
            ScrollTo(_content.anchoredPosition.y + pixels);
        }

        private void UpdateMoreBelow()
        {
            if (_moreBelow == null) return;
            bool more = _content != null && _content.anchoredPosition.y < ScrollRoom - 2;
            if (_moreBelow.activeSelf != more) _moreBelow.SetActive(more);
        }

        // ---- Keys and the controller --------------------------------------------------------------------------------

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedFrame || _closePending) return; // the press that opened it isn't also read here
            var probe = _viewport != null ? _viewport : _root!;
            var keys = _nav.Read(_root!, probe);
            if (!ArrowNav.InFront(_root!, probe)) return; // a story or a dialog over the book has the keys
            bool escape = false, tab = false, pageUp = false, pageDown = false, home = false, end = false;
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k)) continue;
                escape |= k.escapeKey.wasPressedThisFrame;
                tab |= k.tabKey.wasPressedThisFrame;
                pageUp |= k.pageUpKey.wasPressedThisFrame;
                pageDown |= k.pageDownKey.wasPressedThisFrame;
                home |= k.homeKey.wasPressedThisFrame;
                end |= k.endKey.wasPressedThisFrame;
            }
            // The pad's B is not read here: DuelController.ControllerBack closes the book (one closer for one press).
            bool padPrev = ControllerSupport.WasPressed(PadAction.PagePrev), padNext = ControllerSupport.WasPressed(PadAction.PageNext);
#else
            escape = Input.GetKeyDown(KeyCode.Escape);
            tab = Input.GetKeyDown(KeyCode.Tab);
            pageUp = Input.GetKeyDown(KeyCode.PageUp);
            pageDown = Input.GetKeyDown(KeyCode.PageDown);
            home = Input.GetKeyDown(KeyCode.Home);
            end = Input.GetKeyDown(KeyCode.End);
            bool padPrev = false, padNext = false;
#endif
            if (ArrowNav.TypingSomewhere()) return;
            if (escape) { _closePending = true; return; }
            if (tab || padPrev || padNext) { SwitchTab(_tab == TabCareer ? TabList : TabCareer); return; }
            float page = _viewport != null ? _viewport.rect.height * 0.9f : 600;
            if (keys.Move.y != 0)
            {
                // At the end it scrolls toward, or sideways (nothing to step): an edge (the pad's frame may go out to the tabs and Back).
                float y0 = _content != null ? _content.anchoredPosition.y : 0;
                ScrollBy(keys.Move.y * 90f);
                if (_content == null || Mathf.Abs(_content.anchoredPosition.y - y0) < 0.5f) ArrowNav.ReportEdge();
            }
            else if (keys.Move.x != 0) ArrowNav.ReportEdge();
            if (pageUp) ScrollBy(-page);
            if (pageDown) ScrollBy(page);
            if (home) ScrollTo(0);
            if (end) ScrollTo(1e6f);
        }

        /// <summary>An Esc's close, after every Update of the frame (the screens under the book saw it covered).</summary>
        private void LateUpdate()
        {
            if (_closePending) Close();
        }

        // ---- For checks ------------------------------------------------------------------------------------------------

        /// <summary>Every visible string on the screen, in drawing order.</summary>
        public string DebugText()
        {
            if (!IsOpen) return "";
            return string.Join("\n", _root!.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text)).Select(t => t.text));
        }

        /// <summary>
        /// Every text wider than its box (one-line texts: their preferred width with tabular digits against the box's width) or
        /// taller than it (wrapped texts: preferred height against the box's height). Empty when everything fits.
        /// </summary>
        public IReadOnlyList<(string text, float preferred, float width)> DebugOverflow()
        {
            var over = new List<(string, float, float)>();
            if (!IsOpen) return over;
            Canvas.ForceUpdateCanvases();
            foreach (var t in _oneLines)
            {
                if (t == null || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                float preferred = TabularDigits.PreferredWidth(t), width = t.rectTransform.rect.width;
                if (preferred > width + 1f) over.Add((t.text, preferred, width));
            }
            foreach (var t in _wrapped)
            {
                if (t == null || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                float preferred = t.preferredHeight, height = t.rectTransform.rect.height;
                if (preferred > height + 1f) over.Add((t.text, preferred, height));
            }
            return over;
        }

        /// <summary>The smallest font size of any visible text (at 1080).</summary>
        public int DebugSmallestSize =>
            !IsOpen ? 0 : _root!.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text) && !t.TryGetComponent<CardText>(out _))
                .Select(t => t.fontSize).DefaultIfEmpty(0).Min(); // a card's own face (CardText) has the card's floor, not the shell's

        /// <summary>Every figure drawn (by its key: career.&lt;key&gt;, best.&lt;key&gt;, record.&lt;what&gt;, read.&lt;what&gt;) and its text.</summary>
        public IReadOnlyList<(string key, string text)> DebugFigures =>
            _figures.Where(f => f.text != null).Select(f => (f.key, f.text.text)).ToList();

        /// <summary>The scrolling area: how far it's scrolled and how far it can go.</summary>
        public (float at, float room) DebugScroll
        {
            get
            {
                Canvas.ForceUpdateCanvases();
                return (_content == null ? 0 : _content.anchoredPosition.y, ScrollRoom);
            }
        }

        /// <summary>Whether "More below" shows.</summary>
        public bool DebugMoreBelow => _moreBelow != null && _moreBelow.activeSelf;

        public void DebugSwitchTab(string tab) => SwitchTab(tab);
    }
}
