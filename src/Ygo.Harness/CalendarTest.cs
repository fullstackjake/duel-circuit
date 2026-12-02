using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// `--calendar-test [--break step,...] [--weekday &lt;d&gt;] [--tournament]`: the week at Gus's, Stage 1 (JAK-59,
/// docs/dev/CALENDAR-SPEC-2026-12-01.md 9.4), through the engine; also a section of `--campaign-test`. Sixteen steps: 1 the shipped
/// data, 2 the grammar, 3 what counts, 4 the time budget, 5 events, 6 overflow and cost texts, 7 the hold, 8 the weekday gate, 9 Gus's
/// Pick, 10 the quote, 11 opening at the price paid, 12 the Tournament Pack, 13 the save, 14 the note's day count, 15 the wiring (a
/// source scan of the Unity result branches), 16 guest tag duels. Every line states one rule and fails when it is broken. `--break`
/// feeds a step the broken rule's expectation (the names are in <see cref="Breaks"/>): the run must then FAIL on that step's line.
/// `--weekday` sets <see cref="GameCalendar.WeekdayOverride"/> for step 8 (never saved); `--tournament` also prints every kept
/// tournament set and the set each shop year gets (<see cref="CalendarProbe.PrintShelf"/>). Scratch saves go to a temp folder and are
/// removed; no real save is touched.
/// </summary>
public static class CalendarTest
{
    /// <summary>The steps `--break` can feed a wrong expectation, to see their line fail (one a step, in step order).</summary>
    public static readonly string[] Breaks =
    {
        "data", "grammar", "count", "budget", "events", "overflow", "hold", "gate", "pick", "quote", "open", "tournament", "save", "seen", "wiring", "guests",
        // The review's fix round: 6 the cost text while an event holds a spent day, 7 a conceded knock-out releasing a hold, 13 a day past
        // CalendarState.MaxDay, 15 TurnIfDue guarded by Count's result.
        "waits", "knockout", "maxday", "guard",
    };

    public const string TagNight = "Card Shop Tag Night";

