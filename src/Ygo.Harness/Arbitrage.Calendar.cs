using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// The week at Gus's loops (JAK-59, docs/dev/CALENDAR-SPEC-2026-12-01.md 8.2): Stage 1's Q1-Q10 through the engine's own
/// <see cref="GameCalendar"/>, <see cref="GusPick"/>, <see cref="TournamentShelf"/> and <see cref="Profile.OpenPack(PackSet, Random, int, out int)"/>,
/// then Stage 2's Q5b, Q6 (with decision 25's held day), Q7b, Q9b and Q11. Stage 1 adds no DP source: every pack loop returns at most
/// half of what it took, time and Close up pay nothing, and a duel pays the same with or without the calendar. Stage 2's challenges pay
/// at most the week cap and 75 a counted duel. Returns the loops that fail.
/// </summary>
public static partial class Arbitrage
{
    public static int CalendarLoops(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, List<Personality> roster,
        Circuits circuits, Library library)
    {
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        Console.WriteLine("\nThe week at Gus's (JAK-59, CALENDAR-SPEC 8.2): no calendar loop is DP-positive; time pays nothing:");
        var campaignDir = Path.Combine(root, "campaign");
        var schedule = CalendarSchedule.Load(campaignDir);
        if (schedule.IsEmpty || schedule.Problems.Count > 0) { Verdict($"campaign/calendar.txt loads ({schedule.Problems.Count} problems)", false); return bad; }
        int none(uint _) => 0;
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        Profile Fresh(uint salt, int startWeekday = 0)
        {
            var p = new Profile { Dp = 50_000_000, Exp = 50_000_000 };
            p.Collection.Salt = salt;
            p.Collection.CommonestOf = Commonest;
            p.Collection.Texts = VersionSetup.Texts;
            p.Collection.Printings = printings;
            p.Career.BackfillDone = true;
            p.Calendar = CalendarState.NewSave();
            p.Calendar.StartWeekday = startWeekday;
            p.Calendar.FirstDay = false;
            return p;
        }
        GameCalendar Cal(Profile p) => new GameCalendar(schedule, p, () => true, id => CalendarEvents.InProgress(p, circuits, library, id));
        int SellAll(Profile p)
        {
            int got = 0;
            foreach (var c in p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk).ToList()) got += SellDesk.Sell(p, c, none);
            return got;
        }
        void NextDay(GameCalendar c) { if (c.Spent < 1) c.Count(DuelEnd.Natural, null); c.CloseUp(); }
        // A Tag Cup opens once its After circuit is cleared (Circuits.IsTagCupOpen): real play can't duel one that isn't open.
        void OpenTag(Profile p, int cup)
        {
            for (int ci = 0; ci <= circuits.TagCups[cup].After; ci++)
                for (int m = 0; m < circuits.All[ci].Matches.Count; m++) if (!p.HasWon(ci, m)) circuits.Record(p, ci, m, 0);
        }

        // ---- Q1: every set that can be a Pick: 10 packs at the quote, refunds, sell all; then 300 packs of the best set ----
        var house = new List<PackSet>();
        foreach (var f in Directory.GetFiles(Path.Combine(root, "decks", "history"), "*.ydk").OrderBy(f => f).Take(12))
        {
            var r = Deck.LoadYdk(f);
            var name = Path.GetFileNameWithoutExtension(f);
            house.Add(SelectionPacks.Build(name, "SP-" + name, r.Main.Concat(r.Extra).Select(x => Banlist.BaseCode(x, cards)), null, 2026, printings, cards,
                SelectionPacks.PriceFor(name, circuits)));
        }
        var candidates = catalog.Sets.Where(s => s.Price > 0 && s.CardCount > 0).Concat(house.Where(h => h.CardCount > 0)).ToList();
        int shareChecked = 0, shareWrong = 0, refundOver = 0;
        (string code, int spent, int back) PickRun(PackSet set, uint salt, int days)
        {
            var p = Fresh(salt);
            var c = Cal(p);
            int spent = 0, refunds = 0;
            for (int d = 0; d < days; d++)
            {
                p.Calendar.Picks[p.Calendar.Day] = set.Info.Code;
                var prices = GusPick.Quote(c, set, set, schedule.PickPacks);
                if (!GusPick.Buy(p, c, set, set, prices)) break;
                for (int k = 0; k < prices.Count; k++)
                {
                    int paidBefore = p.Collection.All.Sum(x => x.Paid);
                    var got = p.OpenPack(set, new Random(unchecked((int)salt) + d * 31 + k), prices[k], out var refund);
                    refunds += refund;
                    spent += prices[k];
                    if (refund > prices[k] / 2) refundOver++;
                    if (got.All(g => g.added.Kept))
                    {
                        shareChecked++;
                        if (p.Collection.All.Sum(x => x.Paid) - paidBefore != prices[k]) shareWrong++;
                    }
                }
                NextDay(c);
            }
            return (set.Info.Code, spent, refunds + SellAll(p));
        }
        var q1 = candidates.AsParallel().AsOrdered().Select((s, i) => PickRun(s, 0xC1u + (uint)i, 1)).ToList();
        var bestQ1 = q1.OrderByDescending(t => t.back / (double)Math.Max(1, t.spent)).First();
        double meanQ1 = q1.Average(t => t.back / (double)Math.Max(1, t.spent));
        Verdict($"Q1 every set that can be a Pick ({catalog.Sets.Count(s => s.Price > 0 && s.CardCount > 0)} sets, {house.Count} house packs): 10 packs at the quote, refunds, sell all: "
                + $"best {bestQ1.code} {bestQ1.back:N0} back for {bestQ1.spent:N0} = {bestQ1.back / (double)bestQ1.spent:P1} (mean {meanQ1:P1}; at most 50%)",
            q1.All(t => t.back * 2 <= t.spent));
        var bestSet = candidates.First(s => s.Info.Code == bestQ1.code);
        var q1b = PickRun(bestSet, 0xB357, 30);
        Verdict($"Q1 300 packs of the best set ({bestSet.Info.Code}, 30 days of 10 at Gus's price): {q1b.back:N0} back for {q1b.spent:N0} = {q1b.back / (double)Math.Max(1, q1b.spent):P1} (at most 50%)",
            q1b.spent > 0 && q1b.back * 2 <= q1b.spent);
        Verdict($"Q1 every copy's Paid shares sum to the price paid ({shareChecked - shareWrong} of {shareChecked} packs with every pull kept); refund cap price / 2 ({refundOver} over)",
            shareChecked > 0 && shareWrong == 0 && refundOver == 0);

