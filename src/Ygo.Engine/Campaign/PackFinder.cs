using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>Whether a pack in Find in packs can be bought now, opens with a level (a featured soon: row), or goes on sale in a later year.</summary>
    public enum OfferState { OnSale, Locked, Later }

    /// <summary>One pack that holds a card (EDITOR-BUNDLE-SPEC-2026-11-28 section 3, Part E).</summary>
    public sealed class PackOffer
    {
        public PackSet Set = null!;
        /// <summary>The card's rarities in the pack with their odds, rarest first (<see cref="PackOdds.ForCard"/>).</summary>
        public List<CardOdds> Odds = new List<CardOdds>();
        public OfferState State;
        /// <summary>Locked: the level the featured row opens at. Later: 0.</summary>
        public int OpensAtLevel;
        /// <summary>Later: the year it goes on sale ("" otherwise).</summary>
        public string OnSaleFrom = "";
        public bool IsHouse, IsImport;
    }

    /// <summary>Find in packs (JAK-37): the packs of the shop that hold a card, on sale or not yet.</summary>
    public static class PackFinder
    {
        /// <summary>The most real boosters not on sale yet that <see cref="WithCard"/> lists.</summary>
        public const int MaxLater = 3;

        /// <summary>
        /// Every pack that contains the card: on sale first (in the shelves' order: <see cref="ShopShelves.OnSale"/>, which
        /// holds the real boosters, house packs and imports), then the locked featured rows (with the level each opens at),
        /// then real boosters not on sale yet (a year after <paramref name="shopYear"/>), oldest first, at most
        /// <see cref="MaxLater"/> of those. A pack is listed only when some slot can give the card. Base code in (callers map
        /// alternate artworks with Banlist.BaseCode).
        /// </summary>
        public static List<PackOffer> WithCard(ShopShelves shelves, PackCatalog catalog, int shopYear, uint baseCode)
        {
            var offers = new List<PackOffer>();
            var listed = new HashSet<PackSet>();
            PackOffer? Offer(PackSet set, OfferState state)
            {
                if (listed.Contains(set)) return null;
                var odds = PackOdds.ForCard(set, baseCode);
                if (!odds.Any(o => o.PerPack > 0)) return null;
                listed.Add(set);
                return new PackOffer
                {
                    Set = set, Odds = odds, State = state,
                    IsHouse = SelectionPacks.IsHousePack(set), IsImport = ImportShelf.IsImport(set),
                };
            }

            foreach (var set in shelves.OnSale)
                if (Offer(set, OfferState.OnSale) is PackOffer o) offers.Add(o);
            foreach (var row in shelves.Featured.Where(r => r.Locked && r.Set != null))
                if (Offer(row.Set!, OfferState.Locked) is PackOffer o)
                {
                    o.OpensAtLevel = row.OpensAtLevel;
                    offers.Add(o);
                }
            int Year(PackSet s) => int.TryParse(s.Year, out var y) ? y : 0;
            var later = catalog.Sets.Where(s => Year(s) > shopYear && !listed.Contains(s))
                .OrderBy(s => s.Info.Date, StringComparer.Ordinal).ThenBy(s => s.Info.Name, StringComparer.Ordinal);
            int count = 0;
            foreach (var set in later)
            {
                if (count >= MaxLater) break;
                if (!(Offer(set, OfferState.Later) is PackOffer o)) continue;
                o.OnSaleFrom = set.Year;
                offers.Add(o);
                count++;
            }
            return offers;
        }
    }
}
