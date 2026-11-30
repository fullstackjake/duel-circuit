using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Album's materials (docs/dev/ALBUM-NEXT-ART-2026-11-29.md sections 1.3 and 4.1), painted in code like
    /// <see cref="AlleyMaterials"/>: no images. Tileable cover tiles (R height, G cavity, B fibre variation; Repeat,
    /// mipmapped) are painted on a worker thread with pure math (the <see cref="BackdropCanvas"/> rule: no Unity calls off
    /// the main thread) and uploaded one a frame by <see cref="Pump"/>; a tile asked for before its upload is finished on the
    /// spot. The <c>AlbumPrint</c> shader draws them: one SURFACE material per kind (and per cover scale), one FOIL material
    /// per sheen (satin, mirror, holo), two INK materials. Also the small sprites the covers are built from (bevel, edge rub,
    /// stitch dash, corners, fleurons, lattice, rings, zip teeth, ink voids, pips) and the premium covers' marbling.
    /// <see cref="PushLight"/> sets the one global light (<c>_AlbumLight</c>) once a frame.
    /// </summary>
    public static class AlbumMaterials
    {
        /// <summary>The cover materials a <c>look:</c> row can name (and the shelf's, unused by covers).</summary>
        public enum Kind { Leather, Pebble, Morocco, Cloth, Linen, Canvas, Board, Lacquer, Padded, Leaf, Acrylic, Velvet }

        public static Kind? KindOf(string word) => word.ToLowerInvariant() switch
        {
            "leather" => Kind.Leather, "calf" => Kind.Leather, "pebble" => Kind.Pebble, "morocco" => Kind.Morocco,
            "cloth" => Kind.Cloth, "buckram" => Kind.Cloth, "baize" => Kind.Cloth, "linen" => Kind.Linen, "canvas" => Kind.Canvas,
            "board" => Kind.Board, "lacquer" => Kind.Lacquer, "padded" => Kind.Padded, "leaf" => Kind.Leaf,
            "acrylic" => Kind.Acrylic, "frosted" => Kind.Acrylic, "velvet" => Kind.Velvet, "baize-felt" => Kind.Velvet,
            _ => (Kind?)null,
        };

        /// <summary>Each kind's tile: its size in texels, the layout px one repeat spans, and the shader's surface and sheen values.</summary>
        private static (int size, float px, Vector4 surf, Vector4 spec) Spec(Kind k) => k switch
        {
            Kind.Leather => (512, 300, new Vector4(2.0f, 0.14f, 0.22f, 0.24f), new Vector4(0.18f, 12, 0, 0.18f)),
            Kind.Pebble => (512, 380, new Vector4(3.2f, 0.20f, 0.36f, 0.16f), new Vector4(0.16f, 12, 0, 0.14f)),
            Kind.Morocco => (512, 340, new Vector4(2.4f, 0.16f, 0.24f, 0.18f), new Vector4(0.26f, 16, 0, 0.16f)),
            Kind.Cloth => (256, 150, new Vector4(1.6f, 0.16f, 0.30f, 0.14f), new Vector4(0.05f, 6, 0, 0.18f)),
            Kind.Linen => (256, 190, new Vector4(1.6f, 0.18f, 0.30f, 0.24f), new Vector4(0.05f, 6, 0, 0.18f)),
            Kind.Canvas => (256, 200, new Vector4(2.0f, 0.20f, 0.42f, 0.16f), new Vector4(0.04f, 6, 0, 0.18f)),
            Kind.Board => (256, 240, new Vector4(0.9f, 0.10f, 0.12f, 0.30f), new Vector4(0.00f, 4, 0, 0.22f)),
            Kind.Lacquer => (256, 300, new Vector4(0.8f, 0.03f, 0.00f, 0.05f), new Vector4(0.85f, 46, 0, 0.02f)),
            Kind.Padded => (256, 220, new Vector4(1.7f, 0.14f, 0.22f, 0.12f), new Vector4(0.22f, 14, 0, 0.10f)),
            Kind.Leaf => (256, 240, new Vector4(1.0f, 0.07f, 0.34f, 0.22f), new Vector4(0.75f, 24, 0, 0.08f)),
            Kind.Acrylic => (256, 200, new Vector4(0.7f, 0.06f, 0.06f, 0.12f), new Vector4(0.40f, 10, 0, 0.10f)),
            _ => (256, 160, new Vector4(0.9f, 0.12f, 0.16f, 0.20f), new Vector4(0.00f, 4, 0.5f, 0.10f)),
        };

        // ---- Painting off the main thread ---------------------------------------------------------------------------

        private static readonly Kind[] All = (Kind[])Enum.GetValues(typeof(Kind));
        private static readonly object Gate = new object();
        private static readonly Dictionary<Kind, Color32[]> Painted = new Dictionary<Kind, Color32[]>();
        private static readonly Dictionary<Kind, Texture2D> Tiles = new Dictionary<Kind, Texture2D>();
        private static Task? _worker;
        /// <summary>Tiles being painted now (by the worker or the main thread): nobody paints one twice.</summary>
        private static readonly HashSet<Kind> Painting = new HashSet<Kind>();
        /// <summary>For checks: tiles the main thread painted itself, and times it waited for the worker's tile instead.</summary>
        public static int DebugMainPaints { get; private set; }
        public static int DebugMainWaits { get; private set; }

        /// <summary>For checks: ms the worker spent painting every tile; ms the main thread spent on uploads (sum, and the longest).</summary>
        public static double DebugPaintMs { get; private set; }
        public static double DebugUploadMs { get; private set; }
        public static double DebugUploadMaxMs { get; private set; }
        public static int DebugUploads { get; private set; }
        private static readonly Dictionary<Kind, double> PaintMs = new Dictionary<Kind, double>();
        /// <summary>For checks: each tile's paint time on the worker ("leather 31, morocco 40, ...").</summary>
        public static string DebugPaintEach { get { lock (Gate) return string.Join(", ", PaintMs.Select(kv => $"{kv.Key.ToString().ToLowerInvariant()} {kv.Value:0}")); } }

        /// <summary>Starts painting every tile on a worker (once; campaign load and the Album's Init call it).</summary>
        public static void Warm()
        {
            if (_worker != null) return;
            _worker = Task.Run(() =>
            {
                var watch = Stopwatch.StartNew();
                // The kinds covers.txt's rows use (pebble and velvet are painted only if something asks for them), side by side
                // (each tile's rows are painted in parallel too; the small tiles fill the gaps the two big ones leave).
                Parallel.ForEach(All.Where(k => k != Kind.Pebble && k != Kind.Velvet).OrderByDescending(k => Spec(k).size), k =>
                {
                    lock (Gate) { if (Painted.ContainsKey(k) || Tiles.ContainsKey(k) || !Painting.Add(k)) return; }
                    var one = Stopwatch.StartNew();
                    var px = PaintTile(k);
                    lock (Gate)
                    {
                        if (!Tiles.ContainsKey(k)) Painted[k] = px;
                        PaintMs[k] = one.Elapsed.TotalMilliseconds;
                        Painting.Remove(k);
                        System.Threading.Monitor.PulseAll(Gate); // a main thread waiting on this tile (Upload) goes on
                    }
                });
                // The ink's speckle tile too.
                var ink = PaintInk();
                lock (Gate) _inkPainted ??= ink;
                DebugPaintMs = watch.Elapsed.TotalMilliseconds;
            });
        }

        /// <summary>Main thread, once a frame: uploads at most one painted tile.</summary>
        public static void Pump()
        {
            Kind? next = null;
            lock (Gate)
                foreach (var kv in Painted) { next = kv.Key; break; }
            if (next is Kind k) Upload(k);
        }

        /// <summary>A kind's tile, uploaded (painted here and now if the worker hasn't got to it).</summary>
        public static Texture2D Tile(Kind k)
        {
            if (Tiles.TryGetValue(k, out var t) && t != null) return t;
            Upload(k);
            return Tiles[k];
        }

        private static void Upload(Kind k)
        {
            Color32[]? px;
            bool mine = false;
            lock (Gate)
            {
                if (Tiles.TryGetValue(k, out var have) && have != null) { Painted.Remove(k); return; }
                // The worker is on this tile already: wait for it (a fraction of a repaint) instead of painting it again.
                if (Painting.Contains(k)) DebugMainWaits++;
                while (Painting.Contains(k)) System.Threading.Monitor.Wait(Gate);
                if (Painted.TryGetValue(k, out px)) Painted.Remove(k);
                else mine = Painting.Add(k);
            }
            if (px == null)
            {
                px = PaintTile(k);
                DebugMainPaints++;
                if (mine) lock (Gate) { Painting.Remove(k); System.Threading.Monitor.PulseAll(Gate); }
            }
            var watch = Stopwatch.StartNew();
            int n = Spec(k).size;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2, name = "Album tile " + k,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            lock (Gate) Tiles[k] = tex;
            double ms = watch.Elapsed.TotalMilliseconds;
            DebugUploadMs += ms;
            DebugUploadMaxMs = Math.Max(DebugUploadMaxMs, ms);
            DebugUploads++;
        }

        /// <summary>For checks: the tiles uploaded so far.</summary>
        public static int DebugTilesUploaded => Tiles.Count;

        // ---- Materials ------------------------------------------------------------------------------------------------

        private static Shader? _shader;
        private static bool _missing;
        private static readonly Dictionary<(Kind, int), Material> Surfaces = new Dictionary<(Kind, int), Material>();
        private static readonly Dictionary<int, Material> Foils = new Dictionary<int, Material>();
        private static Material? _inkSmall, _inkLarge;

        private static Shader? Shader
        {
            get
            {
                if (_shader == null && !_missing)
                {
                    _shader = Resources.Load<Shader>("AlbumPrint");
                    _missing = _shader == null || !_shader.isSupported;
                    if (_missing) UnityEngine.Debug.LogWarning("Album print shader is missing or unsupported; covers are drawn flat.");
                }
                return _missing ? null : _shader;
            }
        }

        /// <summary>Whether the shader loaded (else every cover part is flat colour: still a cover, never a crash).</summary>
        public static bool Available => Shader != null;

        private static Material Make(string keyword, string name)
        {
            var m = new Material(Shader!) { name = name, hideFlags = HideFlags.DontSave };
            foreach (var kw in new[] { "ALBUM_SURFACE", "ALBUM_FOIL", "ALBUM_INK" }) m.DisableKeyword(kw);
            m.EnableKeyword(keyword);
            return m;
        }

        /// <summary>The SURFACE material of a kind at a cover's scale (1 the open book and the closed front, 0.75 the panel, 0.2 the drawer).</summary>
        public static Material? Surface(Kind k, float scale = 1)
        {
            if (Shader == null) return null;
            int key = Mathf.RoundToInt(scale * 100);
            if (Surfaces.TryGetValue((k, key), out var m) && m != null) return m;
            var s = Spec(k);
            m = Make("ALBUM_SURFACE", $"Album {k} x{key}");
            m.SetTexture("_Tile", Tile(k));
            m.SetFloat("_TilePx", s.px);
            m.SetFloat("_WorldScale", Mathf.Max(0.05f, scale));
            // Small covers (the drawer's thumbs) keep the material's colour and lose most of its relief: a weave a pixel or two
            // wide would only shimmer.
            var surf = s.surf;
            if (scale < 0.5f) surf = new Vector4(surf.x * 0.35f, surf.y * 0.5f, surf.z * 0.4f, surf.w);
            m.SetVector("_Surf", surf);
            m.SetVector("_Spec", s.spec);
            return Surfaces[(k, key)] = m;
        }

        /// <summary>Foil and metal: <paramref name="mirror"/> (premium: a tight bright band) or satin (earned: broad and soft); holo adds the rainbow.</summary>
        public static Material? Foil(bool mirror, bool holo = false)
        {
            if (Shader == null) return null;
            int key = (mirror ? 1 : 0) + (holo ? 2 : 0);
            if (Foils.TryGetValue(key, out var m) && m != null) return m;
            m = Make("ALBUM_FOIL", $"Album foil {(mirror ? "mirror" : "satin")}{(holo ? " holo" : "")}");
            if (holo) m.EnableKeyword("ALBUM_HOLO");
            m.SetVector("_Foil", mirror ? new Vector4(0.16f, 0.80f, 0.6f, 0.74f) : new Vector4(0.36f, 0.35f, 0.4f, 0.80f));
            return Foils[key] = m;
        }

        /// <summary>Stamp ink: small (under 60 px tall: few voids) or large (more voids, a blotchy press).</summary>
        public static Material? Ink(bool large)
        {
            if (Shader == null) return null;
            ref var slot = ref large ? ref _inkLarge : ref _inkSmall;
            if (slot != null) return slot;
            var m = Make("ALBUM_INK", large ? "Album ink large" : "Album ink small");
            m.SetTexture("_Tile", InkVoids);
            m.SetVector("_Ink", large ? new Vector4(0.80f, 0.50f, 0.78f, 0.86f) : new Vector4(0.90f, 0.66f, 0.90f, 0.94f));
            slot = m;
            return m;
        }

        /// <summary>For checks: the distinct ink materials made (at most 2).</summary>
        public static int DebugInkMaterials => (_inkSmall != null ? 1 : 0) + (_inkLarge != null ? 1 : 0);

        // ---- The light ------------------------------------------------------------------------------------------------

        /// <summary>A fixed light for screenshots (screen 0..1 from the bottom left, z hover), like <see cref="CardFoil.FixedLight"/>.</summary>
        public static Vector3? FixedLight;
        private static Vector2 _light = new Vector2(0.3f, 0.8f);
        private static float _hover;

        /// <summary>
        /// Sets <c>_AlbumLight</c> once a frame: the pointer (or the pad's cursor), eased; fixed under
        /// <see cref="FixedLight"/> or <see cref="CardFoil.FixedLight"/> (checks stay deterministic). Under Reduced motion it
        /// follows the pointer but never drifts. One global vector: no canvas rebuilds. w carries the Foils setting.
        /// </summary>
        public static void PushLight()
        {
            float foilsOn = CardFoil.Mode == CardFoil.Display.Off ? 0 : 1;
            Vector3? fixedLight = FixedLight ?? (CardFoil.FixedLight is Vector3 f ? new Vector3(0.3f, 0.8f, 0) : (Vector3?)null);
            if (fixedLight is Vector3 fl)
            {
                _light = fl;
                _hover = fl.z;
            }
            else
            {
                var p = Pointer();
                var target = new Vector2(Mathf.Clamp(p.x / Mathf.Max(1, Screen.width), -0.2f, 1.2f), Mathf.Clamp(p.y / Mathf.Max(1, Screen.height), -0.2f, 1.2f));
                float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 10);
                _light = Vector2.Lerp(_light, target, k);
                _hover = Mathf.Lerp(_hover, 1, k);
            }
            Shader.SetGlobalVector("_AlbumLight", new Vector4(_light.x, _light.y, _hover, foilsOn));
            DebugLightPushes++;
        }

        /// <summary>For checks: how many times the light was set (one a frame while the Album is open).</summary>
        public static int DebugLightPushes { get; private set; }

        private static Vector2 Pointer()
        {
#if ENABLE_INPUT_SYSTEM
            var controller = ControllerSupport.Instance;
            if (controller != null && controller.IsActive) return controller.CursorPosition;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null) return mouse.position.ReadValue();
