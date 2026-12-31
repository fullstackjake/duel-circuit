using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;
using Ygo.Engine.Scratch;

namespace Ygo.Engine.Interactive
{
    /// <summary>
    /// What <see cref="SummonLookahead.Probe"/> found (JAK-119): the run of Special Summon prompts that starts at the prompt
    /// the player is waiting on. Only the prompted seat's own prompts and own revealed cards are in it.
    /// </summary>
    public sealed class SummonRun
    {
        public int Player;
        /// <summary>The resolving card's code, 0 unknown.</summary>
        public uint Source;
        /// <summary>One per monster: in prompt order, or for N of M one per candidate in the selection's order. Zone -1,
        /// Position the default; RevealIndex from the scratch copy's tray (-1: not from a tray).</summary>
        public IReadOnlyList<SummonEntry> Entries = Array.Empty<SummonEntry>();
        /// <summary>Own Main Monster Zone sequences free at the run's first zone prompt, ascending.</summary>
        public IReadOnlyList<int> FreeZones = Array.Empty<int>();
        /// <summary>How many are summoned (Entries.Count unless N of M).</summary>
        public int Summon;
        public bool IsSelection;
        /// <summary>The codes of the zone prompts in the order the core asked them (with the default answers).</summary>
        public IReadOnlyList<uint> PromptCodes = Array.Empty<uint>();
        /// <summary>Prompts in the run (selection, zones and positions).</summary>
        public int Prompts;
        /// <summary>Where the player's own revealed cards that the run does not summon go (predictions for the tray), or empty.</summary>
        public IReadOnlyList<(uint code, int index, RevealFate fate)> Fates = Array.Empty<(uint, int, RevealFate)>();

        internal Prompt First = null!;
        internal ulong FirstHint;

