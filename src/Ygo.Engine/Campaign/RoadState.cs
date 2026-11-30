using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    public enum RoadPhase { Offer, Fork, Duel, Swap, Boon, Over }

    /// <summary>The run in progress: its whole route, where you are, your deck and strikes, every choice and offer (saved).</summary>
    public sealed class RoadProgress
    {
        public RoadRoute Route = new RoadRoute(); public RoadPhase Phase; public int Stop;        // Stop 1..6
        public int Strikes; public string Deck = ""; public RoadSeatKind? Chosen;
        public List<string> BoonsUsed = new List<string>(), Beaten = new List<string>(), PassedUp = new List<string>(),
            BoonOffer = new List<string>(), KitDecks = new List<string>();   // KitDecks resolved on reaching stop 6, saved
        public int KitIndex; public bool OfferRerolled, FreeSeat, RouteCode, RestStop, Scouted, LongWay, Cleared;
        public bool? PlayerGoesFirst;                                           // Call the Toss, for this stop's duels
        public int MilesThisRun;
        /// <summary>Added: Call the Toss taken with no side named (the side better for you is picked at the duel); Second Look pending
        /// for the next swap; how many of Kit's decks came from your passed-up list.</summary>
        public bool CallToss, SecondLook; public int KitPassed;
    }

    /// <summary>
    /// The Road on the save (Profile.Road): rank, Log, Miles, souvenirs, bus, counters and the run in progress. Every save key
    /// starts with <see cref="Prefix"/>. A default state writes nothing, so a save without Road data re-saves byte-identical;
    /// New Game+ leaves it alone. Miles change only in <see cref="EarnMiles"/>, <see cref="SpendMiles"/> and <see cref="ReadLine"/>.
    /// </summary>
    public sealed class RoadState
    {
        public int MaxRank, RunNumber, Miles, MilesEarned, MilesSpent, BusStage, KitWins, RunsFinished, Duels;
        public Dictionary<string, int> Log = new Dictionary<string, int>();                 // deck -> best rank cleared holding it
        public HashSet<string> Souvenirs = new HashSet<string>(), EverBeaten = new HashSet<string>();
        public Dictionary<string, string> Equipped = new Dictionary<string, string>();       // slot (back/tint/frame) -> id
        public HashSet<int> Cleared = new HashSet<int>();                                    // ranks cleared at least once
        public RoadProgress? Active; public string? LiveDuel;
        /// <summary>Added: decks you have flown on the road (a rental picked or a deck swapped in): with EverBeaten, what opens a pin.</summary>
        public HashSet<string> EverHeld = new HashSet<string>();
        /// <summary>
        /// The one reroll of a start offer (review fix): the run number whose offer was rerolled and the ranks it was rerolled
        /// at. Saved, so going back to the ranks or restarting the app can't bring the first offer back.
        /// </summary>
        public int RerolledRun; public HashSet<int> RerolledRanks = new HashSet<int>();

        public const string Prefix = "road";
        private const string Reroll = "roadreroll";
        private const string Main = "road", Clear = "roadcleared", LogLine = "roadlog", Souv = "roadsouv", Equip = "roadequip", Beat = "roadbeat",
            Held = "roadheld", Live = "roadlive", Run = "roadrun", ListLine = "roadlist", RouteLine = "roadroute";

        private readonly List<string> _routeLines = new List<string>();

        public bool IsDefault =>
            MaxRank == 0 && RunNumber == 0 && Miles == 0 && MilesEarned == 0 && MilesSpent == 0 && BusStage == 0 && KitWins == 0
            && RunsFinished == 0 && Duels == 0 && Log.Count == 0 && Souvenirs.Count == 0 && EverBeaten.Count == 0 && EverHeld.Count == 0
            && Equipped.Count == 0 && Cleared.Count == 0 && Active == null && LiveDuel == null && RerolledRanks.Count == 0;

        internal void EarnMiles(int miles)
        {
            if (miles <= 0) return;
            Miles += miles;
            MilesEarned += miles;
        }

        internal bool SpendMiles(int miles)
        {
            if (miles < 0 || Miles < miles) return false;
            Miles -= miles;
            MilesSpent += miles;
            return true;
        }

        private static string I(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>Appends the Road's save lines; nothing at all for a default state.</summary>
        public void Write(StringBuilder sb)
        {
            if (IsDefault) return;
            sb.Append(Main).Append(' ').Append(string.Join(" ", new[] { MaxRank, RunNumber, Miles, MilesEarned, MilesSpent, BusStage, KitWins, RunsFinished, Duels }.Select(I))).AppendLine();
            if (Cleared.Count > 0) sb.Append(Clear).Append(' ').Append(string.Join(" ", Cleared.OrderBy(x => x).Select(I))).AppendLine();
            foreach (var l in Log.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.Append(LogLine).Append(' ').Append(l.Key).Append(' ').Append(I(l.Value)).AppendLine();
            foreach (var s in Souvenirs.OrderBy(x => x, StringComparer.Ordinal)) sb.Append(Souv).Append(' ').Append(s).AppendLine();
            foreach (var e in Equipped.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.Append(Equip).Append(' ').Append(e.Key).Append(' ').Append(e.Value).AppendLine();
            foreach (var b in EverBeaten.OrderBy(x => x, StringComparer.Ordinal)) sb.Append(Beat).Append(' ').Append(b).AppendLine();
            foreach (var h in EverHeld.OrderBy(x => x, StringComparer.Ordinal)) sb.Append(Held).Append(' ').Append(h).AppendLine();
            if (RerolledRanks.Count > 0) sb.Append(Reroll).Append(' ').Append(I(RerolledRun)).Append(string.Concat(RerolledRanks.OrderBy(x => x).Select(x => " " + I(x)))).AppendLine();
            if (LiveDuel != null) sb.Append(Live).Append(' ').Append(LiveDuel.Length > 0 ? LiveDuel : "-").AppendLine();
            if (Active is RoadProgress a)
            {
                sb.Append(Run)
                  .Append(" phase=").Append(a.Phase).Append(" stop=").Append(I(a.Stop)).Append(" strikes=").Append(I(a.Strikes))
                  .Append(" deck=").Append(a.Deck.Length > 0 ? a.Deck : "-").Append(" chosen=").Append(a.Chosen?.ToString() ?? "-")
                  .Append(" kitindex=").Append(I(a.KitIndex)).Append(" kitpassed=").Append(I(a.KitPassed)).Append(" miles=").Append(I(a.MilesThisRun))
                  .Append(" first=").Append(a.PlayerGoesFirst == null ? "-" : a.PlayerGoesFirst.Value ? "1" : "0")
                  .Append(" flags=").Append(Flags(a)).AppendLine();
                void L(string name, List<string> items) { if (items.Count > 0) sb.Append(ListLine).Append(' ').Append(name).Append(string.Concat(items.Select(x => " " + x))).AppendLine(); }
                L("boonsused", a.BoonsUsed); L("beaten", a.Beaten); L("passed", a.PassedUp); L("boonoffer", a.BoonOffer); L("kit", a.KitDecks);
                foreach (var line in a.Route.Describe().Split('\n')) if (line.Length > 0) sb.Append(RouteLine).Append(' ').Append(line).AppendLine();
            }
        }

        private static readonly (char c, Func<RoadProgress, bool> get, Action<RoadProgress> set)[] FlagBits =
        {
            ('r', a => a.OfferRerolled, a => a.OfferRerolled = true), ('f', a => a.FreeSeat, a => a.FreeSeat = true),
            ('c', a => a.RouteCode, a => a.RouteCode = true), ('s', a => a.RestStop, a => a.RestStop = true),
            ('o', a => a.Scouted, a => a.Scouted = true), ('l', a => a.LongWay, a => a.LongWay = true),
            ('x', a => a.Cleared, a => a.Cleared = true), ('t', a => a.CallToss, a => a.CallToss = true),
            ('2', a => a.SecondLook, a => a.SecondLook = true),
        };

        private static string Flags(RoadProgress a)
        {
            var s = string.Concat(FlagBits.Where(f => f.get(a)).Select(f => f.c));
            return s.Length > 0 ? s : "-";
        }

        /// <summary>Reads one save line split as Profile.Load splits it; true when it was a Road line (a malformed one is skipped).</summary>
        public bool ReadLine(string key, string[] parts)
        {
            var inv = CultureInfo.InvariantCulture;
            int N(int i) => i < parts.Length && int.TryParse(parts[i], NumberStyles.Integer, inv, out var v) ? Math.Max(0, v) : 0;
            switch (key)
            {
                case Main:
                    MaxRank = Math.Min(Road.Ranks - 1, N(0)); RunNumber = N(1); Miles = N(2); MilesEarned = N(3); MilesSpent = N(4);
                    BusStage = Math.Min(Road.MaxBusStage, N(5)); KitWins = N(6); RunsFinished = N(7); Duels = N(8);
                    return true;
                case Reroll:
                    RerolledRun = N(0);
                    for (int i = 1; i < parts.Length; i++) if (int.TryParse(parts[i], NumberStyles.None, inv, out var rr) && rr >= 0 && rr < Road.Ranks) RerolledRanks.Add(rr);
                    return true;
                case Clear:
                    foreach (var p in parts) if (int.TryParse(p, NumberStyles.None, inv, out var r) && r >= 0 && r < Road.Ranks) Cleared.Add(r);
                    return true;
                case LogLine: if (parts.Length == 2 && int.TryParse(parts[1], NumberStyles.None, inv, out var lr)) Log[parts[0]] = Math.Min(Road.Ranks - 1, lr); return true;
                case Souv: if (parts.Length == 1) Souvenirs.Add(parts[0]); return true;
                case Equip: if (parts.Length == 2) Equipped[parts[0]] = parts[1]; return true;
                case Beat: if (parts.Length == 1) EverBeaten.Add(parts[0]); return true;
                case Held: if (parts.Length == 1) EverHeld.Add(parts[0]); return true;
                case Live: LiveDuel = parts.Length > 0 && parts[0] != "-" ? string.Join(" ", parts) : ""; return true;
                case Run:
                {
                    var a = Ensure();
                    foreach (var kv in parts)
                    {
                        var eq = kv.IndexOf('=');
                        if (eq <= 0) continue;
                        var k = kv.Substring(0, eq); var v = kv.Substring(eq + 1);
                        switch (k)
                        {
                            case "phase": if (Enum.TryParse<RoadPhase>(v, out var ph) && Enum.IsDefined(typeof(RoadPhase), ph)) a.Phase = ph; break;
                            case "stop": int.TryParse(v, NumberStyles.None, inv, out a.Stop); a.Stop = Math.Max(1, Math.Min(Road.Stops, a.Stop)); break;
                            case "strikes": int.TryParse(v, NumberStyles.None, inv, out a.Strikes); break;
                            case "deck": a.Deck = v == "-" ? "" : v; break;
                            case "chosen": a.Chosen = Enum.TryParse<RoadSeatKind>(v, out var ck) && Enum.IsDefined(typeof(RoadSeatKind), ck) ? ck : (RoadSeatKind?)null; break;
                            case "kitindex": int.TryParse(v, NumberStyles.None, inv, out a.KitIndex); break;
                            case "kitpassed": int.TryParse(v, NumberStyles.None, inv, out a.KitPassed); break;
                            case "miles": int.TryParse(v, NumberStyles.None, inv, out a.MilesThisRun); break;
                            case "first": a.PlayerGoesFirst = v == "1" ? true : v == "0" ? false : (bool?)null; break;
                            case "flags": foreach (var f in FlagBits) if (v.IndexOf(f.c) >= 0) f.set(a); break;
                        }
                    }
                    return true;
                }
                case ListLine:
                {
                    if (parts.Length < 1) return true;
                    var a = Ensure();
                    var items = parts.Skip(1).ToList();
                    switch (parts[0])
                    {
                        case "boonsused": a.BoonsUsed = items; break;
                        case "beaten": a.Beaten = items; break;
                        case "passed": a.PassedUp = items; break;
                        case "boonoffer": a.BoonOffer = items; break;
                        case "kit": a.KitDecks = items; break;
                    }
                    return true;
                }
                case RouteLine:
                {
                    var a = Ensure();
                    _routeLines.Add(string.Join(" ", parts));
                    if (RoadRoute.FromText(string.Join("\n", _routeLines)) is RoadRoute route) a.Route = route;
                    return true;
                }
                default:
                    return false;
            }
        }

        private RoadProgress Ensure()
        {
            if (Active == null) { Active = new RoadProgress(); _routeLines.Clear(); }
            return Active;
        }

        /// <summary>
        /// Drops a run in progress that didn't load whole (a truncated or corrupt roadrun/roadroute block): Active and LiveDuel go,
        /// nothing is counted. Profile.Load and <see cref="Read"/> call it, so such a save re-writes the same way every time after.
        /// </summary>
        public void DropBroken()
        {
            if (Active == null || ActiveValid) return;
            Active = null;
            LiveDuel = null;
            _routeLines.Clear();
        }

        /// <summary>Whether the run in progress loaded whole (a route with its six stops); <see cref="RoadPlay"/> drops one that didn't.</summary>
        public bool ActiveValid => Active != null && Active.Route.Stops.Count == Road.Stops && Active.Deck.Length > 0
                                   && Active.Stop >= 1 && Active.Stop <= Road.Stops && Active.Phase != RoadPhase.Over && Active.Route.StartOffer.Count > 0;

        /// <summary>The Road's lines of a whole save (every other line ignored): an old save gives a default state.</summary>
        public static RoadState Read(IEnumerable<string> lines)
        {
            var state = new RoadState();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var space = line.IndexOf(' ');
                var key = space < 0 ? line : line.Substring(0, space);
                var rest = space < 0 ? "" : line.Substring(space + 1);
                if (key.StartsWith(Prefix, StringComparison.Ordinal))
                    state.ReadLine(key, rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }
            state.DropBroken();
            return state;
        }
    }
}
