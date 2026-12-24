using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// A weekend event (docs/dev/DAYTIME-SPEC-2026-12-02.md 6.10): one weekend: block of campaign/weekend.txt and its rules. One runs a
    /// week: <see cref="WeekendSlot.For"/> asks each in priority order which claims the week. The Weekend Cup is one; a Regional
    /// Season, later, another. The calendar needs no code for a new one: its two events come from <see cref="WeekendSchedule.CalendarEvents"/>
    /// and their hold from <see cref="InProgress"/>.
    /// </summary>
    public interface IWeekendEvent
    {
        WeekendBlock Block { get; }
        bool ClaimsWeek(Profile profile, int week);
        bool InProgress(Profile profile, GameCalendar? calendar, string eventId);
        /// <summary>At every turn (inside DayStarted, before the caller saves): settles phases whose day has passed.</summary>
        WeekendNews? OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Matchups? matchups);
    }

    /// <summary>
    /// The weekend slot (6.10): the registered weekend events in priority order (a Season first, later; the cup last). A week shows
    /// only its claimer's entry. <see cref="CalendarEvents.InProgress"/> asks it for every "weekend:" event id.
    /// </summary>
    public sealed class WeekendSlot
    {
        private readonly List<IWeekendEvent> _events;

        public WeekendSlot(IReadOnlyList<IWeekendEvent> events)
        {
            _events = (events ?? Array.Empty<IWeekendEvent>()).Where(e => e != null).ToList();
            // A cup asks its slot which blocks are still registered: an entry no registered event owns is an orphan it may drop.
            foreach (var cup in _events.OfType<WeekendCup>()) cup.Slot = this;
        }

        public IReadOnlyList<IWeekendEvent> Events => _events;

        /// <summary>Whether a registered event's block has this id (an entry of a block no event owns is an orphan).</summary>
        public bool Owns(string blockId) => !string.IsNullOrEmpty(blockId) && _events.Any(e => e.Block != null && e.Block.Id == blockId);

        /// <summary>The first registered event that claims <paramref name="week"/>, or null.</summary>
        public IWeekendEvent? For(Profile profile, int week) => _events.FirstOrDefault(e => e.ClaimsWeek(profile, week));

        /// <summary>The event whose block owns a calendar event id ("weekend:&lt;id&gt;.rounds" or ".cut"), or null.</summary>
        public IWeekendEvent? Owner(string eventId) =>
            string.IsNullOrEmpty(eventId) ? null : _events.FirstOrDefault(e => e.Block.RoundsEventId == eventId || e.Block.CutEventId == eventId);

        /// <summary>Whether that event's phase is in progress (false for an id no event owns).</summary>
        public bool InProgress(Profile profile, GameCalendar? calendar, string eventId) =>
            Owner(eventId) is IWeekendEvent e && e.InProgress(profile, calendar, eventId);

        /// <summary>Every event's <see cref="IWeekendEvent.OnDayStarted"/>, in order; the news of those that settled anything.</summary>
        public List<WeekendNews> OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Matchups? matchups)
        {
            var news = new List<WeekendNews>();
            foreach (var e in _events)
                if (e.OnDayStarted(profile, calendar, oldDay, newDay, matchups) is WeekendNews n) news.Add(n);
            return news;
        }
    }

    /// <summary>What a settle or a result paid, for the campaign note: DP, prize packs owed at the counter, tokens, story events.</summary>
    public sealed class WeekendNews
    {
        public string Summary = "";
        /// <summary>Dp: all DP paid (placement and finish); Finish: of it, the finish bonus (JAK-156).</summary>
        public int Dp, PacksOwed, Tokens, Finish;
        /// <summary>Round 3 was decided with a round not played: the finish bonus is lost (JAK-156).</summary>
        public bool FinishMissed;
        public List<string> Events = new();
    }

    /// <summary>
    /// What your cup duel's result did (<see cref="WeekendCup.RecordYours"/>): Reward (EXP and level-ups; Dp: the pay given now),
    /// a draw to Replay, a best-of-three's Game and NextGame, Out at Placement (a pay index: 0 1st, 1 2nd, 2 out in the cut, 3+ each
    /// record below the cut), MadeCut, Title, and the pay given (Paid).
    /// </summary>
    public sealed class WeekendResult { public DuelReward Reward = new(); public bool Replay, Out, NextGame, MadeCut, Title; public int Placement = -1, Game; public WeekendNews? Paid; public List<string> Events = new(); }

    /// <summary>
    /// Your entry to a weekend event (saved: section 9). Seats: you at 0 (seed 1), then the room by rating (seeds 2-n). Rounds: the
    /// rounds by record (your seat <see cref="Swiss.YouSeat"/> 0). Cut: Sunday's top four, built once every round is decided (a
    /// <see cref="Bracket"/> of 4 of its own, never the save's running bracket). PaidDp and PaidPacks: what pay-as-you-go gave.
    /// LiveMatch: your match being dueled (a round 0-3, or 10 + a cut match) and Attempt the duels started at it.
    /// </summary>
    public sealed class WeekendEntry
    {
        public string Block = "", Division = "", Deck = "", PrizeSet = "";
        public int Week, Day; public uint Seed;
        public BracketEntrant[] Seats = Array.Empty<BracketEntrant>();
        public Swiss Rounds = null!; public Bracket? Cut;
        public int PaidDp, PaidPacks, LiveMatch = -1, Attempt;
        /// <summary>The finish bonus paid (JAK-156; the "weekendpaid" line's third number, 0 on old saves). Never part of PaidDp.</summary>
        public int PaidFinish;
        /// <summary>
        /// The finish bonus is settled though <see cref="PaidFinish"/> is 0: a "weekendpaid" line whose third number is there but not a
        /// positive count (junk, negative, too big, "0"; this build never writes one) reads as already paid, so it is never paid again.
        /// Saved as the third number 0.
        /// </summary>
        public bool FinishSettled;
        /// <summary>Each cut match's games won by side A and side B, and the side (0 A, 1 B) that lost its last game (-1 none).</summary>
        public int[] CutGamesA = new int[3], CutGamesB = new int[3], CutLastLoser = { -1, -1, -1 };
        /// <summary>The "weekendcut" lines read before the cut is rebuilt (<see cref="WeekendCup"/> applies them once).</summary>
        internal List<string[]> PendingCut = new List<string[]>();
        internal int YouSeatIndex => Array.FindIndex(Seats, s => s != null && s.You);
    }

    /// <summary>
    /// The weekend on the save (<see cref="Profile.Weekend"/>; docs/dev/DAYTIME-SPEC-2026-12-02.md section 9): the entry (while it
    /// is this week's or unfinished), Gus's board (every week you entered) and the prize packs owed at the counter. Every key
    /// starts with <see cref="Prefix"/>. A default state writes nothing. New Game+ keeps all of it.
    /// </summary>
    public sealed class WeekendState
    {
        public const string Prefix = "weekend";
        private const string EntryLine = "weekend", PrizeLine = "weekendprize", SeatLine = "weekendseat", TableLine = "weekendtable",
            CutLine = "weekendcut", PaidLine = "weekendpaid", LiveLine = "weekendlive", OwedLine = "weekendowed", BoardLine = "weekendboard";

        public WeekendEntry? Entry;
        public List<(int week, string division, int placement, string champion)> Board = new();
        public List<(uint seed, string set)> Owed = new();

        private readonly SortedDictionary<int, BracketEntrant> _seats = new SortedDictionary<int, BracketEntrant>();
        private readonly List<string[]> _tables = new List<string[]>();

        public bool IsDefault => Entry == null && Board.Count == 0 && Owed.Count == 0;

        private static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
        private static string U(uint n) => n.ToString(CultureInfo.InvariantCulture);

        public void Write(StringBuilder sb)
        {
            if (IsDefault) return;
            var e = Entry;
            if (e != null && e.Rounds != null && e.Seats.Length > 0)
            {
                sb.AppendLine($"{EntryLine} {e.Block} {I(e.Week)} {I(e.Day)} {e.Division} {U(e.Seed)} {(e.Deck.Length > 0 ? e.Deck : "-")}");
                if (e.PrizeSet.Length > 0) sb.AppendLine($"{PrizeLine} {e.PrizeSet}");
                for (int i = 0; i < e.Seats.Length; i++)
                {
                    var s = e.Seats[i];
                    sb.AppendLine($"{SeatLine} {I(i)} {(s.You ? BracketEntrant.YouId : s.Character)} {(s.You || s.Deck.Length == 0 ? "-" : s.Deck)} {s.Elo.ToString("0", CultureInfo.InvariantCulture)}");
                }
                e.Rounds.Write(sb, TableLine);
                if (e.Cut != null)
                {
                    for (int m = 0; m < e.Cut.MatchCount && m < 3; m++)
                        if (e.Cut.Winners[m] >= 0 || e.CutGamesA[m] > 0 || e.CutGamesB[m] > 0)
                            sb.AppendLine($"{CutLine} {I(m)} {I(e.Cut.Winners[m])} {I(e.CutGamesA[m])} {I(e.CutGamesB[m])} {I(e.CutLastLoser[m])}");
                }
                else
                    foreach (var p in e.PendingCut) sb.AppendLine($"{CutLine} {string.Join(" ", p)}");
                // The third number is the finish bonus paid (JAK-156), written only when above 0 (or 0 for a settled one read from a bad
                // third number): a line without one reads unpaid, as old saves do.
                if (e.PaidFinish > 0 || e.FinishSettled) sb.AppendLine($"{PaidLine} {I(e.PaidDp)} {I(e.PaidPacks)} {I(e.PaidFinish)}");
                else if (e.PaidDp > 0 || e.PaidPacks > 0) sb.AppendLine($"{PaidLine} {I(e.PaidDp)} {I(e.PaidPacks)}");
                if (e.LiveMatch >= 0 || e.Attempt > 0) sb.AppendLine($"{LiveLine} {I(e.LiveMatch)} {I(e.Attempt)}");
            }
            foreach (var (seed, set) in Owed) sb.AppendLine($"{OwedLine} {U(seed)} {set}");
            foreach (var b in Board) sb.AppendLine($"{BoardLine} {I(b.week)} {b.division} {I(b.placement)} {b.champion}");
        }

        /// <summary>Reads one "weekend*" line (fields after the key in <paramref name="parts"/>, the line after the key in <paramref name="rest"/>). False: not ours or malformed (skipped).</summary>
        public bool ReadLine(string key, string[] parts, string rest)
        {
            static bool Int(string s, out int n) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
            parts ??= Array.Empty<string>();
            switch (key)
            {
                case EntryLine when parts.Length >= 6 && Int(parts[1], out var week) && Int(parts[2], out var day)
                                    && uint.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var seed)
                                    && week >= 0 && day >= 0 && day <= CalendarState.MaxDay:
                {
                    var deck = CareerStats.Tail(rest ?? "", 5).Trim();
                    Entry = new WeekendEntry { Block = parts[0], Week = week, Day = day, Division = parts[3], Seed = seed, Deck = deck == "-" ? "" : deck };
                    _seats.Clear();
                    _tables.Clear();
                    return true;
                }
                case PrizeLine when parts.Length >= 1 && Entry != null:
                    Entry.PrizeSet = parts[0];
                    return true;
                case SeatLine when parts.Length >= 4 && Int(parts[0], out var i) && i >= 0 && i < 16:
                {
                    double.TryParse(parts[parts.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var elo);
                    var deck = string.Join(" ", parts.Skip(2).Take(parts.Length - 3));
                    bool you = parts[1] == BracketEntrant.YouId;
                    _seats[i] = new BracketEntrant { Character = parts[1], Deck = deck == "-" ? "" : deck, Elo = elo, You = you, Seed = i + 1 };
                    return true;
                }
                case TableLine when parts.Length >= 6:
                    _tables.Add(parts);
                    return true;
                case CutLine when parts.Length >= 5 && Entry != null:
                    Entry.PendingCut.Add(parts.Take(5).ToArray());
                    return true;
                case PaidLine when parts.Length >= 2 && Entry != null && Int(parts[0], out var dp) && Int(parts[1], out var packs):
                    Entry.PaidDp = Math.Max(0, dp);
                    Entry.PaidPacks = Math.Max(0, packs);
                    // An old two-number line: no finish bonus paid yet (the catch-up in Settle may pay it). A third number that is there but
                    // not a positive count fails safe: settled, never paid again.
                    int finish = 0;
                    bool hasFinish = parts.Length >= 3, goodFinish = hasFinish && Int(parts[2], out finish) && finish > 0;
                    Entry.PaidFinish = goodFinish ? finish : 0;
                    Entry.FinishSettled = hasFinish && !goodFinish;
                    return true;
                case LiveLine when parts.Length >= 2 && Entry != null && Int(parts[0], out var live) && Int(parts[1], out var attempt):
                    Entry.LiveMatch = live >= 0 ? live : -1;
                    Entry.Attempt = Math.Max(0, attempt);
                    return true;
                case OwedLine when parts.Length >= 2 && uint.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var oseed) && parts[1].Length > 0:
                    Owed.Add((oseed, parts[1]));
                    return true;
                case BoardLine when parts.Length >= 4 && Int(parts[0], out var bweek) && Int(parts[2], out var place) && place >= 0 && place < 16:
                    Board.Add((bweek, parts[1], place, parts[3]));
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// After a load: the entry's seats (8 or 16, numbered from 0, exactly one you; your deck from the entry line) and its tables
        /// (<see cref="Swiss.Repair"/>); an entry that can't be rebuilt is dropped. The cut is rebuilt by the cup when it next reads it.
        /// </summary>
        public void AfterLoad()
        {
            var e = Entry;
            if (e != null)
            {
                int n = _seats.Count;
                bool ok = (n == 8 || n == 16) && _seats.Keys.SequenceEqual(Enumerable.Range(0, n)) && _seats.Values.Count(s => s.You) == 1
                          && e.Block.Length > 0 && e.Division.Length > 0;
                if (!ok) Entry = null;
                else
                {
                    e.Seats = _seats.Values.ToArray();
                    var you = e.Seats.First(s => s.You);
                    you.Deck = e.Deck;
                    you.Character = BracketEntrant.YouId;
                    e.Rounds = new Swiss(n, n == 16 ? 4 : 3, e.Seed) { YouSeat = e.YouSeatIndex };
                    foreach (var t in _tables) e.Rounds.ReadLine(t);
                    e.Rounds.Repair();
                }
            }
            _seats.Clear();
            _tables.Clear();
        }
    }

    /// <summary>
    /// Gus's Weekend Cup (docs/dev/DAYTIME-SPEC-2026-12-02.md section 6): one weekend: block's rules over the save. Saturday's rounds by
    /// record (<see cref="Swiss"/>), Sunday's top four (a <see cref="Bracket"/> of 4 of its own, never the save's running bracket), a room drawn
    /// from decks you have beaten, pay as you go under <see cref="Ledger.Weekend"/> (always below the entry), the finish bonus under
    /// <see cref="Ledger.WeekendFinish"/> when every Saturday round of yours was played (JAK-156), prize packs owed at the
    /// counter and opened by <see cref="Collect"/> at price 0. Your duels pay no DP; their level-ups pay tokens. Every CPU plays its
    /// own deck at full strength: nothing here touches a CPU or a deck list. Everything is read from and written to
    /// <see cref="Profile.Weekend"/>; nothing re-rolls on a reload (section 10).
    /// </summary>
    public sealed class WeekendCup : IWeekendEvent
    {
        public const uint Salt = 0x5745454Bu;
        public const string OpenSeen = "weekend:open", StoryEvent = "weekend", TitleEvent = "weekendwin";
        public static string TokenSeen(string division) => "weekend:token:" + division;

        /// <summary>Seeds of section 10: the room's draw, your duels, the cut's coins, prize packs.</summary>
        public const uint DrawSalt = 0x524Fu, DuelSalt = 0xD0E1u, CutSalt = 0xC07u, PackSalt = 0x9A1Bu;
        /// <summary>A cut match's <see cref="WeekendEntry.LiveMatch"/> / liveduel event: 10 + its match.</summary>
        public const int CutMatchBase = 10;
        /// <summary>The cut's <see cref="Bracket.Kind"/> (never a Brackets kind: no bracket code counts it).</summary>
        public const string CutKind = "weekend";

        private readonly Circuits _circuits;
        private readonly Library? _library;
        private readonly IReadOnlyDictionary<string, double> _ratings;

        public WeekendCup(WeekendBlock block, Circuits circuits, Library? library, IReadOnlyDictionary<string, double> ratings)
        {
            Block = block ?? throw new ArgumentNullException(nameof(block));
            _circuits = circuits ?? throw new ArgumentNullException(nameof(circuits));
            _library = library;
            _ratings = ratings ?? new Dictionary<string, double>();
        }

        public WeekendBlock Block { get; }

        /// <summary>
        /// The slot this cup is registered in (set by <see cref="WeekendSlot"/>'s constructor): it says which blocks another event
        /// still owns. Null: the cup is the only event, so an entry of any other block is an orphan.
        /// </summary>
        public WeekendSlot? Slot { get; internal set; }

        /// <summary>
        /// The deck check a division's entry runs (null: none): the app's legality of a saved deck of yours for the division (the
        /// rules of <see cref="RulesCircuit"/>: its list in era-limited play, its pool, your collection, not a loaner). Returns the first
        /// problem's words, or null when legal. The engine refuses loaner names itself.
        /// </summary>
        public Func<string, WeekendDivision, string?>? DeckProblem { get; set; }

        // ---- Reading the save ---------------------------------------------------------------------

        private static int Today(Profile p) => p.Calendar.Day;
        private static int WeekNow(Profile p) => p.Calendar.WeekOf(p.Calendar.Day);
        private static int WeekdayOf(Profile p, GameCalendar? calendar) => calendar?.Weekday ?? (p.Calendar.Day + p.Calendar.StartWeekday) % 7;

        /// <summary>
        /// This block's entry on the save (prepared: rounds paired as due, the cut built once the rounds are done), or null. An entry
        /// whose room is no longer a division of this block is no entry of the cup's (an orphan: it can't be played or paid; see <see cref="IsOrphan"/>).
        /// </summary>
        public WeekendEntry? EntryOf(Profile profile)
        {
            var e = profile?.Weekend.Entry;
            if (e == null || e.Block != Block.Id || e.Rounds == null || Block.Division(e.Division) == null) return null;
            Prepare(e);
            return e;
        }

        /// <summary>
        /// An entry no registered weekend event can play (an old save or a data update): its block is no registered event's (the
        /// <see cref="Slot"/>'s; without one, any block but this cup's), or it is this cup's and its room is no longer a division. An
        /// entry of another registered event (the Season) is never an orphan here: the cup leaves it to its owner.
        /// </summary>
        public bool IsOrphan(WeekendEntry? e)
        {
            if (e == null) return false;
            if (e.Block == Block.Id) return e.Rounds == null || Block.Division(e.Division) == null;
            return !(Slot?.Owns(e.Block) ?? false);
        }

        /// <summary>
        /// Drops an orphaned entry (<see cref="IsOrphan"/>) once it is stale: its week over, or today past its day (a load or a turn).
        /// Nothing is paid (nothing can be computed for a room that no longer exists), DP already paid stays paid, packs owed stay owed,
        /// and no board line is written. Returns the news, or null when nothing was dropped.
        /// </summary>
        private WeekendNews? DropOrphan(Profile profile)
        {
            var e = profile.Weekend.Entry;
            if (e == null || !IsOrphan(e)) return null;
            int day = Today(profile);
            if (day <= e.Day && profile.Calendar.WeekOf(day) == e.Week) return null;
            profile.Weekend.Entry = null;
            return new WeekendNews { Summary = "Weekend: an old entry whose event or room is gone was cleared; nothing more is paid, packs at the counter stay yours" };
        }

        private void Prepare(WeekendEntry e)
        {
            if (e.Rounds.Seats == Block.Seats && (1 << Block.Rounds) <= e.Rounds.Seats) e.Rounds.Rounds = Block.Rounds;
            e.Rounds.YouSeat = e.YouSeatIndex;
            int r = e.Rounds.CurrentRound;
            if (r < e.Rounds.Rounds && !e.Rounds.TablesIn(r).Any()) TryPair(e, r);
            if (e.Rounds.Done && e.Cut == null) BuildCut(e);
        }

        /// <summary>
        /// Pairs a round; false when no pairing without a rematch exists (8/3 and 16/4 always pair: only a hand-edited save's tables
        /// can get here; the caller stops instead of looping).
        /// </summary>
        private static bool TryPair(WeekendEntry e, int round)
        {
            try { return e.Rounds.Pair(round).Count > 0; }
            catch (InvalidOperationException) { return false; }
        }

        private void BuildCut(WeekendEntry e)
        {
            var cut = e.Rounds.Cut(Block.CutSize);
            var order = Brackets.OrderFor(Block.CutSize);
            var b = new Bracket(Block.CutSize)
            {
                Kind = CutKind, Event = Block.Id, Name = Block.Name, Seed = Hash.Mix(e.Seed, CutSalt), FinalBestOf = Block.FinalBestOf,
            };
            for (int i = 0; i < b.Size; i++) b.Slots[i] = e.Seats[cut[order[i] - 1]];
            e.Cut = b;
            // The saved results, in match order (a later match's sides come from the earlier ones).
            foreach (var p in e.PendingCut.OrderBy(p => int.TryParse(p[0], out var m) ? m : 99))
            {
                if (!int.TryParse(p[0], out var m) || m < 0 || m >= b.MatchCount || m >= 3) continue;
                int.TryParse(p[1], out var winner);
                int.TryParse(p[2], out var ga);
                int.TryParse(p[3], out var gb);
                int.TryParse(p[4], out var last);
                int need = BestOf(b, m) / 2 + 1;
                e.CutGamesA[m] = Math.Max(0, Math.Min(need, ga));
                e.CutGamesB[m] = Math.Max(0, Math.Min(need, gb));
                e.CutLastLoser[m] = last == 0 || last == 1 ? last : -1;
                var (sa, sb) = b.Pair(m);
                if (winner >= 0 && sa >= 0 && sb >= 0 && (winner == sa || winner == sb)) b.Winners[m] = winner;
            }
            e.PendingCut.Clear();
        }

        private int BestOf(Bracket b, int m) => m == b.Final ? Math.Max(1, b.FinalBestOf) : Math.Max(1, Block.SemisBestOf);

        private int CutDate(WeekendEntry e) => e.Day + Block.CutOffset;

        /// <summary>Your match now, whatever the day: a round (0-3) with your table undecided, or 10 + your cut match; -1 when none.</summary>
        public int CurrentMatch(Profile profile)
        {
            var e = EntryOf(profile);
            if (e == null) return -1;
            int you = e.YouSeatIndex;
            if (!e.Rounds.Done)
            {
                int r = e.Rounds.CurrentRound;
                return e.Rounds.TableOf(r, you) is SwissTable t && !t.Decided ? r : -1;
            }
            int m = e.Cut?.YourMatch() ?? -1;
            return m >= 0 ? CutMatchBase + m : -1;
        }

        /// <summary>The entry is over for you: every round decided and the cut decided (or you are out of it).</summary>
        public bool YouDone(Profile profile) => EntryOf(profile) is WeekendEntry e && e.Rounds.Done && e.Cut != null && e.Cut.YourMatch() < 0;

        /// <summary>The whole entry is over: the cut done and the board written.</summary>
        private bool Finished(Profile profile, WeekendEntry e) =>
            e.Rounds.Done && e.Cut != null && e.Cut.Done && profile.Weekend.Board.Any(b => b.week == e.Week && b.division == e.Division);

        private BracketEntrant? OpponentAt(WeekendEntry e, int match)
        {
            int you = e.YouSeatIndex;
            if (match < CutMatchBase)
                return e.Rounds.TableOf(match, you) is SwissTable t ? e.Seats[t.Other(you)] : null;
            int o = e.Cut?.Opponent(match - CutMatchBase) ?? -1;
            return o >= 0 ? e.Cut!.Slots[o] : null;
        }

        // ---- Opening and divisions (6.2) ----------------------------------------------------------

        /// <summary>Every deck of the circuit beaten, in any lap (RecipeBook.IsUnlocked: kept keys survive New Game+), or cleared this lap.</summary>
        private bool CircuitBeaten(Profile profile, int circuit)
        {
            if (circuit < 0 || circuit >= _circuits.All.Count) return false;
            if (_circuits.IsCleared(circuit, profile)) return true;
            var c = _circuits.All[circuit];
            return c.Matches.Count > 0 && c.Matches.All(m => RecipeBook.IsUnlocked(new Recipe { Owner = m.Character, Deck = m.Deck }, _circuits, profile));
        }

        /// <summary>The cup is open (6.2): every deck of its opens: circuit beaten in any lap, or the sticky Seen weekend:open.</summary>
        public bool IsOpen(Profile profile)
        {
            if (profile == null) return false;
            if (profile.Seen.Contains(OpenSeen)) return true;
            for (int i = 0; i < _circuits.All.Count; i++)
                if (_circuits.All[i].Name.Equals(Block.Opens, StringComparison.OrdinalIgnoreCase)) return CircuitBeaten(profile, i);
            return false;
        }

        private bool DivisionOpen(Profile profile, WeekendDivision d)
        {
            if (d.IsLibrary) return profile.LibraryOpen && _library != null && _library.Cups.Count > 0;
            for (int i = 0; i < _circuits.All.Count; i++)
                if (_circuits.All[i].Band.Equals(d.Own, StringComparison.OrdinalIgnoreCase) && CircuitBeaten(profile, i)) return true;
            return false;
        }

        /// <summary>The rooms open to you now, in file order (none while the cup is closed).</summary>
        public IReadOnlyList<WeekendDivision> OpenDivisions(Profile profile) =>
            !IsOpen(profile) ? Array.Empty<WeekendDivision>() : Block.Divisions.Where(d => DivisionOpen(profile, d)).ToList();

        /// <summary>
        /// The opening scene (6.2): on the first Saturday (the rounds' weekday) the campaign screen shows with the cup open, never on
        /// the first day, once. Returns <see cref="StoryEvent"/> and adds the sticky <see cref="OpenSeen"/>; null otherwise. The caller saves.
        /// </summary>
        public string? TakeOpenEvent(Profile profile, GameCalendar? calendar)
        {
            if (profile == null || calendar == null || calendar.Schedule.IsEmpty || calendar.FirstDay) return null;
            if (calendar.Weekday != Block.RoundsDay || profile.Seen.Contains(OpenSeen) || !IsOpen(profile)) return null;
            profile.Seen.Add(OpenSeen);
            return StoryEvent;
        }

        /// <summary>
        /// The circuit whose rules a division's deck answers to (the app's <c>CampaignState.Rules(circuit)</c>): the last circuit of the
        /// division's own band (its latest list), or for the Library room the last circuit of all (the Gauntlet's). -1 when none.
        /// </summary>
        public int RulesCircuit(WeekendDivision division)
        {
            if (division == null || _circuits.All.Count == 0) return -1;
            if (division.IsLibrary) return _circuits.All.Count - 1;
            for (int i = _circuits.All.Count - 1; i >= 0; i--)
                if (_circuits.All[i].Band.Equals(division.Own, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        // ---- The room (6.3) -----------------------------------------------------------------------

        private sealed class PoolSeat { public string Character = "", Deck = ""; public double Elo; public bool Beaten; }

        private List<PoolSeat> Pool(Profile profile, string source)
        {
            var list = new List<PoolSeat>();
            var seen = new HashSet<(string, string)>();
            if (source.Equals(WeekendSchedule.LibrarySource, StringComparison.OrdinalIgnoreCase))
            {
                if (_library == null) return list;
                for (int c = 0; c < _library.Cups.Count; c++)
                    for (int m = 0; m < _library.Cups[c].Matches.Count; m++)
                    {
                        var x = _library.Cups[c].Matches[m];
                        if (x.Deck.Length == 0 || !_ratings.ContainsKey(x.Deck) || !seen.Add((x.Character.Id, x.Deck))) continue;
                        list.Add(new PoolSeat { Character = x.Character.Id, Deck = x.Deck, Elo = _ratings[x.Deck], Beaten = LibraryBeaten(profile, x.Character.Id, x.Deck) });
                    }
                return list;
            }
            foreach (var c in _circuits.All.Where(c => c.Band.Equals(source, StringComparison.OrdinalIgnoreCase)))
                foreach (var x in c.Matches)
                {
                    if (x.Deck.Length == 0 || !_ratings.ContainsKey(x.Deck) || !seen.Add((x.Character.Id, x.Deck))) continue;
                    list.Add(new PoolSeat
                    {
                        Character = x.Character.Id, Deck = x.Deck, Elo = _ratings[x.Deck],
                        Beaten = RecipeBook.IsUnlocked(new Recipe { Owner = x.Character, Deck = x.Deck }, _circuits, profile),
                    });
                }
            return list;
        }

        private bool LibraryBeaten(Profile profile, string character, string deck)
        {
            if (_library == null) return false;
            for (int c = 0; c < _library.Cups.Count; c++)
                for (int m = 0; m < _library.Cups[c].Matches.Count; m++)
                {
                    var x = _library.Cups[c].Matches[m];
                    if (x.Character.Id == character && x.Deck == deck && _library.HasWon(profile, c, m)) return true;
                }
            return false;
        }

        /// <summary>The room's seed: Hash.Mix(Salt, WeekendSalt ^ division index, week) (6.3); also the entry's seed.</summary>
        public uint RoomSeed(Profile profile, WeekendDivision division, int week)
        {
            int index = Math.Max(0, Block.Divisions.ToList().FindIndex(d => d.Id == division.Id));
            return Hash.Mix(profile.Collection.Salt, Salt ^ (uint)index, (uint)week);
        }

        private static List<PoolSeat> Draw(IEnumerable<PoolSeat> seats, uint seed)
        {
            var list = seats.OrderBy(s => s.Character, StringComparer.Ordinal).ThenBy(s => s.Deck, StringComparer.Ordinal).ToList();
            for (int i = list.Count - 1; i >= 1; i--)
            {
                int j = (int)(Hash.Mix(seed, DrawSalt, (uint)i) % (uint)(i + 1));
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        /// <summary>
        /// The room's CPUs (6.3), seat order (by rating, highest first; seeds 2-n): 2 drawn from the beaten decks in the upper half of the
        /// division's own pool, then from every beaten deck of its sources, then (only when short) "new faces": unbeaten decks of its
        /// own pool, lowest rated first, then of its other sources. Never one (character, deck) twice. The entry seats exactly this.
        /// Fewer than seats - 1 when even the new faces can't fill it.
        /// </summary>
        public List<BracketEntrant> Room(Profile profile, WeekendDivision division, int week)
        {
            var result = new List<BracketEntrant>();
            if (profile == null || division == null) return result;
            uint seed = RoomSeed(profile, division, week);
            int want = Block.Seats - 1;
            var own = Pool(profile, division.Own);
            var all = new List<PoolSeat>();
            var keys = new HashSet<(string, string)>();
            foreach (var src in division.Sources)
                foreach (var s in src == division.Own ? own : Pool(profile, src))
                    if (keys.Add((s.Character, s.Deck))) all.Add(s);
            int half = (own.Count + 1) / 2;
            var top = own.OrderByDescending(s => s.Elo).ThenBy(s => s.Character, StringComparer.Ordinal).ThenBy(s => s.Deck, StringComparer.Ordinal).Take(half).ToList();
            var seated = new List<PoolSeat>();
            var taken = new HashSet<(string, string)>();
            void Seat(PoolSeat s) { if (seated.Count < want && taken.Add((s.Character, s.Deck))) seated.Add(s); }
            foreach (var s in Draw(top.Where(s => s.Beaten), seed).Take(2)) Seat(s);
            foreach (var s in Draw(all.Where(s => s.Beaten), seed)) Seat(s);
            if (seated.Count < want)
            {
                static IEnumerable<PoolSeat> Low(IEnumerable<PoolSeat> x) =>
                    x.Where(s => !s.Beaten).OrderBy(s => s.Elo).ThenBy(s => s.Character, StringComparer.Ordinal).ThenBy(s => s.Deck, StringComparer.Ordinal);
                foreach (var s in Low(own)) Seat(s);
                foreach (var s in Low(all.Where(a => !own.Contains(a)))) Seat(s);
            }
            var ordered = seated.OrderByDescending(s => s.Elo).ThenBy(s => s.Character, StringComparer.Ordinal).ThenBy(s => s.Deck, StringComparer.Ordinal).ToList();
            for (int i = 0; i < ordered.Count; i++)
                result.Add(new BracketEntrant { Character = ordered[i].Character, Deck = ordered[i].Deck, Elo = ordered[i].Elo, Seed = i + 2 });
            return result;
        }

        /// <summary>A seat you haven't beaten with its deck yet (the room's "new face"), read now; never you.</summary>
        public bool IsNewFace(Profile profile, WeekendDivision division, BracketEntrant seat)
        {
            if (profile == null || division == null || seat == null || seat.You) return false;
            foreach (var src in division.Sources)
                foreach (var s in Pool(profile, src))
                    if (s.Character == seat.Character && s.Deck == seat.Deck) return !s.Beaten;
            return false;
        }

        // ---- Entry (6.1) --------------------------------------------------------------------------

        /// <summary>
        /// Why you can't enter this division now (null: you can): the calendar off, the first day, not the rounds' weekday, the cup
        /// or the room closed, an entry this week (or one unfinished), a road duel live, no deck, a loaner, the deck check
        /// (<see cref="DeckProblem"/>), the room short, or the entry over your DP. A bracket running never blocks (6.7).
        /// </summary>
        public string? EnterBlocked(Profile profile, GameCalendar? calendar, WeekendDivision division, string deck)
        {
            if (profile == null || calendar == null || calendar.Schedule.IsEmpty) return "The calendar is off.";
            if (division == null || Block.Division(division.Id) == null) return "No such room.";
            if (!IsOpen(profile)) return $"Clear the {Block.Opens} to open the {Block.Name}.";
            if (!DivisionOpen(profile, division))
                return division.IsLibrary ? "The Library room opens with the Library." : $"Clear a {division.Own} circuit to open the {division.Name}.";
            if (calendar.FirstDay) return "Not on your first day.";
            if (calendar.Weekday != Block.RoundsDay) return $"{GameCalendar.DayName(Block.RoundsDay)}s only.";
            var running = profile.Weekend.Entry;
            if (running != null)
            {
                if (running.Week == WeekNow(profile)) return running.Block == Block.Id ? $"One {Block.Name} a week: you're entered." : "One weekend event a week.";
                return "Your last weekend event isn't settled yet.";
            }
            if (LiveDuels.RoadBlocked(profile) is string road) return road;
            if (LiveDuels.CapsuleBlocked(profile) is string capsule) return capsule;
            if (string.IsNullOrWhiteSpace(deck)) return "Pick a deck of yours.";
            if (Loaners.IsLoaner(deck)) return $"No loaners at the {Block.Name}: bring a deck of yours.";
            if (DeckProblem?.Invoke(deck, division) is string problem && problem.Length > 0) return problem;
            if (Room(profile, division, WeekNow(profile)).Count < Block.Seats - 1) return "Gus can't fill this room yet.";
            if (profile.Dp < division.Entry) return $"Entry is {division.Entry.ToString("N0", CultureInfo.InvariantCulture)} DP; you have {profile.Dp.ToString("N0", CultureInfo.InvariantCulture)}.";
            return null;
        }

        /// <summary>
        /// Enters: stamps the prize set (TournamentShelf.For(era); none: refused, nothing charged), seats the room (<see cref="Room"/>),
        /// spends the entry under <see cref="Ledger.WeekendEntry"/> and pairs round 1. Null when <see cref="EnterBlocked"/>. Save right after.
        /// </summary>
        public WeekendEntry? Enter(Profile profile, GameCalendar calendar, WeekendDivision division, string deck, TournamentShelf tournament)
        {
            if (EnterBlocked(profile, calendar, division, deck) != null) return null;
            var set = tournament?.For(division.Era);
            if (set == null) return null;
            int week = WeekNow(profile);
            var room = Room(profile, division, week);
            if (room.Count != Block.Seats - 1) return null;
            if (!profile.Spend(Ledger.WeekendEntry, division.Entry)) return null;
            var you = new BracketEntrant
            {
                Character = BracketEntrant.YouId, Deck = deck, You = true, Seed = 1,
                Elo = _ratings.TryGetValue(Loaners.RecipeOf(deck), out var elo) ? elo : 0,
            };
            uint seed = RoomSeed(profile, division, week);
            var e = new WeekendEntry
            {
                Block = Block.Id, Division = division.Id, Deck = deck, PrizeSet = set.Info.Code, Week = week, Day = Today(profile), Seed = seed,
                Seats = new[] { you }.Concat(room).ToArray(),
            };
            e.Rounds = new Swiss(e.Seats.Length, Block.Rounds, seed) { YouSeat = 0 };
            e.Rounds.Pair(0);
            profile.Weekend.Entry = e;
            return e;
        }

        // ---- Your duels ---------------------------------------------------------------------------

        /// <summary>
        /// Your next match if it can be played now: a round on the rounds' day, a cut match on the cut's day (the calendar off: none).
        /// match: the round (0-3) or 10 + the cut match; cut: a Sunday match.
        /// </summary>
        public (int match, BracketEntrant opponent, bool cut)? YourNext(Profile profile, GameCalendar? calendar)
        {
            if (calendar != null && calendar.Schedule.IsEmpty) return null;
            var e = EntryOf(profile);
            if (e == null) return null;
            int m = CurrentMatch(profile);
            if (m < 0) return null;
            bool cut = m >= CutMatchBase;
            if (Today(profile) != (cut ? CutDate(e) : e.Day)) return null;
            var them = OpponentAt(e, m);
            return them == null ? ((int, BracketEntrant, bool)?)null : (m, them, cut);
        }

        /// <summary>A duel's seed: Hash.Mix(entry seed, 0xD0E1, match * 16 + attempt) (as <see cref="Brackets.DuelSeed"/>).</summary>
        public static uint DuelSeed(WeekendEntry e, int match, int attempt) => Hash.Mix(e.Seed, DuelSalt, (uint)(match * 16 + attempt));

        /// <summary>
        /// Starts your duel at your match now (<see cref="YourNext"/>): marks it live (save right after: a reload replays it; the app's
        /// "liveduel weekend" line settles a quit as a loss) and returns its seed, the next one each start (each game of a best of
        /// three too). 0 when no match of yours can be played now or a road duel is live.
        /// </summary>
        public uint StartYours(Profile profile)
        {
            if (profile == null || LiveDuels.RoadBlocked(profile) != null || LiveDuels.CapsuleBlocked(profile) != null) return 0;
            var next = YourNext(profile, null);
            var e = EntryOf(profile);
            if (next == null || e == null) return 0;
            int m = next.Value.match;
            if (e.LiveMatch != m && e.LiveMatch >= 0) e.Attempt = 0;
            e.LiveMatch = m;
            return DuelSeed(e, m, e.Attempt++ % 16);
        }

        /// <summary>The calendar event your current match belongs to (<see cref="WeekendBlock.RoundsEventId"/> or CutEventId); read it before <see cref="RecordYours"/>.</summary>
        public string? EventFor(Profile profile)
        {
            int m = CurrentMatch(profile);
            return m < 0 ? null : m < CutMatchBase ? Block.RoundsEventId : Block.CutEventId;
        }

        private double Odds(BracketEntrant a, BracketEntrant b, Matchups? matchups) => Brackets.Odds(a, b, matchups);

        /// <summary>
        /// Your duel at your current table (winner 0 you, 1 them, 2 draw), its end, then the CPU tables and pay as 6.4-6.6. A draw
        /// replays. A counted end (Natural, TurnCap, YataLock) is "played"; a concession or a duel left mid-way is a loss that isn't
        /// (no EXP, no Saturday pack). Counts the win or loss against the character (<see cref="Profile.AddWin"/>, as Locals) and earns
        /// EXP as a repeat Library duel, level-ups paying tokens, never DP. Null when no match of yours. The caller counts the calendar
        /// (event id from <see cref="EventFor"/>, read first) and saves.
        /// </summary>
        public WeekendResult? RecordYours(Profile profile, Library library, int winner, DuelEnd end, Matchups? matchups)
        {
            var e = EntryOf(profile);
            if (e == null) return null;
            int m = CurrentMatch(profile);
            if (m < 0) return null;
            var them = OpponentAt(e, m);
            if (them == null) return null;
            var result = new WeekendResult();
            var reward = result.Reward;
            var news = new WeekendNews();
            var parts = new List<string>();
            e.LiveMatch = -1;
            bool conceded = end == DuelEnd.Conceded || end == DuelEnd.Left;
            if (end == DuelEnd.Left) winner = 1;
            bool played = GameCalendar.Counts(end);
            reward.Conceded = Circuits.Forfeits(winner, conceded);
            profile.NoteResult($"weekend:{Block.Id}.{m}", winner);
            int you = e.YouSeatIndex;
            if (winner == 0 || winner == 1)
            {
                if (winner == 1) profile.Losses[them.Character] = profile.Losses.GetValueOrDefault(them.Character) + 1;
                else profile.AddWin(them.Character, reward);
                if (m < CutMatchBase)
                {
                    var t = e.Rounds.TableOf(m, you)!;
                    e.Rounds.Decide(t, winner == 0 ? you : t.Other(you), played);
                    e.Attempt = 0;
                    e.Rounds.CoinRound(m, (a, b) => Odds(e.Seats[a], e.Seats[b], matchups));
                    int w = e.Rounds.WinsOf(you), l = e.Rounds.LossesOf(you);
                    parts.Add($"Round {m + 1} {(winner == 0 ? "won" : "lost")} · {w}-{l}");
                    if (!e.Rounds.Done) TryPair(e, m + 1);
                    else AfterRounds(profile, e, result, news, parts);
                }
                else
                    RecordCut(profile, e, m - CutMatchBase, winner, matchups, result, news, parts);
            }
            else
            {
                result.Replay = true;
                parts.Add(m < CutMatchBase ? "A draw: the round is played again" : "A draw: the game is played again");
            }
            if (!reward.Conceded)
            {
                reward.Exp = Leveling.DuelExp(library?.ExpCircuit ?? 0, winner, false);
                // Cup duels' level-ups pay tokens, never DP (the brackets' rule).
                reward.LevelUps = Leveling.AddExp(profile, reward.Exp, payDp: false);
                foreach (var up in reward.LevelUps) parts.Add(Leveling.Describe(up));
                result.Events.AddRange(reward.LevelUps.Select(u => "level:" + u.Level));
            }
            else parts.Add(end == DuelEnd.Left ? "Left mid-duel: a loss" : "Conceded: a loss");
            reward.Dp = news.Dp;
            reward.Tokens += news.Tokens;
            foreach (var ev in news.Events) if (!result.Events.Contains(ev)) result.Events.Add(ev);
            // A lost finish bonus (JAK-156) is news too, even when nothing was paid (a 0-3 with a round conceded).
            if (news.Dp > 0 || news.PacksOwed > 0 || news.Tokens > 0 || news.FinishMissed) result.Paid = news;
            reward.Summary = string.Join(" · ", parts.Where(p => p.Length > 0));
            news.Summary = reward.Summary;
            return result;
        }

        /// <summary>Your cut match recorded: one game a duel in a best of three; decided: the round's other match coined, and, once you're out or the cut is done, finished.</summary>
        private void RecordCut(Profile profile, WeekendEntry e, int cm, int winner, Matchups? matchups, WeekendResult result, WeekendNews news, List<string> parts)
        {
            var b = e.Cut!;
            var (a, _) = b.Pair(cm);
            bool youAreA = a == b.YourSlot;
            bool aWon = (winner == 0) == youAreA;
            int bo = BestOf(b, cm);
            bool decided = true;
            if (bo > 1)
            {
                if (aWon) e.CutGamesA[cm]++; else e.CutGamesB[cm]++;
                e.CutLastLoser[cm] = aWon ? 1 : 0;
                result.Game = e.CutGamesA[cm] + e.CutGamesB[cm];
                int yours = youAreA ? e.CutGamesA[cm] : e.CutGamesB[cm], theirs = youAreA ? e.CutGamesB[cm] : e.CutGamesA[cm];
                decided = Math.Max(yours, theirs) >= bo / 2 + 1;
                result.NextGame = !decided;
                parts.Add($"Game {result.Game} to {(winner == 0 ? "you" : "them")} · {yours}-{theirs}");
            }
            if (!decided) return;
            Brackets.Decide(b, cm, aWon ? 0 : 1);
            e.Attempt = 0;
            CoinCut(e, matchups, stopAtYours: true);
            if (winner == 1)
            {
                result.Out = true;
                result.Placement = b.Placement();
                parts.Add(result.Placement == 1 ? "2nd" : "Out in the semi-finals: 3rd-4th");
            }
            else if (cm == b.Final)
            {
                result.Title = true;
                result.Placement = 0;
                parts.Add($"{Block.Name} won!");
            }
            else parts.Add("Through to the final");
            if (b.Done) FinishCut(profile, e, news, parts);
        }

        /// <summary>Coins every pending CPU match of the cut, round by round (stopping before a match of yours when asked).</summary>
        private void CoinCut(WeekendEntry e, Matchups? matchups, bool stopAtYours)
        {
            var b = e.Cut;
            if (b == null) return;
            for (int round = b.CurrentRound(); round < b.Rounds; round++)
            {
                foreach (var m in b.MatchesIn(round).ToList())
                {
                    if (!b.Pending(m) || b.IsYours(m)) continue;
                    var (sa, sb) = b.Pair(m);
                    double p = Odds(b.Slots[sa], b.Slots[sb], matchups);
                    int bo = BestOf(b, m);
                    if (bo > 1) p = Brackets.SeriesOdds(p, bo);
                    Brackets.Decide(b, m, Brackets.Coin(b.Seed, m) < p ? 0 : 1);
                }
                if (stopAtYours && b.YourMatch() >= 0) return;
                if (b.MatchesIn(round).Any(m => b.Winners[m] < 0)) return;   // your match still open in this round
            }
        }

        private bool Swept(WeekendEntry e)
        {
            int you = e.YouSeatIndex;
            var mine = e.Rounds.Tables.Where(t => t.Has(you)).ToList();
            return mine.Count == e.Rounds.Rounds && mine.All(t => t.Winner == you && t.Played);
        }

        private bool AllPlayed(WeekendEntry e)
        {
            int you = e.YouSeatIndex;
            var mine = e.Rounds.Tables.Where(t => t.Has(you)).ToList();
            return mine.Count == e.Rounds.Rounds && mine.All(t => t.Played);
        }

        /// <summary>A division's finish bonus at this many Saturday wins (JAK-156): Finish[wins], 0 when the list is empty or short.</summary>
        public static int FinishFor(WeekendDivision d, int wins) =>
            d == null || wins < 0 || wins >= d.Finish.Length ? 0 : d.Finish[wins];

        /// <summary>
        /// Whether the finish bonus is still to be had or was paid (JAK-156): every decided Saturday round of yours was played
        /// (for the screens: "still on" while the rounds run; after round 3, whether it was earned). False for null.
        /// </summary>
        public bool FinishAlive(WeekendEntry e)
        {
            if (e?.Rounds == null) return false;
            if (e.Rounds.Done) return AllPlayed(e);
            int you = e.YouSeatIndex;
            return e.Rounds.Tables.Where(t => t.Has(you) && t.Decided).All(t => t.Played);
        }

        /// <summary>"all three rounds played" (the rounds in words: three for 8 seats, four for 16).</summary>
        private string AllRoundsWords => $"all {(Block.Rounds == 3 ? "three" : Block.Rounds == 4 ? "four" : Block.Rounds.ToString(CultureInfo.InvariantCulture))} rounds played";

        /// <summary>
        /// Round 3 decided (JAK-156, spec 2.1): every round of yours played (<see cref="AllPlayed"/>) pays the room's finish bonus at your
        /// Saturday wins under <see cref="Ledger.WeekendFinish"/>, once an entry (into <see cref="WeekendEntry.PaidFinish"/>, never PaidDp);
        /// a round not played loses it whole (<see cref="WeekendNews.FinishMissed"/>). A room without a finish list: nothing.
        /// </summary>
        private void PayFinish(Profile profile, WeekendEntry e, WeekendDivision d, WeekendNews news, List<string> parts)
        {
            if (d.Finish.Length == 0 || !e.Rounds.Done) return;
            if (!AllPlayed(e))
            {
                news.FinishMissed = true;
                parts.Add("No finish bonus: a round wasn't played out");
                return;
            }
            int dp = e.PaidFinish > 0 || e.FinishSettled ? 0 : FinishFor(d, e.Rounds.WinsOf(e.YouSeatIndex));
            if (dp <= 0) return;
            EarnFinish(profile, e, dp, news);
            parts.Add($"Finish bonus +{dp.ToString("N0", CultureInfo.InvariantCulture)} DP ({AllRoundsWords})");
        }

        /// <summary>The finish bonus's one DP move (round 3 and the catch-up): Earn under weekend.finish, into PaidFinish and the news (Dp and Finish).</summary>
        private static void EarnFinish(Profile profile, WeekendEntry e, int dp, WeekendNews news)
        {
            profile.Earn(Ledger.WeekendFinish, dp);
            e.PaidFinish += dp;
            news.Dp += dp;
            news.Finish += dp;
        }

        /// <summary>The pay index of a record below the cut: 3 for the best such record (8/3: 1-2), then one more a win fewer.</summary>
        private int PlaceBelow(int wins, int places) => Math.Max(3, Math.Min(places - 1, 3 + (Block.TopBelowCut - wins)));

        /// <summary>Your placement as the board writes it: 0-2 in the cut, else your record's place; -1 while undecided.</summary>
        private int PlacementOf(WeekendEntry e, WeekendDivision d)
        {
            if (!e.Rounds.Done || e.Cut == null) return -1;
            if (e.Cut.YourSlot >= 0) return e.Cut.Placement();
            return PlaceBelow(e.Rounds.WinsOf(e.YouSeatIndex), d.Pay.Length);
        }

        /// <summary>Pays up to a placement's totals: the difference from what pay-as-you-go already gave; prize packs owed, each from its own seed.</summary>
        private void PayTo(Profile profile, WeekendEntry e, int dpTarget, int packsTarget, WeekendNews news)
        {
            int dp = Math.Max(0, dpTarget - e.PaidDp);
            if (dp > 0)
            {
                profile.Earn(Ledger.Weekend, dp);
                e.PaidDp += dp;
                news.Dp += dp;
            }
            int packs = Math.Max(0, packsTarget - e.PaidPacks);
            for (int k = 0; k < packs; k++)
                profile.Weekend.Owed.Add((Hash.Mix(e.Seed, PackSalt, (uint)(e.PaidPacks + k)), e.PrizeSet));
            e.PaidPacks += packs;
            news.PacksOwed += packs;
        }

        /// <summary>Round 3 decided: the cut built; in it, 3rd-4th's pay and packs at once (+ the sweep pack for 3-0, all played); out, your record's.</summary>
        private void AfterRounds(Profile profile, WeekendEntry e, WeekendResult? result, WeekendNews news, List<string> parts)
        {
            Prepare(e);
            var d = Block.Division(e.Division);
            if (d == null || e.Cut == null) return;
            int you = e.YouSeatIndex;
            string record = $"{e.Rounds.WinsOf(you)}-{e.Rounds.LossesOf(you)}";
            if (e.Cut.YourSlot >= 0)
            {
                int packs = d.Packs[2] + (Swept(e) ? Block.SweepPack : 0);
                PayTo(profile, e, d.Pay[2], packs, news);
                if (result != null) { result.MadeCut = true; result.Placement = -1; }
                parts.Add($"Into the top four at {record}");
            }
            else
            {
                int place = PlaceBelow(e.Rounds.WinsOf(you), d.Pay.Length);
                PayTo(profile, e, d.Pay[place], AllPlayed(e) ? d.Packs[place] : 0, news);
                if (result != null) { result.Out = true; result.Placement = place; }
                parts.Add($"Out at {record}");
            }
            // The placement's own parts show placement only (news.Dp - news.Finish); the finish bonus is its own part after them.
            AddPayParts(news.Dp - news.Finish, news.PacksOwed, news.Tokens, parts);
            PayFinish(profile, e, d, news, parts);
        }

        private static void AddPayParts(int dp, int packs, int tokens, List<string> parts)
        {
            if (dp > 0) parts.Add($"+{dp.ToString("N0", CultureInfo.InvariantCulture)} DP");
            if (packs > 0) parts.Add($"{packs} prize pack{(packs > 1 ? "s" : "")} at the counter");
            if (tokens > 0) parts.Add($"+{tokens} Card Token{(tokens > 1 ? "s" : "")}");
        }

        /// <summary>The cut done: your placement's totals (the difference), a first title's tokens once per division, and Gus's board, once.</summary>
        private void FinishCut(Profile profile, WeekendEntry e, WeekendNews news, List<string> parts)
        {
            var b = e.Cut;
            var d = Block.Division(e.Division);
            if (b == null || !b.Done || d == null) return;
            int before = news.Dp, beforePacks = news.PacksOwed, beforeTokens = news.Tokens;
            int place = PlacementOf(e, d);
            if (b.YourSlot >= 0 && place >= 0 && place <= 2)
            {
                PayTo(profile, e, d.Pay[place], d.Packs[place] + (Swept(e) ? Block.SweepPack : 0), news);
                if (place == 0)
                {
                    if (!news.Events.Contains(TitleEvent)) news.Events.Add(TitleEvent);
                    if (Block.FirstTitleTokens > 0 && profile.Seen.Add(TokenSeen(d.Id)))
                    {
                        profile.Tokens += Block.FirstTitleTokens;
                        news.Tokens += Block.FirstTitleTokens;
                    }
                }
            }
            if (!profile.Weekend.Board.Any(x => x.week == e.Week && x.division == e.Division))
            {
                var champ = b.Slots[b.Champion];
                profile.Weekend.Board.Add((e.Week, e.Division, Math.Max(0, place), champ.You ? BracketEntrant.YouId : champ.Character));
            }
            AddPayParts(news.Dp - before, news.PacksOwed - beforePacks, news.Tokens - beforeTokens, parts);
        }

        // ---- Settling (6.7) -----------------------------------------------------------------------

        /// <summary>
        /// Settles what the day can no longer hold: on any day but the rounds' day, every unplayed round of yours is a loss (not
        /// played: no Saturday pack), the CPU tables coined, round 3's pay as usual; past the cut's day (or before the rounds' day:
        /// a calendar restarted), your unplayed cut matches are lost and the rest coined; out of the cut, the cut is coined at the turn
        /// after the rounds' day. The cut done: its pay and the board. A finished entry of an earlier week is dropped. Never pays twice.
        /// An orphaned entry (<see cref="IsOrphan"/>) is dropped unpaid once stale; another registered event's entry is never touched.
        /// </summary>
        private WeekendNews? Settle(Profile profile, Matchups? matchups)
        {
            if (DropOrphan(profile) is WeekendNews dropped) return dropped;
            var e = EntryOf(profile);
            if (e == null) return null;
            int day = Today(profile);
            var news = new WeekendNews();
            var parts = new List<string>();
            int you = e.YouSeatIndex;
            bool moved = false;
            if (!e.Rounds.Done && day != e.Day)
            {
                int forfeits = 0;
                for (int guard = 0; !e.Rounds.Done && guard <= e.Rounds.Rounds; guard++)
                {
                    int r = e.Rounds.CurrentRound;
                    if (!e.Rounds.TablesIn(r).Any() && !TryPair(e, r)) break;
                    if (e.Rounds.TableOf(r, you) is SwissTable t && !t.Decided) { e.Rounds.Decide(t, t.Other(you), played: false); forfeits++; }
                    e.Rounds.CoinRound(r, (a, b) => Odds(e.Seats[a], e.Seats[b], matchups));
                }
                if (!e.Rounds.Done)
                {
                    // Rounds that can't be paired (a hand-edited save): the entry is dropped, as a broken entry is at load.
                    profile.Weekend.Entry = null;
                    return null;
                }
                e.LiveMatch = -1;
                e.Attempt = 0;
                if (forfeits > 0) parts.Add($"{Block.Name}: {forfeits} unplayed round{(forfeits > 1 ? "s" : "")} lost");
                AfterRounds(profile, e, null, news, parts);
                moved = true;
            }
            // The catch-up (JAK-156, spec 2.1 rule 3; decision W6): an entry whose rounds were done before the finish bonus existed, all
            // played, with nothing paid, is paid now. New entries pay at round 3, so they never get here (PaidFinish is set then). Only a
            // save that has never earned weekend.finish can be owed one: the bonus is paid once an entry and an older build never paid it,
            // so a ledger with any (a deleted or hand-edited "weekendpaid" line on an entry already paid) is not paid again.
            if (e.Rounds.Done && e.PaidFinish == 0 && !e.FinishSettled && profile.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) == 0 && AllPlayed(e) && Block.Division(e.Division) is WeekendDivision fd
                && FinishFor(fd, e.Rounds.WinsOf(you)) is int owed && owed > 0)
            {
                EarnFinish(profile, e, owed, news);
                parts.Add($"{Block.Name}: finish bonus +{owed.ToString("N0", CultureInfo.InvariantCulture)} DP ({AllRoundsWords})");
                moved = true;
            }
            if (e.Rounds.Done && e.Cut != null && !e.Cut.Done)
            {
                var b = e.Cut;
                int cutDate = CutDate(e);
                bool youIn = b.YourMatch() >= 0;
                if (youIn && (day > cutDate || day < e.Day))
                {
                    int lost = 0;
                    while (b.YourMatch() is int m && m >= 0)
                    {
                        var (a, _) = b.Pair(m);
                        Brackets.Decide(b, m, a == b.YourSlot ? 1 : 0);
                        lost++;
                        CoinCut(e, matchups, stopAtYours: true);
                    }
                    e.LiveMatch = -1;
                    e.Attempt = 0;
                    parts.Add($"{Block.Name}: {lost} unplayed top-four match{(lost > 1 ? "es" : "")} lost");
                    CoinCut(e, matchups, stopAtYours: false);
                    moved = true;
                }
                else if (!youIn && day != e.Day)
                {
                    CoinCut(e, matchups, stopAtYours: false);
                    moved = true;
                }
            }
            if (e.Rounds.Done && e.Cut != null && e.Cut.Done && !profile.Weekend.Board.Any(x => x.week == e.Week && x.division == e.Division))
            {
                FinishCut(profile, e, news, parts);
                if (e.Cut.Slots[e.Cut.Champion] is BracketEntrant champ) parts.Add(champ.You ? "You took the title" : $"Won by {champ.Character}");
                moved = true;
            }
            if (Finished(profile, e) && profile.Calendar.WeekOf(day) != e.Week) profile.Weekend.Entry = null;
            if (!moved) return null;
            news.Summary = string.Join(" · ", parts.Where(p => p.Length > 0));
            return news;
        }

        public WeekendNews? OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Matchups? matchups) =>
            profile == null ? null : Settle(profile, matchups);

        /// <summary>At load (6.7): the same settle as a turn's, for a save whose day moved past a phase (or a calendar restarted). The calendar off: nothing (kept untouched).</summary>
        public WeekendNews? SettleStale(Profile profile, GameCalendar? calendar, Matchups? matchups)
        {
            if (profile == null || calendar == null || calendar.Schedule.IsEmpty) return null;
            return Settle(profile, matchups);
        }

        // ---- The calendar seam (6.10) -------------------------------------------------------------

        /// <summary>The cup claims every week (when: weekend).</summary>
        public bool ClaimsWeek(Profile profile, int week) => Block.When == "weekend";

        /// <summary>
        /// The rounds' event: your rounds unplayed on the rounds' day (held from entry, before any duel). The cut's: a match of yours
        /// left in the cut on the cut's day. Read from the save only.
        /// </summary>
        public bool InProgress(Profile profile, GameCalendar? calendar, string eventId)
        {
            var e = EntryOf(profile);
            if (e == null) return false;
            int day = Today(profile);
            if (eventId == Block.RoundsEventId) return !e.Rounds.Done && day == e.Day;
            if (eventId == Block.CutEventId) return e.Rounds.Done && e.Cut != null && e.Cut.YourMatch() >= 0 && day == CutDate(e);
            return false;
        }

        /// <summary>
        /// Close up's weekend clause (6.7), appended after Stage 2's, Last call's and Overtime's: "Your unplayed rounds count as losses."
        /// while your rounds are unplayed on their day; "Your unplayed matches count as losses; you keep what you've won." while a cut
        /// match of yours is left on its day; else null. (The question before it is the calendar event's CloseUpLine.)
        /// </summary>
        public string? CloseUpLine(Profile profile, GameCalendar? calendar)
        {
            if (profile == null || calendar == null || calendar.Schedule.IsEmpty) return null;
            if (InProgress(profile, calendar, Block.RoundsEventId)) return "Your unplayed rounds count as losses.";
            if (InProgress(profile, calendar, Block.CutEventId)) return "Your unplayed matches count as losses; you keep what you've won.";
            return null;
        }

        // ---- Deck lock and prize packs -------------------------------------------------------------

        /// <summary>The entered deck can't be edited or deleted while the cup has a match of yours.</summary>
        public bool DeckLocked(Profile profile, string deck) =>
            EntryOf(profile) is WeekendEntry e && !string.IsNullOrEmpty(deck) && e.Deck == deck && CurrentMatch(profile) >= 0;

        /// <summary>
        /// Opens every owed prize pack whose set the shelf has, each with OpenPack(set, new Random(seed), 0): Paid 0 copies, refund
        /// cap 0. A pack whose set isn't on the shelf stays owed. Never inside a turn or a settle. Save after.
        /// </summary>
        public List<List<(Pull pull, bool isNew, Added added)>> Collect(Profile profile, TournamentShelf tournament)
        {
            var opened = new List<List<(Pull, bool, Added)>>();
            if (profile == null || tournament == null) return opened;
            var owed = profile.Weekend.Owed;
            for (int i = 0; i < owed.Count;)
            {
                var (seed, code) = owed[i];
                var set = tournament.Sets.FirstOrDefault(s => s.Info.Code == code);
                if (set == null) { i++; continue; }
                owed.RemoveAt(i);
                opened.Add(profile.OpenPack(set, new Random(unchecked((int)seed)), 0, out _));
            }
            return opened;
        }

        /// <summary>A board line's place in words: "1st", "2nd", "3rd-4th", or the record below the cut ("1-2").</summary>
        public string PlacementText(int placement)
        {
            if (placement == 0) return "1st";
            if (placement == 1) return "2nd";
            if (placement == 2) return "3rd-4th";
            int wins = Block.TopBelowCut - (placement - 3);
            return wins >= 0 ? $"{wins}-{Block.Rounds - wins}" : "Out";
        }
    }
}