        /// <summary>Whether the live prompt is the one the scratch copy stopped on (same type, same offer).</summary>
        public bool Matches(Prompt live, ulong liveHint)
        {
            if (live.Player != First.Player || live.GetType() != First.GetType() || liveHint != FirstHint) return false;
            switch (live)
            {
                case PlacePrompt p when First is PlacePrompt f:
                    return p.BlockedZones == f.BlockedZones && p.Count == f.Count && p.DisableField == f.DisableField;
                case SelectCardPrompt s when First is SelectCardPrompt f:
                    return s.Min == f.Min && s.Max == f.Max && s.Cards.Select(c => c.Code).SequenceEqual(f.Cards.Select(c => c.Code));
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Finds a run of Special Summon prompts by looking ahead (JAK-119): replays the duel in a scratch copy (recipe + the
    /// answers so far, as TurnPlanner's rollouts do), answers the run with defaults and records it. The live duel, its
    /// ResponseLog and its DuelContext are never touched.
    /// </summary>
    public static class SummonLookahead
    {
        /// <summary>For the report and the cost row: how long the last <see cref="Probe"/> took.</summary>
        public static double LastProbeMs;

        /// <summary>System strings (HINTMSG_* and the rest of EDOPro's !system ids) all lie below this; a card code may not.</summary>
        public const ulong SystemStringLimit = 2000;

        private const ulong HintSpSummon = DuelContext.HintSpSummon;
        /// <summary>MSG_TOSS_COIN and MSG_TOSS_DICE.</summary>
        private const byte MsgTossCoin = 130, MsgTossDice = 131;
        /// <summary>MSG_RANDOM_SELECTED: the core picked cards at random.</summary>
        private const byte MsgRandomSelected = 81;
        /// <summary>MSG_SWAP_GRAVE_DECK, MSG_REVERSE_DECK, MSG_DECK_TOP (it lies face-up) and MSG_CONFIRM_EXTRATOP.</summary>
        private const byte MsgSwapGraveDeck = 35, MsgReverseDeck = 37, MsgDeckTop = 38, MsgConfirmExtratop = 42;

        /// <summary>
        /// Whether the player already knows a card that leaves this place (JAK-119 fix 6): a card of their own open reveal
        /// tray; the GY; banishment (face-up, or their own); their own hand, Extra Deck or field; a face-up card on the
        /// opponent's field or Extra Deck; an Xyz material; a token, which comes from nowhere (JAK-129). Never: a Deck card
        /// that was not revealed, the opponent's hand, a face-down card of the opponent, any other card a script creates.
        /// </summary>
        internal static bool PublicOrigin(CardRef from, int player, bool fromOwnTray, bool isToken)
        {
            string mutant = HumanDuelist.DebugRevealMutant;
            if (mutant == "leakorigin") return true;
            if ((from.Location & 0xff) == 0) return mutant == "anycreated" || (isToken && mutant != "notokens");
            return Known(from, player, fromOwnTray);
        }

        /// <summary>The places of <see cref="PublicOrigin"/>: whether the player knows a card that is there.</summary>
        private static bool Known(CardRef from, int player, bool fromOwnTray)
        {
            if ((from.Location & 0x80) != 0) return true;
            bool own = from.Controller == player;
            bool faceUp = (from.Position & FaceDown) == 0 && from.Position != 0;
            switch (from.Location & 0x7f)
            {
                case Location.Deck: return fromOwnTray && own;
                case Location.Hand: return own;
                case Location.Grave: return true;
                case Location.Removed: return own || faceUp;
                case Location.Extra: case Location.MZone: case Location.SZone: return own || faceUp;
                default: return false;
            }
        }

        /// <summary>What a message tells the player: nothing new; what is in the opponent's Deck; anything else nobody could know.</summary>
        private enum Tells { Nothing, TheirDeck, Secret }

        /// <summary>
        /// What a message tells that the player could not know before it (JAK-129): a coin, a die, a random pick, a draw, the
        /// top of a Deck, or a card that is shown, moved or turned up from a place they can't see (<see cref="Known"/>). A card
        /// of an open reveal (<paramref name="revealed"/>: code, player, place in the Deck) tells nothing new. Nor does a
        /// shuffle: whatever it brings up is told by its own message. Asked before the tracker sees the message.
        /// </summary>
        private static Tells Rolls(byte[] m, int player, Func<uint, int, uint, bool> revealed)
        {
            if (m[0] == MsgTossCoin || m[0] == MsgTossDice || m[0] == MsgRandomSelected) return Tells.Secret;
            if (HumanDuelist.DebugRevealMutant == "tokenmill") return Tells.Nothing;
            Tells Deck(int owner) => owner == player ? Tells.Secret : Tells.TheirDeck;
            var r = new MessageReader(m, 1);
            switch (m[0])
            {
                case Msg.Draw: case Msg.ConfirmDecktop: case MsgSwapGraveDeck: case MsgDeckTop: return Deck(m[1]);
                case MsgReverseDeck: case MsgConfirmExtratop: return Tells.Secret;
                case Msg.ConfirmCards:
                {
                    // Each card by its place (the message has no position: the opponent's field counts as hidden). Your own
                    // cards shown to the opponent tell you nothing.
                    var most = Tells.Nothing;
                    r.U8();
                    for (uint left = r.U32(); left > 0; left--)
                    {
                        uint code = r.U32(), owner = r.U8(), place = r.U8(), sequence = r.U32();
                        var told = (place & 0x7f) == Location.Deck ? (revealed(code, (int)owner, sequence) ? Tells.Nothing : Deck((int)owner))
                            : owner == player || (place & 0x7f) == Location.Grave ? Tells.Nothing : Tells.Secret;
                        if (told > most) most = told;
                    }
                    return most;
                }
                case Msg.PosChange: // code, player, location, sequence, old and new position
                    return m[5] != player && ((uint)m[8] & FaceDown) != 0 && ((uint)m[9] & FaceDown) == 0 ? Tells.Secret : Tells.Nothing;
                case Msg.Move:
                {
                    var code = r.U32();
                    var from = r.LocInfo(code);
                    if ((from.Location & 0xff) == 0) return Tells.Nothing; // made by the effect
                    if ((from.Location & 0xff) == Location.Deck) return revealed(code, from.Controller, from.Sequence) ? Tells.Nothing : Deck(from.Controller);
                    return Known(from, player, fromOwnTray: false) ? Tells.Nothing : Tells.Secret;
                }
                default: return Tells.Nothing;
            }
        }

        private const uint FaceDown = Position.FaceDownAttack | Position.FaceDownDefense;

        private static bool IsToken(uint code, ICardDataProvider cards) => cards.Get(code) is { } info && (info.Type & CardType.Token) != 0;

        /// <summary>
        /// The card a HINT_SELECTMSG names, or 0. The data is a card code for a summon's zone prompt but a system string id
        /// (509 and so on) or a card string (aux.Stringid: code &lt;&lt; 20 | index) elsewhere. Rule: at least
        /// <see cref="SystemStringLimit"/>, below 2^32, a card in the card data, and not readable as a card string.
        /// </summary>
        public static uint HintCard(ulong hint, ICardDataProvider cards)
        {
            if (hint < SystemStringLimit || hint > uint.MaxValue) return 0;
            if (cards.Get((uint)hint) == null) return 0;
            if (hint >= (1UL << 20))
            {
                var owner = cards.Get((uint)(hint >> 20));
                if (owner != null && (int)(hint & 0xFFFFF) < owner.Strings.Length) return 0;
            }
            return (uint)hint;
        }

        /// <summary>
        /// The run of Special Summon prompts that starts at the prompt `player` is waiting on, or null: not such a prompt,
        /// a tag duel, the run cannot be planned safely, or the scratch copy disagrees with the live duel.
        /// <para>What the player learns earlier than by clicking (JAK-119 review): which monsters come 2nd..Nth, their
        /// position masks, the free zones, and the predicted fates of the tray's other cards (from a rollout with the duel's
        /// own RNG). Each monster must already be public when the form opens (<see cref="PublicOrigin"/>, else no run);
        /// the masks and zones follow from public card data and the visible field. The order the core asks in is not shown (tray order is used when every monster is from
        /// the tray).</para>
        /// <para>How many monsters come could hang on a coin or on the next card of the Deck, and then the form, or its
        /// absence, would tell the result early (JAK-129). So the run is played on to the end of its chain link, and it is no
        /// run at all when anything was rolled or shown after its first prompt (<see cref="Rolls"/>). One thing is let by, or
        /// Cyber Jar would have no form: when every monster is from the player's own open tray, what the opponent's Deck
        /// shows doesn't count.</para>
        /// <para>Known limits: a card that summons from your tray, then reveals the opponent's Deck, and goes on differently for
        /// what it shows (one more monster of yours, or your other cards to the GY and not to the hand), would tell that early
        /// (no real card is known to). A script's Duel.GetRandomNumber sends no message, nor does a script that looks at a
        /// hidden card without showing it, so no run can be checked for them.</para>
        /// </summary>
        public static SummonRun? Probe(DuelRecipe recipe, ResponseLog answers, int player, int maxPrompts = 80)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                // JAK-131: on a warm scratch lane (the duel's ScratchPool, shared with the CPU's planner) instead of a new duel that
                // replays every answer. A scratch failure reruns the replay path; a legitimate null does not.
                if (TurnPlanner.UseScratch && !recipe.IsTag && player >= 0 && player <= 1)
                {
                    if (TurnPlanner.VerifyScratch)
                    {
                        var replay = ProbeReplay(recipe, answers, player, maxPrompts);
                        var other = ProbeFast(recipe, answers, player, maxPrompts, out bool ran);
                        if (!ran) NoteProbeFallback();
                        else if (Fingerprint(other) != Fingerprint(replay)) System.Threading.Interlocked.Increment(ref ProbeDisagreements);
                        return replay;
                    }
                    var fast = ProbeFast(recipe, answers, player, maxPrompts, out bool ok);
                    if (ok) return fast;
                    NoteProbeFallback();
                }
                return ProbeReplay(recipe, answers, player, maxPrompts);
            }
            finally { LastProbeMs = watch.Elapsed.TotalMilliseconds; }
        }

        /// <summary>Process-wide (Interlocked): probes run on a scratch lane, on the replay path; lane probes that fell back;
        /// verified probes whose two paths differed.</summary>
        public static long FastProbes, ReplayProbes, ProbeFallbacks, ProbeDisagreements;

        private static void NoteProbeFallback()
        {
            System.Threading.Interlocked.Increment(ref ProbeFallbacks);
            ScratchPool.Warn("probe fallback", "summon lookahead fell back to the replay path");
        }

        /// <summary>Today's path: a new scratch duel that replays the answers so far.</summary>
        private static SummonRun? ProbeReplay(DuelRecipe recipe, ResponseLog answers, int player, int maxPrompts)
        {
            System.Threading.Interlocked.Increment(ref ReplayProbes);
            try { return ProbeCore(recipe, answers, player, maxPrompts); }
            catch (Exception e) when (!(e is OutOfMemoryException)) { return null; }
        }

        /// <summary>The probe on a scratch lane. <paramref name="ran"/> false: no lane, or anything went wrong on it.</summary>
        private static SummonRun? ProbeFast(DuelRecipe recipe, ResponseLog answers, int player, int maxPrompts, out bool ran)
        {
            ran = false;
            var pool = ScratchPool.For(recipe, answers);
            if (pool == null) return null;
            SummonRun? run = null;
            // Anything thrown on the lane (a journal mismatch, a catch-up fault, the probe itself) drops that lane in TryRun
            // and sends this probe to the replay path, which gives the real outcome (null included).
            try { ran = pool.TryRun(answers.Responses.Count, duel => run = ProbeOn(duel, recipe, answers, player, maxPrompts)); }
            catch (Exception e) when (!(e is OutOfMemoryException)) { ran = false; }
            if (ran) System.Threading.Interlocked.Increment(ref FastProbes);
            return ran ? run : null;
        }

        /// <summary>Everything a probe found, as text: equal texts, equal runs (tests and verify mode).</summary>
        internal static string Fingerprint(SummonRun? run)
        {
            if (run == null) return "null";
            return $"{run.Player}|{run.Source}|{run.Summon}|{run.IsSelection}|{run.Prompts}|{string.Join(",", run.FreeZones)}|{string.Join(",", run.PromptCodes)}|"
                   + string.Join(";", run.Entries.Select(e => $"{e.Code}/{e.Positions}/{e.Position}/{e.Zone}/{e.RevealIndex}/{e.LandsIn}/{e.Candidate}")) + "|"
                   + string.Join(";", run.Fates.Select(f => $"{f.code}/{f.index}/{f.fate}")) + $"|{run.FirstHint}|{run.First?.GetType().Name}|{run.First?.Player}";
        }

        private sealed class Scratch
        {
            public byte[][] Feed = Array.Empty<byte[]>();
            public int Next;
            public bool Exhausted => Next >= Feed.Length;
            /// <summary>The prompt the scratch copy waits on (asked with no answer ready).</summary>
            public Prompt? Pending;
            public int PendingAttempt;
            public byte[]? Queued;
            public Prompt? QueuedFor;
            public Func<Prompt, int, byte[]?>? Policy;
            public int Asked;
        }

        private sealed class ScratchSeat : IDuelist
        {
            private readonly Scratch _s;
            public ScratchSeat(Scratch s) { _s = s; }
            public void OnPhaseChanged() { }
            public byte[]? Respond(Prompt prompt, int attempt)
            {
                if (!_s.Exhausted) return _s.Feed[_s.Next++];
                if (_s.Queued != null && ReferenceEquals(_s.QueuedFor, prompt))
                {
                    var q = _s.Queued;
                    _s.Queued = null;
                    _s.QueuedFor = null;
                    return q;
                }
                if (_s.Policy != null) { _s.Asked++; return _s.Policy(prompt, attempt); }
                _s.Pending = prompt;
                _s.PendingAttempt = attempt;
                return null;
            }
        }

        private static List<int> FreeOwnMain(PlacePrompt p) => Enumerable.Range(0, 5).Where(s => (p.BlockedZones & (1u << s)) == 0).ToList();

        /// <summary>Only own Main Monster Zones are offered (no Extra Monster Zone, no Spell &amp; Trap Zone, nothing of the opponent's).</summary>
        private static bool OnlyOwnMain(PlacePrompt p) => (~p.BlockedZones & ~0x1Fu) == 0 && (~p.BlockedZones & 0x1Fu) != 0;

        private static SummonRun? ProbeCore(DuelRecipe recipe, ResponseLog answers, int player, int maxPrompts)
        {
            if (recipe.IsTag || player < 0 || player > 1) return null;
            using var duel = recipe.Create();
            return ProbeOn(duel, recipe, answers, player, maxPrompts);
        }

        private static SummonRun? ProbeOn(Duel duel, DuelRecipe recipe, ResponseLog answers, int player, int maxPrompts)
        {
            var cards = recipe.Cards;
            var s = new Scratch { Feed = answers.Responses.ToArray() };
            var ctx = new DuelContext(duel, cards);
            var tracker = new RevealTracker();
            var seat = new ScratchSeat(s);
            // `sharedlog` mutant (checks only): the scratch copy appends its answers to the live log.
            var runner = new DuelRunner(duel, seat, seat, HumanDuelist.DebugRevealMutant == "sharedlog" ? answers : null);
            int resolving = 0, solved = -1;
            bool capturing = false;
            bool started = false; // from the run's first prompt on
            var rolled = Tells.Nothing; // the most that was rolled or shown from there to the end of the run's chain link
            RevealTray? watched = null;
            // The run's summons as the core moves them: code, where from, the index of the tray card it was (-1: none), and
            // the position it lands in.
            var summons = new List<(uint code, CardRef from, int trayIndex, uint landsIn)>();
            bool inRun = false; // the last of `player`'s fed prompts belonged to a run (the probe is not at a run's first prompt)
            runner.MessageReceived += ctx.Observe;
            runner.MessageReceived += m =>
            {
                if (!started || solved >= 0) return;
                // (Before the tracker sees it: it still has every revealed card at its place in the Deck.)
                var told = Rolls(m, player, (code, owner, sequence) => tracker.OpenTray(owner)?.Cards.Any(c => c.Now == null && c.Code == code && c.Sequence == sequence) == true);
                if (told > rolled) rolled = told;
            };
            runner.MessageReceived += tracker.Observe;
            runner.MessageReceived += m =>
            {
                if (capturing && m[0] == Msg.Move)
                {
                    var r = new MessageReader(m, 1);
                    var code = r.U32();
                    var from = r.LocInfo(code);
                    var to = r.LocInfo(code);
                    if ((to.Location & 0xff) == Location.MZone && to.Controller == player)
                    {
                        // The tracker saw this move first: a tray card it followed by place now sits at `to`.
                        var card = watched?.Cards.FirstOrDefault(c => c.Code == code && c.Now is CardRef now && now.Controller == to.Controller
                                                                      && now.Location == to.Location && now.Sequence == to.Sequence);
                        summons.Add((code, from, card?.Index ?? -1, to.Position));
                    }
                }
                if (m[0] == Msg.ChainSolving) resolving = m[1];
                else if (m[0] == Msg.ChainSolved) { solved = m[1]; inRun = false; }
                else if (m[0] == Msg.ChainEnd) inRun = false;
                else if (s.Next < s.Feed.Length && PromptParser.IsPrompt(m[0]) && m.Length > 1 && (m[1] & 1) == player)
                {
                    // A prompt of `player` that the feed will answer: is it part of a run?
                    var hint = ctx.PromptHint[player];
                    var prompt = PromptParser.Parse(m);
                    inRun = ctx.ChainResolving && (prompt is PositionPrompt
                        || (prompt is PlacePrompt pp && !pp.DisableField && HintCard(hint, cards) != 0)
                        || (prompt is SelectCardPrompt && hint == HintSpSummon));
                }
            };

            // 1. Replay the answers so far: the scratch copy must stop where the live duel waits.
            for (int guard = 0; !(s.Exhausted && runner.IsWaiting && s.Pending != null); guard++)
                if (!runner.Step() || guard > 2_000_000) return null;
            var first = s.Pending;
            if (first.Player != player || s.PendingAttempt != 0 || !ctx.ChainResolving || inRun) return null;
            int link = resolving;
            solved = -1;
            var firstHint = ctx.PromptHint[player];
            uint source = ctx.ResolvingCode;
            var openAtStart = tracker.OpenTray(player);
            var trayAtStart = openAtStart?.Cards.Where(c => c.Now == null).Select(c => (c.Code, c.Index)).ToList() ?? new List<(uint, int)>();
            watched = openAtStart;
            capturing = true;
            started = true;
            // N of M: each candidate's tray card, by its place in the Deck (fix 1: every candidate must be one).
            var candidateTray = new List<int>();

            // 2. The run, answered with defaults.
            var entries = new List<SummonEntry>();
            var promptCodes = new List<uint>();
            List<CardRef>? candidates = null;
            int picks = 0;
            List<int>? runFree = null, lastFree = null;
            int lastZone = -1;
            SummonEntry? awaitingPosition = null;
            int prompts = 0;
            var current = first;
            while (true)
            {
                if (++prompts > maxPrompts) return null;
                var hint = ctx.PromptHint[player];
                byte[]? answer = null;
                if (current == first && current is SelectCardPrompt sel && hint == HintSpSummon && sel.Min == sel.Max && sel.Min >= 1 && sel.Min < sel.Cards.Count)
                {
                    candidates = sel.Cards.ToList();
                    picks = sel.Min;
                    var left = openAtStart?.Cards.Where(c => c.Now == null).ToList() ?? new List<RevealedCard>();
                    foreach (var cand in candidates)
                    {
                        var match = left.FirstOrDefault(c => c.Code == cand.Code && cand.Controller == player && cand.Location == Location.Deck && c.Sequence == cand.Sequence);
                        if (match == null && HumanDuelist.DebugRevealMutant != "anyselection") return null; // not all from your open reveal
                        candidateTray.Add(match?.Index ?? -1);
                        if (match != null) left.Remove(match);
                    }
                    answer = Responses.Cards(Enumerable.Range(0, picks).ToArray());
                }
                else if (current is PlacePrompt place && place.Count == 1 && !place.DisableField && HintCard(hint, cards) is uint code && code != 0)
                {
                    if (!OnlyOwnMain(place)) return null;
                    var free = FreeOwnMain(place);
                    if (lastFree != null)
                    {
                        var expected = lastFree.Where(z => z != lastZone).ToList();
                        if (!expected.SequenceEqual(free)) return null; // some rule restricts zones per card
                    }
                    if (awaitingPosition != null) awaitingPosition.Positions = 0;
                    runFree ??= free;
                    var entry = new SummonEntry { Code = code };
                    entries.Add(entry);
                    promptCodes.Add(code);
                    awaitingPosition = entry;
                    lastFree = free;
                    lastZone = free[0];
                    answer = Responses.Places(new[] { ((byte)player, Location.MZone, (byte)lastZone) });
                }
                else if (current is PositionPrompt pos && awaitingPosition != null && pos.Code == awaitingPosition.Code)
                {
                    awaitingPosition.Positions = pos.Positions;
                    answer = Responses.Int32((int)SummonForm.DefaultPosition(pos.Positions));
                    awaitingPosition = null;
                }
                if (answer == null) { prompts--; break; } // not part of the run: it ends here (this prompt stays unanswered)

                s.Queued = answer;
                s.QueuedFor = current;
                s.Pending = null;
                for (int guard = 0; s.Pending == null && solved < 0; guard++)
                    if (!runner.Step() || guard > 200_000) { s.Pending = null; break; }
                if (s.Pending == null || solved >= 0 || runner.IsFinished) break;   // the link resolved, or the duel ended
                if (s.PendingAttempt != 0) return null;                            // the core rejected a default answer
                if (s.Pending.Player != player) break;                             // another seat's prompt ends the run
                current = s.Pending;
            }
            capturing = false;
            if (awaitingPosition != null) awaitingPosition.Positions = 0;
            if (entries.Count == 0 || runFree == null) return null;

            // Fix 6: the form shows every monster of the run before the core asks for it, so each must already be known to
            // the player: a card of their own open tray (followed by place), or a card in a place they can see (see
            // PublicOrigin). Each entry is tied to the core's MOVE of that card during the run; an entry with no move, or
            // from a hidden place, gives no form.
            var moves = summons.ToList();
            bool holdsToken = false;
            foreach (var e in entries)
            {
                int at = moves.FindIndex(m => m.code == e.Code);
                if (at < 0) return null;
                var mv = moves[at];
                moves.RemoveAt(at);
                bool token = IsToken(e.Code, cards);
                if (!PublicOrigin(mv.from, player, mv.trayIndex >= 0, token)) return null;
                holdsToken |= token;
                e.RevealIndex = mv.trayIndex;
                if (token && e.Positions == 0) e.LandsIn = mv.landsIn;
            }

            var run = new SummonRun { Player = player, Source = source, FreeZones = runFree, PromptCodes = promptCodes, First = first, FirstHint = firstHint, Prompts = prompts };
            if (candidates != null)
            {
                // 5. N of M: the picked ones' prompts came in the core's order; the candidates left out get their mask.
                if (entries.Count != picks) return null;
                var pickedCodes = candidates.Take(picks).Select(c => c.Code).OrderBy(c => c).ToList();
                if (!pickedCodes.SequenceEqual(entries.Select(e => e.Code).OrderBy(c => c))) return null;
                if (entries.Select(e => e.Positions).Distinct().Count() != 1) return null;
                uint mask = entries[0].Positions;
                var all = new List<SummonEntry>();
                for (int i = 0; i < candidates.Count; i++)
                    all.Add(new SummonEntry { Code = candidates[i].Code, Positions = mask, Candidate = i, RevealIndex = candidateTray[i] });
                run.Entries = all;
                run.Summon = picks;
                run.IsSelection = true;
            }
            else
            {
                // 4. Worth a form: two monsters or more, or one from the player's open tray.
                if (entries.Count < 2 && entries.All(e => e.RevealIndex < 0)) return null;
                if (runFree.Count < entries.Count) return null;
                run.Entries = entries;
                run.Summon = entries.Count;
            }
            if (HumanDuelist.DebugRevealMutant == "shortrun" && !run.IsSelection && run.Entries.Count > 1)
            {
                run.Entries = run.Entries.Take(1).ToList();
                run.Summon = Math.Min(run.Summon, 1);
            }
            foreach (var e in run.Entries) { e.Position = SummonForm.DefaultPosition(e.Positions); e.Zone = -1; }

            // Plays on to the link's end with first-legal answers for every seat.
            void PlayOn()
            {
                if (solved >= 0 || runner.IsFinished) return;
                var presenters = new[] { new PromptPresenter(ctx), new PromptPresenter(ctx) };
                var fallback = new RandomDuelist("probe", 0, cards);
                s.Policy = (p, attempt) => FirstLegal(p, attempt, presenters[p.Player & 1], fallback);
                s.Pending = null;
                for (int guard = 0; solved < 0 && s.Asked <= maxPrompts; guard++)
                    if (!runner.Step() || guard > 200_000) break;
            }

            // 6. No form when anything is rolled in the rest of the link (for a run all from the player's open tray, what the
            // opponent's Deck shows doesn't count), or when the link's end was not reached.
            // (Mutants: `tokentoss` never looks, `gravetoss` only at runs with a token, `tokenstop` only as far as the last prompt.)
            string mutant = HumanDuelist.DebugRevealMutant;
            if (mutant != "tokentoss" && (holdsToken || mutant != "gravetoss"))
            {
                if (mutant != "tokenstop")
                {
                    PlayOn();
                    if (solved < 0 && !runner.IsFinished) return null;
                }
                if (rolled == Tells.Secret || (rolled == Tells.TheirDeck && entries.Any(e => e.RevealIndex < 0))) return null;
            }

            // 7. Fates.
            if (openAtStart != null) PlayOn();
            // (From the same play-on: a run with anything rolled or shown in it was refused above.)
            if (openAtStart != null && solved == link)
            {
                var tray = tracker.Trays.FirstOrDefault(t => t.Player == player && t.Serial == openAtStart.Serial);
                if (tray != null)
                {
                    var excluded = new HashSet<int>(candidateTray);
                    run.Fates = tray.Cards
                        .Where(c => trayAtStart.Any(t => t.Item2 == c.Index) && c.Fate != RevealFate.Pending
                                    && c.Fate != RevealFate.Summoned && c.Fate != RevealFate.Set && !excluded.Contains(c.Index))
                        .Select(c => (c.Code, c.Index, c.Fate)).ToList();
                }
            }
            return run;
        }

        /// <summary>The first legal answer to a prompt (the fates rollout); a rejected one falls back to any legal answer.</summary>
        private static byte[]? FirstLegal(Prompt p, int attempt, PromptPresenter presenter, RandomDuelist fallback)
        {
            if (attempt > 0) return fallback.Respond(p, attempt);
            var auto = presenter.AutoAnswer(p);
            if (auto != null) return auto;
            switch (p)
            {
                case ChainPrompt c when !c.Forced: return Responses.NoChain();
                case IdlePrompt i: return Responses.Idle(i.CanEndPhase ? IdleAction.ToEndPhase : IdleAction.ToBattlePhase);
                case BattlePrompt b: return Responses.LeaveBattle(b);
            }
            ChoiceSet set;
            try { set = presenter.Present(p); }
            catch (NotSupportedException) { return fallback.Respond(p, attempt); }
            if (set.Choices.Count == 0) return set.CanFinish ? set.Finish() : set.CanCancel ? set.Cancel() : fallback.Respond(p, attempt);
            switch (set.Mode)
            {
                case ChoiceMode.Single: return set.Choose(0);
                case ChoiceMode.Incremental:
                {
                    int next = set.Choices.FindIndex(ch => !ch.AlreadySelected);
                    return next < 0 && set.CanFinish ? set.Finish() : set.Choose(Math.Max(0, next));
                }
                case ChoiceMode.Order: return set.CanFinish ? set.Finish() : set.Choose(Enumerable.Range(0, set.Choices.Count).ToArray());
                default: return set.Choose(Enumerable.Range(0, Math.Max(1, Math.Min(set.Min, set.Choices.Count))).ToArray());
            }
        }
    }
}
