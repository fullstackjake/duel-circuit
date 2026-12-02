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
/// the full-day player. Overtime's rows (D2) print "skipped until D2". Returns the loops that fail.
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
        Console.WriteLine("\nThe day at Gus's (DAYTIME-SPEC 8.3): D11 the Midnight Open at Late, D12 First Light; no loop is DP-positive, time pays nothing:");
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
        FirstLightLoops(cards, root, circuits, library, overlaid, daytime, Verdict);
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
        (int timeSpent, bool turnedWhenOut) PlayOn(Profile p, GameCalendar c, Bracket b, int loseIn)
        {
            int time = 0;
            bool turned = false;
            while (b.YourMatch() >= 0)
            {
                var ev = CalendarEvents.ForBracket(b);
                Brackets.StartYours(b);
                Brackets.RecordYours(p, library, b, b.RoundOf(b.YourMatch()) == loseIn ? 1 : 0, loaner: false);
                int spent0 = c.Spent;
                bool counted = c.Count(DuelEnd.Natural, ev);
                time += c.Spent - spent0;
                if (counted && c.TurnIfDue()) turned = b.YourMatch() < 0;
            }
            Brackets.SkipToEnd(b);
            Brackets.Finish(p, library, b, null, s.Packs);
            return (time, turned);
        }
        // One entry: (net DP with the prizes sold, time spent, the day turned when out, refused).
        (int net, int time, bool turned, string? refused, int dayAfter) Entry(bool slots, int singlesFirst, int loseIn, Profile? onto = null)
        {
            var p = onto ?? Fresh();
            int dp0 = p.Dp, from = p.Collection.NextId;
            var c = Cal(p, slots);
            for (int i = 0; i < singlesFirst; i++) c.Count(DuelEnd.Natural, null);
            if (slots && c.SlotBlocked(id) is string why) return (p.Dp - dp0, 0, false, why, c.Day);
            var b = Brackets.EnterAlley(p, s.Data, Brackets.MidnightKind, s.Ctx);
            if (b == null) return (p.Dp - dp0, 0, false, Brackets.EnterBlocked(p, s.Data, Brackets.MidnightKind) ?? "the field can't be drawn", c.Day);
            var (time, turned) = PlayOn(p, c, b, loseIn);
            Liquidate(p, from);
            return (p.Dp - dp0, time, turned, null, c.Day);
        }
        string Place(int loseIn) => Brackets.PlacementText(loseIn < 0 ? 0 : 4 - loseIn).ToLowerInvariant();
        var paths = new[] { -1, 3, 2, 1, 0 };

        // Today: entered in the Morning (any part of the day), cost 3. After: three singles first, entered at Late, cost 1.
        var rows = paths.Select(l => (loseIn: l, was: Entry(slots: false, singlesFirst: 0, l), now: Entry(slots: true, singlesFirst: 3, l))).ToList();
        Console.WriteLine("    placement                     | DP an entry, before | after   | time the Open spent, before | after | the day turned when out (after)");
        foreach (var r in rows)
            Console.WriteLine($"    {Place(r.loseIn),-29} | {r.was.net,19:+#,0;-#,0;0} | {r.now.net,7:+#,0;-#,0;0} | {r.was.time,27} | {r.now.time,5} | {r.now.turned}");
        Console.WriteLine($"    before: cost {before.EventFor(id)?.Cost} any time (no gate); after: {string.Join(",", after.EventFor(id)?.Slots ?? Array.Empty<string>())} only, cost {after.EventFor(id)?.Cost} "
                          + $"(calendar.txt's {after.EventFor(id)?.BaseCost} kept as BaseCost)");
        Verdict($"D11 entered at Late once, at each placement ({rows.Count}): per-entry DP unchanged from today ({string.Join(", ", rows.Select(r => $"{r.now.net:+#,0;-#,0}"))}), never positive; "
                + $"the Open spends 1 (was 3); the day turns at the result that puts you out (no Overtime)",
            rows.All(r => r.was.refused == null && r.now.refused == null && r.now.net == r.was.net && r.now.net < 0 && r.was.time == 3 && r.now.time == 1 && r.now.turned && r.now.dayAfter == 2));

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
            Verdict("D11 re-entry without Overtime: refused until the next day's Late (nothing charged), then one entry at the same DP and 1 time",
                first.refused == null && first.turned && refusedSameDay && morning == "Late only · in 3 time" && second.refused == null && second.net < 0 && second.time == 1);
            Console.WriteLine("    re-entry with Overtime (the marathon, economy 5.1): skipped until D2 (Overtime is Stage D2)");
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
            Verdict("D11 an old save's running Open resumes in the Morning: never gated, spends 1 that day, the entry's DP unchanged",
                slot == "morning" && running && fl == -1 && time == 1 && net == today && net < 0);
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
                        var reward = won ? new DuelReward { Dp = Circuits.RepeatWinDp, WinDp = Circuits.RepeatWinDp, Repeat = true } : null;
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
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        return 0;
    }
}