        // ---- Q2: 12 single packs of a 600, a 2,100 and a 1,250 house Pick; a box of each ----
        PackSet Priced(Func<PackSet, bool> where, int price, string code)
        {
            var real = catalog.Sets.FirstOrDefault(s => s.Price == price && where(s));
            if (real != null) return real;
            var from = catalog.Sets.First(where);
            return new PackSet { Info = new SetInfo { Code = code, Name = from.Info.Name, Date = from.Info.Date, CardCount = from.Info.CardCount }, Pool = from.Pool, Price = price, Sink = from.Sink };
        }
        var s600 = Priced(s => !PackCatalog.IsRaritySet(s), 600, "Q2-600");
        var s2100 = Priced(PackCatalog.IsRaritySet, 2100, "Q2-2100");
        var h1250 = SelectionPacks.Build(house.Count > 0 ? house[0].Info.Name : "house", "SP-q2", house.Count > 0 ? house[0].Pool.Values.SelectMany(x => x) : Array.Empty<uint>(),
            null, 2026, printings, cards, 1250);
        foreach (var (set, pick) in new[] { (s600, 510), (s2100, 1785), (h1250, 1065) })
        {
            int price = set.Price;
            var p = Fresh(0x2000 + (uint)price);
            var c = Cal(p);
            p.Calendar.Picks[p.Calendar.Day] = set.Info.Code;
            int pick0 = p.DpSpent.GetValueOrDefault(Ledger.PickPacks), sink0 = p.DpSpent.GetValueOrDefault(set.Sink);
            var paid = new List<int>();
            for (int i = 0; i < 12; i++)
            {
                var q = GusPick.Quote(c, set, set, 1);
                if (!GusPick.Buy(p, c, set, set, q)) break;
                paid.Add(q[0]);
                p.OpenPack(set, new Random(i), q[0], out _);
            }
            int pickSpent = p.DpSpent.GetValueOrDefault(Ledger.PickPacks) - pick0, sinkSpent = p.DpSpent.GetValueOrDefault(set.Sink) - sink0;
            int box = ShopPrices.Box(set), boxes0 = p.DpSpent.GetValueOrDefault(Ledger.Boxes);
            var opened = BoosterBox.Open(p, set, box, new Random(5));
            int boxSpent = p.DpSpent.GetValueOrDefault(Ledger.Boxes) - boxes0;
            int twinBox = ShopPrices.Box(new PackSet { Info = new SetInfo { Code = "TWIN" }, Pool = set.Pool, Price = price });
            bool ok = paid.Count == 12 && paid.Take(10).All(x => x == pick) && paid.Skip(10).All(x => x == price) && pickSpent == 10 * pick && sinkSpent == 2 * price
                      && boxSpent == box && box == twinBox && set.Price == price;
            Verdict($"Q2 a {price:N0} Pick ({set.Info.Code}{(SelectionPacks.IsHousePack(set) ? ", house" : PackCatalog.IsRaritySet(set) ? ", rarity" : "")}): 12 single packs "
                    + $"{string.Join(",", paid.GroupBy(x => x).Select(g => $"{g.Count()}x{g.Key}"))}: {pickSpent:N0} under {Ledger.PickPacks} (saved {10 * (price - pick):N0}), "
                    + $"{sinkSpent:N0} under {set.Sink}; a box {boxSpent:N0} = ShopPrices.Box {box:N0} (a non-Pick twin {twinBox:N0}); PackSet.Price still {set.Price:N0}", ok);
        }

