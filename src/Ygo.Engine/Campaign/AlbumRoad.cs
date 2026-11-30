using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// The Album's Road page (JAK-45; docs/dev/ROAD-PAGE-SPEC-2026-11-30.md): the spread <see cref="SpreadId"/>, 11 pockets, one
    /// per Road Rank 0-10, each filled only by the keepsake copy <c>road:&lt;rank&gt;</c> (<see cref="Keepsakes"/>,
    /// <see cref="CardUnlocks.GiveKeepsake"/>). It opens when the Road's invite scene is seen, or when any Road keepsake was given
    /// (so an earned card can never be hidden). Reveal keys (<see cref="RevealPrefix"/>) mark a pocket's one-time reveal as played.
    /// Moves no DP, writes no ledger line, gives no card.
    /// </summary>
    public static class AlbumRoad
    {
        public const string SpreadId = "the-road";
        /// <summary>ENDGAME-SPEC: the Road's invite scene id (not written yet).</summary>
        public const string InviteScene = "road-invite";
        /// <summary>Seen "album-road:&lt;rank&gt;": that pocket's reveal has played.</summary>
        public const string RevealPrefix = "album-road:";
        /// <summary>Seen: Kit's first-reveal status line was shown.</summary>
        public const string FirstTip = "album-tip:road-first";
        public const string FirstTipLine = "First one's open. That's yours, from the road. Ten to go, partner.";

        /// <summary>"road:&lt;rank&gt;".</summary>
        public static string KeepsakeId(int rank) => Keepsakes.RoadPrefix + rank;

        /// <summary>
        /// Whether the page is open: the invite scene was seen, or any Road keepsake was given on this save. Read from Seen keys
        /// only (<see cref="CardUnlocks.GiveKeepsake"/> always writes <c>keepsake:road:&lt;n&gt;</c>), never the collection: the cheap
        /// stamp check asks it after every shop, trader, van, desk and duel result.
        /// </summary>
        public static bool IsOpen(Profile p)
        {
            if (p.Seen.Contains(InviteScene)) return true;
            for (int rank = 0; rank < Keepsakes.RoadRanks; rank++)
                if (p.Seen.Contains(Keepsakes.SeenKey(KeepsakeId(rank)))) return true;
            return false;
        }

        /// <summary>Whether a rank's keepsake was given (its Seen key, or a copy carrying it): filled or Gone.</summary>
        public static bool Earned(Profile p, int rank) => Keepsakes.Given(p, KeepsakeId(rank));

        /// <summary>The copy carrying the rank's keepsake id, or null.</summary>
        public static CardCopy? CopyOf(Profile p, int rank) => Keepsakes.Find(p, KeepsakeId(rank));

        /// <summary>How many ranks have their copy in the collection (0-11).</summary>
        public static int Filled(Profile p)
        {
            var held = Held(p);
            int n = 0;
            for (int rank = 0; rank < Keepsakes.RoadRanks; rank++)
                if (held[rank]) n++;
            return n;
        }

        /// <summary>Which ranks have their copy in the collection, by one pass over it.</summary>
        private static bool[] Held(Profile p)
        {
            var held = new bool[Keepsakes.RoadRanks];
            var col = p.Collection;
            foreach (var code in col.Codes)
            {
                var copies = col.CopiesOf(code);
                for (int k = 0; k < copies.Count; k++)
                {
                    var id = copies[k].Keepsake;
                    if (id.Length > Keepsakes.RoadPrefix.Length && Keepsakes.ValidId(id) && id.StartsWith(Keepsakes.RoadPrefix, StringComparison.Ordinal))
                        held[int.Parse(id.Substring(Keepsakes.RoadPrefix.Length), CultureInfo.InvariantCulture)] = true;
                }
            }
            return held;
        }

        /// <summary>"album-road:&lt;rank&gt;".</summary>
        public static string RevealKey(int rank) => RevealPrefix + rank;

        /// <summary>The ranks whose copy is in the collection and whose reveal hasn't played, ascending.</summary>
        public static IReadOnlyList<int> ToReveal(Profile p)
        {
            var held = Held(p);
            var list = new List<int>();
            for (int rank = 0; rank < Keepsakes.RoadRanks; rank++)
                if (held[rank] && !p.Seen.Contains(RevealKey(rank))) list.Add(rank);
            return list;
        }

        /// <summary>Records a rank's reveal as played; false when it was already recorded or the rank has no copy.</summary>
        public static bool MarkRevealed(Profile p, int rank)
        {
            if (rank < 0 || rank >= Keepsakes.RoadRanks || CopyOf(p, rank) == null) return false;
            return p.Seen.Add(RevealKey(rank));
        }

        // ---- Words (ALBUM-NEXT-LINES 6; the separator is U+00B7, as the Album's other lips) ----

        /// <summary>A filled pocket's lip: "Road Rank {n}".</summary>
        public static string LipWords(int rank) => "Road Rank " + rank;

        /// <summary>A sealed pocket's words: "Road Rank {n} · ?????".</summary>
        public static string SealedWords(int rank) => LipWords(rank) + " · ?????";

        /// <summary>A Gone pocket's words: "{card} · Gone", or "Road Rank {n} · Gone" with no name.</summary>
        public static string GoneWords(int rank, string? cardName) =>
            (string.IsNullOrEmpty(cardName) ? LipWords(rank) : cardName) + " · Gone";
    }
}
