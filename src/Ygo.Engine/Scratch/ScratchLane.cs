using System;
using System.Collections.Generic;

namespace Ygo.Engine.Scratch
{
    /// <summary>
    /// One warm scratch duel (JAK-122): a core duel in its own arena that follows the real duel by being fed only the answers
    /// it has not seen yet. Its core state is saved after each catch-up and restored before each rental, so a rollout starts
    /// exactly where the real duel stands. Everything the core said so far is in its journal, which a rented view replays to
    /// the rollout's C#. One renter at a time (<see cref="ScratchPool"/> sees to it); usable from any thread.
    /// </summary>
    internal sealed class ScratchLane : IDisposable
    {
        private readonly Duel _duel;
        private readonly DuelJournal _journal = new DuelJournal();
        private readonly List<byte[]> _fed = new List<byte[]>();
        private bool _started, _saved, _dirty, _disposed;

        public DuelRecipe Recipe { get; }

        public ScratchLane(DuelRecipe recipe)
        {
            Recipe = recipe;
            try { _duel = recipe.Create(arena: true); }
            catch
            {
                // No native duel to free (Duel's constructor frees its own on a throw): skip the finalizer.
                GC.SuppressFinalize(this);
                throw;
            }
            _duel.Recording = _journal;
        }

        ~ScratchLane() => DisposeNative();

        /// <summary>Answers fed so far.</summary>
        public int Fed => _fed.Count;

        public bool Broken { get; private set; }

        /// <summary>Why the lane broke (for the pool's warning).</summary>
        public string BrokenWhy { get; private set; } = "";

        /// <summary>Memory the lane holds: the arena's committed pages and save slot (<see cref="Duel.ArenaHeld"/>) plus its journal.</summary>
        public long Bytes => _disposed ? 0 : _duel.ArenaHeld + _journal.Bytes;

        /// <summary>The arena's high-water mark (what a save copies).</summary>
        public long ArenaUsed => _disposed ? 0 : _duel.ArenaBytes;

        /// <summary>The fed answers no longer match the log's first ones: the lane must be rebuilt from zero.</summary>
        public bool Stale { get; private set; }

        private bool Break(string why)
        {
            Broken = true;
            BrokenWhy = why;
            return false;
        }

        /// <summary>
        /// Checks the answers already fed are still the log's first <see cref="Fed"/> (same bytes); feeds answers[Fed..count) with
        /// a raw pump (Process, GetMessages, SetResponse at each Awaiting); the core must end Awaiting with
        /// <paramref name="count"/> answers fed; then SaveState. False (and Broken) on any miss. If it throws, the lane is broken
        /// too (half fed, not saved): the pool drops it.
        /// </summary>
        public bool CatchUp(IReadOnlyList<byte[]> answers, int count)
        {
            if (Broken || _disposed) return false;
            try { return CatchUpCore(answers, count); }
            catch (Exception e)
            {
                Break("catch-up threw " + e.GetType().Name);
                throw;
            }
        }

        private bool CatchUpCore(IReadOnlyList<byte[]> answers, int count)
        {
            if (count > answers.Count) return Break("asked for more answers than the log has");
            if (count < _fed.Count)
            {
                Stale = true;
                return Break("the log is shorter than what the lane was fed");
            }
            for (int i = 0; i < _fed.Count; i++)
                if (!DuelJournal.SameBytes(_fed[i], answers[i]))
                {
                    Stale = true;
                    return Break("the log differs from what the lane was fed");
                }
            if (_saved && _fed.Count == count && (!_dirty || ScratchPool.Mutant == "leak")) return true;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            // `leak` mutant (checks only): the state a rollout left behind is never restored.
            if (_dirty && ScratchPool.Mutant != "leak")
            {
                if (!_duel.RestoreState()) return Break("restore failed");
                _dirty = false;
            }
            // `stale` mutant (checks only): the lane claims a catch-up it never did.
            if (ScratchPool.Mutant == "stale" && _saved && _fed.Count < count) return true;
            if (_fed.Count == count && _saved) return true;
            if (!_started)
            {
                _duel.Start();
                _started = true;
                if (!PumpToAnswer()) return false;
            }
            while (_fed.Count < count)
            {
                var answer = answers[_fed.Count];
                _duel.SetResponse(answer);
                _fed.Add((byte[])answer.Clone());
                // `pumpfault` mutant (checks only): a failure in the middle of a catch-up, after an answer went in.
                if (ScratchPool.Mutant == "pumpfault") throw new InvalidOperationException("scratch lane: injected pump fault");
                if (!PumpToAnswer()) return false;
            }
            System.Threading.Interlocked.Add(ref ScratchPool.CatchUpTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t0);
            long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
            bool saved = ScratchPool.Mutant != "nosave" && _duel.SaveState();
            System.Threading.Interlocked.Add(ref ScratchPool.SaveTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t1);
            if (!saved) return Break("save failed (arena full or refused)");
            _saved = true;
            return true;
        }

        /// <summary>Process and GetMessages until the core awaits an answer (as DuelRunner calls them).</summary>
        private bool PumpToAnswer()
        {
            for (int guard = 0; guard < 1_000_000; guard++)
            {
                var status = _duel.Process();
                _duel.GetMessages();
                if (status == DuelStatus.Awaiting) return true;
                if (status == DuelStatus.End) return Break("the duel ended before the log did");
            }
            return Break("the core never asked for an answer");
        }

        /// <summary>RestoreState, then a view over the journal. One renter at a time.</summary>
        public Duel Rent()
        {
            if (Broken || !_saved || _disposed) throw new ScratchMismatchException("scratch lane: rented while not caught up");
            if (_dirty && ScratchPool.Mutant != "leak")
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                bool ok = _duel.RestoreState();
                System.Threading.Interlocked.Add(ref ScratchPool.RestoreTicks, System.Diagnostics.Stopwatch.GetTimestamp() - t0);
                if (!ok)
                {
                    Break("restore failed");
                    throw new ScratchMismatchException("scratch lane: restore failed");
                }
            }
            _dirty = true;
            return Duel.View(_duel, _journal);
        }

        /// <summary>A rollout on this lane went wrong: never rent it again.</summary>
        public void MarkBroken(string why) => Break(why);

        public void Dispose()
        {
            DisposeNative();
            GC.SuppressFinalize(this);
        }

        // Also from the finalizer, which runs on objects whose constructor threw (_duel null): it must never throw.
        private void DisposeNative()
        {
            if (_disposed) return;
            _disposed = true;
            _duel?.Dispose();
        }
    }
}
