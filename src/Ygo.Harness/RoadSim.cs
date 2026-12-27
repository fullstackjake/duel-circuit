using System.Collections.Concurrent;
using System.Diagnostics;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// The Borrowed Road's pilot, shared by `--road-check` (Elo-model duels) and `--road-sim` (real duels): the greedy pilot of
/// tools/road-prototype/road.py `play` driving the real <see cref="RoadPlay"/> API on a scratch profile. It takes the best
/// start offer (highest Elo), the low road at every fork, the strongest of its deck, the beaten deck and the wall after a win
/// (Second Look's choice too), and boons by priority Spare Tire (while under the starting cap) > Rest Stop > Call the Toss
/// (the better side for it), skipping the rest. Draws replay the seat (the engine's rule).
/// </summary>
internal static class RoadPilot
{
    /// <summary>One duel the pilot played: the stop (1-6), its deck, the CPU's, who went first (null: a coin toss), the predicted p, the result.</summary>
    internal sealed class DuelRow
    {
        public int Stop, Winner, Turns;
        public string Me = "", Opp = "";
        public int? First;
        public double P;
        public bool Unfinished;
        public RoadSeatKind Kind;
        public Personality? Opponent;
    }

    /// <summary>One run driven to its end.</summary>
    internal sealed class RunRow
    {
        public bool Cleared, Abandoned;
        public int LastStop, Duels, Miles, Rank;
        public string Poster = "", Offer = "", Champion = "";
        public List<string> Kit = new List<string>();
        public List<string> Seats = new List<string>();      // every seat deck of stops 1-5 (the route's, not only the ones met)
        public List<string> Faced = new List<string>();      // the decks the pilot sat across from
        public List<string> PassedUp = new List<string>();   // the engine's passed-up list when Kit was reached
        public List<DuelRow> Rows = new List<DuelRow>();
        public RoadRoute? Route;
        public string KitCase = "";                          // passed-up, fallback, weakest (see KitRule)
    }

    /// <summary>The Elo model the pool's numbers give (deck-ratings.txt through road.txt): a deck's Elo and the player's p by who goes first.</summary>
    internal sealed class Model
    {
        public readonly Road Road;
        public Model(Road road) { Road = road; }
        public double Elo(string slug) => Road.Deck(slug)?.Elo ?? 1500;

        /// <summary>The player's p with <paramref name="first"/> (0 the player goes first, 1 second, null a coin toss).</summary>
        public double P(string me, string cpu, int? first)
        {
            var a = Road.Deck(me);
            var b = Road.Deck(cpu);
            if (a == null || b == null || first == null) return Road.Predict(me, cpu, TossMode.Random);
            return first == 0 ? TossCall.PlayerFirst(a.Rated, b.Rated, Road.Edge) : TossCall.PlayerSecond(a.Rated, b.Rated, Road.Edge);
        }
    }

