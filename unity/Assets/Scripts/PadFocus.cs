using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>How the Highlight style treats a screen: the pointer (a screen it doesn't cover yet), the frame, or the frame
    /// with the gold diamond marker (the duel board, card grids).</summary>
    /// <remarks>
    /// <see cref="Own"/>: the screen draws its own highlight and reads the pad itself (a Picker, a story); A is its Enter
    /// (<see cref="ControllerSupport.HighlightMode"/>) and no frame is drawn. <see cref="List"/>: an ArrowNav screen; its
    /// highlight takes the d-pad (and the stick, through <see cref="ArrowNav.Inject"/>) until a move hits the list's edge,
    /// then the frame goes out to the buttons around it, and back in when a move leads into the list again.
    /// </remarks>
    public enum PadKind { Pointer, Frame, FrameMarker, Own, List }

    /// <summary>The screen in front, as <see cref="PadFocus.Resolve"/> names it: an id (focus memory), its kind and its root.</summary>
    public readonly struct PadScreen
    {
        public readonly string Id;
        public readonly PadKind Kind;
        public readonly RectTransform? Root;

        public PadScreen(string id, PadKind kind, RectTransform? root)
        {
            Id = id;
            Kind = root == null ? PadKind.Pointer : kind;
            Root = root;
        }

        public static PadScreen Pointer(string id) => new PadScreen(id, PadKind.Pointer, null);
    }

    /// <summary>
    /// A part of a screen the focus moves inside first (a list, a row of buttons, a grid). Its items are listed by the screen
    /// (<see cref="Items"/>, each with a stable key) or found inside <see cref="Area"/> (the clickable things there).
    /// </summary>
    public sealed class PadZone
    {
        public string Id = "";
        public RectTransform Area = null!;
        /// <summary>The items with their keys (they may be scrolled out of view: the focus scrolls them in); null: found in Area.</summary>
        public Func<IReadOnlyList<(string key, RectTransform rt)>>? Items;
        /// <summary>The zone the focus goes to past this zone's edge that way (its id), before a search of the whole screen.</summary>
        public string? Up, Down, Left, Right;
        /// <summary>A fresh press past an edge goes round to the other end (only with 8 items or fewer; never while held).</summary>
        public bool Wrap;
        /// <summary>The start item's key (null: none).</summary>
        public Func<string?>? Start;
        /// <summary>Which items may have the focus now (a selection's legal targets); null: all.</summary>
        public Func<RectTransform, bool>? CanFocus;
        /// <summary>The part of an item the pointer rests on and A clicks (a row's value button); null or a null result: the item.</summary>
        public Func<RectTransform, RectTransform?>? ClickTarget;
        /// <summary>The start item as an object (a found item has no key the screen knows): used before <see cref="Start"/>.</summary>
        public Func<RectTransform?>? StartAt;
        /// <summary>The gold diamond with the frame in this zone (a card grid among menus); null: as the screen's kind says.</summary>
        public bool? Marker;
        /// <summary>
        /// A layer whose things may cover this zone's items without hiding them from the focus (the duel board's cards: one
        /// passing over another as it moves, a lifted hand card); null: anything on top at an item's centre covers it.
        /// </summary>
        public RectTransform? CoverLayer;
    }

    /// <summary>
    /// A screen with a focus model of its own (the duel board, the deck editor, Settings' value steps): it gets each move and
    /// button first, and its <see cref="PadLegend"/> is the hint line. Directions: x -1 left / +1 right, y +1 up / -1 down.
    /// </summary>
    public interface IPadScreen
    {
        RectTransform Owner { get; }
        /// <summary>A move (a fresh press, or a held one's repeat). True: handled, the frame doesn't move.</summary>
        bool PadMove(Vector2Int dir, bool repeat);
        /// <summary>A button pressed. True: handled (nothing else acts on it; Select and Right-click don't click).</summary>
        bool PadButton(PadAction action);
        string? PadLegend { get; }
    }

    /// <summary>A screen DuelController's list does not name: it names itself when open and in front (C4c).</summary>
    public interface IPadSource
    {
        /// <summary>The screen while it is open and its root is in front (PadFocus.InFront), else null. No allocation.</summary>
        PadScreen? PadScreenNow();
    }

#if ENABLE_INPUT_SYSTEM
    /// <summary>
    /// The Highlight controller style (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.2, E.3, E.6): one focused item at a
    /// time, moved item to item by the d-pad or the left stick, framed in gold. A is a left click on the focused item and X a
    /// right click, through <see cref="ControllerSupport"/>'s virtual mouse parked at its centre, so every hover and click path
    /// runs unchanged. In the Cursor style, and on a screen the style doesn't cover (<see cref="PadKind.Pointer"/>), it does
    /// nothing: the pointer works there as before.
    /// Runs before the screens and the EventSystem (which runs at -1000): on a frame the pad is used it stops the UI's own
    /// navigation, and while it drives it clears the UI's selection, so the bottom button never also presses a selected
    /// button; and it sees only things drawn at least once (a graphic made earlier this frame can't be hit by a raycast yet).
    /// </summary>
    [DefaultExecutionOrder(-2000)]
    public sealed partial class PadFocus : MonoBehaviour
    {
        public const float StickTilt = 0.5f, StickRest = 0.15f;
        /// <summary>The stick counts as a direction only when one axis is at least this many times the other (about 34 degrees
        /// either side of an axis): a near-diagonal push is no direction at all.</summary>
        public const float StickDominance = 1.5f;

        /// <summary>A stick's direction past half tilt, by the axis that clearly leads (zero: none, or too near a diagonal).</summary>
        public static Vector2Int StickDirection(Vector2 stick)
        {
            if (stick.magnitude <= StickTilt) return Vector2Int.zero;
            float ax = Mathf.Abs(stick.x), ay = Mathf.Abs(stick.y);
            if (ax >= StickDominance * ay) return stick.x > 0 ? Vector2Int.right : Vector2Int.left;
            if (ay >= StickDominance * ax) return stick.y > 0 ? Vector2Int.up : Vector2Int.down;
            return Vector2Int.zero;
        }

        // For checks: each of the guards that hold a behaviour twice, switched off one at a time (never off in play).
        internal static bool DebugNoBlockNav, DebugNoClearSelection, DebugNoEnterBlock, DebugNoCaptureGuard, DebugNoSettingsGate, DebugNoTypingKeep;
        public const float RepeatDelay = 0.40f, RepeatStep = 0.10f, FastAfter = 1.2f, FastStep = 0.05f;
        public const int LongList = 40, WrapMax = 8;
        /// <summary>
        /// The frame's width, reference pixels: the white double frame (<see cref="FocusMark"/>, JAK-97), five 2 px bands, dark
        /// outside and inside so the white lines read on every surface, gold items included. Gold means "you can act".
        /// </summary>
        public const float Border = FocusMark.Total;
        // For checks (`-padmutant`): the frame drawn the old gold way; the white lines hidden (rendered, not as set); the diamond white.
        // (DebugNoEdge: the outer dark edge clear.)
        internal static bool DebugGoldFrame, DebugNoLines, DebugWhiteDiamond, DebugNoEdge;
        public const float MarkerSlide = 0.08f, PulseSeconds = 1.2f;

        /// <summary>Names the screen in front (DuelController.Pad); null: every screen uses the pointer.</summary>
        public static Func<PadScreen>? Resolve { get; set; }

        private static PadFocus? _instance;
        private static readonly Dictionary<RectTransform, PadZone[]> ZonesOf = new Dictionary<RectTransform, PadZone[]>();
        private static readonly List<IPadScreen> Screens = new List<IPadScreen>();

        // ---- The public face ----------------------------------------------------------------------------------------

        /// <summary>The Highlight style covers the screen in front (the pointer stays hidden there).</summary>
        public static bool Owns => _instance != null && PadSettings.Style == PadStyle.Highlight && _instance.FrontScreen.Kind != PadKind.Pointer;

        /// <summary>The frame is up: the Highlight style drives the screen in front with the pad.</summary>
        public static bool Driving => Owns && _instance!._engaged;

        /// <summary>The focused item (null: none, or not driving).</summary>
        public static RectTransform? Current => Driving && _instance!._current != null ? _instance._current : null;

        /// <summary>The root of the screen the Highlight style covers in front now (null: none, or the pointer is used).</summary>
        public static RectTransform? FrontRoot => Owns ? _instance!.FrontScreen.Root : null;

        /// <summary>
        /// The focus goes to a thing now if it's one of the screen's items this frame (true), else nothing changes (false): a
        /// screen's own moves (IPadScreen.PadMove) use it, so a move never lands on what the screen leaves out.
        /// </summary>
        public static bool FocusIfItem(RectTransform target)
        {
            if (_instance == null || target == null || !Driving) return false;
            _instance.BuildItems();
            int at = _instance.IndexOf(target);
            if (at < 0) return false;
            _instance._pendingTarget = null;
            _instance.FocusItem(at, animate: true);
            _instance._moves++;
            return true;
        }

        /// <summary>Whether a thing is one of the screen's items this frame (listed, allowed, not covered).</summary>
        public static bool IsItem(RectTransform target)
        {
            if (_instance == null || target == null || !Owns) return false;
            _instance.BuildItems();
            return _instance.IndexOf(target) >= 0;
        }

        /// <summary>The screen's zones (replacing any it had). Unregistered screens use the clickable things they hold.</summary>
        public static void Zones(RectTransform owner, params PadZone[] zones)
        {
            if (owner == null) return;
            ZonesOf[owner] = zones ?? Array.Empty<PadZone>();
        }

        public static void Clear(RectTransform owner)
        {
            // (A destroyed owner too: Unity's null, not C#'s, so its entry goes.)
            if (!ReferenceEquals(owner, null)) ZonesOf.Remove(owner);
        }

        // ---- Sources (C4c, E.10.3): screens that name themselves --------------------------------------------------------

        private static readonly List<IPadSource> SourceList = new List<IPadSource>();

        /// <summary>A screen that names itself while open and in front: once, at the screen's Init; asked in the order added.</summary>
        public static void AddSource(IPadSource source)
        {
            if (source != null && !SourceList.Contains(source)) SourceList.Add(source);
        }

        public static void RemoveSource(IPadSource source) => SourceList.Remove(source);

        /// <summary>The sources, in the order added (the resolver asks them after the menu, before the deck editor).</summary>
        internal static IReadOnlyList<IPadSource> Sources => SourceList;

        private static readonly List<RaycastResult> FrontHits = new List<RaycastResult>();
        private static PointerEventData? _frontProbe;

        /// <summary>The topmost thing at the root's centre is the root's own (what the resolver's PadFront asks). No allocation.</summary>
        public static bool InFront(RectTransform root)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return false;
            var top = TopAt(CenterOf(root));
            return top != null && top.IsChildOf(root);
        }

        /// <summary>The topmost thing the pointer would hit at a screen point (null: nothing). No allocation.</summary>
        internal static Transform? TopAt(Vector2 point)
        {
            var events = EventSystem.current;
            if (events == null) return null;
            FrontHits.Clear();
            if (_frontProbe == null || _frontProbe.currentInputModule != events.currentInputModule) _frontProbe = new PointerEventData(events);
            _frontProbe.position = point;
            events.RaycastAll(_frontProbe, FrontHits);
            return FrontHits.Count > 0 ? FrontHits[0].gameObject.transform : null;
        }

        /// <summary>
        /// For checks (`-padmutant x:&lt;name&gt;`, -padcheck's Core rows): the one Core behaviour switched off ("" none): x:nosources,
        /// x:editorwall, x:nopanel, x:noframes, x:arrowpad, x:nostop, x:ownstick, x:alloc. Set and cleared by those rows only.
        /// </summary>
        internal static string DebugPadMutant = "";

        /// <summary>For checks: the screen in front named afresh now (as the next frame would), not this frame's cached one.</summary>
        internal static PadScreen DebugResolveNow()
        {
            if (_instance == null) return PadScreen.Pointer("");
            _instance._screenFrame = -1;
            return _instance.FrontScreen;
        }

        public static void Register(IPadScreen screen)
        {
            if (!Screens.Contains(screen)) Screens.Add(screen);
        }

        public static void Unregister(IPadScreen screen) => Screens.Remove(screen);

        /// <summary>
        /// Puts the focus on a thing: now when it's one of the screen's items, else as soon as it becomes one (within about a
        /// second: a button drawn this frame, or uncovered when a moment over it ends).
        /// </summary>
        public static void FocusOn(RectTransform target)
        {
            // (The Cursor style: nothing at all.)
            if (_instance == null || target == null || PadSettings.Style != PadStyle.Highlight) return;
            ClickTargets.Invalidate();
            _instance._itemsFrame = -1;
            _instance.BuildItems();
            var at = _instance.IndexOf(target);
            if (at >= 0) { _instance.FocusItem(at, animate: true); _instance._pendingTarget = null; }
            else { _instance._pendingTarget = target; _instance._pendingUntil = Time.unscaledTime + 1.0f; }
        }

        /// <summary>The focus goes to the item with this key on the screen under <paramref name="owner"/> (now, or when it's next in front).</summary>
        public static void FocusKey(RectTransform owner, string key)
        {
            if (_instance == null || owner == null) return;
            _instance._pendingKeys[owner] = key;
        }

        /// <summary>The hint line on a screen the style covers.</summary>
        public static string LegendText => _instance?.ScreenModel?.PadLegend ?? ControllerBindings.HighlightLegend();

        /// <summary>Where the virtual mouse rests (the focused item's click point, screen pixels); null when not driving.</summary>
        public static Vector2? ParkPoint => Driving && _instance!._current != null && _instance.FrameShown ? _instance.ClickPoint() : (Vector2?)null;

        /// <summary>
        /// The screen in front reads the pad itself now (a Picker, a story, an ArrowNav list's highlight): A is its Enter
        /// (ControllerSupport.HighlightMode), the virtual mouse doesn't click.
        /// </summary>
        public static bool ScreenReadsPad => Driving && (_instance!.FrontScreen.Kind == PadKind.Own || (_instance.FrontScreen.Kind == PadKind.List && !_instance._listOut));

        /// <summary>The select button's press is not a click (it only brought the frame back, or the screen took it): until it's let go.</summary>
        public static bool SelectBlocked => _instance != null && _instance._selectBlocked;
        public static bool RightBlocked => _instance != null && _instance._rightBlocked;

        /// <summary>A screen (<see cref="IPadScreen"/>) took this button this frame: nothing else acts on it.</summary>
        public static bool Consumed(PadAction action) => _instance != null && _instance._consumedFrame == Time.frameCount && _instance._consumed.Contains(action);

        /// <summary>
        /// The Switch style button: Cursor to Highlight puts the frame on the thing nearest the pointer (<paramref name="pointer"/>,
        /// screen pixels); Highlight to Cursor leaves the pointer where the focus was (it rested there).
        /// </summary>
        public static void SwitchStyle(Vector2 pointer)
        {
            PadSettings.ToggleStyle();
            if (_instance == null) return;
            if (PadSettings.Style == PadStyle.Highlight)
            {
                _instance._engageNear = pointer;
                _instance._engaged = true;
                _instance._stickRested = false;
                _instance._selectBlocked = _instance._rightBlocked = true;
            }
            else _instance.Disengage();
        }

        // ---- Checks ----------------------------------------------------------------------------------------------

        /// <summary>The focused item's stable key (empty: none, or not driving).</summary>
        public static string CurrentKey => Driving && _instance!._current != null ? _instance._currentKey ?? "" : "";

        /// <summary>For checks: the item it keeps, its frame shown or not ("" when none).</summary>
        public static string DebugKeptKey => _instance != null && _instance._current != null ? _instance._currentKey ?? "" : "";
        public static string DebugCurrentKey => Driving && _instance!._current != null ? _instance._currentKey ?? "" : "";
        public static string DebugScreenId => _instance?.FrontScreen.Id ?? "";
        public static PadKind DebugScreenKind => _instance?.FrontScreen.Kind ?? PadKind.Pointer;
        /// <summary>The frame as drawn (screen pixels), null when hidden.</summary>
        public static Rect? DebugFrameRect => _instance != null && _instance._frame != null && _instance._frame.gameObject.activeInHierarchy ? ScreenRect(_instance._frame) : (Rect?)null;
        /// <summary>The marker's centre as drawn (screen pixels), null when hidden.</summary>
        public static Vector2? DebugMarkerCenter => _instance != null && _instance._marker != null && _instance._marker.gameObject.activeInHierarchy
            ? (Vector2)RectTransformUtility.WorldToScreenPoint(null, _instance._marker.position) : (Vector2?)null;
        /// <summary>The focused item's rect (screen pixels), null when none.</summary>
        public static Rect? DebugItemRect => Current is RectTransform rt ? ScreenRect(rt) : (Rect?)null;
        /// <summary>Moves the focus made (a count for the repeat rows), and when the held direction went down.</summary>
        public static int DebugMoves => _instance?._moves ?? 0;
        public static float DebugHoldStart => _instance?._holdStart ?? 0;
        /// <summary>The frame's white lines' alpha now (the pulse; the dark bands never pulse).</summary>
        public static float DebugFrameAlpha => _instance != null && _instance._linesGroup != null ? _instance._linesGroup.alpha : 0;
        /// <summary>The frame's bands as built, outside in (<see cref="FocusMark.Read"/>); empty before the frame was first drawn.</summary>
        public static IReadOnlyList<(string name, float outset, float width, Color color)> DebugFrameBands => FocusMark.Read(_instance?._frame);
        /// <summary>The marker's colours as set: its inner square and its edge (null before the frame was first drawn).</summary>
        public static (Color inner, Color edge)? DebugMarkerColors
        {
            get
            {
                var m = _instance?._marker;
                if (m == null) return null;
                var edge = m.GetComponent<Image>();
                var inner = m.Find("Inner")?.GetComponent<Image>();
                return edge != null && inner != null ? (inner.color, edge.color) : ((Color, Color)?)null;
            }
        }
        /// <summary>The keys of the items the focus could go to now.</summary>
        public static List<string> DebugKeys()
        {
            var keys = new List<string>();
            if (_instance == null) return keys;
            _instance.BuildItems();
            foreach (var item in _instance._items) keys.Add(item.Key);
            return keys;
        }
        /// <summary>For checks: the items the focus could go to now, with their objects.</summary>
        public static List<(string key, RectTransform rt)> DebugItems()
        {
            var items = new List<(string, RectTransform)>();
            if (_instance == null) return items;
            ClickTargets.Invalidate();
            _instance._itemsFrame = -1;
            _instance.BuildItems();
            foreach (var item in _instance._items) items.Add((item.Key, item.Rt));
            return items;
        }

        /// <summary>For checks: the items are listed afresh on the next look (as on a new frame), the click targets too.</summary>
        public static void DebugForgetItems()
        {
            ClickTargets.Invalidate();
            if (_instance != null) _instance._itemsFrame = -1;
        }

        /// <summary>For checks: an ArrowNav screen's frame out on the buttons around its list (as an edge would send it).</summary>
        public static void DebugGoOut()
        {
            if (_instance != null) _instance._listOut = true;
        }

        /// <summary>For checks: an ArrowNav screen's list has the pad again (the frame back in).</summary>
        public static void DebugGoIn()
        {
            if (_instance == null) return;
            _instance._listOut = false;
            _instance._current = null;
        }

        /// <summary>For checks: start fresh (no memory, not driving).</summary>
        public static void DebugReset()
        {
            if (_instance == null) return;
            _instance._memory.Clear();
            _instance._cover.Clear();
            _instance._pendingKeys.Clear();
            _instance._current = null;
            _instance._currentKey = null;
            _instance._screenId = "";
            _instance._hasMouse = false;
            _instance._memoryAt.Clear();
            _instance._pendingTarget = null;
            _instance._listOut = false;
            _instance.Disengage();
        }

        // ---- State ----------------------------------------------------------------------------------------------

        private struct Item
        {
            public string Key;
            public RectTransform Rt;
            public PadZone? Zone;
            public Vector2 Center;
            /// <summary>Its centre is on screen and in its scroll view's window (a listed row may be scrolled out of view).</summary>
            public bool Shown;
        }

        private readonly List<Item> _items = new List<Item>();
        private static readonly List<Item> ZoneItems = new List<Item>();
        private int _itemsFrame = -1;
        private PadScreen _screen;
        private int _screenFrame = -1;
        private string _screenId = "";
        private RectTransform? _current;
        private string? _currentKey;
        private PadZone? _currentZone;
        private Vector2 _lastCenter;
        private bool _hasLast;
        private readonly Dictionary<string, string> _memory = new Dictionary<string, string>();
        private readonly Dictionary<string, Vector2> _memoryAt = new Dictionary<string, Vector2>();
        private RectTransform? _pendingTarget;
        private float _pendingUntil;
        /// <summary>The UI's selection the pad cleared (a screen's primary, selected for the keyboard): given back when the pad lets go.</summary>
        private GameObject? _clearedSelection;
        /// <summary>The frame a screen came in front: a button held from the one before is no press here.</summary>
        private int _enteredFrame = -10;
        /// <summary>An ArrowNav screen's frame is out on the buttons around its list (the list doesn't read the pad).</summary>
        private bool _listOut;
        /// <summary>The last frame a held direction's repeat was handed to an ArrowNav list (its edge is no way out).</summary>
        private int _repeatFrame = -10;

        /// <summary>The frame is this screen's highlight (not a Picker's or a story's, nor an ArrowNav list's own).</summary>
        private bool FrameShown => FrontScreen.Kind != PadKind.Own && !(FrontScreen.Kind == PadKind.List && !_listOut);
        private readonly Dictionary<RectTransform, string> _pendingKeys = new Dictionary<RectTransform, string>();
        /// <summary>The keys of items a modal covered, newest last: the focus goes back to them when it closes.</summary>
        private readonly List<string> _cover = new List<string>();
        private bool _engaged;
        private Vector2? _engageNear;
        private bool _stickRested;
        private Vector2Int _holdDir;
        private float _holdStart, _nextRepeat;
        private int _moves;
        private bool _selectBlocked, _rightBlocked;
        private readonly HashSet<PadAction> _consumed = new HashSet<PadAction>();
        private int _consumedFrame = -1;
        private bool _navBlocked;
        private Vector2 _mouseAt;
        private bool _hasMouse;
        private static readonly PadZone Rest = new PadZone { Id = "" };
        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        // The frame and the marker, on the controller canvas.
        private RectTransform? _frame, _marker;
        private CanvasGroup? _frameGroup, _linesGroup;
        private Vector2 _markerFrom, _markerTo;
        private float _markerStart = -10;
        private bool _markerPlaced;

        private PadScreen FrontScreen
        {
            get
            {
                if (_screenFrame == Time.frameCount) return _screen;
                _screenFrame = Time.frameCount;
                PadScreen s;
                // The on-screen keyboard (C4a) is a frame screen of its own over whatever opened it.
                if (PadKeyboard.Current is PadKeyboard keyboard && keyboard.Root != null) s = new PadScreen("keyboard", PadKind.Frame, keyboard.Root);
                else
                try { s = Resolve?.Invoke() ?? PadScreen.Pointer(""); }
                catch (Exception e) { Debug.LogWarning($"PadFocus: the screen resolver failed ({e.Message}); the pointer is used"); s = PadScreen.Pointer(""); }
                _screen = s;
                return s;
            }
        }

        private IPadScreen? ScreenModel
        {
            get
            {
                var root = FrontScreen.Root;
                if (root == null) return null;
                foreach (var s in Screens)
                    if (s != null && s.Owner == root) return s;
                return null;
            }
        }

        private void Awake() => _instance = this;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Disengage()
        {
            _engaged = false;
            _holdDir = Vector2Int.zero;
            _stickRested = false;
            _engageNear = null;
            _current = null; // (its key is kept: the next press brings the frame back on it)
            // The keyboard's Enter presses what the screen had selected for it, as before the pad was used.
            var events = EventSystem.current;
            if (_clearedSelection != null && _clearedSelection.activeInHierarchy && events != null && events.currentSelectedGameObject == null)
                events.SetSelectedGameObject(_clearedSelection);
            _clearedSelection = null;
        }

        // ---- Each frame ----------------------------------------------------------------------------------------------

        private static readonly System.Diagnostics.Stopwatch Cost = new System.Diagnostics.Stopwatch();
        /// <summary>For checks: the longest PadFocus.Update (ms) and the total and count since the last reset.</summary>
        public static double DebugMaxCostMs, DebugTotalCostMs;
        public static int DebugCostFrames;
        public static void DebugResetCost() { DebugMaxCostMs = DebugTotalCostMs = 0; DebugCostFrames = 0; }

        private void Update()
        {
            if (DuelController.HoldUntilLaunched("PadFocus.Update")) return; // JAK-197: not while DuelController.Start is still building the game
            if (!DuelController.InputOpen) return; // nor while the loading screen fades, nor before every button was let go once
            Cost.Restart();
            UpdateFocus();
            double ms = Cost.Elapsed.TotalMilliseconds;
            DebugTotalCostMs += ms;
            DebugCostFrames++;
            if (ms > DebugMaxCostMs) DebugMaxCostMs = ms;
        }

        private void UpdateFocus()
        {
            // Cursor style: nothing at all.
            if (PadSettings.Style != PadStyle.Highlight)
            {
                if (_navBlocked) UnblockNav();
                _engaged = false;
                _current = null;
                KeyFrame.SetSuppressed(false);
                return;
            }
            var screen = FrontScreen;
            bool own = screen.Kind == PadKind.Own, list = screen.Kind == PadKind.List;
            // Out on the buttons around an ArrowNav list: its own highlight hides and doesn't read the pad.
            KeyFrame.SetSuppressed(list && _engaged && _listOut);
            if (list && _engaged && _listOut) ArrowNav.SuspendPad(Time.frameCount);
            if (screen.Kind == PadKind.Pointer)
            {
                if (_navBlocked) UnblockNav();
                _engageNear = null;
                // Leaving a covered screen remembers its item; the pointer works here as in the Cursor style.
                if (_screenId.Length > 0) LeaveScreen();
                return;
            }
            if (screen.Id != _screenId) EnterScreen(screen);

            var pad = Gamepad.current;
            if (pad != null && !pad.enabled) pad = null;
            if (ControllerBindings.Capturing != null && !DebugNoCaptureGuard) pad = null; // Settings is waiting for a button to bind: it's not ours
            // The pad gone (unplugged, switched off with the window in the background): the frame goes and the mouse's pointer shows.
            if (pad == null && _engaged && ControllerBindings.Capturing == null) Disengage();

            WatchMouseAndKeys();

            // A button held from the screen before (the A that chose in a Picker, the Enter-like press that opened this one) is
            // no press here: no click on its release.
            if (pad != null && _enteredFrame == Time.frameCount && !DebugNoEnterBlock)
            {
                _selectBlocked |= ButtonHeld(pad, PadAction.Select);
                _rightBlocked |= ButtonHeld(pad, PadAction.RightClick);
            }

            // Release the select / right-click blocks once let go.
            if (pad == null || !ButtonHeld(pad, PadAction.Select)) _selectBlocked = false;
            if (pad == null || !ButtonHeld(pad, PadAction.RightClick)) _rightBlocked = false;

            bool padUsed = pad != null && PadUsedThisFrame(pad, _engaged);
            // The UI's own navigation doesn't see a frame the pad is used (its Submit would press a selected button, its
            // Navigate move a hidden selection).
            if (padUsed && !DebugNoBlockNav) BlockNav();
            else if (_navBlocked) UnblockNav();

            if (_engageNear is Vector2 near)
            {
                _engageNear = null;
                BuildItems();
                int at = Nearest(near);
                if (at >= 0) FocusItem(at, animate: false);
            }

            if (pad == null)
            {
                Validate();
                return;
            }

            var stick = pad.leftStick.ReadValue();
            if (stick.magnitude <= StickRest) _stickRested = true;
            var dir = HeldDirection(pad, stick);
            bool freshDpad = pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;

            if (!_engaged)
            {
                bool wake = (dir != Vector2Int.zero && (freshDpad || dir != _holdDir)) || ButtonPressed(pad, PadAction.Select);
                bool other = !wake && AnyButtonPressed(pad);
                // X waking the frame right-clicks nothing yet (the item wasn't shown framed).
                if ((wake || other) && !own && !list) _rightBlocked |= ButtonHeld(pad, PadAction.RightClick);
                if ((wake || other) && (own || list))
                {
                    // A screen that reads the pad itself: the press is its own, as before (an ArrowNav list's first press shows
                    // its highlight); from now on the pad drives it.
                    _engaged = true;
                    _listOut = false;
                    AnchorMice();
                    _holdDir = dir;
                    _holdStart = Time.unscaledTime;
                    _nextRepeat = dir != Vector2Int.zero ? Time.unscaledTime + RepeatDelay : float.MaxValue;
                }
                else if (wake || other)
                {
                    Engage();
                    // The press that brings the frame back only does that: no move, no click (until it's let go).
                    if (wake)
                    {
                        _selectBlocked |= ButtonPressed(pad, PadAction.Select) || ButtonHeld(pad, PadAction.Select);
                        _holdDir = dir;
                        _holdStart = Time.unscaledTime;
                        _nextRepeat = float.MaxValue; // a held direction waits to be let go
                        Validate();
                        return;
                    }
                }
                else
                {
                    _holdDir = dir;
                    return;
                }
            }

            ControllerSupport.SetHighlightMode(ScreenReadsPad);
            var model = ScreenModel;
            ScrollByStick(pad);
            if (own) { OwnStick(model, stick); Buttons(pad, model); return; }
            if (list && !_listOut) { ListUpdate(pad, dir, freshDpad); Buttons(pad, model); return; }

            ClearSelection();
            Validate();

            // Moves: a fresh press, then the held repeat.
            float now = Time.unscaledTime;
            if (dir != _holdDir || (freshDpad && dir != Vector2Int.zero))
            {
                _holdDir = dir;
                if (dir != Vector2Int.zero)
                {
                    _holdStart = now;
                    _nextRepeat = now + RepeatDelay;
                    Step(model, dir, repeat: false);
                }
            }
            else if (dir != Vector2Int.zero)
            {
                if (now >= _nextRepeat)
                {
                    // One step a frame (the items are found once a frame); a frame long enough to owe more skips them.
                    Step(model, dir, repeat: true);
                    int guard = 0;
                    while (now >= _nextRepeat && guard++ < 64)
                    {
                        bool fast = ZoneCount(_currentZone) >= LongList && _nextRepeat - _holdStart >= FastAfter - 0.0001f;
                        _nextRepeat += fast ? FastStep : RepeatStep;
                    }
                }
            }

            Buttons(pad, model);
        }

        private Vector2Int _ownStickDir;
        private float _ownStickNext;
        /// <summary>A stick held from the screen before: no move here until it rests.</summary>
        private bool _ownStickWait;

        /// <summary>
        /// An Own screen (C4c change 6): the left stick's direction, never the d-pad's (the screen reads that itself), with the
        /// usual hold repeat, to its model's PadMove. A story ignores it; a Picker has no model (it reads the stick itself).
        /// </summary>
        private void OwnStick(IPadScreen? model, Vector2 stick)
        {
            var dir = _stickRested && DebugPadMutant != "x:ownstick" ? StickDirection(stick) : Vector2Int.zero;
            if (_ownStickWait)
            {
                if (dir == Vector2Int.zero) _ownStickWait = false;
                _ownStickDir = Vector2Int.zero;
                return;
            }
            float now = Time.unscaledTime;
            if (dir != _ownStickDir)
            {
                _ownStickDir = dir;
                if (dir == Vector2Int.zero) return;
                _ownStickNext = now + RepeatDelay;
                model?.PadMove(dir, false);
                return;
            }
            if (dir == Vector2Int.zero || now < _ownStickNext) return;
            model?.PadMove(dir, true);
            _ownStickNext += RepeatStep;
            if (_ownStickNext < now) _ownStickNext = now + RepeatStep;
        }

        /// <summary>The buttons pressed this frame, to the screen's model first (a button it takes acts nowhere else).</summary>
        private void Buttons(Gamepad pad, IPadScreen? model)
        {
            // A on a framed text field opens the on-screen keyboard (C4a): no click, no UI submit, nothing else acts on it.
            if (!_selectBlocked && !PadKeyboard.IsOpen && ButtonPressed(pad, PadAction.Select) && _current != null
                && _current.TryGetComponent<InputField>(out var typingField) && PadKeyboard.OpenField(typingField))
            {
                if (_consumedFrame != Time.frameCount) { _consumed.Clear(); _consumedFrame = Time.frameCount; }
                _consumed.Add(PadAction.Select);
                _selectBlocked = true;
                return;
            }
            if (model != null)
            {
                foreach (var action in ScreenButtons)
                {
                    if (!ButtonPressed(pad, action) || !model.PadButton(action)) continue;
                    if (_consumedFrame != Time.frameCount) { _consumed.Clear(); _consumedFrame = Time.frameCount; }
                    _consumed.Add(action);
                    if (action == PadAction.Select) _selectBlocked = true;
                    if (action == PadAction.RightClick) _rightBlocked = true;
                }
            }
            if (ButtonPressed(pad, PadAction.Select) || ButtonPressed(pad, PadAction.RightClick)) ClickTargets.Invalidate();
        }

        /// <summary>Every button a screen may want first (Ask and Check field too: a screen may jump with LT / RT); false lets the default run.</summary>
        private static readonly PadAction[] ScreenButtons =
        {
            PadAction.Select, PadAction.RightClick, PadAction.Back, PadAction.Extra, PadAction.PagePrev, PadAction.PageNext, PadAction.Pause, PadAction.Terms,
            PadAction.Ask, PadAction.CheckField, PadAction.Reader,
        };

        private void LateUpdate()
        {
            if (DuelController.HoldUntilLaunched("PadFocus.LateUpdate")) return; // JAK-197: not while DuelController.Start is still building the game
            Draw();
        }

        private void EnterScreen(PadScreen screen)
        {
            if (_screenId.Length > 0) LeaveScreen();
            _screenId = screen.Id;
            _current = null;
            _currentZone = null;
            _cover.Clear();
            _hasLast = _memoryAt.TryGetValue(screen.Id, out _lastCenter);
            _markerPlaced = false;
            _listOut = false;
            _clearedSelection = null;
            _enteredFrame = Time.frameCount;
            _ownStickWait = true;
            _emptyUntil = 0;
            _shownAt = -10; // (the last screen's frame isn't held over this one)
            _currentKey = screen.Root != null && _pendingKeys.TryGetValue(screen.Root, out var pending) ? pending
                : _memory.TryGetValue(screen.Id, out var remembered) ? remembered : null;
            if (screen.Root != null) _pendingKeys.Remove(screen.Root);
            _itemsFrame = -1;
        }

        private void LeaveScreen()
        {
            if (_currentKey != null && _screenId.Length > 0) _memory[_screenId] = _currentKey;
            if (_hasLast && _screenId.Length > 0) _memoryAt[_screenId] = _lastCenter;
            _screenId = "";
            _current = null;
            _currentZone = null;
            _cover.Clear();
            _shownAt = -10;
        }

        private static void AnchorMice() => MouseWatch.Rearm();

        private void Engage()
        {
            _engaged = true;
            _listOut = false;
            AnchorMice();
            // Back on the item it was on, if that's still there; else the one nearest the mouse; else the start.
            BuildItems();
            if (_current != null && IndexOf(_current) is int kept && kept >= 0)
            {
                if (_items[kept].Shown) return;
                // Kept unseen with no controller there, and its list has scrolled on: the item nearest the mouse, as below.
                int near = _hasMouse ? Nearest(_mouseAt) : -1;
                FocusItem(near >= 0 ? near : kept, animate: false);
                return;
            }
            if (_currentKey != null && IndexOfKey(_currentKey) is int byKey && byKey >= 0) { FocusItem(byKey, animate: false); return; }
            int at = _hasMouse ? Nearest(_mouseAt) : -1;
            if (at < 0) at = StartItem();
            if (at >= 0) FocusItem(at, animate: false);
        }

        /// <summary>The real mouse moving more than 2 px, or a key pressed: the frame goes (the item is remembered).</summary>
        private void WatchMouseAndKeys()
        {
            // The one rule (MouseWatch) ControllerSupport uses too in this style: the pointer and the frame swap together.
            if (MouseWatch.Moved)
            {
                _mouseAt = MouseWatch.At;
                _hasMouse = true;
                if (_engaged) Disengage();
            }
            // (Typing into a text field the frame gave the keyboard: the keys are the field's, the frame stays on it. C3)
            if (PadKeyboard.IsOpen) return; // (the overlay takes a physical keyboard's keys itself: the frame stays)
            if (TypingInField() && !DebugNoTypingKeep && FrontScreen.Root is RectTransform typingIn && TypingOwners.Contains(typingIn)) return;
            var devices = InputSystem.devices;
            for (int i = 0; i < devices.Count; i++)
                if (devices[i] is Keyboard k && k.anyKey.wasPressedThisFrame && _engaged) Disengage();
        }

        private static readonly HashSet<RectTransform> TypingOwners = new HashSet<RectTransform>();

        /// <summary>
        /// A screen whose text fields the frame gives the keyboard (the deck editor, C3): while one of its fields has it, a
        /// keyboard key doesn't take the frame away. Every other screen: a key hides the frame, as in C1.
        /// </summary>
        public static void KeepFrameWhileTyping(RectTransform owner)
        {
            if (owner != null) TypingOwners.Add(owner);
        }

        /// <summary>A text field has the keyboard (the UI's selection is a focused InputField).</summary>
        private static bool TypingInField()
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent<InputField>(out var field) && field.isFocused;
        }

        /// <summary>The pad was used this frame: the d-pad held, a button pressed, or (while driving) the stick off rest.</summary>
        private static bool PadUsedThisFrame(Gamepad pad, bool engaged)
        {
            if (pad.dpad.up.isPressed || pad.dpad.down.isPressed || pad.dpad.left.isPressed || pad.dpad.right.isPressed) return true;
            if (engaged && pad.leftStick.ReadValue().magnitude > StickRest) return true;
            return AnyButtonPressed(pad);
        }

        /// <summary>A button went down this frame (the sticks' own direction "buttons" aren't buttons).</summary>
        private static bool AnyButtonPressed(Gamepad pad)
        {
            foreach (var control in pad.allControls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame && !(b.parent is UnityEngine.InputSystem.Controls.StickControl))
                    return true;
            return false;
        }

        private Vector2Int HeldDirection(Gamepad pad, Vector2 stick)
        {
            if (pad.dpad.left.isPressed) return Vector2Int.left;
            if (pad.dpad.right.isPressed) return Vector2Int.right;
            if (pad.dpad.up.isPressed) return Vector2Int.up;
            if (pad.dpad.down.isPressed) return Vector2Int.down;
            // The stick past half tilt, once it has rested since the frame last went (a drifting stick never wakes it), and
            // clearly along one axis.
            if (!_stickRested) return Vector2Int.zero;
            return StickDirection(stick);
        }

        private static UnityEngine.InputSystem.Controls.ButtonControl? Button(Gamepad pad, PadAction action) =>
            pad.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>(ControllerBindings.Get(action));
        private static bool ButtonPressed(Gamepad pad, PadAction action) => Button(pad, action)?.wasPressedThisFrame == true;
        private static bool ButtonHeld(Gamepad pad, PadAction action) => Button(pad, action)?.isPressed == true;

        private void BlockNav()
        {
            var events = EventSystem.current;
            if (events == null) return;
            if (events.sendNavigationEvents) { events.sendNavigationEvents = false; _navBlocked = true; }
        }

        private void UnblockNav()
        {
            _navBlocked = false;
            var events = EventSystem.current;
            if (events != null) events.sendNavigationEvents = true;
        }

        /// <summary>While the pad drives, the UI's selection goes (a text field being typed in keeps it); it comes back when the pad lets go.</summary>
        private void ClearSelection()
        {
            var events = EventSystem.current;
            if (events == null) return;
            var selected = events.currentSelectedGameObject;
            if (selected == null) return;
            if (selected.TryGetComponent<InputField>(out var field) && field.isFocused) return;
            if (DebugNoClearSelection) return;
            _clearedSelection = selected;
            events.SetSelectedGameObject(null);
        }

        // ---- Items ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The screen's items now: each zone's (listed by the screen, or the clickable things in its area), then the clickable
        /// things outside every zone (a dialog over it, the header). A listed item covered at its centre is left out, and a
        /// zone whose on-screen items are all covered is left out whole (a modal is over it: the focus stays in the modal).
        /// </summary>
        private void BuildItems()
        {
            if (_itemsFrame == Time.frameCount) return;
            _itemsFrame = Time.frameCount;
            _items.Clear();
            var root = FrontScreen.Root;
            if (root == null || !root.gameObject.activeInHierarchy) return;
            ZonesOf.TryGetValue(root, out var zones);
            zones ??= Array.Empty<PadZone>();
            IReadOnlyList<ClickTarget>? targets = null;
            IReadOnlyList<ClickTarget> Targets() => targets ??= ClickTargets.FindUnder(root);
            var zoneItems = ZoneItems; // (made once: a screen that lists its own items makes nothing here, C3)
            bool wholeScreen = false; // a zone over the whole screen: nothing is left outside the zones
            for (int z = 0; z < zones.Length; z++)
            {
                var zone = zones[z];
                if (zone != null && zone.Area == root) wholeScreen = true;
                if (zone == null || zone.Area == null || !zone.Area.gameObject.activeInHierarchy) continue;
                zoneItems.Clear();
                int onScreen = 0, covered = 0;
                if (zone.Items != null)
                {
                    IReadOnlyList<(string key, RectTransform rt)> listed;
                    try { listed = zone.Items(); }
                    catch (Exception e) { Debug.LogWarning($"PadFocus: zone {zone.Id} items failed ({e.Message})"); continue; }
                    for (int li = 0; li < listed.Count; li++)
                    {
                        var (key, rt) = listed[li];
                        if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                        if (zone.CanFocus != null && !zone.CanFocus(rt)) continue;
                        var center = CenterOf(rt);
                        bool shown = Visible(rt, center);
                        if (shown)
                        {
                            onScreen++;
                            if (!TopIsUnder(center, rt, zone.CoverLayer)) { covered++; continue; }
                        }
                        zoneItems.Add(new Item { Key = key, Rt = rt, Zone = zone, Center = center, Shown = shown });
                    }
                    if (onScreen > 0 && covered == onScreen) continue; // a modal over the whole zone
                }
                else
                {
                    foreach (var t in Targets())
                    {
                        if (!t.Rect.IsChildOf(zone.Area)) continue;
                        if (zone.CanFocus != null && !zone.CanFocus(t.Rect)) continue;
                        zoneItems.Add(new Item { Key = zone.Id + ":" + GenericKey(t.Handler, t.Rect, root), Rt = t.Rect, Zone = zone, Center = t.Center, Shown = true });
                    }
                }
                _items.AddRange(zoneItems);
            }
            // The rest of the screen's clickable things (no zone): a dialog, the header, a whole unregistered screen.
            if (wholeScreen) return;
            foreach (var t in Targets())
            {
                if (!t.Rect.IsChildOf(root)) continue;
                bool inZone = false;
                foreach (var zone in zones)
                    if (zone != null && zone.Area != null && t.Rect.IsChildOf(zone.Area)) { inZone = true; break; }
                if (inZone) continue;
                // A thing a zone lists though it lies outside that zone's area (the campaign's header buttons, JAK-116): the zone's only.
                if (IndexOf(t.Rect) >= 0) continue;
                _items.Add(new Item { Key = GenericKey(t.Handler, t.Rect, root), Rt = t.Rect, Zone = Rest, Center = t.Center, Shown = true });
            }
        }

        /// <summary>A stable key for a found thing: its label and where it sits (in its scrolled content, else the screen), in 24 px steps.</summary>
        internal static string GenericKey(Component handler, RectTransform rt, RectTransform root)
        {
            var text = handler.GetComponentInChildren<Text>();
            // A thing given a name of its own (a select box, whose label is the deck shown) is known by it; else by its label.
            var label = rt.name.Length > 0 && rt.name != "Box" ? rt.name : text != null && text.text.Length > 0 ? text.text : rt.name;
            // A text field: its placeholder ("search..."), its typed text being no name.
            if (handler is InputField field && field.placeholder is Text hint && hint.text.Length > 0) label = "field:" + hint.text;
            if (label.Length > 40) label = label.Substring(0, 40);
            var scroll = rt.GetComponentInParent<ScrollRect>();
            Transform space = scroll != null && scroll.content != null && rt.IsChildOf(scroll.content) ? scroll.content : root;
            var local = space.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            return $"{label}@{Mathf.RoundToInt(local.x / 24f)},{Mathf.RoundToInt(local.y / 24f)}";
        }

        private static Vector2 CenterOf(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));

        private static readonly Vector3[] Corners = new Vector3[4];

        private static Rect ScreenRect(RectTransform rt)
        {
            var corners = Corners; // (made once: the frame is drawn every frame)
            rt.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(null, corners[0]), b = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>Its centre is on screen and inside its scroll view's window (where a click could reach it).</summary>
        private static bool Visible(RectTransform rt, Vector2 center)
        {
            if (center.x < 0 || center.y < 0 || center.x > UnityEngine.Screen.width || center.y > UnityEngine.Screen.height) return false;
            var scroll = rt.GetComponentInParent<ScrollRect>();
            if (scroll == null) return true;
            var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            return RectTransformUtility.RectangleContainsScreenPoint(view, center, null);
        }

        private static PointerEventData? _probe;
        private static bool TopIsUnder(Vector2 point, RectTransform rt, RectTransform? layer = null)
        {
            var events = EventSystem.current;
            if (events == null) return true;
            Hits.Clear();
            if (_probe == null || _probe.currentInputModule != events.currentInputModule) _probe = new PointerEventData(events);
            _probe.position = point;
            events.RaycastAll(_probe, Hits);
            return Hits.Count > 0 && (Hits[0].gameObject.transform.IsChildOf(rt) || (layer != null && Hits[0].gameObject.transform.IsChildOf(layer)));
        }

        private int IndexOf(RectTransform rt)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Rt == rt) return i;
            return -1;
        }

        private int IndexOfKey(string key)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Key == key) return i;
            return -1;
        }

        private int ZoneCount(PadZone? zone)
        {
            int n = 0;
            foreach (var item in _items)
                if (item.Zone == zone) n++;
            return n;
        }

        private int Nearest(Vector2 point)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].Shown) continue;
                float d = (_items[i].Center - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>The screen's start: a zone's start item, else the button the screen selected (its primary), else the first in reading order.</summary>
        private int StartItem()
        {
            var root = FrontScreen.Root;
            if (root != null && ZonesOf.TryGetValue(root, out var startZones))
                foreach (var zone in startZones)
                {
                    if (zone?.StartAt == null) continue;
                    RectTransform? at = null;
                    try { at = zone.StartAt(); } catch (Exception) { at = null; }
                    if (at != null && IndexOf(at) is int found && found >= 0) return found;
                }
            if (root != null && ZonesOf.TryGetValue(root, out var zones))
                foreach (var zone in zones)
                {
                    if (zone?.Start == null) continue;
                    string? key = null;
                    try { key = zone.Start(); } catch (Exception) { key = null; }
                    if (key != null && IndexOfKey(key) is int at && at >= 0) return at;
                }
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null)
                for (int i = 0; i < _items.Count; i++)
                    if (selected.transform.IsChildOf(_items[i].Rt)) return i;
            int first = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].Shown) continue;
                if (first < 0) { first = i; continue; }
                var a = _items[i].Center;
                var b = _items[first].Center;
                if (a.y > b.y + 8 || (Mathf.Abs(a.y - b.y) <= 8 && a.x < b.x)) first = i;
            }
            return first >= 0 ? first : (_items.Count > 0 ? 0 : -1);
        }

        /// <summary>
        /// Keeps the focus on a thing that's there: the same object, else the item with its key (a rebuilt screen), else back
        /// to what a closed modal covered, else into a modal that covered it, else the nearest to where it was, else the start.
        /// </summary>
        private float _emptyUntil;

        /// <summary>
        /// Finding the item again scrolls its list to it only while the frame is up. With no controller the frame is kept
        /// unseen, and a rebuilt list (Settings after F11 or a resize) must stay where the mouse or the keys left it (JAK-221).
        /// </summary>
        private bool ScrollsBack => _engaged || WindowSize.DebugMutant == "scrolltop";

        private void Validate()
        {
            if (_current == null && _pendingTarget == null && Time.unscaledTime < _emptyUntil) return; // nothing here a moment ago
            // A thing asked for (FocusOn) that wasn't an item yet: as soon as it is.
            if (_pendingTarget != null)
            {
                if (Time.unscaledTime > _pendingUntil || !_pendingTarget.gameObject.activeInHierarchy) _pendingTarget = null;
                else
                {
                    BuildItems();
                    int asked = IndexOf(_pendingTarget);
                    if (asked >= 0) { _pendingTarget = null; FocusItem(asked, animate: true); return; }
                }
            }
            if (_current != null && _current.gameObject.activeInHierarchy)
            {
                bool allowed = _currentZone?.CanFocus == null || _currentZone.CanFocus(_current);
                var c = CenterOf(_current);
                bool coveredNow = Visible(_current, c) && !TopIsUnder(c, _current, _currentZone?.CoverLayer);
                // Still there (in a modal, the item it covered waits in _cover until the modal's item goes).
                if (allowed && !coveredNow) { _lastCenter = c; _hasLast = true; return; }
            }
            BuildItems();
            if (_current != null && IndexOf(_current) >= 0) return;
            if (_items.Count == 0) { _emptyUntil = Time.unscaledTime + 0.25f; return; }
            // A modal closed: back to the item it covered.
            for (int i = _cover.Count - 1; i >= 0; i--)
            {
                int back = IndexOfKey(_cover[i]);
                if (back < 0) continue;
                bool currentGone = _current == null || !_current.gameObject.activeInHierarchy || _currentKey == null || IndexOfKey(_currentKey) < 0;
                if (!currentGone) break;
                _cover.RemoveRange(i, _cover.Count - i);
                FocusItem(back, animate: true, scroll: ScrollsBack);
                return;
            }
            if (_currentKey != null && IndexOfKey(_currentKey) is int same && same >= 0) { FocusItem(same, animate: false, scroll: ScrollsBack); return; }
            // Still alive and active but no longer an item: covered (a modal opened over it). Into the modal, remembering it.
            if (_current != null && _current.gameObject.activeInHierarchy && _currentKey != null)
            {
                if (!_cover.Contains(_currentKey)) _cover.Add(_currentKey);
                int start = StartItem();
                if (start >= 0) FocusItem(start, animate: true, scroll: ScrollsBack);
                return;
            }
            int at = _hasLast ? Nearest(_lastCenter) : -1;
            if (at < 0 || !_hasLast) at = StartItem();
            if (at >= 0) FocusItem(at, animate: false, scroll: ScrollsBack);
        }

        private void FocusItem(int index, bool animate, bool scroll = true)
        {
            var item = _items[index];
            bool moved = _current != item.Rt;
            _current = item.Rt;
            _currentKey = item.Key;
            _currentZone = item.Zone;
            if (_screenId.Length > 0) _memory[_screenId] = item.Key;
            if (scroll) EnsureVisible(item.Rt);
            _lastCenter = CenterOf(item.Rt);
            _hasLast = true;
            if (!animate || !moved) _markerPlaced = false;
        }

        // ---- Moving ---------------------------------------------------------------------------------------------

        private void Step(IPadScreen? model, Vector2Int dir, bool repeat)
        {
            if (model != null && model.PadMove(dir, repeat)) return;
            if (Move(dir, repeat)) _moves++;
        }

        /// <summary>
        /// One step: inside the zone (Snap's cone scoring, then the half-plane that way), scrolling a list on past its last
        /// visible row; at the zone's edge its link, else (a fresh press) a wrap or a search of the whole screen. Held, the edges stop.
        /// </summary>
        private bool Move(Vector2Int dir, bool repeat)
        {
            ClickTargets.Invalidate();
            _itemsFrame = -1;
            BuildItems();
            if (_current == null || IndexOf(_current) < 0)
            {
                Validate();
                return false;
            }
            var d = new Vector2(dir.x, dir.y);
            var from = CenterOf(_current);
            var zone = _currentZone;
            int best = Search(from, d, i => _items[i].Zone == zone && _items[i].Rt != _current);
            // A list whose next row is scrolled out of view: scroll a row that way and look again.
            for (int tries = 0; best < 0 && tries < 3 && ScrollOn(_current, d); tries++)
            {
                Canvas.ForceUpdateCanvases(); // the rows scrolled in are clipped (and so hit) as they now sit
                ClickTargets.Invalidate();
                _itemsFrame = -1;
                BuildItems();
                from = CenterOf(_current);
                best = Search(from, d, i => _items[i].Zone == zone && _items[i].Rt != _current);
            }
            if (best < 0 && repeat) return false; // held: the edges stop (no link, no wrap, no other zone)
            if (best < 0 && zone != null)
            {
                var link = dir.y > 0 ? zone.Up : dir.y < 0 ? zone.Down : dir.x < 0 ? zone.Left : zone.Right;
                if (!string.IsNullOrEmpty(link)) best = LinkTarget(link!, from);
            }
            if (best < 0)
            {
                if (repeat) return false; // held: the edges stop
                int count = ZoneCount(zone);
                if (zone != null && zone.Wrap && count <= WrapMax) best = WrapTarget(d, zone);
                // Out of the zone, only to things in view (another list's rows scrolled away are reached from inside it).
                else best = Search(from, d, i => _items[i].Zone != zone && _items[i].Shown);
            }
            if (best < 0) return false;
            // An ArrowNav screen: a move that leads into its list goes back in (the list's highlight has the pad again).
            if (FrontScreen.Kind == PadKind.List && IsListItem(_items[best].Rt))
            {
                _listOut = false;
                _current = null;
                ArrowNav.SuspendPad(Time.frameCount); // this press was the frame's, not the list's
                return true;
            }
            FocusItem(best, animate: true);
            return true;
        }

        /// <summary>
        /// The best item that way: inside a 45 degree cone, along + 2.5 x across (the d-pad's Snap scoring); with none in the
        /// cone, the same score over the half-plane that way. Neither: -1.
        /// </summary>
        private int Search(Vector2 from, Vector2 d, Func<int, bool> allowed, bool halfPlane = true)
        {
            int best = -1, wide = -1;
            float bestScore = float.MaxValue, wideScore = float.MaxValue;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!allowed(i)) continue;
                var offset = _items[i].Center - from;
                float along = Vector2.Dot(offset, d);
                float across = Mathf.Abs(offset.x * d.y - offset.y * d.x);
                if (along < 12f) continue;
                float score = along + 2.5f * across;
                if (across <= along) { if (score < bestScore) { bestScore = score; best = i; } }
                else if (score < wideScore) { wideScore = score; wide = i; }
            }
            return best >= 0 || !halfPlane ? best : wide;
        }

        /// <summary>Into a linked zone: its start item, else its item nearest <paramref name="from"/> in view, else its nearest.</summary>
        private int LinkTarget(string id, Vector2 from)
        {
            var root = FrontScreen.Root;
            if (root != null && ZonesOf.TryGetValue(root, out var zones))
                foreach (var zone in zones)
                {
                    if (zone?.Id != id || zone.Start == null) continue;
                    string? key = null;
                    try { key = zone.Start(); } catch (Exception) { key = null; }
                    if (key != null && IndexOfKey(key) is int at && at >= 0 && _items[at].Zone?.Id == id) return at;
                }
            int best = -1, any = -1;
            float bestD = float.MaxValue, anyD = float.MaxValue;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Zone?.Id != id) continue;
                float dist = (_items[i].Center - from).sqrMagnitude;
                if (dist < anyD) { anyD = dist; any = i; }
                if (dist < bestD && _items[i].Shown) { bestD = dist; best = i; }
            }
            return best >= 0 ? best : any;
        }

        /// <summary>Round to the far end of a small zone: the item farthest the other way, nearest across.</summary>
        private int WrapTarget(Vector2 d, PadZone zone)
        {
            var from = CenterOf(_current!);
            int best = -1;
            float bestAlong = float.MaxValue, bestAcross = float.MaxValue;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Zone != zone || _items[i].Rt == _current) continue;
                var offset = _items[i].Center - from;
                float along = Vector2.Dot(offset, d);
                float across = Mathf.Abs(offset.x * d.y - offset.y * d.x);
                if (along > -12f) continue;
                if (along < bestAlong - 0.5f || (Mathf.Abs(along - bestAlong) <= 0.5f && across < bestAcross)) { best = i; bestAlong = along; bestAcross = across; }
            }
            return best;
        }

        // ---- Scrolling -----------------------------------------------------------------------------------------

        /// <summary>A focused item inside a scroll view comes fully into view, with a row's margin where there's room.</summary>
        private static void EnsureVisible(RectTransform rt)
        {
            var scroll = rt.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null || !rt.IsChildOf(scroll.content)) return;
            var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            var b = RectTransformUtility.CalculateRelativeRectTransformBounds(view, rt);
            var v = view.rect;
            var shift = Vector2.zero;
            if (scroll.vertical)
            {
                float margin = Mathf.Max(0, Mathf.Min(b.size.y, (v.height - b.size.y) / 2f));
                if (b.max.y + margin > v.yMax) shift.y = v.yMax - (b.max.y + margin);
                else if (b.min.y - margin < v.yMin) shift.y = v.yMin - (b.min.y - margin);
            }
            if (scroll.horizontal)
            {
                float margin = Mathf.Max(0, Mathf.Min(b.size.x, (v.width - b.size.x) / 2f));
                if (b.min.x - margin < v.xMin) shift.x = v.xMin - (b.min.x - margin);
                else if (b.max.x + margin > v.xMax) shift.x = v.xMax - (b.max.x + margin);
            }
            if (shift == Vector2.zero) return;
            MoveContent(scroll, view, shift);
        }

        /// <summary>Scrolls the item's list one row (its height) that way; false when it's at that end or not in a list.</summary>
        private static bool ScrollOn(RectTransform rt, Vector2 d)
        {
            var scroll = rt.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null || !rt.IsChildOf(scroll.content)) return false;
            if ((d.y != 0 && !scroll.vertical) || (d.x != 0 && !scroll.horizontal)) return false;
            var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            var item = RectTransformUtility.CalculateRelativeRectTransformBounds(view, rt);
            // Moving down shows what's below: the content goes up.
            var shift = new Vector2(-d.x * item.size.x, -d.y * item.size.y);
            return MoveContent(scroll, view, shift);
        }

        /// <summary>Moves a scroll view's content (viewport units), kept inside its bounds; false when it couldn't move.</summary>
        private static bool MoveContent(ScrollRect scroll, RectTransform view, Vector2 shift)
        {
            var content = scroll.content;
            var parent = (RectTransform)content.parent;
            var before = content.anchoredPosition;
            Vector2 Local(Vector2 v) => parent.InverseTransformVector(view.TransformVector(v));
            content.anchoredPosition = before + Local(shift);
            // Inside its bounds, as a clamped scroll view keeps it.
            var c = RectTransformUtility.CalculateRelativeRectTransformBounds(view, content);
            var r = view.rect;
            var fix = Vector2.zero;
            if (c.size.y >= r.height) { if (c.max.y < r.yMax) fix.y = r.yMax - c.max.y; else if (c.min.y > r.yMin) fix.y = r.yMin - c.min.y; }
            else fix.y = r.yMax - c.max.y;
            if (scroll.horizontal)
            {
                if (c.size.x >= r.width) { if (c.min.x > r.xMin) fix.x = r.xMin - c.min.x; else if (c.max.x < r.xMax) fix.x = r.xMax - c.max.x; }
                else fix.x = r.xMin - c.min.x;
            }
            if (!scroll.vertical) fix.y = 0;
            content.anchoredPosition += Local(fix);
            scroll.StopMovement();
            return (content.anchoredPosition - before).sqrMagnitude > 0.25f;
        }

        // ---- Drawing -------------------------------------------------------------------------------------------

        private Vector2 ClickPoint()
        {
            var rt = _current!;
            RectTransform? part = null;
            if (_currentZone?.ClickTarget != null)
            {
                try { part = _currentZone.ClickTarget(rt); } catch (Exception) { part = null; }
            }
            return CenterOf(part != null && part.gameObject.activeInHierarchy ? part : rt);
        }

        private float _shownAt = -10;

        private void Draw()
        {
            // (Not over the first-run board chooser, on the frame it opens either: it has a frame of its own, JAK-141.)
            bool chooser = BoardChooser.IsOpen && BoardView.DebugStage1Mutant != "boardmarker";
            bool show = !chooser && Driving && FrameShown && _current != null && _current.gameObject.activeInHierarchy;
            // The focused thing redrawn (a duel board's redraw recreates every card): its new one is found by key next frame;
            // meanwhile the frame stays where it was (a moment at most), so it never blinks.
            if (!show && !chooser && Driving && FrameShown && _current == null && _currentKey != null && Time.unscaledTime - _shownAt < 0.2f && _frame != null && _frame.gameObject.activeSelf)
                return;
            if (show) _shownAt = Time.unscaledTime;
            if (!show)
            {
                if (_frame != null) _frame.gameObject.SetActive(false);
                if (_marker != null) _marker.gameObject.SetActive(false);
                _markerPlaced = false;
                return;
            }
            var overlay = ControllerSupport.Instance != null ? ControllerSupport.Instance.Overlay : null;
            if (overlay == null) return;
            if (_frame == null) Build(overlay);
            var canvasRt = overlay;
            var item = ScreenRect(_current!);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, item.min, null, out var a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, item.max, null, out var b);
            _frame!.gameObject.SetActive(true);
            _frame.anchoredPosition = a - new Vector2(Border, Border);
            _frame.sizeDelta = (b - a) + new Vector2(2 * Border, 2 * Border);
            _frame.SetAsLastSibling();
            FocusMark.Resnap(_frame); // (the bands' pixel edges from where the frame is now, this frame)
            float pulse = FxSettings.ReducedMotion ? 1f : 0.875f + 0.125f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / PulseSeconds);
            _frameGroup!.alpha = 1f;
            // Only the white lines pulse: the dark bands stay at 0.9, so the frame keeps 3:1 on every surface at the trough.
            if (_linesGroup != null) _linesGroup.alpha = DebugNoLines ? 0f : pulse;

            // The marker: the gold diamond at the lower right corner, sliding there in about 0.08 s.
            bool marker = _currentZone?.Marker ?? FrontScreen.Kind == PadKind.FrameMarker;
            _marker!.gameObject.SetActive(marker);
            if (!marker) { _markerPlaced = false; return; }
            var corner = new Vector2(b.x, a.y);
            if (!_markerPlaced || FxSettings.ReducedMotion) { _markerFrom = _markerTo = corner; _markerStart = -10; _markerPlaced = true; }
            else if ((corner - _markerTo).sqrMagnitude > 0.01f)
            {
                _markerFrom = _marker.anchoredPosition;
                _markerTo = corner;
                _markerStart = Time.unscaledTime;
            }
            float t = Mathf.Clamp01((Time.unscaledTime - _markerStart) / MarkerSlide);
            t = t * t * (3 - 2 * t);
            _marker.anchoredPosition = Vector2.Lerp(_markerFrom, _markerTo, t);
            _marker.SetAsLastSibling();
        }

        private void Build(RectTransform overlay)
        {
            _frame = Ui.Rect("PadFrame", overlay);
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.pivot = Vector2.zero;
            _frameGroup = _frame.gameObject.AddComponent<CanvasGroup>();
            _frameGroup.blocksRaycasts = false;
            _frameGroup.interactable = false;
            // The white double frame (FocusMark): its two white lines under "Lines", the group the pulse drives.
            FocusMark.Build(_frame, pulseLines: true);
            _linesGroup = _frame.Find("Lines")?.GetComponent<CanvasGroup>();
            if (DebugGoldFrame)
                foreach (var f in _frame.GetComponentsInChildren<FrameGraphic>(true))
                    if (f.name.EndsWith("Line")) f.color = Ui.Hex("#FFC940");
            if (DebugNoEdge && _frame.Find("Edge")?.GetComponent<FrameGraphic>() is FrameGraphic edge) edge.color = Color.clear;
            _marker = ControllerSupport.Diamond("PadMarker", overlay);
            if (DebugWhiteDiamond && _marker.Find("Inner")?.GetComponent<Image>() is Image diamondInner) diamondInner.color = Color.white;
            _marker.anchorMin = _marker.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.gameObject.SetActive(false);
            _marker.gameObject.SetActive(false);
        }
    }
#endif
}
