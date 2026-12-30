using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ygo.Engine.Protocol;
using Ygo.Engine.Scratch;

namespace Ygo.Engine.AI
{
    /// <summary>
    /// Combo search: a beam search over sequences of Main Phase 1 actions, for lines the one-step lookahead can't see
    /// (spend a card now for a payoff three plays later). Each candidate line is played in a scratch copy of the duel:
    /// the line's actions at each of our Main Phase decisions, the bot for everything else (targets, materials) and for the
    /// rest of the turn, then the board is scored at the end of the turn. The best few lines at each depth are extended.
    /// The winning line is then followed step by step; if the duel goes off script (the opponent responds), it searches again.
    /// </summary>
    public sealed partial class TurnPlanner
    {
        /// <summary>
        /// Search multi-step lines at our own Main Phase 1 decisions. Off by default: in 40-game tests on six combo decks it
        /// came out even with the one-step planner (within a few wins either way) at twice the thinking time, because
        /// the bot inside each line still picks targets and materials the ordinary way. Harness bot: expert-combo.
        /// </summary>
        public bool ComboSearch { get; set; }
        /// <summary>Actions per line (the bot finishes the turn after that).</summary>
        public int SearchDepth { get; set; } = 4;
        /// <summary>Lines kept and extended at each depth.</summary>
        public int BeamWidth { get; set; } = 3;
        /// <summary>Options tried at each decision of a line.</summary>
        public int BranchLimit { get; set; } = 6;
        /// <summary>
        /// Work budget for one search, in rollout steps (engine steps its lines played after the decision): once it is spent, no
        /// further line starts. A step count is the same on every machine and on both rollout paths, so the same recipe and seed
        /// give the same choices (JAK-134; a time budget, 900 ms before, made them depend on the machine and its load). Every
        /// line of the opening depth is always played. 20,000: the largest search at the default depth, beam and branch limit in
        /// the sizing duels took 19,435 steps (60 lines), so a typical search (median 600 to 6,000 steps by deck) runs in full.
        /// </summary>
        public int SearchBudgetSteps { get; set; } = 20000;
        /// <summary>
        /// The other half of the budget, for long duels: the answers one search may replay, each line counting every answer given
        /// so far. On the replay path that is what a line really costs (about 0.06 ms an answer: 60 lines at 1,300 answers took 5 s
        /// and more). It is counted on the lanes too, which don't pay it: a decision falls back to the replay path when memory or
        /// lanes run out, so a limit on that path alone would make the choice depend on the machine.
        /// </summary>
        public int SearchBudgetReplayed { get; set; } = 20000;
        /// <summary>
        /// Safety net only, in milliseconds: a search still running after this long starts no further line (the opening depth and
        /// a line already begun are always finished). Lines on the replay path of a long duel cost far more time for the same
        /// steps, so that is where it could trip. That choice does depend on the machine, so it counts in
        /// <see cref="SearchGuardTrips"/> and is warned about (<see cref="ScratchPool.Warning"/>, once a process).
        /// </summary>
        public int SearchGuardMs { get; set; } = 60000;
        /// <summary>Tests only: the milliseconds since the search began, in place of a stopwatch (a slow or a fast machine).</summary>
        public Func<long>? SearchClock { get; set; }

        public static long Searches, SearchRollouts, SearchMilliseconds;
        /// <summary>Process-wide: rollout steps of all searches, searches the budget cut short, and searches the time guard stopped.</summary>
        public static long SearchSteps, SearchBudgetCuts, SearchGuardTrips;

        private sealed class Line
        {
            public List<byte[]> Path = new List<byte[]>();
            /// <summary>Signature of the decision each step of the path answers.</summary>
            public List<string> Signatures = new List<string>();
            public double Score;
            /// <summary>The next Main Phase decision after the path (null once the turn moves on).</summary>
            public IdlePrompt? Next;
            public string? NextSignature;
            public string Label = "";
            /// <summary>Engine steps its rollout took after the decision (counted against the search's budget even if it led nowhere).</summary>
            public int Steps;
        }

        private List<byte[]>? _plan;
        private List<string>? _planSignatures;
        private int _planStep;
        private int _planTurn = -1;

        /// <summary>This search's lines are played on scratch lanes (see <see cref="UseScratch"/>).</summary>
        private bool _comboFast;

