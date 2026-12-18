using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Presentation
{
    /// <summary>
    /// A duelist's short tag for the board's small boxes (the RECENT strip, the history drawer, callouts and chain rows)
    /// when you watch a duel: the first name, upper case, at most 8 characters. docs/dev/BOARD-STAGE1-SPEC-2026-12-17.md
    /// item 6 (design note B, rules 1 and 2).
    /// </summary>
    public static class OwnerTags
    {
        /// <summary>Leading words skipped while another word follows ("Captain Mae Tolliver" is MAE, not CAPTAIN).</summary>
        public static readonly IReadOnlyList<string> Titles = new[]
        {
            "Captain", "Professor", "Sir", "Lady", "King", "Count", "Baron", "Duchess", "Emperor", "Coach", "Chef", "Commander",
            "Sister", "Agent", "Warden", "Patron", "Sage", "Mage", "Archmage", "Maestra", "Grandmaster", "Ringmaster",
            "Trapmaster", "Puppetmistress", "Harpist", "Abomination",
        };

        /// <summary>Longest tag kept whole; a longer first name is cut to 7 and "…".</summary>
        public const int MaxLength = 8;

        /// <summary>Test switch (`--board-words-test --mutant six`): the old cut, the first word to 6 letters.</summary>
        internal static bool DebugSixLetters;

        /// <summary>
        /// A duelist's short tag for small boxes: first name (titles skipped), upper case, at most 8 characters
        /// (longer: 7 + "…"). "" for an empty name. A tag pair ("Rhea &amp; Mika") gives the first of the two.
        /// </summary>
        public static string Short(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var team = name.Split(new[] { " & " }, StringSplitOptions.None)[0];
            var words = team.Replace("\"", "").Replace("“", "").Replace("”", "")
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "";
            if (DebugSixLetters)
            {
                var first = words[0].ToUpperInvariant();
                return first.Length > 6 ? first.Substring(0, 6) : first;
            }
            int at = 0;
            while (at < words.Length - 1 && Titles.Any(t => string.Equals(t, words[at], StringComparison.OrdinalIgnoreCase))) at++;
            var tag = words[at].ToUpperInvariant();
            return tag.Length > MaxLength ? tag.Substring(0, MaxLength - 1) + "…" : tag;
        }
    }
}
