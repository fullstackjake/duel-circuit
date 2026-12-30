using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The campaign duel of yours being played, in the save (<see cref="Profile.LiveDuel"/>): begun at Duel! (before the coin
    /// toss, as the alley holds its stakes and a Locals match goes live), cleared with its result, and settled as that kind's
    /// loss when a save loads with one (the app closed or crashed mid-duel), with a notice, as the alley's duels are. The
    /// in-duel menu's Quit leaves it to that load, as Cmd-Q and a crash do: one path for every way out.
    /// </summary>
    public sealed partial class CampaignState
    {
        /// <summary>
        /// A deck of yours as a duel left mid-way names it (<see cref="LiveDuel.MainHash"/>): the hash a finished duel with it
        /// stores (<see cref="CareerStats.Hash"/> of the main deck in base codes; an original text and its current one share
        /// theirs). 0 for a loaner, a custom loaner or a deck the library doesn't have: they have no run.
        /// </summary>
        public uint MainHashOf(string deck)
        {
            if (!_library.Contains(deck) || IsLoanerDeck(deck)) return 0;
            var main = _library.Load(deck).Main;
            return main.Count == 0 ? 0 : CareerStats.Hash(main.Select(c => Banlist.BaseCode(c, _cards)));
        }

        /// <summary>
        /// Duel! at a circuit, Tag Cup, guest, Library cup, final round, Locals or ladder versus screen, and the duel's start: it's
        /// live in the save from here. The same duel again (its start after its Duel!) keeps its record, unless the deck changed; another duel still
        /// live (one left without a result) is settled as a loss first. Saves.
        /// </summary>
        public void BeginLiveDuel(LiveDuel live)
        {
            if (Profile == null) return;
            if (Profile.LiveDuel is LiveDuel was && was.Kind == live.Kind && was.Event == live.Event && was.Match == live.Match
                && was.Guest == live.Guest && was.Tag == live.Tag)
            {
                if (was.Loaner == live.Loaner && was.MainHash == live.MainHash) return;
            }
            else SettleLiveDuel();
            // The Road's mirror guard (ROAD-BUILD-SPEC section 2): a road duel still live is settled as its strike first.
            if (LiveDuels.RoadBlocked(Profile) != null) SettleRoadLive();
            // The capsule's the same way: a capsule duel still live is settled as its round's loss first (CampaignState.Capsule).
            if (LiveDuels.CapsuleBlocked(Profile) != null) SettleCapsuleLive();
            Profile.LiveDuel = live;
            Save();
        }

        /// <summary>The live duel's result is recorded: its record goes with the same save.</summary>
        public void EndLiveDuel()
        {
            if (Profile != null) Profile.LiveDuel = null;
        }

        /// <summary>
        /// A duel left live, settled as its kind's loss (<see cref="LiveDuels.Settle"/>, the card unlocks included): the notice
        /// for the campaign screen ("You left your match against ... mid-duel. That counts as a loss.") and the scenes its
        /// results screen would have played. True when the save changed (a record that names nothing is dropped too).
        /// </summary>
        private bool SettleLiveDuel()
        {
            if (Profile?.LiveDuel == null) return false;
            // A Weekend Cup duel settles on the cup (spec 6.7): lost as left, not played, no time spent; kept while the cup is off.
            var cupLive = Profile.LiveDuel.Kind == LiveDuels.Weekend ? Profile.LiveDuel.Event : -1;
            var settled = LiveDuels.Settle(Profile, Circuits, Library, Guests, Unlocks, Matchups, id => _roster.FirstOrDefault(p => p.Id == id)?.Name ?? id,
                Ladder, Career, Cup); // counted in the Scorebook too: a loss, ended Left (its scene, if any, rides with the events)
            if (settled == null) return Profile.LiveDuel == null;
            if (cupLive >= 0) _cupLeftMatch = cupLive;
            Announce(settled.Reward.Grants);
            AlleyNotice = string.Join("  ·  ", new[] { AlleyNotice, settled.Summary }.Where(s => s.Length > 0));
            QueueAlleyStory(settled.Events, new Dictionary<string, string>(), settled.Reward.Grants);
            return true;
        }

        /// <summary>What a load does for a duel left live: settles it and saves.</summary>
        private void AfterLiveLoad()
        {
            bool changed = SettleLiveDuel();
            // A road duel left live: a strike, beside the other modes' settling (CampaignState.Road).
            changed |= SettleRoadLive();
            // A capsule duel left live: that round's loss, counted once as left (CampaignState.Capsule). (-capsulemutant left skips it.)
            if (DebugCapsuleMutant != "left") changed |= SettleCapsuleLive();
            if (changed) Save();
        }
    }
}
