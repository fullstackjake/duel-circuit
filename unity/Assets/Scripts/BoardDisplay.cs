using System;
using System.Collections.Generic;
using UnityEngine;

namespace YgoCampaign.Game
{
    public enum BoardMode { Classic = 0, Clear = 1, Custom = 2 }

    /// <summary>
    /// The Board display setting (JAK-96, docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md): a mode and, in Custom, one value per
    /// switch. Classic is the board as it was before the setting existed. Everything the board draws asks the properties
    /// here, never the mode. Only the presentation changes: the duel itself plays the same.
    /// </summary>
    /// <remarks>
    /// Kept in the settings (<see cref="Store"/>: PlayerPrefs, ints), never in a save. Keys: <c>boardMode</c> (0, 1, 2),
    /// <c>boardChosen</c> (0, 1), and Custom's switches <c>boardLargeStats</c>, <c>boardLargeLabels</c>, <c>playableTabs</c>
    /// (the older "Playable card tabs" switch: Custom's Action tags), <c>boardTurnHeader</c>, <c>boardSetLabels</c>,
    /// <c>boardGentleHits</c>. Old settings: no <c>boardMode</c> reads Classic, except <c>playableTabs</c> 1, which reads
    /// Custom with only Action tags on (that player's board as it was). Reading never writes.
    /// </remarks>
    public static class BoardDisplay
    {
        public struct Switches
        {
            public bool LargeStats, LargeLabels, ActionTags, TurnHeader, SetLabels, GentleHits;
            public static Switches Classic => default;
            public static Switches Clear => new Switches
            {
                // (`-boardmutant cleartable`: Clear leaves Card stats Small.)
                LargeStats = BoardView.DebugStage1Mutant != "cleartable", LargeLabels = true, ActionTags = true, TurnHeader = true, SetLabels = true,
            };

            /// <summary>The switches as letters (s l a h c g; "-" for off), for logs and checks.</summary>
            public override string ToString() =>
                $"{(LargeStats ? 's' : '-')}{(LargeLabels ? 'l' : '-')}{(ActionTags ? 'a' : '-')}{(TurnHeader ? 'h' : '-')}{(SetLabels ? 'c' : '-')}{(GentleHits ? 'g' : '-')}";

            /// <summary>The six as a number 0..63 (bit 0 LargeStats ... bit 5 GentleHits), and back: checks walk every set.</summary>
            public int Bits => (LargeStats ? 1 : 0) | (LargeLabels ? 2 : 0) | (ActionTags ? 4 : 0) | (TurnHeader ? 8 : 0) | (SetLabels ? 16 : 0) | (GentleHits ? 32 : 0);
            public static Switches FromBits(int b) => new Switches
            {
                LargeStats = (b & 1) != 0, LargeLabels = (b & 2) != 0, ActionTags = (b & 4) != 0,
                TurnHeader = (b & 8) != 0, SetLabels = (b & 16) != 0, GentleHits = (b & 32) != 0,
            };
            public bool Same(Switches o) => Bits == o.Bits;
        }

        public const string ModeKey = "boardMode", ChosenKey = "boardChosen", StatsKey = "boardLargeStats", LabelsKey = "boardLargeLabels",
            TagsKey = "playableTabs", HeaderKey = "boardTurnHeader", SetLabelsKey = "boardSetLabels", GentleKey = "boardGentleHits";
        /// <summary>Every key the setting reads or writes.</summary>
        public static readonly string[] Keys = { ModeKey, ChosenKey, StatsKey, LabelsKey, TagsKey, HeaderKey, SetLabelsKey, GentleKey };

        public static bool LargeStats => Current.LargeStats;
        public static bool LargeLabels => Current.LargeLabels;
        public static bool ActionTags => Current.ActionTags;
        public static bool TurnHeader => Current.TurnHeader;
        public static bool SetLabels => Current.SetLabels;
        /// <summary>Hits play without the board's shake and the screen's flash. Reduced motion always uses Gentle.</summary>
        public static bool GentleHits => Current.GentleHits || FxSettings.ReducedMotion;
        /// <summary>What the board draws by: <see cref="Override"/>, else the saved mode's set (Custom: its saved switches).</summary>
        public static Switches Current => Override ?? Saved;

        /// <summary>The saved setting's six (no override).</summary>
        public static Switches Saved => Mode switch { BoardMode.Clear => Switches.Clear, BoardMode.Custom => Custom, _ => Switches.Classic };

        // ---- The saved setting -------------------------------------------------------------------------------------------

        // Read once per store and kept until something is written (the board asks these for every card it builds).
        private static IStore? _cachedFor;
        private static BoardMode _mode;
        private static Switches _custom;
        private static bool _chosen;

