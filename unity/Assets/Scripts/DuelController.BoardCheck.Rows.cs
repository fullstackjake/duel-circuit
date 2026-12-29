using System;
using System.Collections.Generic;
using System.Linq;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardrows &lt;prefix&gt;[,&lt;prefix&gt;...]` (only with -boardcheck): the board check runs only the stages that can
    /// hold a row whose id starts with one of the prefixes (case-sensitive: `FB-`, `F-9`, `S1-7`), and skips the opening
    /// duel's own rows (they have no id). A row's id is its first word; a stage's closing line ("FB rows put the window back")
    /// counts as its stem plus "-", so `FB-` selects it. Rows of a stage that runs are all logged as usual (a mutant may
    /// break a neighbour: that is worth seeing); the closing line says how many selected rows ran, and 0 is a FAIL.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The prefixes of `-boardrows`, or null without the flag (everything runs, as before).</summary>
        private static IReadOnlyList<string>? BoardRowFilter()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-boardrows");
            if (i < 0) return null;
            string raw = i + 1 < args.Length ? args[i + 1] : "";
            return raw.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        }

        /// <summary>Whether a row's text (its id first) is one the filter selects.</summary>
        private static bool BoardRowSelected(IReadOnlyList<string> filter, string what)
        {
            int space = what.IndexOf(' ');
            string id = space < 0 ? what : what.Substring(0, space);
            if (id.Length == 0 || !char.IsUpper(id[0])) return false;
            foreach (var p in filter)
                if (id.StartsWith(p, StringComparison.Ordinal) || (id + "-").StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Whether a stage whose row ids start with one of <paramref name="stems"/> (e.g. "S3" and "S3a" for stage 3a) can
        /// hold a selected row: a prefix inside the stem's family ("S3-12" for "S3") or wider than it ("S", "F" for "FB").
        /// </summary>
        private static bool BoardStageOn(IReadOnlyList<string>? filter, params string[] stems)
        {
            if (filter == null) return true;
            // The palette's rows (`INK-`, JAK-214) run at the end of the hit effects' stage (BoardHitRows), so a filter that
            // selects them turns that stage on; the stage itself runs only the half the filter asks for.
            if (stems.Length == 1 && stems[0] == "HE" && BoardStageOn(filter, "INK")) return true;
            foreach (var p in filter)
                foreach (var s in stems)
                    if (p == s || p.StartsWith(s + "-", StringComparison.Ordinal) || (s + "-").StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