        // ---- Q3: every kept tournament set: 5 packs, open, sell; then 300 packs ----
        var gameCards = CalendarTest.GameCards(root);
        var shelf = new TournamentShelf(printings, gameCards, schedule.TournamentPrice);
        var product = schedule.ProductToday(5)!;
        int TourPrice(PackSet s) => 50 * (int)Math.Ceiling(1.5 * ShopPrices.BoosterByYear.First(b => int.Parse(s.Year) <= b.upTo).price / 50.0);
        (string code, int spent, int back) TourRun(PackSet set, uint salt, int saturdays)
        {
            var p = Fresh(salt, startWeekday: 5);
            var c = Cal(p);
            int spent = 0, refunds = 0;
            for (int w = 0; w < saturdays; w++)
            {
                c.WeekdayOverride = 5;
                for (int k = 0; k < product.Limit; k++)
                {
                    if (!shelf.Buy(p, c, product, set)) break;
                    spent += set.Price;
                    p.OpenPack(set, new Random(unchecked((int)salt) + w * 7 + k), set.Price, out var refund);
                    refunds += refund;
                }
                NextDay(c);
            }
            return (set.Info.Code, spent, refunds + SellAll(p));
        }
        var q3 = shelf.Sets.AsParallel().AsOrdered().Select((s, i) => TourRun(s, 0x3000u + (uint)i, 1)).ToList();
        var bestQ3 = q3.OrderByDescending(t => t.back / (double)Math.Max(1, t.spent)).First();
        var wrongPrice = shelf.Sets.Where(s => s.Price != TourPrice(s)).Select(s => s.Info.Code).ToList();
        Verdict($"Q3 every kept tournament set ({shelf.Sets.Count}): 5 packs, open, sell: best {bestQ3.code} {bestQ3.back:N0} back for {bestQ3.spent:N0} = "
                + $"{bestQ3.back / (double)Math.Max(1, bestQ3.spent):P1} (mean {q3.Average(t => t.back / (double)Math.Max(1, t.spent)):P1}; at most 50%); priced by 5.2"
                + $"{(wrongPrice.Count > 0 ? ": not " + string.Join(",", wrongPrice) : "")}",
            q3.All(t => t.spent == product.Limit * shelf.Sets.First(s => s.Info.Code == t.code).Price && t.back * 2 <= t.spent) && wrongPrice.Count == 0);
        var q3b = TourRun(shelf.Sets.First(s => s.Info.Code == bestQ3.code), 0x3B57, 60);
        Verdict($"Q3 300 packs of {bestQ3.code} (60 Saturdays of 5): {q3b.back:N0} back for {q3b.spent:N0} = {q3b.back / (double)Math.Max(1, q3b.spent):P1} (at most 50%)",
            q3b.spent == 300 * shelf.Sets.First(s => s.Info.Code == bestQ3.code).Price && q3b.back * 2 <= q3b.spent);