        /// <summary>
        /// The next action of the best combo line from here, or null to leave the decision to the one-step planner.
        /// </summary>
        private byte[]? ChooseCombo(IdlePrompt prompt, int me, byte[] usual, int turn, out string why)
        {
            // The whole search on one path: the lanes, or (they went wrong anywhere, or verify mode) the replay path.
            if (!VerifyScratch && ScratchReady)
            {
                _comboFast = true;
                try { return ChooseComboOn(prompt, me, usual, turn, out why); }
                catch (ScratchFallback e) { NoteFallback(e.Message); }
                finally { _comboFast = false; }
            }
            return ChooseComboOn(prompt, me, usual, turn, out why);
        }

        private byte[]? ChooseComboOn(IdlePrompt prompt, int me, byte[] usual, int turn, out string why)
        {
            why = "";
            var signature = Signature(prompt);
            // Following a line found earlier this turn, as long as the duel is where the search said it would be.
            if (_plan != null && _planTurn == turn && _planStep < _plan.Count && _planSignatures![_planStep] == signature)
            {
                why = $"combo line, step {_planStep + 1} of {_plan.Count}";
                return _plan[_planStep++];
            }
            _plan = null;

            var timer = Stopwatch.StartNew();
            Searches++;
            long steps = 0, replayed = 0;
            bool cut = false, guarded = false;
            Line? Try(Line line)
            {
                var played = Play(line, me);
                steps += line.Steps;
                replayed += _log.Responses.Count;
                return played;
            }
            // No more lines: the budget (steps, or answers replayed) is spent (the same on every machine), or the time guard tripped.
            bool Spent()
            {
                if (steps >= SearchBudgetSteps || replayed >= SearchBudgetReplayed) return cut = true;
                if (!guarded && (SearchClock?.Invoke() ?? timer.ElapsedMilliseconds) >= SearchGuardMs)
                {
                    guarded = true;
                    System.Threading.Interlocked.Increment(ref SearchGuardTrips);
                    ScratchPool.Warn("combo guard", $"a combo search ran into its {SearchGuardMs} ms time guard after {steps} of {SearchBudgetSteps} steps: "
                                                    + "this duel's choices may not repeat on another machine");
                }
                return guarded;
            }
            try
            {
                var candidates = MainCandidates(prompt);
                if (candidates.Count < 2) return null;
                if (!candidates.Any(c => c.Response.SequenceEqual(usual))) candidates.Insert(0, new Candidate(usual, "usual"));

                // Depth 1: every option (the usual one first), each finished by the bot.
                var all = new List<Line>();
                Line? usualLine = null;
                foreach (var c in candidates.Take(Math.Max(BranchLimit, 2)))
                {
                    var line = Try(new Line { Path = { c.Response }, Signatures = { signature }, Label = Describe(c, prompt) });
                    if (line == null) return null; // the replay didn't reproduce the duel: don't trust any of it
                    all.Add(line);
                    if (c.Response.SequenceEqual(usual)) usualLine = line;
                }
                var frontier = all.OrderByDescending(l => l.Score).Take(BeamWidth).ToList();

                for (int depth = 2; depth <= SearchDepth; depth++)
                {
                    var next = new List<Line>();
                    foreach (var parent in frontier)
                    {
                        if (parent.Next == null) continue;
                        foreach (var c in MainCandidates(parent.Next).Take(BranchLimit))
                        {
                            if (Spent()) break;
                            var child = new Line
                            {
                                Path = parent.Path.Append(c.Response).ToList(),
                                Signatures = parent.Signatures.Append(parent.NextSignature!).ToList(),
                                Label = parent.Label + ", " + Describe(c, parent.Next),
                            };
                            var played = Try(child);
                            if (played == null) continue;
                            next.Add(played);
                            all.Add(played);
                        }
                    }
                    if (next.Count == 0) break;
                    frontier = next.OrderByDescending(l => l.Score).Take(BeamWidth).ToList();
                }

                double usualScore = usualLine?.Score ?? double.MinValue;
                // A line only replaces the usual play when it's clearly better; otherwise the best line that starts
                // with the usual play is kept, so the next few decisions don't need a search of their own.
                var best = all.OrderByDescending(l => l.Score).ThenBy(l => l.Path.Count).First();
                bool overrides = best.Path.Count >= 2 && best.Score >= usualScore + OverrideMargin
                                 && !best.Path[0].SequenceEqual(usual);
                var keep = overrides ? best
                    : all.Where(l => l.Path[0].SequenceEqual(usual)).OrderByDescending(l => l.Score).ThenBy(l => l.Path.Count).FirstOrDefault();
                if (keep != null && keep.Path.Count >= 2)
                {
                    _plan = keep.Path;
                    _planSignatures = keep.Signatures;
                    _planStep = 1;
                    _planTurn = turn;
                }
                if (!overrides) return null;
                why = $"combo line: {best.Label} (+{best.Score - usualScore:F0})";
                return best.Path[0];
            }
            finally
            {
                SearchMilliseconds += timer.ElapsedMilliseconds;
                System.Threading.Interlocked.Add(ref SearchSteps, steps);
                if (cut) System.Threading.Interlocked.Increment(ref SearchBudgetCuts);
            }
        }

