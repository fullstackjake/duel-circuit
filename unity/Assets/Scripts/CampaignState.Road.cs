using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Borrowed Road (docs/dev/ROAD-BUILD-SPEC-2026-11-30.md, part D): campaign/road.txt loaded after the Ladder, the run on
    /// the save (<see cref="Profile.Road"/>), its results through <see cref="RoadPlay.RecordDuel"/> with the campaign's own
    /// <see cref="CardUnlocks"/> (the first-clear keepsake), and a road duel left live settled as a strike at load. The screens
    /// are CampaignScreen.Road*, the duels DuelController.Road. Nothing here pays DP, EXP, tokens or cards.
    /// </summary>
    public sealed partial class CampaignState
    {
        /// <summary>The Road as campaign/road.txt has it (empty without the file: the mode stays shut, nothing else changes).</summary>
        public Road Road { get; private set; } = Road.Empty;

        /// <summary>Whether Kit's bus runs on this save (the Library open and the file loaded with a pool).</summary>
        public bool RoadOpen => Profile != null && Road.IsOpen(Profile);

        /// <summary>Whether the invite scene is due on this Open (open, road-invite not seen).</summary>
        public bool RoadDue => Profile != null && Road.OpenDue(Profile);

        /// <summary>The characters (the road's CPUs are copies of them at skill 1.0: <see cref="RoadPlay.Next"/>).</summary>
        public IReadOnlyList<Personality> RoadRoster => _roster;

        /// <summary>A character by id (the roster's), or null.</summary>
        public Personality? RoadCharacter(string id) => _roster.FirstOrDefault(p => p.Id == id);

        /// <summary>A Road deck's name as the Road shows it: history.json's (or road.txt's) name, else the deck's title.</summary>
        public string RoadDeckName(string slug) => Road.Deck(slug) is RoadDeck d && d.Name.Length > 0 ? d.Name : DeckTitle(slug);

        /// <summary>Records a road duel (0 you, 1 them, 2 draw) with the campaign's card unlocks (the keepsake on a first clear). The caller saves.</summary>
        public RoadDuelResult? RecordRoad(int winner) => Profile == null ? null : RoadPlay.RecordDuel(Profile, Road, winner, Unlocks);

        /// <summary>The last road duel settled at load (a strike), for the Road's screen; null when none.</summary>
        public RoadDuelResult? RoadSettled;

        /// <summary>
        /// A road duel left live (the app closed or crashed mid-duel, or another duel started over it): a strike, 0 DP, with
        /// the hub's notice. True when the save changed.
        /// </summary>
        public bool SettleRoadLive()
        {
            if (Profile?.Road.LiveDuel == null) return false;
            // (The rental and who sat across, read before the strike: the Scorebook counts the duel left, CampaignState.Career.)
            var rental = Profile.Road.Active is RoadProgress a ? a.Deck : "";
            var across = Profile.Road.Active is { Phase: RoadPhase.Duel } ? RoadPlay.Next(Profile.Road, Road, _roster).opponent.Id : "";
            var result = RoadPlay.SettleLive(Profile, Road);
            if (result == null) return true;
            CountCareer(null, new Ygo.Engine.Campaign.DuelContext
            {
                Mode = CareerMode.Road, End = DuelEnd.Left, Winner = 1, Opponent = across, Loaner = true,
                DeckName = rental.Length > 0 ? RoadDeckName(rental) : Profile.Deck,
            }, queueScenes: true);
            RoadSettled = result;
            var words = result.RunOver ? "You left a road duel mid-way: a strike, and that was your last. The run is over."
                : $"You left a road duel mid-way: that counts as a strike ({result.StrikesLeft} left).";
            AlleyNotice = string.Join("  ·  ", new[] { AlleyNotice, words }.Where(s => s.Length > 0));
            return true;
        }

        /// <summary>Loads the Road (the constructor's, right after the Ladder): decks resolved as every CPU deck is, the rewards' codes checked.</summary>
        private void LoadRoad(string campaignFolder, IEnumerable<Personality> roster)
        {
            Road = Road.Load(campaignFolder, roster, _library.Contains, code => _cards.Get(code) != null);
            foreach (var problem in Road.Problems) UnityEngine.Debug.LogWarning($"road.txt: {problem}");
        }

        /// <summary>For checks: the Road's data swapped (Road.Empty proves a shut Road changes nothing); returns the one it replaced.</summary>
        public Road DebugSwapRoad(Road road)
        {
            var was = Road;
            Road = road;
            return was;
        }
    }
}
