using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>What secret conditions and rewards read beyond the save and the duel; set once by the app or a test.</summary>
    public sealed class SecretFacts
    {
        /// <summary><see cref="CardUnlocks.SignatureOf"/>: a character's signature card's base code, 0 for none.</summary>
        public Func<string, uint> SignatureOf = _ => 0;
        /// <summary>Banlist.BaseCode with the card data.</summary>
        public Func<uint, uint> BaseCode = c => c;
        /// <summary><see cref="CardUnlocks.GiveKeepsake"/> with slab 0; null when it gave nothing.</summary>
        public Func<Profile, uint, Rarity, string, CardCopy?> GiveKeepsake = (profile, code, rarity, id) => null;
        /// <summary>The main decks sold ready to play (starters and structure decks), base codes. Asked for when first needed.</summary>
        public Func<IReadOnlyList<IReadOnlyList<uint>>> BoxMains = () => Array.Empty<IReadOnlyList<uint>>();
        /// <summary>The starter decks, both editions.</summary>
        public Func<IReadOnlyList<StarterList>> Starters = () => Array.Empty<StarterList>();
        /// <summary>The first year a card was printed in the TCG, by base code; 0 when unknown. Stub (R3): unbound and unread.</summary>
        public Func<uint, int> FirstYear = _ => 0;
        /// <summary>The shop's year for this save; 0 when unknown. Stub (R3): unbound and unread.</summary>
        public Func<Profile, int> ShopYear = _ => 0;
        /// <summary>Every character's signature, base codes, each once. Stub (R3): unbound and unread.</summary>
        public Func<IReadOnlyCollection<uint>> Signatures = () => Array.Empty<uint>();
    }

    /// <summary>A starter deck's cards, as <see cref="SecretFacts.Starters"/> gives them.</summary>
    public sealed class StarterList
    {
        public string Name = "";
        /// <summary>Base codes; <see cref="All"/> is main, extra and side.</summary>
        public IReadOnlyList<uint> Main = Array.Empty<uint>(), All = Array.Empty<uint>();
    }

    /// <summary>
    /// The secrets (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md): the hidden entries of campaign/accomplishments.txt, read from
    /// the Career's record. <see cref="Accomplishments.AfterDuel"/> finds them; nothing here writes to a save, and a secret never pays DP.
    /// </summary>
    public static class Secrets
    {
        /// <summary>The story trigger of a save's first find, after its accomplish:&lt;id&gt;.</summary>
        public const string FirstEvent = "secretfirst";

        /// <summary>Whether a secret is found on this save (<see cref="CareerStats.Earned"/>: Times or Tier above 0).</summary>
        public static bool Found(Profile profile, string id) =>
            profile.Career.Earned.TryGetValue(id, out var rec) && (rec.Times > 0 || rec.Tier > 0);

        /// <summary>The hidden entries, in file order.</summary>
        public static IReadOnlyList<AccDef> All(Accomplishments data) => data.All.Where(d => d.Hidden).ToList();

        /// <summary>How many are found on this save.</summary>
        public static int FoundCount(Profile profile, Accomplishments data) => data.All.Count(d => d.Hidden && Found(profile, d.Id));

        /// <summary>
        /// The starters this save most likely began with: the best match, and any that tie with it; empty when none matches by half. A
        /// match is the cards the save's starter copies share with the whole list, copies counted, over the larger of the two (by
        /// distinct cards, two editions of one starter tie).
        /// </summary>
        public static IReadOnlyList<StarterList> StartersOf(Profile profile, SecretFacts facts)
        {
            var copies = profile.Collection.All.Where(c => c.Source == CopySource.Starter).Select(c => facts.BaseCode(c.Code)).ToList();
            var best = new List<StarterList>();
            if (copies.Count == 0) return best;
            double top = 0.5;
            foreach (var starter in facts.Starters())
            {
                double score = Shared(copies, starter.All) / (double)Math.Max(copies.Count, starter.All.Count);
                if (score < top) continue;
                if (score > top) best.Clear();
                top = score;
                best.Add(starter);
            }
            return best;
        }

        /// <summary>Wins in a row with exactly this main deck (base codes); 0 for none.</summary>
        public static int DeckRun(Profile profile, IEnumerable<uint> baseMain)
        {
            var main = baseMain.ToList();
            return main.Count == 0 ? 0 : profile.Career.Total(CareerStats.DeckRunKey(CareerStats.Hash(main)));
        }

        /// <summary>Counts a passed chain lesson; true when all three have now been passed twice or more. Stub (R3): counts nothing.</summary>
        public static bool PassLesson(Profile profile, string lessonId, bool seenBefore) => false;

        /// <summary>Remembers that a character's report was opened today; drops other days'. Nothing without a running calendar. Stub (R3): remembers nothing.</summary>
        public static void NoteScouted(Profile profile, string character, IGameCalendar? calendar) { }

        /// <summary>Whether a character's report was opened today; false without a running calendar. Stub (R3): always false.</summary>
        public static bool ScoutedToday(Profile profile, string character, IGameCalendar? calendar) => false;

        /// <summary>Shop year minus the newest card's year; -1 when the deck or the year is unknown. Stub (R3): always -1.</summary>
        public static int DeckAge(Profile profile, IReadOnlyList<uint> main, SecretFacts facts) => -1;

        /// <summary>How many characters' signature cards are in the main or Extra Deck, each once. Stub (R3): always 0.</summary>
        public static int DeckSignatures(IReadOnlyList<uint> main, IReadOnlyList<uint> extra, SecretFacts facts) => 0;

        /// <summary>Cards two decks share, counting copies.</summary>
        public static int Shared(IReadOnlyList<uint> a, IReadOnlyList<uint> b) => Math.Max(a.Count, b.Count) - Accomplishments.Diff(a, b);
    }
}
