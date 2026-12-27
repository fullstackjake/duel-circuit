using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-108: where launch time goes, in every build's player log (no flag). <see cref="Mark"/> logs
    /// "startup: &lt;step&gt; +&lt;ms since the previous mark&gt; ms (&lt;ms since the first mark&gt; ms)", timed by one
    /// <see cref="Stopwatch"/> (real time: checks run at high game speed, and Time.unscaledTime already reads about 2 s on the
    /// first Update). <see cref="Part"/> logs a timed piece inside a step on its own line (the picture folders' listing, the
    /// fonts' first glyphs); <see cref="AddTime"/> sums a cost spread over several steps, logged once at the end.
    /// <para>The end of launch is this class's own driver (a hidden object made at load, so it runs even if DuelController.Start
    /// threw part-way): "first frame" at the end of the frame in which "Start done" was marked, then the summary on the next
    /// Update (or, the title not shown yet, up to 5 Updates later); without a rendered frame, 60 Updates or 5 s of real time
    /// after "Start done"; without "Start done", <see cref="CutOffMs"/> after the first mark. Since JAK-197 DuelController.Start
    /// is a coroutine and frames are drawn during launch (the loading screen): "first frame" is the first frame to end after
    /// "Start done", not the first frame drawn. The summary is written once; after it, and after the cut-off, every call here
    /// does nothing, so nothing logs during play. Main thread only.</para>
    /// </summary>
    public static class StartupLog
    {
        /// <summary>After this long from the first mark, launch is over whatever happened (Start threw, a frame never came).</summary>
        private const long CutOffMs = 120_000;
        private static readonly Stopwatch Watch = new Stopwatch();
        private static readonly List<(string step, long ms, long total)> MarkList = new List<(string, long, long)>();
        private static readonly List<float> MarkReal = new List<float>();
        private static readonly List<(string what, long ms)> PartList = new List<(string, long)>();
        private static readonly Dictionary<string, (double ms, int count)> Sums = new Dictionary<string, (double, int)>();
        private static long _last, _scaledOrigin, _lastSplit;
        private static int _yields;
        private static double _yieldMs;
        private static bool _startDone, _firstFrame, _fallbackProbed;

        /// <summary>Every mark so far, in order: its step, ms since the previous mark, ms since the first.</summary>
        internal static IReadOnlyList<(string step, long ms, long total)> Marks => MarkList;
        /// <summary>Time.realtimeSinceStartup (s) at each mark: an independent clock for the check.</summary>
        internal static IReadOnlyList<float> MarksRealtime => MarkReal;
        /// <summary>Timed pieces inside the steps (<see cref="Part"/>), in order.</summary>
        internal static IReadOnlyList<(string what, long ms)> Parts => PartList;
        /// <summary>The summary line, once it is written (for the check).</summary>
        internal static string? Summary { get; private set; }
        /// <summary>How many summary lines were written (for the check: exactly one).</summary>
        internal static int Summaries { get; private set; }
        /// <summary>Launch is over: the summary is written (or the cut-off passed) and every call here does nothing.</summary>
        public static bool Done { get; private set; }
        /// <summary>Marks still log: launch has begun and isn't over.</summary>
        public static bool Active => !Done && Watch.IsRunning && Watch.ElapsedMilliseconds < CutOffMs;
        /// <summary>The title screen has been opened during launch.</summary>
        public static bool TitleShown { get; private set; }

        // ---- The check's mutants (-startupmutant <name>) ----
        /// <summary>"dropmark": the "cards loaded" mark is never logged.</summary>
        private static readonly string? DroppedMark = HasMutant("dropmark") ? "cards loaded" : null;
        /// <summary>"scaledclock": marks timed by Time.time (scaled game time) instead of real time.</summary>
        private static readonly bool ScaledClock = HasMutant("scaledclock");
        /// <summary>"nosummary": launch ends without the summary line.</summary>
        private static readonly bool NoSummary = HasMutant("nosummary");

        internal static bool HasMutant(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-startupmutant" && args[i + 1] == name) return true;
            return false;
        }

        // One line each, never with a stack trace (ProjectSettings asks for script traces on every log type).
        private static void Log(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "startup: " + line);

        private static long Now => ScaledClock ? (long)(Time.time * 1000) - _scaledOrigin : Watch.ElapsedMilliseconds;

        /// <summary>A step of launch is done. The first call starts the clock and says what happened before our code ran.</summary>
        public static void Mark(string step)
        {
            if (Done || step == DroppedMark) return;
            if (!Watch.IsRunning)
            {
                Log($"engine start to DuelController.Start {Time.realtimeSinceStartup * 1000:0} ms; process start to DuelController.Start {SinceProcessStart()}");
                Watch.Start(); // after that line: its process read isn't counted in the first step
                _scaledOrigin = (long)(Time.time * 1000);
            }
            else if (!Active) return;
            long now = Now, delta = now - _last;
            _last = now;
            _lastSplit = Watch.ElapsedMilliseconds;
            MarkList.Add((step, delta, now));
            MarkReal.Add(Time.realtimeSinceStartup);
            Log($"{step} +{delta} ms ({now} ms)");
            if (step == "Start done") _startDone = true;
            if (step == "first frame") _firstFrame = true;
        }

        /// <summary>The title screen opened (TitleScreen.Open): a mark the first time, during launch.</summary>
        public static void Title()
        {
            if (!Active || TitleShown) return;
            TitleShown = true;
            Mark("title shown");
        }

        /// <summary>A timed piece inside a step, on its own line ("&lt;what&gt; +&lt;ms&gt; ms"); not a mark.</summary>
        public static void Part(string what, long ms)
        {
            if (!Active) return;
            PartList.Add((what, ms));
            Log($"{what} +{ms} ms");
        }

        /// <summary>
        /// JAK-198: a piece of the current step, timed from the last mark or split (Stopwatch, real time), on its own line
        /// ("  &lt;step&gt;: &lt;piece&gt; +&lt;ms&gt; ms"). Not a mark (the marks the check expects stay as they are) and not in the
        /// summary's slowest (its step is). Several splits of one step add up to that step's time, less what comes after the
        /// last one.
        /// </summary>
        public static void Split(string what)
        {
            if (!Active) return;
            long now = Watch.ElapsedMilliseconds;
            Log($"  {what} +{now - _lastSplit} ms");
            _lastSplit = now;
        }

        /// <summary>JAK-198: a line of detail under a split (no time of its own): "    &lt;what&gt;".</summary>
        public static void Detail(string what)
        {
            if (Active) Log($"    {what}");
        }

        /// <summary>Adds to a cost spread over several steps (only once the clock runs); logged once with the summary.</summary>
        public static void AddTime(string what, double ms)
        {
            if (!Active) return;
            Sums.TryGetValue(what, out var sum);
            Sums[what] = (sum.ms + ms, sum.count + 1);
        }

        /// <summary>
        /// JAK-197: DuelController.Start yielded a frame (the loading screen drawn between steps) and waited <paramref name="ms"/>
        /// for it to come back. Not a mark; summed into one line with the summary ("yields: N frames, M ms waiting for frames").
        /// </summary>
        public static void FrameWaited(double ms)
        {
            if (!Active) return;
            _yields++;
            _yieldMs += ms;
        }

        /// <summary>The yields so far and the ms spent waiting for them (for the check).</summary>
        internal static (int frames, double ms) Yields => (_yields, _yieldMs);

        /// <summary>
        /// A face's first glyphs, timed (Typography.Font, the first load of each face, while DuelController.Start runs: not inside
        /// a canvas rebuild). Loading the asset is cheap; opening the font file and rasterising is not, and the first character
        /// none of the game's fonts has sends the font to the system's fonts (the fallback names in its import settings). So:
        /// the printable ASCII range at the Body size (glyphs the game asks for moments later, when its text is first drawn),
        /// and once, "→" (drawn by a system font: Barlow and Noto Sans Symbols 2 both lack it; a link's target line shows it).
        /// </summary>
        public static void FirstGlyphs(Font font, string name)
        {
            if (!Active || _startDone) return;
            int size = UiTheme.Size(TextRole.Body);
            var watch = Stopwatch.StartNew();
            font.RequestCharactersInTexture(Ascii, size, FontStyle.Normal);
            Part($"first text laid out ({name}, {Ascii.Length} characters at {size} px)", watch.ElapsedMilliseconds);
            if (_fallbackProbed) return;
            _fallbackProbed = true;
            watch.Restart();
            font.RequestCharactersInTexture("→", size, FontStyle.Normal);
            Part($"first system-font fallback glyph (→ in {name})", watch.ElapsedMilliseconds);
        }

        private static readonly string Ascii = new string(Enumerable.Range(32, 95).Select(c => (char)c).ToArray());

        /// <summary>Writes the summary line (once) and stops logging.</summary>
        private static void Finish(string? why)
        {
            if (Done) return;
            if (why != null) Log(why);
            foreach (var kv in Sums)
                Log($"{kv.Key}: {kv.Value.count} in {kv.Value.ms:0} ms (inside the steps above)");
            Log($"yields: {_yields} frames, {_yieldMs:0} ms waiting for frames");
            if (AlbumMaterials.DebugPaintMs > 0) Log($"album cover tiles painted on a worker in {AlbumMaterials.DebugPaintMs:0} ms");
            else Log("album cover tiles still painting on a worker");
            long total = MarkList.Count > 0 ? MarkList[MarkList.Count - 1].total : 0;
            var slowest = MarkList.Select(m => (m.step, m.ms)).Concat(PartList.Select(p => (step: p.what, p.ms)))
                .OrderByDescending(s => s.ms).Take(3).Select(s => $"{s.step} {s.ms} ms");
            if (!NoSummary)
            {
                Summary = $"done in {total} ms; slowest: {string.Join(", ", slowest)}";
                Summaries++;
                Log(Summary);
            }
            Done = true;
        }

        // ---- The driver: the end of launch, whatever DuelController.Start did ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("StartupLog");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Driver>();
        }

        private sealed class Driver : MonoBehaviour
        {
            private int _updatesSinceStart;
            private float _startDoneAt;

            private IEnumerator Start()
            {
                var endOfFrame = new WaitForEndOfFrame();
                while (!Done)
                {
                    yield return endOfFrame;
                    if (_startDone && !_firstFrame) Mark("first frame");
                    if (_firstFrame) yield break;
                }
            }

            private void Update()
            {
                if (Done) { Destroy(gameObject); return; }
                if (!Watch.IsRunning)
                {
                    // No launch to time (another scene, a tool run): stop watching after a while.
                    if (Time.realtimeSinceStartup > CutOffMs / 1000f) Done = true;
                    return;
                }
                if (!_startDone)
                {
                    if (Watch.ElapsedMilliseconds >= CutOffMs) Finish($"launch did not finish: no \"Start done\" within {CutOffMs / 1000} s (Start threw?)");
                    return;
                }
                if (_updatesSinceStart++ == 0) _startDoneAt = Time.realtimeSinceStartup;
                if (_firstFrame && (TitleShown || _updatesSinceStart > 5)) Finish(null);
                else if (_updatesSinceStart > 60 || Time.realtimeSinceStartup - _startDoneAt > 5f)
                    Finish("no rendered frame seen after Start: the summary without it");
            }
        }

        /// <summary>
        /// ms from the process's start to now, or "unknown". Process.StartTime is local time on Mono (Windows: GetProcessTimes,
        /// which Wine/Proton implements; macOS: the kernel's process info) and can throw where the platform won't say.
        /// </summary>
        private static string SinceProcessStart()
        {
            try
            {
                using var self = Process.GetCurrentProcess();
                var ms = (DateTime.Now - self.StartTime).TotalMilliseconds;
                return ms >= 0 && ms < 24 * 3600 * 1000.0 ? $"{ms:0} ms" : "unknown";
            }
            catch (Exception)
            {
                return "unknown";
            }
        }
    }
}
