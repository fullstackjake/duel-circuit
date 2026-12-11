using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The keyboard's arrows and Enter over a screen's highlighted things (the shop's rows, a pack's cards, the used
    /// market's tiles, Moth's van): one per screen, read in its Update. Arrows move the highlight, Enter (or Space) does what a click
    /// on the highlighted thing does. A grid goes by where its things sit (<see cref="Step"/>): left/right along a row,
    /// up/down to the nearest row; at an edge the highlight stays put, as the controller's d-pad does. A list goes up and
    /// down through its rows (across its pages) and left/right turns the page.
    /// Nothing is read while a text field has the keyboard (or had it last frame: the Enter that ends a search), or while
    /// something else covers the screen (a screen opened over it, the pause menu, a dialog).
    /// A controller's d-pad drives the same highlight (ControllerSupport leaves the virtual cursor to the stick on such a
    /// screen), and its select button is Enter once the d-pad has moved the highlight. Buying goes through a
    /// <see cref="KeyConfirm"/>: Enter opens it, a second Enter buys, Escape (or the back button) cancels.
    /// </summary>
    public sealed class ArrowNav
    {
        /// <summary>This frame's keys: the arrow pressed (x: -1 left, +1 right; y: -1 up, +1 down) and Enter.</summary>
        public struct Keys
        {
            public Vector2Int Move;
            public bool Enter;
            public bool Any => Move != Vector2Int.zero || Enter;
        }

        private bool _wasTyping;
        /// <summary>Something covered the screen at the last read, or there was no read last frame (closed, or just opened).</summary>
        private bool _wasCovered = true;
        private int _readFrame = -10;

        /// <summary>Whether this screen's keys have been used since it last reset (a grid shows its highlight only then).</summary>
        public bool Used
        {
            get => _used;
            set { _used = value; if (!value) _pointed = -1; } // a reset also forgets where the mouse pointed
        }
        private bool _used;

        /// <summary>
        /// This frame's keys for the screen under <paramref name="owner"/>, if it's the one in front where
        /// <paramref name="probe"/> sits (and not under <paramref name="except"/>, a layer of its own over it): none otherwise.
        /// Call it every frame the screen is open (it looks whether it's covered every frame, one raycast): a press is
        /// dropped on the first frame the screen is uncovered, so the Enter that closes a cover (the pause menu's choice,
        /// a story's last line) doesn't also act on the screen under it, whichever screen reads the key first.
        /// </summary>
        public Keys Read(RectTransform owner, RectTransform probe, RectTransform? except = null)
        {
            int frame = Time.frameCount;
            if (frame <= _debugSkipThrough) return default; // (a check's staged gap: no read at all these frames)
            bool typing = TypingSomewhere();
            bool wasTyping = _wasTyping;
            _wasTyping = typing;
            bool front = InFront(owner, probe, except);
            bool wasCovered = _wasCovered || _readFrame != frame - 1;
            _wasCovered = !front;
            _readFrame = frame;
            if (front) { FrontFrame = frame; FrontOwner = owner; FrontProbe = probe; }
            var keys = Pressed(out bool fromPad);
            if (!keys.Any || typing || wasTyping || !front || wasCovered) return default;
            Used = true;
            if (fromPad && keys.Move != Vector2Int.zero) { PadMoveFrame = frame; _padMove = keys.Move; }
            if (keys.Move != Vector2Int.zero) InputMode.KeysUsed(); // the gold frame back, hover off (last input wins)
            // The keys are ours: a button last clicked mustn't also take Enter (a second purchase) or the arrows.
            DropButtonFocus(owner);
            return keys;
        }

        /// <summary>The thing the mouse last pointed at (the screen's own index), -1 for none.</summary>
        private int _pointed = -1;

        /// <summary>
        /// The mouse is over thing <paramref name="index"/> (a row's or tile's hover): the keyboard's position moves there,
        /// without showing the frame, so the arrows go on from where the mouse was. Ignored while the keys drive (a list
        /// redrawn under a resting mouse doesn't move the highlight).
        /// </summary>
        public void Point(int index)
        {
            if (InputMode.Pointer) _pointed = index;
        }

        /// <summary>
        /// Where an arrow press starts: the thing the mouse last pointed at (once; <see cref="Point"/>), else
        /// <paramref name="at"/> (the screen's own highlight). Indexes outside 0..<paramref name="count"/>-1 are dropped.
        /// </summary>
        public int From(int at, int count)
        {
            int p = _pointed;
            _pointed = -1;
            return p >= 0 && p < count ? p : at;
        }

        private static int _debugSkipThrough = -10;
        /// <summary>For checks (-padcheck X3): no screen reads its keys for the next <paramref name="frames"/> frames (a staged gap).</summary>
        internal static void DebugSkipReads(int frames) => _debugSkipThrough = Time.frameCount + frames;

        /// <summary>The last frame a screen read its keys while in front (ControllerSupport: the d-pad is the highlight's then).</summary>
        public static int FrontFrame { get; private set; } = -10;

        /// <summary>Whether a screen with a keyboard highlight is in front (read this frame or the last).</summary>
        public static bool ScreenInFront => Time.frameCount - FrontFrame <= 1;

        // ---- The Highlight controller style (PadFocus.List) ------------------------------------------------------------

        /// <summary>The screen in front's owner and probe, as last read (PadFocus: which screen, which list).</summary>
        public static RectTransform? FrontOwner { get; private set; }
        public static RectTransform? FrontProbe { get; private set; }

        /// <summary>A move handed in by the Highlight style (the stick's tilt, a held d-pad's repeat): read with the next keys.</summary>
        public static void Inject(Vector2Int move) { _injected = move; _injectedFrame = Time.frameCount; }
        private static Vector2Int _injected;
        private static int _injectedFrame = -10;

        /// <summary>
        /// A screen's own step that found nothing that way (it doesn't use the step helpers, or has nothing to step): an edge,
        /// as the helpers report one.
        /// </summary>
        public static void ReportEdge() => Edge();

        /// <summary>How many things the last list stepped had (its pages included): a long list repeats faster when held.</summary>
        public static int ListCount { get; private set; }

        /// <summary>Marks a thing as one of the list's own (its highlight reaches it): the Highlight frame leaves the rest to itself.</summary>
        public static void MarkRow(RectTransform row, int index = -1)
        {
            if (row == null) return;
            if (!row.TryGetComponent<ArrowNavRow>(out var mark)) mark = row.gameObject.AddComponent<ArrowNavRow>();
            mark.Index = index;
        }

        /// <summary>For checks: the last index a step helper moved to, and the last thing ArrowNav.Mark framed.</summary>
        public static int LastStep { get; private set; } = -1;
        /// <summary>For checks: the kind of list last stepped: "list" (rows and pages), "rows" or "grid" (things laid out).</summary>
        public static string LastHelper { get; private set; } = "";
        public static RectTransform? LastMarked { get; private set; }
        /// <summary>For checks: forgets the last thing framed (a check that framed a row of its own and destroyed it).</summary>
        internal static void DebugForgetMarked() => LastMarked = null;
        private static int Stepped(int to) { if (to >= 0) LastStep = to; return to; }

        /// <summary>The pad's d-pad and A aren't the list's through this frame (the Highlight frame is out on the buttons around it).</summary>
        public static void SuspendPad(int throughFrame) => _suspendedThrough = Mathf.Max(_suspendedThrough, throughFrame);
        private static int _suspendedThrough = -10;
        public static bool PadSuspended => _suspendedThrough >= Time.frameCount;

        /// <summary>
        /// The last frame a move from the pad stayed put at the list's edge (a step helper found nothing that way), and that
        /// move: the Highlight style then takes the frame out to the buttons around the list.
        /// </summary>
        public static int EdgeFrame { get; private set; } = -10;
        public static Vector2Int EdgeMove { get; private set; }
        private static int PadMoveFrame = -10;
        private static Vector2Int _padMove;

        /// <summary>A step helper found nothing that way: an edge, if the move was the pad's this frame.</summary>
        private static int Edge()
        {
            if (PadMoveFrame == Time.frameCount) { EdgeFrame = PadMoveFrame; EdgeMove = _padMove; }
            return -1;
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// The Highlight frame drives a screen that doesn't read the pad itself (Frame, FrameMarker, or out on a list's buttons):
        /// an ArrowNav reader on it (Find in packs in the deck editor) takes no d-pad move and no A, so nothing moves twice.
        /// </summary>
        private static bool PadStandsDown => PadFocus.Driving && !PadFocus.ScreenReadsPad && PadFocus.DebugPadMutant != "x:arrowpad";
#endif

        /// <summary>The arrows and Enter pressed this frame on any keyboard (the checks plug in one of their own), and the d-pad.</summary>
        private static Keys Pressed(out bool fromPad)
        {
            var keys = new Keys();
            fromPad = false;
#if ENABLE_INPUT_SYSTEM
            // The controller: the d-pad moves the highlight; its select button is Enter once the d-pad drives (not the stick).
            // Never while the Highlight frame drives a Frame screen (C4c change 5): the d-pad and A are the frame's there.
            if (UnityEngine.InputSystem.Gamepad.current is UnityEngine.InputSystem.Gamepad pad && !PadSuspended && !PadStandsDown)
            {
                if (pad.dpad.left.wasPressedThisFrame) keys.Move.x = -1;
                else if (pad.dpad.right.wasPressedThisFrame) keys.Move.x = 1;
                else if (pad.dpad.up.wasPressedThisFrame) keys.Move.y = -1;
                else if (pad.dpad.down.wasPressedThisFrame) keys.Move.y = 1;
                // A move handed in this frame (an old one, from a frame no list read its keys, is dropped).
                if (keys.Move == Vector2Int.zero && _injected != Vector2Int.zero && _injectedFrame == Time.frameCount) keys.Move = _injected;
                fromPad = keys.Move != Vector2Int.zero;
                if (ControllerSupport.HighlightMode && ControllerSupport.WasPressed(PadAction.Select)) keys.Enter = true;
            }
            _injected = Vector2Int.zero;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k)) continue;
                if (k.leftArrowKey.wasPressedThisFrame) keys.Move.x = -1;
                else if (k.rightArrowKey.wasPressedThisFrame) keys.Move.x = 1;
                else if (k.upArrowKey.wasPressedThisFrame) keys.Move.y = -1;
                else if (k.downArrowKey.wasPressedThisFrame) keys.Move.y = 1;
                if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) keys.Enter = true;
            }