        // ---- Q4: Saturday: buy 5, a 6th; reload; buy again; every other weekday ----
        {
            var tset = shelf.For(2026)!;
            var p = Fresh(0x4000, startWeekday: 5);
            var c = Cal(p);
            var buys = Enumerable.Range(0, 6).Select(_ => shelf.Buy(p, c, product, tset)).ToList();
            var scratch = Path.Combine(Path.GetTempPath(), "ygo-calendar-arb-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(scratch);
            bool afterReload;
            int dpReload;
            try
            {
                var path = Path.Combine(scratch, "q4.txt");
                p.Save(path, backup: false);
                var q = Profile.Load(path)!;
                int before = q.Dp;
                afterReload = shelf.Buy(q, Cal(q), product, tset);
                dpReload = before - q.Dp;
            }
            finally { try { Directory.Delete(scratch, true); } catch { } }
            var otherDays = new List<string>();
            for (int d = 0; d < 7; d++)
            {
                if (d == 5) continue;
                var o = Fresh(0x4100 + (uint)d, startWeekday: d);
                if (shelf.Buy(o, Cal(o), product, tset)) otherDays.Add(GameCalendar.ShortName(d));
            }
            Verdict($"Q4 Saturday: buys {string.Join(",", buys.Select(b => b ? 1 : 0))} (the 6th refused); after a reload refused ({!afterReload}, {dpReload} DP moved); sold on other days: "
                    + $"{(otherDays.Count == 0 ? "none" : string.Join(",", otherDays))}", buys.Take(5).All(b => b) && !buys[5] && !afterReload && dpReload == 0 && otherDays.Count == 0);
        }

        // ---- Q5: 70 days of each; DP a duel against a twin with no calendar ----
        {
            var data = Accomplishments.Load(campaignDir);
            var featured = FeaturedShelves.Load(Path.Combine(campaignDir, FeaturedShelves.FileName));
            Profile Cleared(uint salt)
            {
                var p = Fresh(salt);
                for (int ci = 0; ci < circuits.All.Count; ci++)
                    for (int m = 0; m < circuits.All[ci].Matches.Count; m++) circuits.Record(p, ci, m, 0);
                return p;
            }
            var shelves = ShopShelves.Build(Cleared(0x5000), circuits, catalog, featured, house, Array.Empty<PackSet>());
            // JAK-155: the run's one-time DP (first wins, first-time Scorebook pay, tiers, backfill) apart from the rest, for the band row.
            int onceWith = 0, winWith = 0, repeatWith = 0, calWith = 0;
            string Run(string kind, out int days, out int dpWith, out int dpWithout, out int duels, out bool listed)
            {
                onceWith = winWith = repeatWith = calWith = 0;
                var a = Cleared(0x5001);
                var b = Cleared(0x5001);
                var c = Cal(a);
                c.DayStarted += (_, _) => GusPick.Choose(c, shelves);
                GusPick.Choose(c, shelves);
                int dpA0 = a.Dp, dpB0 = b.Dp;
                duels = 0;
                listed = true;
                for (int d = 0; d < 70; d++)
                {
                    var end = kind switch { "conceded" => DuelEnd.Conceded, "left" => DuelEnd.Left, _ => DuelEnd.Natural };
                    int ci = d % circuits.All.Count, mi = d % circuits.All[ci].Matches.Count;
                    var ra = circuits.Record(a, ci, mi, 0, conceded: end == DuelEnd.Conceded);
                    var rb = circuits.Record(b, ci, mi, 0, conceded: end == DuelEnd.Conceded);
                    // JAK-155's mutant (q5): the rematch win raised to 450 in the reward Circuits.Record hands back, the 300 extra paid through the
                    // game's Circuits.PayDuel under the circuit's ledger kind, on both saves (so Q5's twin check still holds); the Scorebook's
                    // repeat pay below reads the raised WinDp as the game would. (The rematch pay is a constant, Circuits.RepeatWinDp: no data
                    // file holds it, and the Scorebook's repeat pay is capped at the win's DP, so a richer accomplishments.txt can't reach the line.)
                    if (kind == "win" && BandBroken("q5"))
                        foreach (var (pp, rr) in new[] { (a, ra), (b, rb) })
                            if (rr != null && rr.Repeat && rr.Dp == Circuits.RepeatWinDp) { Circuits.PayDuel(pp, Ledger.Circuit, 0, 450 - rr.Dp); rr.Dp = rr.WinDp = 450; }
                    string? ev = kind == "event" ? CalendarEvents.Road : null;
                    if (kind == "event") a.Road.Active = new RoadProgress();
                    c.Count(end, ev);
                    var stats = CareerTest.Full(cards);
                    var ctxA = new CareerContext { Mode = CareerMode.Circuit, End = end, Winner = 0, Reward = ra, DeckName = "farm", Opponent = "vera" };
                    var ctxB = new CareerContext { Mode = CareerMode.Circuit, End = end, Winner = 0, Reward = rb, DeckName = "farm", Opponent = "vera" };
                    // The app doesn't pass the calendar to the Scorebook in Stage 1; passed here, it must change nothing.
                    var resA = data.AfterDuel(a, stats, ctxA, c);
                    var resB = data.AfterDuel(b, CareerTest.Full(cards), ctxB);
                    onceWith += (ra?.FirstWin == true ? ra.Dp : 0) + resA.FirstDp + resA.CareerDp + resA.BackfillDp;
                    winWith += ra?.FirstWin == false ? ra.Dp : 0;
                    repeatWith += resA.RepeatDp;
                    calWith += resA.DayDp + resA.WeekDp;
                    // Listed finds only: All Week Long is a secret that needs the calendar, so save a alone finds it on its 7th day. The DP stays compared in full.
                    string Listed(CareerResult r) => string.Join(",", r.Earned.Where(x => !x.Def.Hidden).Select(x => x.Def.Id));
                    listed &= resA.Dp == resB.Dp && Listed(resA) == Listed(resB);
                    duels++;
                    c.TurnIfDue();
                    if (kind == "event") { a.Road.Active = null; c.TurnIfDue(); }   // the run abandoned after its first counted duel
                    else c.CloseUp();
                }
                days = c.Day;
                dpWith = a.Dp - dpA0;
                dpWithout = b.Dp - dpB0;
                return kind;
            }
            foreach (var (kind, wantDays, what) in new[] { ("win", 70, "one counted single win then Close up"), ("conceded", 0, "concessions only"), ("left", 0, "settled quits only (Left)"),
                         ("event", 70, "one whole-day event (a Road run) abandoned after its first counted duel") })
            {
                Run(kind, out var days, out var dpWith, out var dpWithout, out var duels, out var listed);
                Verdict($"Q5 70 days of {what}: {days} days pass (want {wantDays}); DP a duel {dpWith / (double)duels:N1} = the twin without the calendar {dpWithout / (double)duels:N1}; "
                        + $"a duel counted with a running calendar passed to the Scorebook pays and lists the same ({listed})", days == wantDays && dpWith == dpWithout && listed);
                // The band row (JAK-155, ECONOMY-TARGETS 6; the main circuits' repeat play is in the average band): the cleared save's rematch win,
                // its repeat pay and the calendar, a duel, at 6 and 12 duels an hour; first wins and first-time pay apart.
                if (kind == "win")
                {
                    double perDuel = (dpWith - onceWith) / (double)Math.Max(1, duels);
                    Console.WriteLine($"    band input: {duels} duels, {dpWith:N0} DP (rematch wins {winWith:N0}, repeat pay {repeatWith:N0}, calendar {calWith:N0}), of it {onceWith:N0} one-time: {perDuel:0.0} repeatable DP a duel");
                    Band("q5", duels, perDuel * 6, perDuel * 12, onceWith, Verdict, "first wins and first-time Scorebook pay in the 70 days");
                }
            }
            // No Pick twice in a week over the 70 days of single wins.
            var w = Cleared(0x5100);
            var wc = Cal(w);
            var log = new List<(int week, string code)>();
            wc.DayStarted += (_, _) => { GusPick.Choose(wc, shelves); log.Add((wc.Week, w.Calendar.Picks[wc.Day])); };
            GusPick.Choose(wc, shelves);
            log.Add((wc.Week, w.Calendar.Picks[wc.Day]));
            for (int d = 0; d < 70; d++) NextDay(wc);
            var twice = log.GroupBy(x => x.week).Where(g => g.Count() != g.Select(x => x.code).Distinct().Count()).Select(g => g.Key).ToList();
            Verdict($"Q5 no Pick twice in a week over {log.Count} days ({log.Select(x => x.week).Distinct().Count()} weeks){(twice.Count > 0 ? ": twice in weeks " + string.Join(",", twice) : "")}",
                twice.Count == 0 && log.Count == 71);
        }

        // ---- Q6t: time ----
        {
            var rows = new List<string>();
            bool ok = true;
            // A day of 4 singles.
            {
                var p = Fresh(0x6001);
                var c = Cal(p);
                var turned = new List<bool>();
                for (int i = 0; i < 4; i++) { c.Count(DuelEnd.Natural, null); turned.Add(c.TurnIfDue()); }
                ok &= turned.SequenceEqual(new[] { false, false, false, true });
                rows.Add($"4 singles: turned at duel {turned.IndexOf(true) + 1}");
            }
            // 2 singles and a Tag Cup cleared in 5 duels (a loss, a win, a loss, two wins).
            {
                var p = Fresh(0x6002);
                var c = Cal(p);
                int cup = circuits.TagCups.Count > 1 ? 1 : 0;
                var id = CalendarEvents.TagCup(circuits.TagCups[cup]);
                OpenTag(p, cup);
                c.Count(DuelEnd.Natural, null); c.Count(DuelEnd.Natural, null);
                var turned = new List<bool>();
                int won = 0;
                foreach (var win in new[] { false, true, false, true, true })
                {
                    c.Count(DuelEnd.Natural, id);
                    if (win) p.MatchWins[Circuits.TagKey(cup, won++)] = 1;
                    turned.Add(c.TurnIfDue());
                }
                bool clearedAll = won == circuits.TagCups[cup].Matches.Count;
                ok &= clearedAll && turned.SequenceEqual(new[] { false, false, false, false, true });
                rows.Add($"2 singles + a Tag Cup in 5 duels: turned at cup duel {turned.IndexOf(true) + 1}");
            }
            // 3 singles and a Library cup (overflow): Spent 6, turns when it's cleared, nothing carried.
            {
                var p = Fresh(0x6003);
                var c = Cal(p);
                var id = CalendarEvents.LibraryCup(library.Cups[0]);
                for (int i = 0; i < 3; i++) c.Count(DuelEnd.Natural, null);
                var turned = new List<bool>();
                int spentAt = 0;
                var matches = Enumerable.Range(0, library.Cups[0].Matches.Count).Where(m => !library.Cups[0].Matches[m].Champion).ToList();
                foreach (var m in matches)
                {
                    c.Count(DuelEnd.Natural, id);
                    spentAt = c.Spent;
                    p.LibraryWins[library.Key(0, m)] = 1;
                    turned.Add(c.TurnIfDue());
                }
                ok &= turned.Take(turned.Count - 1).All(t => !t) && turned[^1] && spentAt == 6 && c.Spent == 0;
                rows.Add($"3 singles + a Library cup: spent {spentAt}, turned after its last match, next day {c.Spent}");
            }
            // A Road run losing the same stop again and again: free to its 8th duel (the day held), released at the 8th (the time is
            // spent, so the day turns there); the next day's first duel spends the run's cost again.
            {
                var p = Fresh(0x6004);
                var c = Cal(p);
                p.Road.Active = new RoadProgress();
                var spent = new List<int>();
                var turned = new List<bool>();
                for (int i = 0; i < 9; i++) { c.Count(DuelEnd.Natural, CalendarEvents.Road); spent.Add(c.Spent); turned.Add(c.TurnIfDue()); }
                ok &= spent.Take(8).All(x => x == 4) && turned.Take(7).All(t => !t) && turned[7] && spent[8] == 4;
                rows.Add($"a Road run lost 9 times: spent {string.Join(",", spent)}, turned at duel {turned.IndexOf(true) + 1}");
            }
            // A Tag Cup lost 10 times on an otherwise empty day: the 9th spends 1, the 10th the last 1, and the day turns.
            {
                var p = Fresh(0x6005);
                var c = Cal(p);
                var id = CalendarEvents.TagCup(circuits.TagCups[0]);
                OpenTag(p, 0);
                var spent = new List<int>();
                var turned = new List<bool>();
                for (int i = 0; i < 10; i++) { c.Count(DuelEnd.Natural, id); spent.Add(c.Spent); turned.Add(c.TurnIfDue()); }
                ok &= spent.Take(8).All(x => x == 2) && turned.IndexOf(true) == 9;
                rows.Add($"a Tag Cup lost 10 times: spent {string.Join(",", spent.Take(9))},4 then turned at duel {turned.IndexOf(true) + 1}");
            }
            Verdict("Q6t time: " + string.Join("; ", rows), ok);
        }

        // ---- Q7: the same day reloaded 50 times; a day turned by a result, then reloaded ----
        {
            var featured = FeaturedShelves.Load(Path.Combine(campaignDir, FeaturedShelves.FileName));
            var p = Fresh(0x7000);
            for (int ci = 0; ci < 3; ci++) for (int m = 0; m < circuits.All[ci].Matches.Count; m++) circuits.Record(p, ci, m, 0);
            OpenTag(p, 0);
            ShopShelves Shelves(Profile x) => ShopShelves.Build(x, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());
            var c = Cal(p);
            c.DayStarted += (_, _) => GusPick.Choose(c, Shelves(p));
            GusPick.Choose(c, Shelves(p));
            c.Count(DuelEnd.Natural, null);
            c.Count(DuelEnd.Natural, CalendarEvents.TagCup(circuits.TagCups[0]));
            string Sig(Profile x) => $"day {x.Calendar.Day} spent {x.Calendar.Spent} pick {(x.Calendar.Picks.TryGetValue(x.Calendar.Day, out var k) ? k : "-")} tournament "
                                     + $"{shelf.For(circuits.ShopYear(x))?.Info.Code} events {string.Join(",", x.Calendar.Events.Select(e => $"{e.Key}:{e.Value.Duels}"))}";
            var scratch = Path.Combine(Path.GetTempPath(), "ygo-calendar-q7-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(scratch);
            try
            {
                var path = Path.Combine(scratch, "q7.txt");
                var want = Sig(p);
                var q = p;
                var sigs = new List<string>();
                for (int i = 0; i < 50; i++)
                {
                    q.Save(path, backup: false);
                    q = Profile.Load(path)!;
                    GusPick.EnsureToday(Cal(q), () => Shelves(q));
                    sigs.Add(Sig(q));
                }
                Verdict($"Q7 the same day reloaded 50 times: {sigs.Distinct().Count()} distinct state(s) ({want})", sigs.All(s => s == want));
                c.Count(DuelEnd.Natural, null);
                p.MatchWins[Circuits.TagKey(0, 0)] = 1; p.MatchWins[Circuits.TagKey(0, 1)] = 1; p.MatchWins[Circuits.TagKey(0, 2)] = 1;
                c.Count(DuelEnd.Natural, null);
                bool turned = c.TurnIfDue();
                var after = Sig(p);
                p.Save(path, backup: false);
                var r = Profile.Load(path)!;
                bool rechosen = GusPick.EnsureToday(Cal(r), () => Shelves(r));
                Verdict($"Q7 a day turned by a result ({turned}), then reloaded: the same ({Sig(r)}; rechosen {rechosen})", turned && Sig(r) == after && !rechosen);
            }
            finally { try { Directory.Delete(scratch, true); } catch { } }
        }

        // ---- Q8: sell on each weekday; buy at the van and the used market on each: the same DP every day ----
        {
            var set = catalog.Sets.First(s => !PackCatalog.IsRaritySet(s) && s.Price >= 150);
            var pool = cards.All.Where(x => x.Alias == 0 && printings.Of(x.Code, 0).Length > 1).Take(400).Select(x => x.Code).ToList();
            var items = pool.Take(12).Select(x => (x, Commonest(x), 8, 400)).ToList();
            var results = new List<string>();
            for (int d = 0; d < 7; d++)
            {
                var p = Fresh(0x8000, startWeekday: d);
                var c = Cal(p);
                for (int i = 0; i < 6; i++) if (p.Spend(set.Sink, set.Price)) p.OpenPack(set, new Random(i), out _);
                int sold = SellAll(p);
                int used = 0;
                foreach (var l in UsedMarket.Listings(p, pool, 2026, printings, cards).Where(l => UsedMarket.Blocked(p, l) == null).Take(3).ToList()) { int dp0 = p.Dp; UsedMarket.Buy(p, l); used += dp0 - p.Dp; }
                int van = 0;
                foreach (var l in MothsVan.Shelf(p, items).Where(l => MothsVan.Blocked(p, l) == null).Take(2).ToList()) { int dp0 = p.Dp; MothsVan.Buy(p, l, shelf: true); van += dp0 - p.Dp; }
                results.Add($"{GameCalendar.ShortName(c.Weekday)} sold {sold} used {used} van {van} dp {p.Dp}");
            }
            var numbers = results.Select(r => r.Substring(4)).Distinct().ToList();
            Verdict($"Q8 the same sells and buys on each weekday give the same DP ({results[0].Substring(4)}; {numbers.Count} distinct over 7 days)", numbers.Count == 1);
        }

        // ---- Q9: a Friday with Tag Night under way; New Game+ that day ----
        {
            var p = Fresh(0x9000, startWeekday: CalendarState.OldSaveWeekday);
            OpenTag(p, 0);
            var c = Cal(p);
            c.Count(DuelEnd.Natural, null); c.Count(DuelEnd.Natural, null);
            c.Count(DuelEnd.Natural, CalendarEvents.TagCup(circuits.TagCups[0]));
            bool held = c.Holding && !c.TurnIfDue();
            int day = c.Day;
            p.NewGamePlus(circuits);
            int dayAfter = c.Day;
            c.AfterNewGamePlus();
            Verdict($"Q9 a held Tag Night Friday ({held}), New Game+ that day: Day {day} -> {dayAfter}; the cup stops holding (holding {c.Holding}); the time was spent, so the day turns "
                    + $"(day {c.Day})", held && dayAfter == day && !c.Holding && c.Day == day + 1);
            // Library holds survive New Game+ (LibraryWins are never cleared): a cup under way still holds.
            var l = Fresh(0x9100);
            var lc = Cal(l);
            lc.Count(DuelEnd.Natural, null); lc.Count(DuelEnd.Natural, null);
            lc.Count(DuelEnd.Natural, CalendarEvents.LibraryCup(library.Cups[0]));
            l.NewGamePlus(circuits);
            lc.AfterNewGamePlus();
            Verdict($"Q9 a Library cup under way still holds after New Game+ (holding {lc.Holding}, day {lc.Day})", lc.Holding && lc.Day == 0);
        }

        // ---- Q10: static data ----
        {
            var check = schedule.Check(circuits, library);
            var product10 = schedule.Products.FirstOrDefault();
            bool costs = schedule.Events.All(e => e.WholeDay ? e.Cost == 0 : e.Cost >= 1 && e.Cost <= 4);
            Verdict($"Q10 static data: day-time {schedule.DayTime}, event-duels {schedule.EventDuels}, pick-off {schedule.PickOff} (at most 30), the product {product10?.Id} {product10?.Limit} a day "
                    + $"only on {string.Join(",", product10?.Days.Select(GameCalendar.ShortName) ?? Array.Empty<string>())}; Check {check.Count} problems (no weekday gate on required content); "
                    + $"every cost 1-4 or day ({costs})",
                schedule.DayTime == 4 && schedule.EventDuels == 8 && schedule.PickOff <= 30 && product10 != null && product10.Limit == 5 && product10.Days.SequenceEqual(new[] { 5 })
                && check.Count == 0 && costs);
        }

        bad += ChallengeLoops(cards, schedule, circuits, library, campaignDir, Fresh);
        return bad;
    }

    /// <summary>
    /// Stage 2's loops (CALENDAR-SPEC 8.2: Q5b, Q6 with decision 25's held day, Q7b, Q9b, Q11), each played as the app plays a result
    /// (<see cref="CalendarTest.Challenges"/>: Count, the Scorebook's pass, TurnIfDue; OnDayStarted; EnsureDaily at every load). The
    /// challenges pay at most 1,500 a week and 75 a counted duel; nothing pays twice for one day or week id. Returns the loops that fail.
    /// </summary>
    private static int ChallengeLoops(ICardDataProvider cards, CalendarSchedule schedule, Circuits circuits, Library library, string campaignDir,
        Func<uint, int, Profile> fresh)
    {
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        var data = Accomplishments.Load(campaignDir);
        if (schedule.WeekCap <= 0 || schedule.DailyMin <= 0 || schedule.WeeklyMin <= 0)
        {
            Verdict($"Stage 2's rules load (daily-min {schedule.DailyMin}, weekly-min {schedule.WeeklyMin}, week-cap {schedule.WeekCap})", false);
            return bad;
        }
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-calendar-stage2-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            CalendarTest.Challenges Drive(Profile p) => new CalendarTest.Challenges(p, data, schedule, circuits, library, scratch, cards);
            Profile Monday(uint salt) => fresh(salt, 0);
            Profile Cleared(uint salt)
            {
                var p = Monday(salt);
                for (int ci = 0; ci < circuits.All.Count; ci++)
                    for (int m = 0; m < circuits.All[ci].Matches.Count; m++) if (!p.HasWon(ci, m)) circuits.Record(p, ci, m, 0);
                return p;
            }
            int cap = schedule.WeekCap;
            double perDuel = cap / (double)schedule.WeeklyMin;   // 75: the bound of 7.3

            // ---- Q5b: Q5's first loop (70 days of one counted single win, then Close up) with full stats and the Stage 2 pass ----
            {
                var a = Cleared(0x5B01);
                var b = Cleared(0x5B01);
                var d = Drive(a);
                int dpA0 = a.Dp, dpB0 = b.Dp, duels = 0;
                for (int day = 0; day < 70; day++)
                {
                    int ci = day % circuits.All.Count, mi = day % circuits.All[ci].Matches.Count;
                    var ra = circuits.Record(a, ci, mi, 0);
                    var rb = circuits.Record(b, ci, mi, 0);
                    d.Duel(new CareerContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = 0, Reward = ra, DeckName = "farm", Opponent = "vera" }, CareerTest.Full(cards));
                    data.AfterDuel(b, CareerTest.Full(cards), new CareerContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = 0, Reward = rb, DeckName = "farm", Opponent = "vera" });
                    duels++;
                    d.C.CloseUp();
                }
                int dpWith = a.Dp - dpA0, dpWithout = b.Dp - dpB0;
                Verdict($"Q5b 70 days of one counted single win (full stats) then Close up: {d.C.Day} days pass; calendar DP {d.CalendarDp} (want 0: the daily needs 2 counted duels, "
                        + $"the weeklies 20); DP a duel {dpWith / (double)duels:N1} = the twin without the calendar {dpWithout / (double)duels:N1}",
                    d.C.Day == 70 && d.CalendarDp == 0 && dpWith == dpWithout);
            }

