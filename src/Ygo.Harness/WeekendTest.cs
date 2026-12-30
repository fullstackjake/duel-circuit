using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// `--weekend-test [--break &lt;step&gt;,...] [--tournament]`: the Weekend Cup, Stage D3 (docs/dev/DAYTIME-SPEC-2026-12-02.md 6 and
/// 12.2, JAK-68), through the engine; also a section of `--campaign-test`. Seventeen steps: 1 the shipped campaign/weekend.txt, 2 its
/// grammar, 3 the rounds by record (Swiss: 10,000 seeded tournaments a size and odds mode), 4 the standings' tiebreaks, 5 Sunday's top
/// four, 6 the rooms, 7 the cup's opening, 8 the entry, 9 the calendar, 10 settling (every row of spec 6.7), 11 the pay, 12 the prize
/// packs, 13 a duel left mid-way, 14 the save, 15 the weekend slot's seam, 16 Stage 2 and the Scorebook, 17 the wiring (a source scan of
/// unity/Assets/Scripts and src/Ygo.Engine, with a probe). Steps 2-16 run on the spec's own 7.3 data (<see cref="SpecText"/>), so they test
/// the engine alone; step 1 checks the shipped file against the same numbers. The card data is always loaded (the prize sets);
/// `--tournament` also prints each room's era and the Tournament Pack it pays. Every line states one rule and fails when it is broken.
/// `--break` feeds a step the broken rule's expectation (names in <see cref="Breaks"/>): the run must then FAIL on that step's line, and
/// only there. Scratch saves go to a temp folder and are removed; no real save is touched.
/// </summary>
public static class WeekendTest
{
    /// <summary>The steps `--break` can feed a wrong expectation, to see their line fail (one a step, in step order).</summary>
    public static readonly string[] Breaks =
    {
        "data", "grammar", "swiss", "standings", "cut", "rooms", "open", "enter", "calendar", "settle", "pay", "packs", "live", "save", "seam",
        "stage2", "wiring",
    };

    /// <summary>The block of spec 7.3 (B3's campaign/weekend.txt, its comments aside) with JAK-156's finish lists (WEEKEND-OPEN-PAY-SPEC 2.1): the engine steps run on it.</summary>
    public const string SpecText = @"weekend: weekend-cup
name: Weekend Cup
opens: Rookie Cup
when: weekend
seats: 8
rounds: 3 | cost 3 | sat
cut: 4 | semis bo1 | final bo3 | cost 2 | sun
field: room
register: any
drop: no
first-title: tokens 1
sweep-pack: 1
division: beginner | Beginner room | Beginner | 2005 | entry 300 | pay 250,200,100,50,0 | packs 4,3,2,1,1 | finish 250,1150,2050,2950
division: novice | Novice room | Novice | 2011 | entry 450 | pay 400,300,200,50,0 | packs 4,3,2,1,1 | finish 400,1250,2100,2950
division: intermediate | Intermediate room | Intermediate | 2015 | entry 600 | pay 540,400,250,100,0 | packs 4,3,2,1,1 | finish 550,1350,2150,2950
division: advanced | Advanced room | Advanced | 2019 | entry 1000 | pay 900,650,400,150,0 | packs 4,3,2,1,1 | finish 950,1650,2350,3050
division: expert | Expert room | Expert | 2023 | entry 1500 | pay 1350,1000,600,200,0 | packs 4,3,2,1,1 | finish 1450,2050,2650,3250
division: master | Master room | Master | 2026 | entry 2500 | pay 2250,1600,1000,400,0 | packs 4,3,2,1,1 | finish 2450,3050,3650,4250
division: gauntlet | Gauntlet room | Gauntlet,Master | 2026 | entry 3000 | pay 2700,1950,1200,450,0 | packs 4,3,2,1,1 | finish 2950,3450,3950,4450
division: library | Library room | library | 2026 | entry 1000 | pay 900,650,400,150,0 | packs 4,3,2,1,1 | finish 950,1900,2850,3800
";

    /// <summary>A 16-seat, 4-round block with best-of-three semis (a fixture: the parser allows it; spec 6.10's Season shape). No finish list: no bonus.</summary>
    public const string Big16Text = @"weekend: big16
name: Big Sixteen
opens: Rookie Cup
when: weekend
seats: 16
rounds: 4 | cost 4 | sat
cut: 4 | semis bo3 | final bo3 | cost 2 | sun
field: room
register: any
drop: no
first-title: tokens 1
sweep-pack: 1
division: wide | Wide room | Master,Gauntlet,Expert,Advanced,library | 2026 | entry 3000 | pay 2700,1950,1200,450,300,100,0 | packs 4,3,2,1,1,1,1
";

    public const int Saturday = 5, Sunday = 6;

    /// <summary>W, the finish bonus a Saturday win, by room (WEEKEND-MIDNIGHT-PAY 2.5, the W2 retune): finish[k] = entry - 50 + W x k.</summary>
    internal static readonly Dictionary<string, int> FinishW = new()
    {
        ["beginner"] = 900, ["novice"] = 850, ["intermediate"] = 800, ["advanced"] = 700, ["expert"] = 600, ["master"] = 600, ["gauntlet"] = 500, ["library"] = 950,
    };

