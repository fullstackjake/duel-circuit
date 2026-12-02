using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ygo.Engine.Campaign
{
    /// <summary>A part of the day (daytime.txt's slot: line): it starts once <see cref="From"/> time of today is spent.</summary>
    public sealed class DaySlot { public string Id = "", Name = "", Line = ""; public int From; }

    /// <summary>Who is in at Gus's in which parts of the day (an hours: line): presence and lines only, never access.</summary>
    public sealed class SlotHours
    {
        public string Character = "";
        public IReadOnlyList<string> Slots = Array.Empty<string>();
        /// <summary>The weekdays (0 Monday); empty: any day.</summary>
        public IReadOnlyList<int> Days = Array.Empty<int>();
    }

    /// <summary>A slot's map colour (a wash, then a shade, over each band picture) and the chip's pip colour (a look: line).</summary>
    public sealed class SlotLook { public string Slot = "", Wash = "#FFFFFF", Pip = "#E2B13C"; public float WashAlpha, Shade; }

    /// <summary>An event of calendar.txt whose new entries start only in some slots, at this cost (a slot-event: line).</summary>
    public sealed class SlotEvent
    {
        /// <summary>calendar.txt's event id ("midnight-open"), not its target.</summary>
        public string EventId = "";
        public IReadOnlyList<string> Slots = Array.Empty<string>();
        /// <summary>1-4; 0 with <see cref="WholeDay"/>.</summary>
        public int Cost;
        public bool WholeDay;
    }

    /// <summary>A Last call kind (a lastcall: line; Stage D2 reads it, D1 only parses it).</summary>
    public sealed class LastCallKind { public string Kind = ""; public int Weight, Off; public IReadOnlyList<int> Days = Array.Empty<int>(); }

    /// <summary>
    /// The parts of the day at Gus's as data (campaign/daytime.txt, docs/dev/DAYTIME-SPEC-2026-12-02.md 4 and 7.1): the slots,
    /// their looks, who keeps which hours, the slot-only events, the rules, and Stage D2's Last call kinds and Overtime prices.
    /// <see cref="Parse"/> never throws: a known key with a bad shape or value is a problem; an unknown key (or an unknown rule:
    /// name or lastcall: kind, which need code first) is a note and is skipped, so a newer file in an older game loses only its
    /// new lines. A problem turns the day's parts off (the app keeps <see cref="Empty"/>) and never the calendar.
    /// </summary>
    public sealed class DaytimeSchedule
    {
        public const string FileName = "daytime.txt";
        public const int NameMax = 12, LineMax = 70, MaxSlots = 8;
        public const float WashAlphaMax = 0.40f, ShadeMax = 0.50f;
        public const int OvertimeMin = 100, OvertimeMax = 5000;
        public const string RuleFirstLight = "first-light", RuleLastCall = "lastcall", RuleOvertime = "overtime",
            RuleLastCallPacks = "lastcall-packs", RuleBinderMin = "binder-min", RuleBinderMax = "binder-max";
        public const string OneShort = "one-short", BoxEnd = "box-end", Bag = "bag", Binder = "binder", LastTp = "last-tp";

        /// <summary>The Last call kinds this build knows and their highest percent off (7.1).</summary>
        public static readonly IReadOnlyDictionary<string, int> LastCallMaxOff = new Dictionary<string, int>
        {
            [OneShort] = 25, [BoxEnd] = 20, [Bag] = 15, [Binder] = 20, [LastTp] = 0,
        };

        public static readonly DaytimeSchedule Empty = new DaytimeSchedule();

        private static readonly DaySlot NoSlot = new DaySlot();

        private readonly List<DaySlot> _slots = new List<DaySlot>();
        private readonly List<SlotHours> _hours = new List<SlotHours>();
        private readonly List<SlotLook> _looks = new List<SlotLook>();
        private readonly List<SlotEvent> _slotEvents = new List<SlotEvent>();
        private readonly List<LastCallKind> _lastCall = new List<LastCallKind>();
        private readonly Dictionary<string, int> _overtime = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _problems = new List<string>();
        private readonly List<string> _notes = new List<string>();

        private DaytimeSchedule() { }

        /// <summary>No slot: line (the <see cref="Empty"/> schedule, a missing file, or a file without slots): the day's parts are off.</summary>
        public bool IsEmpty => _slots.Count == 0;
        public IReadOnlyList<DaySlot> Slots => _slots;
        public IReadOnlyList<SlotHours> Hours => _hours;
        public IReadOnlyList<SlotLook> Looks => _looks;
        public IReadOnlyList<SlotEvent> SlotEvents => _slotEvents;
        /// <summary>The slot of each rule ("" = off, also without its rule: line).</summary>
        public string FirstLightSlot { get; private set; } = "";
        public string LastCallSlot { get; private set; } = "";
        public string OvertimeSlot { get; private set; } = "";
        public int LastCallPacks { get; private set; } = 3;
        public int BinderMin { get; private set; } = 3;
        public int BinderMax { get; private set; } = 9;
        public IReadOnlyList<LastCallKind> LastCallKinds => _lastCall;
        /// <summary>Band name -> DP (case-insensitive band names).</summary>
        public IReadOnlyDictionary<string, int> OvertimePrices => _overtime;
        public IReadOnlyList<string> Problems => _problems;
        /// <summary>Unknown keys, rules and Last call kinds, skipped (--daytime-test fails on them; the game only logs them).</summary>
        public IReadOnlyList<string> Notes => _notes;

        /// <summary>A missing file is <see cref="Empty"/>; an unreadable one (any exception) has one problem and never throws.</summary>
        public static DaytimeSchedule Load(string campaignDir)
        {
            var path = Path.Combine(campaignDir, FileName);
            if (!File.Exists(path)) return Empty;
            string text;
            // Any read failure (IO, permissions, a bad path) is one problem: the day's parts go off, nothing else does (trap 15.2).
            try { text = File.ReadAllText(path); }
            catch (Exception e)
            {
                var broken = new DaytimeSchedule();
                broken._problems.Add($"can't read {FileName}: {e.Message}");
                return broken;
            }
            return Parse(text);
        }

        public static DaytimeSchedule Parse(string text)
        {
            var s = new DaytimeSchedule();
            // Slot ids named by other lines, checked once every slot: line is read (any order in the file).
            var named = new List<(string where, string slot)>();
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
                    case "slot": s.ParseSlot(parts, where); break;
                    case "look": s.ParseLook(parts, where, named); break;
                    case "hours": s.ParseHours(parts, where, named); break;
                    case "slot-event": s.ParseSlotEvent(parts, where, named); break;
                    case "rule": s.ParseRule(value, where, named); break;
                    case "lastcall": s.ParseLastCall(parts, where); break;
                    case "overtime": s.ParseOvertime(parts, where); break;
                    default: s._notes.Add($"{where}: unknown key {key}, skipped"); break;
                }
            }
            if (s._slots.Count > MaxSlots) s._problems.Add($"{s._slots.Count} slots (at most {MaxSlots})");
            if (s._slots.Count > 0 && s._slots[0].From != 0) s._problems.Add($"slot {s._slots[0].Id}: the first slot starts at {s._slots[0].From}, not 0");
            for (int i = 1; i < s._slots.Count; i++)
                if (s._slots[i].From <= s._slots[i - 1].From)
                    s._problems.Add($"slot {s._slots[i].Id}: starts at {s._slots[i].From}, not after {s._slots[i - 1].Id}'s {s._slots[i - 1].From}");
            foreach (var (w, slot) in named)
                if (s.Slot(slot) == null) s._problems.Add($"{w}: unknown slot {slot}");
            if (s.BinderMin > s.BinderMax) s._problems.Add($"rule binder-min {s.BinderMin} is more than binder-max {s.BinderMax}");
            if (s._slots.Count == 0 && (s._looks.Count > 0 || s._hours.Count > 0 || s._slotEvents.Count > 0))
                s._problems.Add("no slot: lines");
            return s;
        }

        private static bool Int(string text, out int n) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n);

        private static bool Fraction(string text, float max, out float f) =>
            float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f) && f >= 0f && f <= max + 1e-6f;

        private static bool Colour(string text) => Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$");

        private static bool OneWord(string id) => id.Length > 0 && !id.Any(char.IsWhiteSpace) && !id.Contains(',');

        private void ParseSlot(string[] parts, string where)
        {
            if (parts.Length != 4) { _problems.Add($"{where}: slot: <id> | <name> | <from> | <line>"); return; }
            var id = parts[0].ToLowerInvariant();
            if (!OneWord(id)) { _problems.Add($"{where}: the id must be one word"); return; }
            if (_slots.Any(x => x.Id == id)) { _problems.Add($"{where}: a second slot {id}"); return; }
            if (!Int(parts[2], out var from)) { _problems.Add($"{where}: the start {parts[2]} is not a number of time"); return; }
            if (parts[1].Length == 0 || parts[1].Length > NameMax) _problems.Add($"{where}: the name is {parts[1].Length} characters (1 to {NameMax})");
            if (parts[3].Length > LineMax) _problems.Add($"{where}: the line is {parts[3].Length} characters (at most {LineMax})");
            _slots.Add(new DaySlot { Id = id, Name = parts[1], From = from, Line = parts[3] });
        }

        private void ParseLook(string[] parts, string where, List<(string, string)> named)
        {
            if (parts.Length != 4) { _problems.Add($"{where}: look: <slot> | <wash #RRGGBB> <alpha> | <shade> | <pip #RRGGBB>"); return; }
            var slot = parts[0].ToLowerInvariant();
            var wash = parts[1].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (wash.Length != 2 || !Colour(wash[0])) { _problems.Add($"{where}: the wash {parts[1]} is not #RRGGBB <alpha>"); return; }
            if (!Fraction(wash[1], WashAlphaMax, out var alpha)) { _problems.Add($"{where}: the wash alpha {wash[1]} is not 0-{WashAlphaMax:0.00}"); return; }
            if (!Fraction(parts[2], ShadeMax, out var shade)) { _problems.Add($"{where}: the shade {parts[2]} is not 0-{ShadeMax:0.00}"); return; }
            if (!Colour(parts[3])) { _problems.Add($"{where}: the pip {parts[3]} is not #RRGGBB"); return; }
            if (_looks.Any(l => l.Slot == slot)) { _problems.Add($"{where}: a second look: line for {slot}"); return; }
            named.Add((where, slot));
            _looks.Add(new SlotLook { Slot = slot, Wash = wash[0].ToUpperInvariant(), WashAlpha = alpha, Shade = shade, Pip = parts[3].ToUpperInvariant() });
        }

        private List<string>? SlotList(string text, string where, List<(string, string)> named)
        {
            var list = new List<string>();
            foreach (var x in text.Split(',').Select(t => t.Trim().ToLowerInvariant()))
            {
                if (!OneWord(x)) { _problems.Add($"{where}: an empty slot in {text}"); return null; }
                if (!list.Contains(x)) list.Add(x);
                named.Add((where, x));
            }
            return list;
        }

        private List<int>? Weekdays(string text, string where)
        {
            var list = new List<int>();
            foreach (var w in text.Split(',').Select(x => x.Trim()))
            {
                int d = GameCalendar.ParseWeekday(w);
                if (d < 0) { _problems.Add($"{where}: unknown weekday {w}"); return null; }
                if (!list.Contains(d)) list.Add(d);
            }
            list.Sort();
            return list;
        }

        private void ParseHours(string[] parts, string where, List<(string, string)> named)
        {
            if (parts.Length < 2 || parts.Length > 3) { _problems.Add($"{where}: hours: <character id> | <slot>[,<slot>...] [| <weekday>,...]"); return; }
            if (!OneWord(parts[0])) { _problems.Add($"{where}: the character id must be one word"); return; }
            var slots = SlotList(parts[1], where, named);
            if (slots == null) return;
            IReadOnlyList<int> days = Array.Empty<int>();
            if (parts.Length == 3)
            {
                var list = Weekdays(parts[2], where);
                if (list == null) return;
                days = list;
            }
            _hours.Add(new SlotHours { Character = parts[0], Slots = slots, Days = days });
        }

        private void ParseSlotEvent(string[] parts, string where, List<(string, string)> named)
        {
            if (parts.Length != 3) { _problems.Add($"{where}: slot-event: <event id> | <slot>[,<slot>...] | <cost>"); return; }
            if (!OneWord(parts[0])) { _problems.Add($"{where}: the event id must be one word"); return; }
            var slots = SlotList(parts[1], where, named);
            if (slots == null) return;
            bool whole = parts[2].Equals("day", StringComparison.OrdinalIgnoreCase);
            int cost = 0;
            if (!whole && (!Int(parts[2], out cost) || cost < 1 || cost > 4)) { _problems.Add($"{where}: the cost {parts[2]} is not 1-4 or day"); return; }
            if (_slotEvents.Any(e => e.EventId == parts[0])) { _problems.Add($"{where}: a second slot-event: line for {parts[0]}"); return; }
            _slotEvents.Add(new SlotEvent { EventId = parts[0], Slots = slots, Cost = whole ? 0 : cost, WholeDay = whole });
        }

        private void ParseRule(string value, string where, List<(string, string)> named)
        {
            var space = value.IndexOf(' ');
            var name = (space < 0 ? value : value.Substring(0, space)).Trim().ToLowerInvariant();
            var arg = space < 0 ? "" : value.Substring(space + 1).Trim();
            switch (name)
            {
                case RuleFirstLight:
                case RuleLastCall:
                case RuleOvertime:
                {
                    var slot = arg.ToLowerInvariant();
                    if (!OneWord(slot)) { _problems.Add($"{where}: {name} needs a slot or off"); return; }
                    if (slot == "off") slot = "";
                    else named.Add((where, slot));
                    if (name == RuleFirstLight) FirstLightSlot = slot;
                    else if (name == RuleLastCall) LastCallSlot = slot;
                    else OvertimeSlot = slot;
                    return;
                }
                case RuleLastCallPacks:
                case RuleBinderMin:
                case RuleBinderMax:
                {
                    var (min, max) = name == RuleLastCallPacks ? (1, 5) : (1, 12);
                    if (!Int(arg, out var n) || n < min || n > max) { _problems.Add($"{where}: {name} {arg} is out of range ({min}-{max})"); return; }
                    if (name == RuleLastCallPacks) LastCallPacks = n;
                    else if (name == RuleBinderMin) BinderMin = n;
                    else BinderMax = n;
                    return;
                }
                default:
                    _notes.Add($"{where}: unknown rule {name}, skipped");
                    return;
            }
        }

        private void ParseLastCall(string[] parts, string where)
        {
            if (parts.Length < 3 || parts.Length > 4) { _problems.Add($"{where}: lastcall: <kind> | <weight 0-100> | <percent off> [| <weekday>,...]"); return; }
            var kind = parts[0].ToLowerInvariant();
            if (!LastCallMaxOff.TryGetValue(kind, out var maxOff)) { _notes.Add($"{where}: unknown Last call kind {parts[0]}, skipped"); return; }
            if (!Int(parts[1], out var weight) || weight > 100) { _problems.Add($"{where}: the weight {parts[1]} is not 0-100"); return; }
            if (!Int(parts[2], out var off) || off > maxOff) { _problems.Add($"{where}: {kind} at {parts[2]} off is not 0-{maxOff}"); return; }
            IReadOnlyList<int> days = Array.Empty<int>();
            if (parts.Length == 4)
            {
                var list = Weekdays(parts[3], where);
                if (list == null) return;
                days = list;
            }
            if (kind == LastTp && !(days.Count == 1 && days[0] == 5)) { _problems.Add($"{where}: last-tp is Saturday only (| sat)"); return; }
            if (_lastCall.Any(k => k.Kind == kind)) { _problems.Add($"{where}: a second lastcall: line for {kind}"); return; }
            _lastCall.Add(new LastCallKind { Kind = kind, Weight = weight, Off = off, Days = days });
        }

        private void ParseOvertime(string[] parts, string where)
        {
            if (parts.Length != 2 || parts[0].Length == 0) { _problems.Add($"{where}: overtime: <band> | <DP>"); return; }
            if (!Int(parts[1], out var dp) || dp < OvertimeMin || dp > OvertimeMax) { _problems.Add($"{where}: the price {parts[1]} is not {OvertimeMin}-{OvertimeMax}"); return; }
            if (_overtime.ContainsKey(parts[0])) { _problems.Add($"{where}: a second overtime: line for {parts[0]}"); return; }
            _overtime[parts[0]] = dp;
        }

        /// <summary>
        /// What is wrong against the campaign (empty: nothing): the last slot starting past day-time - 1; a slot-event: naming no
        /// event of calendar.txt (by its id), or a Library cup, Every Era or a Tag Cup the campaign needs
        /// (<see cref="CalendarSchedule.NeededTagCups"/>); an hours: id not in the roster; a band of circuits.txt without an
        /// overtime: line.
        /// </summary>
        public IReadOnlyList<string> Check(CalendarSchedule calendar, Circuits circuits, Library? library, IEnumerable<string> characterIds)
        {
            var problems = new List<string>();
            if (IsEmpty) return problems;
            var last = _slots[_slots.Count - 1];
            if (last.From > calendar.DayTime - 1)
                problems.Add($"slot {last.Id}: starts at {last.From}, past day-time {calendar.DayTime} - 1");
            var needed = new HashSet<string>(CalendarSchedule.NeededTagCups(circuits, library), StringComparer.OrdinalIgnoreCase);
            foreach (var se in _slotEvents)
            {
                var ev = calendar.Events.FirstOrDefault(e => e.Id == se.EventId);
                if (ev == null) { problems.Add($"slot-event {se.EventId}: no event {se.EventId} in {CalendarSchedule.FileName}"); continue; }
                var colon = ev.Target.IndexOf(':');
                var kind = (colon < 0 ? ev.Target : ev.Target.Substring(0, colon)).ToLowerInvariant();
                var arg = colon < 0 ? "" : ev.Target.Substring(colon + 1).Trim();
                if (kind == CalendarSchedule.LibraryKind) problems.Add($"slot-event {se.EventId}: a slot gate on a Library cup (the campaign needs them)");
                else if (kind == CalendarEvents.EveryEra) problems.Add($"slot-event {se.EventId}: a slot gate on Every Era (the campaign needs it)");
                else if (kind == CalendarSchedule.TagCupKind && (arg == "*" ? needed.Count > 0 : needed.Contains(arg)))
                    problems.Add($"slot-event {se.EventId}: a slot gate on a Tag Cup the campaign needs");
            }
            var ids = new HashSet<string>(characterIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            foreach (var h in _hours.Where(h => !ids.Contains(h.Character)))
                problems.Add($"hours {h.Character}: no such character");
            foreach (var band in circuits.All.Select(c => c.Band).Where(b => b.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
                if (!_overtime.ContainsKey(band)) problems.Add($"band {band}: no overtime: line");
            return problems;
        }

        /// <summary>The last slot with From &lt;= <paramref name="spent"/> (the first below it); a blank slot when there are none.</summary>
        public DaySlot SlotAt(int spent)
        {
            if (_slots.Count == 0) return NoSlot;
            var at = _slots[0];
            foreach (var x in _slots)
                if (x.From <= spent) at = x;
            return at;
        }

        public DaySlot? Slot(string id) => _slots.FirstOrDefault(x => x.Id.Equals(id ?? "", StringComparison.OrdinalIgnoreCase));

        public SlotLook? LookFor(string slotId) => _looks.FirstOrDefault(l => l.Slot.Equals(slotId ?? "", StringComparison.OrdinalIgnoreCase));

        /// <summary>Whether some hours: line names <paramref name="characterId"/> (a character without one is never "out").</summary>
        public bool KeepsHours(string characterId) => _hours.Any(h => h.Character == characterId);
    }
}
