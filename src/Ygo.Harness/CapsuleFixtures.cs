using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace Ygo.Harness;

/// <summary>
/// Gus's Time Capsule fixtures (JAK-54 T1, docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 2.1): a whole vault built in memory, so
/// the tests of later stages (T4's, LedgerCheck's mix, T5's loops, U1's app check) need no measured vault. Real packs opened
/// with <see cref="PackCatalog.Open"/>, real <see cref="AutoDeck.BuildSealed"/> decks kept only when <see cref="AutoDeck.Gate"/>
/// passes, and made-up elo lines (a seeded spread, mean 1500, SD about 100) under a `rated:` line marked `fit fixture`. Never
/// writes a file; a fixture vault never goes under campaign/.
/// </summary>
public static class CapsuleFixtures
{
    /// <summary>The fixed date the fixture stamps (no clock: the same arguments give the same text).</summary>
    public const string Date = "2026-12-05";

    /// <summary>
    /// The text of a vault for <paramref name="box"/> with <paramref name="pools"/> gated pools of the pack
    /// <paramref name="mix"/>, as <see cref="CapsuleVault.Write"/> produces it. Deterministic for its arguments. Throws when a set
    /// is not in the catalog, or when too few piles pass the gate within the attempts allowed.
    /// </summary>
    public static string VaultText(ICardDataProvider cards, PackCatalog catalog, string box, IReadOnlyList<(string set, int packs)> mix, int pools = 48, int seed = 1)
    {
        var sets = mix.Select(m => (set: catalog.Find(m.set) ?? throw new InvalidOperationException($"capsule fixture: set {m.set} is not in the pack catalog"), m.packs)).ToList();
        uint boxHash = 0x5EA1u;
        foreach (var ch in box) boxHash = Hash.Mix(boxHash, ch);
        var vault = new CapsuleVault { Box = box, Years = box.Length > 1 && char.IsDigit(box[1]) ? new string(box.Where(char.IsDigit).ToArray()) : box };
        vault.Mix.AddRange(mix.Select(m => (m.set, m.packs)));
        int attempts = pools * 4 + 20, rejected = 0, attempt = 0;
        for (; attempt < attempts && vault.Pools.Count < pools; attempt++)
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
            if (!AutoDeck.Gate(pool.Cards.ToList(), deck, cards).Ok) { rejected++; continue; }
            pool.Deck = deck;
            vault.Add(pool);
        }
        if (vault.Pools.Count < pools)
            throw new InvalidOperationException($"capsule fixture: only {vault.Pools.Count} of {pools} {box} piles passed the gate in {attempts} attempts");
        vault.Made = $"{Date} seed {seed} builder {AutoDeck.SealedVersion} pools {pools} rejected {rejected}";

        // Made-up ratings: a seeded normal spread (Box-Muller over SeedRng), never measured.
        var r = new SeedRng(Hash.Mix((uint)seed, boxHash, 0xE10u));
        double Normal(double mean, double sd)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return mean + sd * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }
        foreach (var pool in vault.Pools)
        {
            pool.Rated = true;
            pool.Elo = Math.Round(Normal(1500, 100));
            pool.Se = 20 + r.Next(6);
            pool.HalfA = Math.Round(pool.Elo + Normal(0, 15));
            pool.HalfB = Math.Round(2 * pool.Elo - pool.HalfA);
            pool.FirstPct = Math.Round(Math.Clamp(50 + (pool.Elo - 1500) / 8 + Normal(0, 4), 0, 100));
            pool.SecondPct = Math.Round(Math.Clamp(50 + (pool.Elo - 1500) / 8 + Normal(0, 4), 0, 100));
            pool.Turns = Math.Round(Normal(13.8, 0.8), 1);
            pool.Games = 6 * (pools - 1);
        }
        vault.RatedStamp = $"{Date} 0 duels skilled seed {seed} fit fixture core - scripts -";
        return vault.Write();
    }
}