    public static int Run(string root, string[] args) =>
        Run(SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")), root, args);

    public static int Run(ICardDataProvider cards, string root, string[]? args = null)
    {
        var broken = new HashSet<string>();
        int? weekdayArg = null;
        bool tournament = false;
        for (int i = 0; args != null && i < args.Length; i++)
        {
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
            else if (args[i] == "--weekday" && i + 1 < args.Length)
            {
                int w = GameCalendar.ParseWeekday(args[++i]);
                if (w < 0) { Console.WriteLine($"--weekday {args[i]}: not a weekday (mon..sun)"); return 2; }
                weekdayArg = w;
            }
            else if (args[i] == "--tournament") tournament = true;
        }
        var unknown = broken.Where(b => !Breaks.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown step(s) {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 2; }
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        Console.WriteLine("\nThe week at Gus's, Stage 1 (JAK-59):");
        if (broken.Count > 0) Console.WriteLine($"  --calendar-test with the broken rule's expectation for: {string.Join(", ", broken)} (those lines must FAIL)");
        if (weekdayArg is int wa) Console.WriteLine($"  --weekday {GameCalendar.DayName(wa)}: step 8's calendar runs with WeekdayOverride = {wa}");

        var campaignDir = Path.Combine(root, "campaign");
        var env = new Env(root, cards);
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-calendar-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        env.Scratch = scratch;
        try
        {
            Step1Data(Check, Br, env);
            Step2Grammar(Check, Br, env);
            Step3Count(Check, Br);
            Step4Budget(Check, Br, env);
            Step5Events(Check, Br, env);
            Step6Overflow(Check, Br, env);
            Step7Hold(Check, Br, env);
            Step8Gate(Check, Br, env, weekdayArg);
            Step9Pick(Check, Br, env);
            Step10Quote(Check, Br, env);
            Step11Open(Check, Br, env);
            Step12Tournament(Check, Br, env, tournament);
            Step13Save(Check, Br, env);
            Step14Seen(Check, Br, env);
            Step15Wiring(Check, Br, root);
            Step16Guests(Check, Br, env);
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        Console.WriteLine(failures == 0 ? $"\nAll {passed} calendar checks passed." : $"\n{failures} calendar check(s) failed ({passed} passed).");
        return failures == 0 ? 0 : 1;
    }

    // ---------------- shared helpers ----------------

    /// <summary>The campaign as the app loads it, for every step.</summary>
    internal sealed class Env
    {
        public readonly string Root, CampaignDir;
        public readonly ICardDataProvider Cards;
        public readonly PrintingIndex Printings;
        public readonly PackCatalog Catalog;
        public readonly List<Personality> Roster;
        public readonly Circuits Circuits;
        public readonly Library Library;
        public readonly GuestList Guests;
        public readonly CalendarSchedule Schedule;
        public readonly string ScheduleText;
        public readonly Deck Starter;
        public string Scratch = "";
        private int _saves;

        public Env(string root, ICardDataProvider cards)
        {
            Root = root;
            CampaignDir = Path.Combine(root, "campaign");
            Cards = cards;
            Printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
            Catalog = new PackCatalog(Printings, cards);
            Roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
            Circuits = Circuits.Load(Path.Combine(CampaignDir, "circuits.txt"), Roster);
            Library = Library.Load(Path.Combine(CampaignDir, Library.CupsFile), Roster, Circuits);
            Guests = GuestList.Load(Path.Combine(CampaignDir, "guests.txt"), Roster, Library);
            var path = Path.Combine(CampaignDir, CalendarSchedule.FileName);
            ScheduleText = File.Exists(path) ? File.ReadAllText(path) : "";
            Schedule = CalendarSchedule.Load(CampaignDir);
            Starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        }

        /// <summary>The first-day circuit (rule first-day-until) cleared on this save.</summary>
        public bool FirstDayDone(Profile p)
        {
            int i = Circuits.All.ToList().FindIndex(c => c.Name.Equals(Schedule.FirstDayUntil, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && Circuits.IsCleared(i, p);
        }

        /// <summary>The app's calendar over this save (3.3's InProgress bound to the campaign).</summary>
        public GameCalendar Cal(Profile p, Func<bool>? firstDayDone = null, CalendarSchedule? schedule = null) =>
            new GameCalendar(schedule ?? Schedule, p, firstDayDone ?? (() => FirstDayDone(p)), id => CalendarEvents.InProgress(p, Circuits, Library, id));

        /// <summary>A save with a running clock: day 0 on <paramref name="startWeekday"/>, the first day over unless asked.</summary>
        public Profile Save(int startWeekday, bool firstDay = false, uint salt = 0xCA1E)
        {
            var p = new Profile();
            p.Collection.Salt = salt;
            p.Career.BackfillDone = true;
            p.Calendar = startWeekday == CalendarState.OldSaveWeekday ? CalendarState.OldSave() : CalendarState.NewSave();
            p.Calendar.StartWeekday = startWeekday;
            p.Calendar.FirstDay = firstDay;
            return p;
        }

        /// <summary>Saves to the scratch folder and loads it back (as the app does at launch).</summary>
        public Profile Reload(Profile p)
        {
            var path = Path.Combine(Scratch, $"save-{++_saves}.txt");
            p.Save(path, backup: false);
            return Profile.Load(path)!;
        }

        /// <summary>Every circuit match won up to (and including) circuit <paramref name="upTo"/> (-1: all).</summary>
        public void Clear(Profile p, int upTo = -1)
        {
            int last = upTo < 0 ? Circuits.All.Count - 1 : upTo;
            for (int c = 0; c <= last; c++)
                for (int m = 0; m < Circuits.All[c].Matches.Count; m++)
                    if (!p.HasWon(c, m)) Circuits.Record(p, c, m, 0);
        }

        public string TagId(int cup) => CalendarEvents.TagCup(Circuits.TagCups[cup]);
        public string CupId(int cup) => CalendarEvents.LibraryCup(Library.Cups[cup]);
    }

    private static void Singles(GameCalendar c, int n) { for (int i = 0; i < n; i++) c.Count(DuelEnd.Natural, null); }

    /// <summary>An 8-player bracket of <paramref name="kind"/>, you at slot 0; knocked out in the first round when asked.</summary>
    internal static Bracket Bracket(string kind, bool knockedOut, int size = 8)
    {
        var b = new Bracket(size) { Kind = kind, Name = kind };
        for (int i = 0; i < size; i++)
            b.Slots[i] = new BracketEntrant { Character = i == 0 ? BracketEntrant.YouId : "cpu" + i, You = i == 0, Deck = "d" };
        if (knockedOut) b.Winners[0] = 1;
        return b;
    }

    /// <summary>A copy of a set at another price (the catalog's own sets are never written).</summary>
    internal static PackSet At(PackSet s, int price, string? code = null) => new PackSet
    {
        Info = new SetInfo { Code = code ?? s.Info.Code, Name = s.Info.Name, Date = s.Info.Date, CardCount = s.Info.CardCount },
        Pool = s.Pool, Price = price, Sink = s.Sink, StampYear = s.StampYear,
    };

    // ---------------- 1. data ----------------

    private static void Step1Data(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 1. The shipped campaign/calendar.txt (spec 4.2):");
        var s = env.Schedule;
        var check = s.Check(env.Circuits, env.Library);
        Check($"it parses with 0 problems ({s.Problems.Count}{(s.Problems.Count > 0 ? ": " + string.Join(" | ", s.Problems.Take(4)) : "")}) and Check gives 0 ({check.Count}"
              + $"{(check.Count > 0 ? ": " + string.Join(" | ", check.Take(4)) : "")})", !s.IsEmpty && s.Problems.Count == 0 && check.Count == 0);
        var names = new[] { "List Day", "Throwback Tuesday", "Trade Night", "Scouting Night", "Tag Night", "Tournament Day", "Quiet Sunday" };
        var rules = new[] { "newest", "back", "rarity", "house", "circuit", "any", "any" };
        Check($"7 days, Monday first, with 4.2's names and pick rules ({string.Join(", ", s.Days.Select(d => $"{GameCalendar.ShortName(d.Weekday)} {d.Name}/{d.PickRule}"))})",
            s.Days.Count == 7 && s.Days.Select(d => d.Weekday).SequenceEqual(Enumerable.Range(0, 7)) && s.Days.Select(d => d.Name).SequenceEqual(names)
            && s.Days.Select(d => d.PickRule).SequenceEqual(rules) && s.Days.All(d => d.Line.Length > 0 && d.PickReason.Length > 0));
        Check($"rules at 4.2's values: day-time {s.DayTime}, closeup-after {s.CloseUpAfter}, event-duels {s.EventDuels}, first-day-until \"{s.FirstDayUntil}\", pick-off {s.PickOff}, "
              + $"pick-packs {s.PickPacks}, tournament-price {s.TournamentPrice}",
            s.DayTime == 4 && s.CloseUpAfter == 1 && s.EventDuels == 8 && s.FirstDayUntil == "Beginner Circuit" && s.PickOff == 15 && s.PickPacks == 10 && s.TournamentPrice == 150);
        var want = new (string id, string target, int cost, bool day)[]
        {
            ("tag-night", "tagcup:" + TagNight, 2, false), ("tag-cup", "tagcup:*", 2, false), ("library-cup", "library:*", 3, false), ("every-era", "everyera", 0, true),
            ("locals", "locals", 2, false), ("alley-brawl", "bracket:brawl", 2, false), ("midnight-open", "bracket:midnight", 3, false),
            ("invitational", "bracket:invitational", 3, false), ("road-run", "road", 0, true),
        };
        int wantCount = Br("data") ? 8 : 9;
        bool eventsOk = s.Events.Count == wantCount && want.All(w => s.Events.Any(e => e.Id == w.id && e.Target == w.target && e.WholeDay == w.day && (w.day || e.Cost == w.cost)));
        Check($"{wantCount} events with 4.3's costs ({string.Join(", ", s.Events.Select(e => $"{e.Id} {(e.WholeDay ? "day" : e.Cost.ToString())}"))})", eventsOk);
        var night = s.Events.FirstOrDefault(e => e.Id == "tag-night");
        Check($"Tag Night gated to Friday ({(night == null ? "missing" : string.Join(",", night.Days.Select(GameCalendar.ShortName)))}); no other event gated",
            night != null && night.Days.SequenceEqual(new[] { 4 }) && s.Events.Where(e => e.Id != "tag-night").All(e => e.Days.Count == 0));
        var sat = s.ProductToday(5);
        Check($"the product: {sat?.Id ?? "none"} ({sat?.Kind}) {sat?.Limit} a day on Saturday only",
            sat != null && sat.Id == "tournament-pack" && sat.Kind == "tournament" && sat.Limit == 5 && s.Products.Count == 1
            && Enumerable.Range(0, 7).Where(d => d != 5).All(d => s.ProductToday(d) == null));
    }

    // ---------------- 2. grammar ----------------

    private static void Step2Grammar(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 2. The grammar and the checker (spec 4.5): each fixture gives exactly one problem:");
        // The shipped file without its events: no problem of its own; each fixture adds what it needs.
        var baseText = string.Join("\n", env.ScheduleText.Split('\n').Where(l => !l.TrimStart().StartsWith("event:")));
        var tag1 = env.Circuits.TagCups.Count > 1 ? env.Circuits.TagCups[1].Name : TagNight;
        int Problems(string extra, IEnumerable<string>? needed = null)
        {
            var s = CalendarSchedule.Parse(baseText + "\n" + extra + "\n");
            return s.Problems.Count + (needed == null ? s.Check(env.Circuits, env.Library) : s.Check(env.Circuits, env.Library, needed)).Count;
        }
        int clean = Problems("");
        var fixtures = new (string what, string text, IEnumerable<string>? needed)[]
        {
            ("an unknown target kind", "event: x | season:spring | 2", null),
            ("a missing Tag Cup", "event: x | tagcup:No Such Tag Cup | 2", null),
            ("a missing Library cup", "event: x | library:No Such Library Cup | 3", null),
            ("cost 0", "event: x | locals | 0", null),
            ("cost 5", "event: x | locals | 5", null),
            ("cost half", "event: x | locals | half", null),
            ("two events on one target", "event: x | locals | 2\nevent: y | locals | 3", null),
            ("a gate on library:*", "event: x | library:* | 3 | fri", null),
            ("a gate on everyera", "event: x | everyera | day | sat", null),
            ($"a gate on a needed Tag Cup ({tag1})", $"event: x | tagcup:{tag1} | 2 | fri", new[] { tag1 }),
            ("a product without only:", "product: box-night | tournament | Box Night | 2", null),
            ("event-duels 2", "rule: event-duels 2", null),
        };
        var counts = fixtures.Select(f => (f.what, n: Problems(f.text, f.needed))).ToList();
        int want = Br("grammar") ? 2 : 1;
        Check($"the base (the shipped file without its events) gives {clean}; each fixture gives {want}: {string.Join("; ", counts.Select(c => $"{c.what} {c.n}"))}",
            clean == 0 && counts.All(c => c.n == want));
        int ungated = Problems($"event: x | tagcup:{tag1} | 2 | fri", Array.Empty<string>());
        Check($"the same gate on a Tag Cup nothing needs is no problem ({ungated})", ungated == 0);
        var s = env.Schedule;
        var named = s.EventFor("tagcup:" + TagNight)?.Id;
        var star = s.EventFor("tagcup:" + tag1)?.Id;
        var cup = s.EventFor(env.CupId(0))?.Id;
        var none = s.EventFor("circuit:Beginner Circuit");
        Check($"a named target wins over \"*\": {TagNight} -> {named}, {tag1} -> {star}, {env.Library.Cups[0].Name} -> {cup}; an unnamed id -> {(none == null ? "none (a single duel)" : none.Id)}",
            named == "tag-night" && star == "tag-cup" && cup == "library-cup" && none == null && s.EventFor(null) == null);
    }

    // ---------------- 3. count ----------------

    private static void Step3Count(Action<string, bool> Check, Func<string, bool> Br)
    {
        Console.WriteLine("\n 3. What a counted duel is (spec 3.1):");
        var counts = Enum.GetValues<DuelEnd>().Select(e => (e, c: GameCalendar.Counts(e))).ToList();
        bool concededCounts = Br("count");
        Check($"Counts: {string.Join(", ", counts.Select(x => $"{x.e} {x.c}"))} (Natural, TurnCap, YataLock only)",
            counts.All(x => x.c == (x.e is DuelEnd.Natural or DuelEnd.TurnCap or DuelEnd.YataLock || (concededCounts && x.e == DuelEnd.Conceded))));
        var map = new (int reason, DuelEnd want)[] { (0xF0, DuelEnd.YataLock), (0xF1, DuelEnd.Conceded), (0xF2, DuelEnd.TurnCap), (0x00, DuelEnd.Natural), (0x01, DuelEnd.Natural) };
        Check($"Ygo.Engine.Campaign.DuelContext.EndOf: {string.Join(", ", map.Select(m => $"0x{m.reason:X2} {Ygo.Engine.Campaign.DuelContext.EndOf(m.reason)}"))}; the runner's reasons are 0xF0-0xF2 "
              + $"({DuelRunner.ReasonYataLock:X2} {DuelRunner.ReasonConceded:X2} {DuelRunner.ReasonTurnCap:X2})",
            map.All(m => Ygo.Engine.Campaign.DuelContext.EndOf(m.reason) == m.want) && DuelRunner.ReasonYataLock == 0xF0 && DuelRunner.ReasonConceded == 0xF1 && DuelRunner.ReasonTurnCap == 0xF2);
    }

    // ---------------- 4. budget ----------------

    private static void Step4Budget(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 4. The time budget (spec 3.2-3.5):");
        {
            var p = env.Save(CalendarState.NewSaveWeekday);
            var c = env.Cal(p);
            var turns = new List<(int, int)>();
            c.DayStarted += (a, b) => turns.Add((a, b));
            Singles(c, 3);
            bool t3 = c.TurnIfDue();
            int spent3 = c.Spent, left3 = c.TimeLeft;
            Singles(c, 1);
            bool t4 = c.TurnIfDue();
            bool want3 = Br("budget");
            Check($"3 singles don't turn the day (turned {t3}, spent {spent3}, {left3} left); the 4th does (turned {t4}, day {c.Day}, spent {c.Spent}); DayStarted once with "
                  + $"(old, new) ({string.Join(" ", turns)})",
                t3 == want3 && spent3 == 3 && left3 == 1 && t4 && c.Day == 1 && c.Spent == 0 && c.DuelsToday == 0 && turns.SequenceEqual(new[] { (0, 1) }));
        }
        {
            var p = env.Save(CalendarState.NewSaveWeekday, firstDay: true);
            var c = env.Cal(p, () => false);
            var first = c.CloseUpBlocked();
            bool firstRefused = !c.CloseUp();
            p.Calendar.FirstDay = false;
            var zero = c.CloseUpBlocked();
            bool zeroRefused = !c.CloseUp();
            Singles(c, 1);
            var one = c.CloseUpBlocked();
            bool closed = c.CloseUp();
            Check($"Close up: refused on the first day (\"{first}\") and at 0 spent (\"{zero}\"); allowed after 1 ({one ?? "allowed"}, closed {closed}, day {c.Day}, spent {c.Spent})",
                first == "The first day runs through the Beginner Circuit." && firstRefused && zero == "Spend some time first: play a duel." && zeroRefused
                && one == null && closed && c.Day == 1 && c.Spent == 0);
        }
        {
            var p = env.Save(CalendarState.NewSaveWeekday, firstDay: true);
            bool done = false;
            var c = env.Cal(p, () => done);
            int turns = 0;
            c.DayStarted += (_, _) => turns++;
            Singles(c, 6);
            bool held = !c.TurnIfDue() && c.Day == 0 && c.FirstDay && c.Spent == 6;
            done = true;
            bool turned = c.TurnIfDue() && c.Day == 1 && !c.FirstDay && c.Spent == 0;
            bool once = !c.TurnIfDue() && turns == 1;
            var free = env.Save(CalendarState.NewSaveWeekday, firstDay: true);
            bool doneFree = false;
            var cf = env.Cal(free, () => doneFree);
            Singles(cf, 2);
            doneFree = true;
            bool notSpent = !cf.TurnIfDue() && !cf.FirstDay && cf.Day == 0;
            Check($"the first day holds past 4 time until its circuit is cleared (held {held}), then turns at once when spent (turned {turned}, once {once}); "
                  + $"cleared with 2 spent it ends the first day and waits for the time ({notSpent})", held && turned && once && notSpent);
        }
        {
            var p = env.Save(CalendarState.NewSaveWeekday);
            var c = env.Cal(p);
            var rows = new List<string>();
            bool ok = true;
            foreach (var (start, day, wd, wk) in new[] { (2, 0, 2, 0), (2, 4, 6, 0), (2, 5, 0, 1), (2, 12, 0, 2), (4, 0, 4, 0), (4, 2, 6, 0), (4, 3, 0, 1) })
            {
                p.Calendar.StartWeekday = start;
                p.Calendar.Day = day;
                rows.Add($"start {start} day {day}: {GameCalendar.ShortName(c.Weekday)} week {c.Week}");
                ok &= c.Weekday == wd && c.Week == wk;
            }
            Check($"Week and Weekday: {string.Join("; ", rows)}", ok);
        }
        {
            var p = env.Save(CalendarState.OldSaveWeekday);
            var c = env.Cal(p);
            var weekly = new List<string>();
            var after = new List<int>();
            for (int d = 0; d < 4; d++)
            {
                Singles(c, 4);
                weekly.Add($"{GameCalendar.ShortName(c.Weekday)} {c.DuelsThisWeek}");
                c.TurnIfDue();
                after.Add(c.DuelsThisWeek);
            }
            Check($"DuelsWeek counts up through the week ({string.Join(", ", weekly)}) and resets on Monday (after each turn: {string.Join(", ", after)})",
                weekly.SequenceEqual(new[] { "FRI 4", "SAT 8", "SUN 12", "MON 4" }) && after.SequenceEqual(new[] { 4, 8, 0, 4 }));
        }
    }

    // ---------------- 5. events ----------------

    private static void Step5Events(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 5. Events (spec 3.2, 4.3):");
        var p = env.Save(CalendarState.NewSaveWeekday);
        p.Road.Active = new RoadProgress();   // the Road run "in progress" so it holds while counted
        env.Clear(p, env.Circuits.TagCups[1].After);   // the Tag Cup open, as play requires (Circuits.IsTagCupOpen)
        var c = env.Cal(p);
        var tag = env.TagId(1);
        var rows = new List<string>();
        c.Count(DuelEnd.Natural, tag);
        int first = c.Spent;
        c.Count(DuelEnd.Natural, tag);
        int second = c.Spent;
        c.Count(DuelEnd.Natural, CalendarEvents.Locals);
        int other = c.Spent;
        bool counted = c.Count(DuelEnd.Conceded, env.CupId(0));
        int conceded = c.Spent;
        bool started = p.Calendar.Events.ContainsKey(env.CupId(0));
        Check($"a Tag Cup's first counted duel spends 2 ({first}), its next nothing ({second}); Locals spends its own 2 ({other}); a concession inside a Library cup counts "
              + $"({counted}), spends nothing ({conceded}) and starts nothing ({started})",
            first == 2 && second == 2 && other == 4 && !counted && conceded == 4 && !started);
        c.CloseUp();
        c.Count(DuelEnd.Natural, tag);
        int again = c.Spent;
        c.CloseUp();
        c.Count(DuelEnd.Natural, CalendarEvents.Road);
        int whole = c.Spent;
        c.CloseUp();
        Singles(c, 1);
        c.Count(DuelEnd.Natural, CalendarEvents.EveryEra);
        int rest = c.Spent;
        Check($"the cost is spent again on a later day ({again}); \"day\" spends the whole day on a fresh day ({whole}) and the rest of it after 1 spent ({rest})",
            again == 2 && whole == 4 && rest == 4);
        c.CloseUp();
        var spent = new List<int>();
        for (int d = 0; d < 10; d++) { c.Count(DuelEnd.Natural, tag); spent.Add(c.Spent); }
        int wantNinth = Br("events") ? 2 : 3;
        Check($"an event's duels 1-8 spend its cost once, the 9th and 10th spend 1 each (spent after each: {string.Join(",", spent)})",
            spent.Take(8).All(x => x == 2) && spent[8] == wantNinth && spent[9] == wantNinth + 1);
    }

    // ---------------- 6. overflow ----------------

    private static void Step6Overflow(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 6. Overflow and the cost texts (spec 3.2, 3.6):");
        var p = env.Save(CalendarState.NewSaveWeekday);
        var c = env.Cal(p);
        var lib = env.CupId(0);
        Singles(c, 3);
        var before = c.CostText(lib);
        c.Count(DuelEnd.Natural, lib);
        int spent = c.Spent;
        bool holds = !c.TurnIfDue() && c.Holding && c.HoldingName == env.Library.Cups[0].Name;
        var during = c.CostText(lib);
        for (int i = 0; i < 3; i++) c.Count(DuelEnd.Natural, lib);
        bool stillHolds = !c.TurnIfDue() && c.Day == 0;
        // While the cup holds a spent day, a start's cost text says the day waits on it (it doesn't end when the duel is over).
        var cupName = env.Library.Cups[0].Name;
        var waitSingle = c.CostText(null);
        var waitEvent = c.CostText(env.TagId(1));
        string wantSingle = Br("waits") ? "Takes 1: today has 0 left, so the day ends when it's over" : $"Takes 1: today waits on {cupName}";
        Check($"CostText while {cupName} holds a spent day (spent {c.Spent}): a single duel \"{waitSingle}\", a second event \"{waitEvent}\"",
            waitSingle == wantSingle && waitEvent == $"Takes 2: today waits on {cupName}");
        if (Br("overflow")) stillHolds = !stillHolds;
        for (int m = 0; m < env.Library.Cups[0].Matches.Count; m++) p.LibraryWins[env.Library.Key(0, m)] = 1;
        bool turned = c.TurnIfDue();
        Check($"a cost-3 Library cup with 1 left starts (\"{before}\"; spent {spent}); the day waits while it holds ({holds}, \"{c.HoldingName ?? env.Library.Cups[0].Name}\"; "
              + $"after 4 of its duels {stillHolds}); cleared, it turns (turned {turned}); the next day starts at {c.Spent} spent, no event carried ({p.Calendar.Events.Count})",
            before == "Takes 3: today has 1 left, so the day ends when it's over" && spent == 6 && holds && stillHolds && turned && c.Day == 1 && c.Spent == 0
            && p.Calendar.Events.Count == 0);
        var texts = new List<(string what, string got, string want)>
        {
            ("under way", during, "Already under way today"),
            ("a Tag Cup on a fresh day", c.CostText(env.TagId(1)), "Takes 2 of today's 4"),
            ("the whole day, fresh", c.CostText(CalendarEvents.Road), "Takes the whole day"),
        };
        Singles(c, 1);
        texts.Add(("a Tag Cup with 1 spent", c.CostText(env.TagId(1)), "Takes 2 of the 3 left today"));
        texts.Add(("a single duel with 1 spent", c.CostText(null), "Takes 1 of the 3 left today"));
        texts.Add(("the whole day, 1 spent", c.CostText(CalendarEvents.EveryEra), "Takes the rest of today"));
        Singles(c, 2);
        texts.Add(("Locals with 1 left", c.CostText(CalendarEvents.Locals), "Takes 2: today has 1 left, so the day ends when it's over"));
        var fd = env.Save(CalendarState.NewSaveWeekday, firstDay: true);
        texts.Add(("the first day", env.Cal(fd, () => false).CostText(CalendarEvents.Locals), "Free today: the first day runs through the Beginner Circuit"));
        foreach (var (what, got, want) in texts) Check($"CostText, {what}: \"{got}\"", got == want);
    }

    // ---------------- 7. hold ----------------

    private static void Step7Hold(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 7. The hold (spec 3.3-3.4, 3.8):");
        var night = env.TagId(0);
        var cup = env.Circuits.TagCups[0];
        Profile Open()
        {
            var p = env.Save(CalendarState.OldSaveWeekday);
            env.Clear(p, cup.After);
            return p;
        }
        void WinTag(Profile p, int upTo) { for (int m = 0; m <= upTo; m++) p.MatchWins[Circuits.TagKey(0, m)] = 1; }
        {
            var p = Open();
            var c = env.Cal(p);
            bool open = env.Circuits.IsTagCupOpen(0, p);
            Singles(c, 2);
            c.Count(DuelEnd.Natural, night);
            bool held = !c.TurnIfDue() && c.Holding && c.HoldingName == TagNight && c.Spent == 4;
            if (Br("hold")) held = !held;
            var steps = new List<bool>();
            for (int m = 0; m < cup.Matches.Count - 1; m++) { c.Count(DuelEnd.Natural, night); WinTag(p, m); steps.Add(c.TurnIfDue()); }
            c.Count(DuelEnd.Natural, night);
            WinTag(p, cup.Matches.Count - 1);
            bool released = c.TurnIfDue() && c.Day == 1;
            Check($"Tag Night (open {open}) unwon on {GameCalendar.DayName(CalendarState.OldSaveWeekday)} holds past 4 time ({held}); still while matches remain "
                  + $"(turned: {string.Join(",", steps)}); cleared, it releases (turned {released})", open && held && steps.All(t => !t) && released);
        }
        {
            var p = Open();
            var c = env.Cal(p);
            Singles(c, 2);
            var holding = new List<bool>();
            for (int d = 0; d < 8; d++) { c.Count(DuelEnd.Natural, night); holding.Add(c.Holding); }
            bool turned = c.TurnIfDue();
            Check($"8 of its duels release it (holding after each: {string.Join(",", holding.Select(h => h ? 1 : 0))}; turned {turned}, spent then {c.Spent})",
                holding.Take(7).All(h => h) && !holding[7] && turned);
        }
        {
            var p = Open();
            var c = env.Cal(p);
            c.Count(DuelEnd.Natural, night);
            bool holding = c.Holding;
            var prompt = c.CloseUpPrompt();
            bool closed = c.CloseUp();
            Check($"Close up ends a held day (holding {holding}, closed {closed}, day {c.Day}, holding after {c.Holding}; it asks \"{prompt}\")",
                holding && closed && c.Day == 1 && !c.Holding && prompt != null && prompt.Contains(TagNight));
        }
        {
            var p = Open();
            var c = env.Cal(p);
            Singles(c, 2);
            c.Count(DuelEnd.Natural, night);
            WinTag(p, 0);
            bool holding = c.Holding;
            int day = c.Day;
            p.NewGamePlus(env.Circuits);
            int dayAfter = c.Day;
            bool openAfter = env.Circuits.IsTagCupOpen(0, p);
            bool inProgress = CalendarEvents.InProgress(p, env.Circuits, env.Library, night);
            c.AfterNewGamePlus();
            Check($"New Game+ on a held Tag Night Friday: the day stays ({day} -> {dayAfter}); the cup isn't open in the new lap ({!openAfter}) so it stops holding "
                  + $"(InProgress {inProgress}, holding {c.Holding}); the time was spent, so AfterNewGamePlus turns the day (day {c.Day})",
                holding && dayAfter == day && !openAfter && !inProgress && !c.Holding && c.Day == day + 1);
        }
        {
            var p = env.Save(CalendarState.OldSaveWeekday);
            var rows = new List<string>();
            bool ok = true;
            foreach (var (kind, id) in new[] { (Brackets.LocalsKind, CalendarEvents.Locals), (Brackets.BrawlKind, CalendarEvents.Bracket(Brackets.BrawlKind)),
                         (Brackets.MidnightKind, CalendarEvents.Bracket(Brackets.MidnightKind)) })
            {
                p.Bracket = Bracket(kind, knockedOut: false, size: kind == Brackets.MidnightKind ? 16 : 8);
                bool inIt = CalendarEvents.InProgress(p, env.Circuits, env.Library, id);
                p.Bracket = Bracket(kind, knockedOut: true, size: kind == Brackets.MidnightKind ? 16 : 8);
                bool outOf = CalendarEvents.InProgress(p, env.Circuits, env.Library, id);
                bool other = CalendarEvents.InProgress(p, env.Circuits, env.Library, id == CalendarEvents.Locals ? CalendarEvents.Bracket(Brackets.BrawlKind) : CalendarEvents.Locals);
                rows.Add($"{id}: in {inIt}, out {outOf}");
                ok &= inIt && !outOf && !other;
            }
            p.Bracket = null;
            var c = env.Cal(p);
            p.Bracket = Bracket(Brackets.LocalsKind, knockedOut: false);
            c.Count(DuelEnd.Natural, CalendarEvents.Locals);
            bool heldIn = c.Holding;
            p.Bracket = Bracket(Brackets.LocalsKind, knockedOut: true);
            bool heldOut = c.Holding;
            p.Road.Active = new RoadProgress();
            bool roadOn = CalendarEvents.InProgress(p, env.Circuits, env.Library, CalendarEvents.Road);
            p.Road.Active = null;
            bool roadOff = CalendarEvents.InProgress(p, env.Circuits, env.Library, CalendarEvents.Road);
            {
                // AfterDuel's order with the guard (part D): the turn runs only when the result counted. Monday, 2 singles and Locals
                // (spent 4, Locals holds); a conceded knock-out releases the hold but doesn't turn the day; the next counted result does.
                var k = env.Save(0);
                var kc = env.Cal(k);
                bool Result(DuelEnd end, string? ev) { bool counted = kc.Count(end, ev); return counted && kc.TurnIfDue(); }
                k.Bracket = Bracket(Brackets.LocalsKind, knockedOut: false);
                Result(DuelEnd.Natural, null); Result(DuelEnd.Natural, null);
                bool heldLocals = !Result(DuelEnd.Natural, CalendarEvents.Locals) && kc.Holding && kc.Spent == 4;
                k.Bracket = Bracket(Brackets.LocalsKind, knockedOut: true);
                bool turnedOnConcede = Result(DuelEnd.Conceded, CalendarEvents.Locals);
                bool released = !kc.Holding && kc.Day == 0;
                bool turnedNext = Result(DuelEnd.Natural, null) && kc.Day == 1;
                var k2 = env.Save(0);
                var kc2 = env.Cal(k2);
                k2.Bracket = Bracket(Brackets.LocalsKind, knockedOut: false);
                kc2.Count(DuelEnd.Natural, null); kc2.Count(DuelEnd.Natural, null); kc2.Count(DuelEnd.Natural, CalendarEvents.Locals);
                k2.Bracket = Bracket(Brackets.LocalsKind, knockedOut: true);
                bool counted2 = kc2.Count(DuelEnd.Conceded, CalendarEvents.Locals);
                bool closed = !counted2 && kc2.CloseUp() && kc2.Day == 1;
                if (Br("knockout")) turnedOnConcede = !turnedOnConcede;
                Check($"Monday, 2 singles and Locals (held {heldLocals}); a conceded knock-out releases the hold ({released}) but doesn't turn the day (turned {turnedOnConcede}); "
                      + $"the next counted result turns it ({turnedNext}), or Close up does ({closed})", heldLocals && !turnedOnConcede && released && turnedNext && closed);
            }
            Check($"a bracket you're out of doesn't hold ({string.Join("; ", rows)}; a counted Locals holds {heldIn}, knocked out {heldOut}); "
                  + $"a Road run holds while active ({roadOn}), not once finished ({roadOff})", ok && heldIn && !heldOut && roadOn && !roadOff);
        }
    }

    // ---------------- 8. gate ----------------

    private static void Step8Gate(Action<string, bool> Check, Func<string, bool> Br, Env env, int? weekdayArg)
    {
        Console.WriteLine("\n 8. The weekday gate (spec 3.6):");
        var night = env.TagId(0);
        var p = env.Save(CalendarState.NewSaveWeekday);
        var c = env.Cal(p);
        var wed = c.StartBlocked(night);
        c.WeekdayOverride = 3;
        var thu = c.StartBlocked(night);
        c.WeekdayOverride = 4;
        var fri = c.StartBlocked(night);
        c.WeekdayOverride = null;
        string wantWed = Br("gate") ? null! : "Fridays · in 2 days";
        Check($"Tag Night: Wednesday \"{wed ?? "open"}\", Thursday \"{thu ?? "open"}\", Friday {(fri == null ? "open" : "\"" + fri + "\"")}",
            wed == wantWed && thu == "Fridays · tomorrow" && fri == null);
        bool unwon = CalendarEvents.TagUnwon(p, env.Circuits, 0, 0);
        var asUnwon = CalendarEvents.ForTag(env.Circuits, 0, unwon);
        p.MatchWins[Circuits.TagKey(0, 0)] = 1;
        bool wonNow = CalendarEvents.TagUnwon(p, env.Circuits, 0, 0);
        var asWon = CalendarEvents.ForTag(env.Circuits, 0, wonNow);
        Check($"a won match is a single duel, never gated: before the win ForTag gives {asUnwon ?? "null"}, after it {asWon ?? "null (a single duel: no event, no gate)"}",
            unwon && asUnwon == night && !wonNow && asWon == null);
        if (weekdayArg is int w)
        {
            c.WeekdayOverride = w;
            int ahead = (4 - w + 7) % 7;
            string? want = w == 4 ? null : $"Fridays · {(ahead == 1 ? "tomorrow" : $"in {ahead} days")}";
            var got = c.StartBlocked(night);
            Check($"--weekday {GameCalendar.ShortName(w)}: the calendar reads {GameCalendar.DayName(c.Weekday)} (day {c.Day}, never saved: the save says start {p.Calendar.StartWeekday}) "
                  + $"and Tag Night is {(got == null ? "open" : "\"" + got + "\"")}", c.Weekday == w && got == want && p.Calendar.StartWeekday == CalendarState.NewSaveWeekday);
            c.WeekdayOverride = null;
        }
        var ungated = new[] { env.TagId(1), env.CupId(0), CalendarEvents.EveryEra, CalendarEvents.Locals, CalendarEvents.Bracket(Brackets.BrawlKind),
            CalendarEvents.Bracket(Brackets.MidnightKind), CalendarEvents.Bracket(Brackets.InvitationalKind), CalendarEvents.Road, "circuit:Beginner Circuit" };
        var blocked = new List<string>();
        for (int d = 0; d < 7; d++)
        {
            c.WeekdayOverride = d;
            foreach (var id in ungated) if (c.StartBlocked(id) is string why) blocked.Add($"{id} on {GameCalendar.ShortName(d)}: {why}");
        }
        c.WeekdayOverride = null;
        Check($"ungated events are never blocked ({ungated.Length} ids x 7 days){(blocked.Count > 0 ? ": " + string.Join("; ", blocked.Take(4)) : "")}", blocked.Count == 0);
    }

    // ---------------- 9. pick ----------------

    private static ShopShelves RealShelves(Env env, Profile p, IReadOnlyList<PackSet> house, IReadOnlyList<PackSet> imports) =>
        ShopShelves.Build(p, env.Circuits, env.Catalog, FeaturedShelves.Load(Path.Combine(env.CampaignDir, FeaturedShelves.FileName)), house, imports);

    internal static List<PackSet> HousePacks(Env env, Profile p)
    {
        var list = new List<PackSet>();
        foreach (var name in new[] { "mitsurugi", "goat-control" })
        {
            var file = Path.Combine(env.Root, "decks", "history", name + ".ydk");
            if (!File.Exists(file)) continue;
            var recipe = Deck.LoadYdk(file);
            list.Add(SelectionPacks.Build(name, "SP-" + name, recipe.Main.Concat(recipe.Extra).Select(x => Banlist.BaseCode(x, env.Cards)), p, env.Circuits.ShopYear(p),
                env.Printings, env.Cards));
        }
        return list;
    }

    private static void Step9Pick(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 9. Gus's Pick (spec 4.4, 5.1):");
        var imports = ImportShelf.Load(Path.Combine(env.CampaignDir, "ocg-imports.txt"), env.Cards).Packs;
        var p = env.Save(0, salt: 0xB1C);
        env.Clear(p);   // the post-game: every set on sale
        var house = HousePacks(env, p);
        var shelves = RealShelves(env, p, house, imports);
        var c = env.Cal(p);
        string code0 = GusPick.Choose(c, shelves);
        var reloads = new List<string>();
        var q = p;
        for (int i = 0; i < 50; i++)
        {
            q = env.Reload(q);
            var cq = env.Cal(q);
            bool wrote = GusPick.EnsureToday(cq, () => RealShelves(env, q, house, imports));
            reloads.Add(wrote ? "rechosen" : q.Calendar.Picks.TryGetValue(q.Calendar.Day, out var k) ? k : "none");
        }
        var visits = new List<string>();
        for (int v = 0; v < 10; v++)
        {
            Arrivals.Visit(p, env.Circuits.ShopYear(p));
            var again = RealShelves(env, p, house, imports);
            p.Calendar.Picks.Remove(p.Calendar.Day);
            visits.Add(GusPick.Choose(c, again));
        }
        if (Br("pick")) visits[0] = "(the broken expectation: another set)";
        Check($"Choose gives {code0} ({shelves.OnSale.Count} on sale); the same on 50 reloads ({reloads.Distinct().Count()} distinct: {string.Join(",", reloads.Distinct())}) and after "
              + $"10 shop visits ({string.Join(",", visits.Distinct())})", code0 != "-" && reloads.All(r => r == code0) && visits.All(v => v == code0));

        // 8 weeks: no set twice in a week; never an import or a set not on sale.
        var w = env.Save(0, salt: 0x8EE);
        env.Clear(w);
        var wShelves = RealShelves(env, w, HousePacks(env, w), imports);
        var wc = env.Cal(w);
        wc.DayStarted += (_, _) => GusPick.Choose(wc, wShelves);
        GusPick.Choose(wc, wShelves);
        var byWeek = new Dictionary<int, List<string>>();
        var bad = new List<string>();
        for (int d = 0; d < 56; d++)
        {
            var code = w.Calendar.Picks[wc.Day];
            if (!byWeek.TryGetValue(wc.Week, out var list)) byWeek[wc.Week] = list = new List<string>();
            list.Add(code);
            var set = wShelves.OnSale.FirstOrDefault(s => s.Info.Code == code);
            if (code == "-" || set == null || ImportShelf.IsImport(set)) bad.Add($"day {wc.Day}: {code}");
            Singles(wc, 1);
            wc.CloseUp();
        }
        var twice = byWeek.Where(kv => kv.Value.Count != kv.Value.Distinct().Count()).Select(kv => $"week {kv.Key}: {string.Join(",", kv.Value)}").ToList();
        Check($"8 weeks of Picks: no set twice in a week ({byWeek.Count} weeks{(twice.Count > 0 ? "; twice: " + string.Join(" | ", twice) : "")}); each on sale, never an import"
              + $"{(bad.Count > 0 ? "; bad: " + string.Join(", ", bad.Take(4)) : "")} (week 1: {string.Join(", ", byWeek.Values.Skip(1).FirstOrDefault() ?? new List<string>())})",
            twice.Count == 0 && bad.Count == 0 && byWeek.Count >= 8);

        // The rules and fallbacks on a fixture shelf.
        var real = env.Catalog.Sets.Where(s => !PackCatalog.IsRaritySet(s) && s.CardCount > 0).ToList();
        var rare = env.Catalog.Sets.First(PackCatalog.IsRaritySet);
        PackSet Fx(PackSet from, string code, string date) =>
            new PackSet { Info = new SetInfo { Code = code, Name = "Fixture " + code, Date = date, CardCount = from.Info.CardCount }, Pool = from.Pool, Price = 150, Sink = from.Sink };
        var a = Fx(real[0], "FXA", "2002-03");
        var b = Fx(real[1], "FXB", "2004-05");
        var cc = Fx(real[2], "FXC", "2006-07");
        var d6 = Fx(rare, "FXD", "2006-09");
        var e = Fx(real[3], "FXE", "2010-01");
        var h = house.Count > 0 ? house[0] : At(real[4], 200, "SP-fixture");
        var imp = imports.Count > 0 ? imports[0] : At(real[5], 300, ImportShelf.Prefix + "FX");
        var fx = new ShopShelves
        {
            Featured = new List<ShelfRow> { new ShelfRow { Section = ShelfSection.Featured, Set = b }, new ShelfRow { Section = ShelfSection.Featured, Set = e, Locked = true } },
            House = new List<ShelfRow> { new ShelfRow { Section = ShelfSection.House, Set = h } },
            Imports = new List<ShelfRow> { new ShelfRow { Section = ShelfSection.Imports, Set = imp } },
            Back = new List<ShelfRow> { new ShelfRow { Section = ShelfSection.BackCatalog, Set = cc }, new ShelfRow { Section = ShelfSection.BackCatalog, Set = d6 },
                new ShelfRow { Section = ShelfSection.BackCatalog, Set = a } },
            OnSale = new List<PackSet> { b, h, imp, cc, d6, a },
        };
        string Codes(IEnumerable<PackSet> sets) => string.Join(",", sets.Select(s => s.Info.Code).OrderBy(x => x, StringComparer.Ordinal));
        var wantRules = new (string rule, string want)[]
        {
            ("newest", "FXC,FXD"), ("back", "FXA,FXB"), ("rarity", "FXD"), ("house", h.Info.Code), ("circuit", "FXB"), ("any", "FXA,FXB,FXC"),
        };
        var gotRules = wantRules.Select(r => (r.rule, r.want, got: Codes(GusPick.Candidates(r.rule, fx)))).ToList();
        Check($"each rule's candidates on a fixture shelf (a 2002, 2004, 2006 set, a 2006 rarity set, a house pack, an import, a locked featured 2010 set): "
              + string.Join("; ", gotRules.Select(r => $"{r.rule} {r.got}")), gotRules.All(r => r.got == r.want));
        var f = env.Save(0, salt: 0xF1);
        var fc = env.Cal(f);
        f.Calendar.Day = 3;    // Thursday (house), the house pack already this week's Tuesday Pick
        f.Calendar.Picks[1] = h.Info.Code;
        var thu = GusPick.Choose(fc, fx);
        f.Calendar.Day = 6;    // Sunday (any), every "any" set already picked this week
        f.Calendar.Picks.Clear();
        f.Calendar.Picks[0] = "FXA"; f.Calendar.Picks[2] = "FXB"; f.Calendar.Picks[4] = "FXC";
        var sun = GusPick.Choose(fc, fx);
        f.Calendar.Day = 0;
        f.Calendar.Picks.Clear();
        var mon = GusPick.Choose(fc, fx);
        Check($"fallbacks: Thursday's house pack already picked -> {thu} (\"any\" minus the week's); Sunday with every \"any\" set picked -> {sun} (\"any\" again); "
              + $"Monday -> {mon} (newest)", "FXA,FXB,FXC".Split(',').Contains(thu) && "FXA,FXB,FXC".Split(',').Contains(sun) && "FXC,FXD".Split(',').Contains(mon));
        // Shown: the saved code's set when on sale here and not an import.
        f.Calendar.Picks[0] = h.Info.Code;
        var shownHouse = GusPick.Today(fc, fx);
        var noHouse = new ShopShelves { OnSale = fx.OnSale.Where(s => s != h).ToList() };
        var wonHouse = GusPick.Today(fc, noHouse);
        f.Calendar.Picks[0] = imp.Info.Code;
        var shownImport = GusPick.Today(fc, fx);
        Check($"a house-pack Pick shows while on sale ({shownHouse?.Info.Code ?? "hidden"}) and is hidden once won (its deck beaten: {wonHouse?.Info.Code ?? "hidden"}); an import is never shown "
              + $"({shownImport?.Info.Code ?? "hidden"})", shownHouse == h && wonHouse == null && shownImport == null);
        // New Game+ rewinds the shop year: today's saved Pick from the post-game shelves is hidden.
        var n = env.Save(0, salt: 0x9A);
        env.Clear(n);
        var nShelves = RealShelves(env, n, Array.Empty<PackSet>(), Array.Empty<PackSet>());
        var newest = nShelves.OnSale.Where(s => !SelectionPacks.IsHousePack(s)).OrderByDescending(s => s.Info.Date, StringComparer.Ordinal).First();
        n.Calendar.Picks[n.Calendar.Day] = newest.Info.Code;
        var nc = env.Cal(n);
        var before = GusPick.Today(nc, nShelves);
        int yearBefore = env.Circuits.ShopYear(n);
        n.NewGamePlus(env.Circuits);
        var after = GusPick.Today(nc, RealShelves(env, n, Array.Empty<PackSet>(), Array.Empty<PackSet>()));
        Check($"a Pick of {newest.Info.Code} ({newest.Year}) shows at shop year {yearBefore} ({before?.Info.Code ?? "hidden"}) and is hidden after New Game+ rewinds it to "
              + $"{env.Circuits.ShopYear(n)} ({after?.Info.Code ?? "hidden"}); the saved line stays ({n.Calendar.Picks[n.Calendar.Day]})",
            before == newest && after == null && n.Calendar.Picks[n.Calendar.Day] == newest.Info.Code);
    }

    // ---------------- 10. quote ----------------

    private static void Step10Quote(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 10. The quote (spec 5.1):");
        var baseSet = env.Catalog.Sets.First(s => !PackCatalog.IsRaritySet(s) && s.CardCount > 0);
        var table = new (int price, int pick)[] { (150, 130), (200, 170), (300, 255), (450, 385), (600, 510), (750, 640), (1250, 1065), (1500, 1275), (2100, 1785) };
        var p = env.Save(CalendarState.NewSaveWeekday);
        var c = env.Cal(p);
        var rows = new List<string>();
        bool ok = true;
        int discounted = Br("quote") ? 11 : 10;
        foreach (var (price, pick) in table)
        {
            var s = At(baseSet, price);
            var q = GusPick.Quote(c, s, s, 12);
            rows.Add($"{price}->{q[0]}");
            ok &= q.Take(discounted).All(x => x == pick) && q.Skip(discounted).All(x => x == price);
        }
        Check($"5.1's table, 12 packs each: 10 at Gus's price, then full ({string.Join(", ", rows)})", ok);
        var s150 = At(baseSet, 150);
        var other = At(env.Catalog.Sets.First(s => s != baseSet && !PackCatalog.IsRaritySet(s)), 150);
        var ns = Enumerable.Range(1, 12).Select(n => GusPick.Quote(c, s150, s150, n).Sum()).ToList();
        var wantNs = Enumerable.Range(1, 12).Select(n => Math.Min(n, 10) * 130 + Math.Max(0, n - 10) * 150).ToList();
        Check($"a 150 Pick's quote for 1-12 packs ({string.Join(",", ns)}); another set is never discounted ({GusPick.Quote(c, other, s150, 3).Sum()}); no calendar, no discount "
              + $"({GusPick.Quote(null, s150, s150, 1)[0]})", ns.SequenceEqual(wantNs) && GusPick.Quote(c, other, s150, 3).Sum() == 450 && GusPick.Quote(null, s150, s150, 1)[0] == 150);

        // No ceiling: ten 2,100 packs at 1,785 under packs.pick.
        var big = At(baseSet, 2100);
        p.Earn(Ledger.Debug, 100000);
        int pick0 = p.DpSpent.GetValueOrDefault(Ledger.PickPacks), dp0 = p.Dp;
        bool bought = true;
        for (int i = 0; i < 10; i++) bought &= GusPick.Buy(p, c, big, big, GusPick.Quote(c, big, big, 1));
        int pickSpent = p.DpSpent.GetValueOrDefault(Ledger.PickPacks) - pick0, saved = 10 * 2100 - (dp0 - p.Dp);
        var next = GusPick.Quote(c, big, big, 1)[0];
        bool stale = !GusPick.Buy(p, c, big, big, new[] { 1785 });
        Check($"no ceiling: ten 2,100 packs one at a time ({bought}) spend {pickSpent:N0} under {Ledger.PickPacks}, saving {saved:N0}; the 11th quotes {next:N0}; a stale quote is refused ({stale})",
            bought && pickSpent == 17850 && saved == 3150 && next == 2100 && stale);

        // Mixed "Buy 5" across the 10th, after a reload.
        Singles(c, 1);
        c.CloseUp();
        for (int i = 0; i < 7; i++) GusPick.Buy(p, c, s150, s150, GusPick.Quote(c, s150, s150, 1));
        var reloaded = env.Reload(p);
        var rc = env.Cal(reloaded);
        int boughtAfter = GusPick.BoughtToday(rc);
        var five = GusPick.Quote(rc, s150, s150, 5);
        int pickBefore = reloaded.DpSpent.GetValueOrDefault(Ledger.PickPacks), packsBefore = reloaded.DpSpent.GetValueOrDefault(s150.Sink);
        bool mixed = GusPick.Buy(reloaded, rc, s150, s150, five);
        int pickDelta = reloaded.DpSpent.GetValueOrDefault(Ledger.PickPacks) - pickBefore, packsDelta = reloaded.DpSpent.GetValueOrDefault(s150.Sink) - packsBefore;
        Check($"after 7 bought and a reload, {boughtAfter} counted; \"Buy 5\" quotes {string.Join("+", five)} = {five.Sum()} and pays {pickDelta} under {Ledger.PickPacks}, {packsDelta} under "
              + $"{s150.Sink} ({mixed}); then {GusPick.BoughtToday(rc)} counted, {GusPick.LeftToday(rc)} left",
            boughtAfter == 7 && five.SequenceEqual(new[] { 130, 130, 130, 150, 150 }) && mixed && pickDelta == 390 && packsDelta == 300 && GusPick.BoughtToday(rc) == 10
            && GusPick.LeftToday(rc) == 0);
        int box = ShopPrices.Box(big), twinBox = ShopPrices.Box(At(baseSet, 2100, "TWIN"));
        Check($"boxes at full: the Pick's box {box:N0} = a non-Pick twin's {twinBox:N0}; no PackSet.Price changed (2,100 set {big.Price}, 150 set {s150.Price}, the catalog's {baseSet.Info.Code} "
              + $"unchanged)", box == twinBox && big.Price == 2100 && s150.Price == 150 && env.Catalog.Find(baseSet.Info.Code)!.Price == baseSet.Price);
    }

    // ---------------- 11. open ----------------

    private static void Step11Open(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 11. Opening at the price paid (spec 5.1, Profile.OpenPack):");
        var set = env.Catalog.Sets.First(s => !PackCatalog.IsRaritySet(s) && s.Price >= 150 && s.CardCount >= 30);
        int price = Pricing.Round5(set.Price * 0.85);
        int sumOk = 0, tried = 0;
        var sums = new List<int>();
        for (int seed = 0; seed < 20; seed++)
        {
            var p = new Profile();
            p.Collection.Salt = (uint)seed + 1;
            var got = p.OpenPack(set, new Random(seed), price, out var refund);
            if (got.Any(g => !g.added.Kept)) continue;
            tried++;
            int paid = p.Collection.All.Sum(x => x.Paid);
            sums.Add(paid);
            if (paid == (Br("open") ? set.Price : price)) sumOk++;
        }
        Check($"{set.Info.Code} at {price} (shelf {set.Price}): each pack's copies' Paid sum to the price paid ({sumOk} of {tried} packs; sums {string.Join(",", sums.Distinct())})",
            tried >= 15 && sumOk == tried);
        var full = new Profile();
        full.Collection.Salt = 7;
        foreach (var code in set.Pool.Values.SelectMany(x => x).Distinct())
            foreach (var r in set.Pool.Where(kv => kv.Value.Contains(code)).Select(kv => kv.Key))
                full.Collection.Add(code, r, Collection.DeckCopies, CopySource.Starter, 0);
        int maxRefund = 0, capped = 0;
        bool within = true;
        for (int i = 0; i < 30; i++)
        {
            var got = full.OpenPack(set, new Random(100 + i), price, out var refund);
            int sold = got.Sum(g => g.added.Dp);
            within &= refund <= price / 2 && refund == Math.Min(sold, price / 2);
            maxRefund = Math.Max(maxRefund, refund);
            if (refund == price / 2) capped++;
        }
        Check($"into a full collection: every refund is min(sold, {price / 2}) and at most price / 2 (max {maxRefund}, {capped} of 30 at the cap)", within);
        Profile Twin() { var t = new Profile(); t.Collection.Salt = 42; return t; }
        var t1 = Twin();
        var t2 = Twin();
        var g1 = t1.OpenPack(set, new Random(9), out var r1);
        var g2 = t2.OpenPack(set, new Random(9), set.Price, out var r2);
        string Sig(Profile t) => string.Join("|", t.Collection.All.OrderBy(x => x.Id).Select(x => $"{x.Code}.{x.Rarity}.{x.Paid}.{x.Grade}"));
        Check($"the old overload is OpenPack at set.Price: the same {g1.Count} pulls, copies and Paid ({t1.Collection.All.Sum(x => x.Paid)} = {set.Price}), refund {r1} = {r2}, DP equal",
            Sig(t1) == Sig(t2) && r1 == r2 && t1.Dp == t2.Dp && g1.Select(x => x.pull.Code).SequenceEqual(g2.Select(x => x.pull.Code)));
    }

    // ---------------- 12. tournament ----------------

    /// <summary>The card data the game itself loads (StreamingAssets cards.bin through CardPack), as the Tournament shelf sees it.</summary>
    internal static CardPack GameCards(string root) => CardPack.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "cards.bin"));

