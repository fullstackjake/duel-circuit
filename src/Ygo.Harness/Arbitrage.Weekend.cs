using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// The Weekend Cup's loops (docs/dev/DAYTIME-SPEC-2026-12-02.md 8.3 rows D9 and D10; DAYTIME-ECONOMY 4), Stage D3, through the engine's
/// own <see cref="WeekendCup"/>, <see cref="GameCalendar"/>, <see cref="LiveDuels"/>, the counter's <see cref="TournamentShelf"/>, the Sell
/// and Grading desks, on scratch saves (<see cref="WeekendTest.Rig"/>). D9: every room x every path of 8 seats and 3 rounds (3-0 to 0-3, the
/// semi and the final won or lost, Sunday skipped, Close up before each round and mid-cut, concessions, a duel left mid-way settled at the
/// next load), first title and repeat: every placement's DP below the entry (weekend only); the finish bonus (weekend.finish, JAK-156)
/// only on a Saturday played out, a played 0-3 nets exactly -50, a path with no played win at most -50; an abandoned path never pays more
/// DP or packs than its played twin; prize copies Paid 0, refund 0, sold for 0, graded and sold at a loss; the token once per room. D10: ten weeks of five counter
/// Tournament Packs and the cup's prize packs of the same set: at most half the counter's DP comes back. "No room is a pack farm": the best
/// case's DP and time a pack beside the counter's price; an abandoned path never gets packs cheaper than its played twin, and one with no
/// duel won never cheaper than the counter. The measured table: 20,000 seeded weekends a room and player (p 0.55, p 0.75, a deck rated at
/// the room's median, at its best, p 0.50) through the real code, beside the economy's estimates (WEEKEND-MEASURED lines), and D13, the
/// band row (WEEKEND-D13 lines; docs/dev/WEEKEND-MIDNIGHT-PAY-2026-12-24.md 2.5, the W2 retune). Returns the loops that fail.
/// </summary>
public static partial class Arbitrage
{
    /// <summary>
    /// The model's net DP and packs a weekend, by room, at win rates 0.55 (average) and 0.75 (strong), with the finish bonus (JAK-156:
    /// docs/dev/WEEKEND-MIDNIGHT-PAY-2026-12-24.md 2.3 Option A and 2.5's W2 retune; packs DAYTIME-ECONOMY 4.2, unchanged).
    /// </summary>
    private static readonly Dictionary<string, (int avgNet, double avgPacks, int strongNet, double strongPacks)> WeekendEstimates = new()
    {
        ["beginner"] = (1550, 2.24, 2156, 3.43), ["novice"] = (1534, 2.24, 2155, 3.43), ["intermediate"] = (1520, 2.24, 2145, 3.43),
        ["advanced"] = (1509, 2.24, 2175, 3.43), ["expert"] = (1542, 2.24, 2274, 3.43), ["master"] = (1956, 2.24, 2927, 3.43),
        ["gauntlet"] = (1988, 2.24, 3026, 3.43), ["library"] = (1922, 2.24, 2738, 3.43),
    };

    /// <summary>
    /// D13's expected measured nets (docs/dev/WEEKEND-MIDNIGHT-PAY-2026-12-24.md 2.5, "Expected measured D13", the W2 retune; model, net DP a
    /// weekend): p 0.50 (the e player) and p 0.75 (b), and their hours (p 0.50 at 10-minute duels, p 0.75 at 5). The harness within 60.
    /// </summary>
    private static readonly Dictionary<string, (int par, int strong, int parHour, int strongFast)> WeekendD13Expected = new()
    {
        ["beginner"] = (1400, 2156, 2036, 4840), ["novice"] = (1381, 2155, 2009, 4837), ["intermediate"] = (1368, 2145, 1989, 4813),
        ["advanced"] = (1350, 2175, 1964, 4882), ["expert"] = (1369, 2274, 1991, 5105), ["master"] = (1731, 2927, 2518, 6569),
        ["gauntlet"] = (1750, 3026, 2545, 6791), ["library"] = (1725, 2738, 2509, 6145),
    };

    /// <summary>D13's tolerance (a weekend), floor (DP an hour, the par player at 10-minute duels), ceilings (the strong at 5) and the best case's fail line.</summary>
    private const int D13Tolerance = 60, D13Floor = AverageFloor, D13Ceiling = AverageCeiling, D13EndGameCeiling = EndGameCeiling, D13BestFail = 10000;   // the bands: Arbitrage.cs (JAK-155)
    /// <summary>The end-game band's rooms (owner, 2026-12-24, W2): their strong player's ceiling is 10,000 an hour.</summary>
    private static readonly HashSet<string> D13EndGameRooms = new() { "master", "gauntlet", "library" };

