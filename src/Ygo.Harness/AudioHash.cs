using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// `--audio-hash [--write [file]]` (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 3.4, appendix A): today's sound, rendered
/// in memory and hashed, against src/Ygo.Harness/fixtures/audio-render-hashes.txt. Proves the S3 work left A (today's
/// 19 themes, 49 effects, the menu loop and the rain bed) sample-identical. Hash: SHA-256 over the little-endian float32
/// bytes, the first 16 lowercase hex characters; a theme is its layers in Sfx.LayerNames order then Sting, Victory,
/// Defeat, all in one hash, and its line carries the loop length in samples. Exit 1 on any mismatch.
/// Float rendering is deterministic on one machine and runtime only: on another computer, write a local fixture from a
/// build of the base commit first (`--audio-hash --write &lt;file&gt;`) and compare against that.
/// </summary>
public static class AudioHash
{
    public static string FixturePath(string root) => Path.Combine(root, "src", "Ygo.Harness", "fixtures", "audio-render-hashes.txt");

    private const string Header =
        "# Render hashes of today's audio (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 3.4 and appendix A), read by --audio-hash.\n"
        + "# SHA-256 over the little-endian float32 samples, first 16 lowercase hex characters. A theme is rendered at\n"
        + "# transpose 0 and hashed as its layers in Sfx.LayerNames order, then Sting, Victory, Defeat (one hash); its last\n"
        + "# number is the loop length in samples. Effects in Sfx.Effects order, then Sfx.Music[\"menu\"] and Sfx.RainBed().\n"
        + "# Measured on an Apple-silicon Mac with .NET 7 from audio-pilot at 6674b5c, before any S3 code. Valid on that kind of\n"
        + "# machine only: elsewhere write a local fixture from the base commit (--audio-hash --write <file>).\n";

    /// <summary>Every line of the fixture: (kind, name, hash), with a theme's hash followed by a space and its loop length.</summary>
    public static IReadOnlyList<(string kind, string name, string hash)> Compute()
    {
        var lines = new List<(string, string, string)>();
        foreach (var theme in Sfx.Themes.Values)
        {
            var music = Sfx.Render(theme);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var layer in Sfx.LayerNames) Append(sha, music.Layers[layer]);
            Append(sha, music.Sting);
            Append(sha, music.Victory);
            Append(sha, music.Defeat);
            lines.Add(("theme", theme.Name, Hex(sha.GetHashAndReset()) + " " + music.Layers["bed"].Length));
        }
        foreach (var (name, make) in Sfx.Effects)
        {
            var samples = make();
            if (AudioPilot.Broken("hash") && name == "draw") samples[0] += 1e-6f;   // --pilot-test --break hash: one sample moved
            lines.Add(("effect", name, Hash(samples)));
        }
        lines.Add(("music", "menu", Hash(Sfx.Music["menu"]())));
        lines.Add(("rain", "", Hash(Sfx.RainBed())));
        return lines;
    }

    /// <summary>The hash of one sound (16 hex characters).</summary>
    public static string Hash(float[] samples)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Append(sha, samples);
        return Hex(sha.GetHashAndReset());
    }

    private static void Append(IncrementalHash sha, float[] samples)
    {
        if (!BitConverter.IsLittleEndian)
        {
            var bytes = new byte[samples.Length * 4];
            for (int i = 0; i < samples.Length; i++)
            {
                var b = BitConverter.GetBytes(samples[i]);
                Array.Reverse(b);
                b.CopyTo(bytes, i * 4);
            }
            sha.AppendData(bytes);
            return;
        }
        sha.AppendData(MemoryMarshal.AsBytes(samples.AsSpan()));
    }

    private static string Hex(byte[] digest) => Convert.ToHexString(digest).ToLowerInvariant()[..16];

    private static string Line((string kind, string name, string hash) l) =>
        l.name.Length == 0 ? $"{l.kind} {l.hash}" : $"{l.kind} {l.name} {l.hash}";

    /// <summary>Reads a fixture: its non-comment lines, trimmed.</summary>
    private static List<string> ReadFixture(string path) =>
        File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();

    /// <summary>Compares today's renders with the repository fixture; true when every line matches and none is missing.</summary>
    public static bool Check(string root, TextWriter log) => Check(FixturePath(root), Compute(), log);

    private static bool Check(string fixture, IReadOnlyList<(string kind, string name, string hash)> computed, TextWriter log)
    {
        if (!File.Exists(fixture)) { log.WriteLine($"audio hash: FAIL no fixture at {fixture}"); return false; }
        var expected = ReadFixture(fixture);
        var got = computed.Select(Line).ToList();
        var key = new Func<string, string>(l => { var p = l.Split(' '); return p[0] == "rain" ? "rain" : p[0] + " " + p[1]; });
        var expectedByKey = expected.ToDictionary(key, l => l);
        var gotByKey = got.ToDictionary(key, l => l);
        int fails = 0;
        foreach (var l in got)
        {
            if (!expectedByKey.TryGetValue(key(l), out var e)) { fails++; log.WriteLine($"audio hash: FAIL {key(l)} is not in the fixture (got {l})"); }
            else if (e != l) { fails++; log.WriteLine($"audio hash: FAIL {key(l)}: expected '{e}', got '{l}'"); }
        }
        foreach (var e in expected.Where(e => !gotByKey.ContainsKey(key(e)))) { fails++; log.WriteLine($"audio hash: FAIL {key(e)} is in the fixture but no longer renders"); }
        int themes = got.Count(l => l.StartsWith("theme ")), effects = got.Count(l => l.StartsWith("effect "));
        if (fails == 0)
            log.WriteLine($"audio hash: ok {got.Count} lines match {Path.GetFileName(fixture)} ({themes} themes, {effects} effects, menu, rain bed)");
        else
            log.WriteLine($"audio hash: FAIL {fails} of {got.Count} lines differ from {fixture}");
        return fails == 0;
    }

    public static int Run(string[] args)
    {
        string root = FindRoot();
        int w = Array.IndexOf(args, "--write");
        var computed = Compute();
        if (w >= 0)
        {
            string path = w + 1 < args.Length && !args[w + 1].StartsWith("--") ? Path.GetFullPath(args[w + 1]) : FixturePath(root);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Header + string.Join("\n", computed.Select(Line)) + "\n");
            Console.WriteLine($"audio hash: wrote {computed.Count} lines to {path}");
            return Check(path, computed, Console.Out) ? 0 : 1;
        }
        return Check(FixturePath(root), computed, Console.Out) ? 0 : 1;
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "vendor"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not find the project root (folder containing vendor/)");
    }
}