    private static void Step12Tournament(Action<string, bool> Check, Func<string, bool> Br, Env env, bool print)
    {
        Console.WriteLine("\n 12. The Tournament Pack (spec 5.2):");
        var gameCards = GameCards(env.Root);
        var shelf = new TournamentShelf(env.Printings, gameCards, env.Schedule.TournamentPrice);
        var accepted = env.Printings.Sets.Values.Where(PrizePacks.IsTournamentSet).ToList();
        var catalogCodes = new HashSet<string>(env.Catalog.Sets.Select(s => s.Info.Code));
        int Commons(PackSet s) => new[] { Rarity.Common, Rarity.ShortPrint }.SelectMany(r => s.Pool.TryGetValue(r, out var l) ? l : new List<uint>()).Distinct().Count();
        var badKeep = shelf.Sets.Where(s => Commons(s) < PackCatalog.CommonFloor || PackCatalog.IsRaritySet(s) || !s.Pool.Keys.Any(r => r > Rarity.ShortPrint)).Select(s => s.Info.Code).ToList();
        var badName = shelf.Sets.Where(s => s.Info.Name.Contains("(POR)") || !env.Printings.Sets.TryGetValue(s.Info.Code, out var t) || t.Name != s.Info.Name
                                            || !PrizePacks.IsTournamentSet(new SetInfo { Name = s.Info.Name })).Select(s => s.Info.Code).ToList();
        Check($"kept {shelf.Sets.Count} of the {accepted.Count} sets IsTournamentSet accepts in the loaded data ({gameCards.Count} cards); each has 5+ Commons/Short Prints, a card above "
              + $"Common and isn't a rarity set{(badKeep.Count > 0 ? ": not " + string.Join(",", badKeep) : "")}; each keeps its own English name, never a \"(POR)\" one"
              + $"{(badName.Count > 0 ? ": not " + string.Join(",", badName) : "")}; none is in the catalog ({shelf.Sets.Count(s => catalogCodes.Contains(s.Info.Code))})",
            shelf.Sets.Count >= 40 && badKeep.Count == 0 && badName.Count == 0 && !shelf.Sets.Any(s => catalogCodes.Contains(s.Info.Code)));
        // Only printings under an accepted name: every pool card has a printing in the set whose name IsTournamentSet accepts.
        var foreign = new List<string>();
        foreach (var s in shelf.Sets)
            foreach (var code in s.Pool.Values.SelectMany(x => x).Distinct())
            {
                var info = gameCards.Get(code);
                if (!env.Printings.Of(code, info?.Alias ?? 0).Any(pr => PrintingIndex.SetPrefix(pr.SetCode) == s.Info.Code && PrizePacks.IsTournamentSet(new SetInfo { Name = pr.SetName })))
                    foreign.Add($"{s.Info.Code}:{code}");
            }
        Check($"every pool card comes from a printing under an accepted name{(foreign.Count > 0 ? ": not " + string.Join(", ", foreign.Take(6)) + $" ({foreign.Count})" : "")}", foreign.Count == 0);
        int Price(int year) => 50 * (int)Math.Ceiling(1.5 * ShopPrices.BoosterByYear.First(b => year <= b.upTo).price / 50.0);
        var byDate = shelf.Sets.OrderBy(s => s.Info.Date, StringComparer.Ordinal).ThenBy(s => s.Info.Code, StringComparer.Ordinal).ToList();
        var eras = env.Circuits.All.Select(x => x.Era).Distinct().OrderBy(x => x).ToList();
        var years = Enumerable.Range(eras.First(), eras.Last() - eras.First() + 1).ToList();
        var wrong = new List<string>();
        foreach (var y in years)
        {
            var got = shelf.For(y);
            var dated = byDate.Where(s => string.CompareOrdinal(s.Info.Date.Substring(0, 7), $"{y}-12") <= 0).ToList();
            var want = dated.Count > 0 ? dated[^1] : byDate.FirstOrDefault();
            if (got == null || got != want) wrong.Add($"{y}: {got?.Info.Code ?? "none"} (want {want?.Info.Code ?? "none"})");
            else if (got.Price != Price(int.Parse(got.Year)) || TournamentShelf.Price(got, 150) != got.Price) wrong.Add($"{y}: {got.Info.Code} price {got.Price} (want {Price(int.Parse(got.Year))})");
        }
        var tu = shelf.For(2014);
        Check($"For(year) for every shop year {years.First()}-{years.Last()} is the latest set dated by {{year}}-12 (else the earliest), priced 1.5x a booster of the SET's year"
              + $"{(wrong.Count > 0 ? ": " + string.Join("; ", wrong.Take(5)) : "")}; 2014 sells {tu?.Info.Code} ({tu?.Info.Date}) at {tu?.Price}",
            wrong.Count == 0 && tu != null && tu.Info.Code == "TU08" && tu.Price == 300);
        var prices = shelf.Sets.Select(s => s.Price).Distinct().OrderBy(x => x).ToList();
        Check($"tournament prices by the set's year: {string.Join(", ", prices)} (spec 5.2: 250 to 2008, 300 to 2013, 450 to 2018, 700 to 2022, 900 later)",
            shelf.Sets.All(s => s.Price == Price(int.Parse(s.Year))) && prices.All(x => new[] { 250, 300, 450, 700, 900 }.Contains(x)) && shelf.Sets.All(s => s.Sink == Ledger.TournamentPacks));

        // 5 a Saturday, 0 other days, after a reload too.
        var product = env.Schedule.ProductToday(5)!;
        var p = env.Save(5);
        p.Earn(Ledger.Debug, 100000);
        var c = env.Cal(p);
        var set = shelf.For(2026)!;
        int left0 = shelf.Left(c, product);
        var buys = Enumerable.Range(0, 6).Select(_ => shelf.Buy(p, c, product, set)).ToList();
        var q = env.Reload(p);
        var qc = env.Cal(q);
        int leftReload = shelf.Left(qc, product);
        bool again = shelf.Buy(q, qc, product, set);
        int spent = q.DpSpent.GetValueOrDefault(Ledger.TournamentPacks);
        int wantLimit = Br("tournament") ? 4 : 5;
        Check($"Saturday: {left0} left, buys {string.Join(",", buys.Select(b => b ? 1 : 0))} (the 6th refused); after a reload {leftReload} left and a buy refused ({!again}); "
              + $"{spent:N0} spent under {Ledger.TournamentPacks}", left0 == wantLimit && buys.Take(5).All(b => b) && !buys[5] && leftReload == 0 && !again && spent == 5 * set.Price);
        var others = new List<string>();
        for (int d = 0; d < 7; d++)
        {
            if (d == 5) continue;
            var o = env.Save(d);
            o.Earn(Ledger.Debug, 10000);
            var oc = env.Cal(o);
            if (shelf.Left(oc, product) != 0 || shelf.Buy(o, oc, product, set)) others.Add(GameCalendar.ShortName(d));
            oc.WeekdayOverride = 5;
            if (shelf.Left(oc, product) != 5) others.Add(GameCalendar.ShortName(d) + " as SAT");
        }
        Check($"none on the other six days{(others.Count > 0 ? ": sold on " + string.Join(", ", others) : "")} (and WeekdayOverride Saturday sells 5)", others.Count == 0);
        if (print)
        {
            Console.WriteLine();
            int problems = CalendarProbe.PrintShelf(shelf, gameCards, years);
            Check($"--tournament: every kept set and the set for each shop year printed; {problems} problem(s) (a year with no set, a \"(POR)\" name)", problems == 0);
        }
    }

