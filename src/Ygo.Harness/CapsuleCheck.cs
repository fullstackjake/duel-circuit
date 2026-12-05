namespace Ygo.Harness;

/// <summary>
/// `--capsule-check [--seeds 10000]`: shelves, seats and laps over many salts, no duels; every shipped box loads and is Playable. A stub laid down by JAK-54 T1 so Program.cs never needs a later edit; stage T4 replaces this file
/// (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5).
/// </summary>
public static class CapsuleCheck
{
    public static int Run(string root, string[] args)
    {
        Console.WriteLine("not built (JAK-54 T4)");
        return 2;
    }
}
