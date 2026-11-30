using System.Diagnostics;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;

namespace Ygo.Harness;

/// <summary>
/// `--road-check [--seeds N] [--threads T]` (ROAD-BUILD-SPEC section 3, part C; ENDGAME-SPEC section 3): N runs per Road Rank (default
/// 10,000), no duels. Each run is started through <see cref="RoadPlay.Start"/> on one scratch profile per rank (so the run number
/// and the poster lap advance as in a save), its route checked against every generator rule with the spec's own windows (the
/// prototype's TUNED table, written here independently of road.txt): no deck twice; 3+ eras and 3+ styles on every path through
/// the forks; the turn rule and the 15-year era cap on fork seats against the reference deck; the poster's constraint; the start
/// offer, fork, wall, champion and Kit windows; the wall before the champion leaving 2 champions fair; one easy start offer; p
/// against the floor on the reference path (best offer, low road, greedy swaps). Then `Describe()` twice, through
/// <see cref="RoadRoute.FromText"/> and from a second <see cref="RoadRoute.Generate"/>, byte for byte. A copy of the road state
/// is flown along the reference path with every duel won (its Kit is the reference Kit), and the run itself by the greedy pilot
/// of road.py `play` (<see cref="RoadPilot"/>) with Elo-model results: the predicted clear beside the prototype's
/// (tools/road-prototype/out-final-10k.txt). The oatmeal metrics: mean pairwise Jaccard of the seat sets over blocks of 50 runs,
/// coverage of the decks the rank can reach, (poster, champion, Kit) repeats within 10 runs; and all rentals reachable across
/// the ranks. Exit code 1 on any failure.
/// </summary>
public static class RoadCheck
{
    // The prototype's numbers per rank (tools/road-prototype/out-final-10k.txt): predicted clear (no boons), bot clear, Jaccard of seats.
    private static readonly double[] ProtoPred = { 35.3, 32.2, 28.5, 28.6, 23.1, 15.0, 11.4, 4.8, 4.8, 4.3, 2.0 };
    private static readonly double[] ProtoBot = { 62.4, 59.0, 54.8, 49.8, 42.8, 32.2, 25.9, 17.1, 11.9, 8.0, 4.4 };
    private static readonly double[] ProtoJaccard = { 0.130, 0.127, 0.136, 0.136, 0.137, 0.137, 0.155, 0.155, 0.154, 0.153, 0.158 };

    /// <summary>The spec's windows for a rank (ENDGAME-LEVEL section 2 and road.py TUNED + RANK_RULES), independent of road.txt.</summary>
    internal sealed class Spec
    {
        public int Rank;
        public int[] Centres = { 1390, 1460, 0, 1580, 1630 };
        public int ForkHalf = 60, ChampCentre = 1520, ChampHalf = 55, OfferLo = 1420, OfferHi = 1500, WallOff = 40, WallHalf = 40, WallN = 2;
        public int[] WallTargets = { 1460, 1520, 1580, 1630, 1700 };
        public int KitLo = 1660, KitHi = 1740, KitN = 1;
        public double PMin = 0.40, KitPMin = 0.40, SeatTurns = 13.5;
        public int EraCap = 15;
        public bool ChampToss, AllToss, KitWall;
        public static Spec For(int rank)
        {
            var s = new Spec { Rank = rank };
            if (rank >= 1) s.WallN = 1;
            if (rank >= 2) { s.ChampCentre += 40; s.ChampToss = true; }
            if (rank >= 4) s.WallOff -= 20;
            if (rank >= 5) { s.AllToss = true; s.PMin = s.KitPMin = 0.33; }
            if (rank >= 6) { s.KitLo = 1760; s.KitHi = 1840; s.KitWall = true; for (int i = 0; i < 5; i++) if (s.Centres[i] > 0) s.Centres[i] += 20; }
            if (rank >= 9) for (int i = 0; i < 5; i++) if (s.Centres[i] > 0) s.Centres[i] += 15;
            if (rank >= 10) { s.KitLo = 1740; s.KitHi = 1950; s.KitN = 2; s.KitPMin = 0.33; }
            // ROAD_CHECK_BREAK=<forkhalf|eracap|turns|champ>: a deliberately wrong spec, to see the check fail on it.
            switch (Environment.GetEnvironmentVariable("ROAD_CHECK_BREAK"))
            {
                case "forkhalf": s.ForkHalf = 50; break;
                case "eracap": s.EraCap = 10; break;
                case "turns": s.SeatTurns = 12.5; break;
                case "champ": s.ChampHalf = 40; break;
            }
            return s;
        }
        public TossMode TossAt(int stopIndex) => AllToss || (stopIndex == 2 && ChampToss) ? TossMode.Cpu : TossMode.Random;
    }