    public static string BoonId(Road road, string name, string fallback) =>
        road.Boons.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase))?.Id
        ?? road.Boons.FirstOrDefault(b => b.Id.Contains(fallback, StringComparison.OrdinalIgnoreCase))?.Id ?? fallback;

    public static string BestOffer(Model m, IReadOnlyList<string> offer) => offer.OrderByDescending(m.Elo).ThenBy(x => x, StringComparer.Ordinal).First();

    /// <summary>The greedy swap: the strongest of the pilot's deck and the choices; null keeps.</summary>
    public static string? GreedySwap(Model m, RoadState s, Road road)
    {
        var me = s.Active!.Deck;
        var best = RoadPlay.SwapChoices(s, road).Append(me).OrderByDescending(m.Elo).ThenBy(x => x == me ? 0 : 1).First();
        return best == me ? null : best;
    }

    /// <summary>The boon by priority tire > rest > toss (road.py play), or (null, null) to skip.</summary>
    public static (string? boon, string? target) GreedyBoon(Model m, RoadState s, Road road, int rank)
    {
        var offer = RoadPlay.BoonOffer(s, road);
        var a = s.Active!;
        var rules = road.RulesFor(rank);
        string tire = BoonId(road, "Spare Tire", "tire"), rest = BoonId(road, "Rest Stop", "rest"), toss = BoonId(road, "Call the Toss", "toss");
        if (offer.Contains(tire) && a.Strikes < Math.Max(rules.MaxStrikes, rules.Strikes)) return (tire, null);
        if (offer.Contains(rest) && !a.RestStop) return (rest, null);
        if (offer.Contains(toss)) return (toss, null); // no side named: the engine picks the better side at the duel (road.py's "player" toss)
        return (null, null);
    }

    /// <summary>
    /// Drives the active run on <paramref name="p"/> to its end with the greedy pilot. <paramref name="duel"/> plays one duel and
    /// returns (winner 0 you / 1 them / 2 draw, turns, unfinished). Returns the run's rows.
    /// </summary>
    public static RunRow Drive(Profile p, Road road, Model m, IEnumerable<Personality> roster, int rank,
        Func<DuelRow, (int winner, int turns, bool unfinished)> duel, CardUnlocks? unlocks = null, int maxDuels = 60, bool boons = true)
    {
        var s = p.Road;
        var run = new RunRow { Rank = rank, Route = s.Active?.Route };
        if (s.Active == null) return run;
        var route = s.Active.Route;
        run.Poster = route.PosterId;
        run.Offer = s.Active.Deck;
        foreach (var st in route.Stops.Take(5)) run.Seats.AddRange(st.Seats.Select(x => x.Deck));
        run.Champion = route.Stops.Count > 2 ? route.Stops[2].Seats.FirstOrDefault()?.Deck ?? "" : "";
        int miles0 = s.Miles, guard = 0;
        while (s.Active is RoadProgress a && a.Phase != RoadPhase.Over && guard++ < 1000)
        {
            run.LastStop = a.Stop;
            switch (a.Phase)
            {
                case RoadPhase.Fork:
                {
                    var seats = RoadPlay.Seats(s, road);
                    var kind = seats.Any(x => x.Kind == RoadSeatKind.Low) ? RoadSeatKind.Low : seats[0].Kind;
                    RoadPlay.PickSeat(s, road, kind);
                    break;
                }
                case RoadPhase.Duel:
                {
                    if (run.Duels >= maxDuels)
                    {
                        RoadPlay.Forfeit(p);
                        run.Abandoned = true;
                        break;
                    }
                    var (seat, opp, deck) = RoadPlay.Next(s, road, roster);
                    int? first = RoadPlay.FirstPlayer(s, road);
                    var row = new DuelRow { Stop = a.Stop, Me = a.Deck, Opp = deck, First = first, Kind = seat.Kind, Opponent = opp };
                    row.P = m.P(row.Me, deck, first);
                    if (a.Stop == 6 && run.Kit.Count == 0) { run.Kit.AddRange(a.KitDecks); run.PassedUp.AddRange(a.PassedUp); }
                    RoadPlay.BeginDuel(s);
                    var (winner, turns, unfinished) = duel(row);
                    row.Winner = winner;
                    row.Turns = turns;
                    row.Unfinished = unfinished;
                    run.Rows.Add(row);
                    run.Duels++;
                    if (!run.Faced.Contains(deck)) run.Faced.Add(deck);
                    var r = RoadPlay.RecordDuel(p, road, winner, unlocks);
                    if (r.RunCleared) run.Cleared = true;
                    break;
                }
                case RoadPhase.Swap:
                    RoadPlay.Swap(s, road, GreedySwap(m, s, road));
                    break;
                case RoadPhase.Boon:
                {
                    var (b, t) = boons ? GreedyBoon(m, s, road, rank) : (null, null);
                    RoadPlay.TakeBoon(s, road, b, t);
                    break;
                }
                default:
                    guard = int.MaxValue - 1; // Offer: nothing to drive
                    break;
            }
        }
        run.Miles = s.Miles - miles0;
        return run;
    }
}

