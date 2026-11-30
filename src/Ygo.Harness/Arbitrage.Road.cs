using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

public static partial class Arbitrage
{
    /// <summary>
    /// The Borrowed Road's loops (docs/dev/ENDGAME-ECONOMY-2026-11-25.md section 6, with ROAD-BUILD-SPEC 1's change: the reward cards
    /// are keepsakes). Every step of every loop is guarded: DP moves only by -fare at Start (0 for the spare seat or a route code) or
    /// -a bus stage at PayBus, through road.fare / road.bus; DpEarned never changes (so never gains a road.* key); Tokens, Exp, Wins,
    /// Losses, MatchWins, LibraryWins, Unlocks and DuelsPlayed never change; the collection never changes except the one keepsake copy
    /// (road:&lt;rank&gt;, Paid 0) a rank's first clear gives; Ledger.Net == Dp - 1,000 (plus a held alley stake) after every step.
    /// The loops: R1 each rank with each outcome (cleared; lost out at each stop; draws), each boon taken, and the keepsake sold
    /// (0 DP: A4 in Arbitrage.Album.cs already proves all 11 keepsakes return 0 by every sell, stake, trade and desk route, so only the
    /// plain sale is repeated here); R2 Kit's spare seat at 599 and the fare at 600; R3 route codes; R4 a forfeit at each stop; R5 a
    /// live road duel settled at load; R6 New Game+ mid-run; R7 a save and load after paying and after every duel (no second fare, no
    /// reroll); R8 every souvenir bought; R9 every bus stage and a sixth refused; R10 500 random runs per rank: Miles per run at most
    /// Road.MaxMilesPerRun(rank) and road DP per duel exactly 0; R11 every sequence of 1-3 of 12 actions (start RR0, start RR3, win,
    /// lose, forfeit, buy a souvenir, a bus stage, New Game+, save and load, a live duel settled, an alley stake held, settled): DP
    /// never rises on a sequence with a road action, and the ledger balances after every step. Returns the loops that fail.
    /// </summary>
    private static int RoadLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library, int seed)
    {
        Console.WriteLine("\nThe Borrowed Road (ENDGAME-ECONOMY 6): zero pay on every path, fares and the bus the only DP, Miles firewalled:");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int bad = 0;
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var road = Road.Load(Path.Combine(root, "campaign"), roster, deckFiles.ContainsKey);
        if (road.Pool.Count == 0) { Console.WriteLine("  FAIL no road.txt (or no pool): nothing to prove"); return 1; }
        var catalog = new PackCatalog(printings, cards);
        var unlocks = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), _ => null, catalog);
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        // A rank whose reward road.txt lacks gets a card from the card data (in memory), so every first clear has its grant to check.
        var codes = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any()).Select(c => c.Code).OrderBy(c => c).ToList();
        for (int rank = 0; rank < Road.Ranks; rank++)
            if (road.RewardFor(rank) == null) road.Rewards.Add(new RoadReward { Rank = rank, Code = codes[rank * 41 % codes.Count], Rarity = Commonest(codes[rank * 41 % codes.Count]) });
        var model = new RoadPilot.Model(road);
        var scratch = Path.Combine(root, "build", "qa-road-c", "arbitrage-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        int none(uint _) => 0;

        uint saltNext = (uint)seed * 2654435761u + 0x0AD0;
        Profile Fresh(int dp = 2_000_000)
        {
            var p = new Profile { Exp = 50_000_000, LibraryOpen = true };
            p.Collection.Salt = saltNext++;
            p.Collection.CommonestOf = Commonest;
            p.Collection.Printings = printings;
            if (dp > Profile.StartingDp) p.Earn(Ledger.Debug, dp - Profile.StartingDp);
            p.Road.MaxRank = Road.Ranks - 1;
            p.Wins["vera"] = 3; p.Losses["vera"] = 1; p.MatchWins["x"] = 1; p.LibraryWins["y"] = 1; p.Unlocks.Add("z"); p.DuelsPlayed = 7; p.Tokens = 5;
            return p;
        }
        Profile RoundTrip(Profile p)
        {
            var path = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".txt");
            p.Save(path, backup: false);
            var back = Profile.Load(path)!;
            File.Delete(path);
            back.Collection.CommonestOf = Commonest;
            back.Collection.Printings = printings;
            return back;
        }

        // ---- the step guard --------------------------------------------------------------------------------------------------------
        string Show(Dictionary<string, int> d) => string.Join(",", d.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value));
        (int dp, string earned, string spent, int tokens, int exp, string wins, string losses, string matches, string lib, string unl, int duels, HashSet<int> copies) Snap(Profile p) =>
            (p.Dp, Show(p.DpEarned), Show(p.DpSpent), p.Tokens, p.Exp, Show(p.Wins), Show(p.Losses), Show(p.MatchWins), Show(p.LibraryWins),
             string.Join(",", p.Unlocks.OrderBy(x => x, StringComparer.Ordinal)), p.DuelsPlayed, p.Collection.All.Select(c => c.Id).ToHashSet());
        var failRows = new Dictionary<string, List<string>>();
        int steps = 0;
        // Runs one step; <paramref name="sink"/> and <paramref name="price"/>: the DP the step may spend (0: none). Returns the step's own result.
        T Step<T>(string loop, Profile p, Func<T> act, string? sink = null, int price = 0, int held = 0)
        {
            var b = Snap(p);
            var r = act();
            var a = Snap(p);
            steps++;
            var why = new List<string>();
            if (a.dp != b.dp - price) why.Add($"DP {a.dp - b.dp:+#,0;-#,0;0} (want {-price:+#,0;-#,0;0})");
            if (a.earned != b.earned) why.Add($"earned {b.earned} -> {a.earned}");
            var spentWant = new Dictionary<string, int>(b.spent.Length == 0 ? new Dictionary<string, int>() : b.spent.Split(',').ToDictionary(x => x.Split('=')[0], x => int.Parse(x.Split('=')[1])));
            if (price > 0 && sink != null) spentWant[sink] = spentWant.GetValueOrDefault(sink) + price;
            if (a.spent != Show(spentWant)) why.Add($"spent {b.spent} -> {a.spent}");
            if ((a.tokens, a.exp, a.wins, a.losses, a.matches, a.lib, a.unl, a.duels) != (b.tokens, b.exp, b.wins, b.losses, b.matches, b.lib, b.unl, b.duels))
                why.Add("tokens, EXP, wins, losses, match or library wins, unlocks or duels played moved");
            var added = a.copies.Except(b.copies).Select(id => p.Collection.All.First(c => c.Id == id)).ToList();
            var gone = b.copies.Except(a.copies).ToList();
            if (gone.Count > 0 || added.Count > 1 || added.Any(c => !Keepsakes.IsRoad(c) || c.Paid != 0 || p.Collection.All.Count(x => x.Keepsake == c.Keepsake) != 1))
                why.Add($"collection: +{added.Count} ({string.Join(" ", added.Select(c => $"#{c.Id} {c.Keepsake} paid {c.Paid}"))}) -{gone.Count}");
            if (Ledger.Net(p) != p.Dp + held - Profile.StartingDp) why.Add($"ledger {Ledger.Net(p)} != Dp {p.Dp} + held {held} - 1000");
            if (p.DpEarned.Keys.Any(k => k.StartsWith("road", StringComparison.Ordinal))) why.Add("a road.* key earned");
            if (why.Count > 0)
            {
                if (!failRows.TryGetValue(loop, out var list)) failRows[loop] = list = new List<string>();
                if (list.Count < 3) list.Add(string.Join("; ", why));
            }
            return r;
        }
        RoadProgress? Start(string loop, Profile p, int rank, string? code = null, bool reroll = false)
        {
            int price = code != null || RoadPlay.Blocked(p, road, rank, code) != null || RoadPlay.FreeSeat(p, road, rank) ? 0 : road.Fare(rank);
            return Step(loop, p, () =>
            {
                var v = RoadPlay.Preview(p, road, rank, code);
                var offer = reroll ? v.RerollOffer : v.StartOffer;
                return offer.Count == 0 ? null : RoadPlay.Start(p, road, rank, RoadPilot.BestOffer(model, offer), code, reroll);
            }, Ledger.RoadFare, price);
        }
        // Plays the choice phases up to the next duel: fork (low road, or the first seat), swap (greedy), boon (the preferred one, else the first, else skip).
        void ToDuel(string loop, Profile p, string? preferBoon = null, bool takeAny = false)
        {
            for (int g = 0; g < 10 && p.Road.Active is RoadProgress a && a.Phase is RoadPhase.Fork or RoadPhase.Swap or RoadPhase.Boon; g++)
                Step(loop, p, () =>
                {
                    var s = p.Road;
                    switch (a.Phase)
                    {
                        case RoadPhase.Fork:
                        {
                            var seats = RoadPlay.Seats(s, road);
                            RoadPlay.PickSeat(s, road, seats.Any(x => x.Kind == RoadSeatKind.Low) ? RoadSeatKind.Low : seats[0].Kind);
                            break;
                        }
                        case RoadPhase.Swap: RoadPlay.Swap(s, road, RoadPilot.GreedySwap(model, s, road)); break;
                        case RoadPhase.Boon:
                        {
                            var offer = RoadPlay.BoonOffer(s, road);
                            string? pick = preferBoon != null && offer.Contains(preferBoon) ? preferBoon : takeAny ? offer.FirstOrDefault() : null;
                            string? target = pick == "second" ? a.Beaten.FirstOrDefault() : pick == "detour" ? "high" : null;
                            RoadPlay.TakeBoon(s, road, pick, target);
                            break;
                        }
                    }
                    return 0;
                });
        }
        RoadDuelResult? Duel(string loop, Profile p, int winner, string? preferBoon = null, bool takeAny = false)
        {
            ToDuel(loop, p, preferBoon, takeAny);
            if (p.Road.Active?.Phase != RoadPhase.Duel) return null;
            return Step(loop, p, () =>
            {
                RoadPlay.Next(p.Road, road, roster);
                RoadPlay.BeginDuel(p.Road);
                return RoadPlay.RecordDuel(p, road, winner, unlocks);
            });
        }
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        string Fails(string prefix) => string.Join(" | ", failRows.Where(f => f.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(f => $"{f.Key}: {string.Join(" / ", f.Value)}"));
        bool Clean(string prefix) => !failRows.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal));

        // ---- R0. The guard itself: a DP grant, a token, a win, a sold card and an ordinary copy added are each caught; a quoted fare is not ----
        {
            var g = Fresh();
            Step("R0 earn", g, () => { g.Earn(Ledger.Sell, 5); return 0; });
            Step("R0 token", g, () => g.Tokens++);
            Step("R0 win", g, () => g.Wins["vera"]++);
            Step("R0 copy", g, () => { g.Collection.Add(codes[0], Rarity.Common, 1, CopySource.Shop, 0); return 0; });
            Step("R0 unquoted", g, () => g.Spend(Ledger.RoadFare, 600));
            Step("R0 fare", g, () => g.Spend(Ledger.RoadFare, 600), Ledger.RoadFare, 600);
            var caught = new[] { "R0 earn", "R0 token", "R0 win", "R0 copy", "R0 unquoted" }.Where(failRows.ContainsKey).ToList();
            bool ok = caught.Count == 5 && !failRows.ContainsKey("R0 fare");
            foreach (var k in failRows.Keys.Where(k => k.StartsWith("R0", StringComparison.Ordinal)).ToList()) failRows.Remove(k);
            Verdict($"R0 the step guard catches a DP grant, a token, a win, an ordinary copy and an unquoted spend ({caught.Count} of 5), and passes a quoted fare", ok);
        }

        // ---- R1. Each rank, each outcome, each boon; the keepsake sold --------------------------------------------------------------
        {
            int runs = 0, clears = 0, keepsakes = 0, keepSold = 0, lostOut = 0, lostWrong = 0;
            var boons = road.Boons.Select(b => b.Id).ToList();
            for (int rank = 0; rank < Road.Ranks; rank++)
            {
                var p = Fresh();
                for (int b = 0; b < 3; b++) RoadPlay.PayBus(p, road); // stage 3: Long Way Round in the boon pool too (bought before the loop's steps)
                var policies = new List<(string name, int loseAt, bool draws, string? boon, bool any)> { ("clear", 0, false, null, false), ("draws", 0, true, null, true) };
                for (int stop = 1; stop <= 6; stop++) policies.Add(($"lost out at S{stop}", stop, false, null, false));
                foreach (var b in boons) policies.Add(($"boon {b}", 0, false, b, false));
                foreach (var (name, loseAt, draws, boon, any) in policies)
                {
                    string loop = $"R1 RR{rank} {name}";
                    if (Start(loop, p, rank) == null) { failRows[loop] = new List<string> { "could not start: " + RoadPlay.Blocked(p, road, rank) }; continue; }
                    runs++;
                    for (int g = 0; g < 40 && p.Road.Active != null; g++)
                    {
                        ToDuel(loop, p, boon, any);
                        if (p.Road.Active?.Phase != RoadPhase.Duel) break;
                        int stop = p.Road.Active.Stop;
                        int w = loseAt == stop ? 1 : draws && g % 3 == 0 ? 2 : 0;
                        var r = Duel(loop, p, w, boon, any);
                        if (r == null) break;
                        if (r.RunCleared) clears++;
                        if (r.RunOver) { if (loseAt == stop) lostOut++; else lostWrong++; }
                        if (r.Keepsake != null)
                        {
                            keepsakes++;
                            // The keepsake sold: 0 DP (A4 proves every other route).
                            if (Step(loop, p, () => SellDesk.Sell(p, r.Keepsake, none)) == 0) keepSold++;
                        }
                    }
                    if (p.Road.Active != null) Step(loop, p, () => { RoadPlay.Forfeit(p); return 0; });
                }
            }
            Verdict($"R1 each rank, each outcome, each boon: {runs} runs ({clears} cleared, {lostOut} lost out at the stop meant, {lostWrong} elsewhere), {steps} steps guarded; "
                    + $"{keepsakes} keepsakes given (one per rank's first clear) and selling each paid {keepsakes - keepSold} non-zero" + (Clean("R1") ? "" : "; " + Fails("R1")),
                Clean("R1") && keepsakes == Road.Ranks && keepSold == keepsakes && lostOut == 6 * Road.Ranks && lostWrong == 0 && clears == runs - lostOut);
        }

        // ---- R2. Kit's spare seat at 599, the fare at 600 -----------------------------------------------------------------------
        {
            var p599 = Fresh(0);
            p599.Spend(Ledger.Mats, p599.Dp - 599);
            var free = Start("R2 599", p599, 0);
            int milesBefore = p599.Road.Miles;
            for (int g = 0; g < 20 && p599.Road.Active != null; g++) Duel("R2 599", p599, 0);
            var p600 = Fresh(0);
            p600.Spend(Ledger.Mats, p600.Dp - 600);
            var paid = Start("R2 600", p600, 0);
            for (int g = 0; g < 20 && p600.Road.Active != null; g++) Duel("R2 600", p600, 0);
            Verdict($"R2 the spare seat at 599 DP rides free ({599 - p599.Dp} DP, {p599.Road.Miles - milesBefore} Miles for a clear, half rate) and at 600 the fare is paid ({600 - p600.Dp}); "
                    + "neither earns DP" + (Clean("R2") ? "" : "; " + Fails("R2")),
                Clean("R2") && free?.FreeSeat == true && p599.Dp == 599 && paid != null && !paid.FreeSeat && p600.Dp == 0 && p599.Road.Miles - milesBefore <= Road.MaxMilesPerRun(0) / 2 + 5);
        }

        // ---- R3. Route codes -----------------------------------------------------------------------------------------------------
        {
            var p = Fresh();
            Step("R3", p, () => RoadPlay.PayBus(p, road), Ledger.RoadBus, road.BusStages.First(b => b.Stage == 1).Dp);
            Step("R3", p, () => RoadPlay.PayBus(p, road), Ledger.RoadBus, road.BusStages.First(b => b.Stage == 2).Dp);
            int miles0 = p.Road.Miles, codeRuns = 0, codeClears = 0;
            foreach (var code in new[] { "ABC123", "KITBUS", "ZZZZZZ" })
                for (int rank = 0; rank < Road.Ranks; rank += 5)
                {
                    if (Start("R3", p, rank, code) == null) continue;
                    codeRuns++;
                    for (int g = 0; g < 20 && p.Road.Active != null; g++) if (Duel("R3", p, 0, takeAny: true)?.RunCleared == true) codeClears++;
                }
            Verdict($"R3 route codes: {codeRuns} runs, {codeClears} cleared: no fare, no Miles ({p.Road.Miles - miles0}), no Log ({p.Road.Log.Count}), no rank cleared ({p.Road.Cleared.Count}), "
                    + $"no keepsake ({p.Collection.All.Count(c => c.IsKeepsake)})" + (Clean("R3") ? "" : "; " + Fails("R3")),
                Clean("R3") && codeClears == codeRuns && codeRuns == 9 && p.Road.Miles == miles0 && p.Road.Log.Count == 0 && p.Road.Cleared.Count == 0 && !p.Collection.All.Any(c => c.IsKeepsake));
        }

        // ---- R4. Forfeit at each stop; R5. a live duel settled at load; R6. New Game+ mid-run; R7. save and load everywhere --------
        {
            var p = Fresh();
            for (int stop = 1; stop <= 6; stop++)
            {
                Start("R4", p, 3);
                for (int g = 0; g < 12 && p.Road.Active != null; g++)
                {
                    ToDuel("R4", p);
                    if (p.Road.Active == null || p.Road.Active.Stop >= stop) break;
                    Duel("R4", p, 0);
                }
                if (p.Road.Active?.Stop != stop) failRows["R4 stop " + stop] = new List<string> { "not reached" };
                Step("R4", p, () => { RoadPlay.Forfeit(p); return 0; });
            }
            Verdict("R4 a forfeit at each stop refunds nothing and pays nothing" + (Clean("R4") ? "" : "; " + Fails("R4")), Clean("R4") && p.Road.Active == null);

            var l = Fresh();
            Start("R5", l, 2);
            int settled = 0;
            for (int g = 0; g < 20 && l.Road.Active != null; g++)
            {
                ToDuel("R5", l);
                if (l.Road.Active?.Phase != RoadPhase.Duel) break;
                RoadPlay.Next(l.Road, road, roster);
                RoadPlay.BeginDuel(l.Road);
                l = RoundTrip(l);
                var lc = l;
                if (Step("R5", lc, () => RoadPlay.SettleLive(lc, road)) != null) settled++;
                if (settled >= 2) { Duel("R5", l, 0); Duel("R5", l, 0); settled = 0; }
            }
            Verdict("R5 a live road duel settled at load (after a save and load) costs a strike and 0 DP, again and again until the run ends" + (Clean("R5") ? "" : "; " + Fails("R5")), Clean("R5"));

            var n = Fresh();
            Start("R6", n, 4);
            Duel("R6", n, 0); Duel("R6", n, 0);
            var mid = n.Road.Active?.Route.Describe();
            int dpBefore = n.Dp;
            n.NewGamePlus(); // not a road action: its own resets (match wins, the cycle) are New Game+'s
            bool kept = n.Road.Active?.Route.Describe() == mid && n.Dp == dpBefore;
            for (int g = 0; g < 20 && n.Road.Active != null; g++) Duel("R6", n, 0);
            Verdict($"R6 New Game+ mid-run keeps the run ({kept}), charges no second fare and the run plays on paying nothing" + (Clean("R6") ? "" : "; " + Fails("R6")), Clean("R6") && kept);

            var s = Fresh();
            var started = Start("R7", s, 1);
            string route0 = started?.Route.Describe() ?? "";
            bool same = true;
            for (int g = 0; g < 30 && s.Road.Active != null; g++)
            {
                var before = Snap(s);
                s = RoundTrip(s);
                var after = Snap(s);
                same &= before.dp == after.dp && before.spent == after.spent && before.earned == after.earned && (s.Road.Active == null || s.Road.Active.Route.Rank != 1
                        || s.Road.Active.Route.Describe().Split('\n')[0] == route0.Split('\n')[0] && s.Road.Active.Route.StartOffer.SequenceEqual(started!.Route.StartOffer));
                Duel("R7", s, g % 4 == 3 ? 1 : 0);
            }
            Verdict($"R7 a save and load after paying and after every duel: no second fare, no reroll (same seed and offer), DP and the ledger as they were ({same})" + (Clean("R7") ? "" : "; " + Fails("R7")),
                Clean("R7") && same);
        }

        // ---- R8. Every souvenir; R9. every bus stage ----------------------------------------------------------------------------
        {
            var p = Fresh();
            p.Road.EarnMiles(20_000); // Miles fed here (Miles can't be bought; this is the check's own grant)
            p.Road.KitWins = 9; p.Road.RunsFinished = 48;
            for (int r = 0; r < Road.Ranks; r++) p.Road.Cleared.Add(r);
            foreach (var d in road.Pool.Where(d => d.Rentable)) p.Road.EverBeaten.Add(d.Slug);
            var cat = Souvenirs.Catalogue(road, p.Road);
            int bought = 0, miles0 = p.Road.Miles;
            foreach (var item in cat) if (Step("R8", p, () => Souvenirs.Buy(p.Road, road, item.Id))) bought++;
            int again = cat.Count(item => Step("R8", p, () => Souvenirs.Buy(p.Road, road, item.Id)));
            foreach (var slot in Souvenirs.Slots)
            {
                var one = cat.FirstOrDefault(x => x.Kind == slot);
                if (one == null) continue;
                Step("R8", p, () => Souvenirs.Equip(p.Road, road, slot, one.Id));
                Step("R8", p, () => Souvenirs.Equip(p.Road, road, slot, null));
            }
            Verdict($"R8 every souvenir bought ({bought} of {cat.Count}, {miles0 - p.Road.Miles:N0} Miles = the catalogue's {cat.Sum(x => x.Price):N0}), none twice ({again}), worn and taken off: "
                    + "Miles only, DP and the collection untouched, nothing refunded" + (Clean("R8") ? "" : "; " + Fails("R8")),
                Clean("R8") && bought == cat.Count && again == 0 && miles0 - p.Road.Miles == cat.Sum(x => x.Price) && p.Road.MilesSpent == cat.Sum(x => x.Price));

            var b = Fresh(150_000);
            int paidAll = 0;
            for (int stage = 1; stage <= Road.MaxBusStage; stage++)
            {
                int price = road.BusStages.First(x => x.Stage == stage).Dp;
                if (Step("R9", b, () => RoadPlay.PayBus(b, road), Ledger.RoadBus, price)) paidAll += price;
            }
            bool sixth = Step("R9", b, () => RoadPlay.PayBus(b, road));
            b = RoundTrip(b);
            Verdict($"R9 every bus stage paid once ({paidAll:N0} DP to {Ledger.RoadBus}), a sixth refused ({!sixth}), no Miles, no refund path; the stage survives a save ({b.Road.BusStage})"
                    + (Clean("R9") ? "" : "; " + Fails("R9")),
                Clean("R9") && paidAll == road.BusStages.Sum(x => x.Dp) && !sixth && b.Road.BusStage == Road.MaxBusStage && b.Road.Miles == 0);
        }

        // ---- R10. 500 random runs per rank: Miles per run within the cap, road DP per duel exactly 0 ---------------------------------
        {
            var rows = new List<string>();
            int over = 0, dpDuels = 0, duels = 0;
            for (int rank = 0; rank < Road.Ranks; rank++)
            {
                var p = Fresh(5_000_000);
                var rng = new SeedRng(Hash.Mix((uint)seed, 0x0AD10u, (uint)rank));
                int maxSeen = 0;
                for (int run = 0; run < 500; run++)
                {
                    var preview = RoadPlay.Preview(p, road, rank);
                    if (RoadPlay.Start(p, road, rank, preview.StartOffer[rng.Next(3)]) == null) continue;
                    int miles0 = p.Road.Miles, dp0 = p.Dp;
                    string earned0 = Show(p.DpEarned);
                    for (int g = 0; g < 60 && p.Road.Active is RoadProgress a; g++)
                        switch (a.Phase)
                        {
                            case RoadPhase.Fork: { var seats = RoadPlay.Seats(p.Road, road); RoadPlay.PickSeat(p.Road, road, seats[rng.Next(seats.Count)].Kind); break; }
                            case RoadPhase.Duel:
                            {
                                var (_, _, deck) = RoadPlay.Next(p.Road, road, roster);
                                int dpd = p.Dp;
                                RoadPlay.BeginDuel(p.Road);
                                double pw = model.P(a.Deck, deck, RoadPlay.FirstPlayer(p.Road, road));
                                double u = rng.NextDouble();
                                RoadPlay.RecordDuel(p, road, u < 0.01 ? 2 : u < 0.01 + pw ? 0 : 1, unlocks);
                                duels++;
                                if (p.Dp != dpd) dpDuels++;
                                break;
                            }
                            case RoadPhase.Swap: { var ch = RoadPlay.SwapChoices(p.Road, road); RoadPlay.Swap(p.Road, road, rng.Next(3) == 0 || ch.Count == 0 ? null : ch[rng.Next(ch.Count)]); break; }
                            case RoadPhase.Boon:
                            {
                                var offer = RoadPlay.BoonOffer(p.Road, road);
                                var pick = offer.Contains("postcard") ? "postcard" : offer[rng.Next(offer.Count)];
                                RoadPlay.TakeBoon(p.Road, road, rng.Next(4) == 0 ? null : pick, pick == "second" ? a.Beaten.FirstOrDefault() : null);
                                break;
                            }
                            default: g = 99; break;
                        }
                    if (p.Road.Active != null) RoadPlay.Forfeit(p);
                    int got = p.Road.Miles - miles0;
                    maxSeen = Math.Max(maxSeen, got);
                    if (got > Road.MaxMilesPerRun(rank) || dp0 != p.Dp || Show(p.DpEarned) != earned0) over++;
                }
                rows.Add($"RR{rank} {maxSeen}/{Road.MaxMilesPerRun(rank)}");
            }
            Verdict($"R10 500 random runs per rank (random forks, swaps and boons, the Postcard first, 1% draws, Elo-model results): Miles per run at most the cap (most seen/cap: {string.Join(", ", rows)}); "
                    + $"{dpDuels} of {duels} duels moved DP; {over} runs over the cap or moving DP after the fare",
                over == 0 && dpDuels == 0 && duels > 10_000);
        }

        // ---- R11. Every sequence of 1-3 actions ----------------------------------------------------------------------------------
        {
            var alley = AlleyTest.Load(cards, root, printings, roster, library);
            int table = alley.Data.IndexOf("dumpster-row");
            var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
            starter.Name = "Starter";
            Profile Template()
            {
                var p = AlleyTest.Opened(starter, cards, printings, library, (uint)seed * 7919u + 0xA11E);
                p.Exp = 50_000_000;
                p.Earn(Ledger.Debug, 200_000);
                p.Road.MaxRank = 3;
                return p;
            }
            var templatePath = Path.Combine(scratch, "template.txt");
            Template().Save(templatePath, backup: false);
            Profile FromTemplate()
            {
                var p = Profile.Load(templatePath)!;
                p.Collection.CommonestOf = Commonest;
                p.Collection.Printings = printings;
                return p;
            }
            int Held(Profile p) => p.AnteLive?.Held ?? 0;
            var actions = new List<(string name, bool roadAction, Func<Profile, Profile> act)>
            {
                ("start RR0", true, p => { RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]); return p; }),
                ("start RR3", true, p => { RoadPlay.Start(p, road, 3, RoadPlay.Preview(p, road, 3).StartOffer[1]); return p; }),
                ("win", true, p => { Play(p, 0); return p; }),
                ("lose", true, p => { Play(p, 1); return p; }),
                ("forfeit", true, p => { RoadPlay.Forfeit(p); return p; }),
                ("buy a souvenir", true, p => { p.Road.EarnMiles(40); var pin = Souvenirs.Catalogue(road, p.Road).FirstOrDefault(x => x.Open && !x.Owned); if (pin != null) Souvenirs.Buy(p.Road, road, pin.Id); return p; }),
                ("bus stage", true, p => { RoadPlay.PayBus(p, road); return p; }),
                ("New Game+", false, p => { p.NewGamePlus(); return p; }),
                ("save and load", false, p => RoundTrip(p)),
                ("road duel live, settled at load", true, p =>
                {
                    if (p.Road.Active == null) return p;
                    Phases(p);
                    if (p.Road.Active?.Phase != RoadPhase.Duel) return p;
                    RoadPlay.Next(p.Road, road, roster);
                    RoadPlay.BeginDuel(p.Road);
                    var back = RoundTrip(p);
                    RoadPlay.SettleLive(back, road);
                    return back;
                }),
                ("alley stake held", false, p =>
                {
                    if (p.AnteLive != null) return p;
                    var o = BackAlley.Lineup(p, alley.Data, table, alley.Ctx).FirstOrDefault(x => x.Seat == BackAlley.NextSeat(p, alley.Data, table));
                    if (o != null) Ante.Hold(p, alley.Data, table, o, null, none, alley.Ctx);
                    return p;
                }),
                ("alley stake settled", false, p => { if (p.AnteLive != null) Ante.SettleAbandoned(p, alley.Ctx); return p; }),
            };
            void Phases(Profile p)
            {
                for (int g = 0; g < 8 && p.Road.Active is RoadProgress a && a.Phase is RoadPhase.Fork or RoadPhase.Swap or RoadPhase.Boon; g++)
                    if (a.Phase == RoadPhase.Fork) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                    else if (a.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, RoadPilot.GreedySwap(model, p.Road, road));
                    else RoadPlay.TakeBoon(p.Road, road, RoadPlay.BoonOffer(p.Road, road).FirstOrDefault());
            }
            void Play(Profile p, int winner)
            {
                Phases(p);
                if (p.Road.Active?.Phase != RoadPhase.Duel) return;
                RoadPlay.Next(p.Road, road, roster);
                RoadPlay.BeginDuel(p.Road);
                RoadPlay.RecordDuel(p, road, winner, unlocks);
            }
            int seqs = 0, rises = 0, unbalanced = 0, earnedRoad = 0, mirrorHeld = 0;
            string worst = "";
            int best = int.MinValue;
            IEnumerable<int[]> Sequences()
            {
                int n = actions.Count;
                for (int a = 0; a < n; a++) yield return new[] { a };
                for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) yield return new[] { a, b };
                for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) for (int c = 0; c < n; c++) yield return new[] { a, b, c };
            }
            foreach (var seq in Sequences())
            {
                var p = FromTemplate();
                int dp0 = p.Dp;
                bool anyRoad = false;
                foreach (var i in seq)
                {
                    var (name, roadAction, act) = actions[i];
                    bool roadLive = p.Road.LiveDuel != null;
                    bool heldBefore = p.AnteLive != null;
                    p = act(p);
                    anyRoad |= roadAction;
                    if (name == "alley stake held" && roadLive && !heldBefore && p.AnteLive != null) mirrorHeld++;
                    if (Ledger.Net(p) != p.Dp + Held(p) - Profile.StartingDp) unbalanced++;
                    if (p.DpEarned.Keys.Any(k => k.StartsWith("road", StringComparison.Ordinal))) earnedRoad++;
                }
                seqs++;
                int delta = p.Dp + Held(p) - dp0;
                if (anyRoad && delta > 0) rises++;
                if (delta > best) { best = delta; worst = string.Join(" > ", seq.Select(i => actions[i].name)); }
            }
            int n12 = actions.Count;
            Verdict($"R11 every sequence of 1-3 of {n12} actions ({seqs} sequences, from a save with the alley open): {rises} with a road action gain DP, {unbalanced} steps where "
                    + $"Ledger.Net != Dp + held - 1,000, {earnedRoad} with a road.* key earned, {mirrorHeld} alley stakes held beside a live road duel; best DP change {best:+#,0;-#,0;0} ({worst})",
                seqs == n12 + n12 * n12 + n12 * n12 * n12 && rises == 0 && unbalanced == 0 && earnedRoad == 0 && mirrorHeld == 0);
        }

        try { Directory.Delete(scratch, recursive: true); } catch { }
        Console.WriteLine($"    (the Road's loops: {steps} guarded steps, {timer.Elapsed.TotalSeconds:0} s)");
        return bad;
    }
}