    // ---------------- 13. save ----------------

    private static void Step13Save(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 13. The save (spec 6.1):");
        var p = new Profile();
        p.Collection.Salt = 0x5A5E;
        var s = p.Calendar = new CalendarState
        {
            Started = true, Day = 9, StartWeekday = 4, Spent = 3, DuelsToday = 3, DuelsWeek = 11, FirstDay = false, SeenDay = 8,
        };
        s.Events["tagcup:" + TagNight] = new CalendarEventDay { Day = 9, Duels = 2 };
        s.Events["locals"] = new CalendarEventDay { Day = 8, Duels = 1 };
        s.Picks[2] = "OLD"; s.Picks[3] = "AAA"; s.Picks[7] = "-"; s.Picks[9] = "BBB"; s.Picks[10] = "FUT";
        s.Bought["pick"] = new CalendarBought { Day = 9, Count = 4 };
        s.Bought["product:tournament-pack"] = new CalendarBought { Day = 9, Count = 2 };
        s.Bought["product:old"] = new CalendarBought { Day = 8, Count = 1 };
        var path = Path.Combine(env.Scratch, "calendar-save.txt");
        p.Save(path, backup: false);
        var lines = File.ReadAllLines(path).Where(l => l.StartsWith(CalendarState.Prefix)).OrderBy(l => l, StringComparer.Ordinal).ToList();
        var want = new[]
        {
            "calendar 9 4 3 3 11 0", "calendarseen 8", "calendarevent 9 2 tagcup:" + TagNight, "calendarpick 3 AAA", "calendarpick 7 -", "calendarpick 9 BBB",
            "calendarbought 9 4 pick", "calendarbought 9 2 product:tournament-pack",
        }.OrderBy(l => l, StringComparer.Ordinal).ToList();
        Check($"the 6.1 lines written: only today's calendarevent/calendarbought and this week's calendarpick ({lines.Count} lines: {string.Join(" | ", lines)})", lines.SequenceEqual(want));
        var back = Profile.Load(path)!.Calendar;
        bool same = back.Started && back.Day == 9 && back.StartWeekday == 4 && back.Spent == 3 && back.DuelsToday == 3 && back.DuelsWeek == 11 && !back.FirstDay && back.SeenDay == 8
                    && back.Events.Count == 1 && back.Events["tagcup:" + TagNight].Duels == 2 && string.Join(",", back.Picks.Select(x => $"{x.Key}:{x.Value}")) == "3:AAA,7:-,9:BBB"
                    && back.Bought.Count == 2 && back.Bought["pick"].Count == 4 && back.Bought["product:tournament-pack"].Count == 2;
        Check($"every line round-trips (day {back.Day}, start {back.StartWeekday}, spent {back.Spent}, duels {back.DuelsToday}/{back.DuelsWeek}, seen {back.SeenDay}, {back.Events.Count} event, "
              + $"{back.Picks.Count} picks, {back.Bought.Count} purchases)", same);
        {
            // A hand-edited or corrupt day: over CalendarState.MaxDay the clock line is skipped (an old save's state); at MaxDay it still works.
            var dayPath = Path.Combine(env.Scratch, "maxday.txt");
            var withLine = new Profile();
            withLine.Calendar = new CalendarState { Started = true, Day = 1, StartWeekday = 6 };
            withLine.Save(dayPath, backup: false);
            var text = File.ReadAllText(dayPath);
            string? Load(string line, out Profile? loaded)
            {
                loaded = null;
                File.WriteAllText(dayPath, text.Replace("calendar 1 6 0 0 0 0", line));
                try { loaded = Profile.Load(dayPath); return null; } catch (Exception ex) { return ex.GetType().Name; }
            }
            var threwHuge = Load("calendar 2147483647 6 0 0 0 0", out var huge);
            bool hugeOld = huge != null && !huge.Calendar.Started && huge.Calendar.Day == 0;
            var threwMax = Load($"calendar {CalendarState.MaxDay} 6 0 0 0 0", out var max);
            var mc = max == null ? null : env.Cal(max);
            bool maxOk = mc != null && max!.Calendar.Started && max.Calendar.Day == CalendarState.MaxDay && mc.Weekday >= 0 && mc.Weekday <= 6
                         && mc.Week == (CalendarState.MaxDay + 6) / 7 && mc.Week > 0;
            if (Br("maxday")) hugeOld = !hugeOld;
            Check($"a calendar line at day 2,147,483,647 loads ({threwHuge ?? "no throw"}) as an old save does (started {huge?.Calendar.Started}, day {huge?.Calendar.Day}); "
                  + $"at MaxDay {CalendarState.MaxDay:N0} it loads ({threwMax ?? "no throw"}) with a legal {(mc == null ? "-" : GameCalendar.DayName(mc.Weekday))}, week {mc?.Week:N0}",
                threwHuge == null && hugeOld && threwMax == null && maxOk && text.Contains("calendar 1 6 0 0 0 0"));
        }
        var plain = new Profile();
        var p1 = Path.Combine(env.Scratch, "plain-1.txt");
        var p2 = Path.Combine(env.Scratch, "plain-2.txt");
        plain.Save(p1, backup: false);
        var reread = Profile.Load(p1)!;
        reread.Save(p2, backup: false);
        int written = File.ReadAllLines(p1).Count(l => l.StartsWith(CalendarState.Prefix)) + (Br("save") ? 1 : 0);
        Check($"a default state writes nothing ({written} calendar lines; IsDefault {new CalendarState().IsDefault}) and a new Profile() save re-saves byte-identical "
              + $"({File.ReadAllText(p1) == File.ReadAllText(p2)}); it loads not started ({!reread.Calendar.Started})",
            written == 0 && new CalendarState().IsDefault && File.ReadAllText(p1) == File.ReadAllText(p2) && !reread.Calendar.Started);
        var old = CalendarState.OldSave();
        var oldP = new Profile { Calendar = old };
        var oc = env.Cal(oldP);
        var fresh = Profile.New(env.Starter, env.Cards, env.Printings);
        var nc = env.Cal(fresh);
        var freshPath = Path.Combine(env.Scratch, "new.txt");
        fresh.Save(freshPath, backup: false);
        var freshLine = File.ReadAllLines(freshPath).FirstOrDefault(l => l.StartsWith(CalendarState.Prefix + " ")) ?? "none";
        Check($"an old save -> {GameCalendar.DayName(oc.Weekday)} day {old.Day}, first day {old.FirstDay}, SeenDay {old.SeenDay}; Profile.New -> {GameCalendar.DayName(nc.Weekday)} day "
              + $"{fresh.Calendar.Day}, first day {fresh.Calendar.FirstDay}, SeenDay {fresh.Calendar.SeenDay}, written \"{freshLine}\"",
            old.Started && old.Day == 0 && oc.Weekday == 4 && old.FirstDay && old.SeenDay == -1
            && fresh.Calendar.Started && fresh.Calendar.Day == 0 && nc.Weekday == 2 && fresh.Calendar.FirstDay && freshLine == "calendar 0 2 0 0 0 1");
    }

