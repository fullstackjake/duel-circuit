using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using Debug = UnityEngine.Debug;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Shared by `-pickercheck` and `-shopcheck`'s pack rows (JAK-195): waits with a limit, a guard for a run whose frames
    /// stop or whose check stops reporting, and timing rows that hold up on a loaded machine.
    /// <para>
    /// <b>Waits.</b> <see cref="CheckUntil"/> waits for a condition at most so many seconds; on the limit it reports a FAIL
    /// line naming the step and the time, and the check goes on.
    /// </para>
    /// <para>
    /// <b>The guard.</b> A coroutine's limit only runs while frames do, and only while its coroutine lives. The hang JAK-195
    /// saw had no frames: the main thread sat in the AppKit event loop at 0% CPU. <see cref="StartCheckGuard"/> runs a plain
    /// thread that watches (1) a beat from a check-only component's Update (<see cref="CheckBeat"/>: not a coroutine, so it
    /// neither dies with the check's coroutines nor outlives the frames), (2) the time since the check's last row
    /// (<see cref="CheckRow"/>), and (3) a total time. Past any limit it logs a FAIL naming the step, the summary line, and
    /// ends the process with exit code 1.
    /// </para>
    /// <para>
    /// <b>Timings.</b> <see cref="TimeWork"/> measures a synchronous section's wall time and the main thread's CPU time;
    /// <see cref="JudgeTime"/> judges wall time against the quiet limit unless a calibration workload timed right before
    /// and after the section, apart from the code under test, shows the machine loaded (see there).
    /// </para>
    /// </summary>
    public sealed partial class DuelController
    {
        // ---- Waits with a limit ---------------------------------------------------------------------------------------

        /// <summary>
        /// Waits until <paramref name="done"/> is true or <paramref name="seconds"/> of real time pass. On the limit,
        /// <paramref name="report"/> gets a FAIL "wait: {step} did not come within ..." (or, with <paramref name="failOnLimit"/>
        /// false, a note goes to the log: a wait that may run out by design). <paramref name="came"/> says which it was.
        /// </summary>
        private IEnumerator CheckUntil(string step, Func<bool> done, float seconds, Action<string, bool>? report,
            bool failOnLimit = true, Action<bool>? came = null, string notePrefix = "check")
        {
            var watch = Stopwatch.StartNew();
            int frames = 0;
            var before = CheckStep;
            CheckStep = "waiting for " + step;
            while (!done())
            {
                if (watch.Elapsed.TotalSeconds >= seconds)
                {
                    var words = $"wait: {step} did not come within {seconds:0.#} s (waited {watch.Elapsed.TotalSeconds:0.0} s over {frames} frames)";
                    if (failOnLimit && report != null) report(words, false);
                    else Debug.Log($"{notePrefix}: note {words}");
                    CheckStep = before;
                    came?.Invoke(false);
                    yield break;
                }
                frames++;
                yield return null;
            }
            CheckStep = before;
            came?.Invoke(true);
        }

        // ---- The Mac's lock screen --------------------------------------------------------------------------------------

        [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
        private static extern IntPtr CGSessionCopyCurrentDictionary();
        private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        [DllImport(CoreFoundation)]
        private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string text, uint encoding);
        [DllImport(CoreFoundation)]
        private static extern IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);
        [DllImport(CoreFoundation)]
        private static extern byte CFBooleanGetValue(IntPtr value);
        [DllImport(CoreFoundation)]
        private static extern void CFRelease(IntPtr value);

        /// <summary>Whether the Mac's screen is locked, in words ("locked", "not locked", "unknown: ...").</summary>
        private static string ScreenLock()
        {
            IntPtr session = IntPtr.Zero, key = IntPtr.Zero;
            try
            {
                session = CGSessionCopyCurrentDictionary();
                if (session == IntPtr.Zero) return "unknown: no window session";
                key = CFStringCreateWithCString(IntPtr.Zero, "CGSSessionScreenIsLocked", 0x08000100); // UTF-8
                var value = CFDictionaryGetValue(session, key); // a boolean, there only while locked
                return value != IntPtr.Zero && CFBooleanGetValue(value) != 0 ? "locked" : "not locked";
            }
            catch (Exception e) { return "unknown: " + e.Message; }
            finally
            {
                if (key != IntPtr.Zero) CFRelease(key);
                if (session != IntPtr.Zero) CFRelease(session);
            }
        }

        /// <summary>Every check run's log says at its top whether the Mac's screen was locked (JAK-81: frames may come slower then).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LogScreenLock()
        {
            if (Application.platform != RuntimePlatform.OSXPlayer) return;
            if (Environment.GetCommandLineArgs().Any(a => a.StartsWith("-") && a.EndsWith("check"))) Debug.Log($"check run: the Mac's screen is {ScreenLock()}");
        }

        // ---- The guard: frames, progress, total time --------------------------------------------------------------------

        private static int _checkBeat, _checkOk, _checkBad;
        private static long _checkRowTicks;
        private static string _checkStep = "";
        /// <summary>What the running check is doing (its last row, or the wait it is in): the guard names it.</summary>
        internal static string CheckStep
        {
            get => Volatile.Read(ref _checkStep);
            set => Volatile.Write(ref _checkStep, value ?? "");
        }

        /// <summary>A row was reported: counted, named as the step, and the progress limit starts again.</summary>
        internal static void CheckRow(string what, bool ok)
        {
            if (ok) Interlocked.Increment(ref _checkOk); else Interlocked.Increment(ref _checkBad);
            CheckStep = "after the row \"" + (what.Length > 80 ? what.Substring(0, 80) + "..." : what) + "\"";
            Interlocked.Exchange(ref _checkRowTicks, Stopwatch.GetTimestamp());
        }

        /// <summary>The frame beat: a component's Update, so it runs while frames do whatever the check's coroutines do.</summary>
        internal sealed class CheckBeat : MonoBehaviour
        {
            private void Update() => Interlocked.Increment(ref _checkBeat);
        }

        private sealed class CheckGuard { public volatile bool Stop; }
        private CheckGuard? _checkGuard;
        private static CheckBeat? _beat;

        /// <summary>`-flag &lt;seconds&gt;` (a positive number), else <paramref name="fallback"/>.</summary>
        private static float CheckSeconds(string flag, float fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, flag);
            return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0 ? s : fallback;
        }

        /// <summary>The seconds without a frame after which the guard ends the run (`-checkstall &lt;seconds&gt;`, 90).</summary>
        private static float CheckStallSeconds => CheckSeconds("-checkstall", 90f);

        /// <summary>
        /// Starts the guard for a check whose lines start "<paramref name="prefix"/>: ". Limits: no frame for `-checkstall`
        /// (90 s); no new row for `-checkprogress` (<paramref name="progressSeconds"/>); <paramref name="totalSeconds"/> in all
        /// (0: none). Counts the rows given to <see cref="CheckRow"/> for its summary line. In the editor it only logs.
        /// </summary>
        private void StartCheckGuard(string prefix, float progressSeconds, float totalSeconds, string countsNote = "")
        {
            StopCheckGuard();
            var guard = new CheckGuard();
            _checkGuard = guard;
            Interlocked.Exchange(ref _checkOk, 0);
            Interlocked.Exchange(ref _checkBad, 0);
            Interlocked.Exchange(ref _checkRowTicks, Stopwatch.GetTimestamp());
            if (_beat == null) _beat = new GameObject("CheckBeat").AddComponent<CheckBeat>();
            float stall = CheckStallSeconds, progress = CheckSeconds("-checkprogress", progressSeconds);
            bool editor = Application.isEditor;
            var platform = Application.platform;
            var thread = new Thread(() =>
            {
                int seen = Volatile.Read(ref _checkBeat);
                var since = Stopwatch.StartNew();
                var total = Stopwatch.StartNew();
                while (!guard.Stop)
                {
                    Thread.Sleep(250);
                    int now = Volatile.Read(ref _checkBeat);
                    if (now != seen) { seen = now; since.Restart(); }
                    double quiet = (Stopwatch.GetTimestamp() - Interlocked.Read(ref _checkRowTicks)) / (double)Stopwatch.Frequency;
                    string? why = since.Elapsed.TotalSeconds >= stall
                        ? $"stall: the app drew no frame for {since.Elapsed.TotalSeconds:0} s (limit {stall:0} s, -checkstall); with no frame no wait can end"
                        : quiet >= progress
                            ? $"progress: no new row for {quiet:0} s (limit {progress:0} s, -checkprogress) though frames still come: the check stopped (an exception, or a wait with no end)"
                            : totalSeconds > 0 && total.Elapsed.TotalSeconds >= totalSeconds
                                ? $"total time: still running after {total.Elapsed.TotalSeconds:0} s (limit {totalSeconds:0} s)"
                                : null;
                    if (why == null || guard.Stop) continue;
                    Debug.Log($"{prefix}: FAIL {why}, while {(CheckStep.Length > 0 ? CheckStep : "starting")}; the run ends here (exit code 1)");
                    if (countsNote.Length > 0) Debug.Log($"{prefix}: note {countsNote}");
                    Debug.Log($"{prefix}: done ({Volatile.Read(ref _checkOk)} ok, {Volatile.Read(ref _checkBad) + 1} FAIL)");
                    if (editor) return;
                    Console.Out.Flush();
                    Thread.Sleep(1000); // Unity's log writer puts the lines in the file (seen in the file after -pickermutant stall)
                    HardExit(platform, 1);
                    return;
                }
            }) { IsBackground = true, Name = "check guard" };
            thread.Start();
        }

        private void StopCheckGuard()
        {
            if (_checkGuard != null) _checkGuard.Stop = true;
            _checkGuard = null;
        }

        [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "_exit")]
        private static extern void MacExit(int code);
        [DllImport("libc", EntryPoint = "_exit")]
        private static extern void LinuxExit(int code);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr process, uint code);

        /// <summary>
        /// Ends the process from the guard's thread (the main loop may have stopped: Application.Quit would wait for it).
        /// macOS `_exit`, Linux `_exit`, Windows `TerminateProcess`; only if those fail, Environment.Exit, which in a Unity
        /// player may wait for the main thread and never return: then the FAIL line is in the log and the caller's own time
        /// limit (`perl -e 'alarm ...'`) ends it.
        /// </summary>
        private static void HardExit(RuntimePlatform platform, int code)
        {
            try
            {
                if (platform == RuntimePlatform.OSXPlayer) MacExit(code);
                else if (platform == RuntimePlatform.LinuxPlayer) LinuxExit(code);
                else if (platform == RuntimePlatform.WindowsPlayer) TerminateProcess(GetCurrentProcess(), (uint)code);
            }
            catch (Exception) { /* fall through */ }
            Environment.Exit(code);
        }

        // ---- Timings that hold up on a loaded machine -----------------------------------------------------------------

        /// <summary>One timed run of a synchronous section: wall time, and the main thread's own CPU time (NaN where unknown).</summary>
        internal readonly struct CheckTime
        {
            public readonly double WallMs, CpuMs;
            public CheckTime(double wallMs, double cpuMs) { WallMs = wallMs; CpuMs = cpuMs; }
        }

        /// <summary>The calibration workload timed several times in a row: wall and CPU summed, and the best CPU time.</summary>
        internal readonly struct Calibration
        {
            public readonly double WallMs, CpuMs, BestCpuMs;
            public Calibration(double wallMs, double cpuMs, double bestCpuMs) { WallMs = wallMs; CpuMs = cpuMs; BestCpuMs = bestCpuMs; }
            /// <summary>Wall over CPU: 1 when the thread had a core all along; more when it waited for one.</summary>
            public double Waited => CpuMs > 0 && !double.IsNaN(CpuMs) ? WallMs / CpuMs : double.NaN;
        }

        /// <summary>The calibration's wall / CPU at or above which the machine counts as loaded (quiet runs read 1.00 to 1.05).</summary>
        internal const double LoadedWaited = 1.3;

        [DllImport("/usr/lib/libSystem.B.dylib")]
        private static extern ulong clock_gettime_nsec_np(int clock);
        private const int MacThreadCpuClock = 16; // CLOCK_THREAD_CPUTIME_ID
        private static bool? _threadCpuClock;

        /// <summary>The calling thread's CPU time in ms (macOS); NaN elsewhere.</summary>
        internal static double ThreadCpuMs()
        {
            if (_threadCpuClock == null)
                _threadCpuClock = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
            if (_threadCpuClock == false) return double.NaN;
            try { return clock_gettime_nsec_np(MacThreadCpuClock) / 1e6; }
            catch (Exception) { _threadCpuClock = false; return double.NaN; }
        }

        /// <summary>Times <paramref name="work"/>, which must run to the end in this frame.</summary>
        internal static CheckTime TimeWork(Action work)
        {
            double cpu0 = ThreadCpuMs();
            var watch = Stopwatch.StartNew();
            work();
            watch.Stop();
            double cpu1 = ThreadCpuMs();
            return new CheckTime(watch.Elapsed.TotalMilliseconds, cpu1 - cpu0);
        }

        private static int _calibrationSink;
        private static double _calibrationStartCpu = double.NaN;

        /// <summary>
        /// A fixed managed workload (arithmetic, small lists, a dictionary, strings; under 1 ms on a quiet machine) after one
        /// run to warm up, twelve times in a row: about 10 ms in which a loaded machine takes the core away.
        /// </summary>
        internal static Calibration Calibrate()
        {
            static void Work()
            {
                var map = new Dictionary<int, string>();
                var list = new List<int>();
                uint x = 2463534242;
                for (int i = 0; i < 6000; i++)
                {
                    for (int k = 0; k < 20; k++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; }
                    list.Add((int)(x & 0xFFFF));
                    if ((i & 7) == 0) map[(int)(x & 0x3FF)] = i.ToString();
                }
                list.Sort();
                _calibrationSink += list[list.Count / 2] + map.Count;
            }
            Work();
            double wall = 0, cpu = 0, best = double.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                var t = TimeWork(Work);
                wall += t.WallMs;
                cpu += t.CpuMs;
                best = Math.Min(best, double.IsNaN(t.CpuMs) ? t.WallMs : t.CpuMs);
            }
            return new Calibration(wall, cpu, best);
        }

        /// <summary>The calibration at the check's start: the core's speed, logged beside the timed rows (same run).</summary>
        internal static void CalibrateAtStart()
        {
            double best = double.MaxValue;
            for (int i = 0; i < 3; i++) best = Math.Min(best, Calibrate().BestCpuMs);
            _calibrationStartCpu = best;
        }

        /// <summary>
        /// Judges timed runs of one section (the best by wall time) against a quiet machine's <paramref name="limitMs"/>.
        /// At or under it: a plain pass. Over it, the machine counts as loaded only on evidence taken apart from the code under
        /// test: the calibration workload timed right <paramref name="before"/> or <paramref name="after"/> the section waited
        /// for a core (its wall / CPU at least <see cref="LoadedWaited"/>). With no such evidence the wall time is judged
        /// against the quiet limit: a FAIL. With it, the section's own CPU time (its waits for a core left out) must fit the
        /// quiet limit, and the words say "relaxed because loaded" with the numbers. With no thread CPU clock (not macOS)
        /// nothing is relaxed. (The calibration's speed against the check's start is logged, not used: right after a sleep or
        /// an idle stretch the core reads up to 1.3 times slower on a quiet machine, so it is no evidence of load.)
        /// </summary>
        internal static (bool ok, string words) JudgeTime(IReadOnlyList<CheckTime> runs, double limitMs, Calibration before, Calibration after, string label = "")
        {
            if (runs.Count == 0) return (false, "not timed");
            var best = runs.OrderBy(r => r.WallMs).First();
            string all = runs.Count > 1 ? $"{label}best of {runs.Count}: {string.Join(" / ", runs.Select(r => r.WallMs.ToString("0.#")))} ms" : $"{label}one run";
            if (best.WallMs <= limitMs) return (true, $"{best.WallMs:0.#} ms (at most {limitMs:0}; {all})");
            bool cpuKnown = !double.IsNaN(best.CpuMs) && best.CpuMs > 0.5 && !double.IsNaN(before.Waited) && !double.IsNaN(after.Waited);
            if (!cpuKnown)
                return (false, $"{best.WallMs:0.#} ms (at most {limitMs:0}; no thread CPU clock here, so the quiet limit holds; {all})");
            double waited = Math.Max(before.Waited, after.Waited);
            double slowCore = double.IsNaN(_calibrationStartCpu) || _calibrationStartCpu <= 0 ? double.NaN
                : Math.Min(before.BestCpuMs, after.BestCpuMs) / _calibrationStartCpu;
            string evidence = $"the calibration around it waited for a core: wall / CPU x{before.Waited:0.00} before, x{after.Waited:0.00} after "
                              + $"(loaded from x{LoadedWaited:0.0}; its speed x{slowCore:0.00} the check's start, not used)";
            if (waited < LoadedWaited)
                return (false, $"{best.WallMs:0.#} ms (at most {limitMs:0}; quiet: {evidence}, so the quiet limit holds; the section ran {best.CpuMs:0.#} ms of CPU; {all})");
            if (best.CpuMs <= limitMs)
                return (true, $"{best.WallMs:0.#} ms, over the quiet limit {limitMs:0}: relaxed because loaded ({evidence}): the section's own CPU "
                              + $"{best.CpuMs:0.#} ms within {limitMs:0}; {all})");
            return (false, $"{best.WallMs:0.#} ms (at most {limitMs:0}; loaded ({evidence}), but the section's own CPU {best.CpuMs:0.#} ms is over {limitMs:0}; {all})");
        }

        // ---- Frame pacing: a stalled frame told from a stalled moment ------------------------------------------------

        /// <summary>
        /// A spare thread for the pacing rows, at the lowest priority: it sleeps <see cref="Step"/> ms at a time and logs how
        /// late each wake came (Stopwatch ticks, the clock the frame log also stamps with). It burns no CPU. When the machine
        /// is short of cores it wakes late; when only the main thread is busy it stays on time. (At normal priority it woke
        /// on time even under 60 `yes`: a thread that mostly sleeps gets the core back first.)
        /// </summary>
        internal sealed class SpareThread
        {
            public const int Step = 5;
            private readonly long[] _at = new long[8192];
            private readonly float[] _late = new float[8192];
            private int _count;
            private volatile bool _stop;
            public SpareThread()
            {
                new Thread(() =>
                {
                    long last = Stopwatch.GetTimestamp();
                    while (!_stop)
                    {
                        Thread.Sleep(Step);
                        long now = Stopwatch.GetTimestamp();
                        float late = (float)((now - last) * 1000.0 / Stopwatch.Frequency - Step);
                        int i = _count % _at.Length;
                        _at[i] = now;
                        _late[i] = late;
                        Volatile.Write(ref _count, _count + 1);
                        last = now;
                    }
                }) { IsBackground = true, Name = "check spare thread", Priority = System.Threading.ThreadPriority.Lowest }.Start();
            }
            public void Stop() => _stop = true;
            /// <summary>The worst lateness (ms) of the wakes in (<paramref name="from"/>, <paramref name="to"/>] (Stopwatch ticks).</summary>
            public float WorstIn(long from, long to)
            {
                float worst = 0;
                int n = Volatile.Read(ref _count);
                for (int k = Math.Max(0, n - _at.Length); k < n; k++)
                {
                    int i = k % _at.Length;
                    if (_at[i] > from && _at[i] <= to) worst = Math.Max(worst, _late[i]);
                }
                return worst;
            }
            /// <summary>
            /// The worst lateness (ms) of the wakes whose late stretch (the <c>late</c> ms before the wake) overlaps
            /// (<paramref name="from"/>, <paramref name="to"/>] (Stopwatch ticks): a starved thread reports only when it wakes,
            /// which can be just after the frame it was starved in.
            /// </summary>
            public float WorstOverlapping(long from, long to)
            {
                float worst = 0;
                int n = Volatile.Read(ref _count);
                for (int k = Math.Max(0, n - _at.Length); k < n; k++)
                {
                    int i = k % _at.Length;
                    long lateStart = _at[i] - (long)(_late[i] / 1000.0 * Stopwatch.Frequency);
                    if (_at[i] > from && lateStart < to) worst = Math.Max(worst, _late[i]);
                }
                return worst;
            }
            /// <summary>A wake this late or less is a sleep's ordinary jitter, not a wait for a core (quiet wakes: under 1 ms each).</summary>
            public const float JitterMs = 2f;
            /// <summary>
            /// How long (ms) the spare thread was kept waiting for a core (wakes over <see cref="JitterMs"/> late) inside (<paramref name="from"/>, <paramref name="to"/>]:
            /// each wake's late stretch (the <c>late</c> ms before it) clipped to the window, less any part inside
            /// <paramref name="skip"/> (the check's own work, timed on its own).
            /// </summary>
            public double LostIn(long from, long to, IReadOnlyList<(long from, long to)> skip)
            {
                double lost = 0;
                int n = Volatile.Read(ref _count);
                for (int k = Math.Max(0, n - _at.Length); k < n; k++)
                {
                    int i = k % _at.Length;
                    if (_late[i] < JitterMs) continue;
                    long a = Math.Max(from, _at[i] - (long)(_late[i] / 1000.0 * Stopwatch.Frequency)), b = Math.Min(to, _at[i]);
                    if (b <= a) continue;
                    long span = b - a;
                    foreach (var (sa, sb) in skip) span -= Math.Max(0, Math.Min(b, sb) - Math.Max(a, sa));
                    lost += Math.Max(0, span) * 1000.0 / Stopwatch.Frequency;
                }
                return lost;
            }
            /// <summary>The worst lateness (ms) of all the wakes logged.</summary>
            public float Worst => WorstIn(long.MinValue, long.MaxValue);
        }

        /// <summary>
        /// Every frame's Time.unscaledTime, unscaledDeltaTime, Stopwatch stamp and main-thread CPU while it runs; the check's
        /// own work in those frames (its screenshots, a block it put there), each piece timed; and a <see cref="SpareThread"/>
        /// for the same time.
        /// </summary>
        internal sealed class FrameLog
        {
            /// <summary>One timed piece of the check's own work: Stopwatch ticks and the main thread's CPU ms it took.</summary>
            public readonly struct OwnSpan
            {
                public readonly long From, To;
                public readonly double CpuMs;
                public OwnSpan(long from, long to, double cpuMs) { From = from; To = to; CpuMs = double.IsNaN(cpuMs) ? 0 : cpuMs; }
                public double Ms => (To - From) * 1000.0 / Stopwatch.Frequency;
            }
            public readonly List<float> Times = new List<float>();
            public readonly Dictionary<float, float> Delta = new Dictionary<float, float>();
            public readonly Dictionary<float, long> Stamp = new Dictionary<float, long>();
            public readonly Dictionary<float, double> Cpu = new Dictionary<float, double>();
            /// <summary>The frames the check did its own work in: what, and each timed piece of it.</summary>
            public readonly Dictionary<float, string> Outside = new Dictionary<float, string>();
            public readonly Dictionary<float, List<OwnSpan>> Own = new Dictionary<float, List<OwnSpan>>();
            internal readonly HashSet<float> CaptureIn = new HashSet<float>();
            public readonly SpareThread Spare = new SpareThread();
            public bool Stop;
            /// <summary>Frames logged without a stamp from their start (the first one, where the log began mid-frame).</summary>
            public int Unstamped;
            public readonly HashSet<float> UnstampedAt = new HashSet<float>();
            public FrameLog() => CaptureClock.Install();
            public IEnumerator Record()
            {
                CaptureClock.Log = this;
                while (!Stop)
                {
                    if (!Delta.ContainsKey(Time.unscaledTime))
                    {
                        Times.Add(Time.unscaledTime);
                        // (The frame's start, from the player-loop step right after Unity sets the frame's time, when there is
                        // one: a frame's time is its start, and a turn can only be late by what happened since the last one.)
                        bool started = CaptureClock.StartedAt == Time.frameCount;
                        if (!started) { Unstamped++; UnstampedAt.Add(Time.unscaledTime); }
                        Stamp[Time.unscaledTime] = started ? CaptureClock.StartStamp : Stopwatch.GetTimestamp();
                        Cpu[Time.unscaledTime] = started ? CaptureClock.StartCpu : ThreadCpuMs();
                    }
                    Delta[Time.unscaledTime] = Time.unscaledDeltaTime;
                    yield return null;
                }
                if (CaptureClock.Log == this) CaptureClock.Log = null;
                Spare.Stop();
            }
            internal void AddOwn(float frame, OwnSpan span)
            {
                if (!Own.TryGetValue(frame, out var list)) Own[frame] = list = new List<OwnSpan>();
                list.Add(span);
            }
            /// <summary>A block of the check's own in this frame (a mutant's), timed.</summary>
            public void Block(string what, Action work)
            {
                Outside[Time.unscaledTime] = what;
                long a = Stopwatch.GetTimestamp();
                double c = ThreadCpuMs();
                work();
                AddOwn(Time.unscaledTime, new OwnSpan(a, Stopwatch.GetTimestamp(), ThreadCpuMs() - c));
            }
            /// <summary>
            /// Runs <paramref name="work"/> (a screenshot coroutine) by hand, nested coroutines included, timing every step it
            /// takes in this frame, and the frame's screen capture (<see cref="CaptureClock"/>) when <paramref name="capture"/>.
            /// </summary>
            public IEnumerator Timed(string what, IEnumerator work, bool capture)
            {
                float frame = Time.unscaledTime;
                Outside[frame] = what;
                if (capture) CaptureIn.Add(frame);
                var stack = new Stack<IEnumerator>();
                stack.Push(work);
                while (stack.Count > 0)
                {
                    long a = Stopwatch.GetTimestamp();
                    double c = ThreadCpuMs();
                    bool more = stack.Peek().MoveNext();
                    if (Time.unscaledTime == frame) AddOwn(frame, new OwnSpan(a, Stopwatch.GetTimestamp(), ThreadCpuMs() - c));
                    if (!more) { stack.Pop(); continue; }
                    var current = stack.Peek().Current;
                    if (current is IEnumerator nested && !(current is CustomYieldInstruction)) { stack.Push(nested); continue; }
                    yield return current;
                }
            }
        }

        /// <summary>
        /// Steps put in the player loop for the <see cref="FrameLog"/> recording: one right after
        /// TimeUpdate.WaitForLastPresentationAndUpdateTime stamps each frame's start (Stopwatch and main-thread CPU), and two
        /// around PostLateUpdate.UpdateCaptureScreenshot time Unity's screen capture in the frames the check took a shot in.
        /// </summary>
        internal static class CaptureClock
        {
            private struct Before { }
            private struct After { }
            private struct Start { }
            private static bool _tried;
            private static long _t0;
            private static double _c0;
            public static bool Installed { get; private set; }
            public static bool StartsStamped { get; private set; }
            public static FrameLog? Log;
            public static void Install()
            {
                if (_tried) return;
                _tried = true;
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                var subs = loop.subSystemList;
                for (int i = 0; subs != null && i < subs.Length; i++)
                {
                    if (subs[i].subSystemList == null) continue;
                    var list = subs[i].subSystemList.ToList();
                    if (subs[i].type == typeof(PostLateUpdate))
                    {
                        int at = list.FindIndex(x => x.type == typeof(PostLateUpdate.UpdateCaptureScreenshot));
                        if (at < 0) continue;
                        list.Insert(at + 1, new PlayerLoopSystem { type = typeof(After), updateDelegate = AfterCapture });
                        list.Insert(at, new PlayerLoopSystem { type = typeof(Before), updateDelegate = BeforeCapture });
                        Installed = true;
                    }
                    else if (subs[i].type == typeof(TimeUpdate))
                    {
                        int at = list.FindIndex(x => x.type == typeof(TimeUpdate.WaitForLastPresentationAndUpdateTime));
                        if (at < 0) continue;
                        list.Insert(at + 1, new PlayerLoopSystem { type = typeof(Start), updateDelegate = FrameStart });
                        StartsStamped = true;
                    }
                    else continue;
                    var sub = subs[i];
                    sub.subSystemList = list.ToArray();
                    subs[i] = sub;
                }
                if (!Installed && !StartsStamped) return;
                loop.subSystemList = subs;
                PlayerLoop.SetPlayerLoop(loop);
            }
            /// <summary>This frame's start (Stopwatch, main-thread CPU ms), stamped in the frame <see cref="StartedAt"/> (Time.frameCount).</summary>
            public static long StartStamp;
            public static double StartCpu;
            public static int StartedAt = -1;
            private static void FrameStart()
            {
                StartStamp = Stopwatch.GetTimestamp();
                StartCpu = ThreadCpuMs();
                StartedAt = Time.frameCount;
            }
            private static void BeforeCapture() { _t0 = Stopwatch.GetTimestamp(); _c0 = ThreadCpuMs(); }
            private static void AfterCapture()
            {
                var log = Log;
                if (log != null && log.CaptureIn.Contains(Time.unscaledTime))
                    log.AddOwn(Time.unscaledTime, new FrameLog.OwnSpan(_t0, Stopwatch.GetTimestamp(), ThreadCpuMs() - _c0));
            }
        }

        /// <summary>The spare thread's lateness at or above which a frame was short of cores (quiet: at most 5 ms).</summary>
        internal const float SpareLateMs = 40f;
        /// <summary>
        /// The most main-thread CPU (besides the check's own work) a frame may hold to count as waiting for a core, and at most
        /// half of it: loaded frames of 90-270 ms ran 4 to 11 ms; 300 ms of CPU spent in the reveal is no frame of waiting.
        /// </summary>
        internal const double MainRanMs = 50;
        /// <summary>At most this many gaps excused for machine load in one judging (P3 has six plain gaps).</summary>
        internal const int MostLoadExcused = 3;
        /// <summary>At most this many gaps excused for the check's own work in one judging: the mid shot and a mutant's block.</summary>
        internal const int MostOwnExcused = 2;

        /// <summary>
        /// Gaps between turns judged against <paramref name="most"/>, each turn due <paramref name="nominal"/> after the last.
        /// The reveal keeps time by Time.unscaledTime and turns in the first frame that starts once its pause is over, so the
        /// credit only counts the frame the turn came in, from when the turn was due (from + nominal) to that frame's end, and
        /// never more than that stretch. A gap over <paramref name="most"/> is excused only by what is shown to have been lost
        /// in that stretch:
        /// <list type="bullet">
        /// <item>the check's own work in it (its screenshot: every step of the shot's coroutine in that frame, and Unity's
        /// capture, timed; or a block it put there, timed), at most <see cref="MostOwnExcused"/> gaps;</item>
        /// <item>machine load: the time the lowest-priority spare thread was kept waiting for a core inside that frame
        /// (outside the check's own work), when it was late at least <see cref="SpareLateMs"/> ms there and the main thread's
        /// other CPU in the frame was at most <see cref="MainRanMs"/> ms and at most half of it; never more than the frame
        /// less the check's work and that CPU. At most <see cref="MostLoadExcused"/> gaps. Needs the thread CPU clock
        /// (macOS).</item>
        /// </list>
        /// The gap less what was lost must be within <paramref name="most"/>. Any other long gap fails: a stall in the
        /// reveal's own code costs main-thread CPU, and a pause made of more than one frame is not credited. Still blind: a
        /// reveal that blocks the main thread without CPU for one long frame on a loaded machine.
        /// </summary>
        internal static (bool ok, string note) JudgeGaps(IReadOnlyList<float> turnTimes, IReadOnlyList<float> gaps, float most, float nominal, FrameLog frames)
        {
            int loadExcused = 0, ownExcused = 0;
            string note = "";
            bool ok = true;
            double f = Stopwatch.Frequency;
            for (int i = 0; i < gaps.Count; i++)
            {
                if (gaps[i] < most) continue;
                float from = turnTimes[i], at = turnTimes[i + 1];
                int idx = frames.Times.IndexOf(at);
                if (idx <= 0 || !frames.Stamp.TryGetValue(frames.Times[idx - 1], out var t0) || !frames.Stamp.TryGetValue(at, out var t1))
                {
                    ok = false;
                    note += $"; gap {i + 1} ({gaps[i]:0.00} s) not excused (the frame it came in was not logged)";
                    continue;
                }
                float prev = frames.Times[idx - 1];
                double d = (t1 - t0) / f, frame = at - prev;
                // Only what was lost after the turn was due (from + nominal, by the reveal's own clock) can make it late: the
                // credit counts from there to the frame's end, and is never more than that stretch.
                double due = from + nominal, intoFrame = Math.Max(0, due - prev);
                long tDue = Math.Min(t1, t0 + (long)(intoFrame * f));
                double cap = Math.Max(0, Math.Min(at - Math.Max(prev, due), (t1 - tDue) / f));
                var spans = frames.Own.TryGetValue(prev, out var l) ? l : new List<FrameLog.OwnSpan>();
                string? what = frames.Outside.TryGetValue(prev, out var w) ? w : null;
                double ownAll = spans.Sum(x => x.Ms) / 1000, ownCpu = spans.Sum(x => x.CpuMs);
                double ownS = spans.Sum(x => Math.Max(0, x.To - Math.Max(x.From, tDue))) / f;
                double ran = frames.Cpu.TryGetValue(prev, out var c0) && frames.Cpu.TryGetValue(at, out var c1) ? c1 - c0 : double.NaN;
                double rest = double.IsNaN(ran) ? double.NaN : Math.Max(0, ran - ownCpu);
                float worst = frames.Spare.WorstOverlapping(t0, t1);
                double lost = frames.Spare.LostIn(tDue, t1, spans.Select(x => (x.From, x.To)).ToList()) / 1000;
                bool starved = worst >= SpareLateMs && !double.IsNaN(rest) && rest <= MainRanMs && rest <= 500 * Math.Max(0, d - ownAll);
                double loadS = starved ? Math.Min(lost, Math.Max(0, (t1 - tDue) / f - ownS - rest / 1000)) : 0;
                bool canLoad = loadS > 0 && loadExcused < MostLoadExcused, canOwn = ownS > 0 && ownExcused < MostOwnExcused;
                // The fewest excuses that do it: load alone, else the check's work alone, else both (a gap load explains
                // uses no slot of the check's work).
                bool useLoad = false, useOwn = false;
                if (canLoad && gaps[i] - Math.Min(cap, loadS) < most) useLoad = true;
                else if (canOwn && gaps[i] - Math.Min(cap, ownS) < most) useOwn = true;
                else if (canLoad && canOwn && gaps[i] - Math.Min(cap, loadS + ownS) < most) useLoad = useOwn = true;
                double credit = Math.Min(cap, (useLoad ? loadS : 0) + (useOwn ? ownS : 0));
                bool noStart = frames.UnstampedAt.Contains(prev) || frames.UnstampedAt.Contains(at);
                string byStamps = frames.Stamp.TryGetValue(from, out var tf) ? $", {(t1 - tf) * 1000 / f:0} ms by the stamps" : "";
                string seen = $"{(noStart ? "its frame has no start stamp, so the credit may be short; " : "")}"
                              + $"the frame it came in {frame * 1000:0} ms ({d * 1000:0} ms stamped), the turn due {intoFrame * 1000:0} ms into it"
                              + $"{(what != null ? $", after the check's own {what} timed at {ownAll * 1000:0} ms ({ownS * 1000:0} ms after the turn was due)" : "")}, "
                              + $"spare thread late by {worst:0} ms (kept waiting {lost * 1000:0} ms after the turn was due), the main thread ran {(double.IsNaN(ran) ? "?" : ran.ToString("0"))} ms";
                if (useLoad || useOwn)
                {
                    if (useOwn) ownExcused++;
                    if (useLoad) loadExcused++;
                    string why = useOwn && useLoad ? $"the check's own {what} ({ownS * 1000:0} ms) and machine load ({loadS * 1000:0} ms)"
                        : useOwn ? $"the check's own {what} ({ownS * 1000:0} ms)" : $"machine load ({loadS * 1000:0} ms)";
                    note += $"; gap {i + 1} ({gaps[i]:0.00} s) excused: {why}, credited {credit * 1000:0} ms ({seen}), the reveal's own pacing {gaps[i] - credit:0.00} s";
                    continue;
                }
                ok = false;
                note += $"; gap {i + 1} ({gaps[i]:0.00} s{byStamps}) not excused ({seen}; at most {Math.Min(cap, (canLoad ? loadS : 0) + (canOwn ? ownS : 0)) * 1000:0} ms creditable"
                        + $"{(ownS > 0 && !canOwn ? ", already " + MostOwnExcused + " excused for the check's work" : "")}"
                        + $"{(loadS > 0 && !canLoad ? ", already " + MostLoadExcused + " excused for load" : "")})";
            }
            // The reveal's clock (Time.unscaledTime) against the Stopwatch stamps, over the frames stamped at their start.
            var st = frames.Times.Where(x => !frames.UnstampedAt.Contains(x) && frames.Stamp.ContainsKey(x)).ToList();
            double clockS = 0, stampS = 0, off = 0;
            for (int k = 1; k < st.Count; k++)
            {
                double c = st[k] - st[k - 1], w = (frames.Stamp[st[k]] - frames.Stamp[st[k - 1]]) / f;
                clockS += c;
                stampS += w;
                off = Math.Max(off, Math.Abs(c - w));
            }
            note += $" (the reveal's clock {clockS:0.00} s against {stampS:0.00} s stamped, frames apart by up to {off * 1000:0} ms;";
            note += $" spare thread: worst {frames.Spare.Worst:0} ms late{(CaptureClock.Installed ? "" : "; the screen capture not timed")}{(!CaptureClock.StartsStamped ? "; frame starts not stamped" : frames.Unstamped > 1 ? $"; {frames.Unstamped} frames not stamped at their start" : "")})";
            return (ok, note);
        }
    }
}