        private static void Load()
        {
            var store = Store;
            if (ReferenceEquals(_cachedFor, store)) return;
            if (store.Has(ModeKey)) _mode = (BoardMode)Mathf.Clamp(store.Get(ModeKey, 0), 0, 2);
            // Old settings: no mode yet. The ▶ tabs switched on before this stage read as Custom with Action tags on.
            else if (BoardView.DebugStage1Mutant == "oldclear") _mode = BoardMode.Clear; // (the mutant: no key reads as Clear)
            else _mode = store.Get(TagsKey, 0) == 1 && BoardView.DebugStage1Mutant != "tabsclassic" ? BoardMode.Custom : BoardMode.Classic; // (tabsclassic: the mutant drops them)
            _custom = new Switches
            {
                LargeStats = store.Get(StatsKey, 0) == 1, LargeLabels = store.Get(LabelsKey, 0) == 1, ActionTags = store.Get(TagsKey, 0) == 1,
                TurnHeader = store.Get(HeaderKey, 0) == 1, SetLabels = store.Get(SetLabelsKey, 0) == 1, GentleHits = store.Get(GentleKey, 0) == 1,
            };
            _chosen = store.Get(ChosenKey, 0) == 1;
            _cachedFor = store;
        }

        /// <summary>The settings changed under the cache (a check's store swapped or edited): read again on the next ask.</summary>
        public static void Reload() => _cachedFor = null;

        /// <summary>The saved mode. Set: saves, raises <see cref="Changed"/>.</summary>
        public static BoardMode Mode
        {
            get { Load(); return _mode; }
            set
            {
                Store.Set(ModeKey, (int)value);
                Reload();
                Changed?.Invoke();
            }
        }

        /// <summary>Custom's saved switches (what Custom draws). Set: saves, raises <see cref="Changed"/>.</summary>
        public static Switches Custom
        {
            get { Load(); return _custom; }
            set
            {
                WriteCustom(value);
                Reload();
                Changed?.Invoke();
            }
        }

        private static void WriteCustom(Switches s)
        {
            if (BoardView.DebugStage1Mutant == "losecustom") return; // (the mutant: Custom's switches are not saved)
            var store = Store;
            store.Set(StatsKey, s.LargeStats ? 1 : 0);
            store.Set(LabelsKey, s.LargeLabels ? 1 : 0);
            store.Set(TagsKey, s.ActionTags ? 1 : 0);
            store.Set(HeaderKey, s.TurnHeader ? 1 : 0);
            store.Set(SetLabelsKey, s.SetLabels ? 1 : 0);
            store.Set(GentleKey, s.GentleHits ? 1 : 0);
        }

        /// <summary>Custom's switches have been saved at least once (Settings steps into Custom with MakeCustom only before).</summary>
        public static bool CustomSaved => Store.Has(StatsKey);

        /// <summary>Mode becomes Custom, starting from what was showing (so Classic -> Custom changes nothing on the board).</summary>
        public static void MakeCustom()
        {
            var shown = Saved;
            WriteCustom(shown);
            Store.Set(ModeKey, (int)BoardMode.Custom);
            Reload();
            Changed?.Invoke();
        }

        /// <summary>The first-run chooser has been answered (or dismissed).</summary>
        public static bool Chosen { get { Load(); return _chosen; } }

        /// <summary>The chooser dismissed (Esc, pad Back, a click outside; owner decision 2026-12-20): the mode the player
        /// already has stays, switches and all, and the chooser counts as answered. Nothing is redrawn (Changed isn't
        /// raised: nothing the board draws changed). Returns the mode kept.</summary>
        public static BoardMode KeepAsIs()
        {
            if (BoardView.DebugStage1Mutant == "dismissclassic") { Choose(BoardMode.Classic); return BoardMode.Classic; } // (the mutant: the old rule)
            var kept = Mode; // (an old player's ▶ tabs read as Custom here, so they stay)
            Store.Set(ModeKey, (int)kept); // (the same mode, now written out: it no longer hangs on the old-settings rule)
            Store.Set(ChosenKey, 1);
            Reload();
            return kept;
        }

        /// <summary>The chooser's answer: Mode = <paramref name="mode"/>, Chosen = true.</summary>
        public static void Choose(BoardMode mode)
        {
            Store.Set(ChosenKey, 1);
            Mode = mode; // (saves, raises Changed once)
        }

        /// <summary>The board redraws on it: every set of the saved setting.</summary>
        public static event Action? Changed;

        // ---- Checks and previews ---------------------------------------------------------------------------------------

        /// <summary>Checks and previews: wins over the saved setting.</summary>
        public static Switches? Override;

        /// <summary>Draws as <paramref name="s"/> until disposed. Nests; puts back what was there.</summary>
        public static IDisposable As(Switches s)
        {
            var before = Override;
            Override = s;
            return new Scope(() => Override = before);
        }