    // ---------------- 14. seen ----------------

    private static void Step14Seen(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 14. The note's day count (spec 3.7):");
        var p = env.Save(CalendarState.OldSaveWeekday);
        var c = env.Cal(p);
        int oldSave = c.DaysSinceSeen;
        c.MarkSeen();
        int marked = c.DaysSinceSeen;
        for (int d = 0; d < 3; d++) { Singles(c, 1); c.CloseUp(); }
        int three = c.DaysSinceSeen;
        var q = env.Reload(p);
        var qc = env.Cal(q);
        int reloaded = qc.DaysSinceSeen;
        qc.MarkSeen();
        int want = Br("seen") ? 2 : 3;
        Check($"an old save shows the note ({oldSave}); after MarkSeen {marked}; 3 turns with no MarkSeen give {three}, {reloaded} after a reload, {qc.DaysSinceSeen} after MarkSeen",
            oldSave == 1 && marked == 0 && three == want && reloaded == 3 && qc.DaysSinceSeen == 0);
    }

    // ---------------- 15. wiring ----------------

    /// <summary>One finding of the wiring scan: a kind (what rule), where, and the message.</summary>
    internal sealed record Finding(string Kind, string Where, string Message);

    /// <summary>The nine result branches (spec 3.1, 9.2): file, the CareerMode its context names, the CalendarEvents form its dayEvent must use (null: none).</summary>
    internal static readonly (string file, string mode, string? form)[] Branches =
    {
        ("DuelController.cs", "Circuit", null), ("DuelController.cs", "Tag", "ForTag"), ("DuelController.cs", "Cup", "ForCup"), ("DuelController.cs", "Final", "ForRound"),
        ("DuelController.Guests.cs", "Guest", null), ("DuelController.Ladder.cs", "Ladder", null), ("DuelController.Alley.cs", "Alley", null),
        ("DuelController.Brackets.cs", "Bracket", "ForBracket"), ("DuelController.Road.cs", "Road", "Road"),
    };

