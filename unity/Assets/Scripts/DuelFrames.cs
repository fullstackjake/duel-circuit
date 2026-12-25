using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The duelist panels' neon frames (JAK-163, docs/dev/DUEL-FRAMES-SPEC-2026-12-24.md): four transparent 800 x 800 PNGs
    /// on one canvas and registration, red-rear, red-front, blue-rear and blue-front, from the game's
    /// StreamingAssets/duel-frames (copied there by the build from art/duel-frames) or art/duel-frames in the repo (editor).
    /// Loaded once each at full size (never shrunk, cropped or padded), sRGB with their alpha, mipmapped, bilinear and
    /// clamped. Red is seat 1's (the opponent's, at the top), blue seat 0's. A missing file gives null (and an error in the log): the panel
    /// then draws its own plain frame in its place (BoardView.ApplyFrame), never a white quad.
    /// </summary>
    public static class DuelFrames
    {
        /// <summary>The size the four files are made at, and the size the panels expect (they draw each at 400 x 400).</summary>
        public const int Size = 800;
        public static readonly string[] Names = { "red-rear", "red-front", "blue-rear", "blue-front" };
        /// <summary>The final blow's broken glass (JAK-23), 800 x 800 on the frames' canvas and registration.</summary>
        public const string GlassName = "broken-glass";
        /// <summary>The still state's broken glass (JAK-23): same folder, loading, bleed and fallback as the frames.</summary>
        public static Texture2D? Glass => Get(GlassName);
        private static readonly Dictionary<string, Texture2D?> Cache = new Dictionary<string, Texture2D?>();

        /// <summary>For checks (`-boardmutant smallframes`): load each frame at half size, as an import that shrank it would.</summary>
        internal static bool DebugHalfSize => BoardView.BuildMutant == "smallframes";

        /// <summary>A seat's colour: seat 1 (the opponent's, at the top) is red, seat 0 blue.</summary>
        public static string Team(int seat) => seat == 1 ? "red" : "blue";

        /// <summary>A seat's rear layer (behind the portrait) or front layer (the foreground over its lower part).</summary>
        public static Texture2D? For(int seat, bool front) => Get($"{Team(seat)}-{(front ? "front" : "rear")}");

        public static Texture2D? Get(string name)
        {
            if (Cache.TryGetValue(name, out var cached)) return cached;
            Texture2D? texture = null;
            string? unreadable = null;
            foreach (var folder in new[]
                     {
                         Path.Combine(Application.streamingAssetsPath, "duel-frames"),
                         Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "art", "duel-frames")),
                     })
            {
                var path = Path.Combine(folder, name + ".png");
                if (!File.Exists(path)) continue;
                byte[] bytes;
                try { bytes = File.ReadAllBytes(path); }
                catch (IOException) { unreadable = path; continue; }
                catch (System.UnauthorizedAccessException) { unreadable = path; continue; }
                // RGBA32 keeps the alpha; the project's colour space is Gamma, so the file's sRGB values draw as they are.
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                {
                    name = "duel frame " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                };
                if (!t.LoadImage(bytes, markNonReadable: false)) { Object.Destroy(t); unreadable = path; continue; }
                if (DebugHalfSize) t = Halved(t);
                Bleed(t);
                texture = t;
                break;
            }
            // No file (or none that loads): the panels draw their own plain frame instead (BoardView.ApplyFrame), never a white quad.
            if (texture == null)
                Debug.LogError(unreadable != null
                    ? $"duel frames: {unreadable} couldn't be read as a PNG; the panel draws its plain frame"
                    : $"duel frames: no {name}.png in StreamingAssets/duel-frames or art/duel-frames; the panel draws its plain frame");
            Cache[name] = texture;
            return texture;
        }

        /// <summary>
        /// Gives the fully transparent pixels the colour of their nearest visible neighbours (a few pixels deep), then rebuilds
        /// the mipmaps and frees the CPU copy. The files store black under alpha 0, and averaging that into a smaller mip
        /// darkens the glows' soft edges at the half size the panels draw them; the alpha is untouched, so nothing new shows.
        /// </summary>
        private static void Bleed(Texture2D t, int passes = 3)
        {
            // In place on the texture's own pixels (no managed copy: the four frames are 800 x 800 each, and copies of them
            // grew the managed heap for the whole session). A PNG loads as ARGB32; RGBA32 for the half-size mutant.
            int ra, rr, rg, rb;
            if (t.format == TextureFormat.ARGB32) { ra = 0; rr = 1; rg = 2; rb = 3; }
            else if (t.format == TextureFormat.RGBA32) { rr = 0; rg = 1; rb = 2; ra = 3; }
            else { t.Apply(updateMipmaps: true, makeNoLongerReadable: true); return; }
            int w = t.width, h = t.height, count = w * h;
            var px = t.GetPixelData<byte>(0);
            // 0: empty (alpha 0, not yet given a colour), 1: has a colour, 2: given one this pass (counts from the next).
            if (_state.Length < count) _state = new byte[count];
            for (int i = 0; i < count; i++) _state[i] = px[i * 4 + ra] > 0 ? (byte)1 : (byte)0;
            for (int pass = 0; pass < passes; pass++)
            {
                bool any = false;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (_state[i] != 0) continue;
                        int r = 0, g = 0, b = 0, n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                                int j = ny * w + nx;
                                if (_state[j] != 1) continue;
                                r += px[j * 4 + rr]; g += px[j * 4 + rg]; b += px[j * 4 + rb]; n++;
                            }
                        if (n == 0) continue;
                        px[i * 4 + rr] = (byte)(r / n); px[i * 4 + rg] = (byte)(g / n); px[i * 4 + rb] = (byte)(b / n);
                        _state[i] = 2;
                        any = true;
                    }
                if (!any) break;
                for (int i = 0; i < count; i++) if (_state[i] == 2) _state[i] = 1;
            }
            t.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        }

        private static byte[] _state = System.Array.Empty<byte>();

        /// <summary>The mutant's shrunk copy (half each way), to prove the size row reads the texture actually loaded.</summary>
        private static Texture2D Halved(Texture2D t)
        {
            int w = Mathf.Max(1, t.width / 2), h = Mathf.Max(1, t.height / 2);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = t.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h);
            t.Reinitialize(w, h, TextureFormat.RGBA32, true);
            t.SetPixels32(px);
            t.Apply(true, false);
            return t;
        }
    }
}
