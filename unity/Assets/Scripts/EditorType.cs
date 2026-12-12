using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The deck editor's type sizes (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md 4.4, owner decision 2): nothing in the
    /// editor is smaller than <see cref="Floor"/>; reading text (card text, the detail block, the odds, the test result) also
    /// follows the Card text size setting (<see cref="FxSettings.TextScale"/>).
    /// </summary>
    internal static class EditorType
    {
        /// <summary>
        /// The editor's smallest size, at the 1080-unit canvas (12 px at 720 and at 1280x800). A property, not a constant, so
        /// the check mutant "type:floor14" (DeckEditor.DebugMutant) can lower it: use it where a value is read at run time,
        /// never where C# needs a constant (an attribute, a default argument, a switch label).
        /// </summary>
        public static int Floor => DeckEditor.DebugMutant == "type:floor14" ? 14 : 18;

        /// <summary>The Card text size setting's factor (1 under the check mutant "type:noscale").</summary>
        public static float Scale => DeckEditor.DebugMutant == "type:noscale" ? 1f : FxSettings.TextScale;

        /// <summary>A reading size: at least <see cref="Floor"/>, then scaled by the Card text size setting.</summary>
        public static int Reading(int size) => Mathf.RoundToInt(Mathf.Max(size, Floor) * Scale);

        /// <summary>A role's size, lifted to <see cref="Floor"/>.</summary>
        public static int Size(TextRole role) => Mathf.Max(UiTheme.Size(role), Floor);

        /// <summary>
        /// Lifts a text to the floor: its fontSize and resizeTextMinSize to at least <see cref="Floor"/>; with
        /// <paramref name="reading"/>, its fontSize to <see cref="Reading"/> of it.
        /// </summary>
        public static void Lift(Text text, bool reading = false)
        {
            text.fontSize = reading ? Reading(text.fontSize) : Mathf.Max(text.fontSize, Floor);
            text.resizeTextMinSize = Mathf.Max(text.resizeTextMinSize, Floor);
            if (text.resizeTextMaxSize < text.resizeTextMinSize) text.resizeTextMaxSize = text.fontSize;
        }
    }
}
