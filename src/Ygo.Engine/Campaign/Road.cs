using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ygo.Engine.AI;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// One deck of the Road's pool (campaign/road.txt's "deck:" line, its rating row, its history.json entry): who sits it
    /// ("" for a wall-only deck, which only the shop wall and Kit play), its numbers, its era and tags.
    /// </summary>
    public sealed class RoadDeck
    {
        public string Slug = "", Character = "", Name = "", How = "";   // Character "" = wall-only; Name/How from history.json
        public double Elo, Turns, FirstPct, SecondPct; public int Era, Uses;
        public string Style = "", Mechanic = ""; public bool Easy, WallOnly, Rentable, Reachable;
        public int Bucket;                                               // 0: -2010, 1: 2011-16, 2: 2017-21, 3: 2022-

        /// <summary>The era bucket of a year (the start offer's and the span rule's).</summary>
        public static int BucketOf(int year) => year <= 2010 ? 0 : year <= 2016 ? 1 : year <= 2021 ? 2 : 3;

        internal RatedDeck Rated => new RatedDeck { Slug = Slug, Elo = Elo, Turns = Turns, FirstPct = FirstPct, SecondPct = SecondPct };
    }

    /// <summary>A house champion (stop 3): their deck (the character's id is the deck's), their home town, the bus stage they arrive at.</summary>
    public sealed class RoadChampion { public string Id = "", Deck = "", Town = ""; public int FromBusStage; }
    /// <summary>A run poster (the run's theme): its constraint as road.txt writes it, its bus-stop line ("speaker: text").</summary>
    public sealed class RoadPoster { public string Id = "", Name = "", Constraint = "", Line = ""; public int FromBusStage; }
    public sealed class RoadBoon { public string Id = "", Name = "", Text = ""; public int FromBusStage; }
    public sealed class RoadBusStage { public int Stage, Dp; public string Adds = ""; }
    public sealed class RoadReward { public int Rank; public uint Code; public Rarity Rarity; public string Name = ""; }
    public sealed class RoadRankRule { public int Rank; public string Rule = ""; }      // the words shown for that rank

    /// <summary>
    /// One rank's numbers, cumulative (road.txt's "rule:" lines, then each "rank:" line's edits up to that rank). The listed
    /// fields are the spec's; the rest are the generator's windows (tools/road-prototype/road.py TUNED).
    /// </summary>
    public sealed class RoadRules
    {
        public int Rank, Strikes, MaxStrikes, BoonsShown, WallDecks; public double PMin, KitPMin;
        public bool ChampionCallsToss, EveryCpuCallsToss, KitWall, KitTwo, KitReplaysOne; public double KitLo, KitHi;
        public HashSet<string> BannedBoons = new HashSet<string>();

        // ---- the generator's windows (added members) ----
        /// <summary>The start offer: S1's centre, the offset above it and the half width (1400, 60, 40: 1420-1500).</summary>
        public double StartCentre, StartOffset, StartHalf;
        /// <summary>The fork centres of S1, S2, S4, S5 (index 2, the champion's stop, is NaN).</summary>
        public double[] Centres = new double[5];
        public double ForkHalf, ChampCentre, ChampHalf, WallOff, WallHalf;
        /// <summary>The wall targets after S1..S5 (rank 0's next-stop centres; walls don't follow rank shifts).</summary>
        public double[] WallTargets = new double[5];
        public double SeatTurns = 13.5, EraCap = 99, HighMargin = 0.10, Prefer = 0.75, RentalTurns = 14.0;
        public int SpanEras = 3, SpanStyles = 3, Retries = 8, Gate = 32, OfferTries = 80;
        internal double KitPMinRaw = double.NaN;

        internal RoadRules Clone()
        {
            var r = (RoadRules)MemberwiseClone();
            r.BannedBoons = new HashSet<string>(BannedBoons);
            r.Centres = (double[])Centres.Clone();
            r.WallTargets = (double[])WallTargets.Clone();
            return r;
        }

        /// <summary>The toss at stop (1-6): a CPU call from RR5 everywhere, from RR2 at the champion's.</summary>
        public TossMode TossAt(int stop) => EveryCpuCallsToss || (stop == 3 && ChampionCallsToss) ? TossMode.Cpu : TossMode.Random;
    }

    /// <summary>A souvenir's catalogue entry (road.txt "souvenir:"; pins are made one per rental from "pin:").</summary>
    internal sealed class SouvenirSpec
    {
        public string Id = "", Kind = "", Name = "", Look = "", Open = "", Deck = ""; public int Price, OpenAt;
        /// <summary>opens "secret &lt;id&gt;": that secret gives it (Accomplishments' back: or tint: reward); never sold, not shown until owned.</summary>
        public bool Secret;
    }

    /// <summary>
    /// The Borrowed Road's data (docs/dev/ROAD-BUILD-SPEC-2026-11-30.md, ENDGAME-SPEC sections 2-4): campaign/road.txt (its
    /// format is in the file's header), with the decks' numbers from deck-ratings.txt and their names, "how" lines and eras
    /// from history.json. Every number the generator uses is data. Parse reports problems, it never throws; a missing file
    /// is <see cref="Empty"/> and the mode stays shut.
    /// </summary>
    public sealed class Road
    {
        public const string FileName = "road.txt", OpenEvent = "road", InviteScene = AlbumRoad.InviteScene;
        public const double Skill = Personality.FullSkill; public const int Ranks = 11, Stops = 6, MaxBusStage = 5;
        public const uint Salt = 0x0B05u;
        public const string ClearPrefix = "roadclear:", ChampPrefix = "roadchamp:", ChampBeatPrefix = "roadchampbeat:", BusPrefix = "bus:";
        /// <summary>Kit's stop's town words.</summary>
        public const string EndOfTheLine = "the end of the line";

        public List<RoadDeck> Pool = new List<RoadDeck>(); public List<RoadChampion> Champions = new List<RoadChampion>(); public List<RoadPoster> Posters = new List<RoadPoster>();
        public List<RoadBoon> Boons = new List<RoadBoon>(); public List<RoadBusStage> BusStages = new List<RoadBusStage>(); public List<RoadReward> Rewards = new List<RoadReward>();
        public List<string> Towns = new List<string>(); public List<RoadRankRule> Ranks_ = new List<RoadRankRule>(); public List<string> Problems = new List<string>();
        public static readonly Road Empty = new Road();

        /// <summary>The decks named on "out:" lines, with their reasons (frog-ftk, geargia, stall-burn, gadgets).</summary>
        public Dictionary<string, string> Excluded = new Dictionary<string, string>();
        /// <summary>Kit's character id (road.txt "host:").</summary>
        public string Host = "kit";
        /// <summary>The engine-wide going-second edge over every rated deck (<see cref="RatedDecks.SecondEdge"/>).</summary>
        public double Edge;
        public int FareBase = 600, FareStep = 200;
        /// <summary>Kit's spare seat: the rank it runs at and the Miles it pays, in percent.</summary>
        public int SpareRank, SparePercent = 50;

        internal readonly Dictionary<string, RoadDeck> BySlug = new Dictionary<string, RoadDeck>();
        internal readonly Dictionary<string, List<string>> Pools = new Dictionary<string, List<string>>();
        internal readonly Dictionary<string, PosterSpec> PosterSpecs = new Dictionary<string, PosterSpec>();
        internal readonly List<SouvenirSpec> SouvenirSpecs = new List<SouvenirSpec>();
        internal int PinPrice = 40;
        internal RoadMiles MilesTable = new RoadMiles();
        internal RoadRules BaseRules = DefaultRules();
        internal readonly List<(int rank, string op)> RankOps = new List<(int, string)>();
        internal SafeRouteSpec? Safe;
        private readonly Dictionary<int, RoadRules> _rules = new Dictionary<int, RoadRules>();

        /// <summary>Seat decks (a same-id character), by slug; and rentals (≤ the rental turn cap), by slug.</summary>
        internal List<RoadDeck> SeatPool = new List<RoadDeck>(), Rentals = new List<RoadDeck>();

        private static RoadMiles _current = new RoadMiles();

        public RoadDeck? Deck(string slug) => slug != null && BySlug.TryGetValue(slug, out var d) ? d : null;

        public RoadRules RulesFor(int rank)
        {
            rank = Math.Max(0, Math.Min(Ranks - 1, rank));
            if (_rules.TryGetValue(rank, out var cached)) return cached;
            var r = BaseRules.Clone();
            r.Rank = rank;
            foreach (var (at, op) in RankOps)
                if (at <= rank) ApplyOp(r, op, null);
            r.KitPMin = double.IsNaN(r.KitPMinRaw) ? r.PMin : r.KitPMinRaw;
            r.MaxStrikes = Math.Max(r.MaxStrikes, r.Strikes);
            _rules[rank] = r;
            return r;
        }

        public RoadReward? RewardFor(int rank) => Rewards.FirstOrDefault(r => r.Rank == rank);

        /// <summary>Open: the Library open (the Gauntlet cleared; survives New Game+) and road.txt loaded with a pool.</summary>
        public bool IsOpen(Profile profile) => profile.LibraryOpen && Pool.Count > 0;

        /// <summary>Open and the invite not seen: the campaign screen raises <see cref="OpenEvent"/>.</summary>
        public bool OpenDue(Profile profile) => IsOpen(profile) && !profile.Seen.Contains(InviteScene);

        /// <summary>The fare: 600 + 200 × rank (road.txt "fare:").</summary>
        public int Fare(int rank) => FareBase + FareStep * Math.Max(0, rank);

        /// <summary>The most Miles a run can pay at a rank: the high road at every fork, the champion, Kit (twice at RR10) and a Postcard.</summary>
        public static int MaxMilesPerRun(int rank) => _current.MaxPerRun(rank);

        /// <summary>Miles for a win: base × (1 + step × rank), rounded to 5 with halves up; a spare seat pays its percent first.</summary>
        public static int MilesFor(RoadSeatKind kind, int rank, bool freeSeat) => _current.For(kind, rank, freeSeat);

        /// <summary>The Postcard boon's Miles at a rank (its base × the same multiplier).</summary>
        public static int PostcardMiles(int rank, bool freeSeat) => _current.Round(_current.Postcard, rank, freeSeat);

        /// <summary>P(the player wins) with <paramref name="playerDeck"/> against <paramref name="cpuDeck"/> (0.5 for a deck not in the pool).</summary>
        public double Predict(string playerDeck, string cpuDeck, TossMode toss)
        {
            var a = Deck(playerDeck); var b = Deck(cpuDeck);
            return a == null || b == null ? 0.5 : TossCall.P(a.Rated, b.Rated, toss, Edge);
        }

        internal double P(RoadDeck player, RoadDeck cpu, TossMode toss) => TossCall.P(player.Rated, cpu.Rated, toss, Edge);

        /// <summary>A line pool's lines, "speaker: text" (empty for an unknown pool).</summary>
        public IReadOnlyList<string> Lines(string pool) => Pools.TryGetValue(pool, out var l) ? l : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>Whether a story trigger is the Road's: road, roadclear:&lt;0-10&gt;, roadchamp:/roadchampbeat:&lt;champion&gt;, bus:&lt;1-5&gt;.</summary>
        public bool IsTrigger(string trigger)
        {
            if (trigger == OpenEvent) return true;
            if (trigger.StartsWith(ClearPrefix, StringComparison.Ordinal))
                return int.TryParse(trigger.Substring(ClearPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0 && n < Ranks;
            if (trigger.StartsWith(ChampBeatPrefix, StringComparison.Ordinal)) return Champions.Any(c => c.Id == trigger.Substring(ChampBeatPrefix.Length));
            if (trigger.StartsWith(ChampPrefix, StringComparison.Ordinal)) return Champions.Any(c => c.Id == trigger.Substring(ChampPrefix.Length));
            if (trigger.StartsWith(BusPrefix, StringComparison.Ordinal))
                return int.TryParse(trigger.Substring(BusPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var b) && b >= 1 && b <= MaxBusStage;
            return false;
        }

        /// <summary>The posters open at a bus stage, in file order.</summary>
        public List<RoadPoster> OpenPosters(int busStage) => Posters.Where(p => p.FromBusStage <= busStage).ToList();
        /// <summary>The champions open at a bus stage, in file order.</summary>
        public List<RoadChampion> OpenChampions(int busStage) => Champions.Where(c => c.FromBusStage <= busStage).ToList();
        /// <summary>The towns open at a bus stage: every town but the home of a champion still to come.</summary>
        public List<string> OpenTowns(int busStage) => Towns.Where(t => !Champions.Any(c => c.Town == t && c.FromBusStage > busStage)).ToList();

        // ---- Loading ----------------------------------------------------------------------------------------------

        public static Road Load(string campaignDir, IEnumerable<Personality> roster, Func<string, bool>? deckExists = null) =>
            Load(campaignDir, roster, deckExists, null);

        /// <summary><see cref="Load(string, IEnumerable{Personality}, Func{string, bool})"/> with a card lookup for the rewards' codes.</summary>
        public static Road Load(string campaignDir, IEnumerable<Personality> roster, Func<string, bool>? deckExists, Func<uint, bool>? cardExists)
        {
            var path = Path.Combine(campaignDir, FileName);
            if (!File.Exists(path)) { Campaign.Posters.RoadData = null; return Empty; }
            string Read(string name) { var p = Path.Combine(campaignDir, name); return File.Exists(p) ? File.ReadAllText(p) : ""; }
            var road = Parse(File.ReadAllText(path), roster, Read(DeckRatings.FileName), Read("history.json"), deckExists, cardExists);
            Campaign.Posters.RoadData = road;
            return road;
        }

        public static Road Parse(string roadText, IEnumerable<Personality> roster, string ratingsText, string historyJson,
                                 Func<string, bool>? deckExists = null) => Parse(roadText, roster, ratingsText, historyJson, deckExists, null);

        /// <summary>Parses road.txt with the ratings and history; a reward code <paramref name="cardExists"/> rejects is a problem.</summary>
        public static Road Parse(string roadText, IEnumerable<Personality> roster, string ratingsText, string historyJson,
                                 Func<string, bool>? deckExists, Func<uint, bool>? cardExists)
        {
            var road = new Road();
            var problems = road.Problems;
            var characters = new HashSet<string>(roster.Select(p => p.Id));
            var rated = RatedDecks.Parse(ratingsText);
            road.Edge = RatedDecks.SecondEdge(rated.Values);
            Dictionary<string, (string name, string how, int year)> history;
            try { history = ReadHistory(historyJson); }
            catch (Exception e) { history = new Dictionary<string, (string, string, int)>(); problems.Add("history.json: " + e.Message); }

            var eras = new Dictionary<string, int>();
            var names = new Dictionary<string, string>();
            var hows = new Dictionary<string, string>();
            string? pool = null;
            int lineNo = 0;
            foreach (var raw in (roadText ?? "").Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var colon = line.IndexOf(':');
                if (colon <= 0) { problems.Add($"line {lineNo}: no \"key:\""); continue; }
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                if (key != "reward") value = StripComment(value);
                string where = $"line {lineNo} ({key})";
                try
                {
                    switch (key)
                    {
                        case "pool": pool = value; if (!road.Pools.ContainsKey(value)) road.Pools[value] = new List<string>(); continue;
                        case "deck": ParseDeck(road, value, characters, where); break;
                        case "era":
                        {
                            var t = Words(value);
                            if (t.Length == 2 && int.TryParse(t[1], out var y)) eras[t[0]] = y; else problems.Add($"{where}: want \"era: <deck> <year>\"");
                            break;
                        }
                        case "name": { var f = Fields(value); if (f.Length == 2) names[f[0]] = f[1]; else problems.Add($"{where}: want \"name: <deck> | <text>\""); break; }
                        case "how": { var f = Fields(value); if (f.Length == 2) hows[f[0]] = f[1]; else problems.Add($"{where}: want \"how: <deck> | <text>\""); break; }
                        case "out": { var f = Fields(value); road.Excluded[f[0]] = f.Length > 1 ? f[1] : ""; break; }
                        case "host": road.Host = value; if (!characters.Contains(value)) problems.Add($"{where}: host \"{value}\" has no profile"); break;
                        case "town": if (value.Length > 0 && !road.Towns.Contains(value)) road.Towns.Add(value); break;
                        case "champion":
                        {
                            var f = Fields(value);
                            if (f.Length < 3 || !int.TryParse(f[2], out var st)) { problems.Add($"{where}: want \"champion: <id> | <town> | <bus stage>\""); break; }
                            road.Champions.Add(new RoadChampion { Id = f[0], Deck = f[0], Town = f[1], FromBusStage = st });
                            break;
                        }
                        case "poster":
                        {
                            var f = Fields(value);
                            if (f.Length != 5 || !int.TryParse(f[2], out var st)) { problems.Add($"{where}: want \"poster: <id> | <name> | <bus stage> | <constraint> | <line>\""); break; }
                            var p = new RoadPoster { Id = f[0], Name = f[1], FromBusStage = st, Constraint = f[3], Line = f[4] };
                            road.Posters.Add(p);
                            road.PosterSpecs[p.Id] = PosterSpec.Parse(f[3], msg => problems.Add($"poster {p.Id}: {msg}"));
                            break;
                        }
                        case "boon":
                        {
                            var f = Fields(value);
                            if (f.Length < 4 || !int.TryParse(f[2], out var st)) { problems.Add($"{where}: want \"boon: <id> | <name> | <bus stage> | <text>\""); break; }
                            road.Boons.Add(new RoadBoon { Id = f[0], Name = f[1], FromBusStage = st, Text = f[3] });
                            break;
                        }
                        case "bus":
                        {
                            var f = Fields(value);
                            if (f.Length < 3 || !int.TryParse(f[0], out var st) || !int.TryParse(f[1], out var dp)) { problems.Add($"{where}: want \"bus: <stage> | <DP> | <adds>\""); break; }
                            road.BusStages.Add(new RoadBusStage { Stage = st, Dp = dp, Adds = f[2] });
                            break;
                        }
                        case "fare":
                        {
                            var t = Words(value);
                            if (t.Length == 2 && int.TryParse(t[0], out var a) && int.TryParse(t[1], out var b)) { road.FareBase = a; road.FareStep = b; }
                            else problems.Add($"{where}: want \"fare: <base> <per rank>\"");
                            break;
                        }
                        case "spare":
                        {
                            var t = Words(value);
                            if (t.Length == 2 && int.TryParse(t[0], out var a) && int.TryParse(t[1], out var b)) { road.SpareRank = a; road.SparePercent = b; }
                            else problems.Add($"{where}: want \"spare: <rank> <miles percent>\"");
                            break;
                        }
                        case "miles": road.MilesTable = RoadMiles.Parse(value, msg => problems.Add($"{where}: {msg}")); break;
                        case "rule": ApplyRule(road.BaseRules, value, msg => problems.Add($"{where}: {msg}")); break;
                        case "rank":
                        {
                            var f = Fields(value);
                            if (f.Length < 3 || !int.TryParse(f[0], out var rk) || rk < 1 || rk >= Ranks) { problems.Add($"{where}: want \"rank: <1-10> | <edits> | <words>\""); break; }
                            foreach (var op in Words(f[1]))
                            {
                                var test = DefaultRules();
                                if (ApplyOp(test, op, msg => problems.Add($"{where}: {msg}"))) road.RankOps.Add((rk, op));
                            }
                            road.Ranks_.Add(new RoadRankRule { Rank = rk, Rule = f[2] });
                            break;
                        }
                        case "base": road.Ranks_.Insert(0, new RoadRankRule { Rank = 0, Rule = value }); break;
                        case "pin": if (int.TryParse(value, out var pin)) road.PinPrice = pin; else problems.Add($"{where}: want \"pin: <price>\""); break;
                        case "souvenir":
                        {
                            var f = Fields(value);
                            if (f.Length < 6 || !int.TryParse(f[3], out var price)) { problems.Add($"{where}: want \"souvenir: <kind> | <id> | <name> | <price> | <opens> | <look>\""); break; }
                            var s = new SouvenirSpec { Kind = f[0], Id = f[1], Name = f[2], Price = price, Open = f[4], Look = f[5] };
                            if (s.Kind is not ("back" or "tint" or "frame")) { problems.Add($"{where}: kind \"{s.Kind}\" is not back, tint or frame"); break; }
                            var o = Words(s.Open);
                            s.Secret = o.Length == 2 && o[0] == "secret" && Accomplishments.ValidId(o[1]);
                            if (!s.Secret && !(o.Length == 1 && o[0] == "-") && !(o.Length == 2 && (o[0] is "kitwins" or "clear" or "runs") && int.TryParse(o[1], out s.OpenAt)))
                                { problems.Add($"{where}: opens \"{s.Open}\" is not \"kitwins N\", \"clear N\", \"runs N\", \"secret <id>\" or \"-\""); break; }
                            if (s.Secret && s.Kind is not ("back" or "tint")) { problems.Add($"{where}: a secret {s.Kind}: a secret opens a back or a tint only"); break; }
                            if (s.Secret && price != 0) { problems.Add($"{where}: a secret item's price is 0, not {price}"); break; }
                            if (!s.Secret && price <= 0) { problems.Add($"{where}: price {price}: only a secret item has no price"); break; }
                            road.SouvenirSpecs.Add(s);
                            break;
                        }
                        case "safe": (road.Safe ??= new SafeRouteSpec()).Add(value, msg => problems.Add($"{where}: {msg}")); break;
                        case "reward":
                        {
                            // reward: <rank> | <passcode> | <Rarity enum name> | # <card name> (<printing>)
                            var f = value.Split('|').Select(x => x.Trim()).ToArray();
                            if (f.Length < 3 || !int.TryParse(f[0], out var rk) || !uint.TryParse(StripComment(f[1]), out var code))
                                { problems.Add($"{where}: want \"reward: <rank> | <passcode> | <rarity> | # <name>\""); break; }
                            var rar = StripComment(f[2]);
                            if (!Enum.TryParse<Rarity>(rar, true, out var rarity) || !Enum.IsDefined(typeof(Rarity), rarity) || rar.Any(char.IsDigit))
                                { problems.Add($"{where}: rarity \"{rar}\" is not a Rarity"); break; }
                            if (rk < 0 || rk >= Ranks) { problems.Add($"{where}: rank {rk} out of 0-10"); break; }
                            if (cardExists != null && !cardExists(code)) { problems.Add($"{where}: card {code} is not in the card data"); break; }
                            if (road.Rewards.Any(r => r.Rank == rk)) { problems.Add($"{where}: rank {rk} has a reward already"); break; }
                            var name = f.Length > 3 ? f[3].TrimStart('#').Trim() : "";
                            var paren = name.LastIndexOf(" (", StringComparison.Ordinal);
                            if (paren > 0 && name.EndsWith(")")) name = name.Substring(0, paren).Trim();
                            road.Rewards.Add(new RoadReward { Rank = rk, Code = code, Rarity = rarity, Name = name });
                            break;
                        }
                        default:
                            if (pool != null) { road.Pools[pool].Add(line); continue; }
                            problems.Add($"{where}: unknown line");
                            break;
                    }
                }
                catch (Exception e) { problems.Add($"{where}: {e.Message}"); }
                pool = null;
            }

            // Fill each deck's numbers, era, name; check what's missing.
            foreach (var d in road.Pool.ToList())
            {
                if (road.Excluded.ContainsKey(d.Slug)) { problems.Add($"deck {d.Slug} is both listed and out: left out"); road.Pool.Remove(d); continue; }
                if (rated.TryGetValue(d.Slug, out var r)) { d.Elo = r.Elo; d.Turns = r.Turns; d.FirstPct = r.FirstPct; d.SecondPct = r.SecondPct; }
                else { problems.Add($"deck {d.Slug}: no rating in deck-ratings.txt: left out"); road.Pool.Remove(d); continue; }
                if (deckExists != null && !deckExists(d.Slug)) { problems.Add($"deck {d.Slug}: no .ydk: left out"); road.Pool.Remove(d); continue; }
                history.TryGetValue(d.Slug, out var h);
                d.Era = eras.TryGetValue(d.Slug, out var e) ? e : h.year;
                if (d.Era <= 0) { problems.Add($"deck {d.Slug}: no era (history.json or \"era:\"): left out"); road.Pool.Remove(d); continue; }
                d.Bucket = RoadDeck.BucketOf(d.Era);
                d.Name = names.TryGetValue(d.Slug, out var n) ? n : h.name ?? "";
                if (d.Name.Length == 0) d.Name = d.Slug;
                d.How = hows.TryGetValue(d.Slug, out var how) ? how : h.how ?? "";
            }
            foreach (var x in road.Excluded.Keys) if (!rated.ContainsKey(x)) problems.Add($"out: {x} has no rating (a typo?)");
            road.Pool = road.Pool.OrderBy(d => d.Slug, StringComparer.Ordinal).ToList();
            foreach (var d in road.Pool) road.BySlug[d.Slug] = d;

            var rules = road.BaseRules;
            foreach (var d in road.Pool) d.Rentable = d.Turns <= rules.RentalTurns;
            road.SeatPool = road.Pool.Where(d => !d.WallOnly).ToList();
            road.Rentals = road.Pool.Where(d => d.Rentable).ToList();

            foreach (var c in road.Champions)
            {
                var d = road.Deck(c.Deck);
                if (d == null) problems.Add($"champion {c.Id}: deck not in the pool");
                else if (d.WallOnly) problems.Add($"champion {c.Id}: no character of that id");
                if (!road.Towns.Contains(c.Town)) problems.Add($"champion {c.Id}: town \"{c.Town}\" not listed");
            }
            if (road.Pool.Count > 0)
            {
                if (road.Towns.Count < 5) problems.Add("fewer than 5 towns");
                if (road.Posters.Count == 0) problems.Add("no posters");
                if (road.Champions.Count == 0) problems.Add("no champions");
                if (road.Boons.Count == 0) problems.Add("no boons");
                if (!characters.Contains(road.Host)) problems.Add($"host \"{road.Host}\" has no profile");
                foreach (var p in new[] { "road-kit", "road-kit-double", "road-kit-fallback", "stand" })
                    if (road.Lines(p).Count == 0) problems.Add($"pool {p}: no lines");
                for (int s = 1; s <= MaxBusStage; s++)
                    if (!road.BusStages.Any(b => b.Stage == s)) problems.Add($"bus stage {s} missing");
                road.Safe?.Check(road, msg => problems.Add("safe route: " + msg));
                if (road.Safe == null) problems.Add("no safe route");
            }
            foreach (var p in road.Posters)
                if (road.PosterSpecs.TryGetValue(p.Id, out var spec))
                    foreach (var i in spec.Feature.Keys) if (i == 2 || i < 0 || i > 4) problems.Add($"poster {p.Id}: feature at S{i + 1} (forks are S1, S2, S4, S5)");
            foreach (var g in road.Rewards.GroupBy(r => r.Code).Where(g => g.Count() > 1)) problems.Add($"reward card {g.Key} listed {g.Count()} times");

            road.MarkReachable();
            if (road.Pool.Count > 0) _current = road.MilesTable.WithRules(road);
            return road;
        }

        // ---- Parsing helpers ----

        private static void ParseDeck(Road road, string value, HashSet<string> characters, string where)
        {
            // deck: <slug> <style> <mechanic> <easy 0|1> <uses>
            var t = Words(value);
            if (t.Length < 5 || !int.TryParse(t[4], out var uses) || (t[3] != "0" && t[3] != "1")) { road.Problems.Add($"{where}: want \"deck: <slug> <style> <mechanic> <easy 0|1> <uses>\""); return; }
            if (road.Pool.Any(d => d.Slug == t[0])) { road.Problems.Add($"{where}: {t[0]} listed twice"); return; }
            bool seat = characters.Contains(t[0]);
            road.Pool.Add(new RoadDeck { Slug = t[0], Style = t[1], Mechanic = t[2], Easy = t[3] == "1", Uses = uses, Character = seat ? t[0] : "", WallOnly = !seat });
        }

        internal static string StripComment(string value)
        {
            for (int i = 0; i < value.Length; i++)
                if (value[i] == '#' && (i == 0 || char.IsWhiteSpace(value[i - 1]))) return value.Substring(0, i).Trim();
            return value.Trim();
        }

        internal static string[] Words(string s) => s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        internal static string[] Fields(string s) => s.Split('|').Select(x => x.Trim()).ToArray();
        private static double Num(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        internal static RoadRules DefaultRules() => new RoadRules
        {
            Strikes = 3, MaxStrikes = 3, BoonsShown = 3, WallDecks = 2, PMin = 0.40,
            StartCentre = 1400, StartOffset = 60, StartHalf = 40, Centres = new[] { 1390, 1460, double.NaN, 1580, 1630 },
            ForkHalf = 60, ChampCentre = 1520, ChampHalf = 55, KitLo = 1660, KitHi = 1740, WallOff = 40, WallHalf = 40,
            WallTargets = new double[] { 1460, 1520, 1580, 1630, 1700 },
        };

        /// <summary>"rule: &lt;key&gt; &lt;values&gt;": a base number (rank 0).</summary>
        private static void ApplyRule(RoadRules r, string value, Action<string> problem)
        {
            var t = Words(value);
            if (t.Length < 2) { problem("want \"rule: <key> <value...>\""); return; }
            double[] Nums(int n) { if (t.Length - 1 != n) throw new FormatException($"rule {t[0]} wants {n} value(s)"); return t.Skip(1).Select(x => x == "-" ? double.NaN : Num(x)).ToArray(); }
            switch (t[0])
            {
                case "start": { var v = Nums(3); r.StartCentre = v[0]; r.StartOffset = v[1]; r.StartHalf = v[2]; break; }
                case "centres": r.Centres = Nums(5); break;
                case "walltargets": r.WallTargets = Nums(5); break;
                case "champ": { var v = Nums(2); r.ChampCentre = v[0]; r.ChampHalf = v[1]; break; }
                case "kit": { var v = Nums(2); r.KitLo = v[0]; r.KitHi = v[1]; break; }
                case "span": { var v = Nums(2); r.SpanEras = (int)v[0]; r.SpanStyles = (int)v[1]; break; }
                default:
                    if (t.Length != 2 || !ApplyOp(r, t[0] + "=" + t[1], problem)) problem($"unknown rule \"{t[0]}\"");
                    break;
            }
        }

        /// <summary>One rank edit: "key=value", "key+=value", "key-=value", "key=lo-hi" or a bare flag. False (and a problem) when unknown.</summary>
        internal static bool ApplyOp(RoadRules r, string op, Action<string>? problem)
        {
            string key = op, val = ""; char mode = '=';
            int eq = op.IndexOf('=');
            if (eq > 0)
            {
                key = op.Substring(0, eq); val = op.Substring(eq + 1);
                if (key.EndsWith("+") || key.EndsWith("-")) { mode = key[key.Length - 1]; key = key.Substring(0, key.Length - 1); }
            }
            double V(double old)
            {
                var x = Num(val);
                return mode == '+' ? old + x : mode == '-' ? old - x : x;
            }
            (double, double) Range()
            {
                var dash = val.IndexOf('-', 1);
                if (dash < 0) throw new FormatException($"{key} wants lo-hi");
                return (Num(val.Substring(0, dash)), Num(val.Substring(dash + 1)));
            }
            try
            {
                switch (key)
                {
                    case "strikes": r.Strikes = (int)V(r.Strikes); break;
                    case "maxstrikes": r.MaxStrikes = (int)V(r.MaxStrikes); break;
                    case "boons": r.BoonsShown = (int)V(r.BoonsShown); break;
                    case "walls": r.WallDecks = (int)V(r.WallDecks); break;
                    case "pmin": r.PMin = V(r.PMin); break;
                    case "kitpmin": r.KitPMinRaw = V(double.IsNaN(r.KitPMinRaw) ? r.PMin : r.KitPMinRaw); break;
                    case "champ": r.ChampCentre = V(r.ChampCentre); break;
                    case "champhalf": r.ChampHalf = V(r.ChampHalf); break;
                    case "forkhalf": r.ForkHalf = V(r.ForkHalf); break;
                    case "walloff": r.WallOff = V(r.WallOff); break;
                    case "wallhalf": r.WallHalf = V(r.WallHalf); break;
                    case "centres": for (int i = 0; i < r.Centres.Length; i++) if (!double.IsNaN(r.Centres[i])) r.Centres[i] = V(r.Centres[i]); break;
                    case "seatturns": r.SeatTurns = V(r.SeatTurns); break;
                    case "eracap": r.EraCap = V(r.EraCap); break;
                    case "himargin": r.HighMargin = V(r.HighMargin); break;
                    case "prefer": r.Prefer = V(r.Prefer); break;
                    case "rentalturns": r.RentalTurns = V(r.RentalTurns); break;
                    case "retries": r.Retries = (int)V(r.Retries); break;
                    case "gate": r.Gate = (int)V(r.Gate); break;
                    case "offertries": r.OfferTries = (int)V(r.OfferTries); break;
                    case "kit": { var (a, b) = Range(); r.KitLo = a; r.KitHi = b; break; }
                    case "kittwo": { var (a, b) = Range(); r.KitLo = a; r.KitHi = b; r.KitTwo = true; break; }
                    case "ban": foreach (var b in val.Split(',')) if (b.Length > 0) r.BannedBoons.Add(b); break;
                    case "champtoss" when val.Length == 0: r.ChampionCallsToss = true; break;
                    case "alltoss" when val.Length == 0: r.EveryCpuCallsToss = true; break;
                    case "kitwall" when val.Length == 0: r.KitWall = true; break;
                    case "kitreplay" when val.Length == 0: r.KitReplaysOne = true; break;
                    default: problem?.Invoke($"unknown edit \"{op}\""); return false;
                }
            }
            catch (FormatException e) { problem?.Invoke($"edit \"{op}\": {e.Message}"); return false; }
            return true;
        }

        /// <summary>
        /// Marks the decks the road can show: a rental inside any rank's start offer, wall or Kit window (posters' shifts and
        /// bins included), or a seat deck inside any rank's fork or champion window. The Log's "every deck" is their count.
        /// </summary>
        private void MarkReachable()
        {
            var windows = new List<(double lo, double hi, bool rental)>();
            double shiftLo = 0, shiftHi = 0;
            foreach (var spec in PosterSpecs.Values)
            {
                shiftLo = Math.Min(shiftLo, spec.StartShift); shiftHi = Math.Max(shiftHi, spec.StartShift);
                if (spec.OfferBin is (double a, double b)) windows.Add((a, b, true));
                if (spec.S1Low is (double c, double d)) windows.Add((c, d, false));
            }
            for (int rank = 0; rank < Ranks; rank++)
            {
                var r = RulesFor(rank);
                double lo = r.StartCentre + r.StartOffset - r.StartHalf, hi = r.StartCentre + r.StartOffset + r.StartHalf;
                windows.Add((lo + shiftLo, hi + shiftHi, true));
                foreach (var t in r.WallTargets) windows.Add((t + r.WallOff - r.WallHalf, t + r.WallOff + r.WallHalf, true));
                windows.Add((r.KitLo, r.KitHi, true));
                windows.Add((r.KitLo, r.KitHi, false));
                foreach (var c in r.Centres) if (!double.IsNaN(c)) windows.Add((c - r.ForkHalf, c + r.ForkHalf, false));
                windows.Add((r.ChampCentre - r.ChampHalf, r.ChampCentre + r.ChampHalf, false));
            }
            var champs = new HashSet<string>(Champions.Select(c => c.Deck));
            foreach (var d in Pool)
            {
                bool seat = windows.Any(w => !w.rental && d.Elo >= w.lo && d.Elo <= w.hi);
                bool kit = d.Rentable && Enumerable.Range(0, Ranks).Any(k => d.Elo >= RulesFor(k).KitLo && d.Elo <= RulesFor(k).KitHi);
                bool rent = d.Rentable && windows.Any(w => w.rental && d.Elo >= w.lo && d.Elo <= w.hi);
                bool champ = champs.Contains(d.Slug) && windows.Any(w => !w.rental && d.Elo >= w.lo && d.Elo <= w.hi);
                d.Reachable = rent || kit || (!d.WallOnly && (seat || champ));
            }
        }

        // ---- history.json: a small tolerant reader (no JSON library in netstandard2.1 here) ----

        internal static Dictionary<string, (string name, string how, int year)> ReadHistory(string json)
        {
            var result = new Dictionary<string, (string, string, int)>();
            if (string.IsNullOrWhiteSpace(json)) return result;
            var root = new MiniJson(json).Value();
            if (root is not List<object?> list) throw new FormatException("not a JSON array");
            foreach (var item in list)
            {
                if (item is not Dictionary<string, object?> o) continue;
                if (!(o.TryGetValue("id", out var id) && id is string sid)) continue;
                var name = o.TryGetValue("name", out var n) && n is string ns ? ns : "";
                var how = o.TryGetValue("how", out var h) && h is string hs ? hs : "";
                int year = o.TryGetValue("year", out var y) && y is double yd ? (int)yd : 0;
                result[sid] = (name, how, year);
            }
            return result;
        }

        private sealed class MiniJson
        {
            private readonly string _s; private int _i;
            public MiniJson(string s) { _s = s; }
            private void Ws() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }
            private char Peek() { Ws(); if (_i >= _s.Length) throw new FormatException("unexpected end"); return _s[_i]; }
            public object? Value()
            {
                char c = Peek();
                if (c == '{')
                {
                    _i++; var o = new Dictionary<string, object?>();
                    if (Peek() == '}') { _i++; return o; }
                    while (true)
                    {
                        if (Peek() != '"') throw new FormatException($"key expected at {_i}");
                        var k = Str(); if (Peek() != ':') throw new FormatException($"':' expected at {_i}"); _i++;
                        o[k] = Value();
                        var n = Peek(); _i++;
                        if (n == '}') return o; if (n != ',') throw new FormatException($"',' expected at {_i}");
                    }
                }
                if (c == '[')
                {
                    _i++; var a = new List<object?>();
                    if (Peek() == ']') { _i++; return a; }
                    while (true)
                    {
                        a.Add(Value());
                        var n = Peek(); _i++;
                        if (n == ']') return a; if (n != ',') throw new FormatException($"',' expected at {_i}");
                    }
                }
                if (c == '"') return Str();
                if (_s.Length - _i >= 4 && string.CompareOrdinal(_s, _i, "true", 0, 4) == 0) { _i += 4; return true; }
                if (_s.Length - _i >= 5 && string.CompareOrdinal(_s, _i, "false", 0, 5) == 0) { _i += 5; return false; }
                if (_s.Length - _i >= 4 && string.CompareOrdinal(_s, _i, "null", 0, 4) == 0) { _i += 4; return null; }
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (start == _i) throw new FormatException($"value expected at {_i}");
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            private string Str()
            {
                _i++; var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) break;
                    char e = _s[_i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break; case 't': sb.Append('\t'); break; case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break; case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("bad \\u");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); _i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                throw new FormatException("unterminated string");
            }
        }
    }

    /// <summary>The Miles table (road.txt "miles:"): base per seat kind, the Postcard's base, and the per-rank step in percent.</summary>
    internal sealed class RoadMiles
    {
        public int Low = 20, High = 35, Third = 35, Champion = 50, Kit = 100, Postcard = 25, StepPercent = 10, SparePercent = 50;
        private Func<int, bool> _kitTwo = rank => rank >= 10;

        public static RoadMiles Parse(string value, Action<string> problem)
        {
            var m = new RoadMiles();
            var t = Road.Words(value);
            for (int i = 0; i + 1 < t.Length; i += 2)
            {
                if (!int.TryParse(t[i + 1], out var v)) { problem($"miles: {t[i]} not a number"); continue; }
                switch (t[i])
                {
                    case "low": m.Low = v; break; case "high": m.High = v; break; case "third": m.Third = v; break;
                    case "champion": m.Champion = v; break; case "kit": m.Kit = v; break; case "postcard": m.Postcard = v; break;
                    case "step": m.StepPercent = v; break;
                    default: problem($"miles: unknown \"{t[i]}\""); break;
                }
            }
            if (t.Length % 2 != 0) problem("miles: want pairs \"<kind> <base>\"");
            return m;
        }

        public RoadMiles WithRules(Road road)
        {
            var m = (RoadMiles)MemberwiseClone();
            m.SparePercent = road.SparePercent;
            m._kitTwo = rank => road.RulesFor(rank).KitTwo;
            return m;
        }

        /// <summary>base × (1 + step × rank) (× the spare percent), to the nearest 5, halves up, in integers (no float drift).</summary>
        public int Round(int baseMiles, int rank, bool freeSeat)
        {
            long num = (long)baseMiles * (100 + StepPercent * Math.Max(0, rank)) * (freeSeat ? SparePercent : 100);
            const long den = 100L * 100L * 5L;                 // to Miles (/100 /100), then in fives
            long fives = (num * 2 + den) / (2 * den);
            return (int)(fives * 5);
        }

        public int For(RoadSeatKind kind, int rank, bool freeSeat)
        {
            int b = kind switch
            {
                RoadSeatKind.Low => Low, RoadSeatKind.High => High, RoadSeatKind.Third => Third,
                RoadSeatKind.Champion => Champion, _ => Kit,
            };
            return Round(b, rank, freeSeat);
        }

        public int MaxPerRun(int rank)
        {
            int fork = Math.Max(Round(Low, rank, false), Math.Max(Round(High, rank, false), Round(Third, rank, false)));
            return 4 * fork + Round(Champion, rank, false) + Round(Kit, rank, false) * (_kitTwo(rank) ? 2 : 1) + Round(Postcard, rank, false);
        }
    }

    /// <summary>A poster's compiled constraint (tools/road-prototype/posters.py).</summary>
    internal sealed class PosterSpec
    {
        /// <summary>Fork index (0 = S1, 1 = S2, 3 = S4, 4 = S5) -> the test a featured seat meets.</summary>
        public Dictionary<int, Func<RoadDeck, bool>> Feature = new Dictionary<int, Func<RoadDeck, bool>>();
        public Func<RoadDeck, bool>? OfferNeed, Champ;
        public int OfferEasy = 1, OfferStyles = 3, OfferBuckets = 3;
        public double StartShift;
        public (double lo, double hi)? S1Low, OfferBin;

        public static readonly PosterSpec None = new PosterSpec();

        public static PosterSpec Parse(string text, Action<string> problem)
        {
            var spec = new PosterSpec();
            foreach (var clause in text.Split(';').Select(c => c.Trim()).Where(c => c.Length > 0 && c != "-"))
            {
                var t = Road.Words(clause);
                try
                {
                    switch (t[0])
                    {
                        case "feature" when t.Length == 3:
                            var test = Test(t[2]);
                            foreach (var s in t[1].Split(',')) spec.Feature[int.Parse(s, CultureInfo.InvariantCulture) - 1] = test;
                            break;
                        case "offerneed" when t.Length == 2: spec.OfferNeed = Test(t[1]); break;
                        case "champ" when t.Length == 2: spec.Champ = Test(t[1]); break;
                        case "offereasy" when t.Length == 2: spec.OfferEasy = int.Parse(t[1], CultureInfo.InvariantCulture); break;
                        case "offerstyles" when t.Length == 2: spec.OfferStyles = int.Parse(t[1], CultureInfo.InvariantCulture); break;
                        case "offerbuckets" when t.Length == 2: spec.OfferBuckets = int.Parse(t[1], CultureInfo.InvariantCulture); break;
                        case "startshift" when t.Length == 2: spec.StartShift = double.Parse(t[1], CultureInfo.InvariantCulture); break;
                        case "s1low" when t.Length == 2: spec.S1Low = Range(t[1]); break;
                        case "offerbin" when t.Length == 2: spec.OfferBin = Range(t[1]); break;
                        default: problem($"unknown clause \"{clause}\""); break;
                    }
                }
                catch (FormatException e) { problem($"clause \"{clause}\": {e.Message}"); }
            }
            return spec;
        }

        private static (double, double) Range(string s)
        {
            var dash = s.IndexOf('-', 1);
            if (dash < 0) throw new FormatException("want lo-hi");
            return (double.Parse(s.Substring(0, dash), CultureInfo.InvariantCulture), double.Parse(s.Substring(dash + 1), CultureInfo.InvariantCulture));
        }

        /// <summary>"era&lt;=2016", "turns&gt;=12", "uses&lt;=2", "elo&gt;=1500", "mech=fusion", "style=control/stun" (one of), "easy=1".</summary>
        private static Func<RoadDeck, bool> Test(string s)
        {
            foreach (var op in new[] { "<=", ">=", "=" })
            {
                var at = s.IndexOf(op, StringComparison.Ordinal);
                if (at <= 0) continue;
                var field = s.Substring(0, at); var val = s.Substring(at + op.Length);
                if (field is "style" or "mech")
                {
                    if (op != "=") throw new FormatException($"{field} takes =");
                    var any = new HashSet<string>(val.Split('/'));
                    return field == "style" ? (Func<RoadDeck, bool>)(d => any.Contains(d.Style)) : d => any.Contains(d.Mechanic);
                }
                var x = double.Parse(val, CultureInfo.InvariantCulture);
                Func<RoadDeck, double> get = field switch
                {
                    "era" => d => d.Era, "turns" => d => d.Turns, "uses" => d => d.Uses, "elo" => d => d.Elo, "easy" => d => d.Easy ? 1 : 0,
                    _ => throw new FormatException($"unknown field \"{field}\""),
                };
                return op == "<=" ? d => get(d) <= x : op == ">=" ? d => get(d) >= x : (Func<RoadDeck, bool>)(d => Math.Abs(get(d) - x) < 1e-9);
            }
            throw new FormatException($"bad test \"{s}\"");
        }
    }

    /// <summary>The authored safe route (road.txt "safe:" lines): the last fallback, never reached in the checks.</summary>
    internal sealed class SafeRouteSpec
    {
        public List<string> Offer = new List<string>(), Reroll = new List<string>();
        public Dictionary<int, (List<(RoadSeatKind kind, string deck)> seats, List<string> wall)> Stops =
            new Dictionary<int, (List<(RoadSeatKind, string)>, List<string>)>();

        private static List<string> List(string s) => s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        public void Add(string value, Action<string> problem)
        {
            var f = Road.Fields(value);
            var head = Road.Words(f[0]);
            if (head.Length == 0) { problem("empty"); return; }
            switch (head[0])
            {
                case "offer": Offer = List(f[0].Substring(5)); break;
                case "reroll": Reroll = List(f[0].Substring(6)); break;
                case "stop" when head.Length == 2 && int.TryParse(head[1], out var i) && i >= 1 && i <= 5:
                {
                    var seats = new List<(RoadSeatKind, string)>(); var wall = new List<string>();
                    foreach (var part in f.Skip(1))
                    {
                        var w = Road.Words(part);
                        if (w.Length < 2) { problem($"stop {i}: \"{part}\""); continue; }
                        if (w[0] == "wall") wall = List(part.Substring(4));
                        else if (Enum.TryParse<RoadSeatKind>(w[0], true, out var kind)) seats.Add((kind, w[1]));
                        else problem($"stop {i}: \"{part}\"");
                    }
                    Stops[i] = (seats, wall);
                    break;
                }
                default: problem($"\"{value}\""); break;
            }
        }

        public void Check(Road road, Action<string> problem)
        {
            if (Offer.Count != 3) problem("offer needs 3 decks");
            foreach (var d in Offer.Concat(Reroll)) if (road.Deck(d) is not RoadDeck rd || !rd.Rentable) problem($"{d} is not a rental");
            for (int i = 1; i <= 5; i++)
            {
                if (!Stops.TryGetValue(i, out var s)) { problem($"stop {i} missing"); continue; }
                foreach (var (kind, deck) in s.seats)
                    if (road.Deck(deck) is not RoadDeck rd || rd.WallOnly) problem($"stop {i}: {deck} is not a seat deck");
                foreach (var w in s.wall) if (road.Deck(w) is not RoadDeck rd || !rd.Rentable) problem($"stop {i}: wall {w} is not a rental");
                if (i == 3 ? s.seats.Count != 1 || s.seats[0].kind != RoadSeatKind.Champion : s.seats.Count != 2) problem($"stop {i}: wrong seats");
            }
            var all = Offer.Concat(Reroll).Concat(Stops.Values.SelectMany(s => s.seats.Select(x => x.deck).Concat(s.wall))).ToList();
            foreach (var g in all.GroupBy(x => x).Where(g => g.Count() > 1)) problem($"{g.Key} twice");
        }
    }
}