    public static int Run(string root, string[]? args = null)
    {
        var broken = new HashSet<string>();
        bool print = false;
        for (int i = 0; args != null && i < args.Length; i++)
        {
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
            else if (args[i] == "--tournament") print = true;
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
        Console.WriteLine("\nThe Weekend Cup, Stage D3 (DAYTIME-SPEC 12.2):");
        if (broken.Count > 0) Console.WriteLine($"  --weekend-test with the broken rule's expectation for: {string.Join(", ", broken)} (those lines must FAIL)");
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-weekend-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            Env? env = null;
            try { env = new Env(root) { Scratch = scratch }; }
            catch (Exception ex) { step = "data"; Check($"the campaign and the card data load ({ex.GetType().Name}: {ex.Message})", false); }
            if (env != null)
            {
                var steps = new (string name, Action run)[]
                {
                    ("data", () => Step1Data(Check, Br, env, print)),
                    ("grammar", () => Step2Grammar(Check, Br, env)),
                    ("swiss", () => Step3Swiss(Check, Br)),
                    ("standings", () => Step4Standings(Check, Br)),
                    ("cut", () => Step5Cut(Check, Br, env)),
                    ("rooms", () => Step6Rooms(Check, Br, env)),
                    ("open", () => Step7Open(Check, Br, env)),
                    ("enter", () => Step8Enter(Check, Br, env)),
                    ("calendar", () => Step9Calendar(Check, Br, env)),
                    ("settle", () => Step10Settle(Check, Br, env)),
                    ("pay", () => Step11Pay(Check, Br, env)),
                    ("packs", () => Step12Packs(Check, Br, env)),
                    ("live", () => Step13Live(Check, Br, env)),
                    ("save", () => Step14Save(Check, Br, env)),
                    ("seam", () => Step15Seam(Check, Br, env)),
                    ("stage2", () => Step16Stage2(Check, Br, env)),
                    ("wiring", () => Step17Wiring(Check, Br, root)),
                };
                foreach (var (name, run) in steps)
                {
                    step = name;
                    // A step that throws (an engine member missing at runtime, a file not there) is one failure, and the rest still run.
                    try { run(); }
                    catch (Exception ex) { Check($"step {name} ran to its end (it threw {ex.GetType().Name}: {ex.Message})", false); }
                }
            }
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        var byStep = failed.GroupBy(f => f).Select(g => $"{g.Key} {g.Count()}").ToList();
        Console.WriteLine(failures == 0 ? $"\nAll {passed} weekend checks passed."
            : $"\n{failures} weekend check(s) failed ({passed} passed); by step: {string.Join(", ", byStep)}.");
        return failures == 0 ? 0 : 1;
    }

    // ---------------- shared helpers (Arbitrage.Weekend.cs uses them too) ----------------

    /// <summary>The campaign as the app loads it, the card data and the shelves, plus the spec's own weekend data (the engine steps' input).</summary>
    internal sealed class Env
    {
        public readonly string Root, CampaignDir;
        public readonly List<Personality> Roster;
        public readonly Circuits Circuits;
        public readonly Library Library;
        public readonly Dictionary<string, double> Ratings;
        public readonly PrintingIndex Printings;
        public readonly CardPack Cards;
        public readonly CalendarSchedule Base;
        public readonly DaytimeSchedule Daytime;
        /// <summary>The spec's 7.3 block, parsed; <see cref="Schedule"/> is the calendar with it (and daytime.txt) merged, as the app does.</summary>
        public readonly WeekendSchedule Spec;
        public readonly WeekendBlock Block;
        public readonly CalendarSchedule Schedule;
        public readonly TournamentShelf Tournament;
        public readonly GuestList Guests = new GuestList(new List<Guest>());
        /// <summary>Whether <see cref="Spec"/> is the shipped campaign/weekend.txt (the economy's loops ask for it).</summary>
        public readonly bool Shipped;
        public string Scratch = "";
        private int _saves;

        /// <param name="shipped">Run on campaign/weekend.txt when it parses clean (the economy's loops); else the spec's 7.3 block.</param>
        public Env(string root, bool shipped = false)
        {
            Root = root;
            CampaignDir = Path.Combine(root, "campaign");
            Roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
            Circuits = Circuits.Load(Path.Combine(CampaignDir, "circuits.txt"), Roster);
            Library = Library.Load(Path.Combine(CampaignDir, Library.CupsFile), Roster, Circuits);
            Ratings = DeckRatings.Load(Path.Combine(CampaignDir, DeckRatings.FileName));
            Printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
            Cards = CalendarTest.GameCards(root);
            Base = CalendarSchedule.Load(CampaignDir);
            Daytime = DaytimeSchedule.Load(CampaignDir);
            var file = shipped ? WeekendSchedule.Load(CampaignDir) : null;
            Spec = file != null && file.Problems.Count == 0 && file.Blocks.Count > 0 ? file : WeekendSchedule.Parse(SpecText);
            Shipped = ReferenceEquals(Spec, file);
            Block = Spec.Blocks.Count > 0 ? Spec.Blocks[0] : throw new InvalidOperationException("the spec's 7.3 block doesn't parse: " + string.Join(" | ", Spec.Problems));
            Schedule = Base.WithOverlays(Daytime, Spec.CalendarEvents());
            Tournament = new TournamentShelf(Printings, Cards, Base.TournamentPrice);
        }

        /// <summary>
        /// A save on <paramref name="day"/> (StartWeekday 0: day 5 is a Saturday, week 0; day 12 the next Saturday), the first day over,
        /// circuits 0..<paramref name="clearUpTo"/> won (-1 all, -2 none), the Library open and won when asked, DP to spend.
        /// </summary>
        public Profile Save(int day = Saturday, uint salt = 0x5745u, int clearUpTo = -1, bool library = true, int dp = 200_000)
        {
            var p = new Profile();
            p.Collection.Salt = salt;
            p.Career.BackfillDone = true;
            p.Calendar = CalendarState.NewSave();
            p.Calendar.Day = day;
            p.Calendar.StartWeekday = 0;
            p.Calendar.FirstDay = false;
            p.Calendar.SeenDay = day;
            Clear(p, clearUpTo);
            if (library)
            {
                p.LibraryOpen = true;
                for (int c = 0; c < Library.Cups.Count; c++)
                    for (int m = 0; m < Library.Cups[c].Matches.Count; m++) p.LibraryWins[Library.Key(c, m)] = 1;
            }
            if (dp > 0) p.Earn(Ledger.Debug, dp);
            return p;
        }

        /// <summary>Marks circuits 0..<paramref name="upTo"/> won (-1 all, -2 none), as their MatchWins (no pay: the room reads recipes only).</summary>
        public void Clear(Profile p, int upTo)
        {
            if (upTo == -2) return;
            int last = upTo < 0 ? Circuits.All.Count - 1 : Math.Min(upTo, Circuits.All.Count - 1);
            for (int c = 0; c <= last; c++)
                for (int m = 0; m < Circuits.All[c].Matches.Count; m++) p.MatchWins[Profile.MatchKey(c, m)] = 1;
        }

        public string NextPath(string what) => Path.Combine(Scratch, $"{what}-{++_saves}.txt");

        /// <summary>Saves to the scratch folder and loads it back (as the app does at launch).</summary>
        public Profile Reload(Profile p)
        {
            var path = NextPath("save");
            p.Save(path, backup: false);
            return Profile.Load(path)!;
        }

        /// <summary>A save's text as written now.</summary>
        public string Text(Profile p)
        {
            var path = NextPath("text");
            p.Save(path, backup: false);
            return File.ReadAllText(path);
        }

        /// <summary>Loads a save from its text (a hand-made fixture).</summary>
        public Profile FromText(string text)
        {
            var path = NextPath("fixture");
            File.WriteAllText(path, text);
            return Profile.Load(path)!;
        }

        public WeekendDivision Div(string id, WeekendBlock? block = null) => (block ?? Block).Division(id) ?? throw new InvalidOperationException("no division " + id);
    }

    /// <summary>
    /// A save with the app's wiring: the cup, the weekend slot, the calendar over the overlaid schedule with the slot's hold and its
    /// settle at every turn (DayStarted), as CampaignState does. Results go through the cup, then the calendar (the event id read first).
    /// </summary>
    internal sealed class Rig
    {
        public readonly Env E;
        public readonly WeekendBlock Block;
        public Profile P = null!;
        public WeekendCup Cup = null!;
        public WeekendSlot Slot = null!;
        public GameCalendar Cal = null!;
        private readonly CalendarSchedule _schedule;
        private readonly IWeekendEvent[] _before;
        /// <summary>Every settle's news (at a turn or a load) and every result, in order; the cup's own tokens (never a level-up's).</summary>
        public readonly List<WeekendNews> News = new();
        public readonly List<WeekendResult> Results = new();
        public int CupTokens, Settles;
        public LiveSettlement? LastLive;

        public Rig(Env env, Profile p, WeekendBlock? block = null, CalendarSchedule? schedule = null, params IWeekendEvent[] before)
        {
            E = env;
            Block = block ?? env.Block;
            _schedule = schedule ?? (block == null ? env.Schedule : env.Base.WithOverlays(env.Daytime, WeekendSchedule.Parse(BlockText(block)).CalendarEvents()));
            _before = before;
            Bind(p);
        }

        private static string BlockText(WeekendBlock b) => b.Id == "big16" ? Big16Text : SpecText;

        public void Bind(Profile p)
        {
            P = p;
            Cup = new WeekendCup(Block, E.Circuits, E.Library, E.Ratings);
            Slot = new WeekendSlot(_before.Concat(new IWeekendEvent[] { Cup }).ToList());
            var cal = new GameCalendar(_schedule, p, () => true, id => CalendarEvents.InProgress(p, E.Circuits, E.Library, id, Slot, null)) { Daytime = E.Daytime };
            cal.DayStarted += (o, n) =>
            {
                foreach (var news in Slot.OnDayStarted(p, cal, o, n, null)) Took(news);
            };
            Cal = cal;
        }

        private void Took(WeekendNews news)
        {
            News.Add(news);
            CupTokens += news.Tokens;
            Settles++;
        }

        public WeekendEntry? Entry => Cup.EntryOf(P);
        public int Day => P.Calendar.Day;
        /// <summary>Every DP the cup paid back: placement (weekend) and the finish bonus (weekend.finish, JAK-156).</summary>
        public int DpBack => PlaceBack + FinishBack;
        public int PlaceBack => P.DpEarned.GetValueOrDefault(Ledger.Weekend);
        public int FinishBack => P.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
        public int DpIn => P.DpSpent.GetValueOrDefault(Ledger.WeekendEntry);
        public int PacksPaid => P.Weekend.Owed.Count + Collected;
        public int Collected;

        public WeekendEntry? Enter(string division, string deck = "my deck") => Cup.Enter(P, Cal, Block.Division(division)!, deck, E.Tournament);

        /// <summary>Your duel now, as the app plays it: the event id read first, the seed, the result, the calendar's count and turn. Null: none to play.</summary>
        public WeekendResult? Duel(int winner, DuelEnd end = DuelEnd.Natural)
        {
            var ev = Cup.EventFor(P);
            if (Cup.StartYours(P) == 0) return null;
            var r = Cup.RecordYours(P, E.Library, winner, end, null);
            if (r == null) return null;
            Results.Add(r);
            if (r.Paid != null) CupTokens += r.Paid.Tokens;
            Cal.Count(end, ev);
            Cal.TurnIfDue();
            return r;
        }

        /// <summary>Saves and loads it back (the app's launch: the stale settle runs).</summary>
        public void Reload()
        {
            Bind(E.Reload(P));
            if (Cup.SettleStale(P, Cal, null) is WeekendNews n) Took(n);
        }

        /// <summary>
        /// A duel left mid-way: started (live line "liveduel weekend &lt;match&gt; -1 0 0 - [hash]" saved), the app quit, relaunched: the stale
        /// settle, then the live settle (a loss, not played, no time), counted by <paramref name="career"/> if given; <paramref name="hash"/> is the
        /// played main's (0: not known). False when nothing was settled.
        /// </summary>
        public bool Quit(Accomplishments? career = null, uint hash = 0)
        {
            int m = Cup.CurrentMatch(P);
            if (m < 0 || Cup.StartYours(P) == 0) return false;
            P.LiveDuel = new LiveDuel { Kind = LiveDuels.Weekend, Event = m, Match = -1, MainHash = hash };
            Reload();
            LastLive = LiveDuels.Settle(P, E.Circuits, E.Library, E.Guests, career: career, weekend: Cup);
            return LastLive != null;
        }

        /// <summary>Close up (a single duel first when nothing was spent yet, as Close up asks); the turn settles.</summary>
        public void CloseUp()
        {
            int day = Day;
            if (Cal.CloseUpBlocked() != null) { Cal.Count(DuelEnd.Natural, null); Cal.TurnIfDue(); }
            if (Day == day) Cal.CloseUp();
        }

        /// <summary>Closes up until <paramref name="day"/>.</summary>
        public void ToDay(int day)
        {
            for (int guard = 0; Day < day && guard < 100; guard++) CloseUp();
        }

        /// <summary>
        /// Plays a script: W/L your duel won/lost (a round, or a game of a cut match), D a draw, C a concession, Q a duel left mid-way
        /// (quit, relaunch, settled), U Close up, R save and reload. False with a reason when a step can't be played.
        /// </summary>
        public string? Play(string script)
        {
            foreach (var ch in script)
            {
                switch (ch)
                {
                    case 'W': if (Duel(0) == null) return $"no match to win at '{ch}' (day {Day})"; break;
                    case 'L': if (Duel(1) == null) return $"no match to lose at '{ch}' (day {Day})"; break;
                    case 'D': if (Duel(2) == null) return $"no match to draw at '{ch}' (day {Day})"; break;
                    case 'C': if (Duel(1, DuelEnd.Conceded) == null) return $"no match to concede at '{ch}' (day {Day})"; break;
                    case 'Q': if (!Quit()) return $"no duel to leave at '{ch}' (day {Day})"; break;
                    case 'U': CloseUp(); break;
                    case 'R': Reload(); break;
                }
            }
            return null;
        }

        /// <summary>Gus's board line of this entry's week and room, or null.</summary>
        public (int week, string division, int placement, string champion)? BoardOf(int week, string division) =>
            P.Weekend.Board.Where(b => b.week == week && b.division == division).Select(b => ((int, string, int, string)?)b).FirstOrDefault();
    }

    /// <summary>One way through a weekend (a <see cref="Rig.Play"/> script from Saturday's entry), with what it must pay.</summary>
    internal sealed record PathCase(string Name, string Script, int Place, bool AllPlayed, bool Swept, string? Twin = null, bool Abandons = false)
    {
        /// <summary>Saturday wins of a path whose rounds were all played (8 seats, 3 rounds): 3 swept, 2 in the cut, 1 at 1-2, 0 at 0-3.</summary>
        public int Wins => Swept ? 3 : Place <= 2 ? 2 : Place == 3 ? 1 : 0;
    }

    /// <summary>
    /// The paths of 8 seats, 3 rounds (spec 6.6, 6.7): placements (0 1st, 1 2nd, 2 3rd-4th, 3 1-2, 4 0-3), whether all three rounds were
    /// played (a Saturday pack below the cut) and swept (the sweep pack), and for every abandoned path the played path it must never
    /// beat (its twin).
    /// </summary>
    internal static readonly PathCase[] Paths =
    {
        new("3-0, title 2-0", "WWWUWWW", 0, true, true),
        new("3-0, semi lost", "WWWUL", 2, true, true),
        new("3-0, final lost 0-2", "WWWUWLL", 1, true, true),
        new("3-0, final lost 1-2", "WWWUWWLL", 1, true, true),
        new("2-1, title 2-1", "WLWUWLWW", 0, true, false),
        new("2-1, semi lost", "WWLUL", 2, true, false),
        new("2-1 (lost round 1), final lost", "LWWUWLL", 1, true, false),
        new("1-2", "WLL", 3, true, false),
        new("1-2 (won round 3)", "LLW", 3, true, false),
        new("0-3", "LLL", 4, true, false),
        new("a draw replayed, 3-0 title", "WDWWUWWW", 0, true, true),
        new("Sunday skipped at 2-1", "WWLUU", 2, true, false, "2-1, semi lost", true),
        new("Sunday skipped at 3-0", "WWWUU", 2, true, true, "3-0, semi lost", true),
        new("Close up before round 1", "U", 4, false, false, "0-3", true),
        new("Close up before round 2 at 1-0", "WU", 3, false, false, "1-2", true),
        new("Close up before round 2 at 0-1", "LU", 4, false, false, "0-3", true),
        new("Close up before round 3 at 2-0, Sunday skipped", "WWU", 2, false, false, "2-1, semi lost", true),
        new("Close up before round 3 at 2-0, semi lost", "WWUL", 2, false, false, "2-1, semi lost", true),
        new("Close up before round 3 at 1-1", "WLU", 3, false, false, "1-2", true),
        new("Close up before round 3 at 0-2", "LLU", 4, false, false, "0-3", true),
        new("Close up on Sunday before the final", "WWWUWU", 1, true, true, "3-0, final lost 0-2", true),
        new("Close up on Sunday mid-final at 1-0", "WWWUWWU", 1, true, true, "3-0, final lost 1-2", true),
        new("conceded round 1, then 0-3", "CLL", 4, false, false, "0-3", true),
        new("conceded round 3 at 2-0", "WWCUU", 2, false, false, "2-1, semi lost", true),
        new("conceded round 3 at 1-1", "WLC", 3, false, false, "1-2", true),
        new("conceded every round", "CCC", 4, false, false, "0-3", true),
        new("1 win then 2 concessions", "WCC", 3, false, false, "1-2", true),
        new("2-0, round 3 thrown (conceded), then the title", "WWCUWWW", 0, false, false, "2-1, title 2-1", true),
        new("conceded the semi at 2-1", "WWLUC", 2, true, false, "2-1, semi lost", true),
        new("conceded a final game", "WWWUWWCL", 1, true, true, "3-0, final lost 1-2", true),
        new("quit round 2, then won (2-1)", "WQWUU", 2, false, false, "2-1, semi lost", true),
        new("quit round 3 at 1-1", "WLQ", 3, false, false, "1-2", true),
        new("quit the semi at 3-0", "WWWUQ", 2, true, true, "3-0, semi lost", true),
        new("3-0 title, reload every step", "RWRWRWRURWRWRWR", 0, true, true),
    };

    /// <summary>What a path paid (DP in and back, prize packs owed, the cup's tokens) and where it ended (Gus's board).</summary>
    /// <summary>DpBack: all DP back (placement and finish); Finish: of it, the finish bonus (weekend.finish); Placement: weekend only.</summary>
    internal sealed record PathResult(int DpIn, int DpBack, int Packs, int Tokens, int Place, string Board, string? Error, Rig Rig, int Finish = 0)
    {
        public int Placement => DpBack - Finish;
    }

    /// <summary>
    /// Plays a path from a Saturday entry to <paramref name="division"/>, then closes up through Monday so every phase settles.
    /// <paramref name="start"/>: an earlier save to continue (its next Saturday); else a fresh save with everything cleared.
    /// </summary>
    internal static PathResult RunPath(Env env, string division, string script, Profile? start = null, string deck = "my deck", WeekendBlock? block = null)
    {
        var p = start ?? env.Save();
        var rig = new Rig(env, p, block);
        if (rig.Cal.Weekday != Saturday) rig.ToDay(rig.Day + ((Saturday - rig.Cal.Weekday) % 7 + 7) % 7);
        int in0 = rig.DpIn, back0 = rig.DpBack, finish0 = rig.FinishBack, owed0 = p.Weekend.Owed.Count, tokens0 = rig.CupTokens;
        var e = rig.Enter(division, deck);
        if (e == null) return new PathResult(0, 0, 0, 0, -9, "", "entry refused: " + rig.Cup.EnterBlocked(rig.P, rig.Cal, rig.Block.Division(division)!, deck), rig, 0);
        int week = e.Week, day = e.Day;
        var err = rig.Play(script);
        rig.ToDay(day + 2);
        var b = rig.BoardOf(week, division);
        return new PathResult(rig.DpIn - in0, rig.DpBack - back0, rig.P.Weekend.Owed.Count - owed0, rig.CupTokens - tokens0, b?.placement ?? -1,
            b == null ? "(no board)" : $"week {b.Value.week} {b.Value.division} {rig.Cup.PlacementText(b.Value.placement)} {b.Value.champion}", err, rig, rig.FinishBack - finish0);
    }

    /// <summary>
    /// A path's expected totals (spec 6.6; JAK-156 2.1): the division's pay at its placement plus, when all three Saturday rounds were
    /// played, the finish bonus at its Saturday wins; packs at its placement, the sweep pack, the Saturday pack rule.
    /// </summary>
    internal static (int dp, int packs) Want(WeekendBlock block, WeekendDivision d, PathCase c) =>
        (d.Pay[c.Place] + WantFinish(d, c), c.Place <= 2 ? d.Packs[c.Place] + (c.Swept ? block.SweepPack : 0) : c.AllPlayed ? d.Packs[c.Place] : 0);

    /// <summary>A path's expected finish bonus (JAK-156 2.1): the room's at its Saturday wins when every Saturday round was played, else 0.</summary>
    internal static int WantFinish(WeekendDivision d, PathCase c) => c.AllPlayed ? WeekendCup.FinishFor(d, c.Wins) : 0;

    /// <summary>The economy's pay (4.1): 90 / 65 / 40 / 15 / 0 % of the entry, each to the nearest 50, halves to even;
    /// 1st never above 90% of the entry (owner, 2026-12-03: Intermediate's 1st is 540 of 600, not the rounded 550).</summary>
    internal static int[] EconomyPay(int entry) =>
        new[] { 0.90, 0.65, 0.40, 0.15, 0.0 }.Select((x, i) =>
        {
            int rounded = (int)Math.Round(entry * x / 50, MidpointRounding.ToEven) * 50;
            return i == 0 ? Math.Min(rounded, entry * 9 / 10) : rounded;
        }).ToArray();

    private static string Sig(WeekendDivision d) =>
        $"{d.Id}|{d.Name}|{string.Join(",", d.Sources)}|{d.Era}|{d.Entry}|{string.Join(",", d.Pay)}|{string.Join(",", d.Packs)}";

    private static string BlockSig(WeekendBlock b) =>
        $"{b.Id}|{b.Name}|{b.Opens}|{b.When}|{b.Field}|{b.Register}|seats {b.Seats}|rounds {b.Rounds} cost {b.RoundsCost}{(b.RoundsWholeDay ? " day" : "")} on {b.RoundsDay}"
        + $"|cut {b.CutSize} semis bo{b.SemisBestOf} final bo{b.FinalBestOf} cost {b.CutCost}{(b.CutWholeDay ? " day" : "")} on {b.CutDay}|tokens {b.FirstTitleTokens}|sweep {b.SweepPack}";

    // ---------------- 1. data ----------------

    private static void Step1Data(Action<string, bool> Check, Func<string, bool> Br, Env env, bool print)
    {
        Console.WriteLine("\n 1. The shipped campaign/weekend.txt (spec 7.3):");
        var path = Path.Combine(env.CampaignDir, WeekendSchedule.FileName);
        bool exists = File.Exists(path);
        var w = WeekendSchedule.Load(env.CampaignDir);
        var check = w.Check(env.Circuits, env.Library, env.Tournament);
        Check($"weekend.txt {(exists ? "is there" : "is MISSING")}, parses with 0 problems ({w.Problems.Count}{(w.Problems.Count > 0 ? ": " + string.Join(" | ", w.Problems.Take(4)) : "")}) "
              + $"and 0 notes ({w.Notes.Count}{(w.Notes.Count > 0 ? ": " + string.Join(" | ", w.Notes.Take(4)) : "")}); Check with the card data gives 0 ({check.Count}{(check.Count > 0 ? ": " + string.Join(" | ", check.Take(4)) : "")}); one block",
            exists && w.Problems.Count == 0 && w.Notes.Count == 0 && check.Count == 0 && w.Blocks.Count == 1);
        var b = w.Blocks.FirstOrDefault();
        Check($"the block as 7.3 says: {(b == null ? "none" : BlockSig(b))}",
            b != null && BlockSig(b) == BlockSig(env.Block) && b.Id == "weekend-cup" && b.Seats == 8 && b.Rounds == 3 && b.RoundsCost == 3 && b.RoundsDay == Saturday
            && b.CutSize == 4 && b.SemisBestOf == 1 && b.FinalBestOf == 3 && b.CutCost == 2 && b.CutDay == Sunday && b.FirstTitleTokens == 1 && b.SweepPack == 1
            && b.Opens == "Rookie Cup");
        int wantDivisions = Br("data") ? 9 : 8;
        var want = new[]
        {
            "beginner|Beginner room|Beginner|2005|300|250,200,100,50,0|4,3,2,1,1", "novice|Novice room|Novice|2011|450|400,300,200,50,0|4,3,2,1,1",
            "intermediate|Intermediate room|Intermediate|2015|600|540,400,250,100,0|4,3,2,1,1", "advanced|Advanced room|Advanced|2019|1000|900,650,400,150,0|4,3,2,1,1",
            "expert|Expert room|Expert|2023|1500|1350,1000,600,200,0|4,3,2,1,1", "master|Master room|Master|2026|2500|2250,1600,1000,400,0|4,3,2,1,1",
            "gauntlet|Gauntlet room|Gauntlet,Master|2026|3000|2700,1950,1200,450,0|4,3,2,1,1", "library|Library room|library|2026|1000|900,650,400,150,0|4,3,2,1,1",
        };
        var got = b?.Divisions.Select(Sig).ToList() ?? new List<string>();
        Check($"{wantDivisions} divisions at 7.3's numbers ({string.Join("; ", got.Select(g => g.Split('|')[0] + " " + g.Split('|')[4]))})",
            got.Count == wantDivisions && got.SequenceEqual(want) && env.Block.Divisions.Select(Sig).SequenceEqual(want));
        Check($"every pay below its entry, each the economy's 90 / 65 / 40 / 15 / 0 % of it to the nearest 50, halves to even, 1st never above 90% (1st: {string.Join(", ", b?.Divisions.Select(d => $"{d.Id} {d.Pay[0] * 100.0 / d.Entry:0.0}%") ?? Array.Empty<string>())}); "
              + "pay and packs never rise from 1st to 2nd to 3rd-4th, 5 places each (8 seats, 3 rounds)",
            b != null && b.Places == 5 && b.Divisions.All(d => d.Pay.All(x => x < d.Entry) && d.Pay.SequenceEqual(EconomyPay(d.Entry)) && d.Pay.Length == 5 && d.Packs.Length == 5
                && d.Pay[0] >= d.Pay[1] && d.Pay[1] >= d.Pay[2] && d.Packs[0] >= d.Packs[1] && d.Packs[1] >= d.Packs[2]));
        var eras = (b?.Divisions ?? Array.Empty<WeekendDivision>()).Select(d => (d, set: env.Tournament.For(d.Era))).ToList();
        if (print)
            foreach (var (d, set) in eras)
                Console.WriteLine($"    {d.Id,-13} era {d.Era}: {(set == null ? "NO TOURNAMENT PACK" : $"{set.Info.Code} {set.Info.Name} at {set.Price:N0} DP")}");
        Check($"every room's era has a Tournament Pack on the shelf ({eras.Count(x => x.set != null)} of {eras.Count}; {env.Tournament.Sets.Count} sets kept)",
            eras.Count > 0 && eras.All(x => x.set != null));
        // JAK-156 (WEEKEND-OPEN-PAY-SPEC 2.1): each room's finish list is the entry less 50 plus W a Saturday win (the W2 retune), the
        // spec block's the same, and the parser's rules hold with the room's own pay (a played 0-3 nets exactly -50).
        var finishRows = (b?.Divisions ?? Array.Empty<WeekendDivision>()).Select(d =>
        {
            int w = FinishW.GetValueOrDefault(d.Id, -1);
            var want = Enumerable.Range(0, 4).Select(k => d.Entry - 50 + w * k).ToArray();
            var spec = env.Block.Division(d.Id)?.Finish ?? Array.Empty<int>();
            bool ok = w > 0 && d.Finish.SequenceEqual(want) && spec.SequenceEqual(d.Finish) && d.Finish[0] + d.Pay[^1] - d.Entry == -50
                      && d.Finish.Zip(d.Finish.Skip(1), (x, y) => y - x).All(step => step >= 0 && step <= WeekendSchedule.MaxFinishStep);
            return (d, ok, text: $"{d.Id} W {w}: {string.Join("/", d.Finish)}{(ok ? "" : $" (want {string.Join("/", want)})")}");
        }).ToList();
        Check($"every room's finish list is the entry less 50 plus W a Saturday win (W2 retune), the spec block's the same, a played 0-3 nets -50, each step 0-2,000 "
              + $"({string.Join("; ", finishRows.Select(x => x.text))})", finishRows.Count == 8 && finishRows.All(x => x.ok));
    }

    // ---------------- 2. grammar ----------------

    private static void Step2Grammar(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 2. The grammar (spec 7.3, 6.10's reserved values):");
        var t = SpecText;
        var fixtures = new (string name, string text, string want)[]
        {
            ("a pay equal to the entry", t.Replace("pay 250,200,100,50,0", "pay 300,200,100,50,0"), "pay 300 is not below the entry 300"),
            ("seats 10", t.Replace("seats: 8", "seats: 10"), "seats 10 is not 8 or 16"),
            ("drop: yes (reserved)", t.Replace("drop: no", "drop: yes"), "not built yet: drop yes"),
            ("when: any (reserved)", t.Replace("when: weekend", "when: any"), "not built yet: when any"),
            ("field: season (reserved)", t.Replace("field: room", "field: season"), "not built yet: field season"),
            ("register: season (reserved)", t.Replace("register: any", "register: season"), "not built yet: register season"),
            ("byes: (reserved)", t + "byes: 1\n", "not built yet: byes 1"),
            ("pay points (reserved)", t.Replace("pay 250,200,100,50,0", "pay points"), "not built yet: pay points"),
            ("entry stage (reserved)", t.Replace("entry 300 |", "entry stage |"), "not built yet: entry stage"),
            ("a cut of 8 (reserved)", t.Replace("cut: 4 |", "cut: 8 |"), "not built yet: cut 8"),
            ("a list of the wrong length", t.Replace("packs 4,3,2,1,1 | finish 250,", "packs 4,3,2,1 | finish 250,"), "packs has 4 places, not 5"),
            ("2nd paying above 1st", t.Replace("pay 250,200,100,50,0", "pay 200,250,100,50,0"), "pay must not rise"),
            ("0-3 paying above 1-2", t.Replace("pay 250,200,100,50,0", "pay 250,200,100,0,10"), "pay must not rise"),
            ("0-3 giving more packs than 1-2", t.Replace("packs 4,3,2,1,1 | finish 250,", "packs 4,3,2,0,1 | finish 250,"), "packs must not rise"),
            ("semis bo2", t.Replace("semis bo1", "semis bo2"), "is not semis bo1 or bo3"),
            ("cost 5", t.Replace("cost 3 | sat", "cost 5 | sat"), "is not cost 1-4 or cost day"),
            ("an unknown weekday", t.Replace("cost 3 | sat", "cost 3 | saturdy"), "unknown weekday saturdy"),
            ("a name of 25 characters", t.Replace("name: Weekend Cup", "name: " + new string('x', 25)), "characters (1 to 24)"),
            ("first-title tokens 6", t.Replace("tokens 1", "tokens 6"), "first-title: tokens"),
            ("sweep-pack 3", t.Replace("sweep-pack: 1", "sweep-pack: 3"), "sweep-pack 3 is not 0-2"),
            ("no opens: line", t.Replace("opens: Rookie Cup\n", ""), "no opens: line"),
            ("two divisions with one id", t.Replace("division: novice | Novice room", "division: beginner | Novice room"), "a second division with this id"),
            ("a second opens: line", t.Replace("when: weekend", "when: weekend\nopens: Rookie Cup"), "a second opens: line"),
            // JAK-156's finish list (WEEKEND-OPEN-PAY-SPEC 2.1): one fixture a refusal.
            ("a finish list of 3 numbers", t.Replace("finish 250,1150,2050,2950", "finish 250,1150,2050"), "finish has 3 numbers, not 4"),
            ("a finish list of 5 numbers", t.Replace("finish 250,1150,2050,2950", "finish 250,1150,2050,2950,2950"), "finish has 5 numbers, not 4"),
            ("a finish falling with a better record", t.Replace("finish 250,1150,2050,2950", "finish 250,1150,1100,2950"), "finish must not fall"),
            ("a finish step above 2,000", t.Replace("finish 250,1150,2050,2950", "finish 250,1150,3200,3250"), "finish rises 2050 from 1 to 2 wins"),
            ("a played 0-3 not below the entry", t.Replace("finish 250,1150,2050,2950", "finish 300,1150,2050,2950"), "is not below the entry 300"),
            ("a finish above 20,000", t.Replace("finish 2950,3450,3950,4450", "finish 2950,3450,3950,20001"), "finish 20001 is not 0-20000"),
            ("a finish without a list", t.Replace("| finish 250,1150,2050,2950", "| finish"), "finish <list>"),
            ("a 9th part", t.Replace("finish 250,1150,2050,2950", "finish 250,1150,2050,2950 | x"), "[| finish <list>]"),
        };
        var bad = new List<string>();
        foreach (var (name, text, want) in fixtures)
        {
            var w = WeekendSchedule.Parse(text);
            bool ok = w.Blocks.Count == 0 && w.Problems.Count == 1 && w.Problems[0].Contains(want, StringComparison.Ordinal);
            if (!ok) bad.Add($"{name}: blocks {w.Blocks.Count}, {w.Problems.Count} problems ({string.Join(" | ", w.Problems.Take(3))})");
        }
        Check($"{fixtures.Length} broken blocks each turn the block off with exactly their one problem (pay = entry, seats 10, the reserved drop/when/field/register/byes/"
              + $"points/stage/cut 8, a list of 4, 2nd above 1st, 0-3 above 1-2 in pay and in packs, semis bo2, cost 5, a bad weekday, a long name, tokens 6, sweep 3, no opens:, two divisions with one id, "
              + $"a doubled key; the finish list: 3 or 5 numbers, falling, a step above 2,000, a played 0-3 at the entry, above 20,000, no list, a 9th part){(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}", bad.Count == 0);
        {
            // No finish part: the room has no bonus (old mods, other events), and the block stays on.
            var none = WeekendSchedule.Parse(t.Replace(" | finish 250,1150,2050,2950", ""));
            var d0 = none.Blocks.FirstOrDefault()?.Division("beginner");
            var d1 = env.Block.Division("beginner");
            Check($"a division line without its finish part parses clean with no bonus ({none.Problems.Count} problems, finish [{string.Join(",", d0?.Finish ?? Array.Empty<int>())}], "
                  + $"FinishFor at 3 wins {(d0 == null ? -1 : WeekendCup.FinishFor(d0, 3))}); with it, FinishFor reads the list ({(d1 == null ? -1 : WeekendCup.FinishFor(d1, 3))}) and is 0 out of range",
                none.Problems.Count == 0 && d0 != null && d0.Finish.Length == 0 && WeekendCup.FinishFor(d0, 3) == 0 && d1 != null && WeekendCup.FinishFor(d1, 3) == 2950
                && WeekendCup.FinishFor(d1, 0) == 250 && WeekendCup.FinishFor(d1, 4) == 0 && WeekendCup.FinishFor(d1, -1) == 0);
        }
        {
            var w = WeekendSchedule.Parse(t.Replace("rounds: 3 | cost 3 | sat", "rounds: 4 | cost 3 | sat"));
            var two = WeekendSchedule.Parse(t + "\n" + t.Replace("name: Weekend Cup", "name: Second Cup"));
            Check($"more rounds than log2(seats) turns the block off ({w.Blocks.Count} blocks; {string.Join(" | ", w.Problems.Take(2))}); a second block with one id is off "
                  + $"and the first stays on ({two.Blocks.Count} block, {two.Problems.Count} problem: {string.Join(" | ", two.Problems)})",
                w.Blocks.Count == 0 && w.Problems.Any(x => x.Contains("more than log2")) && two.Blocks.Count == 1 && two.Blocks[0].Name == "Weekend Cup"
                && two.Problems.Count == 1 && two.Problems[0].Contains("a second block with this id"));
        }
        {
            var checks = new (string name, string text, string want)[]
            {
                ("opens: a circuit that isn't there", t.Replace("opens: Rookie Cup", "opens: Rookie Cupp"), "opens: no circuit Rookie Cupp"),
                ("a source that is no band", t.Replace("| Beginner | 2005", "| Beginnerz | 2005"), "no band Beginnerz"),
            };
            var missed = new List<string>();
            foreach (var (name, text, want) in checks)
            {
                var w = WeekendSchedule.Parse(text);
                var c = w.Check(env.Circuits, env.Library, env.Tournament);
                if (!(w.Problems.Count == 0 && w.Blocks.Count == 1 && c.Count == 1 && c[0].Contains(want, StringComparison.Ordinal)))
                    missed.Add($"{name}: parse {w.Problems.Count}, Check {c.Count} ({string.Join(" | ", c)})");
            }
            // TournamentShelf.For never returns null while one set is kept (the earliest stands in): an era with no pack is only an empty shelf's.
            var emptyShelf = new TournamentShelf(new PrintingIndex(), env.Cards, env.Base.TournamentPrice);
            var noPack = WeekendSchedule.Parse(t).Check(env.Circuits, env.Library, emptyShelf);
            var noShelf = WeekendSchedule.Parse(t).Check(env.Circuits, env.Library, null);
            Check($"Check finds what parsing can't, one problem each: a missing opens: circuit, a source that is no band; with an empty Tournament Pack shelf every room's era "
                  + $"({noPack.Count} of 8: {noPack.FirstOrDefault()}); without the card data it doesn't look ({noShelf.Count}){(missed.Count > 0 ? ": " + string.Join("; ", missed) : "")}",
                missed.Count == 0 && noShelf.Count == 0 && noPack.Count == 8 && noPack.All(x => x.Contains("no Tournament Pack for")));
        }
        {
            var noted = WeekendSchedule.Parse(t + "colour: red\n");
            var none = WeekendSchedule.Load(Path.Combine(env.Scratch, "no-such-folder"));
            WeekendSchedule? garbage = null;
            string threw = "";
            try { garbage = WeekendSchedule.Parse("\0\0weekend:\n:::|||\nseats: x\ndivision: | | | | | |\n" + new string('|', 5000)); }
            catch (Exception ex) { threw = ex.GetType().Name; }
            int wantNotes = Br("grammar") ? 0 : 1;
            Check($"an unknown key is {wantNotes} note, not a problem ({noted.Notes.Count} notes: {string.Join(" | ", noted.Notes)}; {noted.Problems.Count} problems; the block stays on); "
                  + $"a missing file is no event and no problem ({none.Blocks.Count}, {none.Problems.Count}); garbage never throws ({(threw.Length > 0 ? "threw " + threw : $"{garbage?.Problems.Count} problems, {garbage?.Blocks.Count} blocks")})",
                noted.Notes.Count == wantNotes && noted.Problems.Count == 0 && noted.Blocks.Count == 1 && none.Blocks.Count == 0 && none.Problems.Count == 0
                && threw.Length == 0 && garbage != null && garbage.Blocks.Count == 0 && garbage.Problems.Count > 0);
        }
        {
            // Trap 2: a broken weekend.txt never turns the calendar off; its events merge only from a clean block.
            var brokenW = WeekendSchedule.Parse(t.Replace("seats: 8", "seats: 10"));
            var merged = env.Base.WithOverlays(env.Daytime, brokenW.CalendarEvents());
            var good = env.Schedule;
            var ev = good.EventFor(env.Block.RoundsEventId);
            Check($"a broken weekend.txt leaves the calendar running with its own events ({merged.Events.Count} = {env.Base.WithOverlays(env.Daytime, null).Events.Count}; none of the cup's); "
                  + $"a clean one adds two ({good.Events.Count})",
                !merged.IsEmpty && merged.Problems.Count == 0 && merged.Events.Count == env.Base.WithOverlays(env.Daytime, null).Events.Count
                && merged.EventFor(env.Block.RoundsEventId) == null && good.Events.Count == merged.Events.Count + 2 && ev != null);
        }
    }

    // ---------------- 3. swiss ----------------

    /// <summary>The seeds of step 3's tournaments (the probe's: i x 2654435761 + 17).</summary>
    internal static uint SwissSeed(int i) => (uint)i * 2654435761u + 17;

    /// <summary>Each seat's rating in a seeded tournament (1,200 to 1,999).</summary>
    internal static double[] Elos(uint seed, int seats) => Enumerable.Range(0, seats).Select(s => 1200 + (double)(Hash.Mix(seed, 0xE10u, (uint)s) % 800)).ToArray();

    internal static Func<int, int, double> OddsMode(string mode, double[] elo) => mode switch
    {
        "fair" => (a, b) => 0.5,
        "chalk" => (a, b) => elo[a] > elo[b] || (elo[a] == elo[b] && a < b) ? 1.0 : 0.0,
        _ => (a, b) => Brackets.Odds(elo[a], elo[b]),
    };

    /// <summary>"1/3/3/1": how many seats end at each record, most wins first.</summary>
    internal static string Records(Swiss s) =>
        string.Join("/", Enumerable.Range(0, s.Rounds + 1).Reverse().Select(w => Enumerable.Range(0, s.Seats).Count(x => s.WinsOf(x) == w)));

    private static string Tables(Swiss s) => string.Join(";", s.Tables.Select(t => $"{t.Round}.{t.Table}:{t.A}-{t.B}>{t.Winner}"));

    /// <summary>
    /// One whole tournament: each round paired, your table (seat 0, when <paramref name="pattern"/> &gt;= 0) decided by the pattern's bit
    /// (bit r set: you win round r), the rest coined. Returns per round the float cost (record difference summed over its tables) and
    /// whether the round was whole and rematch-free.
    /// </summary>
    internal static (Swiss s, List<int> floats, int rematches, int unpaired) Tournament(int seats, int rounds, uint seed, Func<int, int, double> odds, int pattern)
    {
        var s = new Swiss(seats, rounds, seed);
        if (pattern >= 0) s.YouSeat = 0;
        var floats = new List<int>();
        int rematches = 0, unpaired = 0;
        for (int r = 0; r < rounds; r++)
        {
            var wins = Enumerable.Range(0, seats).Select(s.WinsOf).ToArray();
            var met = new HashSet<(int, int)>(s.Tables.Select(t => (Math.Min(t.A, t.B), Math.Max(t.A, t.B))));
            var tables = s.Pair(r);
            if (tables.Count != seats / 2 || tables.SelectMany(t => new[] { t.A, t.B }).Distinct().Count() != seats) unpaired++;
            foreach (var t in tables) if (met.Contains((Math.Min(t.A, t.B), Math.Max(t.A, t.B)))) rematches++;
            floats.Add(tables.Sum(t => Math.Abs(wins[t.A] - wins[t.B])));
            if (pattern >= 0 && s.TableOf(r, 0) is SwissTable mine) s.Decide(mine, ((pattern >> r) & 1) == 1 ? 0 : mine.Other(0), played: true);
            s.CoinRound(r, odds);
        }
        return (s, floats, rematches, unpaired);
    }

    /// <summary>
    /// The spec's first walk (6.4 as written before the build): wins high first, the seeded order inside a group; each unpaired seat takes
    /// the first later unpaired seat it hasn't met; none: back up depth-first to the latest choice with another option. Fair coins as the
    /// engine's (Coin(Hash.Mix(seed, 0xC014, round), table) &lt; 0.5). Kept only to prove the engine isn't it: it breaks 1/3/3/1.
    /// </summary>
    internal static string PlainWalkRecords(int seats, int rounds, uint seed)
    {
        var tables = new List<(int a, int b)>();
        var wins = new int[seats];
        bool Met(int a, int b) => tables.Any(t => (t.a == a && t.b == b) || (t.a == b && t.b == a));
        for (int r = 0; r < rounds; r++)
        {
            var order = r == 0
                ? Enumerable.Range(0, seats).OrderBy(x => Hash.Mix(seed, Swiss.PairSalt, (uint)x)).ThenBy(x => x).ToList()
                : Enumerable.Range(0, seats).OrderByDescending(x => wins[x]).ThenBy(x => Hash.Mix(seed, Swiss.PairSalt + (uint)r, (uint)x)).ThenBy(x => x).ToList();
            var used = new bool[seats];
            var pairs = new List<(int a, int b)>();
            bool Walk()
            {
                int i = order.FindIndex(x => !used[x]);
                if (i < 0) return true;
                int a = order[i];
                used[a] = true;
                for (int j = i + 1; j < order.Count; j++)
                {
                    int b = order[j];
                    if (used[b] || Met(a, b)) continue;
                    used[b] = true;
                    pairs.Add((a, b));
                    if (Walk()) return true;
                    pairs.RemoveAt(pairs.Count - 1);
                    used[b] = false;
                }
                used[a] = false;
                return false;
            }
            if (!Walk()) return "unpaired";
            uint coinSeed = Hash.Mix(seed, Swiss.CoinSalt, (uint)r);
            for (int k = 0; k < pairs.Count; k++)
            {
                var (a, b) = pairs[k];
                wins[Brackets.Coin(coinSeed, k) < 0.5 ? a : b]++;
            }
            tables.AddRange(pairs);
        }
        return string.Join("/", Enumerable.Range(0, rounds + 1).Reverse().Select(w => wins.Count(x => x == w)));
    }

    /// <summary>The least float cost of a perfect pairing without a rematch (exhaustive, by bitmask), or -1 when none exists.</summary>
    internal static int MinFloats(int[] wins, Func<int, int, bool> met)
    {
        int n = wins.Length, full = (1 << n) - 1;
        var memo = new int[1 << n];
        Array.Fill(memo, int.MinValue);
        int Best(int mask)
        {
            if (mask == full) return 0;
            if (memo[mask] != int.MinValue) return memo[mask];
            int a = 0;
            while (((mask >> a) & 1) == 1) a++;
            int best = -1;
            for (int b = a + 1; b < n; b++)
            {
                if (((mask >> b) & 1) == 1 || met(a, b)) continue;
                int rest = Best(mask | (1 << a) | (1 << b));
                if (rest < 0) continue;
                int cost = rest + Math.Abs(wins[a] - wins[b]);
                if (best < 0 || cost < best) best = cost;
            }
            return memo[mask] = best;
        }
        return Best(0);
    }

    private static void Step3Swiss(Action<string, bool> Check, Func<string, bool> Br)
    {
        Console.WriteLine("\n 3. Rounds by record (spec 6.4): 10,000 seeded tournaments a size and odds mode, your seat at each of the win/loss patterns:");
        const int Runs = 10_000;
        string want1331 = Br("swiss") ? "1/3/3/0" : "1/3/3/1";
        foreach (var (seats, rounds) in new[] { (8, 3), (16, 4) })
        {
            int patterns = 1 << rounds;
            int rematches = 0, unpaired = 0, thrown = 0, nondet = 0, bad1331 = 0, cutBad = 0, inBad = 0, floatBad = 0, runs = 0;
            var hist = new Dictionary<string, int>();
            var patternRuns = new int[patterns + 1];
            var throwSeeds = new List<uint>();
            var cutNotes = new List<string>();
            foreach (var mode in new[] { "elo", "fair", "chalk" })
            {
                for (int i = 0; i < Runs; i++)
                {
                    uint seed = SwissSeed(i);
                    var elo = Elos(seed, seats);
                    var odds = OddsMode(mode, elo);
                    int pattern = i % (patterns + 1) == patterns ? -1 : i % (patterns + 1);
                    (Swiss s, List<int> floats, int rm, int up) run;
                    try { run = Tournament(seats, rounds, seed, odds, pattern); }
                    catch (InvalidOperationException) { thrown++; if (throwSeeds.Count < 5) throwSeeds.Add(seed); continue; }
                    runs++;
                    patternRuns[pattern < 0 ? patterns : pattern]++;
                    rematches += run.rm;
                    unpaired += run.up;
                    var s = run.s;
                    var rec = Records(s);
                    hist[rec] = hist.GetValueOrDefault(rec) + 1;
                    if (seats == 8)
                    {
                        if (rec != want1331) bad1331++;
                        if (run.floats.Any(f => f != 0)) floatBad++;
                        var cut = s.Cut(4);
                        bool cutOk = cut.Count == 4 && cut.Distinct().Count() == 4 && cut.All(x => s.WinsOf(x) >= 2);
                        bool allIn = Enumerable.Range(0, seats).Where(x => s.WinsOf(x) >= 2).All(cut.Contains);
                        if (!cutOk) { cutBad++; if (cutNotes.Count < 3) cutNotes.Add($"seed {seed} {mode}: cut {string.Join(",", cut.Select(x => $"{x}:{s.WinsOf(x)}"))}"); }
                        if (!allIn) inBad++;
                        if (pattern >= 0 && Enumerable.Range(0, rounds).Count(r => ((pattern >> r) & 1) == 1) >= 2 && !cut.Contains(0)) inBad++;
                    }
                    if (i < 300)
                    {
                        var again = Tournament(seats, rounds, seed, odds, pattern).s;
                        if (Tables(again) != Tables(s) || string.Join(",", again.Standings().Select(z => z.Seat)) != string.Join(",", s.Standings().Select(z => z.Seat))) nondet++;
                    }
                }
            }
            Console.WriteLine($"    {seats}/{rounds}: {runs:N0} tournaments (elo, fair coins, favourites always win; your seat at each of {patterns} patterns and absent: "
                              + $"{string.Join(" ", patternRuns)}); records {string.Join("  ", hist.OrderByDescending(h => h.Value).Take(4).Select(h => $"{h.Key} x{h.Value:N0}"))}");
            Check($"{seats} seats, {rounds} rounds: always paired ({unpaired} rounds not whole), never a rematch ({rematches}), never thrown ({thrown}{(throwSeeds.Count > 0 ? ": seeds " + string.Join(",", throwSeeds) : "")}) "
                  + $"over {runs:N0} tournaments in three odds modes and every pattern of your results",
                runs == 3 * Runs && unpaired == 0 && rematches == 0 && thrown == 0 && patternRuns.All(x => x > 0));
            Check($"{seats} seats, {rounds} rounds: the same seed gives the same tables, results and standings (900 replayed: {nondet} differ)", nondet == 0);
            if (seats == 8)
            {
                Check($"8 seats, 3 rounds always end {want1331} by record ({bad1331} of {runs:N0} don't), every round paired inside its record groups (no float: {floatBad} with one)",
                    bad1331 == 0 && floatBad == 0);
                Check($"8 seats, 3 rounds: the cut holds exactly four players, every one 2-1 or better ({cutBad} don't{(cutNotes.Count > 0 ? ": " + string.Join("; ", cutNotes) : "")}), "
                      + $"and a player who wins 2 of 3 is always in it, whatever the tiebreaks, your seat included ({inBad} left out)",
                    cutBad == 0 && inBad == 0);
            }
        }
        // The plain walk (no float budget) breaks 1/3/3/1: the engine must not be it. Seeds where the plain walk goes wrong, then the engine on them.
        {
            var plainBad = new List<uint>();
            for (int i = 0; i < Runs && plainBad.Count < 400; i++)
            {
                uint seed = SwissSeed(i);
                if (PlainWalkRecords(8, 3, seed) != "1/3/3/1") plainBad.Add(seed);
            }
            int scanned = Math.Min(Runs, plainBad.Count < 400 ? Runs : Array.IndexOf(Enumerable.Range(0, Runs).Select(SwissSeed).ToArray(), plainBad[^1]) + 1);
            var fair = OddsMode("fair", new double[8]);
            int engineBad = 0, sameTables = 0;
            foreach (var seed in plainBad)
            {
                var s = Tournament(8, 3, seed, fair, -1).s;
                if (Records(s) != "1/3/3/1") engineBad++;
            }
            Console.WriteLine($"    the plain walk (first later unpaired seat, backtracking with no float budget) breaks 1/3/3/1 on {plainBad.Count} of the first {scanned:N0} seeds "
                              + $"({plainBad.Count * 100.0 / Math.Max(1, scanned):0.0}%): {string.Join(",", plainBad.Take(6))}...");
            Check($"a regression to the plain walk is caught: on the {plainBad.Count} seeds where it breaks 1/3/3/1 (fair coins), the engine ends 1/3/3/1 on all ({engineBad} don't)",
                plainBad.Count >= 20 && engineBad == 0 && sameTables == 0);
        }
        // 16 seats, 4 rounds: the float cost of every round is the least any pairing without a rematch can have (exhaustive, a sample).
        {
            int rounds16 = 0, notMin = 0;
            var notes = new List<string>();
            foreach (var mode in new[] { "elo", "fair", "chalk" })
                for (int i = 0; i < 120; i++)
                {
                    uint seed = SwissSeed(i * 37 + 5);
                    var elo = Elos(seed, 16);
                    var odds = OddsMode(mode, elo);
                    var s = new Swiss(16, 4, seed);
                    for (int r = 0; r < 4; r++)
                    {
                        var wins = Enumerable.Range(0, 16).Select(s.WinsOf).ToArray();
                        var best = MinFloats(wins, s.Met);
                        var tables = s.Pair(r);
                        int cost = tables.Sum(t => Math.Abs(wins[t.A] - wins[t.B]));
                        rounds16++;
                        if (cost != best) { notMin++; if (notes.Count < 3) notes.Add($"seed {seed} {mode} round {r + 1}: {cost} (least {best})"); }
                        s.CoinRound(r, odds);
                    }
                }
            Check($"16 seats, 4 rounds: every round's floats (record differences across its tables) are the least a pairing without a rematch can have "
                  + $"({rounds16} rounds of 360 tournaments checked exhaustively; {notMin} not least{(notes.Count > 0 ? ": " + string.Join("; ", notes) : "")})", notMin == 0 && rounds16 == 1440);
        }
    }

    // ---------------- 4. standings ----------------

    /// <summary>A Swiss read from hand-written table lines ("round table a b winner played"), as a save's are.</summary>
    internal static Swiss Fixture(int seats, int rounds, uint seed, params string[] lines)
    {
        var s = new Swiss(seats, rounds, seed);
        foreach (var l in lines)
            if (!s.ReadLine(l.Split(' ', StringSplitOptions.RemoveEmptyEntries))) throw new InvalidOperationException("fixture line refused: " + l);
        return s;
    }

    /// <summary>The spec's standings (6.4), written apart from the engine: wins; OMW (each opponent's share at least 1/3); OOMW; head-to-head
    /// between exactly two still tied who met; the seeded coin Hash.Mix(seed, 0x7B1E, seat), lower first.</summary>
    internal static List<int> RefStandings(Swiss s)
    {
        int n = s.Seats;
        var decided = s.Tables.Where(t => t.Winner >= 0).ToList();
        int W(int x) => decided.Count(t => t.Winner == x);
        int L(int x) => decided.Count(t => (t.A == x || t.B == x) && t.Winner != x);
        double Share(int x) => W(x) + L(x) == 0 ? 0 : (double)W(x) / (W(x) + L(x));
        List<int> Opp(int x) => decided.Where(t => t.A == x || t.B == x).Select(t => t.A == x ? t.B : t.A).ToList();
        var omw = Enumerable.Range(0, n).Select(x => Opp(x).Count == 0 ? 0 : Opp(x).Average(o => Math.Max(1.0 / 3, Share(o)))).ToArray();
        var oomw = Enumerable.Range(0, n).Select(x => Opp(x).Count == 0 ? 0 : Opp(x).Average(o => omw[o])).ToArray();
        long Q(double v) => (long)Math.Round(v * 1e9);
        var ranked = new List<int>();
        foreach (var g in Enumerable.Range(0, n).GroupBy(x => (W(x), Q(omw[x]), Q(oomw[x]))).OrderByDescending(g => g.Key.Item1).ThenByDescending(g => g.Key.Item2).ThenByDescending(g => g.Key.Item3))
        {
            var tied = g.OrderBy(x => Hash.Mix(s.Seed, Swiss.TieSalt, (uint)x)).ThenBy(x => x).ToList();
            if (tied.Count == 2)
            {
                var met = decided.FirstOrDefault(t => (t.A == tied[0] && t.B == tied[1]) || (t.A == tied[1] && t.B == tied[0]));
                if (met != null && met.Winner == tied[1]) tied.Reverse();
            }
            ranked.AddRange(tied);
        }
        return ranked;
    }

    /// <summary>Which rule ordered seat <paramref name="a"/> above <paramref name="b"/> (adjacent in the standings): wins, omw, oomw, h2h or coin.</summary>
    private static string Rule(Swiss s, IReadOnlyList<SwissStanding> st, int ia)
    {
        var a = st[ia];
        var b = st[ia + 1];
        long Q(double v) => (long)Math.Round(v * 1e9);
        if (a.Wins != b.Wins) return "wins";
        if (Q(a.Omw) != Q(b.Omw)) return "omw";
        if (Q(a.Oomw) != Q(b.Oomw)) return "oomw";
        int group = st.Count(x => x.Wins == a.Wins && Q(x.Omw) == Q(a.Omw) && Q(x.Oomw) == Q(a.Oomw));
        return group == 2 && s.Met(a.Seat, b.Seat) ? "h2h" : "coin";
    }

    private static bool CoinFirst(Swiss s, int a, int b)
    {
        uint ca = Hash.Mix(s.Seed, Swiss.TieSalt, (uint)a), cb = Hash.Mix(s.Seed, Swiss.TieSalt, (uint)b);
        return ca != cb ? ca < cb : a < b;
    }

    private static void Step4Standings(Action<string, bool> Check, Func<string, bool> Br)
    {
        Console.WriteLine("\n 4. Standings and tiebreaks (spec 6.4: wins, OMW with a 1/3 floor, OOMW, head-to-head between exactly two who met, the seeded coin):");
        // (a) The OMW floor, by hand: 6 seats, 2 rounds. Seats 0 and 1 end 1-1. Seat 0 met seat 2 (0-2) and seat 3 (2-0): OMW (1/3 + 1)/2 = 2/3
        // (without the floor (0 + 1)/2 = 1/2). Seat 1 met seats 5 and 4 (1-1 each): OMW 1/2. The coin is picked to favour seat 1.
        {
            uint seed = 1;
            while (!CoinFirst(new Swiss(6, 2, seed), 1, 0)) seed++;
            var s = Fixture(6, 2, seed, "0 0 0 2 0 1", "0 1 3 4 3 1", "0 2 1 5 1 1", "1 0 3 0 3 1", "1 1 1 4 4 1", "1 2 2 5 5 1");
            var st = s.Standings();
            var s0 = st.First(x => x.Seat == 0);
            var s1 = st.First(x => x.Seat == 1);
            int i0 = st.ToList().IndexOf(s0), i1 = st.ToList().IndexOf(s1);
            Check($"the OMW floor (6 seats by hand, seed {seed}, the coin favouring seat 1): seat 0's opponents 0-2 and 2-0 count 1/3 and 1 (OMW {s0.Omw:0.0000}, want 0.6667, "
                  + $"not 0.5000), seat 1's two 1-1s (OMW {s1.Omw:0.0000}); seat 0 ranks above seat 1 ({i0 + 1} and {i1 + 1}); both 1-1",
                Math.Abs(s0.Omw - 2.0 / 3) < 1e-12 && Math.Abs(s1.Omw - 0.5) < 1e-12 && i0 < i1 && s0.Wins == 1 && s1.Wins == 1 && s0.Losses == 1);
        }
        // (b) The coin, by hand: 4 seats, 1 round: both winners tie on wins, OMW (1/3 floor) and OOMW and never met: the coin orders them.
        // And 4 seats, 2 rounds: 0 beats 1 and 2, 2 beats 3, 1 beats 3: seats 1 and 2 tie on all three and never met.
        {
            var bad = new List<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                var one = Fixture(4, 1, seed, "0 0 0 1 0 1", "0 1 2 3 2 1");
                var st = one.Standings().Select(x => x.Seat).ToList();
                bool top = CoinFirst(one, 0, 2) ? st.Take(2).SequenceEqual(new[] { 0, 2 }) : st.Take(2).SequenceEqual(new[] { 2, 0 });
                bool bottom = CoinFirst(one, 1, 3) ? st.Skip(2).SequenceEqual(new[] { 1, 3 }) : st.Skip(2).SequenceEqual(new[] { 3, 1 });
                var two = Fixture(4, 2, seed, "0 0 0 1 0 1", "0 1 2 3 2 1", "1 0 0 2 0 1", "1 1 1 3 1 1");
                var st2 = two.Standings().Select(x => x.Seat).ToList();
                bool mid = st2[0] == 0 && st2[3] == 3 && (CoinFirst(two, 1, 2) ? st2[1] == 1 : st2[1] == 2);
                if (!top || !bottom || !mid) bad.Add($"seed {seed}: {string.Join(",", st)} / {string.Join(",", st2)}");
            }
            Check($"the coin (by hand, 40 seeds): two 1-0s, two 0-1s and two 1-1s who tie on wins, OMW and OOMW and never met are ordered by Hash.Mix(seed, 0x7B1E, seat), "
                  + $"lower first{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(4)) : "")}", bad.Count == 0);
        }
        // (c) Each rule in its turn, on tournaments found by a seeded search (fair coins, 8/3), pinned as table lines and read back as a
        // fixture: OMW over the coin and over OOMW; OOMW over the coin; head-to-head between exactly two over the coin; three or more tied
        // with a meeting among them: the coin only (head-to-head ignored).
        {
            var wanted = new (string rule, string what)[]
            {
                ("omw-coin", "OMW decides two tied on wins whom the coin would order the other way"),
                ("omw-oomw", "OMW decides two whom OOMW would order the other way"),
                ("oomw-coin", "OOMW decides two tied on wins and OMW whom the coin would order the other way"),
                ("h2h-coin", "head-to-head decides exactly two tied on all three who met, the coin favouring the loser"),
                ("coin-3met", "three or more tied with a meeting among them: the coin alone (the loser of their table may rank first)"),
                ("coin-2apart", "exactly two tied who never met: the coin"),
            };
            var found = new Dictionary<string, (uint seed, string[] lines, int a, int b)>();
            var fair = OddsMode("fair", new double[8]);
            for (int i = 0; i < 20000 && found.Count < wanted.Length; i++)
            {
                uint seed = SwissSeed(i + 50_000);
                var s = Tournament(8, 3, seed, fair, -1).s;
                var st = s.Standings();
                long Q(double v) => (long)Math.Round(v * 1e9);
                for (int k = 0; k + 1 < st.Count; k++)
                {
                    var (a, b) = (st[k], st[k + 1]);
                    string rule = Rule(s, st, k);
                    string? key = null;
                    if (rule == "omw" && !CoinFirst(s, a.Seat, b.Seat)) key = "omw-coin";
                    if (rule == "omw" && Q(a.Oomw) < Q(b.Oomw)) key = "omw-oomw";
                    if (rule == "oomw" && !CoinFirst(s, a.Seat, b.Seat)) key = "oomw-coin";
                    if (rule == "h2h" && !CoinFirst(s, a.Seat, b.Seat)) key = "h2h-coin";
                    if (rule == "coin")
                    {
                        var group = st.Where(x => x.Wins == a.Wins && Q(x.Omw) == Q(a.Omw) && Q(x.Oomw) == Q(a.Oomw)).Select(x => x.Seat).ToList();
                        var t = s.Tables.FirstOrDefault(x => x.Has(a.Seat) && x.Has(b.Seat));
                        if (group.Count >= 3 && t != null && t.Winner == b.Seat) key = "coin-3met";
                        if (group.Count == 2 && t == null) key = "coin-2apart";
                    }
                    if (key != null && !found.ContainsKey(key))
                    {
                        var sb = new System.Text.StringBuilder();
                        s.Write(sb, "t");
                        found[key] = (seed, sb.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Substring(2).Trim()).ToArray(), a.Seat, b.Seat);
                    }
                }
            }
            var bad = new List<string>();
            foreach (var (rule, what) in wanted)
            {
                if (!found.TryGetValue(rule, out var f)) { bad.Add($"{rule}: no tournament found"); continue; }
                var fx = Fixture(8, 3, f.seed, f.lines);
                var order = fx.Standings().Select(x => x.Seat).ToList();
                if (order.IndexOf(f.a) + 1 != order.IndexOf(f.b)) bad.Add($"{rule}: seat {f.a} not just above seat {f.b} ({string.Join(",", order)})");
                Console.WriteLine($"    {what}: seed {f.seed}, seat {f.a} above {f.b}; tables {string.Join(" / ", f.lines)}");
            }
            Check($"each tiebreak in its order, on six pinned fixtures (OMW over the coin and over OOMW, OOMW over the coin, head-to-head over the coin, the coin among three with "
                  + $"a meeting, the coin between two who never met){(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}", bad.Count == 0 && found.Count == wanted.Length);
        }
        // (d) The engine agrees with the spec's standings written apart (RefStandings) on 3,000 tournaments of each size, every pattern.
        {
            int n = 0, differ = 0;
            var notes = new List<string>();
            foreach (var (seats, rounds) in new[] { (8, 3), (16, 4) })
                foreach (var mode in new[] { "elo", "fair", "chalk" })
                    for (int i = 0; i < 1000; i++)
                    {
                        uint seed = SwissSeed(i + 90_000);
                        var s = Tournament(seats, rounds, seed, OddsMode(mode, Elos(seed, seats)), i % ((1 << rounds) + 1) - 1).s;
                        n++;
                        var got = s.Standings().Select(x => x.Seat).ToList();
                        var want = RefStandings(s);
                        if (!got.SequenceEqual(want)) { differ++; if (notes.Count < 2) notes.Add($"{seats}/{rounds} seed {seed}: {string.Join(",", got)} vs {string.Join(",", want)}"); }
                    }
            int wantDiffer = Br("standings") ? 1 : 0;
            Check($"the engine's standings equal the spec's written apart on {n:N0} tournaments (8/3 and 16/4, three odds modes, your patterns): {differ} differ (want {wantDiffer})"
                  + (notes.Count > 0 ? ": " + string.Join("; ", notes) : ""), differ == wantDiffer);
        }
        // (e) Partial standings (mid-tournament) and a seat with no decided table: no throw, OMW 0; Cut never more than the seats.
        {
            var s = new Swiss(8, 3, 77);
            var empty = s.Standings();
            s.Pair(0);
            s.Decide(s.Tables[0], s.Tables[0].A, true);
            var part = s.Standings();
            var cut = s.Cut(99);
            Check($"standings before any result ({empty.Count} lines, all 0-0, OMW 0) and mid-round ({part.Count(x => x.Wins + x.Losses == 0)} seats undecided at OMW 0); Cut(99) gives {cut.Count}",
                empty.Count == 8 && empty.All(x => x.Wins == 0 && x.Losses == 0 && x.Omw == 0) && part.Count(x => x.Wins + x.Losses == 0) == 6
                && part.Where(x => x.Wins + x.Losses == 0).All(x => x.Omw == 0) && part[0].Seat == s.Tables[0].A && cut.Count == 8);
        }
    }