    private static readonly Regex CallRx = new Regex(@"(?<![\w.])(?:_campaign\.)?(AfterDuel|CountCareer)\(", RegexOptions.Compiled);
    private static readonly Regex CalendarCountRx = new Regex(@"\bCalendar\??\.Count\(", RegexOptions.Compiled);
    private static readonly Regex CalendarReadRx = new Regex(@"\b(Weekday|Calendar|GameCalendar|CalendarState|WeekdayOverride)\b", RegexOptions.Compiled);

    /// <summary>The calls of AfterDuel/CountCareer in a file (not their declarations): line, the call's text with its arguments.</summary>
    internal static List<(int line, string text)> Calls(string source)
    {
        var calls = new List<(int, string)>();
        foreach (Match m in CallRx.Matches(source))
        {
            int lineStart = source.LastIndexOf('\n', Math.Max(0, m.Index - 1)) + 1;
            var before = source.Substring(lineStart, m.Index - lineStart);
            if (Regex.IsMatch(before, @"\b(public|private|internal|protected)\b") || Regex.IsMatch(before, @"\b(void|CareerResult\??|List<Grant>)\s*$")) continue;
            int open = m.Index + m.Length - 1, depth = 0, i = open;
            bool inString = false;
            for (; i < source.Length; i++)
            {
                char ch = source[i];
                if (ch == '"' && source[i - 1] != '\\') inString = !inString;
                if (inString) continue;
                if (ch == '(') depth++;
                else if (ch == ')' && --depth == 0) break;
            }
            int line = source.Take(m.Index).Count(ch => ch == '\n') + 1;
            calls.Add((line, source.Substring(m.Index, Math.Min(source.Length, i + 1) - m.Index)));
        }
        return calls;
    }

