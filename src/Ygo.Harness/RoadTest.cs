using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--road-test [--break name,...]`: the Borrowed Road's engine (docs/dev/ROAD-BUILD-SPEC-2026-11-30.md section 3, part C;
/// ENDGAME-SPEC sections 2-4), driven with no Unity and no duel (the winner passed in). Every line states one rule and fails
/// when it is broken. `--break` feeds one rule a deliberately wrong expectation or state (the names are in <see cref="Breaks"/>):
/// the run must then FAIL on that line, which shows the line can fail. The reward cards come from road.txt's `reward:` lines; a
/// rank with none gets a card picked from the card data at run time (never a list written here). Scratch files go under
/// build/qa-road-c/ and are removed. Moves no real save.
/// </summary>
public static class RoadTest
{
    /// <summary>The rules `--break` can feed a wrong expectation or state, to see their line fail.</summary>
    public static readonly string[] Breaks =
    {
        "fare", "spare", "seed", "strike", "draw", "miles", "kit", "rr7", "rr10", "bus", "routecode", "keepsake", "keepsake-again", "live", "ngplus",
        "bytes", "blocked", "souvenir", "determinism", "rules", "nobegin", "twice", "kitdeck",
    };

    public static int Run(string root, string[] args) =>
        Run(SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")), root, args);

    public static int Run(ICardDataProvider cards, string root, string[]? args = null)
    {
        var broken = new HashSet<string>();
        for (int i = 0; args != null && i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        if (broken.Count > 0) Console.WriteLine($"--road-test with deliberately wrong expectations or state for: {string.Join(", ", broken)} (those lines must FAIL)");

        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, cards);
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var unlocks = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), _ => null, catalog);
        var scratch = Path.Combine(root, "build", "qa-road-c", "road-test-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        try
        {
            return Body();
        }
        finally { try { Directory.Delete(scratch, recursive: true); } catch { } }

        int Body()
        {
            // ---- 1. The data ----------------------------------------------------------------------------------------------
            var roadPath = Path.Combine(root, "campaign", Road.FileName);
            Console.WriteLine($"\nThe Borrowed Road ({roadPath}):");
            var road = Road.Load(Path.Combine(root, "campaign"), roster, deckFiles.ContainsKey, c => cards.Get(c) != null);
            foreach (var pr in road.Problems) Console.WriteLine($"  problem: {pr}");
            Check($"road.txt parses with no problems ({road.Problems.Count})", road.Problems.Count == 0 && road.Pool.Count > 0);
            if (road.Pool.Count == 0) { Console.WriteLine($"\nNo Road loaded: stopping. {passed} passed, {failures} failed."); return 1; }
            var seatDecks = road.Pool.Where(d => d.Character.Length > 0 && !d.WallOnly).ToList();
            var wallOnly = road.Pool.Where(d => d.WallOnly).ToList();
            var rentals = road.Pool.Where(d => d.Rentable).ToList();
            Check($"the pool: {seatDecks.Count} seat decks, {wallOnly.Count} wall-only, {rentals.Count} rentals (ENDGAME-SPEC 3: 72, 14, 86), every rental averaging <= 14.0 turns "
                  + $"(max {rentals.Max(d => d.Turns):0.0}); frog-ftk, geargia, stall-burn and gadgets out",
                seatDecks.Count == 72 && wallOnly.Count == 14 && rentals.Count == 86 && rentals.All(d => d.Turns <= 14.0)
                && !new[] { "frog-ftk", "geargia", "stall-burn", "gadgets" }.Any(x => road.Deck(x) is RoadDeck d && (d.Rentable || d.Character.Length > 0 && !d.WallOnly)));
            Check($"every seat deck has its same-id character and a .ydk; every pool deck an era and a rating ({road.Pool.Count(d => d.Era < 1990)} without an era, "
                  + $"{road.Pool.Count(d => d.Elo <= 0)} without a rating)",
                seatDecks.All(d => roster.Any(r => r.Id == d.Character) && d.Character == d.Slug) && road.Pool.All(d => deckFiles.ContainsKey(d.Slug) && d.Era >= 1990 && d.Elo > 0
                    && d.Bucket == RoadDeck.BucketOf(d.Era) && d.Style.Length > 0 && d.Mechanic.Length > 0));
            var champs0 = road.Champions.Where(c => c.FromBusStage == 0).Select(c => c.Deck).ToList();
            var champs4 = road.Champions.Where(c => c.FromBusStage == 4).Select(c => c.Deck).ToList();
            Check($"house champions: {string.Join(", ", champs0)}; at bus stage 4 {string.Join(", ", champs4)}; each with a home town among the {road.Towns.Count} towns",
                champs0.OrderBy(x => x).SequenceEqual(new[] { "dracotail", "drytron", "elfnote", "mermail-atlantean", "nekroz", "power-patron", "spyral", "tri-brigade" })
                && champs4.OrderBy(x => x).SequenceEqual(new[] { "artmage", "lunalight" }) && road.Champions.All(c => road.Towns.Contains(c.Town)) && road.Towns.Count == 12
                && road.Champions.Select(c => c.Town).Distinct().Count() == road.Champions.Count);
            Check($"posters: {road.Posters.Count(p => p.FromBusStage == 0)} at the start, {string.Join(" and ", road.Posters.Where(p => p.FromBusStage == 1).Select(p => p.Name))} at bus stage 1 "
                  + "(ENDGAME-SPEC 3: 11, then Underdog Day and Back Roads)",
                road.Posters.Count == 13 && road.Posters.Count(p => p.FromBusStage == 0) == 11
                && road.Posters.Where(p => p.FromBusStage == 1).Select(p => p.Name).OrderBy(x => x).SequenceEqual(new[] { "Back Roads", "Underdog Day" }));
            var boonNames = road.Boons.Select(b => b.Name).ToList();
            Check($"8 boons ({string.Join(", ", road.Boons.Select(b => $"{b.Id} {b.Name}{(b.FromBusStage > 0 ? " from bus " + b.FromBusStage : "")}"))}); Long Way Round from bus stage 3",
                road.Boons.Count == 8 && new[] { "Call the Toss", "Spare Tire", "Scouting Report", "Detour", "Second Look", "Rest Stop", "Postcard", "Long Way Round" }.All(boonNames.Contains)
                && road.Boons.Single(b => b.Name == "Long Way Round").FromBusStage == 3 && road.Boons.Count(b => b.FromBusStage > 0) == 1);
            var busPrices = road.BusStages.OrderBy(b => b.Stage).Select(b => b.Dp + (Br("bus") ? 1 : 0)).ToList();
            Check($"5 bus stages at {string.Join(", ", busPrices.Select(x => x.ToString("N0")))} DP (120,000 in all)",
                road.BusStages.Select(b => b.Stage).OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3, 4, 5 }) && busPrices.SequenceEqual(new[] { 10000, 15000, 20000, 30000, 45000 }));
            Check($"11 ranks with their words ({road.Ranks_.Count}); {road.Rewards.Count} reward lines in road.txt" + (road.Rewards.Count < 11 ? " (the rest picked from the card data below)" : ""),
                road.Ranks_.Select(r => r.Rank).OrderBy(x => x).SequenceEqual(Enumerable.Range(0, 11)) && road.Ranks_.All(r => r.Rule.Length > 0));
            // The rewards: road.txt's, and for a rank without one, a card from the card data (in memory only).
            var codes = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any()).Select(c => c.Code).OrderBy(c => c).ToList();
            for (int rank = 0; rank < Road.Ranks; rank++)
                if (road.RewardFor(rank) == null) road.Rewards.Add(new RoadReward { Rank = rank, Code = codes[rank * 37 % codes.Count], Rarity = Commonest(codes[rank * 37 % codes.Count]), Name = cards.Get(codes[rank * 37 % codes.Count])?.Name ?? "" });
            Check($"every reward is a card in the data, one per rank ({string.Join(", ", road.Rewards.OrderBy(r => r.Rank).Select(r => $"{r.Rank} {cards.Get(r.Code)?.Name ?? r.Code.ToString()}"))})",
                road.Rewards.Select(r => r.Rank).OrderBy(x => x).SequenceEqual(Enumerable.Range(0, 11)) && road.Rewards.All(r => cards.Get(r.Code) != null));

            // ---- 2. The rank table (ENDGAME-SPEC 2) ---------------------------------------------------------------------------------
            var rows = Enumerable.Range(0, Road.Ranks).Select(road.RulesFor).ToList();
            string RuleRow(RoadRules r) => $"{r.Rank}:{r.Strikes}/{r.MaxStrikes} b{r.BoonsShown} w{r.WallDecks} p{r.PMin:0.00} k{r.KitLo:0}-{r.KitHi:0}{(r.KitTwo ? "x2" : "")}"
                                            + $"{(r.ChampionCallsToss ? " ct" : "")}{(r.EveryCpuCallsToss ? " at" : "")}{(r.KitWall ? " kw" : "")}{(r.KitReplaysOne ? " kr" : "")}{(r.BannedBoons.Count > 0 ? " ban " + string.Join(",", r.BannedBoons) : "")}";
            bool tableOk = Enumerable.Range(0, 11).All(n =>
                {
                    var r = rows[n];
                    var spec = RoadCheck.Spec.For(n);
                    return r.Strikes == (n >= 7 ? 2 : 3) && r.MaxStrikes == 3 && r.BoonsShown == (n >= 8 ? 1 : n >= 3 ? 2 : 3) && r.WallDecks == (n >= 1 ? 1 : 2)
                           && Math.Abs(r.PMin - (n >= 5 ? 0.33 : 0.40)) < 1e-9 && r.ChampionCallsToss == (n >= 2) && r.EveryCpuCallsToss == (n >= 5) && r.KitWall == (n >= 6)
                           && r.KitTwo == (n == 10) && r.KitReplaysOne == (n == 10) && r.KitLo == spec.KitLo && r.KitHi == spec.KitHi && Math.Abs(r.KitPMin - spec.KitPMin) < 1e-9
                           && r.BannedBoons.Count == (n >= 9 ? 1 : 0)
                           && r.ChampCentre == spec.ChampCentre && r.ChampHalf == spec.ChampHalf && r.ForkHalf == spec.ForkHalf && r.WallOff == spec.WallOff
                           && Enumerable.Range(0, 5).All(i => i == 2 ? double.IsNaN(r.Centres[i]) : r.Centres[i] == spec.Centres[i] + (Br("rules") && n == 6 ? 1 : 0));
                });
            Console.WriteLine($"    {string.Join(" | ", rows.Select(RuleRow))}");
            Check("the rank rules are the spec's, cumulative (strikes 3, 2 from RR7, repaired to 3; boons 3/2/1 at RR0/3/8; 1 wall deck from RR1; the champion +40 and calling the toss from RR2; "
                  + "every CPU from RR5 with floor 0.33; Kit 1660-1740, 1760-1840 from RR6 with the Kit wall, two decks 1740-1950 at RR10 replaying the one that beat you; no Spare Tire from RR9; "
                  + "fork centres +20 at RR6, +15 more at RR9)", tableOk);
            Check($"fares 600 + 200 x rank ({string.Join(", ", Enumerable.Range(0, 11).Select(road.Fare))})",
                Enumerable.Range(0, 11).All(n => road.Fare(n) == 600 + 200 * n + (Br("fare") ? 1 : 0)));

            // ---- 3. Miles (ENDGAME-SPEC 4) ------------------------------------------------------------------------------------
            var kinds = new[] { RoadSeatKind.Low, RoadSeatKind.High, RoadSeatKind.Champion, RoadSeatKind.Kit };
            var at0 = kinds.Select(k => Road.MilesFor(k, 0, false)).ToList();
            var at10 = kinds.Select(k => Road.MilesFor(k, 10, false)).ToList();
            Check($"Miles per win at RR0 {string.Join("/", at0)} and RR10 {string.Join("/", at10)} (20/35/50/100 and 40/70/100/200)",
                at0.SequenceEqual(new[] { 20 + (Br("miles") ? 1 : 0), 35, 50, 100 }) && at10.SequenceEqual(new[] { 40, 70, 100, 200 }));
            // base x (1 + 0.1 x rank), to the nearest 5 with halves up: 35 x 1.5 = 52.5 -> 55 (banker's would say 50); 35 x 1.1 = 38.5 -> 40; 20 x 1.3 = 26 -> 25.
            Check($"rounding to 5, halves up: high road RR5 {Road.MilesFor(RoadSeatKind.High, 5, false)} (52.5), RR1 {Road.MilesFor(RoadSeatKind.High, 1, false)} (38.5), "
                  + $"low road RR3 {Road.MilesFor(RoadSeatKind.Low, 3, false)} (26), Kit RR5 {Road.MilesFor(RoadSeatKind.Kit, 5, false)}; the spare seat halves (low RR0 {Road.MilesFor(RoadSeatKind.Low, 0, true)}); "
                  + $"the Postcard 25 x the multiplier ({Road.PostcardMiles(0, false)}, {Road.PostcardMiles(10, false)})",
                Road.MilesFor(RoadSeatKind.High, 5, false) == 55 && Road.MilesFor(RoadSeatKind.High, 1, false) == 40 && Road.MilesFor(RoadSeatKind.Low, 3, false) == 25
                && Road.MilesFor(RoadSeatKind.Kit, 5, false) == 150 && Road.MilesFor(RoadSeatKind.Low, 0, true) == 10 && Road.MilesFor(RoadSeatKind.Kit, 0, true) == 50
                && Road.PostcardMiles(0, false) == 25 && Road.PostcardMiles(10, false) == 50);
            var maxes = Enumerable.Range(0, 11).Select(Road.MaxMilesPerRun).ToList();
            Check($"MaxMilesPerRun: {string.Join(", ", maxes)} (315 at RR0, 830 at RR10: 4 high roads, the champion, Kit (twice at RR10) and a Postcard)",
                maxes[0] == 315 && maxes[10] == 830 && Enumerable.Range(0, 11).All(n => maxes[n] == 4 * Road.MilesFor(RoadSeatKind.High, n, false) + Road.MilesFor(RoadSeatKind.Champion, n, false)
                    + Road.MilesFor(RoadSeatKind.Kit, n, false) * (n == 10 ? 2 : 1) + Road.PostcardMiles(n, false)));

            // ---- helpers ------------------------------------------------------------------------------------------------------
            var model = new RoadPilot.Model(road);
            uint saltNext = 0x0AD5_0000;
            Profile Vet(int dp = 200_000, int maxRank = 10)
            {
                var p = new Profile { Exp = 50_000_000, LibraryOpen = true };
                p.Collection.Salt = saltNext++;
                p.Collection.CommonestOf = Commonest;
                p.Collection.Printings = printings;
                if (dp > Profile.StartingDp) p.Earn(Ledger.Debug, dp - Profile.StartingDp);
                p.Road.MaxRank = maxRank;
                return p;
            }
            RoadProgress? Begin(Profile p, int rank, string? code = null)
            {
                var offer = RoadPlay.Preview(p, road, rank, code);
                return RoadPlay.Start(p, road, rank, RoadPilot.BestOffer(model, offer.StartOffer), code);
            }
            // Plays through the phases that need no duel result (fork low, swap keep or greedy, boon skip) until a duel is due or the run is over.
            void ToDuel(Profile p, bool greedy = false, Func<IReadOnlyList<RoadSeat>, RoadSeatKind>? fork = null)
            {
                var s = p.Road;
                for (int guard = 0; guard < 20 && s.Active is RoadProgress a && a.Phase != RoadPhase.Duel && a.Phase != RoadPhase.Over; guard++)
                    switch (a.Phase)
                    {
                        case RoadPhase.Fork:
                        {
                            var seats = RoadPlay.Seats(s, road);
                            RoadPlay.PickSeat(s, road, fork?.Invoke(seats) ?? (seats.Any(x => x.Kind == RoadSeatKind.Low) ? RoadSeatKind.Low : seats[0].Kind));
                            break;
                        }
                        case RoadPhase.Swap: RoadPlay.Swap(s, road, greedy ? RoadPilot.GreedySwap(model, s, road) : null); break;
                        case RoadPhase.Boon: RoadPlay.TakeBoon(s, road, null); break;
                        default: return;
                    }
            }
            RoadDuelResult Duel(Profile p, int winner, bool greedy = false, CardUnlocks? u = null)
            {
                ToDuel(p, greedy);
                RoadPlay.Next(p.Road, road, roster);
                RoadPlay.BeginDuel(p.Road);
                return RoadPlay.RecordDuel(p, road, winner, u);
            }
            // Wins every duel (low road, greedy swaps, no boons) until the run stands at stop <paramref name="stop"/> before its duel (fork or duel phase).
            bool ReachStop(Profile p, int stop, bool greedy = true)
            {
                for (int g = 0; g < 60 && p.Road.Active is RoadProgress a; g++)
                {
                    if (a.Stop >= stop && a.Phase is RoadPhase.Fork or RoadPhase.Duel) return a.Stop == stop;
                    switch (a.Phase)
                    {
                        case RoadPhase.Fork:
                        {
                            var seats = RoadPlay.Seats(p.Road, road);
                            RoadPlay.PickSeat(p.Road, road, seats.Any(x => x.Kind == RoadSeatKind.Low) ? RoadSeatKind.Low : seats[0].Kind);
                            break;
                        }
                        case RoadPhase.Duel: RoadPlay.Next(p.Road, road, roster); RoadPlay.BeginDuel(p.Road); RoadPlay.RecordDuel(p, road, 0); break;
                        case RoadPhase.Swap: RoadPlay.Swap(p.Road, road, greedy ? RoadPilot.GreedySwap(model, p.Road, road) : null); break;
                        case RoadPhase.Boon: RoadPlay.TakeBoon(p.Road, road, null); break;
                        default: return false;
                    }
                }
                return false;
            }
            // Wins every duel to the end (or until the run stops); the last result.
            RoadDuelResult? WinOut(Profile p, bool greedy = true, CardUnlocks? u = null)
            {
                RoadDuelResult? last = null;
                for (int guard = 0; guard < 20 && p.Road.Active is RoadProgress a && a.Phase != RoadPhase.Over; guard++) last = Duel(p, 0, greedy, u);
                return last;
            }
            string StateText(Profile p) { var sb = new System.Text.StringBuilder(); p.Road.Write(sb); return sb.ToString(); }
            (int dp, int earned, int spent, int tokens, int exp, int wins, int losses, int duels, int copies) Econ(Profile p) =>
                (p.Dp, p.DpEarned.Values.Sum(), p.DpSpent.Values.Sum(), p.Tokens, p.Exp, p.Wins.Values.Sum(), p.Losses.Values.Sum(), p.DuelsPlayed, p.Collection.Total);
            Profile SaveLoad(Profile p, string name)
            {
                var path = Path.Combine(scratch, name + ".txt");
                p.Save(path, backup: false);
                var back = Profile.Load(path)!;
                back.Collection.CommonestOf = Commonest;
                back.Collection.Printings = printings;
                return back;
            }

            // ---- 4. Opening, the fare, the spare seat -------------------------------------------------------------------------
            Console.WriteLine("\nOpening and fares:");
            {
                var shut = new Profile();
                var open = Vet(maxRank: 0);
                bool due = road.OpenDue(open);
                open.Seen.Add(Road.InviteScene);
                Check($"the Road is open with the Library (LibraryOpen), shut before; \"{Road.OpenEvent}\" is due until {Road.InviteScene} is seen; an empty Road is shut",
                    !road.IsOpen(shut) && road.IsOpen(open) && due && !road.OpenDue(open) && !road.OpenDue(shut) && !Road.Empty.IsOpen(open));
                var p = Vet(maxRank: 0);
                Check($"a closed rank is refused (RR1 with RR0 the highest open: \"{RoadPlay.Blocked(p, road, 1)}\"); RR0 may start", RoadPlay.Blocked(p, road, 1) != null && RoadPlay.Blocked(p, road, 0) == null);
                var rows3 = new List<string>();
                bool fareOk = true;
                for (int rank = 0; rank < Road.Ranks; rank++)
                {
                    var f = Vet();
                    int dp0 = f.Dp, spent0 = f.DpSpent.GetValueOrDefault(Ledger.RoadFare), run0 = f.Road.RunNumber;
                    var a = Begin(f, rank);
                    int paid = dp0 - f.Dp;
                    // Every later step of the run (each duel, a reload, a second Start) moves no more DP.
                    var again = RoadPlay.Start(f, road, rank, RoadPilot.BestOffer(model, RoadPlay.Preview(f, road, rank).StartOffer));
                    var back = SaveLoad(f, $"fare{rank}");
                    WinOut(back);
                    fareOk &= a != null && paid == 600 + 200 * rank + (Br("fare") ? 1 : 0) && f.DpSpent.GetValueOrDefault(Ledger.RoadFare) - spent0 == paid && f.DpSpent.Count == 1 + (spent0 > 0 ? 0 : 0)
                              && again == null && f.Road.RunNumber == run0 + 1 && back.Dp == f.Dp && back.DpSpent.GetValueOrDefault(Ledger.RoadFare) == paid && Ledger.Net(back) == back.Dp - Profile.StartingDp
                              && !back.DpEarned.Keys.Any(k => k.StartsWith("road")) && a!.FreeSeat == false;
                    rows3.Add($"RR{rank} {paid}");
                }
                Check($"each rank's fare is paid exactly once, at Start, through {Ledger.RoadFare} ({string.Join(", ", rows3)}); a second Start mid-run is refused; a reload and the whole run "
                      + "after it move no more DP; the run number goes up by one", fareOk);
                var broke = Vet(dp: 0, maxRank: 2);
                broke.Spend(Ledger.Mats, broke.Dp - (Br("spare") ? 600 : 599));
                var at600 = Vet(dp: 0, maxRank: 2);
                at600.Spend(Ledger.Mats, at600.Dp - 600);
                bool freeAt599 = RoadPlay.FreeSeat(broke, road, 0), freeAt600 = RoadPlay.FreeSeat(at600, road, 0), freeRr1 = RoadPlay.FreeSeat(broke, road, 1);
                string? blockedRr1 = RoadPlay.Blocked(broke, road, 1);
                int run0b = broke.Road.RunNumber;
                var free = Begin(broke, 0);
                var firstWin = free != null ? Duel(broke, 0) : null;
                var paidAt600 = Begin(at600, 0);
                Check($"Kit's spare seat: at 599 DP it's free at RR0 ({freeAt599}) and not at 600 ({freeAt600}, which pays {600 - at600.Dp}); not at RR1 (\"{blockedRr1}\"); "
                      + $"the free ride pays no fare ({599 - broke.Dp}), advances the run number ({run0b} -> {broke.Road.RunNumber}) and pays half Miles ({firstWin?.MilesEarned} for the low road)",
                    freeAt599 && !freeAt600 && !freeRr1 && blockedRr1 != null && free != null && free.FreeSeat && broke.Dp == 599 && !broke.DpSpent.ContainsKey(Ledger.RoadFare)
                    && broke.Road.RunNumber == run0b + 1 && firstWin?.MilesEarned == Road.MilesFor(RoadSeatKind.Low, 0, true) && paidAt600 != null && !paidAt600.FreeSeat && at600.Dp == 0);
                var blocked = Vet();
                blocked.Spend(Ledger.Mats, blocked.Dp - 700);
                Check($"a rank whose fare you can't pay is refused (RR1 at 700 DP: \"{RoadPlay.Blocked(blocked, road, 1)}\") and Start moves nothing",
                    RoadPlay.Blocked(blocked, road, 1) != null && Begin(blocked, 1) == null && blocked.Dp == 700 && blocked.Road.RunNumber == 0);
            }

            // ---- 5. Determinism and the seed rule ------------------------------------------------------------------------------
            Console.WriteLine("\nDeterminism and the seed:");
            {
                var p = Vet();
                var v1 = RoadPlay.Preview(p, road, 0);
                var v1r1 = RoadPlay.Preview(p, road, 1);
                var v2 = RoadPlay.Preview(p, road, 0);
                string d1 = v1.Describe(), d2 = v1.Describe(), d3 = v2.Describe();
                Check($"Describe() is the same twice and for a second Preview (declining the offer shows the same offer: {string.Join(", ", v1.StartOffer)}); Preview changes nothing (run {p.Road.RunNumber})",
                    d1 == d2 && d1 == d3 && p.Road.RunNumber == 0 && p.Road.Active == null && p.Dp == 200_000);
                var gen = RoadRoute.Generate(road, p.Road, 0, p.Collection.Salt, v1.RunNumber);
                uint seed = Hash.Mix(Hash.Mix(p.Collection.Salt, Road.Salt, (uint)v1.RunNumber), 0u, (uint)(v1.Attempts - 1));
                Check($"the seed is Hash.Mix(Hash.Mix(salt, Road.Salt, run {v1.RunNumber}), rank, attempt {v1.Attempts - 1}) = {seed} (route {v1.Seed}); Generate gives the same route",
                    v1.Seed == seed + (Br("seed") ? 1u : 0u) && gen.Describe() == d1 && v1.RunNumber == 1);
                var a = Begin(p, 0)!;
                string started = a.Route.Describe();
                var back = SaveLoad(p, "determinism");
                Check($"Start takes the previewed route (run {a.Route.RunNumber}) and the run number goes up ({p.Road.RunNumber}); the route is the same after a save and load, "
                      + "and FromText(Describe()) is Describe()",
                    started == d1 && p.Road.RunNumber == 1 && back.Road.Active?.Route.Describe() == started + (Br("determinism") ? "x" : "") && RoadRoute.FromText(started)?.Describe() == started);
                RoadPlay.Forfeit(p);
                var next = RoadPlay.Preview(p, road, 0);
                var other = Vet();
                other.Collection.Salt = p.Collection.Salt + 1;
                Check($"after a forfeit the next preview is a new run ({next.RunNumber}) with another route; another save's salt gives another route; the rank is in the seed (RR1's differs)",
                    next.RunNumber == 2 && next.Describe() != d1 && RoadPlay.Preview(other, road, 0).Describe() != d1 && v1r1.Describe() != d1 && v1r1.Seed != v1.Seed);
                // Frozen inputs: the route is stored whole; buying a bus stage or a Log change mid-run changes nothing in it.
                var f = Vet(dp: 500_000);
                var fa = Begin(f, 0)!;
                string before = fa.Route.Describe();
                RoadPlay.PayBus(f, road);
                f.Road.Log["spyral"] = 3;
                var mid = SaveLoad(f, "frozen");
                Check("frozen inputs: a bus stage bought and a Log entry added mid-run leave the stored route as it was (also after a reload: a reload never rerolls)",
                    fa.Route.Describe() == before && mid.Road.Active?.Route.Describe() == before);
                var reroll = Vet();
                var offer = RoadPlay.Preview(reroll, road, 0);
                // The reroll is saved state (RoadPlay.Reroll), not the caller's word: it can be taken once, it survives a reload,
                // and after it only the second offer's decks can be rented.
                bool unasked = RoadPlay.Start(reroll, road, 0, offer.RerollOffer.FirstOrDefault() ?? "", rerolled: true) == null;
                bool took = RoadPlay.Reroll(reroll, road, 0), again = RoadPlay.Reroll(reroll, road, 0);
                reroll = SaveLoad(reroll, "reroll");
                bool kept = RoadPlay.Rerolled(reroll.Road, 0) && !RoadPlay.Reroll(reroll, road, 0);
                bool firstGone = RoadPlay.Start(reroll, road, 0, offer.StartOffer[0]) == null;
                var rr = RoadPlay.Start(reroll, road, 0, offer.RerollOffer.FirstOrDefault() ?? "");
                Check($"the free reroll: a second offer generated with the first ({string.Join(", ", offer.RerollOffer)}); not taken on the caller's word ({unasked}); taken once ({took}, again {!again}), "
                    + $"kept across a save and load ({kept}); the first offer is gone after it ({firstGone}); the run starts on the second (OfferRerolled), one fare, the reroll cleared for the next run",
                    offer.RerollOffer.Count == 3 && offer.RerollOffer.Intersect(offer.StartOffer).Count() == 0 && unasked && took && !again && kept && firstGone
                    && rr != null && rr.OfferRerolled && rr.Deck == offer.RerollOffer[0] && reroll.Dp == 200_000 - road.Fare(0)
                    && reroll.Road.RerolledRanks.Count == 0 && !RoadPlay.Rerolled(reroll.Road, 0));
            }

            // ---- 6. Strikes, draws, forfeits ------------------------------------------------------------------------------------
            Console.WriteLine("\nStrikes and draws:");
            {
                var p = Vet();
                var a = Begin(p, 0)!;
                ToDuel(p);
                var (seat0, _, deck0) = RoadPlay.Next(p.Road, road, roster);
                var lost = Duel(p, 1);
                var (seat1, _, deck1) = RoadPlay.Next(p.Road, road, roster);
                Check($"a loss costs a strike ({lost.StrikesLeft} left of 3) and replays the same seat ({deck0} then {deck1}), still at stop {a.Stop}",
                    a.Strikes == 2 + (Br("strike") ? 1 : 0) && lost.StrikesLeft == 2 && !lost.RunOver && deck1 == deck0 && a.Stop == 1 && a.Phase == RoadPhase.Duel);
                var draw = Duel(p, 2);
                var (_, _, deck2) = RoadPlay.Next(p.Road, road, roster);
                Check($"a draw replays the seat with no strike ({a.Strikes} left, Draw {draw.Draw}, {draw.MilesEarned} Miles)",
                    draw.Draw && a.Strikes == 2 - (Br("draw") ? 1 : 0) && deck2 == deck0 && a.Phase == RoadPhase.Duel && draw.MilesEarned == 0 && !draw.RunOver);
                var econ0 = Econ(p);
                Duel(p, 1);
                var end = Duel(p, 1);
                Check($"the third strike ends the run (RunOver {end.RunOver}, no run left), and losing moved no DP, tokens, EXP, wins or duels played",
                    end.RunOver && !end.RunCleared && (p.Road.Active == null || p.Road.Active.Phase == RoadPhase.Over) && Econ(p) == econ0 && RoadPlay.Blocked(p, road, 0) == null);
                // Forfeit at each stop: no refund, no Miles taken back, the run gone.
                var rowsF = new List<string>();
                bool forfeitOk = true;
                for (int stop = 1; stop <= 6; stop++)
                {
                    var f = Vet();
                    Begin(f, 0);
                    ReachStop(f, stop);
                    int dp = f.Dp, miles = f.Road.Miles;
                    bool at = f.Road.Active?.Stop == stop;
                    RoadPlay.Forfeit(f);
                    forfeitOk &= at && f.Road.Active == null && f.Dp == dp && f.Road.Miles == miles && RoadPlay.Blocked(f, road, 0) == null;
                    rowsF.Add($"S{stop} {(at ? "ok" : "not reached")}");
                }
                Check($"a forfeit at each stop ends the run with no refund and keeps the Miles earned ({string.Join(", ", rowsF)})", forfeitOk);
            }

            // ---- 7. Swaps, the toss, Kit's rule -----------------------------------------------------------------------------------
            Console.WriteLine("\nSwaps, the toss and Kit:");
            {
                var p = Vet();
                var a = Begin(p, 0)!;
                string mine = a.Deck;
                ToDuel(p);
                var (seat, _, beatenDeck) = RoadPlay.Next(p.Road, road, roster);
                RoadPlay.BeginDuel(p.Road);
                RoadPlay.RecordDuel(p, road, 0);
                var choices = RoadPlay.SwapChoices(p.Road, road).ToList();
                var wall = a.Route.Stops[0].Wall;
                Check($"after a win the swap offers the deck beaten and the town's wall ({string.Join(", ", choices)}; wall {string.Join(", ", wall)}); phase Swap",
                    a.Phase == RoadPhase.Swap && choices.Contains(beatenDeck) && wall.All(choices.Contains) && choices.Count == 1 + wall.Count && wall.Count == 2);
                RoadPlay.Swap(p.Road, road, "not-a-choice");
                bool refused = a.Deck == mine;
                RoadPlay.Swap(p.Road, road, beatenDeck);
                Check($"a deck that isn't offered is refused; the beaten one is taken ({a.Deck}) and the phase moves on ({a.Phase})", refused && a.Deck == beatenDeck && a.Phase != RoadPhase.Swap);
                var q = Vet();
                var qa = Begin(q, 0)!;
                string qmine = qa.Deck;
                Duel(q, 0);
                RoadPlay.Swap(q.Road, road, null);
                Check("null keeps the deck", qa.Deck == qmine && qa.Phase != RoadPhase.Swap);

                // CPU toss calls: from RR2 the champion, from RR5 every CPU, picks the side worse for the player; below, a coin toss.
                var t0 = Vet();
                Begin(t0, 0);
                ToDuel(t0);
                int? coin = RoadPlay.FirstPlayer(t0.Road, road);
                var t5 = Vet();
                var t5a = Begin(t5, 5)!;
                ToDuel(t5);
                var (_, _, t5deck) = RoadPlay.Next(t5.Road, road, roster);
                int? cpuCall = RoadPlay.FirstPlayer(t5.Road, road);
                var me5 = road.Deck(t5a.Deck)!; var cpu5 = road.Deck(t5deck)!;
                int worse = TossCall.CpuWantsPlayerFirst(me5.Rated, cpu5.Rated, road.Edge) ? 0 : 1;
                var t2 = Vet();
                var t2a = Begin(t2, 2)!;
                ToDuel(t2);
                int? s1call = RoadPlay.FirstPlayer(t2.Road, road);
                ReachStop(t2, 3);
                ToDuel(t2);
                int? champCall = RoadPlay.FirstPlayer(t2.Road, road);
                Check($"who goes first: RR0 a coin toss ({(coin == null ? "null" : coin.ToString())}); RR5 every CPU calls the side worse for the player ({cpuCall}, worse {worse}); "
                      + $"RR2 the champion calls ({champCall}) but S1 doesn't ({(s1call == null ? "null" : s1call.ToString())})",
                    coin == null && cpuCall == worse && s1call == null && champCall != null && t2a.Stop == 3);

                // Kit's rule (ENDGAME-SPEC 3): the strongest passed-up deck in the window with p >= the floor; else a seeded pick from the
                // window's unmet decks; else the window's weakest. Checked on 60 greedy runs to stop 6, then forced twice by feeding the state.
                int passedUp = 0, fallback = 0, weakest = 0, wrong = 0, sittings = 0;
                var wrongRows = new List<string>();
                for (int run = 0; run < 60; run++)
                {
                    var k = Vet();
                    var ka = Begin(k, 0)!;
                    var passed = new HashSet<string>();
                    for (int g = 0; g < 14 && ka.Stop < 6 && k.Road.Active != null; g++)
                    {
                        ToDuel(k, greedy: false);
                        if (ka.Phase != RoadPhase.Duel) break;
                        var st = ka.Route.Stop(ka.Stop);
                        passed.UnionWith(st.Seats.Where(x => x.Kind != ka.Chosen).Select(x => x.Deck));
                        RoadPlay.Next(k.Road, road, roster);
                        RoadPlay.BeginDuel(k.Road);
                        RoadPlay.RecordDuel(k, road, 0);
                        if (ka.Phase == RoadPhase.Swap)
                        {
                            var pick = RoadPilot.GreedySwap(model, k.Road, road);
                            passed.UnionWith(st.Wall.Where(w => w != pick));
                            RoadPlay.Swap(k.Road, road, pick);
                        }
                    }
                    if (ka.Stop != 6 || ka.KitDecks.Count == 0) continue;
                    sittings++;
                    var verdict = KitVerdict(road, ka, passed, Br("kit"));
                    if (verdict == "passed-up") passedUp++; else if (verdict == "fallback") fallback++; else if (verdict == "weakest") weakest++;
                    else { wrong++; if (wrongRows.Count < 3) wrongRows.Add(verdict); }
                }
                Check($"Kit's rule on {sittings} greedy runs: the strongest passed-up deck in 1660-1740 leaving p >= 0.40 in {passedUp}, a fallback pick in {fallback}, the weakest in {weakest}, "
                      + $"wrong in {wrong}{(wrongRows.Count > 0 ? " (" + string.Join("; ", wrongRows) + ")" : "")}",
                    sittings >= 30 && wrong == 0 && passedUp > 0);
                // Forced through the engine's own rule (RoadRoute.KitDecks) on a real route at stop 6: nothing passed up -> a seeded pick
                // from the window's unmet decks with p >= 0.40; the weakest rental held (fed by hand) -> nothing leaves p >= 0.40 -> the window's weakest.
                var fb = Vet();
                var fba = Begin(fb, 0)!;
                ReachStop(fb, 6);
                string fbVerdict = "not reached", wkVerdict = "not reached";
                var weakestRental = rentals.OrderBy(d => d.Elo).First().Slug;
                if (fba.Stop == 6)
                {
                    var none = RoadRoute.KitDecks(road, road.RulesFor(0), fba.Route, fba.Deck, new List<string>(), out int fromNone);
                    fbVerdict = KitVerdict(road, new RoadProgress { Route = fba.Route, Deck = fba.Deck, KitDecks = none, Stop = 6 }, new HashSet<string>(), false) + (fromNone > 0 ? " (from passed?)" : "");
                    var weak = RoadRoute.KitDecks(road, road.RulesFor(0), fba.Route, weakestRental, fba.PassedUp, out _);
                    wkVerdict = KitVerdict(road, new RoadProgress { Route = fba.Route, Deck = weakestRental, KitDecks = weak, Stop = 6 }, new HashSet<string>(fba.PassedUp), false);
                }
                Check($"Kit with nothing passed up takes a fallback pick ({fbVerdict}); flying the weakest rental ({weakestRental}) he takes the window's weakest ({wkVerdict})",
                    fbVerdict == "fallback" && wkVerdict == "weakest");
                Check($"Kit's seat is resolved when stop 5's swap is done and saved: stop 6's seat names {fba.Route.Stops[5].Seats.FirstOrDefault()?.Deck}, KitDecks {string.Join(", ", fba.KitDecks)}; "
                      + $"Kit's line names it (\"{RoadPlay.KitLine(fb.Road, road)}\")",
                    fba.Stop == 6 && fba.KitDecks.Count == 1 && fba.Route.Stops[5].Seats.Count == 1 && fba.Route.Stops[5].Seats[0].Deck == fba.KitDecks[0]
                    && SaveLoad(fb, "kit").Road.Active?.KitDecks.SequenceEqual(fba.KitDecks) == true && RoadPlay.KitLine(fb.Road, road).Length > 0);
            }

            // ---- 8. RR6, RR7, RR10 --------------------------------------------------------------------------------------------
            Console.WriteLine("\nRR6, RR7, RR10:");
            {
                // RR6: the wall after S5 shows one deck from Kit's window. Refuse it and Kit plays it (when it leaves p >= the floor).
                int refusedKitPlays = 0, refusedOther = 0, takenOther = 0, takenSame = 0, unfair = 0;
                for (int run = 0; run < 24; run++)
                {
                    var p = Vet();
                    var a = Begin(p, 6)!;
                    bool take = run % 2 == 0;
                    ReachStop(p, 5);
                    if (a.Stop != 5) continue;
                    ToDuel(p);
                    RoadPlay.Next(p.Road, road, roster); RoadPlay.BeginDuel(p.Road); RoadPlay.RecordDuel(p, road, 0);
                    var kw = a.Route.Stops[4].Wall;
                    if (kw.Count != 1 || road.Deck(kw[0]) is not RoadDeck kwd || kwd.Elo < 1760 || kwd.Elo > 1840) { unfair += 100; continue; }
                    var meBefore = a.Deck;
                    RoadPlay.Swap(p.Road, road, take ? kw[0] : null);
                    var kd = a.KitDecks.FirstOrDefault();
                    double pFair = road.Predict(meBefore, kw[0], TossMode.Cpu);
                    if (take) { if (kd == kw[0]) takenSame++; else takenOther++; }
                    else if (kd == kw[0]) refusedKitPlays++;
                    else if (pFair >= 0.33) unfair++;
                    else refusedOther++;
                }
                Check($"RR6: the wall after S5 shows 1 deck from 1760-1840; taken, Kit plays another ({takenOther}, same {takenSame}); refused, Kit plays it ({refusedKitPlays}) "
                      + $"or, when it would leave you under 0.33, a fairer one ({refusedOther}); wrong {unfair}",
                    takenSame == 0 && takenOther > 0 && refusedKitPlays > 0 && unfair == 0);
                // RR7: two strikes; Spare Tire repairs to 3.
                var t = Vet();
                var ta = Begin(t, 7)!;
                int start7 = ta.Strikes;
                string tire = RoadPilot.BoonId(road, "Spare Tire", "tire");
                var boonRun = FindBoon(t, 7, tire);
                int afterTire = boonRun?.Road.Active?.Strikes ?? -1;
                if (boonRun != null) RoadPlay.TakeBoon(boonRun.Road, road, tire);
                int repaired = boonRun?.Road.Active?.Strikes ?? -1;
                Check($"RR7 starts with {start7} strikes; Spare Tire repairs one, up to 3 ({afterTire} -> {repaired})",
                    start7 == 2 + (Br("rr7") ? 1 : 0) && boonRun != null && repaired == Math.Min(3, afterTire + 1) && repaired == 3);
                int OffersWith(int rank, string boon, out int offers)
                {
                    var q = Vet();
                    int seen = 0; offers = 0;
                    for (int run = 0; run < 25; run++)
                    {
                        if (q.Road.Active != null) RoadPlay.Forfeit(q);
                        Begin(q, rank);
                        for (int g = 0; g < 30 && q.Road.Active is RoadProgress qa; g++)
                            switch (qa.Phase)
                            {
                                case RoadPhase.Fork: RoadPlay.PickSeat(q.Road, road, RoadPlay.Seats(q.Road, road)[0].Kind); break;
                                case RoadPhase.Duel: RoadPlay.Next(q.Road, road, roster); RoadPlay.BeginDuel(q.Road); RoadPlay.RecordDuel(q, road, 0); break;
                                case RoadPhase.Swap: RoadPlay.Swap(q.Road, road, null); break;
                                case RoadPhase.Boon:
                                    offers++;
                                    if (RoadPlay.BoonOffer(q.Road, road).Contains(boon)) seen++;
                                    RoadPlay.TakeBoon(q.Road, road, null);
                                    break;
                                default: g = 99; break;
                            }
                    }
                    return seen;
                }
                int tireAt8 = OffersWith(8, tire, out int offers8), tireAt9 = OffersWith(9, tire, out int offers9);
                Check($"RR9 never offers Spare Tire ({tireAt9} of {offers9} one-boon offers); RR8 does ({tireAt8} of {offers8})", tireAt9 == 0 && offers9 >= 50 && tireAt8 > 0);
                // RR10: Kit plays two decks in one sitting; a loss replays the deck that beat you.
                var ten = Vet();
                var tena = Begin(ten, 10)!;
                ReachStop(ten, 6);
                var kits = tena.KitDecks.ToList();
                bool kitsOk = kits.Count == 2 - (Br("rr10") ? 1 : 0) && kits.All(k => road.Deck(k) is RoadDeck d && d.Elo >= 1740 && d.Elo <= 1950)
                              && tena.Route.Stops[5].Seats.FirstOrDefault()?.Deck2 == (kits.Count > 1 ? kits[1] : null);
                string firstKit = "", afterLoss = "";
                if (tena.Stop == 6)
                {
                    ToDuel(ten);
                    firstKit = RoadPlay.Next(ten.Road, road, roster).deck;
                    Duel(ten, 0);
                    ToDuel(ten);
                    var second = RoadPlay.Next(ten.Road, road, roster).deck;
                    Duel(ten, 1);
                    afterLoss = RoadPlay.Next(ten.Road, road, roster).deck;
                    kitsOk &= firstKit == kits[0] && second == kits[1] && afterLoss == kits[1] && tena.KitIndex == 1;
                }
                var clear = ten.Road.Active != null ? Duel(ten, 0) : null;
                Check($"RR10: Kit plays two decks from 1740-1950 ({string.Join(" then ", kits)}) in one sitting; a loss to the second replays the second ({afterLoss}); winning it clears ({clear?.RunCleared})",
                    kitsOk && clear?.RunCleared == true);
            }

            // ---- 9. Boons ---------------------------------------------------------------------------------------------------------
            Console.WriteLine("\nBoons:");
            {
                string Id(string name, string part) => RoadPilot.BoonId(road, name, part);
                // Call the Toss: you pick first or second for the next duel, over a CPU's call (RR5: every CPU calls).
                var tp = FindBoon(Vet(), 5, Id("Call the Toss", "toss"), maxStop: 4);
                bool tossOk = false;
                string tossRow = "not offered in 40 runs";
                if (tp != null)
                {
                    RoadPlay.TakeBoon(tp.Road, road, Id("Call the Toss", "toss"), "second");
                    ToDuel(tp);
                    var nx = RoadPlay.Next(tp.Road, road, roster);
                    int? first = RoadPlay.FirstPlayer(tp.Road, road);
                    var me = road.Deck(tp.Road.Active!.Deck)!; var cpu = road.Deck(nx.deck)!;
                    double pf = TossCall.PlayerFirst(me.Rated, cpu.Rated, road.Edge), ps = TossCall.PlayerSecond(me.Rated, cpu.Rated, road.Edge);
                    RoadPlay.BeginDuel(tp.Road);
                    RoadPlay.RecordDuel(tp, road, 0);
                    RoadPlay.Swap(tp.Road, road, null);
                    while (tp.Road.Active?.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(tp.Road, road, null);
                    ToDuel(tp);
                    var nx2 = RoadPlay.Next(tp.Road, road, roster);
                    int? next = RoadPlay.FirstPlayer(tp.Road, road);
                    int worse2 = TossCall.CpuWantsPlayerFirst(road.Deck(tp.Road.Active!.Deck)!.Rated, road.Deck(nx2.deck)!.Rated, road.Edge) ? 0 : 1;
                    tossRow = $"taken at RR5: goes {(first == 0 ? "first" : first == 1 ? "second" : "?")} (p {pf:0.00}/{ps:0.00}), then the CPU calls again ({next}, worse {worse2})";
                    tossOk = first != null && next == worse2;
                }
                Check($"Call the Toss wins over a CPU's call for the next duel only ({tossRow})", tossOk);
                // Spare Tire at RR0 after a loss: back to 3, and never above 3.
                var sp = Vet();
                var spRun = FindBoon(sp, 0, Id("Spare Tire", "tire"), loseFirst: true);
                int sBefore = spRun?.Road.Active?.Strikes ?? -1;
                if (spRun != null) RoadPlay.TakeBoon(spRun.Road, road, Id("Spare Tire", "tire"));
                int sAfter = spRun?.Road.Active?.Strikes ?? -1;
                var full = FindBoon(Vet(), 0, Id("Spare Tire", "tire"));
                if (full != null) RoadPlay.TakeBoon(full.Road, road, Id("Spare Tire", "tire"));
                Check($"Spare Tire repairs a strike ({sBefore} -> {sAfter}), never above the starting 3 ({full?.Road.Active?.Strikes})", spRun != null && sBefore == 2 && sAfter == 3 && full?.Road.Active?.Strikes == 3);
                // Rest Stop: the next loss costs no strike, once.
                var rs = FindBoon(Vet(), 0, Id("Rest Stop", "rest"));
                string rsRow = "not offered";
                bool rsOk = false;
                if (rs != null)
                {
                    RoadPlay.TakeBoon(rs.Road, road, Id("Rest Stop", "rest"));
                    int s0 = rs.Road.Active!.Strikes;
                    Duel(rs, 1);
                    int s1 = rs.Road.Active!.Strikes;
                    Duel(rs, 1);
                    int s2 = rs.Road.Active?.Strikes ?? 0;
                    rsRow = $"{s0} -> {s1} -> {s2}";
                    rsOk = s1 == s0 && s2 == s0 - 1;
                }
                Check($"Rest Stop: the next loss is free, the one after costs a strike ({rsRow})", rsOk);
                // Postcard: Miles at once (25 x the multiplier).
                var pc = FindBoon(Vet(), 3, Id("Postcard", "postcard"));
                int m0 = pc?.Road.Miles ?? 0;
                if (pc != null) RoadPlay.TakeBoon(pc.Road, road, Id("Postcard", "postcard"));
                Check($"Postcard pays {pc?.Road.Miles - m0} Miles at RR3 (25 x 1.3 = 32.5 -> 35), into this run's count", pc != null && pc.Road.Miles - m0 == 35 && pc.Road.Active!.MilesThisRun >= 35);
                // Scouting Report: the next fork's full lists (a flag the screen reads).
                var sc = FindBoon(Vet(), 0, Id("Scouting Report", "scout"));
                if (sc != null) RoadPlay.TakeBoon(sc.Road, road, Id("Scouting Report", "scout"));
                Check("Scouting Report sets Scouted for the next fork", sc?.Road.Active?.Scouted == true);
                // Detour: reroll one seat of the next fork, saved.
                var dt = FindBoon(Vet(), 0, Id("Detour", "detour"), maxStop: 4);
                string dtRow = "not offered";
                bool dtOk = false;
                if (dt != null)
                {
                    int fork = dt.Road.Active!.Stop + 1 == 3 ? 4 : dt.Road.Active.Stop + 1;   // the next stop with a fork
                    var before = dt.Road.Active.Route.Stop(fork).Seats.Select(x => x.Deck).ToList();
                    RoadPlay.TakeBoon(dt.Road, road, Id("Detour", "detour"), "High");
                    var after = dt.Road.Active!.Route.Stop(fork).Seats.Select(x => x.Deck).ToList();
                    var reloaded = SaveLoad(dt, "detour").Road.Active!.Route.Describe();
                    dtRow = $"{string.Join("/", before)} -> {string.Join("/", after)}";
                    dtOk = after.Count == 2 && after[0] == before[0] && after[1] != before[1] && reloaded == dt.Road.Active.Route.Describe();
                }
                Check($"Detour rerolls the named seat of the next fork and the reroll is saved ({dtRow})", dtOk);
                // Second Look: swap for either of your last two beaten decks.
                var sl = FindBoon(Vet(), 0, Id("Second Look", "second"), minStop: 2);
                string slRow = "not offered";
                bool slOk = false;
                if (sl != null)
                {
                    var beaten = sl.Road.Active!.Beaten.ToList();
                    var older = beaten.Count >= 2 ? beaten[^2] : "";
                    RoadPlay.TakeBoon(sl.Road, road, Id("Second Look", "second"), older);
                    bool swapped = sl.Road.Active!.Deck == older;
                    if (!swapped)
                    {
                        Duel(sl, 0);
                        swapped = RoadPlay.SwapChoices(sl.Road, road).Contains(older);
                    }
                    slRow = $"beaten {string.Join(", ", beaten)}: {older} {(swapped ? "offered" : "not offered")}";
                    slOk = older.Length > 0 && swapped;
                }
                Check($"Second Look offers the beaten deck before last ({slRow})", slOk);
                // Long Way Round: from bus stage 3 only; the next fork shows 3 seats.
                var lwShut = Vet();
                bool neverBelow3 = true;
                for (int run = 0; run < 30 && neverBelow3; run++)
                {
                    if (lwShut.Road.Active != null) RoadPlay.Forfeit(lwShut);
                    Begin(lwShut, 0); Duel(lwShut, 0); RoadPlay.Swap(lwShut.Road, road, null);
                    neverBelow3 &= !RoadPlay.BoonOffer(lwShut.Road, road).Contains(Id("Long Way Round", "long"));
                }
                var lwOpen = Vet(dp: 2_000_000);
                for (int s = 0; s < 3; s++) RoadPlay.PayBus(lwOpen, road);
                var lw = FindBoon(lwOpen, 0, Id("Long Way Round", "long"), stopOk: at => at is 1 or 3);
                int seatsNext = 0;
                if (lw != null)
                {
                    RoadPlay.TakeBoon(lw.Road, road, Id("Long Way Round", "long"));
                    ToDuelFork(lw);
                    seatsNext = RoadPlay.Seats(lw.Road, road).Count;
                }
                Check($"Long Way Round is never offered below bus stage 3 (30 offers); from stage 3 it shows a third seat at the next fork ({seatsNext} seats)", neverBelow3 && lw != null && seatsNext == 3);
                // Each boon at most once per run.
                var once = FindBoon(Vet(), 0, Id("Scouting Report", "scout"), maxStop: 1);
                bool onceOk = false;
                if (once != null)
                {
                    RoadPlay.TakeBoon(once.Road, road, Id("Scouting Report", "scout"));
                    bool again = false;
                    for (int g = 0; g < 30 && once.Road.Active is RoadProgress oa; g++)
                        switch (oa.Phase)
                        {
                            case RoadPhase.Fork: RoadPlay.PickSeat(once.Road, road, RoadPlay.Seats(once.Road, road)[0].Kind); break;
                            case RoadPhase.Duel: RoadPlay.Next(once.Road, road, roster); RoadPlay.BeginDuel(once.Road); RoadPlay.RecordDuel(once, road, 0); break;
                            case RoadPhase.Swap: RoadPlay.Swap(once.Road, road, null); break;
                            case RoadPhase.Boon: again |= RoadPlay.BoonOffer(once.Road, road).Contains(Id("Scouting Report", "scout")); RoadPlay.TakeBoon(once.Road, road, null); break;
                            default: g = 99; break;
                        }
                    onceOk = !again;
                }
                Check("a boon taken is never offered again in the run", onceOk);
                var bo = FindBoon(Vet(), 0, Id("Postcard", "postcard"));
                var offered = bo != null ? RoadPlay.BoonOffer(bo.Road, road).ToList() : new List<string>();
                var reloadedOffer = bo != null ? RoadPlay.BoonOffer(SaveLoad(bo, "boonoffer").Road, road).ToList() : new List<string>();
                Check($"the boon offer shows 3 at RR0 ({string.Join(", ", offered)}) and is the same after a reload", offered.Count == 3 && offered.SequenceEqual(reloadedOffer));
            }

            // ---- 10. Souvenirs and the bus -------------------------------------------------------------------------------------
            Console.WriteLine("\nSouvenirs and the bus:");
            {
                var p = Vet();
                var cat = Souvenirs.Catalogue(road, p.Road);
                var byKind = cat.GroupBy(x => x.Kind).ToDictionary(g => g.Key, g => g.ToList());
                Console.WriteLine($"    catalogue: {string.Join(", ", byKind.Select(g => $"{g.Key} {g.Value.Count} ({g.Value.Sum(x => x.Price):N0})"))}; {cat.Sum(x => x.Price):N0} Miles in all");
                var pins = cat.Where(x => x.Deck.Length > 0).ToList();
                Check($"the stand: a 40-Mile pin per rental ({pins.Count}), 8 card backs, 12 mat tints, 6 poster frames; everything shut on a fresh save",
                    pins.Count == rentals.Count && pins.All(x => x.Price == 40) && cat.Count(x => x.Kind == "back") == 8 && cat.Count(x => x.Kind == "tint") == 12
                    && cat.Count(x => x.Kind == "frame") == 6 && cat.All(x => !x.Open && !x.Owned));
                // The card backs and the tint a secret gives (JAK-60) aren't among those: one shows only once it is owned, and is never sold.
                var secretBacks = road.SouvenirSpecs.Where(x => x.Kind == "back" && x.Open.StartsWith("secret ", StringComparison.Ordinal)).Select(x => x.Id).ToList();
                var secretTints = road.SouvenirSpecs.Where(x => x.Kind == "tint" && x.Open.StartsWith("secret ", StringComparison.Ordinal)).Select(x => x.Id).ToList();
                var owner = Vet();
                if (secretBacks.Count > 0) owner.Road.Souvenirs.Add(secretBacks[0]);
                var withBack = Souvenirs.Catalogue(road, owner.Road);
                Check($"the {secretBacks.Count} secret backs ({string.Join(", ", secretBacks)}) aren't in the stand; one owned makes {withBack.Count(x => x.Kind == "back")} backs, it alone owned, at no price",
                    secretBacks.Count == 4 && !cat.Any(x => secretBacks.Contains(x.Id)) && withBack.Count(x => x.Kind == "back") == 9 && withBack.Count == cat.Count + 1
                    && withBack.Where(x => x.Owned).Select(x => x.Id).SequenceEqual(secretBacks.Take(1)) && withBack.Single(x => x.Id == secretBacks[0]).Price == 0);
                var tinted = Vet();
                if (secretTints.Count > 0) tinted.Road.Souvenirs.Add(secretTints[0]);
                var withTint = Souvenirs.Catalogue(road, tinted.Road);
                Check($"the {secretTints.Count} secret tint ({string.Join(", ", secretTints)}) isn't in the stand; owned, it makes {withTint.Count(x => x.Kind == "tint")} tints, it alone owned, at no price; no other kind is a secret's",
                    secretTints.SequenceEqual(new[] { "window-seat" }) && !cat.Any(x => secretTints.Contains(x.Id)) && withTint.Count(x => x.Kind == "tint") == 13 && withTint.Count == cat.Count + 1
                    && withTint.Where(x => x.Owned).Select(x => x.Id).SequenceEqual(secretTints) && withTint.Single(x => x.Id == secretTints[0]).Price == 0
                    && road.SouvenirSpecs.Count(x => x.Open.StartsWith("secret ", StringComparison.Ordinal)) == secretBacks.Count + secretTints.Count);
                var econ0 = Econ(p);
                string ledger0 = string.Join(",", p.DpSpent.Select(x => x.Key + x.Value)) + string.Join(",", p.DpEarned.Select(x => x.Key + x.Value));
                var pin = pins[0];
                p.Road.EverBeaten.Add(pin.Deck);
                bool cantAfford = !Souvenirs.Buy(p.Road, road, pin.Id);
                p.Road.EarnMiles(1000);
                var shutBack = Souvenirs.Catalogue(road, p.Road).First(x => x.Kind == "back" && !x.Open);
                bool locked = !Souvenirs.Buy(p.Road, road, shutBack.Id);
                bool equipUnowned = !Souvenirs.Equip(p.Road, road, "back", shutBack.Id);
                bool bought = Souvenirs.Buy(p.Road, road, pin.Id) && p.Road.Miles == 1000 - 40 && p.Road.MilesSpent == 40 && p.Road.Souvenirs.Contains(pin.Id);
                bool twice = !Souvenirs.Buy(p.Road, road, pin.Id) && p.Road.Miles == 960;
                var tint = Souvenirs.Catalogue(road, p.Road).FirstOrDefault(x => x.Kind == "tint");
                for (int r = 0; r < 4; r++) p.Road.RunsFinished++;
                tint = Souvenirs.Catalogue(road, p.Road).FirstOrDefault(x => x.Kind == "tint" && x.Open);
                bool tintBought = tint != null && Souvenirs.Buy(p.Road, road, tint.Id) && Souvenirs.Equip(p.Road, road, "tint", tint.Id) && p.Road.Equipped.GetValueOrDefault("tint") == tint.Id
                                  && Souvenirs.Equip(p.Road, road, "tint", null) && !p.Road.Equipped.ContainsKey("tint");
                string ledger1 = string.Join(",", p.DpSpent.Select(x => x.Key + x.Value)) + string.Join(",", p.DpEarned.Select(x => x.Key + x.Value));
                Check($"souvenirs: can't afford ({cantAfford}), locked ({locked}), bought once for Miles ({bought}, again {twice}), a tint opened by 4 finished runs bought, worn and cleared ({tintBought}); "
                      + $"an unowned one can't be equipped ({equipUnowned}); DP, the ledger, tokens and the collection never move",
                    cantAfford && locked && bought && twice && tintBought && equipUnowned && Econ(p) == econ0 && ledger0 == ledger1 && (!Br("souvenir")));
                var back = SaveLoad(p, "souvenirs");
                Check("souvenirs, the equipped slot and Miles come back from the save", back.Road.Souvenirs.SetEquals(p.Road.Souvenirs) && back.Road.Miles == p.Road.Miles && back.Road.MilesSpent == 40 + (tint?.Price ?? 0));

                var b = Vet(dp: 121_000);
                var rowsB = new List<string>();
                bool busOk = true;
                for (int stage = 1; stage <= 5; stage++)
                {
                    int dp0 = b.Dp, spent0 = b.DpSpent.GetValueOrDefault(Ledger.RoadBus);
                    busOk &= RoadPlay.PayBus(b, road) && b.Road.BusStage == stage && dp0 - b.Dp == road.BusStages.First(x => x.Stage == stage).Dp
                             && b.DpSpent.GetValueOrDefault(Ledger.RoadBus) - spent0 == dp0 - b.Dp && Ledger.Net(b) == b.Dp - Profile.StartingDp;
                    rowsB.Add($"{stage}: {dp0 - b.Dp:N0}");
                }
                int dp5 = b.Dp;
                busOk &= !RoadPlay.PayBus(b, road) && b.Dp == dp5 && b.Road.BusStage == 5;
                var poor = Vet(dp: 9_999);
                busOk &= !RoadPlay.PayBus(poor, road) && poor.Dp == 9_999 && poor.Road.BusStage == 0;
                Check($"the bus: five stages paid in order through {Ledger.RoadBus} ({string.Join(", ", rowsB)}), no sixth, refused at 9,999 DP, never Miles; the ledger balances",
                    busOk && b.Road.Miles == 0 && b.Road.MilesEarned == 0);
                Check($"bus stage 1 opens the 2 posters: {road.OpenPosters(0).Count} -> {road.OpenPosters(1).Count}; stage 4 the 2 champions ({road.OpenChampions(3).Count} -> {road.OpenChampions(4).Count})",
                    road.OpenPosters(0).Count == 11 && road.OpenPosters(1).Count == 13 && road.OpenChampions(3).Count == 8 && road.OpenChampions(4).Count == 10);
            }

            // ---- 11. Route codes --------------------------------------------------------------------------------------------
            Console.WriteLine("\nRoute codes:");
            {
                var p = Vet(dp: 200_000);
                string code = "KITBUS";
                string? shut = RoadPlay.Blocked(p, road, 0, code);
                RoadPlay.PayBus(p, road); RoadPlay.PayBus(p, road);
                var q = Vet(dp: 200_000);
                q.Collection.Salt ^= 0xFFFF;
                RoadPlay.PayBus(q, road); RoadPlay.PayBus(q, road);
                string d1 = RoadPlay.Preview(p, road, 0, code).Describe(), d2 = RoadPlay.Preview(q, road, 0, code).Describe();
                Check($"route codes need bus stage 2 (\"{shut}\"); the same code gives the same route on another save", shut != null && RoadPlay.Blocked(p, road, 0, code) == null && d1 == d2);
                var econ0 = Econ(p);
                int miles0 = p.Road.Miles, maxRank0 = p.Road.MaxRank, run0 = p.Road.RunNumber;
                p.Road.MaxRank = 0;
                var a = Begin(p, 0, code)!;
                int dpAfterStart = p.Dp;
                var last = WinOut(p, greedy: true, unlocks);
                Check($"a route-code run pays no fare ({econ0.dp - dpAfterStart}) and its clear ({last?.RunCleared}) pays no Miles ({p.Road.Miles - miles0}), no Log ({p.Road.Log.Count}), "
                      + $"no rank ({p.Road.MaxRank}), no keepsake ({AlbumRoad.Earned(p, 0)}); DP and the collection unchanged",
                    a != null && a.RouteCode && econ0.dp - dpAfterStart == (Br("routecode") ? road.Fare(0) : 0) && last?.RunCleared == true && p.Road.Miles == miles0 && p.Road.Log.Count == 0
                    && p.Road.MaxRank == 0 && !p.Road.Cleared.Contains(0) && !AlbumRoad.Earned(p, 0) && Econ(p) == econ0 && last.Keepsake == null);
            }

            // ---- 12. Live duels -----------------------------------------------------------------------------------------------
            Console.WriteLine("\nLive duels:");
            {
                var p = Vet();
                var a = Begin(p, 0)!;
                ToDuel(p);
                RoadPlay.Next(p.Road, road, roster);
                RoadPlay.BeginDuel(p.Road);
                bool live = p.Road.LiveDuel != null && p.LiveDuel == null;
                var back = SaveLoad(p, "live");
                var econ0 = Econ(back);
                int strikes0 = back.Road.Active!.Strikes;
                var settled = RoadPlay.SettleLive(back, road);
                Check($"a road duel left mid-way is saved as live (roadlive, never Profile.LiveDuel) and settles at load as one strike ({strikes0} -> {back.Road.Active?.Strikes}), 0 DP, "
                      + "the live mark cleared; settling again does nothing",
                    live && settled != null && back.Road.Active?.Strikes == strikes0 - 1 + (Br("live") ? 1 : 0) && back.Road.LiveDuel == null && Econ(back) == econ0
                    && RoadPlay.SettleLive(back, road) == null);
                // Live duels block each other both ways.
                var other = Vet();
                other.LiveDuel = new LiveDuel { Kind = LiveDuels.Ladder, Guest = "rung.rhea" };
                string? byLive = RoadPlay.Blocked(other, road, 0);
                var ante = Vet();
                ante.AnteLive = new AnteLive();
                string? byAnte = RoadPlay.Blocked(ante, road, 0);
                var br = Vet();
                br.Bracket = new Bracket { LiveMatch = 0 };
                string? byBracket = RoadPlay.Blocked(br, road, 0);
                Check($"a road run can't start beside a live duel (\"{byLive}\"), a held alley stake (\"{byAnte}\") or a live bracket match (\"{byBracket}\")",
                    byLive != null && byAnte != null && byBracket != null && !Br("blocked"));
                // The mirror: with a road duel live, the alley's Hold refuses (its one-line guard).
                var mirror = AlleyMirror(cards, root, printings, roster, p);
                var library = Library.Load(Path.Combine(root, "campaign", Library.CupsFile), roster, circuits);
                var locals = Vet();
                for (int m = 0; m < library.Cups[0].Matches.Count; m++) locals.LibraryWins[library.Key(0, m)] = 1;
                string? localsFree = Brackets.EnterBlocked(locals, library, 0);
                locals.Road.LiveDuel = "1.1.0";
                string? localsLive = Brackets.EnterBlocked(locals, library, 0), helper = LiveDuels.RoadBlocked(locals);
                Check($"the mirror: with a road duel live the alley won't hold a stake ({mirror}), a Locals bracket won't open (\"{localsLive}\"; without it: \"{localsFree ?? "open"}\"), "
                      + $"and LiveDuels.RoadBlocked says so for the app's other duel starts (\"{helper}\")",
                    mirror == "refused" && localsFree == null && localsLive != null && helper != null && LiveDuels.RoadBlocked(Vet()) == null);
            }

            // ---- 13. New Game+, old saves, byte-identical -------------------------------------------------------------------
            Console.WriteLine("\nSaves:");
            {
                var p = Vet(dp: 500_000);
                Begin(p, 0);
                WinOut(p, greedy: true);
                RoadPlay.PayBus(p, road);
                Begin(p, 1);
                Duel(p, 0, greedy: true);
                p.Road.EarnMiles(500);
                ToDuel(p);
                RoadPlay.Next(p.Road, road, roster);
                RoadPlay.BeginDuel(p.Road);
                string before = StateText(p);
                p.NewGamePlus();
                if (Br("ngplus")) p.Road.Miles++;
                string after = StateText(p);
                Check($"New Game+ keeps everything on the Road: rank {p.Road.MaxRank}, Log {p.Road.Log.Count}, Miles {p.Road.Miles}, bus {p.Road.BusStage}, run {p.Road.RunNumber}, "
                      + $"the run in progress and its live duel (state text identical, {before.Split('\n').Length} lines)",
                    before == after && p.Road.Active != null && p.Road.LiveDuel != null && p.Road.MaxRank >= 1);
                var plain = Vet(dp: 5000, maxRank: 0);
                plain.Seen.Add("novice");
                var path1 = Path.Combine(scratch, "plain.txt");
                plain.Save(path1, backup: false);
                var plainBack = Profile.Load(path1)!;
                if (Br("bytes")) plainBack.Road.RunNumber = 1;
                var path2 = Path.Combine(scratch, "plain2.txt");
                plainBack.Save(path2, backup: false);
                var plainLines = File.ReadAllLines(path2).Where(l => l.StartsWith(RoadState.Prefix)).ToList();
                Check($"a save with no Road data re-saves byte-identical and has no road line ({plainLines.Count}; the state is default: {plainBack.Road.IsDefault})",
                    File.ReadAllBytes(path1).SequenceEqual(File.ReadAllBytes(path2)) && plainLines.Count == 0 && plainBack.Road.IsDefault);
                var roadSave = SaveLoad(p, "full");
                var path3 = Path.Combine(scratch, "full2.txt");
                roadSave.Save(path3, backup: false);
                Check($"a save with a run in progress round-trips byte for byte, Road lines and all ({File.ReadAllLines(path3).Count(l => l.StartsWith("road"))} road lines)",
                    File.ReadAllBytes(Path.Combine(scratch, "full.txt")).SequenceEqual(File.ReadAllBytes(path3)) && StateText(roadSave) == StateText(p));
                // A real save from before the Road (read only: copied into the scratch folder).
                var oldSource = new[] { Path.Combine(root, "build", "qa-road-c", "old-save", "profile.txt"), Path.Combine(root, "build", "road-page-savecopy", "mods-before", "save", "profile.txt") }
                    .FirstOrDefault(File.Exists);
                if (oldSource == null) Console.WriteLine("  (no pre-Road save on this machine: the old-save line is skipped)");
                else
                {
                    var oldPath = Path.Combine(scratch, "old.txt");
                    File.Copy(oldSource, oldPath);
                    var old = Profile.Load(oldPath);
                    var r1 = Path.Combine(scratch, "old-1.txt");
                    old?.Save(r1, backup: false);
                    var oldAgain = old != null ? Profile.Load(r1) : null;
                    var r2 = Path.Combine(scratch, "old-2.txt");
                    oldAgain?.Save(r2, backup: false);
                    Check($"a real pre-Road save ({Path.GetRelativePath(root, oldSource)}, {File.ReadAllLines(oldSource).Length} lines) loads with a default Road (open: {old != null && road.IsOpen(old)}, "
                          + "invite due: " + (old != null && road.OpenDue(old)) + "), writes no road line, and re-saves byte-identical",
                        old != null && old.Road.IsDefault && !File.ReadAllLines(r1).Any(l => l.StartsWith("road")) && File.ReadAllBytes(r1).SequenceEqual(File.ReadAllBytes(r2))
                        && !File.ReadAllLines(oldSource).Any(l => l.StartsWith("road")));
                }
                var bad = new RoadState();
                bool skipped = bad.ReadLine("road", new[] { "x", "y" }) && bad.ReadLine("roadrun", new[] { "phase=Nope" }) && !bad.ReadLine("ladwin", new[] { "a", "1" });
                Check("malformed road lines are skipped (no throw), and other lines aren't the Road's", skipped);
            }

            // ---- 14. The Album wiring and the keepsake (ROAD-PAGE-SPEC) ------------------------------------------------------
            Console.WriteLine("\nThe Album's Road page:");
            {
                var story = Story.Load(Path.Combine(root, "campaign", "story.txt"));
                var invite = story.Scenes.FirstOrDefault(sc => sc.Id == Road.InviteScene);
                bool standIn = invite == null;
                invite ??= Story.Parse($"scene: {Road.InviteScene}\nwhen: {Road.OpenEvent}\nplace: corkboard\n-: Stand-in.\n").Scenes[0];
                var p = Vet();
                bool shutBefore = !AlbumRoad.IsOpen(p);
                var pending = standIn ? Story.Parse($"scene: {invite.Id}\nwhen: {invite.Trigger}\n-: x\n").Pending(p, new[] { Road.OpenEvent }) : story.Pending(p, new[] { Road.OpenEvent });
                Story.MarkSeen(p, invite);
                Check($"marking the invite scene seen through Story.MarkSeen ({(standIn ? "a stand-in: road-invite isn't in story.txt yet" : "the real road-invite from story.txt")}, "
                      + $"when: {invite.Trigger}) opens the Album's Road page (AlbumRoad.IsOpen {!shutBefore} -> {AlbumRoad.IsOpen(p)}) and ends the open event",
                    shutBefore && AlbumRoad.IsOpen(p) && invite.Trigger == Road.OpenEvent && pending.Any(x => x.Id == Road.InviteScene) && !road.OpenDue(p));
                var spreads = SpreadCatalog.Load(Path.Combine(root, "campaign", SpreadCatalog.FileName));
                var pageSpread = spreads.Get(AlbumRoad.SpreadId)!;
                SpreadContext Ctx(Profile x) => new SpreadContext { Level = x.Level, ShopYear = 2026, LibraryOpen = x.LibraryOpen, ScenesSeen = x.Seen, SignatureOf = unlocks.SignatureOf, Cards = cards };
                SpreadPage Page(Profile x) => AlbumSpreads.Match(x, pageSpread, AlbumIndex.Build(x, cards, printings, catalog, null, 2026, new HashSet<int>(), _ => 0), Ctx(x));
                string Pockets(SpreadPage page) => string.Join(" ", page.Pockets.Select(x => x.Copy != null ? x.Copy.Id.ToString() : x.Sealed ? "#" : "-"));
                foreach (int rank in new[] { 0, 3 })
                {
                    p.Road.MaxRank = Math.Max(p.Road.MaxRank, rank);
                    var econ0 = Econ(p);
                    string ledger0 = string.Join(",", p.DpSpent.OrderBy(x => x.Key).Select(x => x.Key + x.Value)) + "|" + string.Join(",", p.DpEarned.OrderBy(x => x.Key).Select(x => x.Key + x.Value));
                    Begin(p, rank);
                    int dpAfterFare = p.Dp, copies0 = p.Collection.Total;
                    var clear = WinOut(p, greedy: true, unlocks);
                    var reward = road.RewardFor(rank)!;
                    var copy = AlbumRoad.CopyOf(p, rank);
                    var page = Page(p);
                    string ledger1 = string.Join(",", p.DpSpent.OrderBy(x => x.Key).Select(x => x.Key + x.Value)) + "|" + string.Join(",", p.DpEarned.OrderBy(x => x.Key).Select(x => x.Key + x.Value));
                    Check($"the first clear of RR{rank} through RoadPlay.RecordDuel with real CardUnlocks gives exactly one copy carrying road:{rank} ({copy?.Code} {cards.Get(copy?.Code ?? 0)?.Name}, "
                          + $"{copy?.Rarity}, Paid {copy?.Paid}; the result's Keepsake #{clear?.Keepsake?.Id}); AlbumRoad.Earned, CopyOf and the spread show pocket {rank} filled and no other ({Pockets(page)})",
                        clear?.RunCleared == true && copy != null && copy.Code == reward.Code && copy.Rarity == reward.Rarity && copy.Paid == 0 && clear.Keepsake?.Id == copy.Id
                        && p.Collection.Total - copies0 == 1 - (Br("keepsake") ? 1 : 0) && AlbumRoad.Earned(p, rank) && page.Pockets[rank].Copy?.Id == copy.Id
                        && page.Pockets.Where(x => x.Slot != rank && x.Copy != null).All(x => x.Copy!.Keepsake.StartsWith(Keepsakes.RoadPrefix) && x.RoadRank != rank)
                        && page.Pockets.Count(x => x.Copy != null) == p.Road.Cleared.Count);
                    Check($"DP and the ledger are unchanged by the grant (only the fare moved: {econ0.dp - dpAfterFare}; after the clear {dpAfterFare - p.Dp}); tokens, EXP, wins and duels too",
                        p.Dp == dpAfterFare && econ0.dp - dpAfterFare == road.Fare(rank) && ledger1 != ledger0 && p.DpSpent.GetValueOrDefault(Ledger.RoadFare) > 0
                        && !p.DpEarned.Keys.Any(k => k.StartsWith("road")) && (Econ(p).tokens, Econ(p).exp, Econ(p).wins, Econ(p).duels) == (econ0.tokens, econ0.exp, econ0.wins, econ0.duels));
                }
                // A second clear of the same rank gives nothing more.
                int copiesA = p.Collection.Total;
                Begin(p, 0);
                var again = WinOut(p, greedy: true, unlocks);
                Check($"a second clear of RR0 gives nothing more ({p.Collection.Total - copiesA} copies, keepsake {again?.Keepsake?.Id.ToString() ?? "none"})",
                    again?.RunCleared == true && p.Collection.Total == copiesA + (Br("keepsake-again") ? 1 : 0) && again.Keepsake == null && p.Collection.All.Count(c => c.Keepsake == AlbumRoad.KeepsakeId(0)) == 1);
                // Save and load from the file: the pocket is still filled with the same copy id.
                var before = Pockets(Page(p));
                var copy0 = AlbumRoad.CopyOf(p, 0)!.Id;
                var back = SaveLoad(p, "album");
                Check($"after a save and load from the file the pockets are still filled with the same copy ids ({before} / {Pockets(Page(back))})",
                    Pockets(Page(back)) == before && AlbumRoad.CopyOf(back, 0)?.Id == copy0 && AlbumRoad.IsOpen(back) && AlbumRoad.Earned(back, 3));
                // With no unlocks passed, a first clear still counts; the keepsake comes the next time the rank is cleared with unlocks (gated on Keepsakes.Given, not Cleared).
                var nu = Vet();
                Begin(nu, 2);
                var noUnlocks = WinOut(nu, greedy: true, null);
                bool countedWithout = noUnlocks?.RunCleared == true && nu.Road.Cleared.Contains(2) && !AlbumRoad.Earned(nu, 2);
                Begin(nu, 2);
                var withUnlocks = WinOut(nu, greedy: true, unlocks);
                Check($"a first clear with no CardUnlocks still counts (Cleared {countedWithout}); the keepsake comes on the next clear with them ({withUnlocks?.Keepsake != null})",
                    countedWithout && withUnlocks?.Keepsake != null && AlbumRoad.Earned(nu, 2));
            }

            // ---- 15. One result per duel, broken saves, Kit's line, late boons, brackets (fix round) -----------------------------
            Console.WriteLine("\nOne result per duel:");
            {
                // RecordDuel with no BeginDuel changes nothing.
                var p = Vet();
                Begin(p, 0);
                ToDuel(p);
                RoadPlay.Next(p.Road, road, roster);
                if (Br("nobegin")) RoadPlay.BeginDuel(p.Road);
                string before = StateText(p);
                var none = RoadPlay.RecordDuel(p, road, 1, unlocks);
                Check($"RecordDuel with no BeginDuel changes nothing (strikes {p.Road.Active?.Strikes}, phase {p.Road.Active?.Phase}, the save's Road lines identical)",
                    StateText(p) == before && !none.Won && !none.RunOver && none.StrikesLeft == 0 && p.Road.Active?.Strikes == 3);
                // One BeginDuel, two results: the second (a loss, then a win) changes nothing.
                RoadPlay.BeginDuel(p.Road);
                RoadPlay.RecordDuel(p, road, 1, unlocks);
                string afterLoss = StateText(p);
                if (Br("twice")) RoadPlay.BeginDuel(p.Road);
                RoadPlay.RecordDuel(p, road, 1, unlocks);
                bool lossOnce = StateText(p) == afterLoss && p.Road.Active?.Strikes == 2;
                RoadPlay.BeginDuel(p.Road);
                var won = RoadPlay.RecordDuel(p, road, 0, unlocks);
                string afterWin = StateText(p);
                int milesWin = p.Road.Miles;
                if (Br("twice")) { RoadPlay.Swap(p.Road, road, null); while (p.Road.Active?.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(p.Road, road, null); ToDuel(p); RoadPlay.BeginDuel(p.Road); }
                var again = RoadPlay.RecordDuel(p, road, 0, unlocks);
                Check($"one BeginDuel takes one result: a second loss costs no second strike ({p.Road.Active?.Strikes}), a second win pays no second Miles ({milesWin}) and leaves the phase ({p.Road.Active?.Phase})",
                    lossOnce && won.Won && !again.Won && StateText(p) == afterWin && p.Road.Miles == milesWin && p.Road.Active?.Phase == RoadPhase.Swap);
                // RR10: after Kit's first deck is beaten, a repeated win doesn't beat the second deck, clear the rank or give the keepsake.
                var ten = Vet();
                var tena = Begin(ten, 10)!;
                ReachStop(ten, 6);
                ToDuel(ten);
                RoadPlay.Next(ten.Road, road, roster);
                RoadPlay.BeginDuel(ten.Road);
                var firstDeck = RoadPlay.RecordDuel(ten, road, 0, unlocks);
                string mid = StateText(ten);
                int copies = ten.Collection.Total;
                if (Br("twice")) RoadPlay.BeginDuel(ten.Road);
                var repeat = RoadPlay.RecordDuel(ten, road, 0, unlocks);
                bool held = !repeat.RunCleared && repeat.Keepsake == null && StateText(ten) == mid && tena.KitIndex == 1 && !ten.Road.Cleared.Contains(10)
                            && ten.Collection.Total == copies && !AlbumRoad.Earned(ten, 10);
                RoadPlay.BeginDuel(ten.Road);
                var real = RoadPlay.RecordDuel(ten, road, 0, unlocks);
                Check($"RR10: after Kit's first deck falls (KitIndex {tena.KitIndex}), a repeated result doesn't beat the second deck, clear the rank or give road:10 ({held}); "
                      + $"a BeginDuel for the second deck then does ({real.RunCleared}, keepsake {real.Keepsake != null})",
                    firstDeck.Won && !firstDeck.RunCleared && held && real.RunCleared && real.Keepsake != null && AlbumRoad.Earned(ten, 10));
                // SettleLive acts once, also across a second save and load.
                var l = Vet();
                Begin(l, 0);
                ToDuel(l);
                RoadPlay.Next(l.Road, road, roster);
                RoadPlay.BeginDuel(l.Road);
                var lb = SaveLoad(l, "settle1");
                var first = RoadPlay.SettleLive(lb, road);
                int strikes1 = lb.Road.Active?.Strikes ?? -1;
                var second = RoadPlay.SettleLive(lb, road);
                var lc = SaveLoad(lb, "settle2");
                var third = RoadPlay.SettleLive(lc, road);
                Check($"SettleLive acts once: one strike ({strikes1}), then nothing, also after another save and load ({lc.Road.Active?.Strikes})",
                    first != null && strikes1 == 2 && second == null && third == null && lc.Road.Active?.Strikes == 2 && lc.Road.LiveDuel == null);

                // A truncated roadrun/roadroute block loads as no run at all.
                var t = Vet();
                Begin(t, 0);
                Duel(t, 0, greedy: true);
                ToDuel(t);
                RoadPlay.Next(t.Road, road, roster);
                RoadPlay.BeginDuel(t.Road);
                int finished = t.Road.RunsFinished, runNo = t.Road.RunNumber;
                var full = Path.Combine(scratch, "truncate.txt");
                t.Save(full, backup: false);
                var lines = File.ReadAllLines(full).ToList();
                int lastRoute = lines.FindLastIndex(x => x.StartsWith("roadroute "));
                int cut = lines.FindIndex(x => x.StartsWith("roadroute stop 4"));
                var truncated = lines.Where((x, i) => !(x.StartsWith("roadroute ") && i >= cut && i <= lastRoute)).ToList();
                var cutPath = Path.Combine(scratch, "truncated.txt");
                File.WriteAllLines(cutPath, truncated);
                var tb = Profile.Load(cutPath)!;
                var r1 = Path.Combine(scratch, "truncated-1.txt"); tb.Save(r1, backup: false);
                var r2 = Path.Combine(scratch, "truncated-2.txt"); Profile.Load(r1)!.Save(r2, backup: false);
                Check($"a save with its roadroute block cut after stop 3 ({lines.Count - truncated.Count} lines gone) loads with no run and no live duel, may start a new run "
                      + $"({RoadPlay.Blocked(tb, road, 0) ?? "not blocked"}), RunsFinished {tb.Road.RunsFinished} (was {finished}), run {tb.Road.RunNumber}, and re-saves stably",
                    cut > 0 && tb.Road.Active == null && tb.Road.LiveDuel == null && RoadPlay.Blocked(tb, road, 0) == null && tb.Road.RunsFinished == finished
                    && tb.Road.RunNumber == runNo && File.ReadAllBytes(r1).SequenceEqual(File.ReadAllBytes(r2)) && !File.ReadAllLines(r1).Any(x => x.StartsWith("roadrun") || x.StartsWith("roadroute")));

                // Kit's line: the passed-up pool for a wall deck shown and refused; the fallback pool only for a deck never shown.
                bool FromPool(string line, string pool) => road.Lines(pool).Any(tpl =>
                    System.Text.RegularExpressions.Regex.IsMatch(line, "^" + System.Text.RegularExpressions.Regex.Escape(tpl).Replace(@"\{deck}", ".*").Replace(@"\{deck2}", ".*").Replace(@"\{town}", ".*") + "$"));
                int refusedWall = 0, refusedWrong = 0, neverShown = 0, neverWrong = 0;
                for (int run = 0; run < 30; run++)
                {
                    foreach (bool take in new[] { false, true })
                    {
                        var k = Vet();
                        var ka = Begin(k, take ? 1 : 0)!;
                        if (!ReachStop(k, 5)) continue;
                        ToDuel(k);
                        RoadPlay.Next(k.Road, road, roster); RoadPlay.BeginDuel(k.Road); RoadPlay.RecordDuel(k, road, 0);
                        var wall = ka.Route.Stops[4].Wall;
                        if (take) ka.PassedUp.Clear(); // nothing passed up before: with the one wall deck taken, Kit can only field a deck never shown
                        RoadPlay.Swap(k.Road, road, take ? wall[0] : null);
                        while (k.Road.Active?.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(k.Road, road, null);
                        if (ka.Stop != 6 || ka.KitDecks.Count != 1) continue;
                        var line = RoadPlay.KitLine(k.Road, road);
                        var kd = ka.KitDecks[0];
                        var shown = ka.Route.StartOffer.Concat(ka.Route.RerollOffer).Concat(ka.Route.Stops.SelectMany(x => x.Wall.Concat(x.Seats.Where(y => y.Kind != RoadSeatKind.Kit).Select(y => y.Deck)))).ToHashSet();
                        if (!take && ka.Route.Stops.Any(x => x.Wall.Contains(kd)) && ka.PassedUp.Contains(kd)) { refusedWall++; if (!FromPool(line, "road-kit")) refusedWrong++; }
                        if (take) { neverShown++; if (shown.Contains(kd) || !FromPool(line, "road-kit-fallback")) neverWrong++; }
                    }
                }
                Check($"Kit's line: a wall deck shown and refused gets the passed-up line ({refusedWall} runs, {refusedWrong} wrong); with nothing passed up Kit fields a deck never shown, "
                      + $"with the fallback line ({neverShown} runs, {neverWrong} wrong)",
                    refusedWall > 0 && refusedWrong == 0 && neverShown > 0 && neverWrong == 0);

                // No fork boon (Scouting Report, Detour, Long Way Round) after stop 5's win; offered before it.
                int late = 0, lateOffers = 0, early = 0;
                var b = Vet(dp: 2_000_000);
                for (int s3 = 0; s3 < 3; s3++) RoadPlay.PayBus(b, road);
                var forkBoons = new[] { "scout", "detour", "longway" };
                for (int run = 0; run < 40; run++)
                {
                    if (b.Road.Active != null) RoadPlay.Forfeit(b);
                    Begin(b, 0);
                    for (int g = 0; g < 30 && b.Road.Active is RoadProgress ba; g++)
                    {
                        if (ba.Phase == RoadPhase.Boon)
                        {
                            var offer = RoadPlay.BoonOffer(b.Road, road);
                            if (ba.Stop == 5) { lateOffers++; late += offer.Count(forkBoons.Contains); }
                            else early += offer.Count(forkBoons.Contains);
                            RoadPlay.TakeBoon(b.Road, road, null);
                        }
                        else if (ba.Phase == RoadPhase.Fork) RoadPlay.PickSeat(b.Road, road, RoadPlay.Seats(b.Road, road)[0].Kind);
                        else if (ba.Phase == RoadPhase.Duel) { RoadPlay.Next(b.Road, road, roster); RoadPlay.BeginDuel(b.Road); RoadPlay.RecordDuel(b, road, 0); }
                        else if (ba.Phase == RoadPhase.Swap) RoadPlay.Swap(b.Road, road, null);
                        if (b.Road.Active?.Stop == 6) break;
                    }
                }
                Check($"no fork boon after stop 5's win ({late} in {lateOffers} offers at stop 5, bus stage 3); they are offered before it ({early})", lateOffers >= 30 && late == 0 && early > 0);

                // A bracket match won't start while a road duel is live.
                var library = Library.Load(Path.Combine(root, "campaign", Library.CupsFile), roster, circuits);
                var ratings = DeckRatings.Load(Path.Combine(root, "campaign", DeckRatings.FileName));
                var bp = Vet();
                for (int m = 0; m < library.Cups[0].Matches.Count; m++) bp.LibraryWins[library.Key(0, m)] = 1;
                var bracket = Brackets.EnterLocals(bp, library, 0, ratings, "goat-control");
                uint seedLive = 0, seedFree = 0;
                int liveMatch = -2;
                if (bracket != null)
                {
                    bp.Road.LiveDuel = "1.1.Low.0";
                    seedLive = Brackets.StartYours(bp, bracket);
                    liveMatch = bracket.LiveMatch;
                    bp.Road.LiveDuel = null;
                    seedFree = Brackets.StartYours(bp, bracket);
                }
                Check($"Brackets.StartYours(Profile, Bracket) refuses while a road duel is live (seed {seedLive}, live match {liveMatch}) and starts once it isn't (seed {seedFree})",
                    bracket != null && seedLive == 0 && liveMatch == -1 && seedFree != 0 && bracket.LiveMatch >= 0);
            }

            // ---- 16. Kit's own deck after Rank 10 (JAK-28, docs/dev/KIT-DECK-SPEC-2026-11-30.md) --------------------------------
            Console.WriteLine("\nKit's own deck (JAK-28):");
            {
                var kit = roster.First(r => r.Id == TagPartners.ShopRegularId);
                var synchron = kit.Decks[0];
                var lend = new[] { "your-deck", "my other deck" };
                var none = new[] { "your-deck" };
                string Choices(Profile x, string[] yours) => string.Join(", ", TagPartners.DeckChoices(kit, circuits, x, yours));
                // The deck: a .ydk of 40 + 15 cards, every id in the card data.
                var own = deckFiles.TryGetValue(TagPartners.KitOwnDeck, out var ownFile) ? Deck.LoadYdk(ownFile) : null;
                var ids = own == null ? new List<uint>() : own.Main.Concat(own.Extra).Distinct().ToList();
                Check($"Kit's own deck {TagPartners.KitOwnDeck}.ydk: {own?.Main.Count} main, {own?.Extra.Count} extra, titled \"{own?.Note("title")}\", "
                      + $"{ids.Count(c => cards.Get(c) == null)} ids missing from the card data; not in the Road's pool ({road.Deck(TagPartners.KitOwnDeck) != null})",
                    own != null && own.Main.Count == 40 && own.Extra.Count == 15 && ids.All(c => cards.Get(c) != null) && own.Note("title").Length > 0
                    && road.Deck(TagPartners.KitOwnDeck) == null && TagPartners.OwnDeckRank == 10);

                // Before Rank 10: nothing changes (ranks 0-9 cleared, keepsakes and all).
                var p = Vet();
                p.Deck = "your-deck";
                for (int r = 0; r < TagPartners.OwnDeckRank; r++) { p.Road.Cleared.Add(r); p.Seen.Add(Keepsakes.SeenKey(AlbumRoad.KeepsakeId(r))); }
                if (Br("kitdeck")) p.Road.Cleared.Add(TagPartners.OwnDeckRank);
                var lentBefore = Choices(p, lend);
                var noneBefore = Choices(p, none);
                var bondBefore = TagPartners.Bond(kit, p);
                Check($"before Rank 10 (ranks 0-9 cleared) Kit's choices are as they were: lent [{lentBefore}], with no other deck [{noneBefore}], bond \"{bondBefore}\"",
                    !TagPartners.HasOwnDeck(p) && lentBefore == "my other deck" && noneBefore == synchron && TagPartners.DeckFor(kit, circuits, p, none) == synchron
                    && bondBefore == "plays one of your other decks, or any recipe you've unlocked");

                // Clearing Rank 10 for real (RoadPlay.RecordDuel with CardUnlocks) gives Kit the deck, and moves no DP.
                var q = Vet();
                q.Deck = "your-deck";
                int dpBefore = q.Dp;
                Begin(q, TagPartners.OwnDeckRank);
                int dpAfterFare = q.Dp;
                var clear = WinOut(q, greedy: true, unlocks);
                var lentAfter = Choices(q, lend);
                var noneAfter = Choices(q, none);
                Check($"clearing Rank 10 ({clear?.RunCleared}) gives Kit their own deck: lent [{lentAfter}], with no other deck [{noneAfter}] (Kit's default: "
                      + $"{TagPartners.DeckFor(kit, circuits, q, none)}); no DP moves but the fare ({dpBefore - dpAfterFare}, then {dpAfterFare - q.Dp})",
                    clear?.RunCleared == true && TagPartners.HasOwnDeck(q) && lentAfter == "my other deck, " + TagPartners.KitOwnDeck
                    && noneAfter == TagPartners.KitOwnDeck + ", " + synchron && TagPartners.DeckFor(kit, circuits, q, none) == TagPartners.KitOwnDeck
                    && TagPartners.DeckFor(kit, circuits, q, lend) == "my other deck" && q.Dp == dpAfterFare);
                Check($"Kit's lines: with their own deck \"{TagPartners.Greeting(kit, TagPartners.KitOwnDeck, "Kit's Swordsouls", false, q)}\"; Synchrons still the intro; "
                      + $"a lent deck still \"Your deck, my hands\"; bond \"{TagPartners.Bond(kit, q)}\"",
                    TagPartners.Greeting(kit, TagPartners.KitOwnDeck, "Kit's Swordsouls", false, q) == TagPartners.OwnDeckLine
                    && TagPartners.Greeting(kit, synchron, "Synchron", false) == kit.Intro
                    && TagPartners.Greeting(kit, "my other deck", "My Other Deck", true).EndsWith("Your deck, my hands.")
                    && TagPartners.Bond(kit, q).Contains("their own deck") && TagPartners.Playing(kit, q).Skill == TagPartners.Playing(kit, p).Skill);

                // Free play, or a save before Rank 10: the deck is just a built-in deck, and Kit says the partner line, never the own-deck one.
                string noProfile = TagPartners.Greeting(kit, TagPartners.KitOwnDeck, "Kit's Swordsouls", false), early = TagPartners.Greeting(kit, TagPartners.KitOwnDeck, "Kit's Swordsouls", false, p);
                Check($"free play or before Rank 10, Kit holding {TagPartners.KitOwnDeck} says the partner line (no profile: \"{noProfile}\"; before: \"{early}\")",
                    noProfile == kit.PartnerLine && early == kit.PartnerLine && noProfile != TagPartners.OwnDeckLine);

                // You pick it (or keep lending): the pick is kept through a save, and the deck survives a save and a reload.
                q.PartnerDecks[kit.Id] = TagPartners.KitOwnDeck;
                var back = SaveLoad(q, "kit-own");
                Check($"after a save and load: Kit still has the deck (cleared [{string.Join(" ", back.Road.Cleared.OrderBy(x => x))}]), the pick stays "
                      + $"({TagPartners.DeckFor(kit, circuits, back, lend)}), and lending again still works",
                    TagPartners.HasOwnDeck(back) && TagPartners.DeckFor(kit, circuits, back, lend) == TagPartners.KitOwnDeck
                    && Choices(back, lend) == lentAfter && Choices(back, none) == noneAfter);
                back.PartnerDecks[kit.Id] = "my other deck";
                Check("picking a lent deck again brings it back (the own deck is offered, not forced)", TagPartners.DeckFor(kit, circuits, back, lend) == "my other deck");

                // New Game+ keeps it (the Road's progress stays).
                back.NewGamePlus();
                var ng = SaveLoad(back, "kit-own-ng");
                Check($"New Game+ keeps Kit's own deck (cycle {ng.Cycle}; choices with no other deck [{Choices(ng, none)}])",
                    ng.Cycle == 1 && TagPartners.HasOwnDeck(ng) && Choices(ng, none) == noneAfter);

                // Either record is enough: a clear with no CardUnlocks (Cleared only), or the keepsake's Seen key alone.
                var c1 = Vet();
                Begin(c1, TagPartners.OwnDeckRank);
                var bare = WinOut(c1, greedy: true, null);
                var k1 = Vet();
                k1.Seen.Add(Keepsakes.SeenKey(AlbumRoad.KeepsakeId(TagPartners.OwnDeckRank)));
                Check($"either record is enough: Rank 10 cleared with no keepsake given ({bare?.RunCleared}, {TagPartners.HasOwnDeck(c1)}); the keepsake's Seen key alone ({TagPartners.HasOwnDeck(k1)})",
                    bare?.RunCleared == true && !AlbumRoad.Earned(c1, TagPartners.OwnDeckRank) && TagPartners.HasOwnDeck(c1) && TagPartners.HasOwnDeck(k1));

                // A save without Road data: a fresh one, and the real pre-Road save copied into the scratch folder (read only).
                var plain = Vet(maxRank: 0);
                plain.Deck = "your-deck";
                var plainBack = SaveLoad(plain, "kit-plain");
                Check($"a save with no Road data loads with Kit as before ([{Choices(plainBack, lend)}] / [{Choices(plainBack, none)}])",
                    plainBack.Road.IsDefault && !TagPartners.HasOwnDeck(plainBack) && Choices(plainBack, lend) == "my other deck" && Choices(plainBack, none) == synchron);
                var oldSource = new[] { Path.Combine(root, "build", "qa-road-c", "old-save", "profile.txt"), Path.Combine(root, "build", "road-page-savecopy", "mods-before", "save", "profile.txt") }
                    .FirstOrDefault(File.Exists);
                if (oldSource == null) Console.WriteLine("  (no pre-Road save on this machine: the old-save line is skipped)");
                else
                {
                    var oldPath = Path.Combine(scratch, "kit-old.txt");
                    File.Copy(oldSource, oldPath);
                    var old = Profile.Load(oldPath);
                    var oldYours = old == null ? none : new[] { old.Deck };
                    Check($"a real pre-Road save ({Path.GetRelativePath(root, oldSource)}) loads with no own deck for Kit (Kit brings {(old == null ? "?" : TagPartners.DeckFor(kit, circuits, old, oldYours))})",
                        old != null && !TagPartners.HasOwnDeck(old) && TagPartners.DeckChoices(kit, circuits, old, oldYours).SequenceEqual(new[] { synchron }));
                }

                // The story beat: on the Rank 10 clear, right after Kit's last postcard.
                var story = Story.Load(Path.Combine(root, "campaign", "story.txt"));
                // The catch-up: a save that cleared Rank 10 (postcard seen) but never saw the own-deck scene gets it on the next Open.
                var cu = Vet();
                cu.Road.Cleared.Add(TagPartners.OwnDeckRank);
                cu.Seen.Add("postcard-10");
                bool dueBefore = TagPartners.OwnDeckSceneDue(cu), dueFresh = TagPartners.OwnDeckSceneDue(Vet());
                var caught = story.Pending(cu, new[] { TagPartners.OwnDeckEvent }).ToList();
                foreach (var sc in caught) Story.MarkSeen(cu, sc);
                var cuBack = SaveLoad(cu, "kit-catchup");
                Check($"a save with Rank 10 already cleared and the scene unseen is due its catch-up ({dueBefore}; a fresh save {dueFresh}); {TagPartners.OwnDeckEvent} plays "
                      + $"[{string.Join(", ", caught.Select(sc => sc.Id))}], then it's never due again, also after a save and load ({TagPartners.OwnDeckSceneDue(cuBack)}); the deck didn't wait on it",
                    dueBefore && !dueFresh && caught.Select(sc => sc.Id).SequenceEqual(new[] { TagPartners.OwnDeckScene }) && !TagPartners.OwnDeckSceneDue(cu)
                    && !TagPartners.OwnDeckSceneDue(cuBack) && TagPartners.HasOwnDeck(cuBack));
                var cu2 = Vet();
                cu2.Road.Cleared.Add(TagPartners.OwnDeckRank);
                var both = story.Pending(cu2, new[] { TagPartners.OwnDeckEvent }).Select(sc => sc.Id).ToList();
                Check($"quit before the postcard: the catch-up plays both, in order ({string.Join(", ", both)})",
                    TagPartners.OwnDeckSceneDue(cu2) && both.SequenceEqual(new[] { "postcard-10", TagPartners.OwnDeckScene }));
                var sp = Vet();
                var due = story.Pending(sp, new[] { Road.ClearPrefix + TagPartners.OwnDeckRank }).Select(sc => sc.Id).ToList();
                Check($"Rank 10's clear plays Kit's last postcard, then the own-deck scene ({string.Join(", ", due)})",
                    due.IndexOf("postcard-10") >= 0 && due.IndexOf("kit-own-deck") == due.IndexOf("postcard-10") + 1);
            }

            Console.WriteLine(failures == 0 ? $"\nRoad test: all {passed} checks passed." : $"\nRoad test: {passed} passed, {failures} failed.");
            return failures == 0 ? 0 : 1;

            // Starts runs at a rank until the wanted boon is offered after a win (losing once first when asked); the profile, or null after 40 runs.
            Profile? FindBoon(Profile p, int rank, string boon, bool loseFirst = false, int minStop = 1, int maxStop = 5, Func<int, bool>? stopOk = null)
            {
                for (int run = 0; run < 40; run++)
                {
                    if (p.Road.Active != null) RoadPlay.Forfeit(p);
                    if (Begin(p, rank) == null) return null;
                    if (loseFirst) Duel(p, 1);
                    for (int g = 0; g < 8 && p.Road.Active != null; g++)
                    {
                        Duel(p, 0);
                        if (p.Road.Active?.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, null);
                        if (p.Road.Active?.Phase != RoadPhase.Boon) continue;
                        int at = p.Road.Active.Stop;
                        if (at >= minStop && at <= maxStop && (stopOk == null || stopOk(at)) && RoadPlay.BoonOffer(p.Road, road).Contains(boon)) return p;
                        RoadPlay.TakeBoon(p.Road, road, null);
                        if (loseFirst) break;
                    }
                }
                return null;
            }
            void ToDuelFork(Profile p)
            {
                for (int g = 0; g < 4 && p.Road.Active is RoadProgress a && a.Phase != RoadPhase.Fork; g++)
                    if (a.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(p.Road, road, null);
                    else if (a.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, null);
                    else break;
            }
        }
    }

    /// <summary>
    /// Which of Kit's rules gave the resolved deck: "passed-up" (the strongest passed-up deck in the window with p ≥ the floor),
    /// "fallback" (none such; a window deck not met this run with p ≥ the floor), "weakest" (none such either; the window's weakest
    /// unmet deck), or what is wrong. <paramref name="flip"/> expects the weakest where the strongest is due (a deliberate break).
    /// </summary>
    private static string KitVerdict(Road road, RoadProgress a, HashSet<string> passed, bool flip)
    {
        var rules = road.RulesFor(a.Route.Rank);
        var me = a.Deck;
        var toss = rules.EveryCpuCallsToss ? TossMode.Cpu : TossMode.Random;
        bool In(RoadDeck d) => d.Elo >= rules.KitLo && d.Elo <= rules.KitHi;
        bool Ok(RoadDeck d) => road.Predict(me, d.Slug, toss) >= rules.KitPMin;
        var allPassed = new HashSet<string>(passed.Concat(a.PassedUp));
        var cands = allPassed.Select(road.Deck).Where(d => d != null && d.Rentable && In(d) && Ok(d) && d.Slug != me).Select(d => d!).OrderByDescending(d => d.Elo).ToList();
        if (flip) cands.Reverse();
        var kit = a.KitDecks.FirstOrDefault() ?? "";
        var kd = road.Deck(kit);
        if (kd == null) return $"no Kit deck ({kit})";
        if (cands.Count > 0) return kit == cands[0].Slug ? "passed-up" : $"want {cands[0].Slug} ({cands[0].Elo:0}), got {kit} ({kd.Elo:0}); passed {string.Join(" ", allPassed)}";
        var met = new HashSet<string>(a.Route.Stops.Where(s => s.Index <= 5).SelectMany(s => s.Seats.Select(x => x.Deck)).Concat(a.Route.StartOffer).Concat(a.Route.RerollOffer)) { me };
        var unmet = road.Pool.Where(d => d.Rentable && In(d) && !met.Contains(d.Slug)).ToList();
        if (unmet.Any(Ok)) return In(kd) && Ok(kd) && !met.Contains(kit) ? "fallback" : $"want a fair unmet window deck, got {kit}";
        var weakest = unmet.OrderBy(d => d.Elo).FirstOrDefault();
        return weakest != null && kit == weakest.Slug ? "weakest" : $"want the weakest {weakest?.Slug}, got {kit}";
    }

    /// <summary>The alley's mirror guard: with a road duel live on <paramref name="road"/>'s save, Ante.Hold at Dumpster Row refuses.</summary>
    private static string AlleyMirror(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Profile road)
    {
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var library = Library.Load(Path.Combine(root, "campaign", Library.CupsFile), roster, circuits);
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        var s = AlleyTest.Load(cards, root, printings, roster, library);
        var p = AlleyTest.Opened(starter, cards, printings, library, 0x40AD);
        p.Earn(Ledger.Debug, 20000);
        int table = s.Data.IndexOf("dumpster-row");
        var o = BackAlley.Lineup(p, s.Data, table, s.Ctx).FirstOrDefault(x => x.Seat == BackAlley.NextSeat(p, s.Data, table));
        if (o == null) return "no seat";
        p.Road.LiveDuel = road.Road.LiveDuel ?? "live";
        var held = Ante.Hold(p, s.Data, table, o, null, _ => 0, s.Ctx);
        if (held != null) { Ante.SettleAbandoned(p, s.Ctx); return "held"; }
        p.Road.LiveDuel = null;
        var free = Ante.Hold(p, s.Data, table, o, null, _ => 0, s.Ctx);
        if (free == null) return "Hold refused with no road duel too (the check proves nothing)";
        Ante.SettleAbandoned(p, s.Ctx);
        return "refused";
    }
}
