using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Campaign;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The duel secrets in the game (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.5): what the engine asks of the app
    /// (<see cref="BindSecrets"/>), the "Found" unlock card, the finisher chip's echo for Exact Change, and F12's find and forget.
    /// The engine finds a secret and gives what it gives (<see cref="Accomplishments.AfterDuel"/>); nothing here pays or records one.
    /// </summary>
    public sealed partial class CampaignState
    {
        /// <summary>
        /// For checks (`-secretsmutant &lt;name&gt;`): one secrets rule switched off; "" in play. Read here and in this part's screens:
        /// badge (a secret gets a badge), scene (its scenes are dropped), merge (it goes on the Accomplishments card), repeat (a duel
        /// that finds nothing shows the last finds again), title (the Locker names secret titles), spread (a hidden spread counts as
        /// sealed), paint (the seal and the Found card keep Classic's colours), echo (the finisher chip says nothing of their LP); and,
        /// read as the campaign is made (so -secretscheck sets the name before it), unbindsig, unbindbase, unbindkeep, unbindvoice,
        /// unbindbox and unbindstarter: that one of <see cref="BindSecrets"/>'s six left as the engine has it; unbindalley: the alley's
        /// voice hears of no secret (CampaignState.Alley). Stage R2's (docs/dev/SECRETS-R2-SPEC-2026-12-30.md): odileline (the Grading
        /// Desk never hints), backtab (the Locker's Backs tab is always there), backleak (it lists backs you don't own), giftprice (a
        /// gift recipe's packs at the base price), giftgroup (its rows lose their GIFTS heading), rewardword (a back and a recipe have
        /// no word); and in DuelController.Career and .Toss, bossflag, theirmain, chosesecond, concedenote and savenote.
        /// </summary>
        public static string DebugSecretsMutant = "";

        internal static bool SecretsMutant(string name) => DebugSecretsMutant == name;

        /// <summary>The colours the seal and the Found card take: the palette's.</summary>
        internal static UiTheme SecretColors => SecretsMutant("paint") ? UiTheme.MainStreet : UiTheme.Current;

        /// <summary>How many secrets this save has found; 0 with no save.</summary>
        public int SecretsFoundCount => Profile == null ? 0 : Secrets.FoundCount(Profile, Career);

        /// <summary>
        /// Gives the Career its <see cref="Accomplishments.Facts"/> and the shop's voice its SecretFound (once Unlocks exists: before
        /// it a signature is 0). Without campaign/accomplishments.txt there are no secrets, and the empty data is shared: left alone.
        /// </summary>
        private void BindSecrets()
        {
            if (!SecretsMutant("unbindvoice")) Voice.SecretFound = id => Profile != null && Secrets.Found(Profile, id);
            if (ReferenceEquals(Career, Accomplishments.Empty)) return;
            var facts = new SecretFacts();
            if (!SecretsMutant("unbindsig")) facts.SignatureOf = Unlocks.SignatureOf;
            if (!SecretsMutant("unbindbase")) facts.BaseCode = code => Ygo.Engine.DeckBuilding.Banlist.BaseCode(code, _cards);
            if (!SecretsMutant("unbindkeep")) facts.GiveKeepsake = (profile, code, rarity, id) => Unlocks.GiveKeepsake(profile, code, rarity, 0, id);
            // The decks sold ready to play, read once and only when a secret first asks (startup reads no deck file for them).
            var starters = new Lazy<IReadOnlyList<StarterList>>(StarterLists);
            var boxes = new Lazy<IReadOnlyList<IReadOnlyList<uint>>>(BoxMains);
            if (!SecretsMutant("unbindstarter")) facts.Starters = () => starters.Value;
            if (!SecretsMutant("unbindbox")) facts.BoxMains = () => boxes.Value;
            Career.Facts = facts;
        }

        /// <summary>The starter decks' names, both editions, that are the game's own files.</summary>
        private IEnumerable<string> StarterNames() =>
            Starters.SelectMany(s => new[] { s.Deck, s.HistoricDeck }).Where(n => n.Length > 0 && _library.Contains(n) && !_library.IsOwn(n)).Distinct();

        private List<uint> BaseCodes(IEnumerable<uint> codes) => codes.Select(c => Ygo.Engine.DeckBuilding.Banlist.BaseCode(c, _cards)).ToList();

        private IReadOnlyList<StarterList> StarterLists() => StarterNames().Select(name =>
        {
            var deck = _library.Load(name);
            return new StarterList { Name = name, Main = BaseCodes(deck.Main), All = BaseCodes(deck.Main.Concat(deck.Extra).Concat(deck.Side)) };
        }).ToList();

        private IReadOnlyList<IReadOnlyList<uint>> BoxMains() =>
            StarterNames().Concat(_library.StructureNames).Distinct().Select(name => (IReadOnlyList<uint>)BaseCodes(_library.Load(name).Main)).ToList();

        /// <summary>For checks: the signature card the secrets' finisher rule compares with, through the bound facts (0: none, or unbound).</summary>
        public uint DebugSecretSignature(string character) => Career.Facts.SignatureOf(character);
        /// <summary>For checks: a card's base code through the bound facts (an alternate art's own code: unbound).</summary>
        public uint DebugSecretBaseCode(uint code) => Career.Facts.BaseCode(code);
        /// <summary>For checks: what the shop's voice hears of a secret (null: unbound).</summary>
        public bool? DebugSecretVoice(string id) => Voice.SecretFound?.Invoke(id);
        /// <summary>For checks: the same of the alley's voice.</summary>
        public bool? DebugAlleySecretVoice(string id) => AlleyVoice.SecretFound?.Invoke(id);

        // ---- Stage R3's (docs/dev/SECRETS-R3-SPEC-2026-12-30.md 3.5) ------------------------------------------------------

        /// <summary>A screen event: finds its secret, queues its card and scenes, and saves. False when nothing was found. Stub (R3): finds nothing.</summary>
        public bool RaiseSecret(string name) => false;

        /// <summary>A scouting report was shown for these characters. Stub (R3): remembers nothing.</summary>
        public void NoteScouted(IEnumerable<string> characters) { }

        /// <summary>Whether a duelist may be named outside the story: false for a hidden guest you haven't beaten. Stub (R3): always true.</summary>
        public bool MayShow(string characterId) => true;

        // ---- The seal and the Found card ---------------------------------------------------------------------------------

        private static IReadOnlyList<AccEarned> _lastFinds = Array.Empty<AccEarned>();

        /// <summary>The secrets a result found, for its seal and its card (never one met again).</summary>
        internal static IReadOnlyList<AccEarned> FindsOf(CareerResult result)
        {
            var finds = result.Finds;
            if (!SecretsMutant("repeat")) return finds;
            if (finds.Count > 0) _lastFinds = finds;
            return _lastFinds;
        }

        /// <summary>
        /// One card for a result's finds; null when there are none. One find: Gus's note, then what it gave. Several: their names
        /// (three at most, then "and 1 more in your Scorebook").
        /// </summary>
        public UnlockCard? SecretCard(CareerResult result)
        {
            var finds = FindsOf(result);
            if (finds.Count == 0) return null;
            var card = new UnlockCard
            {
                Kind = UnlockKind.Secret, Chip = "FOUND", Count = finds.Count, Key = finds[0].Def.Id,
                Title = finds.Count == 1 ? $"Found: {finds[0].Def.Name}" : $"Found {finds.Count}",
                Action = UnlockAction.Scorebook, ActionLabel = "Scorebook",
            };
            card.Feats.AddRange(finds.Select(f => (f.Def.Name, f.Def.Id, f.Def.Text)));
            foreach (var find in finds)
                if (card.Copy == null && find.Rewards.Any(r => r.Kind == "keepsake") && SecretKeepsake(find.Def) is CardCopy copy)
                    (card.Copy, card.Code, card.Rarity) = (copy, copy.Code, copy.Rarity);
            if (finds.Count == 1)
            {
                if (finds[0].Def.HiddenHint.Length > 0) card.Lines.Add(finds[0].Def.HiddenHint);
                card.Lines.AddRange(finds[0].Rewards.Select(r => SecretGave(finds[0].Def, r)).Where(l => l.Length > 0));
                return card;
            }
            card.Lines.AddRange(finds.Take(3).Select(f => f.Def.Name));
            if (finds.Count > 3) card.Lines.Add($"and {finds.Count - 3} more in your Scorebook");
            return card;
        }

        /// <summary>The copy a secret gave (its keepsake id), or null: none, or the card data lacked its card at the find.</summary>
        private CardCopy? SecretKeepsake(AccDef d) => Profile?.Collection.All.FirstOrDefault(c => c.Keepsake == Keepsakes.SecretPrefix + d.Id);

        /// <summary>What a secret gave, as the Found card says it ("" for a keepsake that couldn't be given).</summary>
        private string SecretGave(AccDef d, AccReward r) => r.Kind switch
        {
            "poster" => "A poster for your plate",
            "title" => "A title for your plate",
            "tokens" => r.Amount == 1 ? "A Card Token" : $"{r.Amount} Card Tokens",
            "keepsake" => SecretKeepsake(d) is CardCopy copy ? $"A keepsake: {_cards.Get(copy.Code)?.Name ?? copy.Code.ToString()}" : "",
            "back" when !SecretsMutant("rewardword") => "A card back for your deck",
            "recipe" when !SecretsMutant("rewardword") => "Kit's deck list",
            "scene" => $"Something {(_sceneSpeakers.TryGetValue(r.Id, out var who) ? SpeakerName(who) : "Gus")} wants to tell you",
            _ => "",
        };

        /// <summary>Who speaks first in each story scene (its id to a character's), for the Found card's words; set by LoadCareer.</summary>
        private Dictionary<string, string> _sceneSpeakers = new Dictionary<string, string>();

        /// <summary>What a secret gave, in a word ("Keepsake", "Poster", "Title", "Card back", "Recipe", "Card Token", "Scene": the first that fits).</summary>
        public static string SecretRewardWord(AccDef d)
        {
            var kinds = new HashSet<string>(d.Pays.SelectMany(g => g).Select(r => r.Kind));
            if (SecretsMutant("rewardword")) kinds.ExceptWith(new[] { "back", "recipe" });
            return kinds.Contains("keepsake") ? "Keepsake" : kinds.Contains("poster") ? "Poster" : kinds.Contains("title") ? "Title"
                : kinds.Contains("back") ? "Card back" : kinds.Contains("recipe") ? "Recipe"
                : kinds.Contains("tokens") ? "Card Token" : kinds.Contains("scene") ? "Scene" : "";
        }

        // ---- The finisher chip's echo (Exact Change's hint) --------------------------------------------------------------

        /// <summary>The most a last hit may overshoot by for the results to say so.</summary>
        private const int NearMiss = 300;

        /// <summary>"(they had 2,300)" for the last counted duel, "" when it has none (<see cref="AttachCareer"/> hands it on).</summary>
        private string _finisherEcho = "";

        /// <summary>A one-on-one win whose last hit overshot their LP by 1 to 300, while Exact Change is still to find.</summary>
        private string FinisherEcho(DuelStats? stats, CareerDuelContext? context)
        {
            if (SecretsMutant("echo") || Profile == null || stats == null || context == null || context.Winner != 0 || context.Tag || stats.LpBeforeLastHit <= 0) return "";
            int over = stats.LastHit - stats.LpBeforeLastHit;
            bool open = Career.Find("exact-change") is AccDef { Hidden: true } d && !Secrets.Found(Profile, d.Id);
            return open && over >= 1 && over <= NearMiss ? $"(they had {stats.LpBeforeLastHit:N0})" : "";
        }

        // ---- F12 ---------------------------------------------------------------------------------------------------------

        /// <summary>F12: finds a secret, its card and scenes queued, and saves; null when nothing was found.</summary>
        public CareerResult? DebugFindSecret(string id)
        {
            if (Profile == null) return null;
            var result = Career.FindNow(Profile, id);
            if (result.Finds.Count == 0) return null;
            PendingUnlocks.AddRange(CareerCards(result));
            QueueAlleyStory(CareerEvents(result), new Dictionary<string, string>());
            Save();
            return result;
        }

        /// <summary>F12: drops the secret's record only (its rewards stay).</summary>
        public void DebugForgetSecret(string id)
        {
            if (Profile == null || Career.Find(id) is not AccDef { Hidden: true } || !Profile.Career.Earned.Remove(id)) return;
            Save();
        }
    }
}
