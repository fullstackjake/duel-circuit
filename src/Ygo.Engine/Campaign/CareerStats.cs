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
            && Decks.Count == 0 && Hands.Count == 0 && Partners.Count == 0 && Earned.Count == 0 && Title.Length == 0;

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
                default:
                    return false;
            }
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
