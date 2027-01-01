using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>One weekday of the schedule (campaign/calendar.txt's day: and pick: lines).</summary>
    public sealed class CalendarDay
    {
        public int Weekday;
        public string Name = "", Line = "", PickRule = "any", PickReason = "";
    }

    /// <summary>A counter product sold only some days (product: and only: lines).</summary>
    public sealed class CalendarProduct
    {
        public string Id = "", Kind = "", Name = "";
        public int Limit;
        /// <summary>The weekdays it is sold (its only: line), 0 Monday.</summary>
        public IReadOnlyList<int> Days = Array.Empty<int>();
    }

    /// <summary>
    /// The week at Gus's as data (campaign/calendar.txt, docs/dev/CALENDAR-SPEC-2026-12-01.md section 4): the rules, the seven
    /// days with their Pick rules, the events and their costs, and the counter products. <see cref="Parse"/> never throws: every
    /// problem goes to <see cref="Problems"/>. Whether the calendar runs (a missing file, or problems) is the app's decision;
    /// a <see cref="GameCalendar"/> over <see cref="Empty"/> spends, gates and turns nothing.
    /// </summary>
    public sealed class CalendarSchedule
    {
        public const string FileName = "calendar.txt";
        public const int NameMax = 18, LineMax = 70, ReasonMax = 60;
        public static readonly string[] PickRules = { "newest", "back", "rarity", "house", "circuit", "any" };
        public static readonly string[] ProductKinds = { "tournament" };
        public const string TagCupKind = "tagcup", LibraryKind = "library", BracketKind = "bracket", GuestKind = "guest";
        public static readonly string[] BracketKinds = { Brackets.BrawlKind, Brackets.MidnightKind, Brackets.InvitationalKind };

        public static readonly CalendarSchedule Empty = new CalendarSchedule();

        private readonly List<CalendarDay> _days = Enumerable.Range(0, 7).Select(d => new CalendarDay { Weekday = d, Name = GameCalendar.DayName(d) }).ToList();
        private readonly List<CalendarEvent> _events = new List<CalendarEvent>();
        private readonly List<CalendarProduct> _products = new List<CalendarProduct>();
        private readonly List<string> _problems = new List<string>();
        private readonly List<string> _notes = new List<string>();
        private bool _any;

        private CalendarSchedule() { }

        /// <summary>Nothing parsed (the <see cref="Empty"/> schedule, or a file with no day: or event: line).</summary>
        public bool IsEmpty => !_any;
        public int DayTime { get; private set; } = 4;
        public int CloseUpAfter { get; private set; } = 1;
        public int EventDuels { get; private set; } = 8;
        public string FirstDayUntil { get; private set; } = "";
        public int PickOff { get; private set; } = 15;
        public int PickPacks { get; private set; } = 10;
        public int TournamentPrice { get; private set; } = 150;
        /// <summary>Stage 2's rules (CALENDAR-SPEC 7.3): counted duels a day and a week before challenges pay, and the calendar DP a
        /// week pays at most. 0 until a rule: line sets them; all three at 0 (a Stage 1 file) means challenges are off.</summary>
        public int DailyMin { get; private set; }
        public int WeeklyMin { get; private set; }
        public int WeekCap { get; private set; }
        /// <summary>Some Stage 2 rule is set: the daily and weekly challenges run.</summary>
        public bool Challenges => DailyMin > 0 || WeeklyMin > 0 || WeekCap > 0;
        /// <summary>Always 7, Monday first (a weekday without a day: line keeps its plain name and reports a problem).</summary>
        public IReadOnlyList<CalendarDay> Days => _days;
        public IReadOnlyList<CalendarEvent> Events => _events;
        public IReadOnlyList<CalendarProduct> Products => _products;
        public IReadOnlyList<string> Problems => _problems;
        /// <summary>What <see cref="Check(Circuits, Library?)"/> dropped (one line each), for the app to log: never a reason to turn the calendar off.</summary>
        public IReadOnlyList<string> Notes => _notes;

        /// <summary>A missing file is <see cref="Empty"/>.</summary>
        public static CalendarSchedule Load(string campaignDir)
        {
            var path = Path.Combine(campaignDir, FileName);
            if (!File.Exists(path)) return Empty;
            try { return Parse(File.ReadAllText(path)); }
            catch (IOException e)
            {
                var broken = new CalendarSchedule();
                broken._problems.Add($"{FileName}: {e.Message}");
                return broken;
            }
        }

        public static CalendarSchedule Parse(string text)
        {
            var s = new CalendarSchedule();
            var dayLines = new int[7];
            var pickLines = new int[7];
            var only = new List<(int line, List<int> days, string product)>();
            int lineNo = 0;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var colon = line.IndexOf(':');
                if (colon <= 0) { s._problems.Add($"line {lineNo}: no ':'"); continue; }
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                var parts = value.Split('|').Select(p => p.Trim()).ToArray();
                string where = $"line {lineNo} ({key})";
                switch (key)
                {
                    case "rule":
                        s.ParseRule(value, where);
                        break;
                    case "day":
                    {
                        if (parts.Length != 3) { s._problems.Add($"{where}: day: <weekday> | <name> | <line>"); break; }
                        int w = GameCalendar.ParseWeekday(parts[0]);
                        if (w < 0) { s._problems.Add($"{where}: unknown weekday {parts[0]}"); break; }
                        s._any = true;
                        if (++dayLines[w] > 1) { s._problems.Add($"{where}: a second day: line for {GameCalendar.DayName(w)}"); break; }
                        if (parts[1].Length == 0 || parts[1].Length > NameMax) s._problems.Add($"{where}: the name is {parts[1].Length} characters (1 to {NameMax})");
                        if (parts[2].Length > LineMax) s._problems.Add($"{where}: the line is {parts[2].Length} characters (at most {LineMax})");
                        s._days[w].Name = parts[1];
                        s._days[w].Line = parts[2];
                        break;
                    }
                    case "pick":
                    {
                        if (parts.Length != 3) { s._problems.Add($"{where}: pick: <weekday> | <rule> | <reason>"); break; }
                        int w = GameCalendar.ParseWeekday(parts[0]);
                        if (w < 0) { s._problems.Add($"{where}: unknown weekday {parts[0]}"); break; }
                        if (++pickLines[w] > 1) { s._problems.Add($"{where}: a second pick: line for {GameCalendar.DayName(w)}"); break; }
                        var rule = parts[1].ToLowerInvariant();
                        if (!PickRules.Contains(rule)) { s._problems.Add($"{where}: unknown pick rule {parts[1]}"); break; }
                        if (parts[2].Length > ReasonMax) s._problems.Add($"{where}: the reason is {parts[2].Length} characters (at most {ReasonMax})");
                        s._days[w].PickRule = rule;
                        s._days[w].PickReason = parts[2];
                        break;
                    }
                    case "event":
                        s.ParseEvent(parts, where);
                        break;
                    case "only":
                    {
                        if (parts.Length != 2 || !parts[1].StartsWith("product:", StringComparison.Ordinal)) { s._problems.Add($"{where}: only: <weekday>[,...] | product:<id>"); break; }
                        var days = s.Weekdays(parts[0], where);
                        if (days == null) break;
                        only.Add((lineNo, days, parts[1].Substring("product:".Length).Trim()));
                        break;
                    }
                    case "product":
                    {
                        if (parts.Length != 4) { s._problems.Add($"{where}: product: <id> | <kind> | <name> | <limit a day>"); break; }
                        if (!ProductKinds.Contains(parts[1])) { s._problems.Add($"{where}: unknown product kind {parts[1]}"); break; }
                        if (!int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var limit) || limit < 1 || limit > 99)
                        { s._problems.Add($"{where}: the limit {parts[3]} is not 1-99"); break; }
                        if (parts[0].Length == 0 || parts[0].Contains(' ')) { s._problems.Add($"{where}: the id must be one word"); break; }
                        if (s._products.Any(p => p.Id == parts[0])) { s._problems.Add($"{where}: a second product {parts[0]}"); break; }
                        s._products.Add(new CalendarProduct { Id = parts[0], Kind = parts[1], Name = parts[2], Limit = limit });
                        break;
                    }
                    default:
                        s._problems.Add($"{where}: unknown key {key}");
                        break;
                }
            }
            if (s._any)
                for (int w = 0; w < 7; w++)
                    if (dayLines[w] == 0) s._problems.Add($"{GameCalendar.DayName(w)}: no day: line");
            foreach (var (line, days, id) in only)
            {
                var product = s._products.FirstOrDefault(p => p.Id == id);
                if (product == null) { s._problems.Add($"line {line} (only): no product {id}"); continue; }
                if (product.Days.Count > 0) { s._problems.Add($"line {line} (only): a second only: line for product {id}"); continue; }
                product.Days = days.Distinct().OrderBy(d => d).ToList();
            }
            foreach (var p in s._products.Where(p => p.Days.Count == 0)) s._problems.Add($"product {p.Id}: no only: line");
            if (s._products.Count > 0) s._any = true;
            if (s.CloseUpAfter > s.DayTime) s._problems.Add($"rule closeup-after {s.CloseUpAfter}: more than day-time {s.DayTime}");
            if (s.Challenges && (s.DailyMin == 0 || s.WeeklyMin == 0 || s.WeekCap == 0))
                s._problems.Add("rules daily-min, weekly-min and week-cap: give all three or none");
            if (s.DailyMin > 0 && s.WeeklyMin > 0 && s.WeeklyMin < 5 * s.DailyMin)
                s._problems.Add($"rule weekly-min {s.WeeklyMin}: less than 5 x daily-min {s.DailyMin}");
            // The proven bound (CALENDAR-SPEC 7.3): at most 75 calendar DP a counted duel over a week's minimum.
            if (s.WeekCap > 0 && s.WeeklyMin > 0 && s.WeekCap > 75 * s.WeeklyMin)
                s._problems.Add($"week-cap {s.WeekCap} is more than 75 DP a counted duel at weekly-min {s.WeeklyMin}");
            return s;
        }

        private void ParseRule(string value, string where)
        {
            var space = value.IndexOf(' ');
            var name = (space < 0 ? value : value.Substring(0, space)).Trim().ToLowerInvariant();
            var arg = space < 0 ? "" : value.Substring(space + 1).Trim();
            if (name == "first-day-until")
            {
                if (arg.Length == 0) _problems.Add($"{where}: first-day-until names no circuit");
                FirstDayUntil = arg;
                return;
            }
            (int min, int max)? range = name switch
            {
                "day-time" => (2, 8),
                "closeup-after" => (1, 8),
                "event-duels" => (3, 12),
                "pick-off" => (0, 30),
                "pick-packs" => (0, 20),
                "tournament-price" => (100, 300),
                "daily-min" => (1, 12),
                "weekly-min" => (1, 100),
                "week-cap" => (100, 5000),
                _ => null,
            };
            if (range == null) { _problems.Add($"{where}: unknown rule {name}"); return; }
            if (!int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < range.Value.min || n > range.Value.max)
            {
                _problems.Add($"{where}: {name} {arg} is out of range ({range.Value.min}-{range.Value.max})");
                return;
            }
            switch (name)
            {
                case "day-time": DayTime = n; break;
                case "closeup-after": CloseUpAfter = n; break;
                case "event-duels": EventDuels = n; break;
                case "pick-off": PickOff = n; break;
                case "pick-packs": PickPacks = n; break;
                case "tournament-price": TournamentPrice = n; break;
                case "daily-min": DailyMin = n; break;
                case "weekly-min": WeeklyMin = n; break;
                case "week-cap": WeekCap = n; break;
            }
        }

        private void ParseEvent(string[] parts, string where)
        {
            if (parts.Length < 3 || parts.Length > 4) { _problems.Add($"{where}: event: <id> | <target> | <cost> [| <weekday>,...]"); return; }
            var id = parts[0];
            if (id.Length == 0 || id.Contains(' ')) { _problems.Add($"{where}: the id must be one word"); return; }
            var target = parts[1];
            var name = TargetName(target);
            if (name == null) { _problems.Add($"{where}: unknown event target kind {target}"); return; }
            bool whole = parts[2].Equals("day", StringComparison.OrdinalIgnoreCase);
            int cost = 0;
            if (!whole && (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out cost) || cost < 1 || cost > 4))
            {
                _problems.Add($"{where}: the cost {parts[2]} is not 1-4 or day");
                return;
            }
            IReadOnlyList<int> days = Array.Empty<int>();
            if (parts.Length == 4)
            {
                var list = Weekdays(parts[3], where);
                if (list == null) return;
                days = list.Distinct().OrderBy(d => d).ToList();
            }
            if (_events.Any(e => e.Id == id)) { _problems.Add($"{where}: a second event {id}"); return; }
            if (_events.Any(e => e.Target.Equals(target, StringComparison.OrdinalIgnoreCase))) { _problems.Add($"{where}: a second event on {target}"); return; }
            _any = true;
            _events.Add(new CalendarEvent { Id = id, Target = target, Name = name, Cost = whole ? 0 : cost, WholeDay = whole, Days = days });
        }

        private List<int>? Weekdays(string text, string where)
        {
            var list = new List<int>();
            foreach (var w in text.Split(',').Select(x => x.Trim()))
            {
                int d = GameCalendar.ParseWeekday(w);
                if (d < 0) { _problems.Add($"{where}: unknown weekday {w}"); return null; }
                list.Add(d);
            }
            return list;
        }

        /// <summary>A target's display name ("Card Shop Tag Night", "Tag Cup", "Locals"...), or null for an unknown target kind.</summary>
        internal static string? TargetName(string target)
        {
            var colon = target.IndexOf(':');
            var kind = (colon < 0 ? target : target.Substring(0, colon)).Trim().ToLowerInvariant();
            var arg = colon < 0 ? "" : target.Substring(colon + 1).Trim();
            switch (kind)
            {
                case TagCupKind when arg.Length > 0: return arg == "*" ? "Tag Cup" : arg;
                case LibraryKind when arg.Length > 0: return arg == "*" ? "Library cup" : arg;
                case GuestKind when arg.Length > 0: return arg;   // the guest's character id: this file can't see guests.txt
                case CalendarEvents.EveryEra when colon < 0: return StoryPlaces.FinalName;
                case CalendarEvents.Locals when colon < 0: return "Locals";
                case CalendarEvents.Road when colon < 0: return "The Borrowed Road";
                case CalendarEvents.Capsule when colon < 0: return "Gus's Time Capsule";
                case BracketKind:
                    return arg switch
                    {
                        Brackets.BrawlKind => "Alley Brawl",
                        Brackets.MidnightKind => "Midnight Open",
                        Brackets.InvitationalKind => "No Limits Invitational",
                        _ => null,
                    };
                default: return null;
            }
        }

        /// <summary>
        /// What is wrong against the campaign (empty: nothing): a library: name that doesn't exist; a weekday gate on
        /// anything the campaign requires (library: of any kind, everyera, or a Tag Cup in <paramref name="neededTagCups"/>);
        /// first-day-until naming no circuit. An event on a Tag Cup the circuits don't have (a mod's or an older circuits.txt) is no
        /// problem: this drops it from <see cref="Events"/> and says so in <see cref="Notes"/>, and the rest of the week runs.
        /// </summary>
        public IReadOnlyList<string> Check(Circuits circuits, Library? library) => Check(circuits, library, NeededTagCups(circuits, library));

        /// <summary><see cref="Check(Circuits, Library?)"/> with the Tag Cups the campaign requires given (fixtures).</summary>
        public IReadOnlyList<string> Check(Circuits circuits, Library? library, IEnumerable<string> neededTagCups)
        {
            var problems = new List<string>();
            var needed = new HashSet<string>(neededTagCups, StringComparer.OrdinalIgnoreCase);
            foreach (var e in _events.ToList())
            {
                var colon = e.Target.IndexOf(':');
                var kind = (colon < 0 ? e.Target : e.Target.Substring(0, colon)).ToLowerInvariant();
                var arg = colon < 0 ? "" : e.Target.Substring(colon + 1).Trim();
                bool gated = e.Days.Count > 0;
                if (kind == TagCupKind)
                {
                    if (arg != "*" && !circuits.TagCups.Any(t => t.Name.Equals(arg, StringComparison.OrdinalIgnoreCase)))
                    {
                        _events.Remove(e);
                        _notes.Add($"event {e.Id}: no Tag Cup {arg}: the event is dropped");
                    }
                    if (gated && (arg == "*" ? needed.Count > 0 : needed.Contains(arg)))
                        problems.Add($"event {e.Id}: a weekday gate on a Tag Cup the campaign needs");
                }
                else if (kind == LibraryKind)
                {
                    if (arg != "*" && (library == null || library.IndexOf(arg) < 0)) problems.Add($"event {e.Id}: no Library cup {arg}");
                    if (gated) problems.Add($"event {e.Id}: a weekday gate on a Library cup (the campaign needs them)");
                }
                else if (kind == CalendarEvents.EveryEra && gated)
                    problems.Add($"event {e.Id}: a weekday gate on Every Era (the campaign needs it)");
            }
            if (FirstDayUntil.Length > 0 && !circuits.All.Any(c => c.Name.Equals(FirstDayUntil, StringComparison.OrdinalIgnoreCase)))
                problems.Add($"rule first-day-until: no circuit {FirstDayUntil}");
            return problems;
        }

        /// <summary>
        /// The Tag Cups the campaign requires: those a circuit's or Library cup's opening rule needs. Circuits open in order and
        /// the Library after the Gauntlet, so today no Tag Cup is required (none is returned).
        /// </summary>
        public static IReadOnlyList<string> NeededTagCups(Circuits circuits, Library? library) => Array.Empty<string>();

        /// <summary>
        /// The event for an id passed by a result ("tagcup:Card Shop Tag Night"): the named line, else the kind's "*" line, else
        /// null (a single duel).
        /// </summary>
        public CalendarEvent? EventFor(string? eventId)
        {
            if (string.IsNullOrEmpty(eventId)) return null;
            var named = _events.FirstOrDefault(e => e.Target.Equals(eventId, StringComparison.OrdinalIgnoreCase));
            if (named != null) return named;
            var colon = eventId!.IndexOf(':');
            if (colon < 0) return null;
            var star = eventId.Substring(0, colon + 1) + "*";
            return _events.FirstOrDefault(e => e.Target.Equals(star, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// A copy of this schedule with the day's slot gates and costs (daytime.slot-event lines) and extra events (the weekend
        /// blocks') merged; this schedule unchanged. A null or empty overlay adds nothing. A daytime schedule with problems adds
        /// nothing (the Open keeps calendar.txt's cost, ungated). Over <see cref="Empty"/> (the calendar off) it returns this
        /// schedule, so extra events never switch a missing calendar on. An extra event whose id or target is already here is skipped.
        /// </summary>
        public CalendarSchedule WithOverlays(DaytimeSchedule? daytime, IReadOnlyList<CalendarEvent>? extraEvents)
        {
            bool slots = daytime != null && !daytime.IsEmpty && daytime.Problems.Count == 0 && daytime.SlotEvents.Count > 0;
            bool extra = extraEvents != null && extraEvents.Count > 0;
            if (IsEmpty || (!slots && !extra)) return this;
            var copy = new CalendarSchedule
            {
                _any = _any,
                DayTime = DayTime, CloseUpAfter = CloseUpAfter, EventDuels = EventDuels, FirstDayUntil = FirstDayUntil,
                PickOff = PickOff, PickPacks = PickPacks, TournamentPrice = TournamentPrice,
                DailyMin = DailyMin, WeeklyMin = WeeklyMin, WeekCap = WeekCap,
            };
            for (int w = 0; w < 7; w++)
            {
                var d = _days[w];
                copy._days[w] = new CalendarDay { Weekday = d.Weekday, Name = d.Name, Line = d.Line, PickRule = d.PickRule, PickReason = d.PickReason };
            }
            copy._events.AddRange(_events.Select(e => e.Copy()));
            copy._products.AddRange(_products);
            copy._problems.AddRange(_problems);
            copy._notes.AddRange(_notes);
            if (slots)
                foreach (var se in daytime!.SlotEvents)
                {
                    var ev = copy._events.FirstOrDefault(e => e.Id == se.EventId);
                    if (ev == null) continue;
                    if (ev.BaseCost == 0) ev.BaseCost = ev.Cost;
                    ev.Slots = se.Slots.ToList();
                    ev.Cost = se.WholeDay ? 0 : se.Cost;
                    ev.WholeDay = se.WholeDay;
                }
            if (extra)
                foreach (var e in extraEvents!)
                {
                    if (e == null || copy._events.Any(x => x.Id == e.Id || x.Target.Equals(e.Target, StringComparison.OrdinalIgnoreCase))) continue;
                    copy._events.Add(e.Copy());
                }
            return copy;
        }

        /// <summary>The counter product sold on <paramref name="weekday"/> (0 Monday), or null.</summary>
        public CalendarProduct? ProductToday(int weekday) => _products.FirstOrDefault(p => p.Days.Contains(weekday));
    }
}
