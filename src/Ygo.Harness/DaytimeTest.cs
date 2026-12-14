using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--daytime-test [--break &lt;step&gt;,...] [--slot &lt;id&gt;]`: the day at Gus's, Stage D1 (docs/dev/DAYTIME-SPEC-2026-12-02.md
/// 12.1), through the engine; also a section of `--campaign-test`. Ten steps: 1 the shipped data (campaign/daytime.txt and
/// campaign/shop-hours.txt), 2 the grammar, 3 the slots, 4 the overlay on the calendar, 5 the Late gate, 6 the Midnight Open at
/// Late, 7 First Light, 8 the hours, 9 the save, 10 the wiring (a source scan of unity/Assets/Scripts and the price code, with a
/// probe). Steps 2-9 run on the spec's own 7.1 data (<see cref="SpecText"/>), so they test the engine alone; step 1 checks the
/// shipped files against the same numbers. Every line states one rule and fails when it is broken. `--break` feeds a step the
/// broken rule's expectation (names in <see cref="Breaks"/>): the run must then FAIL on that step's line, and only there.
/// Stage D2 (spec 5, 9, 12.1) adds six steps on the real card data and shelves (loaded on first use, <see cref="Two"/>): 11 Last
/// call's choice, 12 its prices on the economy's worked examples (3.2), 13 buying it, 14 Overtime, 15 Close up's clauses and the
/// D2 wiring scan (the Unity side's Buy calls and Close up clauses; no price path reading the D2 state), 16 the save lines.
/// `--slot` prints, for that part of the day, what the gate says of every event and who is in on each weekday (never saved).
/// Scratch saves go to a temp folder and are removed; no real save is touched.
/// </summary>
public static class DaytimeTest
{
    /// <summary>The steps `--break` can feed a wrong expectation, to see their line fail (one a step, in step order).</summary>
    public static readonly string[] Breaks =
    {
        "data", "grammar", "slots", "overlay", "gate", "open", "firstlight", "hours", "save", "wiring",
        "lastcall", "prices", "buy", "overtime", "closeup", "save2",
    };

    /// <summary>The data block of spec 7.1 (B1's campaign/daytime.txt, its comments aside): the engine steps run on it.</summary>
    public const string SpecText = @"slot: morning | Morning | 0 | Gus unlocks the door. Coffee's on.
slot: afternoon | Afternoon | 1 | The after-lunch crowd. Binders out.
slot: evening | Evening | 2 | The tables fill up.
slot: late | Late | 3 | Last tables. Gus is counting the till.

look: morning | #EAF2FF 0.16 | 0.00 | #F3E7B3
look: afternoon | #FFFFFF 0.00 | 0.00 | #E2B13C
look: evening | #FF9A3C 0.16 | 0.10 | #E07A2E
look: late | #26346E 0.30 | 0.22 | #9DB4FF

hours: hollis | morning
hours: inka | morning
hours: goat-control | afternoon
hours: ines | afternoon
hours: kit | evening
hours: mika | evening
hours: moth | evening,late | fri
hours: rue | late
hours: old-gus | morning,afternoon,evening,late

slot-event: midnight-open | late | 1

rule: first-light morning
rule: lastcall late
rule: overtime late
rule: lastcall-packs 3
rule: binder-min 3
rule: binder-max 9

lastcall: one-short | 30 | 25
lastcall: box-end | 25 | 20
lastcall: bag | 20 | 15
lastcall: binder | 25 | 10
lastcall: last-tp | 100 | 0 | sat

overtime: Beginner | 250
overtime: Novice | 400
overtime: Intermediate | 500
overtime: Advanced | 600
overtime: Expert | 1000
overtime: Master | 1250
overtime: Gauntlet | 1500
";

    public const string ShopHoursFile = "shop-hours.txt";
    public static readonly string MidnightId = CalendarEvents.Bracket(Brackets.MidnightKind);

    public static int Run(string root, string[]? args = null)
    {
        var broken = new HashSet<string>();
        string? slotArg = null;
        for (int i = 0; args != null && i < args.Length; i++)
        {
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
            else if (args[i] == "--slot" && i + 1 < args.Length) slotArg = args[++i].Trim().ToLowerInvariant();
        }
        var unknown = broken.Where(b => !Breaks.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown step(s) {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 2; }
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0;
        var failed = new List<string>();
        string step = "";
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else { failures++; failed.Add(step); }
        }
        Console.WriteLine("\nThe day at Gus's, Stages D1 and D2 (DAYTIME-SPEC 12.1):");
        if (broken.Count > 0) Console.WriteLine($"  --daytime-test with the broken rule's expectation for: {string.Join(", ", broken)} (those lines must FAIL)");

        var env = new Env(root);
        if (slotArg != null && env.Spec.Slot(slotArg) == null)
        {
            Console.WriteLine($"--slot {slotArg}: not a slot of the spec's data ({string.Join(", ", env.Spec.Slots.Select(s => s.Id))})");
            return 2;
        }
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-daytime-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        env.Scratch = scratch;
        try
        {
            var steps = new (string name, Action run)[]
            {
                ("data", () => Step1Data(Check, Br, env)),
                ("grammar", () => Step2Grammar(Check, Br, env)),
                ("slots", () => Step3Slots(Check, Br, env)),
                ("overlay", () => Step4Overlay(Check, Br, env)),
                ("gate", () => Step5Gate(Check, Br, env, slotArg)),
                ("open", () => Step6Open(Check, Br, env)),
                ("firstlight", () => Step7FirstLight(Check, Br, env)),
                ("hours", () => Step8Hours(Check, Br, env, slotArg)),
                ("save", () => Step9Save(Check, Br, env)),
                ("wiring", () => Step10Wiring(Check, Br, root)),
                ("lastcall", () => Step11LastCall(Check, Br, env)),
                ("prices", () => Step12Prices(Check, Br, env)),
                ("buy", () => Step13Buy(Check, Br, env)),
                ("overtime", () => Step14Overtime(Check, Br, env)),
                ("closeup", () => Step15CloseUp(Check, Br, env, root)),
                ("save2", () => Step16Save2(Check, Br, env)),
            };
            foreach (var (name, run) in steps)
            {
                step = name;
                // A step that throws (an engine member missing at runtime, a file not there) is one failure, and the rest still run.
                try { run(); }
                catch (Exception ex) { Check($"step {name} ran to its end (it threw {ex.GetType().Name}: {ex.Message})", false); }
            }
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        var byStep = failed.GroupBy(f => f).Select(g => $"{g.Key} {g.Count()}").ToList();
        Console.WriteLine(failures == 0 ? $"\nAll {passed} daytime checks passed."
            : $"\n{failures} daytime check(s) failed ({passed} passed); by step: {string.Join(", ", byStep)}.");
        return failures == 0 ? 0 : 1;
    }

    // ---------------- shared helpers ----------------

    /// <summary>The campaign as the app loads it, plus the spec's own daytime data (the engine steps' input).</summary>
    internal sealed class Env
    {
        public readonly string Root, CampaignDir;
        public readonly List<Personality> Roster;
        public readonly Circuits Circuits;
        public readonly Library Library;
        public readonly CalendarSchedule Schedule;
        public readonly string ScheduleText;
        /// <summary>The spec's 7.1 data, parsed; <see cref="Overlaid"/> is the calendar with it merged (as the app's LoadCalendar does).</summary>
        public readonly DaytimeSchedule Spec;
        public readonly CalendarSchedule Overlaid;
        public string Scratch = "";
        private int _saves;

        public Env(string root)
        {
            Root = root;
            CampaignDir = Path.Combine(root, "campaign");
            Roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
            Circuits = Circuits.Load(Path.Combine(CampaignDir, "circuits.txt"), Roster);
            Library = Library.Load(Path.Combine(CampaignDir, Library.CupsFile), Roster, Circuits);
            var path = Path.Combine(CampaignDir, CalendarSchedule.FileName);
            ScheduleText = File.Exists(path) ? File.ReadAllText(path) : "";
            Schedule = CalendarSchedule.Load(CampaignDir);
            Spec = DaytimeSchedule.Parse(SpecText);
            Overlaid = Schedule.WithOverlays(Spec, null);
        }

        public IEnumerable<string> RosterIds => Roster.Select(r => r.Id);

        /// <summary>A save with a running clock, on day <paramref name="day"/> a <paramref name="weekday"/> (0 Monday), the first day over unless asked.</summary>
        public Profile Save(int day = 1, int weekday = 0, bool firstDay = false, uint salt = 0xDA7E)
        {
            var p = new Profile();
            p.Collection.Salt = salt;
            p.Career.BackfillDone = true;
            p.Calendar = CalendarState.NewSave();
            p.Calendar.Day = day;
            p.Calendar.StartWeekday = ((weekday - day) % 7 + 7) % 7;
            p.Calendar.FirstDay = firstDay;
            return p;
        }

        /// <summary>The app's calendar over this save: the overlaid schedule and the day's parts on (unless told otherwise).</summary>
        public GameCalendar Cal(Profile p, DaytimeSchedule? daytime = null, CalendarSchedule? schedule = null, bool slots = true)
        {
            var c = new GameCalendar(schedule ?? (slots ? Overlaid : Schedule), p, () => true, id => CalendarEvents.InProgress(p, Circuits, Library, id));
            c.Daytime = slots ? daytime ?? Spec : DaytimeSchedule.Empty;
            return c;
        }

        /// <summary>Saves to the scratch folder and loads it back (as the app does at launch).</summary>
        public Profile Reload(Profile p)
        {
            var path = Path.Combine(Scratch, $"save-{++_saves}.txt");
            p.Save(path, backup: false);
            return Profile.Load(path)!;
        }

        /// <summary>The save's lines as written now.</summary>
        public List<string> Lines(Profile p)
        {
            var path = Path.Combine(Scratch, $"lines-{++_saves}.txt");
            p.Save(path, backup: false);
            return File.ReadAllLines(path).ToList();
        }

        /// <summary>Loads a save from its text (a hand-made fixture).</summary>
        public Profile FromText(string text)
        {
            var path = Path.Combine(Scratch, $"fixture-{++_saves}.txt");
            File.WriteAllText(path, text);
            return Profile.Load(path)!;
        }

        /// <summary>A save's text as written now.</summary>
        public string Text(Profile p) => string.Join("\n", Lines(p)) + "\n";

        /// <summary>Every circuit match won up to (and including) circuit <paramref name="upTo"/> (-1: all).</summary>
        public void Clear(Profile p, int upTo = -1)
        {
            int last = upTo < 0 ? Circuits.All.Count - 1 : upTo;
            for (int c = 0; c <= last; c++)
                for (int m = 0; m < Circuits.All[c].Matches.Count; m++)
                    if (!p.HasWon(c, m)) Circuits.Record(p, c, m, 0);
        }

        private Two? _two;
        /// <summary>Stage D2's card data and shop (loaded on first use: steps 1-10 never need them).</summary>
        public Two D2 => _two ??= new Two(this);
    }

    private static void Singles(GameCalendar c, int n) { for (int i = 0; i < n; i++) c.Count(DuelEnd.Natural, null); }

    /// <summary>A Midnight Open (16 seats), you at slot 0, still in or knocked out in the first round.</summary>
    internal static Bracket Open(bool knockedOut) => CalendarTest.Bracket(Brackets.MidnightKind, knockedOut, 16);

    // ---------------- shop-hours.txt (shared with --texts-check) ----------------

    /// <summary>One pool of a shop-hours.txt-format file, read here on its own: its hook, its at: slots and day: weekdays, and its speakers.</summary>
    internal sealed record HoursPool(int Line, string Hook, List<string> At, List<int> Days, List<string> Speakers);

    /// <summary>The pools of a file in shop.txt's format with at: gates (comments and the gate keys aside).</summary>
    internal static List<HoursPool> ReadPools(string text)
    {
        var pools = new List<HoursPool>();
        HoursPool? current = null;
        int n = 0;
        foreach (var raw in text.Split('\n'))
        {
            n++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            int colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var key = line.Substring(0, colon).Trim();
            var value = line.Substring(colon + 1).Trim();
            switch (key)
            {
                case "pool": current = new HoursPool(n, value, new List<string>(), new List<int>(), new List<string>()); pools.Add(current); continue;
                case "at" when current != null: current.At.AddRange(value.Split(',').Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0)); continue;
                case "day" when current != null: current.Days.AddRange(value.Split(',').Select(x => GameCalendar.ParseWeekday(x.Trim()))); continue;
                case "after" or "before" or "band" when current != null: continue;
            }
            if (current == null) continue;
            var speaker = Regex.Replace(key, @"\s*\[(era|open)\]$", "");
            if (!current.Speakers.Contains(speaker)) current.Speakers.Add(speaker);
        }
        return pools;
    }

    /// <summary>
    /// 7.2's rule for shop-hours.txt against daytime.txt's hours, by the engine's own checker (<see cref="ShopVoice.SlotProblems"/>):
    /// every at: slot exists, and each speaker who keeps hours is in at every slot of its pool's at: (on some day). Empty: nothing wrong.
    /// </summary>
    internal static List<string> HoursProblems(string text, DaytimeSchedule daytime) => ShopVoice.Parse(text).SlotProblems(daytime);

    /// <summary>Stage D2's shop-hours.txt hooks (spec 5): "overtime", "lastcall" and "lastcall:&lt;kind&gt;" for a kind this build knows; and
    /// Stage D3's (spec 6): "weekend:enter", "weekend:cut", "weekend:board".</summary>
    internal static bool HoursHookD2(string hook) =>
        hook == ShopVoice.OvertimeHook || hook == "lastcall"
        // Stage D3 (spec 6, 14): the Weekend Cup's lines at entry, on making the cut and beside Gus's board.
        || hook == ShopVoice.WeekendEnterHook || hook == ShopVoice.WeekendCutHook || hook == ShopVoice.WeekendBoardHook
        || (hook.StartsWith(ShopVoice.LastCallHookPrefix, StringComparison.Ordinal) && LastCall.Known(hook.Substring(ShopVoice.LastCallHookPrefix.Length)));

    // ---------------- 1. data ----------------

    private static void Step1Data(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 1. The shipped campaign/daytime.txt and campaign/shop-hours.txt (spec 7.1, 7.2):");
        var path = Path.Combine(env.CampaignDir, DaytimeSchedule.FileName);
        bool exists = File.Exists(path);
        var d = DaytimeSchedule.Load(env.CampaignDir);
        var check = d.Check(env.Schedule, env.Circuits, env.Library, env.RosterIds);
        Check($"daytime.txt {(exists ? "is there" : "is MISSING")}, parses with 0 problems ({d.Problems.Count}{(d.Problems.Count > 0 ? ": " + string.Join(" | ", d.Problems.Take(4)) : "")}) "
              + $"and 0 notes ({d.Notes.Count}{(d.Notes.Count > 0 ? ": " + string.Join(" | ", d.Notes.Take(4)) : "")}); Check gives 0 ({check.Count}{(check.Count > 0 ? ": " + string.Join(" | ", check.Take(4)) : "")})",
            exists && !d.IsEmpty && d.Problems.Count == 0 && d.Notes.Count == 0 && check.Count == 0);
        int wantSlots = Br("data") ? 5 : 4;
        var ids = new[] { "morning", "afternoon", "evening", "late" };
        var names = new[] { "Morning", "Afternoon", "Evening", "Late" };
        Check($"{wantSlots} slots at 0-3 ({string.Join(", ", d.Slots.Select(s => $"{s.Id} {s.Name} {s.From}"))}), each with a line and one look:",
            d.Slots.Count == wantSlots && d.Slots.Select(s => s.Id).SequenceEqual(ids) && d.Slots.Select(s => s.Name).SequenceEqual(names)
            && d.Slots.Select(s => s.From).SequenceEqual(new[] { 0, 1, 2, 3 }) && d.Slots.All(s => s.Line.Length > 0)
            && d.Looks.Count == 4 && ids.All(i => d.LookFor(i) != null));
        var wantHours = new (string id, string slots, string days)[]
        {
            ("hollis", "morning", ""), ("inka", "morning", ""), ("goat-control", "afternoon", ""), ("ines", "afternoon", ""), ("kit", "evening", ""),
            ("mika", "evening", ""), ("moth", "evening,late", "4"), ("rue", "late", ""), ("old-gus", "morning,afternoon,evening,late", ""),
        };
        var roster = env.RosterIds.ToHashSet();
        string Row(SlotHours h) => $"{h.Character} {string.Join(",", h.Slots)}{(h.Days.Count > 0 ? " " + string.Join(",", h.Days.Select(GameCalendar.ShortName)) : "")}";
        Check($"9 hours: lines with roster ids, as 4.2's table ({string.Join("; ", d.Hours.Select(Row))})",
            d.Hours.Count == 9 && d.Hours.All(h => roster.Contains(h.Character))
            && wantHours.All(w => d.Hours.Any(h => h.Character == w.id && string.Join(",", h.Slots) == w.slots && string.Join(",", h.Days) == w.days)));
        var se = d.SlotEvents;
        Check($"one slot-event: midnight-open at late, cost 1 ({string.Join("; ", se.Select(e => $"{e.EventId} {string.Join(",", e.Slots)} {(e.WholeDay ? "day" : e.Cost.ToString())}"))})",
            se.Count == 1 && se[0].EventId == "midnight-open" && se[0].Slots.SequenceEqual(new[] { "late" }) && se[0].Cost == 1 && !se[0].WholeDay);
        Check($"the rules: first-light {d.FirstLightSlot}, lastcall {d.LastCallSlot}, overtime {d.OvertimeSlot}, lastcall-packs {d.LastCallPacks}, binder {d.BinderMin}-{d.BinderMax}",
            d.FirstLightSlot == "morning" && d.LastCallSlot == "late" && d.OvertimeSlot == "late" && d.LastCallPacks == 3 && d.BinderMin == 3 && d.BinderMax == 9);
        var wantKinds = new (string kind, int weight, int off, string days)[]
        {
            ("one-short", 30, 25, ""), ("box-end", 25, 20, ""), ("bag", 20, 15, ""), ("binder", 25, 10, ""), ("last-tp", 100, 0, "5"),
        };
        Check($"5 Last call kinds at 7.1's numbers ({string.Join("; ", d.LastCallKinds.Select(k => $"{k.Kind} {k.Weight} {k.Off}{(k.Days.Count > 0 ? " " + string.Join(",", k.Days.Select(GameCalendar.ShortName)) : "")}"))})",
            d.LastCallKinds.Count == 5 && wantKinds.All(w => d.LastCallKinds.Any(k => k.Kind == w.kind && k.Weight == w.weight && k.Off == w.off && string.Join(",", k.Days) == w.days)));
        var wantOt = new (string band, int dp)[] { ("Beginner", 250), ("Novice", 400), ("Intermediate", 500), ("Advanced", 600), ("Expert", 1000), ("Master", 1250), ("Gauntlet", 1500) };
        var bands = env.Circuits.All.Select(c => c.Band).Where(b => b.Length > 0).Distinct().ToList();
        Check($"7 Overtime prices ({string.Join(", ", d.OvertimePrices.Select(o => $"{o.Key} {o.Value}"))}); every band of circuits.txt has one ({string.Join(", ", bands)})",
            d.OvertimePrices.Count == 7 && wantOt.All(w => d.OvertimePrices.TryGetValue(w.band, out var v) && v == w.dp) && bands.All(b => d.OvertimePrices.ContainsKey(b)));

        // shop-hours.txt: shop.txt's format, merged into its pools (the merged voice's problems are shop.txt's own: lengths, speakers, hooks).
        var hoursPath = Path.Combine(env.CampaignDir, ShopHoursFile);
        bool hoursThere = File.Exists(hoursPath);
        var hoursText = hoursThere ? File.ReadAllText(hoursPath) : "";
        var story = Story.Load(Path.Combine(env.CampaignDir, "story.txt"));
        var scenes = story.Scenes.Select(s => s.Id).ToList();
        var shop = ShopVoice.Load(Path.Combine(env.CampaignDir, ShopVoice.FileName));
        int shopAlone = shop.Problems(env.Roster, scenes, env.Circuits).Count;
        var merged = ShopVoice.Load(Path.Combine(env.CampaignDir, ShopVoice.FileName));
        merged.Merge(ShopVoice.Parse(hoursText));
        var mergedProblems = merged.Problems(env.Roster, scenes, env.Circuits);
        var pools = ReadPools(hoursText);
        var hoursProblems = HoursProblems(hoursText, d);
        var slotturn = pools.FirstOrDefault(p => p.Hook == ShopVoice.SlotTurnHook);
        Check($"shop-hours.txt {(hoursThere ? "is there" : "is MISSING")}: {pools.Count} pools ({string.Join(", ", pools.Select(p => p.Hook).Distinct())}), merged into shop.txt's voice with "
              + $"{mergedProblems.Count} problems (shop.txt alone {shopAlone}){(mergedProblems.Count > 0 ? ": " + string.Join(" | ", mergedProblems.Take(4)) : "")}; every speaker in at its at: "
              + $"({hoursProblems.Count}{(hoursProblems.Count > 0 ? ": " + string.Join(" | ", hoursProblems.Take(4)) : "")}); a slotturn pool ({(slotturn == null ? "none" : "at " + string.Join(",", slotturn.At))})",
            hoursThere && pools.Count > 0 && mergedProblems.Count == 0 && shopAlone == 0 && hoursProblems.Count == 0 && slotturn != null
            && pools.All(p => p.Hook is "footer" or "arrival" || p.Hook == ShopVoice.SlotTurnHook || HoursHookD2(p.Hook)));
    }

    // ---------------- 2. grammar ----------------

    private static void Step2Grammar(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 2. The grammar and the checker (spec 7.1): each fixture gives exactly one problem:");
        var bas = SpecText;
        int Problems(string text)
        {
            var s = DaytimeSchedule.Parse(text);
            return s.Problems.Count + s.Check(env.Schedule, env.Circuits, env.Library, env.RosterIds).Count;
        }
        string Replace(string from, string to)
        {
            if (!bas.Contains(from)) throw new InvalidOperationException($"the base has no \"{from}\"");
            return bas.Replace(from, to);
        }
        int clean = Problems(bas);
        // Not from 0: no morning (its look, hours and rule moved to the afternoon), so the first slot starts at 1.
        var noMorning = string.Join("\n", bas.Split('\n').Where(l => !l.StartsWith("slot: morning") && !l.StartsWith("look: morning")))
            .Replace("hours: hollis | morning", "hours: hollis | afternoon").Replace("hours: inka | morning", "hours: inka | afternoon")
            .Replace("old-gus | morning,afternoon", "old-gus | afternoon").Replace("rule: first-light morning", "rule: first-light afternoon");
        var fixtures = new (string what, string text)[]
        {
            ("slots not from 0", noMorning),
            ("slots not rising (evening from 1)", Replace("slot: evening | Evening | 2 |", "slot: evening | Evening | 1 |")),
            ("the last slot past day-time - 1 (late from 4)", Replace("slot: late | Late | 3 |", "slot: late | Late | 4 |")),
            ("a look: alpha 0.5", Replace("look: late | #26346E 0.30 |", "look: late | #26346E 0.50 |")),
            ("an unknown slot in hours:", Replace("hours: rue | late", "hours: rue | dusk")),
            ("an unknown slot in rule:", Replace("rule: first-light morning", "rule: first-light dusk")),
            ("a slot-event: on library-cup", Replace("slot-event: midnight-open | late | 1", "slot-event: library-cup | late | 1")),
            ("a slot-event: on every-era", Replace("slot-event: midnight-open | late | 1", "slot-event: every-era | late | 1")),
            ("a slot-event: on an unknown event", Replace("slot-event: midnight-open | late | 1", "slot-event: moonlight-open | late | 1")),
            ("lastcall: one-short | 30 | 26", Replace("lastcall: one-short | 30 | 25", "lastcall: one-short | 30 | 26")),
            ("last-tp on fri", Replace("lastcall: last-tp | 100 | 0 | sat", "lastcall: last-tp | 100 | 0 | fri")),
            ("binder-min 10 with binder-max 9", Replace("rule: binder-min 3", "rule: binder-min 10")),
            ("an hours: id not in the roster", Replace("hours: rue | late", "hours: nobody-at-all | late")),
            ("a band of circuits.txt without an overtime: line", Replace("overtime: Expert | 1000\n", "")),
        };
        var counts = fixtures.Select(f => (f.what, n: Problems(f.text))).ToList();
        int want = Br("grammar") ? 2 : 1;
        Check($"the base (the spec's 7.1 data) gives {clean}; each fixture gives {want}: {string.Join("; ", counts.Select(c => $"{c.what} {c.n}"))}",
            clean == 0 && counts.All(c => c.n == want));
        var noted = DaytimeSchedule.Parse(bas + "\ndusk: a key from a newer game\n");
        var problemLines = DaytimeSchedule.Parse(bas + "\ndusk: a key from a newer game\n").Problems;
        Check($"an unknown key is a note, not a problem: {noted.Notes.Count} note ({string.Join(" | ", noted.Notes)}), {problemLines.Count} problems; the rest still reads ({noted.Slots.Count} slots)",
            noted.Notes.Count == 1 && problemLines.Count == 0 && noted.Slots.Count == 4 && !noted.IsEmpty);
        // at: in shop-hours.txt names daytime.txt's slots: the texts check reports an unknown one, and a known one is no problem.
        // (ShopVoice.SlotProblems also says the speaker isn't in at a slot that doesn't exist: the unknown slot is the line that counts.)
        var atUnknown = HoursProblems("pool: footer\nat: dusk\nold-gus: A line.\n", env.Spec);
        int atKnown = HoursProblems("pool: footer\nat: late\nold-gus: A line.\n", env.Spec).Count;
        Check($"an unknown slot in shop-hours.txt's at: is reported ({string.Join(" | ", atUnknown)}); a known one isn't ({atKnown})",
            atUnknown.Count(x => x.Contains("unknown slot dusk")) == 1 && atKnown == 0);
        var empty = DaytimeSchedule.Parse("");
        var missing = DaytimeSchedule.Load(Path.Combine(env.Scratch, "no-such-folder"));
        Check($"an empty text and a missing file are Empty (IsEmpty {empty.IsEmpty}, {missing.IsEmpty}; {empty.Slots.Count} slots, {missing.Problems.Count} problems)",
            empty.IsEmpty && missing.IsEmpty && missing.Problems.Count == 0 && DaytimeSchedule.Empty.IsEmpty);
    }

    // ---------------- 3. slots ----------------

    private static void Step3Slots(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 3. The slots (spec 4.1):");
        var p = env.Save();
        var c = env.Cal(p);
        var got = new List<string>();
        for (int spent = 0; spent <= 6; spent++) { p.Calendar.Spent = spent; got.Add(c.Slot?.Id ?? "off"); }
        var want = new List<string> { "morning", "afternoon", "evening", Br("slots") ? "evening" : "late", "late", "late", "late" };
        Check($"Slot at Spent 0-6: {string.Join(", ", got)} (SlotAt agrees: {string.Join(",", Enumerable.Range(0, 7).Select(s => env.Spec.SlotAt(s).Id.Substring(0, 2)))})",
            got.SequenceEqual(want) && Enumerable.Range(0, 7).All(s => env.Spec.SlotAt(s).Id == want[s]));
        p.Calendar.Spent = 2;
        bool onLabel = c.SlotsOn && c.SlotLabel == "Evening";
        p.Calendar.FirstDay = true;
        bool offFirst = !c.SlotsOn && c.Slot == null && c.SlotLabel == "";
        p.Calendar.FirstDay = false;
        var empty = env.Cal(p, slots: false);
        bool offEmpty = !empty.SlotsOn && empty.Slot == null && empty.SlotLabel == "";
        var noCal = new GameCalendar(CalendarSchedule.Empty, p, () => true, _ => false) { Daytime = env.Spec };
        bool offCal = !noCal.SlotsOn && noCal.Slot == null;
        Check($"on at Spent 2 (\"{c.SlotLabel}\"); off on the first day ({offFirst}), with Daytime empty ({offEmpty}) and with the calendar off ({offCal})",
            onLabel && offFirst && offEmpty && offCal);
        {
            // A Locals bracket you're in holds the day past 4: "Late · running long"; out of it, plain "Late".
            var q = env.Save();
            var qc = env.Cal(q);
            q.Bracket = CalendarTest.Bracket(Brackets.LocalsKind, knockedOut: false);
            Singles(qc, 3);
            var late = qc.SlotLabel;
            qc.Count(DuelEnd.Natural, CalendarEvents.Locals);
            bool holding = qc.Holding && qc.Spent == 5 && !qc.TurnIfDue();
            var running = qc.SlotLabel;
            q.Bracket = CalendarTest.Bracket(Brackets.LocalsKind, knockedOut: true);
            var after = qc.SlotLabel;
            Check($"SlotLabel at Spent 3 \"{late}\"; Locals holding past 4 (spent {qc.Spent}, holding {holding}) \"{running}\"; knocked out (nothing holds) \"{after}\"",
                late == "Late" && holding && running == "Late · running long" && after == "Late");
        }
    }

    // ---------------- 4. overlay ----------------

    private static void Step4Overlay(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 4. The overlay on the calendar (spec 2.1, 11.1 WithOverlays):");
        var baseOpen = env.Schedule.EventFor(MidnightId);
        var open = env.Overlaid.EventFor(MidnightId);
        int wantCost = Br("overlay") ? 3 : 1;
        Check($"WithOverlays(the spec's data): the Open's cost {open?.Cost}, slots {(open == null ? "-" : string.Join(",", open.Slots))}, BaseCost {open?.BaseCost} "
              + $"(want {wantCost}, late, 3); calendar.txt's own schedule unchanged (cost {baseOpen?.Cost}, slots \"{(baseOpen == null ? "-" : string.Join(",", baseOpen.Slots))}\", BaseCost {baseOpen?.BaseCost})",
            open != null && open.Cost == wantCost && open.Slots.SequenceEqual(new[] { "late" }) && open.BaseCost == 3 && !open.WholeDay
            && baseOpen != null && baseOpen.Cost == 3 && baseOpen.Slots.Count == 0 && baseOpen.BaseCost == 0);
        var others = env.Schedule.Events.Where(e => e.Id != "midnight-open").ToList();
        var changed = others.Where(e => env.Overlaid.Events.FirstOrDefault(o => o.Id == e.Id) is not CalendarEvent o
            || o.Cost != e.Cost || o.WholeDay != e.WholeDay || o.Target != e.Target || o.Slots.Count != 0 || !o.Days.SequenceEqual(e.Days)).Select(e => e.Id).ToList();
        Check($"every other event as calendar.txt says ({others.Count}{(changed.Count > 0 ? "; changed: " + string.Join(", ", changed) : "")}); the rules carried "
              + $"(day-time {env.Overlaid.DayTime}, event-duels {env.Overlaid.EventDuels}, week-cap {env.Overlaid.WeekCap})",
            changed.Count == 0 && env.Overlaid.Events.Count == env.Schedule.Events.Count && env.Overlaid.DayTime == env.Schedule.DayTime
            && env.Overlaid.EventDuels == env.Schedule.EventDuels && env.Overlaid.WeekCap == env.Schedule.WeekCap && !env.Overlaid.IsEmpty);
        // A broken daytime.txt: the app keeps Daytime empty (11.1's LoadCalendar), so the overlay adds nothing and the calendar runs on.
        var broken = DaytimeSchedule.Parse(SpecText.Replace("slot: evening | Evening | 2 |", "slot: evening | Evening | 1 |"));
        var kept = broken.Problems.Count > 0 ? DaytimeSchedule.Empty : broken;
        var asToday = env.Schedule.WithOverlays(kept, null);
        var nullOverlay = env.Schedule.WithOverlays(null, null);
        var bo = asToday.EventFor(MidnightId);
        var p = env.Save();
        var c = env.Cal(p, kept, asToday);
        Singles(c, 1);
        c.Count(DuelEnd.Natural, MidnightId);
        Check($"a broken daytime.txt ({broken.Problems.Count} problem: {string.Join(" | ", broken.Problems.Take(2))}) is kept empty: the overlay adds nothing (the Open's cost {bo?.Cost}, "
              + $"slots \"{(bo == null ? "-" : string.Join(",", bo.Slots))}\"; a null overlay the same: {nullOverlay.EventFor(MidnightId)?.Cost}), the calendar runs (spent {c.Spent} after a single "
              + $"and the Open) with slots off ({!c.SlotsOn}) and no gate ({c.SlotBlocked(MidnightId) ?? "null"})",
            broken.Problems.Count > 0 && bo != null && bo.Cost == 3 && bo.Slots.Count == 0 && nullOverlay.EventFor(MidnightId)?.Cost == 3
            && nullOverlay.Events.Count == env.Schedule.Events.Count && c.Spent == 4 && !c.SlotsOn && c.SlotBlocked(MidnightId) == null);
        // An unreadable daytime.txt (chmod 000 in a temp folder) is one problem, never a throw: the day's parts go off, the calendar runs.
        {
            var dir = Path.Combine(env.Scratch, "unreadable");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, DaytimeSchedule.FileName);
            File.WriteAllText(file, SpecText);
            bool locked = false;
            try
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(file, UnixFileMode.None);
                    try { File.ReadAllText(file); } catch (UnauthorizedAccessException) { locked = true; } catch (IOException) { locked = true; }
                }
                if (!locked) Console.WriteLine("    (note) can't make a file unreadable here (Windows, or running as root): the unreadable-file check is skipped");
                else
                {
                    string? threw = null;
                    DaytimeSchedule? got = null;
                    try { got = DaytimeSchedule.Load(dir); } catch (Exception ex) { threw = ex.GetType().Name + ": " + ex.Message; }
                    var uc = got == null ? null : env.Cal(env.Save(), got);
                    Check($"an unreadable daytime.txt (mode 000) loads without throwing ({threw ?? "no throw"}) as one problem ({(got == null ? "-" : string.Join(" | ", got.Problems))}); "
                          + $"slots off ({uc != null && !uc.SlotsOn}), no gate ({uc?.SlotBlocked(MidnightId) ?? "null"})",
                        threw == null && got != null && got.Problems.Count == 1 && uc != null && !uc.SlotsOn && uc.SlotBlocked(MidnightId) == null);
                }
            }
            finally
            {
                if (!OperatingSystem.IsWindows()) try { File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            }
        }
        // calendar.txt's own parser fed daytime.txt's keys reports problems: proof the keys must stay in their own file.
        var keys = new[] { "slot:", "look:", "hours:", "slot-event:", "lastcall:", "overtime:", "rule: first-light", "rule: lastcall-packs" };
        var perKey = keys.Select(k =>
        {
            var lines = SpecText.Split('\n').Where(l => l.StartsWith(k)).ToList();
            var s = CalendarSchedule.Parse(env.ScheduleText + "\n" + string.Join("\n", lines) + "\n");
            return (k, n: s.Problems.Count);
        }).ToList();
        Check($"calendar.txt's parser fed daytime.txt's keys reports problems for each ({string.Join(", ", perKey.Select(x => $"{x.k} {x.n}"))}); calendar.txt alone gives {env.Schedule.Problems.Count}",
            perKey.All(x => x.n > 0) && env.Schedule.Problems.Count == 0);
    }

    // ---------------- 5. gate ----------------

    private static void Step5Gate(Action<string, bool> Check, Func<string, bool> Br, Env env, string? slotArg)
    {
        Console.WriteLine("\n 5. The Late gate (spec 4.4):");
        var p = env.Save();
        var c = env.Cal(p);
        var says = new List<string?>();
        foreach (var spent in new[] { 0, 1, 2, 3, 5 }) { p.Calendar.Spent = spent; says.Add(c.SlotBlocked(MidnightId)); }
        string? want1 = Br("gate") ? null : "Late only · in 2 time";
        Check($"SlotBlocked(\"{MidnightId}\") at Spent 0, 1, 2, 3, 5: {string.Join("; ", says.Select(s => s ?? "null"))}",
            says[0] == "Late only · in 3 time" && says[1] == want1 && says[2] == "Late only · after this duel" && says[3] == null && says[4] == null);
        var ids = env.Schedule.Events.Select(e => e.Target).Where(t => t != MidnightId).Concat(new[] { "circuit:Beginner Circuit", "" })
            .Concat(env.Circuits.TagCups.Select(CalendarEvents.TagCup)).Concat(env.Library.Cups.Select(CalendarEvents.LibraryCup)).Distinct().ToList();
        var blocked = new List<string>();
        for (int spent = 0; spent <= 5; spent++)
        {
            p.Calendar.Spent = spent;
            foreach (var id in ids) if (c.SlotBlocked(id) is string why) blocked.Add($"{id} at {spent}: {why}");
        }
        Check($"null for every other event ({ids.Count} ids x Spent 0-5){(blocked.Count > 0 ? ": " + string.Join("; ", blocked.Take(4)) : "")}", blocked.Count == 0);
        p.Calendar.Spent = 0;
        p.Calendar.FirstDay = true;
        var first = c.SlotBlocked(MidnightId);
        p.Calendar.FirstDay = false;
        var off = env.Cal(p, slots: false).SlotBlocked(MidnightId);
        var noCal = new GameCalendar(CalendarSchedule.Empty, p, () => true, _ => false) { Daytime = env.Spec }.SlotBlocked(MidnightId);
        Check($"null while slots are off: the first day ({first ?? "null"}), Daytime empty ({off ?? "null"}), the calendar off ({noCal ?? "null"})", first == null && off == null && noCal == null);
        if (slotArg != null)
        {
            var at = env.Spec.Slot(slotArg)!;
            p.Calendar.Spent = at.From;
            var rows = env.Schedule.Events.Select(e => $"{e.Id} {c.SlotBlocked(e.Target) ?? "open"}").ToList();
            Console.WriteLine($"    --slot {slotArg} (Spent {at.From}, slot {c.Slot?.Id}): {string.Join("; ", rows)}");
        }
    }

    // ---------------- 6. open ----------------

    private static void Step6Open(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 6. The Midnight Open at Late, cost 1 (spec 4.4):");
        {
            var p = env.Save();
            var c = env.Cal(p);
            Singles(c, 3);
            var gate = c.SlotBlocked(MidnightId);
            p.Bracket = Open(knockedOut: false);
            c.Count(DuelEnd.Natural, MidnightId);
            int spent = c.Spent;
            bool held = !c.TurnIfDue() && c.Holding && c.Day == 1;
            c.Count(DuelEnd.Natural, MidnightId);
            int second = c.Spent;
            p.Bracket = Open(knockedOut: true);
            c.Count(DuelEnd.Natural, MidnightId);
            bool turned = c.TurnIfDue() && c.Day == 2 && c.Spent == 0;
            int want = Br("open") ? 6 : 4;
            Check($"entered at Late (gate {gate ?? "open"}): its first counted duel spends 1 (spent {spent}), the next nothing ({second}), it holds while you're in ({held}); "
                  + $"a knock-out at Spent 4 turns the day ({turned}: day {c.Day}, slot {c.Slot?.Id})",
                gate == null && spent == want && second == 4 && held && turned && c.Slot?.Id == "morning");
            var again = c.SlotBlocked(MidnightId);
            Check($"the next Morning a new entry is refused (\"{again ?? "null"}\")", again == "Late only · in 3 time");
        }
        {
            // Entered at Late, one round won, Close up: the next Morning it resumes, spends 1, and isn't gated (it's under way).
            var p = env.Save();
            var c = env.Cal(p);
            Singles(c, 3);
            p.Bracket = Open(knockedOut: false);
            c.Count(DuelEnd.Natural, MidnightId);
            bool closed = c.CloseUp();
            bool inProgress = CalendarEvents.InProgress(p, env.Circuits, env.Library, MidnightId);
            var start = c.StartBlocked(MidnightId);
            var slot = c.Slot?.Id;
            c.Count(DuelEnd.Natural, MidnightId);
            int resumed = c.Spent;
            bool holds = c.Holding;
            Check($"Close up after entering (closed {closed}): the next Morning ({slot}) the Open is still on ({inProgress}), no weekday gate ({start ?? "null"}); its first duel "
                  + $"that day spends 1 (spent {resumed}) and holds the day ({holds})",
                closed && inProgress && slot == "morning" && start == null && resumed == 1 && holds);
        }
        {
            // An old save: a Midnight Open running, no calendarfl line, loaded in the Morning.
            var p = env.Save(day: 3, weekday: 4);
            p.Bracket = Open(knockedOut: false);
            var text = string.Join("\n", env.Lines(p)) + "\n";
            text = string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("calendarfl"))) + "\n";
            bool hasBracket = text.Split('\n').Any(l => l.StartsWith("bracket"));
            var q = env.FromText(text);
            var qc = env.Cal(q);
            bool running = q.Bracket != null && q.Bracket.Kind == Brackets.MidnightKind && CalendarEvents.InProgress(q, env.Circuits, env.Library, MidnightId);
            var slot = qc.Slot?.Id;
            int fl = q.Calendar.FirstLightDay;
            qc.Count(DuelEnd.Natural, MidnightId);
            Check($"an old-save fixture (bracket lines {hasBracket}, no calendarfl) loads with the Open running ({running}) in the {slot} (First Light unused: {fl}); its first duel "
                  + $"spends 1 (spent {qc.Spent}), holds ({qc.Holding})",
                hasBracket && !text.Contains("calendarfl") && running && slot == "morning" && fl == -1 && qc.Spent == 1 && qc.Holding);
        }
    }

    // ---------------- 7. First Light ----------------

    private static void Step7FirstLight(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 7. First Light (spec 4.3):");
        var p = env.Save(day: 2);
        var c = env.Cal(p);
        var open = new List<bool>();
        for (int spent = 0; spent <= 3; spent++) { p.Calendar.Spent = spent; open.Add(c.FirstLightOpen); }
        p.Calendar.Spent = 0;
        var day0 = env.Save(day: 0);
        bool openDay0 = env.Cal(day0).FirstLightOpen;
        var first = env.Save(day: 2, firstDay: true);
        bool openFirst = env.Cal(first).FirstLightOpen;
        bool openOff = env.Cal(p, slots: false).FirstLightOpen;
        Check($"FirstLightOpen at Spent 0-3: {string.Join(",", open)}; day 0 {openDay0}, the first day {openFirst}, slots off {openOff}",
            open.SequenceEqual(new[] { true, false, false, false }) && !openDay0 && !openFirst && !openOff);
        bool took = c.TakeFirstLight();
        int mark = p.Calendar.FirstLightDay;
        bool again = c.TakeFirstLight();
        bool wantAgain = Br("firstlight");
        Check($"TakeFirstLight once: {took} (FirstLightDay {mark}, today {c.Day}), then {again}; not offered after ({c.FirstLightOpen})",
            took && mark == c.Day && again == wantAgain && !c.FirstLightOpen);
        c.Count(DuelEnd.Conceded, null);
        bool afterConcede = !c.FirstLightOpen && p.Calendar.FirstLightDay == c.Day && c.Spent == 0;
        c.Count(DuelEnd.Left, null);
        bool afterLeft = !c.FirstLightOpen && p.Calendar.FirstLightDay == c.Day && c.Spent == 0;
        var q = env.Reload(p);
        var qc = env.Cal(q);
        bool afterReload = q.Calendar.FirstLightDay == qc.Day && !qc.FirstLightOpen && !qc.TakeFirstLight();
        Check($"a conceded ({afterConcede}) and a Left ({afterLeft}) duel after taking it don't give it back (still Morning, spent {c.Spent}); it survives a reload ({afterReload})",
            afterConcede && afterLeft && afterReload);
        Singles(qc, 1);
        bool missedAfter = qc.FirstLightMissed;
        qc.CloseUp();
        bool nextDay = qc.FirstLightOpen && !qc.FirstLightMissed;
        Singles(qc, 1);
        bool missed = qc.FirstLightMissed;
        bool missedOff = env.Cal(q, slots: false).FirstLightMissed;
        Check($"FirstLightMissed: not after it was taken ({missedAfter}); the next day it's offered again ({nextDay}); past Morning unused it's missed ({missed}); never while slots are off ({missedOff})",
            !missedAfter && nextDay && missed && !missedOff);
        var fresh = env.Save(day: 2);
        var fc = env.Cal(fresh);
        var yes = new (string? ev, CareerMode mode)[]
        {
            (null, CareerMode.Circuit), (null, CareerMode.Guest), (null, CareerMode.Ladder), (null, CareerMode.Tag), (null, CareerMode.Cup), (null, CareerMode.Final),
        };
        var no = new (string? ev, CareerMode mode)[]
        {
            (null, CareerMode.Alley), (null, CareerMode.Bracket), (null, CareerMode.Locals), (null, CareerMode.Road), (null, CareerMode.Capsule),
            (CalendarEvents.TagCup(env.Circuits.TagCups[0]), CareerMode.Tag), (CalendarEvents.LibraryCup(env.Library.Cups[0]), CareerMode.Cup),
            (CalendarEvents.EveryEra, CareerMode.Final), (MidnightId, CareerMode.Bracket), (CalendarEvents.Locals, CareerMode.Locals), (CalendarEvents.Road, CareerMode.Road),
            (CalendarEvents.Capsule, CareerMode.Capsule),
        };
        var wrongYes = yes.Where(x => !Daytime.FirstLightFor(fc, x.ev, x.mode)).Select(x => $"{x.mode}").ToList();
        var wrongNo = no.Where(x => Daytime.FirstLightFor(fc, x.ev, x.mode)).Select(x => $"{x.mode} {x.ev ?? "single"}").ToList();
        fresh.Calendar.Spent = 1;
        bool afternoon = Daytime.FirstLightFor(fc, null, CareerMode.Circuit);
        fresh.Calendar.Spent = 0;
        bool none = Daytime.FirstLightFor(null, null, CareerMode.Circuit);
        Check($"FirstLightFor true for a circuit single, a guest, a ladder seat and a won-match rematch (tag, cup, round){(wrongYes.Count > 0 ? "; false for " + string.Join(", ", wrongYes) : "")}; "
              + $"false for the alley, brackets, Locals, the Road, the capsule and every event duel{(wrongNo.Count > 0 ? "; true for " + string.Join(", ", wrongNo) : "")}; false in the Afternoon ({afternoon}) "
              + $"and with no calendar ({none})",
            wrongYes.Count == 0 && wrongNo.Count == 0 && !afternoon && !none);
    }

    // ---------------- 8. hours ----------------

    private static void Step8Hours(Action<string, bool> Check, Func<string, bool> Br, Env env, string? slotArg)
    {
        Console.WriteLine("\n 8. The hours (spec 4.2):");
        var p = env.Save();
        var c = env.Cal(p);
        string In(int spent, int weekday) { p.Calendar.Spent = spent; c.WeekdayOverride = weekday; return string.Join(",", Daytime.InNow(c)); }
        var rows = new (string what, int spent, int day, string want)[]
        {
            ("Monday Morning", 0, 0, "hollis,inka,old-gus"), ("Monday Afternoon", 1, 0, "goat-control,ines,old-gus"),
            ("Monday Evening", 2, 0, Br("hours") ? "kit,mika,moth,old-gus" : "kit,mika,old-gus"), ("Monday Late", 3, 0, "old-gus,rue"),
            ("Friday Evening", 2, 4, "kit,mika,moth,old-gus"), ("Friday Late", 5, 4, "moth,old-gus,rue"), ("Saturday Late", 3, 5, "old-gus,rue"),
        };
        var got = rows.Select(r => (r.what, got: In(r.spent, r.day), r.want)).ToList();
        c.WeekdayOverride = null;
        p.Calendar.Spent = 0;
        bool offEmpty = Daytime.InNow(env.Cal(p, slots: false)).Count == 0 && Daytime.InNow(null).Count == 0;
        p.Calendar.FirstDay = true;
        bool offFirst = Daytime.InNow(c).Count == 0;
        p.Calendar.FirstDay = false;
        Check($"InNow by slot and weekday (ordinal order): {string.Join("; ", got.Select(g => $"{g.what} {g.got}"))}; nobody while slots are off ({offEmpty}, first day {offFirst})",
            got.All(g => g.got == g.want) && offEmpty && offFirst);
        if (slotArg != null)
        {
            var at = env.Spec.Slot(slotArg)!;
            p.Calendar.Spent = at.From;
            var week = Enumerable.Range(0, 7).Select(d => { c.WeekdayOverride = d; return $"{GameCalendar.ShortName(d)} {string.Join(",", Daytime.InNow(c))}"; }).ToList();
            c.WeekdayOverride = null;
            Console.WriteLine($"    --slot {slotArg}: in now by weekday: {string.Join("; ", week)}");
        }
        // An at: pool plays only in its slot; never while slots are off.
        var voice = ShopVoice.Parse("pool: footer\nat: late\nold-gus: A late line.\n");
        string? slot = null;
        voice.Slot = () => slot;
        var circuits = env.Circuits;
        var fill = new Dictionary<string, string>();
        var heard = new List<string>();
        foreach (var s in new[] { "morning", "afternoon", "evening", "late" })
        {
            slot = s;
            var probe = new Profile();
            if (voice.Pick("footer", probe, circuits, fill) != null) heard.Add(s);
        }
        slot = null;
        bool offNull = voice.Pick("footer", new Profile(), circuits, fill) == null;
        slot = "";
        bool offBlank = voice.Pick("footer", new Profile(), circuits, fill) == null;
        voice.Slot = null;
        bool offUnset = voice.Pick("footer", new Profile(), circuits, fill) == null;
        var plain = ShopVoice.Parse("pool: footer\nold-gus: Any time.\n");
        plain.Slot = () => "late";
        bool ungated = plain.Pick("footer", new Profile(), circuits, fill) != null;
        Check($"an at: late pool plays only in its slot (heard in: {string.Join(",", heard)}); never while slots are off (Slot null {offNull}, \"\" {offBlank}, unset {offUnset}); "
              + $"a pool without at: plays in any slot ({ungated})",
            heard.SequenceEqual(new[] { "late" }) && offNull && offBlank && offUnset && ungated);
        // Merge: the shop-hours pools join shop.txt's under the same hooks.
        var a = ShopVoice.Parse("pool: footer\nold-gus: From shop.txt.\n");
        a.Merge(ShopVoice.Parse("pool: footer\nat: late\nold-gus: From shop-hours.txt.\n"));
        a.Slot = () => "late";
        var pa = new Profile();
        var lines = new List<string?> { a.Pick("footer", pa, circuits, fill)?.Text, a.Pick("footer", pa, circuits, fill)?.Text };
        Check($"Merge adds the other file's pools under the same hook (two footers heard at Late: {string.Join(" / ", lines)}); SlotTurnHook is \"{ShopVoice.SlotTurnHook}\"",
            lines.Contains("From shop.txt.") && lines.Contains("From shop-hours.txt.") && ShopVoice.SlotTurnHook == "slotturn");
        // A speaker out of hours never plays, even in the pool's slot (ShopVoice.SpeakerIn bound to Daytime.IsIn, as the app binds it).
        var q = env.Save();
        var qc = env.Cal(q);
        var hollis = ShopVoice.Parse("pool: footer\nat: morning,late\nhollis: The Library opens at nine.\n");
        hollis.Slot = () => qc.Slot?.Id;
        hollis.SpeakerIn = id => Daytime.IsIn(qc, id);
        var spoke = new List<string>();
        foreach (var spent in new[] { 0, 3 }) { q.Calendar.Spent = spent; if (hollis.Pick("footer", new Profile(), circuits, fill) != null) spoke.Add(qc.Slot!.Id); }
        Check($"a speaker out of hours never plays, even in the pool's slot: Hollis (Morning hours) in a pool at morning,late speaks in: {string.Join(",", spoke)}; "
              + $"IsIn: hollis at Late {Daytime.IsIn(qc, "hollis")}, a character with no hours: {Daytime.IsIn(qc, "vera")}",
            spoke.SequenceEqual(new[] { "morning" }) && !Daytime.IsIn(qc, "hollis") && Daytime.IsIn(qc, "vera"));
        // A pool whose speaker is out at its at: is reported (ShopVoice.SlotProblems, which --texts-check runs).
        var outLate = HoursProblems("pool: footer\nat: late\nhollis: A late line.\n", env.Spec);
        var outMorning = HoursProblems("pool: footer\nat: morning\nmoth: A lantern line.\n", env.Spec);
        var inLate = HoursProblems("pool: footer\nat: late\nday: fri\nmoth: A lantern line.\n", env.Spec);
        var inGus = HoursProblems("pool: footer\nat: morning,late\nold-gus: Any part.\n", env.Spec);
        var noHours = HoursProblems("pool: footer\nat: late\nvera: No hours kept.\n", env.Spec);
        Check($"a pool whose speaker is out is reported: Hollis at Late ({string.Join(" | ", outLate)}), Moth in the Morning ({string.Join(" | ", outMorning)}); "
              + $"Moth at Late ({inLate.Count}), Gus Morning and Late ({inGus.Count}) and a character with no hours: line ({noHours.Count}) are fine",
            outLate.Count == 1 && outMorning.Count == 1 && inLate.Count == 0 && inGus.Count == 0 && noHours.Count == 0);
    }

    // ---------------- 9. save ----------------

    private static void Step9Save(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 9. The save (spec 9):");
        var p = env.Save(day: 5);
        var c = env.Cal(p);
        c.TakeFirstLight();
        var lines = env.Lines(p).Where(l => l.StartsWith("calendarfl")).ToList();
        var q = env.Reload(p);
        Check($"calendarfl round-trips (written \"{string.Join(" | ", lines)}\"; loaded FirstLightDay {q.Calendar.FirstLightDay})",
            lines.SequenceEqual(new[] { "calendarfl 5" }) && q.Calendar.FirstLightDay == 5);
        var stale = env.Save(day: 6);
        stale.Calendar.FirstLightDay = 5;
        var staleLines = env.Lines(stale).Where(l => l.StartsWith("calendarfl")).ToList();
        var staleBack = env.Reload(stale);
        Check($"today's only: a mark from yesterday writes nothing ({staleLines.Count} lines) and doesn't block today (FirstLightOpen {env.Cal(staleBack).FirstLightOpen})",
            staleLines.Count == 0 && env.Cal(staleBack).FirstLightOpen);
        var plain = new Profile();
        var p1 = Path.Combine(env.Scratch, "plain-1.txt");
        var p2 = Path.Combine(env.Scratch, "plain-2.txt");
        plain.Save(p1, backup: false);
        Profile.Load(p1)!.Save(p2, backup: false);
        int written = File.ReadAllLines(p1).Count(l => l.StartsWith(CalendarState.Prefix)) + (Br("save") ? 1 : 0);
        Check($"a default state writes nothing ({written} calendar lines; FirstLightDay {new CalendarState().FirstLightDay}, IsDefault {new CalendarState().IsDefault}) and re-saves byte-identical "
              + $"({File.ReadAllText(p1) == File.ReadAllText(p2)})",
            written == 0 && new CalendarState().FirstLightDay == -1 && new CalendarState().IsDefault && File.ReadAllText(p1) == File.ReadAllText(p2));
        var text = string.Join("\n", env.Lines(p).Where(l => !l.StartsWith("calendarfl"))) + "\n";
        var older = env.FromText(text);
        var oc = env.Cal(older);
        Check($"an older-build fixture (calendarfl removed) loads with First Light unused (FirstLightDay {older.Calendar.FirstLightDay}, offered {oc.FirstLightOpen}, day {older.Calendar.Day})",
            older.Calendar.FirstLightDay == -1 && oc.FirstLightOpen && older.Calendar.Day == 5);
    }

    // ---------------- 10. wiring ----------------

    /// <summary>
    /// Every CoinToss( call in DuelController*.cs (not *Check.cs), classified (spec 4.3): its file, a pattern on the call's text, how many
    /// calls it names, whether First Light covers it (it must pass FirstLightToss; else it must not), and the CareerMode it must name if it
    /// names one. A call no row names, or two rows name, fails the step: a new toss has to be put on one list or the other.
    /// </summary>
    internal static readonly (string name, string file, string pattern, int count, bool covered, string? mode)[] TossSites =
    {
        ("circuit match", "DuelController.cs", @"\(\)\s*=>\s*StartCampaignDuel\(", 1, true, "Circuit"),
        ("Tag Cup match", "DuelController.cs", @"\(\)\s*=>\s*StartCampaignTag\(", 1, true, "Tag"),
        ("Library cup match", "DuelController.cs", @"\(\)\s*=>\s*StartCupDuel\(", 1, true, "Cup"),
        ("Every Era round", "DuelController.cs", @"\(\)\s*=>\s*StartRoundDuel\(", 1, true, "Final"),
        ("board's Rematch", "DuelController.cs", @",\s*again\s*,", 1, true, null),
        ("guest (one on one, tag)", "DuelController.Guests.cs", @"\(\)\s*=>\s*StartGuestDuel\(", 2, true, "Guest"),
        ("Ladder seat", "DuelController.Ladder.cs", @"\(\)\s*=>\s*StartLadderDuel\(", 1, true, "Ladder"),
        ("alley table", "DuelController.Alley.cs", @"StartAlleyDuel\(", 1, false, null),
        ("bracket game 1 and games 2-3", "DuelController.Brackets.cs", @"\bStartBracketDuel\b", 2, false, null),
        ("watched bracket final", "DuelController.Brackets.cs", @"^CoinToss\(Name\(", 1, false, null),
        ("Weekend Cup round or cut match", "DuelController.Weekend.cs", @"\bStartCupDuelNow\b", 1, false, null),
        ("Road", "DuelController.Road.cs", @"NewDuel\(\)", 1, false, null),
        // Gus's Time Capsule (CAPSULE-BUILD-SPEC 3.3, 4.2): a tape's toss is its own rule (a coin, or the seat calls it), never First Light's.
        ("Gus's Time Capsule", "DuelController.Capsule.cs", @"NewDuel\(\)", 1, false, null),
        ("show duel", "DuelController.Show.cs", @"\.Handle\b", 1, false, null),
        ("free play Start/Random", "DuelController.cs", @"^CoinToss\(SideName\(0\)", 1, false, null),
        ("free play tag lineup", "DuelController.cs", @"lineup\.Decks", 1, false, null),
        ("free play picked sides", "DuelController.cs", @"^CoinToss\(Describe\(0\)", 1, false, null),
    };

    /// <summary>The files where SlotBlocked( may appear, and those where it must (the declaration's wrapper and the Enter gate).</summary>
    internal static readonly string[] SlotBlockedAllowed = { "CampaignState.Calendar.cs", "BracketScreen.cs", "DuelController.Brackets.cs" };
    internal static readonly string[] SlotBlockedRequired = { "CampaignState.Calendar.cs", "BracketScreen.cs" };

    private static readonly Regex DayReadRx = new Regex(@"\b(SlotBlocked|SlotsOn|SlotLabel|SlotAt|DaytimeSchedule|DaySlot|InNow|FirstLight\w*)\b|\bCalendar\??\.Slot\b|\.Slot\??\.(Id|Name|From|Line)\b|\.Daytime\b|\bDaytime\.",
        RegexOptions.Compiled);

    /// <summary>The source without // comments (strings kept; good enough for a scan of names).</summary>
    internal static string NoComments(string source) =>
        string.Join("\n", source.Split('\n').Select(l => { int at = l.IndexOf("//", StringComparison.Ordinal); return at < 0 || l.Substring(0, at).Count(ch => ch == '"') % 2 == 1 ? l : l.Substring(0, at); }));

    /// <summary>The calls of <paramref name="name"/>( in a file (not its declaration): line and the call's text with its arguments.</summary>
    internal static List<(int line, string text)> CallsOf(string source, string name)
    {
        var calls = new List<(int, string)>();
        foreach (Match m in Regex.Matches(source, $@"(?<![\w]){Regex.Escape(name)}\("))
        {
            int lineStart = source.LastIndexOf('\n', Math.Max(0, m.Index - 1)) + 1;
            var before = source.Substring(lineStart, m.Index - lineStart);
            if (Regex.IsMatch(before, @"\b(public|private|internal|protected)\b") || Regex.IsMatch(before, @"\b(void|bool|string\??|int)\s*$")) continue;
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

    /// <summary>Whether a toss call passes FirstLightToss: inline, or through an identifier assigned from it within the 40 lines above.</summary>
    private static (bool passes, string? mode) PassesFirstLight(string source, int line, string call)
    {
        var inline = Regex.Match(call, @"FirstLightToss\(([^;]*)");
        if (inline.Success) return (true, Regex.Match(inline.Groups[1].Value, @"CareerMode\.(\w+)") is { Success: true } im ? im.Groups[1].Value : null);
        var arg = Regex.Match(call, @"leftChooses:\s*!?\s*([A-Za-z_]\w*)");
        if (!arg.Success) return (false, null);
        var ident = arg.Groups[1].Value;
        var lines = source.Split('\n');
        for (int l = line - 1; l >= 0 && l >= line - 41; l--)
        {
            if (l >= lines.Length) continue;
            var a = Regex.Match(lines[l], $@"\b{Regex.Escape(ident)}\s*=\s*(.*FirstLightToss\(.*)$");
            if (a.Success) return (true, Regex.Match(a.Groups[1].Value, @"CareerMode\.(\w+)") is { Success: true } am ? am.Groups[1].Value : null);
        }
        return (false, null);
    }

    /// <summary>
    /// Step 10's scan (spec 12.1): <paramref name="ui"/> is every unity/Assets/Scripts .cs file by name (not *Check.cs), <paramref name="engine"/>
    /// Camp/Brackets.cs, GradeEconomy.cs, MothsVan.cs and Profile.cs. Empty when every rule holds.
    /// </summary>
    internal static List<CalendarTest.Finding> WiringFindings(IReadOnlyDictionary<string, string> ui, IReadOnlyDictionary<string, string> engine)
    {
        var found = new List<CalendarTest.Finding>();
        var clean = ui.ToDictionary(kv => kv.Key, kv => NoComments(kv.Value));
        // TakeFirstLight( only in CampaignState.Calendar.cs, and there (the toss screen's FirstLightToss takes it and saves).
        foreach (var (file, text) in clean)
        {
            int n = CallsOf(text, "TakeFirstLight").Count;
            if (n > 0 && file != "CampaignState.Calendar.cs") found.Add(new CalendarTest.Finding("take", file, $"{file}: {n} TakeFirstLight( call(s) outside CampaignState.Calendar.cs"));
        }
        if (!clean.TryGetValue("CampaignState.Calendar.cs", out var calendarUi) || CallsOf(calendarUi, "TakeFirstLight").Count == 0)
            found.Add(new CalendarTest.Finding("take", "CampaignState.Calendar.cs", "CampaignState.Calendar.cs: no TakeFirstLight( call (FirstLightToss must take it)"));
        // SlotBlocked( only in the three files, and in the two that must gate.
        foreach (var (file, text) in clean)
        {
            int n = Regex.Matches(text, @"\bSlotBlocked\(").Count;
            if (n > 0 && !SlotBlockedAllowed.Contains(file)) found.Add(new CalendarTest.Finding("slotblocked", file, $"{file}: {n} SlotBlocked( outside {string.Join(", ", SlotBlockedAllowed)}"));
        }
        foreach (var file in SlotBlockedRequired)
            if (!clean.TryGetValue(file, out var t) || !Regex.IsMatch(t, @"\bSlotBlocked\("))
                found.Add(new CalendarTest.Finding("slotblocked", file, $"{file}: no SlotBlocked( ({(file == "BracketScreen.cs" ? "the Enter gate" : "the wrapper over Calendar.SlotBlocked")})"));
        // Every toss is on a list: covered ones pass FirstLightToss (with their own CareerMode when they name one), the others don't.
        var tosses = clean.Where(kv => kv.Key.StartsWith("DuelController", StringComparison.Ordinal))
            .SelectMany(kv => CallsOf(kv.Value, "CoinToss").Select(c => (file: kv.Key, c.line, c.text))).ToList();
        var bySite = TossSites.ToDictionary(x => x.name, _ => 0);
        foreach (var t in tosses)
        {
            var rows = TossSites.Where(x => x.file == t.file && Regex.IsMatch(t.text, x.pattern)).ToList();
            var head = t.text.Length > 60 ? t.text.Substring(0, 60) + "..." : t.text;
            if (rows.Count != 1)
            {
                found.Add(new CalendarTest.Finding("unclassified", t.file, rows.Count == 0
                    ? $"{t.file}:{t.line}: a toss on neither list (covered by First Light or not): {head}"
                    : $"{t.file}:{t.line}: a toss on {rows.Count} lists ({string.Join(", ", rows.Select(r => r.name))}): {head}"));
                continue;
            }
            var site = rows[0];
            bySite[site.name]++;
            var where = $"toss {site.name}";
            var (passes, named) = PassesFirstLight(clean[t.file], t.line, t.text);
            if (site.covered && !passes) found.Add(new CalendarTest.Finding("toss", where, $"{t.file}:{t.line}: the {site.name} toss doesn't pass FirstLightToss"));
            else if (site.covered && site.mode != null && named != null && named != site.mode)
                found.Add(new CalendarTest.Finding("toss", where, $"{t.file}:{t.line}: the {site.name} toss passes FirstLightToss with CareerMode.{named} (want {site.mode})"));
            else if (!site.covered && passes)
                found.Add(new CalendarTest.Finding("untoss", where, $"{t.file}:{t.line}: the {site.name} toss passes FirstLightToss (First Light doesn't cover it)"));
        }
        foreach (var site in TossSites.Where(x => bySite[x.name] != x.count))
            found.Add(new CalendarTest.Finding("toss", $"toss {site.name}", $"{site.file}: {bySite[site.name]} {site.name} toss(es) (want {site.count})"));
        // No slot, hours or First Light read in the bracket code, the Sell desk / used market, the van or SellPrice.
        foreach (var (file, text) in engine)
        {
            var scan = NoComments(text);
            if (file == "Profile.cs") scan = string.Join("\n", scan.Split('\n').Where(l => l.Contains(" SellPrice(")));
            var hit = DayReadRx.Match(scan);
            if (hit.Success) found.Add(new CalendarTest.Finding("price", file, $"{file}: reads {hit.Value}{(file == "Profile.cs" ? " in SellPrice" : "")}"));
        }
        return found;
    }

    /// <summary>A fixture of the files with every form right (what parts D1 and E1 are to write); the probe breaks it one form at a time.</summary>
    private static Dictionary<string, string> GoodUi() => new Dictionary<string, string>
    {
        ["CampaignState.Calendar.cs"] =
            "public bool FirstLightToss(string? eventId, CareerMode mode)\n{\n if (!Daytime.FirstLightFor(Calendar, eventId, mode)) return false;\n Calendar!.TakeFirstLight();\n Save();\n return true;\n}\n"
            + "public string? SlotBlocked(string eventId) => Calendar?.SlotBlocked(eventId);\n",
        ["BracketScreen.cs"] = "void EnterAlleyClicked() { if (_campaign.SlotBlocked(CalendarEvents.Bracket(kind)) is string late) { Refuse(late); return; } Enter(); }\n",
        ["DuelController.Brackets.cs"] =
            "void Versus() { var gate = _campaign.SlotBlocked(eventId); CoinToss(\"You\", who.Name, deck, them.Deck, StartBracketDuel, measured: MeasuredToss(x)); }\n"
            + "void Final() { CoinToss(\"You\", who.Name, deck, d, StartBracketDuel, leftChooses: youChoose, game: game); }\n"
            + "void W() { CoinToss(Name(a), Name(bb), Plays(l), Plays(r), () => { Go(); }, youChoose: false); }\n",
        ["DuelController.cs"] =
            "void C() { CoinToss(\"You\", m.Character.Name, d, m.Deck, () => StartCampaignDuel(circuit, match),\n    measured: CircuitToss(k), leftChooses: _campaign.FirstLightToss(null, CareerMode.Circuit) ? true : null); }\n"
            + "void T() { CoinToss($\"You & {partner.Name}\", $\"{a.Name} & {b.Name}\", d, lead.Deck, () => StartCampaignTag(cup, match, partnerId),\n    tag: true, measured: CircuitToss(k), leftChooses: _campaign.FirstLightToss(tagEvent, CareerMode.Tag) ? true : null); }\n"
            + "void U() { CoinToss(\"You\", m.Character.Name, d, m.Deck, () => StartCupDuel(cup, match), measured: MeasuredToss(x), leftChooses: _campaign.FirstLightToss(cupEvent, CareerMode.Cup) ? true : null); }\n"
            + "void R() { CoinToss(\"You\", m.Character.Name, d, m.Deck, () => StartRoundDuel(round), measured: MeasuredToss(x), leftChooses: _campaign.FirstLightToss(roundEvent, CareerMode.Final) ? true : null); }\n"
            + "void F() { CoinToss(SideName(0), SideName(1), a, b, () => NewDuel(), youChoose: x); }\n"
            + "void P() { CoinToss(Team(0, 1), Team(2, 3), lineup.Decks[0], lineup.Decks[2], () => { NewDuel(null, lineup); }, youChoose: true); }\n"
            + "void Q() { CoinToss(Describe(0).Name, Describe(1).Name, a, b, () => { NewDuel(); }, youChoose: x); }\n"
            + "void Re() { Action again = () => StartCampaignDuel(c, m);\n CoinToss(TeamName(0), TeamName(1), a, b, again, youChoose: _human != null,\n    tag: _tag != null, measured: measured, leftChooses: FirstLight(evt, () => _campaign.FirstLightToss(evt, mode))); }\n",
        ["DuelController.Guests.cs"] =
            "void G() { CoinToss(\"You\", g.Character.Name, d, t, () => StartGuestDuel(g, false, \"\", circuit), measured: MeasuredToss(k), leftChooses: _campaign.FirstLightToss(null, CareerMode.Guest) ? true : null); }\n"
            + "void H() { CoinToss($\"You & {p.Name}\", $\"{g.Character.Name} & {g.Partner.Name}\", d, g.Deck, () => StartGuestDuel(g, true, p.Id, circuit),\n    tag: true, leftChooses: _campaign.FirstLightToss(null, CareerMode.Guest) ? true : null); }\n",
        ["DuelController.Ladder.cs"] = "void L() { CoinToss(\"You\", seat.Character.Name, d, t, () => StartLadderDuel(key), leftChooses: _campaign.FirstLightToss(null, CareerMode.Ladder) ? true : null); }\n",
        ["DuelController.Alley.cs"] = "void A() { CoinToss(\"You\", o.Handle, deckName, theirDeck, () => StartAlleyDuel(table, o)); }\n",
        ["DuelController.Weekend.cs"] = "void W() { CoinToss(\"You\", who.Name, deckName, them.Deck, StartCupDuelNow, leftChooses: leftChooses, game: game); }\n",
        ["DuelController.Road.cs"] = "void R() { CoinToss(\"You\", opponent.Name, a.Deck, deck, () => NewDuel()); }\n",
        ["DuelController.Capsule.cs"] = "void C() { CoinToss(\"You\", seat.Opponent.Name, CampaignState.CapsuleYourDeck, CampaignState.CapsuleSeatDeck, () => NewDuel()); }\n",
        ["DuelController.Show.cs"] = "void S() { CoinToss(a.Handle, b.Handle, x, y, () => { Go(); }); }\n",
    };

    private static Dictionary<string, string> GoodEngine() => new Dictionary<string, string>
    {
        ["Brackets.cs"] = "public static string? EnterBlocked(Profile profile, AlleyData data, string kind) { if (profile.Bracket != null) return \"running\"; return null; }\n",
        ["GradeEconomy.cs"] = "public static int Sell(Profile profile, CardCopy copy) { int price = profile.Collection.SellPrice(copy); return listing.Slot + price; }\n",
        ["MothsVan.cs"] = "public static int Buy(Profile profile, Listing listing) => profile.VanUsedSold.Contains(listing.Slot) ? -1 : listing.Price;\n",
        ["Profile.cs"] = "public int SellPrice(CardCopy copy) => copy.IsKeepsake ? 0 : Math.Min(Value(copy) / 4, copy.Paid / 2);\npublic CalendarState Calendar = new CalendarState();\n",
    };

    private static void Step10Wiring(Action<string, bool> Check, Func<string, bool> Br, string root)
    {
        Console.WriteLine("\n 10. The wiring (a source scan of unity/Assets/Scripts and the price code; spec 4.3, 4.4, 8.1, 12.1):");
        var scripts = Path.Combine(root, "unity", "Assets", "Scripts");
        var ui = Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetFileName(f).EndsWith("Check.cs", StringComparison.Ordinal))
            .GroupBy(f => Path.GetFileName(f)!).ToDictionary(g => g.Key, g => string.Join("\n", g.Select(File.ReadAllText)));
        var engineDir = Path.Combine(root, "src", "Ygo.Engine", "Campaign");
        var engine = new[] { "Brackets.cs", "GradeEconomy.cs", "MothsVan.cs", "Profile.cs" }.ToDictionary(f => f, f => File.ReadAllText(Path.Combine(engineDir, f)));
        var found = WiringFindings(ui, engine);
        void Group(string what, params string[] kinds)
        {
            var mine = found.Where(f => kinds.Contains(f.Kind)).ToList();
            Check(what + (mine.Count > 0 ? ": " + string.Join("; ", mine.Select(f => f.Message)) : ""), mine.Count == 0);
        }
        Console.WriteLine($"    ({ui.Count} files scanned under unity/Assets/Scripts, *Check.cs aside; Camp/Brackets.cs, GradeEconomy.cs, MothsVan.cs, Profile.SellPrice)");
        Group("TakeFirstLight( only in CampaignState.Calendar.cs (FirstLightToss), and there", "take");
        Group($"SlotBlocked( only in {string.Join(", ", SlotBlockedAllowed)}; present in {string.Join(" and ", SlotBlockedRequired)} (the Enter gate)", "slotblocked");
        Group("no slot, hours or First Light read in Camp/Brackets.cs, GradeEconomy.cs (the Sell desk, the used market), MothsVan.cs or Profile.SellPrice", "price");
        Console.WriteLine($"    (tosses: {string.Join("; ", TossSites.Select(x => $"{x.name} {(x.covered ? "covered" : "not")}"))})");
        Group("every CoinToss( in DuelController*.cs is on a list: the circuit, Tag Cup, Library cup, Every Era, the board's Rematch, guest (x2) and Ladder tosses pass "
              + "FirstLightToss (with their own CareerMode when named); the alley, bracket (games 1-3), watched final, Road, show and free-play tosses don't; none unlisted",
            "toss", "untoss", "unclassified");

        // The probe: the right forms pass; each wrong form is caught, and only it.
        var good = WiringFindings(GoodUi(), GoodEngine());
        var probes = new (string what, Action<Dictionary<string, string>, Dictionary<string, string>> make, string kind, string where)[]
        {
            ("TakeFirstLight in a DuelController", (u, e) => u["DuelController.Ladder.cs"] += "void X() { _campaign.Calendar?.TakeFirstLight(); }\n", "take", "DuelController.Ladder.cs"),
            ("no TakeFirstLight in CampaignState.Calendar.cs", (u, e) => u["CampaignState.Calendar.cs"] = u["CampaignState.Calendar.cs"].Replace(" Calendar!.TakeFirstLight();\n", ""), "take", "CampaignState.Calendar.cs"),
            ("SlotBlocked in the van's screen", (u, e) => u["MothsVanScreen.cs"] = "void B() { if (_campaign.SlotBlocked(\"x\") != null) return; }\n", "slotblocked", "MothsVanScreen.cs"),
            ("no gate in BracketScreen.cs", (u, e) => u["BracketScreen.cs"] = "void EnterAlleyClicked() { Enter(); }\n", "slotblocked", "BracketScreen.cs"),
            ("the circuit toss without FirstLightToss", (u, e) => u["DuelController.cs"] = u["DuelController.cs"].Replace(", leftChooses: _campaign.FirstLightToss(null, CareerMode.Circuit) ? true : null", ""), "toss", "toss circuit match"),
            ("the board's Rematch toss without First Light", (u, e) => u["DuelController.cs"] = u["DuelController.cs"].Replace(", leftChooses: FirstLight(evt, () => _campaign.FirstLightToss(evt, mode))", ""), "toss", "toss board's Rematch"),
            ("a new toss on neither list", (u, e) => u["DuelController.Ladder.cs"] += "void N() { CoinToss(\"You\", x, d, t, () => StartSomethingNew()); }\n", "unclassified", "DuelController.Ladder.cs"),
            ("the watched final passing FirstLightToss", (u, e) => u["DuelController.Brackets.cs"] = u["DuelController.Brackets.cs"].Replace("youChoose: false); }", "youChoose: false, leftChooses: _campaign.FirstLightToss(null, CareerMode.Bracket) ? true : null); }"), "untoss", "toss watched bracket final"),
            ("the guest tag toss without FirstLightToss", (u, e) => u["DuelController.Guests.cs"] = u["DuelController.Guests.cs"].Replace("tag: true, leftChooses: _campaign.FirstLightToss(null, CareerMode.Guest) ? true : null", "tag: true"), "toss", "toss guest (one on one, tag)"),
            ("the ladder toss passing another mode", (u, e) => u["DuelController.Ladder.cs"] = u["DuelController.Ladder.cs"].Replace("CareerMode.Ladder", "CareerMode.Alley"), "toss", "toss Ladder seat"),
            ("the round rematch's toss gone", (u, e) => u["DuelController.cs"] = u["DuelController.cs"].Replace("void R() { CoinToss(\"You\", m.Character.Name, d, m.Deck, () => StartRoundDuel(round), measured: MeasuredToss(x), leftChooses: _campaign.FirstLightToss(roundEvent, CareerMode.Final) ? true : null); }\n", ""), "toss", "toss Every Era round"),
            ("the alley toss passing FirstLightToss", (u, e) => u["DuelController.Alley.cs"] = u["DuelController.Alley.cs"].Replace("StartAlleyDuel(table, o));", "StartAlleyDuel(table, o), leftChooses: _campaign.FirstLightToss(null, CareerMode.Alley) ? true : null);"), "untoss", "toss alley table"),
            ("the bracket final passing FirstLightToss", (u, e) => u["DuelController.Brackets.cs"] = u["DuelController.Brackets.cs"].Replace("leftChooses: youChoose, game: game", "leftChooses: _campaign.FirstLightToss(null, CareerMode.Bracket) ? true : null, game: game"), "untoss", "toss bracket game 1 and games 2-3"),
            ("the bracket code reading the slot", (u, e) => e["Brackets.cs"] += "static bool Late(GameCalendar c) => c.Slot?.Id == \"late\";\n", "price", "Brackets.cs"),
            ("the Sell desk reading SlotsOn", (u, e) => e["GradeEconomy.cs"] += "static int Deal(GameCalendar c) => c.SlotsOn ? 1 : 0;\n", "price", "GradeEconomy.cs"),
            ("the van reading who is in", (u, e) => e["MothsVan.cs"] += "static int Deal(GameCalendar c) => Daytime.InNow(c).Count;\n", "price", "MothsVan.cs"),
            ("SellPrice reading the slot", (u, e) => e["Profile.cs"] = "public int SellPrice(CardCopy copy) => Calendar.Slot == null ? 0 : copy.Paid / 2;\n", "price", "Profile.cs"),
            ("a toss through a variable (a right form: no finding)", (u, e) => u["DuelController.Ladder.cs"] = "void L() {\n bool call = _campaign.FirstLightToss(null, CareerMode.Ladder);\n CoinToss(\"You\", n, d, t, () => StartLadderDuel(key), leftChooses: call ? true : null); }\n", "", ""),
            ("a comment naming TakeFirstLight (a right form: no finding)", (u, e) => u["DuelController.cs"] += "// FirstLightToss calls TakeFirstLight() and saves.\n", "", ""),
        };
        var missed = new List<string>();
        foreach (var (what, make, kind, where) in probes)
        {
            var (u, e) = (GoodUi(), GoodEngine());
            make(u, e);
            var got = WiringFindings(u, e);
            if (kind.Length == 0 ? got.Count != 0 : !(got.Count == 1 && got[0].Kind == kind && got[0].Where == where))
                missed.Add($"{what}: {(got.Count == 0 ? "not caught" : string.Join(" + ", got.Select(g => $"{g.Kind} {g.Where}")))}");
        }
        if (Br("wiring")) missed.Add("(the broken expectation: a form not caught)");
        Check($"a probe file shows each form caught: the right forms give {good.Count} findings{(good.Count > 0 ? " (" + string.Join("; ", good.Select(g => g.Message)) + ")" : "")}; "
              + $"{probes.Length - missed.Count} of {probes.Length} forms judged right (each wrong one caught alone; a toss through a variable and a comment pass){(missed.Count > 0 ? ": " + string.Join("; ", missed) : "")}",
            good.Count == 0 && missed.Count == 0);
    }

    // ================ Stage D2: Last call and Overtime (spec 5, 9, 10, 12.1 steps 11-16) ================

    /// <summary>The five Last call kinds, in 7.1's order.</summary>
    internal static readonly string[] Kinds = { LastCall.OneShort, LastCall.BoxEnd, LastCall.Bag, LastCall.Binder, LastCall.LastTp };

    /// <summary>8.2's sink by kind, written out here (not read from <see cref="LastCall.SinkOf"/>, so a wrong one fails).</summary>
    internal static string WantSink(string kind) => kind switch
    {
        "one-short" => "lastcall.card",
        "binder" => "lastcall.binder",
        _ => "packs.lastcall",
    };

    internal static readonly string[] LastCallSinks = { "lastcall.card", "lastcall.binder", "packs.lastcall" };

    /// <summary>An offer as one comparable line: day, kind, price, bought, payload ("none" for null).</summary>
    internal static string Sig(LastCallOffer? o) => o == null ? "none" : $"{o.Day} {o.Kind} {o.Price} {(o.Bought ? 1 : 0)} {o.Payload}";

    /// <summary>Close up's two D2 clauses (spec 5.3).</summary>
    internal const string LastCallClause = "Gus's last call goes with it.", OvertimeClause = "Your overtime goes with it.";

    /// <summary>The card data and the shop for steps 11-16 (and the arbitrage's D loops): the shipped catalog, featured shelves and Tournament shelf.</summary>
    internal sealed class Two
    {
        public readonly ICardDataProvider Cards;
        public readonly PrintingIndex Printings;
        public readonly PackCatalog Catalog;
        public readonly FeaturedShelves Featured;
        public readonly TournamentShelf Tournament;
        private readonly Env _env;
        private Deck? _short;

        public Two(Env env)
        {
            _env = env;
            Cards = SqliteCardDatabase.LoadFolder(Path.Combine(env.Root, "vendor", "BabelCDB"));
            Printings = PrintingIndex.Load(Path.Combine(env.Root, "unity", "Assets", "StreamingAssets", "printings.bin"));
            Catalog = new PackCatalog(Printings, Cards);
            Featured = FeaturedShelves.Load(Path.Combine(env.CampaignDir, FeaturedShelves.FileName));
            Tournament = new TournamentShelf(Printings, CalendarTest.GameCards(env.Root), env.Schedule.TournamentPrice);
        }

        public Rarity Commonest(uint code) => Printings.Commonest(code, Cards.Get(code)?.Alias ?? 0);
        public int FirstYear(uint code) => Printings.FirstYear(code, Cards.Get(code)?.Alias ?? 0);

        /// <summary>The collection's price hooks, as the app sets them (a loaded save needs them again).</summary>
        public Profile Attach(Profile p)
        {
            p.Collection.CommonestOf = Commonest;
            p.Collection.Printings = Printings;
            return p;
        }

        /// <summary>A post-game save (every circuit cleared: every set to the last era on sale) on day/weekday, with DP to spend.</summary>
        public Profile Rich(int day, int weekday, uint salt = 0xDA72)
        {
            var p = Attach(_env.Save(day, weekday, salt: salt));
            _env.Clear(p);
            p.Earn(Ledger.Debug, 2_000_000);
            return p;
        }

        public ShopShelves Shelves(Profile p) => ShopShelves.Build(p, _env.Circuits, Catalog, Featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());

        /// <summary>Today's shop as the app builds it: the shelves, today's Pick, the Tournament shelf, today's product, the saved decks.</summary>
        public LastCallShop Shop(Profile p, GameCalendar c, IReadOnlyList<Deck>? decks = null, ShopShelves? shelves = null)
        {
            shelves ??= Shelves(p);
            return new LastCallShop
            {
                Shelves = shelves, Pick = GusPick.Today(c, shelves), Tournament = Tournament, Product = c.Schedule.ProductToday(c.Weekday),
                Catalog = Catalog, Printings = Printings, Cards = Cards, Circuits = _env.Circuits, ShopYear = _env.Circuits.ShopYear(p),
                SavedDecks = decks ?? Array.Empty<Deck>(), Daytime = c.Daytime,
            };
        }

        /// <summary>A saved deck short of every card: two copies each of 8 cards of the oldest booster (none owned on a new save).</summary>
        public Deck ShortDeck()
        {
            if (_short != null) return _short;
            var set = Catalog.Sets.Where(s => s.Price > 0 && !PackCatalog.IsRaritySet(s) && int.TryParse(s.Year, out var y) && y <= 2004)
                .OrderBy(s => s.Info.Date, StringComparer.Ordinal).ThenBy(s => s.Info.Code, StringComparer.Ordinal).First();
            var codes = set.Pool.Values.SelectMany(x => x).Distinct().Where(c => Cards.Get(c) is CardInfo i && i.Alias == 0).OrderBy(c => c).Take(8).ToList();
            var deck = new Deck { Name = "short" };
            foreach (var c in codes) { deck.Main.Add(c); deck.Main.Add(c); }
            return _short = deck;
        }

        /// <summary>The first card (by code, Alias 0, printed) whose commonest printing is <paramref name="r"/> and first year in [from, to], skipping <paramref name="not"/>.</summary>
        public uint Card(Rarity r, int from, int to, params uint[] not) =>
            Cards.All.Where(x => x.Alias == 0).Select(x => x.Code).Where(x => !not.Contains(x)).OrderBy(x => x)
                .FirstOrDefault(x => FirstYear(x) is int y && y >= from && y <= to && Commonest(x) == r);
    }

    // ---------------- 11. Last call's choice ----------------

    private static void Step11LastCall(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 11. Last call's choice (spec 5.1, 10): fixed for the day, never yesterday's kind, never the Pick:");
        var d = env.D2;
        var decks = new[] { d.ShortDeck() };
        {
            // The same on 50 reloads (EnsureToday never chooses again; Choose again gives the same), after a shop visit, and with the
            // shelves and the saved decks in another order; each kind forced too.
            var p = d.Rich(day: 3, weekday: 2);
            var c = env.Cal(p);
            var shelves = d.Shelves(p);
            GusPick.Choose(c, shelves);
            var first = Sig(LastCall.Choose(c, p, d.Shop(p, c, decks, shelves), null));
            var sigs = new List<string>();
            bool rechose = false;
            var q = p;
            for (int i = 0; i < 50; i++)
            {
                q = d.Attach(env.Reload(q));
                var qc = env.Cal(q);
                var qq = q;
                rechose |= LastCall.EnsureToday(qc, q, () => d.Shop(qq, qc, decks));
                sigs.Add(Sig(q.Calendar.LastCall));
                sigs.Add(Sig(LastCall.Choose(qc, q, d.Shop(q, qc, decks), null)));
            }
            var other = d.Shelves(p);
            other.OnSale = other.OnSale.Reverse().ToList();
            var otherDecks = decks.Select(x => { var y = x.Clone(); y.Main.Reverse(); return y; }).Reverse().ToList();
            var reordered = Sig(LastCall.Choose(c, p, d.Shop(p, c, otherDecks, other), null));
            var forced = Kinds.Select(k => (k, a: Sig(LastCall.Choose(c, p, d.Shop(p, c, decks, shelves), null, k)), b: Sig(LastCall.Choose(c, p, d.Shop(p, c, otherDecks, other), null, k)))).ToList();
            LastCall.Choose(c, p, d.Shop(p, c, decks, shelves), null);
            int distinct = sigs.Append(first).Distinct().Count(), want = Br("lastcall") ? 2 : 1;
            Check($"Choose fixed for the day: \"{first}\"; 50 reloads give {distinct} distinct offer(s) (EnsureToday chose again: {rechose}); shelves and decks in another order: "
                  + $"{(reordered == first ? "the same" : reordered)}; each kind forced, either order: {string.Join("; ", forced.Select(f => $"{f.k} {(f.a == f.b ? "same" : "DIFFERS")}{(f.a == "none" ? " (none)" : "")}"))}",
                first != "none" && distinct == want && !rechose && reordered == first && forced.All(f => f.a == f.b) && forced.Count(f => f.a != "none") == 4);
        }
        {
            // 140 days played as the app plays them: the Pick, then Last call at each day's start, yesterday's kind from the turn.
            var r = d.Rich(day: 1, weekday: 0, salt: 0xDA73);
            var rc = env.Cal(r);
            var shelves = d.Shelves(r);
            var log = new List<(int day, int weekday, string? pick, string? kind, string payload)>();
            void Start()
            {
                GusPick.Choose(rc, shelves);
                var shop = d.Shop(r, rc, decks, shelves);
                var o = LastCall.Choose(rc, r, shop, rc.YesterdayLastCallKind);
                log.Add((rc.Day, rc.Weekday, shop.Pick?.Info.Code, o?.Kind, o?.Payload ?? ""));
            }
            rc.DayStarted += (_, _) => Start();
            Start();
            for (int i = 0; i < 140; i++) { Singles(rc, 1); rc.CloseUp(); }
            int repeats = log.Zip(log.Skip(1), (a, b) => a.kind != null && a.kind == b.kind).Count(x => x);
            int tpOff = log.Count(x => x.kind == LastCall.LastTp && x.weekday != 5);
            int saturdays = log.Count(x => x.weekday == 5), tpSat = log.Count(x => x.kind == LastCall.LastTp && x.weekday == 5);
            int pickHit = log.Count(x => (x.kind == LastCall.BoxEnd || x.kind == LastCall.Bag) && x.pick != null && x.payload.Split(',').Contains(x.pick));
            var counts = Kinds.Select(k => $"{k} {log.Count(x => x.kind == k)}").ToList();
            Check($"{log.Count} days played: kinds {string.Join(", ", counts)}, none {log.Count(x => x.kind == null)}; yesterday's kind again {repeats} times; last-tp on {tpSat} of "
                  + $"{saturdays} Saturdays and {tpOff} other days; a Box end or bag holding that day's Pick {pickHit} times",
                repeats == 0 && tpOff == 0 && tpSat > 0 && pickHit == 0 && Kinds.All(k => log.Any(x => x.kind == k)) && log.All(x => x.kind != null));
        }
        {
            // Never today's Pick: three sets of one year on sale, the middle one the Pick; 40 days of each pack kind forced.
            var p = d.Rich(day: 10, weekday: 2, salt: 0xDA74);
            var c = env.Cal(p);
            var three = d.Catalog.Sets.Where(s => s.Price > 0 && !PackCatalog.IsRaritySet(s) && !SelectionPacks.IsHousePack(s) && int.TryParse(s.Year, out _))
                .GroupBy(s => s.Year).Where(g => g.Select(s => s.Info.Code).Distinct().Count() >= 3).OrderBy(g => g.Key, StringComparer.Ordinal).First()
                .GroupBy(s => s.Info.Code).Select(g => g.First()).OrderBy(s => s.Info.Code, StringComparer.Ordinal).Take(3).ToList();
            var pick = three[1];
            var seen = new HashSet<string>();
            int withPick = 0, withoutPickSeen = 0;
            for (int k = 0; k < 40; k++)
            {
                p.Calendar.Day = 10 + k;
                foreach (var kind in new[] { LastCall.BoxEnd, LastCall.Bag })
                {
                    var sh = d.Shelves(p);
                    sh.OnSale = three;
                    var shop = d.Shop(p, c, null, sh);
                    shop.Pick = pick;
                    var o = LastCall.Choose(c, p, shop, null, kind);
                    foreach (var code in (o?.Payload ?? "").Split(',').Where(x => x.Length > 0)) { seen.Add(code); if (code == pick.Info.Code) withPick++; }
                    shop.Pick = null;
                    var free = LastCall.Choose(c, p, shop, null, kind);
                    if ((free?.Payload ?? "").Split(',').Contains(pick.Info.Code)) withoutPickSeen++;
                }
            }
            Check($"never today's Pick: on sale {string.Join(", ", three.Select(s => s.Info.Code))} ({three[0].Year}), the Pick {pick.Info.Code}: 40 days of Box end and bag drew "
                  + $"{string.Join(",", seen.OrderBy(x => x))}, the Pick {withPick} times (with no Pick that day it is drawn {withoutPickSeen} times: the check can see it)",
                withPick == 0 && seen.SetEquals(new[] { three[0].Info.Code, three[2].Info.Code }) && withoutPickSeen > 0);
        }
        {
            // last-tp: only on Saturday, only with the counter's product and a Tournament set.
            var p = d.Rich(day: 7, weekday: 0, salt: 0xDA75);
            var c = env.Cal(p);
            var shelves = d.Shelves(p);
            var days = new List<string>();
            for (int w = 0; w < 7; w++)
            {
                c.WeekdayOverride = w;
                if (LastCall.Choose(c, p, d.Shop(p, c, null, shelves), null, LastCall.LastTp) is LastCallOffer o) days.Add($"{GameCalendar.ShortName(w)} {o.Payload} {o.Price}");
            }
            c.WeekdayOverride = 5;
            var noProduct = CalendarSchedule.Parse(string.Join("\n", env.ScheduleText.Split('\n').Where(l => !l.TrimStart().StartsWith("product:")))).WithOverlays(env.Spec, null);
            var nc = env.Cal(p, schedule: noProduct);
            nc.WeekdayOverride = 5;
            var withoutProduct = LastCall.Choose(nc, p, d.Shop(p, nc, null, shelves), null, LastCall.LastTp);
            var noShelf = d.Shop(p, c, null, shelves);
            noShelf.Tournament = null;
            var withoutShelf = LastCall.Choose(c, p, noShelf, null, LastCall.LastTp);
            c.WeekdayOverride = null;
            Check($"last-tp forced on each weekday: offered on {string.Join("; ", days)}; a Saturday without the counter product ({Sig(withoutProduct)}) or the Tournament shelf ({Sig(withoutShelf)}): none",
                days.Count == 1 && days[0].StartsWith("SAT ") && withoutProduct == null && withoutShelf == null && noProduct.ProductToday(5) == null);
        }
        {
            // One short: only a card a saved deck is short of, and only InEra.
            var p = d.Attach(env.Save(day: 3, weekday: 2, salt: 0xDA76));
            p.EraLimited = true;
            int shopYear = env.Circuits.ShopYear(p);
            var inEra = d.Cards.All.Where(x => x.Alias == 0).Select(x => x.Code).OrderBy(x => x).Where(x => d.FirstYear(x) is int y && y > 0 && y <= shopYear).Take(3).ToList();
            uint a = inEra[0], b = inEra[1], dd = inEra[2];
            uint late = d.Cards.All.Where(x => x.Alias == 0).Select(x => x.Code).OrderBy(x => x).First(x => d.FirstYear(x) >= shopYear + 5);
            var deck = new Deck { Name = "one short" };
            deck.Main.AddRange(new[] { a, a, b, b, b, late, late });
            deck.Side.AddRange(new[] { dd, dd });
            p.Collection.Add(b, Rarity.Common, 3, CopySource.Shop, 40);
            p.Collection.Add(dd, Rarity.Common, 1, CopySource.Shop, 40);
            var c = env.Cal(p);
            var shelves = d.Shelves(p);
            var cands = LastCall.OneShortCards(p, d.Shop(p, c, new[] { deck }, shelves));
            var drawn = new HashSet<string>();
            for (int k = 0; k < 30; k++)
            {
                p.Calendar.Day = 3 + k;
                if (LastCall.Choose(c, p, d.Shop(p, c, new[] { deck }, shelves), null, LastCall.OneShort) is LastCallOffer o) drawn.Add(o.Payload);
            }
            p.Collection.Add(a, Rarity.Common, 3, CopySource.Shop, 40);
            p.Collection.Add(dd, Rarity.Common, 1, CopySource.Shop, 40);
            var none = LastCall.Choose(c, p, d.Shop(p, c, new[] { deck }, shelves), null, LastCall.OneShort);
            p.EraLimited = false;
            bool lateOpen = LastCall.OneShortCards(p, d.Shop(p, c, new[] { deck }, shelves)).Contains(late);
            string S(uint x) => x.ToString();
            Check($"One short (era-limited, shop year {shopYear}): a deck of {a} x2 (none owned), {b} x3 (3 owned), {late} x2 (first printed {d.FirstYear(late)}), side {dd} x2 "
                  + $"(1 owned): candidates {string.Join(",", cands)}; 30 days drew {string.Join(",", drawn.OrderBy(x => x))}; once owned, none ({Sig(none)}); not era-limited, {late} "
                  + $"is a candidate ({lateOpen})",
                cands.SequenceEqual(new[] { a, dd }.OrderBy(x => x)) && drawn.SetEquals(new[] { S(a), S(dd) }) && none == null && lateOpen);
        }
        {
            // Yesterday's kind survives a reload (calendarlastwas): a save from the morning after a turn, its calendarlast line gone (an
            // older build, a crash before the choice was saved), chooses again at load and still avoids yesterday's kind.
            var r = d.Rich(day: 1, weekday: 0, salt: 0xDA78);
            var rc = env.Cal(r);
            var shelves = d.Shelves(r);
            rc.DayStarted += (_, _) => { GusPick.Choose(rc, shelves); LastCall.Choose(rc, r, d.Shop(r, rc, decks, shelves), rc.YesterdayLastCallKind); };
            GusPick.Choose(rc, shelves);
            LastCall.Choose(rc, r, d.Shop(r, rc, decks, shelves), null);
            int days = 0, avoided = 0, same = 0, withoutWas = 0;
            for (int i = 0; i < 30; i++)
            {
                var yesterday = r.Calendar.LastCall?.Kind;
                Singles(rc, 1);
                rc.CloseUp();
                var today = Sig(r.Calendar.LastCall);
                var lines = env.Lines(r);
                foreach (var drop in new[] { new[] { "calendarlast " }, new[] { "calendarlast ", "calendarlastwas " } })
                {
                    var q = d.Attach(env.FromText(string.Join("\n", lines.Where(l => !drop.Any(x => l.StartsWith(x, StringComparison.Ordinal)))) + "\n"));
                    var qc = env.Cal(q);
                    var qq = q;
                    LastCall.EnsureToday(qc, q, () => d.Shop(qq, qc, decks));
                    var again = q.Calendar.LastCall;
                    if (drop.Length == 1)
                    {
                        days++;
                        if (again != null && again.Kind != yesterday) avoided++;
                        if (Sig(again) == today) same++;
                    }
                    else if (again != null && again.Kind == yesterday) withoutWas++;
                }
            }
            Check($"after a reload with today's calendarlast line gone, the choice made again avoids yesterday's kind on {avoided} of {days} days and matches the day's own on {same}; "
                  + $"with calendarlastwas gone too it repeats yesterday's kind on {withoutWas} days (the line is what keeps it)",
                days == 30 && avoided == days && same == days && withoutWas > 0);
        }
        {
            // A picked kind that can't be sold today (its only Box end set priced past the cap: no price) is dropped and another picked.
            var p = d.Rich(day: 4, weekday: 2, salt: 0xDA79);
            var c = env.Cal(p);
            var pair = d.Catalog.Sets.Where(s => s.Price > 0 && !PackCatalog.IsRaritySet(s) && !SelectionPacks.IsHousePack(s) && int.TryParse(s.Year, out _))
                .GroupBy(s => s.Year).Where(g => g.Select(s => s.Info.Code).Distinct().Count() >= 2).OrderBy(g => g.Key, StringComparer.Ordinal).First()
                .GroupBy(s => s.Info.Code).Select(g => g.First()).OrderBy(s => s.Info.Code, StringComparer.Ordinal).Take(2).ToList();
            var rarity = d.Catalog.Sets.First(s => s.Price > 0 && PackCatalog.IsRaritySet(s));
            var huge = new PackSet
            {
                Info = new SetInfo { Code = "ZZHUGE", Name = "A box past the cap", Date = pair[0].Info.Date, CardCount = rarity.Info.CardCount },
                Pool = rarity.Pool, Price = 5_000_000, Sink = rarity.Sink,
            };
            var sh = d.Shelves(p);
            sh.OnSale = new List<PackSet> { huge };
            var rules = DaytimeSchedule.Parse(SpecText.Replace("lastcall: one-short | 30 | 25", "lastcall: one-short | 1 | 25").Replace("lastcall: box-end | 25 | 20", "lastcall: box-end | 100 | 20")
                .Replace("lastcall: bag | 20 | 15", "lastcall: bag | 0 | 15").Replace("lastcall: binder | 25 | 10", "lastcall: binder | 0 | 10").Replace("lastcall: last-tp | 100 | 0 | sat", "lastcall: last-tp | 0 | 0 | sat"));
            var kinds = new List<string>();
            for (int k = 0; k < 20; k++)
            {
                p.Calendar.Day = 4 + k;
                var shop = d.Shop(p, c, decks, sh);
                shop.Pick = null;
                shop.Daytime = rules;
                kinds.Add(LastCall.Choose(c, p, shop, null)?.Kind ?? "none");
            }
            var fs = d.Shop(p, c, null, sh);
            fs.Pick = null;
            fs.Daytime = rules;
            var forced = LastCall.Choose(c, p, fs, null, LastCall.BoxEnd);
            Check($"a picked kind with no price is dropped and another picked: Box end (weight 100) can only draw {huge.Info.Code} at {huge.Price:N0} a pack (no price past the cap), One short weight 1: "
                  + $"20 days give {string.Join(", ", kinds.GroupBy(x => x).Select(g => $"{g.Key} {g.Count()}"))}; Box end forced: {Sig(forced)}",
                rules.Problems.Count == 0 && kinds.All(x => x == LastCall.OneShort) && forced == null);
        }
        {
            // No kind has a candidate: nothing on sale, no saved deck, not a Saturday, no Tournament shelf.
            var p = d.Attach(env.Save(day: 3, weekday: 2, salt: 0xDA77));
            var c = env.Cal(p);
            var sh = d.Shelves(p);
            sh.OnSale = Array.Empty<PackSet>();
            var shop = d.Shop(p, c, null, sh);
            shop.Tournament = null;
            var o = LastCall.Choose(c, p, shop, null);
            p.Calendar.Spent = 3;
            var shown = LastCall.Shown(c);
            var lines = env.Lines(p).Where(l => l.StartsWith("calendarlast ")).ToList();
            Check($"no kind with a candidate: no offer ({Sig(o)}), saved as \"{string.Join(" | ", lines)}\", nothing shown at Late ({Sig(shown)})",
                o == null && shown == null && p.Calendar.LastCall?.Kind == LastCallOffer.None && lines.SequenceEqual(new[] { "calendarlast 3 - 0 0 -" }));
        }
    }

    // ---------------- 12. prices ----------------

    private static void Step12Prices(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 12. Last call's prices (spec 5.1) on the economy's worked examples (3.2), against the real price code:");
        var d = env.D2;
        var p = d.Rich(day: 3, weekday: 2, salt: 0xDA80);
        var c = env.Cal(p);
        var shop = d.Shop(p, c);
        shop.Shelves.OnSale = d.Catalog.Sets.Where(s => s.Price > 0).ToList();
        shop.Pick = null;
        int Off(string kind) => env.Spec.LastCallKinds.First(k => k.Kind == kind).Off;
        int Q(string kind, string payload) => LastCall.Quote(new LastCallOffer { Day = p.Calendar.Day, Kind = kind, Payload = payload }, p, shop);
        string Est(int real, int est) => real == est ? $"{real:N0} (estimate {est:N0})" : $"{real:N0} (estimate {est:N0}: DIFFERS)";

        // One short: max(CopyPrice, Round5((100-off)% x (CopyPrice + ServiceFee(1, the era band's recipe pack)))).
        var bands = env.Circuits.All.Where(x => x.Band.Length > 0).ToList();
        string EraBand(int year) => bands.FirstOrDefault(x => x.Era >= year)?.Band ?? bands[^1].Band;
        var shortRows = new (string what, Rarity r, int from, int to, int est)[]
        {
            ("a 2005-era Common", Rarity.Common, 1990, 2005, 40), ("a 2011-era Rare", Rarity.Rare, 2006, 2011, 175),
            ("a 2019-era Super", Rarity.SuperRare, 2016, 2019, 640), ("a 2026-era Ultra", Rarity.UltraRare, 2024, 2099, 1840),
        };
        var shortOut = new List<string>();
        bool shortOk = true;
        foreach (var row in shortRows)
        {
            uint code = d.Card(row.r, row.from, row.to);
            int copy = RecipeShop.CopyPrice(d.Commonest(code));
            int fee = RecipeShop.ServiceFee(1, RecipeShop.PackPrice(EraBand(d.FirstYear(code))));
            int want = Math.Max(copy, Pricing.Round5((100 - Off(LastCall.OneShort)) / 100.0 * (copy + fee))) + (Br("prices") && row.est == 40 ? 5 : 0);
            int got = Q(LastCall.OneShort, code.ToString());
            shortOk &= code != 0 && got == want && got >= copy;
            shortOut.Add($"{row.what} ({code}, {d.FirstYear(code)}, fee {fee}) {Est(got, row.est)}");
        }
        Check($"One short: {string.Join("; ", shortOut)}; each = max(CopyPrice, Round5({100 - Off(LastCall.OneShort)}% x (CopyPrice + fee))), never under CopyPrice", shortOk);

        // Box end: Round5(packs x P x (100-off)%); floor 2.4 x P.
        int packs = env.Spec.LastCallPacks;
        var boxRows = new (string what, Func<PackSet, bool> where, int price, int est)[]
        {
            ("a 150 booster", s => !PackCatalog.IsRaritySet(s), 150, 360), ("a 600 booster", s => !PackCatalog.IsRaritySet(s), 600, 1440),
            ("a 2,100 rarity set", PackCatalog.IsRaritySet, 2100, 5040),
        };
        var boxOut = new List<string>();
        bool boxOk = true;
        foreach (var row in boxRows)
        {
            var set = d.Catalog.Sets.Where(s => s.Price == row.price && row.where(s)).OrderBy(s => s.Info.Code, StringComparer.Ordinal).FirstOrDefault();
            int want = Pricing.Round5(packs * row.price * (100 - Off(LastCall.BoxEnd)) / 100.0);
            int got = set == null ? -1 : Q(LastCall.BoxEnd, set.Info.Code);
            boxOk &= set != null && got == want && got >= 2.4 * row.price;
            boxOut.Add($"{row.what} ({set?.Info.Code ?? "none"}) {Est(got, row.est)}");
        }
        Check($"Box end: {string.Join("; ", boxOut)}; each = Round5({packs} x P x {100 - Off(LastCall.BoxEnd)}%), at least 2.4 x P", boxOk);

        // Unmarked bag: Round5(packs x bracket price x (100-off)%); floor 2.55 x bracket price.
        var bagOut = new List<string>();
        bool bagOk = true;
        foreach (var (bp, est) in new[] { (150, 385), (200, 510), (300, 765), (450, 1150) })
        {
            var sets = d.Catalog.Sets.Where(s => s.Price == bp && !PackCatalog.IsRaritySet(s) && !SelectionPacks.IsHousePack(s) && int.TryParse(s.Year, out var y)
                                                && ShopPrices.BoosterByYear.First(b => y <= b.upTo).price == bp)
                .GroupBy(s => s.Info.Code).Select(g => g.First()).OrderBy(s => s.Info.Code, StringComparer.Ordinal).Take(packs).ToList();
            while (sets.Count > 0 && sets.Count < packs) sets.Add(sets[0]);
            int want = Pricing.Round5(packs * bp * (100 - Off(LastCall.Bag)) / 100.0);
            int got = sets.Count == 0 ? -1 : Q(LastCall.Bag, string.Join(",", sets.Select(s => s.Info.Code)));
            bagOk &= sets.Count == packs && got == want && got >= 2.55 * bp;
            bagOut.Add($"bracket {bp} ({string.Join(",", sets.Select(s => s.Info.Code))}) {Est(got, est)}");
        }
        Check($"Unmarked bag: {string.Join("; ", bagOut)}; each = Round5({packs} x bracket x {100 - Off(LastCall.Bag)}%), at least 2.55 x the bracket", bagOk);

        // Binder page: Round5(sum of Raw Near Mint values x (100-off)%); floor 0.8 x the values.
        var used = new List<uint>();
        uint Pick(Rarity r) { var x = d.Card(r, 1990, 2099, used.ToArray()); used.Add(x); return x; }
        var commons = Enumerable.Range(0, 4).Select(_ => Pick(Rarity.Common)).ToList();
        var rares = Enumerable.Range(0, 2).Select(_ => Pick(Rarity.Rare)).ToList();
        var supers = Enumerable.Range(0, 2).Select(_ => Pick(Rarity.SuperRare)).ToList();
        var ultras = Enumerable.Range(0, 2).Select(_ => Pick(Rarity.UltraRare)).ToList();
        uint secret = Pick(Rarity.SecretRare);
        string Page(int year, IEnumerable<(uint code, Rarity r)> copies) => $"{year} {string.Join(",", copies.Select(x => $"{x.code}:{x.r}"))}";
        var page1 = commons.Take(3).Select(x => (x, Rarity.Common)).Concat(rares.Select(x => (x, Rarity.Rare))).Concat(new[] { (supers[0], Rarity.SuperRare) }).ToList();
        var page2 = commons.Select(x => (x, Rarity.Common)).Concat(supers.Select(x => (x, Rarity.SuperRare))).Concat(ultras.Select(x => (x, Rarity.UltraRare)))
            .Concat(new[] { (secret, Rarity.SecretRare) }).ToList();
        var binderOut = new List<string>();
        bool binderOk = true;
        foreach (var (year, page, sumEst, est) in new[] { (2005, page1, 430, 385), (2026, page2, 1360, 1225) })
        {
            int sum = page.Sum(x => Pricing.Basis(x.Item2, d.Commonest(x.Item1)));
            int want = Pricing.Round5(sum * (100 - Off(LastCall.Binder)) / 100.0);
            int got = Q(LastCall.Binder, Page(year, page));
            binderOk &= got == want && got >= 0.8 * sum;
            binderOut.Add($"{year}, {page.Count} cards worth {sum:N0} (estimate {sumEst:N0}) {Est(got, est)}");
        }
        Check($"Binder page: {string.Join("; ", binderOut)}; each = Round5(values x {100 - Off(LastCall.Binder)}%), at least 0.8 x the values", binderOk);

        // Last Tournament Pack: the counter's price.
        var tpOut = new List<string>();
        bool tpOk = true;
        foreach (var (year, est) in new[] { (2005, 250), (2026, 900) })
        {
            var set = d.Tournament.For(year);
            int got = set == null ? -1 : Q(LastCall.LastTp, set.Info.Code);
            tpOk &= set != null && got == set.Price && got == TournamentShelf.Price(set, env.Schedule.TournamentPrice);
            tpOut.Add($"shop year {year} ({set?.Info.Code ?? "none"}) {Est(got, est)}");
        }
        Check($"Last Tournament Pack: {string.Join("; ", tpOut)}; each = the counter's price (TournamentShelf.Price)", tpOk);
    }

    // ---------------- 13. buy ----------------

    private static void Step13Buy(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 13. Buying Last call (spec 5.1, 8.2):");
        var d = env.D2;
        var decks = new[] { d.ShortDeck() };
        var rows = new List<string>();
        var shareRows = new List<string>();
        var againRows = new List<string>();
        bool bought = true, shares = true, again = true, hidden = true;
        int verified = 0;
        for (int i = 0; i < Kinds.Length; i++)
        {
            var kind = Kinds[i];
            var p = d.Rich(day: 4, weekday: kind == LastCall.LastTp ? 5 : 2, salt: 0xB000u + (uint)i);
            var c = env.Cal(p);
            var shelves = d.Shelves(p);
            GusPick.Choose(c, shelves);
            var shop = d.Shop(p, c, decks, shelves);
            var offer = LastCall.Choose(c, p, shop, null, kind);
            if (offer == null) { bought = false; rows.Add($"{kind}: NO OFFER"); continue; }
            int dpBefore = p.Dp;
            for (int spent = 0; spent < 3; spent++)
            {
                p.Calendar.Spent = spent;
                hidden &= LastCall.Shown(c) == null && LastCall.Buy(p, c, shop) == null;
            }
            hidden &= p.Dp == dpBefore && !offer.Bought;
            p.Calendar.Spent = 3;
            bool shown = ReferenceEquals(LastCall.Shown(c), offer);
            int dp0 = p.Dp, from = p.Collection.NextId, refund0 = p.DpEarned.GetValueOrDefault(Ledger.PackRefund);
            var sinks0 = LastCallSinks.ToDictionary(k => k, k => p.DpSpent.GetValueOrDefault(k));
            var got = LastCall.Buy(p, c, shop);
            int price = offer.Price;
            var moved = LastCallSinks.ToDictionary(k => k, k => p.DpSpent.GetValueOrDefault(k) - sinks0[k]);
            bool ok = got != null && shown && p.Dp == dp0 - price + got.Refund && moved[WantSink(kind)] == price && moved.Where(m => m.Key != WantSink(kind)).All(m => m.Value == 0)
                      && p.DpEarned.GetValueOrDefault(Ledger.PackRefund) - refund0 == got.Refund && offer.Bought;
            int packCount = got?.Packs.Count ?? 0, copyCount = got?.Copies.Count ?? 0;
            if (kind is "box-end" or "bag") ok &= packCount == env.Spec.LastCallPacks && got!.Sets.Count == packCount;
            if (kind == LastCall.LastTp) ok &= packCount == 1;
            if (kind == LastCall.OneShort) ok &= copyCount == 1;
            if (kind == LastCall.Binder) ok &= copyCount >= env.Spec.BinderMin && copyCount <= env.Spec.BinderMax;
            bought &= ok;
            rows.Add($"{kind} {price:N0} under {WantSink(kind)} ({string.Join(", ", moved.Where(m => m.Value != 0).Select(m => $"{m.Key} {m.Value:N0}"))}; {(packCount > 0 ? $"{packCount} packs" : $"{copyCount} copies")})");
            // Shares: when every pull or copy was kept, the new copies' Paid sum to the price; the refund at most price / 2.
            if (got != null)
            {
                bool allKept = got.Packs.Count > 0 ? got.Packs.All(pk => pk.All(x => x.added.Kept)) : got.Refund == 0;
                int paid = p.Collection.All.Where(x => x.Id >= from).Sum(x => x.Paid);
                if (allKept) { verified++; shares &= paid == price; }
                shares &= got.Refund * 2 <= price;
                shareRows.Add($"{kind} {paid:N0} of {price:N0}{(allKept ? "" : " (a 4th copy sold)")}, refund {got.Refund}");
            }
            // Once a day: a second buy refused, and after a reload.
            int dp1 = p.Dp;
            var second = LastCall.Buy(p, c, shop);
            var q = d.Attach(env.Reload(p));
            var qc = env.Cal(q);
            var third = LastCall.Buy(q, qc, d.Shop(q, qc, decks));
            bool wantRefused = !Br("buy");
            again &= (second == null) == wantRefused && (third == null) == wantRefused && p.Dp == dp1 && q.Dp == dp1 && q.Calendar.LastCall?.Bought == true;
            againRows.Add($"{kind} {(second == null ? "refused" : "BOUGHT")}/{(third == null ? "refused" : "BOUGHT")}");
        }
        Check($"each kind bought once at its quote, spent under its kind: {string.Join("; ", rows)}", bought);
        Check($"shares sum to the price ({verified} buys with every copy kept: {string.Join("; ", shareRows)}); refunds at most price / 2", shares && verified >= 4);
        Check($"one buy a day: a second buy, then one after a reload: {string.Join(", ", againRows)}; DP unchanged, still bought", again);

        // A stale quote: the saved price moved, or the screen shows another price.
        {
            var p = d.Rich(day: 5, weekday: 2, salt: 0xB100);
            var c = env.Cal(p);
            var shop = d.Shop(p, c);
            var offer = LastCall.Choose(c, p, shop, null, LastCall.BoxEnd)!;
            p.Calendar.Spent = 3;
            int dp0 = p.Dp, price = offer.Price;
            offer.Price = price + 5;
            var why = LastCall.BuyBlocked(p, c, offer, shop);
            var moved = LastCall.Buy(p, c, shop);
            offer.Price = price;
            var shownWrong = LastCall.Buy(p, c, shop, price + 5);
            bool stale = moved == null && shownWrong == null && p.Dp == dp0 && !offer.Bought && why != null;
            var right = LastCall.Buy(p, c, shop, price);
            Check($"a stale quote refused: the saved price moved (\"{why}\"), a shown price not today's ({(shownWrong == null ? "refused" : "BOUGHT")}); nothing spent; at the right price it sells ({right != null})",
                stale && right != null && p.Dp == dp0 - price + right.Refund);
        }
        // Not shown before Late (above), on day 0, or on the first day.
        {
            var z = d.Rich(day: 0, weekday: 2, salt: 0xB200);
            var zc = env.Cal(z);
            var zs = d.Shop(z, zc);
            var zo = LastCall.Choose(zc, z, zs, null, LastCall.BoxEnd);
            z.Calendar.Spent = 3;
            bool day0 = zo != null && LastCall.Shown(zc) == null && LastCall.Buy(z, zc, zs) == null;
            var f = d.Rich(day: 2, weekday: 2, salt: 0xB201);
            f.Calendar.FirstDay = true;
            var fc = env.Cal(f);
            var fs = d.Shop(f, fc);
            var fo = LastCall.Choose(fc, f, fs, null, LastCall.BoxEnd);
            f.Calendar.Spent = 3;
            bool firstDay = fo != null && LastCall.Shown(fc) == null && LastCall.Buy(f, fc, fs) == null;
            var o = d.Rich(day: 2, weekday: 2, salt: 0xB202);
            var oc = env.Cal(o, slots: false);
            var os = d.Shop(o, oc);
            os.Daytime = env.Spec;
            LastCall.Choose(oc, o, os, null, LastCall.BoxEnd);
            o.Calendar.Spent = 3;
            bool slotsOff = LastCall.Shown(oc) == null && LastCall.Buy(o, oc, os) == null;
            Check($"not shown or sold before Late (Spent 0-2, each kind: {hidden}), on day 0 ({day0}), on the first day ({firstDay}), or with the parts of the day off ({slotsOff})",
                hidden && day0 && firstDay && slotsOff);
        }
    }

    // ---------------- 14. Overtime ----------------

    private static void Step14Overtime(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 14. Overtime (spec 5.2):");
        {
            // The price by the highest band reached (each band's first circuit cleared), post-game the Gauntlet's.
            var bands = env.Circuits.All.Select((x, i) => (x.Band, i)).Where(x => x.Band.Length > 0).GroupBy(x => x.Band).Select(g => (band: g.Key, first: g.Min(x => x.i))).ToList();
            var want = new Dictionary<string, int> { ["Beginner"] = 250, ["Novice"] = 400, ["Intermediate"] = 500, ["Advanced"] = 600, ["Expert"] = 1000, ["Master"] = 1250, ["Gauntlet"] = Br("overtime") ? 1250 : 1500 };
            var rows = new List<string>();
            bool ok = bands.Count == 7;
            foreach (var (band, first) in bands)
            {
                var p = env.Save(day: 2, weekday: 2);
                env.Clear(p, first);
                var c = env.Cal(p);
                int price = Overtime.Price(c, p, env.Circuits);
                string reached = Daytime.ReachedBand(p, env.Circuits);
                ok &= reached == band && price == env.Spec.OvertimePrices[band] && want.TryGetValue(band, out var w) && price == w;
                rows.Add($"{band} {price:N0}{(reached != band ? $" (reached {reached})" : "")}");
            }
            var post = env.Save(day: 2, weekday: 2);
            post.LibraryOpen = true;
            int postPrice = Overtime.Price(env.Cal(post), post, env.Circuits);
            ok &= postPrice == want["Gauntlet"];
            Check($"the price by the highest band reached, from daytime.txt's lines: {string.Join(", ", rows)}; post-game (the Library open, nothing else) {postPrice:N0}", ok);
        }
        Profile Late(uint salt = 0x0E00, int day = 2)
        {
            var p = env.Save(day: day, weekday: 2, salt: salt);
            p.Earn(Ledger.Debug, 100_000);
            return p;
        }
        {
            // Refused: before Late, while an event holds the day, on the first day, on day 0, with too little DP, twice (and after a reload).
            var rows = new List<string>();
            bool ok = true;
            void Refused(string what, Profile p, GameCalendar c)
            {
                int dp = p.Dp, day = p.Calendar.OvertimeDay;
                var why = Overtime.Blocked(c, p, env.Circuits);
                bool buy = Overtime.Buy(c, p, env.Circuits);
                ok &= why != null && !buy && p.Dp == dp && p.Calendar.OvertimeDay == day && !p.DpSpent.ContainsKey(Ledger.Overtime) == (day < 0);
                rows.Add($"{what}: {why ?? "NOT REFUSED"}");
            }
            { var p = Late(); var c = env.Cal(p); p.Calendar.Spent = 2; Refused("Evening", p, c); }
            {
                var p = Late();
                var c = env.Cal(p);
                p.Bracket = CalendarTest.Bracket(Brackets.LocalsKind, knockedOut: false);
                Singles(c, 1);
                c.Count(DuelEnd.Natural, CalendarEvents.Locals);
                ok &= c.Holding && c.Slot?.Id == "late" && c.TimeLeft >= 1;
                Refused($"Locals holding at Spent {c.Spent} ({c.TimeLeft} left)", p, c);
            }
            { var p = Late(); p.Calendar.FirstDay = true; var c = env.Cal(p); p.Calendar.Spent = 3; Refused("the first day", p, c); }
            { var p = Late(day: 0); var c = env.Cal(p); p.Calendar.Spent = 3; Refused("day 0", p, c); }
            {
                var p = Late();
                var c = env.Cal(p);
                p.Calendar.Spent = 3;
                p.Dp = Overtime.Price(c, p, env.Circuits) - 1;
                Refused($"{p.Dp:N0} DP", p, c);
            }
            {
                var p = Late();
                var c = env.Cal(p);
                p.Calendar.Spent = 3;
                bool first = Overtime.Buy(c, p, env.Circuits);
                Refused("a second time", p, c);
                var q = env.Reload(p);
                Refused("after a reload", q, env.Cal(q));
                ok &= first;
            }
            Check($"refused: {string.Join("; ", rows)}; nothing spent", ok);
        }
        {
            // Bought at Late: day-time 5, "Late · overtime", one calendarot line; the day turns at Spent 5, not 4.
            var p = Late(0x0E10, day: 3);
            var c = env.Cal(p);
            Singles(c, 3);
            int dp0 = p.Dp, price = Overtime.Price(c, p, env.Circuits);
            bool buy = Overtime.Buy(c, p, env.Circuits);
            int dayTime = c.DayTime, left = c.TimeLeft;
            var label = c.SlotLabel;
            var lines = env.Lines(p).Where(l => l.StartsWith("calendarot")).ToList();
            Singles(c, 1);
            bool at4 = !c.TurnIfDue() && c.Day == 3 && c.Slot?.Id == "late";
            Singles(c, 1);
            bool at5 = c.Spent == 5 && c.TurnIfDue() && c.Day == 4;
            bool next = c.DayTime == env.Overlaid.DayTime && !c.OvertimeToday && !env.Lines(p).Any(l => l.StartsWith("calendarot"));
            Check($"bought at Late ({buy}): {price:N0} DP under {Ledger.Overtime} ({p.DpSpent.GetValueOrDefault(Ledger.Overtime):N0}), day-time {dayTime}, {left} left, \"{label}\", lines \"{string.Join(" | ", lines)}\"; "
                  + $"at Spent 4 the day holds ({at4}), at Spent 5 it turns ({at5}); the next day plain ({next})",
                buy && dp0 - p.Dp == price && p.DpSpent.GetValueOrDefault(Ledger.Overtime) == price && dayTime == env.Overlaid.DayTime + 1 && left == 2 && label == "Late · overtime"
                && lines.SequenceEqual(new[] { "calendarot 3" }) && at4 && at5 && next);
        }
        {
            // Close up and a concession after buying: nothing refunded.
            var p = Late(0x0E20);
            var c = env.Cal(p);
            Singles(c, 3);
            Overtime.Buy(c, p, env.Circuits);
            int dp1 = p.Dp, earned1 = p.DpEarned.Values.Sum();
            c.Count(DuelEnd.Conceded, null);
            bool conceded = p.Dp == dp1 && c.OvertimeToday && c.Spent == 3;
            bool closed = c.CloseUp();
            Check($"after buying, a concession ({conceded}) and Close up ({closed}) refund nothing (DP {dp1:N0} -> {p.Dp:N0}, earned +{p.DpEarned.Values.Sum() - earned1}); the new day has day-time {c.DayTime}",
                conceded && closed && p.Dp == dp1 && p.DpEarned.Values.Sum() == earned1 && c.DayTime == env.Overlaid.DayTime && !c.OvertimeToday);
        }
        {
            // One unit, not one duel: a Midnight Open entered with it holds to event-duels; knocked out at Spent 4 of 5, the day goes on.
            var p = Late(0x0E30);
            var c = env.Cal(p);
            Singles(c, 3);
            Overtime.Buy(c, p, env.Circuits);
            p.Bracket = Open(knockedOut: false);
            c.Count(DuelEnd.Natural, MidnightId);
            int entered = c.Spent;
            for (int i = 0; i < 4; i++) c.Count(DuelEnd.Natural, MidnightId);
            int after5 = c.Spent;
            p.Bracket = Open(knockedOut: true);
            bool goesOn = !c.TurnIfDue() && c.Day == 2;
            var gate = c.SlotBlocked(MidnightId);
            Singles(c, 1);
            bool turns = c.Spent == 5 && c.TurnIfDue();
            Check($"one unit, not one duel: the Open entered with it spends 1 ({entered}), its next 4 duels nothing ({after5}); out at Spent 4 of 5 the day goes on ({goesOn}), a new entry "
                  + $"is allowed ({gate ?? "open"}); one more single spends the unit and turns the day ({turns})",
                entered == 4 && after5 == 4 && goesOn && gate == null && turns);
        }
    }

    // ---------------- 15. Close up ----------------

    private static readonly Regex LcBuyRx = new Regex(@"\bLastCall\s*\.\s*Buy\b", RegexOptions.Compiled), OtBuyRx = new Regex(@"\bOvertime\s*\.\s*Buy\b", RegexOptions.Compiled);
    private static readonly Regex LcLineRx = new Regex(@"\bLastCall\s*\.\s*CloseUpLine\s*\(", RegexOptions.Compiled), OtLineRx = new Regex(@"\bOvertime\s*\.\s*CloseUpLine\s*\(", RegexOptions.Compiled);
    private static readonly Regex D2ReadRx = new Regex(@"\b(OvertimeDay|OvertimeToday|YesterdayLastCallKind|LastCallOffer|LastCallShop|LastCallPurchase)\b|\bLastCall\s*\.|\bOvertime\s*\.|\.LastCall\b|calendarot|calendarlast",
        RegexOptions.Compiled);
    internal const string CloseUpHome = "CampaignState.Calendar.cs";
    /// <summary>A write of today's Overtime or Last call state, or a choice of the deal: OvertimeDay =/++/+=, .LastCall =, .Bought =, LastCall.Choose(, LastCall.EnsureToday(.</summary>
    private static readonly Regex StateWriteRx = new Regex(@"\bOvertimeDay\s*(=(?!=)|\+\+|--|[+-]=)|\.LastCall\s*=(?!=)|\.Bought\s*=(?!=)|\bLastCall\s*\.\s*(Choose|EnsureToday)\s*\(",
        RegexOptions.Compiled);

    /// <summary>The method around <paramref name="at"/>: (start of its signature line, end of its body).</summary>
    private static (int start, int end) MethodAround(string text, int at)
    {
        int start = 0, end = text.Length;
        foreach (Match m in Regex.Matches(text, @"(?m)^[ \t]*(public|private|internal|protected)\b[^;{=]*\("))
        {
            if (m.Index > at) break;
            int open = text.IndexOf('{', m.Index), arrow = text.IndexOf("=>", m.Index, StringComparison.Ordinal);
            int e;
            if (arrow >= 0 && (open < 0 || arrow < open)) e = text.IndexOf(';', arrow) + 1;
            else if (open >= 0)
            {
                int depth = 0;
                e = text.Length;
                for (int i = open; i < text.Length; i++)
                {
                    if (text[i] == '{') depth++;
                    else if (text[i] == '}' && --depth == 0) { e = i + 1; break; }
                }
            }
            else continue;
            if (e > at) { start = m.Index; end = e; }
        }
        return (start, end);
    }

    /// <summary>
    /// Step 15's scan (spec 5.3, 8.1): LastCall.Buy and Overtime.Buy (a call, a method group, fully qualified) and the two CloseUpLine
    /// clauses only in CampaignState.Calendar.cs, and there; the clauses after Stage 2's forfeit clauses (in the method that holds
    /// ForfeitNote( after its last one, with no return before them that only Stage 2 decides; or in a method that calls CloseUpForfeit()
    /// first), Last call's before Overtime's; no `using static` that hides a call site; no price path (GradeEconomy.cs, MothsVan.cs,
    /// Profile.SellPrice) reading Overtime or Last call state. Empty when every rule holds.
    /// </summary>
    internal static List<CalendarTest.Finding> D2WiringFindings(IReadOnlyDictionary<string, string> ui, IReadOnlyDictionary<string, string> engine)
    {
        var found = new List<CalendarTest.Finding>();
        var clean = ui.ToDictionary(kv => kv.Key, kv => NoComments(kv.Value));
        foreach (var (file, text) in clean)
        {
            if (Regex.IsMatch(text, @"\busing\s+static\s+[\w.]*\b(LastCall|Overtime)\s*;"))
                found.Add(new CalendarTest.Finding("hidden", file, $"{file}: a using static of LastCall or Overtime hides its Buy call sites"));
            if (Regex.Match(text, @"\busing\s+(\w+)\s*=\s*[\w.]*\b(LastCall|Overtime)\s*;") is { Success: true } alias)
                found.Add(new CalendarTest.Finding("hidden", file, $"{file}: an alias ({alias.Groups[1].Value} = {alias.Groups[2].Value}) hides its call sites"));
            if (file == CloseUpHome) continue;
            // Only CampaignState.Calendar.cs writes the D2 state or chooses the deal (the engine's Buy and Choose do it there).
            var write = StateWriteRx.Match(text);
            if (write.Success) found.Add(new CalendarTest.Finding("state", file, $"{file}: {write.Value.Trim()} outside {CloseUpHome}"));
            int lc = LcBuyRx.Matches(text).Count, ot = OtBuyRx.Matches(text).Count, cl = LcLineRx.Matches(text).Count + OtLineRx.Matches(text).Count;
            if (lc > 0) found.Add(new CalendarTest.Finding("lcbuy", file, $"{file}: {lc} LastCall.Buy outside {CloseUpHome} (BuyLastCall saves)"));
            if (ot > 0) found.Add(new CalendarTest.Finding("otbuy", file, $"{file}: {ot} Overtime.Buy outside {CloseUpHome} (BuyOvertime saves)"));
            if (cl > 0) found.Add(new CalendarTest.Finding("closeline", file, $"{file}: {cl} CloseUpLine( call(s) outside {CloseUpHome} (the clauses go after Stage 2's there)"));
        }
        clean.TryGetValue(CloseUpHome, out var h);
        h ??= "";
        var missing = new List<string>();
        if (!LcBuyRx.IsMatch(h)) missing.Add("LastCall.Buy (BuyLastCall)");
        if (!OtBuyRx.IsMatch(h)) missing.Add("Overtime.Buy (BuyOvertime)");
        var lcAt = LcLineRx.Match(h);
        var otAt = OtLineRx.Match(h);
        if (!lcAt.Success) missing.Add($"LastCall.CloseUpLine( (\"{LastCallClause}\")");
        if (!otAt.Success) missing.Add($"Overtime.CloseUpLine( (\"{OvertimeClause}\")");
        if (missing.Count > 0)
        {
            found.Add(new CalendarTest.Finding("wired", CloseUpHome, $"not wired yet: unity/Assets/Scripts/{CloseUpHome} has no {string.Join(", ", missing)} (the Unity part of D2 adds them; rerun after it lands)"));
            return found.Concat(PriceFindings(engine)).ToList();
        }
        if (otAt.Index < lcAt.Index) found.Add(new CalendarTest.Finding("order", CloseUpHome, $"{CloseUpHome}: Overtime's clause comes before Last call's"));
        var (start, end) = MethodAround(h, lcAt.Index);
        if (otAt.Index >= end || otAt.Index < start) found.Add(new CalendarTest.Finding("order", CloseUpHome, $"{CloseUpHome}: the two clauses are not in one method"));
        // The method's body (its signature aside: a method named CloseUpForfeit must not count as a call of it).
        int bodyAt = BodyStart(h, start);
        var method = h.Substring(bodyAt, end - bodyAt);
        int first = Math.Min(lcAt.Index, otAt.Index) - bodyAt;
        var pre = first > 0 ? method.Substring(0, first) : "";
        int lastForfeit = method.LastIndexOf("ForfeitNote(", StringComparison.Ordinal);
        if (lastForfeit >= 0)
        {
            if (lastForfeit > first) found.Add(new CalendarTest.Finding("order", CloseUpHome, $"{CloseUpHome}: a D2 clause comes before Stage 2's forfeit clauses"));
            if (pre.Split('\n').Any(l => l.Contains("ForfeitNote(") && Regex.IsMatch(l, @"\breturn\s+null\b")))
                found.Add(new CalendarTest.Finding("order", CloseUpHome, $"{CloseUpHome}: the method returns before the D2 clauses when Stage 2 has nothing to forfeit"));
        }
        else
        {
            // Stage 2's clauses in a method of their own (CloseUpForfeit, a Stage2Forfeit helper...), called before the D2 clauses.
            var callees = Regex.Matches(pre, @"\b([A-Za-z_]\w*)\s*\(").Select(m => m.Groups[1].Value).Distinct().ToList();
            bool stage2First = callees.Any(name => MethodBody(h, name) is string b && b.Contains("ForfeitNote(", StringComparison.Ordinal));
            if (!stage2First)
                found.Add(new CalendarTest.Finding("order", CloseUpHome, $"{CloseUpHome}: the D2 clauses come after no Stage 2 forfeit clause (their method neither holds ForfeitNote( nor calls a method that does, before them)"));
        }
        return found.Concat(PriceFindings(engine)).ToList();
    }

    /// <summary>Where a method's body starts: after its "{" or "=>" (the signature at <paramref name="start"/> aside).</summary>
    private static int BodyStart(string text, int start)
    {
        int open = text.IndexOf('{', start), arrow = text.IndexOf("=>", start, StringComparison.Ordinal);
        int at = arrow >= 0 && (open < 0 || arrow < open) ? arrow + 2 : open >= 0 ? open + 1 : start;
        return Math.Min(at, text.Length);
    }

    /// <summary>The body of the method named <paramref name="name"/> declared in <paramref name="text"/>, or null.</summary>
    private static string? MethodBody(string text, string name)
    {
        var decl = Regex.Match(text, $@"(?m)^[ \t]*(public|private|internal|protected)\b[^;{{=]*\b{Regex.Escape(name)}\s*\(");
        if (!decl.Success) return null;
        var (start, end) = MethodAround(text, decl.Index + decl.Length);
        int body = BodyStart(text, start);
        return body < end ? text.Substring(body, end - body) : null;
    }

    private static IEnumerable<CalendarTest.Finding> PriceFindings(IReadOnlyDictionary<string, string> engine)
    {
        foreach (var (file, text) in engine)
        {
            var scan = NoComments(text);
            if (file == "Profile.cs") scan = string.Join("\n", scan.Split('\n').Where(l => l.Contains(" SellPrice(")));
            var hit = D2ReadRx.Match(scan);
            if (hit.Success) yield return new CalendarTest.Finding("price", file, $"{file}: reads {hit.Value}{(file == "Profile.cs" ? " in SellPrice" : "")}");
        }
    }

    private const string GoodForfeit =
        "public string? CloseUpForfeit()\n{\n if (Profile is not Profile p || Calendar is not GameCalendar c) return null;\n var lines = new List<string>();\n"
        + " if (c.ChallengesOn && Career.ForfeitNote(p, c) is string note) lines.Add(note);\n"
        + " if (LastCall.CloseUpLine(c) is string last) lines.Add(last);\n if (Overtime.CloseUpLine(c) is string ot) lines.Add(ot);\n"
        + " return lines.Count == 0 ? null : string.Join(\" \", lines);\n}\n";

    private const string GoodBuys =
        "public LastCallPurchase? BuyLastCall(int shown) { var got = LastCall.Buy(Profile!, Calendar!, LastCallShop()!, shown); if (got != null) Save(); return got; }\n"
        + "public bool BuyOvertime() { if (!Overtime.Buy(Calendar!, Profile!, Circuits)) return false; Save(); return true; }\n";

    /// <summary>A fixture of the Unity side with every D2 form right (what part D2 is to write); the probe breaks it one form at a time.</summary>
    private static Dictionary<string, string> GoodUi2() => new Dictionary<string, string>
    {
        [CloseUpHome] = GoodBuys + GoodForfeit,
        ["ShopScreen.cs"] = "void LastCallClicked() { var got = _campaign.BuyLastCall(_shownPrice); }\n",
        ["CampaignScreen.cs"] = "void OvertimeClicked() { if (_state.BuyOvertime()) Refresh(); }\n",
    };

    private static void Step15CloseUp(Action<string, bool> Check, Func<string, bool> Br, Env env, string root)
    {
        Console.WriteLine("\n 15. Close up with D2 (spec 5.3) and the D2 wiring (a source scan):");
        var d = env.D2;
        {
            var p = d.Rich(day: 3, weekday: 2, salt: 0xC100);
            var c = env.Cal(p);
            var shop = d.Shop(p, c);
            LastCall.Choose(c, p, shop, null, LastCall.BoxEnd);
            p.Calendar.Spent = 2;
            var evening = LastCall.CloseUpLine(c);
            p.Calendar.Spent = 3;
            var late = LastCall.CloseUpLine(c);
            LastCall.Buy(p, c, shop);
            var bought = LastCall.CloseUpLine(c);
            var e = d.Attach(env.Save(day: 3, weekday: 2, salt: 0xC101));
            var ec = env.Cal(e);
            var esh = d.Shelves(e);
            esh.OnSale = Array.Empty<PackSet>();
            var eshop = d.Shop(e, ec, null, esh);
            eshop.Tournament = null;
            LastCall.Choose(ec, e, eshop, null);
            e.Calendar.Spent = 3;
            var none = LastCall.CloseUpLine(ec);
            // Overtime's: before buying, bought with time left, bought with the time spent (an event holding past the day).
            var o = env.Save(day: 3, weekday: 2, salt: 0xC102);
            o.Earn(Ledger.Debug, 100_000);
            var oc = env.Cal(o);
            Singles(oc, 3);
            var notYet = Overtime.CloseUpLine(oc);
            Overtime.Buy(oc, o, env.Circuits);
            var withTime = Overtime.CloseUpLine(oc);
            Singles(oc, 1);
            var oneLeft = Overtime.CloseUpLine(oc);
            o.Calendar.Spent = 5;
            var spent = Overtime.CloseUpLine(oc);
            string wantOt = Br("closeup") ? "" : OvertimeClause;
            string N(string? s) => s ?? "null";
            Check($"Last call's clause: Evening {N(evening)}; Late, unbought \"{N(late)}\"; bought {N(bought)}; no deal today {N(none)}; no calendar {N(LastCall.CloseUpLine(null))}. "
                  + $"Overtime's: not bought {N(notYet)}; bought, 2 left \"{N(withTime)}\"; 1 left \"{N(oneLeft)}\"; the time spent {N(spent)}",
                evening == null && late == LastCallClause && bought == null && none == null && LastCall.CloseUpLine(null) == null
                && notYet == null && withTime == wantOt && oneLeft == OvertimeClause && spent == null && Overtime.CloseUpLine(null) == null);
        }
        // The scan.
        var scripts = Path.Combine(root, "unity", "Assets", "Scripts");
        var ui = Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetFileName(f).EndsWith("Check.cs", StringComparison.Ordinal))
            .GroupBy(f => Path.GetFileName(f)!).ToDictionary(g => g.Key, g => string.Join("\n", g.Select(File.ReadAllText)));
        var engineDir = Path.Combine(root, "src", "Ygo.Engine", "Campaign");
        var engine = new[] { "GradeEconomy.cs", "MothsVan.cs", "Profile.cs" }.ToDictionary(f => f, f => File.ReadAllText(Path.Combine(engineDir, f)));
        var found = D2WiringFindings(ui, engine);
        void Group(string what, params string[] kinds)
        {
            var mine = found.Where(f => kinds.Contains(f.Kind)).ToList();
            Check(what + (mine.Count > 0 ? ": " + string.Join("; ", mine.Select(f => f.Message)) : ""), mine.Count == 0);
        }
        Console.WriteLine($"    ({ui.Count} files scanned under unity/Assets/Scripts, *Check.cs aside; Camp/GradeEconomy.cs, MothsVan.cs, Profile.SellPrice)");
        Group($"LastCall.Buy, Overtime.Buy (calls, method groups, qualified) and the CloseUpLine clauses only in {CloseUpHome}; no using static or alias hiding a call; no other Unity file writes OvertimeDay, State.LastCall or an offer's Bought, or calls LastCall.Choose( / LastCall.EnsureToday(", "lcbuy", "otbuy", "closeline", "hidden", "state");
        Group($"wired: {CloseUpHome} calls LastCall.Buy and Overtime.Buy, and appends Last call's then Overtime's clause after Stage 2's forfeit clauses", "wired", "order");
        Group("no Overtime or Last call state read in GradeEconomy.cs (the Sell desk, the used market), MothsVan.cs or Profile.SellPrice", "price");

        var good = D2WiringFindings(GoodUi2(), GoodEngine());
        string H(Dictionary<string, string> u) => u[CloseUpHome];
        var probes = new (string what, Action<Dictionary<string, string>, Dictionary<string, string>> make, string kind, string where)[]
        {
            ("LastCall.Buy in ShopScreen.cs", (u, e) => u["ShopScreen.cs"] += "void X() { var got = LastCall.Buy(p, c, s); }\n", "lcbuy", "ShopScreen.cs"),
            ("Overtime.Buy in CampaignScreen.cs", (u, e) => u["CampaignScreen.cs"] += "void Y() { if (Overtime.Buy(c, p, k)) Save(); }\n", "otbuy", "CampaignScreen.cs"),
            ("LastCall.Buy as a method group", (u, e) => u["DuelController.cs"] = "Func<Profile, GameCalendar, LastCallShop, LastCallPurchase?> f = LastCall.Buy;\n", "lcbuy", "DuelController.cs"),
            ("Overtime.Buy fully qualified", (u, e) => u["CalendarChip.cs"] = "void Z() { Ygo.Engine.Campaign.Overtime.Buy(c, p, k); }\n", "otbuy", "CalendarChip.cs"),
            ("a using static LastCall", (u, e) => u["ShopScreen.cs"] = "using static Ygo.Engine.Campaign.LastCall;\nvoid Z() { Buy(p, c, s); }\n", "hidden", "ShopScreen.cs"),
            ("an aliased LastCall.Buy", (u, e) => u["ShopScreen.cs"] = "using LC = Ygo.Engine.Campaign.LastCall;\nvoid Z() { LC.Buy(p, c, s); }\n", "hidden", "ShopScreen.cs"),
            ("an aliased Overtime.Buy", (u, e) => u["CalendarChip.cs"] = "using OT = Ygo.Engine.Campaign.Overtime;\nvoid Z() { OT.Buy(c, p, k); }\n", "hidden", "CalendarChip.cs"),
            ("OvertimeDay written in ShopScreen.cs", (u, e) => u["ShopScreen.cs"] += "void W() { c.State.OvertimeDay = c.Day; }\n", "state", "ShopScreen.cs"),
            ("State.LastCall written in CampaignScreen.cs", (u, e) => u["CampaignScreen.cs"] += "void W() { _state.Calendar!.State.LastCall = null; }\n", "state", "CampaignScreen.cs"),
            ("an offer's Bought written in ShopScreen.cs", (u, e) => u["ShopScreen.cs"] += "void W(LastCallOffer offer) { offer.Bought = true; }\n", "state", "ShopScreen.cs"),
            ("LastCall.Choose in a DuelController", (u, e) => u["DuelController.cs"] = "void W() { LastCall.Choose(c, p, s, null); }\n", "state", "DuelController.cs"),
            ("LastCall.EnsureToday in CalendarChip.cs", (u, e) => u["CalendarChip.cs"] = "void W() { LastCall.EnsureToday(c, p, () => s); }\n", "state", "CalendarChip.cs"),
            ("a read of State.LastCall and OvertimeDay (a right form: no finding)", (u, e) => u["ShopScreen.cs"] += "bool R() => c.State.LastCall == null || c.State.OvertimeDay == c.Day;\n", "", ""),
            ("a clause in CampaignScreen.cs", (u, e) => u["CampaignScreen.cs"] += "string P() => LastCall.CloseUpLine(c) ?? \"\";\n", "closeline", "CampaignScreen.cs"),
            ("no Overtime clause", (u, e) => u[CloseUpHome] = H(u).Replace(" if (Overtime.CloseUpLine(c) is string ot) lines.Add(ot);\n", ""), "wired", CloseUpHome),
            ("no BuyOvertime", (u, e) => u[CloseUpHome] = H(u).Replace("if (!Overtime.Buy(Calendar!, Profile!, Circuits)) return false; ", ""), "wired", CloseUpHome),
            ("the clauses before Stage 2's", (u, e) => u[CloseUpHome] = H(u).Replace(" if (c.ChallengesOn && Career.ForfeitNote(p, c) is string note) lines.Add(note);\n", "")
                .Replace(" return lines.Count", " if (c.ChallengesOn && Career.ForfeitNote(p, c) is string note) lines.Add(note);\n return lines.Count"), "order", CloseUpHome),
            ("Overtime's clause before Last call's", (u, e) => u[CloseUpHome] = H(u).Replace(" if (LastCall.CloseUpLine(c) is string last) lines.Add(last);\n if (Overtime.CloseUpLine(c) is string ot) lines.Add(ot);\n",
                " if (Overtime.CloseUpLine(c) is string ot) lines.Add(ot);\n if (LastCall.CloseUpLine(c) is string last) lines.Add(last);\n"), "order", CloseUpHome),
            ("a return when Stage 2 has nothing", (u, e) => u[CloseUpHome] = H(u).Replace(" var lines = new List<string>();\n", " if (!c.ChallengesOn || Career.ForfeitNote(p, c) == null) return null;\n var lines = new List<string>();\n"), "order", CloseUpHome),
            ("the clauses in a method that never asks Stage 2", (u, e) => u[CloseUpHome] = GoodBuys
                + "public string? CloseUpForfeit() { return null; }\npublic string? Clauses() { var a = LastCall.CloseUpLine(Calendar); var b = Overtime.CloseUpLine(Calendar); return a ?? b; }\n", "order", CloseUpHome),
            ("the Sell desk reading OvertimeToday", (u, e) => e["GradeEconomy.cs"] += "static int Deal(GameCalendar c) => c.OvertimeToday ? 1 : 0;\n", "price", "GradeEconomy.cs"),
            ("the van reading today's Last call", (u, e) => e["MothsVan.cs"] += "static int Deal(Profile p) => p.Calendar.LastCall?.Price ?? 0;\n", "price", "MothsVan.cs"),
            ("SellPrice reading OvertimeDay", (u, e) => e["Profile.cs"] = "public int SellPrice(CardCopy copy) => Calendar.OvertimeDay >= 0 ? 0 : copy.Paid / 2;\n", "price", "Profile.cs"),
            ("the clauses in their own method after CloseUpForfeit() (a right form: no finding)", (u, e) => u[CloseUpHome] = GoodBuys
                + "public string? CloseUpForfeit() { if (Calendar is not GameCalendar c || Career.ForfeitNote(Profile!, c) == null) return null; return Career.ForfeitNote(Profile!, c); }\n"
                + "public string? CloseUpClauses() { var s = CloseUpForfeit(); var more = new[] { LastCall.CloseUpLine(Calendar), Overtime.CloseUpLine(Calendar) }; return s; }\n", "", ""),
            ("Stage 2 in a helper called after the clauses", (u, e) => u[CloseUpHome] = GoodBuys
                + "public string? CloseUpForfeit()\n{\n var parts = new List<string>();\n if (LastCall.CloseUpLine(Calendar) is string last) parts.Add(last);\n if (Overtime.CloseUpLine(Calendar) is string ot) parts.Add(ot);\n"
                + " if (Stage2Forfeit() is string s) parts.Add(s);\n return parts.Count == 0 ? null : string.Join(\" \", parts);\n}\n"
                + "private string? Stage2Forfeit()\n{\n if (Calendar is not GameCalendar c || Career.ForfeitNote(Profile!, c) == null) return null;\n return Career.ForfeitNote(Profile!, c);\n}\n", "order", CloseUpHome),
            ("Stage 2 in a helper called first (a right form: no finding)", (u, e) => u[CloseUpHome] = GoodBuys
                + "public string? CloseUpForfeit()\n{\n var parts = new List<string>();\n if (Stage2Forfeit() is string s) parts.Add(s);\n if (LastCall.CloseUpLine(Calendar) is string last) parts.Add(last);\n"
                + " if (Overtime.CloseUpLine(Calendar) is string ot) parts.Add(ot);\n return parts.Count == 0 ? null : string.Join(\" \", parts);\n}\n"
                + "private string? Stage2Forfeit()\n{\n if (Calendar is not GameCalendar c || Career.ForfeitNote(Profile!, c) == null) return null;\n return Career.ForfeitNote(Profile!, c);\n}\n", "", ""),
            ("a comment naming LastCall.Buy (a right form: no finding)", (u, e) => u["ShopScreen.cs"] += "// BuyLastCall calls LastCall.Buy( and saves.\n", "", ""),
        };
        var missed = new List<string>();
        foreach (var (what, make, kind, where) in probes)
        {
            var (u, e) = (GoodUi2(), GoodEngine());
            make(u, e);
            var got = D2WiringFindings(u, e);
            if (kind.Length == 0 ? got.Count != 0 : !(got.Count == 1 && got[0].Kind == kind && got[0].Where == where))
                missed.Add($"{what}: {(got.Count == 0 ? "not caught" : string.Join(" + ", got.Select(g => $"{g.Kind} {g.Where}")))}");
        }
        Check($"a probe shows each D2 form caught: the right forms give {good.Count} findings{(good.Count > 0 ? " (" + string.Join("; ", good.Select(g => g.Message)) + ")" : "")}; "
              + $"{probes.Length - missed.Count} of {probes.Length} forms judged right{(missed.Count > 0 ? ": " + string.Join("; ", missed) : "")}",
            good.Count == 0 && missed.Count == 0);
    }

    // ---------------- 16. save ----------------

    private static void Step16Save2(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 16. The D2 save lines (spec 9):");
        var d = env.D2;
        var decks = new[] { d.ShortDeck() };
        {
            var rows = new List<string>();
            bool ok = true;
            int want = Br("save2") ? 2 : 1;
            for (int i = 0; i < Kinds.Length; i++)
            {
                var kind = Kinds[i];
                var p = d.Rich(day: 6, weekday: kind == LastCall.LastTp ? 5 : 2, salt: 0x5A00u + (uint)i);
                var c = env.Cal(p);
                var shelves = d.Shelves(p);
                GusPick.Choose(c, shelves);
                var o = LastCall.Choose(c, p, d.Shop(p, c, decks, shelves), null, kind);
                if (i % 2 == 1) { p.Calendar.Spent = 3; ok &= LastCall.Buy(p, c, d.Shop(p, c, decks, shelves)) != null; }
                var lines = env.Lines(p).Where(l => l.StartsWith("calendarlast ")).ToList();
                var q = env.Reload(p);
                ok &= o != null && lines.Count == want && Sig(q.Calendar.LastCall) == Sig(p.Calendar.LastCall) && q.Calendar.LastCall!.Bought == (i % 2 == 1);
                rows.Add(lines.FirstOrDefault() ?? "none");
            }
            var t = env.Save(day: 6, weekday: 2);
            t.Calendar.OvertimeDay = 6;
            var otLines = env.Lines(t).Where(l => l.StartsWith("calendarot")).ToList();
            var tq = env.Reload(t);
            ok &= otLines.SequenceEqual(new[] { "calendarot 6" }) && tq.Calendar.OvertimeDay == 6 && env.Cal(tq).DayTime == env.Overlaid.DayTime + 1;
            var n = env.Save(day: 6, weekday: 2);
            n.Calendar.LastCall = new LastCallOffer { Day = 6, Kind = LastCallOffer.None };
            var nq = env.Reload(n);
            ok &= nq.Calendar.LastCall?.Kind == LastCallOffer.None && nq.Calendar.LastCall.Payload == "";
            Check($"calendarlast round-trips for each kind ({string.Join(" | ", rows.Select(r => r.Length > 90 ? r.Substring(0, 90) + "..." : r))}), bought and not; \"-\" too; calendarot ({string.Join(" | ", otLines)}) "
                  + $"loads as day-time {env.Cal(tq).DayTime}", ok);
        }
        {
            // Today's only: yesterday's lines are dropped at load, and a stale state writes nothing.
            var p = env.Save(day: 6, weekday: 2);
            var text = env.Text(p) + "calendarlast 5 box-end 360 0 LOB\ncalendarot 5\n";
            var q = env.FromText(text);
            var s = env.Save(day: 6, weekday: 2);
            s.Calendar.OvertimeDay = 5;
            s.Calendar.LastCall = new LastCallOffer { Day = 5, Kind = LastCall.BoxEnd, Payload = "LOB", Price = 360 };
            var written = env.Lines(s).Where(l => l.StartsWith("calendarlast") || l.StartsWith("calendarot")).ToList();
            Check($"today's only: yesterday's calendarlast and calendarot dropped at load (LastCall {Sig(q.Calendar.LastCall)}, OvertimeDay {q.Calendar.OvertimeDay}, day-time {env.Cal(q).DayTime}); "
                  + $"a state from yesterday writes {written.Count} lines",
                q.Calendar.LastCall == null && q.Calendar.OvertimeDay == -1 && env.Cal(q).DayTime == env.Overlaid.DayTime && written.Count == 0);
        }
        {
            // Yesterday's kind (calendarlastwas): written for today only, read back as the calendar's YesterdayLastCallKind.
            var p = env.Save(day: 6, weekday: 2);
            p.Calendar.LastCallWasDay = 6;
            p.Calendar.LastCallWas = LastCall.Bag;
            var lines = env.Lines(p).Where(l => l.StartsWith("calendarlastwas ")).ToList();
            var q = env.Reload(p);
            var stale = env.Save(day: 6, weekday: 2);
            stale.Calendar.LastCallWasDay = 5;
            stale.Calendar.LastCallWas = LastCall.Bag;
            int staleLines = env.Lines(stale).Count(l => l.StartsWith("calendarlastwas"));
            var old = env.FromText(env.Text(env.Save(day: 6, weekday: 2)) + "calendarlastwas 5 bag\n");
            var dash = env.Save(day: 6, weekday: 2);
            dash.Calendar.LastCallWasDay = 6;
            dash.Calendar.LastCallWas = LastCallOffer.None;
            int dashLines = env.Lines(dash).Count(l => l.StartsWith("calendarlastwas"));
            string N(string? x) => x ?? "null";
            Check($"calendarlastwas round-trips (\"{string.Join(" | ", lines)}\" -> yesterday's kind {N(env.Cal(q).YesterdayLastCallKind)}); a day-old one writes {staleLines} lines and loads as "
                  + $"{N(env.Cal(old).YesterdayLastCallKind)}; \"-\" writes {dashLines}",
                lines.SequenceEqual(new[] { "calendarlastwas 6 bag" }) && env.Cal(q).YesterdayLastCallKind == LastCall.Bag && staleLines == 0
                && env.Cal(old).YesterdayLastCallKind == null && dashLines == 0);
        }
        {
            var plain = new Profile();
            var p1 = Path.Combine(env.Scratch, "plain2-1.txt");
            var p2 = Path.Combine(env.Scratch, "plain2-2.txt");
            plain.Save(p1, backup: false);
            Profile.Load(p1)!.Save(p2, backup: false);
            var lines = File.ReadAllLines(p1).Where(l => l.StartsWith("calendarlast") || l.StartsWith("calendarot")).ToList();
            var fresh = new CalendarState();
            Check($"a default state writes nothing ({lines.Count} D2 lines; OvertimeDay {fresh.OvertimeDay}, LastCall {Sig(fresh.LastCall)}, IsDefault {fresh.IsDefault}) and a new Profile re-saves byte for byte "
                  + $"({File.ReadAllText(p1) == File.ReadAllText(p2)})",
                lines.Count == 0 && fresh.OvertimeDay == -1 && fresh.LastCall == null && fresh.LastCallWasDay == -1 && fresh.IsDefault && File.ReadAllText(p1) == File.ReadAllText(p2));
        }
        {
            // An older build's save (the D2 lines removed) and an old save from before D2: no Last call bought, no Overtime, nothing owed.
            var p = d.Rich(day: 6, weekday: 2, salt: 0x5B00);
            var c = env.Cal(p);
            var shelves = d.Shelves(p);
            GusPick.Choose(c, shelves);
            var original = LastCall.Choose(c, p, d.Shop(p, c, decks, shelves), null);
            p.Calendar.Spent = 3;
            bool boughtFirst = LastCall.Buy(p, c, d.Shop(p, c, decks, shelves)) != null;
            Overtime.Buy(c, p, env.Circuits);
            var all = env.Lines(p);
            var marks = all.Where(l => l.StartsWith("calendarbought ") && l.EndsWith(" " + LastCall.Thing)).ToList();
            // An older build drops calendarlast and calendarot (it doesn't know them) and keeps calendarbought (a Stage 1 line).
            var text = string.Join("\n", all.Where(l => !l.StartsWith("calendarlast") && !l.StartsWith("calendarot"))) + "\n";
            var q = d.Attach(env.FromText(text));
            var qc = env.Cal(q);
            bool loaded = q.Calendar.LastCall == null && q.Calendar.OvertimeDay == -1 && qc.DayTime == env.Overlaid.DayTime && q.Dp == p.Dp;
            var qq = q;
            bool chose = LastCall.EnsureToday(qc, q, () => d.Shop(qq, qc, decks));
            q.Calendar.Spent = 3;
            var again = q.Calendar.LastCall;
            int dpq = q.Dp;
            bool sameDeal = again != null && original != null && again.Kind == original.Kind && again.Payload == original.Payload && again.Price == original.Price;
            bool stillBought = again != null && again.Bought && LastCall.Buy(q, qc, d.Shop(q, qc, decks)) == null && q.Dp == dpq;
            // A hand edit that drops calendarbought too: the deal is offered again (accepted: printed, not judged).
            var bare = d.Attach(env.FromText(string.Join("\n", all.Where(l => !l.StartsWith("calendarlast") && !l.StartsWith("calendarot") && !marks.Contains(l))) + "\n"));
            var bc = env.Cal(bare);
            LastCall.EnsureToday(bc, bare, () => d.Shop(bare, bc, decks));
            Console.WriteLine($"    (note) with calendarbought removed by hand as well, today's deal comes back {(bare.Calendar.LastCall?.Bought == true ? "bought" : "UNBOUGHT and buyable again")} (accepted: a hand edit)");
            // An old save from before D2 (a Stage 2 save on its day, at Late).
            var old = d.Rich(day: 8, weekday: 3, salt: 0x5B01);
            var oc = env.Cal(old);
            GusPick.Choose(oc, d.Shelves(old));
            Singles(oc, 3);
            var oldText = env.Text(old);
            var r = d.Attach(env.FromText(oldText));
            var rc = env.Cal(r);
            bool oldOk = !oldText.Contains("calendarlast") && !oldText.Contains("calendarot") && r.Calendar.LastCall == null && r.Calendar.OvertimeDay == -1 && r.Dp == old.Dp
                         && LastCallSinks.Concat(new[] { Ledger.Overtime }).All(k => !r.DpSpent.ContainsKey(k)) && rc.DayTime == env.Overlaid.DayTime && LastCall.Shown(rc) == null
                         && Overtime.Blocked(rc, r, env.Circuits) == null;
            Check($"an older build's save (calendarlast and calendarot removed, \"{string.Join(" | ", marks)}\" kept) loads with no Last call and no Overtime, DP as written ({loaded}); "
                  + $"today's deal is chosen again ({chose}): the same deal ({sameDeal}: {Sig(again)}), still bought, not sold again ({stillBought}); a save from before D2 at Late loads "
                  + $"with nothing bought, nothing owed, DP unchanged, Overtime on sale ({oldOk})",
                boughtFirst && marks.Count == 1 && loaded && chose && sameDeal && stillBought && oldOk);
        }
        {
            // Hostile lines: never a throw, nothing owed, nothing sold.
            var b = d.Rich(day: 6, weekday: 2, salt: 0x5C00);
            var baseText = env.Text(b);
            var hostile = new[]
            {
                "calendarlast -1 box-end 360 0 LOB", "calendarlast 999999999999 bag 510 0 A,B,C", "calendarlast 6 one-short 175 0 not-a-code",
                "calendarlast 6 one-short 175 0 1", "calendarlast 6 mystery-kind 100 0 whatever", "calendarlast 6 binder 385 0 2005 1:Garbage",
                "calendarlast 6 box-end 360 0 NO-SUCH-SET", "calendarlast 6 bag 510 0 NO-A,NO-B,NO-C", "calendarlast 6 last-tp 900 0 NO-TP",
                "calendarlast 6 box-end 360 2 LOB", "calendarlast 6 box-end -5 0 LOB", "calendarlast 6 box-end 99999999999 0 LOB", "calendarlast 6", "calendarlast",
                "calendarlast 6 Box_End 360 0 LOB", "calendarot -3", "calendarot 99999999999", "calendarot x", "calendarot",
                "calendarlast 6 bag 510 0 NO-A,NO-B,NO-C\ncalendarlast 6 box-end 360 1 LOB", "calendarot 6\ncalendarot 6",
                "calendarlastwas -1 bag", "calendarlastwas 99999999999 bag", "calendarlastwas 6 -", "calendarlastwas 6 Bad_Kind", "calendarlastwas 6", "calendarlastwas",
                "calendarlastwas 6 mystery-kind", "calendarlastwas 6 bag\ncalendarlastwas 6 box-end",
            };
            var bad = new List<string>();
            foreach (var line in hostile)
            {
                try
                {
                    var q = env.FromText(baseText + line + "\n");
                    if (q == null) { bad.Add($"{line}: no save"); continue; }
                    d.Attach(q);
                    var qc = env.Cal(q);
                    q.Calendar.Spent = 3;
                    int dp = q.Dp;
                    var buy = LastCall.Buy(q, qc, d.Shop(q, qc, decks));
                    bool otOk = line.StartsWith("calendarot 6") ? q.Calendar.OvertimeDay == 6 : q.Calendar.OvertimeDay == -1;
                    var resaved = env.Lines(q).Where(l => l.StartsWith("calendarlast ") || l.StartsWith("calendarot")).ToList();
                    if (buy != null || q.Dp != b.Dp || dp != b.Dp || !otOk || resaved.Count > 2) bad.Add($"{line.Replace("\n", " + ")}: buy {(buy == null ? "refused" : "SOLD")}, DP {q.Dp - b.Dp:+#,0;-#,0;0}, ot {q.Calendar.OvertimeDay}");
                }
                catch (Exception ex) { bad.Add($"{line.Replace("\n", " + ")}: threw {ex.GetType().Name}: {ex.Message}"); }
            }
            Check($"{hostile.Length} hostile lines (negative and huge days, garbage payloads, an unknown kind, a card and set codes that don't exist, bad fields, doubled lines) load "
                  + $"without a throw, sell nothing and owe nothing{(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}", bad.Count == 0);
        }
    }
}