            // ---- Q6: one week each at 28, 21, 14 and 7 counted single duels, and about 42 with an event a day ----
            {
                uint salt = CalendarTest.FridayLightsSalt(data, schedule);
                var weeks = CalendarTest.CapWeeks(s => Drive(Monday(s)), salt, CalendarEvents.TagCup(circuits.TagCups[circuits.TagCups.Count > 1 ? 1 : 0]));
                foreach (var w in weeks)
                    Console.WriteLine($"      {w.Name}: {w.Counted} counted duels, {w.Dp:N0} calendar DP ({w.Dp / (double)Math.Max(1, w.Counted):N1} a counted duel; at most "
                                      + $"{w.MaxRate:N1} at any point); the week after (20 losses): {w.NextDp} DP, {w.NextPaidAtStart} paid at its start");
                Verdict($"Q6 weeks of 28, 21, 14, 7 and about 42 counted duels pay {string.Join(" / ", weeks.Select(w => w.Dp.ToString("N0")))} (want 1,500 / 1,500 / 600 / 0 / 1,500); "
                        + $"never above {perDuel:N0} a counted duel (most {weeks.Max(w => w.MaxRate):N1}); held challenges forfeited at the day and week change (the weeks after pay "
                        + $"{weeks.Sum(w => w.NextDp)})",
                    weeks.Select(w => w.Dp).SequenceEqual(new[] { 1500, 1500, 600, 0, 1500 }) && weeks.Select(w => w.Counted).SequenceEqual(new[] { 28, 21, 14, 7, 42 })
                    && weeks.All(w => w.MaxRate <= perDuel + 1e-9 && w.NextMaxRate <= perDuel + 1e-9 && w.NextDp == 0 && w.NextPaidAtStart == 0));

                // Decision 25's held day: Locals holds Monday open while 30 counted single duels are played, then on to 60 (a whole week as one
                // endless day): the daily pays once, the week at most the cap, never above 75 a counted duel.
                var d = Drive(Monday(0x6B01));
                d.Hold = true;
                d.Single(true, "locals", "Deck L", CareerMode.Locals, big: true, eventId: CalendarEvents.Locals);
                for (int i = 1; i <= 30; i++) d.Single(i % 3 != 1, $"h{i}", $"Deck {i % 4}");
                int dailies30 = d.Log.Count(r => r.DayDp > 0), paid30 = d.Paid(0), counted30 = d.Counted(0);
                double rate30 = d.MaxRate(0);
                for (int i = 31; i <= 60; i++) d.Single(i % 3 != 1, $"h{i}", $"Deck {i % 4}");
                int dailies60 = d.Log.Count(r => r.DayDp > 0), paid60 = d.Paid(0), counted60 = d.Counted(0);
                double rate60 = d.MaxRate(0);
                Verdict($"Q6 a held day (decision 25): Locals holds day {d.P.Calendar.Day} ({d.C.Spent} time spent) through {counted30} counted duels: the daily paid {dailies30} time(s), "
                        + $"{paid30:N0} calendar DP ({paid30 / (double)counted30:N1} a counted duel, at most {rate30:N1}); as one endless day of {counted60}: {paid60:N0} DP, daily paid "
                        + $"{dailies60} time(s), at most {rate60:N1} a counted duel (cap {cap:N0}, {perDuel:N0} a duel)",
                    d.P.Calendar.Day == 0 && dailies30 == 1 && dailies60 == 1 && paid30 <= cap && paid60 <= cap && rate30 <= perDuel + 1e-9 && rate60 <= perDuel + 1e-9
                    && counted30 == 31 && counted60 == 61);
            }

