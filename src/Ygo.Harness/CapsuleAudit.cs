namespace Ygo.Harness;

/// <summary>
/// `--capsule-audit <box or folder> [--games 500]`: idle Main Phase turns, missed lethal and the random-pilot check over a box's decks. A stub laid down by JAK-54 T1 so Program.cs never needs a later edit; stage T3 replaces this file
/// (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5).
/// </summary>
public static class CapsuleAudit
{
    public static int Run(string root, string[] args)
    {
        Console.WriteLine("not built (JAK-54 T3)");
        return 2;
    }
}
