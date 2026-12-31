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

    /// <summary>What a capsule duel did (<see cref="CapsulePlay.RecordDuel"/>, <see cref="CapsulePlay.SettleLive"/> and a live duel
    /// settled by <see cref="CapsulePlay.Forfeit"/>).</summary>
    public sealed class CapsuleDuelResult
    {
        /// <summary>False: no live duel matched, nothing changed.</summary>
        public bool Recorded, Won, Draw, Over;
        /// <summary>
        /// The duel was played out (JAK-153): a win, or a loss that ended Natural, TurnCap or YataLock (stored as L). False for a loss
        /// conceded or left (stored as C: no loss pay, no fifth of the finish bonus); for a draw, whether its end was a played one.
        /// </summary>
        public bool Played;
        /// <summary>The sitting this result belongs to is the free seat (JAK-153; set from the run, so SettleLive's and Forfeit's results carry it too).</summary>
        public bool Free;
        /// <summary>
        /// The DP this result paid (JAK-153), each 0 when nothing: RoundPay the round's own (capsule.round; never on the free seat, a
        /// draw or a C); at the finish FinishPay the finish bonus's share and PrizePay the 4+ prize and the 5-0 extra (both under
        /// capsule.finish), and DepositBack the deposit returned (capsule.deposit.back). On the free seat RoundPay is 0 and the finish
        /// pays the table less the level-0 seat: PrizePay the prizes, FinishPay the rest (the seat taken from the round pay and the
        /// bonus first). The sum never takes the sitting past the pay-max rule.
        /// </summary>
        public int RoundPay, FinishPay, PrizePay, DepositBack;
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
    /// forfeits, the Log, pins and frames. Drivable with no Unity and no duel (the winner and the end are passed in). The only code
    /// that changes <see cref="CapsuleState"/> or moves DP for the mode: it spends the seat and the deposit in Start and the frame in
    /// BuyFrame, and earns at exactly three sites (JAK-153, CAPSULE-PAY-PROPOSAL R2): a round's pay in RecordDuel, and in Finish the
    /// finish bonus and prizes, then the deposit's return. It never touches the calendar or the Scorebook and never adds to
    /// <see cref="Profile.Collection"/>: the count is the caller's. The caller saves.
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

        /// <summary>The deposit a paid seat leaves with Gus at this level (the level line's deposit; 0 without one). The free seat holds none.</summary>
        public static int Deposit(Capsules data, int level) => Math.Max(0, data.Level(level)?.Deposit ?? 0);

        // ---- The pay (JAK-153, CAPSULE-PAY-PROPOSAL R2) --------------------------------------------------------------------

        /// <summary>A loss in a sitting's record: L (played out) or C (conceded or left).</summary>
        public static bool IsLoss(char c) => c == 'L' || c == 'C';

        /// <summary>Whether a duel that ended so was played out: Natural, TurnCap or YataLock (Conceded and Left are not).</summary>
        public static bool IsPlayedEnd(DuelEnd end) => end == DuelEnd.Natural || end == DuelEnd.TurnCap || end == DuelEnd.YataLock;

        /// <summary>One round's own table pay: a win's, a played loss's, nothing for a C.</summary>
        private static int RoundTable(CapsuleLevel? l, char c) => l == null ? 0 : c == 'W' ? Math.Max(0, l.WinPay) : c == 'L' ? Math.Max(0, l.LossPay) : 0;

        /// <summary>The round pay of a record by the table, capped at pay-max (what its rounds may have paid in all).</summary>
        private static int RoundsCapped(Capsules data, int level, string results)
        {
            var l = data.Level(level);
            long sum = results.Sum(c => (long)RoundTable(l, c));
            return (int)Math.Min(Math.Max(0, data.Rules.PayMax), sum);
        }

        /// <summary>
        /// A finished record's finish by the table, paid seat: the finish bonus's share (one fifth, or one Rounds-th, for each W or L)
        /// and the prizes (prize4 at Rounds - 1 wins or more, prize5 on top at Rounds), each cut so the sitting stays within pay-max.
        /// </summary>
        private static (int bonus, int prizes) FinishTable(Capsules data, int level, string results)
        {
            var l = data.Level(level);
            if (l == null) return (0, 0);
            int rounds = Math.Max(1, data.Rules.Rounds), wins = results.Count(c => c == 'W'), played = results.Count(c => c == 'W' || c == 'L');
            long bonus = (long)Math.Max(0, l.FinishBonus) * Math.Min(played, rounds) / rounds;
            long prizes = (wins >= Math.Max(1, rounds - 1) ? Math.Max(0, l.Prize4) : 0) + (wins >= rounds ? Math.Max(0, l.Prize5) : 0);
            long room = Math.Max(0, data.Rules.PayMax) - RoundsCapped(data, level, results);
            long b = Math.Min(bonus, room), z = Math.Min(prizes, room - b);
            return ((int)b, (int)z);
        }

        /// <summary>
        /// What the table pays for a finished record (R2's second table): every round's pay, the finish bonus's share and the prizes,
        /// capped at the pay-max rule. The free seat (<paramref name="free"/>) pays that less the level-0 seat it didn't charge, never
        /// below 0. The deposit's return is not pay and is not in it.
        /// </summary>
        public static int SittingPay(Capsules data, int level, string results, bool free)
        {
            results ??= "";
            var (bonus, prizes) = FinishTable(data, level, results);
            int gross = RoundsCapped(data, level, results) + bonus + prizes;
            return free ? Math.Max(0, gross - Entry(data, 0)) : gross;
        }

        /// <summary>
        /// The free seat's line (JAK-153): Tape 0's seat plus its deposit, what a paid Tape 0 costs to sit. Below it the free seat is
        /// offered; at it the paid seat can be bought, so there is no DP at which no capsule can be played.
        /// </summary>
        public static int FreeBelow(Capsules data) => Entry(data, 0) + Deposit(data, 0);

        /// <summary>The free seat: level 0, DP under <see cref="FreeBelow"/>, no capsule active, no alley stake held.</summary>
        public static bool FreeSeat(Profile p, Capsules data, int level) =>
            level == 0 && p.Dp < FreeBelow(data) && p.Capsule.Active == null && p.AnteLive == null;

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
            if (!FreeSeat(p, data, level) && p.Dp < Entry(data, level) + Deposit(data, level))
                return Deposit(data, level) > 0
                    ? $"The seat is {Entry(data, level):N0} DP and Gus holds a {Deposit(data, level):N0} DP deposit beside it until round 5 ({Entry(data, level) + Deposit(data, level):N0} in all); you have {p.Dp:N0}."
                    : $"The seat is {Entry(data, level):N0} DP; you have {p.Dp:N0}.";
            return null;
        }

        // ---- A sitting ----------------------------------------------------------------------------------------------

        /// <summary>
        /// Pays for a capsule from the shelf (the seat under <see cref="Ledger.CapsuleEntry"/>, then the deposit under
        /// <see cref="Ledger.CapsuleDeposit"/>; the free seat makes no Spend call and holds no deposit) and opens the sitting: Counter++,
        /// the run's counter and seed, the pile as stored, its par, Gus's deck (levels with gus yes) and the box's met-history are fixed
        /// now. Null (nothing changed) when <see cref="Blocked"/> or the payment fails. The shelf doesn't change.
        /// </summary>
        public static CapsuleRun? Start(Profile p, Capsules data, string box, int pool, int level)
        {
            if (Blocked(p, data, box, pool, level) != null) return null;
            var s = p.Capsule;
            var b = data.Box(box)!;
            var vp = b.Vault.Pools.First(x => x.Index == pool);
            bool free = FreeSeat(p, data, level);
            int deposit = free ? 0 : Deposit(data, level);
            if (!free && p.Dp < Entry(data, level) + deposit) return null;
            if (!free && !p.Spend(Ledger.CapsuleEntry, Entry(data, level))) return null;
            if (deposit > 0 && !p.Spend(Ledger.CapsuleDeposit, deposit)) return null;   // (never: both were checked together above)
            s.Counter = Math.Min(CapsuleState.Cap, s.Counter + 1);
            var run = new CapsuleRun
            {
                Box = box, Pool = pool, Level = level, Round = 1, Opened = 0, Replays = 0, Counter = s.Counter,
                Seed = SeedOf(p, box, pool), Free = free, Par = vp.Elo, Deposit = deposit,
                Signed = true, PaidThen = LedgerSum(p),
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
        /// A sitting's seed: Hash.Mix(<see cref="UnsignedSeedOf"/>, 0x121). The same capsule re-paid with nothing finished in between gets
        /// the same seed, so the same characters and seats (minus seats met since).
        /// </summary>
        public static uint SeedOf(Profile p, string box, int pool) => Hash.Mix(UnsignedSeedOf(p, box, pool), 0x121u);

        /// <summary>
        /// The seed of a sitting begun before sittings were signed (JAK-121): Hash.Mix(Hash.Mix(salt, Capsules.Salt, StableHash(box)),
        /// pool, the box's finished capsules). Kept to read such a sitting; the two formulas tell which build began one.
        /// </summary>
        private static uint UnsignedSeedOf(Profile p, string box, int pool) =>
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
        /// broken and dropped here, nothing recorded and no event raised. A held deposit above its tape's current one (a hand-edited
        /// save, or an update that lowered the tape's deposit) is cut to the tape's here and the sitting goes on: only what the tape
        /// takes now comes back, so no save pays back more than it could have spent. A sitting read from a save is compared once with
        /// what its vault dealt (<see cref="FitsData"/>, JAK-121) and dropped the same way when it differs.
        /// </summary>
        private static CapsuleRun? Run(CapsuleState s, Capsules data)
        {
            var a = s.Active;
            if (a == null) return null;
            if (a.Round > data.Rules.Rounds || a.Results.Length >= data.Rules.Rounds || (a.UnreadByData && !FitsData(a, data))) { s.Active = null; s.Live = null; return null; }
            a.UnreadByData = false;
            // JAK-153 review: clamp, never drop, so an update that lowers a deposit keeps every open sitting (old saves must load).
            if (a.Deposit > Deposit(data, a.Level)) a.Deposit = Deposit(data, a.Level);
            return a;
        }

        /// <summary>
        /// The sitting, checked against the data and, the first time after a load, against the profile's ledger and salt too
        /// (<see cref="FitsProfile"/>, JAK-121). Every place that pays reads the sitting through here.
        /// </summary>
        private static CapsuleRun? Run(Profile p, Capsules data)
        {
            var s = p.Capsule;
            var a = Run(s, data);
            if (a == null) return null;
            if (a.UnreadByProfile && !FitsProfile(p, a, data)) { s.Active = null; s.Live = null; return null; }
            a.UnreadByProfile = false;
            return a;
        }

        // The two checks below (JAK-121) read a loaded sitting's box, tape, record and the rest as true when it is signed (its own check
        // held at load). One an earlier version saved has no check: what Start and RecordDuel fixed is recomputed from today's vaults,
        // rules and pay table, which every version that saved such a sitting agrees with. A change to a level: line, the pay, the offset,
        // window or gus-floor rules or the pairing would make those differ: let them through when you make one (--capsule-test loads
        // sittings saved by those versions and fails if not).

        /// <summary>
        /// Whether a loaded sitting is one its vault could have dealt. While the vault is the one it was paid from (the same stamp, its pool
        /// usable), the packs are the pool's. For one that isn't signed, also: a deposit no larger than a lower tape's was paid for that
        /// lower tape (one between the two is kept: an update may raise a tape's deposit); the par is the pool's; and, with every pool of
        /// the vault usable, Gus's deck and each seat met are the ones the rules pick again. A re-rated vault, or a box or pool that is
        /// gone, can't be compared and passes.
        /// </summary>
        private static bool FitsData(CapsuleRun a, Capsules data)
        {
            if (!a.Signed && a.Level > 0 && a.Deposit > 0 && a.Deposit < Deposit(data, a.Level) && a.Deposit <= Deposit(data, a.Level - 1)) return false;
            var vault = data.Box(a.Box)?.Vault;
            if (vault == null || StampOf(vault) != a.Stamp) return true;
            var mine = vault.Pools.FirstOrDefault(x => x.Index == a.Pool);
            if (mine == null || !mine.Rated || mine.Disabled) return true;
            // (A card renumbered since is renumbered in the save as it loads, and perhaps not yet in the vault.)
            if (!mine.Packs.SelectMany(k => k.Pulls).Select(x => CardRenumbers.Current.Map(x.Code)).SequenceEqual(a.Packs.SelectMany(k => k.Pulls).Select(x => x.Code))) return false;
            if (a.Signed) return true;
            if (Math.Abs(mine.Elo - a.Par) > 1e-6) return false;
            if (vault.Pools.Any(x => !x.Rated || x.Disabled)) return true;   // (a pool that left since would change the picks)
            if (a.GusPool != (data.Level(a.Level)?.Gus == true ? GusPick(vault, a, data) : null)) return false;
            var again = new CapsuleRun { Box = a.Box, Pool = a.Pool, Level = a.Level, Par = a.Par, GusPool = a.GusPool, Seed = a.Seed, MetAtStart = a.MetAtStart };
            for (int i = 0; i < a.Results.Length; i++)
            {
                again.Round = i + 1;
                if (SeatPool(again, data).pool?.Index != a.SeatsMet[i]) return false;
                again.SeatsMet.Add(a.SeatsMet[i]);
                again.Results += a.Results[i];
            }
            return true;
        }

        /// <summary>
        /// All the DP sittings have moved on this save, by the ledger, either way: seats and deposits paid, round pay, finishes with their
        /// prizes, and deposits back. Added up, never netted, so it only grows: each of them changes it for good.
        /// </summary>
        private static int LedgerSum(Profile p) => (int)Math.Clamp((long)p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry)
            + p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) + p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound)
            + p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) + p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack), 0L, int.MaxValue);

        /// <summary>
        /// Whether a loaded sitting is this profile's, as it stands. Its seed is the one its box and pool give on this save, by the formula of
        /// the build that began it: a signed sitting with its check deleted doesn't pass for an older one. A signed one also has the
        /// ledger's capsule lines as it left them, so lines copied earlier and pasted back after a round, a finish or a deposit was paid, or
        /// copied into the save as it was before this sitting (or a later one) was paid for, are seen. For one that isn't signed: a paid seat's price was spent, its deposit is still out (spent and not returned), and with a deposit held its rounds'
        /// pay was earned; with none, it is from before JAK-153, so on a save that has never paid a deposit. Those are lifetime totals, so
        /// earlier sittings can cover for an edit there.
        /// </summary>
        private static bool FitsProfile(Profile p, CapsuleRun a, Capsules data)
        {
            if (a.Seed != (a.Signed ? SeedOf(p, a.Box, a.Pool) : UnsignedSeedOf(p, a.Box, a.Pool))) return false;
            if (a.Signed) return LedgerSum(p) == a.PaidThen;
            if (a.Free) return true;
            int paid = p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit);
            if (p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) < Entry(data, a.Level)) return false;
            if (a.Deposit <= 0) return paid == 0 || Deposit(data, a.Level) == 0;
            return (long)paid - p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) >= a.Deposit
                && p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) >= RoundsCapped(data, a.Level, a.Results);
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
            foreach (var c in run.Results)   // (a C is a loss here as an L is)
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
        /// Records the live duel (0 you, 1 them, 2 draw) and how it ended: the only place a capsule result lands, once. With no live
        /// duel, or a token that isn't this round's, it returns Recorded false and changes nothing. A draw bumps Replays and keeps the
        /// seat, and pays nothing; a win or a loss adds the seat to SeatsMet and the letter to Results: W, L for a loss played out
        /// (<see cref="IsPlayedEnd"/>), C for one conceded or left. A W or an L on a paid seat pays its table pay as it lands
        /// (<see cref="Ledger.CapsuleRound"/>, the one Earn here); a C pays nothing. The last round finishes the capsule.
        /// </summary>
        public static CapsuleDuelResult RecordDuel(Profile p, Capsules data, int winner, DuelEnd end)
        {
            var s = p.Capsule;
            var res = new CapsuleDuelResult();
            var a = Run(p, data);
            if (a == null || s.Live == null || s.Live != LiveToken(a) || a.Phase != CapsulePhase.Duel) return res;
            res.Free = a.Free;
            var (seatPool, _) = SeatPool(a, data);
            if (seatPool == null) return res;   // no pool can sit: nothing lands (SettleLive or Forfeit clear the token)
            res.Recorded = true;
            s.Live = null;
            a.Phase = CapsulePhase.Seat;
            if (winner == 2)
            {
                a.Replays++;
                res.Draw = true;
                res.Played = IsPlayedEnd(end);
            }
            else
            {
                if (!a.SeatsMet.Contains(seatPool.Index)) a.SeatsMet.Add(seatPool.Index);
                res.Won = winner == 0;
                char letter = res.Won ? 'W' : IsPlayedEnd(end) ? 'L' : 'C';
                res.Played = letter != 'C';
                int landed = a.Free ? 0 : RoundsCapped(data, a.Level, a.Results + letter) - RoundsCapped(data, a.Level, a.Results);
                a.Results += letter;
                a.Round++;
                a.Replays = 0;
                if (landed > 0) { res.RoundPay = landed; p.Earn(Ledger.CapsuleRound, landed); a.PaidThen = LedgerSum(p); }
                if (a.Results.Length >= data.Rules.Rounds) Finish(p, data, a, res);
            }
            res.Round = a.Round; res.Wins = a.Wins; res.Losses = a.Losses;
            return res;
        }

        /// <summary>
        /// Round 5 done: the pay (the finish bonus's share and the prizes under <see cref="Ledger.CapsuleFinish"/>, then the deposit's
        /// return under <see cref="Ledger.CapsuleDepositBack"/>: the two Earns here; on the free seat the whole table less the level-0
        /// seat, no deposit), the Log, the next level on Wins >= OpenAt at the level just played, the box's pin for that level on a
        /// 5-0, the pool retired (its slot refilled from the lap), the seats met merged into the box's history, Finished++, Active cleared.
        /// </summary>
        private static void Finish(Profile p, Capsules data, CapsuleRun a, CapsuleDuelResult res)
        {
            var s = p.Capsule;
            var (bonus, prizes) = FinishTable(data, a.Level, a.Results);
            if (a.Free)
            {
                // The free seat: nothing landed as the rounds went; now the table less the seat it didn't charge, the seat taken from
                // the round pay and the bonus first, then from the prizes.
                int seat = Entry(data, 0), before = RoundsCapped(data, a.Level, a.Results) + bonus;
                res.FinishPay = Math.Max(0, before - seat);
                res.PrizePay = Math.Max(0, prizes - Math.Max(0, seat - before));
            }
            else { res.FinishPay = bonus; res.PrizePay = prizes; }
            res.DepositBack = Math.Max(0, a.Deposit);
            if (res.FinishPay + res.PrizePay > 0) p.Earn(Ledger.CapsuleFinish, res.FinishPay + res.PrizePay);
            if (res.DepositBack > 0) p.Earn(Ledger.CapsuleDepositBack, res.DepositBack);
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
        /// A duel still live is a loss (a crash can't be told from a quit), recorded through <see cref="RecordDuel"/> as
        /// <see cref="DuelEnd.Left"/> (a C: no loss pay, but round 5 settled this way still pays the finish, the prizes and the deposit);
        /// null when none is (a stale token is cleared and records nothing). A second call finds nothing. At load, and before anything
        /// else starts.
        /// </summary>
        public static CapsuleDuelResult? SettleLive(Profile p, Capsules data)
        {
            var s = p.Capsule;
            if (s.Live == null) return null;
            var a = Run(p, data);
            if (a == null || s.Live != LiveToken(a) || a.Phase != CapsulePhase.Duel || SeatPool(a, data).pool == null)
            {
                s.Live = null;
                if (a != null && a.Phase == CapsulePhase.Duel) a.Phase = CapsulePhase.Seat;
                return null;
            }
            return RecordDuel(p, data, 1, DuelEnd.Left);
        }

        /// <summary>
        /// Leaves the capsule: no refund, no Log, no level, the same capsule stays on the shelf; the seats already met join the box's
        /// met-history (so a re-paid sitting re-seats). The round pay already landed is kept; the seat and the deposit are lost, and no
        /// finish bonus or prize is paid (JAK-153 R5). A duel still live is settled first through <see cref="SettleLive"/> (a C, its seat
        /// met) and that result returned, for the caller to count as left; null when none was live. (Settling round 5 finishes the
        /// capsule: the Log is then written, and the finish paid, as for any finished capsule.)
        /// <para>One exception (JAK-153 review): a paid sitting that <see cref="CannotSeat"/> (an update or a mod left its box with no
        /// pool to seat) has no way to finish, so leaving it returns the deposit under <see cref="Ledger.CapsuleDepositBack"/>. The seat
        /// is still kept. <see cref="StrandedDeposit"/> says beforehand what that returns.</para>
        /// </summary>
        public static CapsuleDuelResult? Forfeit(Profile p, Capsules data)
        {
            var s = p.Capsule;
            var settled = s.Live != null ? SettleLive(p, data) : null;
            if (Run(p, data) is CapsuleRun a)
            {
                int back = StrandedDeposit(s, data);
                if (back > 0) p.Earn(Ledger.CapsuleDepositBack, back);
                var b = s.BoxState(a.Box);
                foreach (var met in a.SeatsMet) if (met >= 0) b.Met[met] = a.Counter;
            }
            s.Active = null;
            s.Live = null;
            return settled;
        }

        /// <summary>
        /// The sitting in progress has no seat it could ever fill (JAK-153 review): its box is gone, or no usable pool is left to sit
        /// at the next round. Only <see cref="Forfeit"/> ends it; for a paid sitting that returns the deposit.
        /// </summary>
        public static bool CannotSeat(CapsuleState s, Capsules data) =>
            s.Active is CapsuleRun a && a.Results.Length < data.Rules.Rounds && (data.Box(a.Box) == null || SeatPool(a, data).pool == null);

        /// <summary>The deposit <see cref="Forfeit"/> would return now: the held deposit of a paid sitting that <see cref="CannotSeat"/>
        /// (cut to its tape's current deposit, as the rules read it); else 0.</summary>
        public static int StrandedDeposit(CapsuleState s, Capsules data) =>
            s.Active is CapsuleRun a && !a.Free && a.Deposit > 0 && CannotSeat(s, data) ? Math.Min(a.Deposit, Deposit(data, a.Level)) : 0;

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
