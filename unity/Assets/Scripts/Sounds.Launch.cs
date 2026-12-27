using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Ygo.Engine.Audio;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-198: every effect's and music track's samples (<see cref="Sfx.Effects"/>, <see cref="Sfx.Music"/> and the headliners'
    /// <see cref="ShowSounds"/>) are synthesised on worker threads started at the top of launch (<see cref="PrepareSamples"/>);
    /// they are pure C# and deterministic. The clips are made on the main thread when the samples are ready: by Update
    /// (<see cref="PollClips"/>), or by the first reader, which waits (<see cref="EnsureClips"/>: Play, the music start,
    /// HasEffect, AddEffect, the checks' reads). Nothing is dropped or late; -mute takes the same path. A worker that fails is
    /// logged once and its samples made on the main thread.
    /// </summary>
    public sealed partial class Sounds
    {
        /// <summary>Every clip by its key ("music:" before a track's), with how its samples are made, in the order clips are made.</summary>
        internal static IEnumerable<(string key, Func<float[]> build)> SampleJobs() =>
            Sfx.Effects.Select(p => (p.Key, p.Value))
                .Concat(Sfx.Music.Select(p => ("music:" + p.Key, p.Value)))
                .Concat(ShowSounds.Builders)
                .Concat(DebugExtraJob is { } extra ? new[] { extra } : Array.Empty<(string, Func<float[]>)>());

        private static Task<List<(string key, float[] samples)>>[]? _synth;
        private static readonly Stopwatch SynthClock = new Stopwatch();
        private static double _synthStartedAt = -1, _synthWaitedMs;
        private static readonly double[] SynthFinishedAt = { -1, -1 };
        private static ManualResetEventSlim? _synthHold;
        private bool _clipsMade;
        private static bool _samplesStarted;

        // ---- The startup check's mutants (-startupmutant <name>) ----
        /// <summary>"dropclip": the worker leaves one effect out (the clips row must fail).</summary>
        private static readonly bool DropClipMutant = StartupLog.HasMutant("dropclip");
        /// <summary>"skipsoundwait": readers don't wait for the worker (the early-Play row must fail).</summary>
        private static readonly bool SkipWaitMutant = StartupLog.HasMutant("skipsoundwait");
        /// <summary>"rethrowclip": a sound that can't be made is tried again every frame (the failing-sound row must fail).</summary>
        private static readonly bool RethrowMutant = StartupLog.HasMutant("rethrowclip");
        private static readonly HashSet<string> _failedLogged = new HashSet<string>();
        private static bool _restartMusic;

        /// <summary>For checks: one more sound, whose builder the check gives (one that throws); null: none.</summary>
        internal static (string key, Func<float[]> build)? DebugExtraJob;

        /// <summary>For checks: the last Play's lookup: its name and whether its clip was there (whatever the volumes).</summary>
        internal static (string name, bool found) DebugLastLookup;

        /// <summary>For checks: whether a clip exists now (never waits).</summary>
        internal static bool DebugHasClip(string key) => _instance != null && _instance._clips.ContainsKey(key);

        /// <summary>For checks: whether every clip has been made (never waits).</summary>
        internal static bool DebugClipsMade => _instance != null && _instance._clipsMade;
        internal const string DroppedByMutant = "draw";

        /// <summary>Starts the samples on two workers (the menu music alone on one, the effects on the other). Main thread; once.</summary>
        public static void PrepareSamples()
        {
            if (_samplesStarted) return;
            _samplesStarted = true;
            if (!SynthClock.IsRunning) SynthClock.Start();
            _synthStartedAt = SynthClock.Elapsed.TotalMilliseconds;
            var jobs = SampleJobs().Where(j => !(DropClipMutant && j.key == DroppedByMutant)).ToList();
            var music = jobs.Where(j => j.key.StartsWith("music:", StringComparison.Ordinal)).ToList();
            var effects = jobs.Except(music).ToList();
            var hold = _synthHold;
            // (Each lane on its own thread, LaunchWorker: a reader's wait can't run it inline on the main thread. A builder that
            // throws leaves only its own sound to the main thread.)
            Task<List<(string, float[])>> Run(List<(string key, Func<float[]> build)> part, int lane) => LaunchWorker.Start($"sounds {lane}", () =>
            {
                hold?.Wait(10000);
                var done = new List<(string, float[])>();
                foreach (var (key, build) in part)
                {
                    try { done.Add((key, build())); }
                    catch (Exception) { } // (made again on the main thread, which logs it if it fails there too)
                }
                SynthFinishedAt[lane] = SynthClock.Elapsed.TotalMilliseconds;
                return done;
            });
            _synth = new[] { Run(effects, 0), Run(music, 1) };
        }

        private static bool SamplesReady => _synth == null || _synth.All(t => t.IsCompleted);

        /// <summary>Makes the clips now if the samples are ready (never waits): Build and every Update.</summary>
        private void PollClips()
        {
            if (!_clipsMade && SamplesReady) MakeClips();
        }

        /// <summary>
        /// PrepareNow: every clip exists when this returns (it waits for the worker, normally done already). True, so readers
        /// can chain it.
        /// </summary>
        private bool EnsureClips()
        {
            if (_clipsMade) return true;
            if (SkipWaitMutant && !SamplesReady) return true; // (-startupmutant skipsoundwait: the reader goes on without them)
            MakeClips();
            return true;
        }

        /// <summary>For readers outside this class (the checks): waits for every clip.</summary>
        public static void PrepareNow() => _instance?.EnsureClips();

        private void MakeClips()
        {
            var made = new Dictionary<string, float[]>();
            if (_synth != null)
            {
                _synthHold?.Set();
                _synthHold = null;
                var waited = Stopwatch.StartNew();
                bool wasDone = SamplesReady;
                foreach (var task in _synth)
                {
                    try { foreach (var (key, samples) in task.Result) made[key] = samples; }
                    catch (Exception e) { UnityEngine.Debug.LogWarning($"sounds: the samples worker failed ({e.GetBaseException().Message}); its sounds made on the main thread"); }
                }
                if (!wasDone) _synthWaitedMs += waited.Elapsed.TotalMilliseconds;
            }
            bool failed = false;
            foreach (var (key, build) in SampleJobs())
            {
                if (DropClipMutant && key == DroppedByMutant) continue;
                if (_clips.ContainsKey(key)) continue; // (made by an earlier try: the rethrowclip mutant's retries)
                // (A failed or missing worker: made here, as before JAK-198. One that fails here too is logged once and left
                // out: a Play of it does nothing, as for an unknown name.)
                if (!made.TryGetValue(key, out var samples))
                {
                    try { samples = build(); }
                    catch (Exception e)
                    {
                        failed = true;
                        if (!RethrowMutant || !_failedLogged.Contains(key)) UnityEngine.Debug.LogWarning($"sounds: {key} couldn't be made ({e.GetBaseException().Message}); left out");
                        _failedLogged.Add(key);
                        continue;
                    }
                }
                _clips[key] = Clip(key, samples);
            }
            // (-startupmutant rethrowclip: a sound that can't be made keeps the clips unmade, so every frame tries again.)
            _clipsMade = !(RethrowMutant && failed);
            if (_restartMusic && _clipsMade)
            {
                _restartMusic = false;
                AudioConfigurationChanged(false); // (the music a check's resynth stopped, from the top, as after a device change)
            }
            if (StartupLog.Active && _synth != null)
                StartupLog.Detail($"worker: sounds started at {_synthStartedAt:0} ms, finished at {SynthFinishedAt[0]:0} (effects) / {SynthFinishedAt[1]:0} (music) ms "
                    + $"(clock from the top of launch); launch waited {_synthWaitedMs:0} ms; {_clips.Count} clips");
            _synth = null;
        }

        /// <summary>For checks: whether the samples worker is still running.</summary>
        internal static bool DebugSamplesPending => _synth != null && !SamplesReady;

        /// <summary>
        /// For checks: forgets every clip and synthesises them again on held workers (they start only when a reader asks), so
        /// the next Play arrives before they are done.
        /// </summary>
        internal static void DebugResynthHeld(bool hold = true)
        {
            var s = _instance;
            if (s == null) return;
            foreach (var t in s._tracks) foreach (var source in t.Sources) if (source != null) source.Stop();
            _restartMusic = true; // (started again once the clips are made, MakeClips)
            s._clips.Clear();
            s._clipsMade = false;
            s._lastPlayed.Clear();
            _synth = null;
            _samplesStarted = false;
            _synthHold = hold ? new ManualResetEventSlim(false) : null;
            PrepareSamples();
        }
    }
}
