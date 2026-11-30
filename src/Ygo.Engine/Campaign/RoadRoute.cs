using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    public enum RoadSeatKind { Low, High, Third, Champion, Kit }

    /// <summary>One seat at a stop: who sits it and with what (Kit's seat at RR10 has a second deck).</summary>
    public sealed class RoadSeat { public RoadSeatKind Kind; public string Character = "", Deck = ""; public string? Deck2; }

    /// <summary>A stop (1-6): its town, its seats (2 at a fork, 3 after Long Way Round, 1 for the champion and Kit), its wall.</summary>
    public sealed class RoadStop { public int Index; public string Town = ""; public List<RoadSeat> Seats = new List<RoadSeat>(); public List<string> Wall = new List<string>(); }

    /// <summary>
    /// One generated route (tools/road-prototype/road.py generate, ported): built once when a run starts from frozen inputs
    /// (the rank, the save's salt and run number, the Log's ×2 weights, the bus stage), then saved whole. Stop 6 is Kit's: its
    /// seat is resolved when stop 5's swap is done (<see cref="RoadPlay.Swap"/>) and written into the route.
    /// </summary>
    public sealed class RoadRoute
    {
        public int Rank, RunNumber; public uint Seed; public string PosterId = ""; public bool Fallback; public int Attempts;
        public List<string> StartOffer = new List<string>(), RerollOffer = new List<string>();
        public List<RoadStop> Stops = new List<RoadStop>();
        /// <summary>Added: the seed Kit's seeded pick uses; the bus stage it was generated at; the route code ("" for none).</summary>
        public uint KitSeed; public int BusStage; public string RouteCode = "";

        public RoadStop Stop(int index) => Stops[Math.Max(1, Math.Min(Stops.Count, index)) - 1];

        /// <summary>
        /// Generates a route. Seed: Hash.Mix(Hash.Mix(salt, Road.Salt, run), rank, attempt), the first Mix replaced by the code's
        /// hash for a route code. Up to <see cref="RoadRules.Retries"/> seat refills per attempt, <see cref="RoadRules.Gate"/>
        /// attempts through the winnability gate, then the authored safe route (<see cref="Fallback"/>). A route code reads no
        /// Log (the same code gives the same route on any save at the same bus stage).
        /// </summary>
        public static RoadRoute Generate(Road road, RoadState state, int rank, uint salt, int runNumber, string? routeCode = null)
        {
            var rules = road.RulesFor(rank);
            string code = routeCode == null ? "" : RoadPlay.NormalCode(routeCode) ?? "";
            uint baseSeed = code.Length > 0 ? CodeHash(code) : Hash.Mix(salt, Road.Salt, (uint)runNumber);
            int bus = Math.Max(0, Math.Min(Road.MaxBusStage, state.BusStage));
            var logged = code.Length > 0 ? new HashSet<string>() : new HashSet<string>(state.Log.Keys);
            var poster = PosterFor(road, bus, salt, runNumber, code, baseSeed);
            var spec = poster != null && road.PosterSpecs.TryGetValue(poster.Id, out var ps) ? ps : PosterSpec.None;
            var gen = new Generator(road, rules, spec, logged, road.OpenChampions(bus).Select(c => c.Deck).ToList());
            for (int attempt = 0; attempt < Math.Max(1, rules.Gate); attempt++)
            {
                uint seed = Hash.Mix(baseSeed, (uint)rank, (uint)attempt);
                var route = gen.Build(new SeedRng(seed), out _);
                if (route == null || !gen.Passes(route)) continue;
                route.Rank = rank; route.RunNumber = runNumber; route.Seed = seed; route.PosterId = poster?.Id ?? "";
                route.Attempts = attempt + 1; route.BusStage = bus; route.RouteCode = code;
                Towns(road, route, bus, new SeedRng(Hash.Mix(seed, 0x7039u)));
                return route;
            }
            var safe = SafeRoute(road, rank) ?? new RoadRoute();
            safe.Rank = rank; safe.RunNumber = runNumber; safe.Seed = baseSeed; safe.PosterId = poster?.Id ?? ""; safe.Fallback = true;
            safe.Attempts = Math.Max(1, rules.Gate); safe.BusStage = bus; safe.RouteCode = code; safe.KitSeed = Hash.Mix(baseSeed, 0x5AFEu);
            Towns(road, safe, bus, new SeedRng(Hash.Mix(baseSeed, 0x7039u)));
            return safe;
        }

        /// <summary>The run's poster: its place in a seeded lap of the posters open at the bus stage (a code: a seeded pick).</summary>
        internal static RoadPoster? PosterFor(Road road, int bus, uint salt, int runNumber, string code, uint baseSeed)
        {
            var open = road.OpenPosters(bus);
            if (open.Count == 0) return null;
            if (code.Length > 0) return open[(int)(Hash.Mix(baseSeed, 0x905Eu) % (uint)open.Count)];
            var lap = open.ToList();
            var rng = new SeedRng(Hash.Mix(salt, Road.Salt, 0x1A9u ^ (uint)bus));
            for (int i = lap.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (lap[i], lap[j]) = (lap[j], lap[i]); }
            return lap[(Math.Max(1, runNumber) - 1) % lap.Count];
        }

        /// <summary>A route code's hash (FNV-1a over its characters, then mixed).</summary>
        internal static uint CodeHash(string code)
        {
            uint h = 2166136261u;
            foreach (var c in code) { h ^= c; h *= 16777619u; }
            return Hash.Mix(h, Road.Salt, 0xC0DEu);
        }

        private static void Towns(Road road, RoadRoute route, int bus, SeedRng rng)
        {
            var champ = route.Stops.Count >= 3 && route.Stops[2].Seats.Count > 0 ? route.Stops[2].Seats[0].Deck : "";
            var home = road.Champions.FirstOrDefault(c => c.Deck == champ)?.Town ?? "";
            var towns = road.OpenTowns(bus).Where(t => t != home).ToList();
            for (int i = towns.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (towns[i], towns[j]) = (towns[j], towns[i]); }
            int k = 0;
            foreach (var stop in route.Stops)
            {
                if (stop.Index == 6) stop.Town = Road.EndOfTheLine;
                else if (stop.Index == 3 && home.Length > 0) stop.Town = home;
                else stop.Town = towns.Count > 0 ? towns[k++ % towns.Count] : "";
            }
        }

        private static RoadRoute? SafeRoute(Road road, int rank)
        {
            var s = road.Safe;
            if (s == null) return null;
            var route = new RoadRoute { StartOffer = s.Offer.ToList(), RerollOffer = s.Reroll.ToList() };
            for (int i = 1; i <= 5; i++)
            {
                var stop = new RoadStop { Index = i };
                if (s.Stops.TryGetValue(i, out var st))
                {
                    foreach (var (kind, deck) in st.seats) stop.Seats.Add(new RoadSeat { Kind = kind, Deck = deck, Character = road.Deck(deck)?.Character ?? deck });
                    stop.Wall.AddRange(st.wall);
                }
                route.Stops.Add(stop);
            }
            route.Stops.Add(new RoadStop { Index = 6 });
            return route;
        }

        // ---- Describe / FromText ----

        private static string Dash(string? s) => string.IsNullOrEmpty(s) ? "-" : s!;
        private static string Undash(string s) => s == "-" ? "" : s;

        /// <summary>Stable text (one fact per line, single spaces): the byte-identical check's and the save's form.</summary>
        public string Describe()
        {
            var sb = new StringBuilder();
            var inv = CultureInfo.InvariantCulture;
            sb.Append("route rank=").Append(Rank.ToString(inv)).Append(" run=").Append(RunNumber.ToString(inv)).Append(" seed=").Append(Seed.ToString(inv))
              .Append(" kitseed=").Append(KitSeed.ToString(inv)).Append(" poster=").Append(Dash(PosterId)).Append(" fallback=").Append(Fallback ? 1 : 0)
              .Append(" attempts=").Append(Attempts.ToString(inv)).Append(" bus=").Append(BusStage.ToString(inv)).Append(" code=").Append(Dash(RouteCode)).Append('\n');
            sb.Append("offer").Append(string.Concat(StartOffer.Select(d => " " + d))).Append('\n');
            sb.Append("reroll").Append(string.Concat(RerollOffer.Select(d => " " + d))).Append('\n');
            foreach (var stop in Stops)
            {
                sb.Append("stop ").Append(stop.Index.ToString(inv)).Append(' ').Append(Dash(stop.Town)).Append('\n');
                foreach (var seat in stop.Seats)
                    sb.Append("seat ").Append(stop.Index.ToString(inv)).Append(' ').Append(seat.Kind).Append(' ').Append(Dash(seat.Character))
                      .Append(' ').Append(Dash(seat.Deck)).Append(' ').Append(Dash(seat.Deck2)).Append('\n');
                sb.Append("wall ").Append(stop.Index.ToString(inv)).Append(string.Concat(stop.Wall.Select(d => " " + d))).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Reads <see cref="Describe"/> back (null for text that isn't a route).</summary>
        public static RoadRoute? FromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            RoadRoute? route = null;
            var inv = CultureInfo.InvariantCulture;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var t = Road.Words(line);
                switch (t[0])
                {
                    case "route":
                        route = new RoadRoute();
                        foreach (var kv in t.Skip(1))
                        {
                            var eq = kv.IndexOf('=');
                            if (eq <= 0) return null;
                            var k = kv.Substring(0, eq); var v = kv.Substring(eq + 1);
                            switch (k)
                            {
                                case "rank": if (!int.TryParse(v, NumberStyles.Integer, inv, out route.Rank)) return null; break;
                                case "run": if (!int.TryParse(v, NumberStyles.Integer, inv, out route.RunNumber)) return null; break;
                                case "seed": if (!uint.TryParse(v, NumberStyles.None, inv, out route.Seed)) return null; break;
                                case "kitseed": if (!uint.TryParse(v, NumberStyles.None, inv, out route.KitSeed)) return null; break;
                                case "poster": route.PosterId = Undash(v); break;
                                case "fallback": route.Fallback = v == "1"; break;
                                case "attempts": int.TryParse(v, NumberStyles.Integer, inv, out route.Attempts); break;
                                case "bus": int.TryParse(v, NumberStyles.Integer, inv, out route.BusStage); break;
                                case "code": route.RouteCode = Undash(v); break;
                            }
                        }
                        break;
                    case "offer" when route != null: route.StartOffer = t.Skip(1).ToList(); break;
                    case "reroll" when route != null: route.RerollOffer = t.Skip(1).ToList(); break;
                    case "stop" when route != null && t.Length >= 3 && int.TryParse(t[1], NumberStyles.None, inv, out var si):
                        route.Stops.Add(new RoadStop { Index = si, Town = Undash(string.Join(" ", t.Skip(2))) });
                        break;
                    case "seat" when route != null && t.Length == 6 && int.TryParse(t[1], NumberStyles.None, inv, out var si2)
                                     && Enum.TryParse<RoadSeatKind>(t[2], out var kind) && Enum.IsDefined(typeof(RoadSeatKind), kind):
                    {
                        var stop = route.Stops.LastOrDefault(s => s.Index == si2);
                        if (stop == null) return null;
                        stop.Seats.Add(new RoadSeat { Kind = kind, Character = Undash(t[3]), Deck = Undash(t[4]), Deck2 = t[5] == "-" ? null : t[5] });
                        break;
                    }
                    case "wall" when route != null && t.Length >= 2 && int.TryParse(t[1], NumberStyles.None, inv, out var si3):
                    {
                        var stop = route.Stops.LastOrDefault(s => s.Index == si3);
                        if (stop == null) return null;
                        stop.Wall = t.Skip(2).ToList();
                        break;
                    }
                    default: return null;
                }
            }
            if (route == null || route.Stops.Count != Road.Stops) return null;
            for (int i = 0; i < route.Stops.Count; i++) if (route.Stops[i].Index != i + 1) return null;
            return route;
        }

        // ---- Kit's deck(s), at run time ----

        /// <summary>Every deck the run shows you before Kit: the offers, every seat and every wall of stops 1-5.</summary>
        internal static HashSet<string> Shown(RoadRoute route)
        {
            var met = new HashSet<string>(route.Stops.Where(s => s.Index <= 5).SelectMany(s => s.Seats.Select(x => x.Deck).Concat(s.Wall)));
            met.UnionWith(route.StartOffer); met.UnionWith(route.RerollOffer);
            return met;
        }

        /// <summary>
        /// Kit's decks (road.py kit_decks): the strongest passed-up decks in Kit's window that leave you p ≥ the Kit floor, else
        /// seeded picks (×2 for decks used 0-1 times elsewhere) from window decks not shown this run (offers, seats, walls) that do, else the window's
        /// weakest. Two at RR10. <paramref name="fromPassed"/>: how many came from the passed-up list.
        /// </summary>
        internal static List<string> KitDecks(Road road, RoadRules rules, RoadRoute route, string me, IEnumerable<string> passed, out int fromPassed)
        {
            var my = road.Deck(me);
            var met = Shown(route);
            met.Add(me);
            double lo = rules.KitLo, hi = rules.KitHi; int n = rules.KitTwo ? 2 : 1;
            var toss = rules.TossAt(6);
            bool Ok(RoadDeck d) => my == null || road.P(my, d, toss) >= rules.KitPMin;
            bool In(RoadDeck d) => d.Elo >= lo && d.Elo <= hi;
            var c = passed.Distinct().Select(road.Deck).Where(d => d != null && In(d!) && Ok(d!) && d!.Slug != me && d.Rentable)
                .Select(d => d!).OrderByDescending(d => d.Elo).ThenBy(d => d.Slug, StringComparer.Ordinal).Take(n).Select(d => d.Slug).ToList();
            fromPassed = c.Count;
            var rng = new SeedRng(route.KitSeed);
            var rest = road.Rentals.Where(d => In(d) && !met.Contains(d.Slug) && !c.Contains(d.Slug) && Ok(d)).ToList();
            while (c.Count < n && rest.Count > 0)
            {
                var pick = rng.Weighted(rest, d => d.Uses <= 1 ? 2 : 1);
                rest.Remove(pick); c.Add(pick.Slug);
            }
            var weak = road.Rentals.Where(d => In(d) && !met.Contains(d.Slug) && !c.Contains(d.Slug)).OrderBy(d => d.Elo).ThenBy(d => d.Slug, StringComparer.Ordinal).ToList();
            foreach (var d in weak) { if (c.Count >= n) break; c.Add(d.Slug); }
            return c;
        }

        // ---- The generator ----

        private sealed class Generator
        {
            private readonly Road _road; private readonly RoadRules _r; private readonly PosterSpec _po;
            private readonly HashSet<string> _logged; private readonly List<RoadDeck> _champs;

            public Generator(Road road, RoadRules rules, PosterSpec poster, HashSet<string> logged, List<string> champions)
            {
                _road = road; _r = rules; _po = poster; _logged = logged;
                _champs = road.SeatPool.Where(d => champions.Contains(d.Slug)).ToList();
            }

            private double P(RoadDeck a, RoadDeck b, TossMode t) => _road.P(a, b, t);
            private static RoadDeck MaxElo(IEnumerable<RoadDeck> ds) => ds.OrderByDescending(d => d.Elo).ThenBy(d => d.Slug, StringComparer.Ordinal).First();

            private RoadDeck? Pick(SeedRng rng, List<RoadDeck> pool, double lo, double hi, HashSet<string> used, Func<RoadDeck, bool> ok, Func<RoadDeck, int>? prefer = null)
            {
                var c = pool.Where(d => d.Elo >= lo && d.Elo <= hi && !used.Contains(d.Slug) && ok(d)).ToList();
                if (prefer != null && c.Count > 0 && rng.NextDouble() < _r.Prefer)
                {
                    int best = c.Max(prefer);
                    c = c.Where(d => prefer(d) == best).ToList();
                }
                return c.Count > 0 ? rng.Choice(c) : null;
            }

            private List<RoadDeck>? Offer(SeedRng rng, HashSet<string> exclude)
            {
                double shift = _po.StartShift;
                double lo = _r.StartCentre + _r.StartOffset - _r.StartHalf + shift, hi = _r.StartCentre + _r.StartOffset + _r.StartHalf + shift;
                var cand = _road.Rentals.Where(d => d.Elo >= lo && d.Elo <= hi && !exclude.Contains(d.Slug)).ToList();
                for (int tries = 0; tries < _r.OfferTries; tries++)
                {
                    if (cand.Count < 3) return null;
                    var o = new List<RoadDeck>();
                    if (_po.OfferBin is (double blo, double bhi))
                    {
                        var bin = _road.Rentals.Where(d => d.Elo >= blo && d.Elo <= bhi && !exclude.Contains(d.Slug)).ToList();
                        if (bin.Count > 0) o.Add(rng.Choice(bin));
                    }
                    while (o.Count < 3)
                    {
                        var pool = cand.Where(d => !o.Contains(d)).ToList();
                        if (pool.Count == 0) break;
                        o.Add(rng.Weighted(pool, d => _logged.Contains(d.Slug) ? 1 : 2));
                    }
                    if (o.Count < 3) return null;
                    if (o.Select(d => d.Bucket).Distinct().Count() >= _po.OfferBuckets && o.Select(d => d.Style).Distinct().Count() >= _po.OfferStyles
                        && o.Count(d => d.Easy) >= _po.OfferEasy && (_po.OfferNeed == null || o.Any(_po.OfferNeed)))
                        return o;
                }
                return null;
            }

            public RoadRoute? Build(SeedRng rng, out string why)
            {
                why = "";
                var offer = Offer(rng, new HashSet<string>());
                if (offer == null) { why = "start"; return null; }
                var used = new HashSet<string>(offer.Select(d => d.Slug));
                // Walls after S1..S5: decks at the next stop's rank-0 centre + offset (the S5 wall shows a Kit-window deck from RR6).
                var best = MaxElo(offer);
                var champs = _champs.Where(d => d.Elo >= _r.ChampCentre - _r.ChampHalf && d.Elo <= _r.ChampCentre + _r.ChampHalf).ToList();
                var ctoss = _r.EveryCpuCallsToss || _r.ChampionCallsToss ? TossMode.Cpu : TossMode.Random;
                var walls = new List<List<RoadDeck>>();
                for (int k = 0; k < 5; k++)
                {
                    var w = new List<RoadDeck>();
                    if (k == 4 && _r.KitWall)
                    {
                        var kt = _r.EveryCpuCallsToss ? TossMode.Cpu : TossMode.Random;
                        var b0 = best;
                        var d = Pick(rng, _road.Rentals, _r.KitLo, _r.KitHi, used, x => P(b0, x, kt) >= _r.KitPMin) ?? Pick(rng, _road.Rentals, _r.KitLo, _r.KitHi, used, x => true);
                        if (d == null) { why = "wall"; return null; }
                        w.Add(d);
                    }
                    var b1 = best;
                    Func<RoadDeck, bool> fair = k == 1
                        ? d => champs.Count(x => P(MaxElo(new[] { b1, d }), x, ctoss) >= _r.PMin) >= 2
                        : (Func<RoadDeck, bool>)(d => true);
                    double c = _r.WallTargets[k];
                    int need = _r.WallDecks - w.Count;
                    for (int i = 0; i < need; i++)
                    {
                        var inner = new HashSet<string>(used); inner.UnionWith(w.Select(x => x.Slug));
                        var d = Pick(rng, _road.Rentals, c + _r.WallOff - _r.WallHalf, c + _r.WallOff + _r.WallHalf, inner, w.Count == 0 ? fair : x => true);
                        if (d == null) { why = "wall"; return null; }
                        w.Add(d);
                    }
                    walls.Add(w);
                    used.UnionWith(w.Select(x => x.Slug));
                    if (w.Count > 0) best = MaxElo(new[] { best }.Concat(w));
                }
                // The reference deck at each stop: the best start offer, then the best wall deck so far.
                var refdeck = new RoadDeck[5];
                var me = MaxElo(offer);
                for (int k = 0; k < 5; k++)
                {
                    refdeck[k] = me;
                    if (walls[k].Count > 0) me = MaxElo(new[] { me }.Concat(walls[k]));
                }
                List<RoadDeck>[]? seats = null;
                HashSet<string>? used0 = null;
                for (int tries = 0; tries < Math.Max(1, _r.Retries); tries++)
                {
                    seats = FillSeats(rng, used, refdeck, out used0, out why);
                    if (seats != null) break;
                }
                if (seats == null) return null;
                // The reroll offer is drawn last, from decks the route doesn't use, so it never takes a seat's or a wall's deck.
                var reroll = Offer(rng, used0!) ?? new List<RoadDeck>();
                var route = new RoadRoute
                {
                    StartOffer = offer.Select(d => d.Slug).ToList(), RerollOffer = reroll.Select(d => d.Slug).ToList(),
                };
                for (int k = 0; k < 5; k++)
                {
                    var stop = new RoadStop { Index = k + 1 };
                    if (k == 2) stop.Seats.Add(new RoadSeat { Kind = RoadSeatKind.Champion, Character = seats[k][0].Character, Deck = seats[k][0].Slug });
                    else
                    {
                        stop.Seats.Add(new RoadSeat { Kind = RoadSeatKind.Low, Character = seats[k][0].Character, Deck = seats[k][0].Slug });
                        stop.Seats.Add(new RoadSeat { Kind = RoadSeatKind.High, Character = seats[k][1].Character, Deck = seats[k][1].Slug });
                    }
                    stop.Wall = walls[k].Select(d => d.Slug).ToList();
                    route.Stops.Add(stop);
                }
                route.Stops.Add(new RoadStop { Index = 6 });
                route.KitSeed = rng.NextUInt();
                return route;
            }

            private TossMode TossAt(int k) => _r.TossAt(k + 1);

            private List<RoadDeck>[]? FillSeats(SeedRng rng, HashSet<string> used, RoadDeck[] refdeck, out HashSet<string> used0, out string why)
            {
                why = "";
                used0 = new HashSet<string>(used);
                var u0 = used0;
                var seats = new List<RoadDeck>?[5];
                var paths = new List<(HashSet<int> b, HashSet<string> s)> { (new HashSet<int>(), new HashSet<string>()) };
                int nb = _r.SpanEras, ns = _r.SpanStyles;
                int ch = Array.FindIndex(_r.Centres, double.IsNaN);
                if (ch < 0) ch = 2;
                var rev = new[] { 4, 3, 2, 1, 0 };
                var order = new List<int> { ch };
                order.AddRange(rev.Where(i => _po.Feature.ContainsKey(i) && i != ch));
                order.AddRange(rev.Where(i => !_po.Feature.ContainsKey(i) && i != ch));
                for (int step = 0; step < order.Count; step++)
                {
                    int i = order[step];
                    double c = _r.Centres[i];
                    var prev = new List<RoadDeck>();
                    foreach (var j in new[] { i - 1, i + 1 }) if (j >= 0 && j < 5 && seats[j] != null) prev.AddRange(seats[j]!);
                    int left = 5 - step;
                    var curPaths = paths;
                    bool Okc(RoadDeck n)
                    {
                        foreach (var s in prev) if (n.Bucket == s.Bucket && n.Style == s.Style) return false;
                        foreach (var (bs, ss) in curPaths)
                        {
                            if (nb - bs.Count >= left && bs.Contains(n.Bucket)) return false;
                            if (ns - ss.Count >= left && ss.Contains(n.Style)) return false;
                        }
                        return true;
                    }
                    int Novel(RoadDeck n)
                    {
                        int sum = 0;
                        foreach (var (bs, ss) in curPaths)
                            sum += 2 * (bs.Count < nb && !bs.Contains(n.Bucket) ? 1 : 0) + (ss.Count < ns && !ss.Contains(n.Style) ? 1 : 0);
                        return sum;
                    }
                    var rd = refdeck[i];
                    var toss = TossAt(i);
                    List<RoadDeck> stop;
                    if (double.IsNaN(c))
                    {
                        var champ = Pick(rng, _champs, _r.ChampCentre - _r.ChampHalf, _r.ChampCentre + _r.ChampHalf, u0,
                            n => Okc(n) && (_po.Champ == null || _po.Champ(n)) && P(rd, n, toss) >= _r.PMin, Novel);
                        if (champ == null) { why = "champ"; return null; }
                        stop = new List<RoadDeck> { champ };
                        u0.Add(champ.Slug);
                    }
                    else
                    {
                        double h = _r.ForkHalf;
                        bool Pok(RoadDeck n, double m) => P(rd, n, toss) >= _r.PMin - m && (rd.Turns + n.Turns) / 2 <= _r.SeatTurns && Math.Abs(rd.Era - n.Era) <= _r.EraCap;
                        Func<RoadDeck, bool> loF = n => true, hiF = n => true;
                        bool s1 = i == 0 && _po.S1Low != null;
                        if (_po.Feature.TryGetValue(i, out var feat))
                        {
                            double lcLo = s1 ? _po.S1Low!.Value.lo : c - h;
                            var lc = _road.SeatPool.Where(n => n.Elo >= lcLo && n.Elo < c && !u0.Contains(n.Slug) && Okc(n) && Pok(n, 0)).ToList();
                            var hc = _road.SeatPool.Where(n => n.Elo >= c && n.Elo <= c + h && !u0.Contains(n.Slug) && Okc(n) && Pok(n, _r.HighMargin)).ToList();
                            var opts = new List<bool>();
                            if (lc.Any(feat) && hc.Count > 0) opts.Add(false);
                            if (hc.Any(feat) && lc.Count > 0) opts.Add(true);
                            if (opts.Count == 0) { why = "S" + (i + 1); return null; }
                            if (rng.Choice(opts)) hiF = feat; else loF = feat;
                        }
                        double llo = s1 ? _po.S1Low!.Value.lo : c - h, lhi = s1 ? _po.S1Low!.Value.hi : c - 1;
                        var lo = Pick(rng, _road.SeatPool, llo, lhi, u0, n => Okc(n) && Pok(n, 0) && loF(n), Novel);
                        if (lo != null) u0.Add(lo.Slug);
                        var hi = Pick(rng, _road.SeatPool, c, c + h, u0,
                            n => Okc(n) && Pok(n, _r.HighMargin) && hiF(n) && (lo == null || n.Style != lo.Style || n.Bucket != lo.Bucket), Novel);
                        if (lo == null || hi == null) { why = "S" + (i + 1); return null; }
                        u0.Add(hi.Slug);
                        stop = new List<RoadDeck> { lo, hi };
                    }
                    seats[i] = stop;
                    var next = new List<(HashSet<int>, HashSet<string>)>();
                    var seen = new HashSet<string>();
                    foreach (var (bs, ss) in paths)
                        foreach (var n in stop)
                        {
                            var b2 = new HashSet<int>(bs) { n.Bucket }; var s2 = new HashSet<string>(ss) { n.Style };
                            var key = string.Join(",", b2.OrderBy(x => x)) + "|" + string.Join(",", s2.OrderBy(x => x, StringComparer.Ordinal));
                            if (seen.Add(key)) next.Add((b2, s2));
                        }
                    paths = next;
                }
                // The span rule on every path through the forks (Kit excluded).
                foreach (var path in Paths(seats!))
                    if (path.Select(d => d.Bucket).Distinct().Count() < nb || path.Select(d => d.Style).Distinct().Count() < ns) { why = "span"; return null; }
                return seats!.Select(s => s!).ToArray();
            }

            private static IEnumerable<List<RoadDeck>> Paths(List<RoadDeck>?[] seats)
            {
                IEnumerable<List<RoadDeck>> acc = new[] { new List<RoadDeck>() };
                foreach (var stop in seats)
                    acc = acc.SelectMany(p => stop!.Select(n => new List<RoadDeck>(p) { n })).ToList();
                return acc;
            }

            /// <summary>
            /// The winnability gate (road.py study): with the best start offer, the low road and
            /// greedy swaps, every stop's p on the road taken ≥ pmin, every seat's ≥ pmin − the high-road margin, Kit's ≥ the Kit
            /// floor, and no matchup over the seat turn cap.
            /// </summary>
            public bool Passes(RoadRoute route)
            {
                if (!Reference(route, route.StartOffer)) return false;
                // A reroll offer that would fail the gate is dropped (that run has no reroll), never the route.
                if (route.RerollOffer.Count > 0 && !Reference(route, route.RerollOffer)) route.RerollOffer.Clear();
                return true;
            }

            private bool Reference(RoadRoute route, List<string> offer)
            {
                var me = MaxElo(offer.Select(_road.Deck).Where(d => d != null)!);
                var passed = new List<string>();
                for (int k = 0; k < 5; k++)
                {
                    var stop = route.Stops[k];
                    var toss = TossAt(k);
                    var ss = stop.Seats.Select(s => _road.Deck(s.Deck)!).ToList();
                    var opp = ss[0];
                    passed.AddRange(ss.Skip(1).Select(d => d.Slug));
                    double pLo = P(me, opp, toss), pHi = ss.Min(s => P(me, s, toss));
                    double mt = ss.Max(s => (me.Turns + s.Turns) / 2);
                    if (pLo < _r.PMin || pHi < _r.PMin - _r.HighMargin || mt > _r.SeatTurns) return false;
                    var wall = stop.Wall.Select(_road.Deck).Where(d => d != null).Select(d => d!).ToList();
                    var best = MaxElo(new[] { me, opp }.Concat(wall));
                    passed.AddRange(wall.Where(w => w != best).Select(w => w.Slug));
                    me = best;
                }
                var kit = KitDecks(_road, _r, route, me.Slug, passed, out _);
                if (kit.Count == 0) return false;
                var kt = _r.TossAt(6);
                foreach (var kd in kit.Select(_road.Deck))
                {
                    if (kd == null) return false;
                    if (P(me, kd, kt) < _r.KitPMin || (me.Turns + kd.Turns) / 2 > _r.SeatTurns) return false;
                }
                return true;
            }
        }

        // ---- Mid-run edits (boons) ----

        /// <summary>Detour: another deck for one fork seat at <paramref name="stopIndex"/>, from that seat's window, fair against <paramref name="me"/>.</summary>
        internal static bool RerollSeat(Road road, RoadRules rules, RoadRoute route, int stopIndex, RoadSeatKind kind, string me, uint seed)
        {
            var stop = route.Stop(stopIndex);
            var seat = stop.Seats.FirstOrDefault(s => s.Kind == kind);
            if (seat == null || stopIndex == 3 || stopIndex == 6) return false;
            var cand = SeatCandidates(road, rules, route, stopIndex, kind, me);
            if (cand.Count == 0) return false;
            var pick = new SeedRng(seed).Choice(cand);
            seat.Deck = pick.Slug; seat.Character = pick.Character;
            return true;
        }

        /// <summary>Long Way Round: a third seat at <paramref name="stopIndex"/>'s fork, anywhere in its window, fair against <paramref name="me"/>.</summary>
        internal static bool AddThirdSeat(Road road, RoadRules rules, RoadRoute route, int stopIndex, string me, uint seed)
        {
            var stop = route.Stop(stopIndex);
            if (stopIndex == 3 || stopIndex == 6 || stop.Seats.Any(s => s.Kind == RoadSeatKind.Third)) return false;
            var cand = SeatCandidates(road, rules, route, stopIndex, RoadSeatKind.Third, me);
            if (cand.Count == 0) return false;
            var pick = new SeedRng(seed).Choice(cand);
            stop.Seats.Add(new RoadSeat { Kind = RoadSeatKind.Third, Deck = pick.Slug, Character = pick.Character });
            return true;
        }

        private static List<RoadDeck> SeatCandidates(Road road, RoadRules rules, RoadRoute route, int stopIndex, RoadSeatKind kind, string me)
        {
            var my = road.Deck(me);
            double c = rules.Centres[stopIndex - 1], h = rules.ForkHalf;
            double lo = kind == RoadSeatKind.High ? c : c - h, hi = kind == RoadSeatKind.Low ? c - 1 : c + h;
            var used = new HashSet<string>(route.StartOffer.Concat(route.RerollOffer).Concat(route.Stops.SelectMany(s => s.Seats.Select(x => x.Deck).Concat(s.Wall))));
            used.Add(me);
            var toss = rules.TossAt(stopIndex);
            return road.SeatPool.Where(d => d.Elo >= lo && d.Elo <= hi && !used.Contains(d.Slug)
                && (my == null || (road.P(my, d, toss) >= rules.PMin - (kind == RoadSeatKind.Low ? 0 : rules.HighMargin)
                                   && (my.Turns + d.Turns) / 2 <= rules.SeatTurns))).ToList();
        }
    }
}
