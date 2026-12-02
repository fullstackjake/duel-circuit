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
/// `--slot` prints, for that part of the day, what the gate says of every event and who is in on each weekday (never saved).
/// Scratch saves go to a temp folder and are removed; no real save is touched.
/// </summary>
public static class DaytimeTest
{
    /// <summary>The steps `--break` can feed a wrong expectation, to see their line fail (one a step, in step order).</summary>
    public static readonly string[] Breaks = { "data", "grammar", "slots", "overlay", "gate", "open", "firstlight", "hours", "save", "wiring" };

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
        Console.WriteLine("\nThe day at Gus's, Stage D1 (DAYTIME-SPEC 12.1):");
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
            && pools.All(p => p.Hook is "footer" or "arrival" || p.Hook == ShopVoice.SlotTurnHook));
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
            (null, CareerMode.Alley), (null, CareerMode.Bracket), (null, CareerMode.Locals), (null, CareerMode.Road),
            (CalendarEvents.TagCup(env.Circuits.TagCups[0]), CareerMode.Tag), (CalendarEvents.LibraryCup(env.Library.Cups[0]), CareerMode.Cup),
            (CalendarEvents.EveryEra, CareerMode.Final), (MidnightId, CareerMode.Bracket), (CalendarEvents.Locals, CareerMode.Locals), (CalendarEvents.Road, CareerMode.Road),
        };
        var wrongYes = yes.Where(x => !Daytime.FirstLightFor(fc, x.ev, x.mode)).Select(x => $"{x.mode}").ToList();
        var wrongNo = no.Where(x => Daytime.FirstLightFor(fc, x.ev, x.mode)).Select(x => $"{x.mode} {x.ev ?? "single"}").ToList();
        fresh.Calendar.Spent = 1;
        bool afternoon = Daytime.FirstLightFor(fc, null, CareerMode.Circuit);
        fresh.Calendar.Spent = 0;
        bool none = Daytime.FirstLightFor(null, null, CareerMode.Circuit);
        Check($"FirstLightFor true for a circuit single, a guest, a ladder seat and a won-match rematch (tag, cup, round){(wrongYes.Count > 0 ? "; false for " + string.Join(", ", wrongYes) : "")}; "
              + $"false for the alley, brackets, Locals, the Road and every event duel{(wrongNo.Count > 0 ? "; true for " + string.Join(", ", wrongNo) : "")}; false in the Afternoon ({afternoon}) "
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
        ("Road", "DuelController.Road.cs", @"NewDuel\(\)", 1, false, null),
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
        ["DuelController.Road.cs"] = "void R() { CoinToss(\"You\", opponent.Name, a.Deck, deck, () => NewDuel()); }\n",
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
}