#endif
            return Input.mousePosition;
        }

        // ---- Noise (pure math, thread-safe) -----------------------------------------------------------------------------

        private static uint HashU(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)s * 0xcb1ab31fu;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                h *= 0x27d4eb2du;
                h ^= h >> 16;
                return h;
            }
        }

        private static float Hash(int x, int y, int s) => (HashU(x, y, s) & 0xFFFFFF) / 16777216f;
        private static int Wrap(int i, int n) { int r = i % n; return r < 0 ? r + n : r; }
        private static float Smooth(float t) => t * t * (3 - 2 * t);
        private static float SmoothStep(float a, float b, float x) { float t = Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        private static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Frac(float x) => x - (float)Math.Floor(x);

        /// <summary>Value noise that tiles: <paramref name="n"/> lattice cells across the tile.</summary>
        private static float Value(float u, float v, int n, int seed)
        {
            float x = u * n, y = v * n;
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = Smooth(x - x0), fy = Smooth(y - y0);
            int xa = Wrap(x0, n), xb = Wrap(x0 + 1, n), ya = Wrap(y0, n), yb = Wrap(y0 + 1, n);
            return Lerp(Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx), Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx), fy);
        }

        private static float Fbm(float u, float v, int n, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++) { sum += amp * Value(u, v, n, seed + o * 31); norm += amp; amp *= 0.5f; n *= 2; }
            return sum / norm;
        }

        /// <summary>Worley cells that tile: one jittered point per cell; F1 and F2 in cell units, optionally stretched along an angle.</summary>
        private sealed class Cells
        {
            private readonly int _n;
            private readonly float[] _x, _y;
            private readonly float _stretch, _c, _s;
            private readonly int _reach;

            public Cells(int n, int seed, float jitter = 0.9f, float stretch = 1, float angleDeg = 0)
            {
                _n = n;
                _x = new float[n * n];
                _y = new float[n * n];
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        _x[j * n + i] = 0.5f + (Hash(i, j, seed) - 0.5f) * jitter;
                        _y[j * n + i] = 0.5f + (Hash(i, j, seed + 101) - 0.5f) * jitter;
                    }
                _stretch = stretch;
                double a = angleDeg * Math.PI / 180;
                _c = (float)Math.Cos(a);
                _s = (float)Math.Sin(a);
                _reach = stretch > 1.2f ? 2 : 1;
                _inv2 = 1 / (stretch * stretch);
            }

            private readonly float _inv2;

            public (float f1, float f2) At(float u, float v)
            {
                float x = u * _n, y = v * _n;
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
                float f1 = 81, f2 = 81;
                // The near 3x3 first, then (stretched cells only) the outer ring, each of its cells skipped when even the
                // nearest point of that cell can't beat F2: the metric is at least the plain distance squared times
                // min(1, 1/stretch^2), so the result is exactly the full search's (JAK-43: painting time).
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        Try(ix + dx, iy + dy, x, y, ref f1, ref f2);
                if (_reach < 2) return ((float)Math.Sqrt(f1), (float)Math.Sqrt(f2));
                float k = Math.Min(1f, _inv2);
                for (int dy = -_reach; dy <= _reach; dy++)
                    for (int dx = -_reach; dx <= _reach; dx++)
                    {
                        if (dx >= -1 && dx <= 1 && dy >= -1 && dy <= 1) continue;
                        int cx = ix + dx, cy = iy + dy;
                        float bx = cx > x ? cx - x : x > cx + 1 ? x - (cx + 1) : 0;
                        float by = cy > y ? cy - y : y > cy + 1 ? y - (cy + 1) : 0;
                        if ((bx * bx + by * by) * k >= f2) continue;
                        Try(cx, cy, x, y, ref f1, ref f2);
                    }
                return ((float)Math.Sqrt(f1), (float)Math.Sqrt(f2));
            }

            private void Try(int cx, int cy, float x, float y, ref float f1, ref float f2)
            {
                int w = Wrap(cy, _n) * _n + Wrap(cx, _n);
                float px = cx + _x[w] - x, py = cy + _y[w] - y;
                float a = px * _c + py * _s, b = -px * _s + py * _c;
                float d = a * a * _inv2 + b * b; // squared: the roots only at the end
                if (d < f1) { f2 = f1; f1 = d; }
                else if (d < f2) f2 = d;
            }
        }

        private static Color32[] Paint(int w, int h, Func<float, float, (float r, float g, float b)> f)
        {
            var px = new Color32[w * h];
            // Rows in parallel: the painters are pure functions of (u, v).
            Parallel.For(0, h, y =>
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    var (r, g, b) = f((x + 0.5f) / w, v);
                    px[y * w + x] = new Color32((byte)(Clamp01(r) * 255), (byte)(Clamp01(g) * 255), (byte)(Clamp01(b) * 255), 255);
                }
            });
            return px;
        }

        /// <summary>The weave: the thread on top at a point (1 at its middle, 0 between threads) for a plain weave of <paramref name="t"/> threads.</summary>
        private static float Weave(float u, float v, int t, float slub, int seed)
        {
            float x = u * t, y = v * t;
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            float fx = x - i, fy = y - j;
            // Threads vary in thickness along their length (slubs in linen).
            float thickWarp = 1 - slub * Value(Wrap(i, t) / (float)t, v, Math.Max(2, t / 6), seed);
            float thickWeft = 1 - slub * Value(u, Wrap(j, t) / (float)t, Math.Max(2, t / 6), seed + 7);
            float warp = (float)Math.Sin(Math.PI * fx) * thickWarp, weft = (float)Math.Sin(Math.PI * fy) * thickWeft;
            bool warpOver = ((i + j) & 1) == 0;
            return warpOver ? warp * (0.62f + 0.38f * (float)Math.Sin(Math.PI * fy)) : weft * (0.62f + 0.38f * (float)Math.Sin(Math.PI * fx));
        }

        /// <summary>One kind's tile, painted (pure math: safe on the worker).</summary>
        private static Color32[] PaintTile(Kind k)
        {
            int n = Spec(k).size;
            switch (k)
            {
                case Kind.Leather:
                {
                    // Calf: a fine grain of small cells (little cavity), long soft wrinkles from a sparse larger cell net, and a
                    // patina mottled over the whole board. The wrinkles and the patina are what read as leather, not the cells.
                    var grain = new Cells(84, 11);
                    var wrinkles = new Cells(7, 12, 1, 2.2f, 25);
                    return Paint(n, n, (u, v) =>
                    {
                        var (f1, f2) = grain.At(u, v);
                        var (w1, w2) = wrinkles.At(u, v);
                        float crease = 1 - SmoothStep(0.02f, 0.22f, f2 - f1);
                        float dome = 1 - SmoothStep(0, 0.8f, f1);
                        float wrinkle = (1 - SmoothStep(0.0f, 0.03f, w2 - w1)) * SmoothStep(0.25f, 0.85f, Value(u, v, 5, 16));
                        float noise = Value(u, v, 48, 13) * 0.6f + Value(u, v, 96, 17) * 0.4f;
                        float h = 0.5f + 0.16f * (dome - 0.5f) - 0.14f * crease - 0.12f * wrinkle + 0.10f * (noise - 0.5f);
                        float g = 1 - 0.45f * crease - 0.30f * wrinkle;
                        float b = 0.5f + 0.75f * (Fbm(u, v, 3, 3, 14) - 0.5f) + 0.10f * (noise - 0.5f);
                        return (h, g, b);
                    });
                }
                case Kind.Pebble:
                {
                    var big = new Cells(22, 21, 0.8f);
                    var fine = new Cells(90, 22);
                    return Paint(n, n, (u, v) =>
                    {
                        var (f1, f2) = big.At(u, v);
                        var (g1, g2) = fine.At(u, v);
                        float crease = 1 - SmoothStep(0.03f, 0.24f, f2 - f1);
                        float dome = 1 - SmoothStep(0, 0.75f, f1);
                        float fineCrease = 1 - SmoothStep(0, 0.10f, g2 - g1);
                        float h = 0.5f + 0.34f * (dome - 0.5f) - 0.24f * crease - 0.06f * fineCrease + 0.06f * (Fbm(u, v, 24, 2, 23) - 0.5f);
                        float g = 1 - 0.8f * crease - 0.18f * fineCrease;
                        float b = 0.5f + 0.5f * (Fbm(u, v, 3, 3, 24) - 0.5f);
                        return (h, g, b);
                    });
                }
                case Kind.Morocco:
                {
                    // Goatskin: a crinkled grain stretched along a diagonal, its ridges catching the light more than its
                    // furrows darken; cells of two sizes so it never reads as scales; a soft patina.
                    var big = new Cells(40, 31, 1, 1.8f, 35);
                    var small = new Cells(86, 32, 1, 1.5f, 35);
                    return Paint(n, n, (u, v) =>
                    {
                        var (f1, f2) = big.At(u, v);
                        var (g1, g2) = small.At(u, v);
                        float crease = 1 - SmoothStep(0.0f, 0.13f, f2 - f1);
                        float fine = 1 - SmoothStep(0.0f, 0.12f, g2 - g1);
                        float mix = Value(u, v, 8, 35);
                        float ridge = SmoothStep(0.35f, 0.0f, f1) * 0.5f + SmoothStep(0.4f, 0.0f, g1) * 0.5f;
                        float h = 0.5f + 0.18f * (ridge - 0.25f) - 0.16f * crease * mix - 0.12f * fine * (1 - mix) + 0.06f * (Value(u, v, 64, 33) - 0.5f);
                        float g = 1 - 0.5f * crease * mix - 0.4f * fine * (1 - mix);
                        float b = 0.5f + 0.6f * (Fbm(u, v, 3, 3, 34) - 0.5f);
                        return (h, g, b);
                    });
                }
                case Kind.Padded:
                {
                    var cells = new Cells(44, 41, 0.8f);
                    return Paint(n, n, (u, v) =>
                    {
                        var (f1, f2) = cells.At(u, v);
                        float crease = 1 - SmoothStep(0.02f, 0.22f, f2 - f1);
                        float h = 0.5f + 0.18f * (0.5f - f1) - 0.18f * crease;
                        return (h, 1 - 0.45f * crease, 0.5f + 0.35f * (Fbm(u, v, 4, 3, 42) - 0.5f));
                    });
                }
                case Kind.Cloth:
                case Kind.Linen:
                case Kind.Canvas:
                {
                    int threads = k == Kind.Cloth ? 64 : k == Kind.Linen ? 44 : 30;
                    float slub = k == Kind.Linen ? 0.55f : k == Kind.Canvas ? 0.15f : 0.12f;
                    int seed = 50 + (int)k;
                    return Paint(n, n, (u, v) =>
                    {
                        float top = Weave(u, v, threads, slub, seed);
                        float fibre = Value(u, v, 128, seed + 3);
                        float h = 0.22f + 0.62f * top + 0.10f * (fibre - 0.5f);
                        float g = SmoothStep(0.0f, k == Kind.Canvas ? 0.45f : 0.35f, top);
                        float b = 0.5f + 0.45f * (Fbm(u, v, 4, 3, seed + 5) - 0.5f) + 0.2f * (fibre - 0.5f);
                        // Linen's slubs read as lighter streaks along the threads.
                        if (k == Kind.Linen) b += 0.25f * (Value(u * 1, v, 22, seed + 9) - 0.5f);
                        return (h, g, b);
                    });
                }
                case Kind.Board:
                    return Paint(n, n, (u, v) =>
                    {
                        float mottle = Fbm(u, v, 6, 4, 61);
                        // Fibres: short streaks, a stretched value noise in two directions.
                        float f1 = Value(u, Frac(v * 1 + u * 0.2f), 96, 62), f2 = Value(Frac(u + v * 0.3f), v, 80, 63);
                        float fibre = Math.Max(SmoothStep(0.78f, 0.95f, f1), SmoothStep(0.80f, 0.96f, f2));
                        float h = 0.5f + 0.12f * (mottle - 0.5f) + 0.12f * fibre;
                        return (h, 1 - 0.15f * SmoothStep(0.7f, 0.9f, Value(u, v, 128, 64)), 0.5f + 0.8f * (mottle - 0.5f) + 0.25f * fibre);
                    });
                case Kind.Lacquer:
                    return Paint(n, n, (u, v) =>
                    {
                        float peel = 0.6f * Value(u, v, 24, 71) + 0.4f * Value(u, v, 48, 72);
                        return (0.5f + 0.08f * (peel - 0.5f), 1, 0.5f + 0.06f * (Fbm(u, v, 3, 2, 73) - 0.5f));
                    });
                case Kind.Leaf:
                {
                    // Gold leaf: 4x4 squares, each its own shade, faint seams where they overlap, crackle in some.
                    var crackle = new Cells(14, 81, 0.95f);
                    return Paint(n, n, (u, v) =>
                    {
                        float x = u * 4, y = v * 4;
                        int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
                        float fx = x - i, fy = y - j;
                        float seam = Math.Max(1 - SmoothStep(0, 0.025f, Math.Min(fx, 1 - fx)), 1 - SmoothStep(0, 0.025f, Math.Min(fy, 1 - fy)));
                        var (c1, c2) = crackle.At(u, v);
                        float crack = (1 - SmoothStep(0, 0.05f, c2 - c1)) * (Hash(i & 3, j & 3, 82) > 0.55f ? 1 : 0);
                        float shade = Hash(i & 3, j & 3, 83);
                        float h = 0.5f + 0.05f * (Value(u, v, 32, 84) - 0.5f) - 0.12f * seam - 0.08f * crack;
                        return (h, 1 - 0.55f * seam - 0.6f * crack, 0.5f + 0.35f * (shade - 0.5f));
                    });
                }
                case Kind.Acrylic:
                    return Paint(n, n, (u, v) =>
                    {
                        float frost = Value(u, v, 128, 91) * 0.6f + Value(u, v, 64, 92) * 0.4f;
                        return (0.5f + 0.16f * (frost - 0.5f), 1, 0.5f + 0.5f * (Fbm(u, v, 3, 3, 93) - 0.5f));
                    });
                default:
                    return Paint(n, n, (u, v) =>
                    {
                        float nap = Value(u, v, 96, 101) * 0.5f + Value(u, v, 48, 102) * 0.5f;
                        return (0.5f + 0.2f * (nap - 0.5f), 1, 0.5f + 0.4f * (Fbm(u, v, 4, 3, 103) - 0.5f));
                    });
            }
        }

        // ---- Ink voids ------------------------------------------------------------------------------------------------

        private static Color32[]? _inkPainted;
        private static Texture2D? _inkVoids;

        /// <summary>The ink's speckle tile (R speckles, G fine breakup, B the press), 128x128, Repeat; sampled in canvas space.</summary>
        public static Texture2D InkVoids
        {
            get
            {
                if (_inkVoids != null) return _inkVoids;
                Color32[]? px;
                lock (Gate) px = _inkPainted;
                px ??= PaintInk();
                var t = new Texture2D(128, 128, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Album ink voids" };
                t.SetPixels32(px);
                t.Apply(true, true);
                return _inkVoids = t;
            }
        }

        private static Color32[] PaintInk() => Paint(128, 128, (u, v) =>
        {
            float speck = Value(u, v, 32, 201) * 0.55f + Value(u, v, 64, 202) * 0.45f;
            return (speck, Value(u, v, 48, 203), Fbm(u, v, 2, 3, 204));
        });

        // ---- Sprites and small textures (main thread, cached) -----------------------------------------------------------

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        /// <summary>A sprite painted from an alpha (or colour) function, cached by name; 9-sliced with <paramref name="border"/>.</summary>
        private static Sprite MakeSprite(string key, int w, int h, Func<float, float, Color> f, float border = 0)
        {
            if (Sprites.TryGetValue(key, out var s) && s != null) return s;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = f(x + 0.5f, y + 0.5f);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Album " + key };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            s.name = key;
            return Sprites[key] = s;
        }

        /// <summary>The turn-in bevel, 9-sliced: a 1 px light crest top and left, a soft dark fall bottom and right.</summary>
        public static Sprite Bevel(int width) => MakeSprite("bevel" + width, 4 * width + 4, 4 * width + 4, (x, y) =>
        {
            int n = 4 * width + 4;
            float left = x, right = n - x, bottom = y, top = n - y;
            float a = 0, c = 1;
            // Light on the top and left edges, dark on the bottom and right.
            float lit = Math.Max(SmoothStep(width, 0, top - 0.5f), SmoothStep(width, 0, left - 0.5f));
            float dark = Math.Max(SmoothStep(width, 0, bottom - 0.5f), SmoothStep(width, 0, right - 0.5f));
            if (top < 1.2f || left < 1.2f) { a = 0.30f; c = 1; }
            else if (lit > dark) { a = 0.12f * lit; c = 1; }
            else { a = 0.45f * dark; c = 0; }
            return new Color(c, c, c, a);
        }, width + 1);

        /// <summary>Wear: a lighter rub along the edges and corners, mottled, with a few seeded scuffs inside; 9-sliced.</summary>
        public static Sprite EdgeRub => MakeSprite("rub", 96, 96, (x, y) =>
        {
            float d = Math.Min(Math.Min(x, 96 - x), Math.Min(y, 96 - y));
            float corner = Math.Max(0, 1 - (float)Math.Sqrt(Math.Pow(Math.Min(x, 96 - x), 2) + Math.Pow(Math.Min(y, 96 - y), 2)) / 30);
            float mottle = Value(x / 96, y / 96, 12, 301);
            float a = SmoothStep(12, 0, d) * (0.25f + 0.75f * mottle * mottle) + corner * 0.7f;
            return new Color(1, 0.9f, 0.76f, Clamp01(a));
        }, 40);

        /// <summary>A tiled stitch: a 4 px dash and a 2 px gap (6 px along), the thread 1.5 px with its hole's shadow; wrap Repeat.</summary>
        public static Texture2D StitchDash
        {
            get
            {
                if (_stitch != null) return _stitch;
                const int w = 12, h = 8; // 2 texels per px
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float fx = (x + 0.5f) / 2, fy = (y + 0.5f) / 2 - 2; // px; thread centred
                        bool dash = fx >= 0.4f && fx <= 4.4f;
                        float thread = dash ? SmoothStep(1.0f, 0.55f, Math.Abs(fy)) : 0;
                        float hole = !dash && fx > 4.4f && fx < 5.6f ? SmoothStep(1.2f, 0.3f, Math.Abs(fy)) * 0.6f : 0;
                        // The thread is the tint (white); the holes are dark.
                        float a = Math.Max(thread, hole);
                        float c = thread >= hole ? 0.9f + 0.1f * (1 - Math.Abs(fy)) : 0;
                        px[y * w + x] = new Color(c, c, c, a);
                    }
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Album stitch" };
                t.SetPixels32(px);
                t.Apply(false, true);
                return _stitch = t;
            }
        }
        private static Texture2D? _stitch;

        /// <summary>
        /// A corner piece (the top-right corner of a board: the right angle at the top right), white on clear:
        /// <c>cloth</c> a plain tip, <c>cap</c> a metal cap with a rounded inner edge, <c>filigree</c> scrolls cut in,
        /// <c>riveted</c> a cap with two rivets.
        /// </summary>
        public static Sprite Corner(string style) => MakeSprite("corner-" + style, 64, 64, (x, y) =>
        {
            // From the corner (top right): a along the top edge, b down the side; inside the triangle a + b < 64.
            float a = 64 - x, b = 64 - y;
            float s = a + b;
            float edge = SmoothStep(64.5f, 62.5f, s);
            if (style == "cloth") return new Color(1, 1, 1, edge);
            float rounded = SmoothStep(60f, 56f, s - 0.18f * (float)Math.Abs(a - b));
            float shade = 0.86f + 0.14f * (1 - s / 64);
            float alpha = style == "cap" || style == "riveted" ? Math.Min(edge, rounded + 0.0f) : edge;
            if (style == "filigree")
            {
                // A scroll: two arcs cut through, and a fine inner line.
                float r1 = (float)Math.Sqrt((a - 22) * (a - 22) + (b - 22) * (b - 22));
                float cut = SmoothStep(1.6f, 0.4f, Math.Abs(r1 - 14)) * (s < 50 ? 1 : 0);
                float inner = SmoothStep(1.2f, 0.3f, Math.Abs(s - 46));
                alpha = edge * (1 - 0.85f * Math.Max(cut, inner));
                shade *= 1 - 0.1f * cut;
            }
            if (style == "riveted")
            {
                foreach (var (ra, rb) in new[] { (12f, 30f), (30f, 12f) })
                {
                    float r = (float)Math.Sqrt((a - ra) * (a - ra) + (b - rb) * (b - rb));
                    if (r < 5.5f) shade = r < 3.5f ? 1.15f - 0.08f * r : 0.62f;
                }
            }
            return new Color(Clamp01(shade), Clamp01(shade), Clamp01(shade), alpha);
        });

        /// <summary>A fleuron for a frame's corners: a four-petal flower with a dot, white on clear.</summary>
        public static Sprite Fleuron => MakeSprite("fleuron", 48, 48, (x, y) =>
        {
            float dx = x - 24, dy = y - 24;
            float r = (float)Math.Sqrt(dx * dx + dy * dy);
            double th = Math.Atan2(dy, dx);
            float petal = 13 + 9 * (float)Math.Cos(4 * th);
            float a = SmoothStep(petal + 1, petal - 1, r) * (r > 4.5f ? 1 : 0) + SmoothStep(3.5f, 2.5f, r);
            float hole = SmoothStep(1, 0, Math.Abs(r - (petal * 0.55f))) * 0.7f;
            return new Color(1, 1, 1, Clamp01(a) * (1 - hole));
        });

        /// <summary>A ring (an outline circle), white on clear.</summary>
        public static Sprite Ring => MakeSprite("ring", 96, 96, (x, y) =>
        {
            float r = (float)Math.Sqrt((x - 48) * (x - 48) + (y - 48) * (y - 48));
            return new Color(1, 1, 1, SmoothStep(2.4f, 1.2f, Math.Abs(r - 44)) + SmoothStep(1.4f, 0.6f, Math.Abs(r - 38)));
        });

        /// <summary>A filled disc, white on clear (stamp pips, rivets, the wax seal).</summary>
        public static Sprite Disc => MakeSprite("disc", 48, 48, (x, y) =>
        {
            float r = (float)Math.Sqrt((x - 24) * (x - 24) + (y - 24) * (y - 24));
            return new Color(1, 1, 1, SmoothStep(23.5f, 22f, r));
        });

        /// <summary>A sunburst: rays from the centre, white on clear.</summary>
        public static Sprite Rays => MakeSprite("rays", 128, 128, (x, y) =>
        {
            float dx = x - 64, dy = y - 64;
            float r = (float)Math.Sqrt(dx * dx + dy * dy);
            double th = Math.Atan2(dy, dx);
            float ray = SmoothStep(0.55f, 0.85f, (float)Math.Cos(24 * th) * 0.5f + 0.5f);
            return new Color(1, 1, 1, ray * SmoothStep(63, 56, r) * SmoothStep(16, 22, r));
        });

        /// <summary>A small four-pointed star, white on clear.</summary>
        public static Sprite Star => MakeSprite("star", 32, 32, (x, y) =>
        {
            float dx = Math.Abs(x - 16), dy = Math.Abs(y - 16);
            float d = (float)Math.Pow(Math.Pow(dx, 0.5) + Math.Pow(dy, 0.5), 2);
            return new Color(1, 1, 1, SmoothStep(15, 12, d));
        });

        /// <summary>A V-cut ribbon end (the bottom of a 10 px ribbon), white on clear; stretch it to the ribbon's width.</summary>
        public static Sprite RibbonEnd => MakeSprite("ribbon-end", 20, 24, (x, y) =>
        {
            // The V: the notch rises from the bottom middle.
            float notch = 10 - Math.Abs(x - 10);
            return new Color(1, 1, 1, SmoothStep(notch - 1, notch + 1, y));
        });

        /// <summary>A tiled diamond lattice (blind tooling or quilting), white lines on clear; wrap Repeat.</summary>
        public static Texture2D Lattice
        {
            get
            {
                if (_lattice != null) return _lattice;
                const int n = 64;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                        float a = Frac(u + v), b = Frac(u - v);
                        float line = Math.Max(SmoothStep(0.035f, 0.012f, Math.Abs(a - 0.5f)), SmoothStep(0.035f, 0.012f, Math.Abs(b - 0.5f)));
                        px[y * n + x] = new Color(1, 1, 1, line);
                    }
                var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, name = "Album lattice" };
                t.SetPixels32(px);
                t.Apply(true, true);
                return _lattice = t;
            }
        }
        private static Texture2D? _lattice;

        /// <summary>A zip's teeth, tiled along its length (8 px a tooth pair), white on clear; wrap Repeat.</summary>
        public static Texture2D ZipTeeth
        {
            get
            {
                if (_zip != null) return _zip;
                const int w = 16, h = 20;
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        // Alternating teeth from each side, interlocking in the middle.
                        bool upper = x < 8;
                        float tx = upper ? x : x - 8, ty = upper ? y - 10 : 10 - y;
                        float tooth = tx > 1 && tx < 7 && ty > -3 && ty < 8 ? 1 : 0;
                        float shade = 0.75f + 0.25f * (1 - Math.Abs(tx - 4) / 4);
                        px[y * w + x] = new Color(shade, shade, shade, tooth);
                    }
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Album zip" };
                t.SetPixels32(px);
                t.Apply(false, true);
                return _zip = t;
            }
        }
        private static Texture2D? _zip;

        /// <summary>A stamp's double border (outer 2 px, a 2 px gap, inner 1 px; corners 3 px), white on clear, 9-sliced.</summary>
        public static Sprite StampBorder => MakeSprite("stamp-border", 24, 24, (x, y) =>
        {
            float d = Math.Min(Math.Min(x, 24 - x), Math.Min(y, 24 - y));
            // Round the outer corners by 3 px.
            float cx = Math.Min(x, 24 - x), cy = Math.Min(y, 24 - y);
            if (cx < 3 && cy < 3 && (3 - cx) * (3 - cx) + (3 - cy) * (3 - cy) > 9.5f) return new Color(1, 1, 1, 0);
            float a = d < 2 ? 1 : d < 4 ? 0 : d < 5 ? 1 : 0;
            return new Color(1, 1, 1, a);
        }, 8);

        /// <summary>An unearned stamp's outline: a 1.5 px border dashed 3 on, 3 off, for a 64x42 stamp (painted at 2x), white on clear.</summary>
        public static Sprite DashedStamp => MakeSprite("stamp-dashed", 128, 84, (x, y) =>
        {
            float px = x / 2, py = y / 2; // stamp px
            bool edgeX = px < 1.5f || px > 62.5f, edgeY = py < 1.5f || py > 40.5f;
            if (!edgeX && !edgeY) return new Color(1, 1, 1, 0);
            float along = edgeY ? px : py;
            return new Color(1, 1, 1, (along % 6) < 3 ? 1 : 0);
        });

        /// <summary>The Road pocket's slip (JAK-45, ART 6): a rectangle with 4 px round corners, white on clear, 9-sliced.</summary>
        public static Sprite SlipCard => MakeSprite("slip-card", 16, 16, (x, y) =>
        {
            float cx = Math.Max(0, Math.Max(4 - x, x - 12)), cy = Math.Max(0, Math.Max(4 - y, y - 12));
            return new Color(1, 1, 1, SmoothStep(4.5f, 3.5f, (float)Math.Sqrt(cx * cx + cy * cy)));
        }, 5);

        /// <summary>The Road pocket's escutcheon (JAK-45, ART 6): a rounded 34x44 plate (painted at 2x) with two pin dots, white on clear (tint it brass).</summary>
        public static Sprite Escutcheon => MakeSprite("escutcheon", 68, 88, (x, y) =>
        {
            float dx = Math.Max(0, Math.Abs(x - 34) - 22), dy = Math.Max(0, Math.Abs(y - 44) - 32);
            float r = (float)Math.Sqrt(dx * dx + dy * dy);
            float a = SmoothStep(12.5f, 11f, r);
            // A soft bevel: lighter towards the top, a darker rim.
            float rim = SmoothStep(9f, 11.5f, r);
            float shade = 0.80f + 0.2f * (y / 88f) - 0.25f * rim;
            foreach (var py in new[] { 12f, 76f })
            {
                float pr = (float)Math.Sqrt((x - 34) * (x - 34) + (y - py) * (y - py));
                if (pr < 4.5f) shade = pr < 2.5f ? 1.1f : 0.55f;
            }
            return new Color(Clamp01(shade), Clamp01(shade), Clamp01(shade), a);
        });

        /// <summary>A keyhole (JAK-45, ART 6): a disc over a trapezoid, 14x22 (painted at 2x), white on clear (tint it near-black).</summary>
        public static Sprite Keyhole => MakeSprite("keyhole", 28, 44, (x, y) =>
        {
            float disc = SmoothStep(7.5f, 6.5f, (float)Math.Sqrt((x - 14) * (x - 14) + (y - 31) * (y - 31)));
            // The trapezoid: 6 px wide at the disc, 14 px at the foot (y up from the bottom).
            float half = 3 + 4 * Clamp01((30 - y) / 28f);
            float trap = y > 2 && y < 30 ? SmoothStep(half + 0.75f, half - 0.75f, Math.Abs(x - 14)) : 0;
            return new Color(1, 1, 1, Math.Max(disc, trap));
        });

        /// <summary>The Road page's route (JAK-45, UI 9.6): a 3 px dash 10 px long and an 8 px gap (2 texels per px), white on clear; wrap Repeat.</summary>
        public static Texture2D RouteDash
        {
            get
            {
                if (_route != null) return _route;
                const int w = 36, h = 6;
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) px[y * w + x] = new Color(1, 1, 1, x < 20 ? 1 : 0);
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Album route" };
                t.SetPixels32(px);
                t.Apply(false, true);
                return _route = t;
            }
        }
        private static Texture2D? _route;

        /// <summary>A soft drop shadow, 9-sliced (black, alpha falling off over 16 px).</summary>
        public static Sprite Shadow => MakeSprite("shadow", 64, 64, (x, y) =>
        {
            float d = Math.Min(Math.Min(x, 64 - x), Math.Min(y, 64 - y));
            return new Color(0, 0, 0, SmoothStep(0, 16, d));
        }, 24);

        // ---- Marbled endpapers (premium) --------------------------------------------------------------------------------

        private static readonly Dictionary<string, Texture2D> Marbles = new Dictionary<string, Texture2D>();

        /// <summary>
        /// A marbled endpaper in three inks (domain-warped noise combed into veins), 256x364, painted once per cover and kept.
        /// </summary>
        public static Texture2D Marbled(string key, Color a, Color b, Color c)
        {
            if (Marbles.TryGetValue(key, out var have) && have != null) return have;
            const int w = 256, h = 364;
            int seed = key.GetHashCode() & 0xffff;
            var px = Paint(w, h, (u, v) =>
            {
                // A combed pattern: thin stripes of the inks, pulled into waves by a comb and swirled by a warp, with dark
                // veins where two inks meet and a scatter of lighter drops.
                float y = v * 364f / 256f;
                float warp = Fbm(u, y * 0.7f, 3, 3, seed);
                float wave = (float)Math.Sin(y * Math.PI * 2 * 5 + warp * 6) * 0.035f + (float)Math.Sin(y * Math.PI * 2 * 17) * 0.008f;
                float x = u + wave + 0.18f * (warp - 0.5f);
                float stripe = Frac(x * 22);
                int ink = (int)Math.Floor(x * 22) & 3;
                float vein = SmoothStep(0.10f, 0.0f, Math.Min(stripe, 1 - stripe));
                float drop = SmoothStep(0.70f, 0.78f, Value(u, y * 0.7f, 20, seed + 5));
                return (ink / 3f, vein, drop);
            });
            var cols = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                int ink = (int)Math.Round(px[i].r / 255f * 3);
                float vein = px[i].g / 255f, drop = px[i].b / 255f;
                // The inks pulled toward the ground ink, so the paper reads as one quiet surface behind the bookplate.
                var col = Color.Lerp(a, ink == 1 ? b : ink == 3 ? c : a, 0.38f);
                col = Color.Lerp(col, Color.Lerp(a, Color.black, 0.4f), vein * 0.35f);
                col = Color.Lerp(col, Color.Lerp(c, a, 0.5f), drop * 0.25f);
                col.a = 1;
                cols[i] = col;
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Album marbled " + key };
            t.SetPixels32(cols);
            t.Apply(true, true);
            return Marbles[key] = t;
        }
    }
}
