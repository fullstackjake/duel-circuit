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

        /// <summary>Alt was down when the window came back and may have been let go elsewhere: not counted until it is seen up.</summary>
        private static bool _altStale;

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

        /// <summary>Alt (Option on a Mac) is held, on any keyboard.</summary>
        public static bool AltHeld() => AltDown() && !_altStale;

        /// <summary>Alt+Enter (Option+Return) went down this frame.</summary>
        public static bool AltEnterDown() => RawDown() && AltHeld();

        /// <summary>A text box's Return with Alt held (its own event carries the modifier).</summary>
        internal static bool IsAltEnter(Event e) => !IgnoresAlt && e.alt && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);

        /// <summary>Every frame (WindowSize): an Alt seen up is a real one again.</summary>
        internal static void Tick() { if (_altStale && !AltDown()) _altStale = false; }

        /// <summary>
        /// The window came back from another one. The Input System keeps the keys as they were (ClickSupport's IgnoreFocus), so
        /// after Alt+Tab an Alt let go over there would read as held and Enter would stay dead: such an Alt doesn't count until
        /// it is seen up. A Mac can say whether Option really is down.
        /// </summary>
        internal static void FocusBack() => _altStale = AltDown() && WindowSize.OptionReallyDown() != true;
    }

#if ENABLE_INPUT_SYSTEM
    /// <summary>The UI's input module, with Submit (Enter on the selected button, row or box) off while Alt is held (<see cref="EnterKey"/>).</summary>
    public sealed class GameInputModule : UnityEngine.InputSystem.UI.InputSystemUIInputModule
    {
        public override void Process()
        {
            bool block = eventSystem.sendNavigationEvents && EnterKey.AltEnterDown() && !EnterKey.Down();
            if (block) eventSystem.sendNavigationEvents = false; // (this frame's; a text box still gets its keys)
            try { base.Process(); }
            finally { if (block) eventSystem.sendNavigationEvents = true; }
        }
    }
#endif

    /// <summary>The game's text box: an InputField that doesn't take Alt+Enter as its Enter (no submit, no end of edit: typing goes on).</summary>
    public sealed class GameField : InputField
    {
        private readonly Event _event = new Event();
        private bool _composing;

        private string Composition => EventSystem.current != null && EventSystem.current.currentInputModule != null && EventSystem.current.currentInputModule.input != null
            ? EventSystem.current.currentInputModule.input.compositionString : UnityEngine.Input.compositionString;

        /// <summary>InputField's own loop (com.unity.ugui 2.0.0), with Alt+Enter left out: nothing in it can be overridden on its own.</summary>
        public override void OnUpdateSelected(BaseEventData eventData)
        {
            if (!isFocused) return;
            bool consumed = false;
            while (Event.PopEvent(_event)) consumed |= Take(_event);
            if (consumed) UpdateLabel();
            eventData.Use();
        }

        /// <summary>One event, as InputField takes it; true when it was the box's. (For checks too: they hand one in.)</summary>
        internal bool Take(Event e)
        {
            bool consumed = false;
            if (e.rawType == EventType.KeyDown)
            {
                // On a Mac the end of a composition (an accent, an input method) sends extra empty events: dropped.
                bool ended = _composing && Composition.Length == 0;
                _composing = Composition.Length > 0;
                if (ended && e.character == 0 && e.modifiers == EventModifiers.None) return true;
                if (EnterKey.IsAltEnter(e)) return true;
                if (KeyPressed(e) == EditState.Finish)
                {
                    if (!wasCanceled) SendOnSubmit();
                    DeactivateInputField();
                    return true;
                }
                UpdateLabel();
                consumed = true;
            }
            if ((e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand) && e.commandName == "SelectAll") { SelectAll(); consumed = true; }
            return consumed;
        }
    }
}
