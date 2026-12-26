using System.Text;
using Ygo.Engine.Audio;

namespace Ygo.Harness;

/// <summary>
/// WAV files for the listening pilot (docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md 4.4, 5, 6). Reads PCM 16/24/32-bit,
/// float 32/64 and WAVE_FORMAT_EXTENSIBLE, mono or stereo (more channels: the first two), any rate; mono comes back as
/// L = R. Writes a fresh RIFF header, a `fmt ` chunk and a `data` chunk only: no LIST, bext or any other metadata, so
/// nothing but the sound tells two pilot files apart.
/// </summary>
public static class WavFile
{
    /// <summary>What a file holds, without reading its samples.</summary>
    public readonly record struct Format(int Rate, int Bits, int Channels, bool Float, long Frames, IReadOnlyList<string> Chunks);

    public static Stereo Read(string path, out int rate) => Read(path, out rate, out _);

    public static Stereo Read(string path, out int rate, out Format format)
    {
        var bytes = File.ReadAllBytes(path);
        var (fmt, dataOffset, dataLength) = Parse(bytes, path);
        format = fmt;
        rate = fmt.Rate;
        int width = fmt.Bits / 8, frame = width * fmt.Channels;
        long frames = dataLength / frame;
        var l = new float[frames];
        var r = new float[frames];
        for (long f = 0; f < frames; f++)
        {
            long at = dataOffset + f * frame;
            l[f] = Sample(bytes, at, fmt);
            r[f] = fmt.Channels > 1 ? Sample(bytes, at + width, fmt) : l[f];
        }
        return new Stereo(l, r);
    }

    /// <summary>The format and chunk list of a WAV file (throws InvalidDataException when it isn't one we read).</summary>
    public static Format Inspect(string path) => Parse(File.ReadAllBytes(path), path).fmt;

    private static (Format fmt, long dataOffset, long dataLength) Parse(byte[] b, string path)
    {
        if (b.Length < 12 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE")
            throw new InvalidDataException($"{path}: not a RIFF WAVE file");
        int tag = 0, channels = 0, rate = 0, bits = 0;
        long dataOffset = -1, dataLength = 0;
        var chunks = new List<string>();
        long pos = 12;
        while (pos + 8 <= b.Length)
        {
            string id = Encoding.ASCII.GetString(b, (int)pos, 4);
            long size = BitConverter.ToUInt32(b, (int)pos + 4);
            chunks.Add(id);
            long body = pos + 8;
            if (id == "fmt ")
            {
                tag = BitConverter.ToUInt16(b, (int)body);
                channels = BitConverter.ToUInt16(b, (int)body + 2);
                rate = (int)BitConverter.ToUInt32(b, (int)body + 4);
                bits = BitConverter.ToUInt16(b, (int)body + 14);
                if (tag == 0xFFFE && size >= 40) tag = BitConverter.ToUInt16(b, (int)body + 24);   // the sub-format GUID's first two bytes
            }
            else if (id == "data")
            {
                dataOffset = body;
                dataLength = Math.Min(size, b.Length - body);
            }
            pos = body + size + (size & 1);
        }
        if (channels == 0) throw new InvalidDataException($"{path}: no fmt chunk");
        bool isFloat = tag == 3;
        if (!(tag == 1 && (bits == 16 || bits == 24 || bits == 32)) && !(isFloat && (bits == 32 || bits == 64)))
            throw new InvalidDataException($"{path}: format {tag} with {bits} bits isn't read (PCM 16/24/32 or float 32/64 only)");
        if (dataOffset < 0) throw new InvalidDataException($"{path}: no data chunk");
        long frames = dataLength / (bits / 8 * channels);
        return (new Format(rate, bits, channels, isFloat, frames, chunks), dataOffset, dataLength);
    }

    private static float Sample(byte[] b, long at, Format f)
    {
        int i = (int)at;
        if (f.Float) return f.Bits == 32 ? BitConverter.ToSingle(b, i) : (float)BitConverter.ToDouble(b, i);
        return f.Bits switch
        {
            16 => BitConverter.ToInt16(b, i) / 32768f,
            24 => ((b[i] | (b[i + 1] << 8) | (b[i + 2] << 16)) << 8 >> 8) / 8388608f,
            _ => BitConverter.ToInt32(b, i) / 2147483648f,
        };
    }

    /// <summary>Writes 16-bit PCM (rounded, clamped) or, with bits 32, 32-bit float. Stereo always. With a dither seed,
    /// 16-bit samples get TPDF dither of ±1 LSB from a generator seeded by it (deterministic: the same seed writes the
    /// same bytes); exact zeros stay zero, so digital silence stays silent. The pack seeds it per code, so no two coded
    /// files share their bytes.</summary>
    public static void Write(string path, Stereo audio, int rate = 44100, int bits = 16, uint? ditherSeed = null)
    {
        uint state = ditherSeed is { } seed ? (seed == 0 ? 0x9E3779B9u : seed) : 0;
        float Dither()
        {
            // xorshift32, two uniforms, their difference: triangular over ±1 LSB.
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            double a = state / 4294967296.0;
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            double b = state / 4294967296.0;
            return (float)((a - b) / 32767.0);
        }
        bool dither = ditherSeed != null && bits == 16;
        if (bits != 16 && bits != 32) throw new ArgumentException("bits must be 16 (PCM) or 32 (float)");
        int width = bits / 8, channels = 2;
        int dataLength = audio.Length * width * channels;
        // The test mutant (--pilot-test --break list): a LIST chunk, the metadata the pack must never write.
        byte[] list = AudioPilot.Broken("list") ? Encoding.ASCII.GetBytes("LIST\u0008\0\0\0INFOtest") : Array.Empty<byte>();
        using var stream = new MemoryStream(44 + dataLength);
        using var w = new BinaryWriter(stream);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + list.Length + dataLength);
        w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(list);
        w.Write(Encoding.ASCII.GetBytes("fmt "));
        w.Write(16);
        w.Write((short)(bits == 32 ? 3 : 1));
        w.Write((short)channels);
        w.Write(rate);
        w.Write(rate * width * channels);
        w.Write((short)(width * channels));
        w.Write((short)bits);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(dataLength);
        for (int i = 0; i < audio.Length; i++)
        {
            if (bits == 32) { w.Write(audio.L[i]); w.Write(audio.R[i]); }
            else if (!dither) { w.Write(Pcm16(audio.L[i])); w.Write(Pcm16(audio.R[i])); }
            else
            {
                float l = audio.L[i], r = audio.R[i];
                w.Write(Pcm16(l == 0 ? 0 : l + Dither()));
                w.Write(Pcm16(r == 0 ? 0 : r + Dither()));
            }
        }
        w.Flush();
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(path, stream.ToArray());
    }

    private static short Pcm16(float x)
    {
        double v = Math.Round(Math.Max(-1.0, Math.Min(1.0, x)) * 32767.0);
        return (short)v;
    }
}