        /// <summary>Plays a line in a scratch duel; scores the end of the turn and notes the decision after the path.</summary>
        private Line? Play(Line line, int me)
        {
            SearchRollouts++;
            System.Threading.Interlocked.Increment(ref _rollouts);
            if (_comboFast) return PlayFast(line, me);
            Line? played;
            using (var duel = _recipe.Create()) played = PlayOn(duel, line, me, fast: false);
            System.Threading.Interlocked.Increment(ref ReplayRollouts);
            if (VerifyScratch && ScratchReady)
            {
                var copy = new Line { Path = line.Path, Signatures = line.Signatures, Label = line.Label };
                try
                {
                    var other = PlayFast(copy, me);
                    bool same = (played == null) == (other == null)
                                && (played == null || (BitConverter.DoubleToInt64Bits(played.Score) == BitConverter.DoubleToInt64Bits(other!.Score)
                                                       && played.NextSignature == other.NextSignature))
                                && line.Steps == copy.Steps;
                    if (!same) System.Threading.Interlocked.Increment(ref ScratchDisagreements);
                }
                catch (ScratchFallback e) { NoteFallback(e.Message); }
                catch (Exception e) when (!(e is OutOfMemoryException)) { NoteFallback("exception: " + e.GetType().Name); }
            }
            return played;
        }

        /// <summary>A line played on a scratch lane; any trouble throws <see cref="ScratchFallback"/>.</summary>
        private Line? PlayFast(Line line, int me)
        {
            var pool = ScratchPool.For(_recipe, _log) ?? throw new ScratchFallback("no pool: this core has no arenas");
            Line? played = null;
            bool ran;
            try { ran = pool.TryRun(_log.Responses.Count, duel => played = PlayOn(duel, line, me, fast: true)); }
            catch (ScratchMismatchException e) { throw new ScratchFallback("mismatch: " + e.Message); }
            if (!ran) throw new ScratchFallback("no lane: none free, over the memory cap or broken");
            System.Threading.Interlocked.Increment(ref FastRollouts);
            return played;
        }

        private Line? PlayOn(Duel duel, Line line, int me, bool fast)
        {
            var ctx = new DuelContext(duel, _recipe.Cards);
            var feed = new PathFeed(_log.Responses, line.Path, me, ctx);
            IDuelist policy = new SmartDuelist("plan", 7 + me, ctx, null, _style, _playbook()) { InRollout = true, UseRemovalTiming = RemovalTiming, UseCardIdentity = CardIdentity, UseIndestructibleSense = IndestructibleSense, UseBattleTriggerSense = BattleTriggerSense, UseDeckSetSense = DeckSetSense, UseRecoverySense = RecoverySense, UseActivationWindowSense = ActivationWindowSense, UseSelfDamageSense = SelfDamageSense };
            var seats = new IDuelist[2];
            seats[me] = new PathDuelist(feed, policy, me);
            seats[1 - me] = new PathDuelist(feed, new PassiveDuelist(_recipe.Cards), 1 - me);
            var runner = new DuelRunner(duel, seats[0], seats[1]);
            bool turnOver = false;
            runner.MessageReceived += ctx.Observe;
            runner.MessageReceived += m =>
            {
                if (feed.ReplayDone && m[0] == Msg.NewTurn) turnOver = true;
            };
            line.Steps = 0;
            try
            {
                while (!turnOver && runner.Step())
                {
                    if (feed.Diverged)
                    {
                        if (fast) throw new ScratchFallback("diverged: a fast combo line left the recorded duel");
                        return null;
                    }
                    if (feed.ReplayDone && ++line.Steps > RolloutPromptLimit * 4) break;
                }
            }
            catch (InvalidOperationException)
            {
                line.Score = -1e7;
                return line;
            }
            if (feed.Diverged && fast) throw new ScratchFallback("diverged: a fast combo line left the recorded duel");
            if (feed.Diverged || !feed.PathDone) return feed.Diverged ? null : Unreached(line);
            line.Score = Score(ctx, duel, me, runner.Result.Winner);
            line.Next = feed.NextDecision;
            line.NextSignature = feed.NextDecision == null ? null : Signature(feed.NextDecision);
            return line;
        }

        /// <summary>The turn ended before the line's later steps came up: it isn't a real line.</summary>
        private static Line? Unreached(Line line) => null;

