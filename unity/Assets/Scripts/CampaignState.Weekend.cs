using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Weekend Cup in the game (docs/dev/DAYTIME-SPEC-2026-12-02.md section 6, 11.3 part D3): campaign/weekend.txt read after
    /// the calendar (its problems turn off only the cup, never the calendar: trap 2), the <see cref="WeekendSlot"/> the calendar asks
    /// whether a weekend phase is in progress, the cup's two calendar events merged into the schedule, the settle at every turn
    /// (inside DayStarted, before the turn's save) and at load, the entry, Collect, and the campaign note's cup lines
    /// (docs/dev/WEEKEND-CUP-UI-2026-12-02.md 7). The only callers in the app of <see cref="WeekendCup.Enter"/>,
    /// <see cref="WeekendCup.Collect"/> and the slot's settles. Every DP move is the engine's (Profile.Spend/Earn); nothing here
    /// writes DP or a weekend line itself.
    /// </summary>
    public sealed partial class CampaignState
    {
        // ---- Loading (after the calendar) -------------------------------------------------------------------------------

        /// <summary>campaign/weekend.txt as read and checked (<see cref="WeekendSchedule.Empty"/> while the calendar is off).</summary>
        public WeekendSchedule WeekendData { get; private set; } = WeekendSchedule.Empty;

        private WeekendCup? _cup;
        private WeekendSlot? _weekends;
        /// <summary>The good blocks' calendar events (two each), merged into <see cref="Schedule"/> after the day's overlays.</summary>
        private IReadOnlyList<CalendarEvent>? _weekendEvents;

        /// <summary>The weekend slot the calendar asks (null while the calendar or weekend.txt is off).</summary>
        public WeekendSlot? Weekends => Schedule.IsEmpty ? null : _weekends;

        /// <summary>Gus's Weekend Cup (null while the calendar or weekend.txt is off, or its block has a problem).</summary>
        public WeekendCup? Cup => Schedule.IsEmpty ? null : _cup;

        /// <summary>The constructor's: weekend.txt read after the calendar and its overlays (spec 11.3; trap 2).</summary>
        private void LoadWeekend(string campaignFolder) =>
            ApplyWeekend(WeekendSchedule.Load(campaignFolder), "campaign/" + WeekendSchedule.FileName);

        /// <summary>
        /// The weekend schedule checked against the campaign: a block with a parse or <see cref="WeekendSchedule.Check"/> problem is
        /// off (logged), the rest become cups; the schedule is the calendar's with the day's overlays and the cups' events. With
        /// the calendar off nothing is read. Returns whether a cup is on afterwards.
        /// </summary>
        private bool ApplyWeekend(WeekendSchedule data, string what)
        {
            _cup = null;
            _weekends = null;
            _weekendEvents = null;
            WeekendData = WeekendSchedule.Empty;
            if (_calendarAsChecked == null)
            {
                UnityEngine.Debug.Log("weekend: the calendar is off: no Weekend Cup.");
                return false;
            }
            foreach (var note in data.Notes) UnityEngine.Debug.Log($"weekend.txt: note: {note}");
            foreach (var problem in data.Problems) UnityEngine.Debug.LogWarning($"weekend.txt: {problem}");
            var checks = data.Check(Circuits, Library, Tournament);
            foreach (var problem in checks) UnityEngine.Debug.LogWarning($"weekend.txt: {problem}");
            var good = data.Blocks.Where(b => !checks.Any(p => p.StartsWith($"weekend {b.Id}:", StringComparison.Ordinal) || p.StartsWith($"weekend {b.Id},", StringComparison.Ordinal))).ToList();
            if (data.Blocks.Count == 0 && data.Problems.Count == 0)
                UnityEngine.Debug.Log($"weekend: {what} is missing: no Weekend Cup (the calendar runs as calendar.txt says).");
            else if (good.Count == 0)
                UnityEngine.Debug.LogWarning($"weekend: {data.Problems.Count + checks.Count} problem(s) in {what}: no Weekend Cup; the calendar stays on.");
            var cups = good.Select(b => new WeekendCup(b, Circuits, Library, _ratings) { DeckProblem = (deck, d) => CupDeckProblem(d, deck) }).ToList();
            if (cups.Count > 0)
            {
                WeekendData = data;
                _cup = cups[0];
                _weekends = new WeekendSlot(cups.Cast<IWeekendEvent>().ToList());
                var ids = new HashSet<string>(good.Select(b => b.Id), StringComparer.Ordinal);
                _weekendEvents = data.CalendarEvents().Where(e => ids.Any(id => e.Id == "weekend:" + id + ".rounds" || e.Id == "weekend:" + id + ".cut")).ToList();
            }
            Schedule = _calendarAsChecked.WithOverlays(Daytime.IsEmpty ? null : Daytime, _weekendEvents);
            _scheduleAsLoaded = null;
            _calendar = null;
            _calendarFor = null;
            return _cup != null;
        }

        /// <summary>
        /// For checks: weekend.txt re-read from <paramref name="text"/> through the load's own steps (null: the shipped file again),
        /// then the cup's load step (<see cref="CupAfterLoad"/>). Never saved by itself. Returns whether a cup is on afterwards.
        /// </summary>
        public bool DebugWeekend(string? text)
        {
            bool on = ApplyWeekend(text == null ? WeekendSchedule.Load(_dataFolder) : WeekendSchedule.Parse(text),
                text == null ? "campaign/" + WeekendSchedule.FileName : "a check's weekend.txt");
            return on;
        }

        // ---- The turn and the load (6.7) --------------------------------------------------------------------------------

        /// <summary>What the cup's state was before a settle: the note compares it with what is there after.</summary>
        private sealed class CupBefore
        {
            public WeekendEntry? Entry;
            public bool RoundsDone, InCut, CutDone, Board;
            public int YourMatch = -1, Owed;
        }

        private CupBefore CupSnapshot(Profile profile)
        {
            var b = new CupBefore { Owed = profile.Weekend.Owed.Count };
            if (_cup?.EntryOf(profile) is not WeekendEntry e) return b;
            b.Entry = e;
            b.RoundsDone = e.Rounds.Done;
            b.InCut = e.Cut != null && e.Cut.YourSlot >= 0;
            b.CutDone = e.Cut != null && e.Cut.Done;
            b.YourMatch = _cup.CurrentMatch(profile);
            b.Board = profile.Weekend.Board.Any(x => x.week == e.Week && x.division == e.Division);
            return b;
        }

        /// <summary>
        /// The turn's step (inside DayStarted, before the turn's save; trap 11): the weekend slot settles what the day can no
        /// longer hold (packs are owed, never opened), the note's lines are kept for the next campaign screen, and the cup's first
        /// Saturday queues its scene.
        /// </summary>
        private void CupDayStarted(GameCalendar calendar, Profile profile, int oldDay, int newDay)
        {
            if (Weekends is not WeekendSlot slot) return;
            var before = CupSnapshot(profile);
            var news = slot.OnDayStarted(profile, calendar, oldDay, newDay, Matchups);
            CupNoteSettled(profile, before, news.FirstOrDefault());
            // The packs still owed at the turn after the cut's day (Sunday to Monday), once a weekend (UI 7.2).
            if (_cup != null && calendar.Weekday == (_cup.Block.CutDay + 1) % 7 && profile.Weekend.Owed.Count > 0)
                AddCupNews($"Weekend Cup: {Packs(profile.Weekend.Owed.Count)} {(profile.Weekend.Owed.Count == 1 ? "is" : "are")} still at the counter. The Weekend Cup button opens them.");
            QueueCupOpen(calendar, profile);
        }

        /// <summary>
        /// The load's step (spec 6.7, after a duel left live was settled): <see cref="WeekendCup.SettleStale"/> for a save whose day
        /// moved past a phase (or a calendar restarted). True when it settled anything (the caller saves).
        /// </summary>
        private bool CupAfterLoad()
        {
            if (Profile is not Profile profile || Cup is not WeekendCup cup || Calendar is not GameCalendar c) return false;
            var before = CupSnapshot(profile);
            var news = cup.SettleStale(profile, c, Matchups);
            CupNoteSettled(profile, before, news);
            bool queued = QueueCupOpen(c, profile);
            return news != null || queued || before.Entry != null && profile.Weekend.Entry == null;
        }

        /// <summary>The cup's scene (spec 6.2): the first Saturday the campaign screen shows with the cup open; queued once. True when queued.</summary>
        private bool QueueCupOpen(GameCalendar? calendar, Profile profile)
        {
            if (Cup is not WeekendCup cup || calendar == null || !ReferenceEquals(profile, Profile)) return false;
            if (cup.TakeOpenEvent(profile, calendar) is not string scene) return false;
            if (!AlleyNoticeEvents.Contains(scene)) QueueAlleyStory(new[] { scene }, new Dictionary<string, string>());
            return true;
        }

        /// <summary>After a result (AfterDuel's last step): a cup that opened today (the Rookie Cup cleared on a Saturday) queues its scene.</summary>
        private void CupAfterResult()
        {
            if (Profile is Profile p && QueueCupOpen(Calendar, p)) SaveProgress();
        }

        // ---- The campaign note's cup lines (UI 7) ------------------------------------------------------------------------

        private readonly List<string> _cupNews = new List<string>();

        /// <summary>
        /// The cup's lines for the campaign note, waiting since the last note (every line starts "Weekend Cup:"), or null.
        /// <see cref="SinceLastNote"/> ends with them on a day turn; <see cref="MarkDaySeen"/> and <see cref="TakeCupNews"/> clear
        /// them. Memory only: a relaunch drops them.
        /// </summary>
        public string? CupNews => _cupNews.Count == 0 ? null : string.Join(" ", _cupNews);

        /// <summary>The waiting cup lines, cleared (show them once, in the note: UI 7.1), or null.</summary>
        public string? TakeCupNews()
        {
            var news = CupNews;
            _cupNews.Clear();
            return news;
        }

        private void AddCupNews(string line)
        {
            if (line.Length > 0 && !_cupNews.Contains(line)) _cupNews.Add(line);
        }

        /// <summary>"1 Tournament Pack", "3 Tournament Packs".</summary>
        public static string Packs(int n) => $"{n} Tournament Pack{(n == 1 ? "" : "s")}";

        private static string Dp(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>A placement in words (UI 0): "1st", "2nd", "3rd-4th", then the ranks a record below the cut shares ("5th-7th", "8th").</summary>
        public string CupPlaceText(int placement)
        {
            if (placement == 0) return "1st";
            if (placement == 1) return "2nd";
            if (placement == 2) return "3rd-4th";
            if (_cup == null || placement < 0) return "";
            var b = _cup.Block;
            int wins = b.TopBelowCut - (placement - 3);
            if (wins < 0) return "";
            // Ranks by the ideal spread (seats x C(rounds, w) / 2^rounds): those on a better record go first.
            double Count(int w)
            {
                double c = 1;
                for (int i = 1; i <= w; i++) c = c * (b.Rounds - w + i) / i;
                return b.Seats * c / Math.Pow(2, b.Rounds);
            }
            int above = 0;
            for (int w = b.Rounds; w > wins; w--) above += (int)Math.Round(Count(w));
            int first = above + 1, last = above + (int)Math.Round(Count(wins));
            return last > first ? $"{Ordinal(first)}-{Ordinal(last)}" : Ordinal(first);
        }

        private static string Ordinal(int n)
        {
            int t = n % 100;
            var suffix = t >= 11 && t <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return n.ToString(CultureInfo.InvariantCulture) + suffix;
        }

        /// <summary>Your seat in an entry (0 as entered; the engine's own index is internal to it).</summary>
        public static int YouSeat(WeekendEntry e) => Array.FindIndex(e.Seats, s => s != null && s.You);

        /// <summary>Your record now ("2-1").</summary>
        private static string Record(WeekendEntry e) => $"{e.Rounds.WinsOf(YouSeat(e))}-{e.Rounds.LossesOf(YouSeat(e))}";

        /// <summary>The settle's note lines (UI 7.2): forfeited rounds, a Sunday skipped or a final left, the cut coined without you.</summary>
        private void CupNoteSettled(Profile profile, CupBefore before, WeekendNews? news)
        {
            if (news == null || before.Entry is not WeekendEntry e || _cup == null) return;
            var d = _cup.Block.Division(e.Division);
            var room = d?.Name ?? e.Division;
            // JAK-156: news.Dp sums the placement and the finish bonus; the placement is printed alone and the bonus named apart.
            int finish = news.Finish, dp = news.Dp - finish, packs = news.PacksOwed;
            // The catch-up (decision W6): an old save's Saturday, done and all played, paid at this load or turn. Its own line,
            // never counted into a Sunday figure below.
            if (before.RoundsDone && finish > 0) AddCupNews($"Weekend Cup: finish bonus +{Dp(finish)} DP ({FinishWords}).");
            if (!before.RoundsDone && e.Rounds.Done)
            {
                bool inCut = e.Cut != null && e.Cut.YourSlot >= 0;
                var line = "Weekend Cup: your unplayed rounds were lost. ";
                if (inCut)
                    line += $"{Record(e)}: into the top four{(dp > 0 ? $", +{Dp(dp)} DP" : "")}." + (packs > 0 ? $" {Packs(packs)} at the counter." : "");
                else
                {
                    int place = e.Cut != null ? PlaceOutOfCut(e) : -1;
                    line += $"{Record(e)}: {CupPlaceText(place)}{(dp > 0 ? $", +{Dp(dp)} DP" : "")}." + (packs > 0 ? $" {Packs(packs)} at the counter." : "");
                }
                line += FinishSentence(news);
                AddCupNews(line);
                // Out of the cut: the cut was coined at the same turn (6.5).
                if (!inCut && e.Cut != null && e.Cut.Done) AddCupNews(CoinedLine(e, room));
                return;
            }
            if (before.YourMatch >= WeekendCup.CutMatchBase && _cup.CurrentMatch(profile) < 0 && e.Cut != null)
            {
                int m = before.YourMatch - WeekendCup.CutMatchBase;
                bool final = m == e.Cut.Final;
                if (!final) AddCupNews("Weekend Cup: you didn't play Sunday. You keep 3rd-4th.");
                else AddCupNews($"Weekend Cup: your unplayed final games were lost. 2nd: {(dp > 0 ? $"+{Dp(dp)} DP more" : "no more DP")}{(packs > 0 ? $", {packs} more Tournament Pack{(packs == 1 ? "" : "s")} at the counter" : "")}.");
                return;
            }
            if (!before.InCut && !before.CutDone && e.Cut != null && e.Cut.Done) AddCupNews(CoinedLine(e, room));
        }

        /// <summary>The finish bonus's words, as the engine's summary has them: "all three rounds played" (four for a 16-seat block).</summary>
        private string FinishWords
        {
            get
            {
                int r = _cup?.Block.Rounds ?? 3;
                return $"all {(r == 3 ? "three" : r == 4 ? "four" : r.ToString(CultureInfo.InvariantCulture))} rounds played";
            }
        }

        /// <summary>
        /// The note's finish-bonus sentence when Saturday's rounds are decided (JAK-156): " Finish bonus +X DP (all three rounds
        /// played)." when it was paid, " No finish bonus: a round wasn't played out." when it was lost, else "" (a room without one).
        /// </summary>
        private string FinishSentence(WeekendNews? paid)
        {
            if (paid == null) return "";
            if (paid.Finish > 0) return $" Finish bonus +{Dp(paid.Finish)} DP ({FinishWords}).";
            return paid.FinishMissed ? " No finish bonus: a round wasn't played out." : "";
        }

        private int PlaceOutOfCut(WeekendEntry e)
        {
            // The placement the board writes for a record below the cut: 3 for the best such record, one more a win fewer.
            var b = _cup!.Block;
            var d = b.Division(e.Division);
            int places = d?.Pay.Length ?? b.Places;
            return Math.Max(3, Math.Min(places - 1, 3 + (b.TopBelowCut - e.Rounds.WinsOf(YouSeat(e)))));
        }

        private string CoinedLine(WeekendEntry e, string room)
        {
            var champ = e.Cut!.Champion >= 0 ? e.Cut.Slots[e.Cut.Champion] : null;
            return champ == null ? "" : $"Weekend Cup: {CupName(champ)} won the {room}'s top four. It's on Gus's board.";
        }

        /// <summary>
        /// A cup duel's result for the note (UI 7.2), from DuelController.Weekend after <see cref="WeekendCup.RecordYours"/>:
        /// <paramref name="match"/> the match it was (a round, or 10 + a cut match), <paramref name="winner"/> 0 you, 1 them, 2 draw.
        /// </summary>
        public void CupResultNews(int match, int winner, WeekendResult result)
        {
            if (Profile is not Profile p || _cup == null || p.Weekend.Entry is not WeekendEntry e || result.Replay) return;
            var d = _cup.Block.Division(e.Division);
            var room = d?.Name ?? e.Division;
            // JAK-156: Paid.Dp sums the placement and the finish bonus; the placement is printed alone and the bonus named apart.
            int dp = (result.Paid?.Dp ?? 0) - (result.Paid?.Finish ?? 0), packs = result.Paid?.PacksOwed ?? 0, tokens = result.Paid?.Tokens ?? 0;
            if (match < WeekendCup.CutMatchBase)
            {
                if (!e.Rounds.Done)
                {
                    AddCupNews($"Weekend Cup: {Record(e)} after round {match + 1}. Round {match + 2} is next.");
                    return;
                }
                bool swept = result.MadeCut && e.Rounds.WinsOf(YouSeat(e)) == e.Rounds.Rounds && _cup.Block.SweepPack > 0 && packs > (d?.Packs.ElementAtOrDefault(2) ?? 0);
                var finishPart = FinishSentence(result.Paid);
                if (result.MadeCut)
                    AddCupNews($"Weekend Cup: {Record(e)}. Into Sunday's top four.{(dp > 0 ? $" +{Dp(dp)} DP." : "")}{finishPart}{(packs > 0 ? $" {Packs(packs)} at the counter{(swept ? " (one for winning every round)" : "")}." : "")}");
                else
                    AddCupNews($"Weekend Cup: {Record(e)}: {CupPlaceText(result.Placement)}.{(dp > 0 ? $" +{Dp(dp)} DP." : "")}{finishPart}{(packs > 0 ? $" {Packs(packs)} at the counter." : "")}");
                return;
            }
            if (result.NextGame || e.Cut == null) return;
            int cm = match - WeekendCup.CutMatchBase;
            if (result.Title)
            {
                AddCupNews($"Weekend Cup: you won the {room}!{(dp > 0 ? $" +{Dp(dp)} DP more." : "")}{(packs > 0 ? $" {packs} more Tournament Pack{(packs == 1 ? "" : "s")} at the counter." : "")}"
                           + (tokens > 0 ? $" Your first title here: +{tokens} Card Token{(tokens == 1 ? "" : "s")}." : ""));
                return;
            }
            if (result.Out && cm == e.Cut.Final)
            {
                var (a, _) = e.Cut.Pair(cm);
                bool youA = a == e.Cut.YourSlot;
                int mine = youA ? e.CutGamesA[cm] : e.CutGamesB[cm], theirs = youA ? e.CutGamesB[cm] : e.CutGamesA[cm];
                AddCupNews($"Weekend Cup: final lost {mine}-{theirs}. 2nd: {(dp > 0 ? $"+{Dp(dp)} DP more" : "no more DP")}{(packs > 0 ? $", {packs} more Tournament Pack{(packs == 1 ? "" : "s")} at the counter" : "")}.");
                return;
            }
            if (result.Out) AddCupNews("Weekend Cup: semi-final lost. You finish 3rd-4th, paid on Saturday.");
        }

        /// <summary>A duel of yours settled as left (quit, relaunch): its match, once, for the Rounds tab's warn line (UI 4.4); -1 none.</summary>
        private int _cupLeftMatch = -1;

        /// <summary>"Your round 2 duel was left: it counts as a loss." once after a quit-and-relaunch settled your cup duel; else null.</summary>
        public string? TakeCupLeftLine()
        {
            int m = _cupLeftMatch;
            _cupLeftMatch = -1;
            if (m < 0) return null;
            if (m < WeekendCup.CutMatchBase) return $"Your round {m + 1} duel was left: it counts as a loss.";
            return _cup?.EntryOf(Profile!)?.Cut is Bracket b && m - WeekendCup.CutMatchBase == b.Final
                ? "Your final game was left: it counts as a loss." : "Your semi-final duel was left: it counts as a loss.";
        }

        // ---- What the screens read (E3's WeekendScreen, the strip, the deck editor) ------------------------------------

        /// <summary>
        /// The strip's Weekend Cup button shows today (UI 1.2): a calendar day that isn't the first, and the rounds' or the cut's
        /// weekday with the cup open, or an entry of yours unfinished, or prize packs owed.
        /// </summary>
        public bool CupShownToday()
        {
            if (Cup is not WeekendCup cup || Profile is not Profile p || Calendar is not GameCalendar c || c.FirstDay) return false;
            if ((c.Weekday == cup.Block.RoundsDay || c.Weekday == cup.Block.CutDay) && cup.IsOpen(p)) return true;
            if (cup.EntryOf(p) is WeekendEntry e && !(e.Rounds.Done && e.Cut != null && e.Cut.Done)) return true;
            return p.Weekend.Owed.Count > 0;
        }

        /// <summary>The cup is open in this save (spec 6.2).</summary>
        public bool CupOpen => Cup is WeekendCup cup && Profile is Profile p && cup.IsOpen(p);

        /// <summary>The rooms open to you now, in file order (none while the cup is closed or off).</summary>
        public IReadOnlyList<WeekendDivision> CupDivisions() =>
            Cup is WeekendCup cup && Profile is Profile p ? cup.OpenDivisions(p) : Array.Empty<WeekendDivision>();

        /// <summary>A room by id (any room of the block, open or not), or null.</summary>
        public WeekendDivision? CupDivision(string id) => Cup?.Block.Division(id);

        /// <summary>This calendar week (the room's draw and "one entry a week" read it).</summary>
        public int CupWeek => Profile == null ? 0 : Profile.Calendar.WeekOf(Profile.Calendar.Day);

        /// <summary>The room's seven CPUs as the entry would seat them this week (seeds 2-8, by rating), the preview = the entry's draw.</summary>
        public List<BracketEntrant> CupRoom(WeekendDivision d) =>
            Cup is WeekendCup cup && Profile is Profile p ? cup.Room(p, d, CupWeek) : new List<BracketEntrant>();

        /// <summary>A seat drawn from a deck you haven't beaten in this room (the "new face" tag).</summary>
        public bool CupNewFace(WeekendDivision d, BracketEntrant seat) => Cup is WeekendCup cup && Profile is Profile p && cup.IsNewFace(p, d, seat);

        /// <summary>A seat's display name: "You", or the character's name.</summary>
        public string CupName(BracketEntrant seat) => seat.You ? "You" : CharacterName(seat.Character);

        /// <summary>Your own saved decks (no built-ins, no loaners, no edits of a partner's deck), by title.</summary>
        public IReadOnlyList<string> CupDecks() =>
            _library.CampaignNames.Where(n => !IsLoanerDeck(n) && IsYours(n)).OrderBy(n => DeckTitle(n), StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>
        /// Why a deck can't be entered in a room (null: legal): a loaner, not a deck of yours, else the first problem of the check a
        /// circuit match of the room's band uses (<c>Problems(deck, Rules(Cup.RulesCircuit(d)))</c>: its list in era-limited play, its
        /// pool, your Ban Passes and your collection). Also <see cref="WeekendCup.DeckProblem"/>.
        /// </summary>
        public string? CupDeckProblem(WeekendDivision d, string deck)
        {
            if (string.IsNullOrWhiteSpace(deck)) return "Pick a deck of yours.";
            if (IsLoanerDeck(deck) || Ygo.Engine.Campaign.Loaners.IsLoaner(deck)) return $"No loaners at the {Cup?.Block.Name ?? "Weekend Cup"}: bring a deck of yours.";
            if (!_library.Contains(deck)) return "Pick a deck of yours.";
            if (!IsYours(deck)) return "It's your edit of a partner's deck, theirs to bring: bring a deck you built.";
            int circuit = Cup?.RulesCircuit(d) ?? -1;
            var problems = Problems(_library.Load(deck), Rules(circuit));
            return problems.Count > 0 ? problems[0].Message : null;
        }

        /// <summary>The prize set a room pays in (its era's Tournament Pack), or null without card data.</summary>
        public PackSet? CupPrizeSet(WeekendDivision d) => Tournament?.For(d.Era);

        /// <summary>
        /// Why Enter is off for this room and deck (null: on), in the screen's words (UI 3.6, in its order): the cup not open, not
        /// Saturday, one entry a week, a road duel live, no deck of yours, no legal deck for the room, the deck not legal, too little
        /// DP, no prize data; then the engine's own reasons (the first day, a room Gus can't fill).
        /// </summary>
        public string? CupEnterBlocked(WeekendDivision d, string deck)
        {
            if (Cup is not WeekendCup cup || Profile is not Profile p || Calendar is not GameCalendar c) return "The calendar is off.";
            if (!cup.IsOpen(p)) return $"Gus's {cup.Block.Name} opens after you clear the {cup.Block.Opens}.";
            if (c.StartBlocked(cup.Block.RoundsEventId) is string day) return day;
            if (p.Weekend.Entry is WeekendEntry running)
                return running.Week == CupWeek ? "One entry a week" : "Your last weekend event isn't settled yet.";
            if (LiveDuels.RoadBlocked(p) is string road) return road;
            if (LiveDuels.CapsuleBlocked(p) is string capsule) return capsule;
            var decks = CupDecks();
            if (decks.Count == 0) return "No deck of your own yet";
            if (d == null) return "No such room.";
            if (!decks.Any(x => CupDeckProblem(d, x) == null)) return "No legal deck for this room";
            if (CupDeckProblem(d, deck) != null)
                return string.IsNullOrWhiteSpace(deck) || !_library.Contains(deck) || IsLoanerDeck(deck) ? CupDeckProblem(d, deck) : $"{DeckTitle(deck)} isn't legal in the {d.Name}.";
            if (p.Dp < d.Entry) return $"Entry is {Dp(d.Entry)} DP; you have {Dp(p.Dp)}.";
            if (CupPrizeSet(d) == null) return "The prize packs can't be made in this build: no card data.";
            return cup.EnterBlocked(p, c, d, deck);
        }

        /// <summary>Enters the room with your deck (the engine spends the entry under weekend.entry and pairs round 1); saves. Null when blocked.</summary>
        public WeekendEntry? EnterCup(WeekendDivision d, string deck)
        {
            if (CupEnterBlocked(d, deck) != null || Cup is not WeekendCup cup || Profile is not Profile p || Calendar is not GameCalendar c
                || Tournament is not TournamentShelf shelf) return null;
            var e = cup.Enter(p, c, d, deck, shelf);
            if (e != null) Save();
            return e;
        }

        /// <summary>Your entry to the cup (this week's, or an unfinished one), prepared (rounds paired as due, the cut once built); or null.</summary>
        public WeekendEntry? CupEntry => Cup is WeekendCup cup && Profile is Profile p ? cup.EntryOf(p) : null;

        /// <summary>The room's standings, rank order (empty without an entry).</summary>
        public IReadOnlyList<SwissStanding> CupStandings() => CupEntry?.Rounds.Standings() ?? (IReadOnlyList<SwissStanding>)Array.Empty<SwissStanding>();

        /// <summary>Your match playable now: a round today (match 0-3) or a cut match on the cut's day (10 + m); null when none.</summary>
        public (int match, BracketEntrant opponent, bool cut)? CupNext() =>
            Cup is WeekendCup cup && Profile is Profile p ? cup.YourNext(p, Calendar) : null;

        /// <summary>Your match now whatever the day (a round, 10 + a cut match), -1 when none (<see cref="WeekendCup.CurrentMatch"/>).</summary>
        public int CupCurrentMatch => Cup is WeekendCup cup && Profile is Profile p ? cup.CurrentMatch(p) : -1;

        /// <summary>Why Duel can't start now (null: it can): no entry, nothing of yours today, a road duel live.</summary>
        public string? CupDuelBlocked()
        {
            if (Cup is not WeekendCup cup || Profile is not Profile p) return "The calendar is off.";
            if (cup.EntryOf(p) == null) return "You're not entered this week.";
            if (LiveDuels.RoadBlocked(p) is string road) return road;
            if (LiveDuels.CapsuleBlocked(p) is string capsule) return capsule;
            if (CupNext() == null) return cup.CurrentMatch(p) < 0 ? "Nothing of yours to play." : "Not today.";
            return null;
        }

        /// <summary>
        /// The day's cost line for the rounds (or, <paramref name="cut"/>, the top four), CostText's forms: "Takes 3 of today's 4",
        /// "Takes 3 of the 3 left today", "Takes 3: today has 1 left, so the day ends when it's over"; "" without a cup.
        /// </summary>
        public string CupCostText(bool cut = false) => Cup is WeekendCup cup ? CostText(cut ? cup.Block.CutEventId : cup.Block.RoundsEventId) : "";

        /// <summary>The cost line's colour test (T.Warn when true).</summary>
        public bool CupCostOverflows(bool cut = false) => Cup is WeekendCup cup && CostOverflows(cut ? cup.Block.CutEventId : cup.Block.RoundsEventId);

        /// <summary>Prize packs owed at the counter.</summary>
        public int CupOwed => Profile?.Weekend.Owed.Count ?? 0;

        /// <summary>Owed packs that can be opened in this build (their set is on the Tournament shelf).</summary>
        public int CupCollectable => Profile is Profile p && Tournament is TournamentShelf shelf
            ? p.Weekend.Owed.Count(o => shelf.Sets.Any(s => s.Info.Code == o.set)) : 0;

        /// <summary>The sets of the packs <see cref="CollectCupPacks"/> last opened, index for index with what it returned.</summary>
        public IReadOnlyList<PackSet> LastCollectedSets { get; private set; } = Array.Empty<PackSet>();

        /// <summary>The set-completion grants' line after the last Collect ("" for none).</summary>
        public string LastCollectGrants { get; private set; } = "";

        /// <summary>
        /// Opens every owed prize pack whose set is on the shelf (<see cref="WeekendCup.Collect"/>: price 0, copies sell for 0), saves,
        /// checks set completion; returns the packs' pulls in owed order (their sets in <see cref="LastCollectedSets"/>). Empty when none.
        /// </summary>
        public List<List<(Pull pull, bool isNew, Added added)>> CollectCupPacks()
        {
            LastCollectedSets = Array.Empty<PackSet>();
            LastCollectGrants = "";
            if (Cup is not WeekendCup cup || Profile is not Profile p || Tournament is not TournamentShelf shelf) return new List<List<(Pull, bool, Added)>>();
            var sets = p.Weekend.Owed.Select(o => shelf.Sets.FirstOrDefault(s => s.Info.Code == o.set)).Where(s => s != null).Select(s => s!).ToList();
            var opened = cup.Collect(p, shelf);
            Save();
            LastCollectedSets = sets.Take(opened.Count).ToList();
            LastCollectGrants = CheckSets();
            return opened;
        }

        /// <summary>Gus's board, newest first, at most <paramref name="count"/> rows (only weeks you entered).</summary>
        public IReadOnlyList<(int week, string division, int placement, string champion)> CupBoard(int count = 12) =>
            Profile == null ? Array.Empty<(int, string, int, string)>() : Profile.Weekend.Board.AsEnumerable().Reverse().Take(count).ToList();

        /// <summary>The entered deck can't be edited or deleted while the cup has a match of yours (the editor's notice).</summary>
        public bool CupDeckLocked(string deck) => Cup is WeekendCup cup && Profile is Profile p && cup.DeckLocked(p, deck);

        /// <summary>
        /// One of Gus's cup lines (shop-hours.txt's pools: <see cref="ShopVoice.WeekendEnterHook"/>, <see cref="ShopVoice.WeekendCutHook"/>,
        /// <see cref="ShopVoice.WeekendBoardHook"/>) as "Old Gus: “...”" (a label as itself), or null.
        /// </summary>
        public string? CupLine(string hook)
        {
            if (Profile == null || Calendar == null) return null;
            var line = Voice.Pick(hook, Profile, Circuits, new Dictionary<string, string>());
            if (line == null || line.Text.Length == 0) return null;
            return line.IsLabel ? line.Text : $"{CharacterName(line.Speaker)}: “{line.Text}”";
        }

        /// <summary>The same split as <see cref="CupLine"/>: (speaker's name, quote) for a two-colour line; null for none.</summary>
        public (string speaker, string text)? CupLineParts(string hook)
        {
            if (Profile == null || Calendar == null) return null;
            var line = Voice.Pick(hook, Profile, Circuits, new Dictionary<string, string>());
            if (line == null || line.Text.Length == 0) return null;
            return (line.IsLabel ? "" : CharacterName(line.Speaker), line.Text);
        }

        /// <summary>
        /// Close up's weekend part (spec 6.7, UI 7.3): while your rounds (or a cut match of yours) are unplayed today, the cup's clause
        /// ("Your unplayed rounds count as losses."), and before it the phase's own question when the prompt shows another event's
        /// (<see cref="GameCalendar.CloseUpPrompt"/> shows only the first holding event's line). Null otherwise.
        /// </summary>
        private string? CupCloseUpClause()
        {
            if (Cup is not WeekendCup cup || Profile is not Profile p || Calendar is not GameCalendar c) return null;
            if (cup.CloseUpLine(p, c) is not string clause) return null;
            var id = cup.InProgress(p, c, cup.Block.RoundsEventId) ? cup.Block.RoundsEventId : cup.Block.CutEventId;
            var question = Schedule.EventFor(id)?.CloseUpLine ?? "";
            var prompt = c.CloseUpPrompt() ?? "";
            return question.Length > 0 && !prompt.Contains(question) ? $"{question} {clause}" : clause;
        }
    }
}
