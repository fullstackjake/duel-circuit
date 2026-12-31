using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The one reader of Enter (JAK-217): Return or keypad Enter went down and no Alt (Option) is held. Alt+Enter is the
    /// full-screen key (Unity's own on Windows, <see cref="WindowSize"/>'s on the Mac), never a confirm. Every screen that takes
    /// Enter asks here (`-rescheck` scans the scripts for any that don't); the UI's own Submit goes through
    /// <see cref="GameInputModule"/> and the text boxes through <see cref="GameField"/>. A check drives it with a test keyboard
    /// (InputSystem.QueueStateEvent), as the keys' other checks do.
    /// </summary>
    public static class EnterKey
    {
        /// <summary>For checks (`-resmutant altenter`): Alt is ignored, so Alt+Enter is Enter again.</summary>
        private static bool IgnoresAlt => WindowSize.DebugMutant == "altenter";

        /// <summary>When the window last came back from another one, and how long after it nobody but a Mac can say whether Alt is held.</summary>
        private static float _backAt = -10f;
        private const float Unsure = 0.5f;

#if ENABLE_INPUT_SYSTEM
        /// <summary>Enter (a confirm) went down this frame on any enabled keyboard.</summary>
        public static bool Down() => RawDown() && (IgnoresAlt || !AltHeld());

        /// <summary>Enter (a confirm) went down this frame on <paramref name="k"/>; Alt counts on any keyboard.</summary>
        public static bool Down(UnityEngine.InputSystem.Keyboard? k) => k != null && RawDown(k) && (IgnoresAlt || !AltHeld());

        /// <summary>
        /// "Press any key" on <paramref name="k"/>: any key but the full-screen keys (F11, and Alt, which starts Alt+Enter), so
        /// switching the window never dismisses the title or skips a scene.
        /// </summary>
        public static bool AnyDown(UnityEngine.InputSystem.Keyboard k) =>
            k.anyKey.wasPressedThisFrame && !k.f11Key.wasPressedThisFrame && !AltHeld();

        private static bool RawDown(UnityEngine.InputSystem.Keyboard k) => k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;

        private static bool RawDown()
        {
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && RawDown(k)) return true;
            return false;
        }

        /// <summary>F11 went down this frame (it types nothing, so a text box with the keyboard doesn't matter).</summary>
        public static bool F11Down()
        {
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.f11Key.wasPressedThisFrame) return true;
            return false;
        }

        /// <summary>(Let go in this same frame counts as held: a slow frame can take in both.)</summary>
        private static bool AltDown()
        {
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && (k.altKey.isPressed || k.altKey.wasReleasedThisFrame)) return true;
            return false;
        }
#else
        public static bool Down() => RawDown() && (IgnoresAlt || !AltHeld());
        private static bool RawDown() => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        public static bool F11Down() => Input.GetKeyDown(KeyCode.F11);
        private static bool AltDown() => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKeyUp(KeyCode.LeftAlt) || Input.GetKeyUp(KeyCode.RightAlt);
#endif

        /// <summary>
        /// Alt (Option on a Mac) is held, on any keyboard, as far as anyone can tell. A Mac is asked too, for an Option held since
        /// before the window came back. Elsewhere Alt counts as held for half a second after that: an Enter pressed again is
        /// better than Alt+Enter confirming something.
        /// </summary>
        public static bool AltHeld() => AltDown() || (WindowSize.IsMac ? WindowSize.OptionReallyDown() == true : Time.realtimeSinceStartup - _backAt < Unsure);

        /// <summary>Alt+Enter (Option+Return) went down this frame.</summary>
        public static bool AltEnterDown() => RawDown() && AltHeld();

        /// <summary>
        /// A text box's Return with Alt held (its own event carries the modifier). A key sends two events, one with its code and
        /// one with its character (a line break; the keypad's Enter on a Mac: U+0003): both are it.
        /// </summary>
        internal static bool IsAltEnter(Event e) => !IgnoresAlt && e.alt
            && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter || e.character == '\n' || e.character == '\r' || e.character == '\u0003');

        /// <summary>
        /// The keypad Enter's second event on a Mac: no key code, only U+0003, which InputField types as a line break (it leaves
        /// out the main Enter's). It is never text (JAK-222).
        /// </summary>
        internal static bool IsKeypadEcho(Event e) => e.keyCode == KeyCode.None && e.character == '\u0003' && WindowSize.DebugMutant != "keypadbreak";

        /// <summary>
        /// The window came back from another one, however briefly. The Input System keeps the keys as they were (ClickSupport's
        /// IgnoreFocus), so an Alt let go over there would read as held: Enter would be dead, and the next real press of Alt no
        /// change. A keyboard that reads Alt down starts afresh; <see cref="AltHeld"/> covers an Alt that is held all along.
        /// </summary>
        internal static void FocusBack()
        {
            if (WindowSize.DebugMutant == "altstuck") return;
            _backAt = Time.realtimeSinceStartup;
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.altKey.isPressed) UnityEngine.InputSystem.InputSystem.ResetDevice(k);
#endif
        }
    }