    // ---------------- 5. cut ----------------

    private static void Step5Cut(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 5. Sunday's top four (spec 6.5):");
        var want4 = Br("cut") ? new[] { 1, 4, 3, 2 } : new[] { 1, 4, 2, 3 };
        Check($"Brackets.OrderFor(4) = {string.Join(",", Brackets.OrderFor(4))} (seeds 1v4, 2v3); 8 and 16 unchanged ({string.Join(",", Brackets.OrderFor(8))}; 16: {Brackets.OrderFor(16).Length} seeds)",
            Brackets.OrderFor(4).SequenceEqual(want4) && Brackets.OrderFor(8).SequenceEqual(Brackets.Order) && Brackets.OrderFor(16).SequenceEqual(Brackets.Order16));
        {
            var rig = new Rig(env, env.Save());
            var e = rig.Enter("novice")!;
            rig.Play("WWLU");
            var cut = e.Cut!;
            var st = e.Rounds.Cut(4);
            bool seeded = cut.Size == 4 && cut.Slots[0] == e.Seats[st[0]] && cut.Slots[1] == e.Seats[st[3]] && cut.Slots[2] == e.Seats[st[1]] && cut.Slots[3] == e.Seats[st[2]];
            bool records = st.Select(x => e.Rounds.WinsOf(x)).OrderByDescending(x => x).SequenceEqual(new[] { 3, 2, 2, 2 });
            int yourMatch = cut.YourMatch();
            int other = yourMatch == 0 ? 1 : 0;
            bool otherOpen = cut.Winners[other] < 0;
            var semi = rig.Duel(0);
            bool coined = cut.Winners[other] >= 0 && cut.YourMatch() == cut.Final;
            var g1 = rig.Duel(0);
            bool oneGame = g1 != null && g1.NextGame && g1.Game == 1 && !cut.Done && !g1.Title;
            var g2 = rig.Duel(1);
            var g3 = rig.Duel(0);
            Check($"the cut (2-1, Novice): slots seeds 1v4 and 2v3 by the standings ({seeded}; records 3-0 and three 2-1s: {records}); FinalBestOf {cut.FinalBestOf}; its coins from "
                  + $"Hash.Mix(seed, 0xC07) ({cut.Seed == Hash.Mix(e.Seed, WeekendCup.CutSalt)}); the other semi waits for yours ({otherOpen}), yours decided coins it ({coined}); "
                  + $"the final is best of three (game 1: next game {g1?.NextGame}, game {g1?.Game}; 1-1 after game 2: {g2?.NextGame}; game 3 won: title {g3?.Title})",
                seeded && records && cut.FinalBestOf == 3 && cut.Seed == Hash.Mix(e.Seed, WeekendCup.CutSalt) && otherOpen && semi != null && !semi.Out && coined && oneGame
                && g2 != null && g2.NextGame && g2.Game == 2 && g3 != null && g3.Title && g3.Placement == 0 && cut.Done && cut.Champion == cut.YourSlot);
        }
        {
            // A semi lost: out at 3rd-4th; the cut's final coined to its end and the board written at once.
            var rig = new Rig(env, env.Save(salt: 0x51));
            var e = rig.Enter("beginner")!;
            rig.Play("WWWU");
            var r = rig.Duel(1);
            var board = rig.BoardOf(e.Week, "beginner");
            Check($"a semi lost: out at 3rd-4th (placement {r?.Placement}, out {r?.Out}); the other semi and the final coined ({e.Cut?.Done}); Gus's board written at once ({board?.placement}, won by {board?.champion})",
                r != null && r.Out && r.Placement == 2 && e.Cut!.Done && board?.placement == 2 && board?.champion != BracketEntrant.YouId);
        }
        {
            // Semis best of three (a 16-seat fixture block, 4 rounds): a semi takes two games; 3-1 players beyond the top four are out.
            var big = WeekendSchedule.Parse(Big16Text);
            var block = big.Blocks.FirstOrDefault();
            if (block == null) { Check($"the 16-seat fixture parses ({string.Join(" | ", big.Problems)})", false); return; }
            var rig = new Rig(env, env.Save(salt: 0x16), block);
            var e = rig.Enter("wide");
            var log = new List<string>();
            if (e != null) rig.Play("WWWW");
            var cut = e?.Cut;
            WeekendResult? s1 = null, s2 = null;
            if (cut != null && rig.Cal.Weekday == Saturday) rig.Play("U");
            if (cut != null) { s1 = rig.Duel(0); s2 = rig.Duel(0); }
            Check($"16 seats, 4 rounds, semis best of three (a fixture block: {block.Places} places, top below the cut {block.TopBelowCut}): 15 CPUs seated ({e?.Seats.Length - 1}), "
                  + $"4-0 into the cut; semi game 1 won: next game ({s1?.NextGame}, game {s1?.Game}), game 2 won: through ({s2 != null && !s2.NextGame && cut!.YourMatch() == cut.Final})",
                e != null && e.Seats.Length == 16 && e.Rounds.Rounds == 4 && cut != null && cut.YourSlot >= 0 && s1 != null && s1.NextGame && s1.Game == 1
                && s2 != null && !s2.NextGame && cut.YourMatch() == cut.Final && block.Places == 7 && block.TopBelowCut == 3);
        }
    }

