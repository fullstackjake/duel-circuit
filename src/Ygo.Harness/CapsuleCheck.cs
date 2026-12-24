using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-check [--seeds 10000]` (JAK-54 T4; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5): no duels. Over the real
/// campaign/capsules.txt: no Problems, and every `ships yes` box loads and is Playable (a warning when its rated: line names
/// another core or CardScripts commit than this checkout). Over a fixture vault (<see cref="CapsuleFixtures.VaultText"/>, the
/// box line switched to `ships yes` in memory): the same salt gives the same shelf and seats over --seeds salts; reading a
/// shelf never changes it; paying, forfeiting, saving and loading never change a shelf; a second payment of a forfeited capsule
/// shows the same pile; a lap never repeats a pool. The last line states the result; exit 0 on pass, 1 on a failed row.
/// </summary>
public static class CapsuleCheck
{
    /// <summary>
    /// JAK-153's pay table as CAPSULE-PAY-PROPOSAL R2 states it, tape by tape: seat, deposit, win, loss, finish, prize4, prize5.
    /// The guards pin the parsed capsules.txt against it, and <see cref="Table"/> computes each record's pay from the parsed
    /// levels by the R2 rules, apart from CapsulePlay (a harness reading, so a mutant of the game's pay can't hide in it).
    /// </summary>
    public static readonly int[][] R2 =
    {
        new[] { 700, 750, 600, 50, 400, 900, 2000 },
        new[] { 900, 1250, 650, 50, 550, 1700, 3000 },
        new[] { 1100, 2250, 700, 75, 650, 3000, 4500 },
        new[] { 1300, 3000, 750, 75, 800, 4500, 6000 },
        new[] { 1500, 3500, 800, 100, 900, 6500, 6700 },
    };
    /// <summary>R2's pay-max: no sitting pays more.</summary>
    public const int R2PayMax = 18100;
    /// <summary>The free seat's line by R2: Tape 0's seat plus its deposit (700 + 750). Below it the free seat; at it Tape 0 is paid.</summary>
    public const int R2FreeBelow = 700 + 750;

    /// <summary>What one record pays by the R2 rules (harness side): the round pay landed, and at a finish the finish bonus's share and the prizes.</summary>
    public readonly struct Pay
    {
        public readonly int Round, Bonus, Prizes;
        public Pay(int round, int bonus, int prizes) { Round = round; Bonus = bonus; Prizes = prizes; }
        public int Total => Round + Bonus + Prizes;
    }

    /// <summary>
    /// The R2 pay of <paramref name="results"/> (W, L played, C conceded or left) at <paramref name="level"/>: each W its win pay,
    /// each L its loss pay, a C nothing; when the record is whole (Rounds letters) the finish bonus × (W + L) / Rounds, prize4 at
    /// Rounds - 1 wins or more and prize5 on top at Rounds; the whole never above pay-max (the round pay first, then the bonus, then
    /// the prizes). The free seat: no round pay as it goes, and at the finish the whole less the level-0 seat (never below 0), the
    /// seat taken from the round pay and the bonus first.
    /// </summary>
    public static Pay Table(Capsules data, int level, string results, bool free = false)
    {
        var l = data.Level(level);
        if (l == null) return new Pay(0, 0, 0);
        int rounds = data.Rules.Rounds, cap = data.Rules.PayMax;
        int round = results.Sum(c => c == 'W' ? l.WinPay : c == 'L' ? l.LossPay : 0);
        round = Math.Min(cap, round);
        int bonus = 0, prizes = 0;
        if (results.Length >= rounds)
        {
            int wins = results.Count(c => c == 'W'), played = results.Count(c => c == 'W' || c == 'L');
            bonus = Math.Min(cap - round, l.FinishBonus * played / rounds);
            prizes = Math.Min(cap - round - bonus, (wins >= rounds - 1 ? l.Prize4 : 0) + (wins >= rounds ? l.Prize5 : 0));
        }
        if (!free) return new Pay(round, bonus, prizes);
        if (results.Length < rounds) return new Pay(0, 0, 0);
        int seat = data.Rules.Entry, rb = round + bonus;
        return new Pay(0, Math.Max(0, rb - seat), Math.Max(0, prizes - Math.Max(0, seat - rb)));
    }

    /// <summary>The fixture box: c2002's mix from capsules.txt, 48 pools, seed 1 (cached per process).</summary>
    public const string FixtureBox = "c2002";
    private static readonly Dictionary<string, string> VaultCache = new Dictionary<string, string>();

    /// <summary>The fixture vault's text for <see cref="FixtureBox"/> (built once a process).</summary>
    public static string FixtureVaultText(ICardDataProvider cards, PackCatalog catalog, string capsulesText, int pools = 48, int seed = 1)
    {
        var key = $"{FixtureBox}/{pools}/{seed}";
        lock (VaultCache)
        {
            if (VaultCache.TryGetValue(key, out var text)) return text;
            var box = CapsuleVault.Boxes(capsulesText).First(b => b.id == FixtureBox);
            text = CapsuleFixtures.VaultText(cards, catalog, FixtureBox, box.mix, pools, seed);
            VaultCache[key] = text;
            return text;
        }
    }

    /// <summary>
    /// campaign/capsules.txt parsed with <see cref="FixtureBox"/> switched to `ships yes` in memory and given the fixture vault; every
    /// other box keeps `ships no` and has no vault. Nothing is written.
    /// </summary>
    public static Capsules FixtureData(ICardDataProvider cards, PackCatalog catalog, string root, IEnumerable<Personality> roster, int pools = 48, int seed = 1)
    {
        var text = File.ReadAllText(Path.Combine(root, "campaign", Capsules.FileName));
        var vault = FixtureVaultText(cards, catalog, text, pools, seed);
        return Capsules.Parse(OnlyShips(text, FixtureBox), roster, id => id == FixtureBox ? vault : null, c => cards.Get(c) != null);
    }

    /// <summary>
    /// capsules.txt's text with <paramref name="box"/> set to `ships yes` and every other box line to `ships no`, so a fixture
    /// never depends on which real boxes ship (T6, 2026-12-14).
    /// </summary>
    public static string OnlyShips(string capsulesText, string box) => string.Join("\n", capsulesText.Split('\n').Select(l =>
        !l.StartsWith("box: ", StringComparison.Ordinal) ? l
        : l.StartsWith("box: " + box + " ", StringComparison.Ordinal) ? l.Replace("| ships no", "| ships yes")
        : l.Replace("| ships yes", "| ships no")));

    /// <summary>Whether campaign/capsule-vault/&lt;box&gt;.txt exists, loads with no problems and is rated (it has elo lines).</summary>
    public static bool HasShippedVault(string root, string box, Func<uint, bool>? cardExists = null)
    {
        var path = Path.Combine(root, "campaign", Capsules.VaultFolder, box + ".txt");
        if (!File.Exists(path)) return false;
        var v = CapsuleVault.Load(path, cardExists);
        return v.Problems.Count == 0 && v.RatedStamp.Length > 0 && v.Pools.Any(p => p.Rated);
    }

    /// <summary>A save with the Library open, the given salt and DP (topped up through <see cref="Ledger.Debug"/>).</summary>
    public static Profile NewSave(uint salt, int dp = 20000)
    {
        var p = new Profile { LibraryOpen = true };
        p.Collection.Salt = salt;
        if (dp > p.Dp) p.Earn(Ledger.Debug, dp - p.Dp);
        return p;
    }

    /// <summary>Saves to a temporary file and loads it back.</summary>
    public static Profile Reload(Profile p, string scratch)
    {
        Directory.CreateDirectory(scratch);
        var path = Path.Combine(scratch, $"capsule-{Guid.NewGuid():N}.txt");
        p.Save(path, backup: false);
        var back = Profile.Load(path)!;
        File.Delete(path);
        return back;
    }

    /// <summary>The save's text as written now.</summary>
    public static string SaveText(Profile p, string scratch)
    {
        Directory.CreateDirectory(scratch);
        var path = Path.Combine(scratch, $"capsule-{Guid.NewGuid():N}.txt");
        p.Save(path, backup: false);
        var text = File.ReadAllText(path);
        File.Delete(path);
        return text;
    }

    /// <summary>Opens every pack, saves the pool's own sealed build as your deck (no AutoBuild call: fast) and goes to the seat.</summary>
    public static void QuickDeck(Profile p, Capsules data)
    {
        var a = p.Capsule.Active!;
        while (a.Phase == CapsulePhase.Open) CapsulePlay.RevealPack(p.Capsule);
        var deck = data.Box(a.Box)!.Vault.Pools.First(x => x.Index == a.Pool).Deck.Clone();
        deck.Main.Sort(); deck.Extra.Sort();
        a.Deck = deck;
        CapsulePlay.ToSeat(p.Capsule);
    }

    /// <summary>One round played with <paramref name="winner"/> and its end (played out by default): BeginDuel then RecordDuel.</summary>
    public static CapsuleDuelResult Play(Profile p, Capsules data, int winner, DuelEnd end = DuelEnd.Natural)
    {
        CapsulePlay.BeginDuel(p.Capsule, data);
        return CapsulePlay.RecordDuel(p, data, winner, end);
    }

    /// <summary>
    /// Finishes <paramref name="finishes"/> capsules on <paramref name="p"/> (the first on the shelf each time, a seeded record), with the data
    /// <paramref name="dataAt"/> gives for the c-th finish (a vault can change between finishes). Counts the pools drawn twice within one lap.
    /// </summary>
    public static (int finishes, int repeats, int laps) DriveLaps(Profile p, Func<int, Capsules> dataAt, int finishes)
    {
        var first = dataAt(0);
        CapsulePlay.Shelf(p, first, FixtureBox, 0);
        var bs = p.Capsule.Boxes[FixtureBox];
        var drawn = new Dictionary<int, HashSet<int>> { [bs.Lap] = new HashSet<int>(bs.Shelf) };
        int done = 0, repeats = 0;
        for (int c = 0; c < finishes; c++)
        {
            var data = dataAt(c);
            CapsulePlay.Shelf(p, data, FixtureBox, 0);
            var before = bs.Shelf.ToList();
            if (before.Count == 0 || CapsulePlay.Start(p, data, FixtureBox, before[c % before.Count], 0) == null) break;
            QuickDeck(p, data);
            for (int r = 0; r < data.Rules.Rounds; r++) Play(p, data, (int)(Hash.Mix((uint)c, (uint)r, 0x1A95u) & 1));
            done++;
            foreach (var n in bs.Shelf.Except(before))
            {
                if (!drawn.TryGetValue(bs.Lap, out var set)) drawn[bs.Lap] = set = new HashSet<int>();
                if (!set.Add(n)) repeats++;
            }
        }
        return (done, repeats, bs.Lap);
    }

    private static string Pile(CapsuleRun a) => string.Join(";", a.Packs.Select(k => k.Set + ":" + string.Join(",", k.Pulls.Select(x => $"{x.Code}@{x.Rarity}"))));
    private static string Shelf(Profile p, string box) => p.Capsule.Boxes.TryGetValue(box, out var b) ? string.Join(",", b.Shelf) : "";

    public static int Run(string root, string[] args)
    {
        int seeds = 10000;
        for (int i = 0; args != null && i < args.Length; i++)
            if (args[i] == "--seeds" && i + 1 < args.Length && int.TryParse(args[++i], out var n) && n > 0) seeds = n;
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, cards);
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var scratch = Path.Combine(Path.GetTempPath(), $"ygo-capsule-check-{Guid.NewGuid():N}");

        // ---- The real data ----------------------------------------------------------------------------------------
        Console.WriteLine("\nThe real campaign/capsules.txt:");
        var real = Capsules.Load(Path.Combine(root, "campaign"), roster, c => cards.Get(c) != null);
        Check($"capsules.txt loads with no Problems ({real.Boxes.Count} boxes, {real.Levels.Count} levels, {real.Seats.Count} seats, host {real.Host})"
              + (real.Problems.Count > 0 ? ": " + string.Join("; ", real.Problems) : ""), real.Problems.Count == 0 && real.Boxes.Count > 0 && real.Levels.Count > 0);
        var shipping = real.Boxes.Where(b => b.Ships).ToList();
        if (shipping.Count == 0) Console.WriteLine("  (no box ships yes today: none to load; the mode stays shut until stage T6 measures a box)");
        string core = CapsuleRate.CoreVersion(), scripts = CapsuleRate.ScriptsCommit(root);
        foreach (var b in shipping)
        {
            Check($"box {b.Id} ships yes: its vault loads and is Playable ({b.Vault.Pools.Count} pools, {CapsulePlay.Usable(b.Vault).Count} usable, rated: {b.Vault.RatedStamp})",
                b.Vault.Playable && b.Vault.Box == b.Id);
            var words = b.Vault.RatedStamp.Split(' ');
            string Word(string after) { int i = Array.IndexOf(words, after); return i >= 0 && i + 1 < words.Length ? words[i + 1] : "-"; }
            if (Word("core") != core) Console.WriteLine($"  warning: box {b.Id} was rated on core {Word("core")}, this checkout's core is {core}");
            if (Word("scripts") != scripts) Console.WriteLine($"  warning: box {b.Id} was rated on CardScripts {Word("scripts")}, this checkout's is {scripts}");
        }
        Check($"every box that ships yes loads and is Playable ({shipping.Count} ship: {(shipping.Count == 0 ? "none" : string.Join(", ", shipping.Select(b => b.Id)))})",
            shipping.All(b => b.Vault.Playable));

        // ---- The fixture vault --------------------------------------------------------------------------------------
        Console.WriteLine($"\nA fixture vault ({FixtureBox}, CapsuleFixtures.VaultText, shipped in memory), {seeds:N0} salts:");
        var data = FixtureData(cards, catalog, root, roster);
        var box = data.Box(FixtureBox)!;
        var usable = CapsulePlay.Usable(box.Vault).Select(x => x.Index).OrderBy(x => x).ToList();
        Check($"the fixture box opens ({usable.Count} usable pools, Playable {box.Vault.Playable}; fixture Problems: {data.Problems.Count})",
            data.Problems.Count == 0 && box.Vault.Playable && data.IsOpen(NewSave(1)));

        int sameShelf = 0, readStable = 0, sameSeats = 0, payStable = 0, forfeitStable = 0, repaySame = 0, saveStable = 0, saves = 0, lapsPerm = 0;
        var firstBad = new List<string>();
        void Bad(string what) { if (firstBad.Count < 5) firstBad.Add(what); }
        for (int i = 0; i < seeds; i++)
        {
            uint salt = Hash.Mix(0xC4EC4u, (uint)i);
            var p1 = NewSave(salt); var p2 = NewSave(salt);
            var s1 = CapsulePlay.Shelf(p1, data, FixtureBox, 0).Select(l => l.Pool).ToList();
            var s1b = CapsulePlay.Shelf(p1, data, FixtureBox, 0).Select(l => l.Pool).ToList();
            var s2 = CapsulePlay.Shelf(p2, data, FixtureBox, 0).Select(l => l.Pool).ToList();
            if (s1.SequenceEqual(s2) && s1.Count == data.Rules.Shelf) sameShelf++; else Bad($"salt {salt:x8}: shelves {string.Join(",", s1)} / {string.Join(",", s2)}");
            if (s1.SequenceEqual(s1b)) readStable++; else Bad($"salt {salt:x8}: a second read changed the shelf");
            var perm = CapsulePlay.LapOrder(salt, box.Vault, FixtureBox, i % 3);
            if (perm.OrderBy(x => x).SequenceEqual(usable)) lapsPerm++; else Bad($"salt {salt:x8}: lap {i % 3} isn't a permutation of the usable pools");

            // Pay, then the five seats with a seeded record, on two saves of the same salt.
            int pool = s1[i % s1.Count];
            string before = Shelf(p1, FixtureBox);
            var a1 = CapsulePlay.Start(p1, data, FixtureBox, pool, 0); var a2 = CapsulePlay.Start(p2, data, FixtureBox, pool, 0);
            if (a1 != null && Shelf(p1, FixtureBox) == before) payStable++; else Bad($"salt {salt:x8}: paying changed the shelf");
            string pile1 = a1 == null ? "" : Pile(a1);
            var seats1 = new List<string>(); var seats2 = new List<string>();
            if (a1 != null && a2 != null)
            {
                QuickDeck(p1, data); QuickDeck(p2, data);
                for (int r = 0; r < 3; r++)
                {
                    int w = (int)(Hash.Mix(salt, (uint)r) % 3);
                    var n1 = CapsulePlay.Next(p1.Capsule, data, roster); var n2 = CapsulePlay.Next(p2.Capsule, data, roster);
                    seats1.Add($"{n1.Pool}:{n1.Opponent.Id}"); seats2.Add($"{n2.Pool}:{n2.Opponent.Id}");
                    Play(p1, data, w); Play(p2, data, w);
                }
            }
            if (seats1.Count == 3 && seats1.SequenceEqual(seats2)) sameSeats++; else Bad($"salt {salt:x8}: seats {string.Join(" ", seats1)} / {string.Join(" ", seats2)}");
            if (i % 50 == 0)
            {
                saves++;
                var back = Reload(p1, scratch);
                bool same = Shelf(back, FixtureBox) == before && back.Capsule.Active != null && Pile(back.Capsule.Active) == pile1
                            && CapsulePlay.Next(back.Capsule, data, roster).Pool == CapsulePlay.Next(p1.Capsule, data, roster).Pool;
                if (same) saveStable++; else Bad($"salt {salt:x8}: save and load changed the shelf, the pile or the next seat");
                p1 = back;
            }
            CapsulePlay.Forfeit(p1, data);
            if (Shelf(p1, FixtureBox) == before && CapsulePlay.Shelf(p1, data, FixtureBox, 0).Select(l => l.Pool).SequenceEqual(s1)) forfeitStable++;
            else Bad($"salt {salt:x8}: forfeiting changed the shelf");
            var again = CapsulePlay.Start(p1, data, FixtureBox, pool, 0);
            if (again != null && Pile(again) == pile1 && Shelf(p1, FixtureBox) == before) repaySame++; else Bad($"salt {salt:x8}: a second payment showed another pile");
        }
        Check($"the same salt gives the same shelf of {data.Rules.Shelf} on two saves ({sameShelf:N0} of {seeds:N0})", sameShelf == seeds);
        Check($"reading a shelf twice shows the same capsules ({readStable:N0} of {seeds:N0})", readStable == seeds);
        Check($"every lap is a permutation of the box's {usable.Count} usable pools, so a lap never repeats one ({lapsPerm:N0} of {seeds:N0})", lapsPerm == seeds);
        Check($"the same salt and record give the same seats, pool and character, rounds 1-3 ({sameSeats:N0} of {seeds:N0})", sameSeats == seeds);
        Check($"paying never changes the shelf ({payStable:N0} of {seeds:N0})", payStable == seeds);
        Check($"saving and loading mid-capsule changes neither the shelf, the pile nor the next seat ({saveStable} of {saves} saves)", saveStable == saves && saves > 0);
        Check($"forfeiting leaves the shelf as it was ({forfeitStable:N0} of {seeds:N0})", forfeitStable == seeds);
        Check($"a second payment of a forfeited capsule shows the same pile and shelf ({repaySame:N0} of {seeds:N0})", repaySame == seeds);

        // Laps through finished capsules: only finishing retires a pool; no pool is drawn twice in one lap.
        int lapSaves = Math.Max(3, Math.Min(40, seeds / 250)), lapRepeats = 0, finishes = 0, retiredOk = 0, lapsDone = 0;
        for (int i = 0; i < lapSaves; i++)
        {
            var p = NewSave(Hash.Mix(0x1A95u, (uint)i), dp: 2_000_000);
            CapsulePlay.Shelf(p, data, FixtureBox, 0);
            var bs = p.Capsule.Boxes[FixtureBox];
            var drawn = new Dictionary<int, HashSet<int>> { [0] = new HashSet<int>(bs.Shelf) };
            for (int c = 0; c < usable.Count * 2 + 5; c++)
            {
                var shelfBefore = bs.Shelf.ToList();
                int pool = shelfBefore[c % shelfBefore.Count];
                if (CapsulePlay.Start(p, data, FixtureBox, pool, 0) == null) break;
                QuickDeck(p, data);
                for (int r = 0; r < data.Rules.Rounds; r++) Play(p, data, (int)(Hash.Mix((uint)i, (uint)c, (uint)r) & 1));
                finishes++;
                var added = bs.Shelf.Except(shelfBefore).ToList();
                bool retired = !bs.Shelf.Contains(pool) && added.Count == 1 && bs.Shelf.Count == shelfBefore.Count && bs.Shelf.IndexOf(added[0]) == shelfBefore.IndexOf(pool);
                if (retired) retiredOk++; else Bad($"lap save {i}: finishing pool {pool} gave shelf {string.Join(",", bs.Shelf)} from {string.Join(",", shelfBefore)}");
                foreach (var n in added)
                {
                    if (!drawn.TryGetValue(bs.Lap, out var set)) drawn[bs.Lap] = set = new HashSet<int>();
                    if (!set.Add(n)) { lapRepeats++; Bad($"lap save {i}: pool {n} drawn twice in lap {bs.Lap}"); }
                }
            }
            lapsDone += bs.Lap;
        }
        Check($"{finishes} finished capsules over {lapSaves} saves ({lapsDone} laps turned): each retired exactly its own pool and refilled that slot ({retiredOk} of {finishes})",
            retiredOk == finishes && finishes > 0 && lapsDone > 0);
        Check($"no pool is drawn twice within a lap ({lapRepeats} repeats)", lapRepeats == 0);
        // A vault re-rated mid-lap: an undrawn pool loses its elo line, or one comes back; the lap still never repeats a pool.
        var vaultLines = FixtureVaultText(cards, catalog, File.ReadAllText(Path.Combine(root, "campaign", Capsules.FileName))).Split('\n');
        var shipped = OnlyShips(File.ReadAllText(Path.Combine(root, "campaign", Capsules.FileName)), FixtureBox).Split('\n');
        int rerateRepeats = 0, rerateFinishes = 0, rerateSaves = Math.Max(4, Math.Min(20, seeds / 500));
        for (int i = 0; i < rerateSaves; i++)
        {
            uint salt = Hash.Mix(0x4E4Au, (uint)i);
            int victim = CapsulePlay.LapOrder(salt, box.Vault, FixtureBox, 0)[20 + i % 20];
            var without = Capsules.Parse(string.Join("\n", shipped), roster, id => id == FixtureBox ? string.Join("\n", vaultLines.Where(l => !l.StartsWith($"elo {victim}:"))) : null);
            bool loses = i % 2 == 0;
            var res = DriveLaps(NewSave(salt, dp: 1_000_000), c => (c < 10) == loses ? data : without, 110);
            rerateRepeats += res.repeats; rerateFinishes += res.finishes;
        }
        Check($"a vault re-rated mid-lap (a pool loses its elo line, or gets it back, after 10 finishes) never repeats a pool within a lap ({rerateFinishes} finishes over {rerateSaves} saves, {rerateRepeats} repeats)",
            rerateRepeats == 0 && rerateFinishes == rerateSaves * 110);
        if (firstBad.Count > 0) Console.WriteLine("    first problems: " + string.Join(" | ", firstBad));

        try { if (Directory.Exists(scratch)) Directory.Delete(scratch, recursive: true); } catch { }
        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:F1} s)");
        Console.WriteLine(failures == 0 ? $"\nCapsule check: all {passed} checks passed." : $"\nCapsule check: {passed} passed, {failures} failed.");
        return failures == 0 ? 0 : 1;
    }
}