        private static string Signature(IdlePrompt p) =>
            string.Join("|",
                string.Join(",", p.Activatable.Select(o => $"{o.Card.Code}:{o.Description}")),
                string.Join(",", p.Summonable.Select(c => c.Code)),
                string.Join(",", p.SpSummonable.Select(c => c.Code)),
                string.Join(",", p.MonsterSettable.Select(c => c.Code)),
                string.Join(",", p.SpellSettable.Select(c => c.Code)),
                p.CanBattlePhase ? "B" : "", p.CanEndPhase ? "E" : "");

        private string Describe(Candidate c, IdlePrompt p)
        {
            var value = BitConverter.ToInt32(c.Response, 0);
            int index = value >> 16;
            string Name(uint code) => _recipe.Cards.Get(code)?.Name ?? code.ToString();
            return (IdleAction)(value & 0xffff) switch
            {
                IdleAction.Activate when index < p.Activatable.Count => "activate " + Name(p.Activatable[index].Card.Code),
                IdleAction.SpecialSummon when index < p.SpSummonable.Count => "summon " + Name(p.SpSummonable[index].Code),
                IdleAction.Summon when index < p.Summonable.Count => "Normal Summon " + Name(p.Summonable[index].Code),
                IdleAction.SetMonster when index < p.MonsterSettable.Count => "set " + Name(p.MonsterSettable[index].Code),
                IdleAction.ToBattlePhase => "battle",
                IdleAction.ToEndPhase => "end",
                _ => c.Label,
            };
        }

        /// <summary>The duel so far, then the line's actions at our Main Phase 1 decisions this turn.</summary>
        private sealed class PathFeed
        {
            private readonly IReadOnlyList<byte[]> _responses;
            private readonly List<byte[]> _path;
            private readonly int _me;
            private readonly DuelContext _ctx;
            private int _next, _step, _turn = -1;

            public bool ReplayDone => _next >= _responses.Count;
            public bool PathDone => _step >= _path.Count;
            public bool Diverged { get; private set; }
            /// <summary>Our first Main Phase 1 decision after the whole path was played.</summary>
            public IdlePrompt? NextDecision { get; private set; }

            public PathFeed(IReadOnlyList<byte[]> responses, List<byte[]> path, int me, DuelContext ctx)
            {
                _responses = responses;
                _path = path;
                _me = me;
                _ctx = ctx;
            }

            public byte[]? Next(Prompt prompt, int seat)
            {
                if (_next < _responses.Count) return _responses[_next++];
                if (_turn < 0) _turn = _ctx.Board.Turn;
                bool ourDecision = seat == _me && prompt is IdlePrompt && _ctx.Board.Turn == _turn
                                   && _ctx.Board.TurnPlayer == _me && _ctx.Board.Phase == Phase.Main1;
                if (!ourDecision) return null;
                if (_step < _path.Count)
                {
                    var choice = _path[_step++];
                    var idle = (IdlePrompt)prompt;
                    // The choice must still be on the menu (indexes into the option lists).
                    var value = BitConverter.ToInt32(choice, 0);
                    int index = value >> 16;
                    bool valid = (IdleAction)(value & 0xffff) switch
                    {
                        IdleAction.Activate => index < idle.Activatable.Count,
                        IdleAction.SpecialSummon => index < idle.SpSummonable.Count,
                        IdleAction.Summon => index < idle.Summonable.Count,
                        IdleAction.SetMonster => index < idle.MonsterSettable.Count,
                        IdleAction.SetSpellTrap => index < idle.SpellSettable.Count,
                        IdleAction.ChangePosition => index < idle.Repositionable.Count,
                        IdleAction.ToBattlePhase => idle.CanBattlePhase,
                        IdleAction.ToEndPhase => idle.CanEndPhase,
                        _ => true,
                    };
                    if (!valid) { Diverged = true; return null; }
                    return choice;
                }
                if (NextDecision == null) NextDecision = (IdlePrompt)prompt;
                return null;
            }
        }

        private sealed class PathDuelist : IDuelist
        {
            private readonly PathFeed _feed;
            private readonly IDuelist _policy;
            private readonly int _seat;

            public PathDuelist(PathFeed feed, IDuelist policy, int seat)
            {
                _feed = feed;
                _policy = policy;
                _seat = seat;
            }

            public void OnPhaseChanged() => _policy.OnPhaseChanged();

            public byte[]? Respond(Prompt prompt, int attempt)
            {
                if (attempt == 0)
                {
                    var fed = _feed.Next(prompt, _seat);
                    if (fed != null) return fed;
                    if (_feed.Diverged) return Responses.NoChain();
                }
                return _policy.Respond(prompt, attempt);
            }
        }
    }
}
