using System;
using System.Threading;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-212: the screen's scale against the 1920 x 1080 layout, in one place, for everything that makes a texture for the
    /// screen (card faces, portraits, painted backdrops and mats, small code-made shapes). <see cref="Current"/> is this window's,
    /// <see cref="Largest"/> the largest connected display's (for textures made once and kept: the window may move there).
    /// <para>
    /// `-displaypx WxH` (a check run, the editor, a development build or `-dev`; read before anything is painted) makes every
    /// reader size as if the display were W x H pixels, so a check in an ordinary window can see what a 4K screen would ask for.
    /// </para>
    /// <para>
    /// Any thread may read it (a launch worker sizes the space mats it paints): off the main thread it gives the values the
    /// main thread last read, since Unity's screen can only be asked there.
    /// </para>
    /// </summary>
    public static class DisplayScale
    {
        private static int _mainThread = -1;
        private static float _current = 1, _largest = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            _mainThread = Thread.CurrentThread.ManagedThreadId;
            _ = Largest; // (reads -displaypx and the displays now, before anything is painted)
        }

        private static bool OffMain => _mainThread >= 0 && Thread.CurrentThread.ManagedThreadId != _mainThread;

        /// <summary>Screen pixels per layout unit: min(Screen.width / 1920, Screen.height / 1080), or the pretend display's.</summary>
        public static float Current
        {
            get
            {
                if (Debug is (int w, int h)) return Mathf.Min(w / 1920f, h / 1080f);
                if (OffMain) return _current;
                return _current = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            }
        }

        /// <summary>The same over every connected display (the largest), for textures made once and kept. Never below Current.</summary>
        public static float Largest
        {
            get
            {
                if (Debug is (int dw, int dh)) return Mathf.Min(dw / 1920f, dh / 1080f);
                if (OffMain) return _largest;
                // (As Portraits.MaxPixels read it before JAK-212: the widest and the tallest of the screen and every display.)
                int w = Mathf.Max(Screen.currentResolution.width, Screen.width), h = Mathf.Max(Screen.currentResolution.height, Screen.height);
                foreach (var d in Display.displays)
                {
                    w = Mathf.Max(w, d.systemWidth);
                    h = Mathf.Max(h, d.systemHeight);
                }
                return _largest = Mathf.Max(Current, Mathf.Min(w / 1920f, h / 1080f));
            }
        }

        private static bool _read;
        private static (int w, int h)? _debug;

        /// <summary>Set by -displaypx WxH: every reader then sizes as if the display were W x H pixels. Null clears it.</summary>
        internal static (int w, int h)? Debug
        {
            get
            {
                if (!_read) { _read = true; _debug = FromArgs(); }
                return _debug;
            }
            set { _read = true; _debug = value; }
        }

        /// <summary>
        /// A texture size for <paramref name="units"/> layout units: units x min(Largest, cap), rounded up to a multiple of
        /// <paramref name="step"/>. Never below units x 1 (a screen at or under 1920 x 1080 gets exactly what it got before).
        /// </summary>
        public static int Pixels(float units, float cap = 2f, int step = 4)
        {
            float scale = PixelsMutant ? 1f : Mathf.Clamp(Largest, 1f, Mathf.Max(1f, cap));
            int px = Mathf.CeilToInt(units * scale - 0.001f);
            step = Math.Max(1, step);
            return (px + step - 1) / step * step;
        }

        /// <summary>-texelmutant pixels1x: <see cref="Pixels"/> gives the 1x size on every display (the texel check's painted rows must fail).</summary>
        private static readonly bool PixelsMutant = HasTexelMutant("pixels1x");

        private static bool HasTexelMutant(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-texelmutant" && args[i + 1] == name) return true;
            return false;
        }

        /// <summary>The whole factor for small shapes made at a multiple of their size: ceil(min(Largest, cap)), at least 1.</summary>
        public static int Whole(float cap = 2f) => Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(Largest, cap) - 0.001f));

        /// <summary>-displaypx WxH from the command line, where debug flags are honoured (null otherwise or when malformed).</summary>
        private static (int w, int h)? FromArgs()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-displaypx");
            if (at < 0) return null;
            if (at + 1 >= args.Length)
            {
                UnityEngine.Debug.LogWarning("-displaypx: can't read \"\" (no size after it; want WxH, e.g. 3840x2160); ignored");
                return null;
            }
            var parts = args[at + 1].ToLowerInvariant().Split('x');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h) || w < 320 || h < 180 || w > 16384 || h > 16384)
            {
                UnityEngine.Debug.LogWarning($"-displaypx: can't read \"{args[at + 1]}\" (want WxH, e.g. 3840x2160); ignored");
                return null;
            }
            bool allowed = Application.isEditor || UnityEngine.Debug.isDebugBuild || Array.IndexOf(args, "-dev") >= 0 || DuelController.IsCheckRun;
            if (!allowed)
            {
                UnityEngine.Debug.LogWarning("-displaypx: only for check runs, the editor, a development build or -dev; ignored");
                return null;
            }
            UnityEngine.Debug.Log($"display scale: -displaypx {w}x{h} (scale {Mathf.Min(w / 1920f, h / 1080f):0.###})");
            return (w, h);
        }
    }
}