#else
            if (Input.GetKeyDown(KeyCode.LeftArrow)) keys.Move.x = -1;
            else if (Input.GetKeyDown(KeyCode.RightArrow)) keys.Move.x = 1;
            else if (Input.GetKeyDown(KeyCode.UpArrow)) keys.Move.y = -1;
            else if (Input.GetKeyDown(KeyCode.DownArrow)) keys.Move.y = 1;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) keys.Enter = true;
#endif
            if (keys.Move != Vector2Int.zero && keys.Move.x != 0) keys.Move.y = 0; // one direction a press
#if ENABLE_INPUT_SYSTEM
            if (fromPad && UnityEngine.InputSystem.InputSystem.devices is var all)
                foreach (var device in all)
                    if (device is UnityEngine.InputSystem.Keyboard k && (k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame))
                        fromPad = false; // an arrow key too: the keyboard's
#endif
            return keys;
        }

        /// <summary>Whether a text field has the keyboard (the shop's search, the trader's).</summary>
        public static bool TypingSomewhere()
        {
            // Unity-null checks: the selected object may have just been destroyed.
            var events = EventSystem.current;
            if (events == null) return false;
            var selected = events.currentSelectedGameObject;
            if (selected == null) return false;
            var field = selected.GetComponent<InputField>();
            return field != null && field.isFocused;
        }

        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        /// <summary>Whether the topmost thing at <paramref name="probe"/>'s center is under <paramref name="owner"/> (and not <paramref name="except"/>).</summary>
        public static bool InFront(RectTransform owner, RectTransform probe, RectTransform? except = null)
        {
            var events = EventSystem.current;
            if (events == null || owner == null || probe == null || !owner.gameObject.activeInHierarchy) return false;
            var center = RectTransformUtility.WorldToScreenPoint(null, probe.TransformPoint(probe.rect.center));
            Hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = center }, Hits);
            if (Hits.Count == 0) return false;
            var top = Hits[0].gameObject.transform;
            return top.IsChildOf(owner) && (except == null || !except.gameObject.activeInHierarchy || !top.IsChildOf(except));
        }

        /// <summary>
        /// A button under <paramref name="owner"/> keeps the UI's selection after it's clicked, and the UI would press it again
        /// on Enter (or move to its neighbour on an arrow): the selection goes. A text field keeps it (it's where you type).
        /// Called every frame a screen is open, so a click never leaves its button armed for the keyboard.
        /// </summary>
        public static void DropButtonFocus(RectTransform owner)
        {
            var events = EventSystem.current;
            if (events == null) return;
            var selected = events.currentSelectedGameObject;
            if (selected == null || owner == null || !selected.transform.IsChildOf(owner)) return;
            if (selected.GetComponent<InputField>() != null) return;
            events.SetSelectedGameObject(null);
        }

        /// <summary>
        /// The thing to move to from <paramref name="from"/> in a direction, among things laid out at <paramref name="points"/>
        /// (y down, the layout's own units): left/right, the nearest in the same row (within <paramref name="rowTolerance"/>);
        /// up/down, the nearest row that way, and in it the closest across. -1 when there's nothing that way (stay put).
        /// </summary>
        public static int Step(IReadOnlyList<Vector2> points, int from, Vector2Int move, float rowTolerance)
        {
            ListCount = points.Count;
            if (move == Vector2Int.zero) return -1;
            if (from < 0 || from >= points.Count) return Edge(); // nothing highlighted: nothing to step from (the frame may go out)
            LastHelper = "grid";
            int found = StepIn(points, from, move, rowTolerance);
            return found >= 0 ? Stepped(found) : Edge();
        }

        private static int StepIn(IReadOnlyList<Vector2> points, int from, Vector2Int move, float rowTolerance)
        {
            var here = points[from];
            int best = -1;
            float bestAlong = float.MaxValue, bestAcross = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                if (i == from) continue;
                var d = points[i] - here;
                if (move.x != 0)
                {
                    if (Mathf.Abs(d.y) > rowTolerance) continue; // another row
                    float along = d.x * move.x;
                    if (along <= 0.5f || along >= bestAlong) continue;
                    best = i;
                    bestAlong = along;
                }
                else
                {
                    float along = d.y * move.y;
                    if (along <= rowTolerance) continue; // this row, or the other way
                    float across = Mathf.Abs(d.x);
                    bool nearerRow = along < bestAlong - rowTolerance;
                    bool sameRow = Mathf.Abs(along - bestAlong) <= rowTolerance;
                    if (!nearerRow && !(sameRow && across < bestAcross)) continue;
                    best = i;
                    bestAlong = along;
                    bestAcross = across;
                }
            }
            return best;
        }

        /// <summary>
        /// A list's next row from <paramref name="from"/> one way (<paramref name="delta"/> -1 or +1), skipping rows that
        /// can't be highlighted (headers); -1 at either end. From nowhere (-1), the first (or last) row that can.
        /// </summary>
        public static int NextRow(int count, int from, int delta, System.Func<int, bool> canHighlight)
        {
            ListCount = count;
            LastHelper = "rows";
            int i = from < 0 ? (delta > 0 ? -1 : count) : from;
            for (i += delta; i >= 0 && i < count; i += delta)
                if (canHighlight(i)) return Stepped(i);
            return Edge();
        }

        /// <summary>
        /// A list's page turned from <paramref name="page"/> by <paramref name="delta"/> (left/right): the first row on that
        /// page that can be highlighted, or -1 when there's no such page (or nothing on it).
        /// </summary>
        public static int PageRow(int count, int perPage, int page, int delta, System.Func<int, bool> canHighlight)
        {
            ListCount = count;
            page += delta;
            if (page < 0 || page * perPage >= count) return Edge();
            for (int i = page * perPage; i < count && i < (page + 1) * perPage; i++)
                if (canHighlight(i)) return Stepped(i);
            return Edge();
        }

        /// <summary>
        /// A paged list's arrow: up/down, the next row that can be highlighted from <paramref name="at"/> (across pages), or
        /// when the highlighted row isn't on the page shown, the page's first (down) or last (up) one; left/right, the first
        /// row of the page before or after. -1: nothing that way (stay put).
        /// </summary>
        public static int ListStep(int count, int perPage, int page, int at, Vector2Int move, System.Func<int, bool> canHighlight)
        {
            int result;
            if (move.x != 0) result = PageRow(count, perPage, page, move.x, canHighlight);
            else if (move.y == 0) result = -1;
            else if (at >= 0 && at / perPage == page) result = NextRow(count, at, move.y, canHighlight);
            else
            {
                int from = move.y > 0 ? page * perPage - 1 : System.Math.Min(count, (page + 1) * perPage);
                result = NextRow(count, from, move.y, canHighlight);
            }
            LastHelper = "list";
            return result;
        }

        /// <summary>
        /// The keyboard's (and the controller's, in a list) highlight: the white double frame (<see cref="FocusMark"/>, JAK-97)
        /// over a card or row (<paramref name="marker"/>, made on first use under <paramref name="parent"/>), grown by
        /// <paramref name="border"/> so the frame's 10 px straddle the target's edge (border px outside, the rest over the
        /// target's own edge); hidden when <paramref name="target"/> is null.
        /// </summary>
        public static void Mark(ref RectTransform? marker, RectTransform parent, RectTransform? target, float border = 8)
        {
            if (target == null)
            {
                if (marker != null) marker.gameObject.SetActive(false);
                return;
            }
            LastMarked = target;
            if (marker == null)
            {
                marker = Ui.Rect("KeyHighlight", parent);
                if (FocusMark.DebugOldLook) Ui.Image(marker, UiTheme.Current.Gold).raycastTarget = false; // (a mutant: the old gold fill)
                else FocusMark.Build(marker);
                marker.gameObject.AddComponent<KeyFrame>(); // hidden while the mouse is in use
            }
            marker.gameObject.SetActive(true);
            marker.SetParent(target.parent, false);
            marker.anchorMin = target.anchorMin;
            marker.anchorMax = target.anchorMax;
            marker.pivot = target.pivot;
            // Grown by the border on every side, whatever the target's pivot (a top-left one, the van's tiles, included).
            marker.anchoredPosition = target.anchoredPosition + new Vector2(border * (2 * target.pivot.x - 1), border * (2 * target.pivot.y - 1));
            marker.sizeDelta = target.sizeDelta + new Vector2(border * 2, border * 2);
            marker.localRotation = Quaternion.identity;
            marker.localScale = Vector3.one;
            // Just above the card (last first, so the card's index is read after the move): the frame is drawn over the card's
            // edge, never hidden behind it. (The old gold fill sat just behind it, so only a ring showed.)
            marker.SetAsLastSibling();
            marker.SetSiblingIndex(FocusMark.DebugOldLook ? target.GetSiblingIndex() : target.GetSiblingIndex() + 1);
            FocusMark.Resnap(marker); // (the bands' pixel edges from where it is now, this frame)
        }
    }
    /// <summary>A row or tile of an ArrowNav list (<see cref="ArrowNav.MarkRow"/>): its highlight, not the Highlight frame, reaches it.</summary>
    public sealed class ArrowNavRow : MonoBehaviour
    {
        /// <summary>The row's index as the screen's step helpers count it (-1: not known).</summary>
        public int Index = -1;
    }

    /// <summary>Marks a KeyConfirm's root (<see cref="KeyConfirm.IsUnder"/>).</summary>
    internal sealed class KeyConfirmMark : MonoBehaviour { }

    /// <summary>
    /// The keyboard's (and the d-pad's) way to buy: Enter on a highlighted pack or card opens this small question over the
    /// screen ("Buy X for N DP?"); a second Enter (or the controller's select) does it, Escape (or the back button) cancels,
    /// and its two buttons click too. The press that opens it never also answers it. The action is the screen's own buy
    /// (the same path as its Buy button), so no new way to spend DP.
    /// </summary>
    public sealed class KeyConfirm
    {
        private RectTransform? _root;
        private Action? _yes, _pending;
        private int _openedFrame, _pendingFrame;
        private Text? _question;
        private Button? _ok, _cancel;
        /// <summary>Whether this confirm counts in <see cref="AnyOpen"/> (kept apart from _root, which Unity can destroy under it).</summary>
        private bool _isOpen;

        /// <summary>Whether a confirm is up anywhere (ControllerSupport: the back button is its cancel then, not the screen's Back).</summary>
        public static bool AnyOpen => _open > 0 || Time.frameCount - _closedFrame <= 1;
        private static int _open, _closedFrame = -10;

        /// <summary>
        /// Another confirm of this kind (Sell spares' list, SellSpares.cs) opened or closed: it counts in <see cref="AnyOpen"/>, so
        /// the controller's back is its cancel (not the screen's Back) and the d-pad keeps the highlight.
        /// </summary>
        internal static void OtherOpened() => _open++;
        internal static void OtherClosed()
        {
            _open = Math.Max(0, _open - 1);
            _closedFrame = Time.frameCount;
        }

        public bool IsOpen => _isOpen && _root != null;

        /// <summary>A thing is drawn on an open question (the Highlight style's resolver, C4c). No allocation, no name read.</summary>
        internal static bool IsUnder(Transform? t)
        {
            for (; t != null; t = t.parent)
                if (t.TryGetComponent<KeyConfirmMark>(out _)) return true;
            return false;
        }

        /// <summary>The question as shown ("" when closed), for checks.</summary>
        public string Question => IsOpen && _question != null ? _question.text : "";

        /// <summary>For checks: the screen point at the centre of its yes (or Cancel) button; null when closed.</summary>
        public Vector2? ButtonPoint(bool yes) => IsOpen && (yes ? _ok : _cancel) is Button b && b != null
            ? RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)b.transform).TransformPoint(((RectTransform)b.transform).rect.center)) : (Vector2?)null;

        /// <summary>Opens the question over <paramref name="parent"/> (stretched across it); <paramref name="yes"/> runs on a second Enter or a click.</summary>
        public void Open(RectTransform parent, string question, string yesLabel, Action yes)
        {
            Close();
            var T = UiTheme.Current;
            _root = Ui.Stretched("KeyConfirm", parent, Vector2.zero, Vector2.one);
            _root.gameObject.AddComponent<KeyConfirmMark>(); // (what IsUnder finds: no name read)
            _root.SetAsLastSibling();
            Ui.Image(_root, new Color(0, 0, 0, 0.55f)); // blocks clicks to the screen under it
            var panel = Ui.Placed("Panel", _root, Vector2.zero, new Vector2(760, 240));
            Ui.Image(panel, T.Panel);
            Ui.Image(Ui.Placed("Edge", panel, new Vector2(0, 118), new Vector2(760, 4)), T.Gold).raycastTarget = false;
            _question = Ui.Text(Ui.Placed("Question", panel, new Vector2(0, 40), new Vector2(700, 110)), question, TextRole.Heading, T.Text);
            _question.supportRichText = true;
            _question.resizeTextForBestFit = true;
            _question.resizeTextMinSize = 16;
            _question.resizeTextMaxSize = UiTheme.Size(TextRole.Heading);
            _ok = Ui.Button(panel, $"{yesLabel}  (Enter)", new Vector2(-170, -70), new Vector2(320, 60), Confirm);
            _ok.targetGraphic.color = T.Primary;
            _cancel = Ui.Button(panel, "Cancel  (Esc)", new Vector2(170, -70), new Vector2(320, 60), Close);
            _cancel.targetGraphic.color = T.Button;
            _yes = yes;
            _openedFrame = Time.frameCount;
            _isOpen = true;
            _open++;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
            _root = null;
            _yes = null;
            _open = Math.Max(0, _open - 1);
            _closedFrame = Time.frameCount; // the back button that closed it doesn't also go back a screen
        }

        /// <summary>Its yes button clicked: done now (a click isn't a key a screen opened by it could also read).</summary>
        private void Confirm()
        {
            var yes = _yes;
            Close();
            yes?.Invoke();
        }

        /// <summary>
        /// Call every frame from the screen's Update before its own keys: true while the question is up (the screen reads
        /// nothing else then). Enter (or the controller's select while it drives the highlight) answers yes, Escape (or the
        /// back button) no; never on the frame it opened. A yes by key runs on the next frame, so a screen it opens (a story
        /// scene after a buy-back) doesn't read the same Enter. With the stick's cursor, the buttons take the click instead.
        /// </summary>
        public bool Update()
        {
            if (_pending != null)
            {
                if (Time.frameCount <= _pendingFrame) return true;
                var run = _pending;
                _pending = null;
                run();
                return true;
            }
            if (!_isOpen) return false;
            if (_root == null || !_root.gameObject.activeInHierarchy) { Close(); return false; } // its screen closed under it
            if (Time.frameCount == _openedFrame) return true;
            bool yes = false, no = false;
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k)) continue;
                yes |= k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                no |= k.escapeKey.wasPressedThisFrame;
            }
            if (UnityEngine.InputSystem.Gamepad.current != null)
            {
                // A is yes only while the d-pad drives the highlight; aimed with the stick, A clicks whichever button it's on.
                yes |= ControllerSupport.HighlightMode && ControllerSupport.WasPressed(PadAction.Select);
                no |= ControllerSupport.WasPressed(PadAction.Back);
            }
#else
            yes = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            no = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (no) Close();
            else if (yes)
            {
                _pending = _yes;
                _pendingFrame = Time.frameCount;
                Close();
            }
            return true;
        }
    }
}
