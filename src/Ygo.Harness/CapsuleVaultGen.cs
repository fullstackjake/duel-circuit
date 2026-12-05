namespace Ygo.Harness;

/// <summary>
/// `--capsule-vault <box> [--pools 48] [--seed N] [--write]`: Gus's Time Capsule's vault generator (packs, sealed builds, the gate). A stub laid down by JAK-54 T1 so Program.cs never needs a later edit; stage T2 replaces this file
/// (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5).
/// </summary>
public static class CapsuleVaultGen
{
    public static int Run(string root, string[] args)
    {
        Console.WriteLine("not built (JAK-54 T2)");
        return 2;
    }
}
