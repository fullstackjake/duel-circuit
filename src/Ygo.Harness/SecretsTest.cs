using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// `--secrets-test [--break step,...]`: the duel secrets (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.4). Stub: no steps yet.
/// </summary>
public static class SecretsTest
{
    /// <summary>The steps `--break` can feed a broken rule's expectation (that step must then fail).</summary>
    public static readonly string[] Breaks = Array.Empty<string>();

    public static int Run(string root, string[] args) => 0;

    public static int Run(ICardDataProvider cards, string root, string[]? args = null) => 0;

    /// <summary>One built duel per secret that meets it (the spec's section 2 order); Arbitrage.Secrets reads them.</summary>
    internal static IReadOnlyList<(string id, Func<Profile, (DuelStats stats, CareerContext context)> make)> Fixtures(ICardDataProvider cards, string root) =>
        Array.Empty<(string id, Func<Profile, (DuelStats stats, CareerContext context)> make)>();
}