    /// <summary>A call's dayEvent expression resolved: inline, or an identifier assigned within the 40 lines above it.</summary>
    private static string? DayEventOf(string source, int line, string call)
    {
        var m = Regex.Match(call, @"dayEvent:\s*([^,)]+(\([^)]*\))?)");
        if (!m.Success) return call.Contains("CalendarEvents.") ? call : null;
        var expr = m.Groups[1].Value.Trim();
        if (expr.Contains("CalendarEvents.")) return expr;
        var ident = Regex.Match(expr, @"^[A-Za-z_]\w*$");
        if (!ident.Success) return expr;
        var lines = source.Split('\n');
        for (int l = line - 2; l >= 0 && l >= line - 41; l--)
        {
            var a = Regex.Match(lines[l], $@"\b{Regex.Escape(expr)}\s*=\s*(.*)$");
            if (a.Success) return a.Groups[1].Value;
        }
        return expr;
    }

    /// <summary>A method's body by its declaration's text (from the declaration to its closing brace), or "".</summary>
    private static string Body(string source, string declaration)
    {
        int at = source.IndexOf(declaration, StringComparison.Ordinal);
        if (at < 0) return "";
        int open = source.IndexOf('{', at), depth = 0;
        if (open < 0) return "";
        for (int i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}' && --depth == 0) return source.Substring(at, i - at + 1);
        }
        return source.Substring(at);
    }

    /// <summary>
    /// Step 15's scan over the Unity result branches (<paramref name="ui"/>: DuelController*.cs and CampaignState*.cs, not *Check.cs) and
    /// the price code (<paramref name="engine"/>: GradeEconomy.cs, MothsVan.cs, Profile.cs). Empty when every rule holds.
    /// </summary>
    internal static List<Finding> WiringFindings(IReadOnlyDictionary<string, string> ui, IReadOnlyDictionary<string, string> engine)
    {
        var found = new List<Finding>();
        var calls = ui.ToDictionary(kv => kv.Key, kv => Calls(kv.Value));
        static List<string> Modes(string call) => Regex.Matches(call, @"CareerMode\.(\w+)").Select(x => x.Groups[1].Value).ToList();
        static bool Left(string call) => call.Contains("DuelEnd.Left");
        // The nine branches: a context; the event branches a dayEvent from CalendarEvents; the single-duel branches none.
        foreach (var (file, mode, form) in Branches)
        {
            var where = $"{file} {mode}";
            if (!calls.TryGetValue(file, out var list)) { found.Add(new Finding("context", where, $"{file}: missing")); continue; }
            var mine = list.Where(c => Modes(c.text).Contains(mode) && !Left(c.text)).ToList();
            if (mine.Count != 1) { found.Add(new Finding("context", where, $"{where}: {mine.Count} counted calls with a {mode} context (want 1)")); continue; }
            var (line, text) = mine[0];
            var ev = DayEventOf(ui[file], line, text);
            if (form == null)
            {
                if (text.Contains("dayEvent:") || ev != null) found.Add(new Finding("unwanted", where, $"{file}:{line}: the {mode} branch is a single duel but passes an event ({ev ?? "dayEvent:"})"));
            }
            else if (ev == null || !ev.Contains("CalendarEvents." + form))
                found.Add(new Finding("event", where, $"{file}:{line}: the {mode} branch passes no event from CalendarEvents.{form}{(ev != null ? $" (it passes {ev.Trim()})" : "")}"));
        }
        // Settle paths (DuelEnd.Left) and calls with no context pass no event.
        foreach (var (file, list) in calls)
            foreach (var (line, text) in list)
            {
                bool context = Modes(text).Count > 0 || text.Contains("DuelContext");
                if ((Left(text) || !context) && (text.Contains("dayEvent") || text.Contains("CalendarEvents.")))
                    found.Add(new Finding("settle", $"{file}", $"{file}:{line}: a {(Left(text) ? "settle (Left)" : "context-less")} call passes an event"));
            }
        // The watched bracket final and the show duel count nothing; the Road's settled path returns before its count.
        if (calls.TryGetValue("DuelController.Brackets.cs", out var br) && br.Count(c => Modes(c.text).Count > 0 && !Left(c.text)) != 1)
            found.Add(new Finding("watched", "DuelController.Brackets.cs", $"DuelController.Brackets.cs: {br.Count(c => Modes(c.text).Count > 0 && !Left(c.text))} counted calls (the watched final must count none)"));
        if (ui.TryGetValue("DuelController.Show.cs", out var show) && Calls(Body(show, "private bool FinishShowDuel(")).Count > 0)
            found.Add(new Finding("watched", "DuelController.Show.cs", "DuelController.Show.cs: FinishShowDuel counts a duel"));
        if (ui.TryGetValue("DuelController.Road.cs", out var road))
        {
            int settled = road.IndexOf("already settled", StringComparison.Ordinal);
            var counted = calls["DuelController.Road.cs"].Where(c => Modes(c.text).Contains("Road") && !Left(c.text)).ToList();
            int at = counted.Count == 0 ? -1 : road.IndexOf(counted[0].text, StringComparison.Ordinal);
            if (settled < 0 || at < settled) found.Add(new Finding("watched", "DuelController.Road.cs", "DuelController.Road.cs: the settled path doesn't return before the Road's count"));
        }
        // The spend: Calendar?.Count( only in CampaignState.cs's AfterDuel and CampaignState.Career.cs's CountCareer, before the Scorebook, the turn after.
        var allowed = new (string file, string method)[] { ("CampaignState.cs", "public List<Grant> AfterDuel("), ("CampaignState.Career.cs", "public CareerResult? CountCareer(") };
        foreach (var (file, text) in ui)
        {
            int n = CalendarCountRx.Matches(text).Count;
            var slot = allowed.FirstOrDefault(x => x.file == file);
            if (slot.file == null) { if (n > 0) found.Add(new Finding("count", file, $"{file}: {n} Calendar.Count( call(s) outside CampaignState.cs and CampaignState.Career.cs")); continue; }
            var body = Body(text, slot.method);
            int count = CalendarCountRx.Match(body) is { Success: true } cm ? cm.Index : -1;
            int career = body.IndexOf("Career.AfterDuel(", StringComparison.Ordinal);
            int turn = body.IndexOf("TurnIfDue(", StringComparison.Ordinal);
            if (n != 1 || count < 0) found.Add(new Finding("count", file, $"{file}: {n} Calendar.Count( call(s) ({(count < 0 ? "none" : "one")} in {slot.method.Replace("(", "")}; want exactly one there)"));
            else if (!(career > count && turn > career)) found.Add(new Finding("order", file, $"{file}: {slot.method.Replace("(", "")} must spend first (Calendar.Count), then the Scorebook, then TurnIfDue last"));
            else
            {
                // TurnIfDue only when Count returned true (a Conceded or Left result must not turn a past-due day): Count's result is kept
                // in a bool, and the statement with TurnIfDue reads it, or an if on it comes between the two.
                var assign = Regex.Match(body, @"bool\s+(\w+)\s*=[^;{}]*\bCalendar\??\.Count\(");
                int stmtStart = Math.Max(body.LastIndexOf(';', turn), Math.Max(body.LastIndexOf('{', turn), body.LastIndexOf('}', turn))) + 1;
                int stmtEnd = body.IndexOf(';', turn);
                var stmt = body.Substring(stmtStart, (stmtEnd < 0 ? body.Length : stmtEnd) - stmtStart);
                bool guarded = assign.Success && (Regex.IsMatch(stmt, $@"\b{assign.Groups[1].Value}\b")
                    || Regex.IsMatch(body.Substring(assign.Index + assign.Length, Math.Max(0, stmtStart - assign.Index - assign.Length)), $@"if\s*\(\s*{assign.Groups[1].Value}\b"));
                if (!guarded) found.Add(new Finding("guard", file, $"{file}: {slot.method.Replace("(", "")} calls TurnIfDue without Count's result (a Conceded or Left result could turn the day)"));
            }
            if (!body.Contains("dayEvent")) found.Add(new Finding("count", file + " param", $"{file}: {slot.method.Replace("(", "")} takes no dayEvent"));
        }
        foreach (var file in allowed.Select(a => a.file).Where(f => !ui.ContainsKey(f))) found.Add(new Finding("count", file, $"{file}: missing"));
        // No price reads the weekday or the calendar.
        foreach (var (file, text) in engine)
        {
            var scan = file == "Profile.cs" ? string.Join("\n", text.Split('\n').Where(l => l.Contains(" SellPrice("))) : text;
            var hit = CalendarReadRx.Match(scan);
            if (hit.Success) found.Add(new Finding("price", file, $"{file}: reads {hit.Value}{(file == "Profile.cs" ? " in SellPrice" : "")}"));
        }
        return found;
    }

    /// <summary>A fixture of the UI files with every branch right (the form part D is to write); the probe breaks it one form at a time.</summary>
    private static Dictionary<string, string> GoodFixture() => new Dictionary<string, string>
    {
        ["DuelController.cs"] =
            "void A() {\n bool wasUnwon = CalendarEvents.TagUnwon(p, c, ct.cup, ct.match);\n var r = RecordTag();\n"
            + " _campaign.AfterDuel(r, \"\", _tally, false, tag: true, CareerContext(CareerMode.Tag, r, id, false, p), _stats, dayEvent: CalendarEvents.ForTag(c, ct.cup, wasUnwon));\n"
            + " var roundEvent = CalendarEvents.ForRound(CalendarEvents.RoundUnwon(p, l, fr));\n"
            + " _campaign.AfterDuel(r, \"\", _tally, false, tag: false,\n    CareerContext(CareerMode.Final, r, id, false), _stats, dayEvent: roundEvent);\n"
            + " _campaign.AfterDuel(r, \"\", _tally, lent, tag: false, CareerContext(CareerMode.Cup, r, id, lent), _stats, dayEvent: CalendarEvents.ForCup(l, lc.cup, cupUnwon));\n"
            + " _campaign.AfterDuel(r, band, _tally, false, tag: false, CareerContext(CareerMode.Circuit, r, id, false), _stats);\n"
            + " _campaign.AfterDuel(clear, band, null, false, false);\n}\n",
        ["DuelController.Guests.cs"] = "void G() { _campaign.AfterDuel(r, \"\", _tally, false, false, CareerContext(CareerMode.Guest, r, id, false, p), _stats); }\n",
        ["DuelController.Ladder.cs"] = "void L() { _campaign.AfterDuel(r, \"\", _tally, false, false, CareerContext(CareerMode.Ladder, r, id, false), _stats); }\n",
        ["DuelController.Alley.cs"] =
            "void S() { if (settled != null) _campaign.CountCareer(null, CareerContext(CareerMode.Alley, null, a, false, end: DuelEnd.Left), queueScenes: true); }\n"
            + "void F() { _campaign.AfterDuel(r, \"\", _tally, false, tag: false, CareerContext(CareerMode.Alley, r, id, false), _stats); }\n",
        ["DuelController.Brackets.cs"] =
            "void A() { _campaign.CountCareer(null, CareerContext(CareerMode.Bracket, left.Reward, a, false, end: DuelEnd.Left), queueScenes: true); }\n"
            + "void F() { _campaign.AfterDuel(r, \"\", _tally, loaner, tag: false,\n    CareerContext(alley ? CareerMode.Bracket : CareerMode.Locals, r, them, loaner), _stats, dayEvent: CalendarEvents.ForBracket(b)); }\n",
        ["DuelController.Road.cs"] =
            "void R() { if (x) { _view.SetResult(\"\", \"\", \"Nothing recorded: that road duel was already settled.\"); return; }\n"
            + " var career = _campaign.CountCareer(_stats, CareerContext(CareerMode.Road, null, id, loaner: true), CalendarEvents.Road); }\n",
        ["DuelController.Show.cs"] = "private bool FinishShowDuel()\n{\n if (x) return false;\n _view.SetResult(\"a\", \"b\", \"c\");\n return true;\n}\n",
        ["CampaignState.cs"] =
            "public List<Grant> AfterDuel(DuelReward reward, string band, DuelTally? tally, bool loaner, bool tag, DuelContext? career = null, DuelStats? stats = null, string? dayEvent = null)\n{\n"
            + " bool counted = career != null && Calendar?.Count(career.End, dayEvent) == true;\n var g = Unlocks.AfterDuel(Profile, reward);\n KeepCareer(career != null ? Career.AfterDuel(Profile, stats, career) : null, reward);\n"
            + " TurnLine = counted && Calendar?.TurnIfDue() == true ? \"x\" : null;\n return g;\n}\n",
        ["CampaignState.Career.cs"] =
            "public CareerResult? CountCareer(DuelStats? stats, CareerDuelContext context, string? dayEvent = null, bool queueScenes = false)\n{\n"
            + " bool counted = Calendar?.Count(context.End, dayEvent) == true;\n var result = Career.AfterDuel(Profile, stats, context);\n TurnLine = counted && Calendar?.TurnIfDue() == true ? \"x\" : null;\n return result;\n}\n"
            + "private void CountLeft() { CountCareer(null, new CareerDuelContext { Mode = mode, End = DuelEnd.Left, Winner = 1 }, queueScenes: true); }\n",
    };

    private static Dictionary<string, string> GoodEngine() => new Dictionary<string, string>
    {
        ["GradeEconomy.cs"] = "public static int Sell(Profile profile, CardCopy copy) { int price = profile.Collection.SellPrice(copy); return price; }\n",
        ["MothsVan.cs"] = "public static int Buy(Profile profile, Listing listing) => listing.Price;\n",
        ["Profile.cs"] = "public int SellPrice(CardCopy copy) => copy.IsKeepsake ? 0 : Math.Min(Value(copy) / 4, copy.Paid / 2);\npublic CalendarState Calendar = new CalendarState();\n",
    };

    private static void Step15Wiring(Action<string, bool> Check, Func<string, bool> Br, string root)
    {
        Console.WriteLine("\n 15. The wiring (a source scan of unity/Assets/Scripts; spec 3.1, 9.2, 9.4):");
        var scripts = Path.Combine(root, "unity", "Assets", "Scripts");
        var ui = Directory.GetFiles(scripts, "*.cs").Select(Path.GetFileName).OfType<string>()
            .Where(f => (f.StartsWith("DuelController", StringComparison.Ordinal) || f.StartsWith("CampaignState", StringComparison.Ordinal)) && !f.EndsWith("Check.cs", StringComparison.Ordinal))
            .ToDictionary(f => f, f => File.ReadAllText(Path.Combine(scripts, f)));
        var engineDir = Path.Combine(root, "src", "Ygo.Engine", "Campaign");
        var engine = new[] { "GradeEconomy.cs", "MothsVan.cs", "Profile.cs" }.ToDictionary(f => f, f => File.ReadAllText(Path.Combine(engineDir, f)));
        var found = WiringFindings(ui, engine);
        if (Br("wiring")) found.Add(new Finding("context", "(broken)", "(the broken expectation: a branch without a context)"));
        void Group(string what, params string[] kinds)
        {
            var mine = found.Where(f => kinds.Contains(f.Kind)).ToList();
            Check(what + (mine.Count > 0 ? ": " + string.Join("; ", mine.Select(f => f.Message)) : ""), mine.Count == 0);
        }
        Console.WriteLine($"    ({ui.Count} files scanned: {string.Join(", ", Branches.Select(b => b.file).Distinct())}, CampaignState*.cs ...)");
        Group("the nine result branches (circuit, tag, cup, round, guest, ladder, alley, bracket, Road) each count once with a context", "context");
        Group("the tag, cup, round and bracket branches pass a dayEvent from CalendarEvents.For*, the Road CalendarEvents.Road", "event");
        Group("the single-duel branches (circuit, guest, ladder, alley) pass no event; settle paths (DuelEnd.Left) and context-less calls pass none", "unwanted", "settle");
        Group("the watched bracket final and the show duel count nothing; the Road's settled path returns before its count", "watched");
        Group("Calendar?.Count( appears once in CampaignState.cs's AfterDuel and once in CampaignState.Career.cs's CountCareer (both take a dayEvent), nowhere else; "
              + "it spends before the Scorebook and TurnIfDue comes last", "count", "order");
        if (Br("guard")) found.Add(new Finding("guard", "(broken)", "(the broken expectation: an unguarded TurnIfDue)"));
        Group("TurnIfDue runs only when Calendar.Count returned true, in CampaignState.cs's AfterDuel and CampaignState.Career.cs's CountCareer (a Conceded or Left result never turns a day)", "guard");
        Group("no Weekday/Calendar read in GradeEconomy.cs (the Sell desk, the used market), MothsVan.cs or Profile.SellPrice", "price");

        // The probe: the right forms pass; each wrong form is caught, and only it.
        var good = WiringFindings(GoodFixture(), GoodEngine());
        var probes = new (string what, Func<Dictionary<string, string>, Dictionary<string, string>, (Dictionary<string, string>, Dictionary<string, string>)> make, string kind, string where)[]
        {
            ("a tag branch without its event", (u, e) => { u["DuelController.cs"] = u["DuelController.cs"].Replace(", _stats, dayEvent: CalendarEvents.ForTag(c, ct.cup, wasUnwon));", ", _stats);"); return (u, e); }, "event", "DuelController.cs Tag"),
            ("a round event not from CalendarEvents", (u, e) => { u["DuelController.cs"] = u["DuelController.cs"].Replace("var roundEvent = CalendarEvents.ForRound(CalendarEvents.RoundUnwon(p, l, fr));", "var roundEvent = \"everyera\";"); return (u, e); }, "event", "DuelController.cs Final"),
            ("a circuit branch passing an event", (u, e) => { u["DuelController.cs"] = u["DuelController.cs"].Replace("CareerContext(CareerMode.Circuit, r, id, false), _stats);", "CareerContext(CareerMode.Circuit, r, id, false), _stats, dayEvent: \"x\");"); return (u, e); }, "unwanted", "DuelController.cs Circuit"),
            ("a guest branch without a context", (u, e) => { u["DuelController.Guests.cs"] = "void G() { _campaign.AfterDuel(r, \"\", _tally, false, false); }\n"; return (u, e); }, "context", "DuelController.Guests.cs Guest"),
            ("a Left settle passing an event", (u, e) => { u["DuelController.Alley.cs"] = u["DuelController.Alley.cs"].Replace("end: DuelEnd.Left), queueScenes: true);", "end: DuelEnd.Left), CalendarEvents.Locals, queueScenes: true);"); return (u, e); }, "settle", "DuelController.Alley.cs"),
            ("the Road without its event", (u, e) => { u["DuelController.Road.cs"] = u["DuelController.Road.cs"].Replace(", CalendarEvents.Road)", ")"); return (u, e); }, "event", "DuelController.Road.cs Road"),
            ("the watched final counted", (u, e) => { u["DuelController.Brackets.cs"] += "void W() { _campaign.AfterDuel(r, \"\", _tally, false, false, CareerContext(CareerMode.Locals, r, x, false), _stats); }\n"; return (u, e); }, "watched", "DuelController.Brackets.cs"),
            ("a show duel counted", (u, e) => { u["DuelController.Show.cs"] = u["DuelController.Show.cs"].Replace(" return true;", " _campaign.AfterDuel(r, \"\", null, false, false);\n return true;"); return (u, e); }, "watched", "DuelController.Show.cs"),
            ("a Calendar.Count in a branch", (u, e) => { u["DuelController.Ladder.cs"] += "void X() { _campaign.Calendar?.Count(DuelEnd.Natural, null); }\n"; return (u, e); }, "count", "DuelController.Ladder.cs"),
            ("the turn before the Scorebook", (u, e) => { u["CampaignState.Career.cs"] = u["CampaignState.Career.cs"].Replace(" var result = Career.AfterDuel(Profile, stats, context);\n TurnLine = counted && Calendar?.TurnIfDue() == true ? \"x\" : null;", " TurnLine = counted && Calendar?.TurnIfDue() == true ? \"x\" : null;\n var result = Career.AfterDuel(Profile, stats, context);"); return (u, e); }, "order", "CampaignState.Career.cs"),
            ("no spend in AfterDuel", (u, e) => { u["CampaignState.cs"] = u["CampaignState.cs"].Replace(" bool counted = career != null && Calendar?.Count(career.End, dayEvent) == true;\n", ""); return (u, e); }, "count", "CampaignState.cs"),
            ("the turn not guarded by the count", (u, e) => { u["CampaignState.cs"] = u["CampaignState.cs"].Replace("TurnLine = counted && Calendar?.TurnIfDue()", "TurnLine = Calendar?.TurnIfDue()"); return (u, e); }, "guard", "CampaignState.cs"),
            ("the turn guarded by an if (a right form: no finding)", (u, e) => { u["CampaignState.Career.cs"] = u["CampaignState.Career.cs"].Replace(" TurnLine = counted && Calendar?.TurnIfDue() == true ? \"x\" : null;", " if (counted)\n {\n TurnLine = Calendar?.TurnIfDue() == true ? \"x\" : null;\n }"); return (u, e); }, "", ""),
            ("the Sell desk reading the weekday", (u, e) => { e["GradeEconomy.cs"] += "static int Deal(GameCalendar c) => c.Weekday == 5 ? 1 : 0;\n"; return (u, e); }, "price", "GradeEconomy.cs"),
            ("the van reading the calendar", (u, e) => { e["MothsVan.cs"] += "static int Deal(Profile p) => p.Calendar.Day;\n"; return (u, e); }, "price", "MothsVan.cs"),
            ("SellPrice reading the weekday", (u, e) => { e["Profile.cs"] = "public int SellPrice(CardCopy copy) => Calendar.Day % 7 == 5 ? 0 : copy.Paid / 2;\n"; return (u, e); }, "price", "Profile.cs"),
        };
        var missed = new List<string>();
        foreach (var (what, make, kind, where) in probes)
        {
            var (u, e) = make(GoodFixture(), GoodEngine());
            var got = WiringFindings(u, e);
            if (kind.Length == 0 ? got.Count != 0 : !(got.Count == 1 && got[0].Kind == kind && got[0].Where == where))
                missed.Add($"{what}: {(got.Count == 0 ? "not caught" : string.Join(" + ", got.Select(g => $"{g.Kind} {g.Where}")))}");
        }
        Check($"a probe file shows each form caught: the right forms give {good.Count} findings{(good.Count > 0 ? " (" + string.Join("; ", good.Select(g => g.Message)) + ")" : "")}; "
              + $"{probes.Length - missed.Count} of {probes.Length} forms judged right (each wrong one caught alone; an if-guarded turn passes){(missed.Count > 0 ? ": " + string.Join("; ", missed) : "")}", good.Count == 0 && missed.Count == 0);
    }

    // ---------------- 16. guests ----------------

    private static void Step16Guests(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 16. Guest tag duels (spec decision 8, Guests.cs's cup: rule):");
        string rule = "cup:" + TagNight;
        var guest = env.Guests.All.FirstOrDefault(g => g.HasTag && (g.TagUnlock.Length == 0 || g.TagUnlock.Equals(rule, StringComparison.OrdinalIgnoreCase)));
        if (guest == null) { Check($"a guest's tag duel gated on {rule} exists", false); return; }
        // A save that cleared Tag Night in its first lap (its prize key kept in Unlocks), then New Game+ and the circuits again, Tag Night not yet.
        void Lessons(Profile x) { foreach (var l in ChainLessons.All) x.Seen.Add(l.SeenKey); }   // the guest's own unlock (Ines: lessons)
        var p = env.Save(CalendarState.OldSaveWeekday);
        env.Clear(p);
        Lessons(p);
        for (int m = 0; m < env.Circuits.TagCups[0].Matches.Count; m++) env.Circuits.RecordTag(p, 0, m, 0);
        bool prize = p.Unlocks.Contains(Circuits.TagPrizeKey(env.Circuits.TagCups[0]));
        bool firstLap = GuestList.IsTagUnlocked(guest, env.Circuits, p);
        p.NewGamePlus(env.Circuits);
        env.Clear(p);
        bool cleared = env.Circuits.IsTagCupCleared(0, p);
        bool unlocked = GuestList.IsUnlocked(guest, env.Circuits, p);
        bool open = GuestList.IsTagUnlocked(guest, env.Circuits, p);
        var twin = env.Save(CalendarState.OldSaveWeekday);
        env.Clear(twin);
        Lessons(twin);
        bool never = GuestList.IsTagUnlocked(guest, env.Circuits, twin);
        if (Br("guests")) open = !open;
        Check($"{guest.Character.Name}'s tag duel ({rule}): open in the lap Tag Night was cleared ({firstLap}; prize key kept {prize}); after New Game+, Tag Night not cleared this cycle "
              + $"({!cleared}; the guest unlocked {unlocked}), it stays open ({open}); a save that never cleared it stays shut ({!never})", firstLap && prize && !cleared && unlocked && open && !never);
    }
}