            // ---- Q7b: a daily met, reloaded, met again; one day reloaded 50 times ----
            {
                var d = Drive(Monday(0x7B01));
                d.Force("quiet-day");
                d.Single(true, "a", "Deck A");
                d.Reload();
                d.Single(true, "b", "Deck B");
                d.Reload();
                d.Single(true, "c", "Deck C");
                int dp = d.P.Dp;
                var offers = new List<string>();
                var held = new List<string>();
                for (int i = 0; i < 50; i++)
                {
                    d.Reload();
                    offers.Add(d.C.DailyOffer ?? "none");
                    held.Add(string.Join(" | ", d.Lines("accday")));
                }
                int paid = d.Log.Sum(r => r.DayDp), payments = d.Log.Count(r => r.DayDp > 0);
                Verdict($"Q7b a daily met, reloaded, met again: paid {paid} in {payments} payment(s) (want 100 once); 50 reloads: daily {string.Join(",", offers.Distinct())}, "
                        + $"\"{string.Join(",", held.Distinct())}\", DP moved {d.P.Dp - dp}",
                    paid == 100 && payments == 1 && offers.All(o => o == "quiet-day") && held.Distinct().Count() == 1 && held[0] == "accday 0 1 quiet-day" && d.P.Dp == dp);
            }

