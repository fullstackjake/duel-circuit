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
    /// Gus's Time Capsule's duels (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.2; the screens are CampaignScreen.Capsule*), the Road's
    /// shape: Duel! on the seat card settles a stale live token, then <see cref="CapsulePlay.BeginDuel"/> and a save before anything
    /// else; your seat plays the deck saved for the sitting (pile copies, never your binder's); the seat is
    /// <see cref="CapsulePlay.Next"/>'s copy of a regular at skill 1.0 with neutral knobs, on its vault pile as built; the toss is the
    /// seat's call on a "toss cpu" tape (no coin), else the ordinary coin. At its end <see cref="CampaignState.RecordCapsule"/> with the
    /// duel's real end (the same the Scorebook gets: a conceded loss is a C and pays nothing, JAK-153), then the one count (the
    /// Scorebook and the day, CalendarEvents.Capsule), a save, the round's result and its scenes. Nothing here pays: the capsule's
    /// own pay is CapsulePlay's, and no circuit, card or EXP path is called. A duel left mid-way is its round's loss (CampaignState.Capsule).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The capsule duel being set up (NewDuel takes it), and the one being played (null for any other duel).</summary>
        private sealed class CapsuleDuel
        {
            public Personality Opponent = null!;
            public string LiveKey = "", Title = "", Box = "";
            public int Round, Pool;
            public bool IsGus;
            public int? First;
        }

        private CapsuleDuel? _capsuleDuelNext, _capsuleDuel;

        /// <summary>For checks: the last capsule result recorded at a duel's end (null: none, or nothing was recorded).</summary>
        private CapsuleDuelResult? _lastCapsuleResult;

        /// <summary>For checks: the seat's line the last capsule result showed.</summary>
        private string _lastCapsuleLine = "";

        /// <summary>The free play's picks before a capsule duel took both seats (null: none kept).</summary>
        private (int character0, string deck0, int character1, string deck1)? _capsulePicks;

        /// <summary>The picks a capsule duel took put back (its result handled, or another duel starting); nothing kept, nothing done.</summary>
        private void RestoreCapsulePicks()
        {
            if (_capsulePicks is not { } k) return;
            _capsulePicks = null;
            (_pickCharacter[0], _pickDeck[0], _pickCharacter[1], _pickDeck[1]) = (k.character0, k.deck0, k.character1, k.deck1);
            ShowPicks();
        }

        /// <summary>DuelController.Start's hook (after the story screen exists): the capsule screen wired to its duels and scenes.</summary>
        private void InitCapsule()
        {
            _campaignScreen.CapsuleDuelStart += StartCapsuleDuel;
            // Build by hand (U2): the deck editor over the pile; its Save goes to the save file only, and leaving comes back here.
            _campaignScreen.CapsuleEditDeck += () => { if (_campaign.Profile is Profile p) _editor.OpenCapsuleSitting(p.Capsule, _campaign.Capsules, _cardPack!, _campaign.Save, () => _campaignScreen.OpenCapsule()); };
            // A round settled outside a duel (left mid-way) has its scenes in the save's queue (CampaignState.SettleCapsuleLive):
            // its result's Continue plays those batches here, as a results screen's Continue does; none queued (the hub played
            // them already), nothing plays twice.
            _campaignScreen.CapsuleStory += (events, fill, then) =>
            {
                var story = _campaign.TakeQueuedStory(events);
                if (story.Count == 0) { then(); return; }
                _campaignScreen.HideCapsule();
                PlayResultStory(story, then);
            };
        }

        /// <summary>Duel! on the seat card: a stale live duel settled first, then live in the save, then the toss (called, or the coin), then the duel.</summary>
        private void StartCapsuleDuel()
        {
            var profile = _campaign.Profile;
            var data = _campaign.Capsules;
            if (profile == null) return;
            var s = profile.Capsule;
            // A capsule duel still live here was left mid-way (the spec's second settle point): its round is lost, nothing starts.
            if (s.Live != null && _campaign.SettleCapsuleLive())
            {
                _campaign.Save();
                var notice = _campaign.AlleyNotice;
                _campaign.AlleyNotice = "";
                _campaignScreen.OpenCapsule(notice);
                return;
            }
            if (s.Active is not CapsuleRun a || a.Phase != CapsulePhase.Seat || a.Deck == null) { _campaignScreen.OpenCapsule(); return; }
            var seat = _campaign.CapsuleNextSeat();
            if (seat.Pool < 0) { _campaignScreen.OpenCapsule("<color=#FF8A8A>Nobody can sit at this table now: Gus's box has no seat left. Leave the capsule.</color>"); return; }
            CapsulePlay.BeginDuel(s, data);
            if (s.Live == null) { _campaignScreen.OpenCapsule("<color=#FF8A8A>That duel can't start now.</color>"); return; }
            _campaign.Save();
            var first = CapsulePlay.FirstPlayer(s, data);
            var box = data.Box(a.Box);
            _capsuleDuelNext = new CapsuleDuel
            {
                Opponent = seat.Opponent, LiveKey = s.Live, Box = a.Box, Round = a.Round, Pool = seat.Pool, IsGus = seat.IsGus, First = first,
                Title = $"Gus's Time Capsule  <color=#B8C0D0>·  The {(box != null ? box.Years : a.Box)} box · Round {a.Round} of {data.Rules.Rounds} · Tape {a.Level}</color>",
            };
            seed++;
            // The free play's picks, kept to put back when this duel's result is handled or another duel starts (the two
            // capsule keys mean nothing outside a capsule duel).
            if (!CampaignState.IsCapsuleDeck(_pickDeck[0]) && !CampaignState.IsCapsuleDeck(_pickDeck[1]))
                _capsulePicks = (_pickCharacter[0], _pickDeck[0], _pickCharacter[1], _pickDeck[1]);
            _pickCharacter[0] = -1;
            _pickDeck[0] = CampaignState.CapsuleYourDeck;
            _pickCharacter[1] = Math.Max(0, _roster.FindIndex(x => x.Id == seat.Opponent.Id));
            _pickDeck[1] = CampaignState.CapsuleSeatDeck;
            ShowPicks();
            // (A seat from the wider cast isn't in the duel roster: the versus names the seat itself, and both piles as piles.)
            _view.SetPick(0, "You", "You play this seat. Your opponent's hand stays hidden.", "Your capsule deck");
            _view.SetPick(1, seat.Opponent.Name, seat.Opponent.Title.Length > 0 ? $"{seat.Opponent.Title} · at Gus's table" : "At Gus's table", "Their capsule deck");
            _paused = false;
            if (first is int f)
            {
                // A "toss cpu" tape: the seat calls it (no coin), and the log says so.
                _nextFirstPlayer = _tossFirstPlayer = f;
                NewDuel();
                _view.AppendLog($"{seat.Opponent.Name} calls the toss: {(f == 0 ? "you go first" : "you go second")}.");
            }
            else CoinToss("You", seat.Opponent.Name, CampaignState.CapsuleYourDeck, CampaignState.CapsuleSeatDeck, () => NewDuel());
            UpdateControls();
        }

        /// <summary>NewDuel's hook at its top: the capsule duel set up for it (null for any other duel).</summary>
        private void TakeCapsuleDuel()
        {
            _capsuleDuel = _capsuleDuelNext;
            _capsuleDuelNext = null;
            if (_capsuleDuel == null) RestoreCapsulePicks();
            // Any other duel starting while a capsule duel is still live: that round was left, a loss (the spec's third settle point).
            if (_capsuleDuel == null && _campaign.Profile?.Capsule.Live != null && _campaign.SettleCapsuleLive()) _campaign.Save();
        }

        /// <summary>A capsule seat's music: a theme of the regular's own, else the everyday one.</summary>
        private static (string theme, int transpose) CapsuleMusic(CapsuleDuel cd) =>
            Ygo.Engine.Audio.Sfx.Themes.ContainsKey(cd.Opponent.Id) ? (cd.Opponent.Id, 0) : (BossMusic.Everyday, 0);

        /// <summary>
        /// At the end of a capsule duel: records it (once: a duel already settled records nothing and counts nothing), counts it
        /// once (the Scorebook and the day), saves, then the round's result and its scenes.
        /// </summary>
        private bool FinishCapsuleDuel()
        {
            if (_capsuleDuel is not CapsuleDuel cd || _watching != null || _campaign.Profile is not Profile profile) return false;
            int winner = _board.Winner > 1 ? 2 : _board.Winner;
            // The duel's end as the Scorebook gets it (CareerContext reads the same runner reason): a concession is a C, unpaid.
            var end = Ygo.Engine.Campaign.DuelContext.EndOf(_runner?.Result.Reason ?? 0);
            var s = profile.Capsule;
            bool countAnyway = CampaignState.DebugCapsuleMutant == "count";
            var result = s.Live != null && s.Live == cd.LiveKey ? _campaign.RecordCapsule(winner, end) : null;
            RestoreCapsulePicks(); // (the free play's picks back: the capsule's two keys mean nothing now)
            if ((result == null || !result.Recorded) && !countAnyway)
            {
                _lastCapsuleResult = null;
                _lastCapsuleLine = "";
                _view.SetResult(winner == 0 ? "You win!" : winner == 1 ? $"{cd.Opponent.Name} wins!" : "Draw!", "", "Nothing recorded: that capsule duel was already settled.");
                return true;
            }
            var recorded = result ?? new CapsuleDuelResult();
            _lastCapsuleResult = recorded;
            string opponent = cd.Opponent.Id, deckName = CampaignState.CapsuleDeckName(cd.Box);
            // Gus's Scorebook and the day count it (a pile is a loaner: first-times and tiers, never a repeat; owner decision 1).
            var career = _campaign.CountCareer(_stats, CareerContext(CareerMode.Capsule, null, opponent, loaner: true, deck: deckName), dayEvent: CalendarEvents.Capsule);
            _campaign.Save();
            foreach (var ev in CampaignState.CareerEvents(career)) if (!recorded.Events.Contains(ev)) recorded.Events.Add(ev);
            // The panel's words name what it accomplished, as the Road's do.
            static bool Challenge(AccEarned e) => e.Def.Scope == AccScope.Day || e.Def.Scope == AccScope.Week;
            var accomplished = career?.Earned.Where(e => (e.First || e.Tier > 0) && !Challenge(e) && (!e.Def.Hidden || CampaignState.SecretsMutant("capsulename")))
                .Select(e => e.Tier > 0 ? $"{e.Def.Name} {Accomplishments.Roman(e.Tier)}" : e.Def.Name).ToList() ?? new List<string>();
            var who = winner == 0 && accomplished.Count > 0 ? $"{cd.Opponent.Name}. Accomplished: {CampaignState.JoinAnd(accomplished)}" : cd.Opponent.Name;
            foreach (var e in career?.Earned.Where(Challenge) ?? Enumerable.Empty<AccEarned>())
                if (e.Rewards.Where(r => r.Kind == "dp").Sum(r => r.Amount) is int dp && dp > 0)
                    who += $". {(e.Def.Scope == AccScope.Day ? "Today's challenge" : "This week's challenge")}: {e.Def.Name} · +{dp:N0} DP";
            // The seat's line: a regular's close, the host's win or lose; the character's own only when capsules.txt has none.
            var line = CampaignState.CapsuleEndLine(_campaign.Capsules, cd.Opponent.Id, cd.IsGus, winner, (uint)(cd.Round * 31 + cd.Pool), cd.Opponent);
            _lastCapsuleLine = line;
            // (The day's turn this count made, for this result only: a settled round's panel never shows another duel's.)
            var turnLine = _campaign.TurnLine;
            _campaignScreen.CapsuleResultPending(recorded, who, line, turnLine);
            var summary = recorded.Over ? $"The capsule is over: {recorded.Wins}-{recorded.Losses}." : recorded.Draw ? "A draw: the same seat again, with a fresh shuffle."
                : $"Round {cd.Round}: {(recorded.Won ? "a win" : "a loss")} ({recorded.Wins}-{recorded.Losses}).";
            // The duel that ended a day says so under the result, as the Road's does (CALENDAR-SPEC 3.7).
            if (turnLine is string turned) summary += $"   ·   {turned}";
            _view.SetResult(winner == 2 ? "Draw!" : winner == 0 ? "You win!" : $"{cd.Opponent.Name} wins!", line, summary);
            _view.AppendLog($"Gus's Time Capsule: {summary}");
            var fill = _campaign.CapsuleFill(cd.Box, recorded.Wins);
            ShowResultsSoon(recorded.Events, new List<Grant>(), story =>
                _campaignScreen.OpenCapsuleResult(recorded, who, () => PlayResultStory(story, () => _campaignScreen.OpenCapsule()), line, turnLine), fill: fill);
            return true;
        }

        /// <summary>The board's Rematch after a capsule duel: back to the capsule (the next duel is the sitting's, from its seat card).</summary>
        private bool CapsuleRematch()
        {
            if (_capsuleDuel == null) return false;
            _duelSerial++;
            _campaignScreen.OpenCapsule();
            return true;
        }

        /// <summary>The pad's back button over the capsule screen.</summary>
        private bool CapsuleControllerBack()
        {
            if (!_campaignScreen.CapsuleShown || _storyScreen.IsOpen || Picker.AnyOpen) return false;
            _campaignScreen.CapsuleBack();
            return true;
        }
    }
}
