using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>A personal best (docs/dev/CAREER-SPEC-2026-12-01.md 3.3): its value and where it was set.</summary>
    public sealed class CareerBest
    {
        public string Key = "", Date = "", Mode = "", Opponent = "", Deck = "";
        public int Value, Cycle;
    }

    /// <summary>One deck's line in the Career (keyed by the deck's name at the time; a rename starts a new line).</summary>
    public sealed class CareerDeck
    {
        public string Name = "";
        /// <summary>FNV-1a of the sorted main deck (base codes): the Scorebook shows "formerly &lt;name&gt;" when two lines match.</summary>
        public uint Hash;
        public int Duels, Wins;
        /// <summary>A loaner, lent or rental deck played it (the last time).</summary>
        public bool Loaner;
    }

    /// <summary>A deck Many Hands counted (spec 4.4): when, its main deck as base codes, its name.</summary>
    public sealed class CareerHand
    {
        public string Date = "", Name = "";
        public List<uint> Main = new List<uint>();
    }

    /// <summary>An accomplishment's record: times earned (duel scope) or tier reached (career scope), and the first date.</summary>
    public sealed class AccRecord
    {
        public string Id = "", First = "";
        public int Times, Tier;
    }

    /// <summary>
    /// Gus's Scorebook on the save (<see cref="Profile.Career"/>; docs/dev/CAREER-SPEC-2026-12-01.md 3 and 6): career totals, the
    /// 14 bests, the card, deck, Many Hands and partner tables, accomplishments earned and the title worn. Only
    /// <see cref="Accomplishments"/> changes it (and <see cref="ReadLine"/>). Every save key starts with <see cref="Prefix"/>, but
    /// "acc" and "title"; free text (deck names) is always last on a line. A default record writes nothing, so a save without
    /// Career data that nobody back-fills re-saves byte-identical. New Game+ leaves it alone.
    /// </summary>
    public sealed class CareerStats
    {
        public const string Prefix = "career";
        private const string Since_ = "careersince", Bf = "careerbf", Total_ = "career", Best = "careerbest", Card = "careercard",
            DeckLine = "careerdeck", Hand = "careerhand", Partner = "careerpartner", Acc = "acc", TitleLine = "title";
        /// <summary>Stage 2's lines (CALENDAR-SPEC 6.2). "accday"/"accweek" are whole keys (Profile.Load routes them here by name).</summary>
        private const string AccDayLine = "accday", AccWeekLine = "accweek", DayLine = "careerday", WeekLine = "careerweek",
            WeekSetLine = "careerweekset", LastLine = "careerlast";

        /// <summary>The week sets of 7.2: weekdays won (0 Monday), opponents beaten, own decks won with, in-duel accomplishments met.</summary>
        public const string WinDays = "windays", Beaten = "beaten", OwnDecks = "owndecks", Accs = "accs";
        public static IReadOnlyList<string> WeekSetNames { get; } = new[] { WinDays, Beaten, OwnDecks, Accs };
        /// <summary>The week buckets (7.2): counted duels and wins.</summary>
        public static IReadOnlyList<string> WeekBucketKeys { get; } = new[] { "duels", "wins" };
        /// <summary>The day buckets: every per-duel key of <see cref="DuelStats.Keys"/> (one-on-one) and duels, wins (every counted duel).</summary>
        public static bool IsDayBucketKey(string key) => key == "duels" || key == "wins" || DuelStats.Keys.Contains(key);
        /// <summary>A week operand: a week bucket or a week set (its size).</summary>
        public static bool IsWeekKey(string key) => WeekBucketKeys.Contains(key) || WeekSetNames.Contains(key);

        /// <summary>Bounds on what Stage 2 reads back (a hand-edited save can't grow them without end).</summary>
        private const int SetMax = 500, LastMax = 5000;
        /// <summary>The longest deck name a week set keeps.</summary>
        public const int DeckNameMax = 200;

        /// <summary>The first day counted (a new save: its start; an old save: its first load). Null: nothing counted yet.</summary>
        public DateTime? Since;
        /// <summary>The one-time back-fill ran (<see cref="Accomplishments.Backfill"/>), or this save was made new.</summary>
        public bool BackfillDone;
        /// <summary>The keys the back-fill filled from the save's old record ("from Gus's memory").</summary>
        public List<string> FromMemory = new List<string>();

        /// <summary>Career totals by key ("career &lt;key&gt; &lt;value&gt;"; only non-zero ones are saved). "streak" is the current run.</summary>
        public Dictionary<string, int> Totals { get; } = new Dictionary<string, int>();
        /// <summary>The bests of 3.3 by key.</summary>
        public Dictionary<string, CareerBest> Bests { get; } = new Dictionary<string, CareerBest>();
        /// <summary>Plays and finishes by base card code.</summary>
        public Dictionary<uint, (int plays, int finishes)> Cards { get; } = new Dictionary<uint, (int plays, int finishes)>();
        /// <summary>The deck table, by the deck's name.</summary>
        public Dictionary<string, CareerDeck> Decks { get; } = new Dictionary<string, CareerDeck>();
        /// <summary>The decks Many Hands counted, in order.</summary>
        public List<CareerHand> Hands { get; } = new List<CareerHand>();
        /// <summary>Tag duels and wins per partner (character id).</summary>
        public Dictionary<string, (int duels, int wins)> Partners { get; } = new Dictionary<string, (int duels, int wins)>();
        /// <summary>Accomplishments earned, by id.</summary>
        public Dictionary<string, AccRecord> Earned { get; } = new Dictionary<string, AccRecord>();
        /// <summary>The title worn on your plate ("" for none).</summary>
        public string Title = "";

        // ---- Stage 2 (CALENDAR-SPEC 6.2, 7): one day's and one week's records, kept current by Accomplishments ----

        /// <summary>The day <see cref="DayBuckets"/> and <see cref="DayAccs"/> belong to (-1: none).</summary>
        public int ChallengeDay = -1;
        /// <summary>The week <see cref="WeekBuckets"/>, <see cref="WeekSets"/> and <see cref="WeekAccs"/> belong to (-1: none).</summary>
        public int ChallengeWeek = -1;
        /// <summary>Today's buckets ("careerday"; only non-zero ones are saved).</summary>
        public Dictionary<string, int> DayBuckets { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>This week's buckets ("careerweek": duels, wins).</summary>
        public Dictionary<string, int> WeekBuckets { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>This week's sets ("careerweekset"), by <see cref="WeekSetNames"/>.</summary>
        public Dictionary<string, SortedSet<string>> WeekSets { get; } = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        /// <summary>Daily challenges met today: id -> paid ("accday"; false: held, waiting for the day's minimum).</summary>
        public Dictionary<string, bool> DayAccs { get; } = new Dictionary<string, bool>(StringComparer.Ordinal);
        /// <summary>Weekly challenges met this week: id -> paid ("accweek").</summary>
        public Dictionary<string, bool> WeekAccs { get; } = new Dictionary<string, bool>(StringComparer.Ordinal);
        /// <summary>Your last counted one-on-one result against each opponent ("careerlast"): 'W', 'L' or 'D'.</summary>
        public Dictionary<string, char> Last { get; } = new Dictionary<string, char>(StringComparer.Ordinal);

        /// <summary>A week set's size (0 when none).</summary>
        public int WeekSetSize(string set) => WeekSets.TryGetValue(set, out var v) ? v.Count : 0;

        /// <summary>
        /// The weekdays of <paramref name="week"/> you've won on (0 = Monday), in order: "careerweekset &lt;week&gt; windays". Empty for any
        /// week but the one the records belong to: they are only dropped when the next duel is counted, so until then they are last week's.
        /// </summary>
        public IReadOnlyList<int> WonDays(int week) =>
            week >= 0 && ChallengeWeek == week && WeekSets.TryGetValue(WinDays, out var won)
                ? won.Select(d => int.Parse(d, CultureInfo.InvariantCulture)).OrderBy(d => d).ToList() : new List<int>();

        internal bool WeekSetHas(string set, string value) => WeekSets.TryGetValue(set, out var v) && v.Contains(value);

        internal void WeekSetAdd(string set, string value)
        {
            if (!WeekSets.TryGetValue(set, out var v)) WeekSets[set] = v = new SortedSet<string>(StringComparer.Ordinal);
            if (v.Count < SetMax) v.Add(value);
        }

        internal static void AddTo(Dictionary<string, int> buckets, string key, int n)
        {
            if (n <= 0) return;
            buckets[key] = Sat(buckets.TryGetValue(key, out var v) ? v : 0, n);
        }

        /// <summary>Moves the day records to <paramref name="day"/>: another day's are dropped (held dailies forfeited).</summary>
        internal void StartDay(int day)
        {
            if (ChallengeDay == day) return;
            ChallengeDay = day;
            DayBuckets.Clear();
            DayAccs.Clear();
        }

        /// <summary>Moves the week records to <paramref name="week"/>: another week's are dropped (held weeklies forfeited).</summary>
        internal void StartWeek(int week)
        {
            if (ChallengeWeek == week) return;
            ChallengeWeek = week;
            WeekBuckets.Clear();
            WeekSets.Clear();
            WeekAccs.Clear();
        }

        /// <summary>After a load: keeps only <paramref name="day"/>'s and <paramref name="week"/>'s records (written by <see cref="Profile.Load"/>).</summary>
        public void AfterLoad(int day, int week)
        {
            if (_readDays.Count > 0)
            {
                ChallengeDay = -1;
                DayBuckets.Clear();
                DayAccs.Clear();
                if (_readDays.TryGetValue(day, out var applies)) { ChallengeDay = day; foreach (var a in applies) a(this); }
                _readDays.Clear();
            }
            if (_readWeeks.Count > 0)
            {
                ChallengeWeek = -1;
                WeekBuckets.Clear();
                WeekSets.Clear();
                WeekAccs.Clear();
                if (_readWeeks.TryGetValue(week, out var applies)) { ChallengeWeek = week; foreach (var a in applies) a(this); }
                _readWeeks.Clear();
            }
            if (ChallengeDay >= 0 && ChallengeDay != day) StartDay(day);
            if (ChallengeWeek >= 0 && ChallengeWeek != week) StartWeek(week);
            if (DayBuckets.Count == 0 && DayAccs.Count == 0) ChallengeDay = -1;
            if (WeekBuckets.Count == 0 && WeekSets.Count == 0 && WeekAccs.Count == 0) ChallengeWeek = -1;
        }

        private bool Stage2Default => DayBuckets.Count == 0 && WeekBuckets.Count == 0 && WeekSets.Values.All(v => v.Count == 0)
                                      && DayAccs.Count == 0 && WeekAccs.Count == 0 && Last.Count == 0;

        /// <summary>The keys the bests are kept under (3.3), in the Scorebook's order.</summary>
        public static IReadOnlyList<string> BestKeys { get; } = new[]
        {
            "bighit", "turndmg", "dealt", "turnsummons", "effectmon", "traps", "spells", "chainlen", "turnextradraws",
            "fastest", "longest", "lowlp", "gap", "streak",
        };

        /// <summary>Bests where fewer is better.</summary>
        public static bool LowerIsBetter(string key) => key == "fastest" || key == "lowlp";

        /// <summary>
        /// Every career key of 3.2 (scope C): the saved totals, the derived ones (played, burndmg, distinct, owndeckswon) and
        /// beaten (read live from <see cref="Profile.Wins"/> by <see cref="Accomplishments.Value"/>; <see cref="Total"/> says 0).
        /// </summary>
        public static IReadOnlyList<string> Keys { get; } = new[]
        {
            "played", "monsters", "effectmon", "normalmon", "spells", "traps",
            "spellnormal", "spellquick", "spellcont", "spellequip", "spellfield", "spellritual", "trapnormal", "trapcont", "trapcounter",
            "distinct", "summons", "specialsum", "fusion", "synchro", "xyz", "link", "tribute", "ritual",
            "dealt", "battledmg", "burndmg", "taken", "paid", "gained",
            "duels", "wins", "losses", "draws", "conceded", "left", "first", "second", "firstwins", "secondwins", "turns", "links",
            "drawn", "extradraws", "direct", "attacks", "battlekills", "finnormal", "finextra", "finbattle", "fineffect",
            "flawless", "comeback", "streak", "beaten", "owndeckswon", "loanerduels", "loanerwins", "tagduels", "tagwins", "tagdealt",
            // Secrets' counters: losses played out since your last concession, tag wins your partner finished, wins after choosing second.
            "sinceconcede", "assists", "choosesecondwins",
        };

        /// <summary>The spell kinds' keys, in <see cref="DuelStats.SpellKinds"/>' order, and the trap kinds'.</summary>
        public static readonly string[] SpellKindKeys = { "spellnormal", "spellquick", "spellcont", "spellequip", "spellfield", "spellritual" },
            TrapKindKeys = { "trapnormal", "trapcont", "trapcounter" };

        /// <summary>The ceiling of every counter (a hand-edited or runaway save saturates here instead of wrapping past the integer limit).</summary>
        public const int Cap = 100_000_000;

        /// <summary>a + b, saturating at <see cref="Cap"/>.</summary>
        internal static int Sat(int a, int b) => (int)Math.Min(Cap, (long)a + b);

        /// <summary>A counter read from a save, held at <see cref="Cap"/>.</summary>
        private static int Clamp(int n) => Math.Min(Cap, n);

        /// <summary>A career total (0 when none); played, burndmg, distinct and owndeckswon are derived.</summary>
        public int Total(string key)
        {
            switch (key)
            {
                case "played": return Sat(Sat(Get("monsters"), Get("spells")), Get("traps"));
                case "burndmg": return Math.Max(0, Get("dealt") - Get("battledmg"));
                case "distinct": return Cards.Count(c => c.Value.plays > 0);
                case "owndeckswon": return Hands.Count;
                default: return Get(key);
            }
        }

        private int Get(string key) => Totals.TryGetValue(key, out var n) ? n : 0;

        /// <summary>Adds to a saved total (nothing for 0).</summary>
        internal void Add(string key, int n)
        {
            if (n == 0) return;
            Totals[key] = Sat(Get(key), n);
        }

        /// <summary>True when <see cref="Write"/> appends nothing.</summary>
        public bool IsDefault =>
            Since == null && !BackfillDone && FromMemory.Count == 0 && Totals.Values.All(v => v == 0) && Bests.Count == 0 && Cards.Count == 0
            && Decks.Count == 0 && Hands.Count == 0 && Partners.Count == 0 && Earned.Count == 0 && Title.Length == 0 && Stage2Default;

        internal static string Day(DateTime when) => when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static string Dash(string s) => s.Length == 0 ? "-" : s;

        /// <summary>A one-word field: one with whitespace (no character id has any) is written as "" so the line still reads back.</summary>
        private static string Field(string s) => IsSafeId(s) ? s : "";

        /// <summary>A key or id that fits one space-separated save field (no whitespace; "" is not one).</summary>
        public static bool IsSafeId(string s) => s.Length > 0 && !s.Any(char.IsWhiteSpace);
        private static string Undash(string s) => s == "-" ? "" : s;

        /// <summary>FNV-1a over the sorted codes (each little-endian): the deck table's hash.</summary>
        public static uint Hash(IEnumerable<uint> codes)
        {
            uint h = 2166136261;
            foreach (var code in codes.OrderBy(c => c))
                for (int i = 0; i < 4; i++)
                {
                    h ^= (code >> (8 * i)) & 0xff;
                    h *= 16777619;
                }
            return h;
        }

        /// <summary>The key prefix of a deck's run of wins, one total per main deck; not in <see cref="Keys"/>.</summary>
        public const string DeckRunPrefix = "deckrun-";
        /// <summary>"deckrun-" + a main deck's <see cref="Hash"/> in decimal.</summary>
        public static string DeckRunKey(uint hash) => DeckRunPrefix + hash.ToString(CultureInfo.InvariantCulture);

        /// <summary>The key prefixes of a chain lesson's passes and of a character's report opened today (day + 1); not in <see cref="Keys"/>, so no data line can name them. Written by <see cref="Secrets.PassLesson"/> and <see cref="Secrets.NoteScouted"/>.</summary>
        public const string LessonPrefix = "lesson-", ScoutedPrefix = "scouted-";

        /// <summary>The save lines (spec 6.1), nothing for a default record. Called by <see cref="Profile.Save"/> after the Road's.</summary>
        public void Write(StringBuilder sb)
        {
            if (IsDefault) return;
            if (Since is DateTime since) sb.AppendLine($"{Since_} {Day(since)}");
            if (BackfillDone) sb.AppendLine($"{Bf} 1 {(FromMemory.Count > 0 ? string.Join(",", FromMemory) : "-")}");
            foreach (var t in Totals.Where(t => t.Value != 0).OrderBy(t => t.Key, StringComparer.Ordinal))
                sb.AppendLine($"{Total_} {t.Key} {t.Value}");
            foreach (var b in Bests.Values.OrderBy(b => b.Key, StringComparer.Ordinal))
                sb.AppendLine($"{Best} {b.Key} {b.Value} {Dash(b.Date)} {b.Cycle} {Dash(Field(b.Mode))} {Dash(Field(b.Opponent))} {b.Deck}".TrimEnd());
            foreach (var c in Cards.OrderBy(c => c.Key))
                sb.AppendLine($"{Card} {c.Key} {c.Value.plays} {c.Value.finishes}");
            foreach (var d in Decks.Values.OrderBy(d => d.Name, StringComparer.Ordinal))
                sb.AppendLine($"{DeckLine} {d.Duels} {d.Wins} {(d.Loaner ? 1 : 0)} {d.Hash} {d.Name}".TrimEnd());
            foreach (var h in Hands)
                sb.AppendLine($"{Hand} {Dash(h.Date)} {(h.Main.Count > 0 ? string.Join(",", h.Main) : "-")} {h.Name}".TrimEnd());
            foreach (var p in Partners.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.AppendLine($"{Partner} {p.Key} {p.Value.duels} {p.Value.wins}");
            foreach (var a in Earned.Values.OrderBy(a => a.Id, StringComparer.Ordinal))
                sb.AppendLine($"{Acc} {a.Id} {a.Times} {Dash(a.First)} {a.Tier}");
            if (Title.Length > 0) sb.AppendLine($"{TitleLine} {Title}");
            WriteStage2(sb);
        }

        /// <summary>Stage 2's lines (6.2): the day's and week's challenge records, buckets and sets, and the last results.</summary>
        private void WriteStage2(StringBuilder sb)
        {
            static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
            if (ChallengeDay >= 0)
            {
                foreach (var a in DayAccs.OrderBy(a => a.Key, StringComparer.Ordinal))
                    sb.AppendLine($"{AccDayLine} {I(ChallengeDay)} {(a.Value ? 1 : 0)} {a.Key}");
                foreach (var b in DayBuckets.Where(b => b.Value > 0).OrderBy(b => b.Key, StringComparer.Ordinal))
                    sb.AppendLine($"{DayLine} {I(ChallengeDay)} {b.Key} {I(b.Value)}");
            }
            if (ChallengeWeek >= 0)
            {
                foreach (var a in WeekAccs.OrderBy(a => a.Key, StringComparer.Ordinal))
                    sb.AppendLine($"{AccWeekLine} {I(ChallengeWeek)} {(a.Value ? 1 : 0)} {a.Key}");
                foreach (var b in WeekBuckets.Where(b => b.Value > 0).OrderBy(b => b.Key, StringComparer.Ordinal))
                    sb.AppendLine($"{WeekLine} {I(ChallengeWeek)} {b.Key} {I(b.Value)}");
                foreach (var set in WeekSetNames)
                {
                    if (!WeekSets.TryGetValue(set, out var values) || values.Count == 0) continue;
                    var text = set == OwnDecks ? string.Join("|", values.Select(EncodeDeck)) : string.Join(",", values);
                    sb.AppendLine($"{WeekSetLine} {I(ChallengeWeek)} {set} {text}");
                }
            }
            foreach (var l in Last.OrderBy(l => l.Key, StringComparer.Ordinal))
                sb.AppendLine($"{LastLine} {l.Key} {l.Value}");
        }

        /// <summary>
        /// A deck name as one field of "careerweekset &lt;week&gt; owndecks a|b|c": '%', '|', ',', whitespace and control characters
        /// percent-encoded as %XX (UTF-16 units over 0xFF as %uXXXX), so the field holds no space and splits on '|' safely.
        /// </summary>
        public static string EncodeDeck(string name)
        {
            var sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                var c = name[i];
                // A lone surrogate (half a pair) would not survive UTF-8: escaped like the rest, so the name round-trips exactly.
                bool lone = char.IsHighSurrogate(c) ? !(i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]))
                    : char.IsLowSurrogate(c) && !(i > 0 && char.IsHighSurrogate(name[i - 1]));
                if (c == '%' || c == '|' || c == ',' || char.IsWhiteSpace(c) || char.IsControl(c) || lone)
                    sb.Append(c <= 0xFF ? "%" + ((int)c).ToString("X2", CultureInfo.InvariantCulture) : "%u" + ((int)c).ToString("X4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary><see cref="EncodeDeck"/> undone; null for a malformed escape.</summary>
        public static string? DecodeDeck(string text)
        {
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c != '%') { sb.Append(c); continue; }
                bool wide = i + 1 < text.Length && text[i + 1] == 'u';
                int start = i + (wide ? 2 : 1), len = wide ? 4 : 2;
                if (start + len > text.Length
                    || !int.TryParse(text.Substring(start, len), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)) return null;
                sb.Append((char)code);
                i = start + len - 1;
            }
            return sb.ToString();
        }

        /// <summary>
        /// Reads one save line of ours ("career*", "acc", "title"): <paramref name="parts"/> are the fields after the key,
        /// <paramref name="rest"/> the line after the key, for the free text last. False: not one of ours, or malformed (skipped).
        /// </summary>
        public bool ReadLine(string key, string[] parts, string rest)
        {
            static bool Int(string s, out int n) => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
            static bool UInt(string s, out uint n) => uint.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
            switch (key)
            {
                case Since_ when parts.Length >= 1:
                    if (!DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var since)) return false;
                    Since = since;
                    return true;
                case Bf when parts.Length >= 1:
                    BackfillDone = parts[0] != "0";
                    FromMemory.Clear();
                    if (parts.Length > 1 && parts[1] != "-") FromMemory.AddRange(parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                    return true;
                case Total_ when parts.Length == 2 && Int(parts[1], out var total):
                    if (total != 0) Totals[parts[0]] = Clamp(total);
                    return true;
                case Best when parts.Length >= 6 && Int(parts[1], out var value) && Int(parts[3], out var cycle):
                    Bests[parts[0]] = new CareerBest
                    {
                        Key = parts[0], Value = value, Date = Undash(parts[2]), Cycle = cycle, Mode = Undash(parts[4]), Opponent = Undash(parts[5]),
                        Deck = Tail(rest, 6),
                    };
                    return true;
                case Card when parts.Length == 3 && UInt(parts[0], out var code) && Int(parts[1], out var plays) && Int(parts[2], out var finishes):
                    Cards[code] = (Clamp(plays), Clamp(finishes));
                    return true;
                case DeckLine when parts.Length >= 4 && Int(parts[0], out var duels) && Int(parts[1], out var wins) && UInt(parts[3], out var hash):
                {
                    var name = Tail(rest, 4);
                    Decks[name] = new CareerDeck { Name = name, Duels = Clamp(duels), Wins = Clamp(wins), Loaner = parts[2] != "0", Hash = hash };
                    return true;
                }
                case Hand when parts.Length >= 2:
                {
                    var hand = new CareerHand { Date = Undash(parts[0]), Name = Tail(rest, 2) };
                    if (parts[1] != "-")
                        foreach (var c in parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                            if (UInt(c, out var main)) hand.Main.Add(main);
                    // The same main deck twice is a duplicated line (Many Hands never counts one deck twice): kept once.
                    var sorted = hand.Main.OrderBy(c => c).ToList();
                    if (!Hands.Any(h => h.Main.OrderBy(c => c).SequenceEqual(sorted))) Hands.Add(hand);
                    return true;
                }
                case Partner when parts.Length == 3 && Int(parts[1], out var pd) && Int(parts[2], out var pw):
                    Partners[parts[0]] = (Clamp(pd), Clamp(pw));
                    return true;
                case Acc when parts.Length >= 4 && Int(parts[1], out var times) && Int(parts[3], out var tier):
                    // A line that is there was earned at least once: "acc <id> 0 ..." must not pay its first time again.
                    if (times <= 0 && tier <= 0) times = 1;
                    Earned[parts[0]] = new AccRecord { Id = parts[0], Times = Clamp(times), First = Undash(parts[2]), Tier = tier };
                    return true;
                case TitleLine when parts.Length >= 1:
                    Title = parts[0];
                    return true;
                case AccDayLine when parts.Length == 3 && Int(parts[0], out var aday) && aday >= 0 && aday <= CalendarState.MaxDay
                                     && (parts[1] == "0" || parts[1] == "1") && Accomplishments.ValidId(parts[2]):
                {
                    var (id, paid) = (parts[2], parts[1] == "1");
                    ReadDay(aday, c => c.DayAccs[id] = paid || (c.DayAccs.TryGetValue(id, out var was) && was));
                    return true;
                }
                case AccWeekLine when parts.Length == 3 && Int(parts[0], out var aweek) && aweek >= 0 && aweek <= CalendarState.MaxDay
                                      && (parts[1] == "0" || parts[1] == "1") && Accomplishments.ValidId(parts[2]):
                {
                    var (id, paid) = (parts[2], parts[1] == "1");
                    ReadWeek(aweek, c => c.WeekAccs[id] = paid || (c.WeekAccs.TryGetValue(id, out var was) && was));
                    return true;
                }
                case DayLine when parts.Length == 3 && Int(parts[0], out var bday) && bday >= 0 && bday <= CalendarState.MaxDay
                                  && IsDayBucketKey(parts[1]) && Int(parts[2], out var bval):
                {
                    var k = parts[1];
                    if (bval > 0) ReadDay(bday, c => c.DayBuckets[k] = Clamp(bval));
                    return true;
                }
                case WeekLine when parts.Length == 3 && Int(parts[0], out var bweek) && bweek >= 0 && bweek <= CalendarState.MaxDay
                                   && WeekBucketKeys.Contains(parts[1]) && Int(parts[2], out var wval):
                {
                    var k = parts[1];
                    if (wval > 0) ReadWeek(bweek, c => c.WeekBuckets[k] = Clamp(wval));
                    return true;
                }
                case WeekSetLine when parts.Length == 3 && Int(parts[0], out var sweek) && sweek >= 0 && sweek <= CalendarState.MaxDay
                                      && WeekSetNames.Contains(parts[1]):
                {
                    var set = parts[1];
                    var values = new List<string>();
                    foreach (var raw in parts[2].Split(set == OwnDecks ? '|' : ','))
                    {
                        if (raw.Length == 0) continue;
                        string? value = raw;
                        if (set == WinDays) value = Int(raw, out var wd) && wd >= 0 && wd <= 6 ? wd.ToString(CultureInfo.InvariantCulture) : null;
                        else if (set == Beaten) value = IsSafeId(raw) && !raw.Contains(',') ? raw : null;
                        else if (set == Accs) value = Accomplishments.ValidId(raw) ? raw : null;
                        else { value = DecodeDeck(raw); if (value != null && (value.Length == 0 || value.Length > DeckNameMax)) value = null; }
                        if (value != null) values.Add(value);
                    }
                    ReadWeek(sweek, c => { foreach (var v in values) c.WeekSetAdd(set, v); });
                    return true;
                }
                case LastLine when parts.Length == 2 && IsSafeId(parts[0]) && (parts[1] == "W" || parts[1] == "L" || parts[1] == "D"):
                    if (Last.Count < LastMax || Last.ContainsKey(parts[0])) Last[parts[0]] = parts[1][0];
                    return true;
                default:
                    return false;
            }
        }

        // Day and week lines read, by their day / week id, until AfterLoad knows the calendar's: then only the matching id's
        // records are kept, so a stale or far-future line can't displace today's real ones (a held or paid daily stays as saved).
        private readonly Dictionary<int, List<Action<CareerStats>>> _readDays = new Dictionary<int, List<Action<CareerStats>>>();
        private readonly Dictionary<int, List<Action<CareerStats>>> _readWeeks = new Dictionary<int, List<Action<CareerStats>>>();

        private void ReadDay(int day, Action<CareerStats> apply)
        {
            if (!_readDays.TryGetValue(day, out var list)) _readDays[day] = list = new List<Action<CareerStats>>();
            list.Add(apply);
            if (DayLineFits(day)) apply(this);   // provisional (the latest day read) until AfterLoad chooses
        }

        private void ReadWeek(int week, Action<CareerStats> apply)
        {
            if (!_readWeeks.TryGetValue(week, out var list)) _readWeeks[week] = list = new List<Action<CareerStats>>();
            list.Add(apply);
            if (WeekLineFits(week)) apply(this);
        }

        /// <summary>A day line read: true when it belongs to the day kept (a later day replaces what was read; an earlier one is dropped).</summary>
        private bool DayLineFits(int day)
        {
            if (day < ChallengeDay) return false;
            if (day > ChallengeDay) { ChallengeDay = day; DayBuckets.Clear(); DayAccs.Clear(); }
            return true;
        }

        private bool WeekLineFits(int week)
        {
            if (week < ChallengeWeek) return false;
            if (week > ChallengeWeek) { ChallengeWeek = week; WeekBuckets.Clear(); WeekSets.Clear(); WeekAccs.Clear(); }
            return true;
        }

        /// <summary>The line after its first <paramref name="skip"/> fields (each followed by one space): the free text, as written.</summary>
        internal static string Tail(string rest, int skip)
        {
            int at = 0;
            for (int i = 0; i < skip; i++)
            {
                while (at < rest.Length && rest[at] == ' ') at++;   // Profile.Load's parts skip empty fields too
                while (at < rest.Length && rest[at] != ' ') at++;
                if (at >= rest.Length) return "";
                at++;   // the one space after the field
            }
            return rest.Substring(at);
        }
    }
}
