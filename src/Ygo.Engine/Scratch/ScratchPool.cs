using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Ygo.Engine.Scratch
{
    /// <summary>
    /// The warm scratch duels ("lanes") of one real duel (JAK-122): the planner's rollouts and the summon lookahead run on a
    /// lane that stands where the real duel's first answers lead, instead of a new duel that replays them all. Keyed by the
    /// duel's <see cref="ResponseLog"/>. At most <see cref="AI.TurnPlanner.RolloutThreads"/> lanes, made on demand, each with
    /// one renter at a time; thread-safe. Duels played side by side keep fewer lanes each (<see cref="Share"/>), and lane memory
    /// is capped process-wide (<see cref="MaxBytes"/>).
    /// </summary>
    public sealed class ScratchPool : IDisposable
    {
        private static readonly ConditionalWeakTable<ResponseLog, ScratchPool> Pools = new ConditionalWeakTable<ResponseLog, ScratchPool>();
        private static readonly object Global = new object();
        private static readonly List<WeakReference<ScratchPool>> All = new List<WeakReference<ScratchPool>>();
        private static readonly HashSet<string> Warned = new HashSet<string>();
        private static long _clock;

        private readonly object _gate = new object();
        private readonly List<ScratchLane> _idle = new List<ScratchLane>();
        private readonly HashSet<ScratchLane> _rented = new HashSet<ScratchLane>();
        private readonly Dictionary<ScratchLane, long> _accounted = new Dictionary<ScratchLane, long>();
        private DuelRecipe _recipe;
        private readonly ResponseLog _log;
        private bool _released;
        private long _lastUsed;
        private long _estimate;
        private int _creating; // lanes being made (counted against the lane limit under _gate)
        private bool _serving; // counted in Serving (under _gate): from the duel's first For to its release

        private ScratchPool(DuelRecipe recipe, ResponseLog log)
        {
            _recipe = recipe;
            _log = log;
        }

        ~ScratchPool() => DisposeLanes();

        /// <summary>
        /// Checks only: breaks one part on purpose (mismatch, nosave, query, leak, stale, drop, pumpfault, share, notrim). Never read
        /// from the environment here: only the harness sets it (--snapshot-test --mutant, or YGO_SNAPSHOT_MUTANT read by the harness).
        /// </summary>
        internal static string? Mutant { get; set; }

        /// <summary>
        /// Process-wide cap on lane memory (arena committed pages + save slot + journal), default 768 MiB, YGO_SNAPSHOT_MB
        /// overrides. A new lane is made only if its estimated size fits (idle lanes of the least recently used pools are
        /// disposed to make room); otherwise <see cref="TryRun"/> returns false and the caller uses the replay path.
        /// </summary>
        public static long MaxBytes { get; set; } =
            (long.TryParse(Environment.GetEnvironmentVariable("YGO_SNAPSHOT_MB"), out var mb) && mb > 0 ? mb : 768) * 1024 * 1024;

        private static int _servingNow;

        /// <summary>Duels using lanes now, process-wide: from a duel's first <see cref="For"/> until its pool is released (or collected).</summary>
        public static int Serving => Volatile.Read(ref _servingNow);

        /// <summary>The processors <see cref="Share"/> divides. Set only by checks.</summary>
        internal static int Cores { get; set; } = Environment.ProcessorCount;

        /// <summary>
        /// How many of a duel's rollouts are worth running side by side, <paramref name="most"/> at most (JAK-135): the
        /// processors split between the duels using lanes now, rounded up. A duel on its own (the game) gets
        /// <paramref name="most"/>. In a study that plays ten duels at once the processors are busy already: more rollouts at
        /// once made no duel faster, and each needed a lane of 5 to 9 MiB. It only sets how many run at once, never which
        /// rollouts run or how they are scored, so no choice depends on it.
        /// </summary>
        public static int Share(int most)
        {
            int duels = Serving;
            if (duels <= 1 || Mutant == "share") return most;
            return Math.Max(1, Math.Min(most, (Cores + duels - 1) / duels));
        }

        /// <summary>
        /// Lanes a duel may keep idle above its <see cref="Share"/>. The share moves by one whenever another duel starts or
        /// ends; without the slack each move would throw a warm lane away and pay a whole catch-up to make it again.
        /// </summary>
        private const int SpareLanes = 1;

        /// <summary>What a new lane is assumed to take before any lane of its pool was measured.</summary>
        public const long DefaultLaneEstimate = 8L * 1024 * 1024;

        // Counters, process-wide (Interlocked): for tests and reports.
        public static long LanesCreated, LanesDisposed, LiveLanes, LiveBytes, CatchUpTicks, SaveTicks, RestoreTicks, Overflows, Evictions, Rebuilds, Trims;

        /// <summary>Raised once per kind of failure (a lane broke, memory ran over the cap, a decision fell back...).</summary>
        public static event Action<string>? Warning;

        /// <summary>Lanes of this pool now (idle and rented).</summary>
        public int Lanes { get { lock (_gate) return _idle.Count + _rented.Count; } }

        /// <summary>The pool of a duel, keyed by its ResponseLog; null when !Duel.SnapshotSupported.</summary>
        public static ScratchPool? For(DuelRecipe recipe, ResponseLog log)
        {
            if (!Duel.SnapshotSupported) return null;
            ScratchPool pool;
            lock (Global)
            {
                if (!Pools.TryGetValue(log, out pool!))
                {
                    pool = new ScratchPool(recipe, log);
                    Pools.Add(log, pool);
                    All.RemoveAll(w => !w.TryGetTarget(out _));
                    All.Add(new WeakReference<ScratchPool>(pool));
                }
            }
            if (!ReferenceEquals(pool._recipe, recipe)) pool.UseRecipe(recipe);
            lock (pool._gate) pool.Serve(); // before the duel's first decision asks for its share
            return pool;
        }

        /// <summary>The duel plays (under _gate): it counts in Serving until its release. A released pool used again starts over.</summary>
        private void Serve()
        {
            _released = false;
            if (_serving) return;
            _serving = true;
            Interlocked.Increment(ref _servingNow);
        }

        /// <summary>
        /// Called when a decision's rollouts are done: the duel's idle lanes above its <see cref="Share"/> (and one spare) go,
        /// those that have come least far first (cheapest to make again). They were made while fewer duels played.
        /// </summary>
        internal static void Trim(ResponseLog log)
        {
            if (Mutant == "notrim") return;
            ScratchPool? pool;
            lock (Global)
                if (!Pools.TryGetValue(log, out pool)) return;
            while (true)
            {
                ScratchLane? drop = null;
                lock (pool!._gate)
                {
                    if (pool._idle.Count + pool._rented.Count + pool._creating <= Share(AI.TurnPlanner.RolloutThreads) + SpareLanes) return;
                    foreach (var lane in pool._idle)
                        if (drop == null || lane.Fed < drop.Fed) drop = lane;
                    if (drop == null) return;
                    pool._idle.Remove(drop);
                }
                pool.DisposeLane(drop);
                Interlocked.Increment(ref Trims);
            }
        }

        /// <summary>Another recipe object for the same log: lanes of the old one go as they come back.</summary>
        private void UseRecipe(DuelRecipe recipe)
        {
            List<ScratchLane> drop;
            lock (_gate)
            {
                if (ReferenceEquals(_recipe, recipe)) return;
                _recipe = recipe;
                drop = new List<ScratchLane>(_idle);
                _idle.Clear();
            }
            foreach (var lane in drop) DisposeLane(lane);
        }

        /// <summary>
        /// Runs <paramref name="body"/> on a scratch duel that stands where the log's first <paramref name="count"/> answers lead,
        /// on the calling thread. False when no lane could be had (none free, over the memory cap, lane broken): the caller uses
        /// the replay path. A <see cref="ScratchMismatchException"/> from <paramref name="body"/> is rethrown. Any exception
        /// (from the catch-up, the rental or the body) drops the lane: only a lane whose body ran to its end is kept.
        /// </summary>
        public bool TryRun(int count, Action<Duel> body)
        {
            _lastUsed = Interlocked.Increment(ref _clock);
            ScratchLane? lane = null;
            bool keep = false;
            try
            {
                lane = Acquire(count, out var recipe);
                if (lane == null) return false;
                var answers = _log.Responses;
                if (!lane.CatchUp(answers, count))
                {
                    if (!lane.Stale)
                    {
                        Warn("lane", "scratch lane broke: " + lane.BrokenWhy);
                        return false;
                    }
                    // The log is not what this lane was fed (a planner over a partial log): rebuild from zero.
                    var stale = lane;
                    lane = null;
                    // The replacement holds a creating slot from before the stale lane goes, so no other thread sees a lane
                    // fewer and makes one of its own (the pool would pass its lane limit).
                    lock (_gate) _creating++;
                    try
                    {
                        DisposeLane(stale);
                        Interlocked.Increment(ref Rebuilds);
                        lane = NewLane(recipe);
                    }
                    finally { lock (_gate) _creating--; }
                    if (lane == null) return false;
                    if (!lane.CatchUp(answers, count))
                    {
                        Warn("lane", "scratch lane broke: " + lane.BrokenWhy);
                        return false;
                    }
                }
                if (lane.Fed != count)
                {
                    lane.MarkBroken($"caught up to {lane.Fed} answers, not {count}");
                    Warn("catchup", "scratch lane did not catch up: " + lane.BrokenWhy);
                    return false;
                }
                // A lane just caught up is never thrown away for memory: other idle lanes make room if they can.
                Account(lane);
                MakeRoom(lane);
                var view = lane.Rent();
                try
                {
                    if (Mutant == "query") view.QueryLocation(0, Location.MZone);
                    body(view);
                }
                catch (ScratchMismatchException e)
                {
                    lane.MarkBroken(e.Message);
                    Warn("mismatch", "scratch view disagreed with its journal: " + e.Message);
                    throw;
                }
                keep = true;
                return true;
            }
            finally
            {
                if (lane != null) Return(lane, keep);
            }
        }

        private ScratchLane? Acquire(int count, out DuelRecipe recipe)
        {
            ScratchLane? best = null;
            bool busy = false;
            lock (_gate)
            {
                recipe = _recipe;
                Serve();
                foreach (var lane in _idle)
                    if (lane.Fed <= count && (best == null || lane.Fed > best.Fed)) best = lane;
                int lanes = _idle.Count + _rented.Count + _creating;
                if (best == null && lanes >= AI.TurnPlanner.RolloutThreads && _idle.Count > 0)
                    best = _idle[0]; // every idle lane is past `count`: CatchUp finds it stale and it is rebuilt
                if (best != null)
                {
                    _idle.Remove(best);
                    _rented.Add(best);
                }
                else if (lanes >= AI.TurnPlanner.RolloutThreads) busy = true;
                else _creating++; // this caller makes a lane: the limit holds while it does
            }
            if (best != null) return best;
            if (busy)
            {
                Warn("busy", "every scratch lane of a duel was in use: replay path");
                return null;
            }
            try { return NewLane(recipe); }
            finally { lock (_gate) _creating--; }
        }

        /// <summary>What a new lane of this pool is assumed to take: the largest lane of it measured so far.</summary>
        private long Estimate => Math.Max(Interlocked.Read(ref _estimate), DefaultLaneEstimate / 2);

        /// <summary>A new lane, rented, its estimated size reserved first; null (and the reservation undone) when it does not fit.</summary>
        private ScratchLane? NewLane(DuelRecipe recipe)
        {
            long estimate = Interlocked.Read(ref _estimate) > 0 ? Estimate : DefaultLaneEstimate;
            if (!Reserve(estimate))
            {
                Interlocked.Increment(ref Overflows);
                Warn("memory", $"scratch lanes over the memory cap ({MaxBytes / (1024 * 1024)} MiB): replay path");
                return null;
            }
            ScratchLane lane;
            try { lane = new ScratchLane(recipe); }
            catch (Exception e)
            {
                Interlocked.Add(ref LiveBytes, -estimate);
                if (e is OutOfMemoryException) throw;
                Warn("create", "could not create a scratch lane: " + e.Message);
                return null;
            }
            GC.AddMemoryPressure(estimate);
            Interlocked.Increment(ref LanesCreated);
            Interlocked.Increment(ref LiveLanes);
            lock (_gate)
            {
                _rented.Add(lane);
                _accounted[lane] = estimate;
            }
            return lane;
        }

        /// <summary>Adds <paramref name="bytes"/> to LiveBytes if it fits under the cap (evicting idle lanes if needed).</summary>
        private static bool Reserve(long bytes)
        {
            Interlocked.Add(ref LiveBytes, bytes);
            if (Interlocked.Read(ref LiveBytes) <= MaxBytes || MakeRoom(null)) return true;
            Interlocked.Add(ref LiveBytes, -bytes);
            return false;
        }

        private void Return(ScratchLane lane, bool keep)
        {
            if (keep && !lane.Broken) Account(lane);
            bool dispose;
            lock (_gate)
            {
                _rented.Remove(lane);
                dispose = !keep || lane.Broken || _released || !ReferenceEquals(lane.Recipe, _recipe);
                if (!dispose) _idle.Add(lane);
            }
            if (dispose) DisposeLane(lane);
        }

        /// <summary>Brings LiveBytes (and the GC's memory pressure) in line with the lane's size now.</summary>
        private void Account(ScratchLane lane)
        {
            long now = lane.Bytes, before;
            lock (_gate)
            {
                if (!_accounted.TryGetValue(lane, out before)) return; // disposed meanwhile
                _accounted[lane] = now;
            }
            for (long seen = Interlocked.Read(ref _estimate); now > seen; seen = Interlocked.Read(ref _estimate))
                if (Interlocked.CompareExchange(ref _estimate, now, seen) == seen) break;
            long delta = now - before;
            if (delta == 0) return;
            Interlocked.Add(ref LiveBytes, delta);
            if (delta > 0) GC.AddMemoryPressure(delta);
            else GC.RemoveMemoryPressure(-delta);
        }

        private void DisposeLane(ScratchLane lane)
        {
            long before;
            bool counted;
            lock (_gate)
            {
                counted = _accounted.TryGetValue(lane, out before);
                _accounted.Remove(lane);
                _idle.Remove(lane);
                _rented.Remove(lane);
            }
            if (!counted) return; // already disposed: count it once
            lane.Dispose();
            if (before > 0)
            {
                Interlocked.Add(ref LiveBytes, -before);
                GC.RemoveMemoryPressure(before);
            }
            Interlocked.Increment(ref LanesDisposed);
            Interlocked.Decrement(ref LiveLanes);
        }

        /// <summary>
        /// While lane memory is over the cap: dispose an idle lane of the least recently used pool (never a rented one, never
        /// <paramref name="keep"/>). False when it stays over the cap.
        /// </summary>
        private static bool MakeRoom(ScratchLane? keep)
        {
            while (Interlocked.Read(ref LiveBytes) > MaxBytes)
            {
                ScratchPool? oldest = null;
                lock (Global)
                {
                    foreach (var w in All)
                    {
                        if (!w.TryGetTarget(out var pool)) continue;
                        bool hasIdle;
                        lock (pool._gate) hasIdle = pool._idle.Exists(l => l != keep);
                        if (hasIdle && (oldest == null || pool._lastUsed < oldest._lastUsed)) oldest = pool;
                    }
                }
                if (oldest == null) return false;
                ScratchLane? victim = null;
                lock (oldest._gate)
                {
                    // The lane that has come least far (cheapest to make again).
                    foreach (var l in oldest._idle)
                        if (l != keep && (victim == null || l.Fed < victim.Fed)) victim = l;
                    if (victim != null) oldest._idle.Remove(victim);
                }
                if (victim == null) continue;
                oldest.DisposeLane(victim);
                Interlocked.Increment(ref Evictions);
            }
            return true;
        }

        /// <summary>How many lanes a duel holds now; 0 when it never had a pool. Makes none (for checks).</summary>
        public static int LanesOf(ResponseLog log)
        {
            ScratchPool? pool;
            lock (Global)
                if (!Pools.TryGetValue(log, out pool)) return 0;
            return pool!.Lanes;
        }

        /// <summary>
        /// The duel's lanes go (rented ones as they come back). DuelRunner calls it when its duel finishes; whoever drops a duel
        /// before its end calls it too (the app's DuelController.DropDuel).
        /// </summary>
        public static void Release(ResponseLog log)
        {
            ScratchPool? pool;
            lock (Global)
                if (!Pools.TryGetValue(log, out pool)) return;
            pool!.Dispose();
        }

        /// <summary>Every pool's lanes go (rented ones as they come back).</summary>
        public static void ReleaseAll()
        {
            var pools = new List<ScratchPool>();
            lock (Global)
                foreach (var w in All)
                    if (w.TryGetTarget(out var pool)) pools.Add(pool);
            foreach (var pool in pools) pool.Dispose();
        }

        public void Dispose()
        {
            DisposeLanes();
        }

        private void DisposeLanes()
        {
            List<ScratchLane> idle;
            lock (_gate)
            {
                _released = true;
                if (_serving)
                {
                    _serving = false;
                    Interlocked.Decrement(ref _servingNow);
                }
                idle = new List<ScratchLane>(_idle);
                _idle.Clear();
            }
            foreach (var lane in idle) DisposeLane(lane);
        }

        /// <summary>
        /// Raises <see cref="Warning"/> once per kind (never under a pool's lock). With nobody listening yet (the app starts to
        /// after its first duel is made) the kind isn't used up: the next one is heard.
        /// </summary>
        internal static void Warn(string kind, string message)
        {
            var heard = Warning;
            if (heard == null) return;
            lock (Warned)
                if (!Warned.Add(kind)) return;
            heard(message);
        }

        /// <summary>Tests only: warnings may be raised again.</summary>
        internal static void ResetWarnings()
        {
            lock (Warned) Warned.Clear();
        }
    }
}