/// <summary>
/// `--road-sim --rr N --runs K [--seed S] [--threads T] [--out file]`: the Borrowed Road with real duels. Each run is a scratch
/// in-memory profile (its own collection salt from the seed and the run's number) at Road Rank N, flown by the greedy pilot of
/// road.py `play` (<see cref="RoadPilot"/>) through the real <see cref="RoadPlay"/> API: the pilot is a skill-1.0 bot on the
/// rental with its deck's playbook and the turn planner; each CPU is <see cref="RoadPlay.Next"/>'s opponent as the game runs it
/// (skill 1.0, its playbook, the planner); <see cref="RoadPlay.FirstPlayer"/> decides who goes first when it isn't a coin toss.
/// No turn cap (road duels have none); Yata-Garasu's lock as in every duel. A duel the runner stops unfinished replays the seat
/// like a draw (counted apart), and a run past 60 duels is forfeited (counted). Deterministic for a seed (the runs are
/// independent, so they run in parallel). Prints a line per run and the summary: clear rate, measured win rate per stop and per
/// deck against the predicted p (flagged beyond ±8 points with n ≥ 30), turns, duels past turn 40, unfinished duels, draws.
/// Writes nothing but the optional --out file; safe to run for hours from a copy of the harness.
/// </summary>
public static class RoadSim
{
    public static int Run(string root, string[] args)
    {
        int rank = 0, runs = 50, seed = 1, threads = Environment.ProcessorCount;
        string? outPath = null;
        for (int i = 0; i < args.Length; i++)
            switch (args[i])
            {
                case "--rr": rank = int.Parse(args[++i]); break;
                case "--runs": runs = int.Parse(args[++i]); break;
                case "--seed": seed = int.Parse(args[++i]); break;
                case "--threads": threads = Math.Max(1, int.Parse(args[++i])); break;
                case "--out": outPath = args[++i]; break;
            }
        var log = new List<string>();
        void Say(string line)
        {
            lock (log)
            {
                Console.WriteLine(line);
                log.Add(line);
            }
        }
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts"));
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var road = Road.Load(Path.Combine(root, "campaign"), roster, deckFiles.ContainsKey);
        var model = new RoadPilot.Model(road);
        if (road.Pool.Count == 0 || rank < 0 || rank >= Road.Ranks)
        {
            Console.WriteLine($"No Road to fly ({road.Pool.Count} pool decks, rank {rank}; problems: {string.Join("; ", road.Problems)})");
            return 1;
        }
        // Every deck loaded once, up front (a long run from a copy never reads a deck file the repo changed since).
        var decks = new Dictionary<string, Deck>();
        foreach (var d in road.Pool)
            if (deckFiles.TryGetValue(d.Slug, out var f)) { var deck = Deck.LoadYdk(f); deck.Name = d.Slug; decks[d.Slug] = deck; }
        Say($"--road-sim: RR{rank}, {runs} runs, seed {seed}, {threads} threads; {road.Pool.Count} pool decks, {decks.Count} loaded; problems: {road.Problems.Count}");
        var timer = Stopwatch.StartNew();
        var results = new RoadPilot.RunRow?[runs];
        int done = 0;
        Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = threads }, r =>
        {
            uint salt = Hash.Mix((uint)seed, 0x5131u, (uint)r);
            var p = new Profile { Exp = 50_000_000, LibraryOpen = true };
            p.Collection.Salt = salt;
            p.Earn(Ledger.Debug, 100_000);
            p.Road.MaxRank = rank;
            var preview = RoadPlay.Preview(p, road, rank);
            if (RoadPlay.Start(p, road, rank, RoadPilot.BestOffer(model, preview.StartOffer)) == null)
            {
                Say($"run {r + 1}: could not start ({RoadPlay.Blocked(p, road, rank)})");
                return;
            }
            int duelNo = 0;
            var row = RoadPilot.Drive(p, road, model, roster, rank, d =>
            {
                int gameSeed = (int)(Hash.Mix(salt, 0xD0E1u, (uint)duelNo++) & 0x7fffffff);
                int first = d.First ?? (int)(Hash.Mix((uint)gameSeed, 0x7055u) & 1); // null: an ordinary coin toss
                return Duel(cards, scripts, gameSeed, first, decks[d.Me], d.Opponent!, decks[d.Opp]);
            });
            results[r] = row;
            int n = Interlocked.Increment(ref done);
            Say($"run {r + 1,4}/{runs} ({n} done, {timer.Elapsed:hh\\:mm\\:ss}): {(row.Cleared ? "CLEARED" : row.Abandoned ? "abandoned" : $"out at stop {row.LastStop}")} "
                + $"on {row.Offer}, {row.Duels} duels, {row.Miles} Miles, poster {row.Poster}, Kit {string.Join("+", row.Kit)}");
        });
        var all = results.Where(x => x != null).Select(x => x!).ToList();
        var rows = all.SelectMany(x => x.Rows).ToList();
        Say("");
        Say($"RR{rank}: {all.Count(x => x.Cleared)} of {all.Count} runs cleared = {Pct(all.Count(x => x.Cleared), all.Count)} "
            + $"(± {100 * Math.Sqrt(Rate(all.Count(x => x.Cleared), all.Count) * (1 - Rate(all.Count(x => x.Cleared), all.Count)) / Math.Max(1, all.Count)):0.0}); "
            + $"{all.Count(x => x.Abandoned)} abandoned; {timer.Elapsed:hh\\:mm\\:ss}");
        var decided = rows.Where(x => x.Winner is 0 or 1).ToList();
        Say($"duels {rows.Count}: mean turns {(rows.Count > 0 ? rows.Average(x => x.Turns) : 0):0.0}, past turn 40 {rows.Count(x => x.Turns > 40)}, "
            + $"unfinished {rows.Count(x => x.Unfinished)}, draws {rows.Count(x => x.Winner == 2 && !x.Unfinished)}");
        Say("per stop (decided duels): measured win rate against the mean predicted p");
        int flags = 0;
        for (int stop = 1; stop <= 6; stop++)
        {
            var at = decided.Where(x => x.Stop == stop).ToList();
            if (at.Count == 0) { Say($"  S{stop}: no duels"); continue; }
            double won = Rate(at.Count(x => x.Winner == 0), at.Count), pred = at.Average(x => x.P);
            bool flag = Math.Abs(won - pred) > 0.08 && at.Count >= 30;
            if (flag) flags++;
            Say($"  S{stop}: won {won:P1} of {at.Count}, predicted {pred:P1} ({100 * (won - pred):+0.0;-0.0}){(flag ? "  FLAG" : "")}"
                + $"  [toss: player first {at.Count(x => x.First == 0)}, second {at.Count(x => x.First == 1)}, coin {at.Count(x => x.First == null)}]");
        }
        foreach (var (label, key) in new (string, Func<RoadPilot.DuelRow, string>)[] { ("as pilot", x => x.Me), ("as opponent", x => x.Opp) })
        {
            Say($"per deck {label} (decided duels; the pilot's win rate):");
            foreach (var g in decided.GroupBy(key).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                double won = Rate(g.Count(x => x.Winner == 0), g.Count()), pred = g.Average(x => x.P);
                bool flag = Math.Abs(won - pred) > 0.08 && g.Count() >= 30;
                if (flag) flags++;
                Say($"  {g.Key,-28} {g.Count(),4}  won {won,6:P1}  predicted {pred,6:P1}  ({100 * (won - pred):+0.0;-0.0}){(flag ? "  FLAG" : "")}  mean turns {g.Average(x => x.Turns):0.0}");
            }
        }
        Say($"{flags} flags (beyond ±8 points with n ≥ 30).");
        if (outPath != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, string.Join("\n", log) + "\n");
        }
        return 0;
    }

    private static double Rate(int n, int of) => of == 0 ? 0 : n / (double)of;
    private static string Pct(int n, int of) => $"{100 * Rate(n, of):0.0}%";

    /// <summary>One road duel: the pilot (seat 0, a skill-1.0 bot with the rental's playbook and the planner) against the CPU as the game makes it.</summary>
    private static (int winner, int turns, bool unfinished) Duel(ICardDataProvider cards, IScriptProvider scripts, int gameSeed, int first, Deck mine, Personality them, Deck theirs)
    {
        them = them.AtFullStrength(); // RoadPlay's copy is at Road.Skill (full strength) already: the one seating rule, as everywhere
        try
        {
            var recipe = new DuelRecipe
            {
                Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)gameSeed, FirstPlayer = first }, Deck0 = mine.Clone(), Deck1 = theirs.Clone(),
            };
            using var duel = recipe.Create();
            var context = new DuelContext(duel, cards);
            var answers = new ResponseLog();
            var pilot = new Personality { Id = "pilot", Name = "Pilot", Skill = Road.Skill };
            var yours = new SmartDuelist(pilot.Name, gameSeed * 4, context, personality: pilot, playbook: Playbooks.ForDeck(mine),
                planner: new TurnPlanner(recipe, answers, pilot, () => Playbooks.ForDeck(mine)));
            IDuelist cpu = them.PlansAhead
                ? new SmartDuelist(them.Name, gameSeed * 4 + 1, context, personality: them, playbook: Playbooks.ForDeck(theirs),
                    planner: new TurnPlanner(recipe, answers, them, () => Playbooks.ForDeck(theirs)))
                : new SmartDuelist(them.Name, gameSeed * 4 + 1, context, personality: them, playbook: them.KnowsDeck ? Playbooks.ForDeck(theirs) : null);
            var runner = new DuelRunner(duel, yours, cpu, answers);
            runner.MessageReceived += context.Observe;
            YataLock.Attach(runner, duel);
            var result = runner.Run(20000);
            bool unfinished = result.Winner is not (0 or 1 or 2);
            return (unfinished ? 2 : result.Winner, result.Turns, unfinished);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  duel error (seed {gameSeed}, {mine.Name} vs {theirs.Name}): {ex.GetType().Name}: {ex.Message}");
            return (2, 0, true);
        }
    }
}