    public static int WeekendLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library)
    {
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        Console.WriteLine("\nThe Weekend Cup (DAYTIME-SPEC 8.3: D9, D10; economy 4): every room x every path, ten weeks of packs, no room a pack farm, the measured weekend:");
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-weekend-arb-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            WeekendTest.Env env;
            try { env = new WeekendTest.Env(root, shipped: true) { Scratch = scratch }; }
            catch (Exception ex) { Verdict($"the campaign, campaign/weekend.txt and the card data load ({ex.GetType().Name}: {ex.Message})", false); return bad; }
            Verdict($"the loops run on {(env.Shipped ? "the shipped campaign/weekend.txt" : "the spec's 7.3 block (campaign/weekend.txt has problems or is missing)")}: "
                    + $"{env.Block.Divisions.Count} rooms", env.Shipped);
            var d9 = WeekendD9(env, Verdict);
            WeekendD10(env, Verdict);
            WeekendPackFarm(env, d9, Verdict);
            WeekendMeasured(env, d9, Verdict);
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        return bad;
    }

    private static void Attach(WeekendTest.Env env, Profile p)
    {
        p.Collection.CommonestOf = c => env.Printings.Commonest(c, env.Cards.Get(c)?.Alias ?? 0);
        p.Collection.Texts = VersionSetup.Texts;
        p.Collection.Printings = env.Printings;
    }

    // ---------------- D9: every room x every path ----------------

    private static Dictionary<(string div, string path), WeekendTest.PathResult> WeekendD9(WeekendTest.Env env, Action<string, bool> Verdict)
    {
        Console.WriteLine("\n D9. Every room x every path (8 seats, 3 rounds), first title and repeat:");
        var results = new Dictionary<(string, string), WeekendTest.PathResult>();
        var block = env.Block;
        var notBelow = new List<string>();
        var wrong = new List<string>();
        var beats = new List<string>();
        var zeroThree = new List<string>();
        var noWin = new List<string>();
        var concededFinish = new List<string>();
        double maxShare = 0;
        string maxAt = "";
        foreach (var d in block.Divisions)
        {
            foreach (var c in WeekendTest.Paths)
            {
                var r = WeekendTest.RunPath(env, d.Id, c.Script);
                results[(d.Id, c.Name)] = r;
                var (dp, packs) = WeekendTest.Want(block, d, c);
                int wantFinish = WeekendTest.WantFinish(d, c);
                if (r.Error != null || r.Place != c.Place || r.DpBack != dp || r.Finish != wantFinish || r.Packs != packs)
                    wrong.Add($"{d.Id} {c.Name}: {r.Place} {r.DpBack} DP (finish {r.Finish}) {r.Packs} packs (want {c.Place} {dp} (finish {wantFinish}) {packs}) {r.Error}");
                // Placement pay (weekend) only: the finish bonus is apart (JAK-156).
                if (r.Placement >= r.DpIn || r.Placement > WeekendTest.EconomyPay(d.Entry)[0]) notBelow.Add($"{d.Id} {c.Name}: {r.Placement} of {r.DpIn}");
                int net = r.DpBack - r.DpIn;
                if (c.Script == "LLL" && net != -50) zeroThree.Add($"{d.Id}: {net:+#,0;-#,0;0}");
                if (!c.Script.Contains('W') && net > -50) noWin.Add($"{d.Id} {c.Name}: {net:+#,0;-#,0;0}");
                if (!c.AllPlayed && r.Finish != 0) concededFinish.Add($"{d.Id} {c.Name}: {r.Finish}");
                double share = r.DpIn == 0 ? 0 : (double)r.Placement / r.DpIn;
                if (share > maxShare) { maxShare = share; maxAt = $"{d.Id} {c.Name}"; }
            }
            foreach (var c in WeekendTest.Paths.Where(x => x.Twin != null))
            {
                var a = results[(d.Id, c.Name)];
                var t = results[(d.Id, c.Twin!)];
                if (a.DpBack > t.DpBack || a.Packs > t.Packs) beats.Add($"{d.Id} {c.Name}: {a.DpBack} DP {a.Packs} packs beats {c.Twin}'s {t.DpBack} DP {t.Packs} packs");
            }
            var m = results.Where(x => x.Key.Item1 == d.Id).ToDictionary(x => x.Key.Item2, x => x.Value);
            Console.WriteLine($"    {d.Id,-13} entry {d.Entry,5} (finish {string.Join("/", d.Finish)}): 3-0 title back {m["3-0, title 2-0"].DpBack,5} ({m["3-0, title 2-0"].Packs} packs), final lost {m["3-0, final lost 0-2"].DpBack,5}, "
                              + $"semi lost {m["2-1, semi lost"].DpBack,5}, 1-2 {m["1-2"].DpBack,4}, 0-3 {m["0-3"].DpBack}; Sunday skipped {m["Sunday skipped at 2-1"].DpBack} ({m["Sunday skipped at 2-1"].Packs} packs); "
                              + $"Close up before round 1 {m["Close up before round 1"].DpBack} ({m["Close up before round 1"].Packs}); conceded every round {m["conceded every round"].DpBack} ({m["conceded every round"].Packs})");
        }
        int abandon = WeekendTest.Paths.Count(x => x.Twin != null) * block.Divisions.Count;
        Verdict($"D9 {results.Count} weekends ({block.Divisions.Count} rooms x {WeekendTest.Paths.Length} paths): each pays its placement's DP and packs as 6.6{(wrong.Count > 0 ? ": " + string.Join("; ", wrong.Take(4)) : "")}", wrong.Count == 0);
        Verdict($"D9 no placement pays at or above the entry, none above 90% of it (owner, 2026-12-03: Intermediate's 1st is 540 of 600; {Ledger.Weekend} only, the finish bonus apart): "
                + $"the most back is {maxShare:P1} ({maxAt}){(notBelow.Count > 0 ? "; NOT below: " + string.Join("; ", notBelow.Take(4)) : "")}", notBelow.Count == 0 && maxShare <= 0.9 + 1e-9);
        Verdict($"D9 a played 0-3 nets exactly -50 in every room (the entry less 50 back as the finish bonus){(zeroThree.Count > 0 ? ": " + string.Join("; ", zeroThree) : "")}", zeroThree.Count == 0);
        Verdict($"D9 every path with no played win (0-3, Close up before round 1 or at 0-1 or 0-2, conceded every round, conceded round 1 then 0-3) nets at most -50"
                + (noWin.Count > 0 ? ": " + string.Join("; ", noWin.Take(6)) : ""), noWin.Count == 0);
        Verdict($"D9 no path with a Saturday round conceded, left mid-way or lost to Close up earns {Ledger.WeekendFinish} ({WeekendTest.Paths.Count(x => !x.AllPlayed) * block.Divisions.Count} such weekends)"
                + (concededFinish.Count > 0 ? ": " + string.Join("; ", concededFinish.Take(6)) : ""), concededFinish.Count == 0);
        var skipOk = block.Divisions.All(d => results[(d.Id, "Sunday skipped at 2-1")].DpBack == results[(d.Id, "2-1, semi lost")].DpBack
                                              && results[(d.Id, "Sunday skipped at 2-1")].Packs == results[(d.Id, "2-1, semi lost")].Packs
                                              && results[(d.Id, "Sunday skipped at 3-0")].DpBack == results[(d.Id, "3-0, semi lost")].DpBack
                                              && results[(d.Id, "Sunday skipped at 3-0")].Packs == results[(d.Id, "3-0, semi lost")].Packs);
        Verdict($"D9 a skipped Sunday pays exactly the semi lost, in every room, at 2-1 and at 3-0", skipOk);
        Verdict($"D9 an abandoned round never pays more DP or packs than playing and losing it: {abandon} abandoned paths (Close up before each round and mid-cut, concessions, "
                + $"a duel left mid-way settled at the next load) against their played twins{(beats.Count > 0 ? ": " + string.Join("; ", beats.Take(6)) : "")}", beats.Count == 0);
        // The first title and a repeat in every room: the token once per room (the cup's own, apart from level-ups').
        {
            var p = env.Save(salt: 0x9D9u);
            var tokens = new List<string>();
            bool once = true;
            foreach (var d in block.Divisions)
            {
                var first = WeekendTest.RunPath(env, d.Id, "WWWUWWW", p);
                var again = WeekendTest.RunPath(env, d.Id, "WWWUWWW", p);
                tokens.Add($"{d.Id} {first.Tokens}+{again.Tokens}");
                once &= first.Error == null && again.Error == null && first.Place == 0 && again.Place == 0 && first.Tokens == block.FirstTitleTokens && again.Tokens == 0
                        && again.DpBack == first.DpBack && again.Packs == first.Packs && p.Seen.Contains(WeekendCup.TokenSeen(d.Id));
            }
            Verdict($"D9 the first title's token once per room, a repeat title pays the same DP and packs and no token ({string.Join(", ", tokens)})", once);
        }
        // The catch-up (JAK-156 W6) in every room: an older build's save after a 2-1 played out (no weekend.finish yet) is paid that room's
        // own finish at 2 wins once at the next load, and nothing at a second settle or a reload.
        {
            var rows = new List<string>();
            bool ok = true;
            uint salt = 0xCA70u;
            foreach (var d in block.Divisions)
            {
                var rig = new WeekendTest.Rig(env, env.Save(salt: salt++));
                if (rig.Cal.Weekday != WeekendTest.Saturday) rig.ToDay(rig.Day + ((WeekendTest.Saturday - rig.Cal.Weekday) % 7 + 7) % 7);
                var e = rig.Enter(d.Id);
                var err = e == null ? "entry refused" : rig.Play("WLW");
                var h = env.FromText(WeekendTest.OldBuildSave(env.Text(rig.P)));
                int f0 = h.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
                var hr = new WeekendTest.Rig(env, h);
                hr.Cup.SettleStale(h, hr.Cal, null);
                int got = h.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - f0;
                hr.Cup.SettleStale(h, hr.Cal, null);
                var h2 = env.Reload(h);
                var hr2 = new WeekendTest.Rig(env, h2);
                hr2.Cup.SettleStale(h2, hr2.Cal, null);
                int total = h2.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - f0, want = WeekendCup.FinishFor(d, 2);
                rows.Add($"{d.Id} +{got}");
                ok &= err == null && f0 == 0 && want > 0 && got == want && total == want && Ledger.Net(h2) == h2.Dp - Profile.StartingDp;
                if (got != want || total != want) rows[^1] += $" (want {want}, {total} in all)";
            }
            Verdict($"D9 the catch-up (an older build's 2-1 played out, no {Ledger.WeekendFinish} yet) pays each room's own finish at 2 wins, once ({string.Join(", ", rows)})", ok);
        }
        // Prize copies: Paid 0, no refund, sold for 0; graded (to a 10, the best case) and sold, never DP back.
        {
            int copies = 0, sold = 0, refund = 0, fees = 0, gradedBack = 0, paidNonZero = 0;
            foreach (var d in block.Divisions)
            {
                var r = WeekendTest.RunPath(env, d.Id, "WWWUWWW");
                var p = r.Rig.P;
                Attach(env, p);
                int from = p.Collection.NextId, refund0 = p.DpEarned.GetValueOrDefault(Ledger.PackRefund);
                r.Rig.Cup.Collect(p, env.Tournament);
                refund += p.DpEarned.GetValueOrDefault(Ledger.PackRefund) - refund0;
                var mine = p.Collection.All.Where(x => x.Id >= from).ToList();
                copies += mine.Count;
                paidNonZero += mine.Count(x => x.Paid != 0);
                var byValue = mine.OrderByDescending(x => p.Collection.Value(x)).ToList();
                foreach (var x in byValue.Skip(6)) sold += SellDesk.Sell(p, x, _ => 0);
                foreach (var x in byValue.Take(6))
                {
                    int dp0 = p.Dp;
                    GradingDesk.Submit(p, x, express: true, _ => 0);
                    fees += dp0 - p.Dp;
                    x.Slab = 10;
                    p.Collection.Resort(x.Code);
                    gradedBack += SellDesk.Sell(p, x, _ => 0);
                }
            }
            bool loud = sold > 0 || refund > 0 || gradedBack >= fees || paidNonZero > 0;
            if (loud) Console.WriteLine("    !!! A PRIZE COPY TURNED INTO DP: the cup's packs are a DP source. Look at Profile.OpenPack(price 0), SellDesk and GradingDesk. !!!");
            Verdict($"D9 prize copies: {copies} from the eight rooms' titles, Paid 0 ({paidNonZero} not), refund {refund}; every one not graded sold for {sold}; the six most valuable "
                    + $"of each room graded express to a 10 and sold: {gradedBack} back for {fees} in fees (net {gradedBack - fees}); no buy, sell or grade path makes a prize copy DP",
                !loud && copies > 0);
        }
        WeekendChallenges(env, Verdict);
        return results;
    }

    /// <summary>
    /// The calendar challenges a cup duel also meets (Weekend Table, a Saturday daily; Big Week, a weekly needing a title): their DP is the
    /// calendar's (<see cref="Ledger.AccomplishDay"/>, <see cref="Ledger.AccomplishWeek"/>), not the cup's ledger kinds, inside the week cap, and
    /// earned by winning. Printed per room from campaign/accomplishments.txt and calendar.txt (WEEKEND-CHALLENGES lines); asserted through
    /// the real Scorebook path (<see cref="CalendarTest.Challenges"/>): the cap holds, and a Saturday of cup losses pays none of it.
    /// </summary>
    private static void WeekendChallenges(WeekendTest.Env env, Action<string, bool> Verdict)
    {
        var data = Accomplishments.Load(env.CampaignDir);
        int DpOf(string id) => data.Find(id)?.Pays.SelectMany(g => g).Where(r => r.Kind == "dp").Sum(r => r.Amount) ?? 0;
        int table = DpOf("weekend-table"), big = DpOf("big-week"), cap = env.Base.WeekCap;
        int most = Math.Min(table + big, cap);
        Console.WriteLine($"\n    WEEKEND-CHALLENGES the calendar challenges a cup duel also meets (accomplishments.txt: weekend-table {table} DP, a Saturday daily; big-week {big} DP, a weekly, "
                          + $"{env.Base.WeeklyMin} counted duels that week and a title; calendar.txt week-cap {cap}): at most {most} DP a title week, paid by winning, inside the cap, "
                          + "and not the cup's own (any Locals, Alley, bracket or Ladder win meets them too)");
        foreach (var d in env.Block.Divisions)
        {
            int finish = WeekendCup.FinishFor(d, env.Block.Rounds);
            Console.WriteLine($"    WEEKEND-CHALLENGES {d.Id,-13} fee {d.Entry,5}  best cup pay (1st) {d.Pay[0],5}  finish (3-0) {finish,5}  challenges at most {most,4}  "
                              + $"net {d.Pay[0] + finish + most - d.Entry,6}  (cup alone {d.Pay[0] + finish - d.Entry,6})");
        }
        // The real path: Stage 2's driver (CalendarTest.Challenges) on a Saturday, cup duels as CareerMode.Weekend.
        {
            var p = env.Save(salt: 0xC4A1u);
            var f = new CalendarTest.Challenges(p, data, env.Base, env.Circuits, env.Library, env.Scratch, env.Cards);
            f.Force("weekend-table");
            int dp0 = f.CalendarDp;
            for (int i = 0; i < 3; i++) f.Single(false, $"cup{i}", "Deck W", mode: CareerMode.Weekend);
            int lostOnly = f.CalendarDp - dp0;
            var g = new CalendarTest.Challenges(env.Save(salt: 0xC4A2u), data, env.Base, env.Circuits, env.Library, env.Scratch, env.Cards);
            g.Force("weekend-table");
            g.SetPaid(cap - 50);
            int dp1 = g.CalendarDp;
            g.Single(false, "cup0", "Deck W", mode: CareerMode.Weekend);
            g.Single(true, "cup1", "Deck W", mode: CareerMode.Weekend, big: true);
            int capped = g.CalendarDp - dp1;
            Verdict($"WEEKEND-CHALLENGES through the real Scorebook and calendar: a Saturday of cup losses pays {lostOnly} challenge DP (want 0); with {cap - 50} of the week's "
                    + $"{cap} cap already paid, a cup win (and title) adds {capped} (at most 50): the challenges' DP stays inside the calendar's weekly cap and needs a win",
                lostOnly == 0 && capped <= 50 && capped > 0 && table > 0 && cap > 0);
        }
    }

    // ---------------- D10: ten weeks of counter packs and prize packs ----------------

    private static void WeekendD10(WeekendTest.Env env, Action<string, bool> Verdict)
    {
        Console.WriteLine("\n D10. Ten weeks: five counter Tournament Packs every Saturday and the cup's prize packs of the same set (the title every week, the most packs), then sell everything:");
        var product = env.Schedule.ProductToday(WeekendTest.Saturday);
        if (product == null) { Verdict("D10 the counter sells Tournament Packs on Saturdays (calendar.txt's product)", false); return; }
        var rows = new List<string>();
        bool ok = true;
        foreach (var d in env.Block.Divisions.GroupBy(x => env.Tournament.For(x.Era)?.Info.Code).Select(g => g.First()))
        {
            var set = env.Tournament.For(d.Era)!;
            var p = env.Save(salt: 0xD10u + (uint)d.Era);
            Attach(env, p);
            int bought = 0, counterDp = 0, firstCounter = p.Collection.NextId;
            var counterIds = new HashSet<int>();
            for (int week = 0; week < 10; week++)
            {
                var rig = new WeekendTest.Rig(env, p);
                if (rig.Cal.Weekday != WeekendTest.Saturday) rig.ToDay(rig.Day + ((WeekendTest.Saturday - rig.Cal.Weekday) % 7 + 7) % 7);
                for (int k = 0; k < product.Limit; k++)
                {
                    int dp0 = p.Dp;
                    if (!env.Tournament.Buy(p, rig.Cal, product, set)) break;
                    counterDp += dp0 - p.Dp;
                    bought++;
                    int from = p.Collection.NextId;
                    p.OpenPack(set, new Random(week * 16 + k), set.Price, out _);
                    foreach (var x in p.Collection.All.Where(x => x.Id >= from)) counterIds.Add(x.Id);
                }
                var r = WeekendTest.RunPath(env, d.Id, "WWWUWWW", p);
                ok &= r.Error == null;
            }
            int prizeFrom = p.Collection.NextId;
            var prizeRig = new WeekendTest.Rig(env, p);
            int owed = p.Weekend.Owed.Count;
            prizeRig.Cup.Collect(p, env.Tournament);
            int sell0 = p.DpEarned.GetValueOrDefault(Ledger.Sell);
            int prizeSold = p.Collection.All.Where(x => x.Id >= prizeFrom).ToList().Sum(x => SellDesk.Sell(p, x, _ => 0));
            int counterSold = p.Collection.All.Where(x => counterIds.Contains(x.Id) && x.Paid > 0 && !x.AtDesk).ToList().Sum(x => SellDesk.Sell(p, x, _ => 0));
            int refunds = p.DpEarned.GetValueOrDefault(Ledger.PackRefund);
            // allIn reads the cup's placement pay (weekend) only: the finish bonus (weekend.finish, JAK-156) is pay for playing, not for packs.
            int entries = p.DpSpent.GetValueOrDefault(Ledger.WeekendEntry), pay = p.DpEarned.GetValueOrDefault(Ledger.Weekend), finishPaid = p.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
            double packBack = counterDp == 0 ? 0 : (double)(counterSold + prizeSold + refunds) / counterDp;
            double allIn = (double)(counterSold + prizeSold + refunds + pay) / (counterDp + entries);
            bool rowOk = bought == 10 * product.Limit && owed == 50 && prizeSold == 0 && packBack <= 0.5 && allIn < 1;
            ok &= rowOk;
            rows.Add($"{set.Info.Code} ({d.Id}): {bought} counter packs {counterDp:N0} DP, {owed} prize packs; sold {counterSold:N0} + prize copies {prizeSold} + refunds {refunds:N0} = "
                     + $"{packBack:P1} of the counter's DP; with the cup ({entries:N0} in, {pay:N0} placement back; the finish bonus {finishPaid:N0} apart) {allIn:P1}{(rowOk ? "" : " FAIL")}");
        }
        foreach (var r in rows) Console.WriteLine("    " + r);
        Verdict($"D10 ten weeks of counter packs and prize packs of the same set, in every era: at most 50% of the counter's DP comes back, the prize copies add 0, and with the cup's "
                + $"entries and placement pay ({Ledger.Weekend}) the whole stays below what went in", ok && rows.Count > 0);
    }

    // ---------------- no room a pack farm ----------------

    private static void WeekendPackFarm(WeekendTest.Env env, Dictionary<(string div, string path), WeekendTest.PathResult> d9, Action<string, bool> Verdict)
    {
        Console.WriteLine("\n No room is a pack farm: DP and time a prize pack, best case and every abandoned path, beside the counter's price:");
        var cheaperThanCounter = new List<string>();
        var cheaperThanPlaying = new List<string>();
        string PerPack(int dp, int packs) => packs == 0 ? "no pack" : $"{(double)dp / packs,6:0} DP a pack";
        foreach (var d in env.Block.Divisions)
        {
            var set = env.Tournament.For(d.Era)!;
            int bestDp = d.Entry - d.Pay[0] - WeekendCup.FinishFor(d, env.Block.Rounds), bestPacks = d.Packs[0] + env.Block.SweepPack, bestTime = env.Block.RoundsCost + env.Block.CutCost;
            var abandoned = WeekendTest.Paths.Where(x => x.Twin != null).Select(c =>
            {
                var a = d9[(d.Id, c.Name)];
                var t = d9[(d.Id, c.Twin!)];
                int net = a.DpIn - a.DpBack, twinNet = t.DpIn - t.DpBack;
                return (c, a, t, net, twinNet);
            }).ToList();
            var cheapest = abandoned.Where(x => x.a.Packs > 0).OrderBy(x => (double)x.net / x.a.Packs).FirstOrDefault();
            Console.WriteLine($"    {d.Id,-13} counter {set.Info.Code} {set.Price,4} DP a pack; best case (3-0 title) {PerPack(bestDp, bestPacks)}, {(double)bestPacks / bestTime:0.00} packs a time "
                              + $"({bestPacks} packs, {bestTime} time); cheapest abandoned path: {(cheapest.c == null ? "none pays a pack" : $"{cheapest.c.Name}: {PerPack(cheapest.net, cheapest.a.Packs)} (its played twin {PerPack(cheapest.twinNet, cheapest.t.Packs)})")}");
            foreach (var (c, a, t, net, twinNet) in abandoned)
            {
                bool noWin = !c.Script.Contains('W');
                if (a.Packs > 0 && noWin && (double)net / a.Packs < set.Price) cheaperThanCounter.Add($"{d.Id} {c.Name}: {PerPack(net, a.Packs)} < {set.Price}");
                // Cheaper than playing: fewer DP a pack than its twin (more packs for the DP, or the same packs for less DP).
                bool cheaper = a.Packs > 0 && (t.Packs == 0 || (long)net * t.Packs < (long)twinNet * a.Packs);
                if (cheaper) cheaperThanPlaying.Add($"{d.Id} {c.Name}: {PerPack(net, a.Packs)} vs {c.Twin} {PerPack(twinNet, t.Packs)}");
            }
        }
        Verdict($"no abandoned path with no duel won (Close up before round 1 or at 0-1 or 0-2, every round conceded) gets a pack cheaper than the counter"
                + (cheaperThanCounter.Count > 0 ? ": " + string.Join("; ", cheaperThanCounter.Take(6)) : ""), cheaperThanCounter.Count == 0);
        Verdict($"no abandoned path gets packs cheaper (DP a pack) than its played twin, in any room" + (cheaperThanPlaying.Count > 0 ? ": " + string.Join("; ", cheaperThanPlaying.Take(6)) : ""),
            cheaperThanPlaying.Count == 0);
    }

    // ---------------- the measured weekend ----------------

    private sealed class Measured
    {
        public int Weekends, Titles, Cut, Duels, Time, SkipTime, Errors;
        /// <summary>DpBack: placement and finish bonus (JAK-156); Finish: of it, the finish bonus.</summary>
        public long DpBack, Finish, Packs, SkipDp, SkipPacks;
        public readonly int[] Places = new int[5];
        public int SkipBeats;
    }

    /// <summary>The measured players (e, p 0.50, is D13's par: JAK-156 spec decision 5).</summary>
    private static readonly string[] Players = { "a p=0.55", "b p=0.75", "c median", "d best", "e p=0.50" };

    /// <summary>
    /// <paramref name="weekends"/> seeded weekends in one room for one player, through the real WeekendCup (Enter, RecordYours; CPU tables and
    /// the cut coined by the engine). Your duels: p 0.55, p 0.75, Brackets.Odds with your deck rated at the room's median or best seat, or p 0.50.
    /// The skip-Sunday twin of each weekend (3rd-4th as paid at round 3) is counted beside it.
    /// </summary>
    private static Measured MeasureRoom(WeekendTest.Env env, WeekendDivision d, int player, int weekends)
    {
        var m = new Measured();
        var p = env.Save(salt: 1, dp: 0);
        p.Exp = 50_000_000;   // past the top level: no level-ups (they pay tokens only)
        var cup = new WeekendCup(env.Block, env.Circuits, env.Library, env.Ratings);
        var cal = new GameCalendar(env.Schedule, p, () => true, _ => false);
        int divIndex = env.Block.Divisions.ToList().IndexOf(d);
        for (int i = 0; i < weekends; i++)
        {
            p.Weekend = new WeekendState();
            p.Collection.Salt = Hash.Mix(0x57454B44u, (uint)(divIndex * 16 + player), (uint)i);
            if (p.Dp < d.Entry) p.Earn(Ledger.Debug, 100_000);
            var e = cup.Enter(p, cal, d, "my deck", env.Tournament);
            if (e == null) { m.Errors++; continue; }
            var rng = new Random((int)Hash.Mix(0xD1CEu, (uint)(divIndex * 16 + player), (uint)i));
            var elos = e.Seats.Skip(1).Select(s => s.Elo).OrderBy(x => x).ToList();
            double you = player == 2 ? elos[elos.Count / 2] : elos[^1];
            bool madeCut = false;
            int skipDp = -1, skipPacks = -1, place = -1, guard = 0;
            for (int match = cup.CurrentMatch(p); match >= 0 && guard < 20; match = cup.CurrentMatch(p), guard++)
            {
                BracketEntrant them = match < WeekendCup.CutMatchBase
                    ? e.Seats[e.Rounds.TableOf(match, 0)!.Other(0)]
                    : e.Cut!.Slots[e.Cut.Opponent(match - WeekendCup.CutMatchBase)];
                double pw = player switch { 0 => 0.55, 1 => 0.75, 4 => 0.50, _ => Brackets.Odds(you, them.Elo) };
                var r = cup.RecordYours(p, env.Library, rng.NextDouble() < pw ? 0 : 1, DuelEnd.Natural, null);
                if (r == null) break;
                m.Duels++;
                if (r.MadeCut) { madeCut = true; skipDp = e.PaidDp + e.PaidFinish; skipPacks = e.PaidPacks; }
                if (r.Title) place = 0;
                else if (r.Out) place = r.Placement;
            }
            if (place < 0 || cup.CurrentMatch(p) >= 0) { m.Errors++; continue; }
            m.Weekends++;
            m.Places[Math.Min(4, place)]++;
            if (place == 0) m.Titles++;
            int full = e.PaidDp + e.PaidFinish;
            m.DpBack += full;
            m.Finish += e.PaidFinish;
            m.Packs += e.PaidPacks;
            m.Time += env.Block.RoundsCost + (madeCut ? env.Block.CutCost : 0);
            if (madeCut) m.Cut++;
            int sDp = madeCut ? skipDp : full, sPacks = madeCut ? skipPacks : e.PaidPacks;
            m.SkipDp += sDp;
            m.SkipPacks += sPacks;
            m.SkipTime += env.Block.RoundsCost;
            if (sDp > full || sPacks > e.PaidPacks) m.SkipBeats++;
        }
        return m;
    }

    private static void WeekendMeasured(WeekendTest.Env env, Dictionary<(string div, string path), WeekendTest.PathResult> d9, Action<string, bool> Verdict)
    {
        const int Weekends = 20_000;
        Console.WriteLine($"\n The measured weekend: {Weekends:N0} seeded weekends a room and player through the real WeekendCup (the model's estimates beside; c and d: your deck "
                          + "rated at the room's median or best seat, Brackets.Odds a duel; e: p 0.50, D13's par):");
        var jobs = env.Block.Divisions.SelectMany(d => Enumerable.Range(0, Players.Length).Select(pl => (d, pl))).ToList();
        var results = new Measured[jobs.Count];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, j => results[j] = MeasureRoom(env, jobs[j].d, jobs[j].pl, Weekends));
        Console.WriteLine($"    ({jobs.Count} runs, {watch.Elapsed.TotalSeconds:0} s)");
        Console.WriteLine($"    {"",-16} {"room",-13} {"player",-9} {"1st",6} {"2nd",6} {"3-4",6} {"1-2",6} {"0-3",6} | {"back",6} {"finish",6} {"net",7} {"packs",5} {"duels",5} {"net/duel",8} | {"est net",7} {"est packs",9}");
        int errors = 0, skipBeats = 0;
        var skipRows = new List<string>();
        for (int j = 0; j < jobs.Count; j++)
        {
            var (d, pl) = jobs[j];
            var m = results[j];
            errors += m.Errors;
            skipBeats += m.SkipBeats;
            double n = Math.Max(1, m.Weekends);
            double back = m.DpBack / n, net = back - d.Entry, packs = m.Packs / n, duels = m.Duels / n;
            string Pct(int k) => $"{m.Places[k] * 100.0 / n,5:0.0}%";
            var est = WeekendEstimates.TryGetValue(d.Id, out var e) ? e : default;
            string estNet = pl == 0 ? $"{e.avgNet,7:N0}" : pl == 1 ? $"{e.strongNet,7:N0}" : $"{"-",7}";
            string estPacks = pl == 0 ? $"{e.avgPacks,9:0.00}" : pl == 1 ? $"{e.strongPacks,9:0.00}" : $"{"-",9}";
            Console.WriteLine($"    WEEKEND-MEASURED {d.Id,-13} {Players[pl],-9} {Pct(0)} {Pct(1)} {Pct(2)} {Pct(3)} {Pct(4)} | {back,6:0} {m.Finish / n,6:0} {net,7:0} {packs,5:0.00} {duels,5:0.00} {net / Math.Max(0.01, duels),8:0} | {estNet} {estPacks}");
            double fullPerTime = m.Packs / (double)Math.Max(1, m.Time), skipPerTime = m.SkipPacks / (double)Math.Max(1, m.SkipTime);
            skipRows.Add($"{d.Id,-13} {Players[pl],-9} play Sunday {packs:0.00} packs, {net:0} DP in {m.Time / n:0.00} time ({fullPerTime:0.00} packs a time); skip it "
                         + $"{m.SkipPacks / n:0.00} packs, {m.SkipDp / n - d.Entry:0} DP in {m.SkipTime / n:0.00} time ({skipPerTime:0.00} packs a time)");
        }
        Console.WriteLine("    Sunday played or always skipped (the same weekends):");
        foreach (var r in skipRows.Where((_, i) => i % Players.Length < 2)) Console.WriteLine("      " + r);
        Verdict($"the measured weekend: {jobs.Count} rooms x players, {Weekends:N0} weekends each ({errors} not run to their end); skipping Sunday never pays more DP or packs than "
                + $"playing it ({skipBeats} weekends where it does)", errors == 0 && skipBeats == 0);

        // D13, the band row (WEEKEND-MIDNIGHT-PAY 2.5, the W2 retune): par (c median and e, p 0.50) at 10-minute duels, noted below 2,000 an hour;
        // b (p 0.75) at 5-minute duels, noted above its room's ceiling (5,000; 10,000 in the end-game rooms); FAIL when e or b is more than 60
        // from the expected table, or the best case (the D9 path "3-0, title 2-0": 6 duels at 5 minutes) is above 10,000 an hour.
        Console.WriteLine($"\n D13. The band row: c median and e (p 0.50) at 10-minute duels, b (p 0.75) at 5, the best case (a 3-0 title, 6 duels) at 5; expected from "
                          + $"WEEKEND-MIDNIGHT-PAY 2.5 (the W2 retune), e and b within {D13Tolerance}:");
        Measured Of(WeekendDivision d, int pl) => results[jobs.IndexOf((d, pl))];
        (double net, double duels) NetOf(WeekendDivision d, int pl) { var m = Of(d, pl); double n = Math.Max(1, m.Weekends); return (m.DpBack / n - d.Entry, m.Duels / n); }
        static double Hour(double net, double duels, double minutes) => duels <= 0 ? 0 : net / (duels * minutes / 60.0);
        var off = new List<string>();
        var over = new List<string>();
        var notes = new List<string>();
        foreach (var d in env.Block.Divisions)
        {
            bool known = WeekendD13Expected.TryGetValue(d.Id, out var x);
            var (cNet, cDuels) = NetOf(d, 2);
            var (eNet, eDuels) = NetOf(d, 4);
            var (bNet, bDuels) = NetOf(d, 1);
            double cHour = Hour(cNet, cDuels, 10), eHour = Hour(eNet, eDuels, 10), bFast = Hour(bNet, bDuels, 5);
            int ceiling = D13EndGameRooms.Contains(d.Id) ? D13EndGameCeiling : D13Ceiling;
            var best = d9.TryGetValue((d.Id, "3-0, title 2-0"), out var br) ? br : null;
            int bestNet = best == null ? int.MaxValue : best.DpBack - best.DpIn;
            double bestHour = Hour(bestNet, 6, 5);
            Console.WriteLine($"    WEEKEND-D13 {d.Id,-13} c median {cNet,6:+#,0;-#,0;0} ({cDuels:0.00} duels) {cHour,6:#,0}/h | e p=0.50 {eNet,6:+#,0;-#,0;0} (expected {(known ? $"{x.par:+#,0}" : "?"),6}, "
                              + $"{eNet - x.par,4:+0;-0;0}) {eHour,6:#,0}/h (expected {(known ? $"{x.parHour:#,0}" : "?")}) | b p=0.75 {bNet,6:+#,0;-#,0;0} (expected {(known ? $"{x.strong:+#,0}" : "?"),6}, "
                              + $"{bNet - x.strong,4:+0;-0;0}) {bFast,6:#,0}/h fast (expected {(known ? $"{x.strongFast:#,0}" : "?")}, ceiling {ceiling:N0}) | best {bestNet:+#,0} in 6 duels {bestHour,6:#,0}/h fast");
            if (!known || Math.Abs(eNet - x.par) > D13Tolerance) off.Add($"{d.Id} e {eNet:+#,0;-#,0} (expected {x.par:+#,0})");
            if (!known || Math.Abs(bNet - x.strong) > D13Tolerance) off.Add($"{d.Id} b {bNet:+#,0;-#,0} (expected {x.strong:+#,0})");
            if (best == null || best.Error != null || best.Place != 0 || bestHour > D13BestFail) over.Add($"{d.Id} {bestHour:#,0}/h{(best?.Error != null ? " " + best.Error : "")}");
            if (cHour < D13Floor) notes.Add($"{d.Id} c median {cHour:#,0}/h below {D13Floor:N0}");
            if (eHour < D13Floor) notes.Add($"{d.Id} e {eHour:#,0}/h below {D13Floor:N0}");
            if (bFast > ceiling) notes.Add($"{d.Id} b {bFast:#,0}/h fast above its ceiling {ceiling:N0}");
        }
        Console.WriteLine(notes.Count == 0 ? "    D13 notes: none (par at or above 2,000 an hour, the strong player under its room's ceiling, in every room)"
            : $"    D13 notes (not failures): {string.Join("; ", notes)}");
        Verdict($"D13 the p 0.50 (e) and p 0.75 (b) players' net a weekend within {D13Tolerance} of the design's expected table in every room"
                + (off.Count > 0 ? ": " + string.Join("; ", off) : ""), off.Count == 0);
        Verdict($"D13 the best case (a 3-0 title, 6 duels at 5 minutes, through the engine) is at most {D13BestFail:N0} DP an hour in every room"
                + (over.Count > 0 ? ": " + string.Join("; ", over) : ""), over.Count == 0);
    }
}
