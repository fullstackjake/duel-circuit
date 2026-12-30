using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Borrowed Road's duels (docs/dev/ROAD-BUILD-SPEC-2026-11-30.md part D; the screens are CampaignScreen.Road*): the Ladder's
    /// duel path with the Road's rules. Duel! on the road's versus: <see cref="RoadPlay.BeginDuel"/> and a save before anything
    /// else; your seat flies the rental's .ydk as built (the same resolver as every CPU deck, no ban list, your collection's copies
    /// not used); the opponent is <see cref="RoadPlay.Next"/>'s copy at skill 1.0 on its deck as built; the toss is
    /// <see cref="RoadPlay.FirstPlayer"/>'s when it calls it (no coin), else the ordinary coin. At its end
    /// <see cref="CampaignState.RecordRoad"/> (never Profile.LiveDuel, never the paid result path), a save, the road's result
    /// panel, then its scenes. A duel left mid-way is settled as a strike at the next load (CampaignState.Road).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The road duel being set up (NewDuel takes it), and the one being played (null for any other duel).</summary>
        private sealed class RoadDuel
        {
            public Personality Opponent = null!;
            public string Deck = "", Rental = "", LiveKey = "", Title = "";
            public RoadSeat Seat = new RoadSeat();
            public int? First;
            public bool TheyCall;
        }

        private RoadDuel? _roadDuelNext, _roadDuel;

        /// <summary>For checks: the last road result recorded at a duel's end.</summary>
        private RoadDuelResult? _lastRoadResult;

        /// <summary>DuelController.Start's hook (after the story screen exists): the Road's screen wired to the duels, scenes and scout view.</summary>
        private void InitRoad()
        {
            _campaignScreen.RoadDuelStart += StartRoadDuel;
            _campaignScreen.RoadStory += (events, fill, then) =>
            {
                _campaignScreen.HideRoad();
                PlayStory(events, "", then, fill: fill);
            };
            _campaignScreen.RoadScout += them =>
            {
                _campaignScreen.HideRoad();
                _scenes.ShowScoutReport(Scouts(them.ToArray()), () => _campaignScreen.OpenRoad());
            };
            _storyScreen.BusStage = () => _campaign.Profile?.Road.BusStage ?? 0;
            PosterView.Frame = () => _campaign.Profile is Profile p ? RoadArt.EquippedFrame(_campaign.Road, p.Road) : null;
        }

        /// <summary>Duel! on the road's versus: live in the save first, then the toss (the called one, or the coin), then the duel.</summary>
        private void StartRoadDuel()
        {
            var profile = _campaign.Profile;
            var road = _campaign.Road;
            if (profile == null) return;
            var s = profile.Road;
            if (s.Active is not RoadProgress a || a.Phase != RoadPhase.Duel) { _campaignScreen.OpenRoad(); return; }
            var (seat, opponent, deck) = RoadPlay.Next(s, road, _roster);
            if (deck.Length == 0 || !_library.Contains(deck) || !_library.Contains(a.Deck))
            {
                _campaignScreen.OpenRoad($"<color=#FF8A8A>That deck isn't installed ({(_library.Contains(a.Deck) ? deck : a.Deck)}).</color>");
                return;
            }
            // At the end of the line Kit sits across, flying a deck the way its own player does: the copy keeps every knob
            // (skill 1.0 included) and only takes Kit's name, face and lines.
            if (seat.Kind == RoadSeatKind.Kit && opponent.Id != road.Host && _roster.FirstOrDefault(x => x.Id == road.Host) is Personality kit)
            {
                opponent = opponent.Copy();
                opponent.Id = kit.Id; opponent.Name = kit.Name; opponent.Title = kit.Title;
                opponent.Intro = kit.Intro; opponent.WinLine = kit.WinLine; opponent.LoseLine = kit.LoseLine;
            }
            RoadPlay.BeginDuel(s);
            _campaign.Save();
            var first = RoadPlay.FirstPlayer(s, road);
            var stop = a.Route.Stop(a.Stop);
            _roadDuelNext = new RoadDuel
            {
                Opponent = opponent, Deck = deck, Rental = a.Deck, LiveKey = s.LiveDuel ?? "", Seat = seat, First = first,
                TheyCall = first != null && a.PlayerGoesFirst == null && !a.CallToss,
                Title = $"The Borrowed Road  <color=#B8C0D0>·  Road Rank {a.Route.Rank} · {(a.Stop == Road.Stops ? "the end of the line" : $"stop {a.Stop}, {stop.Town}")}</color>",
            };
            seed++;
            _pickCharacter[0] = -1;
            _pickDeck[0] = a.Deck;
            _pickCharacter[1] = Math.Max(0, _roster.FindIndex(p => p.Id == opponent.Id));
            _pickDeck[1] = deck;
            ShowPicks();
            _paused = false;
            if (first is int f)
            {
                // Called: no coin. Whoever called it is said in the log.
                _nextFirstPlayer = _tossFirstPlayer = f;
                NewDuel();
                _view.AppendLog(_roadDuel?.TheyCall == true ? $"{opponent.Name} calls the toss: {(f == 0 ? "you go first" : "you go second")}."
                    : $"You call the toss: {(f == 0 ? "you go first" : "you go second")}.");
            }
            else CoinToss("You", opponent.Name, a.Deck, deck, () => NewDuel());
            UpdateControls();
        }

        /// <summary>NewDuel's hook at its top: the road duel set up for it (null for any other duel).</summary>
        private void TakeRoadDuel()
        {
            _roadDuel = _roadDuelNext;
            _roadDuelNext = null;
        }

        /// <summary>A road seat's music: a theme of the opponent's own, else the everyday one.</summary>
        private static (string theme, int transpose) RoadMusic(RoadDuel rd) =>
            Ygo.Engine.Audio.Sfx.Themes.ContainsKey(rd.Opponent.Id) ? (rd.Opponent.Id, 0) : (BossMusic.Everyday, 0);

        /// <summary>
        /// NewDuel's hook after the mats: your own cards wear the Road back you equipped and your half of the mat its tint, in
        /// any duel you play (a watched duel and a lesson wear neither).
        /// </summary>
        private void RoadLooks(bool yours)
        {
            var p = _campaign.Profile;
            var road = _campaign.Road;
            CardView.OwnBack = yours && p != null ? RoadArt.EquippedBack(road, p.Road) : null;
            _view.Mat.SetTint(0, yours && p != null ? RoadArt.EquippedTint(road, p.Road) : null);
            _view.Mat.SetTint(1, null);
        }

        /// <summary>At the end of a road duel: records it (once: a duel already settled records nothing), saves, then the result panel and its scenes.</summary>
        private bool FinishRoadDuel()
        {
            if (_roadDuel is not RoadDuel rd || _watching != null || _campaign.Profile is not Profile profile) return false;
            int winner = _board.Winner > 1 ? 2 : _board.Winner;
            var s = profile.Road;
            if (s.LiveDuel == null || s.LiveDuel != rd.LiveKey)
            {
                _view.SetResult(winner == 0 ? "You win!" : winner == 1 ? $"{rd.Opponent.Name} wins!" : "Draw!", "", "Nothing recorded: that road duel was already settled.");
                return true;
            }
            var result = _campaign.RecordRoad(winner)!;
            _lastRoadResult = result;
            // Gus's Scorebook counts it (a rental: first-times and tiers, never a repeat; its cards wait for the campaign screen).
            var career = _campaign.CountCareer(_stats, CareerContext(CareerMode.Road, null, rd.Opponent.Id, loaner: true, deck: _campaign.RoadDeckName(rd.Rental)),
                dayEvent: CalendarEvents.Road);
            _campaign.Save();
            foreach (var ev in CampaignState.CareerEvents(career)) if (!result.Events.Contains(ev)) result.Events.Add(ev);
            // The panel's summary names what it accomplished ("You beat Vera. Accomplished: Heavy Hitter.").
            static bool Challenge(AccEarned e) => e.Def.Scope == AccScope.Day || e.Def.Scope == AccScope.Week;
            var accomplished = career?.Earned.Where(e => (e.First || e.Tier > 0) && !Challenge(e) && (!e.Def.Hidden || CampaignState.SecretsMutant("roadname")))
                .Select(e => e.Tier > 0 ? $"{e.Def.Name} {Accomplishments.Roman(e.Tier)}" : e.Def.Name).ToList() ?? new List<string>();
            var who = winner == 0 && accomplished.Count > 0 ? $"{rd.Opponent.Name}. Accomplished: {CampaignState.JoinAnd(accomplished)}" : rd.Opponent.Name;
            // A day or week challenge it paid, as the other results name one ("Today's challenge: Trap Day · +100 DP"; a capped 0 says nothing).
            foreach (var e in career?.Earned.Where(Challenge) ?? Enumerable.Empty<AccEarned>())
                if (e.Rewards.Where(r => r.Kind == "dp").Sum(r => r.Amount) is int dp && dp > 0)
                    who += $". {(e.Def.Scope == AccScope.Day ? "Today's challenge" : "This week's challenge")}: {e.Def.Name} · +{dp:N0} DP";
            _campaignScreen.RoadResultPending(result, who);
            var line = winner == 0 ? rd.Opponent.LoseLine : winner == 1 ? rd.Opponent.WinLine : "";
            var summary = result.RunCleared ? "Run cleared!" : result.RunOver ? "The run is over." : result.Won ? $"+{result.MilesEarned} Miles"
                : result.Draw ? "A draw: the seat again." : $"A strike: {result.StrikesLeft} left.";
            // The run's duel that ended a day says so under the result (CALENDAR-SPEC 3.7; the Road has no results screen of its own).
            if (_campaign.TurnLine is string turned) summary += $"   ·   {turned}";
            _view.SetResult(winner == 2 ? "Draw!" : winner == 0 ? "You win!" : $"{rd.Opponent.Name} wins!", line, summary);
            _view.AppendLog($"The Road: {summary}");
            ShowResultsSoon(result.Events, new List<Grant>(), story =>
                _campaignScreen.OpenRoadResult(result, who, () => PlayResultStory(story, () => _campaignScreen.OpenRoad())));
            return true;
        }

        /// <summary>The board's Rematch after a road duel: back to the Road (the next duel is the run's, from its versus).</summary>
        private bool RoadRematch()
        {
            if (_roadDuel == null) return false;
            _duelSerial++;
            _campaignScreen.OpenRoad();
            return true;
        }

        /// <summary>The pad's back button over the Road's screen.</summary>
        private bool RoadControllerBack()
        {
            if (!_campaignScreen.RoadShown || _storyScreen.IsOpen) return false;
            _campaignScreen.RoadBack();
            return true;
        }
    }
}