            // ---- Q9b: challenges paid below the cap; New Game+ the same day; play on ----
            {
                var d = Drive(Monday(0x9B01));
                var (text, ok) = CalendarTest.PaidOnceBelowCap(d, circuits);
                d.Hold = null;
                d.C.CloseUp();
                while (d.C.Week < 2) d.PlayDay(4);
                bool oncePerDay = d.Log.Where(r => r.DayDp > 0).GroupBy(r => r.Day).All(g => g.Count() == 1);
                Verdict($"Q9b {text}; played on to week 2: week 0 {d.Paid(0):N0}, week 1 {d.Paid(1):N0}; every day id paid its daily at most once ({oncePerDay})",
                    ok && d.Paid(0) <= cap && d.Paid(1) > 0 && d.Paid(1) <= cap && oncePerDay);
            }

            // ---- Q11: loss padding: 7 rematch wins and 13 natural losses a week, 10 weeks ----
            {
                var p = Cleared(0xB110);
                var d = Drive(p);
                var rows = new List<string>();
                int worstWeek = 0;
                double worstRate = 0;
                int dpAll0 = p.Dp, k = 0;
                for (int week = 0; week < 10; week++)
                {
                    int dp0 = p.Dp;
                    for (int day = 0; day < 7; day++)
                    {
                        int n = day < 6 ? 3 : 2;
                        for (int i = 0; i < n; i++, k++)
                        {
                            int ci = k % circuits.All.Count, mi = k % circuits.All[ci].Matches.Count;
                            bool won = i == 0;
                            var r = circuits.Record(p, ci, mi, won ? 0 : 1);
                            d.Duel(new CareerContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = won ? 0 : 1, Reward = r, DeckName = "padding", Opponent = $"c{ci}-{mi}" },
                                won ? CareerTest.Full(cards) : CalendarTest.Challenges.Loss(cards));
                        }
                        d.C.CloseUp();
                    }
                    int calendarDp = d.Paid(week), counted = d.Counted(week);
                    worstWeek = Math.Max(worstWeek, calendarDp);
                    worstRate = Math.Max(worstRate, d.MaxRate(week));
                    rows.Add($"{calendarDp}/{counted}");
                    if (week == 0 || week == 9)
                        Console.WriteLine($"      week {week}: {counted} counted duels, {calendarDp:N0} calendar DP ({calendarDp / (double)Math.Max(1, counted):N1} a counted duel), "
                                          + $"{p.Dp - dp0:N0} DP in all ({(p.Dp - dp0) / (double)Math.Max(1, counted):N1} a counted duel)");
                }
                int allCounted = d.Log.Count(r => r.Counted);
                Verdict($"Q11 loss padding, 10 weeks of 7 rematch wins and 13 losses: calendar DP/counted a week {string.Join(" ", rows)}; {(p.Dp - dpAll0) / (double)Math.Max(1, allCounted):N1} DP "
                        + $"a counted duel in all, {d.CalendarDp / (double)Math.Max(1, allCounted):N1} of it the calendar's; most in a week {worstWeek:N0} (cap {cap:N0}), most a counted duel "
                        + $"{worstRate:N1} ({perDuel:N0})", worstWeek <= cap && worstRate <= perDuel + 1e-9 && allCounted == 200);
            }
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        return bad;
    }
}
