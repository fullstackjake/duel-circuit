using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Odile's notebook (JAK-160, docs/dev/RARITY-HUNT-SPEC-2026-12-24.md section 2.4): for each card at each rarity, the tries
    /// at the Grading Desk since the last one that landed, shared by every copy of that printing. Two counts: tries for a 9
    /// (a copy that can make a 9 but hasn't slabbed one) and gem tries (a copy cracked out of a slab 9). The try marked
    /// "sure by" lands (<see cref="GradingDesk.NineSureBy"/>, <see cref="GemTiers.Odds"/>), and a landing sets its count back
    /// to 0. Saved as "notebook &lt;code&gt; &lt;rarity&gt; &lt;nine misses&gt; &lt;gem misses&gt;" (only pages with a count); an older save
    /// has none, so every count starts at 0.
    /// </summary>
    public sealed class GradeNotebook
    {
        public const string Key = "notebook";

        /// <summary>One printing's page: tries since the last 9, and gem tries since the last 10.</summary>
        public struct Page
        {
            public int Nines, Gems;
        }

        /// <summary>
        /// The most a count holds (above every sure-by, so the sure try still lands): a hand-edited count of 2,147,483,647 would
        /// otherwise overflow at "try n + 1". Set and Read clamp to it.
        /// </summary>
        public const int MaxCount = 999;

        private readonly Dictionary<(uint code, Rarity rarity), Page> _pages = new Dictionary<(uint, Rarity), Page>();

        /// <summary>A printing's page (both 0 when it has none).</summary>
        public Page Of(uint code, Rarity rarity) => _pages.TryGetValue((code, rarity), out var p) ? p : default;

        /// <summary>Sets a printing's page (a page of two 0s is dropped).</summary>
        public void Set(uint code, Rarity rarity, Page page)
        {
            page.Nines = Math.Max(0, Math.Min(MaxCount, page.Nines));
            page.Gems = Math.Max(0, Math.Min(MaxCount, page.Gems));
            if (page.Nines == 0 && page.Gems == 0) _pages.Remove((code, rarity));
            else _pages[(code, rarity)] = page;
        }

        public IReadOnlyDictionary<(uint code, Rarity rarity), Page> Pages => _pages;

        public void Write(StringBuilder sb)
        {
            foreach (var p in _pages.OrderBy(p => p.Key.code).ThenBy(p => p.Key.rarity))
                sb.AppendLine($"notebook {p.Key.code} {p.Key.rarity} {p.Value.Nines} {p.Value.Gems}");
        }

        /// <summary>
        /// Reads a "notebook" line's words after the key. A malformed line is skipped; negative counts read as 0, counts over <see cref="MaxCount"/> as that; a printing on two
        /// lines (a card saved under its old and new id) keeps the larger of each count.
        /// </summary>
        public void Read(string[] parts)
        {
            if (parts.Length < 4 || !uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code) || code == 0
                || !Enum.TryParse<Rarity>(parts[1], false, out var rarity) || !Enum.IsDefined(typeof(Rarity), rarity)
                || !int.TryParse(parts[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var nines)
                || !int.TryParse(parts[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var gems)) return;
            var was = Of(code, rarity);
            Set(code, rarity, new Page { Nines = Math.Max(was.Nines, nines), Gems = Math.Max(was.Gems, gems) });
        }
    }
}
