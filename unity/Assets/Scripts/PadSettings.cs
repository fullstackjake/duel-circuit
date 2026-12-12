using System;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>The two ways to play with a controller (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.1).</summary>
    public enum PadStyle
    {
        /// <summary>The left stick moves a pointer that A clicks; the d-pad jumps it (the first style).</summary>
        Cursor,
        /// <summary>The d-pad or the left stick moves a frame from item to item and A chooses (<see cref="PadFocus"/>); the default
        /// since the duel board is covered (C2, owner decision 2).</summary>
        Highlight,
    }

    /// <summary>Which names the button hints use: the pad's own (Auto) or a family chosen in Settings.</summary>
    public enum PadNames { Auto, Xbox, PlayStation, Nintendo }

    /// <summary>The families of button names (positions, not meanings: the bottom face button confirms on every pad).</summary>
    public enum PadFamily { Xbox, PlayStation, Nintendo }

    /// <summary>
    /// The controller's saved settings besides the bindings: the style (PlayerPrefs <c>pad.style</c>, Highlight when nothing
    /// was saved; a saved "Cursor" stays Cursor) and the button names (<c>pad.names</c>, Auto by default). Checks set
    /// <see cref="Persist"/> false: then nothing is read from or written to the saved values, as
    /// <see cref="ControllerBindings.Persist"/> does for the buttons, and the style is <see cref="CheckStyle"/> (Cursor: the
    /// app checks were written for it) until a check chooses one.
    /// </summary>
    public static class PadSettings
    {
        public const PadStyle DefaultStyle = PadStyle.Highlight;
        private const string StyleKey = "pad.style", NamesKey = "pad.names";

        /// <summary>Checks set this false so a test never reads or writes your saved style and names.</summary>
        public static bool Persist = true;

        /// <summary>
        /// The style while <see cref="Persist"/> is off and nothing was chosen (DuelController.InitPad sets Cursor for every check
        /// run: the checks were written for it); null: <see cref="DefaultStyle"/>.
        /// </summary>
        public static PadStyle? CheckStyle;

        /// <summary>For checks: what the saved style reads as (in place of PlayerPrefs; null: PlayerPrefs). Writing is never redirected.</summary>
        public static Func<string?>? DebugSavedStyle;

        private static PadStyle? _style;
        private static PadNames? _names;

        /// <summary>Raised when the style changes (Settings, the Switch style button).</summary>
        public static event Action? StyleChanged;

        public static PadStyle Style
        {
            get => _style ??= Persist ? ParseStyle(DebugSavedStyle != null ? DebugSavedStyle() : PlayerPrefs.GetString(StyleKey, "")) : CheckStyle ?? DefaultStyle;
            set
            {
                if (_style == value) return;
                _style = value;
                if (Persist) { PlayerPrefs.SetString(StyleKey, value.ToString()); PlayerPrefs.Save(); }
                StyleChanged?.Invoke();
            }
        }

        public static PadNames Names
        {
            get => _names ??= Persist ? ParseNames(PlayerPrefs.GetString(NamesKey, "")) : PadNames.Auto;
            set
            {
                _names = value;
                if (Persist) { PlayerPrefs.SetString(NamesKey, value.ToString()); PlayerPrefs.Save(); }
            }
        }

        /// <summary>A saved style: "Highlight" or "Cursor" as saved; "" (nothing saved) or anything unknown: the default, Highlight.</summary>
        public static PadStyle ParseStyle(string? saved) =>
            string.Equals(saved, nameof(PadStyle.Highlight), StringComparison.Ordinal) ? PadStyle.Highlight
            : string.Equals(saved, nameof(PadStyle.Cursor), StringComparison.Ordinal) ? PadStyle.Cursor
            : DefaultStyle;

        public static PadNames ParseNames(string? saved) =>
            Enum.TryParse<PadNames>(saved ?? "", out var n) && Enum.IsDefined(typeof(PadNames), n) ? n : PadNames.Auto;

        /// <summary>For checks: forget the loaded values (reloads them, from the save if Persist).</summary>
        public static void Reload()
        {
            _style = null;
            _names = null;
        }

        public static void ToggleStyle() => Style = Style == PadStyle.Cursor ? PadStyle.Highlight : PadStyle.Cursor;

        /// <summary>
        /// Says the style now ("Controller style: Cursor"), for about 2 seconds (ControllerSupport sets it: its overlay's message).
        /// The Switch style button's hold and Settings' own toggle call it; a check setting <see cref="Style"/> doesn't.
        /// </summary>
        public static Action? Announcer;

        /// <summary>Settings' Controller style row: the other style, and the message saying which.</summary>
        public static void ToggleStyleAndSay()
        {
            ToggleStyle();
            Announcer?.Invoke();
        }

        /// <summary>
        /// For checks (`-padmutant fb:&lt;name&gt;`, JAK-116's -padcheck rows F1 to F6): one of the owner's 2026-12-12 controller changes
        /// switched off ("" none): fb:pointer (the Cursor style's pointer stays put when a card's options open), fb:ydetails (Y opens
        /// the phase bar or skips, as before), fb:bphases (B with nothing open does nothing), fb:holdskip (holding B never skips),
        /// fb:holdswitch (a click of the Switch style button switches, as before), fb:headerdown (Down from the campaign's header
        /// searches the whole screen, as before). Set by -padcheck from its -padmutant argument only.
        /// </summary>
        public static string DebugFbMutant = "";

        public static string StyleLabel(PadStyle style) => style == PadStyle.Highlight ? "Highlight" : "Cursor";

        public static string NamesLabel(PadNames names) => names switch
        {
            PadNames.Xbox => "Xbox",
            PadNames.PlayStation => "PlayStation",
            PadNames.Nintendo => "Nintendo",
            _ => "Auto",
        };

        /// <summary>For checks: the pad's own family as Auto would see it (null: no pad).</summary>
        public static Func<PadFamily?>? DebugPadFamily;

        /// <summary>The family whose names the hints use: the setting, or on Auto the pad in use (Xbox when unknown).</summary>
        public static PadFamily Family => Names switch
        {
            PadNames.Xbox => PadFamily.Xbox,
            PadNames.PlayStation => PadFamily.PlayStation,
            PadNames.Nintendo => PadFamily.Nintendo,
            _ => DebugPadFamily?.Invoke() ?? CurrentPadFamily(),
        };

        /// <summary>The current pad's family from its type and product name (Xbox when there's none or it's unknown).</summary>
        public static PadFamily CurrentPadFamily()
        {
#if ENABLE_INPUT_SYSTEM
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad == null) return PadFamily.Xbox;
            // Worked out once per pad (the hints ask on every frame they're drawn: no garbage each time).
            if (pad.deviceId != _familyPad)
            {
                _familyPad = pad.deviceId;
                _family = FamilyOf(pad.GetType().Name, pad.description.product, pad.description.manufacturer, pad.displayName);
            }
            return _family;
#else
            return PadFamily.Xbox;
#endif
        }

        private static int _familyPad = -1;
        private static PadFamily _family;

        /// <summary>A pad's family from what it reports about itself (type name, product, maker, display name).</summary>
        public static PadFamily FamilyOf(params string?[] names)
        {
            var all = string.Join(" ", names).ToLowerInvariant();
            if (all.Contains("dualshock") || all.Contains("dualsense") || all.Contains("playstation") || all.Contains("sony")) return PadFamily.PlayStation;
            if (all.Contains("switch") || all.Contains("nintendo") || all.Contains("joy-con") || all.Contains("pro controller")) return PadFamily.Nintendo;
            return PadFamily.Xbox;
        }

        /// <summary>
        /// A button's name in a family (by its place on the pad: buttonSouth is the bottom face button everywhere).
        /// </summary>
        public static string ButtonName(string button, PadFamily family) => family switch
        {
            PadFamily.PlayStation => button switch
            {
                "buttonSouth" => "Cross", "buttonEast" => "Circle", "buttonWest" => "Square", "buttonNorth" => "Triangle",
                "leftShoulder" => "L1", "rightShoulder" => "R1", "leftTrigger" => "L2", "rightTrigger" => "R2",
                "start" => "Options", "select" => "Create", "leftStickPress" => "L3", "rightStickPress" => "R3",
                _ => button,
            },
            PadFamily.Nintendo => button switch
            {
                "buttonSouth" => "B", "buttonEast" => "A", "buttonWest" => "Y", "buttonNorth" => "X",
                "leftShoulder" => "L", "rightShoulder" => "R", "leftTrigger" => "ZL", "rightTrigger" => "ZR",
                "start" => "Plus", "select" => "Minus", "leftStickPress" => "L3", "rightStickPress" => "R3",
                _ => button,
            },
            _ => button switch
            {
                "buttonSouth" => "A", "buttonEast" => "B", "buttonWest" => "X", "buttonNorth" => "Y",
                "leftShoulder" => "LB", "rightShoulder" => "RB", "leftTrigger" => "LT", "rightTrigger" => "RT",
                "start" => "Start", "select" => "View", "leftStickPress" => "L3", "rightStickPress" => "R3",
                _ => button,
            },
        };
    }
}
