using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// The in-game week calendar the Career's day and week accomplishments wait for (docs/dev/CAREER-SPEC-2026-12-01.md 5.4;
    /// docs/dev/CALENDAR-SPEC-2026-12-01.md). <see cref="NullCalendar"/> keeps day and week entries absent; <see cref="GameCalendar"/>
    /// runs the week. The calendar owns its rules: a duel belongs to the day it started on; a day never changes mid-duel; days
    /// pass only through play (a day's time spent, or Close up); the daily offered is fixed at the day's start from
    /// (<see cref="Collection.Salt"/>, <see cref="Day"/>) and saved. The week's duel minimums are Stage 2's (CALENDAR-SPEC 7.3).
    /// </summary>
    public interface IGameCalendar
    {
        /// <summary>False for <see cref="NullCalendar.Instance"/>: day and week entries are absent everywhere.</summary>
        bool Running { get; }
        /// <summary>The in-game day since the save began, 0-based; never goes back.</summary>
        int Day { get; }
        /// <summary>The week id (Day / 7 unless the calendar says otherwise).</summary>
        int Week { get; }
        /// <summary>0 Monday .. 6 Sunday, for "days:".</summary>
        int Weekday { get; }
        /// <summary>(old Day, new Day), raised only between duels: inside the result (or Close up) that turned the day, before the caller saves.</summary>
        event Action<int, int>? DayStarted;
        /// <summary>Counted duels today and this week (Stage 2's minimums read them after the result's count).</summary>
        int DuelsToday { get; }
        int DuelsThisWeek { get; }
        /// <summary>Today's daily challenge id, fixed at the day's start and saved; null when none (or challenges are off).</summary>
        string? DailyOffer { get; }
        /// <summary>Weeklies are checked: the save's first week started on a Monday, or a later week (CALENDAR-SPEC 7.3).</summary>
        bool WeekliesOpen { get; }
        /// <summary>The schedule's Stage 2 rules (all 0: challenges off).</summary>
        int DailyMin { get; }
        int WeeklyMin { get; }
        int WeekCap { get; }
    }

    /// <summary>No calendar: not running, day 0, nothing ever starts.</summary>
    public sealed class NullCalendar : IGameCalendar
    {
        public static readonly NullCalendar Instance = new NullCalendar();

        private NullCalendar() { }

        public bool Running => false;
        public int Day => 0;
        public int Week => 0;
        public int Weekday => 0;
        public int DuelsToday => 0;
        public int DuelsThisWeek => 0;
        public string? DailyOffer => null;
        public bool WeekliesOpen => false;
        public int DailyMin => 0;
        public int WeeklyMin => 0;
        public int WeekCap => 0;

        public event Action<int, int>? DayStarted
        {
            add { }
            remove { }
        }
    }

    /// <summary>An event that spent its time today, and its counted duels today ("calendarevent").</summary>
    public sealed class CalendarEventDay { public int Day, Duels; }

    /// <summary>Today's purchases of one thing ("calendarbought"; thing "pick" or "product:&lt;id&gt;").</summary>
    public sealed class CalendarBought { public int Day, Count; }

    /// <summary>
    /// The calendar on the save (<see cref="Profile.Calendar"/>; CALENDAR-SPEC 6.1): the clock, the last day the campaign screen
    /// showed, today's events and purchases, and this week's Picks. Every save key starts with <see cref="Prefix"/>. A default
    /// state (<see cref="Started"/> false, nothing in it) writes nothing; only today's events and purchases and this week's Picks
    /// are written. New Game+ keeps all of it.
    /// </summary>
    public sealed class CalendarState
    {
        public const string Prefix = "calendar";
        private const string Seen = "calendarseen", EventLine = "calendarevent", PickLine = "calendarpick", BoughtLine = "calendarbought",
            DailyLine = "calendardaily", PaidLine = "calendarpaid", FirstLightLine = "calendarfl", OvertimeLine = "calendarot",
            LastCallLine = "calendarlast", LastCallWasLine = "calendarlastwas";
        public const int NewSaveWeekday = 2, OldSaveWeekday = 4;      // Wednesday, Friday
        public bool Started;
        public int Day, StartWeekday, Spent, DuelsToday, DuelsWeek, SeenDay = -1;
        public bool FirstDay;
        public Dictionary<string, CalendarEventDay> Events = new Dictionary<string, CalendarEventDay>();  // event id -> today
        public SortedDictionary<int, string> Picks = new SortedDictionary<int, string>();                // day -> code or "-"
        public Dictionary<string, CalendarBought> Bought = new Dictionary<string, CalendarBought>();      // thing -> today
        /// <summary>Stage 2: the day <see cref="DailyId"/> was chosen for (-1: none) and its id ("-": nothing offerable). "calendardaily".</summary>
        public int DailyDay = -1;
        public string DailyId = "-";
        /// <summary>Stage 2: the week <see cref="PaidDp"/> belongs to (-1: none), and the calendar DP paid that week. "calendarpaid".</summary>
        public int PaidWeek = -1;
        public int PaidDp;
        /// <summary>DAYTIME-SPEC D1: the day First Light was taken (-1: not today). "calendarfl"; written for today only.</summary>
        public int FirstLightDay = -1;
        /// <summary>DAYTIME-SPEC D2: the day Overtime was bought (-1: not today): today's day-time is one more. "calendarot"; today's only.</summary>
        public int OvertimeDay = -1;
        /// <summary>
        /// DAYTIME-SPEC D2: today's Last call (<see cref="Campaign.LastCall.Choose"/>; Kind "-": nothing offerable today), or null when
        /// none is chosen yet. "calendarlast &lt;day&gt; &lt;kind&gt; &lt;price&gt; &lt;bought 0/1&gt; &lt;payload&gt;"; today's only.
        /// </summary>
        public LastCallOffer? LastCall;
        /// <summary>
        /// DAYTIME-SPEC D2: yesterday's Last call kind as the turn kept it, for the day <see cref="LastCallWasDay"/> (-1: none), so a
        /// deal chosen at load still avoids it. "calendarlastwas &lt;day&gt; &lt;kind&gt;"; today's only.
        /// </summary>
        public int LastCallWasDay = -1;
        public string LastCallWas = "";
        private readonly Dictionary<int, string> _readDailies = new Dictionary<int, string>();
        private readonly Dictionary<int, int> _readPaid = new Dictionary<int, int>();

        /// <summary>A new save: day 0, a Wednesday, the first day; the campaign screen has nothing to show yet.</summary>
        public static CalendarState NewSave() => new CalendarState { Started = true, StartWeekday = NewSaveWeekday, FirstDay = true, SeenDay = 0 };

        /// <summary>An old save's first load with a schedule: day 0, a Friday, the first day; SeenDay -1, so the note shows.</summary>
        public static CalendarState OldSave() => new CalendarState { Started = true, StartWeekday = OldSaveWeekday, FirstDay = true, SeenDay = -1 };

        public bool IsDefault => !Started && SeenDay < 0 && Events.Count == 0 && Picks.Count == 0 && Bought.Count == 0 && DailyDay < 0 && PaidWeek < 0 && FirstLightDay < 0
                                 && OvertimeDay < 0 && LastCall == null && LastCallWasDay < 0;

        /// <summary>The week of a day: (day + StartWeekday) / 7.</summary>
        public int WeekOf(int day) => (day + StartWeekday) / 7;

        /// <summary>Drops what isn't today's (events, purchases) or this week's (Picks). Called after a load.</summary>
        public void AfterLoad()
        {
            foreach (var k in Events.Where(e => e.Value.Day != Day).Select(e => e.Key).ToList()) Events.Remove(k);
            foreach (var k in Bought.Where(b => b.Value.Day != Day).Select(b => b.Key).ToList()) Bought.Remove(k);
            int week = WeekOf(Day);
            foreach (var d in Picks.Keys.Where(d => d > Day || WeekOf(d) != week).ToList()) Picks.Remove(d);
            // The lines read for today / this week win over any other id's (a stale or far-future line can't displace them).
            if (_readDailies.TryGetValue(Day, out var daily)) { DailyDay = Day; DailyId = daily; }
            if (_readPaid.TryGetValue(week, out var paidDp)) { PaidWeek = week; PaidDp = paidDp; }
            _readDailies.Clear();
            _readPaid.Clear();
            if (DailyDay != Day) { DailyDay = -1; DailyId = "-"; }
            if (PaidWeek != week) { PaidWeek = -1; PaidDp = 0; }
            if (FirstLightDay != Day) FirstLightDay = -1;
            if (OvertimeDay != Day) OvertimeDay = -1;
            if (LastCall != null && LastCall.Day != Day) LastCall = null;
            if (LastCallWasDay != Day || LastCallWas.Length == 0) { LastCallWasDay = -1; LastCallWas = ""; }
        }

        /// <summary>The save lines (6.1); nothing for a default state. Called by <see cref="Profile.Save"/> after the Career's.</summary>
        public void Write(StringBuilder sb)
        {
            if (IsDefault) return;
            static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
            if (Started) sb.AppendLine($"{Prefix} {I(Day)} {I(StartWeekday)} {I(Spent)} {I(DuelsToday)} {I(DuelsWeek)} {(FirstDay ? 1 : 0)}");
            if (SeenDay >= 0) sb.AppendLine($"{Seen} {I(SeenDay)}");
            foreach (var e in Events.Where(e => e.Value.Day == Day).OrderBy(e => e.Key, StringComparer.Ordinal))
                sb.AppendLine($"{EventLine} {I(e.Value.Day)} {I(e.Value.Duels)} {e.Key}");
            int week = WeekOf(Day);
            foreach (var p in Picks.Where(p => p.Key <= Day && WeekOf(p.Key) == week))
                sb.AppendLine($"{PickLine} {I(p.Key)} {(p.Value.Length > 0 ? p.Value : "-")}");
            foreach (var b in Bought.Where(b => b.Value.Day == Day).OrderBy(b => b.Key, StringComparer.Ordinal))
                sb.AppendLine($"{BoughtLine} {I(b.Value.Day)} {I(b.Value.Count)} {b.Key}");
            if (DailyDay >= 0 && DailyDay == Day) sb.AppendLine($"{DailyLine} {I(DailyDay)} {(DailyId.Length > 0 ? DailyId : "-")}");
            if (PaidWeek >= 0 && PaidWeek == week && PaidDp > 0) sb.AppendLine($"{PaidLine} {I(PaidWeek)} {I(PaidDp)}");
            if (FirstLightDay >= 0 && FirstLightDay == Day) sb.AppendLine($"{FirstLightLine} {I(FirstLightDay)}");
            if (OvertimeDay >= 0 && OvertimeDay == Day) sb.AppendLine($"{OvertimeLine} {I(OvertimeDay)}");
            if (LastCallWasDay >= 0 && LastCallWasDay == Day && LastCallWas.Length > 0 && LastCallOffer.ValidKind(LastCallWas) && LastCallWas != LastCallOffer.None)
                sb.AppendLine($"{LastCallWasLine} {I(LastCallWasDay)} {LastCallWas}");
            if (LastCall != null && LastCall.Day == Day && LastCallOffer.ValidKind(LastCall.Kind))
                sb.AppendLine($"{LastCallLine} {I(LastCall.Day)} {LastCall.Kind} {I(Math.Max(0, LastCall.Price))} {(LastCall.Bought ? 1 : 0)} "
                              + (LastCall.Payload.Length > 0 ? LastCall.Payload.Replace('\n', ' ').Replace('\r', ' ') : "-"));
        }

        /// <summary>
        /// Reads one save line of ours ("calendar*"): <paramref name="parts"/> are the fields after the key, <paramref name="rest"/>
        /// the line after the key. False (skipped, never thrown): not one of ours, or malformed.
        /// </summary>
        /// <summary>The last day a save line may name (a hand-edited huge day would overflow the weekday and week sums).</summary>
        public const int MaxDay = 100_000_000;

        public bool ReadLine(string key, string[] parts, string rest)
        {
            static bool Int(string s, out int n) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
            switch (key)
            {
                case Prefix when parts.Length >= 6 && Int(parts[0], out var day) && Int(parts[1], out var start) && Int(parts[2], out var spent)
                                 && Int(parts[3], out var today) && Int(parts[4], out var week) && day >= 0 && day <= MaxDay && start >= 0 && start <= 6:
                    Started = true;
                    Day = day; StartWeekday = start; Spent = Math.Max(0, spent); DuelsToday = Math.Max(0, today); DuelsWeek = Math.Max(0, week);
                    FirstDay = parts[5] != "0";
                    return true;
                case Seen when parts.Length >= 1 && Int(parts[0], out var seen):
                    SeenDay = seen;
                    return true;
                case EventLine when parts.Length >= 3 && Int(parts[0], out var eday) && Int(parts[1], out var duels):
                {
                    var id = CareerStats.Tail(rest, 2);
                    if (id.Length == 0) return false;
                    Events[id] = new CalendarEventDay { Day = eday, Duels = Math.Max(0, duels) };
                    return true;
                }
                case PickLine when parts.Length >= 2 && Int(parts[0], out var pday):
                    Picks[pday] = parts[1];
                    return true;
                case DailyLine when parts.Length >= 2 && Int(parts[0], out var dday) && dday >= 0 && dday <= MaxDay
                                    && (parts[1] == "-" || Accomplishments.ValidId(parts[1])):
                    _readDailies[dday] = parts[1];
                    if (dday >= DailyDay) { DailyDay = dday; DailyId = parts[1]; }   // provisional until AfterLoad knows the day
                    return true;
                case PaidLine when parts.Length >= 2 && Int(parts[0], out var pweek) && pweek >= 0 && pweek <= MaxDay && Int(parts[1], out var paid):
                    // Never negative; held at the counters' ceiling (the week cap clamps it again where it is read).
                {
                    var dp = Math.Min(CareerStats.Cap, Math.Max(0, paid));
                    _readPaid[pweek] = Math.Max(dp, _readPaid.TryGetValue(pweek, out var was) ? was : 0);
                    if (pweek >= PaidWeek) { PaidWeek = pweek; PaidDp = _readPaid[pweek]; }
                    return true;
                }
                case FirstLightLine when parts.Length >= 1 && Int(parts[0], out var flday) && flday >= 0 && flday <= MaxDay:
                    FirstLightDay = Math.Max(FirstLightDay, flday);   // AfterLoad keeps it only for today
                    return true;
                case OvertimeLine when parts.Length >= 1 && Int(parts[0], out var otday) && otday >= 0 && otday <= MaxDay:
                    OvertimeDay = Math.Max(OvertimeDay, otday);   // AfterLoad keeps it only for today
                    return true;
                case LastCallLine when parts.Length >= 5 && Int(parts[0], out var lday) && lday >= 0 && lday <= MaxDay
                                       && LastCallOffer.ValidKind(parts[1]) && Int(parts[2], out var lprice) && lprice >= 0 && lprice <= LastCallOffer.MaxPrice
                                       && (parts[3] == "0" || parts[3] == "1"):
                {
                    // The latest day's line wins (AfterLoad keeps it only for today); a doubled line for one day: the last read.
                    if (LastCall != null && LastCall.Day > lday) return true;
                    var payload = CareerStats.Tail(rest, 4).Trim();
                    LastCall = new LastCallOffer { Day = lday, Kind = parts[1], Price = lprice, Bought = parts[3] == "1", Payload = payload == "-" ? "" : payload };
                    return true;
                }
                case LastCallWasLine when parts.Length >= 2 && Int(parts[0], out var wday) && wday >= 0 && wday <= MaxDay
                                          && LastCallOffer.ValidKind(parts[1]) && parts[1] != LastCallOffer.None:
                    // The latest day's line wins (AfterLoad keeps it only for today).
                    if (wday >= LastCallWasDay) { LastCallWasDay = wday; LastCallWas = parts[1]; }
                    return true;
                case BoughtLine when parts.Length >= 3 && Int(parts[0], out var bday) && Int(parts[1], out var count):
                {
                    var thing = CareerStats.Tail(rest, 2);
                    if (thing.Length == 0) return false;
                    Bought[thing] = new CalendarBought { Day = bday, Count = Math.Max(0, count) };
                    return true;
                }
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md section 3): a day has <see cref="DayTime"/> time; a counted single
    /// duel spends 1, an event its cost once a day; the day turns when its time is spent and no event of today holds it, or on
    /// Close up. Reads and writes <see cref="Profile.Calendar"/> (live, so a state replaced after construction is followed).
    /// Over <see cref="CalendarSchedule.Empty"/> nothing spends, gates or turns.
    /// </summary>
    public sealed class GameCalendar : IGameCalendar
    {
        public const uint PickSalt = 0x5049434Bu, DailySalt = 0x4441494Cu;
        /// <summary>The Seen key of Close up's one-time question (3.5).</summary>
        public const string CloseUpSeenKey = "calendar:closeup";

        private static readonly string[] Names = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        private readonly Profile _profile;
        private readonly Func<bool> _firstDayDone;
        private readonly Func<string, bool> _inProgress;

        /// <param name="inProgress">CalendarEvents.InProgress bound to this campaign (the app: profile, circuits, library).</param>
        public GameCalendar(CalendarSchedule schedule, Profile profile, Func<bool> firstDayDone, Func<string, bool> inProgress)
        {
            Schedule = schedule ?? CalendarSchedule.Empty;
            _profile = profile;
            _firstDayDone = firstDayDone;
            _inProgress = inProgress;
        }

        public CalendarSchedule Schedule { get; }
        public CalendarState State => _profile.Calendar;
        public bool Running => true;
        private bool Off => Schedule.IsEmpty;
        public int Day => State.Day;
        public int Week => State.WeekOf(State.Day);
        public int Weekday => WeekdayOverride ?? (State.Day + State.StartWeekday) % 7;
        /// <summary>Checks only (-weekday / --weekday); never saved.</summary>
        public int? WeekdayOverride { get; set; }
        /// <summary>(old Day, new Day): raised inside the turn (a result or Close up), before the caller saves.</summary>
        public event Action<int, int>? DayStarted;
        public CalendarDay Today => Schedule.Days[Weekday];
        /// <summary>Today's time: the schedule's day-time, one more on a day Overtime was bought (DAYTIME-SPEC 5.2).</summary>
        public int DayTime => Schedule.DayTime + (OvertimeToday ? 1 : 0);
        /// <summary>Overtime was bought today (<see cref="CalendarState.OvertimeDay"/> == Day).</summary>
        public bool OvertimeToday => State.OvertimeDay >= 0 && State.OvertimeDay == State.Day;
        /// <summary>Yesterday's Last call kind, kept by the turn before it clears today's and saved ("calendarlastwas"); null with none.</summary>
        public string? YesterdayLastCallKind =>
            State.LastCallWasDay >= 0 && State.LastCallWasDay == State.Day && State.LastCallWas.Length > 0 ? State.LastCallWas : null;
        public int Spent => State.Spent;
        public int TimeLeft => Math.Max(0, DayTime - Spent);
        public int DuelsToday => State.DuelsToday;
        public int DuelsThisWeek => State.DuelsWeek;
        public bool FirstDay => State.FirstDay;
        public int DailyMin => Off ? 0 : Schedule.DailyMin;
        public int WeeklyMin => Off ? 0 : Schedule.WeeklyMin;
        public int WeekCap => Off ? 0 : Schedule.WeekCap;
        /// <summary>Stage 2 runs: a schedule with its three challenge rules (a Stage 1 file has none: nothing offered, nothing paid).</summary>
        public bool ChallengesOn => !Off && Schedule.Challenges;
        public bool WeekliesOpen => ChallengesOn && (State.StartWeekday == 0 || Week >= 1);
        /// <summary>Today's saved daily (<see cref="Accomplishments.ChooseDaily"/>), or null.</summary>
        public string? DailyOffer => ChallengesOn && State.DailyDay == State.Day && State.DailyId != "-" && State.DailyId.Length > 0 ? State.DailyId : null;

        /// <summary>A counted duel's end: Natural, TurnCap or YataLock (never Conceded or Left).</summary>
        public static bool Counts(DuelEnd end) => end == DuelEnd.Natural || end == DuelEnd.TurnCap || end == DuelEnd.YataLock;

        /// <summary>An event's cost now: its number, or for a whole-day event the rest of today (at least 1).</summary>
        private int CostOf(CalendarEvent e) => e.WholeDay ? Math.Max(1, DayTime - Spent) : e.Cost;

        private CalendarEventDay? TodayOf(string? eventId) =>
            eventId != null && State.Events.TryGetValue(eventId, out var e) && e.Day == State.Day ? e : null;

        /// <summary>3.2: spends 1, or the event's cost at its first counted duel today; false when the end doesn't count.</summary>
        public bool Count(DuelEnd end, string? eventId)
        {
            if (Off || !Counts(end)) return false;
            var s = State;
            s.DuelsToday++;
            s.DuelsWeek++;
            var ev = Schedule.EventFor(eventId);
            if (ev == null) { s.Spent++; return true; }
            var today = TodayOf(eventId);
            if (today == null)
            {
                s.Spent += CostOf(ev);
                s.Events[eventId!] = today = new CalendarEventDay { Day = s.Day, Duels = 0 };
            }
            today.Duels++;
            if (today.Duels > Schedule.EventDuels) s.Spent++;
            return true;
        }

        private bool Holds(string id, CalendarEventDay e) => e.Day == State.Day && e.Duels < Schedule.EventDuels && _inProgress(id);

        /// <summary>
        /// The ids of the events holding the day, ordinal order: today's spent events still in progress (3.3), and events with
        /// <see cref="CalendarEvent.HoldsFromEntry"/> on their days while in progress (by target; no time spent needed).
        /// </summary>
        private IEnumerable<string> HoldingIds()
        {
            if (Off) return Enumerable.Empty<string>();
            var ids = State.Events.Where(e => Holds(e.Key, e.Value)).Select(e => e.Key);
            var fromEntry = Schedule.Events
                .Where(e => e.HoldsFromEntry && (e.Days.Count == 0 || e.Days.Contains(Weekday)) && _inProgress(e.Target))
                .Select(e => e.Target);
            return ids.Concat(fromEntry).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal);
        }

        /// <summary>Some event of today holds the day (3.3; and DAYTIME-SPEC 6.7's events held from entry).</summary>
        public bool Holding => HoldingIds().Any();

        /// <summary>The holding event's display name ("Card Shop Tag Night"), or null.</summary>
        public string? HoldingName
        {
            get
            {
                var id = HoldingIds().FirstOrDefault();
                return id == null ? null : EventName(id);
            }
        }

        // ---- The parts of the day (docs/dev/DAYTIME-SPEC-2026-12-02.md 4) ------------------------------------------------

        private DaytimeSchedule _daytime = DaytimeSchedule.Empty;

        /// <summary>The parts of the day: <see cref="DaytimeSchedule.Empty"/> until the app sets a checked one (slots off). Null sets Empty.</summary>
        public DaytimeSchedule Daytime
        {
            get => _daytime;
            set => _daytime = value ?? DaytimeSchedule.Empty;
        }

        /// <summary>The calendar runs, a daytime schedule without problems is set, and it isn't the first day.</summary>
        public bool SlotsOn => !Off && !_daytime.IsEmpty && _daytime.Problems.Count == 0 && !State.FirstDay;

        /// <summary>The part of the day read from today's time spent (4.1); null when <see cref="SlotsOn"/> is false.</summary>
        public DaySlot? Slot => SlotsOn ? _daytime.SlotAt(Spent) : null;

        /// <summary>The chip's slot text: "Evening"; "Late · running long" while an event holds a spent day; "Late · overtime" after
        /// Overtime (holding past the day's time keeps "running long"); "" while slots are off.</summary>
        public string SlotLabel
        {
            get
            {
                if (Slot is not DaySlot slot) return "";
                if (Spent >= DayTime && Holding) return slot.Name + " · running long";
                if (OvertimeToday) return slot.Name + " · overtime";
                return slot.Name;
            }
        }

        /// <summary>
        /// Null, or "Late only · in 2 time" / "Late only · after this duel" when a new entry of a slot-gated event can't start now
        /// ("Morning only · tomorrow" when its slots are behind today). Never for an event already under way (the caller passes
        /// only new entries). <paramref name="eventId"/> is the id a result passes ("bracket:midnight"); calendar.txt's event id
        /// ("midnight-open") is accepted too.
        /// </summary>
        public string? SlotBlocked(string eventId)
        {
            if (Slot is not DaySlot now || string.IsNullOrEmpty(eventId)) return null;
            var ev = Schedule.EventFor(eventId) ?? Schedule.Events.FirstOrDefault(e => e.Id == eventId);
            if (ev == null || ev.Slots.Count == 0 || ev.Slots.Contains(now.Id)) return null;
            var allowed = ev.Slots.Select(id => _daytime.Slot(id)).Where(x => x != null).Select(x => x!).OrderBy(x => x.From).ToList();
            if (allowed.Count == 0) return null;
            var names = string.Join("/", allowed.Select(x => x.Name));
            var next = allowed.FirstOrDefault(x => x.From > Spent);
            if (next == null) return $"{names} only · tomorrow";
            int wait = next.From - Spent;
            return wait == 1 ? $"{names} only · after this duel" : $"{names} only · in {wait} time";
        }

        private DaySlot? FirstLightSlot => _daytime.FirstLightSlot.Length > 0 ? _daytime.Slot(_daytime.FirstLightSlot) : null;

        /// <summary>First Light can be taken now (4.3): slots on, Day &gt;= 1, the slot is first-light's, not taken today.</summary>
        public bool FirstLightOpen =>
            Slot is DaySlot now && Day >= 1 && FirstLightSlot is DaySlot fl && now.Id == fl.Id && State.FirstLightDay != Day;

        /// <summary>Takes today's First Light (FirstLightDay = Day); false when <see cref="FirstLightOpen"/> is false. The caller saves.</summary>
        public bool TakeFirstLight()
        {
            if (!FirstLightOpen) return false;
            State.FirstLightDay = Day;
            return true;
        }

        /// <summary>Today's First Light is unused and its slot is behind (slots on, Day &gt;= 1).</summary>
        public bool FirstLightMissed =>
            Slot is DaySlot now && Day >= 1 && FirstLightSlot is DaySlot fl && now.From > fl.From && State.FirstLightDay != Day;

        /// <summary>An event id's display name: the cup's name for tagcup:/library:, else its event line's.</summary>
        public string EventName(string eventId)
        {
            var colon = eventId.IndexOf(':');
            var kind = colon < 0 ? eventId : eventId.Substring(0, colon);
            if (colon >= 0 && (kind == CalendarSchedule.TagCupKind || kind == CalendarSchedule.LibraryKind)) return eventId.Substring(colon + 1);
            return Schedule.EventFor(eventId)?.Name ?? CalendarSchedule.TargetName(eventId) ?? eventId;
        }

        /// <summary>The last step of a result (and at load, after New Game+): turns the day when its time is spent and nothing holds it.</summary>
        public bool TurnIfDue()
        {
            if (Off) return false;
            var s = State;
            if (s.FirstDay)
            {
                if (!_firstDayDone()) return false;
                s.FirstDay = false;
            }
            if (s.Spent < DayTime) return false;
            if (Holding) return false;
            Turn();
            return true;
        }

        private void Turn()
        {
            var s = State;
            int old = s.Day, oldWeek = Week;
            // Last call never offers yesterday's kind (DAYTIME-SPEC 5.1): kept before the clear, read by the day's choice.
            var was = s.LastCall != null && s.LastCall.Day == old && s.LastCall.Kind != LastCallOffer.None ? s.LastCall.Kind : null;
            s.Day++;
            s.LastCallWasDay = was != null ? s.Day : -1;
            s.LastCallWas = was ?? "";
            s.Spent = 0;
            s.DuelsToday = 0;
            s.FirstDay = false;
            s.Events.Clear();
            s.Bought.Clear();
            s.FirstLightDay = -1;
            s.OvertimeDay = -1;
            s.LastCall = null;
            if (Week != oldWeek)
            {
                s.DuelsWeek = 0;
                s.PaidWeek = -1;
                s.PaidDp = 0;
                foreach (var d in s.Picks.Keys.Where(d => s.WeekOf(d) < Week).ToList()) s.Picks.Remove(d);
            }
            DayStarted?.Invoke(old, s.Day);
        }

        private string FirstDayCircuit => Schedule.FirstDayUntil.Length > 0 ? Schedule.FirstDayUntil : "Beginner Circuit";

        /// <summary>Why Close up isn't offered now (3.5), or null when it is.</summary>
        public string? CloseUpBlocked()
        {
            if (Off) return "The calendar is off.";
            if (State.FirstDay) return $"The first day runs through the {FirstDayCircuit}.";
            if (State.Spent < Schedule.CloseUpAfter) return "Spend some time first: play a duel.";
            return null;
        }

        /// <summary>Ends the day now (even while an event holds it); false when <see cref="CloseUpBlocked"/>. Pays nothing; the caller saves.</summary>
        public bool CloseUp()
        {
            if (CloseUpBlocked() != null) return false;
            Turn();
            return true;
        }

        /// <summary>Close up's question (3.5): the holding event's warning, else the one-time question; null when nothing needs asking.</summary>
        public string? CloseUpPrompt()
        {
            var holding = HoldingIds().FirstOrDefault();
            if (holding != null)
            {
                var ev = Schedule.EventFor(holding);
                var name = EventName(holding);
                if (ev != null && !ev.Resumes)
                    return ev.CloseUpLine.Length > 0 ? ev.CloseUpLine : $"{name} is still on. Close up anyway? It doesn't pick up on a later day.";
                if (ev != null && ev.Days.Count > 0) return $"{name} is still on. Close up anyway? It picks up next {DayName(NextDay(ev.Days))}.";
                return $"{name} is still on. Close up anyway? It picks up on a later day and takes its time again.";
            }
            return _profile.Seen.Contains(CloseUpSeenKey) ? null : "Close up for the day? Gus's Pick and today's counter deals go with it.";
        }

        public uint Seed(uint featureSalt) => Hash.Mix(_profile.Collection.Salt, featureSalt, (uint)State.Day);

        /// <summary>The first of <paramref name="days"/> after today (today itself only a week on).</summary>
        private int NextDay(IReadOnlyList<int> days) => days.OrderBy(d => Ahead(d)).First();

        private int Ahead(int day) { int n = (day - Weekday + 7) % 7; return n == 0 ? 7 : n; }

        /// <summary>Null, or "Fridays · in 2 days" / "Fridays · tomorrow" for a gated event on another day.</summary>
        public string? StartBlocked(string eventId)
        {
            if (Off) return null;
            var ev = Schedule.EventFor(eventId);
            if (ev == null || ev.Days.Count == 0 || ev.Days.Contains(Weekday)) return null;
            int next = NextDay(ev.Days), ahead = Ahead(next);
            return $"{DayName(next)}s · {(ahead == 1 ? "tomorrow" : $"in {ahead} days")}";
        }

        /// <summary>3.6's cost text; a single duel (null or no event): "Takes 1 of the 3 left today".</summary>
        public string CostText(string? eventId)
        {
            if (State.FirstDay) return $"Free today: the first day runs through the {FirstDayCircuit}";
            var ev = Off ? null : Schedule.EventFor(eventId);
            int cost = 1;
            if (ev != null)
            {
                var today = TodayOf(eventId);
                if (today != null && today.Duels < Schedule.EventDuels) return "Already under way today";
                if (today == null)
                {
                    if (ev.WholeDay) return Spent == 0 ? "Takes the whole day" : "Takes the rest of today";
                    cost = ev.Cost;
                }
            }
            int left = TimeLeft;
            // (An event under way holds the day: this duel doesn't end it, so don't say it will.)
            if (cost > left && HoldingName is string held) return $"Takes {cost}: today waits on {held}";
            if (cost > left) return $"Takes {cost}: today has {left} left, so the day ends when it's over";
            return Spent == 0 ? $"Takes {cost} of today's {DayTime}" : $"Takes {cost} of the {left} left today";
        }

        /// <summary>The results line of a result that ended a day (3.7): "The sign turns: Thursday is done. Friday next."</summary>
        public string TurnText(int oldDay) =>
            $"The sign turns: {DayName((oldDay + State.StartWeekday) % 7)} is done. {DayName((oldDay + 1 + State.StartWeekday) % 7)} next.";

        /// <summary>The campaign screen showed today.</summary>
        public void MarkSeen() => State.SeenDay = State.Day;

        /// <summary>Day - SeenDay (0: nothing to show).</summary>
        public int DaysSinceSeen => Math.Max(0, State.Day - State.SeenDay);

        public void AfterNewGamePlus() => TurnIfDue();

        public static string DayName(int weekday) => Names[((weekday % 7) + 7) % 7];
        public static string ShortName(int weekday) => DayName(weekday).Substring(0, 3).ToUpperInvariant();

        /// <summary>"mon".."sun" or full names, any case; -1.</summary>
        public static int ParseWeekday(string text)
        {
            var t = (text ?? "").Trim();
            for (int i = 0; i < 7; i++)
                if (t.Equals(Names[i], StringComparison.OrdinalIgnoreCase) || t.Equals(Names[i].Substring(0, 3), StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
