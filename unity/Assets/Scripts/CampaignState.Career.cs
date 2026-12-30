using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ygo.Engine.Campaign;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Scorebook in the game (docs/dev/CAREER-SPEC-2026-12-01.md, part D): campaign/accomplishments.txt loaded with the
    /// campaign, the one-time back-fill of an old save at load, the Career counted once per settled duel (<see cref="AfterDuel"/>
    /// for the campaign's results, <see cref="CountCareer"/> for the Road and the settles at load), and what a count shows: the
    /// results' "Accomplishments" row (<see cref="AttachCareer"/>) and its unlock cards. Every DP move is the engine's
    /// (<see cref="Accomplishments"/>, through Profile.Earn); nothing here writes DP.
    /// </summary>
    public sealed partial class CampaignState
    {
        /// <summary>The accomplishments' data and rules (campaign/accomplishments.txt; <see cref="Accomplishments.Empty"/> without it).</summary>
        public Accomplishments Career { get; private set; } = Accomplishments.Empty;

        /// <summary>
        /// What the last counted duel counted and paid (<see cref="AfterDuel"/>, <see cref="CountCareer"/>); null when the last
        /// result counted nothing. A results screen takes it once (<see cref="AttachCareer"/>).
        /// </summary>
        public CareerResult? LastCareer { get; private set; }
        /// <summary>The recorded result <see cref="LastCareer"/> belongs to (null: a count no results screen shows, CountCareer's).</summary>
        private DuelReward? _careerReward;
        /// <summary>The last count is shown (a results screen took it) or its cards were handed on (<see cref="FlushCareerCards"/>).</summary>
        private bool _careerShown;

        /// <summary>For checks: the context the last count was given (AfterDuel's or CountCareer's).</summary>
        public CareerDuelContext? DebugLastContext { get; private set; }

        /// <summary>The results' DP row and the Road's summary word for it.</summary>
        public const string CareerRowLabel = "Accomplishments";

        /// <summary>Loads the data (the constructor's, before the save): problems go to the log, scenes are checked against story.txt.</summary>
        private void LoadCareer(string campaignFolder)
        {
            var story = Story.Load(Path.Combine(campaignFolder, "story.txt"));
            var scenes = new HashSet<string>(story.Scenes.Select(s => s.Id));
            Career = Accomplishments.Load(campaignFolder, scenes.Contains);
            foreach (var scene in story.Scenes) // (who a secret's scene is with, for its Found card: CampaignState.Secrets)
                if (scene.Lines.FirstOrDefault(l => l.Speaker.Length > 0 && l.Speaker != "-") is StoryLine first) _sceneSpeakers[scene.Id] = first.Speaker;
            foreach (var problem in Career.Problems) UnityEngine.Debug.LogWarning($"accomplishments.txt: {problem}");
        }

        /// <summary>
        /// A count's result, kept for the results screen of <paramref name="reward"/> (null result: nothing to show). Any count
        /// still unshown is handed on first, so its cards are never lost (<see cref="FlushCareerCards"/>).
        /// </summary>
        private void KeepCareer(CareerResult? result, DuelReward? reward)
        {
            FlushCareerCards();
            LastCareer = result;
            _careerReward = reward;
            _finisherEcho = "";
            _careerShown = result == null || reward == null;
        }

        /// <summary>
        /// The last count's results screen never showed (the menu, the editor or the shop opened in its 2 s, another duel
        /// started): its unlock cards go to <see cref="PendingUnlocks"/> for the next campaign screen, once. Its DP was paid at
        /// the count. Called as a duel starts, as the campaign screen opens and before every new count.
        /// </summary>
        public void FlushCareerCards()
        {
            if (LastCareer == null || _careerShown) return;
            _careerShown = true;
            PendingUnlocks.AddRange(CareerCards(LastCareer));
        }

        /// <summary>A new duel starts: the last duel's count is no longer a results screen's to show (its cards, unshown, wait).</summary>
        public void ForgetCareer() => KeepCareer(null, null);

        /// <summary>
        /// The Career for a duel settled outside the results screens (the Road's finish, a duel left mid-way and settled at load):
        /// counted once (<see cref="Accomplishments.AfterDuel"/>), its unlock cards held for the next campaign screen
        /// (<see cref="PendingUnlocks"/>). The caller saves. Named so the Road's files keep LedgerCheck's source guard clean.
        /// <paramref name="dayEvent"/>: the calendar event (the Road's CalendarEvents.Road): the day's time is spent first (a
        /// settle's Left end spends nothing) and the day turns last, if due (<see cref="TurnLine"/>; CALENDAR-SPEC 9.2).
        /// </summary>
        public CareerResult? CountCareer(DuelStats? stats, CareerDuelContext context, bool queueScenes = false, string? dayEvent = null)
        {
            if (Profile == null) return null;
            int oldDay = Calendar?.Day ?? 0;
            bool counted = Calendar?.Count(context.End, dayEvent) == true;
            if (counted) CalendarCounted(context, dayEvent);
            DebugLastContext = context;
            var result = Career.AfterDuel(Profile, stats, context, Calendar);
            KeepCareer(result, null); // (shown: no results screen takes it; its cards wait below)
            PendingUnlocks.AddRange(CareerCards(result));
            // A settle with no results screen of its own queues the count's scenes (the once-only scorebook) for the campaign screen.
            if (queueScenes) QueueAlleyStory(CareerEvents(result), new Dictionary<string, string>());
            // Last: the day turns when due, only on a counted result (a settle's Left end never moves the clock; no results
            // screen of these: the campaign screen shows the turn).
            var heldBefore = HeldChallenges();
            TurnLine = counted && Calendar?.TurnIfDue() == true ? Calendar!.TurnText(oldDay) : null;
            NoteTurnForfeits(heldBefore, TurnLine != null); // (no results screen of these shows it)
            _turnReward = null;
            return result;
        }

        private const string AccomplishEvent = "accomplish:";

        /// <summary>
        /// The story triggers a count raised that have a scene (scorebook, careertrophy, careerbackfill, a secret found's
        /// accomplish: and the first's secretfirst), in the engine's order. A listed accomplishment's accomplish: has none.
        /// </summary>
        public static IEnumerable<string> CareerEvents(CareerResult? result)
        {
            if (result == null) return Enumerable.Empty<string>();
            var found = new HashSet<string>(SecretsMutant("scene") ? Enumerable.Empty<string>() : result.Finds.Select(f => AccomplishEvent + f.Def.Id));
            return result.Events.Where(e => !e.StartsWith(AccomplishEvent, StringComparison.Ordinal) || found.Contains(e));
        }

        /// <summary>
        /// An old save's first load (after <see cref="CatchUpUnlocks"/>): the one-time back-fill (<see cref="Accomplishments.Backfill"/>),
        /// its cards held for the campaign screen, its scene queued, the notice ("Gus found your old record: +600 DP"), saved.
        /// A save made new, or back-filled before, does nothing.
        /// </summary>
        private void CatchUpCareer()
        {
            if (Profile == null || Profile.Career.BackfillDone) return;
            var result = Career.Backfill(Profile);
            if (result.Earned.Count > 0)
            {
                PendingUnlocks.AddRange(CareerCards(result));
                QueueAlleyStory(CareerEvents(result), new Dictionary<string, string>());
            }
            if (result.Dp > 0)
                CatchUpNote = string.Join("  ·  ", new[] { CatchUpNote, $"Gus found your old record: +{result.Dp:N0} DP" }.Where(n => n.Length > 0));
            Save();
        }

        /// <summary>A duel left mid-way, settled at load (an alley stake, an alley bracket game, a road duel): a loss, ended Left.</summary>
        private void CountLeft(CareerMode mode, string opponent, DuelReward? reward, string deck = "")
        {
            if (Profile == null) return;
            if (deck.Length == 0) deck = Profile.Deck; // the deck played: the alley's Duel! made it yours before it saved
            CountCareer(null, new CareerDuelContext
            {
                Mode = mode, End = DuelEnd.Left, Winner = 1, Opponent = opponent, Reward = reward, DeckName = deck, MainHash = MainHashOf(deck),
            }, queueScenes: true);
        }

        // ---- The results screen ------------------------------------------------------------------------------------------

        /// <summary>
        /// A results screen about to show (CampaignScenes.ShowResults' hook, after its unlock cards are filled): the last count,
        /// once, as its "Accomplishments" row when it paid DP (before a clear's prize row; a stakes row on the alley's screen), its
        /// badges and BEST tags (<see cref="CampaignScenes.Results.Career"/>) and its unlock cards. Without the row the count-up
        /// would start off by the DP it paid.
        /// </summary>
        public void AttachCareer(CampaignScenes.Results r)
        {
            AttachTurnLine(r); // the result that ended a day says so (CampaignState.Calendar)
            if (r.Career != null || LastCareer == null || _careerShown || Profile == null) return;
            // Only the results of the duel it counted (as FillNews matches LastAfterDuel): that recorded reward, its EXP, the DP
            // now. Any other screen leaves it be (its cards go on at the next flush).
            if (LastAfterDuel is not { } last || !ReferenceEquals(last.reward, _careerReward) || last.reward.Exp != r.Exp.earned || r.TotalDp != Profile.Dp) return;
            _careerShown = true;
            var career = LastCareer;
            r.Career = career;
            r.FinisherEcho = _finisherEcho;
            if (career.Dp > 0)
            {
                if (r.Stakes.Count > 0)
                {
                    int at = r.Stakes.FindIndex(s => s.what == "Duel Points");
                    var row = (CareerRowLabel, $"+{career.Dp:N0} DP", UiTheme.Current.Gold);
                    if (at >= 0) r.Stakes.Insert(at, row); else r.Stakes.Add(row);
                }
                else
                {
                    int at = r.PrizeRow >= 0 && r.PrizeRow < r.Earnings.Count ? r.PrizeRow : r.Earnings.Count;
                    r.Earnings.Insert(at, (CareerRowLabel, career.Dp));
                    if (r.PrizeRow >= at) r.PrizeRow++;
                    r.CareerRow = at;
                }
            }
            // Stage 2: a challenge this duel met that waits on the duel minimum says so ("Trap Day is met: it pays after one more
            // duel today."); one paid in this result is in the row's DP and on the Accomplishment card.
            if (Calendar is GameCalendar c)
                foreach (var met in career.ChallengesMet)
                    if (Career.StateOf(Profile, c, met) == Accomplishments.ChallengeState.Held)
                    {
                        bool day = met.Scope == AccScope.Day;
                        int more = Math.Max(1, day ? c.DailyMin - c.DuelsToday : c.WeeklyMin - c.DuelsThisWeek);
                        r.Notes.Add(($"{met.Name} is met: it pays after {MoreDuels(more)} {(day ? "today" : "this week")}.", false));
                    }
            // ...and one the result's own turn dropped (met, but the day or week ended before the minimum).
            foreach (var lost in _turnForfeits) r.Notes.Add((lost, true));
            var cards = CareerCards(career);
            if (cards.Count > 0) r.Cards = MergeUnlocks((r.Cards ?? new List<UnlockCard>()).Concat(cards), Profile.Tokens);
        }

        // ---- Unlock cards ------------------------------------------------------------------------------------------------

        /// <summary>
        /// A count's unlock cards (9.3): one Accomplishment card for its first-times, tiers, titles and posters (merged like
        /// the Level card, "3 accomplishments"), and its tokens on a Card Tokens card. Repeats make no card. The secrets it found
        /// have a card of their own, which says what they gave, tokens included (<see cref="SecretCard"/>).
        /// </summary>
        public List<UnlockCard> CareerCards(CareerResult result)
        {
            var feats = new List<(string line, string id, string text)>();
            int tokens = 0;
            // (The mutant merges only a circuit duel's find, and only with a listed one: a find on its own keeps its card.)
            bool merged = SecretsMutant("merge") && DebugLastContext?.Mode == CareerMode.Circuit && result.Earned.Any(e => !e.Def.Hidden && (e.First || e.Tier > 0));
            foreach (var e in result.Earned.Where(e => (e.First || e.Tier > 0) && (!e.Def.Hidden || merged)))
            {
                var d = e.Def;
                int dp = e.Rewards.Where(r => r.Kind == "dp").Sum(r => r.Amount);
                tokens += e.Rewards.Where(r => r.Kind == "tokens").Sum(r => r.Amount);
                // A day or week challenge paid (Stage 2): named as one; a week already at its cap paid it nothing.
                string? challenge = d.Scope == AccScope.Day ? "Today's challenge" : d.Scope == AccScope.Week ? "This week's challenge" : null;
                string line = challenge != null
                    ? (dp > 0 ? $"{challenge}: {d.Name} · +{dp:N0} DP" : $"{challenge}: {d.Name} · the week's challenge DP is all paid")
                    : e.Tier > 0
                    ? (dp > 0 ? $"{d.Name} {Accomplishments.Roman(e.Tier)} · +{dp:N0} DP" + (e.Backfill ? ", from Gus's old tally" : "") : $"{d.Name} {Accomplishments.Roman(e.Tier)}")
                    : dp > 0 ? $"Accomplished: {d.Name} · +{dp:N0} DP" : $"Accomplished: {d.Name}";
                feats.Add((line, d.Id, d.Text));
                foreach (var reward in e.Rewards)
                {
                    if (reward.Kind == "title" && Career.Titles.FirstOrDefault(t => t.Id == reward.Id) is TitleDef title)
                        feats.Add(($"New title: {title.Text} · wear it from the Locker", d.Id, d.Text));
                    if (reward.Kind == "poster" && Career.Posters.FirstOrDefault(p => p.Id == reward.Id) is Poster poster)
                        feats.Add(($"New poster: {poster.Title} · hang it from the Locker", d.Id, d.Text));
                }
            }
            var cards = new List<UnlockCard>();
            if (!merged && SecretCard(result) is UnlockCard found) cards.Add(found);
            if (feats.Count > 0) cards.Add(AccomplishmentCard(feats));
            if (tokens > 0) cards.Add(TokensCard(tokens, new List<string> { "Gus's scorebook" }, Array.Empty<string>(), Profile?.Tokens ?? tokens));
            return cards;
        }

        /// <summary>The Accomplishment card for a list of feats (line, the entry's id, its condition): one, or several merged.</summary>
        private static UnlockCard AccomplishmentCard(List<(string line, string id, string text)> feats)
        {
            var card = new UnlockCard
            {
                Kind = UnlockKind.Accomplishment, Chip = feats.Count == 1 ? "ACCOMPLISHED" : "ACCOMPLISHMENTS", Count = feats.Count,
                Action = UnlockAction.Scorebook, ActionLabel = "Scorebook", Key = feats[0].id,
            };
            card.Feats.AddRange(feats);
            if (feats.Count == 1)
            {
                card.Title = feats[0].line;
                if (feats[0].text.Length > 0) card.Lines.Add(feats[0].text);
            }
            else
            {
                card.Title = $"{feats.Count} accomplishments";
                if (feats.Count <= 4) card.Lines.AddRange(feats.Select(f => f.line));
                else
                {
                    card.Lines.AddRange(feats.Take(3).Select(f => f.line));
                    card.Lines.Add($"and {feats.Count - 3} more in your Scorebook");
                }
            }
            return card;
        }

        /// <summary>Several Accomplishment cards (a held result's and a new one's) as one.</summary>
        private static UnlockCard MergeAccomplishments(List<UnlockCard> cards) =>
            cards.Count == 1 ? cards[0] : AccomplishmentCard(cards.SelectMany(c => c.Feats).ToList());

        // ---- The Locker's Titles tab ---------------------------------------------------------------------------------------

        /// <summary>How a title is earned, as the Locker shows a locked one: "Trapsmith III", "Victor V", "Long Haul".</summary>
        public string TitleHint(string id)
        {
            foreach (var d in Career.All)
                for (int g = 0; g < d.Pays.Count; g++)
                    if (d.Pays[g].Any(r => r.Kind == "title" && r.Id == id))
                        return d.Scope == AccScope.Career ? $"{d.Name} {Accomplishments.Roman(g + 1)}" : d.Name;
            return "";
        }
    }
}
