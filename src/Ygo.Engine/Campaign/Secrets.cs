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
        public Func<IReadOnlyList<IReadOnlyList<uint>>> BoxMains = () => Array.Empty<IReadOnlyList<uint>>(); // R2 stub: part A fills this in
        /// <summary>The starter decks, both editions.</summary>
        public Func<IReadOnlyList<StarterList>> Starters = () => Array.Empty<StarterList>(); // R2 stub: part A fills this in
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

        /// <summary>The starters this save most likely began with: the best match, and any that tie with it; empty when none matches by half.</summary>
        public static IReadOnlyList<StarterList> StartersOf(Profile profile, SecretFacts facts) => Array.Empty<StarterList>(); // R2 stub: part A fills this in

        /// <summary>Wins in a row with exactly this main deck (base codes); 0 for none.</summary>
        public static int DeckRun(Profile profile, IEnumerable<uint> baseMain) => 0; // R2 stub: part A fills this in

        /// <summary>Cards two decks share, counting copies.</summary>
        public static int Shared(IReadOnlyList<uint> a, IReadOnlyList<uint> b) => 0; // R2 stub: part A fills this in
    }
}
