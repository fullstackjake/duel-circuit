using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>One deck in the Recipe Book: a duelist's deck, unlocked by beating them with it (Tag Force style).</summary>
    public sealed class Recipe
    {
        public Personality Owner = Personality.Balanced;
        /// <summary>The deck's name in the deck library.</summary>
        public string Deck = "";
        /// <summary>The first circuit it appears in (its region on the map is that circuit's band).</summary>
        public int Circuit;
        /// <summary>Where you meet it: "Underdog Open, match 4" or "Novice Tag Cup".</summary>
        public string Where = "";
        /// <summary>The circuit's final opponent (a boss's deck).</summary>
        public bool Boss;
        /// <summary>
        /// A match's pairing from before a deck swap ("was:" in circuits.txt), met nowhere else now: unlocked only for a
        /// save that won it then (<see cref="RecipeBook.FormerKey"/> in <see cref="Profile.Unlocks"/>, written by
        /// <see cref="Circuits.Migrate"/>); the Recipe Book lists it only once unlocked.
        /// </summary>
        public bool Former;
        /// <summary>Given by a secret: <see cref="Circuit"/> is -1 and <see cref="Where"/> "A gift from Kit".</summary>
        public bool Gift;
        public string Key => RecipeBook.Key(Owner.Id, Deck);
    }

    /// <summary>
    /// The Recipe Book: every deck the campaign's duelists play, in campaign order. A recipe unlocks the first time you
    /// beat its duelist while they play it, in a circuit match or a Tag Cup. Unlocks are worked out from your wins, so
    /// saves from before the Recipe Book have theirs already. "Seen" recipes are marked in <see cref="Profile.Seen"/>.
    /// </summary>
    public static class RecipeBook
    {
        public static string Key(string owner, string deck) => $"{owner}|{deck}";
        public static string SeenKey(Recipe recipe) => "recipe:" + recipe.Key;

        /// <summary>The <see cref="Profile.Unlocks"/> key prefix of a recipe kept from before a deck swap.</summary>
        public const string FormerPrefix = "formerrecipe:";

        /// <summary>The <see cref="Profile.Unlocks"/> key that keeps a recipe a save won before its match's deck swap: "formerrecipe:" + its key.</summary>
        public static string FormerKey(Recipe recipe) => FormerPrefix + recipe.Key;

        /// <summary>The <see cref="Profile.Unlocks"/> key prefix of a recipe kept across New Game+.</summary>
        public const string KeptPrefix = "recipekept:";

        /// <summary>
        /// The <see cref="Profile.Unlocks"/> key that keeps a recipe unlocked across New Game+ ("recipekept:" + its key): written by
        /// <see cref="Profile.NewGamePlus"/> (<see cref="Circuits.KeepRecipes"/>) and the champion migration, not at a win.
        /// </summary>
        public static string KeptKey(Recipe recipe) => KeptPrefix + recipe.Key;

        /// <summary>
        /// Whether you own every card the recipe needs, by count, in every mode (unlike <see cref="RecipeShop.Missing"/>, no era rule
        /// leaves a card out: one never printed in the TCG still has to be owned).
        /// </summary>
        public static bool OwnsAll(Deck recipe, Profile profile, PrintingIndex printings, ICardDataProvider cards) =>
            AutoDeck.Wants(recipe, Banlist.None, cards).All(w => profile.Collection.Owned(w.Key) >= w.Value);

        /// <summary>The <see cref="Profile.Unlocks"/> key prefix of a gift recipe: "secretrecipe:kit-swordsoul".</summary>
        public const string GiftPrefix = "secretrecipe:";
        /// <summary>The band whose prices a gift's packs cost.</summary>
        public const string GiftBand = "Master";

        /// <summary>Whether a secret gives this deck as a recipe (kit-swordsoul, owner <see cref="TagPartners.ShopRegularId"/>).</summary>
        public static bool IsGift(string deck) => deck == TagPartners.KitOwnDeck;

        /// <summary>The gift recipes this save has unlocked; <see cref="All"/> doesn't list them.</summary>
        public static List<Recipe> Gifts(Circuits circuits, Profile profile)
        {
            var list = new List<Recipe>();
            if (circuits.Character(TagPartners.ShopRegularId) is Personality kit && profile.Unlocks.Contains(GiftPrefix + TagPartners.KitOwnDeck))
                list.Add(new Recipe { Owner = kit, Deck = TagPartners.KitOwnDeck, Circuit = -1, Where = "A gift from Kit", Gift = true });
            return list;
        }

        /// <summary>Unlocks a gift recipe and stamps it (<see cref="Stamp"/> walks <see cref="All"/>, so not there); false when it was there.</summary>
        public static bool GiveGift(Profile profile, string deck)
        {
            if (!IsGift(deck) || !profile.Unlocks.Add(GiftPrefix + deck)) return false;
            var key = Key(TagPartners.ShopRegularId, deck);
            if (!profile.RecipeStamps.ContainsKey(key)) profile.RecipeStamps[key] = ++profile.RecipeSeq;
            return true;
        }

        /// <summary>Every recipe, once each (by duelist and deck), in the order you meet them; not the <see cref="Gifts"/>, and none from a hidden Tag Cup (<see cref="TagCup.Hidden"/>), found or not.</summary>
        public static List<Recipe> All(Circuits circuits)
        {
            var list = new List<Recipe>();
            var seen = new HashSet<string>();
            void Add(CircuitMatch m, int circuit, string where, bool boss, bool former = false)
            {
                if (m.Deck.Length == 0 || !seen.Add(Key(m.Character.Id, m.Deck))) return;
                list.Add(new Recipe { Owner = m.Character, Deck = m.Deck, Circuit = circuit, Where = where, Boss = boss, Former = former });
            }
            // Circuit matches first (a deck a boss plays is listed as theirs, from that circuit), then decks only met
            // in Tag Cups; then in map order.
            for (int c = 0; c < circuits.All.Count; c++)
            {
                var circuit = circuits.All[c];
                for (int m = 0; m < circuit.Matches.Count; m++)
                    Add(circuit.Matches[m], c, $"{circuit.Name}, match {m + 1}", m == circuit.Matches.Count - 1);
            }
            foreach (var cup in circuits.TagCups.Where(t => !t.Hidden))
                foreach (var (lead, partner) in cup.Matches)
                {
                    Add(lead, cup.After, cup.Name, false);
                    Add(partner, cup.After, cup.Name, false);
                }
            // Last, pairings from before a deck swap that no match or Tag Cup still plays.
            for (int c = 0; c < circuits.All.Count; c++)
                foreach (var (m, was) in circuits.All[c].Former)
                    Add(was, c, $"{circuits.All[c].Name}, match {m + 1}, in an earlier version", Circuits.IsFinal(circuits.All[c], m), former: true);
            return list.Select((r, i) => (r, i)).OrderBy(x => x.r.Circuit).ThenBy(x => x.i).Select(x => x.r).ToList();
        }

        /// <summary>
        /// Whether you've beaten the recipe's duelist while they played it (before a deck swap too: <see cref="FormerKey"/>; in an
        /// earlier cycle: <see cref="KeptKey"/>). A won match counts with the deck it plays on this save (in a champion lap its
        /// champion deck, <see cref="Circuits.Opponent"/>), so a champion deck unlocks no recipe of the match's first-lap pairing.
        /// </summary>
        public static bool IsUnlocked(Recipe recipe, Circuits circuits, Profile profile)
        {
            if (recipe.Gift) return profile.Unlocks.Contains(GiftPrefix + recipe.Deck);
            if (profile.Unlocks.Contains(FormerKey(recipe)) || profile.Unlocks.Contains(KeptKey(recipe))) return true;
            return Wins(circuits, profile, recipe.Owner.Id, recipe.Deck, firstOnly: true) > 0;
        }

        /// <summary>Whether a circuit or Tag Cup seat is <paramref name="owner"/> playing <paramref name="deck"/> on this save now.</summary>
        private static bool Plays(CircuitMatch seat, Profile profile, string owner, string deck) =>
            seat.Character.Id == owner && Circuits.DeckAsPlayed(profile, seat) == deck;

        /// <summary>
        /// This cycle's wins against <paramref name="owner"/> while they played <paramref name="deck"/> (circuits and Tag Cups, as played
        /// on this save; a hidden cup's wins don't count); with <paramref name="firstOnly"/>, 1 at the first such won match.
        /// </summary>
        private static int Wins(Circuits circuits, Profile profile, string owner, string deck, bool firstOnly = false)
        {
            int wins = 0;
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    if (profile.MatchWins.TryGetValue(Profile.MatchKey(c, m), out var n) && Plays(circuits.All[c].Matches[m], profile, owner, deck))
                    {
                        if (firstOnly) return 1;
                        wins += n;
                    }
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count && !circuits.TagCups[t].Hidden; m++)
                {
                    if (!profile.MatchWins.TryGetValue(Circuits.TagKey(t, m), out var n)) continue;
                    var (lead, partner) = circuits.TagCups[t].Matches[m];
                    if (!Plays(lead, profile, owner, deck) && !Plays(partner, profile, owner, deck)) continue;
                    if (firstOnly) return 1;
                    wins += n;
                }
            return wins;
        }

        /// <summary>The unlocked recipes in <see cref="All"/> order, then the <see cref="Gifts"/> (their <see cref="Recipe.Circuit"/> is -1).</summary>
        public static List<Recipe> Unlocked(Circuits circuits, Profile profile) =>
            All(circuits).Where(r => IsUnlocked(r, circuits, profile)).Concat(Gifts(circuits, profile)).ToList();

        /// <summary>Unlocked recipes you haven't opened in the book yet.</summary>
        public static int New(Circuits circuits, Profile profile) =>
            Unlocked(circuits, profile).Count(r => !profile.Seen.Contains(SeenKey(r)));

        /// <summary>
        /// The recipe a circuit win just unlocked, if this was the first win against that duelist with that deck (the deck the
        /// match plays on this save) (call after recording the win); null otherwise.
        /// </summary>
        public static Recipe? JustUnlocked(Circuits circuits, Profile profile, int circuit, int match)
        {
            var played = circuits.All[circuit].Matches[match];
            var deck = Circuits.DeckAsPlayed(profile, played);
            int wins = Wins(circuits, profile, played.Character.Id, deck);
            // A recipe kept from before a deck swap (FormerKey) or from an earlier cycle (KeptKey) was already yours.
            var recipe = wins == 1 ? All(circuits).FirstOrDefault(r => r.Owner.Id == played.Character.Id && r.Deck == deck) : null;
            return recipe != null && !profile.Unlocks.Contains(FormerKey(recipe)) && !profile.Unlocks.Contains(KeptKey(recipe)) ? recipe : null;
        }

        /// <summary>The recipes a Tag Cup win just unlocked (its two opponents' decks as played, when this was their first loss with them); none from a hidden cup.</summary>
        public static List<Recipe> JustUnlockedTag(Circuits circuits, Profile profile, int cup, int match)
        {
            var (lead, partner) = circuits.TagCups[cup].Matches[match];
            var found = new List<Recipe>();
            if (circuits.TagCups[cup].Hidden) return found;
            foreach (var played in new[] { lead, partner })
            {
                var deck = Circuits.DeckAsPlayed(profile, played);
                var recipe = All(circuits).FirstOrDefault(r => r.Owner.Id == played.Character.Id && r.Deck == deck);
                if (recipe == null) continue;
                int wins = Wins(circuits, profile, played.Character.Id, deck);
                if (wins == 1 && !profile.Unlocks.Contains(FormerKey(recipe)) && !profile.Unlocks.Contains(KeptKey(recipe))) found.Add(recipe);
            }
            return found;
        }

        // ---- Unlock order (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md section D) ----

        /// <summary>
        /// Gives every unlocked recipe that has no stamp the next number (++<see cref="Profile.RecipeSeq"/>), in <see cref="All"/>
        /// order. True if anything was stamped. Called after each circuit and Tag Cup win and by <see cref="Circuits.Migrate"/> (at
        /// load), so an old save's first call numbers what it has unlocked in circuit order. A stamp is never removed.
        /// </summary>
        public static bool Stamp(Circuits circuits, Profile profile)
        {
            bool any = false;
            foreach (var recipe in All(circuits))
            {
                // A stamped recipe stays stamped: only the others need the unlock check.
                if (profile.RecipeStamps.ContainsKey(recipe.Key) || !IsUnlocked(recipe, circuits, profile)) continue;
                profile.RecipeStamps[recipe.Key] = ++profile.RecipeSeq;
                any = true;
            }
            return any;
        }

        /// <summary>The recipe's unlock number (<see cref="Stamp"/>); 0 when it has none.</summary>
        public static int StampOf(Recipe recipe, Profile profile) => profile.RecipeStamps.TryGetValue(recipe.Key, out var n) ? n : 0;

        /// <summary>
        /// Recipes newest stamp first; unstamped ones after them in their given order (the sort is stable).
        /// </summary>
        private static IEnumerable<Recipe> NewestFirst(IEnumerable<Recipe> recipes, Profile profile) =>
            recipes.OrderBy(r => StampOf(r, profile) > 0 ? 0 : 1).ThenByDescending(r => StampOf(r, profile));

        /// <summary>
        /// The Recipe Book's groups, top to bottom (spec D's table). Newest: "NEW" (unlocked, not in <see cref="Profile.Seen"/>; newest
        /// stamp first), "UNLOCKED" (the other unlocked ones, newest stamp first), "LOCKED" (circuit order: next to unlock first).
        /// Strongest: "UNLOCKED" (<paramref name="strength"/> high to low; none last; ties and those without, newest stamp first),
        /// "LOCKED". Circuit: one group "" in <see cref="All"/> order, then "GIFTS" (<see cref="Gifts"/>, which the other orders sort with
        /// the unlocked). Empty groups are left out; a locked former ("was:") recipe or gift is never listed. The screen adds its own MY RECIPES group.
        /// </summary>
        public static List<RecipeGroup> Ordered(Circuits circuits, Profile profile, RecipeOrder order, Func<Recipe, int?>? strength = null)
        {
            var all = All(circuits);
            var unlocked = all.Where(r => IsUnlocked(r, circuits, profile)).ToList();
            var open = new HashSet<Recipe>(unlocked);
            var locked = all.Where(r => !open.Contains(r) && !r.Former).ToList();
            var gifts = Gifts(circuits, profile);
            unlocked.AddRange(gifts);
            var groups = new List<RecipeGroup>();
            void Add(string name, IEnumerable<Recipe> rows)
            {
                var list = rows.ToList();
                if (list.Count > 0) groups.Add(new RecipeGroup { Name = name, Rows = list });
            }
            switch (order)
            {
                case RecipeOrder.Newest:
                    Add("NEW", NewestFirst(unlocked.Where(r => !profile.Seen.Contains(SeenKey(r))), profile));
                    Add("UNLOCKED", NewestFirst(unlocked.Where(r => profile.Seen.Contains(SeenKey(r))), profile));
                    Add("LOCKED", locked);
                    break;
                case RecipeOrder.Strongest:
                    var power = unlocked.ToDictionary(r => r, r => strength?.Invoke(r));
                    Add("UNLOCKED", unlocked.OrderBy(r => power[r].HasValue ? 0 : 1).ThenByDescending(r => power[r] ?? 0)
                        .ThenBy(r => StampOf(r, profile) > 0 ? 0 : 1).ThenByDescending(r => StampOf(r, profile)));
                    Add("LOCKED", locked);
                    break;
                default:
                    Add("", all.Where(r => !r.Former || open.Contains(r)));
                    Add("GIFTS", gifts);
                    break;
            }
            return groups;
        }

        /// <summary>
        /// Unlocked recipes, newest stamp first; unstamped ones last, in <see cref="All"/> order. The versus Picker's loaners use it,
        /// so they agree with the Recipe Book's "Newest".
        /// </summary>
        public static List<Recipe> Newest(Circuits circuits, Profile profile) => NewestFirst(Unlocked(circuits, profile), profile).ToList();

        /// <summary>
        /// Your decks in a Picker's order: <paramref name="current"/> first (when in the list), then those in <paramref name="used"/>
        /// order (<see cref="Profile.DeckUsed"/>), then the rest A-Z by <paramref name="title"/> (ignoring case, then by name).
        /// </summary>
        public static List<string> DeckOrder(IEnumerable<string> decks, string current, IReadOnlyList<string> used, Func<string, string> title)
        {
            var pool = new List<string>();
            var have = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in decks) if (d != null && have.Add(d)) pool.Add(d);
            var order = new List<string>();
            var placed = new HashSet<string>(StringComparer.Ordinal);
            void Place(string? d)
            {
                if (d != null && have.Contains(d) && placed.Add(d)) order.Add(d);
            }
            Place(current);
            if (used != null) foreach (var d in used) Place(d);
            foreach (var d in pool.Where(d => !placed.Contains(d)).OrderBy(d => title(d) ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(d => d, StringComparer.Ordinal).ToList())
                Place(d);
            return order;
        }
    }

    /// <summary>The Recipe Book's orders (spec section D): newest unlock first (the default), strongest first, or circuit order.</summary>
    public enum RecipeOrder { Newest, Strongest, Circuit }

    /// <summary>One heading of the Recipe Book in an order (<see cref="RecipeBook.Ordered"/>): "NEW", "UNLOCKED", "LOCKED", "GIFTS", or "" (no heading).</summary>
    public sealed class RecipeGroup
    {
        public string Name = "";
        public List<Recipe> Rows = new List<Recipe>();
    }
}
