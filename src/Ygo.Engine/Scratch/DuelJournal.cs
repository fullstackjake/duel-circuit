using System;
using System.Collections.Generic;

namespace Ygo.Engine.Scratch
{
    /// <summary>
    /// A scratch view could not stand where the real duel stands: a call that does not match the journal's next entry, an
    /// answer that differs from the recorded one, or a question about the board (QueryLocation) before the journal's end.
    /// Derives from <see cref="Exception"/> directly, never from <see cref="InvalidOperationException"/>: the planner turns
    /// that one into "a bad line", and this one must reach the decision, which is then scored again on the replay path.
    /// </summary>
    public sealed class ScratchMismatchException : Exception
    {
        public ScratchMismatchException(string message) : base(message) { }
    }

    /// <summary>
    /// What a scratch lane's core said so far (JAK-122): every Start, Process (and its status), GetMessages (and the messages)
    /// and SetResponse (and the bytes), in order. A view (<see cref="Duel.View"/>) replays it to the rollout's C#, so the C#
    /// sees exactly what a replay from the first answer shows it, without the core doing the work again.
    /// </summary>
    internal sealed class DuelJournal
    {
        internal enum Kind : byte { Start, Process, GetMessages, SetResponse }

        internal sealed class Entry
        {
            public Kind What;
            public DuelStatus Status;
            public byte[][]? Messages;
            public byte[]? Response;
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public int Count => _entries.Count;

        /// <summary>Managed memory the journal holds, roughly (entries, message arrays and answers).</summary>
        public long Bytes { get; private set; }

        private const int EntryOverhead = 64, ArrayOverhead = 32;

        public Entry this[int index] => _entries[index];

        /// <summary>QueryLocation calls a view refused because journal entries remained (process-wide, for reports).</summary>
        public static long EarlyQueries;

        /// <summary>Messages kept, process-wide (for reports).</summary>
        public static long MessagesKept;

        public void AddStart() => Add(new Entry { What = Kind.Start }, 0);

        public void AddProcess(DuelStatus status) => Add(new Entry { What = Kind.Process, Status = status }, 0);

        public void AddMessages(List<byte[]> messages)
        {
            long bytes = ArrayOverhead + 8L * messages.Count;
            foreach (var m in messages) bytes += ArrayOverhead + m.Length;
            Add(new Entry { What = Kind.GetMessages, Messages = messages.ToArray() }, bytes);
            System.Threading.Interlocked.Add(ref MessagesKept, messages.Count);
        }

        public void AddResponse(byte[] response) => Add(new Entry { What = Kind.SetResponse, Response = (byte[])response.Clone() }, ArrayOverhead + response.Length);

        private void Add(Entry entry, long bytes)
        {
            _entries.Add(entry);
            Bytes += EntryOverhead + bytes;
        }

        /// <summary>
        /// A GetMessages entry's messages as a fresh list (the arrays are shared: readers never write into a message). The
        /// <c>drop</c> mutant (checks only) leaves out the first LP-changing message of each batch.
        /// </summary>
        public List<byte[]> Messages(Entry entry)
        {
            var list = new List<byte[]>(entry.Messages!);
            if (ScratchPool.Mutant == "drop")
            {
                int at = list.FindIndex(m => m.Length > 0 && (m[0] == Msg.Damage || m[0] == Msg.PayLpCost || m[0] == Msg.Recover));
                if (at >= 0) list.RemoveAt(at);
            }
            return list;
        }

        public static bool SameBytes(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
