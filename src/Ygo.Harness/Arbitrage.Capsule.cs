using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

public static partial class Arbitrage
{
    /// <summary>
    /// Gus's Time Capsule's loops C1-C10 (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 5). A stub laid down by JAK-54 T1 so
    /// Arbitrage.cs never needs a later edit; stage T5 replaces this file. Returns the loops that fail (0 here).
    /// </summary>
    private static int CapsuleLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library, int seed)
    {
        Console.WriteLine("\nGus's Time Capsule: loops not built (JAK-54 T5)");
        return 0;
    }
}
