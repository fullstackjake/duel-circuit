using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// The day at Gus's loops (docs/dev/DAYTIME-SPEC-2026-12-02.md 8.3; DAYTIME-ECONOMY 5, 6, 9), Stage D1: D11, the Midnight Open at
/// Late for cost 1 (entered, re-entered, an old save's entry resumed in the Morning, refused before Late), played through the engine's
/// own <see cref="Brackets"/> and <see cref="GameCalendar"/> over the overlaid schedule, beside today's rule (cost 3, any time); and
/// D12, First Light: 70 days calling the toss against the coin, full days and Close up after one duel, with seeded duel outcomes from
/// the game's toss model (<see cref="TossCall"/>) and the Scorebook and calendar pay through <see cref="Accomplishments"/>. D1 adds no
/// DP source: an entry's DP is the same before and after and never positive; First Light's close-up player earns less an hour than
/// the full-day player. Stage D2 (spec 8.3): D11's re-entry with Overtime, and D1-D8 (<see cref="LastCallLoops"/>): Last call's five kinds
/// bought at the quote on the real card data and shelves, opened, refunded, sold (and graded to 10s), Overtime's refusals and a 35-time
/// week; they print the average Last call price per band and kind and the best and mean return per kind. Returns the loops that fail.
/// </summary>
public static partial class Arbitrage
{
    public static int DaytimeLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library)
    {
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        Console.WriteLine("\nThe day at Gus's (DAYTIME-SPEC 8.3): D11 the Midnight Open at Late, D12 First Light, D1-D8 Last call and Overtime; no loop is DP-positive, time pays nothing:");
        var campaignDir = Path.Combine(root, "campaign");
        var schedule = CalendarSchedule.Load(campaignDir);
        if (schedule.IsEmpty || schedule.Problems.Count > 0) { Verdict($"campaign/calendar.txt loads ({schedule.Problems.Count} problems)", false); return bad; }
        var shipped = DaytimeSchedule.Load(campaignDir);
        var shippedCheck = shipped.IsEmpty ? new List<string>() : shipped.Check(schedule, circuits, library, roster.Select(r => r.Id)).ToList();
        bool shippedOk = !shipped.IsEmpty && shipped.Problems.Count == 0 && shippedCheck.Count == 0;
        Verdict($"campaign/daytime.txt loads clean ({(shipped.IsEmpty ? "missing or empty" : $"{shipped.Problems.Count} problems, {shippedCheck.Count} from Check")})"
                + (shippedOk ? "" : "; the loops below run on the spec's 7.1 data instead"), shippedOk);
        var daytime = shippedOk ? shipped : DaytimeSchedule.Parse(DaytimeTest.SpecText);
        var overlaid = schedule.WithOverlays(daytime, null);
        // (Each loop counts its failures through Verdict.)
        MidnightOpenLoops(cards, root, printings, roster, circuits, library, schedule, overlaid, daytime, Verdict);
        OpenBandLoops(cards, root, printings, roster, library, Verdict);
        FirstLightLoops(cards, root, circuits, library, overlaid, daytime, Verdict);
        LastCallLoops(cards, root, printings, circuits, library, overlaid, daytime, Verdict);
        return bad;
    }

    // ---------------- D11: the Midnight Open at Late, cost 1 ----------------

    private static int MidnightOpenLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library,
        CalendarSchedule before, CalendarSchedule after, DaytimeSchedule daytime, Action<string, bool> Verdict)
    {
        Console.WriteLine("\n D11. The Midnight Open: before (calendar.txt's cost 3, any part of the day) and after (Late only, cost 1):");
        var s = AlleyTest.Load(cards, root, printings, roster, library);
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        starter.Name = "Starter";
        string id = DaytimeTest.MidnightId;
        // The save every run starts from: the alley open, The Black Market cleared (the Open's table), DP to enter, day 1 a Monday.
        var template = Template(0x0DE11u);
        string Template(uint salt)
        {
            var p = AlleyTest.OrvelOpen(starter, cards, printings, library, salt, dp: 200_000);
            p.Calendar = CalendarState.NewSave();
            p.Calendar.Day = 1;
            p.Calendar.StartWeekday = 6;
            p.Calendar.FirstDay = false;
            return AlleyTest.SaveText(p);
        }
        Profile Fresh(string? text = null) => AlleyTest.FromText(text ?? template, printings, cards);
        GameCalendar Cal(Profile p, bool slots) => new GameCalendar(slots ? after : before, p, () => true, x => CalendarEvents.InProgress(p, circuits, library, x))
        {
            Daytime = slots ? daytime : DaytimeSchedule.Empty,
        };
        int none(uint _) => 0;
        int Liquidate(Profile p, int fromId)
        {
            int got = 0;
            foreach (var c in p.Collection.All.Where(c => c.Id >= fromId && c.Paid > 0 && !c.AtDesk).ToList()) got += SellDesk.Sell(p, c, none);
            return got;
        }
        // Your matches through the engine (the event id read before RecordYours, as the app's result does), each result counted; the
        // time this entry spent, and whether the day turned at a result while you were out.
        // JAK-156: conceded, the losing games end Conceded (a title's twin: the final's game 1 conceded, then won 2-1).
        (int timeSpent, bool turnedWhenOut) PlayOn(Profile p, GameCalendar c, Bracket b, int loseIn, bool conceded = false)
        {
            int time = 0;
            bool turned = false;
            while (b.YourMatch() >= 0)
            {
                var ev = CalendarEvents.ForBracket(b);
                int m = b.YourMatch();
                bool lose = b.RoundOf(m) == loseIn, titleTwin = conceded && loseIn < 0 && m == b.Final && b.FinalGamesA + b.FinalGamesB == 0;
                var end = conceded && (lose || titleTwin) ? DuelEnd.Conceded : DuelEnd.Natural;
                Brackets.StartYours(b);
                Brackets.RecordYours(p, library, b, lose || titleTwin ? 1 : 0, loaner: false, null, end);
                int spent0 = c.Spent;
                bool counted = c.Count(end, ev);
                time += c.Spent - spent0;
                if (counted && c.TurnIfDue()) turned = b.YourMatch() < 0;
            }
            Brackets.SkipToEnd(b);
            Brackets.Finish(p, library, b, null, s.Packs);
            return (time, turned);
        }
        // One entry: (net DP with the prizes sold, time spent, the day turned when out, refused).
        (int net, int time, bool turned, string? refused, int dayAfter) Entry(bool slots, int singlesFirst, int loseIn, Profile? onto = null, bool conceded = false)
        {
            var p = onto ?? Fresh();
            int dp0 = p.Dp, from = p.Collection.NextId;
            var c = Cal(p, slots);
            for (int i = 0; i < singlesFirst; i++) c.Count(DuelEnd.Natural, null);
            if (slots && c.SlotBlocked(id) is string why) return (p.Dp - dp0, 0, false, why, c.Day);
            var b = Brackets.EnterAlley(p, s.Data, Brackets.MidnightKind, s.Ctx);
            if (b == null) return (p.Dp - dp0, 0, false, Brackets.EnterBlocked(p, s.Data, Brackets.MidnightKind) ?? "the field can't be drawn", c.Day);
            var (time, turned) = PlayOn(p, c, b, loseIn, conceded);
            Liquidate(p, from);
            return (p.Dp - dp0, time, turned, null, c.Day);
        }
        string Place(int loseIn) => Brackets.PlacementText(loseIn < 0 ? 0 : 4 - loseIn).ToLowerInvariant();
        int PlaceOf(int loseIn) => loseIn < 0 ? 0 : 4 - loseIn;
        // JAK-156: the design's table (WEEKEND-MIDNIGHT-PAY 3.3): played out, and with a conceded game (the placement alone).
        int[] playedNet = AlleyTest.OpenPlayedNet, concededNet = AlleyTest.OpenConcededNet;
        var paths = new[] { -1, 3, 2, 1, 0 };

        // Today: entered in the Morning (any part of the day), cost 3. After: three singles first, entered at Late, cost 1.
        var rows = paths.Select(l => (loseIn: l, was: Entry(slots: false, singlesFirst: 0, l), now: Entry(slots: true, singlesFirst: 3, l))).ToList();
        Console.WriteLine("    placement                     | DP an entry, before | after   | time the Open spent, before | after | the day turned when out (after)");
        foreach (var r in rows)
            Console.WriteLine($"    {Place(r.loseIn),-29} | {r.was.net,19:+#,0;-#,0;0} | {r.now.net,7:+#,0;-#,0;0} | {r.was.time,27} | {r.now.time,5} | {r.now.turned}");
        Console.WriteLine($"    before: cost {before.EventFor(id)?.Cost} any time (no gate); after: {string.Join(",", after.EventFor(id)?.Slots ?? Array.Empty<string>())} only, cost {after.EventFor(id)?.Cost} "
                          + $"(calendar.txt's {after.EventFor(id)?.BaseCost} kept as BaseCost)");
        Verdict($"D11 entered at Late once, at each placement ({rows.Count}), played out: each pays the table ({string.Join(", ", rows.Select(r => $"{r.now.net:+#,0;-#,0}"))}; want "
                + $"{string.Join(", ", rows.Select(r => $"{playedNet[PlaceOf(r.loseIn)]:+#,0;-#,0}"))}), the same at any part of the day; a played round-of-16 exit nets {playedNet[4]:+#,0;-#,0}; "
                + $"the Open spends 1 (was 3); the day turns at the result that puts you out (no Overtime)",
            rows.All(r => r.was.refused == null && r.now.refused == null && r.now.net == r.was.net && r.now.net == playedNet[PlaceOf(r.loseIn)] && r.was.time == 3 && r.now.time == 1 && r.now.turned && r.now.dayAfter == 2));
        // Each placement's conceded twin (the knockout conceded; the title's, the final's game 1): the placement alone, no finish bonus.
        var twins = paths.Select(l => (loseIn: l, now: Entry(slots: true, singlesFirst: 3, l, conceded: true))).ToList();
        Console.WriteLine($"    conceded twins (no finish bonus): {string.Join(", ", twins.Select(t => $"{Place(t.loseIn)} {t.now.net:+#,0;-#,0}"))}");
        Verdict($"D11 each placement's conceded twin pays its placement only ({string.Join(", ", twins.Select(t => $"{t.now.net:+#,0;-#,0}"))}; want "
                + $"{string.Join(", ", twins.Select(t => $"{concededNet[PlaceOf(t.loseIn)]:+#,0;-#,0}"))}), never more than its played twin; a conceded exit is the worst case",
            twins.All(t => t.now.refused == null && t.now.net == concededNet[PlaceOf(t.loseIn)] && t.now.net < rows.First(r => r.loseIn == t.loseIn).now.net)
            && twins.Min(t => t.now.net) == -AlleyEconomy.OpenEntry);

        // Re-entry without Overtime: out at Late, the day has turned; a new entry waits for the next Late (one a day).
        {
            var p = Fresh();
            var first = Entry(slots: true, singlesFirst: 3, loseIn: 0, onto: p);
            int dpOut = p.Dp;
            var c = Cal(p, slots: true);
            var morning = c.SlotBlocked(id);
            bool refusedSameDay = morning != null && p.Dp == dpOut;
            var second = Entry(slots: true, singlesFirst: 3, loseIn: 0, onto: p);
            Console.WriteLine($"    re-entry: out at Late (day {first.dayAfter - 1}), the day turned; in the next Morning a new entry is refused (\"{morning ?? "nothing"}\", nothing charged); "
                              + $"after three singles it enters ({second.refused ?? "entered"}, {second.net:+#,0;-#,0} DP, the Open spent {second.time})");
            Verdict($"D11 re-entry without Overtime: refused until the next day's Late (nothing charged), then one entry at the same DP ({first.net:+#,0;-#,0} and {second.net:+#,0;-#,0}, the table's {playedNet[4]:+#,0;-#,0}) and 1 time",
                first.refused == null && first.turned && refusedSameDay && morning == "Late only · in 3 time" && second.refused == null && first.net == playedNet[4] && second.net == playedNet[4] && second.time == 1);
        }

        // Re-entry with Overtime (the marathon, economy 5.1, bought with Overtime): out at Spent 4 of 5 the day goes on; a new entry is
        // "already under way today" and free in time; each entry's DP is the same as one alone.
        {
            var p = Fresh();
            var c = Cal(p, slots: true);
            for (int i = 0; i < 3; i++) c.Count(DuelEnd.Natural, null);
            int otPrice = Overtime.Price(c, p, circuits), dpOt = p.Dp;
            bool bought = Overtime.Buy(c, p, circuits);
            var entries = new List<(int net, int time, bool turned)>();
            string? stop = null;
            for (int e = 0; e < 3 && stop == null; e++)
            {
                int dpE = p.Dp, fromE = p.Collection.NextId;
                if (c.SlotBlocked(id) is string gate) { stop = gate; break; }
                var b = Brackets.EnterAlley(p, s.Data, Brackets.MidnightKind, s.Ctx);
                if (b == null) { stop = Brackets.EnterBlocked(p, s.Data, Brackets.MidnightKind) ?? "the field can't be drawn"; break; }
                var (time, turned) = PlayOn(p, c, b, 0);
                Liquidate(p, fromE);
                entries.Add((p.Dp - dpE, time, turned));
                if (turned || c.Day != 1) break;
            }
            int spentOut = c.Spent, dayOut = c.Day;
            c.Count(DuelEnd.Natural, null);
            bool turnsAfter = c.TurnIfDue() && c.Day == 2;
            int alone = rows.First(r => r.loseIn == 0).now.net;
            Console.WriteLine($"    re-entry with Overtime ({otPrice:N0} DP, {(bought ? "bought" : "NOT bought")}): {entries.Count} entries the same day ({string.Join(", ", entries.Select(x => $"{x.net:+#,0;-#,0} DP, time {x.time}, day turned {x.turned}"))})"
                              + $"{(stop != null ? $", then \"{stop}\"" : "")}; out at Spent {spentOut} of 5 on day {dayOut}; one more single turns the day ({turnsAfter})");
            int dayNet = entries.Sum(x => x.net) - otPrice;
            Verdict($"D11 re-entry with Overtime: out at Spent 4 of 5 the day goes on and the Open is entered again ({entries.Count} entries, the first spends 1, the rest 0); each entry nets "
                    + $"its table ({alone:+#,0;-#,0}, a played round-of-16 exit); Overtime is {otPrice:N0} more spent, never refunded: the day's thrown entries net {dayNet:+#,0;-#,0}, negative",
                bought && dpOt - p.Dp >= otPrice && entries.Count == 3 && entries[0].time == 1 && entries.Skip(1).All(x => x.time == 0) && entries.All(x => !x.turned && x.net == alone)
                && alone == playedNet[4] && dayNet < 0 && spentOut == 4 && dayOut == 1 && turnsAfter && !p.DpEarned.Keys.Any(k => k.Contains("overtime")));
        }

        // An old save's entry: entered under today's rules, one round won, saved with no calendarfl line; loaded in the Morning on a later day.
        {
            var p = Fresh();
            int dp0 = p.Dp, from = p.Collection.NextId;
            var c = Cal(p, slots: false);
            var b = Brackets.EnterAlley(p, s.Data, Brackets.MidnightKind, s.Ctx)!;
            var ev = CalendarEvents.ForBracket(b);
            Brackets.StartYours(b);
            Brackets.RecordYours(p, library, b, 0, loaner: false);
            c.Count(DuelEnd.Natural, ev);
            p.Calendar.Day = 3;
            p.Calendar.Spent = 0;
            p.Calendar.Events.Clear();
            var text = AlleyTest.SaveText(p);
            text = string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("calendarfl", StringComparison.Ordinal)));
            var q = Fresh(text);
            var qc = Cal(q, slots: true);
            string? slot = qc.Slot?.Id;
            bool running = q.Bracket != null && CalendarEvents.InProgress(q, circuits, library, id);
            int fl = q.Calendar.FirstLightDay;
            var (time, turned) = running ? PlayOn(q, qc, q.Bracket!, 2) : (0, false);
            Liquidate(q, from);
            int net = q.Dp - dp0;
            var today = rows.First(r => r.loseIn == 2).was.net;
            Console.WriteLine($"    an old save's Open (entered under cost 3, a round won, no calendarfl line): loaded in the {slot} with the Open {(running ? "running" : "NOT running")}, "
                              + $"First Light unused ({fl}); resumed to the semi-finals: the day's first duel spends {time} (never gated: it's under way), net {net:+#,0;-#,0} (played through today: {today:+#,0;-#,0})");
            Verdict($"D11 an old save's running Open resumes in the Morning: never gated, spends 1 that day, the entry's DP that of one played through ({net:+#,0;-#,0}: the table's {playedNet[2]:+#,0;-#,0})",
                slot == "morning" && running && fl == -1 && time == 1 && net == today && net == playedNet[2]);
        }

        // Entry refused before Late: Morning, Afternoon, Evening; nothing charged.
        {
            var says = new List<string>();
            bool ok = true;
            for (int spent = 0; spent < 3; spent++)
            {
                var e = Entry(slots: true, singlesFirst: spent, loseIn: 0);
                says.Add($"{daytime.SlotAt(spent).Name}: {e.refused ?? "entered"}");
                ok &= e.refused != null && e.refused.StartsWith("Late only") && e.net == 0;
            }
            Verdict($"D11 entry refused in the Morning, Afternoon and Evening, nothing charged ({string.Join("; ", says)})", ok);
        }
        // The day rows of economy 5.2, by time (DP a day = the entries' DP above; no calendar DP for an Open).
        Console.WriteLine($"    a day of 3 singles + one Open: before {3 + rows[0].was.time} time spent, after {3 + rows[0].now.time} (the day turns when you're out); "
                          + "the Open first, then re-entries: before free until its 8th duel the same day, after only with Overtime (D2)");
        return 0;
    }

    // ---------------- D14: the Midnight Open's band row (JAK-156) ----------------

    /// <summary>
    /// The design's targets (WEEKEND-MIDNIGHT-PAY 3.3; WEEKEND-OPEN-PAY-SPEC 2.3 and 8): par, a 1,900 deck on the shipped field, nets
    /// +1,202 an entry; the 1,947 deck +1,505; Ev9's par odds are p 0.711 a round match and q 0.537 a final game.
    /// </summary>
    public const double OpenParNet = 1202, Open1947Net = 1505, OpenParP = 0.711, OpenParQ = 0.537;

    /// <summary>
    /// The exact Ev9 model of the shipped table (AlleyEconomy's pay, finish and entry), every game played: three rounds at p, a best-of-three
    /// final at q. Out in the round of 16 (1 - p), the quarter-finals p(1 - p), the semi-finals p²(1 - p); finalist p³(1 - Q), champion p³Q,
    /// Q = q²(3 - 2q).
    /// </summary>
    public static double OpenModelNet(double p, double q)
    {
        double reach = p * p * p, title = Brackets.SeriesOdds(q, 3);
        double[] chance = { reach * title, reach * (1 - title), p * p * (1 - p), p * (1 - p), 1 - p };
        return Enumerable.Range(0, chance.Length).Sum(k => chance[k] * AlleyTest.OpenPlayedNet[k]);
    }

    /// <summary>
    /// D14: <paramref name="entries"/> seeded Midnight Opens a row through the real Brackets code (EnterAlley on the shipped field, RecordYours,
    /// Finish): your deck rated 1,900 or 1,947 (Brackets.Odds a game against each seat), or the fixed odds p a round match and q a final game.
    /// Every game played out. Returns (entries, net DP an entry, duels an entry, titles, errors).
    /// </summary>
    private static (int n, double net, double duels, double titles, int errors) MeasureOpen(AlleyTest.Setup s, Library library, Profile template, string templateText,
        ICardDataProvider cards, PrintingIndex printings, double? elo, double p, double q, int entries, uint salt)
    {
        var pr = AlleyTest.FromText(templateText, printings, cards);
        pr.Exp = 50_000_000;   // past the top level: no level-ups (they pay tokens only)
        var rng = new Random((int)Hash.Mix(0xD14u, salt));
        long net = 0, duels = 0;
        int n = 0, titles = 0, errors = 0;
        for (int i = 0; i < entries; i++)
        {
            if (pr.Dp < 10_000) pr.Earn(Ledger.Debug, 1_000_000);
            int dp0 = pr.Dp;
            var b = Brackets.EnterAlley(pr, s.Data, Brackets.MidnightKind, s.Ctx);
            if (b == null) { errors++; continue; }
            var you = b.Slots[b.YourSlot];
            if (elo is double e) you.Elo = e;
            int played = 0;
            for (int guard = 0; b.YourMatch() >= 0 && guard < 12; guard++)
            {
                int m = b.YourMatch();
                var them = b.Slots[b.Opponent(m)];
                double pw = elo != null ? Brackets.Odds(you, them) : m == b.Final ? q : p;
                Brackets.StartYours(b);
                if (Brackets.RecordYours(pr, library, b, rng.NextDouble() < pw ? 0 : 1, loaner: false) == null) break;
                played++;
            }
            Brackets.SkipToEnd(b);
            var end = Brackets.Finish(pr, library, b, null, null);
            if (end == null || b.YourMatch() >= 0) { errors++; pr.Bracket = null; continue; }
            n++;
            duels += played;
            net += pr.Dp - dp0;
            if (end.Placement == 0) titles++;
        }
        return (n, net / (double)Math.Max(1, n), duels / (double)Math.Max(1, n), titles / (double)Math.Max(1, n), errors);
    }

    private static int OpenBandLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Library library, Action<string, bool> Verdict)
    {
        const int Entries = 20_000;
        Console.WriteLine($"\n D14. The Midnight Open's band row (JAK-156): {Entries:N0} seeded entries a row through the real Brackets code on the shipped field, every game played out "
                          + "(end-game band 2,000-10,000 DP an hour; 10 minutes a duel normal, 5 the fastest):");
        var s = AlleyTest.Load(cards, root, printings, roster, library);
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        starter.Name = "Starter";
        var template = AlleyTest.OrvelOpen(starter, cards, printings, library, 0x0D14u, dp: 1_000_000);
        var templateText = AlleyTest.SaveText(template);
        double model = OpenModelNet(OpenParP, OpenParQ);
        var rows = new (string name, double? elo, double p, double q, double want)[]
        {
            ("fixed odds p 0.711, q 0.537 (Ev9 model)", null, OpenParP, OpenParQ, model),
            ("your deck at 1,900 (Brackets.Odds)", 1900, 0, 0, OpenParNet),
            ("your deck at 1,947 (Brackets.Odds)", 1947, 0, 0, Open1947Net),
        };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var results = new (int n, double net, double duels, double titles, int errors)[rows.Length];
        Parallel.For(0, rows.Length, i => results[i] = MeasureOpen(s, library, template, templateText, cards, printings, rows[i].elo, rows[i].p, rows[i].q, Entries, (uint)i + 1));
        Console.WriteLine($"    ({rows.Length} rows, {watch.Elapsed.TotalSeconds:0} s)");
        Console.WriteLine($"    {"",-5} {"row",-40} {"title",6} {"net an entry",12} {"want",7} {"duels",5} {"DP/h at 10 min",14} {"at 5 min",8}");
        double PerHour(double net, double duels, double minutes) => duels <= 0 ? 0 : net / (duels * minutes / 60.0);
        for (int i = 0; i < rows.Length; i++)
        {
            var r = results[i];
            Console.WriteLine($"    D14   {rows[i].name,-40} {r.titles,6:P1} {r.net,12:+#,0;-#,0} {rows[i].want,7:+#,0} {r.duels,5:0.00} {PerHour(r.net, r.duels, 10),14:N0} {PerHour(r.net, r.duels, 5),8:N0}");
        }
        int errors = results.Sum(r => r.errors);
        var fixedRow = results[0];
        // A code-correctness row: the engine's pay through the real Brackets code against the closed form over the same table.
        Verdict($"D14 the fixed-odds row (p {OpenParP}, q {OpenParQ}) nets {fixedRow.net:+#,0;-#,0} an entry over {fixedRow.n:N0} entries ({fixedRow.duels:0.00} duels, a title {fixedRow.titles:P1}): "
                + $"within 150 of the exact Ev9 model of the shipped table ({model:+#,0} at {string.Join(" / ", AlleyEconomy.OpenPay)} + {AlleyEconomy.OpenFinish:N0}) ({errors} entries not run to their end)",
            errors == 0 && fixedRow.n == Entries && Math.Abs(fixedRow.net - model) <= 150);
        // Par: the 1,900 deck on the shipped field must sit at the design's +1,202 (the table was retuned to put it there, spec 2.3).
        var par = results[1];
        Verdict($"D14 par, your deck at 1,900 on the shipped field: {par.net:+#,0;-#,0} an entry ({par.n:N0} entries, a title {par.titles:P1}; {PerHour(par.net, par.duels, 10):N0} DP an hour at 10 minutes, "
                + $"{PerHour(par.net, par.duels, 5):N0} at 5): within 150 of the design's {OpenParNet:+#,0}",
            par.n == Entries && Math.Abs(par.net - OpenParNet) <= 150);
        {
            var r = results[2];
            bool near = Math.Abs(r.net - Open1947Net) <= 150;
            Console.WriteLine($"    D14 note: {rows[2].name}: {r.net:+#,0;-#,0} an entry, {(near ? "within" : "NOT within")} 150 of the design's {Open1947Net:+#,0}; "
                              + $"{PerHour(r.net, r.duels, 10):N0} DP an hour at 10 minutes{(PerHour(r.net, r.duels, 10) < 2000 ? ", below the 2,000 floor" : "")}");
        }
        // The best case: a title in 5 duels (four rounds, the final 2-0) at 5 minutes a duel.
        // JAK-155: the band row (ECONOMY-TARGETS 6) holds the flag: twice the end-game ceiling. The best case is one Open entered and won
        // through the game's own Brackets code (EnterAlley, RecordYours, Finish: Brackets.PayFor and Brackets.FinishFor, every game won),
        // its net DP over its duels at 5 minutes a duel. The Open has no one-time pay (its first title's tokens are not DP).
        // The game pays from AlleyEconomy's knobs; campaign/alley-events.txt's Midnight Open lines must say the same (BackAlley's check),
        // so an edit to the file that the code doesn't follow fails here.
        var spec = s.Data.Brackets.FirstOrDefault(x => x.Kind == Brackets.MidnightKind);
        Verdict($"D14 campaign/alley-events.txt's Midnight Open pays what the code pays: entry {spec?.Entry:N0} / {Brackets.EntryFor(Brackets.MidnightKind):N0}, "
                + $"pay {(spec == null ? "-" : string.Join(" ", spec.Pay))} / {string.Join(" ", Brackets.PayFor(Brackets.MidnightKind))}, "
                + $"finish {spec?.Finish:N0} / {Brackets.FinishFor(Brackets.MidnightKind):N0}",
            spec != null && spec.Entry == Brackets.EntryFor(Brackets.MidnightKind) && spec.Pay.SequenceEqual(Brackets.PayFor(Brackets.MidnightKind))
            && spec.Finish == Brackets.FinishFor(Brackets.MidnightKind));
        // The mutant raises the champion's pay in the game's own table (AlleyEconomy.OpenPay, what Brackets.PayFor reads) for this run only.
        var openPay = AlleyEconomy.OpenPay;
        if (BandBroken("d14")) AlleyEconomy.OpenPay = openPay.Select((x, i) => i == 0 ? x + 10_000 : x).ToArray();
        (int n, double net, double duels, double titles, int errors) title;
        try { title = MeasureOpen(s, library, template, templateText, cards, printings, null, 1.0, 1.0, 1, 0x7171u); }
        finally { AlleyEconomy.OpenPay = openPay; }
        double best = PerHour(title.net, title.duels, 5);
        Console.WriteLine($"    D14 the best case through Brackets: {title.n} entry, a title {title.titles:P0}, {title.net:+#,0;-#,0} DP in {title.duels:0} duels at 5 minutes: {best:N0} DP an hour"
                          + $" (the table's played title, OpenPlayedNet, {AlleyTest.OpenPlayedNet[0]:+#,0})");
        Verdict($"D14 the best case ran to a title ({title.n} entry, {title.errors} errors)", title.n == 1 && title.errors == 0 && title.titles == 1);
        Band("d14", Math.Min(par.n * par.duels, title.n * title.duels), PerHour(par.net, par.duels, 10), best, 0, Verdict, "none");
        return 0;
    }

    // ---------------- D12: First Light ----------------

    private static int FirstLightLoops(ICardDataProvider cards, string root, Circuits circuits, Library library, CalendarSchedule overlaid, DaytimeSchedule daytime,
        Action<string, bool> Verdict)
    {
        Console.WriteLine("\n D12. First Light: 70 days calling the toss against the coin (seeded outcomes from the toss model, a rematch farm at about 0.85):");
        var campaignDir = Path.Combine(root, "campaign");
        var ratingsPath = Path.Combine(campaignDir, DeckRatings.FileName);
        var rated = RatedDecks.Parse(File.Exists(ratingsPath) ? File.ReadAllText(ratingsPath) : "");
        if (rated.Count < 2) { Verdict($"campaign/{DeckRatings.FileName} has rated decks ({rated.Count})", false); return 0; }
        double edge = RatedDecks.SecondEdge(rated.Values);
        var player = rated.Values.OrderByDescending(d => d.Elo).ThenBy(d => d.Slug, StringComparer.Ordinal).First();
        List<RatedDeck> Window(double lo, double hi) => rated.Values.Where(d => d != player)
            .Where(d => TossCall.P(player, d, TossMode.Random, edge) is var q && q >= lo && q <= hi).OrderBy(d => d.Slug, StringComparer.Ordinal).ToList();
        var opponents = Window(0.80, 0.90);
        if (opponents.Count == 0) opponents = Window(0.70, 0.95);
        double coinP = opponents.Average(o => TossCall.P(player, o, TossMode.Random, edge)), callP = opponents.Average(o => TossCall.P(player, o, TossMode.Player, edge));
        Console.WriteLine($"    you: {player.Slug} (Elo {player.Elo:0}); {opponents.Count} rematch opponents; the going-second edge {edge:0.000}; "
                          + $"P(win) by the coin {coinP:0.000}, calling {callP:0.000} (+{(callP - coinP) * 100:0.0} points); a rematch win pays {Circuits.RepeatWinDp}");
        var data = Accomplishments.Load(campaignDir);
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-daytime-arb-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        const int Days = 70, DuelsAnHour = 12;
        try
        {
            // A run's income a duel is what a farm earns again and again: the rematch win (Circuits.RepeatWinDp), the Scorebook's repeat
            // pay on it (Accomplishments.RepeatPay, the reward passed as the app passes it) and the calendar's challenges (DayDp, WeekDp).
            // First-time pay and career tiers are paid once a save whatever the pace: printed apart, not counted as DP an hour (counted,
            // the short run's 70 duels would carry the same one-time pay as the long run's 280, and look richer for it).
            (string name, int duels, int called, int wins, int winDp, int repeatDp, int calendarDp, int onceDp) Run(bool call, bool closeUp)
            {
                var p = new Profile();
                p.Collection.Salt = 0xF1F1u;
                p.Career.BackfillDone = true;
                p.Calendar = CalendarState.NewSave();
                p.Calendar.Day = 1;
                p.Calendar.StartWeekday = 6;   // day 1 is a Monday: First Light (Day >= 1) from the first day, weeklies open
                p.Calendar.FirstDay = false;
                var d = new CalendarTest.Challenges(p, data, overlaid, circuits, library, scratch, cards);
                d.C.Daytime = daytime;
                int duels = 0, called = 0, wins = 0, winDp = 0, repeatDp = 0, calendarDp = 0, onceDp = 0;
                int startDay = d.C.Day;
                while (d.C.Day < startDay + Days)
                {
                    int day = d.C.Day, i = 0;
                    while (d.C.Day == day && (!closeUp || i < 1))
                    {
                        bool firstLight = Daytime.FirstLightFor(d.C, null, CareerMode.Ladder);
                        var mode = TossMode.Random;
                        if (call && firstLight && d.C.TakeFirstLight()) { mode = TossMode.Player; called++; }
                        var o = opponents[(day * 5 + i) % opponents.Count];
                        double u = (Hash.Mix(0xF1D12u, (uint)day, (uint)i) & 0xFFFFFF) / (double)0x1000000;
                        bool won = u < TossCall.P(player, o, mode, edge);
                        int winPay = BandBroken("d12") ? 2_000 : Circuits.RepeatWinDp;   // JAK-155's mutant: the rematch win paid over the band's fail line
                        var reward = won ? new DuelReward { Dp = winPay, WinDp = winPay, Repeat = true } : null;
                        var ctx = CareerTest.Ctx(winner: won ? 0 : 1, mode: CareerMode.Ladder, reward: reward, deck: $"deck {day}-{i}", opponent: $"o{day}-{i}");
                        var r = d.Duel(ctx, CalendarTest.Challenges.Big(cards, won));
                        duels++;
                        if (won) { wins++; winDp += reward!.Dp; }
                        repeatDp += r.RepeatDp;
                        calendarDp += r.DayDp + r.WeekDp;
                        onceDp += r.FirstDp + r.CareerDp + r.BackfillDp;
                        i++;
                    }
                    if (closeUp && d.C.Day == day) d.C.CloseUp();
                }
                return ($"{(closeUp ? "Close up after one duel" : "full days")}, {(call ? "calling First Light" : "the coin")}", duels, called, wins, winDp, repeatDp, calendarDp, onceDp);
            }
            var runs = new[] { Run(call: false, closeUp: false), Run(call: true, closeUp: false), Run(call: false, closeUp: true), Run(call: true, closeUp: true) };
            double PerDuel((string, int duels, int, int, int winDp, int repeatDp, int calendarDp, int) r) => (r.winDp + r.repeatDp + r.calendarDp) / (double)Math.Max(1, r.duels);
            foreach (var r in runs)
                Console.WriteLine($"    {r.name,-44} {r.duels,4} duels, {r.called,3} called, {r.wins,4} won ({r.wins / (double)Math.Max(1, r.duels):P1}): wins {r.winDp:N0}, repeat pay {r.repeatDp:N0}, "
                                  + $"calendar {r.calendarDp:N0} = {PerDuel(r):0.0} DP a duel, {PerDuel(r) * DuelsAnHour:N0} DP an hour (one-time Scorebook pay {r.onceDp:N0}, not counted)");
            var (fullCoin, fullCall, closeCoin, closeCall) = (runs[0], runs[1], runs[2], runs[3]);
            Console.WriteLine($"    First Light's gain a duel: full days {PerDuel(fullCall) - PerDuel(fullCoin):+0.0;-0.0;0}, Close up after one {PerDuel(closeCall) - PerDuel(closeCoin):+0.0;-0.0;0} "
                              + $"({DuelsAnHour} duels an hour, CALENDAR-SPEC 8.3's farm estimate)");
            Verdict($"D12 First Light once a day: {fullCall.called} calls in {Days} full days, {closeCall.called} in {Days} close-up days; never with the coin ({fullCoin.called + closeCoin.called})",
                fullCall.called == Days && closeCall.called == Days && fullCoin.called == 0 && closeCoin.called == 0 && closeCall.duels == Days && fullCall.duels == Days * overlaid.DayTime);
            Verdict($"D12 the close-up player's DP an hour ({PerDuel(closeCall) * DuelsAnHour:N0}, calling every duel) stays below the full-day player's ({PerDuel(fullCall) * DuelsAnHour:N0}, calling)",
                PerDuel(closeCall) < PerDuel(fullCall));
            // The band row (JAK-155, ECONOMY-TARGETS 6; First Light and the day's bonuses are in the average band): the floor at 6 duels an hour with
            // the coin over full days, the ceiling at 12 with the best of the four runs; the Scorebook's one-time pay apart.
            Band("d12", runs.Min(r => r.duels), PerDuel(fullCoin) * 6, runs.Max(r => PerDuel(r)) * DuelsAnHour, runs.Max(r => r.onceDp), Verdict, "first-time Scorebook pay and tiers, the richest run");
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        return 0;
    }

    // ---------------- D1-D8: Last call and Overtime (Stage D2) ----------------

    /// <summary>A buy-then-sell return: DP back over DP in.</summary>
    private sealed class Returns
    {
        public readonly List<double> R = new List<double>();
        public void Add(int back, int paid) { lock (R) R.Add(paid <= 0 ? 0 : back / (double)paid); }
        public double Best => R.Count == 0 ? 0 : R.Max();
        public double Mean => R.Count == 0 ? 0 : R.Average();
        public override string ToString() => $"best {Best:P1}, mean {Mean:P1} over {R.Count}";
    }

    private static void LastCallLoops(ICardDataProvider cards, string root, PrintingIndex printings, Circuits circuits, Library library, CalendarSchedule overlaid,
        DaytimeSchedule daytime, Action<string, bool> Verdict)
    {
        Console.WriteLine("\n D1-D8. Last call and Overtime (Stage D2, DAYTIME-SPEC 5, 8.3; economy 3, 9): buy at the quote, open, refund, sell (and grade to 10s):");
        var campaignDir = Path.Combine(root, "campaign");
        var catalog = new PackCatalog(printings, cards);
        var featured = FeaturedShelves.Load(Path.Combine(campaignDir, FeaturedShelves.FileName));
        var tournament = new TournamentShelf(printings, CalendarTest.GameCards(root), overlaid.TournamentPrice);
        var house = new List<PackSet>();
        foreach (var f in Directory.GetFiles(Path.Combine(root, "decks", "history"), "*.ydk").OrderBy(f => f).Take(12))
        {
            var r = Deck.LoadYdk(f);
            var name = Path.GetFileNameWithoutExtension(f);
            house.Add(SelectionPacks.Build(name, "SP-" + name, r.Main.Concat(r.Extra).Select(x => Banlist.BaseCode(x, cards)), null, 2026, printings, cards,
                SelectionPacks.PriceFor(name, circuits)));
        }
        var imports = ImportShelf.Load(Path.Combine(campaignDir, "ocg-imports.txt"), cards).Packs;
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck? LoadDeck(string name) { if (!deckFiles.TryGetValue(name, out var f)) return null; var x = Deck.LoadYdk(f); x.Name = name; return x; }
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        int FirstYear(uint c) => printings.FirstYear(c, cards.Get(c)?.Alias ?? 0);
        int none(uint _) => 0;
        int packs = daytime.LastCallPacks;
        int OffOf(string kind) => daytime.LastCallKinds.FirstOrDefault(k => k.Kind == kind)?.Off ?? 0;
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-daytime-d2-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);

        Profile Attach(Profile p)
        {
            p.Collection.CommonestOf = Commonest;
            p.Collection.Texts = VersionSetup.Texts;
            p.Collection.Printings = printings;
            return p;
        }
        // A save on day/weekday (the first day over), DP to spend; circuits 0..clearUpTo cleared (-1: all, -2: none).
        Profile Save(int day, int weekday, uint salt, int clearUpTo = -2)
        {
            var p = new Profile();
            p.Collection.Salt = salt;
            p.Career.BackfillDone = true;
            p.Calendar = CalendarState.NewSave();
            p.Calendar.Day = day;
            p.Calendar.StartWeekday = ((weekday - day) % 7 + 7) % 7;
            p.Calendar.FirstDay = false;
            Attach(p);
            if (clearUpTo != -2)
            {
                int last = clearUpTo < 0 ? circuits.All.Count - 1 : clearUpTo;
                for (int ci = 0; ci <= last; ci++)
                    for (int m = 0; m < circuits.All[ci].Matches.Count; m++) if (!p.HasWon(ci, m)) circuits.Record(p, ci, m, 0);
            }
            p.Earn(Ledger.Debug, 50_000_000);
            return p;
        }
        Profile Reload(Profile p)
        {
            var path = Path.Combine(scratch, $"r-{Guid.NewGuid():N}.txt");
            p.Save(path, backup: false);
            var q = Attach(Profile.Load(path)!);
            try { File.Delete(path); } catch { }
            return q;
        }
        GameCalendar Cal(Profile p, CalendarSchedule? schedule = null) =>
            new GameCalendar(schedule ?? overlaid, p, () => true, x => CalendarEvents.InProgress(p, circuits, library, x)) { Daytime = daytime };
        ShopShelves Shelves(Profile p) => ShopShelves.Build(p, circuits, catalog, featured, house, ImportShelf.IsOpen(p, circuits) ? imports : Array.Empty<PackSet>());
        LastCallShop Shop(Profile p, GameCalendar c, IReadOnlyList<Deck>? decks = null, ShopShelves? sh = null)
        {
            sh ??= Shelves(p);
            return new LastCallShop
            {
                Shelves = sh, Pick = GusPick.Today(c, sh), Tournament = tournament, Product = c.Schedule.ProductToday(c.Weekday), Catalog = catalog, Printings = printings,
                Cards = cards, Circuits = circuits, ShopYear = circuits.ShopYear(p), SavedDecks = decks ?? Array.Empty<Deck>(), Daytime = daytime,
            };
        }
        int SellFrom(Profile p, int fromId)
        {
            int got = 0;
            foreach (var x in p.Collection.All.Where(x => x.Id >= fromId && x.Paid > 0 && !x.AtDesk).ToList()) got += SellDesk.Sell(p, x, none);
            return got;
        }
        // Today's deal set to (kind, payload) at today's quote, bought at Late: the purchase (null: refused), the price, whether the
        // new copies' Paid sum to it (when every copy was kept).
        (LastCallPurchase? got, int price, bool sharesOk, bool allKept) Buy(Profile p, GameCalendar c, LastCallShop shop, string kind, string payload)
        {
            p.Calendar.Spent = 3;
            var offer = new LastCallOffer { Day = p.Calendar.Day, Kind = kind, Payload = payload };
            offer.Price = LastCall.Quote(offer, p, shop, c);
            p.Calendar.LastCall = offer;
            int from = p.Collection.NextId;
            var got = LastCall.Buy(p, c, shop);
            if (got == null) return (null, offer.Price, false, false);
            bool allKept = got.Packs.Count > 0 ? got.Packs.All(pk => pk.All(x => x.added.Kept)) : got.Refund == 0 && got.Copies.Count > 0;
            int paid = p.Collection.All.Where(x => x.Id >= from).Sum(x => x.Paid);
            return (got, offer.Price, !allKept || paid == offer.Price, allKept);
        }
        // Every copy graded express and sealed a 10 (the best case), then sold: DP back, DP in (the fees).
        (int back, int fees) GradeAndSell(Profile p, IEnumerable<CardCopy> copies)
        {
            int back = 0, fees = 0;
            foreach (var copy in copies.ToList())
            {
                int dp0 = p.Dp;
                GradingDesk.Submit(p, copy, express: true, none);
                fees += dp0 - p.Dp;
                copy.Slab = 10;
                p.Collection.Resort(copy.Code);
                back += SellDesk.Sell(p, copy, none);
            }
            return (back, fees);
        }

        var straightShort = new Returns();
        var gradedShort = new Returns();
        var boxReturns = new Returns();
        var bagReturns = new Returns();
        var binderStraight = new Returns();
        var binderGraded = new Returns();
        var tpReturns = new Returns();
        try
        {
            // ---- D1: One short, every rarity at every era band, at the quote ----
            {
                var eras = circuits.All.Where(x => x.Band.Length > 0).Select(x => x.Era).Distinct().OrderBy(x => x).ToList();
                var ranges = eras.Select((e, i) => (band: LastCall.EraBand(e, circuits), from: i == 0 ? 0 : eras[i - 1] + 1, to: i == eras.Count - 1 ? 9999 : e)).ToList();
                var rarities = new[] { Rarity.Common, Rarity.Rare, Rarity.SuperRare, Rarity.UltraRare, Rarity.SecretRare };
                var all = cards.All.Where(x => x.Alias == 0).Select(x => x.Code).OrderBy(x => x).Select(x => (code: x, year: FirstYear(x), r: Commonest(x))).Where(x => x.year > 0).ToList();
                var cells = ranges.SelectMany(g => rarities.Select(r => (g.band, g.from, g.to, r))).ToList();
                var results = cells.AsParallel().AsOrdered().Select((cell, ci) =>
                {
                    var pool = all.Where(x => x.r == cell.r && x.year >= cell.from && x.year <= cell.to).Select(x => x.code).ToList();
                    var sample = pool.Count <= 12 ? pool : Enumerable.Range(0, 12).Select(k => pool[k * pool.Count / 12]).ToList();
                    var p = Save(1, 2, 0xD100u + (uint)ci);
                    var c = Cal(p);
                    var shop = Shop(p, c);
                    int bad = 0, n = 0, minPrice = int.MaxValue, maxPrice = 0;
                    foreach (var code in sample)
                    {
                        p.Calendar.Day++;
                        var (got, price, _, _) = Buy(p, c, shop, LastCall.OneShort, code.ToString());
                        int copyPrice = RecipeShop.CopyPrice(Commonest(code));
                        if (got == null || got.Copies.Count != 1 || got.Copies[0].Paid != price || price < copyPrice) { bad++; continue; }
                        n++;
                        minPrice = Math.Min(minPrice, price);
                        maxPrice = Math.Max(maxPrice, price);
                        straightShort.Add(SellDesk.Sell(p, got.Copies[0], none), price);
                        p.Calendar.Day++;
                        var (again, price2, _, _) = Buy(p, c, shop, LastCall.OneShort, code.ToString());
                        if (again == null || again.Copies.Count != 1) { bad++; continue; }
                        var (back, fees) = GradeAndSell(p, again.Copies);
                        gradedShort.Add(back, price2 + fees);
                    }
                    return (cell.band, cell.r, pool.Count, n, bad, minPrice, maxPrice);
                }).ToList();
                foreach (var g in results.GroupBy(x => x.band))
                    Console.WriteLine($"    One short, {g.Key} era: {string.Join("; ", g.Select(x => $"{x.r} {x.n} cards ({x.Item3} in the data) {(x.n > 0 ? $"{x.minPrice:N0}-{x.maxPrice:N0}" : "-")}"))}");
                Verdict($"D1 One short, every rarity at every era band ({results.Sum(x => x.n)} cards, {results.Count(x => x.n > 0)} of {results.Count} cells with cards): sold at once {straightShort} "
                        + $"(at most 32.5%); graded to 10s {gradedShort} (at most 50%); every quote at least CopyPrice and each copy's Paid the price ({results.Sum(x => x.bad)} wrong)",
                    results.Sum(x => x.bad) == 0 && results.Sum(x => x.n) > 0 && straightShort.Best <= 0.325 && gradedShort.Best <= 0.5);
            }

            // ---- The post-game shop (every set on sale, house packs and imports on the shelves), today's Pick chosen ----
            var rich = Save(1, 2, 0xD200, clearUpTo: -1);
            var richCal = Cal(rich);
            var richShelves = Shelves(rich);
            GusPick.Choose(richCal, richShelves);
            var richShop = Shop(rich, richCal, null, richShelves);
            var pick = richShop.Pick;

            // ---- D2: Box end, every set that can be drawn ----
            {
                var sets = LastCall.BoxEndSets(richShop);
                bool clean = pick != null && !sets.Any(s => s.Info.Code == pick.Info.Code) && !sets.Any(s => SelectionPacks.IsHousePack(s) || ImportShelf.IsImport(s));
                var rows = sets.AsParallel().AsOrdered().Select((set, i) =>
                {
                    var p = Save(1, 2, 0xD300u + (uint)i);
                    var c = Cal(p);
                    var shop = Shop(p, c, null, richShelves);
                    shop.Pick = pick;
                    int from = p.Collection.NextId;
                    var (got, price, sharesOk, kept) = Buy(p, c, shop, LastCall.BoxEnd, set.Info.Code);
                    if (got == null) return (set.Info.Code, price, back: -1, ok: false, kept);
                    int back = got.Refund + SellFrom(p, from);
                    boxReturns.Add(back, price);
                    bool ok = sharesOk && price == Pricing.Round5(packs * set.Price * (100 - OffOf(LastCall.BoxEnd)) / 100.0) && price >= 2.4 * set.Price
                              && got.Refund * 2 <= price && got.Packs.Count == packs;
                    return (set.Info.Code, price, back, ok, kept);
                }).ToList();
                var worst = rows.Where(r => r.back >= 0).OrderByDescending(r => r.back / (double)r.price).First();
                Verdict($"D2 Box end, every set that can be drawn ({rows.Count}; today's Pick {pick?.Info.Code ?? "none"}, house packs and imports on the shelves: none drawn {clean}): "
                        + $"{boxReturns} (best {worst.Item1} {worst.back:N0} of {worst.price:N0}; at most 50%); quote = Round5({packs} x P x {100 - OffOf(LastCall.BoxEnd)}%) and at least 2.4 x P; "
                        + $"shares sum to the price ({rows.Count(r => r.kept)} buys with every pull kept); refunds at most price / 2",
                    clean && rows.All(r => r.ok) && boxReturns.Best <= 0.5);
            }

            // ---- D3: Unmarked bag, every year bracket ----
            {
                var brackets = LastCall.BagBrackets(richShop);
                var results = brackets.AsParallel().AsOrdered().Select((b, bi) =>
                {
                    var r = new Returns();
                    int bad = 0;
                    for (int k = 0; k < 20; k++)
                    {
                        var payload = string.Join(",", Enumerable.Range(0, packs).Select(j => b.sets[(k * 3 + j * 7) % b.sets.Count].Info.Code));
                        var p = Save(1, 2, 0xD400u + (uint)(bi * 100 + k));
                        var c = Cal(p);
                        var shop = Shop(p, c, null, richShelves);
                        shop.Pick = pick;
                        int from = p.Collection.NextId;
                        var (got, price, sharesOk, _) = Buy(p, c, shop, LastCall.Bag, payload);
                        if (got == null) { bad++; continue; }
                        int back = got.Refund + SellFrom(p, from);
                        r.Add(back, price);
                        bagReturns.Add(back, price);
                        int bp = b.sets.Max(s => s.Price);
                        if (!sharesOk || price != Pricing.Round5(packs * bp * (100 - OffOf(LastCall.Bag)) / 100.0) || price < 2.55 * bp || got.Refund * 2 > price) bad++;
                    }
                    return (b.upTo, n: b.sets.Count, r, bad);
                }).ToList();
                // 300 days of the bag drawn by the game: never a house, rarity or import set, never two brackets, never the day's Pick.
                var p2 = Save(1, 2, 0xD480, clearUpTo: -1);
                var c2 = Cal(p2);
                var sh2 = Shelves(p2);
                int drawnBad = 0, drawn = 0;
                for (int day = 1; day <= 300; day++)
                {
                    p2.Calendar.Day = day;
                    GusPick.Choose(c2, sh2);
                    var shop = Shop(p2, c2, null, sh2);
                    if (LastCall.Choose(c2, p2, shop, null, LastCall.Bag) is not LastCallOffer o) continue;
                    drawn++;
                    var sets = o.Payload.Split(',').Select(code => sh2.OnSale.FirstOrDefault(s => s.Info.Code == code)).ToList();
                    if (sets.Any(s => s == null || SelectionPacks.IsHousePack(s) || ImportShelf.IsImport(s) || PackCatalog.IsRaritySet(s) || (shop.Pick != null && s.Info.Code == shop.Pick.Info.Code))
                        || sets.Select(s => ShopPrices.BoosterByYear.First(b => int.Parse(s!.Year) <= b.upTo).upTo).Distinct().Count() != 1) drawnBad++;
                }
                Console.WriteLine($"    Unmarked bag by bracket: {string.Join("; ", results.Select(x => $"to {x.upTo} ({x.n} sets) {x.r}"))}");
                Verdict($"D3 Unmarked bag, every year bracket ({results.Count}, 20 bags each): {bagReturns} (at most 50%); quote = Round5({packs} x bracket x {100 - OffOf(LastCall.Bag)}%), shares sum "
                        + $"to the price ({results.Sum(x => x.bad)} wrong); {drawn} bags drawn by the game over 300 days: {drawnBad} with a house, rarity or import set, two brackets or the Pick",
                    results.Count > 0 && results.All(x => x.bad == 0) && bagReturns.Best <= 0.5 && drawn > 0 && drawnBad == 0);
            }

            // ---- D4: Binder page, every shop year ----
            {
                var years = LastCall.BinderYears(richShop, daytime.BinderMin);
                int min = daytime.BinderMin, max = daytime.BinderMax;
                var results = years.AsParallel().AsOrdered().Select((y, yi) =>
                {
                    int bad = 0, pages = 0;
                    var codes = y.cards.Keys.ToList();
                    for (int k = 0; k < 4; k++)
                    {
                        int n = Math.Min(codes.Count, k % 2 == 0 ? max : min);
                        var page = Enumerable.Range(0, n).Select(j => codes[(j * Math.Max(1, codes.Count / n) + k) % codes.Count]).Distinct()
                            .Select(code => (code, r: k < 2 ? y.cards[code][^1] : y.cards[code][0])).ToList();
                        var payload = $"{y.year} {string.Join(",", page.Select(x => $"{x.code}:{x.r}"))}";
                        int values = page.Sum(x => Pricing.Basis(x.r, Commonest(x.code)));
                        var p = Save(1, 2, 0xD500u + (uint)(yi * 10 + k));
                        var c = Cal(p);
                        var shop = Shop(p, c, null, richShelves);
                        int from = p.Collection.NextId;
                        var (got, price, sharesOk, _) = Buy(p, c, shop, LastCall.Binder, payload);
                        if (got == null || !sharesOk || price < 0.8 * values || price != Pricing.Round5(values * (100 - OffOf(LastCall.Binder)) / 100.0)) { bad++; continue; }
                        pages++;
                        binderStraight.Add(got.Refund + SellFrom(p, from), price);
                        var q = Save(1, 2, 0xD5F0u + (uint)(yi * 10 + k));
                        var qc = Cal(q);
                        var (again, price2, _, _) = Buy(q, qc, Shop(q, qc, null, richShelves), LastCall.Binder, payload);
                        if (again == null) { bad++; continue; }
                        var (back, fees) = GradeAndSell(q, again.Copies);
                        binderGraded.Add(back + again.Refund, price2 + fees);
                    }
                    return (y.year, pages, bad);
                }).ToList();
                // The rail (DAYTIME-SPEC 8.5): at binder's highest allowed off, a page never prices under (100 - off)% of its values.
                // Priced through the real Quote with daytime.txt's binder line moved to the rail: the 100 pages above, plus pages of
                // 1-12 Commons and of 1-11 Commons and a Rare (values 40n and 40n+80: every remainder Round5 can round down).
                int railOff = DaytimeSchedule.LastCallMaxOff[LastCall.Binder];
                var dtPath = Path.Combine(campaignDir, DaytimeSchedule.FileName);
                var dtText = File.Exists(dtPath) ? File.ReadAllText(dtPath) : DaytimeTest.SpecText;
                var railDaytime = DaytimeSchedule.Parse(Regex.Replace(dtText, @"(?m)^lastcall:\s*binder\s*\|\s*(\d+)\s*\|\s*\d+", m => $"lastcall: binder | {m.Groups[1].Value} | {railOff}"));
                var railPages = new List<(string payload, int values)>();
                foreach (var y in years)
                {
                    var codes = y.cards.Keys.ToList();
                    for (int k = 0; k < 4; k++)
                    {
                        int n = Math.Min(codes.Count, k % 2 == 0 ? max : min);
                        var page = Enumerable.Range(0, n).Select(j => codes[(j * Math.Max(1, codes.Count / n) + k) % codes.Count]).Distinct()
                            .Select(code => (code, r: k < 2 ? y.cards[code][^1] : y.cards[code][0])).ToList();
                        railPages.Add(($"{y.year} {string.Join(",", page.Select(x => $"{x.code}:{x.r}"))}", page.Sum(x => Pricing.Basis(x.r, Commonest(x.code)))));
                    }
                }
                var commons = cards.All.Where(x => x.Alias == 0).Select(x => x.Code).OrderBy(x => x).Where(x => FirstYear(x) > 0 && Commonest(x) == Rarity.Common).Take(12).ToList();
                uint rare = cards.All.Where(x => x.Alias == 0).Select(x => x.Code).OrderBy(x => x).First(x => FirstYear(x) > 0 && Commonest(x) == Rarity.Rare);
                for (int n = 1; n <= 12; n++)
                {
                    railPages.Add(($"2005 {string.Join(",", commons.Take(n).Select(x => $"{x}:Common"))}", 40 * n));
                    if (n <= 11) railPages.Add(($"2005 {string.Join(",", commons.Take(n).Select(x => $"{x}:Common").Append($"{rare}:Rare"))}", 40 * n + 80));
                }
                var rp = Save(1, 2, 0xD5A0);
                var rc = Cal(rp);
                var railShop = Shop(rp, rc, null, richShelves);
                railShop.Daytime = railDaytime;
                var railUnder = new List<string>();
                foreach (var (payload, values) in railPages)
                {
                    int quote = LastCall.Quote(new LastCallOffer { Day = rp.Calendar.Day, Kind = LastCall.Binder, Payload = payload }, rp, railShop);
                    if (quote <= 0 || quote < (100 - railOff) / 100.0 * values) railUnder.Add($"{values:N0} -> {quote:N0}");
                }
                Console.WriteLine($"    Binder page by shop year: {string.Join(", ", results.Select(x => $"{x.year} {x.pages}"))} pages");
                Verdict($"D4 Binder page, every shop year ({results.Count} years, {results.Sum(x => x.pages)} pages): sold at once {binderStraight} (at most 31.25%), graded to 10s {binderGraded} "
                        + $"(at most 50%); price = Round5(values x {100 - OffOf(LastCall.Binder)}%), at least 0.8 x the values; shares sum to the price ({results.Sum(x => x.bad)} wrong); "
                        + $"at the rail ({railOff}% off, {railDaytime.Problems.Count} problems) {railPages.Count} pages never under {100 - railOff}% of their values"
                        + $"{(railUnder.Count > 0 ? $": {railUnder.Count} UNDER ({string.Join(", ", railUnder.Take(6))})" : "")}",
                    results.Count > 0 && results.All(x => x.bad == 0) && binderStraight.Best <= 0.3125 && binderGraded.Best <= 0.5
                    && railDaytime.Problems.Count == 0 && railDaytime.LastCallKinds.First(k => k.Kind == LastCall.Binder).Off == railOff && railUnder.Count == 0);
            }

            // ---- D5: the Last Tournament Pack ----
            {
                var p = Save(6, 5, 0xD600);
                var c = Cal(p);
                var sh = Shelves(p);
                var shop = Shop(p, c, null, sh);
                var offer = LastCall.Choose(c, p, shop, null, LastCall.LastTp);
                p.Calendar.Spent = 3;
                int from = p.Collection.NextId;
                var first = LastCall.Buy(p, c, shop);
                int back = first == null ? 0 : first.Refund + SellFrom(p, from);
                if (first != null) tpReturns.Add(back, offer!.Price);
                var second = LastCall.Buy(p, c, shop);
                var q = Reload(p);
                var qc = Cal(q);
                var third = LastCall.Buy(q, qc, Shop(q, qc));
                var other = new List<string>();
                for (int w = 0; w < 7; w++)
                {
                    if (w == 5) continue;
                    var o = Save(8 + w, w, 0xD610u + (uint)w);
                    var oc = Cal(o);
                    var osh = Shelves(o);
                    if (LastCall.Choose(oc, o, Shop(o, oc, null, osh), null, LastCall.LastTp) != null) other.Add($"{GameCalendar.ShortName(w)} forced");
                    for (int k = 0; k < 10; k++)
                    {
                        o.Calendar.Day = 8 + w + 7 * k;
                        if (LastCall.Choose(oc, o, Shop(o, oc, null, osh), null)?.Kind == LastCall.LastTp) other.Add($"{GameCalendar.ShortName(w)} day {o.Calendar.Day}");
                    }
                }
                // Every Tournament set, bought on a Saturday as the Last TP, opened and sold.
                var all = tournament.Sets.AsParallel().AsOrdered().Select((set, i) =>
                {
                    var s = Save(6, 5, 0xD700u + (uint)i);
                    var sc = Cal(s);
                    int f = s.Collection.NextId;
                    var (got, price, sharesOk, _) = Buy(s, sc, Shop(s, sc, null, sh), LastCall.LastTp, set.Info.Code);
                    if (got == null) return (set.Info.Code, ok: false);
                    tpReturns.Add(got.Refund + SellFrom(s, f), price);
                    return (set.Info.Code, ok: sharesOk && price == set.Price && got.Packs.Count == 1);
                }).ToList();
                Verdict($"D5 the Last Tournament Pack: on a Saturday {offer?.Payload ?? "NONE"} at {offer?.Price:N0} bought once ({first != null}), again refused ({second == null}), refused after a reload "
                        + $"({third == null}); on other days {(other.Count == 0 ? "never offered" : "OFFERED: " + string.Join(", ", other))}; every Tournament set ({all.Count}): {tpReturns} (at most 50%)",
                    offer != null && first != null && second == null && third == null && other.Count == 0 && all.All(x => x.ok) && tpReturns.Best <= 0.5);
            }

            // ---- D6: one day: 10 Pick packs, Last call, Overtime; sell everything; Close up ----
            {
                var decks = RecipeBook.All(circuits).Where(r => r.Circuit >= 0 && r.Circuit < circuits.All.Count && circuits.All[r.Circuit].Band is "Master" or "Gauntlet")
                    .Select(r => LoadDeck(r.Deck)).Where(x => x != null).Select(x => x!).Take(6).ToList();
                var p = Save(1, 0, 0xD800, clearUpTo: -1);
                var c = Cal(p);
                var sh = Shelves(p);
                void Start() { GusPick.Choose(c, sh); LastCall.Choose(c, p, Shop(p, c, decks, sh), c.YesterdayLastCallKind); }
                c.DayStarted += (_, _) => Start();
                Start();
                var rows = new List<string>();
                bool ok = true;
                for (int day = 0; day < 14; day++)
                {
                    int spent0 = p.DpSpent.Values.Sum(), earned0 = p.DpEarned.Values.Sum(), from = p.Collection.NextId;
                    var pk = GusPick.Today(c, sh);
                    int pickPacks = 0;
                    if (pk != null)
                    {
                        var quote = GusPick.Quote(c, pk, pk, 10);
                        if (GusPick.Buy(p, c, pk, pk, quote))
                            for (int k = 0; k < quote.Count; k++) { p.OpenPack(pk, new Random(day * 31 + k), quote[k], out _); pickPacks++; }
                    }
                    for (int i = 0; i < 3; i++) c.Count(DuelEnd.Natural, null);
                    var shop = Shop(p, c, decks, sh);
                    var deal = LastCall.Shown(c);
                    var got = deal == null ? null : LastCall.Buy(p, c, shop);
                    int otPrice = Overtime.Price(c, p, circuits);
                    bool ot = Overtime.Buy(c, p, circuits);
                    int sold = SellFrom(p, from);
                    int earnedBeforeClose = p.DpEarned.Values.Sum();
                    bool closed = c.CloseUp();
                    int dpIn = p.DpSpent.Values.Sum() - spent0, dpBack = p.DpEarned.Values.Sum() - earned0;
                    bool dayOk = closed && ot && got != null && dpBack < dpIn && p.DpEarned.Values.Sum() == earnedBeforeClose && !p.DpEarned.Keys.Any(k => k.Contains("overtime"));
                    ok &= dayOk;
                    rows.Add($"{deal?.Kind ?? "none"} {deal?.Price:N0}: in {dpIn:N0}, back {dpBack:N0} ({(dpIn > 0 ? dpBack / (double)dpIn : 0):P0})");
                }
                Console.WriteLine($"    D6 days (10 Pick packs, Last call, Overtime {Overtime.Price(c, p, circuits):N0}, sell all, Close up): {string.Join("; ", rows)}");
                Verdict($"D6 14 days of 10 Pick packs, Last call and Overtime, everything sold, Close up: DP back below DP in every day; Overtime and Close up refund nothing", ok);
            }

            // ---- D7: Overtime then Close up, then concede; the first day; twice a day; 50 reloads; while holding ----
            {
                var p = Save(2, 2, 0xD900);
                var c = Cal(p);
                for (int i = 0; i < 3; i++) c.Count(DuelEnd.Natural, null);
                int price = Overtime.Price(c, p, circuits), dp0 = p.Dp, earned0 = p.DpEarned.Values.Sum();
                bool bought = Overtime.Buy(c, p, circuits);
                c.Count(DuelEnd.Conceded, null);
                bool twice = !Overtime.Buy(c, p, circuits);
                var q = p;
                int rebought = 0, lineCounts = 0;
                for (int i = 0; i < 50; i++)
                {
                    q = Reload(q);
                    var qc = Cal(q);
                    if (Overtime.Buy(qc, q, circuits)) rebought++;
                    var path = Path.Combine(scratch, "d7.txt");
                    q.Save(path, backup: false);
                    if (File.ReadAllLines(path).Count(l => l.StartsWith("calendarot ", StringComparison.Ordinal)) == 1) lineCounts++;
                }
                var lc = Cal(q);
                bool closed = lc.CloseUp();
                int back = q.DpEarned.Values.Sum() - earned0;
                var f = Save(2, 2, 0xD901);
                f.Calendar.FirstDay = true;
                var fc = Cal(f);
                for (int i = 0; i < 3; i++) fc.Count(DuelEnd.Natural, null);
                bool firstDay = !Overtime.Buy(fc, f, circuits);
                var z = Save(0, 2, 0xD902);
                var zc = Cal(z);
                z.Calendar.Spent = 3;
                bool day0 = !Overtime.Buy(zc, z, circuits);
                var h = Save(2, 2, 0xD903);
                var hc = Cal(h);
                h.Bracket = CalendarTest.Bracket(Brackets.LocalsKind, knockedOut: false);
                hc.Count(DuelEnd.Natural, null);
                hc.Count(DuelEnd.Natural, CalendarEvents.Locals);
                bool holding = hc.Holding && hc.Slot?.Id == "late" && !Overtime.Buy(hc, h, circuits);
                Verdict($"D7 Overtime ({price:N0}) bought ({bought}), a concession and Close up ({closed}) after it: {back} DP back; a second buy refused ({twice}); 50 reloads: {rebought} bought again, "
                        + $"{lineCounts} saves with one calendarot line; refused on the first day ({firstDay}), on day 0 ({day0}), while Locals holds ({holding})",
                    bought && dp0 - p.Dp == price && closed && back == 0 && twice && rebought == 0 && lineCounts == 50 && firstDay && day0 && holding && q.Dp == p.Dp);
            }

            // ---- D8: a week of 35 time (Overtime daily) beside the 28-time twin ----
            {
                var data = Accomplishments.Load(campaignDir);
                uint salt = CalendarTest.FridayLightsSalt(data, overlaid);
                (int counted, int calendarDp, double maxRate, List<int> duelPay, int otSpent) Week(bool overtime)
                {
                    var p = new Profile();
                    p.Collection.Salt = salt;
                    p.Career.BackfillDone = true;
                    p.Calendar = new CalendarState { Started = true, StartWeekday = 0, Day = 7, SeenDay = 7 };
                    for (int ci = 0; ci < circuits.All.Count; ci++)
                        for (int m = 0; m < circuits.All[ci].Matches.Count; m++) if (!p.HasWon(ci, m)) circuits.Record(p, ci, m, 0);
                    p.Earn(Ledger.Debug, 1_000_000);
                    var d = new CalendarTest.Challenges(p, data, overlaid, circuits, library, scratch, cards);
                    d.C.Daytime = daytime;
                    var pay = new List<int>();
                    int counted = 0;
                    double maxRate = 0;
                    void Duel(int i)
                    {
                        int ci = (p.Calendar.Day + i) % circuits.All.Count, mi = i % circuits.All[ci].Matches.Count;
                        var reward = circuits.Record(p, ci, mi, 0);
                        pay.Add(reward.Dp);
                        d.Duel(CareerTest.Ctx(winner: 0, mode: CareerMode.Circuit, reward: reward, deck: $"deck {p.Calendar.Day}-{i}", opponent: $"o{p.Calendar.Day}-{i}"),
                            CalendarTest.Challenges.Big(cards, true));
                        counted++;
                        maxRate = Math.Max(maxRate, d.CalendarDp / (double)counted);
                    }
                    for (int day = 0; day < 7; day++)
                    {
                        int today = p.Calendar.Day;
                        for (int i = 0; i < 3; i++) Duel(i);
                        if (overtime && !Overtime.Buy(d.C, p, circuits)) return (counted, d.CalendarDp, maxRate, pay, -1);
                        for (int i = 3; p.Calendar.Day == today && i < 10; i++) Duel(i);
                    }
                    return (counted, d.CalendarDp, maxRate, pay, p.DpSpent.GetValueOrDefault(Ledger.Overtime));
                }
                var twin = Week(false);
                var ot = Week(true);
                int cap = overlaid.WeekCap;
                double bound = cap / (double)overlaid.WeeklyMin;
                bool samePay = twin.duelPay.Distinct().Count() >= 1 && ot.duelPay.All(x => twin.duelPay.Contains(x)) && twin.duelPay.Average() == ot.duelPay.Average();
                Console.WriteLine($"    D8 week of 28 time: {twin.counted} counted duels, calendar {twin.calendarDp:N0} DP ({twin.calendarDp / (double)Math.Max(1, twin.counted):N1} a duel, most {twin.maxRate:N1}); "
                                  + $"35 time (Overtime daily, {ot.otSpent:N0} DP): {ot.counted} duels, calendar {ot.calendarDp:N0} ({ot.calendarDp / (double)Math.Max(1, ot.counted):N1} a duel, most {ot.maxRate:N1}); "
                                  + $"a duel's own pay {twin.duelPay.Average():N1} / {ot.duelPay.Average():N1}");
                Verdict($"D8 a week of 35 time (Overtime daily) beside the 28-time twin: calendar DP never above {bound:N0} a counted duel (most {Math.Max(twin.maxRate, ot.maxRate):N1}), at most the cap "
                        + $"{cap:N0}; Overtime buys no calendar DP (35-time week {ot.calendarDp:N0} <= 28-time week {twin.calendarDp:N0}); a counted duel's own pay the same with or without "
                        + $"Overtime ({samePay}: the record path reads no calendar, so this line can't fail; it is printed for economy 2.1's table)",
                    ot.otSpent > 0 && twin.counted == 28 && ot.counted == 35 && twin.maxRate <= bound + 1e-9 && ot.maxRate <= bound + 1e-9 && ot.calendarDp <= cap && twin.calendarDp <= cap
                    && ot.calendarDp <= twin.calendarDp);
            }

            // ---- What Last call costs a player, by band (natural choice, 70 days; every deal bought) ----
            {
                var bands = circuits.All.Select((x, i) => (x.Band, i)).Where(x => x.Band.Length > 0).GroupBy(x => x.Band).Select(g => (band: g.Key, first: g.Min(x => x.i))).ToList();
                var players = bands.Select(b => (name: b.band, clear: b.first - 1 >= 0 ? b.first - 1 : -2, deckBand: b.band)).ToList();
                players.Add((name: "post-game", clear: -1, deckBand: "Gauntlet"));
                var results = players.AsParallel().AsOrdered().Select((pl, pi) =>
                {
                    var decks = RecipeBook.All(circuits).Where(r => r.Circuit >= 0 && r.Circuit < circuits.All.Count && circuits.All[r.Circuit].Band == pl.deckBand)
                        .Select(r => LoadDeck(r.Deck)).Where(x => x != null).Select(x => x!).ToList();
                    var p = Save(1, 0, 0xDA00u + (uint)pi, clearUpTo: pl.clear);
                    var c = Cal(p);
                    var sh = Shelves(p);
                    var deals = new List<(string kind, int price)>();
                    void Start()
                    {
                        GusPick.Choose(c, sh);
                        if (LastCall.Choose(c, p, Shop(p, c, decks, sh), c.YesterdayLastCallKind) is LastCallOffer o) deals.Add((o.Kind, o.Price));
                    }
                    c.DayStarted += (_, _) => Start();
                    Start();
                    for (int i = 0; i < 69; i++) { c.Count(DuelEnd.Natural, null); c.CloseUp(); }
                    return (pl.name, shopYear: circuits.ShopYear(p), deals);
                }).ToList();
                foreach (var r in results)
                {
                    double avg = r.deals.Count == 0 ? 0 : r.deals.Average(x => x.price);
                    Console.WriteLine($"    Last call, {r.name} (shop year {r.shopYear}): {r.deals.Count} deals in 70 days, average {avg:N0} a deal, about {avg * 7:N0} a week; by kind: "
                                      + string.Join(", ", Kinds().Select(k => r.deals.Where(x => x.kind == k).ToList()).Select((l, i) => $"{Kinds()[i]} {l.Count}x {(l.Count > 0 ? l.Average(x => x.price) : 0):N0}")));
                }
                var early = results.Where(r => r.name is "Beginner" or "Novice").SelectMany(r => r.deals).ToList();
                var post = results.First(r => r.name == "post-game").deals;
                double earlyAvg = early.Count == 0 ? 0 : early.Average(x => x.price), postAvg = post.Count == 0 ? 0 : post.Average(x => x.price);
                Console.WriteLine($"    measured beside economy 3.3: rich (post-game) {postAvg:N0} a deal / {postAvg * 7:N0} a week (estimate about 940 / 6,500); early (Beginner-Novice) "
                                  + $"{earlyAvg:N0} / {earlyAvg * 7:N0} (estimate about 300 / 2,100)");
                Console.WriteLine($"    buy-then-sell returns by kind (economy estimates: packs 49-50% best, cards 32.5% straight / 50% graded, binder 31.25%): One short sold at once {straightShort}, "
                                  + $"graded {gradedShort}; Box end {boxReturns}; Unmarked bag {bagReturns}; Binder page sold at once {binderStraight}, graded {binderGraded}; Last TP {tpReturns}");
                Verdict($"D1-D5 measured: a deal every day at every band ({string.Join(", ", results.Select(r => $"{r.name} {r.deals.Count}"))} of 70), every price above 0",
                    results.All(r => r.deals.Count == 70 && r.deals.All(x => x.price > 0)));
            }
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
    }

    private static string[] Kinds() => new[] { LastCall.OneShort, LastCall.BoxEnd, LastCall.Bag, LastCall.Binder, LastCall.LastTp };
}
