using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Which copies a deck plays (docs/dev/KEEP-COPIES-SPEC-2026-11-28.md section 3, "Pins"): a deck's optional "#pins" note
    /// holds, per base card, the copies picked for it in pick order: (base code, k) to a copy id, k = 0 for the first pick
    /// (alternate artworks count as their base card). <see cref="Collection.Assign(Deck, Data.ICardDataProvider)"/> places a
    /// card's picks into the slots they fit, so a sort, a removal or a text switch never loses one. A pick is a preference,
    /// not a lock (the copy can still be sold, graded or staked, and its slot then falls back best-first; a copy bought back
    /// off Moth's rail keeps its id, so its pick plays again). Side deck slots have no pins. Saved as
    /// "#pins &lt;code&gt;:&lt;k&gt;:&lt;id&gt; ..." (sorted), so it travels with the deck file (rename, Save as, copy); a build without
    /// pins drops the line, and a deck without it plays best-first, as before.
    /// </summary>
    public static class CopyPins
    {
        public const string NoteKey = "pins";

        /// <summary>(base code, pick order k) to copy id, from the deck's #pins note ("" or absent: none). Malformed entries are skipped.</summary>
        public static Dictionary<(uint code, int k), int> Read(Deck deck)
        {
            var pins = new Dictionary<(uint code, int k), int>();
            var note = deck.Note(NoteKey);
            if (note.Length == 0) return pins;
            foreach (var token in note.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var f = token.Split(':');
                if (f.Length != 3 || !uint.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                    || !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out var k)
                    || !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out var id) || code == 0 || id <= 0) continue;
                pins[(code, k)] = id;
            }
            return pins;
        }

        /// <summary>Writes the deck's #pins note (by code, then k); an empty map removes the note.</summary>
        public static void Write(Deck deck, IReadOnlyDictionary<(uint code, int k), int> pins)
        {
            var valid = pins.Where(p => p.Key.code != 0 && p.Key.k >= 0 && p.Value > 0).OrderBy(p => p.Key.code).ThenBy(p => p.Key.k).ToList();
            if (valid.Count == 0)
            {
                deck.Notes.Remove(NoteKey);
                return;
            }
            var sb = new StringBuilder();
            foreach (var p in valid)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(p.Key.code.ToString(CultureInfo.InvariantCulture)).Append(':').Append(p.Key.k.ToString(CultureInfo.InvariantCulture))
                  .Append(':').Append(p.Value.ToString(CultureInfo.InvariantCulture));
            }
            deck.Notes[NoteKey] = sb.ToString();
        }

        /// <summary>Copy ids pinned by any of these decks (for Sell spares).</summary>
        public static HashSet<int> PinnedIds(IEnumerable<Deck> decks)
        {
            var ids = new HashSet<int>();
            foreach (var deck in decks)
                foreach (var id in Read(deck).Values) ids.Add(id);
            return ids;
        }
    }
}