        private sealed class Scope : IDisposable
        {
            private Action? _undo;
            public Scope(Action undo) => _undo = undo;
            public void Dispose() { _undo?.Invoke(); _undo = null; }
        }

        public interface IStore { bool Has(string key); int Get(string key, int fallback); void Set(string key, int value); }

        private static IStore _store = new PrefsStore();
        /// <summary>Where the setting is kept: PlayerPrefs, or a check's dictionary (<see cref="MemoryStore"/>).</summary>
        public static IStore Store
        {
            get => _store;
            set { _store = value ?? new PrefsStore(); Reload(); }
        }

        private sealed class PrefsStore : IStore
        {
            public bool Has(string key) => PlayerPrefs.HasKey(key);
            public int Get(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
            public void Set(string key, int value) { PlayerPrefs.SetInt(key, value); PlayerPrefs.Save(); }
        }

        /// <summary>For checks: settings in a dictionary (old settings staged, nothing written to PlayerPrefs). Counts its writes.</summary>
        public sealed class MemoryStore : IStore
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public int Writes;
            public MemoryStore(params (string key, int value)[] values) { foreach (var (k, v) in values) Values[k] = v; }
            public bool Has(string key) => Values.ContainsKey(key);
            public int Get(string key, int fallback) => Values.TryGetValue(key, out var v) ? v : fallback;
            public void Set(string key, int value) { Values[key] = value; Writes++; }
        }

        /// <summary>A mode's name as Settings and the chooser show it.</summary>
        public static string Name(BoardMode mode) => mode switch { BoardMode.Clear => "Clear", BoardMode.Custom => "Custom", _ => "Classic" };

        /// <summary>The six in words: "stats Large, labels Standard, tags On, header Off, set labels On, hits Bold".</summary>
        public static string Words(Switches s) =>
            $"stats {(s.LargeStats ? "Large" : "Small")}, labels {(s.LargeLabels ? "Large" : "Standard")}, tags {(s.ActionTags ? "On" : "Off")}, "
            + $"header {(s.TurnHeader ? "On" : "Off")}, set labels {(s.SetLabels ? "On" : "Off")}, hits {(s.GentleHits ? "Gentle" : "Bold")}";

        /// <summary>
        /// What the board draws by, in words: "Classic", "Clear", "Custom (stats Large, ...)"; a run's override says so
        /// ("Clear (this run)").
        /// </summary>
        public static string Describe()
        {
            if (Override is Switches o)
            {
                string named = o.Same(Switches.Classic) ? "Classic" : o.Same(Switches.Clear) ? "Clear" : $"Custom ({Words(o)})";
                return named + " (this run)";
            }
            return Mode == BoardMode.Custom ? $"Custom ({Words(Custom)})" : Name(Mode);
        }

        /// <summary>The values <see cref="Parse"/> takes, in words (its refusal names them).</summary>
        public const string ValidForms = "classic, clear, custom, or custom:<letters> with letters out of slahcg, each at most once";

        /// <summary>
        /// `-boarddisplay classic|clear|custom|custom:&lt;letters&gt;` (s stats, l labels, a action tags, h header, c set card labels,
        /// g gentle hits; capitals and spaces around are fine). Anything else is refused whole: null, and one line in the log
        /// that names it. (`-boardmutant looseparse`: any word that starts with "custom" passes, as before JAK-143.)
        /// </summary>
        public static Switches? Parse(string arg)
        {
            var given = arg ?? "";
            arg = given.Trim().ToLowerInvariant();
            if (arg == "classic") return Switches.Classic;
            if (arg == "clear") return Switches.Clear;
            bool loose = BoardView.DebugStage1Mutant == "looseparse" && arg.StartsWith("custom", StringComparison.Ordinal);
            const string Prefix = "custom:";
            string letters = arg.StartsWith(Prefix, StringComparison.Ordinal) ? arg.Substring(Prefix.Length) : "";
            // ("custom:" alone is refused: the letters were forgotten. "custom" is all off.)
            bool good = arg == "custom" || letters.Length > 0;
            for (int i = 0; i < letters.Length && good; i++) good = "slahcg".IndexOf(letters[i]) >= 0 && letters.IndexOf(letters[i]) == i;
            if (!good && !loose)
            {
                Debug.LogWarning($"board display: \"{given}\" is not a Board display value, so it is ignored (want {ValidForms})");
                return null;
            }
            return new Switches
            {
                LargeStats = letters.Contains("s"), LargeLabels = letters.Contains("l"), ActionTags = letters.Contains("a"),
                TurnHeader = letters.Contains("h"), SetLabels = letters.Contains("c"), GentleHits = letters.Contains("g"),
            };
        }
    }
}
