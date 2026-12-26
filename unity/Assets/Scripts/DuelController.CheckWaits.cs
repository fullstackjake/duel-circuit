using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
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
            /// <summary>The worst lateness (ms) of all the wakes logged.</summary>
            public float Worst => WorstIn(long.MinValue, long.MaxValue);
        }

        /// <summary>
        /// Every frame's Time.unscaledTime, unscaledDeltaTime and Stopwatch stamp while it runs; the frames in which the check
        /// itself did something heavy outside the moment under test (its own screenshot, or a block it put there); and a
        /// <see cref="SpareThread"/> for the same time.
        /// </summary>
        internal sealed class FrameLog
        {
            public readonly List<float> Times = new List<float>();
            public readonly Dictionary<float, float> Delta = new Dictionary<float, float>();
            public readonly Dictionary<float, long> Stamp = new Dictionary<float, long>();
            public readonly Dictionary<float, double> Cpu = new Dictionary<float, double>();
            public readonly Dictionary<float, string> Outside = new Dictionary<float, string>();
            public readonly SpareThread Spare = new SpareThread();
            public bool Stop;
            public IEnumerator Record()
            {
                while (!Stop)
                {
                    if (!Delta.ContainsKey(Time.unscaledTime)) { Times.Add(Time.unscaledTime); Stamp[Time.unscaledTime] = Stopwatch.GetTimestamp(); Cpu[Time.unscaledTime] = ThreadCpuMs(); }
                    Delta[Time.unscaledTime] = Time.unscaledDeltaTime;
                    yield return null;
                }
                Spare.Stop();
            }
            /// <summary>Marks this frame as one the check did <paramref name="what"/> in (a shot, a block).</summary>
            public void Mark(string what) => Outside[Time.unscaledTime] = what;
        }

        /// <summary>The spare thread's worst lateness in a long frame at or above which the machine itself was short of cores.</summary>
        internal const float SpareLateMs = 40f;
        /// <summary>
        /// The most main-thread CPU a long frame may hold to count as waiting for a core: loaded frames of 160-180 ms ran 4 to
        /// 11 ms; 300 ms of CPU spent in the reveal took 2.3 s under 60 `yes` and is no frame of waiting.
        /// </summary>
        internal const double MainRanMs = 50;
        /// <summary>At most this many long gaps excused in one reveal.</summary>
        internal const int MostExcused = 2;

        /// <summary>
        /// Gaps between turns judged against <paramref name="most"/>. A gap over it is excused only when the frame the turn
        /// came in was long (unscaledDeltaTime at least 0.1 s, the rest of the gap within <paramref name="most"/>) and the
        /// time went to something outside the reveal: either the frame before it is one the check marked as its own work
        /// (its screenshot, or a block it put there), or the machine was short of cores during that long frame: the spare
        /// thread woke at least <see cref="SpareLateMs"/> ms late in it, and the main thread itself ran at most
        /// <see cref="MainRanMs"/> ms of it (its own CPU clock: it was waiting for a core, not working). At most <see cref="MostExcused"/> gaps are excused.
        /// Any other long gap fails: a stall in the reveal's own code costs the main thread's CPU (and, quiet, leaves the
        /// spare thread on time). A reveal that blocks without CPU on a loaded machine cannot be told from load.
        /// </summary>
        internal static (bool ok, string note) JudgeGaps(IReadOnlyList<float> turnTimes, IReadOnlyList<float> gaps, float most, FrameLog frames)
        {
            int excused = 0;
            string note = "";
            bool ok = true;
            for (int i = 0; i < gaps.Count; i++)
            {
                if (gaps[i] < most) continue;
                float at = turnTimes[i + 1];
                bool known = frames.Delta.TryGetValue(at, out var delta);
                int idx = frames.Times.IndexOf(at);
                string? outside = idx > 0 && frames.Outside.TryGetValue(frames.Times[idx - 1], out var w) ? w : null;
                float prev = idx > 0 ? frames.Times[idx - 1] : float.NaN;
                float spare = idx > 0 && frames.Stamp.TryGetValue(prev, out var t0) && frames.Stamp.TryGetValue(at, out var t1)
                    ? frames.Spare.WorstIn(t0, t1) : 0;
                double ran = idx > 0 && frames.Cpu.TryGetValue(prev, out var c0) && frames.Cpu.TryGetValue(at, out var c1) ? c1 - c0 : double.NaN;
                bool longFrame = known && delta >= 0.1f && gaps[i] - delta < most;
                bool starved = spare >= SpareLateMs && !double.IsNaN(ran) && ran <= MainRanMs;
                if (longFrame && excused < MostExcused && outside != null)
                {
                    excused++;
                    note += $"; gap {i + 1} ({gaps[i]:0.00} s) excused: one frame of {delta:0.00} s (Time.unscaledDeltaTime) after the check's own {outside} "
                            + $"held the whole app, the reveal's own pacing {gaps[i] - delta:0.00} s";
                }
                else if (longFrame && excused < MostExcused && starved)
                {
                    excused++;
                    note += $"; gap {i + 1} ({gaps[i]:0.00} s) excused: machine load (spare thread late by {spare:0} ms during that frame of {delta * 1000f:0} ms; the main thread ran {ran:0} ms of it), "
                            + $"the reveal's own pacing {gaps[i] - delta:0.00} s";
                }
                else
                {
                    ok = false;
                    note += $"; gap {i + 1} ({gaps[i]:0.00} s) not excused (that frame {(known ? delta.ToString("0.000") : "unseen")} s, "
                            + $"{(outside != null ? "after the check's " + outside : "not after anything the check did")}, spare thread late by {spare:0} ms, the main thread ran {(double.IsNaN(ran) ? "?" : ran.ToString("0"))} ms of it"
                            + $"{(excused >= MostExcused ? ", already " + MostExcused + " excused" : "")})";
                }
            }
            note += $" (spare thread: worst {frames.Spare.Worst:0} ms late over the reveal)";
            return (ok, note);
        }
    }
}