#if ENABLE_INPUT_SYSTEM
    /// <summary>
    /// The UI's input module, with Submit (Enter on the selected button, row or box) off while Alt is held (<see cref="EnterKey"/>),
    /// and pressed by the keypad's Enter too: Unity's own Submit is the main Enter alone (JAK-222).
    /// </summary>
    public sealed class GameInputModule : UnityEngine.InputSystem.UI.InputSystemUIInputModule
    {
        private const string KeypadEnter = "<Keyboard>/numpadEnter";

        /// <summary>(Every time: switched off, the module drops the default actions, and it makes new ones here.)</summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            var action = submit != null ? submit.action : null;
            if (action == null || WindowSize.DebugMutant == "keypadsubmit") return;
            foreach (var binding in action.bindings) if (binding.path == KeypadEnter) return;
            UnityEngine.InputSystem.InputActionSetupExtensions.AddBinding(action, KeypadEnter);
        }

        public override void Process()
        {
            bool block = eventSystem.sendNavigationEvents && EnterKey.AltEnterDown() && !EnterKey.Down();
            if (block) eventSystem.sendNavigationEvents = false; // (this frame's; a text box still gets its keys)
            try { base.Process(); }
            finally { if (block) eventSystem.sendNavigationEvents = true; }
        }
    }
#endif

    /// <summary>
    /// The game's text box: an InputField that doesn't take Alt+Enter as its Enter (no submit, no end of edit: typing goes on),
    /// and to which the keypad's Enter is the main one (no line break left behind, JAK-222).
    /// </summary>
    public sealed class GameField : InputField
    {
        private readonly Event _event = new Event();
        /// <summary>InputField's own m_IsCompositionActive (private there): a composition was on when the label was last drawn after a key.</summary>
        private bool _composing;

        private string Composition => EventSystem.current != null && EventSystem.current.currentInputModule != null && EventSystem.current.currentInputModule.input != null
            ? EventSystem.current.currentInputModule.input.compositionString : UnityEngine.Input.compositionString;

        /// <summary>InputField's own loop (com.unity.ugui 2.0.0), with Alt+Enter and the keypad's extra event left out: nothing in it can be overridden on its own.</summary>
        public override void OnUpdateSelected(BaseEventData eventData)
        {
            if (!isFocused) return;
            bool consumed = false;
            while (Event.PopEvent(_event)) consumed |= Take(_event);
            if (consumed) Redraw();
            eventData.Use();
        }

        /// <summary>For checks: one frame's events, in order.</summary>
        internal void TakeAll(params Event[] events) { bool consumed = false; foreach (var e in events) consumed |= Take(e); if (consumed) Redraw(); }

        private void Redraw() { UpdateLabel(); _composing = Composition.Length > 0; }

        /// <summary>(A composition ended by a click elsewhere: the next key typed here is a key.)</summary>
        public override void OnDeselect(BaseEventData eventData) { base.OnDeselect(eventData); _composing = false; }

        /// <summary>One event, as InputField takes it; true when it was the box's. (For checks too: they hand one in.)</summary>
        internal bool Take(Event e)
        {
            bool consumed = false;
            if (e.rawType == EventType.KeyDown)
            {
                // On a Mac the end of a composition (an accent, an input method) sends extra empty events: all dropped, until a
                // key with something in it or the end of this frame's events (Redraw).
                if (_composing && Composition.Length == 0 && e.character == 0 && e.modifiers == EventModifiers.None) return true;
                if (EnterKey.IsAltEnter(e) || EnterKey.IsKeypadEcho(e)) return true;
                if (KeyPressed(e) == EditState.Finish)
                {
                    if (!wasCanceled) SendOnSubmit();
                    DeactivateInputField();
                    return true;
                }
                Redraw();
                consumed = true;
            }
            if ((e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand) && e.commandName == "SelectAll") { SelectAll(); consumed = true; }
            return consumed;
        }
    }
}
