namespace Ygo.Harness;

/// <summary>
/// `--capsule-sim <box> --level N [--runs 500] [--gap E] [--duels]`: whole capsules through CapsulePlay with an Auto-build pilot. A stub laid down by JAK-54 T1 so Program.cs never needs a later edit; stage T5 replaces this file
/// (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5 and 5).
/// </summary>
public static class CapsuleSim
{
    public static int Run(string root, string[] args)
    {
        Console.WriteLine("not built (JAK-54 T5)");
        return 2;
    }
}
