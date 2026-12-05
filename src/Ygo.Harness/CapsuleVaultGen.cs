using System.Globalization;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-vault <box> [--pools 48] [--seed N] [--date YYYY-MM-DD] [--vault <path>] [--write]`: Gus's Time Capsule's vault
/// generator (JAK-54 T2, docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5). Opens the box's packs with
/// <see cref="PackCatalog.Open"/> (one <see cref="Random"/> a pack, seeded from <see cref="Hash.Mix"/> over seed, box, attempt
/// and pack), builds each pile with <see cref="AutoDeck.BuildSealed"/>, rejects a pile that fails <see cref="AutoDeck.Gate"/>,
/// and stops at `--pools` passing pools. Prints one line a pool, the rejects, the mean Main-Deck Jaccard (multiset: the sum
/// of the smaller copy counts over the sum of the larger, CAPSULE-LEVEL "copies counted") over all pairs, and the box's line:
/// pass when rejects are at most 15% of attempts (<see cref="MaxRejectShare"/>) and the Jaccard at most 0.20. `--write` writes the vault (no elo lines, no
/// rated: line) to `--vault` or campaign/capsule-vault/&lt;box&gt;.txt, atomically (a temporary file, read back, then moved); a
/// flagged box only to a `--vault` path; a target with a rated: or elo line only with `--force` (else exit 2, untouched).
/// `--date` (default: today, local) is the only clock input.
/// <para>Study mode, the builder-gain study: `--piles <dir> [--builder sealed|plain|both]` reads piles (every *.txt in name
/// order, 12 lines `<SET> <id>@<Rarity> ...`) instead of opening packs; `plain` builds with <see cref="AutoDeck.Build"/>,
/// `both` gives pools 0..n-1 plain and n..2n-1 sealed, same piles in the same order. Nothing is rejected there (the gate is
/// printed) and `--pools` is ignored.</para>
/// Exit 0 pass, 1 flag (or too few pools within the attempt cap), 2 bad arguments.
/// </summary>
public static class CapsuleVaultGen
{
    /// <summary>The generator's own salt, so a generated vault is never the fixture's.</summary>
    private const uint Salt = 0x7A2C0DEu;

    /// <summary>The box passes when rejects are at most this share of attempts (15%: owner decision, 2026-12-05)...</summary>
    public const double MaxRejectShare = 0.15;
    /// <summary>...and the mean Main-Deck Jaccard is at most this.</summary>
    public const double MaxJaccard = 0.20;

    /// <summary>What a generation gives: the vault text and the numbers the box is judged on, and one line a pool.</summary>
    public sealed class Generated
    {
        public string Text = "";
        public bool Complete;              // asked pools reached (always true in piles mode)
        public int Pools, Attempts, Rejected;
        public double Jaccard;             // mean over all pairs (piles mode "both": the larger of each builder's half)
        public List<string> Lines = new List<string>();
        public string Builder = AutoDeck.SealedVersion;
    }

    /// <summary>Whether a box's rejects are within <see cref="MaxRejectShare"/> of its attempts (no attempts: within).</summary>
    public static bool RejectsPass(int rejected, int attempts) => attempts == 0 || (double)rejected / attempts <= MaxRejectShare;

    /// <summary>The attempts allowed for <paramref name="pools"/> pools before the generator gives up.</summary>
    public static int AttemptCap(int pools) => pools * 4 + 20;

    /// <summary>The default seed for a box: the digits of its id (c2002 -> 2002), else 1.</summary>
    public static int DefaultSeed(string box)
    {
        var digits = new string(box.Where(c => c >= '0' && c <= '9').ToArray());
        return digits.Length > 0 && digits.Length <= 9 && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : 1;
    }

    /// <summary>
    /// The pure generator: no clock, no file, no console. The same arguments give the same text. The text parses through
    /// <see cref="CapsuleVault.Parse"/> with no Problems.
    /// </summary>
    public static Generated Generate(ICardDataProvider cards, PackCatalog catalog, string box, string years,
        IReadOnlyList<(string set, int packs)> mix, int pools, int seed, string date)
    {
        var sets = mix.Select(m => (set: catalog.Find(m.set) ?? throw new ArgumentException($"set {m.set} is not in the pack catalog"), m.packs)).ToList();
        uint boxHash = Salt;
        foreach (var ch in box) boxHash = Hash.Mix(boxHash, ch);
        var vault = new CapsuleVault { Box = box, Years = years };
        vault.Mix.AddRange(mix.Select(m => (m.set, m.packs)));
        var g = new Generated();
        int cap = AttemptCap(pools), attempt = 0;
        for (; attempt < cap && vault.Pools.Count < pools; attempt++)
        {
            var pool = new VaultPool { Index = vault.Pools.Count };
            var pile = new Collection();
            int k = 0;
            foreach (var (set, packs) in sets)
                for (int n = 0; n < packs; n++, k++)
                {
                    var rng = new Random((int)(Hash.Mix(Hash.Mix((uint)seed, boxHash), (uint)attempt, (uint)k) & 0x7FFFFFFF));
                    var pack = new VaultPack { Set = set.Info.Code };
                    foreach (var pull in PackCatalog.Open(set, rng))
                    {
                        pack.Pulls.Add(new VaultPull { Code = pull.Code, Rarity = pull.Rarity });
                        pile.Add(pull.Code, pull.Rarity);
                    }
                    pool.Packs.Add(pack);
                }
            var deck = AutoDeck.BuildSealed(pile, cards, $"capsule:{box}:{pool.Index}").Deck;
            var gate = AutoDeck.Gate(pool.Cards.ToList(), deck, cards);
            if (!gate.Ok)
            {
                g.Rejected++;
                g.Lines.Add($"  reject  attempt {attempt,3}  {GateText(deck, gate)}  {string.Join(", ", gate.Fails)}");
                continue;
            }
            g.Lines.Add($"  pool {pool.Index,2}  attempt {attempt,3}  {GateText(deck, gate)}  ok");
            pool.Deck = deck;
            vault.Add(pool);
        }
        g.Attempts = attempt;
        g.Pools = vault.Pools.Count;
        g.Complete = vault.Pools.Count >= pools;
        g.Jaccard = MeanJaccard(vault.Pools.Select(p => p.Deck.Main).ToList());
        vault.Made = $"{date} seed {seed} builder {AutoDeck.SealedVersion} pools {vault.Pools.Count} rejected {g.Rejected}";
        g.Text = vault.Write();
        return g;
    }

    /// <summary>
    /// Study mode, pure: a vault from given piles (each the box's packs in mix order). <paramref name="builder"/> is "plain",
    /// "sealed" or "both". Nothing is rejected; the gate is in the lines.
    /// </summary>
    public static Generated FromPiles(ICardDataProvider cards, string box, string years, IReadOnlyList<(string set, int packs)> mix,
        IReadOnlyList<(string name, List<VaultPack> packs)> piles, string builder, int seed, string date)
    {
        var builders = builder switch
        {
            "plain" => new[] { false },
            "sealed" => new[] { true },
            "both" => new[] { false, true },
            _ => throw new ArgumentException($"unknown builder {builder} (plain, sealed or both)"),
        };
        var vault = new CapsuleVault { Box = box, Years = years };
        vault.Mix.AddRange(mix.Select(m => (m.set, m.packs)));
        var g = new Generated { Builder = builder == "plain" ? "plain" : builder == "sealed" ? AutoDeck.SealedVersion : "plain+" + AutoDeck.SealedVersion };
        int failing = 0;
        var jaccards = new List<double>();
        foreach (var sealedBuild in builders)
        {
            var mains = new List<List<uint>>();
            foreach (var (name, packs) in piles)
            {
                var pool = new VaultPool { Index = vault.Pools.Count };
                var pile = new Collection();
                foreach (var pack in packs)
                {
                    pool.Packs.Add(new VaultPack { Set = pack.Set, Pulls = pack.Pulls.Select(p => new VaultPull { Code = p.Code, Rarity = p.Rarity }).ToList() });
                    foreach (var pull in pack.Pulls) pile.Add(pull.Code, pull.Rarity);
                }
                var deckName = $"capsule:{box}:{pool.Index}";
                var deck = sealedBuild ? AutoDeck.BuildSealed(pile, cards, deckName).Deck : AutoDeck.Build(pile, Banlist.None, cards, name: deckName).Deck;
                var gate = AutoDeck.Gate(pool.Cards.ToList(), deck, cards);
                if (!gate.Ok) failing++;
                g.Lines.Add($"  pool {pool.Index,2}  {(sealedBuild ? "sealed" : "plain "),-6} {name,-20} {GateText(deck, gate)}  {(gate.Ok ? "ok" : "gate: " + string.Join(", ", gate.Fails))}");
                pool.Deck = deck;
                vault.Add(pool);
                mains.Add(deck.Main);
            }
            jaccards.Add(MeanJaccard(mains));
            if (builders.Length > 1) g.Lines.Add($"  {(sealedBuild ? "sealed" : "plain")} builds: mean Main-Deck Jaccard {jaccards[^1]:F3}");
        }
        g.Lines.Add($"  {failing} of {vault.Pools.Count} builds fail the gate (study mode: none rejected)");
        g.Pools = vault.Pools.Count;
        g.Attempts = piles.Count;
        g.Complete = true;
        g.Jaccard = jaccards.DefaultIfEmpty(0).Max();
        vault.Made = $"{date} seed {seed} builder {g.Builder} pools {vault.Pools.Count} rejected 0";
        g.Text = vault.Write();
        return g;
    }

    private static string GateText(Deck deck, SealedGate gate) =>
        $"main {gate.Main,2} extra {deck.Extra.Count,2} monsters {gate.Monsters,2} low {gate.LowMonsters,2} playable {gate.Playable,3}";

    /// <summary>The mean over all pairs of the multiset Jaccard of two Main Decks (copies counted); 0 under two decks.</summary>
    public static double MeanJaccard(IReadOnlyList<List<uint>> mains)
    {
        var counts = mains.Select(m => m.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count())).ToList();
        double sum = 0;
        int pairs = 0;
        for (int i = 0; i < counts.Count; i++)
            for (int j = i + 1; j < counts.Count; j++)
            {
                int min = 0, max = 0;
                foreach (var key in counts[i].Keys.Union(counts[j].Keys))
                {
                    int a = counts[i].TryGetValue(key, out var x) ? x : 0, b = counts[j].TryGetValue(key, out var y) ? y : 0;
                    min += Math.Min(a, b);
                    max += Math.Max(a, b);
                }
                sum += max == 0 ? 0 : (double)min / max;
                pairs++;
            }
        return pairs == 0 ? 0 : sum / pairs;
    }

    /// <summary>Reads a pile file: lines `<SET> <id>@<Rarity> ...`, blank lines skipped. Throws FormatException on a bad line.</summary>
    public static List<VaultPack> ReadPile(string text)
    {
        var packs = new List<VaultPack>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var pack = new VaultPack { Set = tokens[0] };
            if (tokens[0].Contains('@')) throw new FormatException($"no set code at the start of \"{Short(line)}\"");
            foreach (var t in tokens.Skip(1))
            {
                var at = t.Split('@');
                if (at.Length != 2 || !uint.TryParse(at[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                    || at[1].Length == 0 || !char.IsLetter(at[1][0]) || !Enum.TryParse<Rarity>(at[1], false, out var rarity) || !Enum.IsDefined(typeof(Rarity), rarity))
                    throw new FormatException($"can't read the pull \"{t}\"");
                pack.Pulls.Add(new VaultPull { Code = code, Rarity = rarity });
            }
            if (pack.Pulls.Count != PackCatalog.PackSize) throw new FormatException($"a {pack.Set} pack with {pack.Pulls.Count} pulls (needs {PackCatalog.PackSize})");
            packs.Add(pack);
        }
        return packs;
    }

    private static string Short(string s) => s.Length <= 50 ? s : s.Substring(0, 47) + "...";

    public static int Run(string root, string[] args)
    {
        // args[0] is --capsule-vault; the box follows it.
        if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal))
            return Usage("--capsule-vault needs a box id: --capsule-vault <box> [--pools 48] [--seed N] [--date YYYY-MM-DD] [--vault <path>] [--write [--force]] [--piles <dir> --builder sealed|plain|both]");
        var box = args[1];
        int pools = 48, seed = DefaultSeed(box);
        string? date = null, vaultPath = null, pilesDir = null, builder = null;
        bool write = false, force = false;
        for (int i = 2; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            try
            {
                switch (args[i])
                {
                    case "--pools":
                        if (!int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out pools) || pools < 2 || pools > 1000) return Usage($"--pools: a number 2-1000 (a box needs pairs), not {args[i]}");
                        break;
                    case "--seed":
                        if (!int.TryParse(Next(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed)) return Usage($"--seed: a whole number, not {args[i]}");
                        break;
                    case "--date":
                        date = Next();
                        if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return Usage($"--date: YYYY-MM-DD, not {date}");
                        break;
                    case "--vault": vaultPath = Next(); break;
                    case "--write": write = true; break;
                    case "--force": force = true; break;
                    case "--piles": pilesDir = Next(); break;
                    case "--builder":
                        builder = Next();
                        if (builder != "sealed" && builder != "plain" && builder != "both") return Usage($"--builder: sealed, plain or both, not {builder}");
                        break;
                    default: return Usage($"--capsule-vault: unknown argument {args[i]}");
                }
            }
            catch (ArgumentException e) { return Usage(e.Message); }
        }
        if (builder != null && pilesDir == null) return Usage("--builder goes with --piles <dir>");
        date ??= DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var capsulesPath = Path.Combine(root, "campaign", "capsules.txt");
        if (!File.Exists(capsulesPath)) return Usage($"no {capsulesPath}");
        var row = CapsuleVault.Boxes(File.ReadAllText(capsulesPath)).FirstOrDefault(b => b.id == box);
        if (row.id == null) return Usage($"unknown box {box} (campaign/capsules.txt has no box: line for it)");

        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, cards);
        var missing = row.mix.Where(m => catalog.Find(m.set) == null).Select(m => m.set).ToList();
        if (missing.Count > 0) return Usage($"box {box}: set {string.Join(", ", missing)} is not in the pack catalog");

        Generated g;
        if (pilesDir != null)
        {
            if (!Directory.Exists(pilesDir)) return Usage($"--piles: no folder {pilesDir}");
            var files = Directory.GetFiles(pilesDir, "*.txt").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
            if (files.Count == 0) return Usage($"--piles: no *.txt in {pilesDir}");
            var piles = new List<(string, List<VaultPack>)>();
            var want = row.mix.SelectMany(m => Enumerable.Repeat(m.set, m.packs)).ToList();
            foreach (var f in files)
            {
                List<VaultPack> packs;
                try { packs = ReadPile(File.ReadAllText(f)); }
                catch (FormatException e) { return Usage($"pile {Path.GetFileName(f)}: {e.Message}"); }
                if (!packs.Select(p => p.Set).SequenceEqual(want))
                    return Usage($"pile {Path.GetFileName(f)}: packs {string.Join(",", packs.Select(p => p.Set))} don't match box {box}'s mix {string.Join(",", row.mix.Select(m => $"{m.set}:{m.packs}"))}");
                var unknown = packs.SelectMany(p => p.Pulls).Select(p => p.Code).Distinct().Where(c => cards.Get(c) == null).ToList();
                if (unknown.Count > 0) return Usage($"pile {Path.GetFileName(f)}: unknown card id {string.Join(", ", unknown)}");
                piles.Add((Path.GetFileNameWithoutExtension(f), packs));
            }
            Console.WriteLine($"--capsule-vault {box}: {piles.Count} piles from {pilesDir}, builder {builder ?? "sealed"}");
            g = FromPiles(cards, box, row.years, row.mix, piles, builder ?? "sealed", seed, date);
        }
        else
        {
            Console.WriteLine($"--capsule-vault {box}: {pools} pools of {string.Join(",", row.mix.Select(m => $"{m.set}:{m.packs}"))}, seed {seed}, builder {AutoDeck.SealedVersion}");
            g = Generate(cards, catalog, box, row.years, row.mix, pools, seed, date);
        }
        foreach (var line in g.Lines) Console.WriteLine(line);
        if (!g.Complete)
        {
            Console.WriteLine($"gave up: only {g.Pools} of {pools} pools passed the gate in {g.Attempts} attempts");
            return 1;
        }

        double share = g.Attempts == 0 ? 0 : (double)g.Rejected / g.Attempts;
        Console.WriteLine($"rejects: {g.Rejected} of {g.Attempts} attempts ({100 * share:F1}%, limit {100 * MaxRejectShare:F0}%)");
        Console.WriteLine(g.Builder.Contains('+')
            ? $"mean Main-Deck Jaccard: {g.Jaccard:F3}, the larger of the two builders' (each over {g.Pools / 2 * (g.Pools / 2 - 1) / 2} pairs; limit {MaxJaccard:F2})"
            : $"mean Main-Deck Jaccard: {g.Jaccard:F3} over {g.Pools * (g.Pools - 1) / 2} pairs (limit {MaxJaccard:F2})");

        // Self-check before anything is written: the text must read back clean.
        var parsed = CapsuleVault.Parse(g.Text, c => cards.Get(c) != null);
        if (parsed.Problems.Count > 0 || parsed.Pools.Count != g.Pools)
        {
            Console.WriteLine($"the generated vault doesn't read back: {parsed.Problems.Count} problems, {parsed.Pools.Count} pools");
            foreach (var p in parsed.Problems.Take(10)) Console.WriteLine("  " + p);
            return 1;
        }

        var flags = new List<string>();
        if (!RejectsPass(g.Rejected, g.Attempts)) flags.Add($"rejects {100 * share:F1}%");
        if (g.Jaccard > MaxJaccard) flags.Add($"Jaccard {g.Jaccard:F3}");

        if (write)
        {
            var path = vaultPath ?? Path.Combine(root, "campaign", "capsule-vault", box + ".txt");
            if (flags.Count > 0 && vaultPath == null)
                Console.WriteLine($"not written: a flagged box is only written with --vault <path>, never to {path}");
            else
            {
                // A rated vault is never overwritten by accident: its elo lines took hours.
                if (File.Exists(path) && !force)
                {
                    var old = File.ReadAllText(path).Split('\n').Select(l => l.Trim());
                    if (old.Any(l => l.StartsWith("rated:", StringComparison.Ordinal) || l.StartsWith("elo ", StringComparison.Ordinal)))
                        return Usage($"{path} is a rated vault (it has a rated: or elo line); refusing to overwrite it without --force (the file is untouched)");
                }
                var dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                // Atomic: the text goes to a temporary file, is read back and checked, then moved over the target.
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, g.Text);
                var back = CapsuleVault.Parse(File.ReadAllText(tmp), c => cards.Get(c) != null);
                if (back.Problems.Count > 0 || back.Pools.Count != g.Pools || back.Write() != g.Text)
                {
                    File.Delete(tmp);
                    Console.WriteLine($"not written: the temporary file doesn't read back ({back.Problems.Count} problems, {back.Pools.Count} pools); {path} untouched");
                    return 1;
                }
                File.Move(tmp, path, overwrite: true);
                Console.WriteLine($"wrote {path} ({g.Pools} pools, made: {parsed.Made})");
            }
        }

        Console.WriteLine(flags.Count == 0 ? $"box {box}: pass" : $"box {box}: FLAG ({string.Join(", ", flags)})");
        return flags.Count == 0 ? 0 : 1;
    }

    private static int Usage(string message)
    {
        Console.WriteLine(message);
        return 2;
    }
}
