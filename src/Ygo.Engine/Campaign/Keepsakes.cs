using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Keepsakes (JAK-42, docs/dev/ALBUM-NEXT-SPEC-2026-11-29.md "JAK-41 + JAK-42 build interfaces"; ALBUM-NEXT-ECONOMY 5):
    /// copies flagged <see cref="CardCopy.Keepsake"/> that can't be sold, staked, traded or graded, and that the arrival rule
    /// never counts or displaces. One today, Gus's (<see cref="GusAlbum"/>), paid when the <c>gus-last-page</c> stamp's
    /// measure holds (<see cref="GusTen"/> all complete) by <see cref="CardUnlocks.GiveGusKeepsake"/>; later the Road's
    /// <c>road:&lt;rank&gt;</c>. Each id is given once per save (<see cref="SeenKey"/>), and nothing here moves DP.
    /// </summary>
    public static class Keepsakes
    {
        /// <summary>Gus's keepsake's id (later the Road's: <see cref="RoadPrefix"/> + rank).</summary>
        public const string GusAlbum = "gus-album";
        public const string RoadPrefix = "road:";
        /// <summary>A secret's keepsake: this + the secret's id.</summary>
        public const string SecretPrefix = "secret:";
        private const int SecretIdMax = 40;
        /// <summary>How many sets "Gus's first ten" are.</summary>
        public const int GusSets = 10;
        /// <summary>Gus's slab: a 9, floor 9 (design 3.3: "the tenth point is my thumbprint").</summary>
        public const int GusSlab = 9;

        /// <summary>
        /// Gus's card, the same for everyone (design 3.3): Gaia The Fierce Knight, first printed in Legend of Blue Eyes White
        /// Dragon (the first of Gus's ten) at Ultra Rare, a plain Normal Monster that no ban list ever limited and no deck
        /// needs, and not Gus's signature (Blue-Eyes, given twice already). `--album-test` checks each of those.
        /// </summary>
        public static uint GusCard { get; } = 6368038;

        // ---- Words (ALBUM-NEXT-LINES 5.3) ----------------------------------------------------------------------------

        /// <summary>The keepsake slab's extra label line (Gus's).</summary>
        public const string GusLabel = "FROM GUS'S ALBUM";
        /// <summary>The docked panel's line on Gus's keepsake.</summary>
        public const string GusPanel = "A keepsake from Gus. It can't be sold, staked, traded or graded.";
        /// <summary>The Appraisal's "sells for" cell for a keepsake.</summary>
        public const string AppraisalCell = "Keepsake · sells for 0";
        /// <summary>The Sell desk's refusal (<see cref="SellDesk.Blocked"/>), Gus's and the Road's.</summary>
        public const string SellGus = "A keepsake from Gus: not for sale.", SellRoad = "A keepsake from the road: not for sale.";
        /// <summary>Odile at the Grading Desk (<see cref="GradingDesk.Blocked"/>; submit, crack and resubmit), Gus's and the Road's.</summary>
        public const string DeskGus = "That's Gus's slab. It stays sealed. I won't grade it again.";
        public const string DeskRoad = "A keepsake from the road. It stays the way the road gave it.";
        /// <summary>The desk's blocked line (UI words).</summary>
        public const string DeskGusUi = "A keepsake from Gus: it can't be graded or cracked.";
        /// <summary>A secret's keepsake: the Sell desk's refusal, Odile's, the desk's blocked line and the docked panel's line.</summary>
        public const string SellSecret = "A keepsake from a friend: not for sale.";
        public const string DeskSecret = "A keepsake from a friend. It stays the way it was given.";
        public const string DeskSecretUi = "A keepsake from a friend: it can't be graded or cracked.";
        public const string SecretPanel = "A keepsake from a friend. It can't be sold, staked, traded or graded.";
        /// <summary>Orvel's refusal (<see cref="Ante.Blocked"/>): quoted, as his other lines there.</summary>
        public const string OrvelRefusal = "Orvel pushes it back across the cloth. \"A keepsake. The House doesn't take those.\"";
        /// <summary>The bond trade's refusal (<see cref="CardUnlocks.Trade"/>), worded for its "No trade: {reason}." line.</summary>
        public const string TradeRefusal = "that copy is a keepsake; it can't be traded";

        /// <summary>The <see cref="Profile.Seen"/> key that marks a keepsake given ("keepsake:gus-album"): New Game+ and old builds keep it.</summary>
        public static string SeenKey(string id) => "keepsake:" + id;

        /// <summary>The Road's ranks (road:0 to road:10).</summary>
        public const int RoadRanks = 11;

        /// <summary>
        /// Whether an id is a keepsake's: <see cref="GusAlbum"/>, "road:&lt;0-10&gt;" or "secret:" and 1 to 40 of a-z, 0-9 and "-"
        /// (no other word: a copy line's 15th field that isn't one, say a set or a date shifted by a stray space, loads as an
        /// ordinary copy).
        /// </summary>
        public static bool ValidId(string? id)
        {
            if (id == GusAlbum) return true;
            if (id == null) return false;
            if (id.StartsWith(SecretPrefix, StringComparison.Ordinal))
            {
                var secret = id.Substring(SecretPrefix.Length);
                return secret.Length <= SecretIdMax && Accomplishments.ValidId(secret);
            }
            if (!id.StartsWith(RoadPrefix, StringComparison.Ordinal)) return false;
            var rank = id.Substring(RoadPrefix.Length);
            return rank.Length is 1 or 2 && rank.All(char.IsDigit) && (rank.Length == 1 || rank[0] != '0') && int.Parse(rank) < RoadRanks;
        }

        /// <summary>Whether a keepsake was given on this save (its Seen key, or a copy carrying it).</summary>
        public static bool Given(Profile profile, string id) =>
            profile.Seen.Contains(SeenKey(id)) || profile.Collection.All.Any(c => c.Keepsake == id);

        /// <summary>The copy carrying a keepsake id, or null (sold it can't be; a mod may have removed its card).</summary>
        public static CardCopy? Find(Profile profile, string id) => profile.Collection.All.FirstOrDefault(c => c.Keepsake == id);

        public static bool IsRoad(CardCopy copy) => copy.Keepsake.StartsWith(RoadPrefix, StringComparison.Ordinal);

        /// <summary>Whether a copy is a secret's keepsake.</summary>
        public static bool IsSecret(CardCopy copy) => copy.Keepsake.StartsWith(SecretPrefix, StringComparison.Ordinal);

        /// <summary>The Sell desk's and the van's refusal for a keepsake.</summary>
        public static string SellRefusal(CardCopy copy) => IsRoad(copy) ? SellRoad : IsSecret(copy) ? SellSecret : SellGus;

        /// <summary>The Grading Desk's refusal for a keepsake.</summary>
        public static string DeskRefusal(CardCopy copy) => IsRoad(copy) ? DeskRoad : IsSecret(copy) ? DeskSecret : DeskGus;

        // ---- Gus's first ten ---------------------------------------------------------------------------------------

        /// <summary>
        /// Gus's first ten (owner decision 2): the first <see cref="GusSets"/> booster sets the shop sells (<see cref="PackCatalog.Sets"/>),
        /// by release date (ties by set code). Fewer when the shop has fewer (then the stamp can't be earned).
        /// </summary>
        public static IReadOnlyList<PackSet> GusTen(PackCatalog catalog) => GusTen(catalog.Sets);

        /// <summary><see cref="GusTen(PackCatalog)"/> over a list of shop sets (what <see cref="CardUnlocks"/> holds).</summary>
        public static IReadOnlyList<PackSet> GusTen(IEnumerable<PackSet> sets) =>
            sets.Where(s => s.Info.Date.Length >= 4 && s.Info.Code.Length > 0)
                .GroupBy(s => s.Info.Code).Select(g => g.First())
                .OrderBy(s => s.Info.Date, StringComparer.Ordinal).ThenBy(s => s.Info.Code, StringComparer.Ordinal)
                .Take(GusSets).ToList();

        /// <summary>
        /// Gus's first ten complete, as the Sets shelf counts it (<see cref="Profile.SetsDone"/>: a set stays complete once
        /// recorded): (sets done, sets in the list).
        /// </summary>
        public static (int done, int of) GusProgress(Profile p, PackCatalog catalog) => GusProgress(p, GusTen(catalog));

        public static (int done, int of) GusProgress(Profile p, IReadOnlyList<PackSet> ten) =>
            (ten.Count(s => p.SetsDone.ContainsKey(s.Info.Code)), ten.Count);

        /// <summary>Whether Gus's first ten are all complete (the <c>gus-last-page</c> stamp's measure).</summary>
        public static bool GusDone(Profile p, IReadOnlyList<PackSet> ten)
        {
            var (done, of) = GusProgress(p, ten);
            return of == GusSets && done == of;
        }

        /// <summary>
        /// The rarity Gus's card is given at (design 3.3): its rarest printing in Gus's ten sets' pools; null when none of them
        /// has it (a mod's data).
        /// </summary>
        public static Rarity? GusRarity(IReadOnlyList<PackSet> ten, uint code)
        {
            Rarity? best = null;
            foreach (var set in ten)
                foreach (var pair in set.Pool)
                    if (pair.Value.Contains(code) && (best == null || pair.Key > best)) best = pair.Key;
            return best;
        }
    }
}
