using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// JAK-160: the gem tiers' table (campaign/gem-tiers.txt, <see cref="GemTiers"/>). `--gem-tiers` computes every printing's DP per
/// pull from the card data's boosters and checks the file against it (0: it matches); `--gem-tiers --write` rewrites the file;
/// `--gem-tiers --show code,code` prints those cards' printings and tiers. Must come first on the command line.
/// </summary>
public static class GemTierExport
{
    public static int Run(string root, string[] args)
    {
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var catalog = new PackCatalog(printings, cards);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var dp = GemTiers.DpPerPull(catalog);
        var text = GemTiers.Format(dp);
        var path = Path.Combine(root, "campaign", GemTiers.FileName);
        int a = dp.Count(p => GemTiers.ForDpPerPull(p.Value) == GemTier.A), b = dp.Count(p => GemTiers.ForDpPerPull(p.Value) == GemTier.B);
        Console.WriteLine($"Gem tiers: {catalog.Sets.Count} boosters, {dp.Count:N0} printings in a booster ({a:N0} A, {b:N0} B, {dp.Count - a - b:N0} C); "
                          + $"every other printing is C ({timer.ElapsedMilliseconds} ms)");
        int show = Array.IndexOf(args, "--show");
        if (show >= 0 && show + 1 < args.Length)
            foreach (var code in args[show + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(uint.Parse))
            {
                var name = cards.Get(code)?.Name ?? "?";
                var rarities = printings.Of(code, cards.Get(code)?.Alias ?? 0).Select(p => p.Rarity).Distinct().OrderBy(r => r);
                foreach (var r in rarities)
                {
                    var has = dp.TryGetValue((code, r), out var d);
                    Console.WriteLine($"  {code} {name} {r}: {(has ? $"{d:N0} DP per pull" : "in no booster")} -> tier {(has ? GemTiers.ForDpPerPull(d) : GemTier.C)}; "
                                      + $"the file says {GemTiers.Load(path).Of(code, r)}");
                }
            }
        if (args.Contains("--write"))
        {
            File.WriteAllText(path, text);
            Console.WriteLine($"Wrote {path} ({text.Split('\n').Count(l => l.Length > 0 && l[0] != '#'):N0} lines).");
            return 0;
        }
        var onDisk = File.Exists(path) ? File.ReadAllText(path) : "";
        var want = GemTiers.Parse(text);
        var have = GemTiers.Parse(onDisk);
        var diffs = want.Listed.Where(p => have.Of(p.Key.code, p.Key.rarity) != p.Value).Select(p => $"{p.Key.code} {p.Key.rarity}: file {have.Of(p.Key.code, p.Key.rarity)}, data {p.Value}")
            .Concat(have.Listed.Where(p => want.Of(p.Key.code, p.Key.rarity) != p.Value).Select(p => $"{p.Key.code} {p.Key.rarity}: file {p.Value}, data {want.Of(p.Key.code, p.Key.rarity)}"))
            .Distinct().ToList();
        foreach (var d in diffs.Take(20)) Console.WriteLine($"  differs: {d}");
        Console.WriteLine(diffs.Count == 0 ? $"  ok   campaign/{GemTiers.FileName} matches the card data ({have.Count:N0} A and B printings)"
                                           : $"  FAIL campaign/{GemTiers.FileName} differs from the card data on {diffs.Count:N0} printings (rerun with --write)");
        return diffs.Count == 0 ? 0 : 1;
    }
}
