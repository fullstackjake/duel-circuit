using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>One rarity's odds in a pack: the set's cards at it, the copies a pack gives on average, the chance of at least one.</summary>
    public sealed class RarityOdds
    {
        public Rarity Rarity;
        public int Cards;
        public double PerPack, AtLeastOne;
    }

    /// <summary>One rarity a card comes at in one pack, and how often a pack holds that card at that rarity.</summary>
    public readonly struct CardOdds
    {
        public readonly Rarity Rarity;
        /// <summary>Expected copies of this card at this rarity per pack (exact, from the pack's layout).</summary>
        public readonly double PerPack;

        public CardOdds(Rarity rarity, double perPack)
        {
            Rarity = rarity;
            PerPack = perPack;
        }

        /// <summary>
        /// "1 in 54 packs" (one decimal under 10, whole numbers from 10: one copy every that many packs on average), "about
        /// 1.3 a pack" when a pack gives one or more on average, "never" when no pack can give it: <see cref="PackOdds.Text"/>'s
        /// wording.
        /// </summary>
        public string Text => PackOdds.Text(PerPack, PerPack);
    }

    /// <summary>
    /// The odds a pack shows before you pay (SHOP-REWORK-SPEC section 5), computed exactly from the pack's layout
    /// (<see cref="PackCatalog.Open"/> reads the same one), not sampled. Every slot rolls on its own, so for a rarity
    /// with chance p_s in slot s a pack gives sum(p_s) copies on average and at least one with 1 - prod(1 - p_s).
    /// </summary>
    public static class PackOdds
    {
        /// <summary>Per rarity in the pool, least rare first (rarest last).</summary>
        public static List<RarityOdds> For(PackSet set)
        {
            var odds = new List<RarityOdds>();
            if (set.Pool.Count == 0) return odds;
            var layout = PackCatalog.LayoutOf(set);
            if (layout.Base.Count == 0) return odds;
            double foilTotal = PackCatalog.FoilNothing + layout.Foils.Sum(f => f.weight), nothing = PackCatalog.FoilNothing / foilTotal;
            double Share(List<Pull> tier, Rarity r) => tier.Count == 0 ? 0 : tier.Count(p => p.Rarity == r) / (double)tier.Count;
            foreach (var r in set.Pool.Keys.OrderBy(r => r))
            {
                double inBase = Share(layout.Base, r), inRare = layout.Rare != null ? Share(layout.Rare, r) : 0;
                double inFoil = layout.Foils.Where(f => f.rarity == r).Sum(f => f.weight) / foilTotal + nothing * Share(layout.Fallback, r);
                var slots = Enumerable.Repeat(inBase, 7).Concat(layout.Rare != null ? new[] { inRare } : Array.Empty<double>())
                    .Concat(Enumerable.Repeat(inFoil, layout.FoilSlots)).ToList();
                odds.Add(new RarityOdds
                {
                    Rarity = r,
                    Cards = set.Pool[r].Distinct().Count(),
                    PerPack = slots.Sum(),
                    AtLeastOne = 1 - slots.Aggregate(1.0, (miss, p) => miss * (1 - p)),
                });
            }
            return odds;
        }

        /// <summary>
        /// Whether a pull glows, bursts and plays the rare sounds on reveal: Super Rare or rarer, and in a rarity set above
        /// its base too (a Hidden Arsenal pack of Super Rares glows only on its Secret Rares).
        /// </summary>
        public static bool IsHit(PackSet set, Rarity rarity) =>
            rarity >= Rarity.SuperRare && (!PackCatalog.IsRaritySet(set) || rarity > PackCatalog.BaseRarity(set));

        /// <summary>
        /// "1 in 3.0 packs" (one decimal under 10, whole numbers from 10), or "about 1.3 a pack" when a pack gives one or
        /// more on average; "never" for a rarity no pack can give.
        /// </summary>
        public static string Text(RarityOdds odds) => Text(odds.PerPack, odds.AtLeastOne);

        internal static string Text(double perPack, double atLeastOne)
        {
            if (perPack >= 1) return $"about {perPack.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} a pack";
            if (atLeastOne <= 0) return "never";
            double n = 1 / atLeastOne;
            return n < 10 ? $"1 in {n.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} packs" : $"1 in {Math.Round(n):0} packs";
        }

        /// <summary>
        /// One card's rarities in this pack (a base code; a card printed at two rarities in the set has two), each with the
        /// copies of it at that rarity a pack gives on average, rarest first; empty if the pack lacks the card. Exact, from
        /// the layout <see cref="PackCatalog.Open"/> uses: 7 base slots (a Short Print one chance to every other card's
        /// three), the rare-tier slot, and the foil slot(s) (a rarity's foil weight against "nothing", a card drawn evenly
        /// from that rarity's pool, "nothing" falling back to the rare tier or a rarity set's fall-back tier; rarity sets
        /// and packs with no Commons have 2 foil slots). A rarity no slot can give is listed at 0 ("never").
        /// </summary>
        public static List<CardOdds> ForCard(PackSet set, uint baseCode)
        {
            var odds = new List<CardOdds>();
            var rarities = set.Pool.Where(p => p.Value.Contains(baseCode)).Select(p => p.Key).OrderByDescending(r => r).ToList();
            if (rarities.Count == 0) return odds;
            var layout = PackCatalog.LayoutOf(set);
            if (layout.Base.Count == 0) return odds;
            double foilTotal = PackCatalog.FoilNothing + layout.Foils.Sum(f => f.weight), nothing = PackCatalog.FoilNothing / foilTotal;
            foreach (var r in rarities)
            {
                double Share(List<Pull> tier) => tier.Count == 0 ? 0 : tier.Count(p => p.Code == baseCode && p.Rarity == r) / (double)tier.Count;
                var pool = set.Pool[r];
                double fromFoil = layout.Foils.Where(f => f.rarity == r).Sum(f => f.weight) / foilTotal * (pool.Count(c => c == baseCode) / (double)pool.Count);
                double perPack = 7 * Share(layout.Base) + (layout.Rare != null ? Share(layout.Rare) : 0)
                    + layout.FoilSlots * (fromFoil + nothing * Share(layout.Fallback));
                odds.Add(new CardOdds(r, perPack));
            }
            return odds;
        }

        /// <summary>The copies of each rarity a box of <paramref name="packs"/> packs gives on average (the guarantee aside).</summary>
        public static double PerBox(RarityOdds odds, int packs = ShopPrices.BoxPacks) => odds.PerPack * packs;
    }
}
