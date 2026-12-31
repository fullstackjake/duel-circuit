#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Game controller support (Xbox, PlayStation, Switch Pro...) through a virtual mouse, so every screen's clicks,
    /// right-clicks, drags, and hover details work unchanged:
    /// left stick moves the cursor, the d-pad jumps it to the nearest clickable thing in that direction,
    /// A clicks (hold and move to drag), X right-clicks, B goes back, LB/RB change pages, Start pauses (the buttons can
    /// be remapped in Settings; see <see cref="ControllerBindings"/>).
    /// The cursor appears when the controller is used and hides when the real mouse moves.
    /// In the Highlight style (Settings > Controller style, or the Switch style button) a screen it covers is driven by
    /// <see cref="PadFocus"/> instead: no pointer shows, the virtual mouse rests on the framed item, and A and X click there.
    /// On a screen with a keyboard highlight (the shop, its sub-screens, Moth's van: <see cref="ArrowNav"/>) the d-pad drives
    /// that highlight instead of jumping the cursor, and A answers it as Enter does (the cursor hides) until the stick moves.
    /// </summary>
    /// <summary>
    /// The real mice (not the stick's virtual one): moved more than 2 px from where they were last seen still. Looked at once a
    /// frame; the Highlight style's one rule for the mouse taking over, read by both PadFocus and ControllerSupport.
    /// </summary>
    public static class MouseWatch
    {
        private static readonly Dictionary<int, Vector2> Anchors = new Dictionary<int, Vector2>();
        private static int _frame = -1;
        private static bool _moved;
        private static Vector2 _at;
        private const float MoveSqr = 2f * 2f;

        public static bool Moved { get { Poll(); return _moved; } }
        /// <summary>Where the mouse that moved is (screen pixels).</summary>
        public static Vector2 At { get { Poll(); return _at; } }

        /// <summary>From now: the pad has taken over (a mouse resting where it is doesn't count as moving).</summary>
        public static void Rearm()
        {
            foreach (var device in InputSystem.devices)
                if (device is Mouse m && m != ControllerSupport.VirtualMouse) Anchors[m.deviceId] = m.position.ReadValue();
        }

        private static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            _moved = false;
            var devices = InputSystem.devices;
            for (int i = 0; i < devices.Count; i++)
            {
                if (!(devices[i] is Mouse m) || m == ControllerSupport.VirtualMouse || !m.enabled) continue;
                var at = m.position.ReadValue();
                if (!Anchors.TryGetValue(m.deviceId, out var anchor)) { Anchors[m.deviceId] = at; continue; }
                if ((at - anchor).sqrMagnitude <= MoveSqr) continue;
                Anchors[m.deviceId] = at;
                _moved = true;
                _at = at;
            }
        }
    }

    public sealed class ControllerSupport : MonoBehaviour
    {
        private const float CursorSpeed = 1500f; // reference pixels per second at full tilt (1080p)
        private const float StickDeadZone = 0.15f;

        private Mouse? _virtualMouse;
        private Vector2 _position;
        private Vector2 _lastSent;
        private bool _active;
        private RectTransform _cursor = null!;
        private GameObject _legend = null!;

        /// <summary>B: cancel / close / back. LB/RB: previous / next page (-1 / +1). Start: pause.</summary>
        public event Action? Back, Pause;
        public event Action<int>? Page;

        public static ControllerSupport? Instance { get; private set; }

        /// <summary>The stick's virtual mouse (not a real one: PadFocus and InputMode tell them apart).</summary>
        public static Mouse? VirtualMouse => Instance != null ? Instance._virtualMouse : null;

        /// <summary>The controller's canvas (sorting order 100, above every screen): the pointer, the hints, the Highlight frame.</summary>
        public RectTransform? Overlay { get; private set; }

        public bool IsActive => _active;

        /// <summary>
        /// The d-pad drives a screen's keyboard highlight (ArrowNav), so the select button is that screen's Enter and the
        /// virtual mouse doesn't click; off again once the stick (or the real mouse) moves.
        /// </summary>
        public static bool HighlightMode { get; private set; }

        /// <summary>
        /// The Highlight style's PadFocus, early in the frame: a Picker, a story or an ArrowNav list reads the pad itself now
        /// (so the press that wakes it is its own, whichever Update runs first).
        /// </summary>
        internal static void SetHighlightMode(bool on) => HighlightMode = on;

        /// <summary>Whether an action's button was pressed this frame on the current controller.</summary>
        public static bool WasPressed(PadAction action) => Gamepad.current is Gamepad pad && Pressed(pad, action);

        /// <summary>A screen's own button hints (the deck editor's), shown instead of the general ones; null for those.</summary>
        public static string? Legend { get; set; }
        private Text _legendText = null!;

        /// <summary>Y: the screen's extra action (the deck editor: favorite; in a duel, the card reader, as R3).</summary>
        public event Action? North;
        /// <summary>View: the next explained term in the card detail's text.</summary>
        public event Action? Terms;
        /// <summary>R3 (Read card): the full card reader in a duel (the Highlight style's board takes it first for the framed card).</summary>
        public event Action? Reader;

        /// <summary>
        /// Where the hint strip may go on a screen that needs it clear of something along the bottom (the duel board's hand in
        /// the Highlight style): its left and right edges in screen pixels; null, the usual place (centred, left of ReservedRight).
        /// </summary>
        public static Func<(float left, float right)?>? LegendSpan { get; set; }

        /// <summary>Whether a hint line fits the strip as it's now placed, at the smallest size it may shrink to.</summary>
        public static bool FitsStrip(string text) => Instance != null && Instance._legend != null && Instance.Fits(text);
        public Vector2 CursorPosition => _position;

        /// <summary>
        /// How much of the screen's right side (reference pixels) a screen keeps for a column of its own (the duel's side
        /// panel or watch bar): the button hints stay left of it. Null or 0: the whole width.
        /// </summary>
        public static Func<float>? ReservedRight { get; set; }

        /// <summary>Until when a check's <see cref="DebugMoveTo"/> keeps the cursor up without a controller.</summary>
        private float _debugUntil = -1f;

        /// <summary>The Switch style button switches only once held this long (seconds, real time; JAK-116): a click does nothing.</summary>
        public const float SwitchHoldSeconds = 0.6f;
        /// <summary>How long the style's message shows (seconds, real time).</summary>
        public const float MessageSeconds = 2f;

        /// <summary>
        /// Whether the duel board is in front now (no screen over it): the Cursor style's hint line is the duel's
        /// (<see cref="ControllerBindings.DuelLegend"/>). Set by DuelController; null: never.
        /// </summary>
        public static Func<bool>? DuelInFront { get; set; }

        private void Start()
        {
            Instance = this;
            _virtualMouse = InputSystem.AddDevice<Mouse>("ControllerCursor");
            _position = new Vector2(Screen.width / 2f, Screen.height / 2f);
            BuildOverlay();
            SetActive(false);
            PadSettings.Announcer = AnnounceStyle;
            // Adding a mouse makes it the current one: the real mouse is the current one until the controller is used.
            foreach (var device in InputSystem.devices)
                if (device is Mouse m && m != _virtualMouse) { m.MakeCurrent(); break; }
        }

        private void OnDestroy()
        {
            if (_virtualMouse != null && _virtualMouse.added) InputSystem.RemoveDevice(_virtualMouse);
        }

        private void BuildOverlay()
        {
            var canvasGo = new GameObject("ControllerCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // above every screen
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // the whole 1920x1080 layout stays visible at any aspect ratio
            Overlay = (RectTransform)canvasGo.transform;

            // A small gold diamond with a dark edge; its center is the click point.
            _cursor = Diamond("Cursor", canvasGo.transform);
            _cursor.anchorMin = _cursor.anchorMax = Vector2.zero;

            var legend = Ui.Rect("Legend", canvasGo.transform);
            legend.anchorMin = legend.anchorMax = new Vector2(0.5f, 0);
            legend.pivot = new Vector2(0.5f, 0);
            legend.anchoredPosition = new Vector2(0, 4);
            legend.sizeDelta = new Vector2(1100, 26);
            Ui.Image(legend, new Color(0, 0, 0, 0.7f)).raycastTarget = false;
            _legendText = Ui.Text(legend, ControllerBindings.Legend(), TextRole.Small, new Color(1, 1, 1, 0.85f));
            _legendText.resizeTextForBestFit = true; // shrinks when a narrower strip has to hold it
            _legendText.resizeTextMinSize = UiTheme.Floor;
            _legendText.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            _legend = legend.gameObject;

            // The style's message ("Controller style: Cursor"), near the top centre for about 2 seconds after a switch; it shows
            // whether the controller is in use or not (Settings' toggle by mouse says it too).
            var message = Ui.Rect("StyleMessage", canvasGo.transform);
            message.anchorMin = message.anchorMax = new Vector2(0.5f, 1);
            message.pivot = new Vector2(0.5f, 1);
            message.anchoredPosition = new Vector2(0, -104);
            message.sizeDelta = new Vector2(440, 52);
            Ui.Image(message, new Color(0.04f, 0.05f, 0.08f, 0.92f)).raycastTarget = false;
            _messageText = Ui.Text(message, "", TextRole.Label, Ui.Hex("#FFC940"));
            _messageText.raycastTarget = false;
            _message = message.gameObject;
            _message.SetActive(false);
        }

        private GameObject? _message;
        private Text? _messageText;
        private float _messageUntil;

        /// <summary>Says the style now ("Controller style: Highlight") for about 2 seconds, on the controller's own overlay.</summary>
        public static void AnnounceStyle()
        {
            var me = Instance;
            if (me == null || me._message == null || me._messageText == null) return;
            me._messageText.text = PadSettings.Style == PadStyle.Highlight ? "Controller style: Highlight" : "Controller style: Cursor";
            me._message.SetActive(true);
            me._message.transform.SetAsLastSibling();
            me._messageUntil = Time.unscaledTime + MessageSeconds;
        }

        /// <summary>For checks: the style's message as shown ("" when it isn't), and its text's size and rect (screen pixels).</summary>
        public static string DebugStyleMessage => Instance != null && Instance._message != null && Instance._message.activeInHierarchy && Instance._messageText != null ? Instance._messageText.text : "";
        public static int DebugStyleMessageSize => Instance != null && Instance._messageText != null ? Instance._messageText.fontSize : 0;

        /// <summary>The Switch style button held this long (real time), and whether this hold has switched already.</summary>
        private float _switchHeldFor;
        private bool _switchDone;

        /// <summary>
        /// The Switch style button (default L3), on any screen: Cursor &lt;-&gt; Highlight once held <see cref="SwitchHoldSeconds"/>,
        /// once a hold; a click does nothing. (The mutant fb:holdswitch: a click switches, as before JAK-116.)
        /// </summary>
        private void SwitchHold(Gamepad pad)
        {
            if (PadSettings.DebugFbMutant == "fb:holdswitch")
            {
                if (Pressed(pad, PadAction.SwitchStyle)) { PadFocus.SwitchStyle(_position); AnnounceStyle(); }
                return;
            }
            if (!Held(pad, PadAction.SwitchStyle))
            {
                _switchHeldFor = 0;
                _switchDone = false;
                return;
            }
            _switchHeldFor += Time.unscaledDeltaTime;
            if (_switchDone || _switchHeldFor < SwitchHoldSeconds) return;
            _switchDone = true;
            PadFocus.SwitchStyle(_position);
            AnnounceStyle();
        }

        /// <summary>
        /// The gold diamond with a dark edge (26 x 26, turned 45 degrees, pivot in the middle): the Cursor style's pointer, and
        /// the Highlight style's marker on the board and card grids.
        /// </summary>
        public static RectTransform Diamond(string name, Transform parent)
        {
            var rt = Ui.Rect(name, parent);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(26, 26);
            rt.localRotation = Quaternion.Euler(0, 0, 45);
            Ui.Image(rt, new Color(0.08f, 0.08f, 0.1f, 0.9f)).raycastTarget = false;
            var inner = Ui.Stretched("Inner", rt, Vector2.zero, Vector2.one);
            inner.offsetMin = new Vector2(4, 4);
            inner.offsetMax = new Vector2(-4, -4);
            Ui.Image(inner, Ui.Hex("#FFC940")).raycastTarget = false;
            return rt;
        }

        private void Update()
        {
            if (DuelController.HoldUntilLaunched("ControllerSupport.Update")) return; // JAK-197: not while DuelController.Start is still building the game
            if (_message != null && _message.activeSelf && Time.unscaledTime > _messageUntil) _message.SetActive(false);
            if (_virtualMouse == null) return;
            var pad = Gamepad.current;
            if (pad != null && !pad.enabled) pad = null; // switched off while the window is in the background (ClickSupport)

            // Real mouse movement hands control back to the mouse. (The Highlight style: the one rule PadFocus uses too, so the
            // pointer and the frame swap together.)
            bool mouseMoved = false;
            if (PadSettings.Style == PadStyle.Highlight) mouseMoved = MouseWatch.Moved;
            else
                foreach (var device in InputSystem.devices)
                    if (device is Mouse mouse && mouse != _virtualMouse && mouse.delta.ReadValue().sqrMagnitude > 1f) { mouseMoved = true; break; }
            if (mouseMoved)
            {
                HighlightMode = false;
                SetActive(false);
            }
            if (pad == null)
            {
                if (ControllerBindings.Capturing != null && Time.unscaledTime > ControllerBindings.CaptureUntil) ControllerBindings.EndCapture(null);
                // No controller: the cursor and hints go (a check that moved it keeps them a few seconds).
                if (_active && Time.unscaledTime > _debugUntil) SetActive(false);
                if (_active) PlaceLegend();
                return;
            }

            // Remapping (Settings): the next button pressed is bound, and does nothing else this frame.
            if (ControllerBindings.Capturing != null)
            {
                var pressed = ControllerBindings.Buttons.FirstOrDefault(b => Button(pad, b)?.wasPressedThisFrame == true);
                if (pressed != null || Time.unscaledTime > ControllerBindings.CaptureUntil)
                {
                    ControllerBindings.EndCapture(pressed);
                    _swallow = pressed;
                }
                return;
            }
            // The button just bound is ignored until it's let go (so binding Select doesn't also click).
            if (_swallow != null)
            {
                if (Button(pad, _swallow)?.isPressed == true) return;
                _swallow = null;
            }

            var stick = pad.leftStick.ReadValue();
            // The stick counts only once it has come back to rest since the cursor last went: a stick that drifts past the
            // dead zone on its own never wakes the cursor (nor pulls the UI's pointer away from the real mouse).
            if (stick.magnitude <= StickDeadZone) _stickRested = true;
            bool used = (_stickRested && stick.magnitude > StickDeadZone) || pad.wasUpdatedThisFrame && AnyButtonPressed(pad);
            if (used && !_active)
            {
                SetActive(true);
                _position = _lastSent = Mouse.current != null && Mouse.current != _virtualMouse ? Mouse.current.position.ReadValue() : _position;
            }
            if (!_active) return;

            // The Switch style button (L3), held: Cursor <-> Highlight, on any screen.
            SwitchHold(pad);
            // Highlight on a screen it covers: PadFocus moves the frame; the pointer hides and rests on the framed item. When
            // the frame isn't up (the keyboard or the mouse took over) the mouse's pointer shows: never neither, never both.
            if (PadFocus.Owns)
            {
                if (!PadFocus.Driving)
                {
                    HighlightMode = false;
                    if (_active) SetActive(false);
                    return;
                }
                HighlightUpdate(pad);
                return;
            }

            // Stick: faster the further it's pushed (squared response for fine control near the center).
            if (stick.magnitude > StickDeadZone)
            {
                var scale = Screen.height / 1080f;
                _position += stick * stick.magnitude * CursorSpeed * scale * Time.unscaledDeltaTime;
            }
            // The stick takes the cursor back; on a screen with a keyboard highlight the d-pad drives that highlight
            // (ArrowNav reads it), elsewhere it jumps the cursor to the nearest clickable thing.
            // (The first-run board chooser reads the d-pad and A itself, with its own frame: as a keyboard highlight, JAK-141.)
            // (On the frame it closes and the next too: the A that picked is still down, whichever Update ran first.)
            bool highlight = ArrowNav.ScreenInFront || ChooserHolds, chooserOpened = ChooserJustOpened();
            bool dpad = pad.dpad.right.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame;
            // A confirm over the screen keeps the highlight (the screen doesn't read its keys while it's up).
            if (stick.magnitude > StickDeadZone || !(highlight || KeyConfirm.AnyOpen)) HighlightMode = false;
            if (dpad && highlight || chooserOpened) HighlightMode = true;
            else
            {
                if (dpad) ClickTargets.Invalidate(); // a press: the things on screen are looked for afresh
                if (pad.dpad.right.wasPressedThisFrame) Snap(Vector2.right);
                if (pad.dpad.left.wasPressedThisFrame) Snap(Vector2.left);
                if (pad.dpad.up.wasPressedThisFrame) Snap(Vector2.up);
                if (pad.dpad.down.wasPressedThisFrame) Snap(Vector2.down);
            }
            if (_cursor != null) _cursor.gameObject.SetActive(!HighlightMode);
            _position = new Vector2(Mathf.Clamp(_position.x, 0, Screen.width - 1), Mathf.Clamp(_position.y, 0, Screen.height - 1));

            // Driving the highlight, the select button is the screen's Enter (ArrowNav, KeyConfirm), not a click under the cursor;
            // pressed then, it never becomes a click until it's let go (were the highlight to end while it's held).
            // (Over the board chooser A always picks, the pointer out or not: never a click, which would land on the board under it.)
            if ((HighlightMode || ChooserHolds) && Pressed(pad, PadAction.Select)) _selectFromHighlight = true;
            if (!Held(pad, PadAction.Select)) _selectFromHighlight = false;
            // (`-boardmutant padclick`: that A is a click as well, as when the chooser's Update ran first.)
            if (BoardChooser.Blocking && BoardView.DebugStage1Mutant == "padclick" && Pressed(pad, PadAction.Select)) HighlightMode = _selectFromHighlight = false;
            Send(!HighlightMode && !_selectFromHighlight && Held(pad, PadAction.Select), !HighlightMode && Held(pad, PadAction.RightClick));
            _cursor.position = _position;

            // With a confirm up (KeyConfirm), the back button is its Cancel, not the screen's Back.
            if (Pressed(pad, PadAction.Back) && !KeyConfirm.AnyOpen) Back?.Invoke();
            if (Pressed(pad, PadAction.PagePrev)) Page?.Invoke(-1);
            if (Pressed(pad, PadAction.PageNext)) Page?.Invoke(+1);
            if (Pressed(pad, PadAction.Pause)) Pause?.Invoke();
            if (Pressed(pad, PadAction.Extra)) North?.Invoke();
            if (Pressed(pad, PadAction.Terms)) Terms?.Invoke();
            if (Pressed(pad, PadAction.Reader)) Reader?.Invoke();
            ShowLegend();
            PlaceLegend();
        }

        /// <summary>The first-run board chooser is open (`-boardmutant boardmarker`: the pointer's diamond stays over it, as it was).</summary>
        private static bool ChooserInFront => BoardChooser.IsOpen && BoardView.DebugStage1Mutant != "boardmarker";

        /// <summary>The chooser has the pad: open, or closed this frame or the last (the press that closed it isn't the board's).</summary>
        private static bool ChooserHolds => BoardChooser.Blocking && BoardView.DebugStage1Mutant != "boardmarker";

        /// <summary>
        /// The chooser came up since the last frame: the pointer goes (its diamond read as a second focus mark) until the stick
        /// moves it. The chooser's own frame says where you are.
        /// </summary>
        private bool ChooserJustOpened()
        {
            bool was = _chooserSeen;
            _chooserSeen = ChooserInFront;
            return _chooserSeen && !was;
        }
        private bool _chooserSeen;

        /// <summary>
        /// Under the first-run board chooser the hint strip is away: the chooser has its own hint line, and the strip sat right
        /// under it (JAK-141). After every Update, so it goes on the frame the chooser opens and is back on the one after it
        /// closes. (`-boardmutant chooserstrip`: it stays.)
        /// </summary>
        private void LateUpdate()
        {
            if (!_active || _legend == null) return;
            bool show = !BoardChooser.IsOpen || BoardView.DebugStage1Mutant == "chooserstrip";
            if (_legend.activeSelf != show) _legend.SetActive(show);
            if (_chooserSeen != ChooserInFront && ChooserInFront && _cursor != null) _cursor.gameObject.SetActive(false); // (its first frame)
        }

        /// <summary>
        /// The Highlight style on a screen it covers: no pointer, no stick or d-pad of its own (PadFocus reads them); the
        /// virtual mouse rests on the framed item, so A and X click there; the other buttons raise their events as in the
        /// Cursor style, unless the screen's own focus model took them (PadFocus.Consumed).
        /// </summary>
        private void HighlightUpdate(Gamepad pad)
        {
            // A Picker, a story or an ArrowNav list reading the pad itself: A is its Enter (as the d-pad's highlight mode always was).
            HighlightMode = PadFocus.ScreenReadsPad;
            if (_cursor != null) _cursor.gameObject.SetActive(false);
            var park = PadFocus.ParkPoint;
            // A screen that asks for it (the duel board): while A or X is down the pointer stays where it was pressed, so a
            // card lifting under it, or anything moving, never turns the click into a drag (a hand card dragged onto the field plays).
            bool hold = (_leftDown || _rightDown) && HoldPointerWhileDown?.Invoke() == true;
            if (park is Vector2 at && !hold) _position = at;
            _position = new Vector2(Mathf.Clamp(_position.x, 0, Screen.width - 1), Mathf.Clamp(_position.y, 0, Screen.height - 1));
            bool driving = PadFocus.Driving && park != null; // a click only where the frame is
            // A held that isn't clicking here (it chose in a Picker, it was the list's Enter, it came from another screen) never
            // becomes a click until it's let go: not here, not on the screen that comes next (the pointer's included).
            bool left = driving && !PadFocus.SelectBlocked && !_selectFromHighlight && Held(pad, PadAction.Select);
            if (Held(pad, PadAction.Select) && !left && !_leftDown && !DebugNoHeldFlag) _selectFromHighlight = true;
            if (!Held(pad, PadAction.Select)) _selectFromHighlight = false;
            _leftDown = left;
            bool right = driving && !PadFocus.RightBlocked && Held(pad, PadAction.RightClick);
            _rightDown = right;
            Send(left, right);
            if (_cursor != null) _cursor.position = _position;
            if (Pressed(pad, PadAction.Back) && !KeyConfirm.AnyOpen && !PadFocus.Consumed(PadAction.Back)) Back?.Invoke();
            if (Pressed(pad, PadAction.PagePrev) && !PadFocus.Consumed(PadAction.PagePrev)) Page?.Invoke(-1);
            if (Pressed(pad, PadAction.PageNext) && !PadFocus.Consumed(PadAction.PageNext)) Page?.Invoke(+1);
            if (Pressed(pad, PadAction.Pause) && !PadFocus.Consumed(PadAction.Pause)) Pause?.Invoke();
            if (Pressed(pad, PadAction.Extra) && !PadFocus.Consumed(PadAction.Extra)) North?.Invoke();
            if (Pressed(pad, PadAction.Terms) && !PadFocus.Consumed(PadAction.Terms)) Terms?.Invoke();
            if (Pressed(pad, PadAction.Reader) && !PadFocus.Consumed(PadAction.Reader)) Reader?.Invoke();
            ShowLegend();
            PlaceLegend();
        }

        /// <summary>
        /// The hint line: a screen's own (the editor's, the Album's) wins; in the Highlight style the frame's words, or on a
        /// screen it doesn't cover yet that the pointer is used there; in the Cursor style today's line, with the Switch style
        /// button's hint when it fits.
        /// </summary>
        private void ShowLegend()
        {
            if (_legendText == null) return;
            string text;
            if (PadSettings.Style == PadStyle.Highlight)
                text = PadFocus.Owns ? Legend ?? PadFocus.LegendText : ControllerBindings.PointerHereLegend(Legend, ArrowNav.ScreenInFront);
            else if (Legend != null) text = Legend;
            else
            {
                bool duel = DuelInFront?.Invoke() == true;
                text = duel ? ControllerBindings.DuelLegend() : ControllerBindings.Legend();
                var withSwitch = ControllerBindings.LegendWithSwitch(duel);
                if (Fits(withSwitch)) text = withSwitch;
            }
            if (_legendText.text != text) _legendText.text = text;
        }

        /// <summary>Whether a hint line fits the strip at the smallest size the strip may shrink it to.</summary>
        private bool Fits(string text)
        {
            var rt = (RectTransform)_legend.transform;
            if (_legendCacheText == text && Mathf.Abs(_legendCacheWidth - rt.rect.width) < 0.5f) return _legendCacheFits;
            _legendCacheWidth = rt.rect.width;
            var settings = _legendText.GetGenerationSettings(new Vector2(float.MaxValue, rt.rect.height));
            settings.fontSize = UiTheme.Floor;
            settings.resizeTextForBestFit = false;
            float scale = settings.scaleFactor > 0 ? settings.scaleFactor : 1;
            float width = _legendText.cachedTextGeneratorForLayout.GetPreferredWidth(text, settings) / scale;
            _legendCacheText = text;
            _legendCacheFits = width <= rt.rect.width - 8;
            return _legendCacheFits;
        }
        private string? _legendCacheText;
        private float _legendCacheWidth;
        private bool _legendCacheFits;

        /// <summary>The hints along the bottom, centered in the room left of any reserved right column (12 px clear of it).</summary>
        private void PlaceLegend()
        {
            if (_legend == null) return;
            var rt = (RectTransform)_legend.transform;
            float canvasWidth = ((RectTransform)rt.parent).rect.width;
            // A span of the screen's own (the duel board keeps the strip beside its hand): there, sized to it.
            if (LegendSpan?.Invoke() is { } span && span.right > span.left)
            {
                var parent = (RectTransform)rt.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(span.left, 0), null, out var a);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(span.right, 0), null, out var b);
                rt.sizeDelta = new Vector2(Mathf.Max(120, b.x - a.x), rt.sizeDelta.y);
                // (The anchor is the bottom centre: x relative to the canvas's middle.)
                rt.anchoredPosition = new Vector2((a.x + b.x) / 2 - parent.rect.center.x, rt.anchoredPosition.y);
                return;
            }
            float reserved = Mathf.Max(0, ReservedRight?.Invoke() ?? 0);
            float room = reserved > 0 ? canvasWidth - reserved - 24 : canvasWidth - 24;
            rt.sizeDelta = new Vector2(Mathf.Clamp(room, 200, 1100), rt.sizeDelta.y);
            // Centered between the left edge and the column (the anchor is the screen's bottom center).
            rt.anchoredPosition = new Vector2(-reserved / 2, rt.anchoredPosition.y);
        }

        /// <summary>The stick has been at rest since the cursor last went (see Update).</summary>
        private bool _stickRested;

        private static bool AnyButtonPressed(Gamepad pad)
        {
            foreach (var control in pad.allControls)
            {
                if (control is not UnityEngine.InputSystem.Controls.ButtonControl b || !b.wasPressedThisFrame) continue;
                // A stick's own direction "buttons" (up, down, left, right) are the stick: it wakes the cursor only from rest.
                if (b.parent is UnityEngine.InputSystem.Controls.StickControl) continue;
                return true;
            }
            return false;
        }

        private string? _swallow;
        /// <summary>For checks: the held-A flag switched off (the other guard, PadFocus's, alone holds a held A).</summary>
        internal static bool DebugNoHeldFlag;
        /// <summary>The Highlight style sent the select button down last frame (a click under way, not to be cut).</summary>
        private bool _leftDown, _rightDown;

        /// <summary>Whether the screen in front wants the pointer held still while A or X is down (the duel board: no drags by pad).</summary>
        public static Func<bool>? HoldPointerWhileDown { get; set; }
        /// <summary>The select button went down while the d-pad drove the highlight: no virtual click until it's released.</summary>
        private bool _selectFromHighlight;

        private static UnityEngine.InputSystem.Controls.ButtonControl? Button(Gamepad pad, string name) =>
            pad.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>(name);

        private static bool Held(Gamepad pad, PadAction action) => Button(pad, ControllerBindings.Get(action))?.isPressed == true;
        private static bool Pressed(Gamepad pad, PadAction action) => Button(pad, ControllerBindings.Get(action))?.wasPressedThisFrame == true;

        /// <summary>Whether an action's button is held on the current controller (the ask-to-chain button).</summary>
        public static bool IsHeld(PadAction action) => Gamepad.current is Gamepad pad && Held(pad, action);

        /// <summary>
        /// Puts the cursor on a point (screen pixels) if the controller is in use: focus going back to a card after a
        /// cancel. With the mouse, nothing moves.
        /// </summary>
        public void FocusAt(Vector2 screen)
        {
            if (!_active) return;
            _position = screen;
            _cursor.position = _position;
        }

        /// <summary>The frame the virtual mouse's left button was last let go (a pad click lands on the UI then or a frame or two later).</summary>
        private int _releasedFrame = -100;
        private bool _sentLeft;

        /// <summary>
        /// A click the UI is handling now came from the pad's select button (it was let go within the last 3 frames, the controller in
        /// use): a card's options opening may move the pointer onto them. A real mouse's click is never one.
        /// </summary>
        public static bool PadClickedNow => Instance != null && Instance._active && Time.frameCount - Instance._releasedFrame <= 3;

        /// <summary>Feeds the virtual mouse: the UI treats it like a real mouse (hover, click, right-click, drag).</summary>
        private void Send(bool left, bool right)
        {
            if (_sentLeft && !left) _releasedFrame = Time.frameCount;
            _sentLeft = left;
            var state = new MouseState { position = _position, delta = _position - _lastSent }
                .WithButton(MouseButton.Left, left)
                .WithButton(MouseButton.Right, right);
            InputState.Change(_virtualMouse!, state);
            _lastSent = _position;
        }

        private void SetActive(bool on)
        {
            // Off, the virtual mouse is switched off too: an idle controller never feeds the UI's pointer.
            if (_virtualMouse != null && _virtualMouse.added && _virtualMouse.enabled != on)
            {
                if (on) InputSystem.EnableDevice(_virtualMouse);
                else
                {
                    InputSystem.DisableDevice(_virtualMouse);
                    foreach (var device in InputSystem.devices)
                        if (device is Mouse m && m != _virtualMouse && m.enabled) { m.MakeCurrent(); break; }
                }
            }
            if (!on) _stickRested = false;
            _active = on;
            Cursor.visible = !on;
            if (_cursor != null) _cursor.gameObject.SetActive(on);
            if (_legend != null) _legend.SetActive(on);
        }

        /// <summary>
        /// Jumps to the nearest clickable thing in a direction: anything with a click, drag, or button handler
        /// that is actually visible at its center (not hidden under another screen).
        /// </summary>
        private void Snap(Vector2 direction)
        {
            var best = (score: float.MaxValue, point: _position);
            foreach (var t in ClickTargets.Find())
            {
                var target = t.Center;
                var offset = target - _position;
                var along = Vector2.Dot(offset, direction);
                if (along < 12f) continue; // must be in that direction
                var across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
                if (across > along) continue; // within a 45° cone, so "left" never lands mostly up or down
                var score = along + 2.5f * across; // prefer things straight ahead
                if (score < best.score) best = (score, target);
            }
            _position = best.point;
        }

        /// <summary>For checks: the hint line as shown, and whether the pointer is drawn.</summary>
        public static string DebugLegend => Instance != null && Instance._legendText != null ? Instance._legendText.text : "";
        /// <summary>For checks: whether the hint strip is drawn.</summary>
        public static bool DebugLegendShown => Instance != null && Instance._legend != null && Instance._legend.activeInHierarchy;
        public static bool DebugCursorShown => Instance != null && Instance._cursor != null && Instance._cursor.gameObject.activeInHierarchy;

        /// <summary>For automated checks: put the cursor somewhere (screen pixels) and make the controller active.</summary>
        public void DebugMoveTo(Vector2 screen)
        {
            SetActive(true);
            _debugUntil = Time.unscaledTime + 10f;
            _position = screen;
        }
    }
}
#endif
