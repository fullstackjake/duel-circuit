using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The coin toss before every duel you start from a versus screen or Free Duel: whoever wins it chooses who takes the
    /// first turn. You choose with Go first / Go second; a character goes first unless its deck's playbook would rather
    /// go second (Mekk-Knights). The screen's tip: how this very team did going first and second where that was measured
    /// (the wall study); else, outside tag duels, your deck's preference (a deck's preference is for one-on-one duels: in
    /// the measured tag matches going first and second came out even overall). The duel gets the result as <see cref="Ygo.Engine.DuelSettings.FirstPlayer"/> (a core
    /// patch, patches/ygopro-core). Automated checks skip the toss and keep you first, except the check of the toss.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// How the last toss screen settled who chooses (DAYTIME-SPEC 4.3, owner decision 12): <see cref="Won"/> and
        /// <see cref="Lost"/> a real coin (yours or theirs), <see cref="FirstLight"/> the morning's call (never a won toss),
        /// <see cref="Series"/> a best-of-three's later game (the last game's loser chooses), <see cref="None"/> no screen
        /// (a check's auto toss, a character on the left, the Road's own pick). Nothing reads it yet: the secrets will.
        /// </summary>
        public enum TossKind { None, Won, Lost, FirstLight, Series }

        /// <summary>The last toss's <see cref="TossKind"/>.</summary>
        public TossKind LastTossKind { get; private set; }

        /// <summary>The First Light title and subtitle (DAYTIME-SPEC 13.1), and what the result line says in place of "won the toss".</summary>
        public const string FirstLightTitle = "FIRST LIGHT", FirstLightSubtitle = "Your first duel of the morning: you call it.", FirstLightCall = "call it";

        /// <summary>
        /// Set by <see cref="FirstLight"/> while a covered toss call's arguments are read, consumed (and cleared) by the
        /// <see cref="CoinToss"/> it feeds: the call is First Light; the duel is a kind First Light covers (the missed line's gate).
        /// </summary>
        private bool _firstLightNow, _firstLightCovered;

        /// <summary>
        /// A covered toss's <c>leftChooses</c> (DAYTIME-SPEC 4.3): the circuit, guest, ladder and won-match rematch tosses pass
        /// <c>FirstLight(eventId, () =&gt; _campaign.FirstLightToss(eventId, mode))</c>. True (you choose) when First Light
        /// applies, which also takes today's and saves (<see cref="CampaignState.FirstLightToss"/>); else null (the coin). Read
        /// once per duel start, as the toss screen opens. With <see cref="_autoToss"/> (a check skipping the toss) it never asks,
        /// so a check never takes First Light. <paramref name="eventId"/>: the event the duel plays as (non-null: not a single
        /// duel, so not covered, and no missed line either).
        /// </summary>
        private bool? FirstLight(string? eventId, Func<bool> toss)
        {
            _firstLightNow = false;
            _firstLightCovered = false;
            if (_autoToss) return null;
            _firstLightCovered = string.IsNullOrEmpty(eventId);
            _firstLightNow = toss();
            return _firstLightNow ? true : (bool?)null;
        }

        /// <summary>Who takes the next duel's first turn (0 you / the left side, 1 the other), set by the toss; NewDuel uses it once.</summary>
        private int _nextFirstPlayer;
        /// <summary>The last toss's result (0 you / the left side first, 1 the other), kept for QA after the duel starts.</summary>
        private int _tossFirstPlayer;
        /// <summary>Checks: no toss; you go first (or second, with -gosecond).</summary>
        private bool _autoToss;
        /// <summary>Who takes turn 1 when there's no toss: 0 you, 1 the other side (-gosecond: checks run going second).</summary>
        private int _checkFirstPlayer;
        /// <summary>What the last toss screen suggested if you win it (go first?); QA follows it like a player reading the tip.</summary>
        private bool _tossSuggestsFirst = true;

        /// <summary>Who took this duel's first turn (0 you / the left side, 1 the other; -1 before it starts).</summary>
        public int FirstTurnPlayer { get; private set; } = -1;

        /// <summary>Whether the left side (you) wins the toss for this duel's seed (the same every time, for replays and checks).</summary>
        private static bool LeftWinsToss(int duelSeed) => (Scramble(duelSeed) & 1) == 0;

        /// <summary>
        /// A duel seed scrambled (SplitMix64's finalizer), for a draw per duel. The duel seed goes up by one each duel, and
        /// System.Random's first value barely changes between neighboring seeds: the toss came in streaks of five or six
        /// wins, then as many losses (QA 2026-11-01). Scrambled, neighbors are independent.
        /// </summary>
        private static int Scramble(int duelSeed)
        {
            ulong z = (ulong)(uint)duelSeed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (int)((z ^ (z >> 31)) & 0x7FFFFFFF);
        }

        /// <summary>The deck a playbook knows it by (a loaner by its recipe).</summary>
        private static string PlaybookDeck(string deck) => Loaners.IsLoaner(deck) ? Loaners.RecipeOf(deck) : deck;

        /// <summary>
        /// The toss, then <paramref name="start"/> with <see cref="_nextFirstPlayer"/> set. <paramref name="youChoose"/>:
        /// the left side is you (else a character, who decides like any other). <paramref name="game"/> 2 or 3 of a best-of-three
        /// final: no toss, the last game's loser chooses (<paramref name="leftChooses"/>: whether that's the left side).
        /// </summary>
        private void CoinToss(string left, string right, string leftDeck, string rightDeck, Action start, bool youChoose = true,
            bool tag = false, (string hint, bool first)? measured = null, bool? leftChooses = null, int game = 0)
        {
            // First Light's marks from this call's leftChooses (FirstLight), read once and cleared for the next toss.
            bool firstLight = _firstLightNow && youChoose && game <= 1, covered = _firstLightCovered && youChoose && game <= 1;
            _firstLightNow = _firstLightCovered = false;
            LastTossKind = TossKind.None;
            LastTossLine2 = "";
            if (_autoToss)
            {
                _nextFirstPlayer = _checkFirstPlayer;
                start();
                return;
            }
            bool leftWins = leftChooses ?? LeftWinsToss(seed);
            // A later game of a best of three: the screen says who lost the last one, and that they choose.
            bool series = game > 1 && leftChooses != null;
            string title = series ? $"GAME {game}" : firstLight ? FirstLightTitle : "COIN TOSS";
            string subtitle = series ? "Best of three: the last game's loser chooses who takes the first turn." : firstLight ? FirstLightSubtitle : "The winner chooses who takes the first turn.";
            string won = series ? $"lost game {game - 1}" : firstLight ? FirstLightCall : "won the toss";
            bool rightFirst = Playbooks.GoesFirst(PlaybookDeck(rightDeck));
            if (leftWins && !youChoose)
            {
                // A character on the left (watching): it decides like the other side would.
                bool leftFirst = Playbooks.GoesFirst(PlaybookDeck(leftDeck));
                _scenes.ShowCoinToss(right, left, false, leftFirst, "", rightGoesFirst => { _tossFirstPlayer = _nextFirstPlayer = rightGoesFirst ? 1 : 0; start(); },
                    title, subtitle, won);
                return;
            }
            LastTossKind = series ? TossKind.Series : firstLight ? TossKind.FirstLight : leftWins ? TossKind.Won : TossKind.Lost;
            var why = tag ? null : Playbooks.WhySecond(PlaybookDeck(leftDeck));
            var hint = measured?.hint ?? (why != null ? $"Your deck works best going second: {why}." : "");
            _tossSuggestsFirst = measured?.first ?? why == null;
            // First Light has no coin (no flight, no coin sounds): you choose at once, the two buttons as a won toss. A missed
            // morning adds its line under the subtitle (covered single duels only, once a day).
            LastTossLine2 = !firstLight && covered && !series ? _campaign.FirstLightMissedLine() ?? "" : "";
            _scenes.ShowCoinToss(left, right, leftWins, rightFirst, hint, leftGoesFirst =>
            {
                _tossFirstPlayer = _nextFirstPlayer = leftGoesFirst ? 0 : 1;
                // Yours to choose (the coin won, or the last game lost) and you went second; First Light is no such choice. For the
                // duel this starts only (WatchCareer takes it): a start that turns back to its versus leaves nothing for a later one.
                _choseSecond = leftWins && !leftGoesFirst && !firstLight && !CampaignState.SecretsMutant("chosesecond");
                start();
                _choseSecond = false;
            }, title, subtitle, won, noCoin: firstLight, subtitle2: LastTossLine2);
        }

        /// <summary>For checks: the last toss screen's second subtitle line ("" for none).</summary>
        private string LastTossLine2 = "";

        /// <summary>The fewest points first and second must differ by for the toss tip to show (owner, 2026-12-14: 15, was 20; JAK-6).</summary>
        private const int TossTipGap = 15;

        /// <summary>
        /// The toss tip at a measured match (campaign/wall-advice.txt, and for circuit matches campaign/toss-advice.txt) for
        /// the team you're bringing: your deck, and in a tag duel your partner and their deck. Null when that team wasn't
        /// measured there, or first and second were within <see cref="TossTipGap"/>. Only your side reads it: the CPUs choose as their decks do.
        /// </summary>
        private (string hint, bool first)? MeasuredToss(string matchKey, string partnerId = "", string partnerDeck = "") =>
            MeasuredToss(_campaign.Advice.For(matchKey).Concat(_campaign.TossAdvice.For(matchKey)), partnerId, partnerDeck);

        /// <summary>The same from a match's measured options (a Library cup match's: campaign/library-advice.txt).</summary>
        private (string hint, bool first)? MeasuredToss(IEnumerable<MeasuredOption> measured, string partnerId = "", string partnerDeck = "")
        {
            var yourDeck = _versusDeck ?? _campaign.Profile!.Deck;
            foreach (var o in measured)
            {
                bool deck = o.Borrows ? Loaners.NameFor(o.Deck) == yourDeck : !Loaners.IsLoaner(yourDeck);
                if (!deck || o.Partner != partnerId) continue;
                if (partnerId.Length > 0 && o.PartnerDeck != partnerDeck && Loaners.NameFor(o.PartnerDeck) != partnerDeck) continue;
                if (o.YouFirst < 0 || o.YouSecond < 0 || Math.Abs(o.YouFirst - o.YouSecond) < TossTipGap) return null;
                bool first = o.YouFirst > o.YouSecond;
                int best = Math.Max(o.YouFirst, o.YouSecond), other = Math.Min(o.YouFirst, o.YouSecond);
                return ($"Measured with this {(partnerId.Length > 0 ? "team" : "deck")} here: going {(first ? "first" : "second")} won {best}%, going {(first ? "second" : "first")} {other}%.", first);
            }
            return null;
        }

        /// <summary>For checks: the seed's toss winner, so a check can pick a toss it wins or loses.</summary>
        public static bool DebugLeftWinsToss(int duelSeed) => LeftWinsToss(duelSeed);
    }
}
