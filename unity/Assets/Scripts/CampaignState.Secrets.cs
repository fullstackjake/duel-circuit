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
        /// no word); and in DuelController.Career and .Toss, bossflag, theirmain, chosesecond, concedenote and savenote. Stage R3's
        /// (docs/dev/SECRETS-R3-SPEC-2026-12-30.md 3.6): unbindyear and unbindsigs (two more facts left as the engine has them),
        /// guestleak (a hidden guest may be named), guestword (Early Delivery says nothing of its guest), bellearly (the bell is out
        /// before the finale), bellpad (the pad can't reach it), bellshow (its find waits for the next open), pickevent and pickbox (the
        /// Pick's packs, its box, say nothing), postcard (nor does a sent one), findearly (a Road or Capsule result plays a screen find's scenes before its card), tinttab (the Backs tab leaves tints out), eventgroup
        /// (the Scorebook leaves event secrets out); and in the duel controller's parts, lessonagain, extradeck, scouted,
        /// guestday (her day never stops a duel) and one of its places each: dayversus (the guests screen's Duel, the results' Rematch),
        /// dayduel (the versus's Duel!), daystart (the duel after its toss) and dayboard (the board's Rematch); firstwin (her first win
        /// reads as a rematch); ownerfree, ownertag and ownereditor (a deck's owner column names her: in Free
        /// Duel, in Tag setup, in the editor); freepick (free play keeps her as the remembered opponent) and one of its places each:
        /// freedraw, freestart, freerematch, tagdraw and tagstart. Stage R4's (docs/dev/SECRETS-R4-SPEC-2026-12-30.md 3.6): cupleak (the
        /// map, the day's tooltip and its circuit's clear name a hidden Tag Cup before its secret), cupcount (the results and the Scorebook
        /// count it), cupnews (that clear never names it), cupside (it takes the other cup's side of the map), cupword (the Found card and the Scorebook say nothing of it),
        /// unbindcups (a cup behind no secret isn't refused), freshnote (the Tournament Pack's page never hints), freshgate (it always
        /// does), wondays (the day chip lists no days won), wonstale (it lists last week's until the next duel),
        /// cuptwice (a clear that also finds the cup's secret names it beside the Found card), cupdays (the Found card says Sundays whatever
        /// the calendar), cupthe (the New circuit card says "the Old Timers' Night") and tiplong (a full week's tooltip runs off the screen).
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
            // The hidden Tag Cups, before anything else: this call is what keeps a cup behind no secret of the data off every save (a mod
            // may have removed the secret, or the whole file), so it must run without accomplishments.txt too, and before a save is read.
            if (!SecretsMutant("unbindcups"))
                foreach (var problem in Circuits.HiddenCupProblems(Career)) UnityEngine.Debug.LogWarning($"circuits.txt: {problem}");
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
            if (!SecretsMutant("unbindyear")) facts.FirstYear = code => _printings?.FirstYear(code, _cards.Get(code)?.Alias ?? 0) ?? 0;
            facts.ShopYear = profile => Circuits.ShopYear(profile);
            if (!SecretsMutant("unbindsigs")) facts.Signatures = () => Unlocks.Signatures.Values.Where(c => c > 0).Distinct().ToList();
            Career.Facts = facts;
            // What only the loaded game can tell: a character or a card the data names that isn't there.
            // (The day's cast is every profile, those without a built-in deck too; it's empty while the calendar is off: nothing to tell by.)
            bool cards = _printings != null, cast = _dayCast.Count > 0;
            foreach (var problem in Career.CheckNames(id => !cast || _dayCast.ContainsKey(id), code => !cards || _cards.Get(code) != null))
                UnityEngine.Debug.LogWarning($"accomplishments.txt: {problem}");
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

        /// <summary>For checks: <see cref="BindSecrets"/> again, as at launch; <paramref name="noFile"/>: as if campaign/accomplishments.txt were missing.</summary>
        public void DebugBindSecrets(bool noFile = false)
        {
            var career = Career;
            if (noFile) Career = Accomplishments.Empty;
            try { BindSecrets(); }
            finally { Career = career; }
        }

        /// <summary>For checks: the signature card the secrets' finisher rule compares with, through the bound facts (0: none, or unbound).</summary>
        public uint DebugSecretSignature(string character) => Career.Facts.SignatureOf(character);
        /// <summary>For checks: a card's base code through the bound facts (an alternate art's own code: unbound).</summary>
        public uint DebugSecretBaseCode(uint code) => Career.Facts.BaseCode(code);
        /// <summary>For checks: what the shop's voice hears of a secret (null: unbound).</summary>
        public bool? DebugSecretVoice(string id) => Voice.SecretFound?.Invoke(id);
        /// <summary>For checks: the same of the alley's voice.</summary>
        public bool? DebugAlleySecretVoice(string id) => AlleyVoice.SecretFound?.Invoke(id);

        // ---- Stage R3's (docs/dev/SECRETS-R3-SPEC-2026-12-30.md 3.5) ------------------------------------------------------

        /// <summary>
        /// A screen event (the bell, a lesson passed again, Gus's Pick bought, a postcard sent): finds its secret, queues its card and
        /// scenes, and saves. False when nothing was found. The campaign screen shows them the next time it opens.
        /// </summary>
        public bool RaiseSecret(string name) => Profile != null && ShowFinds(Career.Raise(Profile, name, Calendar));

        /// <summary>A result's finds queued (their card, then their scenes) and saved; false when it has none.</summary>
        private bool ShowFinds(CareerResult result)
        {
            if (result.Finds.Count == 0) return false;
            PendingUnlocks.AddRange(CareerCards(result));
            int waiting = _storyQueue.Count;
            QueueAlleyStory(CareerEvents(result), new Dictionary<string, string>());
            if (_storyQueue.Count > waiting) _findStory.Add(_storyQueue[^1]);
            Save();
            return true;
        }

        /// <summary>
        /// The scenes of finds a screen raised, whose card waits in <see cref="PendingUnlocks"/>. Not in the save, as the cards aren't:
        /// after a load they play on the next campaign screen like any queued scene.
        /// </summary>
        private readonly HashSet<QueuedStory> _findStory = new HashSet<QueuedStory>();

        /// <summary>
        /// The queue for a duel's result (<see cref="TakeQueuedStory"/>). <paramref name="showsCards"/> false: a result panel that
        /// shows no unlock cards (the Road's, the Capsule's) leaves a find's scenes queued, so its card still comes first, on the
        /// campaign screen. A results screen shows the waiting cards on its Continue, before these scenes: it takes them all.
        /// </summary>
        public List<QueuedStory> TakeResultStory(bool showsCards)
        {
            _findStory.RemoveWhere(b => !_storyQueue.Contains(b) && !_storyInHand.Contains(b)); // (played, or another save's)
            var held = showsCards || PendingUnlocks.Count == 0 || SecretsMutant("findearly") ? new List<QueuedStory>() : _storyQueue.Where(_findStory.Contains).ToList();
            _storyQueue.RemoveAll(held.Contains);
            var taken = TakeQueuedStory();
            _storyQueue.AddRange(held);
            return taken;
        }

        /// <summary>A scouting report was shown for these characters: today's reports remember them, saved when that's news.</summary>
        public void NoteScouted(IEnumerable<string> characters)
        {
            if (Profile == null) return;
            bool news = false;
            foreach (var id in characters.Where(id => id.Length > 0).Distinct().ToList())
            {
                if (Secrets.ScoutedToday(Profile, id, Calendar)) continue;
                Secrets.NoteScouted(Profile, id, Calendar);
                news |= Secrets.ScoutedToday(Profile, id, Calendar);
            }
            if (news) Save();
        }

        /// <summary>Whether a duelist may be named outside the story: false for a hidden guest you haven't beaten.</summary>
        public bool MayShow(string characterId) =>
            SecretsMutant("guestleak") || !Guests.All.Any(g => g.Hidden && g.Character.Id == characterId) || Profile?.HasBeaten(characterId) == true;

        /// <summary>The guest a secret opens ("unlock: secret:&lt;id&gt;" in guests.txt), or null.</summary>
        private Guest? SecretGuest(AccDef d) =>
            SecretsMutant("guestword") ? null : Guests.All.FirstOrDefault(g => g.Unlock.Trim() == "secret:" + d.Id);

        /// <summary>The hidden Tag Cup a secret opens ("hidden: secret:&lt;id&gt;" in circuits.txt), or null.</summary>
        private TagCup? SecretCup(AccDef d) =>
            SecretsMutant("cupword") ? null : Circuits.TagCups.FirstOrDefault(t => t.HiddenUntil == d.Id);

        /// <summary>Whether <paramref name="reward"/>'s own duel found the secret that opens this hidden Tag Cup: its Found card names the cup, so its results don't.</summary>
        public bool FoundWith(TagCup cup, DuelReward reward) =>
            !SecretsMutant("cuptwice") && cup.Hidden && ReferenceEquals(_careerReward, reward) && LastCareer?.Finds.Any(f => f.Def.Id == cup.HiddenUntil) == true;

        /// <summary>
        /// The Found card's line for the Tag Cup a secret opened: "A new Tag Cup, on Sundays: Old Timers' Night", its days as
        /// calendar.txt's event for it has them; without them while the calendar is off or the cup plays any day.
        /// </summary>
        private string SecretCupLine(TagCup cup)
        {
            var days = (Calendar == null ? null : Schedule.EventFor(CalendarEvents.TagCup(cup))?.Days)?.Distinct().OrderBy(d => d).Select(d => GameCalendar.DayName(d) + "s").ToList() ?? new List<string>();
            if (SecretsMutant("cupdays")) days = new List<string> { "Sundays" };
            if (days.Count == 0 || days.Count == 7) return $"A new Tag Cup: {cup.Name}";
            return $"A new Tag Cup, on {(days.Count == 1 ? days[0] : string.Join(", ", days.Take(days.Count - 1)) + " and " + days[days.Count - 1])}: {cup.Name}";
        }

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
        /// (three at most, then "and 1 more in your Scorebook"). A find that opens a Tag Cup says so on either: its story comes with
        /// another's most times. The card draws four lines, so more than three finds with a cup name two.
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
            var cups = finds.Select(f => SecretCup(f.Def)).OfType<TagCup>().Select(SecretCupLine).ToList();
            if (finds.Count == 1)
            {
                if (finds[0].Def.HiddenHint.Length > 0) card.Lines.Add(finds[0].Def.HiddenHint);
                if (SecretGuest(finds[0].Def) != null) card.Lines.Add("A new guest, on Mondays");
                card.Lines.AddRange(cups);
                card.Lines.AddRange(finds[0].Rewards.Select(r => SecretGave(finds[0].Def, r)).Where(l => l.Length > 0));
                return card;
            }
            int named = finds.Count > 3 && cups.Count > 0 ? 2 : 3;
            card.Lines.AddRange(finds.Take(named).Select(f => f.Def.Name));
            if (finds.Count > named) card.Lines.Add($"and {finds.Count - named} more in your Scorebook");
            card.Lines.AddRange(cups);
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
            "tint" => "A mat tint for your side of the table",
            "scene" => $"Something {(_sceneSpeakers.TryGetValue(r.Id, out var who) ? SceneSpeaker(who) : "Gus")} wants to tell you",
            _ => "",
        };

        /// <summary>A scene's speaker by the name the scenes call them: the first when it is their id ("Bryony Tumbrel" is "Bryony"), else as <see cref="SpeakerName"/>.</summary>
        private string SceneSpeaker(string id)
        {
            var first = CharacterName(id).Split(' ')[0];
            return string.Equals(first, id, StringComparison.OrdinalIgnoreCase) ? first : SpeakerName(id);
        }

        /// <summary>Who speaks first in each story scene (its id to a character's), for the Found card's words; set by LoadCareer.</summary>
        private Dictionary<string, string> _sceneSpeakers = new Dictionary<string, string>();

        /// <summary>What a secret gave, in a word ("Guest" for one a guest waits on, "Tag Cup" for one that opens a cup, else "Keepsake", "Poster", "Title", "Card back", "Recipe", "Mat tint", "Card Token", "Scene": the first that fits).</summary>
        public string SecretRewardWord(AccDef d)
        {
            if (SecretGuest(d) != null) return "Guest";
            if (SecretCup(d) != null) return "Tag Cup";
            var kinds = new HashSet<string>(d.Pays.SelectMany(g => g).Select(r => r.Kind));
            if (SecretsMutant("rewardword")) kinds.ExceptWith(new[] { "back", "recipe" });
            return kinds.Contains("keepsake") ? "Keepsake" : kinds.Contains("poster") ? "Poster" : kinds.Contains("title") ? "Title"
                : kinds.Contains("back") ? "Card back" : kinds.Contains("recipe") ? "Recipe" : kinds.Contains("tint") ? "Mat tint"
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
            return ShowFinds(result) ? result : null;
        }

        /// <summary>F12: drops the secret's record only (its rewards stay).</summary>
        public void DebugForgetSecret(string id)
        {
            if (Profile == null || Career.Find(id) is not AccDef { Hidden: true } || !Profile.Career.Earned.Remove(id)) return;
            Save();
        }
    }
}