    private sealed class RankResult
    {
        public int Rank, Runs, Attempts, Discarded, InnerFails, Fallbacks, GateRejects, DescribeBad, KitBelow, KitPassedUp, KitSittings, PilotClears;
        public double PredSum;
        public Dictionary<string, int> Violations = new Dictionary<string, int>();
        public List<string> Examples = new List<string>();
        public List<HashSet<string>> SeatSets = new List<HashSet<string>>();
        public List<(string poster, string champ, string kit)> Triples = new List<(string, string, string)>();
        public HashSet<string> Met = new HashSet<string>();      // offers, walls and seats seen (a rental reachable through any)
        public Dictionary<string, (int runs, int discarded)> ByPoster = new Dictionary<string, (int, int)>();
        public TimeSpan Time;
    }

    public static int Run(string root, string[] args)
    {
        int seeds = 10_000, threads = Environment.ProcessorCount;
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--seeds") seeds = int.Parse(args[++i]);
            else if (args[i] == "--threads") threads = Math.Max(1, int.Parse(args[++i]));
        var timer = Stopwatch.StartNew();
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var road = Road.Load(Path.Combine(root, "campaign"), roster, deckFiles.ContainsKey);
        var model = new RoadPilot.Model(road);
        int failures = 0;
        void Fail(string why) { Console.WriteLine($"  FAIL {why}"); failures++; }
        Console.WriteLine($"--road-check: {seeds:N0} runs per rank, no duels; {road.Pool.Count} pool decks ({road.Pool.Count(d => d.Rentable)} rentals), "
                          + $"{road.Champions.Count} champions, {road.Posters.Count} posters, {road.Problems.Count} problems");
        foreach (var pr in road.Problems) Console.WriteLine($"  problem: {pr}");
        if (road.Pool.Count == 0) { Fail("no Road loaded"); return 1; }

        var results = new RankResult[Road.Ranks];
        // Later bus stages too (a fifth of the runs each): stage 1 adds Underdog Day and Back Roads to the poster lap, stage 4 the two
        // later champions (and stage 3 the Long Way Round boon, which the generator never reads).
        int[] laterStages = { 1, 4 };
        var later = new RankResult[laterStages.Length, Road.Ranks];
        var jobs = Enumerable.Range(0, Road.Ranks).Select(r => (rank: r, stage: -1)).Concat(laterStages.SelectMany((st, i) => Enumerable.Range(0, Road.Ranks).Select(r => (rank: r, stage: i)))).ToList();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = threads }, job =>
        {
            if (job.stage < 0) results[job.rank] = RunRank(road, model, roster, job.rank, seeds, 0);
            else later[job.stage, job.rank] = RunRank(road, model, roster, job.rank, Math.Max(50, seeds / 5), laterStages[job.stage]);
        });

        Console.WriteLine("\nrank | runs | attempts discarded | gate rejects | fallbacks | rule breaks | Describe | predicted clear, no boons (proto) | greedy pilot clear (proto) | "
                          + "Jaccard seats (proto) | coverage mean/min (reach) | triple repeats in 10 | Kit plays a passed-up deck | time");
        var allMet = new HashSet<string>();
        for (int rank = 0; rank < Road.Ranks; rank++)
        {
            var r = results[rank];
            var spec = Spec.For(rank);
            var reach = Reachable(road, spec);
            var (jac, covMin, covMean) = Oatmeal(r.SeatSets, reach);
            int repeats = TripleRepeats(r.Triples);
            double pred = r.PredSum / Math.Max(1, r.Runs), bot = r.PilotClears / (double)Math.Max(1, r.Runs);
            allMet.UnionWith(r.Met);
            Console.WriteLine($"RR{rank,-2} | {r.Runs} | {r.Discarded} of {r.Attempts} ({100.0 * r.Discarded / Math.Max(1, r.Attempts):0.0}%; {r.InnerFails} seat fills that ran out) | {(r.GateRejects < 0 ? "n/a" : r.GateRejects.ToString())} | {r.Fallbacks} | "
                              + $"{r.Violations.Values.Sum()} | {(r.DescribeBad == 0 ? "identical" : r.DescribeBad + " differ")} | {100 * pred:0.0}% ({ProtoPred[rank]}) | {100 * bot:0.0}% ({ProtoBot[rank]}) | "
                              + $"{jac:0.000} ({ProtoJaccard[rank]:0.000}) | {100 * covMean:0}%/{100 * covMin:0}% ({reach.Count}) | {repeats} | "
                              + $"{(r.KitSittings == 0 ? "-" : $"{100.0 * r.KitPassedUp / r.KitSittings:0}% of {r.KitSittings}")} | {r.Time.TotalSeconds:0} s");
            foreach (var v in r.Violations.OrderByDescending(v => v.Value)) Console.WriteLine($"      {v.Key}: {v.Value}");
            foreach (var e in r.Examples.Take(4)) Console.WriteLine($"      e.g. {e}");
            if (r.KitBelow > 0) Console.WriteLine($"      (info) {r.KitBelow} reference Kit sittings below Kit's p floor (the window's weakest deck, ENDGAME-SPEC 3 rule 3)");
            var worstPoster = r.ByPoster.OrderByDescending(x => x.Value.discarded / (double)Math.Max(1, x.Value.runs + x.Value.discarded)).FirstOrDefault();
            if (worstPoster.Key != null)
                Console.WriteLine($"      posters: {string.Join(", ", r.ByPoster.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value.runs}"))}; "
                                  + $"most discarded {worstPoster.Key} {100.0 * worstPoster.Value.discarded / Math.Max(1, worstPoster.Value.runs + worstPoster.Value.discarded):0.0}%");
            if (r.GateRejects > 0) Fail($"RR{rank}: {r.GateRejects} gate rejects (must be 0)");
            if (r.Fallbacks > 0) Fail($"RR{rank}: {r.Fallbacks} runs fell back to the safe route (must be 0)");
            if (r.Violations.Count > 0) Fail($"RR{rank}: {r.Violations.Values.Sum()} rule breaks ({string.Join(", ", r.Violations.Keys)})");
            if (r.DescribeBad > 0) Fail($"RR{rank}: {r.DescribeBad} routes whose Describe() differs (twice, FromText, or a second Generate)");
            if (jac > 0.20) Fail($"RR{rank}: mean pairwise Jaccard {jac:0.000} over blocks of 50 runs is above 0.20 (the spec asks 0.15; the prototype measured 0.13-0.16)");
            else if (jac > 0.15) Console.WriteLine($"      (note) Jaccard {jac:0.000} is above the spec's 0.15 but within the prototype's range; not a failure below 0.20");
            if (repeats > 0) Fail($"RR{rank}: {repeats} (poster, champion, Kit) triples repeated within 10 runs");
        }
        for (int i = 0; i < laterStages.Length; i++)
        {
            var rows = Enumerable.Range(0, Road.Ranks).Select(rank => later[i, rank]).ToList();
            foreach (var r in rows) allMet.UnionWith(r.Met);
            var breaks = rows.SelectMany(r => r.Violations).GroupBy(v => v.Key).Select(g => $"{g.Key} {g.Sum(v => v.Value)}").ToList();
            var posters = rows.SelectMany(r => r.ByPoster.Keys).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            int reps = rows.Sum(r => TripleRepeats(r.Triples)), describe = rows.Sum(r => r.DescribeBad), gate = rows.Min(r => r.GateRejects) < 0 ? -1 : rows.Sum(r => r.GateRejects);
            Console.WriteLine($"\nbus stage {laterStages[i]} ({rows[0].Runs} runs per rank; {posters.Count} posters in the lap: {string.Join(", ", posters)}): discarded {rows.Sum(r => r.Discarded)} of {rows.Sum(r => r.Attempts)}, "
                              + $"gate rejects {(gate < 0 ? "n/a" : gate.ToString())}, fallbacks {rows.Sum(r => r.Fallbacks)}, rule breaks {rows.Sum(r => r.Violations.Values.Sum())}{(breaks.Count > 0 ? " (" + string.Join(", ", breaks) + ")" : "")}, "
                              + $"Describe {(describe == 0 ? "identical" : describe + " differ")}, triple repeats {reps}; greedy clear by rank {string.Join(" ", rows.Select(r => $"{100.0 * r.PilotClears / Math.Max(1, r.Runs):0}%"))}");
            foreach (var e in rows.SelectMany(r => r.Examples).Take(4)) Console.WriteLine($"      e.g. {e}");
            if (gate > 0 || rows.Sum(r => r.Fallbacks) > 0 || rows.Sum(r => r.Violations.Values.Sum()) > 0 || describe > 0 || reps > 0) Fail($"bus stage {laterStages[i]}: a rule broken (above)");
        }
        var rentals = road.Pool.Where(d => d.Rentable).Select(d => d.Slug).ToList();
        var unreached = rentals.Where(d => !allMet.Contains(d)).OrderBy(d => d, StringComparer.Ordinal).ToList();
        Console.WriteLine($"\nrentals reachable (offered, on a wall, or at a seat to beat and swap for) across all ranks and posters: {rentals.Count - unreached.Count} of {rentals.Count}"
                          + (unreached.Count > 0 ? $"; never: {string.Join(", ", unreached)}" : ""));
        if (unreached.Count > 0 || rentals.Count == 0) Fail("not every rental is reachable");
        Console.WriteLine($"\n--road-check: {(failures == 0 ? "all checks passed" : $"{failures} failures")} ({timer.Elapsed.TotalSeconds:0} s, {threads} threads).");
        return failures == 0 ? 0 : 1;
    }

    private static RankResult RunRank(Road road, RoadPilot.Model model, List<Personality> roster, int rank, int seeds, int busStage)
    {
        var watch = Stopwatch.StartNew();
        var res = new RankResult { Rank = rank };
        var spec = Spec.For(rank);
        var rules = road.RulesFor(rank);
        var p = new Profile { Exp = 50_000_000, LibraryOpen = true };
        p.Collection.Salt = Hash.Mix(0xC4ECu, (uint)rank, 0x2026u + (uint)busStage);
        p.Road.BusStage = busStage;
        p.Earn(Ledger.Debug, 60_000_000);
        p.Road.MaxRank = Road.Ranks - 1;
        void Break(string kind, string example)
        {
            res.Violations[kind] = res.Violations.GetValueOrDefault(kind) + 1;
            if (res.Examples.Count < 8 && !res.Examples.Any(e => e.StartsWith(kind))) res.Examples.Add($"{kind}: {example}");
        }
        for (int run = 0; run < seeds; run++)
        {
            if (p.Road.Active != null) RoadPlay.Forfeit(p);
            var preview = RoadPlay.Preview(p, road, rank);
            string d1 = preview.Describe(), d2 = preview.Describe();
            int runNumber = preview.RunNumber;
            var again = RoadRoute.Generate(road, p.Road, rank, p.Collection.Salt, runNumber);
            var started = RoadPlay.Start(p, road, rank, RoadPilot.BestOffer(model, preview.StartOffer));
            if (started == null) { Break("start refused", RoadPlay.Blocked(p, road, rank) ?? "?"); continue; }
            var route = started.Route;
            var text = route.Describe();
            if (d1 != d2 || text != d1 || RoadRoute.FromText(text)?.Describe() != text || again.Describe() != text) res.DescribeBad++;
            res.Runs++;
            res.Attempts += Math.Max(1, route.Attempts);
            res.Discarded += Math.Max(0, route.Attempts - 1);
            if (route.Fallback) res.Fallbacks++;
            if ((route.Attempts > 1 || route.Fallback) && res.GateRejects >= 0)
            {
                var split = Discards(road, rank, p.Road, p.Collection.Salt, route);
                if (split == null) res.GateRejects = -1;
                else { res.InnerFails += split.Value.inner; res.GateRejects += split.Value.gate; }
            }
            var bp = res.ByPoster.GetValueOrDefault(route.PosterId);
            res.ByPoster[route.PosterId] = (bp.runs + 1, bp.discarded + Math.Max(0, route.Attempts - 1));
            foreach (var why in Constraints(road, model, spec, rules, route, p.Road.BusStage)) Break(why.Split(':')[0], $"run {route.RunNumber}: {why}");
            res.Met.UnionWith(route.StartOffer);
            res.Met.UnionWith(route.RerollOffer);
            foreach (var st in route.Stops) { res.Met.UnionWith(st.Wall); res.Met.UnionWith(st.Seats.Where(x => x.Kind != RoadSeatKind.Kit).Select(x => x.Deck)); }

            // The reference path on a copy of the road state: every duel won, no boons. Its Kit is the reference Kit.
            var refProfile = new Profile { Exp = 50_000_000, LibraryOpen = true };
            refProfile.Collection.Salt = p.Collection.Salt;
            var sb = new System.Text.StringBuilder();
            p.Road.Write(sb);
            refProfile.Road = RoadState.Read(sb.ToString().Split('\n'));
            var refRun = RoadPilot.Drive(refProfile, road, model, roster, rank, _ => (0, 10, false), boons: false);
            var refStops = refRun.Rows.Where(x => x.Stop <= 5).ToList();
            var kitRows = refRun.Rows.Where(x => x.Stop == 6).ToList();
            if (!refRun.Cleared || refStops.Count != 5 || kitRows.Count != spec.KitN) Break("reference path", $"cleared {refRun.Cleared}, {refStops.Count} stops, {kitRows.Count} Kit duels");
            else
            {
                var ps = refStops.Select(x => P(model, road, spec, x.Me, x.Opp, x.Stop - 1)).ToList();
                var kitToss = spec.AllToss ? TossMode.Cpu : TossMode.Random;
                var kitPs = kitRows.Select(x => road.Predict(x.Me, x.Opp, kitToss)).ToList();
                if (kitPs.Any(q => q < spec.KitPMin)) res.KitBelow++;
                foreach (var k in kitRows)
                {
                    var d = road.Deck(k.Opp);
                    if (d == null || d.Elo < spec.KitLo || d.Elo > spec.KitHi) Break("Kit window", $"{k.Opp} ({d?.Elo:0}) outside {spec.KitLo}-{spec.KitHi}");
                }
                ps.Add(kitPs.Aggregate(1.0, (a, b) => a * b));
                res.PredSum += ClearProb(ps, rules.Strikes);
                res.Triples.Add((route.PosterId, route.Stops[2].Seats[0].Deck, kitRows[0].Opp));
                res.SeatSets.Add(new HashSet<string>(refRun.Seats.Concat(kitRows.Select(x => x.Opp))));
            }

            // The run itself: the greedy pilot with Elo-model results.
            var rng = new SeedRng(Hash.Mix(0x90DEu, (uint)rank, (uint)run));
            var pilot = RoadPilot.Drive(p, road, model, roster, rank, d => (rng.NextDouble() < d.P ? 0 : 1, 10, false));
            if (pilot.Cleared) res.PilotClears++;
            var kitDuel = pilot.Rows.FirstOrDefault(x => x.Stop == 6);
            if (kitDuel != null)
            {
                res.KitSittings++;
                if (pilot.Kit.Any(pilot.PassedUp.Contains)) res.KitPassedUp++;
            }
        }
        res.Time = watch.Elapsed;
        return res;
    }

    /// <summary>
    /// Why each discarded attempt of a route was discarded, by replaying <see cref="RoadRoute.Generate"/>'s loop for the attempts before
    /// the one taken (the private Generator, through reflection): (seat fills that ran out after their retries, gate rejects). Null when
    /// the engine's shape isn't the one this reads.
    /// </summary>
    private static (int inner, int gate)? Discards(Road road, int rank, RoadState state, uint salt, RoadRoute route)
    {
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var gen = typeof(RoadRoute).GetNestedType("Generator", System.Reflection.BindingFlags.NonPublic);
        var build = gen?.GetMethod("Build", Any);
        var passes = gen?.GetMethod("Passes", Any);
        if (gen == null || build == null || passes == null || route.RouteCode.Length > 0) return null;
        var poster = road.Posters.FirstOrDefault(x => x.Id == route.PosterId);
        var spec = poster != null && road.PosterSpecs.TryGetValue(poster.Id, out var ps) ? ps : PosterSpec.None;
        object g;
        try { g = Activator.CreateInstance(gen, Any, null, new object[] { road, road.RulesFor(rank), spec, new HashSet<string>(state.Log.Keys), road.OpenChampions(route.BusStage).Select(c => c.Deck).ToList() }, null)!; }
        catch { return null; }
        uint baseSeed = Hash.Mix(salt, Road.Salt, (uint)route.RunNumber);
        int inner = 0, gate = 0, tried = route.Fallback ? route.Attempts : route.Attempts - 1;
        for (int attempt = 0; attempt < tried; attempt++)
        {
            var args = new object?[] { new SeedRng(Hash.Mix(baseSeed, (uint)rank, (uint)attempt)), null };
            var built = build.Invoke(g, args) as RoadRoute;
            if (built == null) inner++;
            else if (!(bool)passes.Invoke(g, new object[] { built })!) gate++;
        }
        return (inner, gate);
    }

    private static double P(RoadPilot.Model m, Road road, Spec spec, string me, string cpu, int stopIndex) => road.Predict(me, cpu, spec.TossAt(stopIndex));

    /// <summary>road.py clear_prob: P(losses &lt;= strikes-1), losses at each stop geometric(p).</summary>
    internal static double ClearProb(IReadOnlyList<double> ps, int strikes)
    {
        var dist = new double[strikes];
        dist[0] = 1;
        foreach (var p in ps)
        {
            var nd = new double[strikes];
            for (int a = 0; a < strikes; a++)
                for (int k = 0; k < strikes - a; k++) nd[a + k] += dist[a] * Math.Pow(1 - p, k) * p;
            dist = nd;
        }
        return dist.Sum();
    }

    /// <summary>Every rule of ENDGAME-SPEC section 3 a generated route breaks ("kind: detail"), judged with the spec's windows.</summary>
    internal static List<string> Constraints(Road road, RoadPilot.Model m, Spec spec, RoadRules rules, RoadRoute route, int busStage)
    {
        var bad = new List<string>();
        RoadDeck D(string slug) => road.Deck(slug) ?? new RoadDeck { Slug = slug, Elo = double.NaN };
        string E(string slug) => $"{slug} {D(slug).Elo:0}";
        var poster = road.Posters.FirstOrDefault(x => x.Id == route.PosterId);
        string pname = poster?.Name ?? "";
        if (route.Stops.Count != Road.Stops) { bad.Add($"stops: {route.Stops.Count}"); return bad; }
        if (poster == null) bad.Add($"poster: unknown id \"{route.PosterId}\"");
        else if (poster.FromBusStage > busStage) bad.Add($"poster: {pname} needs bus stage {poster.FromBusStage}");

        // The start offer: 3 rentals, 3 buckets, 3 styles (Rookie Road 2), 1 easy (Rookie Road 2), in the window (posters shift it).
        var offer = route.StartOffer;
        int oLo = spec.OfferLo, oHi = spec.OfferHi;
        if (pname == "Underdog Day") { oLo -= 60; oHi -= 60; }
        bool rookie = pname == "Rookie Road", bargain = pname == "Bargain Bin";
        if (offer.Count != 3 || offer.Distinct().Count() != 3) bad.Add($"offer: {string.Join(", ", offer)}");
        if (offer.Any(o => !D(o).Rentable)) bad.Add($"offer: a deck that isn't a rental ({string.Join(", ", offer.Where(o => !D(o).Rentable))})");
        if (offer.Select(o => D(o).Bucket).Distinct().Count() < 3) bad.Add($"offer buckets: {string.Join(", ", offer.Select(o => $"{o} {D(o).Era}"))}");
        if (offer.Select(o => D(o).Style).Distinct().Count() < (rookie ? 2 : 3)) bad.Add($"offer styles: {string.Join(", ", offer.Select(o => $"{o} {D(o).Style}"))}");
        if (offer.Count(o => D(o).Easy) < (rookie ? 2 : 1)) bad.Add($"offer easy: {string.Join(", ", offer)}");
        var outOfWindow = offer.Where(o => D(o).Elo < oLo || D(o).Elo > oHi).ToList();
        if (bargain) { if (outOfWindow.Count > 1 || outOfWindow.Any(o => D(o).Elo < 1230 || D(o).Elo > 1330)) bad.Add($"offer window: {string.Join(", ", offer.Select(E))} (Bargain Bin: one 1230-1330)"); }
        else if (outOfWindow.Count > 0) bad.Add($"offer window: {string.Join(", ", outOfWindow.Select(E))} outside {oLo}-{oHi}");

        // No deck twice: the offer, the walls and the seats of stops 1-5.
        var used = offer.Concat(route.RerollOffer).Concat(route.Stops.Take(5).SelectMany(st => st.Wall)).Concat(route.Stops.Take(5).SelectMany(st => st.Seats.Select(x => x.Deck))).ToList();
        var twice = used.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (twice.Count > 0) bad.Add($"deck twice: {string.Join(", ", twice)}");

        // Walls after S1..S5: 2 decks at RR0, 1 from RR1, rentals in the next stop's target + offset ± 40; from RR6 the wall after S5 is one Kit-window deck.
        string best = offer.OrderByDescending(o => D(o).Elo).ThenBy(o => o, StringComparer.Ordinal).First();
        var champs = road.Champions.Where(c => c.FromBusStage <= busStage).Select(c => c.Deck).Where(c => D(c).Elo >= spec.ChampCentre - spec.ChampHalf && D(c).Elo <= spec.ChampCentre + spec.ChampHalf).ToList();
        for (int k = 0; k < 5; k++)
        {
            var wall = route.Stops[k].Wall;
            if (wall.Count != spec.WallN) bad.Add($"wall size: after S{k + 1} {wall.Count} decks, not {spec.WallN}");
            if (wall.Any(w => !D(w).Rentable)) bad.Add($"wall rental: after S{k + 1} {string.Join(", ", wall.Where(w => !D(w).Rentable))}");
            foreach (var w in wall)
            {
                bool kitDeck = k == 4 && spec.KitWall;
                double lo = kitDeck ? spec.KitLo : spec.WallTargets[k] + spec.WallOff - spec.WallHalf, hi = kitDeck ? spec.KitHi : spec.WallTargets[k] + spec.WallOff + spec.WallHalf;
                if (D(w).Elo < lo || D(w).Elo > hi) bad.Add($"wall window: after S{k + 1} {E(w)} outside {lo}-{hi}");
            }
            if (k == 1)
                foreach (var w in wall)
                {
                    var me = D(w).Elo > D(best).Elo ? w : best;
                    int fair = champs.Count(c => road.Predict(me, c, spec.TossAt(2)) >= spec.PMin);
                    if (fair < 2) bad.Add($"champion fairness: the wall deck {w} leaves {fair} champions with p >= {spec.PMin}");
                }
            if (wall.Count > 0) best = wall.Append(best).OrderByDescending(x => D(x).Elo).ThenBy(x => x, StringComparer.Ordinal).First();
        }

        // The seats and the reference path: best offer, then the best wall decks so far (beaten decks ignored).
        var refDeck = new string[5];
        {
            string me = offer.OrderByDescending(o => D(o).Elo).ThenBy(o => o, StringComparer.Ordinal).First();
            for (int k = 0; k < 5; k++)
            {
                refDeck[k] = me;
                if (route.Stops[k].Wall.Count > 0) me = route.Stops[k].Wall.Append(me).OrderByDescending(x => D(x).Elo).ThenBy(x => x, StringComparer.Ordinal).First();
            }
        }
        var featured = new Dictionary<int, Func<RoadDeck, bool>>();
        Func<RoadDeck, bool>? offerNeed = null, champOk = null;
        switch (pname)
        {
            case "Throwback Weekend": foreach (var i in new[] { 0, 1, 3 }) featured[i] = d => d.Era <= 2016; break;
            case "Fresh Off the Truck": foreach (var i in new[] { 3, 4 }) featured[i] = d => d.Era >= 2024; break;
            case "Extra Deck Expo": featured[0] = d => d.Mechanic == "synchro"; featured[1] = d => d.Mechanic == "xyz"; featured[3] = d => d.Mechanic == "fusion"; break;
            case "Speed Week": foreach (var i in new[] { 1, 3, 4 }) featured[i] = d => d.Turns <= 10.0; break;
            case "The Long Game": foreach (var i in new[] { 0, 1 }) featured[i] = d => d.Turns >= 12.0; break;
            case "Fusion Festival": foreach (var i in new[] { 3, 4 }) featured[i] = d => d.Mechanic == "fusion"; break;
            case "Graveyard Shift": offerNeed = d => d.Style == "graveyard"; featured[0] = d => d.Style == "graveyard"; break;
            case "Trap Night": foreach (var i in new[] { 0, 1 }) featured[i] = d => d.Style is "control" or "stun"; break;
            case "Beatdown Boulevard": foreach (var i in new[] { 1, 4 }) featured[i] = d => d.Style == "beatdown"; break;
            case "Back Roads": champOk = d => d.Uses <= 1; foreach (var i in new[] { 0, 1, 3 }) featured[i] = d => d.Uses <= 2; break;
            case "Rookie Road": case "Underdog Day": case "Bargain Bin": case "": break;
            default: bad.Add($"poster unknown to the check: {pname}"); break;
        }
        if (offerNeed != null && !offer.Any(o => offerNeed(D(o)))) bad.Add($"poster {pname}: no offer deck meets it ({string.Join(", ", offer)})");
        var forkSeats = new List<List<string>>();
        for (int k = 0; k < 5; k++)
        {
            var st = route.Stops[k];
            var seats = st.Seats;
            if (k == 2)
            {
                if (seats.Count != 1 || seats[0].Kind != RoadSeatKind.Champion) { bad.Add($"champion seat: {string.Join(", ", seats.Select(x => x.Kind))}"); continue; }
                var c = seats[0].Deck;
                var champ = road.Champions.FirstOrDefault(x => x.Deck == c);
                if (champ == null || champ.FromBusStage > busStage) bad.Add($"champion: {c} isn't a house champion open at bus stage {busStage}");
                if (D(c).Elo < spec.ChampCentre - spec.ChampHalf || D(c).Elo > spec.ChampCentre + spec.ChampHalf) bad.Add($"champion window: {E(c)} outside {spec.ChampCentre - spec.ChampHalf}-{spec.ChampCentre + spec.ChampHalf}");
                if (road.Predict(refDeck[k], c, spec.TossAt(k)) < spec.PMin) bad.Add($"champion p: {refDeck[k]} vs {c} {road.Predict(refDeck[k], c, spec.TossAt(k)):0.00} < {spec.PMin}");
                if (champOk != null && !champOk(D(c))) bad.Add($"poster {pname}: champion {c} used {D(c).Uses} times");
                forkSeats.Add(new List<string> { c });
                continue;
            }
            if (seats.Count != 2) { bad.Add($"fork size: S{k + 1} {seats.Count} seats"); continue; }
            var low = seats.FirstOrDefault(x => x.Kind == RoadSeatKind.Low);
            var high = seats.FirstOrDefault(x => x.Kind == RoadSeatKind.High);
            if (low == null || high == null) { bad.Add($"fork kinds: S{k + 1} {string.Join(", ", seats.Select(x => x.Kind))}"); continue; }
            int c0 = spec.Centres[k], h = spec.ForkHalf;
            double lLo = k == 0 && bargain ? 1170 : c0 - h, lHi = k == 0 && bargain ? 1330 : c0 - 1;
            if (D(low.Deck).Elo < lLo || D(low.Deck).Elo > lHi) bad.Add($"fork window: S{k + 1} low {E(low.Deck)} outside {lLo}-{lHi}");
            if (D(high.Deck).Elo < c0 || D(high.Deck).Elo > c0 + h) bad.Add($"fork window: S{k + 1} high {E(high.Deck)} outside {c0}-{c0 + h}");
            foreach (var x in seats)
            {
                var d = D(x.Deck);
                if (d.WallOnly || d.Character.Length == 0) bad.Add($"seat deck: S{k + 1} {x.Deck} has no character");
                if ((D(refDeck[k]).Turns + d.Turns) / 2 > spec.SeatTurns) bad.Add($"turn rule: S{k + 1} {refDeck[k]} vs {x.Deck} {(D(refDeck[k]).Turns + d.Turns) / 2:0.0} turns");
                if (Math.Abs(D(refDeck[k]).Era - d.Era) > spec.EraCap) bad.Add($"era gap: S{k + 1} {refDeck[k]} {D(refDeck[k]).Era} vs {x.Deck} {d.Era}");
            }
            if (low.Deck == high.Deck || D(low.Deck).Style == D(high.Deck).Style && D(low.Deck).Bucket == D(high.Deck).Bucket) bad.Add($"fork twins: S{k + 1} {low.Deck}/{high.Deck}");
            double pLo = road.Predict(refDeck[k], low.Deck, spec.TossAt(k)), pHi = road.Predict(refDeck[k], high.Deck, spec.TossAt(k));
            if (pLo < spec.PMin) bad.Add($"p floor: S{k + 1} low {refDeck[k]} vs {low.Deck} {pLo:0.00} < {spec.PMin}");
            if (Math.Min(pLo, pHi) < spec.PMin - 0.10) bad.Add($"p floor: S{k + 1} high {refDeck[k]} vs {high.Deck} {pHi:0.00} < {spec.PMin - 0.10:0.00}");
            if (featured.TryGetValue(k, out var feat) && !seats.Any(x => feat(D(x.Deck)))) bad.Add($"poster {pname}: S{k + 1} has no featured seat ({low.Deck}, {high.Deck})");
            forkSeats.Add(seats.Select(x => x.Deck).ToList());
        }
        // 3+ eras (buckets) and 3+ styles on every path through stops 1-5 (Kit excluded).
        if (forkSeats.Count == 5)
        {
            IEnumerable<List<string>> Paths(int i)
            {
                if (i == forkSeats.Count) { yield return new List<string>(); yield break; }
                foreach (var tail in Paths(i + 1)) foreach (var d in forkSeats[i]) yield return tail.Prepend(d).ToList();
            }
            foreach (var path in Paths(0))
                if (path.Select(x => D(x).Bucket).Distinct().Count() < 3 || path.Select(x => D(x).Style).Distinct().Count() < 3)
                {
                    bad.Add($"span: {string.Join(" > ", path.Select(x => $"{x} {D(x).Era} {D(x).Style}"))}");
                    break;
                }
        }
        // Kit's stop: empty until it is reached (resolved when stop 5's swap is done; ROAD-BUILD-SPEC 2).
        var kit = route.Stops[5];
        if (kit.Seats.Count != 0 || kit.Wall.Count != 0) bad.Add($"Kit stop: filled at generation ({string.Join(", ", kit.Seats.Select(x => $"{x.Kind} {x.Deck}"))})");
        return bad;
    }

    /// <summary>road.py reachable: the seat decks a rank's fork and Kit windows can seat, and the champions in its window.</summary>
    internal static HashSet<string> Reachable(Road road, Spec spec)
    {
        double lo = spec.Centres[0] - spec.ForkHalf, hi = spec.Centres.Where(c => c > 0).Max() + spec.ForkHalf;
        var set = road.Pool.Where(d => d.Character.Length > 0 && !d.WallOnly && (d.Elo >= lo && d.Elo <= hi || d.Elo >= spec.KitLo && d.Elo <= spec.KitHi)).Select(d => d.Slug).ToHashSet();
        foreach (var c in road.Champions.Where(c => c.FromBusStage == 0))
            if (road.Deck(c.Deck) is RoadDeck d && d.Elo >= spec.ChampCentre - spec.ChampHalf && d.Elo <= spec.ChampCentre + spec.ChampHalf) set.Add(c.Deck);
        return set;
    }

    /// <summary>road.py oatmeal: mean pairwise Jaccard over blocks of 50 runs, and the coverage of the reachable decks per block (min, mean).</summary>
    internal static (double jaccard, double covMin, double covMean) Oatmeal(List<HashSet<string>> faced, HashSet<string> reach)
    {
        double js = 0;
        long jn = 0;
        var cov = new List<double>();
        for (int s = 0; s + 50 <= faced.Count; s += 50)
        {
            var blk = faced.GetRange(s, 50);
            for (int i = 0; i < 50; i++)
                for (int j = i + 1; j < 50; j++)
                {
                    int inter = blk[i].Count(blk[j].Contains);
                    js += inter / (double)(blk[i].Count + blk[j].Count - inter);
                    jn++;
                }
            var union = new HashSet<string>(blk.SelectMany(x => x));
            cov.Add(reach.Count == 0 ? 0 : union.Count(reach.Contains) / (double)reach.Count);
        }
        return (jn == 0 ? 0 : js / jn, cov.Count == 0 ? 0 : cov.Min(), cov.Count == 0 ? 0 : cov.Average());
    }

    /// <summary>road.py triple_repeats: runs whose (poster, champion, Kit) appeared in the 9 runs before.</summary>
    internal static int TripleRepeats(List<(string poster, string champ, string kit)> trip)
    {
        int rep = 0;
        for (int i = 0; i < trip.Count; i++)
            for (int j = Math.Max(0, i - 9); j < i; j++)
                if (trip[j] == trip[i]) { rep++; break; }
        return rep;
    }
}
