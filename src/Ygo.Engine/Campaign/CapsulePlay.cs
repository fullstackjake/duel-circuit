using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>A capsule on a box's shelf, as its label shows it (free to read; reading never changes the shelf).</summary>
    public sealed class CapsuleLabel { public string Box = ""; public int Pool, Stars, Entry; public bool FreeSeat; public string Note = ""; }

    /// <summary>The next seat: the round, the vault pool that sits, its stars, whether it is Gus, the CPU and its deck, your chance (the Elo model).</summary>
    public sealed class CapsuleSeat
    {
        public int Round, Pool = -1, Stars; public bool IsGus;
        public Personality Opponent = new Personality();
        public Deck Deck = new Deck();
        public double Chance;
    }

    /// <summary>What a capsule duel did (<see cref="CapsulePlay.RecordDuel"/>).</summary>
    public sealed class CapsuleDuelResult
    {
        /// <summary>False: no live duel matched, nothing changed.</summary>
        public bool Recorded, Won, Draw, Over;
        /// <summary>After the result.</summary>
        public int Round, Wins, Losses;
        public bool NewBest, Pinned; public int? LevelOpened;
        /// <summary>A 5-0 on a box and level whose pin is framed: it counts as a pin, but the framed list stays up (not replaced).</summary>
        public bool KeptFramed;
        /// <summary>Story triggers to raise: "capsuledone:&lt;wins&gt;", "capsulepin", "capsuleall".</summary>
        public List<string> Events = new List<string>();
    }

    /// <summary>
    /// Playing Gus's Time Capsule (build spec 3.4): the shelf, paying (or the free seat), the packs, the deck, five seats, results,
    /// forfeits, the Log, pins and frames. Drivable with no Unity and no duel (the winner is passed in). The only code that changes
    /// <see cref="CapsuleState"/> or spends DP for the mode; it never earns DP, never touches the calendar or the Scorebook and never
    /// adds to <see cref="Profile.Collection"/>: the count is the caller's. The caller saves.
    /// </summary>
    public static class CapsulePlay
    {
        // ---- The shelf ----------------------------------------------------------------------------------------------

        /// <summary>The vault's pools that can be offered or seated (rated, not disabled), in index order.</summary>
        public static List<VaultPool> Usable(CapsuleVault vault) =>
            vault.Pools.Where(p => p.Rated && !p.Disabled).OrderBy(p => p.Index).ToList();

        /// <summary>
        /// A lap of a box on this save: every usable pool once, in a seeded order (Fisher-Yates over the pools in index order with
        /// <see cref="SeedRng"/>(Hash.Mix(Hash.Mix(salt, Capsules.Salt, StableHash(box)), lap, 0x1A9))). The same salt, box and lap
        /// give the same order.
        /// </summary>
        public static List<int> LapOrder(uint salt, CapsuleVault vault, string box, int lap)
        {
            var order = Usable(vault).Select(p => p.Index).ToList();
            var rng = new SeedRng(Hash.Mix(Hash.Mix(salt, Capsules.Salt, CardUnlocks.StableHash(box)), (uint)lap, 0x1A9u));
            for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            return order;
        }

        /// <summary>
        /// The next pool from the box's lap: the first of the lap's order not yet drawn this lap and not on the shelf, marked drawn. When
        /// none is left (every usable pool drawn, or the rest on the shelf) the next lap starts. Robust to a vault re-rated mid-lap: the
        /// drawn list is saved, not a position, so a pool that leaves or comes back is never drawn twice in one lap. -1 when none can come.
        /// </summary>
        private static int Draw(uint salt, CapsuleVault vault, string box, CapsuleBoxState b)
        {
            for (int guard = 0; guard < 2; guard++)
            {
                var order = LapOrder(salt, vault, box, b.Lap);
                if (order.Count == 0) return -1;
                foreach (var pool in order)
                    if (!b.Drawn.Contains(pool) && !b.Shelf.Contains(pool)) { b.Drawn.Add(pool); return pool; }
                if (b.Lap >= CapsuleState.Cap) return -1;
                b.Lap++; b.Drawn.Clear();
            }
            return -1;
        }

        /// <summary>Drops shelf pools the vault no longer offers, then fills the shelf's empty slots from the lap.</summary>
        private static void FillShelf(Profile p, Capsules data, CapsuleBox box)
        {
            var b = p.Capsule.BoxState(box.Id);
            var usable = new HashSet<int>(Usable(box.Vault).Select(x => x.Index));
            b.Shelf.RemoveAll(x => !usable.Contains(x));
            while (b.Shelf.Count < data.Rules.Shelf)
            {
                int pool = Draw(p.Collection.Salt, box.Vault, box.Id, b);
                if (pool < 0) break;
                b.Shelf.Add(pool);
            }
        }

        /// <summary>
        /// A box's shelf at a level (empty for a box that isn't open). Fills an empty shelf once, from the lap, so the box's
        /// "capsulebox" line appears the first time it is shown, with nothing paid. Reading it again never changes it.
        /// </summary>
        public static IReadOnlyList<CapsuleLabel> Shelf(Profile p, Capsules data, string box, int level)
        {
            var b = data.Box(box);
            if (b == null || !b.Ships || !b.Vault.Playable) return Array.Empty<CapsuleLabel>();
            FillShelf(p, data, b);
            var state = p.Capsule.Boxes[box];
            int entry = Entry(data, level);
            bool free = FreeSeat(p, data, level);
            return state.Shelf.Select(pool => new CapsuleLabel
            {
                Box = box, Pool = pool, Stars = Stars(b.Vault, b.Vault.Pools.First(x => x.Index == pool)), Entry = entry, FreeSeat = free, Note = b.Note,
            }).ToList();
        }

        /// <summary>
        /// 1-5: the pool's Elo quintile inside its own box (stars = 1 + 5 × (usable pools rated strictly below it) / (usable pools),
        /// capped at 5). Describes the pile, not your odds.
        /// </summary>
        public static int Stars(CapsuleVault vault, VaultPool pool)
        {
            var usable = Usable(vault);
            if (usable.Count == 0) return 1;
            int below = usable.Count(x => x.Elo < pool.Elo);
            return Math.Max(1, Math.Min(5, 1 + 5 * below / usable.Count));
        }

        /// <summary>The entry: Entry + EntryStep × level.</summary>
        public static int Entry(Capsules data, int level) => data.Rules.Entry + data.Rules.EntryStep * Math.Max(0, level);

        /// <summary>The free seat: level 0, DP under FreeBelow, no capsule active, no alley stake held.</summary>
        public static bool FreeSeat(Profile p, Capsules data, int level) =>
            level == 0 && p.Dp < data.Rules.FreeBelow && p.Capsule.Active == null && p.AnteLive == null;

        /// <summary>Why a capsule can't be paid for now (null: it can). Mirrors RoadPlay.Blocked.</summary>
        public static string? Blocked(Profile p, Capsules data, string box, int pool, int level)
        {
            var s = p.Capsule;
            if (!data.IsOpen(p)) return "Gus's back room isn't open yet.";
            var b = data.Box(box);
            if (b == null || !b.Ships || !b.Vault.Playable) return "Gus has no such box on the shelf.";
            if (data.Level(level) == null) return "No such tape.";
            if (level > s.LevelOpen) return $"Finish a {data.Rules.OpenAt}-{data.Rules.Rounds - data.Rules.OpenAt} or better on Tape {level - 1} first.";
            if (s.Active != null) return "A capsule is already open on the table.";
            if (s.Live != null) return "A capsule duel is still live.";
            if (p.LiveDuel != null) return "Another duel is still live.";
            if (p.Road.LiveDuel != null) return "A road duel is still live.";
            if (p.Bracket != null && p.Bracket.LiveMatch >= 0) return "A bracket match is still live.";
            if (p.AnteLive != null) return "A duel's stakes are on the table in the alley.";
            if (!s.Boxes.TryGetValue(box, out var bs) || !bs.Shelf.Contains(pool)) return "That capsule isn't on the shelf.";
            if (!b.Vault.Pools.Any(x => x.Index == pool && x.Rated && !x.Disabled)) return "That capsule isn't on the shelf.";
            if (!FreeSeat(p, data, level) && p.Dp < Entry(data, level)) return $"The seat is {Entry(data, level):N0} DP; you have {p.Dp:N0}.";
            return null;
        }

        // ---- A sitting ----------------------------------------------------------------------------------------------

        /// <summary>
        /// Pays for a capsule from the shelf (<see cref="Ledger.CapsuleEntry"/>, or the free seat with no Spend call) and opens the
        /// sitting: Counter++, the run's counter and seed, the pile as stored, its par, Gus's deck (levels with gus yes) and the box's
        /// met-history are fixed now. Null (nothing changed) when <see cref="Blocked"/> or the payment fails. The shelf doesn't change.
        /// </summary>
        public static CapsuleRun? Start(Profile p, Capsules data, string box, int pool, int level)
        {
            if (Blocked(p, data, box, pool, level) != null) return null;
            var s = p.Capsule;
            var b = data.Box(box)!;
            var vp = b.Vault.Pools.First(x => x.Index == pool);
            bool free = FreeSeat(p, data, level);
            if (!free && !p.Spend(Ledger.CapsuleEntry, Entry(data, level))) return null;
            s.Counter = Math.Min(CapsuleState.Cap, s.Counter + 1);
            var run = new CapsuleRun
            {
                Box = box, Pool = pool, Level = level, Round = 1, Opened = 0, Replays = 0, Counter = s.Counter,
                Seed = SeedOf(p, box, pool), Free = free, Par = vp.Elo,
                Stamp = StampOf(b.Vault), Phase = CapsulePhase.Open,
                Packs = vp.Packs.Select(k => new VaultPack { Set = k.Set, Pulls = k.Pulls.Select(x => new VaultPull { Code = x.Code, Rarity = x.Rarity }).ToList() }).ToList(),
                MetAtStart = new Dictionary<int, int>(s.BoxState(box).Met),
            };
            if (data.Level(level)?.Gus == true) run.GusPool = GusPick(b.Vault, run, data);
            if (run.Packs.Count == 0) run.Phase = CapsulePhase.Build;
            s.Active = run;
            s.Live = null;
            return run;
        }

        /// <summary>
        /// A sitting's seed: Hash.Mix(Hash.Mix(salt, Capsules.Salt, StableHash(box)), pool, the box's finished capsules). The same capsule
        /// re-paid with nothing finished in between gets the same seed, so the same characters and seats (minus seats met since).
        /// </summary>
        public static uint SeedOf(Profile p, string box, int pool) =>
            Hash.Mix(Hash.Mix(p.Collection.Salt, Capsules.Salt, CardUnlocks.StableHash(box)), (uint)pool,
                (uint)(p.Capsule.Boxes.TryGetValue(box, out var b) ? b.Played : 0));

        /// <summary>The vault's stamp: CardUnlocks.StableHash of its rated: text, 8 hex.</summary>
        public static string StampOf(CapsuleVault vault) => CardUnlocks.StableHash(vault.RatedStamp).ToString("x8");

        /// <summary>Whether the box's vault was re-rated since the sitting was paid for (a warning for the Log, never a block).</summary>
        public static bool StampChanged(CapsuleRun run, Capsules data) => data.Box(run.Box) is CapsuleBox b && StampOf(b.Vault) != run.Stamp;

        /// <summary>
        /// Gus's deck (Level pass section 4): the highest-rated usable pool (not yours) that leaves you at least GusFloor against your
        /// par under the level's toss (<see cref="TossCall.P"/>), else the weakest; ties by the lower pool index.
        /// </summary>
        private static int? GusPick(CapsuleVault vault, CapsuleRun run, Capsules data)
        {
            var others = Usable(vault).Where(x => x.Index != run.Pool).ToList();
            if (others.Count == 0) return null;
            var toss = data.Level(run.Level)?.Toss ?? TossMode.Random;
            var you = You(vault, run);
            var fair = others.Where(x => TossCall.P(you, x.AsRated, toss, vault.SecondEdge) >= data.Rules.GusFloor)
                .OrderByDescending(x => x.Elo).ThenBy(x => x.Index).FirstOrDefault();
            return (fair ?? others.OrderBy(x => x.Elo).ThenBy(x => x.Index).First()).Index;
        }

        private static CapsuleRun? Run(CapsuleState s) => s.Active;

        /// <summary>
        /// The sitting, checked against the data: one past its last round (a hand-edited save; the state alone can't see Rounds) is
        /// broken and dropped here, nothing recorded and no event raised.
        /// </summary>
        private static CapsuleRun? Run(CapsuleState s, Capsules data)
        {
            var a = s.Active;
            if (a == null) return null;
            if (a.Round > data.Rules.Rounds || a.Results.Length >= data.Rules.Rounds) { s.Active = null; s.Live = null; return null; }
            return a;
        }

        /// <summary>Whether the editor offers Auto-build for the sitting in progress (its level's autobuild flag).</summary>
        public static bool AutoBuildAllowed(CapsuleState s, Capsules data) => s.Active is CapsuleRun a && data.Level(a.Level)?.AutoBuild == true;

        /// <summary>Reveals the next pack (display only): Opened++; at the last pack the phase becomes Build.</summary>
        public static void RevealPack(CapsuleState s)
        {
            var a = Run(s);
            if (a == null || a.Phase != CapsulePhase.Open) return;
            a.Opened = Math.Min(a.Packs.Count, a.Opened + 1);
            if (a.Opened >= a.Packs.Count) a.Phase = CapsulePhase.Build;
        }

        /// <summary>The par deck: <see cref="AutoDeck.BuildSealed"/> over the pile (it doesn't set your deck). An empty deck with no sitting.</summary>
        public static Deck AutoBuild(CapsuleState s, ICardDataProvider cards)
        {
            var a = Run(s);
            if (a == null) return new Deck { Name = "capsule:you", Campaign = true };
            var d = AutoDeck.BuildSealed(a.Pile, cards, "capsule:you").Deck;
            return Canonical(d);
        }

        private static Deck Canonical(Deck d)
        {
            var c = new Deck { Name = "capsule:you", Campaign = true, Main = d.Main.ToList(), Extra = d.Extra.ToList() };
            c.Main.Sort(); c.Extra.Sort();
            return c;
        }

        /// <summary>What's wrong with a deck for this sitting: Main 40-60, Extra at most 15, no Side, only cards the pile holds (at most 3 of one), each in its right part.</summary>
        public static List<string> DeckProblems(CapsuleState s, Deck deck, ICardDataProvider cards)
        {
            var problems = new List<string>();
            var a = Run(s);
            if (a == null) { problems.Add("No capsule is open."); return problems; }
            if (deck.Main.Count < DeckRules.MainMin || deck.Main.Count > DeckRules.MainMax) problems.Add($"Main Deck {deck.Main.Count} cards (want {DeckRules.MainMin}-{DeckRules.MainMax}).");
            if (deck.Extra.Count > DeckRules.ExtraMax) problems.Add($"Extra Deck {deck.Extra.Count} cards (at most {DeckRules.ExtraMax}).");
            if (deck.Side.Count > 0) problems.Add("No Side Deck in a capsule.");
            var pile = a.Pile;
            foreach (var g in deck.Main.Concat(deck.Extra).GroupBy(c => c))
            {
                int have = Math.Min(Collection.DeckCopies, pile.Count(g.Key));
                if (g.Count() > have) problems.Add(have == 0 ? $"{Name(cards, g.Key)} isn't in the pile." : $"{g.Count()} copies of {Name(cards, g.Key)} (the pile allows {have}).");
            }
            foreach (var c in deck.Main.Distinct()) if (cards.Get(c) is CardInfo i && (i.IsExtraDeckMonster || (i.Type & CardType.Token) != 0)) problems.Add($"{i.Name} can't go in the Main Deck.");
            foreach (var c in deck.Extra.Distinct()) if (cards.Get(c) is CardInfo i && !i.IsExtraDeckMonster) problems.Add($"{i.Name} can't go in the Extra Deck.");
            return problems;
        }

        private static string Name(ICardDataProvider cards, uint code) => cards.Get(code)?.Name ?? code.ToString();

        /// <summary>Saves your deck (Build or Seat phase): false and nothing changed on any <see cref="DeckProblems"/>.</summary>
        public static bool SetDeck(CapsuleState s, Deck deck, ICardDataProvider cards)
        {
            var a = Run(s);
            if (a == null || (a.Phase != CapsulePhase.Build && a.Phase != CapsulePhase.Seat) || s.Live != null) return false;
            if (DeckProblems(s, deck, cards).Count > 0) return false;
            a.Deck = Canonical(deck);
            return true;
        }

        /// <summary>Build -> Seat, once a legal deck is saved.</summary>
        public static void ToSeat(CapsuleState s)
        {
            var a = Run(s);
            if (a != null && a.Phase == CapsulePhase.Build && a.Deck != null) a.Phase = CapsulePhase.Seat;
        }

        /// <summary>Seat -> Build (rebuild from the pile between rounds).</summary>
        public static void ToBuild(CapsuleState s)
        {
            var a = Run(s);
            if (a != null && a.Phase == CapsulePhase.Seat && s.Live == null) a.Phase = CapsulePhase.Build;
        }

        // ---- Seats --------------------------------------------------------------------------------------------------

        /// <summary>Your deck as the Elo model sees it: your pool's splits at your par (50/50 when the pool is gone from the vault).</summary>
        private static RatedDeck You(CapsuleVault vault, CapsuleRun run)
        {
            var mine = vault.Pools.FirstOrDefault(x => x.Index == run.Pool);
            return mine != null ? new RatedDeck { Slug = mine.Deck.Name, Elo = run.Par, Turns = mine.Turns, FirstPct = mine.FirstPct, SecondPct = mine.SecondPct }
                                : new RatedDeck { Slug = "capsule:you", Elo = run.Par, FirstPct = 50, SecondPct = 50 };
        }

        /// <summary>
        /// The round's offset: OffsetStart, then each finished round's step in order (WinStep or LossStep), clamped to
        /// OffsetMin..OffsetMax after each step; then the level's shift.
        /// </summary>
        public static int Offset(CapsuleRun run, Capsules data)
        {
            var r = data.Rules;
            int o = Math.Max(r.OffsetMin, Math.Min(r.OffsetMax, r.OffsetStart));
            foreach (var c in run.Results)
                o = Math.Max(r.OffsetMin, Math.Min(r.OffsetMax, o + (c == 'W' ? r.WinStep : r.LossStep)));
            return o + (data.Level(run.Level)?.Shift ?? 0);
        }

        /// <summary>The round's centre: par + offset, clamped to the vault's usable min + ClampMargin .. max - ClampMargin (the middle when those cross).</summary>
        public static double Centre(CapsuleRun run, Capsules data, CapsuleVault vault)
        {
            double lo = vault.MinElo + data.Rules.ClampMargin, hi = vault.MaxElo - data.Rules.ClampMargin;
            double c = run.Par + Offset(run, data);
            if (lo > hi) return (vault.MinElo + vault.MaxElo) / 2;
            return Math.Max(lo, Math.Min(hi, c));
        }

        /// <summary>
        /// The pool that sits this round, from saved state only: Gus's at the last round of a gus level; else RatedPick.Candidates
        /// (centre ± Window, widening by Widen up to 20 times until MinCandidates) over the usable pools that aren't yours, met this
        /// capsule or Gus's, then RatedPick.LeastRecent on the met-history at payment, ties by Hash.Mix(run.Seed, round, 0x5EA7).
        /// </summary>
        private static (VaultPool? pool, bool gus) SeatPool(CapsuleRun run, Capsules data)
        {
            var box = data.Box(run.Box);
            if (box == null) return (null, false);
            var vault = box.Vault;
            bool gusRound = data.Level(run.Level)?.Gus == true && run.Round == data.Rules.Rounds && run.GusPool != null;
            if (gusRound)
            {
                var g = Usable(vault).FirstOrDefault(x => x.Index == run.GusPool);
                if (g != null) return (g, true);
            }
            var usable = Usable(vault);
            bool Ok(VaultPool x) => x.Index != run.Pool && !run.SeatsMet.Contains(x.Index) && x.Index != run.GusPool;
            double centre = Centre(run, data, vault);
            var r = data.Rules;
            var cands = RatedPick.Candidates(usable, x => x.Elo, centre - r.Window, centre + r.Window, Ok, atLeast: r.MinCandidates, widenBy: r.Widen, maxWidens: 20);
            if (cands.Count == 0) cands = usable.Where(Ok).ToList();
            if (cands.Count == 0) cands = usable.Where(x => x.Index != run.Pool).ToList();
            var pick = RatedPick.LeastRecent(cands, x => run.MetAtStart.TryGetValue(x.Index, out var m) ? m : 0, Hash.Mix(run.Seed, (uint)run.Round, 0x5EA7u));
            return (pick, gusRound && pick != null && pick.Index == run.GusPool);
        }

        /// <summary>
        /// The five seat characters: <see cref="Capsules.Seats"/> shuffled by SeedRng(Hash.Mix(run.Seed, Capsules.Salt, 0xC4A7)), the
        /// first Rounds of them (no repeat while the file has enough). Gus's round uses the host instead.
        /// </summary>
        public static IReadOnlyList<string> Characters(CapsuleRun run, Capsules data)
        {
            var seats = data.Seats.ToList();
            if (seats.Count == 0) return Enumerable.Repeat(data.Host, data.Rules.Rounds).ToList();
            var rng = new SeedRng(Hash.Mix(run.Seed, Capsules.Salt, 0xC4A7u));
            for (int i = seats.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (seats[i], seats[j]) = (seats[j], seats[i]); }
            return Enumerable.Range(0, data.Rules.Rounds).Select(i => seats[i % seats.Count]).ToList();
        }

        /// <summary>
        /// The next seat, recomputed from saved state alone (a reload gives the same seat; a draw's replay keeps it): the round, the
        /// pool, its stars, Gus or not, the CPU (<see cref="Opponent"/>), the seat's deck and your chance under the level's toss.
        /// An empty seat (Pool -1) with no sitting or no box.
        /// </summary>
        public static CapsuleSeat Next(CapsuleState s, Capsules data, IEnumerable<Personality> roster)
        {
            var a = Run(s, data);
            if (a == null) return new CapsuleSeat();
            var (pool, gus) = SeatPool(a, data);
            var vault = data.Box(a.Box)?.Vault;
            int idx = Math.Max(0, Math.Min(data.Rules.Rounds, a.Round) - 1);
            string who = gus ? data.Host : Characters(a, data)[idx];
            var seat = new CapsuleSeat { Round = a.Round, IsGus = gus, Opponent = Opponent((roster ?? Enumerable.Empty<Personality>()).FirstOrDefault(x => x.Id == who), who) };
            if (pool == null || vault == null) return seat;
            seat.Pool = pool.Index;
            seat.Stars = Stars(vault, pool);
            seat.Deck = pool.Deck.Clone();
            seat.Deck.Name = pool.Deck.Name;
            seat.Chance = TossCall.P(You(vault, a), pool.AsRated, data.Level(a.Level)?.Toss ?? TossMode.Random, vault.SecondEdge);
            return seat;
        }

        /// <summary>Who goes first: null for a coin (level toss random); else the seat's call, the side worse for you on both decks' splits.</summary>
        public static int? FirstPlayer(CapsuleState s, Capsules data)
        {
            var a = Run(s, data);
            if (a == null || data.Level(a.Level)?.Toss != TossMode.Cpu) return null;
            var (pool, _) = SeatPool(a, data);
            var vault = data.Box(a.Box)?.Vault;
            if (pool == null || vault == null) return null;
            return TossCall.CpuWantsPlayerFirst(You(vault, a), pool.AsRated, vault.SecondEdge) ? 0 : 1;
        }

        /// <summary>A seat's CPU: a Copy() of the character (name and lines kept) at Skill 1.0 with every play-style knob at 0.5.</summary>
        public static Personality Opponent(Personality? character, string id)
        {
            var p = character != null ? character.Copy() : new Personality { Id = id, Name = id };
            p.Skill = Capsules.Skill;
            p.Aggression = 0.5; p.Caution = 0.5; p.Patience = 0.5; p.Spending = 0.5;
            return p;
        }

        // ---- Results ------------------------------------------------------------------------------------------------

        /// <summary>The live token of the round as it stands: "&lt;counter&gt;.&lt;round&gt;.&lt;replays&gt;".</summary>
        public static string LiveToken(CapsuleRun run) => $"{run.Counter}.{run.Round}.{run.Replays}";

        /// <summary>
        /// Marks the next duel live (Seat phase with a deck, nothing live, a pool that can sit): required before every duel, replays
        /// included. A duel already live is left as it is: the caller runs <see cref="SettleLive"/> first. No seat (the box's vault gone
        /// or every pool disabled): nothing happens, and the sitting can only be forfeited. The caller saves.
        /// </summary>
        public static void BeginDuel(CapsuleState s, Capsules data)
        {
            var a = Run(s, data);
            if (a == null || s.Live != null || a.Deck == null || (a.Phase != CapsulePhase.Seat && a.Phase != CapsulePhase.Duel)) return;
            if (SeatPool(a, data).pool == null) return;
            a.Phase = CapsulePhase.Duel;
            s.Live = LiveToken(a);
        }

        /// <summary>
        /// Records the live duel (0 you, 1 them, 2 draw): the only place a capsule result lands, once. With no live duel, or a token
        /// that isn't this round's, it returns Recorded false and changes nothing. A draw bumps Replays and keeps the seat; a win or a
        /// loss adds the seat to SeatsMet and the letter to Results; the last round finishes the capsule.
        /// </summary>
        public static CapsuleDuelResult RecordDuel(Profile p, Capsules data, int winner)
        {
            var s = p.Capsule;
            var res = new CapsuleDuelResult();
            var a = Run(s, data);
            if (a == null || s.Live == null || s.Live != LiveToken(a) || a.Phase != CapsulePhase.Duel) return res;
            var (seatPool, _) = SeatPool(a, data);
            if (seatPool == null) return res;   // no pool can sit: nothing lands (SettleLive or Forfeit clear the token)
            res.Recorded = true;
            s.Live = null;
            a.Phase = CapsulePhase.Seat;
            if (winner == 2)
            {
                a.Replays++;
                res.Draw = true;
            }
            else
            {
                if (!a.SeatsMet.Contains(seatPool.Index)) a.SeatsMet.Add(seatPool.Index);
                res.Won = winner == 0;
                a.Results += res.Won ? "W" : "L";
                a.Round++;
                a.Replays = 0;
                if (a.Results.Length >= data.Rules.Rounds) Finish(p, data, a, res);
            }
            res.Round = a.Round; res.Wins = a.Wins; res.Losses = a.Losses;
            return res;
        }

        /// <summary>
        /// Round 5 done: the Log, the next level on Wins >= OpenAt at the level just played, the box's pin for that level on a 5-0,
        /// the pool retired (its slot refilled from the lap), the seats met merged into the box's history, Finished++, Active cleared.
        /// </summary>
        private static void Finish(Profile p, Capsules data, CapsuleRun a, CapsuleDuelResult res)
        {
            var s = p.Capsule;
            bool allBefore = AllFinished(s, data);
            var b = s.BoxState(a.Box);
            int wins = a.Wins;
            b.Played = Math.Min(CapsuleState.Cap, b.Played + 1);
            if (wins > b.BestWins || (wins == b.BestWins && a.Level > b.BestLevel)) { res.NewBest = true; b.BestWins = wins; b.BestLevel = a.Level; }
            if (wins >= data.Rules.Rounds)
            {
                b.Best50Level = Math.Max(b.Best50Level ?? 0, a.Level);
                // A framed list hangs for good (the frame was bought for that list): a later 5-0 at the framed level keeps it up.
                if (s.Frames.TryGetValue(a.Box, out var framedAt) && framedAt == a.Level && s.Pins.Any(x => x.Box == a.Box && x.Level == a.Level))
                    res.KeptFramed = true;
                else
                {
                    s.Pins.RemoveAll(x => x.Box == a.Box && x.Level == a.Level);
                    var list = a.Deck != null ? Canonical(a.Deck) : new Deck { Campaign = true };
                    list.Name = "capsule:pin";
                    s.Pins.Add(new CapsulePin { Box = a.Box, Level = a.Level, Counter = a.Counter, List = list });
                }
                res.Pinned = true;
            }
            if (wins >= data.Rules.OpenAt && a.Level + 1 < data.Levels.Count && a.Level + 1 > s.LevelOpen)
            {
                s.LevelOpen = a.Level + 1;
                res.LevelOpened = s.LevelOpen;
            }
            foreach (var met in a.SeatsMet) if (met >= 0) b.Met[met] = a.Counter;
            int slot = b.Shelf.IndexOf(a.Pool);
            if (slot >= 0)
            {
                // Drawn while the finished pool is still on the shelf, so a lap that turns here can't hand the same capsule straight back.
                int next = data.Box(a.Box) is CapsuleBox box && box.Vault.Playable ? Draw(p.Collection.Salt, box.Vault, box.Id, b) : -1;
                if (next >= 0) b.Shelf[slot] = next; else b.Shelf.RemoveAt(slot);
            }
            s.Finished = Math.Min(CapsuleState.Cap, s.Finished + 1);
            s.Active = null;
            s.Live = null;
            res.Over = true;
            res.Events.Add(Capsules.DonePrefix + wins);
            if (res.Pinned) res.Events.Add(Capsules.PinEvent);
            if (!allBefore && AllFinished(s, data)) res.Events.Add(Capsules.AllEvent);
        }

        private static bool AllFinished(CapsuleState s, Capsules data)
        {
            var open = data.Open.ToList();
            return open.Count > 0 && open.All(b => s.Boxes.TryGetValue(b.Id, out var st) && st.Played > 0);
        }

        /// <summary>
        /// A duel still live is a loss (a crash can't be told from a quit), recorded through <see cref="RecordDuel"/>; null when none
        /// is (a stale token is cleared and records nothing). A second call finds nothing. At load, and before anything else starts.
        /// </summary>
        public static CapsuleDuelResult? SettleLive(Profile p, Capsules data)
        {
            var s = p.Capsule;
            if (s.Live == null) return null;
            var a = Run(s, data);
            if (a == null || s.Live != LiveToken(a) || a.Phase != CapsulePhase.Duel || SeatPool(a, data).pool == null)
            {
                s.Live = null;
                if (a != null && a.Phase == CapsulePhase.Duel) a.Phase = CapsulePhase.Seat;
                return null;
            }
            return RecordDuel(p, data, 1);
        }

        /// <summary>
        /// Leaves the capsule: no refund, no Log, no level, the same capsule stays on the shelf; the seats already met join the box's
        /// met-history (so a re-paid sitting re-seats). A duel still live is settled first through <see cref="SettleLive"/> (a loss,
        /// its seat met) and that result returned, for the caller to count as left; null when none was live. (Settling round 5 finishes
        /// the capsule: the Log is then written as for any finished capsule.)
        /// </summary>
        public static CapsuleDuelResult? Forfeit(Profile p, Capsules data)
        {
            var s = p.Capsule;
            var settled = s.Live != null ? SettleLive(p, data) : null;
            if (s.Active is CapsuleRun a)
            {
                var b = s.BoxState(a.Box);
                foreach (var met in a.SeatsMet) if (met >= 0) b.Met[met] = a.Counter;
            }
            s.Active = null;
            s.Live = null;
            return settled;
        }

        // ---- Keepsakes ----------------------------------------------------------------------------------------------

        /// <summary>The box's highest pinned level when no frame hangs or it is above the framed one; else null.</summary>
        public static int? Frameable(Profile p, string box)
        {
            var levels = p.Capsule.Pins.Where(x => x.Box == box).Select(x => x.Level).ToList();
            if (levels.Count == 0) return null;
            int top = levels.Max();
            return p.Capsule.Frames.TryGetValue(box, out var framed) && framed >= top ? (int?)null : top;
        }

        /// <summary>Frames <see cref="Frameable"/>'s level (<see cref="Ledger.CapsuleFrame"/>, Frame DP): one frame a box, never refunded. False when nothing to frame or short of DP.</summary>
        public static bool BuyFrame(Profile p, Capsules data, string box)
        {
            if (!(Frameable(p, box) is int level)) return false;
            if (!p.Spend(Ledger.CapsuleFrame, data.Rules.Frame)) return false;
            p.Capsule.Frames[box] = level;
            return true;
        }
    }
}
