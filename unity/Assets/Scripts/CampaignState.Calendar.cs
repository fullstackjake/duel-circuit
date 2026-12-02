using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The week at Gus's in the game (docs/dev/CALENDAR-SPEC-2026-12-01.md, part D): campaign/calendar.txt loaded with the
    /// campaign (off when it is missing or fails <see cref="CalendarSchedule.Check"/>), the <see cref="GameCalendar"/> over the
    /// save (rebuilt whenever <see cref="Profile"/> changes), an old save's first day, Gus's Pick chosen as each day starts, the
    /// Tournament Pack's shelf, the results' turn line and the campaign screen's note. The spend and the turn themselves sit in
    /// <see cref="AfterDuel"/> and <see cref="CountCareer"/> (the result's own save); nothing here writes DP.
    /// </summary>
    public sealed partial class CampaignState
    {
        /// <summary>The week's data (campaign/calendar.txt); <see cref="CalendarSchedule.Empty"/> while the calendar is off.</summary>
        public CalendarSchedule Schedule { get; private set; } = CalendarSchedule.Empty;

        /// <summary>Checks only (`-weekday mon..sun`): the weekday every calendar of this run reports; never saved.</summary>
        public static int? WeekdayOverride;

        private GameCalendar? _calendar;
        private Profile? _calendarFor;

        /// <summary>
        /// The calendar over the save shown (null without a save, or while the schedule is off). Rebuilt when the save object
        /// changes (a load, a new game, a check's reload), its DayStarted subscribed once per instance.
        /// </summary>
        public GameCalendar? Calendar
        {
            get
            {
                if (Profile == null || Schedule.IsEmpty) return _calendar = null;
                if (_calendar != null && ReferenceEquals(_calendarFor, Profile))
                {
                    _calendar.WeekdayOverride = WeekdayOverride;
                    return _calendar;
                }
                var profile = Profile;
                var calendar = new GameCalendar(Schedule, profile, () => FirstDayDone(profile),
                    id => CalendarEvents.InProgress(profile, Circuits, Library, id)) { WeekdayOverride = WeekdayOverride };
                calendar.DayStarted += (old, now) => OnDayStarted(calendar, profile);
                _calendarFor = profile;
                return _calendar = calendar;
            }
        }

        private TournamentShelf? _tournament;

        /// <summary>Saturday's Tournament Pack sets (built on first use; null without printings or while the calendar is off).</summary>
        public TournamentShelf? Tournament =>
            Schedule.IsEmpty || _printings == null ? null : _tournament ??= new TournamentShelf(_printings, _cards, Schedule.TournamentPrice);

        /// <summary>Today's Gus's Pick as the shop shows it (null: no calendar, no Pick, or its set isn't on sale here).</summary>
        public PackSet? TodayPick() => Calendar is GameCalendar c && Shelves() is ShopShelves s ? GusPick.Today(c, s) : null;

        /// <summary>Today's counter product (the Tournament Pack on Saturdays): its set, its line and how many are left today.</summary>
        public (PackSet set, CalendarProduct product, int left)? TodayProduct()
        {
            if (Calendar is not GameCalendar c || Tournament is not TournamentShelf shelf) return null;
            var product = Schedule.ProductToday(c.Weekday);
            if (product == null || product.Kind != "tournament") return null;
            var set = shelf.For(ShopYear);
            return set == null ? ((PackSet, CalendarProduct, int)?)null : (set, product, shelf.Left(c, product));
        }

        /// <summary>The results' line of the result that ended a day ("The sign turns: Thursday is done. Friday next."); null otherwise.</summary>
        public string? TurnLine { get; private set; }
        /// <summary>The recorded result <see cref="TurnLine"/> belongs to (null: the Road's, which has no results screen of these).</summary>
        private DuelReward? _turnReward;
        private bool _turnShown;

        /// <summary>Ends the day now (3.5: allowed after 1 time spent, never on the first day); pays nothing; saves.</summary>
        public bool CloseUp()
        {
            if (Calendar is not GameCalendar c || Profile == null || !c.CloseUp()) return false;
            Save();
            return true;
        }

        /// <summary>
        /// 3.7's note for the campaign screen: "Since you were last here: 3 days went by (Thursday to Saturday). It's Sunday, Quiet
        /// Sunday. Gus's Pick: ...", "A new day: Friday, Tag Night. Card Shop Tag Night is on.", or an old save's first look
        /// ("Gus has started keeping a week. Today is Friday, Tag Night."); "" when there's nothing new to show.
        /// </summary>
        public string SinceLastNote()
        {
            if (Calendar is not GameCalendar c || Profile == null) return "";
            int n = c.DaysSinceSeen;
            if (n <= 0) return "";
            var state = c.State;
            var today = $"{GameCalendar.DayName(c.Weekday)}, {c.Today.Name}";
            var parts = new List<string>();
            if (state.SeenDay < 0) parts.Add($"Gus has started keeping a week. Today is {today}.");
            else if (n == 1) parts.Add($"A new day: {today}.");
            else
            {
                var first = GameCalendar.DayName((state.SeenDay + state.StartWeekday) % 7);
                var last = GameCalendar.DayName((state.Day - 1 + state.StartWeekday) % 7);
                parts.Add($"Since you were last here: {n} days went by ({first} to {last}). It's {today}.");
            }
            // A weekday-only event that's on today and still to play ("Card Shop Tag Night is on.").
            foreach (var e in Schedule.Events.Where(e => e.Days.Count > 0 && e.Days.Contains(c.Weekday)))
            {
                var id = e.Target;
                if (id.EndsWith(":*", StringComparison.Ordinal)) continue;
                int cup = id.StartsWith(CalendarSchedule.TagCupKind + ":", StringComparison.Ordinal)
                    ? Circuits.TagCups.ToList().FindIndex(t => t.Name.Equals(id.Substring(CalendarSchedule.TagCupKind.Length + 1), StringComparison.OrdinalIgnoreCase)) : -2;
                if (cup == -1 || cup >= 0 && !Circuits.IsTagCupOpen(cup, Profile)) continue;
                if (!CalendarEvents.InProgress(Profile, Circuits, Library, id)) continue;
                parts.Add($"{c.EventName(id)} is on.");
            }
            if (TodayProduct() is { } product) parts.Add($"{product.product.Name}s at the counter.");
            if (TodayPick() is PackSet pick) parts.Add($"Gus's Pick: {pick.Info.Name}.");
            return string.Join(" ", parts);
        }

        /// <summary>The day's cost line for an event or a single duel (3.6), "" while the calendar is off.</summary>
        public string CostText(string? eventId) => Calendar?.CostText(eventId) ?? "";

        /// <summary>Whether an event's cost (or a single duel's 1) is more than what's left today (the cost line turns T.Warn).</summary>
        public bool CostOverflows(string? eventId)
        {
            if (Calendar is not GameCalendar c || c.FirstDay) return false;
            var ev = Schedule.EventFor(eventId);
            if (ev == null) return 1 > c.TimeLeft;
            if (c.State.Events.TryGetValue(eventId!, out var today) && today.Day == c.Day) return false;
            return !ev.WholeDay && ev.Cost > c.TimeLeft;
        }

        /// <summary>
        /// 3.6's weekday gate for a Tag Cup match: null, or "Fridays · in 2 days" while it's an unwon match of a gated cup on
        /// another day. A won match (a rematch) is a single duel and never gated. Lives here, never in RecordTag.
        /// </summary>
        public string? TagStartBlocked(int cup, int match)
        {
            if (Calendar is not GameCalendar c || Profile == null) return null;
            if (!CalendarEvents.TagUnwon(Profile, Circuits, cup, match)) return null;
            return c.StartBlocked(CalendarEvents.TagCup(Circuits.TagCups[cup]));
        }

        /// <summary>The event id a Tag Cup match would play as now (null: a single duel, or no calendar).</summary>
        public string? TagEventFor(int cup, int match) =>
            Profile == null ? null : CalendarEvents.ForTag(Circuits, cup, CalendarEvents.TagUnwon(Profile, Circuits, cup, match));

        /// <summary>The event id a Library cup match would play as now (null: a single duel).</summary>
        public string? CupEventFor(int cup, int match) =>
            Profile == null ? null : CalendarEvents.ForCup(Library, cup, CalendarEvents.CupUnwon(Profile, Library, cup, match));

        /// <summary>The event id an Every Era round would play as now (null: a single duel).</summary>
        public string? RoundEventFor(int round) =>
            Profile == null ? null : CalendarEvents.ForRound(CalendarEvents.RoundUnwon(Profile, Library, round));

        /// <summary>
        /// The results screen of the result that ended a day (CampaignScenes.ShowResults' hook, through <see cref="AttachCareer"/>):
        /// the turn line as its first note, in gold, once, on that result's own screen.
        /// </summary>
        private void AttachTurnLine(CampaignScenes.Results r)
        {
            if (TurnLine == null || _turnShown || _turnReward == null) return;
            if (LastAfterDuel is not { } last || !ReferenceEquals(last.reward, _turnReward) || last.reward.Exp != r.Exp.earned) return;
            _turnShown = true;
            r.Notes.Insert(0, ($"<color={UiTheme.Current.GoldHex}>{TurnLine}</color>", false));
        }

        /// <summary>The log's line for a counted duel (what it spent, where the day stands).</summary>
        private void CalendarCounted(Ygo.Engine.Campaign.DuelContext context, string? dayEvent)
        {
            if (Calendar is GameCalendar c)
                UnityEngine.Debug.Log($"calendar: counted a {context.Mode} duel ({context.End}{(dayEvent != null ? ", " + dayEvent : "")}): day {c.Day}, {c.Spent} of {c.DayTime} spent, {c.DuelsToday} today");
        }

        /// <summary>The first-day circuit (rule first-day-until) cleared in this save.</summary>
        private bool FirstDayDone(Profile profile)
        {
            var name = Schedule.FirstDayUntil.Length > 0 ? Schedule.FirstDayUntil : "Beginner Circuit";
            for (int i = 0; i < Circuits.All.Count; i++)
                if (Circuits.All[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return Circuits.IsCleared(i, profile);
            return true;
        }

        /// <summary>A new day (inside the result or Close up that turned it, before its save): its Pick, and the calendar scene once.</summary>
        private void OnDayStarted(GameCalendar calendar, Profile profile)
        {
            if (!ReferenceEquals(profile, Profile)) return;
            if (Shelves() is ShopShelves shelves) GusPick.Choose(calendar, shelves);
            // The save's first turn: Old Gus's "calendar" scene, for the next campaign screen (or the results that turned it).
            if (!profile.Seen.Contains(Story.CalendarEvent) && !AlleyNoticeEvents.Contains(Story.CalendarEvent))
                QueueAlleyStory(new[] { Story.CalendarEvent }, new Dictionary<string, string>());
        }

        /// <summary>The constructor's: the schedule read and checked (problems logged; any problem keeps the calendar off).</summary>
        private void LoadCalendar(string campaignFolder)
        {
            var schedule = CalendarSchedule.Load(campaignFolder);
            if (schedule.IsEmpty && schedule.Problems.Count == 0)
            {
                UnityEngine.Debug.Log("calendar: campaign/calendar.txt is missing: the calendar is off.");
                return;
            }
            var problems = schedule.Problems.Concat(schedule.Check(Circuits, Library)).ToList();
            foreach (var problem in problems) UnityEngine.Debug.LogWarning($"calendar.txt: {problem}");
            if (problems.Count > 0 || schedule.IsEmpty)
            {
                UnityEngine.Debug.LogWarning($"calendar: {problems.Count} problem(s) in campaign/calendar.txt: the calendar is off.");
                return;
            }
            Schedule = schedule;
            // The shop's day: pools play on their weekday while a calendar runs (none while it's off).
            Voice.Weekday = () => Calendar?.Weekday;
        }

        /// <summary>
        /// A load's calendar step (after the settles): an old save's first load with a schedule starts its week (a Friday, the
        /// first day, the note waiting), today's Pick is written when missing, and a day that's due turns (the first day ends at
        /// once when the Beginner Circuit is cleared). Saved when anything changed; no DP moves.
        /// </summary>
        private void CalendarAfterLoad()
        {
            if (Profile == null || Calendar is not GameCalendar c) return;
            bool changed = false;
            if (!Profile.Calendar.Started)
            {
                Profile.Calendar = CalendarState.OldSave();
                changed = true;
            }
            changed |= GusPick.EnsureToday(c, Shelves);
            bool firstDay = c.FirstDay;
            changed |= c.TurnIfDue() | firstDay != c.FirstDay;
            if (changed) Save();
        }

        /// <summary>A new game's day 0 (a Wednesday, the first day): its Pick written before the start's save.</summary>
        private void CalendarAfterStart()
        {
            if (Calendar is GameCalendar c) GusPick.EnsureToday(c, Shelves);
        }

        /// <summary>The campaign screen showed today (3.7 step 5): <see cref="CalendarState.SeenDay"/> = Day, saved.</summary>
        public void MarkDaySeen()
        {
            if (Calendar is not GameCalendar c || c.DaysSinceSeen == 0 && c.State.SeenDay >= 0) return;
            c.MarkSeen();
            Save();
        }

        /// <summary>One "dayturn" line for a new day shown (3.7 step 4): "Old Gus: ...", or null.</summary>
        public string? DayTurnLine()
        {
            if (Profile == null || Calendar == null) return null;
            var line = Voice.Pick(ShopVoice.DayTurnHook, Profile, Circuits, new Dictionary<string, string>());
            if (line == null || line.Text.Length == 0) return null;
            return line.IsLabel ? line.Text : $"{CharacterName(line.Speaker)}: “{line.Text}”";
        }
    }
}
