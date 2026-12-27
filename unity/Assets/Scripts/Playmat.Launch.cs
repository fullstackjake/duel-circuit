using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-198: the two space mats a launch shows (yours and theirs) are painted on worker threads started at the top of launch
    /// (<see cref="PrepareSpace"/>), the pattern <see cref="CardWear"/> uses: only the pixel arrays are made on the worker; the
    /// textures on the main thread. <see cref="Painted"/> waits for them (<see cref="PrepareSpaceNow"/>), so nothing ever reads a
    /// missing or different mat; the board built at launch takes them when they're done (<see cref="PollSpace"/>). A worker that
    /// fails is logged once and its side painted on the main thread.
    /// </summary>
    public sealed partial class Playmat
    {
        private static readonly Task<Color[]>?[] SpaceJobs = new Task<Color[]>?[2];
        private static readonly Texture2D?[] SpaceDone = new Texture2D?[2];
        private static readonly Stopwatch SpaceClock = new Stopwatch();
        private static readonly double[] SpaceStartedAt = { -1, -1 }, SpaceFinishedAt = { -1, -1 };
        private static double _spaceWaitedMs;
        private static bool _spaceLogged;
        private static ManualResetEventSlim? _spaceHold;
        private readonly bool[] _pendingSpace = new bool[2];

        /// <summary>For checks: space mats painted on the main thread while launch ran (0: both came from the workers).</summary>
        internal static int SpacePaintedOnMainAtLaunch;
        /// <summary>For checks: whether each side's pixels were painted off the main thread.</summary>
        internal static readonly bool[] SpaceOnWorker = new bool[2];
        private static int _mainThread = -1;

        // ---- The startup check's mutants (-startupmutant <name>) ----
        /// <summary>"matconst": one constant in the space painter changed (the pixels row must fail).</summary>
        private static readonly bool ConstMutant = StartupLog.HasMutant("matconst");
        /// <summary>"syncmats": the launch's mats painted on the main thread (the worker row must fail).</summary>
        private static readonly bool SyncMutant = StartupLog.HasMutant("syncmats");
        /// <summary>"skipmatwait": a reader takes the black stand-in instead of waiting (the early-duel row must fail).</summary>
        private static readonly bool SkipWaitMutant = StartupLog.HasMutant("skipmatwait");

        /// <summary>Starts painting both launch space mats on workers (main thread, at the top of launch; once).</summary>
        public static void PrepareSpace() => PrepareSpace(SyncMutant);

        private static void PrepareSpace(bool sync)
        {
            if (_mainThread < 0) _mainThread = Thread.CurrentThread.ManagedThreadId;
            if (!SpaceClock.IsRunning) SpaceClock.Start();
            for (int side = 0; side < 2; side++)
            {
                if (SpaceJobs[side] != null || SpaceDone[side] != null) continue;
                int s = side;
                var theme = Space(s);
                SpaceStartedAt[s] = SpaceClock.Elapsed.TotalMilliseconds;
                if (sync)
                {
                    var pixels = SpacePixels(theme, s);
                    SpaceOnWorker[s] = false;
                    SpaceFinishedAt[s] = SpaceClock.Elapsed.TotalMilliseconds;
                    SpaceJobs[s] = Task.FromResult(pixels);
                    if (StartupLog.Active) SpacePaintedOnMainAtLaunch++;
                    continue;
                }
                var hold = _spaceHold;
                // (Its own thread, LaunchWorker: a reader's wait can't run it inline on the main thread.)
                SpaceJobs[s] = LaunchWorker.Start($"space mat {s}", () =>
                {
                    hold?.Wait(10000);
                    var pixels = SpacePixels(theme, s);
                    SpaceOnWorker[s] = Thread.CurrentThread.ManagedThreadId != _mainThread;
                    SpaceFinishedAt[s] = SpaceClock.Elapsed.TotalMilliseconds;
                    return pixels;
                });
            }
        }

        /// <summary>Whether a launch space mat is done (or not a launch mat at all: nothing to wait for).</summary>
        private static bool LaunchSpaceReady(Theme theme, int side)
        {
            if (!IsLaunchSpace(theme, side)) return true;
            return SpaceDone[side] != null || (SpaceJobs[side]?.IsCompleted ?? true);
        }

        private static bool IsLaunchSpace(Theme theme, int side) => side is 0 or 1 && theme.Equals(Space(side));

        /// <summary>A launch space mat from its worker, waited for (null: not a launch mat, or no worker was started).</summary>
        private static Texture2D? LaunchSpace(Theme theme, int side)
        {
            if (!IsLaunchSpace(theme, side)) return null;
            if (SpaceDone[side] != null) return SpaceDone[side];
            var job = SpaceJobs[side];
            if (job == null) return null;
            _spaceHold?.Set();
            _spaceHold = null;
            var waited = Stopwatch.StartNew();
            Color[]? pixels = null;
            try { pixels = job.Result; }
            catch (Exception e) { UnityEngine.Debug.LogWarning($"playmat: the space mat worker for side {side} failed ({e.GetBaseException().Message}); painted on the main thread"); }
            if (!job.IsCompleted || waited.Elapsed.TotalMilliseconds > 0.5) _spaceWaitedMs += waited.Elapsed.TotalMilliseconds;
            SpaceJobs[side] = null;
            SpaceDone[side] = pixels != null ? SpaceTexture(pixels) : SpaceTexture(SpacePixels(theme, side));
            // (A check's repaint: the texture it replaces goes now; DebugRepaintHeld moved every board off it.)
            if (Replaced[side] != null) { UnityEngine.Object.Destroy(Replaced[side]); Replaced[side] = null; }
            LogSpace();
            return SpaceDone[side];
        }

        /// <summary>Waits for both launch space mats and makes their textures (main thread).</summary>
        public static void PrepareSpaceNow()
        {
            for (int side = 0; side < 2; side++) _ = LaunchSpace(Space(side), side);
        }

        /// <summary>Each frame: a side left black at launch takes its mat once the worker is done (never waits).</summary>
        private void PollSpace()
        {
            for (int side = 0; side < 2; side++)
            {
                if (!_pendingSpace[side]) continue;
                if (!LaunchSpaceReady(_themes[side], side)) continue;
                _pendingSpace[side] = false;
                _base[side].texture = Painted(_themes[side], side, "space");
            }
        }

        /// <summary>
        /// For readers that must not wait (a mutant check): whether to hand back the black stand-in. Only -startupmutant skipmatwait
        /// says yes, for a launch mat the worker hasn't finished.
        /// </summary>
        internal static bool SkipWait(Theme theme, int side) => SkipWaitMutant && !LaunchSpaceReady(theme, side);

        private static void LogSpace()
        {
            if (_spaceLogged || SpaceDone[0] == null || SpaceDone[1] == null) return;
            _spaceLogged = true;
            if (StartupLog.Active)
                StartupLog.Detail($"worker: space mats started at {SpaceStartedAt[0]:0}/{SpaceStartedAt[1]:0} ms, finished at {SpaceFinishedAt[0]:0}/{SpaceFinishedAt[1]:0} ms "
                    + $"(clock from the top of launch); launch waited {_spaceWaitedMs:0} ms");
        }

        /// <summary>
        /// For checks: forgets the launch space mats and paints them again on held workers (they start only when a reader asks),
        /// so the next duel's set-up reaches them before they are done.
        /// </summary>
        internal static void DebugRepaintHeld(Playmat? showing)
        {
            for (int side = 0; side < 2; side++)
            {
                Painted_.Remove((Space(side), side, "space"));
                if (Replaced[side] != null) UnityEngine.Object.Destroy(Replaced[side]);
                Replaced[side] = SpaceDone[side];
                // A board showing the old texture shows black until the new one is made (PollSpace), as at launch.
                if (showing != null && Replaced[side] != null && showing._base[side].texture == Replaced[side])
                {
                    showing._base[side].texture = Texture2D.blackTexture;
                    showing._pendingSpace[side] = true;
                }
                SpaceDone[side] = null;
                SpaceJobs[side] = null;
            }
            _spaceHold = new ManualResetEventSlim(false);
            PrepareSpace(sync: false); // (on workers whatever the mutant; they wait on the hold, and the first reader's LaunchSpace lets them go)
        }

        /// <summary>The textures a check's repaint replaces, destroyed once their new ones are made.</summary>
        private static readonly Texture2D?[] Replaced = new Texture2D?[2];

        /// <summary>For checks: whether a launch space mat's worker is still running.</summary>
        internal static bool DebugSpacePending(int side) => SpaceJobs[side] != null && !SpaceJobs[side]!.IsCompleted;

        /// <summary>For checks: the hash of a launch space mat painted now on the main thread (the texture made and let go).</summary>
        internal static ulong DebugMainThreadHash(int side)
        {
            var texture = SpaceTexture(SpacePixels(Space(side), side));
            var hash = LaunchHashes.OfTexture(texture);
            UnityEngine.Object.Destroy(texture);
            return hash;
        }

        /// <summary>For checks: a side's mat texture as drawn now.</summary>
        internal Texture? DebugBase(int side) => _base[side].texture;
    }
}
