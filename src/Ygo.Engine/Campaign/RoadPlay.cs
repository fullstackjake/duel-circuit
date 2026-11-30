using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;

namespace Ygo.Engine.Campaign
{
    /// <summary>What a road duel did (<see cref="RoadPlay.RecordDuel"/>): strikes, Miles, the Log, the rank opened, the keepsake.</summary>
    public sealed class RoadDuelResult
    {
        public bool Won, Draw, RunOver, RunCleared; public int MilesEarned, StrikesLeft;
        public int? RankOpened; public List<string> NewLogDecks = new List<string>(); public CardCopy? Keepsake;
        public List<string> Events = new List<string>();                         // story triggers to raise: roadchampbeat:<id>, roadclear:<n>
    }

    /// <summary>
    /// Playing the Road: start (fare or spare seat), forks, duels, swaps, boons, Kit, the bus. Drivable with no Unity and no
    /// duel (the winner is passed in). Pays no DP, EXP, tokens or cards: DP moves only by the fare (<see cref="Start"/>) and the
    /// bus (<see cref="PayBus"/>); the one grant is a rank's first-clear keepsake in <see cref="RecordDuel"/>.
    /// </summary>
    public static class RoadPlay
    {
        /// <summary>A route code's letters: 6 of A-Z and 0-9, upper-cased; null when it isn't one.</summary>
        public static string? NormalCode(string? code)
        {
            if (code == null) return null;
            var c = code.Trim().ToUpperInvariant();
            return c.Length == 6 && c.All(ch => (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) ? c : null;
        }

        /// <summary>Why a run can't start (null: it can).</summary>
        public static string? Blocked(Profile p, Road road, int rank, string? routeCode = null)
        {
            var s = p.Road;
            if (!road.IsOpen(p)) return "Kit's bus isn't running yet.";
            if (rank < 0 || rank >= Road.Ranks) return "No such rank.";
            if (rank > s.MaxRank) return $"Clear Road Rank {rank - 1} first.";
            if (s.Active != null) return "A run is already under way.";
            if (s.LiveDuel != null) return "A road duel is still live.";
            if (p.LiveDuel != null) return "Another duel is still live.";
            if (p.Bracket != null && p.Bracket.LiveMatch >= 0) return "A bracket match is still live.";
            if (p.AnteLive != null) return "A duel's stakes are on the table in the alley.";
            if (routeCode != null)
            {
                if (s.BusStage < 2) return "Route codes need the destination sign (bus stage 2).";
                if (NormalCode(routeCode) == null) return "A route code is six letters or digits.";
                return null;
            }
            if (!FreeSeat(p, road, rank) && p.Dp < road.Fare(rank)) return $"The fare is {road.Fare(rank):N0} DP; you have {p.Dp:N0}.";
            return null;
        }

        /// <summary>Kit's spare seat: the spare rank (RR0) only, DP under that rank's fare, no run active.</summary>
        public static bool FreeSeat(Profile p, Road road, int rank) =>
            rank == road.SpareRank && p.Dp < road.Fare(rank) && p.Road.Active == null;

        /// <summary>The route the next run would get (its offer and reroll included). Changes nothing.</summary>
        public static RoadRoute Preview(Profile p, Road road, int rank, string? routeCode = null) =>
            RoadRoute.Generate(road, p.Road, rank, p.Collection.Salt, routeCode != null ? 0 : p.Road.RunNumber + 1, routeCode);

        /// <summary>True when the next run's offer at <paramref name="rank"/> was rerolled: only the reroll's decks can be rented.</summary>
        public static bool Rerolled(RoadState s, int rank) => s.RerolledRun == s.RunNumber + 1 && s.RerolledRanks.Contains(rank);

        /// <summary>
        /// Takes the one reroll of the next run's offer at <paramref name="rank"/> (not for a route code): false when it was
        /// taken already or the route has no reroll offer. The first offer is gone from then on. Save right after.
        /// </summary>
        public static bool Reroll(Profile p, Road road, int rank)
        {
            var s = p.Road;
            if (Blocked(p, road, rank) != null || Rerolled(s, rank)) return false;
            if (Preview(p, road, rank).RerollOffer.Count == 0) return false;
            if (s.RerolledRun != s.RunNumber + 1) { s.RerolledRun = s.RunNumber + 1; s.RerolledRanks.Clear(); }
            s.RerolledRanks.Add(rank);
            return true;
        }

        /// <summary>
        /// Starts a run with <paramref name="rental"/> from the offer (the reroll's with <paramref name="rerolled"/>): pays the fare
        /// (<see cref="Ledger.RoadFare"/>) or takes the spare seat; a route code pays nothing and counts nothing. RunNumber goes
        /// up (not for a code). Null (nothing changed) when blocked or the rental isn't offered. Save right after.
        /// </summary>
        public static RoadProgress? Start(Profile p, Road road, int rank, string rental, string? routeCode = null, bool rerolled = false)
        {
            if (Blocked(p, road, rank, routeCode) != null) return null;
            var s = p.Road;
            bool code = routeCode != null;
            bool free = !code && FreeSeat(p, road, rank);
            var route = Preview(p, road, rank, routeCode);
            if (!code) rerolled = Rerolled(s, rank);   // the saved reroll decides, not the caller: one reroll, and it sticks
            var offer = rerolled ? route.RerollOffer : route.StartOffer;
            if (rental == null || !offer.Contains(rental)) return null;
            if (!code && !free && !p.Spend(Ledger.RoadFare, road.Fare(rank))) return null;
            if (!code) { s.RunNumber = route.RunNumber; s.EverHeld.Add(rental); s.RerolledRun = 0; s.RerolledRanks.Clear(); }
            var rules = road.RulesFor(rank);
            var a = new RoadProgress
            {
                Route = route, Phase = RoadPhase.Fork, Stop = 1, Strikes = rules.Strikes, Deck = rental,
                OfferRerolled = rerolled, FreeSeat = free, RouteCode = code,
            };
            s.Active = a;
            return a;
        }

        private static RoadProgress? Run(RoadState s) => s.ActiveValid ? s.Active : null;

        /// <summary>This stop's seats (Kit's resolved if it wasn't).</summary>
        public static IReadOnlyList<RoadSeat> Seats(RoadState s, Road road)
        {
            var a = Run(s);
            if (a == null) return Array.Empty<RoadSeat>();
            if (a.Stop == Road.Stops && a.Route.Stop(6).Seats.Count == 0) ResolveKit(a, road);
            return a.Route.Stop(a.Stop).Seats;
        }

        /// <summary>Picks a seat at a fork (or the single seat at the champion's and Kit's): the others are passed up. Fork -> Duel.</summary>
        public static void PickSeat(RoadState s, Road road, RoadSeatKind kind)
        {
            var a = Run(s);
            if (a == null || a.Phase != RoadPhase.Fork) return;
            var seats = Seats(s, road);
            if (!seats.Any(x => x.Kind == kind)) return;
            a.Chosen = kind;
            foreach (var other in seats.Where(x => x.Kind != kind)) if (!a.PassedUp.Contains(other.Deck)) a.PassedUp.Add(other.Deck);
            if (seats.Count > 1) { a.Scouted = false; a.LongWay = false; }
            a.KitIndex = 0;
            a.Phase = RoadPhase.Duel;
        }

        /// <summary>"roadchamp:&lt;id&gt;" at stop 3 (before the versus; Seen keeps its scene once), else "".</summary>
        public static string MeetEvent(RoadState s, Road road)
        {
            var a = Run(s);
            if (a == null || a.Stop != 3) return "";
            var seat = a.Route.Stop(3).Seats.FirstOrDefault();
            return seat == null ? "" : Road.ChampPrefix + seat.Deck;
        }

        private static RoadSeat? ChosenSeat(RoadProgress a) =>
            a.Chosen == null ? null : a.Route.Stop(a.Stop).Seats.FirstOrDefault(x => x.Kind == a.Chosen);

        private static string DeckAt(RoadProgress a, RoadSeat seat) => seat.Kind == RoadSeatKind.Kit && a.KitIndex == 1 && seat.Deck2 != null ? seat.Deck2 : seat.Deck;

        /// <summary>
        /// The next duel: the seat, the CPU (a copy at skill 1.0, nothing else changed) and its deck. In Kit's seat a deck with a
        /// character of its own plays with that character's profile; a wall-only deck with Kit's.
        /// </summary>
        public static (RoadSeat seat, Personality opponent, string deck) Next(RoadState s, Road road, IEnumerable<Personality> roster)
        {
            var a = Run(s);
            var seat = a == null ? null : ChosenSeat(a);
            if (a == null || seat == null) return (new RoadSeat(), Copy(null, road.Host), "");
            var deck = DeckAt(a, seat);
            var who = seat.Kind == RoadSeatKind.Kit ? (road.Deck(deck) is RoadDeck d && !d.WallOnly ? d.Character : road.Host) : seat.Character;
            return (seat, Copy(roster.FirstOrDefault(x => x.Id == who), who), deck);
        }

        private static Personality Copy(Personality? who, string id)
        {
            var p = who != null ? who.Copy() : new Personality { Id = id, Name = id };
            p.Skill = Road.Skill;
            return p;
        }

        /// <summary>
        /// Who goes first in the next duel: 0 you, 1 the CPU, null an ordinary coin toss. Your Call the Toss wins over a CPU's
        /// call; a CPU that calls (the champion from RR2, every seat from RR5) picks the side worse for you on both decks' splits.
        /// </summary>
        public static int? FirstPlayer(RoadState s, Road road)
        {
            var a = Run(s);
            var seat = a == null ? null : ChosenSeat(a);
            if (a == null || seat == null) return null;
            if (a.PlayerGoesFirst is bool first) return first ? 0 : 1;
            var me = road.Deck(a.Deck); var them = road.Deck(DeckAt(a, seat));
            if (me == null || them == null) return null;
            if (a.CallToss)
                return TossCall.PlayerFirst(me.Rated, them.Rated, road.Edge) >= TossCall.PlayerSecond(me.Rated, them.Rated, road.Edge) ? 0 : 1;
            var rules = road.RulesFor(a.Route.Rank);
            if (rules.TossAt(a.Stop) == TossMode.Cpu) return TossCall.CpuWantsPlayerFirst(me.Rated, them.Rated, road.Edge) ? 0 : 1;
            return null;
        }

        /// <summary>
        /// Marks the next road duel live (a reload settles it as a loss: <see cref="SettleLive"/>): required before every duel,
        /// replays and Kit's second deck included, since <see cref="RecordDuel"/> takes a result only for the duel marked. The caller saves.
        /// </summary>
        public static void BeginDuel(RoadState s)
        {
            var a = Run(s);
            if (a == null || a.Phase != RoadPhase.Duel || a.Chosen == null) return;
            s.LiveDuel = LiveToken(a);
        }

        /// <summary>The live duel's token: the route's seed, the stop, the seat and Kit's deck index.</summary>
        private static string LiveToken(RoadProgress a) => $"{a.Route.Seed}.{a.Stop}.{a.Chosen}.{a.KitIndex}";

        /// <summary>Whether the duel <see cref="BeginDuel"/> marked is the one the run is at now.</summary>
        private static bool IsLive(RoadState s, RoadProgress? a) => a != null && a.Phase == RoadPhase.Duel && s.LiveDuel != null && s.LiveDuel == LiveToken(a);

        /// <summary>
        /// Records a road duel (0 you, 1 them, 2 draw): the only place a road result lands. A draw replays the seat; a loss costs
        /// a strike (or Rest Stop's) and replays it, the last strike ends the run; a win moves on to the swap, or clears the run
        /// at Kit: Log, Miles, MaxRank, then for a paid or spare-seat run a first clear of the rank adds it to Cleared and gives
        /// its keepsake once (gated on <see cref="Keepsakes.Given"/>, so a clear with no <paramref name="unlocks"/> gives it next
        /// time). A route code records nothing but the run itself. Only the duel <see cref="BeginDuel"/> marked, once: with no
        /// live duel, or one for another stop, seat or Kit deck, it returns an empty result and changes nothing.
        /// </summary>
        public static RoadDuelResult RecordDuel(Profile p, Road road, int winner, CardUnlocks? unlocks = null)
        {
            var s = p.Road;
            var res = new RoadDuelResult();
            var a = Run(s);
            if (!IsLive(s, a)) return res;
            var seat = ChosenSeat(a!);
            if (seat == null) return res;
            s.LiveDuel = null;
            a = a!;
            int rank = a.Route.Rank;
            var rules = road.RulesFor(rank);
            bool code = a.RouteCode;
            if (!code) s.Duels++;
            if (winner == 2)
            {
                res.Draw = true; res.StrikesLeft = a.Strikes;
                return res;
            }
            if (winner != 0)
            {
                if (a.RestStop) a.RestStop = false;
                else a.Strikes--;
                res.StrikesLeft = Math.Max(0, a.Strikes);
                if (a.Strikes <= 0) { res.RunOver = true; EndRun(s, a); return res; }
                if (seat.Kind == RoadSeatKind.Kit && !rules.KitReplaysOne) a.KitIndex = 0;
                return res;
            }
            res.Won = true;
            var beaten = DeckAt(a, seat);
            a.Beaten.Add(beaten);
            if (!code) s.EverBeaten.Add(beaten);
            if (!code)
            {
                int miles = Road.MilesFor(seat.Kind, rank, a.FreeSeat);
                s.EarnMiles(miles);
                a.MilesThisRun += miles;
                res.MilesEarned = miles;
            }
            res.StrikesLeft = a.Strikes;
            if (seat.Kind == RoadSeatKind.Champion) res.Events.Add(Road.ChampBeatPrefix + seat.Deck);
            if (seat.Kind == RoadSeatKind.Kit && a.KitIndex == 0 && seat.Deck2 != null)
            {
                a.KitIndex = 1;   // the sitting's second deck, same phase
                return res;
            }
            a.PlayerGoesFirst = null; a.CallToss = false;
            if (a.Stop < Road.Stops) { a.Phase = RoadPhase.Swap; return res; }

            // Kit beaten: the run is cleared.
            res.RunCleared = true; a.Cleared = true;
            if (!code)
            {
                if (!s.Log.TryGetValue(a.Deck, out var best)) { res.NewLogDecks.Add(a.Deck); s.Log[a.Deck] = rank; }
                else if (rank > best) s.Log[a.Deck] = rank;
                s.KitWins++;
                if (rank + 1 < Road.Ranks && rank + 1 > s.MaxRank) { s.MaxRank = rank + 1; res.RankOpened = rank + 1; }
                s.Cleared.Add(rank);
                if (unlocks != null && road.RewardFor(rank) is RoadReward reward && !Keepsakes.Given(p, AlbumRoad.KeepsakeId(rank)))
                    res.Keepsake = unlocks.GiveKeepsake(p, reward.Code, reward.Rarity, 0, AlbumRoad.KeepsakeId(rank));
                res.Events.Add(Road.ClearPrefix + rank);
            }
            EndRun(s, a);
            return res;
        }

        private static void EndRun(RoadState s, RoadProgress a)
        {
            a.Phase = RoadPhase.Over;
            if (!a.RouteCode) s.RunsFinished++;
            s.Active = null;
            s.LiveDuel = null;
        }

        /// <summary>After a win: the deck you beat, this stop's wall, and with Second Look the two beaten before it (not your own).</summary>
        public static IReadOnlyList<string> SwapChoices(RoadState s, Road road)
        {
            var a = Run(s);
            if (a == null || a.Phase != RoadPhase.Swap) return Array.Empty<string>();
            var list = new List<string>();
            void Add(string d) { if (d.Length > 0 && d != a.Deck && !list.Contains(d) && road.Deck(d) is RoadDeck rd && rd.Rentable) list.Add(d); }
            if (a.Beaten.Count > 0) Add(a.Beaten[a.Beaten.Count - 1]);
            foreach (var w in a.Route.Stop(a.Stop).Wall) Add(w);
            if (a.SecondLook) for (int i = a.Beaten.Count - 2; i >= Math.Max(0, a.Beaten.Count - 3); i--) Add(a.Beaten[i]);
            return list;
        }

        /// <summary>
        /// Takes a deck from <see cref="SwapChoices"/> (null keeps yours); the wall decks left are passed up. At stop 5 Kit's seat is
        /// resolved now (and saved). Swap -> Boon (the offer saved) or the next stop's fork.
        /// </summary>
        public static void Swap(RoadState s, Road road, string? deck)
        {
            var a = Run(s);
            if (a == null || a.Phase != RoadPhase.Swap) return;
            if (deck != null && deck != a.Deck)
            {
                if (!SwapChoices(s, road).Contains(deck)) return;
                a.Deck = deck;
                if (!a.RouteCode) s.EverHeld.Add(deck);
            }
            foreach (var w in a.Route.Stop(a.Stop).Wall) if (w != a.Deck && !a.PassedUp.Contains(w)) a.PassedUp.Add(w);
            a.SecondLook = false;
            if (a.Stop == Road.Stops - 1) ResolveKit(a, road);
            a.BoonOffer = MakeBoonOffer(a, road);
            if (a.BoonOffer.Count > 0) a.Phase = RoadPhase.Boon;
            else Advance(a);
        }

        private static void Advance(RoadProgress a)
        {
            a.Stop = Math.Min(Road.Stops, a.Stop + 1);
            a.Chosen = null;
            a.KitIndex = 0;
            a.BoonOffer = new List<string>();
            a.Phase = RoadPhase.Fork;
        }

        private static void ResolveKit(RoadProgress a, Road road)
        {
            var rules = road.RulesFor(a.Route.Rank);
            var kit = RoadRoute.KitDecks(road, rules, a.Route, a.Deck, a.PassedUp, out var fromPassed);
            if (kit.Count == 0)
            {
                var shown = RoadRoute.Shown(a.Route);
                var any = road.Rentals.Where(d => d.Slug != a.Deck && !shown.Contains(d.Slug) && d.Elo <= rules.KitHi).OrderByDescending(d => d.Elo).FirstOrDefault()
                          ?? road.Rentals.Where(d => d.Slug != a.Deck && d.Elo <= rules.KitHi).OrderByDescending(d => d.Elo).FirstOrDefault()
                          ?? road.Rentals.FirstOrDefault(d => d.Slug != a.Deck);
                if (any != null) kit.Add(any.Slug);
            }
            a.KitDecks = kit;
            a.KitPassed = fromPassed;
            var stop = a.Route.Stop(6);
            stop.Seats.Clear();
            if (kit.Count > 0)
                stop.Seats.Add(new RoadSeat { Kind = RoadSeatKind.Kit, Character = road.Host, Deck = kit[0], Deck2 = kit.Count > 1 ? kit[1] : null });
        }

        private static List<string> MakeBoonOffer(RoadProgress a, Road road)
        {
            var rules = road.RulesFor(a.Route.Rank);
            bool forkAhead = NextFork(a) > 0;   // after stop 5's win the next stop is Kit's: no fork left to scout, detour or widen
            var pool = road.Boons.Where(b => b.FromBusStage <= a.Route.BusStage && !a.BoonsUsed.Contains(b.Id) && !rules.BannedBoons.Contains(b.Id)
                                             && (forkAhead || b.Id is not ("detour" or "longway" or "scout")))
                .Select(b => b.Id).ToList();
            var rng = new SeedRng(Hash.Mix(a.Route.Seed, (uint)a.Stop, 0xB0B0u));
            int n = Math.Min(Math.Max(0, rules.BoonsShown), pool.Count);
            for (int i = 0; i < n; i++) { int j = i + rng.Next(pool.Count - i); (pool[i], pool[j]) = (pool[j], pool[i]); }
            return pool.Take(n).ToList();
        }

        /// <summary>The boon offer after the last win (saved; empty = none).</summary>
        public static IReadOnlyList<string> BoonOffer(RoadState s, Road road)
        {
            var a = Run(s);
            return a == null || a.Phase != RoadPhase.Boon ? Array.Empty<string>() : a.BoonOffer;
        }

        /// <summary>The next stop with a fork after the current one (0 for none).</summary>
        private static int NextFork(RoadProgress a)
        {
            for (int i = a.Stop + 1; i <= 5; i++) if (i != 3) return i;
            return 0;
        }

        /// <summary>
        /// Takes a boon from the offer (null skips), at most once per run. Targets: Call the Toss "first"/"second" (none: the
        /// better side at the duel); Detour the seat "low"/"high" at the next fork (none: low); Second Look one of your last two
        /// beaten decks now (none: the two beaten before the next one join the next swap). Boon -> the next stop's fork.
        /// </summary>
        public static void TakeBoon(RoadState s, Road road, string? boon, string? target = null)
        {
            var a = Run(s);
            if (a == null || a.Phase != RoadPhase.Boon) return;
            if (boon != null && a.BoonOffer.Contains(boon) && !a.BoonsUsed.Contains(boon))
            {
                var rules = road.RulesFor(a.Route.Rank);
                a.BoonsUsed.Add(boon);
                switch (boon)
                {
                    case "toss":
                        if (target == "first") a.PlayerGoesFirst = true;
                        else if (target == "second") a.PlayerGoesFirst = false;
                        else a.CallToss = true;
                        break;
                    case "tire": a.Strikes = Math.Min(rules.MaxStrikes, a.Strikes + 1); break;
                    case "scout": a.Scouted = true; break;
                    case "rest": a.RestStop = true; break;
                    case "detour":
                    {
                        int f = NextFork(a);
                        var kind = string.Equals(target, "high", StringComparison.OrdinalIgnoreCase) ? RoadSeatKind.High : RoadSeatKind.Low;
                        if (f > 0) RoadRoute.RerollSeat(road, rules, a.Route, f, kind, a.Deck, Hash.Mix(a.Route.Seed, (uint)f, 0xDE70u));
                        break;
                    }
                    case "longway":
                    {
                        int f = NextFork(a);
                        if (f > 0 && RoadRoute.AddThirdSeat(road, rules, a.Route, f, a.Deck, Hash.Mix(a.Route.Seed, (uint)f, 0x1076u))) a.LongWay = true;
                        break;
                    }
                    case "second":
                    {
                        var earlier = a.Beaten.Skip(Math.Max(0, a.Beaten.Count - 2)).ToList();
                        if (target != null && target != a.Deck && earlier.Contains(target) && road.Deck(target) is RoadDeck rd && rd.Rentable)
                        {
                            a.Deck = target;
                            if (!a.RouteCode) s.EverHeld.Add(target);
                            if (a.Stop == Road.Stops - 1) ResolveKit(a, road);
                        }
                        else a.SecondLook = true;
                        break;
                    }
                    case "postcard":
                        if (!a.RouteCode)
                        {
                            int miles = Road.PostcardMiles(a.Route.Rank, a.FreeSeat);
                            s.EarnMiles(miles);
                            a.MilesThisRun += miles;
                        }
                        break;
                }
            }
            Advance(a);
        }

        /// <summary>Gives up the run: no refund; it counts as a finished run (not a route code's).</summary>
        public static void Forfeit(Profile p)
        {
            var s = p.Road;
            if (s.Active is RoadProgress a) EndRun(s, a);
            s.Active = null;
            s.LiveDuel = null;
        }

        /// <summary>At load: a road duel left live is a loss (a strike), 0 DP. Null when nothing was live. Save after.</summary>
        public static RoadDuelResult? SettleLive(Profile p, Road road)
        {
            var s = p.Road;
            if (s.LiveDuel == null) return null;
            s.DropBroken();
            var a = Run(s);
            if (!IsLive(s, a)) { s.LiveDuel = null; return null; }   // stale or for no duel: cleared, nothing recorded
            return RecordDuel(p, road, 1);                            // clears LiveDuel: a second call finds nothing
        }

        /// <summary>Pays the next bus stage (<see cref="Ledger.RoadBus"/>); false when there is none or you can't afford it. The caller raises "bus:&lt;n&gt;".</summary>
        public static bool PayBus(Profile p, Road road)
        {
            var s = p.Road;
            if (!road.IsOpen(p) || s.BusStage >= Road.MaxBusStage) return false;
            var stage = road.BusStages.FirstOrDefault(b => b.Stage == s.BusStage + 1);
            if (stage == null || !p.Spend(Ledger.RoadBus, stage.Dp)) return false;
            s.BusStage = stage.Stage;
            return true;
        }

        /// <summary>Kit's line at the last stop (road-kit, road-kit-double or road-kit-fallback), "speaker: text" with {deck}, {deck2}, {town} filled.</summary>
        public static string KitLine(RoadState s, Road road)
        {
            var a = Run(s);
            if (a == null) return "";
            if (a.KitDecks.Count == 0) ResolveKit(a, road);
            if (a.KitDecks.Count == 0) return "";
            // road-kit only for a deck you were offered and didn't take (a seat passed, a wall declined); else a deck never shown.
            string pool = a.KitDecks.Count > 1 ? "road-kit-double" : a.PassedUp.Contains(a.KitDecks[0]) ? "road-kit" : "road-kit-fallback";
            var lines = road.Lines(pool);
            if (lines.Count == 0) return "";
            var line = lines[(int)(Hash.Mix(a.Route.Seed, 0x417u, (uint)a.Route.RunNumber) % (uint)lines.Count)];
            string Name(string slug) => road.Deck(slug)?.Name ?? slug;
            var first = a.KitDecks[0];
            var town = a.Route.Stops.Where(st => st.Index <= 5 && (st.Seats.Any(x => x.Deck == first) || st.Wall.Contains(first))).Select(st => st.Town).FirstOrDefault() ?? "";
            return line.Replace("{deck}", Name(first)).Replace("{deck2}", a.KitDecks.Count > 1 ? Name(a.KitDecks[1]) : "")
                       .Replace("{town}", town.Length > 0 ? town : "the last town");
        }
    }
}