    // ---------------- 6. rooms ----------------

    private static void Step6Rooms(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 6. The rooms (spec 6.3):");
        // The own pool of a band, as 6.3 defines it, read from the data here (not the engine's code): rated (character, deck) pairs, each once.
        List<(string ch, string deck, double elo)> PoolOf(string band) => env.Circuits.All.Where(c => c.Band == band).SelectMany(c => c.Matches)
            .Where(m => m.Deck.Length > 0 && env.Ratings.ContainsKey(m.Deck)).Select(m => (m.Character.Id, m.Deck, env.Ratings[m.Deck])).Distinct().ToList();
        {
            var p = env.Save(clearUpTo: 1, library: false);
            var rig = new Rig(env, p);
            var div = env.Div("beginner");
            var room = rig.Cup.Room(p, div, rig.Cal.Week);
            var open = rig.Cup.OpenDivisions(p).Select(d => d.Id).ToList();
            int wantSeats = Br("rooms") ? 8 : 7;
            var pairs = room.Select(x => (x.Character, x.Deck)).Distinct().Count();
            var newFaces = room.Count(x => rig.Cup.IsNewFace(p, div, x));
            Check($"a fresh save after the Rookie Cup: only the Beginner room ({string.Join(",", open)}); {wantSeats} distinct pairs ({pairs}: {string.Join(", ", room.Select(x => $"{x.Character}·{x.Deck} {x.Elo:0}"))}); "
                  + $"seeds 2-8 by rating, highest first; {newFaces} new faces",
                open.SequenceEqual(new[] { "beginner" }) && room.Count == wantSeats && pairs == wantSeats && room.Select(x => x.Seed).SequenceEqual(Enumerable.Range(2, 7))
                && room.Zip(room.Skip(1)).All(z => z.First.Elo >= z.Second.Elo) && room.All(x => !x.You));
        }
        {
            // Short: only the Rookie Cup won. The beaten decks are seated, the rest are "new faces": unbeaten decks of the Beginner pool, lowest rated first.
            var p = env.Save(clearUpTo: -2, library: false);
            for (int m = 0; m < env.Circuits.All[1].Matches.Count; m++) p.MatchWins[Profile.MatchKey(1, m)] = 1;
            var rig = new Rig(env, p);
            var div = env.Div("beginner");
            var room = rig.Cup.Room(p, div, rig.Cal.Week);
            var pool = PoolOf("Beginner");
            var faces = room.Where(x => rig.Cup.IsNewFace(p, div, x)).ToList();
            var beaten = room.Where(x => !rig.Cup.IsNewFace(p, div, x)).ToList();
            var unseatedUnbeaten = pool.Where(x => !room.Any(r => r.Character == x.ch && r.Deck == x.deck) && faces.Count > 0
                                                   && rig.Cup.IsNewFace(p, div, new BracketEntrant { Character = x.ch, Deck = x.deck })).ToList();
            bool lowest = faces.Count == 0 || unseatedUnbeaten.All(x => x.elo >= faces.Max(f => f.Elo));
            Check($"a short room (only the Rookie Cup's decks beaten: {beaten.Count} seated) fills with {faces.Count} new faces, unbeaten Beginner decks, lowest rated first "
                  + $"({string.Join(", ", faces.Select(f => $"{f.Character}·{f.Deck} {f.Elo:0}"))}); 7 seats, never a pair twice",
                room.Count == 7 && room.Select(x => (x.Character, x.Deck)).Distinct().Count() == 7 && faces.Count > 0 && beaten.Count > 0 && lowest
                && faces.All(f => pool.Any(x => x.ch == f.Character && x.deck == f.Deck)));
        }
        {
            // The champion lap: New Game+ (MatchWins empty, recipes kept): every band room open; 200 weeks of every room: 7 distinct pairs, 2 from the upper half.
            var p = env.Save();
            p.NewGamePlus(env.Circuits);
            var rig = new Rig(env, p);
            var open = rig.Cup.OpenDivisions(p);
            int twice = 0, short7 = 0, topLow = 0, weeks = 0;
            var notes = new List<string>();
            foreach (var d in open)
            {
                var own = d.IsLibrary ? null : PoolOf(d.Own);
                var top = own?.OrderByDescending(x => x.elo).ThenBy(x => x.ch, StringComparer.Ordinal).ThenBy(x => x.deck, StringComparer.Ordinal).Take((own.Count + 1) / 2).ToList();
                for (int w = 0; w < 200; w++)
                {
                    var room = rig.Cup.Room(p, d, w);
                    weeks++;
                    if (room.Count != 7) short7++;
                    if (room.Select(x => (x.Character, x.Deck)).Distinct().Count() != room.Count) { twice++; if (notes.Count < 3) notes.Add($"{d.Id} week {w}"); }
                    if (top != null && room.Count(x => top.Any(t => t.ch == x.Character && t.deck == x.Deck)) < Math.Min(2, top.Count)) topLow++;
                }
            }
            Check($"the champion lap (New Game+, MatchWins {p.MatchWins.Count}): every room open ({open.Count}: {string.Join(",", open.Select(d => d.Id))}); {weeks:N0} rooms drawn: "
                  + $"never a pair twice ({twice}{(notes.Count > 0 ? ": " + string.Join(", ", notes) : "")}), always 7 ({short7} short), at least two seats from the upper half "
                  + $"of the room's own band ({topLow} without)",
                open.Count == 8 && twice == 0 && short7 == 0 && topLow == 0);
        }
        {
            // The preview is the entry; the room is the same after a reload, the same twice, and changes with the week.
            var p = env.Save(salt: 0x77);
            var rig = new Rig(env, p);
            var div = env.Div("master");
            var preview = rig.Cup.Room(p, div, rig.Cal.Week);
            var again = rig.Cup.Room(env.Reload(p), div, rig.Cal.Week);
            var nextWeek = rig.Cup.Room(p, div, rig.Cal.Week + 1);
            var e = rig.Enter("master")!;
            string S(IEnumerable<BracketEntrant> x) => string.Join(",", x.Select(y => $"{y.Character}:{y.Deck}:{y.Elo:0}"));
            var reloaded = new Rig(env, env.Reload(rig.P)).Entry;
            Check($"the room the entry seats is the preview ({S(preview) == S(e.Seats.Skip(1))}), the same after a reload ({S(preview) == S(again)}) and in the save "
                  + $"({reloaded != null && S(reloaded.Seats.Skip(1)) == S(preview)}); you at seed 1 (seat 0); next week's differs ({S(nextWeek) != S(preview)})",
                S(preview) == S(e.Seats.Skip(1)) && S(preview) == S(again) && reloaded != null && S(reloaded.Seats.Skip(1)) == S(preview) && e.Seats[0].You && e.Seats[0].Seed == 1
                && S(nextWeek) != S(preview));
        }
    }

    // ---------------- 7. open ----------------

    private static void Step7Open(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 7. The cup opens (spec 6.2):");
        {
            var before = env.Save(clearUpTo: 0, library: false);
            var after = env.Save(clearUpTo: 1, library: false);
            var rb = new Rig(env, before);
            var ra = new Rig(env, after);
            bool wantClosed = !Br("open");
            var blocked = rb.Cup.EnterBlocked(before, rb.Cal, env.Div("beginner"), "d");
            Check($"closed before the Rookie Cup (open {rb.Cup.IsOpen(before)}: \"{blocked}\"; no rooms {rb.Cup.OpenDivisions(before).Count}), open after it ({ra.Cup.IsOpen(after)})",
                rb.Cup.IsOpen(before) != wantClosed && blocked != null && blocked.Contains("Rookie Cup") && rb.Cup.OpenDivisions(before).Count == 0 && ra.Cup.IsOpen(after));
        }
        {
            var p = env.Save(day: 4, clearUpTo: 1, library: false);
            var rig = new Rig(env, p);
            var friday = rig.Cup.TakeOpenEvent(p, rig.Cal);
            rig.CloseUp();
            var sat = rig.Cup.TakeOpenEvent(p, rig.Cal);
            var again = rig.Cup.TakeOpenEvent(p, rig.Cal);
            var first = env.Save(day: Saturday, clearUpTo: 1, library: false);
            first.Calendar.FirstDay = true;
            var fr = new Rig(env, first);
            var onFirst = fr.Cup.TakeOpenEvent(first, fr.Cal);
            Check($"the opening scene: not on a Friday ({friday ?? "none"}), on the first Saturday ({sat}), once ({again ?? "none"}; Seen {WeekendCup.OpenSeen} {p.Seen.Contains(WeekendCup.OpenSeen)}); "
                  + $"never on the first day ({onFirst ?? "none"})",
                friday == null && sat == WeekendCup.StoryEvent && again == null && p.Seen.Contains(WeekendCup.OpenSeen) && onFirst == null);
        }
        {
            var sticky = env.Save(clearUpTo: -2, library: false);
            sticky.Seen.Add(WeekendCup.OpenSeen);
            var champ = env.Save(library: false);
            champ.NewGamePlus(env.Circuits);
            var rs = new Rig(env, sticky);
            var rc = new Rig(env, champ);
            Check($"{WeekendCup.OpenSeen} keeps the cup open with nothing beaten ({rs.Cup.IsOpen(sticky)}; rooms {rs.Cup.OpenDivisions(sticky).Count}: a room needs its band); "
                  + $"after New Game+ the cup and every band room stay open ({rc.Cup.IsOpen(champ)}, {rc.Cup.OpenDivisions(champ).Count})",
                rs.Cup.IsOpen(sticky) && rs.Cup.OpenDivisions(sticky).Count == 0 && rc.Cup.IsOpen(champ) && rc.Cup.OpenDivisions(champ).Count == 7);
        }
        {
            var noLib = env.Save(library: false);
            var lib = env.Save(library: true);
            var novice = env.Save(clearUpTo: 1, library: false);
            int firstNovice = env.Circuits.All.ToList().FindIndex(c => c.Band == "Novice");
            for (int m = 0; m < env.Circuits.All[firstNovice].Matches.Count; m++) novice.MatchWins[Profile.MatchKey(firstNovice, m)] = 1;
            var rn = new Rig(env, noLib);
            var rl = new Rig(env, lib);
            var rv = new Rig(env, novice);
            Check($"the Library room only with LibraryOpen ({rn.Cup.OpenDivisions(noLib).Any(d => d.IsLibrary)} without, {rl.Cup.OpenDivisions(lib).Any(d => d.IsLibrary)} with); "
                  + $"a band's room opens with one circuit of its band ({string.Join(",", rv.Cup.OpenDivisions(novice).Select(d => d.Id))} after the Rookie Cup and {env.Circuits.All[firstNovice].Name})",
                !rn.Cup.OpenDivisions(noLib).Any(d => d.IsLibrary) && rl.Cup.OpenDivisions(lib).Any(d => d.IsLibrary) && rl.Cup.OpenDivisions(lib).Count == 8
                && rv.Cup.OpenDivisions(novice).Select(d => d.Id).SequenceEqual(new[] { "beginner", "novice" }));
        }
    }

    // ---------------- 8. enter ----------------

