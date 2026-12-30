using System;
using System.Runtime.CompilerServices;
using Ygo.Engine.AI;

namespace Ygo.Harness;

/// <summary>
/// Whatever the harness ran, it says at exit when ComboSearch's time guard stopped a search (JAK-134): the guard is a safety
/// net, and a duel it touched may not repeat on another machine.
/// </summary>
internal static class SearchGuardReport
{
    [ModuleInitializer]
    internal static void Watch() => AppDomain.CurrentDomain.ProcessExit += (_, _) =>
    {
        long trips = System.Threading.Interlocked.Read(ref TurnPlanner.SearchGuardTrips);
        if (trips > 0) Console.Error.WriteLine($"WARNING: ComboSearch's time guard stopped {trips} searches: this run may not repeat on another machine");
    };
}
