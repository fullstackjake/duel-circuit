using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The deck editor's bar colours (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md 3.2, JAK-87): Save's blue (also every editor
    /// dialog's main button) and one fill / text / icon set per button group. The same in both themes, like <c>T.Primary</c>:
    /// each pair keeps AA contrast on its own fill, and the groups sit on the editor's Base.
    /// </summary>
    internal static class EditorPalette
    {
        /// <summary>Save, every dialog's main button (white text 5.17:1; 4.86:1 under the hover tint).</summary>
        public static readonly Color Action = Ui.Hex("#2563EB");
        /// <summary>Your decks: New, Decks…, Copy.</summary>
        public static readonly Color DecksFill = Ui.Hex("#22355C"), DecksText = Ui.Hex("#E8ECF4"), DecksIcon = Ui.Hex("#8FB8FF");
        /// <summary>Check this deck: Sort, Test hand (white text).</summary>
        public static readonly Color CheckFill = Ui.Hex("#17524D"), CheckIcon = Ui.Hex("#8FE8DA");
        /// <summary>Build for me: Recipe, Build around card, Auto-fix (white text).</summary>
        public static readonly Color BuildFill = Ui.Hex("#4A3A82"), BuildIcon = Ui.Hex("#D6C8FF");
        /// <summary>Removes cards: Clear deck and the questions' Delete deck / Clear deck (no fill, this edge, this text).</summary>
        public static readonly Color RemoveEdge = Ui.Hex("#F08A84"), RemoveText = Ui.Hex("#FFB3AE");
    }
}
