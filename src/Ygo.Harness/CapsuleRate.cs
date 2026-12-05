namespace Ygo.Harness;

/// <summary>
/// `--capsule-rate <box> [--per-pair 6] [--seed N] [--threads T] [--out <csv>] [--write]`: rates a box's pools in one flat batch and fits their Elo. A stub laid down by JAK-54 T1 so Program.cs never needs a later edit; stage T2 replaces this file
/// (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5 and 3.6).
/// </summary>
public static class CapsuleRate
{
    public static int Run(string root, string[] args)
    {
        Console.WriteLine("not built (JAK-54 T2)");
        return 2;
    }
}
