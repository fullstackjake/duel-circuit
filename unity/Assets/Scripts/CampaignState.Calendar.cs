using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Campaign;
using DaytimeRules = Ygo.Engine.Campaign.Daytime;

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
                // The weekend phases' in-progress answer is the weekend slot's (DAYTIME-SPEC 6.10; CampaignState.Weekend).
                GameCalendar? built = null;
                var weekends = Weekends;
                var calendar = new GameCalendar(Schedule, profile, () => FirstDayDone(profile),
                    id => CalendarEvents.InProgress(profile, Circuits, Library, id, weekends, built)) { WeekdayOverride = WeekdayOverride, Daytime = Daytime };
                built = calendar;
                calendar.DayStarted += (old, now) => OnDayStarted(calendar, profile, old, now);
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
            // The Weekend Cup's lines since the last note (UI 7.1: after the turn's text; cleared by MarkDaySeen).
            if (CupNews is string cupNews) parts.Add(cupNews);
            return string.Join(" ", parts);
        }

        // ---- The parts of the day (docs/dev/DAYTIME-SPEC-2026-12-02.md, Stage D1) --------------------------------------

        /// <summary>The parts of the day (campaign/daytime.txt, checked); <see cref="DaytimeSchedule.Empty"/> while off.</summary>
        public DaytimeSchedule Daytime { get; private set; } = DaytimeSchedule.Empty;

        /// <summary>
        /// Whether the duel about to start gets First Light (4.3). When it does, today's First Light is taken here, at the toss
        /// screen, and saved: a concession, a quit or a reload doesn't give it back.
        /// </summary>
        public bool FirstLightToss(string? eventId, CareerMode mode)
        {
            if (Profile == null || Calendar is not GameCalendar c || !DaytimeRules.FirstLightFor(c, eventId, mode)) return false;
            if (!c.TakeFirstLight()) return false;
            Save();
            return true;
        }

        /// <summary>The day (Calendar.Day) whose missed-First-Light line was shown; memory only, so a relaunch may show it once more.</summary>
        private int _firstLightMissedShown = -1;
        private Profile? _firstLightMissedFor;

        /// <summary>"First Light is a morning thing. Tomorrow." once a day (memory only, per save object) while it's missed; else null.</summary>
        public string? FirstLightMissedLine()
        {
            if (Calendar is not GameCalendar c || !c.FirstLightMissed) return null;
            if (ReferenceEquals(_firstLightMissedFor, Profile) && _firstLightMissedShown == c.Day) return null;
            _firstLightMissedFor = Profile;
            _firstLightMissedShown = c.Day;
            return "First Light is a morning thing. Tomorrow.";
        }

        /// <summary>Null, or "Late only · in 2 time" when a new entry of a slot-gated event can't start now (4.4).</summary>
        public string? SlotBlocked(string eventId) => Calendar?.SlotBlocked(eventId);

        /// <summary>The character ids in at Gus's now (hours:); empty while slots are off.</summary>
        public IReadOnlyList<string> InNow() => DaytimeRules.InNow(Calendar);

        /// <summary>The chip's slot line ("Evening", "Late · running long"); "" while slots are off.</summary>
        public string SlotLine() => Calendar?.SlotLabel ?? "";

        /// <summary>The current slot's look (map wash and shade, pip colour), or null while slots are off.</summary>
        public SlotLook? SlotLookNow() => Calendar?.Slot is DaySlot s ? Daytime.LookFor(s.Id) : null;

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

        private CalendarSchedule? _scheduleAsLoaded;

        /// <summary>
        /// For checks: the schedule as loaded ("on"), the same file without its three Stage 2 rules ("nochallenges", a Stage 1
        /// file), or none ("off": the calendar off). The calendar is rebuilt over the save. Never saved; restore with "on".
        /// </summary>
        public void DebugSchedule(string how)
        {
            _scheduleAsLoaded ??= Schedule;
            if (how == "off") Schedule = CalendarSchedule.Empty;
            else if (how == "nochallenges")
            {
                var text = System.IO.File.ReadAllText(System.IO.Path.Combine(_dataFolder, CalendarSchedule.FileName));
                var kept = text.Split('\n').Where(l => !System.Text.RegularExpressions.Regex.IsMatch(l, @"^\s*rule:\s*(daily-min|weekly-min|week-cap)\b"));
                Schedule = CalendarSchedule.Parse(string.Join("\n", kept)).WithOverlays(Daytime.IsEmpty ? null : Daytime, _weekendEvents);
            }
            else Schedule = _scheduleAsLoaded;
            _calendar = null;
            _calendarFor = null;
        }

        /// <summary>The first-day circuit (rule first-day-until) cleared in this save.</summary>
        private bool FirstDayDone(Profile profile)
        {
            var name = Schedule.FirstDayUntil.Length > 0 ? Schedule.FirstDayUntil : "Beginner Circuit";
            for (int i = 0; i < Circuits.All.Count; i++)
                if (Circuits.All[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return Circuits.IsCleared(i, profile);
            return true;
        }

        /// <summary>
        /// A new day (inside the result or Close up that turned it, before its save): Stage 2's step (held challenges forfeited,
        /// the day's and a new week's records dropped, today's daily chosen: <see cref="Accomplishments.OnDayStarted"/>), its
        /// Pick, and the calendar scene once.
        /// </summary>
        private void OnDayStarted(GameCalendar calendar, Profile profile, int oldDay, int newDay)
        {
            if (!ReferenceEquals(profile, Profile)) return;
            // The weekend slot first (6.7, trap 11): what the day can no longer hold is settled before the turn's save; packs owed.
            CupDayStarted(calendar, profile, oldDay, newDay);
            if (calendar.ChallengesOn) Career.OnDayStarted(profile, calendar, oldDay, newDay, mode => ModeOpen(profile, mode));
            if (Shelves() is ShopShelves shelves) GusPick.Choose(calendar, shelves);
            // Gus's Last call (5.1): chosen right after the Pick (it never draws the Pick's set), saved by the turn's own save.
            EnsureLastCall(calendar, profile);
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
            foreach (var note in schedule.Notes) UnityEngine.Debug.LogWarning($"calendar.txt: {note}"); // (an event dropped: the calendar stays on)
            if (problems.Count > 0 || schedule.IsEmpty)
            {
                UnityEngine.Debug.LogWarning($"calendar: {problems.Count} problem(s) in campaign/calendar.txt: the calendar is off.");
                return;
            }
            Schedule = schedule;
            // The shop's day: pools play on their weekday while a calendar runs (none while it's off).
            Voice.Weekday = () => Calendar?.Weekday;
            // The parts of the day (Stage D1), after the calendar: their own problems never turn the calendar off.
            _calendarAsChecked = schedule;
            LoadDayCast(campaignFolder);
            ApplyDaytime(DaytimeSchedule.Load(campaignFolder), "campaign/" + DaytimeSchedule.FileName);
            var hours = ShopVoice.Load(System.IO.Path.Combine(campaignFolder, ShopHoursFile));
            Voice.Merge(hours);
            Voice.Slot = () => Calendar?.Slot?.Id;
            Voice.SpeakerIn = id => DaytimeRules.IsIn(Calendar, id);
            if (!Daytime.IsEmpty)
                foreach (var problem in hours.SlotProblems(Daytime)) UnityEngine.Debug.LogWarning($"{ShopHoursFile}: {problem}");
        }

        /// <summary>
        /// Every character id and name for hours: lines (the personalities folder beside campaign/, read again: the duel roster
        /// leaves out characters without a built-in deck, as Moth and Inka), the duel roster's on top. Never null.
        /// </summary>
        private Dictionary<string, string> _dayCast = new Dictionary<string, string>(StringComparer.Ordinal);

        private void LoadDayCast(string campaignFolder)
        {
            _dayCast = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                var folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(campaignFolder.TrimEnd('/', '\\')) ?? "", "personalities");
                if (System.IO.Directory.Exists(folder))
                    foreach (var p in Ygo.Engine.AI.Personality.LoadFolder(folder)) _dayCast[p.Id] = p.Name;
            }
            catch (Exception ex) { UnityEngine.Debug.LogWarning($"daytime: the personalities folder couldn't be read: {ex.Message}"); }
            foreach (var p in _roster) _dayCast[p.Id] = p.Name;
        }

        /// <summary>A character's name for the parts of the day's lines and tooltip (any character in the personalities folder).</summary>
        public string DayCastName(string id) => _dayCast.TryGetValue(id, out var name) && name.Length > 0 ? name : CharacterName(id);

        /// <summary>The campaign data's folder (circuits.txt's): checks read its files.</summary>
        public string DataFolder => _dataFolder;

        /// <summary>The shop's lines by part of the day (spec 7.2), merged into <see cref="Voice"/>.</summary>
        public const string ShopHoursFile = "shop-hours.txt";

        /// <summary>calendar.txt as checked, before any overlay (the base <see cref="ApplyDaytime"/> overlays).</summary>
        private CalendarSchedule? _calendarAsChecked;

        /// <summary>
        /// The parts of the day read and checked against the calendar (spec 11.1's order): any problem keeps <see cref="Daytime"/>
        /// empty and is logged; the calendar stays on either way. Then Schedule = calendar.WithOverlays(daytime, null), and the
        /// calendar is rebuilt over the save. Returns whether the parts of the day are on.
        /// </summary>
        private bool ApplyDaytime(DaytimeSchedule daytime, string what)
        {
            if (_calendarAsChecked == null) return false;
            Daytime = DaytimeSchedule.Empty;
            if (daytime.IsEmpty && daytime.Problems.Count == 0)
                UnityEngine.Debug.Log($"daytime: {what} is missing: the parts of the day are off (the calendar runs as calendar.txt says).");
            else
            {
                foreach (var note in daytime.Notes) UnityEngine.Debug.Log($"daytime.txt: note: {note}");
                var problems = daytime.Problems.Concat(daytime.Check(_calendarAsChecked, Circuits, Library, _dayCast.Keys)).ToList();
                foreach (var problem in problems) UnityEngine.Debug.LogWarning($"daytime.txt: {problem}");
                if (problems.Count > 0 || daytime.IsEmpty)
                    UnityEngine.Debug.LogWarning($"daytime: {problems.Count} problem(s) in {what}: the parts of the day are off; the calendar stays on.");
                else Daytime = daytime;
            }
            // (The Weekend Cup's events after the day's overlays: CampaignState.Weekend.)
            Schedule = _calendarAsChecked.WithOverlays(Daytime.IsEmpty ? null : Daytime, _weekendEvents);
            _scheduleAsLoaded = null;
            _calendar = null;
            _calendarFor = null;
            return !Daytime.IsEmpty;
        }

        /// <summary>
        /// For checks: the parts of the day re-read from <paramref name="text"/> through the load's own steps (null: the shipped
        /// campaign/daytime.txt again). Never saved. Returns whether the parts of the day are on afterwards.
        /// </summary>
        public bool DebugDaytime(string? text) =>
            ApplyDaytime(text == null ? DaytimeSchedule.Load(_dataFolder) : DaytimeSchedule.Parse(text), text == null ? "campaign/" + DaytimeSchedule.FileName : "a check's daytime.txt");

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
            changed |= EnsureLastCall(c, Profile);
            // Stage 2: today's daily when its line is missing (a Stage 1 save, an old save's first load); pays nothing.
            var profile = Profile!;
            changed |= c.ChallengesOn && Career.EnsureDaily(profile, c, mode => ModeOpen(profile, mode));
            // The Weekend Cup's stale phases (6.7: SettleStale) and its first Saturday's scene (CampaignState.Weekend).
            changed |= CupAfterLoad();
            bool firstDay = c.FirstDay;
            changed |= c.TurnIfDue() | firstDay != c.FirstDay;
            if (changed) Save();
        }

        /// <summary>A new game's day 0 (a Wednesday, the first day): its Pick and its daily written before the start's save.</summary>
        private void CalendarAfterStart()
        {
            if (Calendar is not GameCalendar c || Profile is not Profile profile) return;
            GusPick.EnsureToday(c, Shelves);
            EnsureLastCall(c, profile);
            if (c.ChallengesOn) Career.EnsureDaily(profile, c, mode => ModeOpen(profile, mode));
        }

        /// <summary>
        /// 7.4's "a mode open in this save", from saved state only: circuit always; locals once a cup with a Locals field is
        /// cleared (the Library open); alley once the Back Alley is open; bracket once one of Baz's brackets opens; ladder once
        /// the Champion's Ladder is open. Anything else is closed.
        /// </summary>
        public bool ModeOpen(Profile profile, string mode)
        {
            switch (mode)
            {
                case "circuit": return true;
                case "locals":
                    if (!profile.LibraryOpen) return false;
                    for (int i = 0; i < Library.Cups.Count; i++)
                        if (Library.Cups[i].Locals.Count == Brackets.LocalsPerCup && Library.IsCleared(i, profile)) return true;
                    return false;
                case "alley": return profile.AlleyOpen && AlleyReady;
                case "bracket":
                    return profile.AlleyOpen && AlleyReady
                           && new[] { Brackets.BrawlKind, Brackets.MidnightKind, Brackets.InvitationalKind }.Any(k => Brackets.Opening(profile, AlleyData, k).Open);
                case "ladder": return Ladder.IsOpen(profile, Library);
                // DAYTIME-SPEC 6.8: the Weekend Cup is open (and on: the calendar and weekend.txt).
                case "weekend": return Cup is WeekendCup cup && cup.IsOpen(profile);
                default: return false;
            }
        }

        // ---- Stage 2 on screen (read only: nothing here chooses or settles) ---------------------------------------------

        /// <summary>The chip's tooltip line for today's daily ("Today: Trap Day · ... · met, pays after one more duel"), or null.</summary>
        public string? DailyTipLine() =>
            Profile != null && Calendar is GameCalendar c && c.ChallengesOn ? Career.DailyLine(Profile, c) : null;

        /// <summary>
        /// What Close up would forfeit ("Trap Day is met but needs one more duel today to pay. Gus's last call goes with it."), or null: the engine's
        /// <see cref="Accomplishments.ForfeitNote"/> as it words it, the weeklies' names cut to two ("Five Good Days, Round Robin
        /// and 2 more are met but need six more duels this week to pay.") so the note keeps its one box.
        /// </summary>
        public string? CloseUpForfeit()
        {
            // Spec 5.3: Stage 2's clauses first, then "Gus's last call goes with it.", then "Your overtime goes with it.", each
            // only when true.
            var parts = new List<string>();
            // The Weekend Cup's clause first, right after the prompt's question (UI 7.3), always present while a phase of yours
            // is unplayed today, even when another holding event's question is the prompt (CampaignState.Weekend).
            if (CupCloseUpClause() is string cup) parts.Add(cup);
            if (Stage2Forfeit() is string stage2) parts.Add(stage2);
            if (LastCall.CloseUpLine(Calendar) is string last) parts.Add(last);
            if (Overtime.CloseUpLine(Calendar) is string ot) parts.Add(ot);
            return parts.Count == 0 ? null : string.Join(" ", parts);
        }

        /// <summary>Stage 2's part of <see cref="CloseUpForfeit"/>: the held daily and weeklies (null: none).</summary>
        private string? Stage2Forfeit()
        {
            if (Profile is not Profile p || Calendar is not GameCalendar c || !c.ChallengesOn || Career.ForfeitNote(p, c) == null) return null;
            var lines = new List<string>();
            if (Career.DailyDef(c) is AccDef daily && Career.StateOf(p, c, daily) == Accomplishments.ChallengeState.Held)
                lines.Add($"{daily.Name} is met but needs {MoreDuels(c.DailyMin - c.DuelsToday)} today to pay.");
            bool endsWeek = p.Calendar.WeekOf(c.Day + 1) != c.Week;
            var weeklies = endsWeek ? Career.Weeklies.Where(w => Career.StateOf(p, c, w) == Accomplishments.ChallengeState.Held).Select(w => w.Name).ToList() : new List<string>();
            if (weeklies.Count > 0)
            {
                var names = weeklies.Count <= 2 ? JoinAnd(weeklies) : $"{string.Join(", ", weeklies.Take(2))} and {weeklies.Count - 2} more";
                lines.Add($"{names} {(weeklies.Count == 1 ? "is" : "are")} met but need{(weeklies.Count == 1 ? "s" : "")} {MoreDuels(c.WeeklyMin - c.DuelsThisWeek)} this week to pay.");
            }
            return lines.Count == 0 ? Career.ForfeitNote(p, c) : string.Join(" ", lines);
        }

        private static readonly string[] Numbers = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>The engine's words for a held count (at least 1): "one more duel", "six more duels", "15 more duels".</summary>
        public static string MoreDuels(int n)
        {
            n = Math.Max(1, n);
            return $"{(n < Numbers.Length ? Numbers[n] : n.ToString(System.Globalization.CultureInfo.InvariantCulture))} more duel{(n == 1 ? "" : "s")}";
        }

        /// <summary>The challenges held now (the offered daily; the weeklies while open), read before a result's turn.</summary>
        private List<AccDef> HeldChallenges()
        {
            var held = new List<AccDef>();
            if (Profile is not Profile p || Calendar is not GameCalendar c || !c.ChallengesOn) return held;
            if (Career.DailyDef(c) is AccDef daily && Career.StateOf(p, c, daily) == Accomplishments.ChallengeState.Held) held.Add(daily);
            held.AddRange(Career.Weeklies.Where(w => Career.StateOf(p, c, w) == Accomplishments.ChallengeState.Held));
            return held;
        }

        /// <summary>
        /// The held challenges a result's turn dropped (met, but the day or the week ended before the minimum): the results'
        /// notes "Trap Day was met, but the day ended before it could pay." (<see cref="AttachCareer"/>). Set by every count.
        /// </summary>
        private List<string> _turnForfeits = new List<string>();

        /// <summary>A count's last step around its turn: what was held before it and is no longer held after it.</summary>
        private void NoteTurnForfeits(List<AccDef> heldBefore, bool turned)
        {
            _turnForfeits = new List<string>();
            if (!turned || heldBefore.Count == 0 || Profile is not Profile p || Calendar is not GameCalendar c) return;
            foreach (var d in heldBefore)
                if (Career.StateOf(p, c, d) != Accomplishments.ChallengeState.Held)
                    _turnForfeits.Add($"{d.Name} was met, but the {(d.Scope == AccScope.Day ? "day" : "week")} ended before it could pay.");
        }

        // ---- Last call and Overtime (docs/dev/DAYTIME-SPEC-2026-12-02.md 5, Stage D2) -----------------------------------
        // The only callers of LastCall.Buy and Overtime.Buy in the app; every DP move is the engine's (Profile.Spend/Earn).

        /// <summary>
        /// What Last call reads from today's shop: the shelves, today's Pick, the Tournament shelf, today's product, the
        /// catalog, printings, card data, circuits, the shop year and the saved decks; Daytime = the calendar's. Null when the
        /// shop can't be built (no save, no catalog or printings, no calendar). Never throws.
        /// </summary>
        public LastCallShop? LastCallShop()
        {
            try
            {
                if (Profile == null || Shop == null || _printings == null || Calendar is not GameCalendar c) return null;
                if (Shelves() is not ShopShelves shelves) return null;
                return new LastCallShop
                {
                    Shelves = shelves,
                    Pick = GusPick.Today(c, shelves),
                    Tournament = Tournament,
                    Product = Schedule.ProductToday(c.Weekday),
                    Catalog = Shop,
                    Printings = _printings,
                    Cards = _cards,
                    Circuits = Circuits,
                    ShopYear = ShopYear,
                    SavedDecks = SavedDecks(),
                    Daytime = c.Daytime,
                };
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"lastcall: the shop couldn't be built: {ex.Message}");
                return null;
            }
        }

        /// <summary>Today's Last call while it's shown (Late, Day &gt;= 1), bought or not; else null.</summary>
        public LastCallOffer? LastCallShown() => LastCall.Shown(Calendar);

        /// <summary>Today's price for the shown offer (0: none shown, or it can't be priced now).</summary>
        public int LastCallQuote()
        {
            if (Profile is not Profile p || Calendar is not GameCalendar c || LastCall.Shown(c) is not LastCallOffer offer) return 0;
            return LastCallShop() is LastCallShop shop ? LastCall.Quote(offer, p, shop, c) : 0;
        }

        /// <summary>Why the shown offer can't be bought now (<see cref="LastCall.BuyBlocked"/>); null when it can.</summary>
        public string? LastCallBlocked()
        {
            if (Profile is not Profile p || Calendar is not GameCalendar c) return "No last call today";
            var offer = LastCall.Shown(c) ?? c.State.LastCall;
            if (offer == null) return "No last call today";
            if (LastCallShop() is not LastCallShop shop) return "No last call today";
            return LastCall.BuyBlocked(p, c, offer, shop);
        }

        /// <summary>Buys today's Last call at the price the screen showed (refused, nothing paid, on a stale price); saves on success.</summary>
        public LastCallPurchase? BuyLastCall(int shownPrice)
        {
            if (Profile is not Profile p || Calendar is not GameCalendar c || LastCallShop() is not LastCallShop shop) return null;
            var bought = LastCall.Buy(p, c, shop, shownPrice);
            if (bought != null) Save();
            return bought;
        }

        /// <summary>
        /// The shop footer's "Gus does a last call before closing.": the parts of the day on, Day &gt;= 1, a lastcall: rule, the
        /// slot before lastcall's, and today's deal chosen and unbought.
        /// </summary>
        public bool LastCallTeaser()
        {
            if (Calendar is not GameCalendar c || !c.SlotsOn || c.Day < 1) return false;
            var d = c.Daytime;
            if (d.LastCallSlot.Length == 0 || d.LastCallKinds.Count == 0 || c.Slot is not DaySlot now) return false;
            int lateIndex = d.Slots.ToList().FindIndex(s => s.Id.Equals(d.LastCallSlot, StringComparison.OrdinalIgnoreCase));
            int nowIndex = d.Slots.ToList().FindIndex(s => s.Id == now.Id);
            if (lateIndex < 0 || nowIndex < 0 || nowIndex >= lateIndex) return false;
            var offer = c.State.LastCall;
            return offer != null && offer.Day == c.Day && offer.Kind != LastCallOffer.None && LastCall.Known(offer.Kind) && !offer.Bought;
        }

        /// <summary>Checks only: re-chooses today's deal as <paramref name="kind"/> through the real candidate and price code; saved. Never used by play.</summary>
        public LastCallOffer? DebugLastCall(string kind)
        {
            if (Profile is not Profile p || Calendar is not GameCalendar c || LastCallShop() is not LastCallShop shop) return null;
            var offer = LastCall.Choose(c, p, shop, c.YesterdayLastCallKind, kind);
            Save();
            return offer;
        }

        /// <summary>Today's Overtime price by the highest band reached (0: none).</summary>
        public int OvertimePrice() =>
            Profile is Profile p && Calendar is GameCalendar c ? Overtime.Price(c, p, Circuits) : 0;

        /// <summary>Null when Overtime can be bought now, else the engine's reason (<see cref="Overtime.Blocked"/>).</summary>
        public string? OvertimeBlocked() =>
            Profile is Profile p && Calendar is GameCalendar c ? Overtime.Blocked(c, p, Circuits) : "The calendar is off";

        /// <summary>Buys today's Overtime (<see cref="Overtime.Buy"/>: Profile.Spend under calendar.overtime); saves on success.</summary>
        public bool BuyOvertime()
        {
            if (Profile is not Profile p || Calendar is not GameCalendar c) return false;
            if (!Overtime.Buy(c, p, Circuits)) return false;
            Save();
            return true;
        }

        /// <summary>One shop-hours "overtime" line ("Old Gus: “...”"), or null.</summary>
        public string? OvertimeLine()
        {
            if (Profile == null || Calendar == null) return null;
            var line = Voice.Pick(Overtime.Hook, Profile, Circuits, new Dictionary<string, string>());
            if (line == null || line.Text.Length == 0) return null;
            return line.IsLabel ? line.Text : $"{CharacterName(line.Speaker)}: “{line.Text}”";
        }

        /// <summary>Today's Last call chosen when today has none (at the start, at load); true when it wrote one. Never throws.</summary>
        private bool EnsureLastCall(GameCalendar c, Profile profile)
        {
            try { return LastCall.EnsureToday(c, profile, LastCallShop); }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"lastcall: today's deal couldn't be chosen: {ex.Message}");
                return false;
            }
        }

        /// <summary>The campaign screen showed today (3.7 step 5): <see cref="CalendarState.SeenDay"/> = Day, saved.</summary>
        public void MarkDaySeen()
        {
            if (Calendar is not GameCalendar c || c.DaysSinceSeen == 0 && c.State.SeenDay >= 0) return;
            _cupNews.Clear(); // (shown in the turn's note: SinceLastNote)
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
