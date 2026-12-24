using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// One room of a weekend event (weekend.txt's division: line): its sources (bands of circuits.txt and/or "library"; the first
    /// is its own), the era whose Tournament Pack pays its prizes, the entry, and pay and packs by placement (1st, 2nd, out in the
    /// cut, then each record below the cut, best first).
    /// </summary>
    public sealed class WeekendDivision
    {
        public string Id = "", Name = "";
        public IReadOnlyList<string> Sources = Array.Empty<string>();
        public int Era, Entry;
        public int[] Pay = Array.Empty<int>(), Packs = Array.Empty<int>();
        /// <summary>The finish bonus by Saturday wins (0 .. Rounds; JAK-156), paid when every Saturday round was played; empty: none.</summary>
        public int[] Finish = Array.Empty<int>();
        /// <summary>The division's own source (its first): a band name, or "library".</summary>
        public string Own => Sources.Count > 0 ? Sources[0] : "";
        public bool IsLibrary => Own.Equals(WeekendSchedule.LibrarySource, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// One weekend event (a weekend: block of campaign/weekend.txt; docs/dev/DAYTIME-SPEC-2026-12-02.md 6, 7.3): its seats, its
    /// rounds and cut (count, length, cost and weekday each), the first-title tokens, the sweep pack and its rooms. It makes two
    /// calendar events (<see cref="WeekendSchedule.CalendarEvents"/>): <see cref="RoundsEventId"/> and <see cref="CutEventId"/>.
    /// </summary>
    public sealed class WeekendBlock
    {
        public string Id = "", Name = "", Opens = "", When = "weekend", Field = "room", Register = "any";
        public int Seats = 8, Rounds = 3, RoundsCost = 3, RoundsDay = 5, CutSize = 4, SemisBestOf = 1, FinalBestOf = 3, CutCost = 2, CutDay = 6;
        public bool RoundsWholeDay, CutWholeDay;
        public int FirstTitleTokens, SweepPack;
        public IReadOnlyList<WeekendDivision> Divisions = Array.Empty<WeekendDivision>();
        public string RoundsEventId => "weekend:" + Id + ".rounds";
        public string CutEventId => "weekend:" + Id + ".cut";

        public WeekendDivision? Division(string id) => Divisions.FirstOrDefault(d => d.Id == id);

        /// <summary>
        /// The best record (wins) a seat can hold and still be out of the cut, by the ideal spread of rounds by record
        /// (seats x C(rounds, w) / 2^rounds at w wins): 8 seats, 3 rounds, cut 4: 1 (the 2-1s are all in); 16, 4, 4: 3 (five reach 3-1).
        /// </summary>
        public int TopBelowCut => TopBelowCutFor(Seats, Rounds, CutSize);

        /// <summary>How many places pay and packs list: 1st, 2nd, out in the cut, then each record from <see cref="TopBelowCut"/> down to 0.</summary>
        public int Places => PlacesFor(Seats, Rounds, CutSize);

        internal static int TopBelowCutFor(int seats, int rounds, int cut)
        {
            double total = 0;
            for (int w = rounds; w >= 0; w--)
            {
                total += seats * Binomial(rounds, w) / Math.Pow(2, rounds);
                if (total >= cut - 1e-9) return Math.Abs(total - cut) < 1e-9 ? w - 1 : w;
            }
            return -1;
        }

        internal static int PlacesFor(int seats, int rounds, int cut) => 3 + Math.Max(0, TopBelowCutFor(seats, rounds, cut) + 1);

        private static double Binomial(int n, int k)
        {
            double r = 1;
            for (int i = 1; i <= k; i++) r = r * (n - k + i) / i;
            return r;
        }

        /// <summary>The weekday offset from the rounds' day to the cut's (0-6): Saturday to Sunday is 1.</summary>
        public int CutOffset => ((CutDay - RoundsDay) % 7 + 7) % 7;
    }

    /// <summary>
    /// campaign/weekend.txt (docs/dev/DAYTIME-SPEC-2026-12-02.md 7.3): the weekend events as data. <see cref="Parse"/> never throws.
    /// A problem in a block turns that block off (it is left out of <see cref="Blocks"/>) and nothing else: never the calendar
    /// (trap 2). An unknown key is a note and is skipped. A value reserved for the Regional Season (6.10) is the problem
    /// "not built yet: &lt;key&gt; &lt;value&gt;". Every placement pay must be below its entry; a division's finish list (JAK-156) follows
    /// <see cref="FinishProblems"/>.
    /// </summary>
    public sealed class WeekendSchedule
    {
        public const string FileName = "weekend.txt";
        public const string LibrarySource = "library";
        public const int NameMax = 24, DivisionNameMax = 24, MaxEntry = 20000, MaxPacks = 10, MaxTokens = 5, MaxSweep = 2, MaxFinishStep = 2000;

        public static readonly WeekendSchedule Empty = new WeekendSchedule();

        private readonly List<WeekendBlock> _blocks = new List<WeekendBlock>();
        private readonly List<string> _problems = new List<string>(), _notes = new List<string>();

        private WeekendSchedule() { }

        /// <summary>Only the blocks without problems, in file order.</summary>
        public IReadOnlyList<WeekendBlock> Blocks => _blocks;
        public IReadOnlyList<string> Problems => _problems;
        public IReadOnlyList<string> Notes => _notes;

        public WeekendBlock? Block(string id) => _blocks.FirstOrDefault(b => b.Id == id);

        /// <summary>A missing file is <see cref="Empty"/> (no weekend events); an unreadable one is one problem.</summary>
        public static WeekendSchedule Load(string campaignDir)
        {
            string path;
            try { path = Path.Combine(campaignDir ?? "", FileName); }
            catch (Exception e) { return Broken($"{FileName}: {e.Message}"); }
            if (!File.Exists(path)) return Empty;
            try { return Parse(File.ReadAllText(path)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException)
            {
                return Broken($"{FileName}: {e.Message}");
            }
        }

        private static WeekendSchedule Broken(string problem)
        {
            var s = new WeekendSchedule();
            s._problems.Add(problem);
            return s;
        }

        /// <summary>One block while it is read: its problems, the keys seen and its divisions.</summary>
        private sealed class Draft
        {
            public WeekendBlock Block = new WeekendBlock();
            public string Where = "";
            public List<string> Problems = new List<string>();
            public HashSet<string> Keys = new HashSet<string>();
            public List<WeekendDivision> Divisions = new List<WeekendDivision>();
        }

        private static readonly string[] KnownKeys =
            { "weekend", "name", "opens", "when", "seats", "rounds", "cut", "field", "register", "drop", "first-title", "sweep-pack", "division" };
        /// <summary>Keys only the Regional Season will use (6.10): refused as "not built yet".</summary>
        private static readonly string[] ReservedKeys = { "byes", "bye", "wildcard", "wild-card", "points", "stage" };

        /// <summary>Never throws: anything unexpected is one problem and no block.</summary>
        public static WeekendSchedule Parse(string text)
        {
            try { return ParseCore(text); }
            catch (Exception e) { return Broken($"{FileName}: unreadable ({e.GetType().Name})"); }
        }

        private static WeekendSchedule ParseCore(string text)
        {
            var s = new WeekendSchedule();
            var drafts = new List<Draft>();
            Draft? current = null;
            int lineNo = 0;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var colon = line.IndexOf(':');
                string where = $"line {lineNo}";
                if (colon <= 0)
                {
                    (current?.Problems ?? s._problems).Add($"{where}: no ':'");
                    continue;
                }
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                where = $"line {lineNo} ({key})";
                if (key == "weekend")
                {
                    current = new Draft { Where = where };
                    drafts.Add(current);
                    if (value.Length == 0 || value.Any(char.IsWhiteSpace)) current.Problems.Add($"{where}: the id must be one word");
                    current.Block.Id = value;
                    continue;
                }
                if (ReservedKeys.Contains(key))
                {
                    (current?.Problems ?? s._problems).Add($"{where}: not built yet: {key} {value}".TrimEnd());
                    continue;
                }
                if (!KnownKeys.Contains(key))
                {
                    s._notes.Add($"{where}: unknown key {key} (skipped)");
                    continue;
                }
                if (current == null)
                {
                    s._problems.Add($"{where}: {key}: before any weekend: line");
                    continue;
                }
                if (key != "division" && !current.Keys.Add(key))
                {
                    current.Problems.Add($"{where}: a second {key}: line");
                    continue;
                }
                ParseKey(current, key, value, where);
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in drafts)
            {
                var b = d.Block;
                string at = $"weekend {(b.Id.Length > 0 ? b.Id : "?")}";
                if (b.Id.Length > 0 && !ids.Add(b.Id)) d.Problems.Add($"{at}: a second block with this id");
                foreach (var required in new[] { "name", "opens", "seats", "rounds", "cut" })
                    if (!d.Keys.Contains(required)) d.Problems.Add($"{at}: no {required}: line");
                if (d.Divisions.Count == 0) d.Problems.Add($"{at}: no division: line");
                if ((1 << Math.Min(b.Rounds, 30)) > b.Seats) d.Problems.Add($"{at}: {b.Rounds} rounds is more than log2 of {b.Seats} seats");
                if (b.CutSize > b.Seats / 2) d.Problems.Add($"{at}: a cut of {b.CutSize} is larger than half of {b.Seats} seats");
                else if (b.TopBelowCut < 0 || b.TopBelowCut > b.Rounds - 1)
                    d.Problems.Add($"{at}: a cut of {b.CutSize} is larger than the players who can reach its record");
                int places = b.Places;
                var divIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var div in d.Divisions)
                {
                    string dat = $"{at}, division {div.Id}";
                    if (!divIds.Add(div.Id)) d.Problems.Add($"{dat}: a second division with this id");
                    if (div.Pay.Length != places) d.Problems.Add($"{dat}: pay has {div.Pay.Length} places, not {places}");
                    if (div.Packs.Length != places) d.Problems.Add($"{dat}: packs has {div.Packs.Length} places, not {places}");
                    foreach (var p in div.Pay)
                        if (p >= div.Entry) d.Problems.Add($"{dat}: pay {p} is not below the entry {div.Entry}");
                    // Pay as you go: the cut pays 3rd-4th at once and the final adds only the difference, so 1st >= 2nd >= 3rd-4th; and no
                    // place pays more than the one above it (nothing below the cut above 3rd-4th, 0-3 never above 1-2): a worse
                    // record, or rounds not played, never pays more.
                    if (Rise(div.Pay) is int pi)
                        d.Problems.Add($"{dat}: pay must not rise from one place to the next, 1st down to the last (place {pi + 1} pays {div.Pay[pi]}, above {div.Pay[pi - 1]})");
                    if (Rise(div.Packs) is int ki)
                        d.Problems.Add($"{dat}: packs must not rise from one place to the next, 1st down to the last (place {ki + 1} gives {div.Packs[ki]}, above {div.Packs[ki - 1]})");
                    FinishProblems(d, div, b, dat);
                }
                b.Divisions = d.Divisions;
                s._problems.AddRange(d.Problems);
                if (d.Problems.Count == 0) s._blocks.Add(b);
            }
            return s;
        }

        /// <summary>
        /// The finish list's rules (JAK-156; docs/dev/WEEKEND-OPEN-PAY-SPEC-2026-12-24.md 2.1): none is fine; else exactly rounds + 1
        /// numbers (0 wins up to every round won), never falling with a better record, each step at most <see cref="MaxFinishStep"/>,
        /// and the 0-wins bonus plus the last place's pay below the entry (a played 0-3 nets below 0).
        /// </summary>
        private static void FinishProblems(Draft d, WeekendDivision div, WeekendBlock b, string dat)
        {
            var f = div.Finish;
            if (f.Length == 0) return;
            if (f.Length != b.Rounds + 1) { d.Problems.Add($"{dat}: finish has {f.Length} numbers, not {b.Rounds + 1} (0 to {b.Rounds} wins)"); return; }
            for (int i = 1; i < f.Length; i++)
            {
                if (f[i] < f[i - 1]) d.Problems.Add($"{dat}: finish must not fall with a better record ({i} wins pays {f[i]}, below {f[i - 1]})");
                else if (f[i] - f[i - 1] > MaxFinishStep) d.Problems.Add($"{dat}: finish rises {f[i] - f[i - 1]} from {i - 1} to {i} wins (at most {MaxFinishStep})");
            }
            if (div.Pay.Length > 0 && f[0] + div.Pay[div.Pay.Length - 1] >= div.Entry)
                d.Problems.Add($"{dat}: finish {f[0]} at 0 wins plus the last place's pay {div.Pay[div.Pay.Length - 1]} is not below the entry {div.Entry} (a played 0-{b.Rounds} must lose DP)");
        }

        /// <summary>The first place that pays more than the place above it, or null when the list never rises.</summary>
        private static int? Rise(int[] list)
        {
            for (int i = 1; i < list.Length; i++)
                if (list[i] > list[i - 1]) return i;
            return null;
        }

        private static bool Int(string text, out int n) =>
            int.TryParse((text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n);

        /// <summary>"cost 3" / "cost day" -> (3, false) / (0, true); null when malformed (1-4 or day).</summary>
        private static (int cost, bool whole)? Cost(string text)
        {
            var t = (text ?? "").Trim();
            if (!t.StartsWith("cost ", StringComparison.OrdinalIgnoreCase)) return null;
            var v = t.Substring(5).Trim();
            if (v.Equals("day", StringComparison.OrdinalIgnoreCase)) return (0, true);
            return Int(v, out var n) && n >= 1 && n <= 4 ? (n, false) : ((int, bool)?)null;
        }

        /// <summary>"bo1" / "bo3" -> 1 / 3; -1 otherwise.</summary>
        private static int BestOf(string text, string label)
        {
            var t = (text ?? "").Trim().ToLowerInvariant();
            if (!t.StartsWith(label + " ", StringComparison.Ordinal)) return -1;
            var v = t.Substring(label.Length + 1).Trim();
            return v == "bo1" ? 1 : v == "bo3" ? 3 : -1;
        }

        private static void ParseKey(Draft d, string key, string value, string where)
        {
            var b = d.Block;
            var parts = value.Split('|').Select(p => p.Trim()).ToArray();
            switch (key)
            {
                case "name":
                    if (value.Length == 0 || value.Length > NameMax) d.Problems.Add($"{where}: the name is {value.Length} characters (1 to {NameMax})");
                    b.Name = value;
                    break;
                case "opens":
                    if (value.Length == 0) d.Problems.Add($"{where}: opens names no circuit");
                    b.Opens = value;
                    break;
                case "when":
                    if (value.Equals("weekend", StringComparison.OrdinalIgnoreCase)) b.When = "weekend";
                    else if (value.Equals("any", StringComparison.OrdinalIgnoreCase)) d.Problems.Add($"{where}: not built yet: when {value}");
                    else d.Problems.Add($"{where}: unknown when {value} (weekend)");
                    break;
                case "seats":
                    if (!Int(value, out var seats) || (seats != 8 && seats != 16)) d.Problems.Add($"{where}: seats {value} is not 8 or 16");
                    else b.Seats = seats;
                    break;
                case "rounds":
                {
                    if (parts.Length != 3) { d.Problems.Add($"{where}: rounds: <n> | cost <c> | <weekday>"); break; }
                    if (!Int(parts[0], out var n) || n < 1 || n > 4) { d.Problems.Add($"{where}: rounds {parts[0]} is not 1-4"); break; }
                    var cost = Cost(parts[1]);
                    if (cost == null) { d.Problems.Add($"{where}: {parts[1]} is not cost 1-4 or cost day"); break; }
                    int day = GameCalendar.ParseWeekday(parts[2]);
                    if (day < 0) { d.Problems.Add($"{where}: unknown weekday {parts[2]}"); break; }
                    b.Rounds = n;
                    b.RoundsCost = cost.Value.cost;
                    b.RoundsWholeDay = cost.Value.whole;
                    b.RoundsDay = day;
                    break;
                }
                case "cut":
                {
                    if (parts.Length != 5) { d.Problems.Add($"{where}: cut: <n> | semis bo<k> | final bo<k> | cost <c> | <weekday>"); break; }
                    if (!Int(parts[0], out var n)) { d.Problems.Add($"{where}: cut {parts[0]} is not a number"); break; }
                    if (n != 4) { d.Problems.Add($"{where}: not built yet: cut {n} (a top 4 is built)"); break; }
                    int semis = BestOf(parts[1], "semis"), final = BestOf(parts[2], "final");
                    if (semis < 0) { d.Problems.Add($"{where}: {parts[1]} is not semis bo1 or bo3"); break; }
                    if (final < 0) { d.Problems.Add($"{where}: {parts[2]} is not final bo1 or bo3"); break; }
                    var cost = Cost(parts[3]);
                    if (cost == null) { d.Problems.Add($"{where}: {parts[3]} is not cost 1-4 or cost day"); break; }
                    int day = GameCalendar.ParseWeekday(parts[4]);
                    if (day < 0) { d.Problems.Add($"{where}: unknown weekday {parts[4]}"); break; }
                    b.CutSize = n;
                    b.SemisBestOf = semis;
                    b.FinalBestOf = final;
                    b.CutCost = cost.Value.cost;
                    b.CutWholeDay = cost.Value.whole;
                    b.CutDay = day;
                    break;
                }
                case "field":
                    Only(d, where, key, value, "room", "season", v => b.Field = v);
                    break;
                case "register":
                    Only(d, where, key, value, "any", "season", v => b.Register = v);
                    break;
                case "drop":
                    Only(d, where, key, value, "no", "yes", _ => { });
                    break;
                case "first-title":
                {
                    var t = value.Trim();
                    if (!t.StartsWith("tokens ", StringComparison.OrdinalIgnoreCase) || !Int(t.Substring(7), out var tokens) || tokens > MaxTokens)
                    { d.Problems.Add($"{where}: first-title: tokens <0-{MaxTokens}>"); break; }
                    b.FirstTitleTokens = tokens;
                    break;
                }
                case "sweep-pack":
                    if (!Int(value, out var sweep) || sweep > MaxSweep) d.Problems.Add($"{where}: sweep-pack {value} is not 0-{MaxSweep}");
                    else b.SweepPack = sweep;
                    break;
                case "division":
                    ParseDivision(d, parts, where);
                    break;
            }
        }

        /// <summary>The only built value, a reserved value ("not built yet"), or a problem.</summary>
        private static void Only(Draft d, string where, string key, string value, string built, string reserved, Action<string> set)
        {
            var v = value.Trim().ToLowerInvariant();
            if (v == built) set(v);
            else if (v == reserved) d.Problems.Add($"{where}: not built yet: {key} {v}");
            else d.Problems.Add($"{where}: unknown {key} {value} ({built})");
        }

        private static void ParseDivision(Draft d, string[] parts, string where)
        {
            if (parts.Length != 7 && parts.Length != 8) { d.Problems.Add($"{where}: division: <id> | <name> | <sources> | <era> | entry <dp> | pay <list> | packs <list> [| finish <list>]"); return; }
            var id = parts[0];
            if (id.Length == 0 || id.Any(char.IsWhiteSpace)) { d.Problems.Add($"{where}: the division id must be one word"); return; }
            if (parts[1].Length == 0 || parts[1].Length > DivisionNameMax) { d.Problems.Add($"{where}: the name is {parts[1].Length} characters (1 to {DivisionNameMax})"); return; }
            var sources = parts[2].Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            if (sources.Count == 0) { d.Problems.Add($"{where}: no sources"); return; }
            if (!Int(parts[3], out var era) || era < 1990 || era > 2100) { d.Problems.Add($"{where}: era {parts[3]} is not a year"); return; }
            var entryText = parts[4].Trim();
            if (!entryText.StartsWith("entry ", StringComparison.OrdinalIgnoreCase)) { d.Problems.Add($"{where}: entry <dp>"); return; }
            var entryValue = entryText.Substring(6).Trim();
            if (entryValue.Equals("stage", StringComparison.OrdinalIgnoreCase)) { d.Problems.Add($"{where}: not built yet: entry stage"); return; }
            if (!Int(entryValue, out var entry) || entry < 1 || entry > MaxEntry) { d.Problems.Add($"{where}: entry {entryValue} is not 1-{MaxEntry}"); return; }
            var pay = List(parts[5], "pay", where, d, MaxEntry, reservedWord: "points");
            var packs = List(parts[6], "packs", where, d, MaxPacks, reservedWord: null);
            if (pay == null || packs == null) return;
            // The finish bonus (JAK-156), optional: absent, no bonus (old mods, other events). Its rules need the block's rounds: FinishProblems.
            var finish = Array.Empty<int>();
            if (parts.Length == 8)
            {
                var f = List(parts[7], "finish", where, d, MaxEntry, reservedWord: null);
                if (f == null) return;
                finish = f;
            }
            d.Divisions.Add(new WeekendDivision { Id = id, Name = parts[1], Sources = sources, Era = era, Entry = entry, Pay = pay, Packs = packs, Finish = finish });
        }

        private static int[]? List(string text, string label, string where, Draft d, int max, string? reservedWord)
        {
            var t = text.Trim();
            if (!t.StartsWith(label + " ", StringComparison.OrdinalIgnoreCase)) { d.Problems.Add($"{where}: {label} <list>"); return null; }
            var v = t.Substring(label.Length + 1).Trim();
            if (reservedWord != null && v.Equals(reservedWord, StringComparison.OrdinalIgnoreCase)) { d.Problems.Add($"{where}: not built yet: {label} {v}"); return null; }
            var items = v.Split(',').Select(x => x.Trim()).ToList();
            var list = new int[items.Count];
            for (int i = 0; i < items.Count; i++)
                if (!Int(items[i], out list[i]) || list[i] > max) { d.Problems.Add($"{where}: {label} {items[i]} is not 0-{max}"); return null; }
            return list;
        }

        /// <summary>
        /// What is wrong against the campaign (empty: nothing): an opens: that names no circuit; a source that is no band of
        /// circuits.txt and not "library" (or "library" with no Library); an era with no Tournament Pack (only when
        /// <paramref name="tournament"/> is given: it needs the card data).
        /// </summary>
        public IReadOnlyList<string> Check(Circuits circuits, Library? library, TournamentShelf? tournament)
        {
            var problems = new List<string>();
            if (circuits == null) return problems;
            var bands = new HashSet<string>(circuits.All.Select(c => c.Band).Where(x => x.Length > 0), StringComparer.OrdinalIgnoreCase);
            foreach (var b in _blocks)
            {
                if (!circuits.All.Any(c => c.Name.Equals(b.Opens, StringComparison.OrdinalIgnoreCase)))
                    problems.Add($"weekend {b.Id}: opens: no circuit {b.Opens}");
                foreach (var d in b.Divisions)
                {
                    foreach (var src in d.Sources)
                    {
                        if (src.Equals(LibrarySource, StringComparison.OrdinalIgnoreCase))
                        {
                            if (library == null || library.Cups.Count == 0) problems.Add($"weekend {b.Id}, division {d.Id}: source library but no Library");
                        }
                        else if (!bands.Contains(src)) problems.Add($"weekend {b.Id}, division {d.Id}: no band {src}");
                    }
                    if (tournament != null && tournament.For(d.Era) == null) problems.Add($"weekend {b.Id}, division {d.Id}: no Tournament Pack for {d.Era}");
                }
            }
            return problems;
        }

        /// <summary>
        /// Two calendar events per block (6.10): "weekend:&lt;id&gt;.rounds" on the rounds' weekday at the rounds' cost and
        /// "weekend:&lt;id&gt;.cut" on the cut's, each with HoldsFromEntry, Resumes false and its Close up question. Merge them with
        /// <see cref="CalendarSchedule.WithOverlays"/>; their in-progress answer is <see cref="WeekendSlot.InProgress"/>.
        /// </summary>
        public IReadOnlyList<CalendarEvent> CalendarEvents()
        {
            var events = new List<CalendarEvent>();
            foreach (var b in _blocks)
            {
                events.Add(new CalendarEvent
                {
                    Id = b.RoundsEventId, Target = b.RoundsEventId, Name = $"{b.Name} rounds", Cost = b.RoundsWholeDay ? 0 : b.RoundsCost,
                    WholeDay = b.RoundsWholeDay, Days = new[] { b.RoundsDay }, HoldsFromEntry = true, Resumes = false,
                    CloseUpLine = $"The {b.Name}'s rounds are {GameCalendar.DayName(b.RoundsDay)} only. Close up anyway?",
                });
                events.Add(new CalendarEvent
                {
                    Id = b.CutEventId, Target = b.CutEventId, Name = $"{b.Name} top four", Cost = b.CutWholeDay ? 0 : b.CutCost,
                    WholeDay = b.CutWholeDay, Days = new[] { b.CutDay }, HoldsFromEntry = true, Resumes = false,
                    CloseUpLine = $"The {b.Name}'s top four is {GameCalendar.DayName(b.CutDay)} only. Close up anyway?",
                });
            }
            return events;
        }
    }
}