    private static void Step8Enter(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 8. The entry (spec 6.1):");
        var div = env.Div("advanced");
        {
            var p = env.Save(salt: 0x81);
            var rig = new Rig(env, p);
            int dp0 = p.Dp, spent0 = rig.DpIn;
            var bracketBefore = p.Bracket;
            var e = rig.Enter("advanced", "my deck");
            int wantFee = Br("enter") ? div.Entry + 1 : div.Entry;
            Check($"the fee is spent under {Ledger.WeekendEntry} ({rig.DpIn - spent0} of {wantFee}; DP {dp0} -> {p.Dp}); the prize set stamped ({e?.PrizeSet} = "
                  + $"{env.Tournament.For(div.Era)?.Info.Code}); round 1 paired; Profile.Bracket untouched ({p.Bracket == bracketBefore}); the ledger balances",
                e != null && rig.DpIn - spent0 == wantFee && dp0 - p.Dp == wantFee && e.PrizeSet == env.Tournament.For(div.Era)?.Info.Code
                && e.Rounds.TablesIn(0).Count() == 4 && p.Bracket == bracketBefore && Ledger.Net(p) == p.Dp - Profile.StartingDp);
            var second = rig.Cup.EnterBlocked(p, rig.Cal, env.Div("novice"), "my deck");
            Check($"a second entry this week is refused (\"{second}\"; Enter gives {(rig.Enter("novice") == null ? "nothing" : "an entry")}, DP {p.Dp})",
                second != null && rig.Enter("novice") == null && dp0 - p.Dp == div.Entry);
        }
        {
            var refusals = new List<(string what, string? why)>();
            string? Blocked(Profile p, string deck = "my deck", Action<Rig>? setup = null, WeekendDivision? d = null)
            {
                var rig = new Rig(env, p);
                setup?.Invoke(rig);
                return rig.Cup.EnterBlocked(p, rig.Cal, d ?? div, deck);
            }
            refusals.Add(("a Friday", Blocked(env.Save(day: 4))));
            refusals.Add(("a Sunday", Blocked(env.Save(day: Sunday))));
            refusals.Add(("the first day", Blocked(Fn(env.Save(), x => x.Calendar.FirstDay = true))));
            refusals.Add(("one DP short", Blocked(Fn(env.Save(dp: 0), x => { if (x.Dp < div.Entry - 1) x.Earn(Ledger.Debug, div.Entry - 1 - x.Dp); else x.Spend(Ledger.Debug, x.Dp - (div.Entry - 1)); }))));
            refusals.Add(("a road duel live", Blocked(Fn(env.Save(), x => x.Road.LiveDuel = "x"))));
            refusals.Add(("a loaner deck", Blocked(env.Save(), Loaners.NameFor("goat-control"))));
            refusals.Add(("no deck", Blocked(env.Save(), " ")));
            refusals.Add(("the deck check (DeckProblem)", Blocked(env.Save(), "my deck", r => r.Cup.DeckProblem = (d, w) => "Not legal here.")));
            refusals.Add(("the calendar off", new WeekendCup(env.Block, env.Circuits, env.Library, env.Ratings).EnterBlocked(env.Save(), null, div, "my deck")));
            refusals.Add(("a room not open", Blocked(env.Save(clearUpTo: 1, library: false))));
            var exact = env.Save(dp: 0);
            if (exact.Dp < div.Entry) exact.Earn(Ledger.Debug, div.Entry - exact.Dp); else exact.Spend(Ledger.Debug, exact.Dp - div.Entry);
            var exactRig = new Rig(env, exact);
            var exactEntry = exactRig.Enter("advanced");
            var bad = refusals.Where(r => r.why == null).Select(r => r.what).ToList();
            Console.WriteLine($"    refusals: {string.Join("; ", refusals.Select(r => $"{r.what}: \"{r.why}\""))}");
            Check($"refused: not Saturday (Friday, Sunday), the first day, too little DP, a road duel live, a loaner, no deck, the deck check, the calendar off, a closed room "
                  + $"({refusals.Count - bad.Count} of {refusals.Count} refused{(bad.Count > 0 ? "; NOT refused: " + string.Join(", ", bad) : "")}); exactly the entry's DP enters "
                  + $"({exactEntry != null}, DP left {exact.Dp})",
                bad.Count == 0 && exactEntry != null && exact.Dp == 0);
        }
        {
            // A Profile.Bracket running doesn't block the cup, and the cup doesn't block a Locals entry; neither touches the other.
            var p = env.Save(salt: 0x82);
            p.Bracket = new Bracket();
            var rig = new Rig(env, p);
            var running = p.Bracket;
            var e = rig.Enter("advanced");
            var q = env.Save(salt: 0x83);
            var rq = new Rig(env, q);
            rq.Enter("advanced");
            var locals = Brackets.EnterLocals(q, env.Library, 0, env.Ratings, "goat-control");
            Check($"a bracket running doesn't block the cup ({e != null}; the bracket untouched: {p.Bracket == running}); a cup entry doesn't block Locals "
                  + $"({locals != null}; the cup's entry kept: {q.Weekend.Entry != null && q.Bracket == locals})",
                e != null && p.Bracket == running && locals != null && q.Weekend.Entry != null && q.Bracket == locals);
        }
        {
            // No Tournament Pack for the room's era (an empty shelf): refused at Enter, nothing charged.
            var p = env.Save(salt: 0x84);
            var rig = new Rig(env, p);
            int dp0 = p.Dp;
            var e = rig.Cup.Enter(p, rig.Cal, env.Div("beginner"), "my deck", new TournamentShelf(new PrintingIndex(), env.Cards, env.Base.TournamentPrice));
            Check($"a room whose era has no Tournament Pack: no entry, nothing charged ({e == null}, DP {dp0} -> {p.Dp}, {Ledger.WeekendEntry} {rig.DpIn})",
                e == null && p.Dp == dp0 && rig.DpIn == 0 && p.Weekend.Entry == null);
        }
    }

    private static Profile Fn(Profile p, Action<Profile> f) { f(p); return p; }

    // ---------------- 9. calendar ----------------

    private static void Step9Calendar(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 9. The calendar (spec 6.1, 6.10; trap 7):");
        var rounds = env.Schedule.EventFor(env.Block.RoundsEventId);
        var cut = env.Schedule.EventFor(env.Block.CutEventId);
        int wantCost = Br("calendar") ? 2 : 3;
        Check($"the merged events: {env.Block.RoundsEventId} cost {rounds?.Cost} on {string.Join(",", rounds?.Days ?? Array.Empty<int>())}, {env.Block.CutEventId} cost {cut?.Cost} "
              + $"on {string.Join(",", cut?.Days ?? Array.Empty<int>())}; both held from entry, neither resumes on a later day",
            rounds != null && cut != null && rounds.Cost == wantCost && rounds.Days.SequenceEqual(new[] { Saturday }) && cut.Cost == 2 && cut.Days.SequenceEqual(new[] { Sunday })
            && rounds.HoldsFromEntry && cut.HoldsFromEntry && !rounds.Resumes && !cut.Resumes && !rounds.WholeDay && !cut.WholeDay);
        {
            var p = env.Save(salt: 0x91);
            var rig = new Rig(env, p);
            bool before = rig.Cal.Holding;
            rig.Enter("novice");
            bool held = rig.Cal.Holding;
            var name = rig.Cal.HoldingName;
            var prompt = rig.Cal.CloseUpPrompt();
            var line = rig.Cup.CloseUpLine(p, rig.Cal);
            var spent = new List<int>();
            bool turnedEarly = false;
            foreach (var w in new[] { 0, 1, 0 }) { rig.Duel(w); spent.Add(rig.Cal.Spent); turnedEarly |= rig.Day != Saturday; }
            bool after = rig.Cal.Holding;
            Check($"the entry holds Saturday before any duel ({before} -> {held}: {name}); Close up asks \"{prompt}\" + \"{line}\"; the three rounds spend 3 once ({string.Join(",", spent)}), "
                  + $"the day goes on after them ({!turnedEarly}, holding {after})",
                !before && held && prompt != null && prompt.Contains("Saturday only") && line == "Your unplayed rounds count as losses." && spent.SequenceEqual(new[] { 3, 3, 3 })
                && !turnedEarly && !after);
            rig.CloseUp();
            bool sundayHeld = rig.Cal.Holding;
            var sprompt = rig.Cal.CloseUpPrompt();
            var sline = rig.Cup.CloseUpLine(rig.P, rig.Cal);
            var startFri = new Rig(env, env.Save(day: 4)).Cal.StartBlocked(env.Block.RoundsEventId);
            var startSat = rig.Cal.StartBlocked(env.Block.CutEventId);
            var semi = rig.Duel(1);
            bool outHeld = rig.Cal.Holding;
            Check($"Sunday holds while you're in the cut ({sundayHeld}); Close up asks \"{sprompt}\" + \"{sline}\"; out of it, nothing holds ({!outHeld}); the cut spends 2 "
                  + $"({rig.Cal.Spent}); StartBlocked on other days (Friday: \"{startFri}\"; the cut on Sunday: {startSat ?? "none"})",
                sundayHeld && sprompt != null && sprompt.Contains("Sunday only") && sline == "Your unplayed matches count as losses; you keep what you've won." && semi != null
                && semi.Out && !outHeld && rig.Cal.Spent == 2 && startFri != null && startFri.StartsWith("Saturdays") && startSat == null);
        }
        {
            // Trap 7: entered on Saturday, Overtime is refused while the rounds hold the day (from entry, before any duel).
            var p = env.Save(salt: 0x92);
            var rig = new Rig(env, p);
            p.Calendar.Spent = 3;
            var free = Overtime.Blocked(rig.Cal, p, env.Circuits);
            rig.Enter("novice");
            var refused = Overtime.Blocked(rig.Cal, p, env.Circuits);
            bool bought = Overtime.Buy(rig.Cal, p, env.Circuits);
            int days0 = rig.Day;
            var turns = new List<string>();
            for (int r = 0; r < 3; r++) { rig.Duel(0); turns.Add($"r{r + 1} day {rig.Day} spent {rig.Cal.Spent}"); }
            Check($"trap 7: Saturday Late, entered, no duel yet: Overtime refused (\"{refused}\"; before entry: {free ?? "buyable"}; bought anyway: {bought}); the rounds run past the "
                  + $"day's time and the day turns after round 3 ({string.Join("; ", turns)})",
                free == null && refused != null && !bought && rig.Day == days0 + 1 && turns[1].Contains($"day {days0} "));
        }
        {
            // Overtime bought BEFORE entering: DayTime is the schedule's + 1; the rounds still hold, and the day turns as the engine says.
            var p = env.Save(salt: 0x93);
            var rig = new Rig(env, p);
            p.Calendar.Spent = 3;
            bool bought = Overtime.Buy(rig.Cal, p, env.Circuits);
            int dayTime = rig.Cal.DayTime;
            var e = rig.Enter("novice");
            bool held = rig.Cal.Holding;
            var turns = new List<string>();
            int day0 = rig.Day;
            for (int r = 0; r < 3 && e != null; r++) { rig.Duel(r == 1 ? 1 : 0); turns.Add($"r{r + 1} day {rig.Day} spent {rig.Cal.Spent}"); }
            Check($"Overtime bought before entering (bought {bought}, DayTime {dayTime} = {env.Schedule.DayTime} + 1): the entry is allowed ({e != null}) and holds ({held}); "
                  + $"rounds 1-2 hold the spent day, round 3 turns it ({string.Join("; ", turns)})",
                bought && dayTime == env.Schedule.DayTime + 1 && e != null && held && turns.Count == 3 && turns[0].StartsWith($"r1 day {day0} ") && turns[1].StartsWith($"r2 day {day0} ")
                && rig.Day == day0 + 1);
        }
    }

    // ---------------- 10. settle ----------------

    private static void Step10Settle(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 10. Settling (spec 6.7, every row):");
        var div = env.Div("intermediate");
        string Money(PathResult r) => $"{r.DpBack} DP, {r.Packs} packs, {r.Board}";
        {
            // Lose on Saturday: no early exit; placement and pay at round 3.
            var rig = new Rig(env, env.Save(salt: 0xA1));
            var e = rig.Enter("intermediate")!;
            var r1 = rig.Duel(1);
            int next = rig.Cup.CurrentMatch(rig.P);
            var r2 = rig.Duel(1);
            int paidAfter2 = rig.DpBack;
            var r3 = rig.Duel(1);
            Check($"a Saturday loss: you never leave before round 3 (after round 1: out {r1?.Out}, next match {next}; after round 2: out {r2?.Out}, {paidAfter2} DP); placement at round 3 "
                  + $"(out {r3?.Out}, placement {r3?.Placement} = 0-3, {rig.PacksPaid} pack: all played)",
                r1 != null && !r1.Out && next == 1 && r2 != null && !r2.Out && paidAfter2 == 0 && r3 != null && r3.Out && r3.Placement == 4 && rig.PacksPaid == 1);
        }
        {
            var skip = RunPath(env, "intermediate", "WWLUU");
            var lost = RunPath(env, "intermediate", "WWLUL");
            var played = Paths.First(x => x.Name == "2-1, semi lost");
            var (dp, packs) = Want(env.Block, div, played);
            Check($"a skipped Sunday = the semi lost, never more: skipped {Money(skip)}; lost {Money(lost)}; want {dp} DP, {packs} packs at 3rd-4th",
                skip.Error == null && lost.Error == null && skip.DpBack == lost.DpBack && skip.Packs == lost.Packs && skip.DpBack == dp && skip.Packs == packs && skip.Place == 2 && lost.Place == 2);
        }
        {
            var r1 = RunPath(env, "intermediate", "U");
            var r2 = RunPath(env, "intermediate", "WU");
            var r3 = RunPath(env, "intermediate", "WWU");
            var r3b = RunPath(env, "intermediate", "WLU");
            int wantPacks = Br("settle") ? 1 : 0;
            Check($"Close up before round 1 ({Money(r1)}), 2 at 1-0 ({Money(r2)}), 3 at 2-0 ({Money(r3)}) and 3 at 1-1 ({Money(r3b)}): the unplayed rounds are losses, no Saturday "
                  + $"pack below the cut ({wantPacks}), the record's pay; 2-1 by forfeit is in the cut at 3rd-4th",
                r1.Place == 4 && r1.DpBack == div.Pay[4] && r1.Packs == wantPacks && r2.Place == 3 && r2.DpBack == div.Pay[3] && r2.Packs == wantPacks
                && r3.Place == 2 && r3.DpBack == div.Pay[2] && r3.Packs == div.Packs[2] && r3b.Place == 3 && r3b.DpBack == div.Pay[3] && r3b.Packs == wantPacks
                && new[] { r1, r2, r3, r3b }.All(x => x.Error == null && x.DpIn == div.Entry));
        }
        {
            var mid = RunPath(env, "intermediate", "WWWUWU");
            var before = RunPath(env, "intermediate", "WWWUU");
            Check($"Close up on Sunday mid-cut: semi won, final unplayed: 2nd ({Money(mid)}); before the semi: 3rd-4th ({Money(before)}); you keep what you've won (the Saturday's finish bonus too)",
                mid.Place == 1 && mid.Placement == div.Pay[1] && mid.Finish == div.Finish[3] && mid.Packs == div.Packs[1] + env.Block.SweepPack && before.Place == 2
                && before.Placement == div.Pay[2] && before.Finish == div.Finish[3]);
        }
        {
            var rig = new Rig(env, env.Save(salt: 0xA2));
            rig.Enter("intermediate");
            rig.Duel(0);
            int spent0 = rig.Cal.Spent, duels0 = rig.P.Calendar.DuelsToday;
            var c = rig.Duel(1, DuelEnd.Conceded);
            var t = rig.Entry!.Rounds.TableOf(1, 0)!;
            Check($"a concession: a loss ({t.Winner != 0}), not played ({!t.Played}), no time and no counted duel ({spent0} -> {rig.Cal.Spent}, duels {duels0} -> {rig.P.Calendar.DuelsToday}), no EXP ({c?.Reward.Exp})",
                c != null && t.Winner != 0 && !t.Played && rig.Cal.Spent == spent0 && rig.P.Calendar.DuelsToday == duels0 && c.Reward.Exp == 0 && c.Reward.Conceded);
        }
        {
            // Reload between results: the save reloads byte for byte, and nothing re-rolls (the same path with and without reloads pays the same, same board).
            var rig = new Rig(env, env.Save(salt: 0xA3));
            rig.Enter("intermediate");
            rig.Play("WL");
            var a = env.Text(rig.P);
            var b = env.Text(env.Reload(rig.P));
            var plain = RunPath(env, "intermediate", "WLWUWLW");
            var reloads = RunPath(env, "intermediate", "RWRLRWRURWRLRWR");
            Check($"reload between results: the save reloads byte for byte ({a == b}); nothing re-rolls: with reloads {Money(reloads)} = without {Money(plain)}",
                a == b && reloads.Error == null && plain.Error == null && reloads.DpBack == plain.DpBack && reloads.Packs == plain.Packs && reloads.Board == plain.Board);
        }
        {
            // A save that starts mid-week: a new save starts Wednesday on its first day (no cup); an old save starts Friday: the cup is there on day 1, a Saturday.
            var fresh = env.Save(day: 0);
            fresh.Calendar = CalendarState.NewSave();
            var rf = new Rig(env, fresh);
            var old = env.Save(day: 0);
            old.Calendar = CalendarState.OldSave();
            old.Calendar.Day = 1;
            old.Calendar.FirstDay = false;
            var ro = new Rig(env, old);
            var newBlocked = rf.Cup.EnterBlocked(fresh, rf.Cal, div, "my deck");
            Check($"a save that starts mid-week: a new save's first day (a {GameCalendar.DayName(rf.Cal.Weekday)}) has no cup (\"{newBlocked}\"); an old save's day 1 is a "
                  + $"{GameCalendar.DayName(ro.Cal.Weekday)} and the cup is open (refusal: {ro.Cup.EnterBlocked(old, ro.Cal, div, "my deck") ?? "none"})",
                newBlocked != null && ro.Cal.Weekday == Saturday && ro.Cup.EnterBlocked(old, ro.Cal, div, "my deck") == null);
        }
        {
            // The calendar off: no cup to enter; an entry saved is kept untouched (no settle) until the calendar runs again, then settled once.
            var rig = new Rig(env, env.Save(salt: 0xA4));
            rig.Enter("intermediate");
            rig.Duel(0);
            var p = env.Reload(rig.P);
            p.Calendar.Day += 3;
            var text0 = env.Text(p);
            var off = new GameCalendar(CalendarSchedule.Parse(""), p, () => true, _ => false);
            var cup = new WeekendCup(env.Block, env.Circuits, env.Library, env.Ratings);
            var none = cup.SettleStale(p, off, null);
            var none2 = cup.SettleStale(p, null, null);
            bool untouched = env.Text(p) == text0;
            var offBlocked = cup.EnterBlocked(p, off, div, "my deck");
            var back = new Rig(env, p);
            var settled = back.Cup.SettleStale(p, back.Cal, null);
            int dpS = p.Dp, owedS = p.Weekend.Owed.Count;
            string boardS = string.Join(";", p.Weekend.Board);
            var twice = back.Cup.SettleStale(p, back.Cal, null);
            bool same = p.Dp == dpS && p.Weekend.Owed.Count == owedS && string.Join(";", p.Weekend.Board) == boardS;
            Check($"the calendar off: nothing to enter (\"{offBlocked}\"), the entry kept untouched ({none == null && none2 == null && untouched}); on again: settled once "
                  + $"({settled?.Summary}; again: {twice?.Summary ?? "nothing"}; DP {dpS} -> {p.Dp}, owed {owedS} -> {p.Weekend.Owed.Count}, board the same {string.Join(";", p.Weekend.Board) == boardS}); "
                  + $"1-2 by forfeit ({back.BoardOf(0, "intermediate")?.placement})",
                offBlocked != null && none == null && none2 == null && untouched && settled != null && twice == null && same && back.P.Weekend.Board.Count == 1 && back.P.Weekend.Board[0].placement == 3);
        }
        {
            // A calendar restarted by an older build (its calendar lines dropped: day 0 again): SettleStale settles every unfinished phase once.
            var rig = new Rig(env, env.Save(salt: 0xA5));
            rig.Enter("intermediate");
            rig.Play("WWLU");
            rig.Duel(0);
            var text = env.Text(rig.P);
            var restarted = env.FromText(string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("calendar", StringComparison.Ordinal))));
            restarted.Calendar = CalendarState.OldSave();
            restarted.Calendar.Day = 0;
            var r2 = new Rig(env, restarted);
            int dp0 = r2.DpBack;
            var n1 = r2.Cup.SettleStale(restarted, r2.Cal, null);
            var n2 = r2.Cup.SettleStale(restarted, r2.Cal, null);
            int dp1 = r2.DpBack;
            var n3 = r2.Cup.OnDayStarted(restarted, r2.Cal, 0, 1, null);
            Check($"a calendar restarted by an older build (day {restarted.Calendar.Day}, the entry's {rig.Entry?.Day}): settled at load ({n1?.Summary}), the final lost: 2nd "
                  + $"(+{dp1 - dp0} DP = {div.Pay[1] - div.Pay[2]}); nothing settles twice ({n2?.Summary ?? "nothing"}, {n3?.Summary ?? "nothing"})",
                n1 != null && n2 == null && n3 == null && dp1 - dp0 == div.Pay[1] - div.Pay[2] && restarted.Weekend.Board.Count == 1 && restarted.Weekend.Board[0].placement == 1);
        }
        {
            // New Game+ mid-cup: the cup carries on; the room and the deck stay as saved.
            var rig = new Rig(env, env.Save(salt: 0xA6));
            var e = rig.Enter("intermediate", "my ng deck")!;
            rig.Duel(0);
            string Room(WeekendEntry x) => string.Join(",", x.Seats.Select(s => s.Character + ":" + s.Deck));
            var room0 = Room(e);
            rig.P.NewGamePlus(env.Circuits);
            rig.Reload();
            var after = rig.Entry;
            var next = rig.Cup.CurrentMatch(rig.P);
            var r2 = rig.Duel(0);
            Check($"New Game+ mid-cup: the entry carries on (next match {next}, round 2 played: {r2 != null}); the room and deck as saved ({after != null && Room(after) == room0}, "
                  + $"\"{after?.Deck}\"); the cup still open ({rig.Cup.IsOpen(rig.P)})",
                after != null && Room(after) == room0 && after.Deck == "my ng deck" && next == 1 && r2 != null && rig.Cup.IsOpen(rig.P));
        }
        {
            // Start over (a new save), an old save (no weekend lines), a week with no entry.
            var blank = new Profile();
            var blankText = env.Text(blank);
            var old = env.Save(salt: 0xA7);
            var oldText = env.Text(old);
            var oldLoaded = env.FromText(oldText);
            var rig = new Rig(env, oldLoaded);
            var stale = rig.Cup.SettleStale(oldLoaded, rig.Cal, null);
            int dp0 = oldLoaded.Dp;
            rig.ToDay(oldLoaded.Calendar.Day + 8);
            Check($"Start over writes no weekend line ({!blankText.Contains("weekend")}); an old save loads with nothing owed ({oldLoaded.Weekend.IsDefault}, no settle: {stale == null}); "
                  + $"a week with no entry settles nothing, pays nothing, writes no board ({rig.Settles} settles, DP {dp0} -> {oldLoaded.Dp}, board {oldLoaded.Weekend.Board.Count})",
                !blankText.Contains("weekend") && oldLoaded.Weekend.IsDefault && stale == null && rig.Settles == 0 && oldLoaded.Dp == dp0 && oldLoaded.Weekend.Board.Count == 0
                && !env.Text(oldLoaded).Contains("\nweekend"));
        }
        {
            // The Midnight Open on Saturday Late, or Locals on Sunday, beside the cup: allowed, the cup is not Profile.Bracket.
            var rig = new Rig(env, env.Save(salt: 0xA8));
            rig.Enter("intermediate");
            rig.Play("WWL");
            var lateSlot = rig.Cal.Slot?.Id;
            var openGate = rig.Cal.SlotBlocked(DaytimeTest.MidnightId);
            bool satHeld = rig.Cal.Holding;
            rig.Play("U");
            var locals = Brackets.EnterLocals(rig.P, env.Library, 0, env.Ratings, "goat-control");
            var match = rig.Cup.CurrentMatch(rig.P);
            var semi = rig.Duel(0);
            Check($"the Midnight Open on Saturday Late after the rounds: its gate is the slot's alone ({lateSlot}: {openGate ?? "open"}) and the cup holds nothing ({!satHeld}); "
                  + $"Locals on Sunday beside the cup: entered ({locals != null}) while your semi waits ({match}); the semi still plays ({semi != null}); the cup never sets "
                  + $"Profile.Bracket (it holds Locals: {rig.P.Bracket == locals})",
                lateSlot == "late" && openGate == null && !satHeld && locals != null && match >= WeekendCup.CutMatchBase && semi != null && rig.P.Bracket == locals);
        }
        {
            // The deck is locked while the cup has a match of yours; another deck isn't; out of it, unlocked.
            var rig = new Rig(env, env.Save(salt: 0xA9));
            rig.Enter("intermediate", "locked deck");
            bool atEntry = rig.Cup.DeckLocked(rig.P, "locked deck"), other = rig.Cup.DeckLocked(rig.P, "other deck");
            rig.Play("WWWU");
            bool sunday = rig.Cup.DeckLocked(rig.P, "locked deck");
            rig.Duel(1);
            bool outOf = rig.Cup.DeckLocked(rig.P, "locked deck");
            Check($"the entered deck is locked while a match of yours is left (entry {atEntry}, Sunday {sunday}), another deck isn't ({other}), out of the cut it's free ({!outOf})",
                atEntry && sunday && !other && !outOf);
        }
        {
            // Nothing settles twice: after every path's settle, another turn, a reload and SettleStale pay nothing more.
            var paths = new[] { "U", "WWU", "WWWUWU", "WLC", "WWLUU" };
            var bad = new List<string>();
            foreach (var s in paths)
            {
                var r = RunPath(env, "intermediate", s);
                int dp = r.Rig.DpBack, packs = r.Rig.P.Weekend.Owed.Count, board = r.Rig.P.Weekend.Board.Count;
                r.Rig.Reload();
                var again = r.Rig.Cup.SettleStale(r.Rig.P, r.Rig.Cal, null);
                r.Rig.ToDay(r.Rig.Day + 8);
                if (again != null || r.Rig.DpBack != dp || r.Rig.P.Weekend.Owed.Count != packs || r.Rig.P.Weekend.Board.Count != board || r.Rig.P.Weekend.Entry != null)
                    bad.Add($"{s}: DP {dp} -> {r.Rig.DpBack}, packs {packs} -> {r.Rig.P.Weekend.Owed.Count}, board {board} -> {r.Rig.P.Weekend.Board.Count}, entry {(r.Rig.P.Weekend.Entry == null ? "dropped" : "kept")}");
            }
            Check($"nothing settles twice ({paths.Length} paths, then a reload, SettleStale and a week of turns: nothing more paid, the finished entry dropped the next week)"
                  + (bad.Count > 0 ? ": " + string.Join("; ", bad) : ""), bad.Count == 0);
        }
        {
            // An orphaned entry (an old save or a data update): its block is no registered event's, or its room is no longer a room of
            // the block. Saturday 3-0 (3rd-4th paid, packs owed), then the save edited; also a Saturday entry with no round played.
            var bad = new List<string>();
            var notes = new List<string>();
            foreach (var (what, from, to, script) in new[]
            {
                ("an unknown block", "weekend weekend-cup 0 5 intermediate", "weekend gone-cup 0 5 intermediate", "WWW"),
                ("an unknown room", "weekend weekend-cup 0 5 intermediate", "weekend weekend-cup 0 5 nowhere", "WWW"),
                ("an unknown room, no round played", "weekend weekend-cup 0 5 intermediate", "weekend weekend-cup 0 5 nowhere", ""),
            })
            {
                var rig = new Rig(env, env.Save(salt: 0xAB));
                rig.Enter("intermediate");
                rig.Play(script);
                var text = env.Text(rig.P);
                if (!text.Contains(from + " ")) { bad.Add($"{what}: no entry line \"{from}\" to edit"); continue; }
                var h = env.FromText(text.Replace(from + " ", to + " "));
                var hr = new Rig(env, h);
                int dp0 = h.Dp, owed0 = h.Weekend.Owed.Count, board0 = h.Weekend.Board.Count;
                // While its week runs: nothing to play, nothing holds the day, nothing paid.
                var stale0 = hr.Cup.SettleStale(h, hr.Cal, null);
                bool holds = hr.Cup.InProgress(h, hr.Cal, env.Block.RoundsEventId) || hr.Cup.InProgress(h, hr.Cal, env.Block.CutEventId) || hr.Cal.Holding;
                int match = hr.Cup.CurrentMatch(h);
                bool kept = h.Weekend.Entry != null;
                hr.ToDay(7);   // Monday: the week turned
                var gone = h.Weekend.Entry == null;
                int dp1 = h.Dp, owed1 = h.Weekend.Owed.Count, board1 = h.Weekend.Board.Count;
                var again = hr.Cup.SettleStale(h, hr.Cal, null);
                var again2 = hr.Slot.OnDayStarted(h, hr.Cal, 7, 7, null);
                bool still = h.Dp == dp1 && h.Weekend.Owed.Count == owed1 && h.Weekend.Board.Count == board1;
                hr.ToDay(12);
                var next = hr.Enter("intermediate");
                notes.Add($"{what}: kept on Saturday {kept}, match {match}, holds {holds}; Monday gone {gone}, DP {dp0} -> {dp1}, owed {owed0} -> {owed1}, board {board0} -> {board1}; "
                          + $"next Saturday {(next != null ? "entered" : hr.Cup.EnterBlocked(h, hr.Cal, env.Div("intermediate"), "my deck"))}");
                if (stale0 != null || !kept || match != -1 || holds || !gone || dp1 != dp0 || owed1 != owed0 || board1 != board0 || again != null || again2.Count > 0 || !still || next == null)
                    bad.Add(notes[^1] + $" (settled while running: {stale0?.Summary ?? "no"}; again: {again?.Summary ?? "no"}, {again2.Count})");
            }
            {
                // At load: an orphan whose day is past (Sunday) is dropped by SettleStale, unpaid; another registered event's entry is never touched.
                var rig = new Rig(env, env.Save(salt: 0xAC));
                rig.Enter("intermediate");
                rig.Play("W");
                var text = env.Text(rig.P);
                var h = env.FromText(text.Replace("weekend weekend-cup 0 5 intermediate ", "weekend weekend-cup 0 5 nowhere "));
                h.Calendar.Day = 6;
                var hr = new Rig(env, h);
                int dp0 = h.Dp;
                var n = hr.Cup.SettleStale(h, hr.Cal, null);
                var s = env.FromText(text.Replace("weekend weekend-cup 0 5 intermediate ", "weekend season 0 5 intermediate "));
                var sr = new Rig(env, s, null, null, new FakeSeason(0));
                var sn = sr.Cup.SettleStale(s, sr.Cal, null);
                sr.ToDay(12);
                bool seasonKept = s.Weekend.Entry?.Block == "season";
                notes.Add($"at load on Sunday: {n?.Summary ?? "nothing"}, gone {h.Weekend.Entry == null}, DP {dp0} -> {h.Dp}; the Season's entry kept by the cup ({seasonKept}, {sn?.Summary ?? "untouched"})");
                if (n == null || h.Weekend.Entry != null || h.Dp != dp0 || sn != null || !seasonKept) bad.Add(notes[^1]);
            }
            Check($"an orphaned entry (an unknown block, an unknown room) can't be played or hold the day, is dropped unpaid once its week is over (or at load past its day), "
                  + $"keeps what was paid and owed, writes no board line, settles once, and the next Saturday can be entered; another event's entry is left alone"
                  + (bad.Count > 0 ? ": " + string.Join("; ", bad) : $" ({string.Join("; ", notes)})"), bad.Count == 0);
        }
    }

    // ---------------- 11. pay ----------------

    private static void Step11Pay(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 11. Pay and packs, every division x every path (spec 6.6):");
        var bad = new List<string>();
        int runs = 0;
        var table = new System.Text.StringBuilder();
        foreach (var d in env.Block.Divisions)
            foreach (var c in Paths)
            {
                var r = RunPath(env, d.Id, c.Script);
                runs++;
                var (dp, packs) = Want(env.Block, d, c);
                int wantTokens = c.Place == 0 ? env.Block.FirstTitleTokens : 0;
                int wantFinish = WantFinish(d, c);
                if (r.Error != null || r.Place != c.Place || r.DpBack != dp || r.Finish != wantFinish || r.Packs != packs || r.Tokens != wantTokens || r.DpIn != d.Entry || r.Placement >= r.DpIn
                    || r.Rig.P.Weekend.Entry != null && r.Rig.Cup.CurrentMatch(r.Rig.P) >= 0 || Ledger.Net(r.Rig.P) != r.Rig.P.Dp - Profile.StartingDp)
                    bad.Add($"{d.Id} {c.Name}: place {r.Place} (want {c.Place}), {r.DpBack} DP (want {dp}), finish {r.Finish} (want {wantFinish}), {r.Packs} packs (want {packs}), tokens {r.Tokens} (want {wantTokens}){(r.Error != null ? " " + r.Error : "")}");
                if (d.Id == "master") table.AppendLine($"      {c.Name,-48} {r.Board,-36} DP in {r.DpIn,5}  back {r.Placement,5} + finish {r.Finish,5}  packs {r.Packs}  tokens {r.Tokens}");
            }
        Console.Write("    the Master room:\n" + table);
        Check($"{runs} weekends ({env.Block.Divisions.Count} rooms x {Paths.Length} paths): the placement, DP and packs of 6.6 (totals = the lists, the sweep pack, the Saturday pack only "
              + $"when all three rounds were played), the finish bonus at the Saturday record only when all three were played (JAK-156; never on a conceded, left or closed-up Saturday), "
              + $"the first title's token, placement DP always below DP in, the ledger balanced{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(6)) : "")}",
            bad.Count == 0);
        {
            // Pay as you go: in the cut, 3rd-4th at once; the final lost adds 2nd - 3rd-4th; the title 1st - 3rd-4th.
            var d = env.Div("expert");
            var rig = new Rig(env, env.Save(salt: 0xB1));
            rig.Enter("expert");
            rig.Play("WWL");
            int atCut = rig.PlaceBack, packsAtCut = rig.PacksPaid;
            rig.Play("UW");
            var g1 = rig.Duel(0);
            int afterGame1 = rig.PlaceBack;
            var g2 = rig.Duel(0);
            int title = rig.PlaceBack;
            int wantTitle = Br("pay") ? d.Entry : d.Pay[0];
            Check($"pay as you go (Expert, 2-1): {atCut} DP and {packsAtCut} packs at round 3 (3rd-4th: {d.Pay[2]}, {d.Packs[2]}), nothing more for the semi or a final game "
                  + $"({afterGame1}), the title adds the rest: {title} (want {wantTitle}), {rig.PacksPaid} packs; its result says so (+{g2?.Paid?.Dp} DP, {g2?.Paid?.PacksOwed} packs, {g2?.Paid?.Tokens} token)",
                atCut == d.Pay[2] && packsAtCut == d.Packs[2] && afterGame1 == d.Pay[2] && g1 != null && g1.Paid == null && title == wantTitle && rig.PacksPaid == d.Packs[0]
                && g2?.Paid?.Dp == d.Pay[0] - d.Pay[2] && g2.Paid.PacksOwed == d.Packs[0] - d.Packs[2] && g2.Paid.Tokens == env.Block.FirstTitleTokens);
        }
        {
            // The token once per division: a second title in the room pays none (the cup's own tokens counted apart from level-ups'); a title in
            // another room pays its own. Level-up tokens come from the duels' EXP, never from the cup's pay.
            var first = RunPath(env, "beginner", "WWWUWWW");
            int tokens1 = first.Rig.P.Tokens;
            var second = RunPath(env, "beginner", "WWWUWWW", first.Rig.P);
            var levelTokens = second.Rig.Results.SelectMany(r => r.Reward.LevelUps).Sum(u => u.Tokens);
            int tokens2 = second.Rig.P.Tokens;
            var other = RunPath(env, "novice", "WWWUWWW", second.Rig.P);
            Check($"the first-title token once per division: first Beginner title {first.Tokens}, second {second.Tokens} (its level-ups paid {levelTokens}; tokens {tokens1} -> "
                  + $"{tokens2}), a Novice title {other.Tokens}; Seen {WeekendCup.TokenSeen("beginner")}; both weeks on the board ({string.Join(", ", other.Rig.P.Weekend.Board.Select(b => $"{b.week} {b.division} {b.placement}"))})",
                first.Tokens == 1 && second.Tokens == 0 && other.Tokens == 1 && tokens2 - tokens1 == levelTokens && second.Place == 0
                && other.Rig.P.Seen.Contains(WeekendCup.TokenSeen("beginner")) && other.Rig.P.Seen.Contains(WeekendCup.TokenSeen("novice"))
                && other.Rig.P.Weekend.Board.Count == 3);
        }
        {
            // A 16-seat cup through WeekendCup (a fixture block): every one of the 16 patterns of your four rounds pays its record's place.
            var block = WeekendSchedule.Parse(Big16Text).Blocks[0];
            var d = block.Divisions[0];
            var notes = new List<string>();
            int inCut = 0, out31 = 0;
            for (int pattern = 0; pattern < 16; pattern++)
            {
                var script = string.Concat(Enumerable.Range(0, 4).Select(r => ((pattern >> r) & 1) == 1 ? 'W' : 'L'));
                int wins = Enumerable.Range(0, 4).Count(r => ((pattern >> r) & 1) == 1);
                var rig = new Rig(env, env.Save(salt: 0x1600u + (uint)pattern), block);
                var e = rig.Enter("wide");
                var err = e == null ? "entry refused" : rig.Play(script);
                var cut = e?.Cut;
                bool youIn = cut != null && cut.YourSlot >= 0;
                int place = youIn ? 2 : 3 + (block.TopBelowCut - wins);
                if (youIn) inCut++;
                if (!youIn && wins == 3) out31++;
                var want = (dp: d.Pay[Math.Min(place, d.Pay.Length - 1)], packs: youIn ? d.Packs[2] + (wins == 4 ? block.SweepPack : 0) : d.Packs[Math.Min(place, d.Pay.Length - 1)]);
                if (err != null || e == null || e.Rounds.Rounds != 4 || !e.Rounds.Done || rig.DpBack != want.dp || rig.PacksPaid != want.packs || (wins == 4 && !youIn) || (wins <= 2 && youIn)
                    || Records(e.Rounds) != "1/4/6/4/1")
                    notes.Add($"{script}: {err} in {youIn}, {rig.DpBack} DP (want {want.dp}), {rig.PacksPaid} packs (want {want.packs}), records {(e == null ? "-" : Records(e.Rounds))}");
                if (pattern == 15 && e != null)
                {
                    var q = env.Reload(rig.P);
                    if (q.Weekend.Entry == null || q.Weekend.Entry.Seats.Length != 16 || q.Weekend.Entry.Rounds.Rounds != 4 || env.Text(q) != env.Text(rig.P)) notes.Add("16 seats don't round-trip");
                }
            }
            Check($"16 seats, 4 rounds through WeekendCup (a fixture block, 7 places): every pattern of your rounds ends 1/4/6/4/1, pays its record's place, 4-0 always in, "
                  + $"2-2 never ({inCut} of 16 in the cut, {out31} 3-1s out); the entry round-trips{(notes.Count > 0 ? ": " + string.Join("; ", notes.Take(4)) : "")}",
                notes.Count == 0 && inCut >= 1);
        }
        FinishBonus(Check, Br, env);
    }

    private static string N0(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>An older build's save: every "weekendpaid" line's third number (the finish bonus paid, JAK-156) dropped.</summary>
    internal static string OldPaidLines(string text) => Regex.Replace(text, @"(?m)^(weekendpaid -?\d+ -?\d+) -?\d+$", "$1");

    /// <summary>
    /// A save as an older build would have written it after the same Saturday: the "weekendpaid" line's two numbers (<see cref="OldPaidLines"/>),
    /// no "earned weekend.finish" line and the DP without it (an older build never paid the bonus; the ledger still balances).
    /// </summary>
    internal static string OldBuildSave(string text)
    {
        var lines = OldPaidLines(text).Split('\n').ToList();
        var key = $"earned {Ledger.WeekendFinish} ";
        int finish = lines.Where(l => l.StartsWith(key, StringComparison.Ordinal)).Sum(l => int.Parse(l.Substring(key.Length).Trim(), System.Globalization.CultureInfo.InvariantCulture));
        lines.RemoveAll(l => l.StartsWith(key, StringComparison.Ordinal));
        for (int i = 0; i < lines.Count; i++)
            if (lines[i].StartsWith("dp ", StringComparison.Ordinal) && int.TryParse(lines[i].Substring(3).Trim(), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var dp))
                lines[i] = $"dp {(dp - finish).ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        return string.Join("\n", lines);
    }

    /// <summary>
    /// JAK-156 (WEEKEND-OPEN-PAY-SPEC 2.1, 6): the finish bonus at round 3 (its own part of the result line, the news and the ledger);
    /// lost whole to a concession or Close up (FinishMissed, its words); FinishAlive while the rounds run; the catch-up for an entry
    /// whose Saturday finished under an older build (paid once at the next load; never for a conceded one; never twice).
    /// </summary>
    private static void FinishBonus(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        {
            var d = env.Div("intermediate");
            var rig = new Rig(env, env.Save(salt: 0xB5));
            var e = rig.Enter("intermediate")!;
            bool alive0 = rig.Cup.FinishAlive(e);
            rig.Duel(0);
            bool alive1 = rig.Cup.FinishAlive(e);
            rig.Duel(1);
            var r3 = rig.Duel(1);
            bool alive3 = rig.Cup.FinishAlive(e);
            var parts = (r3?.Reward.Summary ?? "").Split(" · ");
            int want = d.Finish[1];
            string words = $"Finish bonus +{N0(want)} DP (all three rounds played)";
            bool ok = r3?.Paid != null && r3.Paid.Finish == want && r3.Paid.Dp == d.Pay[3] + want && r3.Reward.Dp == r3.Paid.Dp && !r3.Paid.FinishMissed
                      && parts.Contains(words) && parts.Contains($"+{N0(d.Pay[3])} DP") && Array.IndexOf(parts, words) > Array.IndexOf(parts, $"+{N0(d.Pay[3])} DP")
                      && rig.FinishBack == want && rig.PlaceBack == d.Pay[3] && e.PaidFinish == want && e.PaidDp == d.Pay[3] && alive0 && alive1 && alive3;
            Check($"a 1-2 played out pays the finish bonus at round 3 under {Ledger.WeekendFinish} ({rig.FinishBack}, want {want}; {Ledger.Weekend} {rig.PlaceBack}, PaidDp {e.PaidDp}, PaidFinish "
                  + $"{e.PaidFinish}); news Dp {r3?.Paid?.Dp} = placement + finish, Finish {r3?.Paid?.Finish}, the result's DP {r3?.Reward.Dp}; its own part after the placement's "
                  + $"(\"{r3?.Reward.Summary}\"); FinishAlive at entry, 1-0 and after {alive0}/{alive1}/{alive3}", ok);
        }
        {
            var d = env.Div("intermediate");
            var rig = new Rig(env, env.Save(salt: 0xB7));
            var e = rig.Enter("intermediate")!;
            rig.Duel(0);
            rig.Duel(1, DuelEnd.Conceded);
            bool aliveAfterC = rig.Cup.FinishAlive(e);
            var r3 = rig.Duel(0);
            var u = new Rig(env, env.Save(salt: 0xB8));
            var ue = u.Enter("intermediate")!;
            u.Duel(0);
            u.CloseUp();
            var settled = u.News.LastOrDefault();
            var zero = new Rig(env, env.Save(salt: 0xB9));
            zero.Enter("intermediate");
            var c3 = new[] { zero.Duel(1, DuelEnd.Conceded), zero.Duel(1, DuelEnd.Conceded), zero.Duel(1, DuelEnd.Conceded) }[2];
            string lost = "No finish bonus: a round wasn't played out";
            bool ok = r3?.Paid != null && r3.Paid.FinishMissed && r3.Paid.Finish == 0 && r3.Reward.Summary.Split(" · ").Contains(lost) && rig.FinishBack == 0 && e.PaidFinish == 0
                      && !aliveAfterC && !rig.Cup.FinishAlive(e) && settled != null && settled.FinishMissed && settled.Summary.Contains(lost) && u.FinishBack == 0 && !u.Cup.FinishAlive(ue)
                      && c3?.Paid != null && c3.Paid.FinishMissed && c3.Paid.Dp == 0 && zero.FinishBack == 0 && !rig.Cup.FinishAlive(null!);
            Check($"a conceded round loses the whole bonus: 2-1 with round 2 conceded pays {rig.FinishBack} finish, FinishMissed {r3?.Paid?.FinishMissed} (\"{r3?.Reward.Summary}\"), FinishAlive "
                  + $"false from the concession on ({aliveAfterC}); Close up at 1-0: {u.FinishBack} finish, the settle's news missed {settled?.FinishMissed} (\"{settled?.Summary}\"); "
                  + $"three concessions: news with FinishMissed and 0 DP ({c3?.Paid?.FinishMissed}, {c3?.Paid?.Dp}); FinishAlive(null) false", ok);
        }
        {
            // The catch-up: a "weekendpaid" line with two numbers is what an older build wrote; the entry's Saturday done and all played.
            var d = env.Div("advanced");
            var a = new Rig(env, env.Save(salt: 0xBA));
            a.Enter("advanced");
            a.Play("WWL");
            var text = env.Text(a.P);
            var oldText = OldBuildSave(text);
            var h = env.FromText(oldText);
            int f0 = h.DpEarned.GetValueOrDefault(Ledger.WeekendFinish), paid0 = h.Weekend.Entry?.PaidFinish ?? -1, dp0 = h.Dp;
            var hr = new Rig(env, h);
            var n1 = hr.Cup.SettleStale(h, hr.Cal, null);
            int got = h.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - f0;
            var n2 = hr.Cup.SettleStale(h, hr.Cal, null);
            var h2 = env.Reload(h);
            var hr2 = new Rig(env, h2);
            var n3 = hr2.Cup.SettleStale(h2, hr2.Cal, null);
            int want = d.Finish[2];
            string words = $"Weekend Cup: finish bonus +{N0(want)} DP (all three rounds played)";
            bool payOk = text != oldText && paid0 == 0 && n1 != null && n1.Finish == want && n1.Dp == want && n1.Summary.Contains(words) && got == want && h.Dp - dp0 == want
                         && h.Weekend.Entry?.PaidFinish == want && n2 == null && n3 == null && h2.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) == f0 + want
                         && Ledger.Net(h2) == h2.Dp - Profile.StartingDp;
            // Conceded under the old build: nothing. Mid-Saturday under the old build: round 3 pays, once.
            var c = new Rig(env, env.Save(salt: 0xBB));
            c.Enter("advanced");
            c.Play("WLC");
            var ch = env.FromText(OldBuildSave(env.Text(c.P)));
            int cf0 = ch.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
            var chr = new Rig(env, ch);
            var cn = chr.Cup.SettleStale(ch, chr.Cal, null);
            var m = new Rig(env, env.Save(salt: 0xBC));
            m.Enter("advanced");
            m.Play("W");
            var mh = env.FromText(OldBuildSave(env.Text(m.P)));
            var mr = new Rig(env, mh);
            var mn = mr.Cup.SettleStale(mh, mr.Cal, null);
            mr.Play("LWRUR");
            int mf = mr.FinishBack;
            // An old entry whose week is over (Saturday 3-0 played, loaded on Monday): the bonus, the Sunday forfeit, then dropped.
            var w = new Rig(env, env.Save(salt: 0xBD));
            w.Enter("advanced");
            w.Play("WWW");
            var wh = env.FromText(OldBuildSave(env.Text(w.P)));
            wh.Calendar.Day = 7;
            int wf0 = wh.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
            var wr = new Rig(env, wh);
            var wn = wr.Cup.SettleStale(wh, wr.Cal, null);
            int wf = wh.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - wf0;
            bool restOk = cn == null && ch.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) == cf0 && mn == null && mf == d.Finish[2]
                          && wn != null && wf == d.Finish[3] && wh.Weekend.Entry == null && wh.Weekend.Board.Count == 1 && wn.Summary.Split(" · ").Count(x => x.Contains("finish bonus")) == 1;
            Check($"the catch-up (W6): an older build's entry, Saturday done and played (2-1; its paid line \"{text.Split('\n').FirstOrDefault(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal))}\" "
                  + $"saved with two numbers), is paid once at the next load (+{got} under {Ledger.WeekendFinish}, want {want}: \"{n1?.Summary}\"); again and after a reload nothing "
                  + $"({n2?.Summary ?? "nothing"}, {n3?.Summary ?? "nothing"}); a conceded one nothing ({cn?.Summary ?? "nothing"}); one mid-Saturday pays at round 3 only ({mf}, its load "
                  + $"{mn?.Summary ?? "nothing"}); one loaded the Monday after its 3-0: +{wf} then settled and dropped (\"{wn?.Summary}\")", payOk && restOk);
        }
        {
            // Fail safe (JAK-156 fix round): an older build's save (2-1 played, nothing paid, no weekend.finish) whose "weekendpaid" line has a
            // third number that is there but not a positive count reads as already paid: nothing at the next load, after a reload or a
            // turn, and the line re-saves with a third number 0 (settled). The same save without the third number is paid (the control).
            var d = env.Div("advanced");
            var a = new Rig(env, env.Save(salt: 0xC1));
            a.Enter("advanced");
            a.Play("WWL");
            var old = OldBuildSave(env.Text(a.P));
            var oldLine = old.Split('\n').FirstOrDefault(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal)) ?? "";
            int Earned(Profile q) => q.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
            var ctl = env.FromText(old);
            var ctlRig = new Rig(env, ctl);
            ctlRig.Cup.SettleStale(ctl, ctlRig.Cal, null);
            int control = Earned(ctl);
            var bad = new List<string>();
            foreach (var junk in new[] { "abc", "-5", "99999999999", "1.5", "0" })
            {
                var h = env.FromText(old.Replace(oldLine + "\n", $"{oldLine} {junk}\n"));
                var hr = new Rig(env, h);
                var n1 = hr.Cup.SettleStale(h, hr.Cal, null);
                hr.ToDay(hr.Day + 1);
                var h2 = env.Reload(h);
                var hr2 = new Rig(env, h2);
                hr2.Cup.SettleStale(h2, hr2.Cal, null);
                var line2 = env.Text(h2).Split('\n').FirstOrDefault(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal)) ?? "(none)";
                bool settled = h.Weekend.Entry == null || h.Weekend.Entry.FinishSettled;
                if (Earned(h) != 0 || Earned(h2) != 0 || (n1?.Finish ?? 0) != 0 || !settled || Ledger.Net(h2) != h2.Dp - Profile.StartingDp
                    || (h2.Weekend.Entry != null && (line2.Split(' ').Length != 4 || !line2.EndsWith(" 0", StringComparison.Ordinal))))
                    bad.Add($"\"{junk}\": {Ledger.WeekendFinish} {Earned(h)} then {Earned(h2)}, settled {settled}, re-saved \"{line2}\"");
            }
            Check($"a \"weekendpaid\" third number that isn't a positive count (abc, -5, 99999999999, 1.5, 0) on an older build's 2-1 reads as paid: no catch-up at the load, "
                  + $"a turn or a reload, re-saved with a third number 0 (the same save without it pays {control:N0}, want {d.Finish[2]:N0}){(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}",
                bad.Count == 0 && oldLine.Split(' ').Length == 3 && control == d.Finish[2]);
        }
        {
            // A deleted or shortened line on an entry already paid (JAK-156 fix round): a save that has earned weekend.finish is never
            // owed a catch-up, so a 2-1 paid at round 3 whose "weekendpaid" line is deleted, or cut back to two numbers, is not paid again.
            var a = new Rig(env, env.Save(salt: 0xC2));
            a.Enter("advanced");
            a.Play("WWL");
            var text = env.Text(a.P);
            int f0 = a.P.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
            var rows = new List<string>();
            bool ok = f0 == env.Div("advanced").Finish[2];
            foreach (var (what, edit) in new (string, Func<string, string>)[]
            {
                ("deleted", t => string.Join("\n", t.Split('\n').Where(l => !l.StartsWith("weekendpaid ", StringComparison.Ordinal)))),
                ("two numbers", OldPaidLines),
            })
            {
                var edited = edit(text);
                var h = env.FromText(edited);
                var hr = new Rig(env, h);
                var n1 = hr.Cup.SettleStale(h, hr.Cal, null);
                hr.ToDay(hr.Day + 1);
                int more = h.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - f0;
                rows.Add($"{what}: +{more}");
                ok &= edited != text && h.Weekend.Entry != null && more == 0 && (n1?.Finish ?? 0) == 0;
            }
            Check($"a 2-1 paid at round 3 ({f0:N0} under {Ledger.WeekendFinish}) with its \"weekendpaid\" line deleted or cut to two numbers gets no second bonus from the "
                  + $"catch-up ({string.Join(", ", rows)}; want +0)", ok);
        }
        {
            // Once an entry, at round 3 too (JAK-156 2.1): a save already marked paid mid-Saturday (a hand-edited or hostile "weekendpaid 0 0 777"
            // after round 2) plays round 3 played out and gets no second bonus: PaidFinish stays 777, nothing under weekend.finish, no part.
            var x = new Rig(env, env.Save(salt: 0xBE));
            x.Enter("advanced");
            x.Play("WW");
            var lines = env.Text(x.P).Split('\n').ToList();
            int at = lines.FindLastIndex(l => l.StartsWith("weekendtable ", StringComparison.Ordinal) || l.StartsWith("weekendseat ", StringComparison.Ordinal));
            bool hadPaid = lines.Any(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal));
            if (at >= 0) lines.Insert(at + 1, "weekendpaid 0 0 777");
            var xh = env.FromText(string.Join("\n", lines));
            int read = xh.Weekend.Entry?.PaidFinish ?? -1, xf0 = xh.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
            var xr = new Rig(env, xh);
            var xn = xr.Cup.SettleStale(xh, xr.Cal, null);
            var r3 = xr.Duel(0);
            var r3Paid = r3?.Paid;
            int again = xh.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - xf0;
            xr.Reload();
            int afterLoad = xr.P.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - xf0;
            bool done = xr.Entry?.Rounds?.Done == true || xr.P.Weekend.Entry == null;
            Check($"the finish bonus once an entry at round 3 too: a save marked paid mid-Saturday (\"weekendpaid 0 0 777\" after 2-0, read as {read}) plays round 3 "
                  + $"and earns {again} more under {Ledger.WeekendFinish} (want 0; {afterLoad} after a reload), PaidFinish {xr.P.Weekend.Entry?.PaidFinish.ToString() ?? "(dropped)"}, "
                  + $"news finish {r3Paid?.Finish ?? 0} (\"{r3Paid?.Summary ?? r3?.Reward.Summary}\")",
                !hadPaid && at >= 0 && read == 777 && xn == null && r3 != null && done && again == 0 && afterLoad == 0 && (r3Paid?.Finish ?? 0) == 0
                && (xr.P.Weekend.Entry == null || xr.P.Weekend.Entry.PaidFinish == 777) && !(r3?.Reward.Summary ?? "").Contains("Finish bonus"));
        }
    }

    // ---------------- 12. packs ----------------

    private static void Step12Packs(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 12. The prize packs (spec 6.6): owed at the counter, opened at price 0 from the stamped set:");
        var r = RunPath(env, "beginner", "WWWUWWW");
        var p = r.Rig.P;
        p.Collection.CommonestOf = c => env.Printings.Commonest(c, env.Cards.Get(c)?.Alias ?? 0);
        var set = env.Tournament.For(env.Div("beginner").Era)!;
        var owedSets = p.Weekend.Owed.Select(o => o.set).Distinct().ToList();
        int owed = p.Weekend.Owed.Count;
        int refund0 = p.DpEarned.GetValueOrDefault(Ledger.PackRefund), sell0 = p.DpEarned.GetValueOrDefault(Ledger.Sell), from = p.Collection.NextId;
        var opened = r.Rig.Cup.Collect(p, env.Tournament);
        var copies = p.Collection.All.Where(c => c.Id >= from).ToList();
        int wantPaid = Br("packs") ? 1 : 0;
        Check($"a title's {owed} packs owed from the stamped set ({string.Join(",", owedSets)} = {set.Info.Code}); Collect opens them all ({opened.Count}, {p.Weekend.Owed.Count} left) "
              + $"into {copies.Count} copies, every one Paid {wantPaid}; refund.pack +{p.DpEarned.GetValueOrDefault(Ledger.PackRefund) - refund0}",
            owed == 5 && owedSets.SequenceEqual(new[] { set.Info.Code }) && opened.Count == owed && p.Weekend.Owed.Count == 0 && copies.Count > 0
            && copies.All(c => c.Paid == wantPaid) && p.DpEarned.GetValueOrDefault(Ledger.PackRefund) == refund0);
        int sold = copies.Sum(c => SellDesk.Sell(p, c, _ => 0));
        int sellPrice = copies.Sum(c => p.Collection.SellPrice(c));
        Check($"every prize copy sells for 0 (sold {sold}, SellPrice {sellPrice}, the Sell desk: \"{(copies.Count > 0 ? SellDesk.Blocked(p, copies[0], _ => 0) : "-")}\"; {Ledger.Sell} +{p.DpEarned.GetValueOrDefault(Ledger.Sell) - sell0})",
            sold == 0 && sellPrice == 0 && p.DpEarned.GetValueOrDefault(Ledger.Sell) == sell0);
        {
            // The same seeds open the same cards; a pack whose set isn't on the shelf stays owed; 300 packs at price 0: no 4th copy pays.
            var a = RunPath(env, "beginner", "WWWUWWW").Rig;
            var b = RunPath(env, "beginner", "WWWUWWW").Rig;
            string Cards(List<List<(Pull pull, bool isNew, Added added)>> x) => string.Join(",", x.SelectMany(y => y).Select(y => y.pull.Code));
            var ca = Cards(a.Cup.Collect(a.P, env.Tournament));
            a.P.Weekend.Owed.Add((7u, "NO-SUCH-SET"));
            var none = a.Cup.Collect(a.P, env.Tournament);
            var cb = Cards(b.Cup.Collect(b.P, env.Tournament));
            var q = env.Save(salt: 0xC1);
            int refund = 0, notKept = 0, dp = 0;
            for (int k = 0; k < 300; k++)
                foreach (var x in q.OpenPack(set, new Random(k), 0, out var rf)) { refund += rf; if (!x.added.Kept) { notKept++; dp += x.added.Dp; } }
            Check($"the same entry opens the same cards ({ca == cb}); a pack whose set isn't on the shelf stays owed ({none.Count} opened, {a.P.Weekend.Owed.Count} owed); "
                  + $"300 packs at price 0: {notKept} 4th copies turned into {dp} DP, refund {refund}",
                ca == cb && ca.Length > 0 && none.Count == 0 && a.P.Weekend.Owed.Count == 1 && notKept > 0 && dp == 0 && refund == 0 && q.DpEarned.GetValueOrDefault(Ledger.PackRefund) == 0);
        }
        {
            // Grading a prize copy then selling it: the fee goes into Paid; the sale is at most half the fee: never DP back.
            var g = RunPath(env, "master", "WWWUWWW").Rig;
            g.P.Collection.CommonestOf = c => env.Printings.Commonest(c, env.Cards.Get(c)?.Alias ?? 0);
            int from2 = g.P.Collection.NextId;
            g.Cup.Collect(g.P, env.Tournament);
            var copies2 = g.P.Collection.All.Where(c => c.Id >= from2).OrderByDescending(c => g.P.Collection.Value(c)).Take(12).ToList();
            int fees = 0, back = 0;
            foreach (var c in copies2)
            {
                int dp0 = g.P.Dp;
                GradingDesk.Submit(g.P, c, express: true, _ => 0);
                fees += dp0 - g.P.Dp;
                c.Slab = 10;
                g.P.Collection.Resort(c.Code);
                back += SellDesk.Sell(g.P, c, _ => 0);
            }
            Check($"a prize copy graded (to a 10) and sold never makes DP: {copies2.Count} of the Master title's most valuable copies, fees {fees}, back {back} (net {back - fees})",
                copies2.Count > 0 && back - fees < 0 && back * 2 <= fees);
        }
    }

    // ---------------- 13. live ----------------

    private static void Step13Live(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 13. A duel left mid-way (spec 6.7, LiveDuels):");
        {
            var rig = new Rig(env, env.Save(salt: 0xD1));
            rig.Enter("novice");
            rig.Duel(0);
            int spent0 = rig.Cal.Spent, duels0 = rig.P.Calendar.DuelsToday;
            var lines = env.Text(rig.P);
            bool quit = rig.Quit();
            var t = rig.Entry?.Rounds.TableOf(1, 0);
            var line = rig.LastLive;
            int wantSpent = Br("live") ? spent0 + 1 : spent0;
            Check($"quit mid-round 2, relaunched: settled as a lost, unplayed round ({quit}; winner {(t == null ? "-" : t.Winner == 0 ? "you" : "them")}, played {t?.Played}); no time "
                  + $"({spent0} -> {rig.Cal.Spent}, want {wantSpent}), no counted duel ({duels0} -> {rig.P.Calendar.DuelsToday}), no EXP ({line?.Reward.Exp}); the live line cleared "
                  + $"({rig.P.LiveDuel == null}); a mode for the Scorebook ({LiveDuels.ModeOf(LiveDuels.Weekend)})",
                quit && t != null && t.Winner != 0 && !t.Played && rig.Cal.Spent == wantSpent && rig.P.Calendar.DuelsToday == duels0 && line != null && line.Reward.Exp == 0
                && rig.P.LiveDuel == null && LiveDuels.ModeOf(LiveDuels.Weekend) == CareerMode.Weekend && rig.Cup.CurrentMatch(rig.P) == 2);
            int dpA = rig.P.Dp, owedA = rig.P.Weekend.Owed.Count, boardA = rig.P.Weekend.Board.Count;
            string tablesA = Tables(rig.Entry!.Rounds);
            var again = LiveDuels.Settle(rig.P, env.Circuits, env.Library, env.Guests, weekend: rig.Cup);
            rig.P.LiveDuel = new LiveDuel { Kind = LiveDuels.Weekend, Event = 1, Match = -1 };
            var moved = LiveDuels.Settle(rig.P, env.Circuits, env.Library, env.Guests, weekend: rig.Cup);
            bool same = rig.P.Dp == dpA && rig.P.Weekend.Owed.Count == owedA && rig.P.Weekend.Board.Count == boardA && Tables(rig.Entry!.Rounds) == tablesA;
            Check($"settled once: no live line, nothing ({again == null}); a live line whose match moved on (round 2 again): nothing ({moved == null}, round 3 still yours: {rig.Cup.CurrentMatch(rig.P)}); "
                  + $"DP {dpA} -> {rig.P.Dp}, owed packs {owedA} -> {rig.P.Weekend.Owed.Count}, board {boardA} -> {rig.P.Weekend.Board.Count}, the tables unchanged ({Tables(rig.Entry!.Rounds) == tablesA})",
                again == null && moved == null && rig.Cup.CurrentMatch(rig.P) == 2 && rig.P.LiveDuel == null && same);
        }
        {
            // A cut duel left mid-way: that game lost (a best-of-three final goes on); the line "liveduel weekend 11 -1 0 0 -".
            var rig = new Rig(env, env.Save(salt: 0xD2));
            rig.Enter("novice");
            rig.Play("WWWUW");
            int m = rig.Cup.CurrentMatch(rig.P);
            rig.Cup.StartYours(rig.P);
            rig.P.LiveDuel = new LiveDuel { Kind = LiveDuels.Weekend, Event = m, Match = -1 };
            var text = env.Text(rig.P);
            bool hasLine = text.Split('\n').Any(l => l.StartsWith($"liveduel weekend {m} -1", StringComparison.Ordinal));
            rig.Reload();
            var s = LiveDuels.Settle(rig.P, env.Circuits, env.Library, env.Guests, weekend: rig.Cup);
            var e = rig.Entry!;
            int cm = m - WeekendCup.CutMatchBase;
            Check($"a final game left mid-way (match {m}, saved as \"liveduel weekend {m} -1 ...\": {hasLine}): that game lost ({e.CutGamesA[cm]}-{e.CutGamesB[cm]}), the final goes on "
                  + $"(your match {rig.Cup.CurrentMatch(rig.P)}); settled: {s?.Summary}",
                hasLine && s != null && e.CutGamesA[cm] + e.CutGamesB[cm] == 1 && rig.Cup.CurrentMatch(rig.P) == m && !e.Cut!.Done);
        }
        {
            // No cup to settle on (the calendar or weekend.txt off): the live line is kept untouched for a later load.
            var rig = new Rig(env, env.Save(salt: 0xD3));
            rig.Enter("novice");
            rig.Cup.StartYours(rig.P);
            rig.P.LiveDuel = new LiveDuel { Kind = LiveDuels.Weekend, Event = 0, Match = -1 };
            var s = LiveDuels.Settle(rig.P, env.Circuits, env.Library, env.Guests);
            Check($"a live cup duel with no cup to settle it on is kept untouched ({s == null}, live line kept: {rig.P.LiveDuel != null}, round 1 still yours: {rig.Cup.CurrentMatch(rig.P) == 0})",
                s == null && rig.P.LiveDuel != null && rig.Cup.CurrentMatch(rig.P) == 0);
        }
        // Deck Whisperer's runs (SECRETS-R2-SPEC 2.2): the entered deck's ends, not the one picked since. Its list is known by the live line's
        // hash, or (an older save) by the entered name's deck line; a deck renamed before it was entered has no line, only the hash.
        {
            var career = Accomplishments.Load(env.CampaignDir);
            const uint entered = 0xE17E4ED1, other = 0x07E40002;
            foreach (var (what, line, hash) in new[] { ("its hash saved", "entered", entered), ("no hash saved", "entered", 0u), ("renamed before it was entered, its hash saved", "old name", entered) })
            {
                var p = env.Save(salt: 0xD4);
                foreach (var (name, h) in new[] { (line, entered), ("other", other) })
                {
                    p.Career.Decks[name] = new CareerDeck { Name = name, Hash = h, Duels = 9, Wins = 9 };
                    p.Career.Totals[CareerStats.DeckRunKey(h)] = 9;
                }
                var rig = new Rig(env, p);
                bool inCup = rig.Enter("novice", "entered") != null;
                rig.P.Deck = "other";
                bool quit = rig.Quit(career, hash);
                int run = rig.P.Career.Total(CareerStats.DeckRunKey(entered)), kept = rig.P.Career.Total(CareerStats.DeckRunKey(other));
                int left = rig.P.Career.Decks.TryGetValue("entered", out var d) ? d.Duels : 0, others = rig.P.Career.Decks["other"].Duels, want = line == "entered" ? 10 : 1;
                Check($"a cup duel quit with another deck picked since, {what} ({inCup}, {quit}): the entered deck's run {run}, the picked one's {kept} (want 0, 9); the duel counted on the entered deck ({left}, want {want}; the other {others}, want 9)",
                    inCup && quit && rig.LastLive?.Career != null && run == 0 && kept == 9 && left == want && others == 9);
            }
        }
    }

    // ---------------- 14. save ----------------

    private static void Step14Save(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 14. The save (spec 9):");
        // A finished week on the board with packs owed, then a Master entry mid-final with a game won, a duel live: every section 9 line.
        var first = RunPath(env, "beginner", "WWWUWWW");
        var rig = new Rig(env, first.Rig.P);
        rig.ToDay(12);
        rig.Enter("master", "my deck with  two spaces");
        rig.Play("WWLUW");
        rig.Duel(0);
        rig.Cup.StartYours(rig.P);
        rig.P.LiveDuel = new LiveDuel { Kind = LiveDuels.Weekend, Event = rig.Cup.CurrentMatch(rig.P), Match = -1 };
        var a = env.Text(rig.P);
        var q = env.FromText(a);
        var b = env.Text(q);
        var keys = new[] { "weekend ", "weekendprize ", "weekendseat ", "weekendtable ", "weekendcut ", "weekendpaid ", "weekendlive ", "weekendowed ", "weekendboard ", "liveduel weekend " };
        var lines = a.Split('\n');
        var counts = keys.Select(k => (k: k.Trim(), n: lines.Count(l => l.StartsWith(k, StringComparison.Ordinal)))).ToList();
        bool same = Br("save") ? a != b : a == b;
        Check($"every line of section 9 round-trips byte for byte ({counts.Count(c => c.n > 0)} of {keys.Length} kinds written: {string.Join(", ", counts.Select(c => $"{c.k} {c.n}"))}); "
              + $"the deck name with spaces kept (\"{q.Weekend.Entry?.Deck}\"); the same match next ({new WeekendCup(env.Block, env.Circuits, env.Library, env.Ratings).CurrentMatch(q)})",
            same && counts.All(c => c.n > 0) && counts.First(c => c.k == "weekendseat").n == 8 && q.Weekend.Entry?.Deck == "my deck with  two spaces"
            && new WeekendCup(env.Block, env.Circuits, env.Library, env.Ratings).CurrentMatch(q) == rig.Cup.CurrentMatch(rig.P));
        {
            // JAK-156: "weekendpaid <dp> <packs> <finish>" (the third number only when a finish bonus was paid); an older build's two-number
            // line reads PaidFinish 0 and re-saves byte for byte as it was.
            var e = rig.Entry!;
            var paidLine = lines.FirstOrDefault(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal)) ?? "";
            var old = OldPaidLines(a);
            var oq = env.FromText(old);
            var oldLine = old.Split('\n').FirstOrDefault(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal)) ?? "";
            int wantFinish = env.Div("master").Finish[2];
            Check($"the paid line carries the finish bonus as a third number (\"{paidLine}\", PaidFinish {e.PaidFinish}, read back {q.Weekend.Entry?.PaidFinish}); an older build's two-number line "
                  + $"(\"{oldLine}\") loads with PaidFinish {oq.Weekend.Entry?.PaidFinish}, PaidDp {oq.Weekend.Entry?.PaidDp} kept, and re-saves byte for byte ({env.Text(oq) == old})",
                paidLine == $"weekendpaid {e.PaidDp} {e.PaidPacks} {e.PaidFinish}" && e.PaidFinish == wantFinish && q.Weekend.Entry?.PaidFinish == wantFinish
                && oldLine == $"weekendpaid {e.PaidDp} {e.PaidPacks}" && oq.Weekend.Entry?.PaidFinish == 0 && oq.Weekend.Entry?.PaidDp == e.PaidDp && env.Text(oq) == old);
        }
        {
            var blank = new Profile();
            var t1 = env.Text(blank);
            var t2 = env.Text(env.FromText(t1));
            var older = env.FromText(string.Join("\n", lines.Where(l => !l.StartsWith("weekend", StringComparison.Ordinal) && !l.StartsWith("liveduel weekend", StringComparison.Ordinal))));
            var orig = rig.P.Dp;
            Check($"a default state writes nothing (no weekend line: {!t1.Contains("weekend")}; re-saves byte for byte: {t1 == t2}); an older-build save (the lines dropped) loads with "
                  + $"nothing owed or running ({older.Weekend.IsDefault}, live {older.LiveDuel?.Kind ?? "none"}, DP {older.Dp} = {orig})",
                !t1.Contains("weekend") && t1 == t2 && older.Weekend.IsDefault && older.LiveDuel == null && older.Dp == orig);
        }
        {
            var hostile = new (string what, Func<string, string> make)[]
            {
                ("seat lines short", s => s + "weekendseat 3 x\n"),
                ("only 7 seats", s => string.Join("\n", s.Split('\n').Where(l => !l.StartsWith("weekendseat 7 ", StringComparison.Ordinal)))),
                ("a seat out of range", s => s + "weekendseat 40 kit deck 1500\n"),
                ("two you seats", s => s.Replace("weekendseat 3 ", "weekendseat 3 you - 0\nweekendseat 99 ")),
                ("a table short", s => s + "weekendtable 1 2 3\n"),
                ("a table out of range", s => s + "weekendtable 9 9 9 9 9 9\n"),
                ("a table with a winner not at it", s => s + "weekendtable 2 0 0 1 5 1\n"),
                ("negative pay", s => s + "weekendpaid -500 -3\n"),
                ("negative board and owed", s => s + "weekendboard -3 x -1 y\nweekendowed -5 X\n"),
                ("negative live", s => s + "weekendlive -7 -2\n"),
                ("garbage", s => s + "weekend\nweekendzzz 1 2\nweekendseat x y z w\nweekendcut a b c d e\nweekendprize\n"),
                ("a cut line out of range", s => s + "weekendcut 7 7 7 7 7\nweekendcut 2 99 9 9 9\n"),
                ("a table doubled", s => s + string.Join("\n", s.Split('\n').Where(l => l.StartsWith("weekendtable 0 ", StringComparison.Ordinal))) + "\n"),
                ("the entry line doubled", s => s + s.Split('\n').First(l => l.StartsWith("weekend ", StringComparison.Ordinal)) + "\n"),
                ("a future week", s => string.Join("\n", s.Split('\n').Select(l => l.StartsWith("weekend weekend-cup ", StringComparison.Ordinal) ? "weekend weekend-cup 99999 699993 master 5 future deck" : l))),
                ("a huge day", s => s.Replace("weekend weekend-cup 1 12", "weekend weekend-cup 1 999999999")),
                ("an unknown block and room", s => s.Replace("weekend weekend-cup 1 12 master", "weekend nope 1 12 nowhere")),
            };
            var bad = new List<string>();
            foreach (var (what, make) in hostile)
            {
                try
                {
                    var h = env.FromText(make(a));
                    int dp0 = h.Dp, owed0 = h.Weekend.Owed.Count, entry0 = h.DpSpent.GetValueOrDefault(Ledger.WeekendEntry);
                    var hr = new Rig(env, h);
                    hr.Cup.SettleStale(h, hr.Cal, null);
                    hr.Cup.CurrentMatch(h);
                    hr.Cup.YourNext(h, hr.Cal);
                    hr.Cup.InProgress(h, hr.Cal, env.Block.RoundsEventId);
                    LiveDuels.Settle(h, env.Circuits, env.Library, env.Guests, weekend: hr.Cup);
                    hr.ToDay(h.Calendar.Day + 3);
                    env.Text(h);
                    if (Ledger.Net(h) != h.Dp - Profile.StartingDp) bad.Add($"{what}: the ledger doesn't balance");
                    // Past the entry's week every edit is settled and gone: the cup never pays more than the room's 1st and its top finish
                    // bonus (a hand-lowered "weekendpaid" line is paid up to the placement again, and, read as an older build's line, the
                    // catch-up's finish bonus: at most the lists once), never takes DP or packs back, and the next Saturday can be entered.
                    int maxMore = env.Div("master").Pay[0] + env.Div("master").Finish[^1];
                    if (h.Weekend.Entry != null) bad.Add($"{what}: the entry is still on the save past its week ({h.Weekend.Entry.Block} {h.Weekend.Entry.Division} week {h.Weekend.Entry.Week})");
                    if (h.Dp < dp0 || h.Dp - dp0 > maxMore) bad.Add($"{what}: DP {dp0} -> {h.Dp} (at most +{maxMore})");
                    if (h.Weekend.Owed.Count < owed0) bad.Add($"{what}: owed packs {owed0} -> {h.Weekend.Owed.Count}");
                    if (what.StartsWith("an unknown block", StringComparison.Ordinal) && (h.Dp != dp0 || h.Weekend.Owed.Count != owed0)) bad.Add($"{what}: an orphan paid something (DP {dp0} -> {h.Dp}, owed {owed0} -> {h.Weekend.Owed.Count})");
                    int sat = h.Calendar.Day + ((Saturday - hr.Cal.Weekday) % 7 + 7) % 7;
                    hr.ToDay(sat);
                    if (hr.Enter("master") == null) bad.Add($"{what}: the next Saturday can't be entered (\"{hr.Cup.EnterBlocked(h, hr.Cal, env.Div("master"), "my deck")}\")");
                    else if (h.DpSpent.GetValueOrDefault(Ledger.WeekendEntry) != entry0 + env.Div("master").Entry) bad.Add($"{what}: the next entry's fee isn't charged once");
                }
                catch (Exception ex) { bad.Add($"{what}: threw {ex.GetType().Name}: {ex.Message}"); }
            }
            Check($"{hostile.Length} hostile edits (wrong counts, out of range, negative, garbage, doubled lines, a future week, a huge day, an unknown block) load, settle, play "
                  + $"and save without a throw; past the entry's week each is gone, no DP or pack taken back, at most the room's 1st pay added (an orphan: nothing), and the next Saturday "
                  + $"can be entered{(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}", bad.Count == 0);
        }
    }

    // ---------------- 15. seam ----------------

    /// <summary>A second weekend event (a stand-in for the Regional Season): claims the given weeks, holds when told.</summary>
    internal sealed class FakeSeason : IWeekendEvent
    {
        private readonly HashSet<int> _weeks;
        public bool Holds;
        public int DayStarts;
        public FakeSeason(params int[] weeks)
        {
            _weeks = new HashSet<int>(weeks);
            Block = WeekendSchedule.Parse(SpecText.Replace("weekend: weekend-cup", "weekend: season").Replace("name: Weekend Cup", "name: Season")).Blocks[0];
        }
        public WeekendBlock Block { get; }
        public bool ClaimsWeek(Profile profile, int week) => _weeks.Contains(week);
        public bool InProgress(Profile profile, GameCalendar? calendar, string eventId) => Holds && (eventId == Block.RoundsEventId || eventId == Block.CutEventId);
        public WeekendNews? OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Matchups? matchups) { DayStarts++; return null; }
    }

    private static void Step15Seam(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 15. The seam for the Regional Season (spec 6.10):");
        var p = env.Save(salt: 0xF1);
        var season = new FakeSeason(3);
        var rig = new Rig(env, p, null, null, season);
        var w3 = rig.Slot.For(p, 3);
        var w4 = rig.Slot.For(p, 4);
        var w2 = rig.Slot.For(p, 2);
        IWeekendEvent want3 = Br("seam") ? rig.Cup : season;
        Check($"a second weekend event that claims week 3 hides the cup that week only (week 2: {w2?.Block.Id}, week 3: {w3?.Block.Id}, week 4: {w4?.Block.Id})",
            w3 == want3 && w4 == rig.Cup && w2 == rig.Cup);
        season.Holds = true;
        bool seasonHolds = CalendarEvents.InProgress(p, env.Circuits, env.Library, season.Block.RoundsEventId, rig.Slot, rig.Cal);
        bool cupHolds = CalendarEvents.InProgress(p, env.Circuits, env.Library, env.Block.RoundsEventId, rig.Slot, rig.Cal);
        bool noSlot = CalendarEvents.InProgress(p, env.Circuits, env.Library, season.Block.RoundsEventId);
        rig.CloseUp();
        Check($"the slot routes a calendar event id to its owner (the season's rounds hold: {seasonHolds}; the cup's, not entered: {cupHolds}; no slot: {noSlot}) and every event "
              + $"settles at a turn ({season.DayStarts} day starts)", seasonHolds && !cupHolds && !noSlot && season.DayStarts == 1 && rig.Slot.Owner(env.Block.CutEventId) == rig.Cup);
        var two = WeekendSchedule.Parse(SpecText + "\n" + SpecText.Replace("weekend: weekend-cup", "weekend: season").Replace("name: Weekend Cup", "name: Season"));
        var evs = two.CalendarEvents();
        Check($"a second block is two more calendar events and no calendar code ({evs.Count}: {string.Join(", ", evs.Select(e => e.Id))}); blocks in file order",
            two.Problems.Count == 0 && evs.Count == 4 && two.Blocks.Select(b => b.Id).SequenceEqual(new[] { "weekend-cup", "season" }) && evs.All(e => e.HoldsFromEntry && !e.Resumes));
    }

    // ---------------- 16. stage2 ----------------

    private static void Step16Stage2(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 16. Stage 2 and the Scorebook (spec 6.8):");
        var accText = File.ReadAllText(Path.Combine(env.CampaignDir, "accomplishments.txt"));
        var data = Accomplishments.Parse(accText);
        var table = data.Find("weekend-table");
        var onlyWeekend = Accomplishments.Parse(Regex.Replace(accText, @"won mode:locals,alley,bracket,ladder,weekend", "won mode:weekend"));
        var typo = Accomplishments.Parse(Regex.Replace(accText, @"won mode:locals,alley,bracket,ladder,weekend", "won mode:weekendz"));
        // Modes are appended, never inserted (DAYTIME-SPEC trap 13; CAPSULE-BUILD-SPEC 3.7 appends Capsule after Weekend): saves and data name a mode by
        // its lower-case name, not its number, but appending keeps every older number stable for anything that ever does.
        var modes = Enum.GetValues<CareerMode>();
        Check($"mode:weekend is valid data (accomplishments.txt {data.Problems.Count} problems; \"won mode:weekend\" alone {onlyWeekend.Problems.Count}; \"mode:weekendz\" {typo.Problems.Count}); "
              + $"CareerMode.Capsule is last, Weekend second to last (appended in order: {string.Join(",", modes.Select(m => $"{m}={(int)m}"))}); "
              + $"the Weekend Table needs it ({accText.Contains("won mode:locals,alley,bracket,ladder,weekend")})",
            data.Problems.Count == 0 && table != null && onlyWeekend.Problems.Count == 0 && typo.Problems.Count > data.Problems.Count
            && modes.Length >= 2 && modes[^1] == CareerMode.Capsule && modes[^2] == CareerMode.Weekend && (int)CareerMode.Weekend == 10 && (int)CareerMode.Road == 9
            && accText.Contains("won mode:locals,alley,bracket,ladder,weekend"));
        {
            var careerData = Accomplishments.Load(env.CampaignDir);
            var p = env.Save(salt: 0xE1);
            var f = new CalendarTest.Challenges(p, careerData, env.Base, env.Circuits, env.Library, env.Scratch, env.Cards);
            f.Force("weekend-table");
            f.Single(true, "c1", "Deck W", mode: CareerMode.Circuit);
            var circuitNo = f.State("weekend-table");
            f.Single(true, "w1", "Deck W", mode: CareerMode.Weekend);
            var cupWin = f.State("weekend-table");
            var want = Br("stage2") ? Accomplishments.ChallengeState.Open : Accomplishments.ChallengeState.Paid;
            Check($"the Weekend Table on a Saturday: a circuit win leaves it {circuitNo}; a cup win meets it ({cupWin})", circuitNo == Accomplishments.ChallengeState.Open && cupWin == want);
        }
        {
            // A title's result sets BigEvent (the caller passes result.Title): Big Week met by the title, not by a final lost.
            var careerData = Accomplishments.Load(env.CampaignDir);
            var won = RunPath(env, "beginner", "WWWUWWW");
            var lost = RunPath(env, "beginner", "WWWUWLL");
            var title = won.Rig.Results.LastOrDefault();
            var finalLost = lost.Rig.Results.LastOrDefault();
            var p = env.Save(salt: 0xE2);
            var f = new CalendarTest.Challenges(p, careerData, env.Base, env.Circuits, env.Library, env.Scratch, env.Cards);
            f.Single(true, "w1", "Deck W", mode: CareerMode.Weekend, big: finalLost?.Title ?? false);
            var afterLoss = f.State("big-week");
            f.Single(true, "w2", "Deck W", mode: CareerMode.Weekend, big: title?.Title ?? false);
            var afterTitle = f.State("big-week");
            Check($"a title's result says Title ({title?.Title}, events {string.Join(",", title?.Events ?? new List<string>())}; a final lost: {finalLost?.Title}); as BigEvent it meets Big Week "
                  + $"(after the lost final {afterLoss}, after the title {afterTitle})",
                title != null && title.Title && title.Events.Contains(WeekendCup.TitleEvent) && finalLost != null && !finalLost.Title
                && afterLoss == Accomplishments.ChallengeState.Open && afterTitle != Accomplishments.ChallengeState.Open);
        }
    }

    // ---------------- 17. wiring ----------------

    /// <summary>A Unity file and an engine file are told apart by these names (the engine's are in src/Ygo.Engine; every other is Unity's).</summary>
    internal const string StateWeekend = "CampaignState.Weekend.cs", StateCalendar = "CampaignState.Calendar.cs", StateMain = "CampaignState.cs",
        DuelWeekend = "DuelController.Weekend.cs", CupFile = "WeekendCup.cs", LiveFile = "LiveDuels.cs";

    /// <summary>A receiver that names the cup or the weekend (Cup, _cup, weekendCup, Weekend!, _weekends, WeekendSlot...).</summary>
    private const string Recv = @"(?<recv>[A-Za-z_][\w]*(?:[!?]?\.[A-Za-z_]\w*)*)[!?]?";

    private static readonly Regex EnterRx = new Regex(Recv + @"\s*\.\s*Enter\b", RegexOptions.Compiled);
    private static readonly Regex CollectRx = new Regex(Recv + @"\s*\.\s*Collect\b", RegexOptions.Compiled);
    private static readonly Regex DayStartRx = new Regex(Recv + @"\s*\.\s*OnDayStarted\b", RegexOptions.Compiled);
    private static readonly Regex RecordRx = new Regex(@"\bRecordYours\b", RegexOptions.Compiled);
    private static readonly Regex StaleRx = new Regex(@"\bSettleStale\b", RegexOptions.Compiled);
    private static readonly Regex LedgerRx = new Regex(@"\bLedger\s*\.\s*(WeekendEntry|WeekendFinish|Weekend)\b", RegexOptions.Compiled);
    private static readonly Regex StateRx = new Regex(@"\.\s*Weekend\s*\.\s*Entry\s*=(?!=)|\.\s*Weekend\s*\.\s*(Owed|Board)\s*\.\s*(Add|AddRange|Insert|Remove\w*|Clear)\s*\(|\.\s*Weekend\s*=(?!=)|\bOwed\s*\.\s*(Add|AddRange|Insert)\s*\(|\bBoard\s*\.\s*Add\s*\(\s*\(",
        RegexOptions.Compiled);
    private static readonly Regex BracketRx = new Regex(@"\.\s*Bracket\b(?!\s*\()", RegexOptions.Compiled);
    private static readonly Regex HiddenRx = new Regex(@"\busing\s+static\s+[\w.]*\b(WeekendCup|WeekendSlot|WeekendState)\s*;|\busing\s+\w+\s*=\s*[\w.]*\b(WeekendCup|WeekendSlot|WeekendState)\s*;", RegexOptions.Compiled);

    private static bool Cupish(string recv) => Regex.IsMatch(recv, @"(?i)(cup|weekend|slot)") && !Regex.IsMatch(recv, @"(?i)(librarycup|tagcup|cupduel|cups?\[)");

    /// <summary>A declaration line (public/private/internal/protected before the name on its line).</summary>
    private static bool IsDecl(string text, int at)
    {
        int ls = text.LastIndexOf('\n', Math.Max(0, at - 1)) + 1;
        var before = text.Substring(ls, at - ls);
        return Regex.IsMatch(before, @"\b(public|private|internal|protected)\b[^=;{(]*$");
    }

    private static int LineOf(string text, int at) => text.Take(at).Count(c => c == '\n') + 1;

    /// <summary>
    /// Step 17's scan: <paramref name="ui"/> every unity/Assets/Scripts .cs file by name (*Check.cs aside), <paramref name="engine"/> every
    /// src/Ygo.Engine .cs file by name. Every call site of the cup's money and result paths is classified; a site on no list is a finding.
    /// Kinds: enter, collect, record, settle, ledger, state, bracket, branch, hidden, missing. Empty when every rule holds.
    /// </summary>
    internal static List<CalendarTest.Finding> WeekendFindings(IReadOnlyDictionary<string, string> ui, IReadOnlyDictionary<string, string> engine)
    {
        var found = new List<CalendarTest.Finding>();
        var all = ui.Select(kv => (file: kv.Key, text: LedgerCheck.CodeOnly(kv.Value), unity: true))
            .Concat(engine.Select(kv => (file: kv.Key, text: LedgerCheck.CodeOnly(kv.Value), unity: false))).ToList();
        var settleHomes = new[] { StateCalendar, StateMain, StateWeekend };
        int enterHome = 0, collectHome = 0, recordDuel = 0, recordLive = 0, settleHome = 0, dayStartHome = 0;
        foreach (var (file, text, unity) in all)
        {
            string where = unity ? file : "engine " + file;
            if (HiddenRx.Match(text) is { Success: true } h) found.Add(new CalendarTest.Finding("hidden", file, $"{where}: \"{h.Value.Trim()}\" hides the cup's call sites"));
            foreach (Match m in EnterRx.Matches(text))
            {
                if (!Cupish(m.Groups["recv"].Value) || IsDecl(text, m.Index)) continue;
                if (unity && file == StateWeekend) { enterHome++; continue; }
                found.Add(new CalendarTest.Finding("enter", file, $"{where}:{LineOf(text, m.Index)}: {m.Value.Trim()} outside {StateWeekend}"));
            }
            foreach (Match m in CollectRx.Matches(text))
            {
                if (!Cupish(m.Groups["recv"].Value) || IsDecl(text, m.Index)) continue;
                if (unity && file == StateWeekend) { collectHome++; continue; }
                found.Add(new CalendarTest.Finding("collect", file, $"{where}:{LineOf(text, m.Index)}: {m.Value.Trim()} outside {StateWeekend}"));
            }
            foreach (Match m in RecordRx.Matches(text))
            {
                if (IsDecl(text, m.Index)) continue;
                // RecordYours of the Locals bracket (Brackets.RecordYours, or unqualified inside Brackets.cs) is another method; every other is the cup's.
                int ls = text.LastIndexOf('\n', Math.Max(0, m.Index - 1)) + 1;
                var head = text.Substring(ls, m.Index - ls);
                if (Regex.IsMatch(head, @"\bBrackets\s*\.\s*$")) continue;
                if (!unity && file == "Brackets.cs" && !Regex.IsMatch(head, @"\.\s*$")) continue;
                if (unity && file == DuelWeekend) { recordDuel++; continue; }
                if (!unity && file == LiveFile) { recordLive++; continue; }
                found.Add(new CalendarTest.Finding("record", file, $"{where}:{LineOf(text, m.Index)}: RecordYours outside {DuelWeekend} and the engine's {LiveFile}"));
            }
            foreach (Match m in StaleRx.Matches(text))
            {
                if (IsDecl(text, m.Index)) continue;
                if (unity && settleHomes.Contains(file)) { settleHome++; continue; }
                found.Add(new CalendarTest.Finding("settle", file, $"{where}:{LineOf(text, m.Index)}: SettleStale outside {string.Join(", ", settleHomes)}"));
            }
            foreach (Match m in DayStartRx.Matches(text))
            {
                if (!Cupish(m.Groups["recv"].Value) || IsDecl(text, m.Index)) continue;
                if (unity && settleHomes.Contains(file)) { dayStartHome++; continue; }
                found.Add(new CalendarTest.Finding("settle", file, $"{where}:{LineOf(text, m.Index)}: the weekend's OnDayStarted outside {string.Join(", ", settleHomes)}"));
            }
            foreach (Match m in LedgerRx.Matches(text))
                if (unity || file != CupFile) found.Add(new CalendarTest.Finding("ledger", file, $"{where}:{LineOf(text, m.Index)}: {m.Value.Trim()} outside the engine's {CupFile}"));
            foreach (Match m in StateRx.Matches(text))
                if (unity || file != CupFile) found.Add(new CalendarTest.Finding("state", file, $"{where}:{LineOf(text, m.Index)}: a write of Profile.Weekend ({m.Value.Trim()}) outside the engine's {CupFile}"));
            if (!unity && file == CupFile)
                foreach (Match m in BracketRx.Matches(text))
                    found.Add(new CalendarTest.Finding("bracket", file, $"engine {file}:{LineOf(text, m.Index)}: reads {m.Value.Trim()} (the cup is never Profile.Bracket)"));
        }
        // The cup's branch in DuelController.Weekend.cs: a career context with Mode Weekend, the day's event, BigEvent on a title; EventFor read
        // before RecordYours (in the same method).
        var missing = new List<string>();
        if (!ui.ContainsKey(StateWeekend)) missing.Add($"missing file {StateWeekend}");
        else
        {
            if (enterHome == 0) missing.Add($"{StateWeekend} calls no cup Enter");
            if (collectHome == 0) missing.Add($"{StateWeekend} calls no cup Collect");
        }
        if (!ui.ContainsKey(DuelWeekend)) missing.Add($"missing file {DuelWeekend}");
        else if (recordDuel == 0) missing.Add($"{DuelWeekend} calls no RecordYours");
        if (settleHome == 0) missing.Add($"no SettleStale call at load in {string.Join(", ", settleHomes)}");
        if (dayStartHome == 0) missing.Add($"no weekend OnDayStarted call at the turn in {string.Join(", ", settleHomes)}");
        if (!engine.ContainsKey(LiveFile) || recordLive == 0) missing.Add($"the engine's {LiveFile} calls no RecordYours");
        if (missing.Count > 0) found.Add(new CalendarTest.Finding("missing", "wired", "not wired yet: " + string.Join("; ", missing)));
        if (ui.TryGetValue(DuelWeekend, out var duel))
        {
            var code = LedgerCheck.CodeOnly(duel);
            var rec = RecordRx.Match(code);
            if (rec.Success)
            {
                var (start, end) = Method(code, rec.Index);
                var body = code.Substring(start, end - start);
                int at = rec.Index - start;
                int ev = Regex.Match(body, @"\bEventFor\s*\(").Success ? Regex.Match(body, @"\bEventFor\s*\(").Index : -1;
                if (ev < 0 || ev > at) found.Add(new CalendarTest.Finding("branch", DuelWeekend, $"{DuelWeekend}: EventFor( is not read before RecordYours in its method (trap 14)"));
                var after = body.Substring(at);
                var afterDuel = Regex.Match(after, @"\bAfterDuel\s*\(");
                if (!afterDuel.Success) found.Add(new CalendarTest.Finding("branch", DuelWeekend, $"{DuelWeekend}: no AfterDuel( after RecordYours"));
                else
                {
                    var call = after.Substring(afterDuel.Index, Math.Min(after.Length - afterDuel.Index, 600));
                    if (!Regex.IsMatch(body, @"CareerMode\s*\.\s*Weekend\b")) found.Add(new CalendarTest.Finding("branch", DuelWeekend, $"{DuelWeekend}: the career context isn't Mode CareerMode.Weekend"));
                    if (!Regex.IsMatch(call, @"\bdayEvent\s*:")) found.Add(new CalendarTest.Finding("branch", DuelWeekend, $"{DuelWeekend}: AfterDuel passes no dayEvent:"));
                    if (!Regex.IsMatch(body, @"\bBigEvent\b")) found.Add(new CalendarTest.Finding("branch", DuelWeekend, $"{DuelWeekend}: no BigEvent set from the title"));
                }
            }
        }
        return found;
    }

    /// <summary>The method around <paramref name="at"/>: (its signature's start, its body's end).</summary>
    private static (int start, int end) Method(string text, int at)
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

    /// <summary>A fixture of the Unity side with every form right (what parts D3 and E3 are to write); the probe breaks it one form at a time.</summary>
    private static Dictionary<string, string> GoodUi() => new Dictionary<string, string>
    {
        [StateWeekend] = "public WeekendEntry? EnterCup(WeekendDivision d, string deck) { var e = Cup?.Enter(Profile!, Calendar!, d, deck, Tournament); if (e != null) Save(); return e; }\n"
            + "public List<List<(Pull, bool, Added)>> CollectCupPacks() { var got = Cup!.Collect(Profile!, Tournament); Save(); return got; }\n"
            + "public string? CupEnterBlocked(WeekendDivision d, string deck) => Cup?.EnterBlocked(Profile!, Calendar, d, deck);\n",
        [StateCalendar] = "void OnTurn(int o, int n) { foreach (var news in _weekends!.OnDayStarted(Profile!, Calendar!, o, n, Matchups)) CupNews = news.Summary; Career.OnDayStarted(Profile!, Calendar!, o, n, ModeOpen); }\n",
        [StateMain] = "void LoadSave() { CupNews = Cup?.SettleStale(Profile!, Calendar, Matchups)?.Summary; var live = LiveDuels.Settle(Profile!, Circuits, Library, Guests, weekend: Cup); }\n",
        [DuelWeekend] = "void CupResult(int winner, DuelEnd end, DuelStats stats)\n{\n var dayEvent = _campaign.Cup!.EventFor(_campaign.Profile!);\n"
            + " var r = _campaign.Cup.RecordYours(_campaign.Profile!, _campaign.Library, winner, end, _campaign.Matchups);\n"
            + " var ctx = new DuelContext { Mode = CareerMode.Weekend, End = end, Winner = winner, BigEvent = r?.Title == true };\n"
            + " _campaign.AfterDuel(r!.Reward, career: ctx, stats: stats, dayEvent: dayEvent);\n}\n",
        ["WeekendScreen.cs"] = "void EnterClicked() { var e = _state.EnterCup(_division, _deck); }\nvoid CollectClicked() { var opened = _state.CollectCupPacks(); }\n",
        ["ShopScreen.cs"] = "void Box() { GradingDesk.Collect(p, copy); var b = Brackets.RecordYours(p, lib, bracket, 0, false); }\n",
    };

    private static Dictionary<string, string> GoodEngine() => new Dictionary<string, string>
    {
        [LiveFile] = "public static LiveSettlement? Settle(Profile profile, WeekendCup? weekend = null) { var cupResult = weekend!.RecordYours(profile, library, 1, DuelEnd.Left, matchups); }\n",
        [CupFile] = "public WeekendResult? RecordYours(Profile profile, Library library, int winner, DuelEnd end, Matchups? matchups) { profile.Weekend.Entry = e; }\n"
            + "private void PayTo(Profile profile, WeekendEntry e, int dp) { profile.Earn(Ledger.Weekend, dp); profile.Weekend.Owed.Add((seed, set)); profile.Weekend.Board.Add((1, \"x\", 0, \"you\")); }\n"
            + "private void PayFinish(Profile profile, int dp) { profile.Earn(Ledger.WeekendFinish, dp); }\n"
            + "public WeekendEntry? Enter(Profile profile) { if (!profile.Spend(Ledger.WeekendEntry, 5)) return null; var b = new Bracket(4); return null; }\n"
            + "public WeekendNews? SettleStale(Profile profile, GameCalendar? calendar, Matchups? matchups) => null;\n"
            + "public List<WeekendNews> OnDayStarted(Profile profile) { foreach (var e in _events) e.OnDayStarted(profile, calendar, 0, 1, null); return news; }\n",
        ["Accomplishments.cs"] = "public void OnDayStarted(Profile profile, GameCalendar calendar, int o, int n, Func<string, bool> modeOpen) { }\n",
        ["Brackets.cs"] = "public static BracketResult RecordYours(Profile profile, Library library, Bracket b, int winner, bool loaner) { return r; }\n",
    };

    private static void Step17Wiring(Action<string, bool> Check, Func<string, bool> Br, string root)
    {
        Console.WriteLine("\n 17. The wiring (a source scan of unity/Assets/Scripts and src/Ygo.Engine; spec 6.1-6.7, 12.2, traps 10, 11, 14):");
        var scripts = Path.Combine(root, "unity", "Assets", "Scripts");
        var ui = Directory.Exists(scripts)
            ? Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories).Where(f => !Path.GetFileName(f).EndsWith("Check.cs", StringComparison.Ordinal))
                .GroupBy(f => Path.GetFileName(f)!).ToDictionary(g => g.Key, g => string.Join("\n", g.Select(File.ReadAllText)))
            : new Dictionary<string, string>();
        var engineDir = Path.Combine(root, "src", "Ygo.Engine");
        var engine = Directory.GetFiles(engineDir, "*.cs", SearchOption.AllDirectories)
            .GroupBy(f => Path.GetFileName(f)!).ToDictionary(g => g.Key, g => string.Join("\n", g.Select(File.ReadAllText)));
        var found = WeekendFindings(ui, engine);
        void Group(string what, params string[] kinds)
        {
            var mine = found.Where(f => kinds.Contains(f.Kind)).ToList();
            Check(what + (mine.Count > 0 ? ": " + string.Join("; ", mine.Select(f => f.Message)) : ""), mine.Count == 0);
        }
        Console.WriteLine($"    ({ui.Count} Unity files scanned, *Check.cs aside; {engine.Count} engine files; Unity's weekend files there: "
                          + $"{string.Join(", ", new[] { StateWeekend, DuelWeekend, "WeekendScreen.cs" }.Select(f => $"{f} {(ui.ContainsKey(f) ? "yes" : "no")}"))})");
        Group($"the cup's Enter and Collect only in {StateWeekend}; RecordYours only in {DuelWeekend} and the engine's {LiveFile}; SettleStale and the weekend's OnDayStarted only in "
              + $"{StateCalendar}, {StateMain}, {StateWeekend}; no using static or alias hiding them", "enter", "collect", "record", "settle", "hidden");
        Group($"Ledger.WeekendEntry, Ledger.Weekend, Ledger.WeekendFinish and every write of Profile.Weekend (Entry =, Owed/Board changes, the state replaced) only in the engine's {CupFile}; "
              + $"{CupFile} never reads a .Bracket (trap 10)", "ledger", "state", "bracket");
        Group($"the cup's branch in {DuelWeekend} reads EventFor before RecordYours (trap 14) and passes AfterDuel a context with CareerMode.Weekend, BigEvent and dayEvent:", "branch");
        Group("the Unity side is wired (each must-exist call site is there: the files of parts D3 and E3)", "missing");

        var good = WeekendFindings(GoodUi(), GoodEngine());
        var probes = new (string what, Action<Dictionary<string, string>, Dictionary<string, string>> make, string kind, string where)[]
        {
            ("the cup's Enter on the shop screen", (u, e) => u["ShopScreen.cs"] += "void X() { _state.Cup!.Enter(p, c, d, \"deck\", t); }\n", "enter", "ShopScreen.cs"),
            ("a cup Enter as a method group", (u, e) => u["WeekendScreen.cs"] += "Func<Profile, GameCalendar, WeekendDivision, string, TournamentShelf, WeekendEntry?> f = weekendCup.Enter;\n", "enter", "WeekendScreen.cs"),
            ("the cup's Collect on its screen", (u, e) => u["WeekendScreen.cs"] += "void Y() { _cup.Collect(p, t); }\n", "collect", "WeekendScreen.cs"),
            ("RecordYours on the cup's screen", (u, e) => u["WeekendScreen.cs"] += "void Z() { _state.Cup.RecordYours(p, l, 0, DuelEnd.Natural, null); }\n", "record", "WeekendScreen.cs"),
            ("RecordYours as a method group in CampaignState", (u, e) => u[StateWeekend] += "Func<Profile, Library, int, DuelEnd, Matchups?, WeekendResult?> rec = Cup.RecordYours;\n", "record", StateWeekend),
            ("RecordYours in the engine's Brackets", (u, e) => e["Brackets.cs"] += "static void Q(WeekendCup cup) { cup.RecordYours(p, l, 0, DuelEnd.Natural, null); }\n", "record", "Brackets.cs"),
            ("SettleStale in DuelController.cs", (u, e) => u["DuelController.cs"] = "void S() { _campaign.Cup?.SettleStale(p, c, null); }\n", "settle", "DuelController.cs"),
            ("the slot's OnDayStarted on a screen", (u, e) => u["CampaignScreen.cs"] = "void T() { _state.WeekendSlot!.OnDayStarted(p, c, 1, 2, null); }\n", "settle", "CampaignScreen.cs"),
            ("Ledger.Weekend in CampaignState", (u, e) => u[StateWeekend] += "void Pay() { Profile!.Earn(Ledger.Weekend, 100); }\n", "ledger", StateWeekend),
            ("Ledger.WeekendEntry in the engine's Brackets", (u, e) => e["Brackets.cs"] += "static void P(Profile p) { p.Spend(Ledger.WeekendEntry, 1); }\n", "ledger", "Brackets.cs"),
            ("Ledger.WeekendFinish in the engine's LiveDuels (JAK-156: only the cup earns it)", (u, e) => e[LiveFile] += "static void F(Profile p) { p.Earn(Ledger.WeekendFinish, 1); }\n", "ledger", LiveFile),
            ("Ledger.WeekendFinish on the cup's screen", (u, e) => u["WeekendScreen.cs"] += "void F() { _state.Profile!.Earn(Ledger.WeekendFinish, 50); }\n", "ledger", "WeekendScreen.cs"),
            ("an owed pack added on a screen", (u, e) => u["WeekendScreen.cs"] += "void O() { _state.Profile!.Weekend.Owed.Add((1u, \"X\")); }\n", "state", "WeekendScreen.cs"),
            ("the entry dropped in CampaignState.cs", (u, e) => u[StateMain] += "void D() { Profile!.Weekend.Entry = null; }\n", "state", StateMain),
            ("a board line added in the engine's Profile.cs", (u, e) => e["Profile.cs"] = "void B(Profile p) { p.Weekend.Board.Add((1, \"x\", 0, \"you\")); }\n", "state", "Profile.cs"),
            ("the weekend state replaced", (u, e) => u[StateMain] += "void N() { Profile!.Weekend = new WeekendState(); }\n", "state", StateMain),
            ("Profile.Bracket read in WeekendCup.cs", (u, e) => e[CupFile] += "bool Busy(Profile profile) => profile.Bracket != null;\n", "bracket", CupFile),
            ("the branch without CareerMode.Weekend", (u, e) => u[DuelWeekend] = u[DuelWeekend].Replace("CareerMode.Weekend", "CareerMode.Locals"), "branch", DuelWeekend),
            ("the branch without dayEvent", (u, e) => u[DuelWeekend] = u[DuelWeekend].Replace(", dayEvent: dayEvent", ""), "branch", DuelWeekend),
            ("EventFor read after RecordYours", (u, e) => u[DuelWeekend] = "void CupResult(int winner, DuelEnd end, DuelStats stats)\n{\n var r = _campaign.Cup!.RecordYours(_campaign.Profile!, l, winner, end, m);\n"
                + " var dayEvent = _campaign.Cup.EventFor(_campaign.Profile!);\n var ctx = new DuelContext { Mode = CareerMode.Weekend, BigEvent = r?.Title == true };\n _campaign.AfterDuel(r!.Reward, career: ctx, dayEvent: dayEvent);\n}\n", "branch", DuelWeekend),
            ("a using static WeekendCup", (u, e) => u["WeekendScreen.cs"] += "using static Ygo.Engine.Campaign.WeekendCup;\n", "hidden", "WeekendScreen.cs"),
            ("DuelController.Weekend.cs missing", (u, e) => u.Remove(DuelWeekend), "missing", "wired"),
            ("no SettleStale at load", (u, e) => u[StateMain] = "void LoadSave() { }\n", "missing", "wired"),
            ("a comment and a string naming RecordYours and Ledger.Weekend (a right form: no finding)", (u, e) => u["WeekendScreen.cs"] += "// RecordYours and Ledger.Weekend live elsewhere\nstring s = \"Cup.Enter( Ledger.Weekend RecordYours\";\n", "", ""),
            ("the Scorebook's OnDayStarted and a GradingDesk.Collect anywhere (right forms: no finding)", (u, e) => u["CampaignScreen.cs"] = "void A() { Career.OnDayStarted(p, c, 1, 2, m); GradingDesk.Collect(p, copy); }\n", "", ""),
        };
        var missed = new List<string>();
        foreach (var (what, make, kind, where) in probes)
        {
            var (u, e) = (GoodUi(), GoodEngine());
            make(u, e);
            var got = WeekendFindings(u, e);
            if (kind.Length == 0 ? got.Count != 0 : !(got.Count == 1 && got[0].Kind == kind && got[0].Where == where))
                missed.Add($"{what}: {(got.Count == 0 ? "not caught" : string.Join(" + ", got.Select(g => $"{g.Kind} {g.Where}")))}");
        }
        if (Br("wiring")) missed.Add("(the broken expectation: a form not caught)");
        Check($"a probe file shows each form caught: the right forms give {good.Count} findings{(good.Count > 0 ? " (" + string.Join("; ", good.Select(g => g.Message)) + ")" : "")}; "
              + $"{probes.Length - missed.Count} of {probes.Length} forms judged right (each wrong one caught alone; comments, strings, the Scorebook's OnDayStarted and the Grading "
              + $"Desk's Collect pass){(missed.Count > 0 ? ": " + string.Join("; ", missed) : "")}",
            good.Count == 0 && missed.Count == 0);
    }
}
