using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// The secrets' loops (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.4: X1, X2/X3, X6): finding or repeating a secret never pays DP.
/// Returns the loops that fail. Stub: no loops yet.
/// </summary>
public static partial class Arbitrage
{
    public static int SecretsLoops(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        List<Personality> roster, Circuits circuits, Library library) => 0;
}
