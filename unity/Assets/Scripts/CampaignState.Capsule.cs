using System.Collections.Generic;
using System.Linq;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Time Capsule (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.1, stage U1): campaign/capsules.txt loaded after the Road,
    /// the sitting on the save (<see cref="Profile.Capsule"/>), its results through <see cref="CapsulePlay.RecordDuel"/>, and a
    /// capsule duel left live settled as that round's loss (at load, as the capsule screen opens, and before any other duel starts).
    /// The screens are CampaignScreen.Capsule*, the duels DuelController.Capsule. Nothing here pays DP, EXP, tokens or cards: the
    /// capsule's own pay (JAK-153: round pay, the finish, the deposit back) is CapsulePlay's alone, and the only count is the
    /// Scorebook's and the day's, once, through the Road's own path (3.7).
    /// </summary>
    public sealed partial class CampaignState
    {
        /// <summary>The capsule as campaign/capsules.txt has it (empty without the file: the mode stays shut, nothing else changes).</summary>
        public Capsules Capsules { get; private set; } = Capsules.Empty;

        /// <summary>Whether Gus's back room is open on this save (the Library open and a shipped box with a playable vault).</summary>
        public bool CapsuleOpen => Profile != null && Capsules.IsOpen(Profile);

        /// <summary>Whether the unlock scene is due on this Open (open, capsule-unlock not seen).</summary>
        public bool CapsuleDue => !DebugNoCapsuleScene && Profile != null && Capsules.OpenDue(Profile);

        /// <summary>
        /// For the app checks written before the capsule shipped: the unlock scene never plays (they open the Library on their
        /// way and expect the hub next). The capsule, controller and road checks leave it off and see the scene as a player does.
        /// </summary>
        public static bool DebugNoCapsuleScene;

        /// <summary>The two deck names a capsule duel's seats use (never files in the deck library).</summary>
        public const string CapsuleYourDeck = "capsule:you", CapsuleSeatDeck = "capsule:seat";

        /// <summary>Whether a deck name is one of a capsule duel's two.</summary>
        public static bool IsCapsuleDeck(string name) => name == CapsuleYourDeck || name == CapsuleSeatDeck;

        /// <summary>A capsule deck's name on the board's plates and the coin toss: never its inner key ("capsule:c2002:39").</summary>
        public static string CapsuleDeckTitle(string deck) => deck == CapsuleYourDeck ? "Your capsule deck" : "Their capsule deck";

        /// <summary>
        /// For checks (`-capsulemutant &lt;name&gt;`, -capsulecheck's mutant rows): one capsule rule switched off ("" none). count: a
        /// result already settled is counted anyway; nopay: the check hands the entry back after Pay (DP unmoved; the hook is
        /// the check's, <see cref="CampaignScreen.DebugAfterCapsulePay"/>); shelf: paying reorders the shelf; left: the load doesn't
        /// settle a capsule duel left live; quit: the menu's Quit doesn't warn over a live capsule duel. Inert ("") unless
        /// -capsulecheck sets it: no other path writes it.
        /// </summary>
        public static string DebugCapsuleMutant = "";

        /// <summary>A capsule deck for a duel: yours from the save, the seat's from <see cref="CapsulePlay.Next"/> (null when there is none).</summary>
        public Deck? CapsuleDeck(string name)
        {
            if (Profile?.Capsule.Active is not CapsuleRun a) return null;
            if (name == CapsuleYourDeck)
            {
                if (a.Deck == null) return null;
                var mine = a.Deck.Clone();
                mine.Name = CapsuleYourDeck;
                return mine;
            }
            if (name != CapsuleSeatDeck) return null;
            var seat = CapsulePlay.Next(Profile.Capsule, Capsules, CapsuleCast);
            return seat.Pool >= 0 ? seat.Deck : null;
        }

        /// <summary>
        /// Who can sit at Gus's table: the duel roster, then every other profile in the cast (capsules.txt seats some characters who
        /// have no decks of their own, Odile for one: a capsule seat plays its vault pile, not a profile's deck).
        /// </summary>
        private IEnumerable<Personality> CapsuleCast => _roster.Concat(Cast.Values.Where(c => _roster.All(r => r.Id != c.Id)));

        /// <summary>A capsule seat's character by id (the roster or the rest of the cast), else null.</summary>
        public Personality? CapsuleCharacter(string id) => CapsuleCast.FirstOrDefault(c => c.Id == id);

        /// <summary>The next seat of the sitting in progress (an empty seat, Pool -1, without one).</summary>
        public CapsuleSeat CapsuleNextSeat() =>
            Profile == null ? new CapsuleSeat() : CapsulePlay.Next(Profile.Capsule, Capsules, CapsuleCast);

        /// <summary>
        /// Records a capsule duel (0 you, 1 them, 2 draw) and how it ended (the duel's real end, the one the Scorebook gets: a loss
        /// Conceded or Left is stored as C and pays nothing, JAK-153). The result carries the DP it paid. The caller counts it (once,
        /// only when Recorded) and saves.
        /// </summary>
        public CapsuleDuelResult? RecordCapsule(int winner, DuelEnd end) => Profile == null ? null : CapsulePlay.RecordDuel(Profile, Capsules, winner, end);

        /// <summary>The last capsule duel settled at load or before another duel (a loss), for the capsule screen; null when none.</summary>
        public CapsuleDuelResult? CapsuleSettled;

        /// <summary>
        /// A capsule duel left live (the app closed or crashed mid-duel, or another duel started over it): that round is a loss (a C:
        /// no loss pay; settling round 5 still pays the finish, the prizes and the deposit, JAK-153), counted once in the Scorebook as
        /// left (no day: 3.7), with the hub's notice. True when the save changed.
        /// </summary>
        public bool SettleCapsuleLive()
        {
            var p = Profile;
            if (p == null || p.Capsule.Live == null) return false;
            // (The box and who sat across, read before the loss lands: the Scorebook counts the duel left.)
            var run = p.Capsule.Active;
            string box = run != null ? run.Box : "";
            string across = run != null && run.Phase == CapsulePhase.Duel ? CapsulePlay.Next(p.Capsule, Capsules, CapsuleCast).Opponent.Id : "";
            // (In base codes, as CareerContext passes a duel's deck: the Scorebook's deck hash and card rows never split on an alternate art.)
            var played = run != null && run.Deck != null ? run.Deck.Main.Select(c => Banlist.BaseCode(c, _cards)).ToList() : new List<uint>();
            var result = CapsulePlay.SettleLive(p, Capsules);
            if (result == null) return true; // a stale token, cleared
            CountCareer(null, new Ygo.Engine.Campaign.DuelContext
            {
                Mode = CareerMode.Capsule, End = DuelEnd.Left, Winner = 1, Opponent = across, Loaner = true, DeckName = CapsuleDeckName(box), MainDeck = played,
            }, queueScenes: true);
            CapsuleSettled = result;
            if (result.Events.Count > 0) QueueAlleyStory(result.Events, CapsuleFill(box, result.Wins));
            int finishPaid = result.FinishPay + result.PrizePay;
            var paid = finishPaid > 0 && result.DepositBack > 0 ? $" Gus paid the finish ({finishPaid:N0} DP) and your {result.DepositBack:N0} DP deposit back."
                : finishPaid > 0 ? $" Gus paid the finish: {finishPaid:N0} DP." : result.DepositBack > 0 ? $" Gus paid your {result.DepositBack:N0} DP deposit back." : "";
            var words = result.Over ? $"You left a capsule duel mid-way. That round is a loss, and it was the last: the capsule is over ({result.Wins}-{result.Losses}).{paid}"
                : $"You left a capsule duel mid-way. That round counts as a loss ({result.Wins}-{result.Losses} so far).";
            AlleyNotice = string.Join("  ·  ", new[] { AlleyNotice, words }.Where(s => s.Length > 0));
            return true;
        }

        /// <summary>
        /// Leaving the capsule (the seat card's Leave, asked twice): a duel still live is settled first as its loss (counted as left,
        /// <see cref="SettleCapsuleLive"/>), then <see cref="CapsulePlay.Forfeit"/>: no refund, no Log, the same capsule back on the
        /// shelf. Saves.
        /// </summary>
        public void ForfeitCapsule()
        {
            if (Profile == null) return;
            if (Profile.Capsule.Live != null) SettleCapsuleLive();
            CapsulePlay.Forfeit(Profile, Capsules);
            Save();
        }

        /// <summary>The Scorebook's deck row for a capsule duel: one a box ("Capsule c2002"), not one a pile.</summary>
        public static string CapsuleDeckName(string box) => "Capsule " + box;

        /// <summary>
        /// The seat's line after a capsule duel (<paramref name="winner"/>: 0 you, 1 the seat, 2 a draw), as capsules.txt has it: a
        /// regular's <c>close</c> line whichever way it went; the host's <c>win</c> or <c>lose</c> (his own result); else the seat's
        /// own win/lose line from the data; else the character's own line (its profile's), only when the data has none.
        /// </summary>
        public static string CapsuleEndLine(Capsules data, string id, bool isGus, int winner, uint salt, Personality? who)
        {
            string Line(string when) => when.Length == 0 ? "" : CapsuleWords(data.SeatLine(id, when, salt));
            var moment = winner == 0 ? "lose" : winner == 1 ? "win" : "";
            var line = isGus ? Line(moment) : Line("close");
            if (line.Length == 0) line = isGus ? Line("close") : Line(moment);
            if (line.Length == 0 && who != null) line = winner == 0 ? who.LoseLine : winner == 1 ? who.WinLine : "";
            return line ?? "";
        }

        /// <summary>The placeholders a capsule line or scene may ask for: {box}, {year}, {wins}.</summary>
        public Dictionary<string, string> CapsuleFill(string box, int wins) => new Dictionary<string, string>
        {
            ["box"] = box, ["year"] = Capsules.Box(box) is CapsuleBox b ? b.Years : box, ["wins"] = wins.ToString(),
        };

        /// <summary>
        /// A capsules.txt line as the screens show it: <see cref="Capsules.Line"/> filled, a leading "(placeholder ...)" tag dropped
        /// (the words are written beside this stage and may still carry one).
        /// </summary>
        public string CapsuleLine(string key, IReadOnlyDictionary<string, string>? fill = null) => CapsuleWords(Capsules.Line(key, fill));

        /// <summary>Any capsules.txt text (a note, a seat line, an arc line) without a leading "(placeholder ...)" tag.</summary>
        public static string CapsuleWords(string? text)
        {
            var t = (text ?? "").Trim();
            if (t.StartsWith("(placeholder", System.StringComparison.OrdinalIgnoreCase))
            {
                int close = t.IndexOf(')');
                t = close < 0 ? "" : t.Substring(close + 1).Trim();
            }
            return t;
        }

        /// <summary>Loads the capsule (the constructor's, right after the Road): its vaults' card ids checked against the card data.</summary>
        private void LoadCapsules(string campaignFolder, IEnumerable<Personality> roster)
        {
            Capsules = Capsules.Load(campaignFolder, roster, code => _cards.Get(code) != null);
            // (Boxes that don't ship yet have no vault: listed here, never thrown; --capsule-check lists them all.)
            if (Capsules.Problems.Count > 0)
                UnityEngine.Debug.Log($"capsules.txt: {Capsules.Problems.Count} note(s), first: {Capsules.Problems[0]}");
        }

        /// <summary>For checks: the capsule's data swapped (Capsules.Empty proves a shut mode changes nothing); returns the one it replaced.</summary>
        public Capsules DebugSwapCapsules(Capsules data)
        {
            var was = Capsules;
            Capsules = data;
            return was;
        }
    }
}
