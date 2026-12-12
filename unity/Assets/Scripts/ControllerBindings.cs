using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YgoCampaign.Game
{
    public enum PadAction { Select, RightClick, Back, Extra, PagePrev, PageNext, Pause, Ask, CheckField, Terms, SwitchStyle, Reader }

    /// <summary>
    /// Which controller button does what, a saved setting. Buttons are named by their place on the pad (the Input
    /// System's names: buttonSouth is A on Xbox, Cross on PlayStation, B on Switch), shown with the names of the pad's family
    /// (<see cref="PadSettings.Family"/>: Settings > Button names, or the pad in use).
    /// Binding a button that another action has swaps the two, so every action keeps a button.
    /// </summary>
    public static class ControllerBindings
    {
        /// <summary>The buttons you can bind (the stick moves the cursor and the d-pad jumps it, so they stay put).</summary>
        public static readonly string[] Buttons =
        {
            "buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder",
            "leftTrigger", "rightTrigger", "start", "select", "leftStickPress", "rightStickPress",
        };

        public static readonly IReadOnlyDictionary<PadAction, string> Defaults = new Dictionary<PadAction, string>
        {
            [PadAction.Select] = "buttonSouth", [PadAction.RightClick] = "buttonWest", [PadAction.Back] = "buttonEast",
            [PadAction.Extra] = "buttonNorth", [PadAction.PagePrev] = "leftShoulder", [PadAction.PageNext] = "rightShoulder",
            [PadAction.Pause] = "start", [PadAction.Ask] = "leftTrigger", [PadAction.CheckField] = "rightTrigger", [PadAction.Terms] = "select",
            [PadAction.SwitchStyle] = "leftStickPress", [PadAction.Reader] = "rightStickPress",
        };

        /// <summary>Checks set this false so remapping in a test never touches your saved buttons.</summary>
        public static bool Persist = true;

        private static Dictionary<PadAction, string>? _map;

        private static Dictionary<PadAction, string> Map
        {
            get
            {
                if (_map != null) return _map;
                return _map = Load(action => Persist ? PlayerPrefs.GetString("pad." + action, "") : "");
            }
        }

        /// <summary>
        /// The buttons from what was saved for each action ("" when nothing). A damaged save that gives two actions one button
        /// falls back to the defaults. An action with no saved button (one added since the save was written: Switch style)
        /// gets its default when that's free, else the first free button, so the buttons saved for the others stay as they are
        /// (an old save that bound R3 to something keeps it, and Read card gets the button left free).
        /// </summary>
        public static Dictionary<PadAction, string> Load(Func<PadAction, string> saved)
        {
            var map = new Dictionary<PadAction, string>();
            var unsaved = new List<PadAction>();
            foreach (var (action, _) in Defaults)
            {
                var button = saved(action);
                if (Buttons.Contains(button)) map[action] = button;
                else unsaved.Add(action);
            }
            if (map.Values.Distinct().Count() != map.Count) return Defaults.ToDictionary(p => p.Key, p => p.Value);
            foreach (var action in unsaved)
            {
                var button = Defaults[action];
                if (map.ContainsValue(button)) button = Buttons.First(b => !map.ContainsValue(b));
                map[action] = button;
            }
            return map;
        }

        public static string Get(PadAction action) => Map[action];

        public static void Bind(PadAction action, string button)
        {
            if (!Buttons.Contains(button)) return;
            var other = Map.FirstOrDefault(p => p.Value == button && p.Key != action);
            if (other.Value != null) Map[other.Key] = Map[action];
            Map[action] = button;
            Version++;
            Save();
        }

        public static void Reset()
        {
            _map = Defaults.ToDictionary(p => p.Key, p => p.Value);
            Version++;
            Save();
        }

        private static void Save()
        {
            if (!Persist) return;
            foreach (var (action, button) in Map) PlayerPrefs.SetString("pad." + action, button);
            PlayerPrefs.Save();
        }

        /// <summary>For checks: forget the loaded buttons (reloads them, from the save if Persist).</summary>
        public static void Reload() { _map = null; Version++; }

        /// <summary>Bumped when a button changes: the cached hint lines are made again.</summary>
        public static int Version { get; private set; }
        private static readonly Dictionary<string, (int version, PadFamily family, string text)> Lines = new Dictionary<string, (int, PadFamily, string)>();

        /// <summary>
        /// A hint line made once per binding change and pad family (the strip asks every frame: no garbage each time).
        /// <paramref name="make"/> should capture nothing (a static lambda), so asking allocates nothing either.
        /// </summary>
        public static string Cached(string id, Func<string> make)
        {
            var family = PadSettings.Family;
            if (Lines.TryGetValue(id, out var line) && line.version == Version && line.family == family) return line.text;
            var text = make();
            Lines[id] = (Version, family, text);
            return text;
        }

        /// <summary>A button's name in the hints, in the pad family's words (Xbox: A, B, LB...; PlayStation: Cross, Circle, L1...).</summary>
        public static string Label(string button) => PadSettings.ButtonName(button, PadSettings.Family);

        public static string Label(PadAction action) => Label(Get(action));

        public static string Name(PadAction action) => action switch
        {
            PadAction.Select => "Select / choose",
            PadAction.RightClick => "Right-click / second action",
            PadAction.Back => "Back / cancel",
            PadAction.Extra => "Extra action",
            PadAction.PagePrev => "Previous page",
            PadAction.PageNext => "Next page",
            PadAction.Pause => "Pause",
            PadAction.CheckField => "Check field",
            PadAction.Terms => "Card terms",
            PadAction.SwitchStyle => "Switch style",
            PadAction.Reader => "Read card",
            _ => "Ask to chain",
        };

        public static string Help(PadAction action) => action switch
        {
            PadAction.Select => "Clicks what the cursor is on (Highlight: chooses the framed item); hold it and move to drag a card.",
            PadAction.RightClick => "Right-clicks: a card's side panel and other second actions.",
            PadAction.Back => "Declines, cancels or closes, and puts the cursor back on the card you came from. In a duel with nothing open: "
                              + "on your turn it opens the phase bar; on the opponent's, hold it to skip to your turn.",
            PadAction.Extra => "The screen's extra action (the deck editor: favorite a card). In a duel: the full card reader for the card "
                               + "you're on, as Read card; again closes it.",
            PadAction.PagePrev => "The previous page of choices or cards.",
            PadAction.PageNext => "The next page of choices or cards.",
            PadAction.Pause => "Pauses and resumes a duel you're watching.",
            PadAction.CheckField => "Hold it to hide whatever covers the board (a question, a picker, a menu) and look at the field.",
            PadAction.Terms => "Explains the next blue term in the card detail's text (each press, the next one).",
            PadAction.SwitchStyle => "Hold it (about half a second) to switch the controller style between Highlight and Cursor, on any screen. A click does nothing.",
            PadAction.Reader => $"In a duel, opens the full card reader for the card you're on (Highlight) or the card the detail shows; again closes it. "
                                + $"{Label(PadAction.Extra)} (Extra action) does the same.",
            _ => "Hold it to be asked \"Chain?\" at the next chance, whatever the Chain setting.",
        };

        /// <summary>The Cursor style's hint line along the bottom of the screen while the controller is in use.</summary>
        public static string Legend() => Cached("cursor", () =>
            $"{Label(PadAction.Select)}  select  ·  hold {Label(PadAction.Select)}  drag  ·  {Label(PadAction.RightClick)}  right-click / Side  ·  "
            + $"{Label(PadAction.Back)}  back  ·  D-pad  jump  ·  {Label(PadAction.PagePrev)} / {Label(PadAction.PageNext)}  page  ·  hold {Label(PadAction.CheckField)}  check field  ·  {Label(PadAction.Terms)}  card terms  ·  {Label(PadAction.Pause)}  pause");

        /// <summary>
        /// The Cursor style's hint line over a duel (JAK-116): B is the phase bar on your turn with nothing open and, held, the skip
        /// on theirs; the Extra action reads the card.
        /// </summary>
        public static string DuelLegend() => Cached("cursor.duel", () =>
            $"{Label(PadAction.Select)}  select  ·  {Label(PadAction.Back)}  back / phases  ·  hold {Label(PadAction.Back)}  skip turn  ·  {Label(PadAction.Extra)}  details  ·  "
            + $"{Label(PadAction.RightClick)}  right-click / Side  ·  D-pad  jump  ·  {Label(PadAction.PagePrev)} / {Label(PadAction.PageNext)}  page  ·  hold {Label(PadAction.CheckField)}  check field  ·  {Label(PadAction.Pause)}  pause");

        /// <summary>The Cursor style's line (over a duel: <see cref="DuelLegend"/>) with the Switch style button's hint after it.</summary>
        public static string LegendWithSwitch(bool duel = false) => duel
            ? Cached("cursor.duel+switch", () => DuelLegend() + "  ·  " + SwitchHint(PadStyle.Highlight))
            : Cached("cursor+switch", () => Legend() + "  ·  " + SwitchHint(PadStyle.Highlight));

        /// <summary>The hint for the Switch style button (held: a click does nothing), added to the Cursor style's line when it fits.</summary>
        public static string SwitchHint(PadStyle to) => to == PadStyle.Highlight
            ? Cached("switch.highlight", () => $"hold {Label(PadAction.SwitchStyle)}  highlight style")
            : Cached("switch.cursor", () => $"hold {Label(PadAction.SwitchStyle)}  cursor style");

        /// <summary>The Highlight style's hint line (seven entries at most), on a screen it covers with no hints of its own.</summary>
        public static string HighlightLegend() => Cached("highlight", () =>
            $"{Label(PadAction.Select)}  choose  ·  {Label(PadAction.Back)}  back  ·  D-pad / stick  move  ·  {Label(PadAction.RightClick)}  second action  ·  "
            + $"{Label(PadAction.PagePrev)} / {Label(PadAction.PageNext)}  page  ·  {SwitchHint(PadStyle.Cursor)}");

        /// <summary>
        /// The Highlight style on a screen it doesn't cover yet: the pointer is used there, and the hints say so (before the
        /// screen's own hints, or the pointer's short ones).
        /// </summary>
        public static string PointerHereLegend(string? own, bool highlight = false)
        {
            // A screen with a keyboard highlight of its own (the Album): its d-pad moves that highlight, as in the Cursor style.
            if (highlight && own == null)
                return Cached("pointer.highlight", () => $"Pointer used here; the D-pad moves the highlight  ·  {Label(PadAction.Select)}  choose  ·  "
                                                          + $"{Label(PadAction.Back)}  back  ·  {SwitchHint(PadStyle.Cursor)}");

            if (own == null)
                return Cached("pointer", () => $"Pointer used here  ·  stick  move  ·  {Label(PadAction.Select)}  click  ·  D-pad  jump  ·  {Label(PadAction.Back)}  back  ·  "
                                                + $"{Label(PadAction.RightClick)}  right-click  ·  {SwitchHint(PadStyle.Cursor)}");
            if (!ReferenceEquals(own, _ownLine) || highlight != _ownHighlight)
            {
                _ownLine = own;
                _ownHighlight = highlight;
                _ownText = "Pointer used here" + (highlight && !own.Contains("D-pad") ? "; the D-pad moves the highlight" : "") + "  ·  " + own;
            }
            return _ownText;
        }
        private static string? _ownLine;
        private static string _ownText = "";
        private static bool _ownHighlight;

        // ---- Remapping: the next button pressed is bound ---------------------------------------------------

        /// <summary>The action waiting for a button press (Settings), or null.</summary>
        public static PadAction? Capturing { get; private set; }
        public static float CaptureUntil { get; private set; }
        private static Action? _captured;

        /// <summary>Waits (up to 8 seconds) for the next controller button and binds it to the action.</summary>
        public static void BeginCapture(PadAction action, Action done)
        {
            Capturing = action;
            CaptureUntil = Time.unscaledTime + 8f;
            _captured = done;
        }

        /// <summary>Ends the wait: binds the button if one was pressed (null: it timed out or was cancelled).</summary>
        public static void EndCapture(string? button)
        {
            if (Capturing is PadAction action && button != null) Bind(action, button);
            Capturing = null;
            var done = _captured;
            _captured = null;
            done?.Invoke();
        }
    }
}
