using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Your Weekend Cup duels (docs/dev/DAYTIME-SPEC-2026-12-02.md section 6, 11.3 part D3): the versus screen for your current
    /// match (a Saturday round or a Sunday cut match), with the deck you entered; the normal coin toss (cup duels are not single
    /// duels: no First Light; a best-of-three's later game is chosen by the last game's loser); the duel live in the save as
    /// "liveduel weekend &lt;round, or 10 + cut match&gt;" (a quit settles as a loss at the next load); the result through the
    /// cup (the only app call of its record), then CampaignState.AfterDuel with a Weekend context and the phase's calendar
    /// event, read before the record (trap 14). A draw replays at the same table. Cup duels pay no per-duel DP and no repeat pay.
    /// Every CPU plays its own deck at full strength: nothing here touches a CPU, a playbook or a deck.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>Your cup match being dueled (a round 0-3, or 10 + a cut match), or null.</summary>
        private int? _cupMatch;

        /// <summary>Set by the cup's screen (E3): opens it on its Rounds tab. Called after a cup result and on the versus's Back.</summary>
        public Action? ShowCupScreen { get; set; }

        /// <summary>For checks: the last cup result recorded here, with its match and the calendar event it counted under.</summary>
        private (int match, WeekendResult result, string? dayEvent)? _lastCupResult;

        private void BackToCup()
        {
            if (ShowCupScreen != null) ShowCupScreen();
            else _campaignScreen.Open();
        }

        /// <summary>A cup seat's character: the roster's, else the cast's, else a stand-in named by the id.</summary>
        private Personality CupCharacter(string id) =>
            _roster.FirstOrDefault(p => p.Id == id)
            ?? (_campaign.Cast.TryGetValue(id, out var cast) ? cast : null)
            ?? new Personality { Id = id, Name = _campaign.CharacterName(id) };

        /// <summary>A seat's scouting report, then back to the cup's screen.</summary>
        public void ShowCupScout(BracketEntrant seat)
        {
            if (seat == null || seat.You) return;
            _campaignScreen.Close();
            _scenes.ShowScoutReport(Scouts((CupCharacter(seat.Character).Name, seat.Deck)), BackToCup);
        }

        /// <summary>The rules your deck plays under in a cup duel: the division's circuit's (the entry's legality check).</summary>
        private FormatRules? CupDuelRules()
        {
            if (_campaign.Cup is not WeekendCup cup || _campaign.CupEntry is not WeekendEntry e || cup.Block.Division(e.Division) is not WeekendDivision d) return null;
            return _campaign.Rules(cup.RulesCircuit(d));
        }

        /// <summary>The stage line of a cup match: "Round 2 of 3", "Semi-final", "Final, game 2".</summary>
        private string CupStage(WeekendEntry e, int match)
        {
            if (match < WeekendCup.CutMatchBase) return $"Round {match + 1} of {e.Rounds.Rounds}";
            int cm = match - WeekendCup.CutMatchBase;
            if (e.Cut == null) return "Top four";
            if (cm != e.Cut.Final) return "Semi-final";
            int game = e.CutGamesA[cm] + e.CutGamesB[cm] + 1;
            return e.Cut.FinalBestOf > 1 ? $"Final, game {game}" : "Final";
        }

        /// <summary>
        /// The versus screen for your current cup match (the campaign screen closed): your entered deck (locked: no arrows), the
        /// opponent's deck as drawn, the day's cost line. Duel! marks the match live (saved) and takes its duel seed; Back returns
        /// to the cup's screen.
        /// </summary>
        public void StartCupDuel()
        {
            var profile = _campaign.Profile;
            var cup = _campaign.Cup;
            if (profile == null || cup == null || _campaign.CupNext() is not { } next || cup.EntryOf(profile) is not WeekendEntry e)
            {
                BackToCup();
                return;
            }
            _campaignScreen.Close();
            MainStreetTheme();
            int m = next.match;
            var them = next.opponent;
            var who = CupCharacter(them.Character);
            var d = cup.Block.Division(e.Division);
            var rules = CupDuelRules() ?? _campaign.Rules(-1);
            var deckName = e.Deck;
            var yourDeck = _library.Contains(deckName) ? _library.Load(deckName) : new Deck();
            var theirDeck = _library.Contains(them.Deck) ? _library.Load(them.Deck) : new Deck();
            int wins = profile.WinsAgainst(who.Id), losses = profile.Losses.TryGetValue(who.Id, out var l) ? l : 0;
            int you = CampaignState.YouSeat(e);
            var stage = CupStage(e, m);
            var you1 = new CampaignScenes.Side
            {
                Name = "You", Deck = VersusDeckName(deckName),
                DeckNote = "(entered: locked until you're out)",
                Showcase = CampaignScenes.ShowcaseOf(yourDeck, _cardPack!),
                Detail = $"{e.Rounds.WinsOf(you)}-{e.Rounds.LossesOf(you)} · you have {profile.Dp:N0} DP"
                         + (rules.List != null ? $"\nBan list: {rules.List.Name}" : ""),
            };
            var themSide = new CampaignScenes.Side
            {
                Name = who.Name, Title = who.Title, Deck = DeckTitle(them.Deck),
                DeckNote = them.Elo > 0 ? $"(#{them.Seed} · Elo {them.Elo:N0})" : $"(#{them.Seed})",
                Showcase = CampaignScenes.ShowcaseOf(theirDeck, _cardPack!), Quote = who.Intro, Portraits = { who.Id },
                Detail = who.StyleSummary + (wins + losses > 0 ? $"\nYour record against them: {wins}-{losses}" : "\nFirst meeting"),
            };
            var title = $"{cup.Block.Name}{(d != null ? " · " + d.Name : "")}";
            _scenes.ShowVersus(title, $"{stage} · your entered deck plays every round", you1, themSide,
                start: () =>
                {
                    // A deck that stopped being legal (cards sold): no duel; the cup's screen says why on its line.
                    if (d != null && _campaign.CupDeckProblem(d, deckName) is string problem)
                    {
                        _ownedNote = $"<color=#FF8A8A>{VersusDeckName(deckName)} isn't legal in the {d.Name}:</color> {problem}";
                        StartCupDuel();
                        return;
                    }
                    // Live from here with its own duel seed (each start the next: a replayed draw, a final's next game).
                    uint duelSeed = cup.StartYours(profile); // 0 while a road duel is live
                    if (duelSeed == 0) { BackToCup(); return; }
                    _versusDeck = deckName;
                    BeginLiveDuel(LiveDuels.Weekend, ev: m);
                    _campaign.Save();
                    seed = (int)(duelSeed & 0x7FFFFFFF);
                    // The normal coin toss (no First Light); a best-of-three's later game: the last game's loser chooses.
                    int cm = m - WeekendCup.CutMatchBase;
                    bool? leftChooses = null;
                    int game = 0;
                    if (m >= WeekendCup.CutMatchBase && e.Cut != null && cm == e.Cut.Final && e.Cut.FinalBestOf > 1)
                    {
                        game = e.CutGamesA[cm] + e.CutGamesB[cm] + 1;
                        var (a, _) = e.Cut.Pair(cm);
                        int yourSide = a == e.Cut.YourSlot ? 0 : 1;
                        if (game > 1 && e.CutLastLoser[cm] >= 0) leftChooses = e.CutLastLoser[cm] == yourSide;
                    }
                    CoinToss("You", who.Name, deckName, them.Deck, StartCupDuelNow, leftChooses: leftChooses, game: game);
                },
                back: BackToCup,
                scouts: Scouts((who.Name, them.Deck)), note: TakeOwnedNote(), texts: _campaign.TextsLine(yourDeck, rules));
            VersusDayCost(m < WeekendCup.CutMatchBase ? cup.Block.RoundsEventId : cup.Block.CutEventId);
        }

        /// <summary>After the toss: your entered deck against theirs, as drawn (their deck as built, at full strength).</summary>
        private void StartCupDuelNow()
        {
            var profile = _campaign.Profile;
            var cup = _campaign.Cup;
            if (profile == null || cup == null || _campaign.CupNext() is not { } next || cup.EntryOf(profile) is not WeekendEntry e)
            {
                BackToCup();
                return;
            }
            var them = next.opponent;
            _pickCharacter[0] = -1;
            _pickDeck[0] = e.Deck;
            int at = _roster.FindIndex(p => p.Id == them.Character);
            _pickCharacter[1] = Math.Max(0, at);
            _pickDeck[1] = _allDecks.Contains(them.Deck) ? them.Deck : OwnDecks(_roster[_pickCharacter[1]])[0];
            ShowPicks();
            _paused = false;
            NewDuel(cupMatch: next.match);
        }

        /// <summary>
        /// At the end of your cup duel: the phase's calendar event read first, then the cup's record (CPU tables and pay as the
        /// engine does them), then AfterDuel with the Weekend context, saved, and the results. False when this isn't one.
        /// </summary>
        private bool FinishCupDuel()
        {
            if (_cupMatch is not int m || _watching != null) return false;
            if (_campaign.Profile is not Profile profile || _campaign.Cup is not WeekendCup cup) return false;
            if (cup.CurrentMatch(profile) != m || cup.EntryOf(profile) is not WeekendEntry e) return false;
            int you = CampaignState.YouSeat(e);
            BracketEntrant? them = m < WeekendCup.CutMatchBase
                ? (e.Rounds.TableOf(m, you) is SwissTable t ? e.Seats[t.Other(you)] : null)
                : e.Cut != null && e.Cut.Opponent(m - WeekendCup.CutMatchBase) is int o && o >= 0 ? e.Cut.Slots[o] : null;
            if (them == null) return false;
            _cupMatch = null;
            var who = CupCharacter(them.Character);
            int winner = _board.Winner > 1 ? 2 : _board.Winner;
            var end = CareerDuelContext.EndOf(_runner?.Result.Reason ?? 0);
            var stage = CupStage(e, m);
            var result = RecordCupResult(profile, cup, m, winner, end,
                reward => CareerContext(CareerMode.Weekend, reward, them.Character, false), _tally, _stats);
            if (result == null) return false;
            var queued = result.Events.ToList();
            AddGrantEvents(queued, result.Reward);
            AddCareerEvents(queued);
            _campaign.Save();
            var headline = winner > 1 ? "Draw!" : winner == 0 ? "You win!" : $"{who.Name} wins!";
            var said = winner > 1 ? "" : winner == 0 ? who.LoseLine : who.WinLine;
            var quote = _runner?.Result.Reason == DuelRunner.ReasonYataLock
                ? (winner == 0 ? $"{who.Name} is Yata-locked!" : "You're Yata-locked: no cards and no draws left.") : said;
            ShowResultsSoon(queued, result.Reward.Grants, story => ShowCupResults(m, stage, who, result, winner, said, story));
            _view.SetResult(headline, quote, $"{result.Reward.Summary}   ·   {profile.Dp:N0} DP");
            if (quote.Length > 0) _view.AppendLog($"{who.Name}: \"{quote}\"");
            _view.AppendLog($"{cup.Block.Name}: {result.Reward.Summary}.");
            return true;
        }

        /// <summary>
        /// The one record of a cup result (the real result branch and the checks' hook): the phase's calendar event read first (trap
        /// 14: after the record your match has moved on), the cup's record (CPU tables and pay as the engine does them), the live
        /// line cleared, AfterDuel with the Weekend context (Big Week on a title) and that event, the note's line; saved. Null when
        /// no match of yours is <paramref name="m"/>.
        /// </summary>
        private WeekendResult? RecordCupResult(Profile profile, WeekendCup cup, int m, int winner, DuelEnd end,
            Func<DuelReward, CareerDuelContext> contextOf, DuelTally? tally, DuelStats? stats)
        {
            if (cup.CurrentMatch(profile) != m) return null;
            string? dayEvent = cup.EventFor(profile);
            var result = cup.RecordYours(profile, _campaign.Library, winner, end, _campaign.Matchups);
            if (result == null) return null;
            _campaign.EndLiveDuel(); // the live line goes with this result's save
            var context = contextOf(result.Reward);
            context.Mode = CareerMode.Weekend;
            context.BigEvent = result.Title && winner == 0; // Big Week: the title's duel (spec 6.8)
            _campaign.AfterDuel(result.Reward, "", tally, false, tag: false, career: context, stats: stats, dayEvent: dayEvent);
            _campaign.CupResultNews(m, winner, result);
            _lastCupResult = (m, result, dayEvent);
            _campaign.Save();
            return result;
        }

        /// <summary>
        /// Checks only (-weekendcheck's rows, D3's and E3's): records your current cup match as the result branch does (event id
        /// first, the record, AfterDuel with a Weekend context and the event, the note's line, saved), with no duel, versus or
        /// results screen. Null when no match of yours can be recorded.
        /// </summary>
        private WeekendResult? WeekendHookResult(int winner, DuelEnd end = DuelEnd.Natural)
        {
            if (_campaign.Profile is not Profile profile || _campaign.Cup is not WeekendCup cup) return null;
            int m = cup.CurrentMatch(profile);
            if (m < 0 || cup.EntryOf(profile) is not WeekendEntry e) return null;
            int you = CampaignState.YouSeat(e);
            BracketEntrant? them = m < WeekendCup.CutMatchBase
                ? (e.Rounds.TableOf(m, you) is SwissTable t ? e.Seats[t.Other(you)] : null)
                : e.Cut != null && e.Cut.Opponent(m - WeekendCup.CutMatchBase) is int o && o >= 0 ? e.Cut.Slots[o] : null;
            if (them == null) return null;
            int w = end == DuelEnd.Left ? 1 : winner;
            return RecordCupResult(profile, cup, m, w, end, reward => new CareerDuelContext
            {
                Mode = CareerMode.Weekend, End = end, Winner = w, Opponent = them.Character, DeckName = e.Deck, Reward = reward,
            }, null, null);
        }

        /// <summary>After your cup duel: the results (EXP, level-ups' tokens, the pay this result gave), then the cup's screen.</summary>
        private void ShowCupResults(int m, string stage, Personality who, WeekendResult result, int winner, string quote, List<CampaignState.QueuedStory> story)
        {
            var profile = _campaign.Profile!;
            var cup = _campaign.Cup;
            var e = cup?.EntryOf(profile);
            MainStreetTheme();
            var r = new CampaignScenes.Results
            {
                Won = winner == 0,
                Headline = winner > 1 ? "Draw" : winner == 0 ? "Victory!" : "Defeat",
                Speaker = who.Name,
                Quote = quote,
                Portrait = who.Id,
                Circuit = $"{cup?.Block.Name ?? "Weekend Cup"} · {stage} against {who.DisplayName}",
                TotalDp = profile.Dp,
                ProgressItem = "Round", ProgressTitle = "YOUR ROUNDS",
            };
            if (e != null)
            {
                int you = CampaignState.YouSeat(e);
                r.Progress = Enumerable.Range(0, e.Rounds.Rounds).Select(k => e.Rounds.TableOf(k, you) is SwissTable t && t.Winner == you).ToList();
            }
            // The pay this result gave: the placement's, then the finish bonus as its own row (JAK-156: news.Dp holds both).
            if (result.Paid is WeekendNews paid)
            {
                int place = paid.Dp - paid.Finish;
                if (place > 0) r.Earnings.Add((result.Title ? "Title" : result.Out ? cupPlace(result.Placement) : "The top four", place));
                if (paid.Finish > 0) r.Earnings.Add(("Finish bonus", paid.Finish));
            }
            var (into, needed) = Leveling.Progress(profile.Exp);
            r.Exp = (result.Reward.Exp, profile.Level, into, needed);
            int wins = profile.WinsAgainst(who.Id), losses = profile.Losses.TryGetValue(who.Id, out var l) ? l : 0;
            r.Record = $"Against {who.Name}: <b>{wins}</b> win{(wins == 1 ? "" : "s")}, <b>{losses}</b> loss{(losses == 1 ? "" : "es")}";
            if (result.Reward.Summary.Length > 0) r.Unlocks.Add(result.Reward.Summary);
            if (result.Paid is WeekendNews owed && owed.PacksOwed > 0) r.Unlocks.Add($"{CampaignState.Packs(owed.PacksOwed)} at the counter: open them on the cup's screen.");
            AddGrants(r, result.Reward);
            _scenes.LastResults = r;
            void Then(Action then) => PlayResultStory(story, then);
            var buttons = new List<(string, Action)>();
            if ((result.Replay || result.NextGame) && _campaign.CupNext() != null)
                buttons.Add((result.Replay ? "Play it again" : $"Game {result.Game + 1}", () => Then(StartCupDuel)));
            buttons.Add(("Back to the cup", () => Then(BackToCup)));
            _scenes.ShowResults(r, continueAction: () => Then(BackToCup), rematch: Requeued(story, BackToCup), shop: Requeued(story, () => _shop.Open()), buttons: buttons);

            string cupPlace(int placement) => _campaign.CupPlaceText(placement);
        }
    }
}
