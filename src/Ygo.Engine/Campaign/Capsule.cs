using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>Where a sitting stands. Open: packs still to reveal; Build: the editor; Seat: the seat card is up; Duel: a duel is marked live.</summary>
    public enum CapsulePhase { Open, Build, Seat, Duel }

    /// <summary>A capsule in progress (build spec 3.4): what was paid for, the pile as opened, the record so far, your deck.</summary>
    public sealed class CapsuleRun
    {
        public string Box = ""; public int Pool, Level, Round = 1, Opened, Replays;
        /// <summary>The capsule counter this sitting was started as, and its seed (fixed at payment: Hash.Mix over the save's salt, Capsules.Salt and the counter).</summary>
        public int Counter; public uint Seed;
        /// <summary>
        /// "WLC": one letter a finished round, in order (the offset depends on the order). W a win, L a loss played out (the duel ended
        /// Natural, TurnCap or YataLock), C a loss conceded or left (JAK-153: a loss everywhere, for the record and the seating, but it
        /// pays nothing and loses its fifth of the finish bonus). A save from before JAK-153 holds only W and L.
        /// </summary>
        public string Results = "";
        public int Wins => Results.Count(c => c == 'W');
        public int Losses => Results.Count(CapsulePlay.IsLoss);
        public bool Free; public double Par; public int? GusPool; public string Stamp = "";
        /// <summary>The deposit Gus holds for this sitting (JAK-153; spent under capsule.deposit at Start, earned back under
        /// capsule.deposit.back when round 5 settles; a forfeit loses it). 0 for the free seat and for a sitting open at the update.</summary>
        public int Deposit;
        public CapsulePhase Phase;
        public List<VaultPack> Packs = new List<VaultPack>();
        /// <summary>The box's met-history as it was at payment (pool -> the capsule counter it was last met in).</summary>
        public Dictionary<int, int> MetAtStart = new Dictionary<int, int>();
        /// <summary>The seat decks met in this capsule, in round order.</summary>
        public List<int> SeatsMet = new List<int>();
        /// <summary>Your deck, once saved from the pile (Main and Extra in id order).</summary>
        public Deck? Deck;
        /// <summary>
        /// Begun by a build that signs its sittings (JAK-121): the run line ends in the DP the ledger showed sittings had moved when this one
        /// last changed (<see cref="PaidThen"/>, "paid=") and a check over everything in the block but the cards ("check="). False for a
        /// sitting an earlier version saved: it is written back as it was, without them, and <see cref="CapsulePlay"/> recomputes what it can.
        /// </summary>
        internal bool Signed;
        internal int PaidThen;
        /// <summary>
        /// Read from a save and not yet compared with the data and with the profile's ledger and salt (JAK-121): the load has neither,
        /// so <see cref="CapsulePlay"/> does it the first time it reads the sitting with each. Never set on a sitting begun in this session.
        /// </summary>
        internal bool UnreadByData, UnreadByProfile;

        /// <summary>
        /// The pile: a standalone Collection of every pull (Add(code, rarity), no set code, so copies play current text). Never
        /// Profile.Collection: nothing here reaches your binder.
        /// </summary>
        public Collection Pile
        {
            get
            {
                var pile = new Collection();
                foreach (var pack in Packs)
                    foreach (var pull in pack.Pulls) pile.Add(pull.Code, pull.Rarity);
                return pile;
            }
        }
    }

    /// <summary>One box's lasting state: its shelf and lap, the seats met (pool -> capsule counter), and its Log row.</summary>
    public sealed class CapsuleBoxState
    {
        /// <summary>The lap number and the pools drawn onto the shelf in this lap, in draw order (a lap ends when every usable pool is drawn).</summary>
        public int Lap; public List<int> Drawn = new List<int>();
        public List<int> Shelf = new List<int>(); public Dictionary<int, int> Met = new Dictionary<int, int>();
        /// <summary>The Log: best wins (-1: none finished) and the level of that best, capsules finished, the highest level with a 5-0.</summary>
        public int BestWins = -1, BestLevel, Played; public int? Best50Level;
    }

    /// <summary>A 5-0's deck list on the corkboard: the newest per box and level.</summary>
    public sealed class CapsulePin { public string Box = ""; public int Level, Counter; public Deck List = new Deck(); }

    /// <summary>
    /// Gus's Time Capsule on the save (build spec 3.4): optional "capsule*" lines, none for a default state, so a save with no
    /// capsule lines re-saves byte-identical. A malformed line is skipped; a sitting that didn't load whole is dropped by
    /// <see cref="DropBroken"/> (nothing counted, no refund). Only <see cref="CapsulePlay"/> changes it.
    /// </summary>
    public sealed class CapsuleState
    {
        public const string Prefix = "capsule";
        public int Counter, LevelOpen, Finished;
        public Dictionary<string, CapsuleBoxState> Boxes = new Dictionary<string, CapsuleBoxState>();
        public List<CapsulePin> Pins = new List<CapsulePin>();
        /// <summary>box -> the framed 5-0's level: one frame a box.</summary>
        public Dictionary<string, int> Frames = new Dictionary<string, int>();
        public CapsuleRun? Active; public string? Live;

        public bool IsDefault => Counter == 0 && LevelOpen == 0 && Finished == 0 && Boxes.Count == 0 && Pins.Count == 0 && Frames.Count == 0 && Active == null && Live == null;

        private const string Main = "capsule", BoxLine = "capsulebox", MetLine = "capsulemet", LogLine = "capsulelog", PinLine = "capsulepin",
            FrameLine = "capsuleframe", Run = "capsulerun", RunPack = "capsulerunpack", RunMet = "capsulerunmet", RunSeats = "capsulerunseats",
            RunDeck = "capsulerundeck", LiveLine = "capsulelive", RunDeposit = "capsulerundeposit";

        /// <summary>
        /// A signed sitting's check (JAK-121): its block's values and the live token, so a value typed over in one of its lines is seen. The
        /// cards aren't in it (a data update may renumber them in the save): the deck is held to the pile, the pile to the vault.
        /// </summary>
        private static uint Check(CapsuleRun a, string? live) => Hash.Mix(CardUnlocks.StableHash(string.Join("|",
            a.Box, I(a.Pool), I(a.Level), a.Free ? "1" : "0", BitConverter.DoubleToInt64Bits(a.Par).ToString(Inv), a.GusPool is int g ? I(g) : "-", I(a.Round), a.Results,
            a.Phase.ToString(), I(a.Opened), a.Stamp, I(a.Counter), a.Seed.ToString(Inv), I(a.Replays), I(a.Packs.Count), I(a.Deposit), I(a.PaidThen),
            Pairs(a.MetAtStart), string.Join(" ", a.SeatsMet.Select(I)), live ?? "-")), a.Seed, Capsules.Salt);

        // Loading bookkeeping: the check a signed run line carried; whether the sitting's "capsulerun" line was read, how many packs it says, and whether any of its lines was bad.
        private bool _runLine, _runBad, _runDeposit;
        private int _runPacks = -1;
        private uint _runCheck;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string I(int n) => n.ToString(Inv);

        /// <summary>The box's state, made when first needed.</summary>
        internal CapsuleBoxState BoxState(string box)
        {
            if (!Boxes.TryGetValue(box, out var b)) Boxes[box] = b = new CapsuleBoxState();
            return b;
        }

        // ---- Writing ----------------------------------------------------------------------------------------------

        /// <summary>"&lt;id&gt;x&lt;n&gt; ... | &lt;id&gt;x&lt;n&gt; ..." (Main | Extra), each part in id order.</summary>
        internal static string DeckText(Deck d)
        {
            string Part(List<uint> cards) => string.Join(" ", cards.GroupBy(c => c).OrderBy(g => g.Key).Select(g => g.Key.ToString(Inv) + "x" + I(g.Count())));
            var main = Part(d.Main); var extra = Part(d.Extra);
            return (main.Length > 0 ? main + " " : "") + "|" + (extra.Length > 0 ? " " + extra : "");
        }

        /// <summary>Reads <see cref="DeckText"/>'s form (null when it can't); the lists come back in id order.</summary>
        internal static Deck? ParseDeck(string text, string name)
        {
            var halves = text.Split('|');
            if (halves.Length != 2) return null;
            var d = new Deck { Name = name, Campaign = true };
            for (int h = 0; h < 2; h++)
            {
                var list = h == 0 ? d.Main : d.Extra;
                foreach (var tok in halves[h].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var x = tok.IndexOf('x');
                    if (x <= 0 || !uint.TryParse(tok.Substring(0, x), NumberStyles.None, Inv, out var code) || code == 0
                        || !int.TryParse(tok.Substring(x + 1), NumberStyles.None, Inv, out var n) || n < 1 || n > 60) return null;
                    for (int i = 0; i < n; i++) list.Add(code);
                }
                list.Sort();
            }
            return d;
        }

        private static string Pairs(Dictionary<int, int> d) => string.Join(" ", d.OrderBy(p => p.Key).Select(p => I(p.Key) + ":" + I(p.Value)));

        /// <summary>Appends the capsule's save lines; nothing at all for a default state.</summary>
        public void Write(StringBuilder sb)
        {
            if (IsDefault) return;
            sb.Append(Main).Append(' ').Append(I(Counter)).Append(' ').Append(I(LevelOpen)).Append(' ').Append(I(Finished)).AppendLine();
            foreach (var kv in Boxes.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                var b = kv.Value;
                sb.Append(BoxLine).Append(' ').Append(kv.Key).Append(" lap=").Append(I(b.Lap)).Append(" drawn=").Append(b.Drawn.Count > 0 ? string.Join(",", b.Drawn.Select(I)) : "-")
                  .Append(" shelf=").Append(b.Shelf.Count > 0 ? string.Join(",", b.Shelf.Select(I)) : "-").AppendLine();
                if (b.Met.Count > 0) sb.Append(MetLine).Append(' ').Append(kv.Key).Append(' ').Append(Pairs(b.Met)).AppendLine();
                if (b.Played > 0 || b.BestWins >= 0)
                    sb.Append(LogLine).Append(' ').Append(kv.Key).Append(" wins=").Append(I(b.BestWins)).Append(" level=").Append(I(b.BestLevel))
                      .Append(" played=").Append(I(b.Played)).Append(" best5=").Append(b.Best50Level is int l5 ? I(l5) : "-").AppendLine();
            }
            foreach (var pin in Pins.OrderBy(x => x.Box, StringComparer.Ordinal).ThenBy(x => x.Level))
                sb.Append(PinLine).Append(' ').Append(pin.Box).Append(' ').Append(I(pin.Level)).Append(' ').Append(I(pin.Counter)).Append(" | ").Append(DeckText(pin.List)).AppendLine();
            foreach (var f in Frames.OrderBy(x => x.Key, StringComparer.Ordinal))
                sb.Append(FrameLine).Append(' ').Append(f.Key).Append(' ').Append(I(f.Value)).AppendLine();
            if (Active is CapsuleRun a)
            {
                sb.Append(Run).Append(" box=").Append(a.Box).Append(" pool=").Append(I(a.Pool)).Append(" level=").Append(I(a.Level))
                  .Append(" free=").Append(a.Free ? "1" : "0").Append(" par=").Append(a.Par.ToString("R", Inv))
                  .Append(" gus=").Append(a.GusPool is int g ? I(g) : "-").Append(" round=").Append(I(a.Round))
                  .Append(" results=").Append(a.Results.Length > 0 ? a.Results : "-").Append(" phase=").Append(a.Phase.ToString())
                  .Append(" opened=").Append(I(a.Opened)).Append(" stamp=").Append(a.Stamp.Length > 0 ? a.Stamp : "-")
                  .Append(" n=").Append(I(a.Counter)).Append(" seed=").Append(a.Seed.ToString("x8", Inv))
                  .Append(" replays=").Append(I(a.Replays)).Append(" packs=").Append(I(a.Packs.Count));
                if (a.Signed) sb.Append(" paid=").Append(I(a.PaidThen)).Append(" check=").Append(Check(a, Live).ToString("x8", Inv));
                sb.AppendLine();
                for (int k = 0; k < a.Packs.Count; k++)
                {
                    sb.Append(RunPack).Append(' ').Append(I(k)).Append(' ').Append(a.Packs[k].Set);
                    foreach (var pull in a.Packs[k].Pulls) sb.Append(' ').Append(pull.Code.ToString(Inv)).Append('@').Append(pull.Rarity.ToString());
                    sb.AppendLine();
                }
                if (a.MetAtStart.Count > 0) sb.Append(RunMet).Append(' ').Append(Pairs(a.MetAtStart)).AppendLine();
                if (a.SeatsMet.Count > 0) sb.Append(RunSeats).Append(' ').Append(string.Join(" ", a.SeatsMet.Select(I))).AppendLine();
                if (a.Deck != null) sb.Append(RunDeck).Append(' ').Append(DeckText(a.Deck)).AppendLine();
                // Only a held deposit writes its line: a free seat, or a sitting open at the update, re-saves as it was.
                if (a.Deposit > 0) sb.Append(RunDeposit).Append(' ').Append(I(a.Deposit)).AppendLine();
            }
            if (Live != null) sb.Append(LiveLine).Append(' ').Append(Live.Length > 0 ? Live : "-").AppendLine();
        }

        // ---- Reading ----------------------------------------------------------------------------------------------

        private static bool N(string s, out int n) => int.TryParse(s, NumberStyles.None, Inv, out n);

        /// <summary>A result letter a save may hold: W, L or C (a save from before JAK-153 holds only W and L).</summary>
        private static bool Letter(char c) => c == 'W' || CapsulePlay.IsLoss(c);

        /// <summary>The highest a counter goes (a hand-edited save is clamped here at load, and nothing counts past it).</summary>
        public const int Cap = 1_000_000_000;
        /// <summary>The last level (Tape 4, build spec 3.3): a saved <see cref="LevelOpen"/> above it is read as it (a hand-edited save can't open the level-4 cover past the levels there are).</summary>
        public const int MaxLevel = 4;

        /// <summary>A whole number of digits, clamped at <see cref="Cap"/> however long it is.</summary>
        private static bool Big(string s, out int n)
        {
            n = 0;
            if (s.Length == 0 || !s.All(c => c >= '0' && c <= '9')) return false;
            n = long.TryParse(s, NumberStyles.None, Inv, out var l) && l <= Cap ? (int)l : Cap;
            return true;
        }

        private static bool ReadPairs(IEnumerable<string> parts, Dictionary<int, int> into)
        {
            var read = new Dictionary<int, int>();
            foreach (var p in parts)
            {
                var c = p.IndexOf(':');
                if (c <= 0 || !N(p.Substring(0, c), out var k) || !Big(p.Substring(c + 1), out var v)) return false;
                read[k] = v;
            }
            foreach (var kv in read) into[kv.Key] = kv.Value;
            return true;
        }

        private CapsuleRun EnsureRun() => Active ??= new CapsuleRun { UnreadByData = true, UnreadByProfile = true };

        /// <summary>
        /// Reads one save line split as Profile.Load splits it (<paramref name="rest"/>: the text after the key). True when it was a
        /// capsule line; a malformed one is skipped (and inside a sitting's block marks the sitting broken for <see cref="DropBroken"/>).
        /// </summary>
        public bool ReadLine(string key, string[] parts, string rest)
        {
            switch (key)
            {
                case Main:
                    if (parts.Length == 3 && Big(parts[0], out var counter) && N(parts[1], out var lo) && Big(parts[2], out var fin))
                    { Counter = counter; LevelOpen = Math.Min(lo, MaxLevel); Finished = fin; }
                    return true;
                case BoxLine:
                {
                    if (parts.Length != 4) return true;
                    int lap = -1; List<int>? shelf = null, drawn = null;
                    foreach (var kv in parts.Skip(1))
                    {
                        var eq = kv.IndexOf('='); if (eq <= 0) return true;
                        var k = kv.Substring(0, eq); var v = kv.Substring(eq + 1);
                        if (k == "lap" && N(v, out var x)) lap = x;
                        else if (k == "shelf" || k == "drawn")
                        {
                            var list = new List<int>();
                            if (v != "-") foreach (var s in v.Split(',')) { if (!N(s, out var z) || list.Contains(z)) return true; list.Add(z); }
                            if (k == "shelf") shelf = list; else drawn = list;
                        }
                        else return true;
                    }
                    if (lap < 0 || lap > Cap || shelf == null || drawn == null) return true;
                    var b = BoxState(parts[0]); b.Lap = lap; b.Drawn = drawn; b.Shelf = shelf;
                    return true;
                }
                case MetLine:
                {
                    if (parts.Length < 2) return true;
                    var met = new Dictionary<int, int>();
                    if (ReadPairs(parts.Skip(1), met)) { var b = BoxState(parts[0]); foreach (var kv in met) b.Met[kv.Key] = kv.Value; }
                    return true;
                }
                case LogLine:
                {
                    if (parts.Length != 5) return true;
                    int wins = int.MinValue, level = -1, played = -1; int? best5 = null; bool b5 = false;
                    foreach (var kv in parts.Skip(1))
                    {
                        var eq = kv.IndexOf('='); if (eq <= 0) return true;
                        var k = kv.Substring(0, eq); var v = kv.Substring(eq + 1);
                        if (k == "wins" && int.TryParse(v, NumberStyles.AllowLeadingSign, Inv, out var w) && w >= -1) wins = w;
                        else if (k == "level" && N(v, out var l)) level = l;
                        else if (k == "played" && Big(v, out var pl)) played = pl;
                        else if (k == "best5") { if (v == "-") b5 = true; else if (N(v, out var l5)) { best5 = l5; b5 = true; } else return true; }
                        else return true;
                    }
                    if (wins == int.MinValue || level < 0 || played < 0 || !b5) return true;
                    var b = BoxState(parts[0]); b.BestWins = wins; b.BestLevel = level; b.Played = played; b.Best50Level = best5;
                    return true;
                }
                case PinLine:
                {
                    var bar = rest.IndexOf('|');
                    if (bar < 0) return true;
                    var head = rest.Substring(0, bar).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (head.Length != 3 || !N(head[1], out var level) || !Big(head[2], out var at)) return true;
                    var list = ParseDeck(rest.Substring(bar + 1), "capsule:pin");
                    if (list == null) return true;
                    Pins.RemoveAll(x => x.Box == head[0] && x.Level == level);
                    Pins.Add(new CapsulePin { Box = head[0], Level = level, Counter = at, List = list });
                    return true;
                }
                case FrameLine:
                    if (parts.Length == 2 && N(parts[1], out var fl)) Frames[parts[0]] = fl;
                    return true;
                case LiveLine:
                    Live = parts.Length > 0 && parts[0] != "-" ? string.Join(" ", parts) : "";
                    return true;
                case Run:
                {
                    var a = EnsureRun();
                    if (_runLine) { _runBad = true; return true; }
                    _runLine = true;
                    var seen = new HashSet<string>();
                    foreach (var kv in parts)
                    {
                        var eq = kv.IndexOf('=');
                        if (eq <= 0) { _runBad = true; continue; }
                        var k = kv.Substring(0, eq); var v = kv.Substring(eq + 1);
                        bool ok = true;
                        switch (k)
                        {
                            case "box": a.Box = v; ok = v.Length > 0; break;
                            case "pool": ok = N(v, out a.Pool); break;
                            case "level": ok = N(v, out a.Level); break;
                            case "free": ok = v == "0" || v == "1"; a.Free = v == "1"; break;
                            case "par": ok = double.TryParse(v, NumberStyles.Float, Inv, out a.Par) && !double.IsNaN(a.Par) && !double.IsInfinity(a.Par); break;
                            case "gus": if (v == "-") a.GusPool = null; else if (N(v, out var g)) a.GusPool = g; else ok = false; break;
                            case "round": ok = N(v, out a.Round); break;
                            case "results": a.Results = v == "-" ? "" : v; ok = a.Results.All(Letter); break;
                            case "phase": ok = Enum.TryParse<CapsulePhase>(v, out var ph) && Enum.IsDefined(typeof(CapsulePhase), ph) && v == ph.ToString(); if (ok) a.Phase = ph; break;
                            case "opened": ok = N(v, out a.Opened); break;
                            case "stamp": a.Stamp = v == "-" ? "" : v; break;
                            case "n": ok = Big(v, out a.Counter); break;
                            case "seed": ok = uint.TryParse(v, NumberStyles.HexNumber, Inv, out a.Seed) && v.Length == 8; break;
                            case "replays": ok = N(v, out a.Replays); break;
                            case "packs": ok = N(v, out _runPacks); break;
                            case "paid": ok = N(v, out a.PaidThen); break;
                            case "check": ok = uint.TryParse(v, NumberStyles.HexNumber, Inv, out _runCheck) && v.Length == 8; break;
                            default: ok = false; break;
                        }
                        if (!ok || !seen.Add(k)) _runBad = true;
                    }
                    foreach (var need in new[] { "box", "pool", "level", "free", "par", "gus", "round", "results", "phase", "opened", "stamp", "n", "seed", "replays", "packs" })
                        if (!seen.Contains(need)) _runBad = true;
                    a.Signed = seen.Contains("check");   // (without it: an earlier version's sitting)
                    return true;
                }
                case RunPack:
                {
                    var a = EnsureRun();
                    if (parts.Length < 3 || !N(parts[0], out var k) || k != a.Packs.Count) { _runBad = true; return true; }
                    var pack = new VaultPack { Set = parts[1] };
                    foreach (var tok in parts.Skip(2))
                    {
                        var at = tok.IndexOf('@');
                        if (at <= 0 || !uint.TryParse(tok.Substring(0, at), NumberStyles.None, Inv, out var code) || code == 0) { _runBad = true; return true; }
                        var rn = tok.Substring(at + 1);
                        if (rn.Length == 0 || !char.IsLetter(rn[0]) || !Enum.TryParse<Rarity>(rn, false, out var r) || !Enum.IsDefined(typeof(Rarity), r)) { _runBad = true; return true; }
                        pack.Pulls.Add(new VaultPull { Code = code, Rarity = r });
                    }
                    a.Packs.Add(pack);
                    return true;
                }
                case RunMet:
                {
                    var a = EnsureRun();
                    if (!ReadPairs(parts, a.MetAtStart)) _runBad = true;
                    return true;
                }
                case RunSeats:
                {
                    var a = EnsureRun();
                    foreach (var s in parts) { if (int.TryParse(s, NumberStyles.AllowLeadingSign, Inv, out var pool)) a.SeatsMet.Add(pool); else { _runBad = true; return true; } }
                    return true;
                }
                case RunDeck:
                {
                    var a = EnsureRun();
                    var d = ParseDeck(rest, "capsule:you");
                    if (d == null || a.Deck != null) _runBad = true; else a.Deck = d;
                    return true;
                }
                case RunDeposit:
                {
                    // The deposit held (JAK-153): one whole positive number, once. No line: deposit 0 (the free seat, or a sitting open at the update).
                    var a = EnsureRun();
                    if (parts.Length != 1 || !N(parts[0], out var dep) || dep <= 0 || _runDeposit) _runBad = true; else a.Deposit = dep;
                    _runDeposit = true;
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether the sitting in progress loaded whole: its run line read with every field, the packs it names (each a full pack),
        /// a round and record that agree, a phase its packs and deck allow, a counter and a tape the state has reached, a seat list as
        /// long as the record, the met-history its box has, its check if it is signed, and no bad line in its block. What needs the vaults, the ledger or the
        /// save's salt is checked by <see cref="CapsulePlay"/> (JAK-121).
        /// </summary>
        public bool ActiveValid
        {
            get
            {
                var a = Active;
                if (a == null) return false;
                if (!_runLine && a.Box.Length == 0) return false;
                if (_runBad || a.Box.Length == 0) return false;
                if (_runPacks >= 0 && a.Packs.Count != _runPacks) return false;
                // A pack line that lost or gained a card (JAK-121): the vault only ever deals full packs.
                if (a.Packs.Count == 0 || a.Packs.Any(p => p.Pulls.Count != PackCatalog.PackSize || p.Set.Length == 0)) return false;
                if (a.Round < 1 || a.Results.Length != a.Round - 1 || !a.Results.All(Letter)) return false;
                if (a.Deposit < 0 || (a.Free && (a.Deposit > 0 || a.Level > 0))) return false;   // (the free seat is tape 0's alone)
                // A tape the save hasn't opened (JAK-121): no seat there was ever sold. Not told at MaxLevel, where the open level may have
                // been cut at load (a mod with more tapes). One raised within the open tapes fails the check, or is CapsulePlay's to tell.
                if (LevelOpen < MaxLevel && a.Level > LevelOpen) return false;
                // The box was on the shelf when it was paid for, and its met-history only changes when a sitting ends: the copy taken at
                // payment (it picks who sits) is still the box's own.
                if (!Boxes.TryGetValue(a.Box, out var own) || own.Met.Count != a.MetAtStart.Count
                    || a.MetAtStart.Any(m => !own.Met.TryGetValue(m.Key, out var at) || at != m.Value)) return false;
                if (a.SeatsMet.Count != a.Results.Length || a.SeatsMet.Distinct().Count() != a.SeatsMet.Count) return false;
                if (a.Opened < 0 || a.Opened > a.Packs.Count) return false;
                if ((a.Phase == CapsulePhase.Open) != (a.Opened < a.Packs.Count)) return false;
                if ((a.Phase == CapsulePhase.Seat || a.Phase == CapsulePhase.Duel) && a.Deck == null) return false;
                if (a.Counter < 1 || a.Counter > Counter || a.Level < 0 || a.Replays < 0) return false;
                // A duel is live exactly when the phase is Duel, and the live token is this round's (a deleted capsulelive line must
                // not give a retried round; a stray one must not record against another round).
                if ((a.Phase == CapsulePhase.Duel) != (Live != null) || (Live != null && Live != $"{a.Counter}.{a.Round}.{a.Replays}")) return false;
                if (a.Phase == CapsulePhase.Duel && !DeckFromPile(a)) return false;
                return true;
            }
        }

        /// <summary>
        /// Drops a sitting that didn't load whole (a truncated or nonsense capsulerun block): Active and Live go, nothing is counted
        /// and nothing refunded (the entry was spent). Also drops a live token with no sitting. Profile.Load and <see cref="Read"/>
        /// call it, so such a save re-writes the same way every time after. An open tape the Log can't account for is lowered first.
        /// </summary>
        public void DropBroken()
        {
            // A finished capsule opens at most one tape, and every finish is on its box's Log row (JAK-121): an open tape past that count was typed in.
            LevelOpen = (int)Math.Min(LevelOpen, Boxes.Values.Sum(b => (long)b.Played));
            // (Before anything below changes the sitting: the check is over what was read.)
            if (_runLine && Active is CapsuleRun read && read.Signed && Check(read, Live) != _runCheck) _runBad = true;
            // A saved deck that isn't drawn from the saved pile is dropped and the sitting goes back to the editor (Build).
            if (Active is CapsuleRun d && d.Deck != null && d.Phase != CapsulePhase.Duel && !DeckFromPile(d))
            {
                d.Deck = null;
                if (d.Phase == CapsulePhase.Seat) d.Phase = CapsulePhase.Build;
            }
            if (Active != null && !ActiveValid) { Active = null; Live = null; }
            if (Active == null) Live = null;
            _runLine = false; _runBad = false; _runDeposit = false; _runPacks = -1;
        }

        /// <summary>
        /// Whether the run's deck is drawn from its pile, as far as the save alone can tell (no card data): Main 40-60, Extra at most 15,
        /// no Side, each card at most 3 and at most the copies pulled.
        /// </summary>
        public static bool DeckFromPile(CapsuleRun a)
        {
            var d = a.Deck;
            if (d == null) return false;
            if (d.Main.Count < 40 || d.Main.Count > 60 || d.Extra.Count > 15 || d.Side.Count > 0) return false;
            var pulled = new Dictionary<uint, int>();
            foreach (var pack in a.Packs) foreach (var x in pack.Pulls) pulled[x.Code] = pulled.TryGetValue(x.Code, out var n) ? n + 1 : 1;
            foreach (var g in d.Main.Concat(d.Extra).GroupBy(c => c))
                if (g.Count() > 3 || g.Count() > (pulled.TryGetValue(g.Key, out var have) ? have : 0)) return false;
            return true;
        }

        /// <summary>The capsule lines of a whole save (every other line ignored): an old save gives a default state.</summary>
        public static CapsuleState Read(IEnumerable<string> lines)
        {
            var state = new CapsuleState();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var space = line.IndexOf(' ');
                var key = space < 0 ? line : line.Substring(0, space);
                var rest = space < 0 ? "" : line.Substring(space + 1);
                if (key.StartsWith(Prefix, StringComparison.Ordinal))
                    state.ReadLine(key, rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), rest);
            }
            state.DropBroken();
            return state;
        }
    }
}
