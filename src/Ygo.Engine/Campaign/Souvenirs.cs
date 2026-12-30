using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// One item at Mabel's stand: a deck pin ("pin:&lt;deck&gt;"), a card back, a mat tint or a poster frame. <see cref="Look"/>
    /// is road.txt's word list for a code-drawn pattern (colours and a motif id); pins have none (the deck's name is drawn).
    /// </summary>
    public sealed class Souvenir
    {
        public string Id = "", Kind = "", Name = "", Deck = "", Look = ""; public int Price;
        public bool Owned, Open, GoldRim; public string LockReason = "";
    }

    /// <summary>
    /// Mabel's souvenir stand (ENDGAME-ECONOMY section 4): cosmetics bought with Miles only, but for a secret's backs and tints, which only that secret gives. <see cref="Buy"/> is the only
    /// caller of <see cref="RoadState.SpendMiles"/>; nothing here touches DP, tokens or the collection, and nothing is refunded.
    /// </summary>
    public static class Souvenirs
    {
        public const string PinPrefix = "pin:";
        public static readonly IReadOnlyList<string> Slots = new[] { "back", "tint", "frame" };

        /// <summary>Every item: a pin per rental (open once you've beaten or flown that deck; a gold rim once it's in your Log), then the backs, tints and frames. A secret's item, of any kind, is left out until it is owned.</summary>
        public static IReadOnlyList<Souvenir> Catalogue(Road road, RoadState s)
        {
            var list = new List<Souvenir>();
            foreach (var d in road.Rentals.OrderByDescending(d => d.Elo).ThenBy(d => d.Slug, StringComparer.Ordinal))
            {
                var id = PinPrefix + d.Slug;
                bool open = s.EverBeaten.Contains(d.Slug) || s.EverHeld.Contains(d.Slug);
                list.Add(new Souvenir
                {
                    Id = id, Kind = "pin", Name = d.Name, Deck = d.Slug, Price = road.PinPrice, Owned = s.Souvenirs.Contains(id), Open = open,
                    GoldRim = s.Souvenirs.Contains(id) && s.Log.ContainsKey(d.Slug), LockReason = open ? "" : "Beat it or fly it on the road",
                });
            }
            foreach (var spec in road.SouvenirSpecs)
            {
                if (spec.Secret && !s.Souvenirs.Contains(spec.Id)) continue;   // a locked row would tell of it
                var (open, why) = Opens(spec, s);
                list.Add(new Souvenir
                {
                    Id = spec.Id, Kind = spec.Kind, Name = spec.Name, Look = spec.Look, Price = spec.Price,
                    Owned = s.Souvenirs.Contains(spec.Id), Open = open, LockReason = open ? "" : why,
                });
            }
            return list;
        }

        private static (bool open, string why) Opens(SouvenirSpec spec, RoadState s)
        {
            var w = Road.Words(spec.Open);
            if (w.Length < 2) return (true, "");
            int n = spec.OpenAt;
            switch (w[0])
            {
                case "kitwins": return (s.KitWins >= n, n == 1 ? "Beat Kit once" : $"Beat Kit {n} times");
                case "clear": return (s.Cleared.Contains(n), $"Clear Road Rank {n}");
                case "secret": return (true, "");   // listed only once owned
                case "runs": return (s.RunsFinished >= n, n == 1 ? "Finish a run" : $"Finish {n} runs");
                default: return (false, "Not yet");
            }
        }

        /// <summary>Buys an open item you don't own with Miles; false (nothing spent) otherwise. A secret's item, of any kind, is never sold.</summary>
        public static bool Buy(RoadState s, Road road, string id)
        {
            if (road.SouvenirSpecs.Any(x => x.Id == id && x.Secret)) return false;
            var item = Catalogue(road, s).FirstOrDefault(x => x.Id == id);
            if (item == null || item.Owned || !item.Open) return false;
            if (!s.SpendMiles(item.Price)) return false;
            s.Souvenirs.Add(id);
            return true;
        }

        /// <summary>Wears an owned back, tint or frame in its slot (null clears the slot; unequipping returns nothing).</summary>
        public static bool Equip(RoadState s, Road road, string slot, string? id)
        {
            if (!Slots.Contains(slot)) return false;
            if (id == null) { s.Equipped.Remove(slot); return true; }
            if (!s.Souvenirs.Contains(id) || !road.SouvenirSpecs.Any(x => x.Id == id && x.Kind == slot)) return false;
            s.Equipped[slot] = id;
            return true;
        }
    }
}
