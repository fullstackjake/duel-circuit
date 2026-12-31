using System.Collections.Generic;
using System.Linq;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Scorebook in the duels (docs/dev/CAREER-SPEC-2026-12-01.md, part D): the duel's <see cref="DuelStats"/> beside its
    /// tally (your own campaign and road duels only), the Career's context for each settle path (<see cref="CareerContext"/>),
    /// its scenes with the result's, the Scorebook screen (part E's) and its three doors: the campaign bar's wallet line, the
    /// Menu's Scorebook and an unlock card's action. Esc (its Close) goes back to where it was opened.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>What you played in the duel being played, for the Career (null: replays, free play, lessons, shows, watched duels).</summary>
        private DuelStats? _stats;

        private ScorebookScreen _scorebook = null!;

        /// <summary>Where the Scorebook was opened from (its Close goes back there).</summary>
        private enum ScorebookFrom { Campaign, Menu, Unlocks }
        private ScorebookFrom _scorebookFrom;
        private bool _scorebookAway;
        /// <summary>For checks: the tab and row the Scorebook was last opened on.</summary>
        private (string tab, string? focus) _scorebookOpenedOn = ("", null);

        /// <summary>
        /// You were given the choice at the toss screen and chose to go second: set by <see cref="CoinToss"/> only around the
        /// start it calls, and that duel's own once <see cref="WatchCareer"/> has taken it.
        /// </summary>
        private bool _choseSecond, _duelChoseSecond;

        /// <summary>Gus's line in the Concede dialog, while Plays It Out is unfound (SECRETS-R2-SPEC 6).</summary>
        private const string ConcedeNoteLine = "Gus: Nobody takes a card for losing. Some folks play every one out anyway.";
        /// <summary>Gus's line in the editor's Save tooltip, while Deck Whisperer is unfound (SECRETS-R2-SPEC 6).</summary>
        private const string SaveNoteLine = "Gus: Some decks don't need fixing.";
        /// <summary>The run of wins with one unchanged main deck from which Save's tooltip has its line.</summary>
        private const int SaveNoteRun = 5;

        /// <summary>Start's hook (after the campaign screen, the scenes and the menu exist).</summary>
        private void InitCareer()
        {
            _scorebook = gameObject.AddComponent<ScorebookScreen>();
            _scorebook.Init(_campaign, _cardPack!);
            _scorebook.Closed += ScorebookClosed;
            _scorebook.BountiesClicked += ScorebookBounties;
            _campaignScreen.ScorebookClicked += () => { if (_campaign.Profile != null) OpenScorebook(ScorebookFrom.Campaign); };
            _scenes.AttachCareer = _campaign.AttachCareer;
            // Your title under your name on your plate, in a one-on-one duel you play (BoardView.YourTitle).
            _view.YourTitle = () => _tag == null && _campaign.Profile is Profile p ? _campaign.Career.TitleText(p) : null;
            _menu.HasScorebook = () => _campaign.Profile != null;
            _view.ConcedeNote = ConcedeNoteNow;
            _editor.SaveNote = SaveNoteFor;
            // Did the Homework: every Scout button ends in the one panel, which says whose reports it showed.
            _scenes.ScoutShown = ids => { if (!CampaignState.SecretsMutant("scouted")) _campaign.NoteScouted(ids); };
        }

        /// <summary>A secret this save can still find (false with no save, or without its entry in the data).</summary>
        private bool SecretOpen(string id) =>
            _campaign.Profile is Profile p && _campaign.Career.Find(id) is AccDef { Hidden: true } && !Secrets.Found(p, id);

        /// <summary>The Concede dialog's line: a duel the Career counts, Plays It Out unfound; else null.</summary>
        private string? ConcedeNoteNow() =>
            _stats != null && SecretOpen("plays-it-out") && !CampaignState.SecretsMutant("concedenote") ? ConcedeNoteLine : null;

        /// <summary>Save's line for the main deck shown: at least <see cref="SaveNoteRun"/> wins in a row with it, Deck Whisperer unfound; else null.</summary>
        private string? SaveNoteFor(IReadOnlyList<uint> main) =>
            SecretOpen("whisperer") && !CampaignState.SecretsMutant("savenote")
            && Secrets.DeckRun(_campaign.Profile!, main.Select(c => Banlist.BaseCode(c, _cardPack!))) >= SaveNoteRun ? SaveNoteLine : null;

        /// <summary>
        /// NewDuel's hook, after the tally and the tag seats are subscribed: the duel's stats when it counts (a campaign or road
        /// duel you play; never a watched bracket final, a lesson, a show or free play), subscribed after them. The last duel's
        /// count stops being a results screen's.
        /// </summary>
        private void WatchCareer(bool counts, bool tag)
        {
            _campaign.ForgetCareer();
            _duelChoseSecond = _choseSecond;
            _choseSecond = false;
            _stats = counts && _tally != null && _runner != null
                ? new DuelStats(_tally, _cardPack, tag && _tagSeats.Length > 0 ? () => TagDuel.Role(_tagSeats[0]) == 0 : null)
                : null;
            if (_stats != null) _runner!.MessageReceived += _stats.Observe;
        }

        /// <summary>
        /// The Career's facts for the duel that just ended (8.4): its mode, how it ended (the runner's end reason; a duel left
        /// mid-way passes <paramref name="end"/>), the winner, who sat across (and your partner), your deck as played (its name
        /// and main deck in base codes) and whether it was a loaner, lent or rental deck; for the secrets, whether it was a
        /// circuit's last match, their main deck (a tag duel: the lead's), whether you chose to go second,
        /// your Extra Deck and whether you opened a report on them today (a tag duel: on either of them). <paramref name="reward"/> is the
        /// recorded result (null for the Road and a settled stake).
        /// </summary>
        private CareerDuelContext CareerContext(CareerMode mode, DuelReward? reward, string opponent, bool loaner, string partner = "",
            DuelEnd? end = null, string? deck = null)
        {
            var name = deck ?? (_tag != null ? _tag.Decks.ElementAtOrDefault(0) ?? "" : _pickDeck[0]);
            if (Loaners.IsLoaner(name)) name = $"{DeckTitle(Loaners.RecipeOf(name))} (loaner)";
            List<uint> Main(int side) => _recording?.Decks.ElementAtOrDefault(side)?.Main.Select(c => Banlist.BaseCode(c, _cardPack!)).ToList() ?? new List<uint>();
            var extra = CampaignState.SecretsMutant("extradeck") ? null : _recording?.Decks.ElementAtOrDefault(0)?.Extra;
            bool Scouted(string id) => id.Length > 0 && _campaign.Profile is Profile p && Secrets.ScoutedToday(p, id, _campaign.Calendar);
            int winner = end == DuelEnd.Left ? 1 : _board.Winner > 1 ? 2 : _board.Winner;
            return new CareerDuelContext
            {
                Mode = mode, End = end ?? CareerDuelContext.EndOf(_runner?.Result.Reason ?? 0),
                Winner = winner,
                Opponent = opponent, Partner = partner, Tag = _tag != null, Loaner = loaner, DeckName = name, MainDeck = Main(0), Reward = reward,
                BigEvent = end == null && BigEventOf(mode, reward, winner),
                Boss = mode == CareerMode.Circuit && _campaignMatch is { } cm && Circuits.IsFinal(_campaign.Circuits.All[cm.circuit], cm.match)
                       && !CampaignState.SecretsMutant("bossflag"),
                TheirMain = CampaignState.SecretsMutant("theirmain") ? new List<uint>() : Main(1),
                ChoseSecond = _duelChoseSecond,
                ExtraDeck = extra?.Select(c => Banlist.BaseCode(c, _cardPack!)).ToList() ?? new List<uint>(),
                Scouted = Scouted(opponent) || (_tag != null && _partners.Length > 1 && Scouted(_partners[1].Id)),
            };
        }

        /// <summary>
        /// CALENDAR-SPEC 7.2's <c>bigevent</c>: true only for the duel that achieved it, read from what this duel's own record
        /// returned (never "is it won now", which a rematch would also see):
        /// a Library cup cleared by this win (<see cref="DuelReward.ClearedCircuit"/>, which Library.Record sets only when the cup
        /// was not cleared before the record); a Ladder rung first climbed (<see cref="LadderResult.RungTaken"/> of the result
        /// recorded for this reward, <c>_lastLadderResult</c>); a Locals title (the Locals bracket being played, <c>profile.Bracket</c>,
        /// is done with your slot its champion and this duel was its final, <c>_bracketMatch</c>: a done bracket has no match of
        /// yours left, so only the deciding duel sees it).
        /// </summary>
        private bool BigEventOf(CareerMode mode, DuelReward? reward, int winner)
        {
            if (winner != 0 || reward == null) return false;
            switch (mode)
            {
                case CareerMode.Cup: return reward.ClearedCircuit != null;
                case CareerMode.Ladder: return _lastLadderResult is { RungTaken: > 0 } ladder && ReferenceEquals(ladder.Reward, reward);
                case CareerMode.Locals:
                    return _campaign.Profile?.Bracket is Bracket b && !Brackets.IsAlley(b) && b.Done && b.Placement() == 0 && _bracketMatch == b.Final;
                default: return false;
            }
        }

        /// <summary>The last count's scenes (scorebook, careertrophy) after a result's own.</summary>
        private void AddCareerEvents(List<string> events)
        {
            foreach (var e in CampaignState.CareerEvents(_campaign.LastCareer))
                if (!events.Contains(e)) events.Add(e);
        }

        /// <summary>The Scorebook over what opened it (the campaign screen and the menu step aside; an unlock card's results wait).</summary>
        private bool OpenScorebook(ScorebookFrom from, string tab = "career", string? focus = null)
        {
            if (_campaign.Profile == null) return false;
            _scorebookFrom = from;
            _scorebookAway = true;
            _scorebookOpenedOn = (tab, focus);
            if (from == ScorebookFrom.Campaign) _campaignScreen.Close();
            if (from == ScorebookFrom.Menu) _menu.Close();
            _scorebook.Open(tab, focus);
            if (from == ScorebookFrom.Unlocks) StartCoroutine(StepAsideNextFrame());
            return true;
            System.Collections.IEnumerator StepAsideNextFrame()
            {
                yield return null;
                // (The card's action has gone away by now: the results step aside while the Scorebook is up.)
                if (_scorebook.IsOpen) _scenes.StepAside();
            }
        }

        /// <summary>
        /// The Scorebook's "Gus's board" button: the Scorebook closes and the bounty board opens over the campaign screen (from the
        /// wallet line or the Menu). Opened from an unlock card, it closes back to the cards instead (the board would leave them
        /// unfinished). Nothing while the board isn't up (the button is greyed then).
        /// </summary>
        private void ScorebookBounties()
        {
            if (_campaign.Profile is not Profile p || !_campaign.Unlocks.BountiesOpen(p)) return;
            if (_scorebookFrom == ScorebookFrom.Unlocks) { _scorebook.Close(); return; }
            _scorebookFrom = ScorebookFrom.Campaign;
            _scorebook.Close();
            _campaignScreen.OpenBounties();
        }

        /// <summary>The Scorebook closed (Esc, B, Close): back to where it was opened, once.</summary>
        private void ScorebookClosed()
        {
            if (!_scorebookAway) return;
            _scorebookAway = false;
            switch (_scorebookFrom)
            {
                case ScorebookFrom.Menu: _menu.Open(); break;
                case ScorebookFrom.Unlocks:
                    _scenes.StepBack();
                    if (!_scenes.ResumeUnlocks()) _campaignScreen.Open();
                    break;
                default: _campaignScreen.Open(); break;
            }
        }
    }
}
