using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The story screen's backdrops, one per place a scene plays in (<see cref="StoryPlaces"/>): the owner's
    /// art/backdrops/&lt;place&gt;.png (bus-0.png through bus-5.png for Kit) if it's there (the game's StreamingAssets/backdrops, copied by the build, or the repo's
    /// art/backdrops in the editor; fitted inside <see cref="ArtMax"/>, the largest display's size up to 3840 × 2160), else painted in code on a <see cref="BackdropCanvas"/> in the
    /// place's theme (the main street's navy and lamp gold; the Back Alley's brick, wet asphalt and neon, with
    /// <see cref="AlleyMaterials"/>' brick). Every backdrop is dim and soft (darkest where the name plate, the dialogue box and
    /// the portraits stand) so they draw over it and read; owner art is drawn at <see cref="ArtTint"/> for the same reason.
    ///
    /// Painting a place takes a few hundred milliseconds, so <see cref="Warm"/> paints missing places on a worker thread, one after
    /// another (one canvas alive at a time), and <see cref="Pump"/> uploads one finished place a frame on the main thread. A
    /// place asked for before it's ready is painted on the spot. Uploaded textures keep no CPU copy (about 2 MB of GPU each at
    /// 960 × 540, 8 MB at 1920 × 1080 on a 4K display; JAK-212); a small brightness map per place stays for the checks
    /// (<see cref="Brightness"/>). When a bigger display joins, a place already painted keeps its texture until a worker
    /// repaints it bigger (<see cref="PaintedFor"/>); the smaller one is destroyed once nothing draws it (<see cref="Sweep"/>).
    /// </summary>
    public static partial class StoryBackdrops
    {
        /// <summary>
        /// The painters' frame: half the 1920 × 1080 layout. Every painter draws in these units; the canvas is
        /// <see cref="PaintScale"/> pixels per unit (JAK-212: 960 × 540 at 1080p as before, 1920 × 1080 on a 4K display).
        /// </summary>
        public const int Width = 960, Height = 540;
        /// <summary>The brightness maps' size (one cell per 8 × 8 of the layout's units, whatever the canvas's size).</summary>
        private const int LumaW = 240, LumaH = 135;

        /// <summary>
        /// Canvas pixels per painter unit (JAK-212): <see cref="DisplayScale.Pixels"/> of the 960-unit frame (at most 2x, a
        /// multiple of 240 pixels wide, so it is a multiple of 0.25 and the canvas splits into whole brightness-map cells).
        /// 1 on a display at or under 1920 × 1080.
        /// </summary>
        internal static float PaintScale => (OldBackdropMutant ? Width : DisplayScale.Pixels(Width, 2f, LumaW)) / (float)Width;

        /// <summary>
        /// Owner art is fitted inside this (larger art is scaled down once, at load): the largest display's size in the layout's
        /// 16:9 box, between 1920 × 1080 and 3840 × 2160 (JAK-212, the 2x cap of owner decision 1: a 6K display gets 4K-size art,
        /// 33 MB a place, not 75; 1920 × 1080 before it, and with -texelmutant artcap).
        /// </summary>
        public static (int w, int h) ArtMax
        {
            get
            {
                if (ArtCapMutant) return (1920, 1080);
                float k = Mathf.Clamp(DisplayScale.Largest, 1f, 2f);
                return (Mathf.CeilToInt(1920 * k - 0.01f), Mathf.CeilToInt(1080 * k - 0.01f));
            }
        }

        /// <summary>-texelmutant oldbackdrop (the texel check's row must fail): painted backdrops 960 × 540 again, whatever the display.</summary>
        private static readonly bool OldBackdropMutant = TexelMutant("oldbackdrop");
        /// <summary>-texelmutant artcap: owner art capped at 1920 × 1080 again.</summary>
        private static readonly bool ArtCapMutant = TexelMutant("artcap");

        internal static bool TexelMutant(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-texelmutant" && args[i + 1] == name) return true;
            return false;
        }

        /// <summary>Owner art's tint (it may be brighter than the painted backdrops; the story keeps it dim).</summary>
        public static readonly Color ArtTint = new Color(0.62f, 0.62f, 0.62f, 1);

        private sealed class Painting
        {
            public Color32[] Pixels = Array.Empty<Color32>();
            public float[] Luma = Array.Empty<float>();
            public int W, H;
        }

        private static readonly Dictionary<string, Texture2D> Painted = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D?> Art = new Dictionary<string, Texture2D?>();
        /// <summary>Each place's brightness map, as drawn (art at its tint).</summary>
        private static readonly Dictionary<string, float[]> LumaOf = new Dictionary<string, float[]>();
        /// <summary>Places the worker has painted, waiting for <see cref="Pump"/>.</summary>
        private static readonly ConcurrentDictionary<string, Painting> Ready = new ConcurrentDictionary<string, Painting>();
        private static Task? _warming;
        private static Color[]? _brick;
        private static int _brickW, _brickH;

        /// <summary>The theme a place draws in: the alley's places the Back Alley's, the rest the main street's.</summary>
        public static UiTheme ThemeOf(string place) => StoryPlaces.IsAlley(place) ? UiTheme.BackAlley : UiTheme.MainStreet;

        // Every stage has its own art, fallback and brightness map. A single bus.png must never mask the upgrades.
        private static string Key(string place, int busStage) =>
            place == StoryPlaces.Bus ? $"bus-{Mathf.Clamp(busStage, 0, Road.MaxBusStage)}" : place;

        /// <summary>Story and Road share the same texture. The Road tab always shows it at full brightness.</summary>
        public static Texture2D Get(string place, int busStage = 0) => ArtFor(place, busStage) ?? PaintedFor(place, busStage);

        // The procedural bus was painted for the bright Road tab. Keep it dim behind story dialogue.
        private static readonly Color BusTint = new Color(0.35f, 0.35f, 0.35f, 1);
        public static Color StoryTint(string place, int busStage) =>
            ArtFor(place, busStage) != null ? ArtTint : place == StoryPlaces.Bus ? BusTint : Color.white;

        /// <summary>Where owner art is looked for: the game's StreamingAssets/backdrops, then the repo's art/backdrops (the editor).</summary>
        private static string[] ArtFolders => new[]
        {
            Path.Combine(Application.streamingAssetsPath, "backdrops"),
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "art", "backdrops")),
        };

        private static bool HasArtFile(string key)
        {
            if (DebugPaintedOnly.Contains(key)) return false;
            foreach (var folder in ArtFolders) if (File.Exists(Path.Combine(folder, key + ".png"))) return true;
            return false;
        }

        /// <summary>For checks (JAK-198): owner art files loaded, in all and while launch ran (0: none at launch).</summary>
        internal static int DebugLoads, DebugLoadsAtLaunch;
        /// <summary>"warmbackdrops" (-startupmutant): every place's art loaded at launch, as before JAK-198 (the row must fail).</summary>
        private static readonly bool WarmMutant = StartupLog.HasMutant("warmbackdrops");
        /// <summary>"skipbackdrops" (-startupmutant): a scene queue's places aren't loaded up front (the row must fail).</summary>
        internal static readonly bool SkipPreloadMutant = StartupLog.HasMutant("skipbackdrops");
        /// <summary>"brokenart" (-startupmutant, for -themecheck): every art file reads as broken, so those places have nothing ready (the theme check's backdrop row must fail).</summary>
        private static readonly bool BrokenArtMutant = StartupLog.HasMutant("brokenart");
        /// <summary>Set by <see cref="StoryScreen.Play"/> before its first load: a story has played this session.</summary>
        internal static bool AnyStoryPlayed;
        /// <summary>For checks: art files loaded before any story played (JAK-198: none, unless the warmbackdrops mutant).</summary>
        internal static readonly List<string> DebugLoadedBeforeStory = new List<string>();

        /// <summary>
        /// Loads these places' backdrops and brightness maps now (main thread), so a scene queue's first frame of each place has
        /// them, the text-contrast read included (JAK-198: a place is loaded the first time a scene needs it, not at launch).
        /// </summary>
        public static void Preload(IEnumerable<(string place, int busStage)> places)
        {
            if (SkipPreloadMutant) return;
            foreach (var (place, stage) in places) Get(place, stage);
        }

        /// <summary>For checks: whether a place (stage 0) has an owner art file.</summary>
        internal static bool DebugHasArt(string place) => HasArtFile(Key(place, 0));

        /// <summary>For checks: whether a load of a place's art (stage 0) was tried yet (never loads).</summary>
        internal static bool DebugArtTried(string place) => Art.ContainsKey(Key(place, 0));

        /// <summary>For checks: loads a place's art now (stage 0) and says whether the art and its brightness map are there.</summary>
        internal static bool DebugLoadArt(string place)
        {
            var key = Key(place, 0);
            return ArtFor(place, 0) != null && LumaOf.ContainsKey(key);
        }

        /// <summary>For checks: whether a place's painted backdrop is ready, uploaded or done on the worker (never paints).</summary>
        internal static bool DebugPaintedReady(string place)
        {
            var key = Key(place, 0);
            return Painted.ContainsKey(key) || Ready.ContainsKey(key);
        }

        /// <summary>For checks: whether a place's backdrop and its brightness map are in memory now (never loads).</summary>
        internal static bool DebugLoaded(string place, int busStage = 0)
        {
            var key = StoryPlaces.IsKnown(place) ? Key(place, busStage) : StoryPlaces.ShopFloor;
            return ((Art.TryGetValue(key, out var art) && art != null) || Painted.ContainsKey(key)) && LumaOf.ContainsKey(key);
        }

        /// <summary>Inspect the warm-up without triggering a file load or a synchronous paint.</summary>
        internal static bool IsReady(string place)
        {
            var key = Key(place, 0);
            return (Art.TryGetValue(key, out var art) && art != null)
                || (Painted.TryGetValue(key, out var painted) && painted != null) || Ready.ContainsKey(key);
        }

        /// <summary>Starts painting every place without art on a worker thread (main thread; once).</summary>
        public static void Warm()
        {
            if (_warming != null) return;
            Prepare();
            var places = new List<string>();
            // (JAK-198: whether a place has art is a file check; the art itself loads when a scene first needs it, Preload. The
            // -startupmutant warmbackdrops loads every place's art here, as before.)
            foreach (var place in StoryPlaces.Known)
                if ((WarmMutant ? ArtFor(place, 0) == null : !HasArtFile(Key(place, 0))) && !Painted.ContainsKey(Key(place, 0))) places.Add(place);
            float k = PaintScale; // (read here: DisplayScale reads Unity's screen, main thread only)
            _warming = Task.Run(() =>
            {
                foreach (var place in places)
                {
                    var key = Key(place, 0);
                    if (Ready.ContainsKey(key)) continue;
                    try { Offer(key, PaintNow(place, 0, k)); }
                    catch (Exception e) { UnityEngine.Debug.LogWarning($"story backdrop {place}: {e.Message}"); }
                }
            });
        }

        /// <summary>
        /// A worker's painting for <see cref="Pump"/>: kept unless a wider one is already waiting (JAK-212: Warm, still painting
        /// places at the old size, must not replace a regrow's bigger painting, which would be thrown away and painted again).
        /// </summary>
        private static void Offer(string key, Painting painting)
        {
            Ready.AddOrUpdate(key, painting, (_, waiting) => waiting.W > painting.W ? waiting : painting);
        }



        /// <summary>Uploads one place the worker finished (main thread, each frame; a few milliseconds when there's one).</summary>
        public static void Pump()
        {
            Sweep();
            if (Ready.IsEmpty) return;
            foreach (var place in Ready.Keys)
            {
                if (!Ready.TryRemove(place, out var painting)) continue;
                bool smaller = !Painted.TryGetValue(place, out var current) || current == null || current.width < painting.W;
                if (smaller && painting.W >= WantWidth(place)) Upload(place, painting);
                return;
            }
        }

        /// <summary>Places a worker is repainting bigger (a bigger display joined); the old texture is shown meanwhile.</summary>
        private static readonly ConcurrentDictionary<string, bool> Regrowing = new ConcurrentDictionary<string, bool>();
        /// <summary>Textures a bigger repaint replaced, destroyed by <see cref="Sweep"/> once no RawImage holds them.</summary>
        private static readonly List<Texture2D> Retired = new List<Texture2D>();
        private static float _nextSweep;

        /// <summary>
        /// Destroys replaced backdrops that nothing draws any more (main thread, from <see cref="Pump"/>; at most once a second,
        /// and only while one is waiting). Safe: a texture is destroyed only when no RawImage, shown or hidden, refers to it,
        /// and the cache no longer hands it out, so nothing can draw it again.
        /// </summary>
        private static void Sweep()
        {
            if (Retired.Count == 0 || Time.unscaledTime < _nextSweep) return;
            _nextSweep = Time.unscaledTime + 1;
            var held = new HashSet<Texture>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.texture != null) held.Add(r.texture);
            for (int i = Retired.Count - 1; i >= 0; i--)
            {
                var t = Retired[i];
                if (t != null && held.Contains(t)) continue;
                if (t != null) UnityEngine.Object.Destroy(t);
                Retired.RemoveAt(i);
                DebugRetiredDestroyed++;
            }
        }

        /// <summary>For checks: replaced backdrops waiting for <see cref="Sweep"/>, and how many it has destroyed.</summary>
        internal static int DebugRetiredWaiting => Retired.Count;
        internal static int DebugRetiredDestroyed;
        /// <summary>For checks: whether a place is being repainted bigger on a worker.</summary>
        /// <summary>For checks: the last regrow's start and end, in ms after it was asked for (its worker's own clock).</summary>
        internal static double DebugRegrowStartedMs, DebugRegrowDoneMs;

        internal static bool DebugRegrowing(string place) => Regrowing.ContainsKey(Key(place, 0));

        /// <summary>The painted backdrop (never the art): the worker's if it's done, else painted now.</summary>
        private static Texture2D PaintedFor(string place, int busStage)
        {
            if (!StoryPlaces.IsKnown(place)) place = StoryPlaces.ShopFloor;
            var key = Key(place, busStage);
            int want = WantWidth(key);
            // (JAK-212: kept while it is as wide as the largest display asks for. When a bigger display joins, the place is
            // repainted bigger on a worker and the old one shown meanwhile; Pump swaps the new one in, Sweep frees the old.)
            if (Painted.TryGetValue(key, out var done) && done != null)
            {
                if (done.width >= want) return done;
                if (Ready.TryRemove(key, out var bigger) && bigger.W >= want) return Upload(key, bigger);
                if (Regrowing.TryAdd(key, true))
                {
                    Prepare();
                    float k = PaintScale; // (main thread)
                    // (JAK-212: on a thread of its own, not the pool, so busy pool threads (card-picture loads) can never hold it
                    // back. The check's 8 to 10 s readings were its own clock, not this: see the growth row.)
                    var asked = System.Diagnostics.Stopwatch.StartNew();
                    LaunchWorker.Start($"backdrop regrow {place}", () =>
                    {
                        DebugRegrowStartedMs = asked.Elapsed.TotalMilliseconds;
                        try { Offer(key, PaintNow(place, busStage, k)); }
                        catch (Exception e) { UnityEngine.Debug.LogWarning($"story backdrop {place}: {e.Message}"); }
                        finally { DebugRegrowDoneMs = asked.Elapsed.TotalMilliseconds; Regrowing.TryRemove(key, out _); }
                        return true;
                    });
                }
                return done;
            }
            if (!Ready.TryRemove(key, out var painting) || painting.W < want)
            {
                Prepare();
                painting = PaintNow(place, busStage, PaintScale);
            }
            return Upload(key, painting);
        }

        /// <summary>The canvas width a place's painting should have now (the bus is painted by RoadArt, at 960 always).</summary>
        private static int WantWidth(string key) => key.StartsWith(StoryPlaces.Bus + "-", StringComparison.Ordinal) ? Width : Mathf.RoundToInt(Width * PaintScale);

        /// <summary>For checks: release either kind of backdrop so the next show loads or paints it cold.</summary>
        public static void DebugForget(string place)
        {
            var key = Key(place, 0);
            if (Painted.TryGetValue(key, out var texture)) UnityEngine.Object.Destroy(texture);
            if (Art.TryGetValue(key, out var art) && art != null) UnityEngine.Object.Destroy(art);
            Painted.Remove(key);
            Art.Remove(key);
            Ready.TryRemove(key, out _);
            LumaOf.Remove(key);
        }

        /// <summary>
        /// The mean brightness (Rec. 709 luma, 0..1) of a place's backdrop over a box of the 1920 × 1080 layout, as drawn (owner
        /// art at <see cref="ArtTint"/>), from its brightness map.
        /// </summary>
        public static float? Brightness(string place, float x, float y, float w, float h, int busStage = 0)
        {
            Get(place, busStage);
            if (!LumaOf.TryGetValue(StoryPlaces.IsKnown(place) ? Key(place, busStage) : StoryPlaces.ShopFloor, out var luma)) return null;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(x / 1920 * LumaW), 0, LumaW - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((x + w) / 1920 * LumaW), x0 + 1, LumaW);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(y / 1080 * LumaH), 0, LumaH - 1), y1 = Mathf.Clamp(Mathf.CeilToInt((y + h) / 1080 * LumaH), y0 + 1, LumaH);
            double sum = 0;
            for (int cy = y0; cy < y1; cy++)
                for (int cx = x0; cx < x1; cx++) sum += luma[cy * LumaW + cx];
            return (float)(sum / ((x1 - x0) * (y1 - y0)));
        }

        /// <summary>What painting needs from Unity, read on the main thread first: the alley's brick pixels, the themes' colors.</summary>
        private static void Prepare()
        {
            if (_brick != null) return;
            var brick = AlleyMaterials.Brick;
            _brick = brick.GetPixels();
            _brickW = brick.width;
            _brickH = brick.height;
            _ = UiTheme.BackAlley.Base;
            _ = UiTheme.NeonCyan;
        }

        /// <summary>For checks: how long this thread's last paint took (ms), and its canvas size (per thread: a worker's paint never
        /// overwrites the main thread's).</summary>
        [ThreadStatic] internal static double DebugLastPaintMs;
        [ThreadStatic] internal static (int w, int h) DebugLastPaintSize;

        /// <summary>Paints a place (any thread) at <paramref name="k"/> canvas pixels per unit: its pixels and brightness map.</summary>
        private static Painting PaintNow(string place, int busStage, float k)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // (Kit's bus is RoadArt's, on its own 960 × 540 canvas.)
            var canvas = place == StoryPlaces.Bus ? RoadArt.Bus(busStage) : Paint(place, k).Px;
            var painting = new Painting { Pixels = canvas.ToPixels(), Luma = canvas.Luma(LumaW, LumaH), W = canvas.W, H = canvas.H };
            DebugLastPaintMs = watch.Elapsed.TotalMilliseconds;
            DebugLastPaintSize = (canvas.W, canvas.H);
            if (place == StoryPlaces.Bus)
                for (int i = 0; i < painting.Luma.Length; i++) painting.Luma[i] *= BusTint.r;
            return painting;
        }

        private static Texture2D Upload(string place, Painting painting)
        {
            var texture = new Texture2D(painting.W, painting.H, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Backdrop " + place,
            };
            texture.SetPixels32(painting.Pixels);
            texture.Apply(false, true); // no CPU copy kept
            LumaOf[place] = painting.Luma;
            if (Painted.TryGetValue(place, out var old) && old != null && old != texture) Retired.Add(old); // (a smaller one: Sweep frees it)
            return Painted[place] = texture;
        }

        private static Texture2D? ArtFor(string place, int busStage)
        {
            var key = Key(place, busStage);
            if (Art.TryGetValue(key, out var cached)) return cached;
            Texture2D? texture = null;
            if (DebugPaintedOnly.Contains(key)) return Art[key] = null;
            foreach (var folder in DebugArtFolder != null ? ArtFolders.Prepend(DebugArtFolder) : ArtFolders)
            {
                var path = Path.Combine(folder, key + ".png");
                if (!File.Exists(path)) continue;
                if (BrokenArtMutant) continue;
                if (StartupLog.Active) DebugLoadsAtLaunch++;
                DebugLoads++;
                if (!AnyStoryPlayed) DebugLoadedBeforeStory.Add(key);
                byte[] bytes;
                try { bytes = File.ReadAllBytes(path); }
                catch (IOException) { continue; }                 // locked or unreadable: the painted one stands in
                catch (UnauthorizedAccessException) { continue; }
                var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                if (!loaded.LoadImage(bytes)) { UnityEngine.Object.Destroy(loaded); continue; }
                if (place == StoryPlaces.Bus && busStage >= 2) RoadArt.PrintBusSign(loaded);
                texture = FitArt(key, loaded);
                break;
            }
            return Art[key] = texture;
        }

        /// <summary>
        /// Owner art, kept lean: its brightness map read (at <see cref="ArtTint"/>), scaled down inside <see cref="ArtMax"/> if it's
        /// larger (a new texture; the big one freed; smaller art is never scaled up), and its CPU copy dropped.
        /// </summary>
        private static Texture2D FitArt(string place, Texture2D loaded)
        {
            var luma = new float[LumaW * LumaH];
            for (int cy = 0; cy < LumaH; cy++)
                for (int cx = 0; cx < LumaW; cx++)
                {
                    var c = loaded.GetPixelBilinear((cx + 0.5f) / LumaW, 1 - (cy + 0.5f) / LumaH);
                    luma[cy * LumaW + cx] = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) * ArtTint.r;
                }
            LumaOf[place] = luma;
            var (maxW, maxH) = ArtMax;
            if (loaded.width <= maxW && loaded.height <= maxH)
            {
                loaded.name = "Backdrop art " + place;
                loaded.Apply(false, true);
                return loaded;
            }
            float scale = Mathf.Min((float)maxW / loaded.width, (float)maxH / loaded.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(loaded.width * scale)), h = Mathf.Max(1, Mathf.RoundToInt(loaded.height * scale));
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) pixels[y * w + x] = loaded.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h);
            var fitted = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Backdrop art " + place };
            fitted.SetPixels32(pixels);
            fitted.Apply(false, true);
            Shrunk.Add(fitted.GetInstanceID());
            UnityEngine.Object.Destroy(loaded);
            return fitted;
        }

        /// <summary>The painter's scale for this paint (each painter makes its canvas through <see cref="NewCanvas"/>).</summary>
        [ThreadStatic] private static float _k;

        private static Sketch NewCanvas(Color fill) => new Sketch(_k > 0 ? _k : 1, fill);

        private static Sketch Paint(string place, float k)
        {
            _k = k;
            try
            {
                switch (place)
                {
                    case StoryPlaces.ShopNight: return ShopNight();
                    case StoryPlaces.Corkboard: return Corkboard();
                    case StoryPlaces.CorkboardTop: return Corkboard(swapped: true);
                    case StoryPlaces.BackRoom: return BackRoom();
                    case StoryPlaces.Library: return LibraryShelves();
                    case StoryPlaces.EveryEra: return EveryEraStage();
                    case StoryPlaces.Hall: return Hall();
                    case StoryPlaces.Alley: return AlleyWall();
                    case StoryPlaces.Basement: return Basement();
                    case StoryPlaces.Van: return Van();
                    case StoryPlaces.Depot: return Depot();
                    default: return ShopFloor();
                }
            }
            finally { _k = 0; }
        }

        /// <summary>For checks: a place painted now at <paramref name="k"/> pixels per unit (rows bottom-up, as Unity has them), never cached.</summary>
        internal static (Color32[] pixels, int w, int h) DebugPaint(string place, float k)
        {
            Prepare();
            var p = PaintNow(place, 0, k);
            return (p.Pixels, p.W, p.H);
        }

        /// <summary>For checks: whether a texture is a place's owner art as loaded (art files are allowed soft: new art is deferred).</summary>
        internal static bool DebugIsArt(Texture texture)
        {
            foreach (var art in Art.Values) if (art != null && art == texture) return true;
            return false;
        }

        /// <summary>For checks: whether a texture is owner art that was shrunk at load (then it is not allowed soft).</summary>
        internal static bool DebugArtShrunk(Texture texture) => texture != null && Shrunk.Contains(texture.GetInstanceID());
        private static readonly HashSet<int> Shrunk = new HashSet<int>();

        /// <summary>For checks: whether a texture is a painted backdrop this session made.</summary>
        internal static bool DebugIsPainted(Texture texture)
        {
            foreach (var t in Painted.Values) if (t != null && t == texture) return true;
            return false;
        }

        /// <summary>For checks: a folder searched for art before the game's own (the texel check's big filler file), or null.</summary>
        internal static string? DebugArtFolder;
        /// <summary>For checks: places whose art files are passed over, so their painted backdrop shows.</summary>
        internal static readonly HashSet<string> DebugPaintedOnly = new HashSet<string>();

        /// <summary>
        /// A backdrop canvas in the painters' units (960 × 540): every position and length times <see cref="K"/>, so a painting
        /// at 2x is the 1x picture with twice the pixels (the edges' one-pixel softening, the noise's pixel grain and the
        /// finish's 3 × 3 blur stay a pixel wide, so it is sharper, not different). At K 1 every call is the canvas's own.
        /// </summary>
        private sealed class Sketch
        {
            public readonly BackdropCanvas Px;
            public readonly float K;

            public Sketch(float k, Color fill)
            {
                K = k;
                Px = new BackdropCanvas(Mathf.RoundToInt(Width * k), Mathf.RoundToInt(Height * k), fill);
            }

            private Vector2[] S(Vector2[] pts)
            {
                if (K == 1) return pts;
                var o = new Vector2[pts.Length];
                for (int i = 0; i < pts.Length; i++) o[i] = pts[i] * K;
                return o;
            }

            public void Band(float y0, float y1, Color top, Color bottom) => Px.Band(y0 * K, y1 * K, top, bottom);
            public void Rect(float x, float y, float w, float h, Color top, Color bottom, float alpha = 1) => Px.Rect(x * K, y * K, w * K, h * K, top, bottom, alpha);
            public void Rect(float x, float y, float w, float h, Color c, float alpha = 1) => Px.Rect(x * K, y * K, w * K, h * K, c, c, alpha);
            public void Poly(Color c, float alpha, bool light, params Vector2[] pts) => Px.Poly(c, alpha, light, S(pts));
            public void Poly(Color c, float alpha, params Vector2[] pts) => Px.Poly(c, alpha, false, S(pts));
            public void Turned(float cx, float cy, float w, float h, float degrees, Color c, float alpha = 1) => Px.Turned(cx * K, cy * K, w * K, h * K, degrees, c, alpha);
            public void Disc(float cx, float cy, float r, Color c, float alpha = 1) => Px.Disc(cx * K, cy * K, r * K, c, alpha);
            public void Ring(float cx, float cy, float r, float width, Color c, float alpha = 1) => Px.Ring(cx * K, cy * K, r * K, width * K, c, alpha);
            public void Line(float x0, float y0, float x1, float y1, float width, Color c, float alpha = 1, bool light = false) =>
                Px.Line(x0 * K, y0 * K, x1 * K, y1 * K, width * K, c, alpha, light);
            public void Glow(float cx, float cy, float r, Color c, float strength) => Px.Glow(cx * K, cy * K, r * K, c, strength);
            public void Beam(float x, float y0, float topHalf, float y1, float bottomHalf, Color c, float strength) =>
                Px.Beam(x * K, y0 * K, topHalf * K, y1 * K, bottomHalf * K, c, strength);
            public void Tile(Color[] texture, int texW, int texH, float x, float y, float w, float h, float tileW, float tileH, Color tint, float alpha = 1) =>
                Px.Tile(texture, texW, texH, x * K, y * K, w * K, h * K, tileW * K, tileH * K, tint, alpha);
            // (The noise is sampled at the same layout places: its scale in pixels grows with K.)
            public void Grain(float x, float y, float w, float h, float amount, float scale, float seed) => Px.Grain(x * K, y * K, w * K, h * K, amount, scale * K, seed);
            public void Shade(float y0, float y1, float from, float to) => Px.Shade(y0 * K, y1 * K, from, to);
            public void Shadow(float cx, float cy, float rx, float ry, float strength) => Px.Shadow(cx * K, cy * K, rx * K, ry * K, strength);
            public void Finish(float vignette, float brightness) => Px.Finish(vignette, brightness);
        }

        // ---- Shared pieces -------------------------------------------------------------------------------------------

        /// <summary>A "#RRGGBB" color, parsed here (painting runs off the main thread, away from Unity's parser).</summary>
        private static Color H(string hex)
        {
            int v = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1);
        }
        private static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1);

        /// <summary>
        /// A shelf's run of binders standing on a plank at <paramref name="baseY"/>, spines in muted year colors (as the
        /// Library's covers: around the wheel), some with a brass label; a gap of one spine wide at <paramref name="gapAt"/>
        /// (x; -1 for none).
        /// </summary>
        private static void Binders(Sketch c, float x0, float x1, float baseY, float tall, int seed, float sat, float val, float gapAt = -1)
        {
            var rng = new System.Random(seed);
            float x = x0;
            int k = 0;
            while (x < x1 - 10)
            {
                float w = 13 + rng.Next(0, 9);
                float h = tall * (0.82f + (float)rng.NextDouble() * 0.18f);
                if (gapAt >= 0 && x <= gapAt && x + w > gapAt) { x += w + 3; k++; continue; }
                var cover = Color.HSVToRGB(Mathf.Repeat((seed * 0.13f) + k * 0.083f, 1), sat, val * (0.8f + (float)rng.NextDouble() * 0.3f));
                c.Rect(x, baseY - h, w, h, cover, Dim(cover, 0.7f));
                c.Rect(x, baseY - h, 2, h, Dim(cover, 1.35f), 0.5f);           // the spine's lit edge
                if (rng.Next(3) == 0) c.Rect(x + 3, baseY - h * 0.7f, w - 6, 7, H("#B8862B"), 0.55f); // a brass label
                x += w + 1 + (rng.Next(5) == 0 ? 3 : 0);
                k++;
            }
        }

        /// <summary>A plank: the shelf's top, its lit edge, its shadow under.</summary>
        private static void Plank(Sketch c, float x0, float x1, float y, Color wood)
        {
            c.Rect(x0, y, x1 - x0, 9, wood, Dim(wood, 0.7f));
            c.Rect(x0, y, x1 - x0, 1.5f, Dim(wood, 1.5f), 0.6f);
            c.Rect(x0, y + 9, x1 - x0, 6, Color.black, 0.35f);
        }

        /// <summary>A lamp hanging on a cord from the ceiling: its shade, the bulb's glow and the light falling under it.</summary>
        private static void Pendant(Sketch c, float x, float y, Color shade, Color light, float strength, float fall)
        {
            c.Line(x, 0, x, y - 8, 1.5f, H("#05070B"), 0.9f);
            c.Poly(shade, 1, new Vector2(x - 8, y - 9), new Vector2(x + 8, y - 9), new Vector2(x + 22, y + 6), new Vector2(x - 22, y + 6));
            c.Glow(x, y + 7, 60, light, strength * 0.7f);
            c.Rect(x - 14, y + 4, 28, 3, light, 0.8f);
            c.Beam(x, y + 6, 20, y + fall, fall * 0.55f, light, strength * 0.16f);
        }

        /// <summary>Tiny dot-matrix digits and capitals (3 × 5) for boards and signs: each lit dot a square <paramref name="dot"/> wide.</summary>
        private static void Dots(Sketch c, float x, float y, string text, float dot, Color on, float strength)
        {
            foreach (char ch in text.ToUpperInvariant())
            {
                if (Glyphs.TryGetValue(ch, out var rows))
                    for (int r = 0; r < 5; r++)
                        for (int col = 0; col < 3; col++)
                            if (rows[r][col] == '#')
                            {
                                c.Rect(x + col * dot, y + r * dot, dot * 0.8f, dot * 0.8f, on, 0.9f);
                                c.Glow(x + col * dot + dot * 0.4f, y + r * dot + dot * 0.4f, dot * 1.6f, on, strength * 0.25f);
                            }
                x += dot * 4;
            }
        }

        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['0'] = new[] { "###", "#.#", "#.#", "#.#", "###" }, ['1'] = new[] { ".#.", "##.", ".#.", ".#.", "###" },
            ['2'] = new[] { "###", "..#", "###", "#..", "###" }, ['3'] = new[] { "###", "..#", ".##", "..#", "###" },
            ['4'] = new[] { "#.#", "#.#", "###", "..#", "..#" }, ['5'] = new[] { "###", "#..", "###", "..#", "###" },
            ['6'] = new[] { "###", "#..", "###", "#.#", "###" }, ['7'] = new[] { "###", "..#", ".#.", ".#.", ".#." },
            ['8'] = new[] { "###", "#.#", "###", "#.#", "###" }, ['9'] = new[] { "###", "#.#", "###", "..#", "###" },
            ['A'] = new[] { ".#.", "#.#", "###", "#.#", "#.#" }, ['C'] = new[] { "###", "#..", "#..", "#..", "###" },
            ['D'] = new[] { "##.", "#.#", "#.#", "#.#", "##." }, ['E'] = new[] { "###", "#..", "##.", "#..", "###" },
            ['I'] = new[] { "###", ".#.", ".#.", ".#.", "###" }, ['L'] = new[] { "#..", "#..", "#..", "#..", "###" },
            ['M'] = new[] { "#.#", "###", "###", "#.#", "#.#" }, ['N'] = new[] { "##.", "#.#", "#.#", "#.#", "#.#" },
            ['O'] = new[] { "###", "#.#", "#.#", "#.#", "###" }, ['P'] = new[] { "###", "#.#", "###", "#..", "#.." },
            ['R'] = new[] { "##.", "#.#", "##.", "#.#", "#.#" }, ['S'] = new[] { "###", "#..", "###", "..#", "###" },
            ['T'] = new[] { "###", ".#.", ".#.", ".#.", ".#." }, ['U'] = new[] { "#.#", "#.#", "#.#", "#.#", "###" },
            ['W'] = new[] { "#.#", "#.#", "###", "###", "#.#" }, ['Y'] = new[] { "#.#", "#.#", ".#.", ".#.", ".#." },
            ['B'] = new[] { "##.", "#.#", "##.", "#.#", "##." }, ['F'] = new[] { "###", "#..", "##.", "#..", "#.." },
            ['G'] = new[] { "###", "#..", "#.#", "#.#", "###" }, ['H'] = new[] { "#.#", "#.#", "###", "#.#", "#.#" },
            ['K'] = new[] { "#.#", "#.#", "##.", "#.#", "#.#" },
            ['-'] = new[] { "...", "...", "###", "...", "..." }, [' '] = new[] { "...", "...", "...", "...", "..." },
        };
    }
}
