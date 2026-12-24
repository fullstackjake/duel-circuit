using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Makes sure the game's process ends when the game quits (Windows player only). On 2026-11-11 two copies of the
    /// Windows game closed their window and logged a normal shutdown, yet stayed running with no window until they were
    /// ended by hand a day later; the cause wasn't found (a fresh copy quits cleanly).
    /// <para>
    /// When the game starts quitting, this sets a Windows timer that ends the process <see cref="Seconds"/> seconds later
    /// if it's still there. The timer calls kernel32's TerminateProcess directly on a system thread, so it needs nothing
    /// from the game or from Mono, whatever state they're stuck in. A normal quit is over long before it fires. Nothing
    /// the game saves is written after quitting starts (a duel in progress is recorded when it begins), and an import cut
    /// short is tidied up by the next one.
    /// </para>
    /// <para>
    /// A run with a check's flag (<c>-...check</c>) gets <see cref="CheckSeconds"/>. On Windows a game closed soon after it
    /// started can sit idle for several seconds before the process ends, seen while the input system is still listing the
    /// PC's USB devices. A quick check quits that early, and the timer turned some passes into exit code 1 (JAK-158).
    /// </para>
    /// <para>
    /// For tests: <c>-quitwatchdogtest</c> hangs the quit on purpose (the main thread never returns from the quitting
    /// event), and <c>-quitwatchdogoff</c> leaves the timer out.
    /// </para>
    /// </summary>
    public static class QuitWatchdog
    {
        /// <summary>How long a quit may take before the process is ended.</summary>
        public const int Seconds = 10;

        /// <summary>The same on a check's run, whose exit code must be the check's own unless the quit really hangs.</summary>
        public const int CheckSeconds = 30;

        private static int _seconds = Seconds;

        private const uint WT_EXECUTEONLYONCE = 0x8;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CreateTimerQueueTimer(out IntPtr timer, IntPtr queue, IntPtr callback, IntPtr parameter, uint dueTime, uint period, uint flags);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Start()
        {
#if !UNITY_EDITOR
            if (Application.platform != RuntimePlatform.WindowsPlayer) return;
            var args = Environment.GetCommandLineArgs();
            if (args.Any(a => a.StartsWith("-", StringComparison.Ordinal) && a.EndsWith("check", StringComparison.Ordinal))) _seconds = CheckSeconds;
            if (!args.Contains("-quitwatchdogoff")) Application.quitting += Arm;
            // After Arm, so the timer is already set when the quit hangs.
            if (args.Contains("-quitwatchdogtest"))
                Application.quitting += () => { Debug.Log("quit watchdog: test, hanging the quit on purpose"); Thread.Sleep(Timeout.Infinite); };
#endif
        }

        /// <summary>
        /// Sets the timer. Its callback is TerminateProcess itself: a timer callback is called as (parameter, fired), which
        /// TerminateProcess reads as (process, exit code); the parameter is the current-process pseudo-handle (-1). The exit
        /// code of a process ended this way is whatever the timer passed (not 0), so a hung quit can be told from a clean one.
        /// </summary>
        private static void Arm()
        {
            try
            {
                var kernel = GetModuleHandleW("kernel32.dll");
                var terminate = kernel == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(kernel, "TerminateProcess");
                if (terminate == IntPtr.Zero) { Debug.LogWarning("quit watchdog: TerminateProcess not found; not set"); return; }
                if (CreateTimerQueueTimer(out _, IntPtr.Zero, terminate, new IntPtr(-1), (uint)_seconds * 1000u, 0, WT_EXECUTEONLYONCE))
                    Debug.Log($"quit watchdog: set ({_seconds} s)");
                else
                    Debug.LogWarning($"quit watchdog: not set (error {Marshal.GetLastWin32Error()})");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"quit watchdog: not set ({e.GetType().Name})");
            }
        }
    }
}
