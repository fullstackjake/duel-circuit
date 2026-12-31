using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;
using Ygo.Engine.Campaign;
using Ygo.Engine.Interactive;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-96 stage 3 rows, part A (docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md, "Check rows"): the setting's
    /// table and storage (S3-1a..c), the Settings screen's rows (S3-1d), the first-run chooser (S3-7a..c), old settings
    /// (S3-8) and drawing only (S3-9). Every row sets the Board display it needs itself (an in-memory store and
    /// <see cref="BoardDisplay.Override"/>), so it runs the same on a `-boarddisplay classic` and a `-boarddisplay clear` run;
    /// nothing is written to the saved settings. Everything changed is put back on every exit path: the window, the store,
    /// the override, Reduced motion, the pad style, the card pictures, the pointer, Settings, an open chooser, the duel.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>Part A's `-boardmutant` names and every row each one fails, its own row first (as the runs show them).</summary>
        private static readonly (string name, string rows)[] BoardStage3aMutantNames =
        {
            // Every row each mutant failed in the fix-round runs (S3-0b is C's Stage3c row, which also sees these two).
            ("cleartable", "S3-1a, S3-7a, S3-0b"), ("losecustom", "S3-1a, S3-1b, S3-1d, S3-0b"), ("oldclear", "S3-1c, S3-1d, S3-7b, S3-7c, S3-8"),
            ("norows", "S3-1d"), ("picturechooser", "S3-7a"), ("deadpad", "S3-7b, S3-7d, S3-7e, S3-7g"), ("everyduel", "S3-7c, S3-8, S3-9"),
            ("gentlefast", "S3-9"),
            // The fix round: Start and View reach the duel under the chooser; old ▶ tabs read as Classic.
            ("pausethrough", "S3-7b"), ("tabsclassic", "S3-1c, S3-7b, S3-8"),
            // Owner decision 2026-12-20: a dismissal picks Classic as before (old ▶ tabs lost).
            ("dismissclassic", "S3-7b, S3-8"),
            // The leftovers (JAK-141, JAK-143): the chooser's look and guards, `-boarddisplay`'s values, and your own duel's holds.
            ("looseparse", "S3-1e"), ("smallhint", "S3-7a"), ("boardmarker", "S3-7d, S3-7g"), ("blueclear", "S3-7d"), ("chooserstrip", "S3-7d"),
            ("deadesc", "S3-7b, S3-7e"), ("escthrough", "S3-7e"), ("clickthrough", "S3-7e"), ("humanhold", "S3-9"),
            // The review's round: the chooser's own frame, a hidden pointer's hover, and the A that picks.
            ("noframe", "S3-7d, S3-7f"), ("hiddenhover", "S3-7d"), ("padclick", "S3-7g"),
        };

        /// <summary>`-boardmutant gentlefast`: a hit's hold cut by half when Gentle hits are on (what S3-9 must catch). Called after each Fx.Play.</summary>
        private void Stage3aAfterPlay(List<DuelEvent> events)
        {
            // `-boardmutant humanhold`: in a duel of your own, Large labels hold each batch 0.1 s longer (only S3-9's second pass sees it).
            if (BoardView.DebugStage1Mutant == "humanhold" && _human != null && BoardDisplay.LargeLabels && Stage3aBatchLength() > 0
                && typeof(BoardFx).GetField("_busyUntil", BindingFlags.NonPublic | BindingFlags.Instance) is FieldInfo hold && hold.GetValue(_view.Fx) is float held)
                hold.SetValue(_view.Fx, held + 0.1f);
            bool hit = false;
            for (int i = 0; i < events.Count && !hit; i++) hit = events[i].Kind == DuelEventKind.Damage;
            if (!hit) return;
            _stage3aHitBatches++; // (S3-9 says how many batches held a hit, so a run without one can't pass by accident)
            if (BoardView.DebugStage1Mutant != "gentlefast") return;
            Debug.Log($"board check: note gentlefast: a hit batch, Gentle hits {BoardDisplay.GentleHits}, held {Stage3aBatchLength():0.000} s");
            if (!BoardDisplay.GentleHits) return;
            if (typeof(BoardFx).GetField("_busyUntil", BindingFlags.NonPublic | BindingFlags.Instance) is FieldInfo busy && busy.GetValue(_view.Fx) is float until)
                busy.SetValue(_view.Fx, Time.unscaledTime + Mathf.Max(0, until - Time.unscaledTime) * 0.5f);
            Debug.Log($"board check: note gentlefast: cut to {Stage3aBatchLength():0.000} s");
        }

        /// <summary>For S3-9: batches with a hit (a Damage event) played since the count was reset.</summary>
        private int _stage3aHitBatches;

        /// <summary>True only while row S3-9 plays its duels: Update calls <see cref="Stage3aAfterPlay"/> then, never in a game.</summary>
        private bool _stage3aWatch;

        /// <summary>CampaignState.Profile has a private setter: S3-7c stages a campaign start with none loaded, then puts it back.</summary>
        private void Stage3aSetProfile(Profile? profile) =>
            typeof(CampaignState).GetProperty("Profile", BindingFlags.Public | BindingFlags.Instance)!.SetValue(_campaign, profile);

        /// <summary>The -mods folder as files, sizes and write times (S3a's rows must leave it as they found it).</summary>
        private string Stage3aModsSnapshot()
        {
            if (_modsRoot.Length == 0 || !Directory.Exists(_modsRoot)) return "";
            return string.Join("\n", Directory.GetFiles(_modsRoot, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => { var i = new FileInfo(f); return $"{f.Substring(_modsRoot.Length)} {i.Length} {i.LastWriteTimeUtc.Ticks}"; }));
        }

        /// <summary>The batch's hold from now, as BoardFx set it (S3-9 sums them; read, never written, outside the mutant).</summary>
        private float Stage3aBatchLength() =>
            typeof(BoardFx).GetField("_busyUntil", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_view.Fx) is float until
                ? Mathf.Max(0, until - Time.unscaledTime) : -1;

        private IEnumerator BoardStage3aRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            var store0 = BoardDisplay.Store;
            var override0 = BoardDisplay.Override;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            bool paused0 = _paused, ignore0 = BoardView.DebugIgnorePointer, dev0 = _view.DevPanel, hidden0 = _view.Dialogs.Hidden;
            var art0 = CardView.Art;
            int speed0 = speedIndex, seed0 = seed;
            var picks0 = (_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]);
            var profile0 = _campaign.Profile;
            var library0 = string.Join(",", _library.Names);
            var mods0 = Stage3aModsSnapshot();
#if ENABLE_INPUT_SYSTEM
            var style0 = PadSettings.Style;
#endif
            _paused = true;
            BoardView.DebugIgnorePointer = true;
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: S3a rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            var kit = new Stage3aKit();
            var rows = Stage1Flat(BoardStage3aBody(folder, report, kit));
            while (true)
            {
                object? current;
                try
                {
                    if (!rows.MoveNext()) break;
                    current = rows.Current;
                }
                catch (Exception ex)
                {
                    report($"S3a rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows catch their own exceptions above).
            if (BoardChooser.Current is BoardChooser open) open.Close();
            if (_settings.IsOpen) _settings.Close();
            _chooserInRows = false;
            _chooserDue = false;
            _stage3aWatch = false;
            if (!ReferenceEquals(_campaign.Profile, profile0)) Stage3aSetProfile(profile0);
            BoardDisplay.Store = store0;
            BoardDisplay.Override = override0;
            FxSettings.ReducedMotionOverride = reduced0;
            CardView.Art = art0;
            CardView.PlainFaces = false;
#if ENABLE_INPUT_SYSTEM
            PadSettings.Style = style0;
            kit.RemoveDevices();
#endif
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            if (kit.DuelReplaced)
            {
                // The check's duel as it was set up (BoardCheck): you at seat 0 with its deck, seed 7, run to your first decision.
                (_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]) = picks0;
                _pickCharacter[0] = -1; // (earlier rows may have left bots in both seats: the check's duel is yours)
                _pickDeck[0] = "classic";
                var cliArgs = Environment.GetCommandLineArgs();
                int deckArg = Array.IndexOf(cliArgs, "-deck");
                if (deckArg >= 0 && deckArg + 1 < cliArgs.Length) _pickDeck[0] = cliArgs[deckArg + 1];
                seed = 7;
                NewDuel();
                _paused = false;
                speedIndex = 5;
                UpdateControls();
                var until = Time.realtimeSinceStartup + 40;
                while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current != null && _runner != null && _runner.IsWaiting) && !_announcedResult) yield return null;
                report($"S3a rows put back a duel of yours paused at a decision ({_view.Prompt.Current?.Prompt.GetType().Name ?? "none"}, turn {_board.Turn})",
                    _view.Prompt.Current != null);
            }
            _paused = true;
            speedIndex = speed0;
            UpdateControls();
            _view.Dialogs.SetHidden(hidden0);
            BoardView.DebugIgnorePointer = ignore0;
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            {
                var library1 = string.Join(",", _library.Names);
                var mods1 = Stage3aModsSnapshot();
                var modsDiff = mods1 == mods0 ? "" : string.Join(", ", mods1.Split('\n').Except(mods0.Split('\n')).Concat(mods0.Split('\n').Except(mods1.Split('\n'))).Take(6));
                report($"S3a rows leave the campaign as it was: profile {(ReferenceEquals(_campaign.Profile, profile0) ? "the same" : "CHANGED")} ({(profile0 == null ? "none" : "loaded")}), "
                       + $"library {(library1 == library0 ? "the same" : "CHANGED")} ({_library.Names.Count} decks), -mods files {(mods1 == mods0 ? "the same" : $"CHANGED: {modsDiff}")}",
                    ReferenceEquals(_campaign.Profile, profile0) && library1 == library0 && mods1 == mods0);
            }
            report($"S3a rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0}) and the setting "
                   + $"(store {(ReferenceEquals(BoardDisplay.Store, store0) ? "the saved one" : "NOT the saved one")}, {BoardDisplay.Describe()})",
                Screen.width == width0 && Screen.height == height0 && ReferenceEquals(BoardDisplay.Store, store0));
        }

        /// <summary>The rows' own input devices and what they replaced (taken away at the end).</summary>
        private sealed class Stage3aKit
        {
            public bool DuelReplaced;
#if ENABLE_INPUT_SYSTEM
            public Mouse? Mouse;
            public Keyboard? Keys;
            public Gamepad? Pad;
            public void RemoveDevices()
            {
                if (Mouse != null) InputSystem.RemoveDevice(Mouse);
                if (Keys != null) InputSystem.RemoveDevice(Keys);
                if (Pad != null) InputSystem.RemoveDevice(Pad);
                Mouse = null; Keys = null; Pad = null;
            }
#endif
        }

        private IEnumerator BoardStage3aBody(string folder, Action<string, bool> Report, Stage3aKit kit)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Wait(float seconds)
            {
                var until = Time.unscaledTime + seconds;
                while (Time.unscaledTime < until) yield return null;
            }
            IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-{name}.png"));
                yield return null;
            }
            static string F(Rect r) => $"({r.xMin:0},{r.yMin:0})-({r.xMax:0},{r.yMax:0})";
            static Vector2 Centre(RectTransform rt) => BoardChooser.ScreenRect(rt).center;
            var sizes = new[] { (1920, 1080), (1280, 800), (1280, 720) };
            BoardDisplay.MemoryStore Fresh(params (string, int)[] values)
            {
                var s = new BoardDisplay.MemoryStore(values);
                BoardDisplay.Store = s;
                return s;
            }
            bool Is(BoardDisplay.Switches want) =>
                BoardDisplay.LargeStats == want.LargeStats && BoardDisplay.LargeLabels == want.LargeLabels && BoardDisplay.ActionTags == want.ActionTags
                && BoardDisplay.TurnHeader == want.TurnHeader && BoardDisplay.SetLabels == want.SetLabels && BoardDisplay.Current.GentleHits == want.GentleHits;
            string Now() => BoardDisplay.Current.ToString();

#if ENABLE_INPUT_SYSTEM
            kit.Mouse = InputSystem.AddDevice<Mouse>("Stage3aMouse");
            kit.Keys = InputSystem.AddDevice<Keyboard>("Stage3aKeys");
            kit.Pad = InputSystem.AddDevice<Gamepad>("Stage3aPad");
            var mouse = kit.Mouse;
            var keys = kit.Keys;
            var pad = kit.Pad;
            Vector2 parked = new Vector2(2, 2);
            void Put(Vector2 at, bool down) => InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, down));
            IEnumerator Click(Vector2 at)
            {
                Put(at, false);
                yield return Frames(3);
                Put(at, true);
                yield return Frames(2);
                Put(at, false);
                yield return Frames(3);
                Put(parked, false);
                yield return Frames(2);
            }
            IEnumerator Key(UnityEngine.InputSystem.Key key)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Pad(GamepadButton button)
            {
                pad.MakeCurrent();
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }
            // The button an action is bound to now (a row earlier in the check rebinds Back, in memory).
            GamepadButton Bound(PadAction action) => ControllerBindings.Get(action) switch
            {
                "buttonEast" => GamepadButton.East, "buttonNorth" => GamepadButton.North, "buttonWest" => GamepadButton.West, _ => GamepadButton.South,
            };
            Put(parked, false);
#endif
            FxSettings.ReducedMotionOverride = false;
            BoardDisplay.Override = null; // (rows that test the saved setting read it; the others set their own)
            yield return Resize(1920, 1080);

            // ==== S3-1a: the table; each mode's six through the properties; Changed once per set ===============================
            {
                int changed = 0;
                void Count() => changed++;
                BoardDisplay.Changed += Count;
                var notes = new List<string>();
                bool ok = true;
                try
                {
                    var cl = BoardDisplay.Switches.Classic;
                    var cr = BoardDisplay.Switches.Clear;
                    bool table = cl.Bits == 0 && cr.LargeStats && cr.LargeLabels && cr.ActionTags && cr.TurnHeader && cr.SetLabels && !cr.GentleHits;
                    notes.Add($"Classic {cl}, Clear {cr} (want ------ and slahc-)");
                    ok &= table;
                    Fresh();
                    var custom = new BoardDisplay.Switches { LargeStats = true, ActionTags = true, GentleHits = true };
                    foreach (var (mode, want) in new[] { (BoardMode.Clear, cr), (BoardMode.Classic, cl), (BoardMode.Custom, default(BoardDisplay.Switches)) })
                    {
                        int c0 = changed;
                        BoardDisplay.Mode = mode;
                        bool once = changed - c0 == 1;
                        bool right = Is(want);
                        notes.Add($"Mode {mode}: {Now()} (Changed {changed - c0}x)");
                        ok &= once && right && BoardDisplay.Mode == mode;
                    }
                    int c1 = changed;
                    BoardDisplay.Custom = custom;
                    bool customOnce = changed - c1 == 1;
                    notes.Add($"Custom = {custom}: {Now()} (Changed {changed - c1}x)");
                    ok &= customOnce && Is(custom);
                    // GentleHits folds in Reduced motion; Current.GentleHits does not.
                    BoardDisplay.Mode = BoardMode.Classic;
                    FxSettings.ReducedMotionOverride = true;
                    bool folded = BoardDisplay.GentleHits && !BoardDisplay.Current.GentleHits;
                    FxSettings.ReducedMotionOverride = false;
                    notes.Add($"Classic with Reduced motion: GentleHits {BoardDisplay.GentleHits}, Current.GentleHits {BoardDisplay.Current.GentleHits}");
                    ok &= folded && !BoardDisplay.GentleHits;
                    // The override wins, and As nests and puts back.
                    using (BoardDisplay.As(cr))
                    {
                        bool outer = Is(cr);
                        using (BoardDisplay.As(cl)) ok &= Is(cl);
                        ok &= outer && Is(cr);
                    }
                    ok &= BoardDisplay.Override == null && Is(cl);
                }
                finally { BoardDisplay.Changed -= Count; }
                Report($"S3-1a the table and the modes: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-1b: round trips on an in-memory store; Custom survives a trip; MakeCustom changes nothing drawn =========
            {
                var notes = new List<string>();
                bool ok = true;
                var s = Fresh();
                BoardDisplay.MemoryStore Reread() { var copy = new BoardDisplay.MemoryStore(); foreach (var kv in s.Values) copy.Values[kv.Key] = kv.Value; BoardDisplay.Store = copy; s = copy; return copy; }
                foreach (BoardMode mode in new[] { BoardMode.Clear, BoardMode.Custom, BoardMode.Classic })
                {
                    BoardDisplay.Mode = mode;
                    Reread();
                    if (BoardDisplay.Mode != mode) { ok = false; notes.Add($"Mode {mode} read back as {BoardDisplay.Mode}"); }
                }
                int bad = 0;
                for (int b = 0; b < 64; b++)
                {
                    BoardDisplay.Custom = BoardDisplay.Switches.FromBits(b);
                    Reread();
                    if (BoardDisplay.Custom.Bits != b) { bad++; if (bad <= 3) notes.Add($"Custom {BoardDisplay.Switches.FromBits(b)} read back as {BoardDisplay.Custom}"); }
                }
                notes.Add($"64 Custom sets written and read back by a fresh read: {64 - bad} equal");
                ok &= bad == 0;
                var x = new BoardDisplay.Switches { LargeLabels = true, TurnHeader = true, GentleHits = true };
                BoardDisplay.Custom = x;
                BoardDisplay.Mode = BoardMode.Custom;
                BoardDisplay.Mode = BoardMode.Classic;
                Reread();
                BoardDisplay.Mode = BoardMode.Custom;
                Reread();
                notes.Add($"Custom {x} after Classic and back: {Now()}");
                ok &= Is(x);
                foreach (var from in new[] { BoardMode.Classic, BoardMode.Clear })
                {
                    s = Fresh();
                    BoardDisplay.Mode = from;
                    var before = BoardDisplay.Current;
                    BoardDisplay.MakeCustom();
                    Reread();
                    notes.Add($"MakeCustom from {from}: {before} -> {Now()} (mode {BoardDisplay.Mode})");
                    ok &= BoardDisplay.Mode == BoardMode.Custom && BoardDisplay.Current.Same(before);
                }
                Report($"S3-1b round trip: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-1c: old settings: none reads Classic; ▶ tabs on reads Custom with only Action tags; nothing written ========
            {
                var notes = new List<string>();
                bool ok = true;
                var empty = Fresh();
                notes.Add($"empty: {BoardDisplay.Mode}, {Now()}, chosen {BoardDisplay.Chosen}, {empty.Writes} writes");
                ok &= BoardDisplay.Mode == BoardMode.Classic && Is(BoardDisplay.Switches.Classic) && !BoardDisplay.Chosen && empty.Writes == 0;
                var tabs = Fresh(("playableTabs", 1));
                notes.Add($"playableTabs 1: {BoardDisplay.Mode}, {Now()}, chosen {BoardDisplay.Chosen}, {tabs.Writes} writes");
                ok &= BoardDisplay.Mode == BoardMode.Custom && Is(new BoardDisplay.Switches { ActionTags = true }) && !BoardDisplay.Chosen && tabs.Writes == 0;
                if (FxSettings.PlayableTabsOverride == null) ok &= FxSettings.PlayableTabs; // (FxSettings' tabs are the Action tags)
                var older = Fresh(("fxShortRepeats", 1), ("fxReducedMotion", 0), ("fxScenes", 1), ("fxCutIns", 0), ("fxShake", 1), ("fxPrized", 1),
                    ("fxFlashes", 0), ("fxSlowCombos", 1), ("playableTabs", 0), ("cardTermHelp", 1), ("foilIntensity", 2), ("cardTilt", 0), ("textSize", 2));
                notes.Add($"every older key, no board key: {BoardDisplay.Mode}, {Now()}, chosen {BoardDisplay.Chosen}, {older.Writes} writes");
                ok &= BoardDisplay.Mode == BoardMode.Classic && Is(BoardDisplay.Switches.Classic) && !BoardDisplay.Chosen && older.Writes == 0;
                ok &= !empty.Values.Keys.Any() && tabs.Values.Count == 1 && older.Values.Count == 13;
                Report($"S3-1c old settings: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-1d: the Settings screen ==============================================================================
#if ENABLE_INPUT_SYSTEM
            {
                var notes = new List<string>();
                bool ok = true;
                Fresh();
                BoardDisplay.Override = null;
                _settings.Open();
                yield return Frames(4);
                string? Value(string row) => _settings.DebugRowValue(row);
                var subNames = new[] { "Card stats", "Label size", "Action tags", "Turn header", "Set card labels", "Hit effects" };
                bool SubsShown() => subNames.Any(n => _settings.DebugPadRow(n) != null);
                var rows0 = _settings.DebugPadRows();
                int at = rows0.IndexOf("Board display");
                bool first = at >= 0 && at + 1 < rows0.Count && rows0[at + 1] == "Repeated animations";
                notes.Add($"Board display row {(at >= 0 ? "first under DUEL PRESENTATION" : "MISSING")} ({first}), value {Value("Board display")}, "
                          + $"switch rows {(SubsShown() ? "SHOWN" : "absent")}, \"Playable card tabs\" {(rows0.Contains("Playable card tabs") ? "STILL THERE" : "gone")}");
                ok &= first && Value("Board display") == "Classic" && !SubsShown() && !rows0.Contains("Playable card tabs");
                // By click (the mouse on its value button): Classic -> Clear -> Custom -> Classic.
                var seen = new List<string?>();
                for (int i = 0; i < 3; i++)
                {
                    _settings.DebugShowRow("Board display");
                    yield return Frames(2);
                    if (_settings.DebugRowButton("Board display") is RectTransform b) yield return Click(Centre(b));
                    yield return Frames(2);
                    seen.Add($"{Value("Board display")}{(SubsShown() ? "+rows" : "")}");
                }
                notes.Add($"clicks: {string.Join(" -> ", seen)}");
                ok &= string.Join(",", seen) == "Clear,Custom+rows,Classic";
                // By keys: the value button selected (the UI's arrow navigation), Enter.
                seen.Clear();
                for (int i = 0; i < 3; i++)
                {
                    _settings.DebugShowRow("Board display");
                    yield return Frames(2);
                    if (_settings.DebugRowButton("Board display") is RectTransform b) EventSystem.current?.SetSelectedGameObject(b.gameObject);
                    yield return Frames(1);
                    yield return Key(UnityEngine.InputSystem.Key.Enter);
                    yield return Frames(2);
                    seen.Add(Value("Board display"));
                }
                EventSystem.current?.SetSelectedGameObject(null);
                notes.Add($"Enter: {string.Join(" -> ", seen)}");
                ok &= string.Join(",", seen) == "Clear,Custom,Classic";
                // By the pad (the Highlight style): Right steps forward, Left back; Left from Classic gives Custom.
                seen.Clear();
                PadSettings.Style = PadStyle.Highlight;
                PadFocus.DebugReset();
                yield return Frames(3);
                yield return Pad(GamepadButton.DpadUp); // (the first press brings the frame)
                yield return Frames(2);
                foreach (var dir in new[] { GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadLeft, GamepadButton.DpadLeft })
                {
                    if (_settings.DebugPadRow("Board display") is RectTransform row) PadFocus.FocusOn(row);
                    yield return Frames(2);
                    yield return Pad(dir);
                    yield return Frames(2);
                    seen.Add(Value("Board display"));
                }
                PadSettings.Style = PadStyle.Cursor;
                notes.Add($"pad Right x3, Left x2: {string.Join(" -> ", seen)}");
                ok &= string.Join(",", seen) == "Clear,Custom,Classic,Custom,Clear";
                // Custom (never set before: its switches all off): the six rows in order, their values, their buttons in the
                // value column, the rule.
                Fresh();
                BoardDisplay.Mode = BoardMode.Custom;
                _settings.Close();
                _settings.Open();
                yield return Frames(3);
                var rows1 = _settings.DebugPadRows();
                int bd = rows1.IndexOf("Board display");
                var after = bd >= 0 ? rows1.Skip(bd + 1).Take(6).ToList() : new List<string>();
                bool order = after.SequenceEqual(subNames) && bd + 7 < rows1.Count && rows1[bd + 7] == "Repeated animations";
                notes.Add($"Custom's rows: {string.Join(", ", after)} ({(order ? "in order" : "NOT in order")})");
                ok &= order;
                var wantValues = new[] { "Small", "Standard", "Off", "Off", "Off", "Bold" };
                var values = subNames.Select(Value).ToList();
                ok &= values.SequenceEqual(wantValues);
                notes.Add($"values {string.Join("/", values)}");
                _settings.DebugScroll(1);
                _settings.DebugShowRow("Card stats");
                yield return Frames(2);
                Canvas.ForceUpdateCanvases();
                var topButton = _settings.DebugRowButton("Board display");
                float topX = topButton != null ? BoardChooser.ScreenRect(topButton).xMin : -1;
                float worstX = subNames.Select(n => _settings.DebugRowButton(n) is RectTransform sb ? Mathf.Abs(BoardChooser.ScreenRect(sb).xMin - topX) : 999).Max();
                var subRects = subNames.Select(n => _settings.DebugPadRow(n) is RectTransform sr ? BoardChooser.ScreenRect(sr) : default).ToList();
                var rule = _settings.DebugBoardRule;
                var ruleRect = rule != null ? BoardChooser.ScreenRect(rule) : default;
                float yTop = subRects.Max(r => r.yMax), yBottom = subRects.Min(r => r.yMin);
                bool ruleSpans = rule != null && Mathf.Abs(ruleRect.yMax - yTop) <= 1 && Mathf.Abs(ruleRect.yMin - yBottom) <= 1;
                notes.Add($"value buttons' x off the top row's by {worstX:0.0} px at most; rule {(rule != null ? F(ruleRect) : "MISSING")} over the rows {yBottom:0}..{yTop:0}");
                ok &= worstX <= 1 && ruleSpans;
                // Each switch row steps its switch, and the board's property follows (and back).
                var props = new Func<bool>[] { () => BoardDisplay.LargeStats, () => BoardDisplay.LargeLabels, () => BoardDisplay.ActionTags,
                    () => BoardDisplay.TurnHeader, () => BoardDisplay.SetLabels, () => BoardDisplay.Current.GentleHits };
                var stepped = new List<string>();
                for (int i = 0; i < subNames.Length; i++)
                {
                    var name = subNames[i];
                    bool p0 = props[i]();
                    var v0 = Value(name);
                    _settings.DebugShowRow(name);
                    yield return Frames(2);
                    if (_settings.DebugRowButton(name) is RectTransform sb) yield return Click(Centre(sb));
                    bool p1 = props[i]();
                    var v1 = Value(name);
                    _settings.DebugShowRow(name);
                    yield return Frames(2);
                    if (_settings.DebugRowButton(name) is RectTransform sb2) yield return Click(Centre(sb2));
                    bool p2 = props[i]();
                    stepped.Add($"{name} {v0}->{v1} ({p0}->{p1}->{p2})");
                    ok &= p1 != p0 && p2 == p0 && v1 != v0;
                }
                notes.Add($"switches: {string.Join(", ", stepped)}");
                Report($"S3-1d the Settings screen: {string.Join("; ", notes)}", ok);

                // The text rule and the shots at the three sizes, with Custom's rows on screen.
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    _settings.DebugShowRow("Board display");
                    yield return Frames(3);
                    Canvas.ForceUpdateCanvases();
                    bool rowsThere = subNames.Prepend("Board display").All(n => _settings.DebugPadRow(n) != null);
                    var ruleLines = new List<(string, bool)>();
                    yield return Shot($"s3-settings-custom-{w}x{h}");
                    yield return TextRule($"board-s3-settings-custom-{w}x{h}", (what, good) => ruleLines.Add((what, good)));
                    bool ruleOk = ruleLines.All(l => l.Item2);
                    Report($"S3-1d text rule at {w}x{h} with Custom's rows {(rowsThere ? "shown" : "MISSING")}: "
                           + string.Join(" | ", ruleLines.Select(l => l.Item1)), rowsThere && ruleOk && ruleLines.Count > 0);
                }
                yield return Resize(1920, 1080);
                _settings.Close();
            }
#endif

            // ==== S3-1e: `-boarddisplay`'s values: the valid forms read as written, anything else is refused with one line =====
            {
                var notes = new List<string>();
                bool ok = true;
                var refusals = new List<string>();
                void Hear(string line, string stack, LogType type) { if (line.StartsWith("board display: ") && line.Contains("is not a Board display value")) refusals.Add(line); }
                Application.logMessageReceived += Hear;
                try
                {
                    foreach (var (value, want) in new[]
                             {
                                 ("classic", "------"), ("clear", BoardDisplay.Switches.Clear.ToString()), ("custom", "------"), ("custom:s", "s-----"), ("custom:slahcg", "slahcg"),
                                 ("custom:gch", "---hcg"), (" Clear ", BoardDisplay.Switches.Clear.ToString()), ("CUSTOM:SL", "sl----"),
                             })
                    {
                        var got = BoardDisplay.Parse(value)?.ToString() ?? "refused";
                        if (got != want) { ok = false; notes.Add($"\"{value}\" reads {got} (want {want})"); }
                    }
                    if (refusals.Count > 0) { ok = false; notes.Add($"a good value logged a refusal: {refusals[0]}"); }
                    foreach (var value in new[] { "", "clearer", "customsalad", "custom:classic", "custom:", "custom:ss", "custom:sx", "custom: s", "custom s", "slahcg", "2" })
                    {
                        refusals.Clear();
                        var got = BoardDisplay.Parse(value)?.ToString() ?? "refused";
                        bool named = refusals.Count == 1 && refusals[0].Contains($"\"{value}\"") && refusals[0].Contains(BoardDisplay.ValidForms);
                        if (got != "refused" || !named) { ok = false; notes.Add($"\"{value}\": {got}, {refusals.Count} refusal lines"); }
                    }
                }
                finally { Application.logMessageReceived -= Hear; }
                Report("S3-1e -boarddisplay: 8 good values read as written, 11 bad ones refused, each with one line naming it and the valid forms"
                       + (notes.Count > 0 ? $": {string.Join("; ", notes)}" : ""), ok);
            }

            // ==== S3-7a: the chooser's layout at the three sizes; plain faces with pictures installed =====================
            {
                // Flat-colour pictures of the check's own for the little boards' cards, so "pictures installed" is true for
                // every one of them (no card picture is made or copied).
                var artBefore = CardView.Art;
                var picks = BoardChooser.MiniCards();
                var picFolder = Path.Combine(folder, "s3-flat-pictures");
                Directory.CreateDirectory(picFolder);
                var codes = new[] { picks.attack, picks.defense, picks.trap, picks.spell }.Where(c => c != null).Select(c => c!.Code).ToList();
                foreach (var code in codes)
                {
                    var tex = new Texture2D(8, 12, TextureFormat.RGB24, false);
                    tex.SetPixels(Enumerable.Repeat(new Color(0.2f, 0.7f, 0.3f), 96).ToArray());
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(picFolder, $"{code}.jpg"), tex.EncodeToJPG());
                    UnityEngine.Object.Destroy(tex);
                }
                CardView.Art = new CardArt(_cardPack!, _modsRoot, picFolder, new[] { "off" });
                int installed = codes.Count(c => CardView.Art.Installed.Contains(c));
                Report($"S3-7a the little boards' cards: {string.Join(", ", new[] { picks.attack, picks.defense, picks.trap, picks.spell }.Select(c => c == null ? "none" : $"{c.Name} ({c.Code})"))}; "
                       + $"flat test pictures installed for {installed} of {codes.Count}", codes.Count == 4 && installed == 4);
                FxSettings.ReducedMotionOverride = true;
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    Fresh();
                    BoardDisplay.Override = null;
                    var chooser = BoardChooser.Open(_view.PadRoot!, _ => { });
                    yield return Frames(3);
                    Canvas.ForceUpdateCanvases();
                    var problems = new List<string>();
                    float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
                    if (chooser.DebugLayout is not { } L) { Report($"S3-7a chooser at {w}x{h}: no layout", false); chooser.Close(); continue; }
                    bool Near(float a, float b) => Mathf.Abs(a - b) <= 1.01f;
                    if (!Near(L.classic.width, L.clear.width) || !Near(L.classic.height, L.clear.height) || !Near(L.classic.width, 540 * k) || !Near(L.classic.height, 500 * k))
                        problems.Add($"cards {L.classic.size} / {L.clear.size} (want {540 * k:0.0}x{500 * k:0.0})");
                    if (!Near(L.clear.xMin - L.classic.xMax, 40 * k) || !Near(L.classic.yMin, L.clear.yMin)) problems.Add($"not side by side 40 apart ({L.clear.xMin - L.classic.xMax:0.0})");
                    foreach (var (card, button, n) in new[] { (L.classic, L.classicButton, "Classic"), (L.clear, L.clearButton, "Clear") })
                    {
                        bool inside = button.xMin >= card.xMin && button.xMax <= card.xMax && button.yMin >= card.yMin && button.yMax <= card.yMax;
                        if (!inside || !Near(button.center.x, card.center.x) || !Near(card.yMax - button.yMax, 414 * k) || !Near(button.height, 52 * k))
                            problems.Add($"{n}'s button {F(button)} in {F(card)}");
                    }
                    if (L.title != BoardChooser.Title) problems.Add($"title \"{L.title}\"");
                    var (hintSize, hintPx) = chooser.DebugPromptsSize;
                    if (hintSize != UiTheme.Size(TextRole.Body) || hintPx < 10) problems.Add($"the hint line at {hintSize}, {hintPx:0.0} px (want Body's {UiTheme.Size(TextRole.Body)}, 10 px or more)");
                    if (L.customLine != BoardChooser.CustomLine) problems.Add($"Custom line \"{L.customLine}\"");
                    var panel = BoardChooser.ScreenRect(chooser.DebugPanel);
                    var screen = new Rect(0, 0, Screen.width, Screen.height);
                    if (panel.xMin < -0.5f || panel.yMin < -0.5f || panel.xMax > Screen.width + 0.5f || panel.yMax > Screen.height + 0.5f) problems.Add($"panel {F(panel)} leaves the screen");
                    if (!Near(panel.width, 1240 * k) || !Near(panel.height, 776 * k) || !Near(panel.center.x, Screen.width / 2f) || !Near(panel.center.y, Screen.height / 2f))
                        problems.Add($"panel {F(panel)} (want {1240 * k:0}x{776 * k:0} centred)");
                    if (L.focus != 0) problems.Add($"focus at open {L.focus} (want 0, Classic)");
                    // Faces: every one drawn is a plain face, though each card has a picture installed.
                    var faces = new List<string>();
                    int drawn = 0, plain = 0;
                    for (int b = 0; b < 2; b++)
                        foreach (var v in chooser.DebugCards(b))
                        {
                            if (!v.DebugFaceDrawn) continue;
                            drawn++;
                            if (v.PlainFace) plain++;
                        }
                    if (drawn == 0 || plain != drawn) problems.Add($"{plain} of {drawn} faces plain");
                    // The Clear board shows a plate, a tag and the pill; the Classic board none of them.
                    int Plates(int b) => chooser.DebugCards(b).Count(v => v.DebugStatPlate != null);
                    int Tags(int b) => chooser.DebugCards(b).Count(v => v.DebugActionTag.Length > 0);
                    int Labels(int b) => chooser.DebugCards(b).Count(v => v.DebugSetLabel != null);
                    string looks = $"Classic {Plates(0)} plates, {Tags(0)} tags, {Labels(0)} set labels; Clear {Plates(1)} plates, {Tags(1)} tags, {Labels(1)} set labels, pill {(chooser.DebugPill != null ? "yes" : "no")}";
                    if (Plates(0) + Tags(0) + Labels(0) > 0 || Plates(1) == 0 || Tags(1) == 0 || chooser.DebugPill == null) problems.Add(looks);
                    // Reduced motion: no entrance (alpha and scale 1 on the first frame).
                    if (chooser.DebugAlpha < 0.999f || Mathf.Abs(chooser.DebugPanel.localScale.x - 1) > 0.001f) problems.Add($"Reduced motion: alpha {chooser.DebugAlpha:0.00}, scale {chooser.DebugPanel.localScale.x:0.000}");
#if ENABLE_INPUT_SYSTEM
                    yield return Shot($"s3-chooser-{w}x{h}");
                    // The text rule on the chooser's own words (the title, the descriptions, the buttons, the Custom line, the
                    // prompts, the pill look-alike). The board behind the scrim, and the labels the little boards' cards draw
                    // (CardView's plate, tag and set label: part B's, judged on the real board by its rows), are listed, not judged.
                    var (found, seen) = TextProblems();
                    bool Mine(Text t) => t.transform.IsChildOf(chooser.DebugRoot) && t.GetComponentInParent<CardView>() == null;
                    var mine = found.Where(p => Mine(p.Text)).ToList();
                    int ownTexts = chooser.DebugRoot.GetComponentsInChildren<Text>().Count(t => t.GetComponentInParent<CardView>() == null);
                    foreach (var p in found.Where(p => !Mine(p.Text)))
                        Debug.Log($"board check: note S3-7a {w}x{h}, not the chooser's own: {p.Note}");
                    if (mine.Count > 0) problems.Add($"text rule: {string.Join(" | ", mine.Select(p => p.Note))}");
                    Debug.Log($"board check: note S3-7a {w}x{h} text rule on the chooser's {ownTexts} own texts: {mine.Count} problems ({found.Count - mine.Count} elsewhere, {seen} texts seen)");
                    yield return Key(UnityEngine.InputSystem.Key.RightArrow);
                    if (chooser.Focus != 1) problems.Add($"focus after Right {chooser.Focus}");
#endif
                    Report($"S3-7a chooser at {w}x{h}: cards {F(L.classic)} and {F(L.clear)}, buttons {F(L.classicButton)} {F(L.clearButton)}, panel {F(panel)}; "
                           + $"{plain} of {drawn} faces plain; {looks}" + (problems.Count > 0 ? $"; PROBLEMS: {string.Join("; ", problems)}" : ""), problems.Count == 0);
                    chooser.Close();
                    yield return Frames(2);
                }
                // With motion: the first frame is not yet at full alpha (the entrance plays), and it is by 0.3 s.
                FxSettings.ReducedMotionOverride = false;
                yield return Resize(1920, 1080);
                {
                    var chooser = BoardChooser.Open(_view.PadRoot!, _ => { });
                    yield return null;
                    float a0 = chooser.DebugAlpha;
                    yield return Wait(0.3f);
                    float a1 = chooser.DebugAlpha;
                    Report($"S3-7a the entrance with motion on: alpha {a0:0.00} on the first frame, {a1:0.00} after 0.3 s", a0 < 0.9f && a1 >= 0.999f);
                    chooser.Close();
                }
                CardView.Art = artBefore;
                yield return Frames(2);
            }

            // ==== S3-7b: the chooser by mouse, keys and pad, each from a fresh store ==========================================
#if ENABLE_INPUT_SYSTEM
            {
                var notes = new List<string>();
                bool ok = true;
                FxSettings.ReducedMotionOverride = true;
                // Esc, pad B and a click outside keep the mode the player has (owner decision 2026-12-20): Classic from a fresh
                // store, and Custom (▶ tabs kept) from old settings with the tabs on.
                var tabsOn = new[] { ("playableTabs", 1) };
                foreach (var (how, want, old) in new[]
                         {
                             ("click Use Classic", BoardMode.Classic, false), ("click Use Clear", BoardMode.Clear, false),
                             ("click outside, keep", BoardMode.Classic, false), ("Right, Enter", BoardMode.Clear, false),
                             ("Right, Space", BoardMode.Clear, false), ("Esc, keep", BoardMode.Classic, false),
                             ("pad D-pad right, A", BoardMode.Clear, false), ("pad B, keep", BoardMode.Classic, false),
                             ("pad D-pad right, left, A", BoardMode.Classic, false),
                             ("old ▶ tabs: Esc, keep", BoardMode.Custom, true), ("old ▶ tabs: pad B, keep", BoardMode.Custom, true),
                             ("old ▶ tabs: click outside, keep", BoardMode.Custom, true),
                         })
                {
                    var store = old ? Fresh(tabsOn) : Fresh();
                    BoardDisplay.Override = null;
                    int calls = 0;
                    BoardMode got = (BoardMode)(-1);
                    bool padCase = how.Contains("pad ");
                    if (padCase) { PadSettings.Style = PadStyle.Highlight; PadFocus.DebugReset(); }
                    var chooser = BoardChooser.Open(_view.PadRoot!, m => { calls++; got = m; });
                    yield return Frames(3);
                    var layout = chooser.DebugLayout!.Value;
                    switch (how)
                    {
                        case "click Use Classic": yield return Click(layout.classicButton.center); break;
                        case "click Use Clear": yield return Click(layout.clearButton.center); break;
                        case "click outside, keep": case "old ▶ tabs: click outside, keep": yield return Click(new Vector2(Screen.width * 0.05f, Screen.height * 0.05f)); break;
                        case "Right, Enter": yield return Key(UnityEngine.InputSystem.Key.RightArrow); yield return Key(UnityEngine.InputSystem.Key.Enter); break;
                        case "Right, Space": yield return Key(UnityEngine.InputSystem.Key.RightArrow); yield return Key(UnityEngine.InputSystem.Key.Space); break;
                        case "Esc, keep": case "old ▶ tabs: Esc, keep": yield return Key(UnityEngine.InputSystem.Key.Escape); break;
                        case "pad D-pad right, A": yield return Pad(GamepadButton.DpadRight); yield return Pad(Bound(PadAction.Select)); break;
                        case "pad B, keep": case "old ▶ tabs: pad B, keep": yield return Pad(Bound(PadAction.Back)); break;
                        case "pad D-pad right, left, A": yield return Pad(GamepadButton.DpadRight); yield return Pad(GamepadButton.DpadLeft); yield return Pad(Bound(PadAction.Select)); break;
                    }
                    yield return Frames(3);
                    if (padCase) PadSettings.Style = PadStyle.Cursor;
                    bool good = calls == 1 && got == want && BoardDisplay.Chosen && BoardDisplay.Mode == want && !BoardChooser.IsOpen && store.Get("boardChosen", 0) == 1
                                && (!old || BoardDisplay.Custom.ActionTags);
                    notes.Add($"{how}: {(calls == 1 ? got.ToString() : $"done {calls}x")}{(good ? "" : $" (want {want}; chosen {BoardDisplay.Chosen}, mode {BoardDisplay.Mode}, open {BoardChooser.IsOpen})")}");
                    ok &= good;
                    if (BoardChooser.Current is BoardChooser left) left.Close();
                    yield return Frames(2);
                }
                // Start (pause) and View (card terms) while the chooser is open reach nothing under it (the duel runs on
                // after the pick, its terms untouched): both handlers count a press in _padActs only once past their guard.
                {
                    Fresh();
                    BoardDisplay.Override = null;
                    _paused = false;
                    UpdateControls();
                    var chooser = BoardChooser.Open(_view.PadRoot!, _ => { });
                    yield return Frames(3);
                    int acts0 = _padActs;
                    yield return Pad(GamepadButton.Start);
                    yield return Pad(GamepadButton.Select);
                    bool pausedUnder = _paused;
                    int acts = _padActs - acts0;
                    yield return Key(UnityEngine.InputSystem.Key.Enter);
                    yield return Frames(3);
                    bool good = !pausedUnder && !_paused && acts == 0 && !BoardChooser.IsOpen;
                    notes.Add($"Start and View under the chooser, then Enter: duel {(_paused ? "PAUSED" : "not paused")}, "
                              + $"{acts} pad presses reached the duel (pause, terms){(good ? "" : $" (chooser open {BoardChooser.IsOpen})")}");
                    ok &= good;
                    if (BoardChooser.Current is BoardChooser left) left.Close();
                    _paused = true;
                    UpdateControls();
                    yield return Frames(2);
                }
                FxSettings.ReducedMotionOverride = false;
                Report($"S3-7b the chooser by mouse, keys and pad: {string.Join("; ", notes)}", ok);
            }

            // The chooser's own frame: on the screen and 10 units round the focused option ("" when it is).
            string FrameProblem(BoardChooser c, int option)
            {
                float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
                var frame = BoardChooser.ScreenRect(c.DebugFocusFrame);
                var card = option == 1 ? c.DebugLayout!.Value.clear : c.DebugLayout!.Value.classic;
                bool round = Mathf.Abs(frame.xMin - (card.xMin - 10 * k)) <= 1.5f && Mathf.Abs(frame.yMax - (card.yMax + 10 * k)) <= 1.5f
                             && Mathf.Abs(frame.width - (card.width + 20 * k)) <= 2 && Mathf.Abs(frame.height - (card.height + 20 * k)) <= 2;
                return (c.DebugFrameShown ? "" : "frame NOT shown") + (round ? "" : $" frame {F(frame)} NOT round {F(card)}");
            }
            IEnumerator Stick(Vector2 tilt, int frames)
            {
                pad.MakeCurrent();
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = tilt });
                yield return Frames(frames);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }

            // ==== S3-7d: one highlight, one diamond, one hint line: the options look the same at rest, and the board's pad marks
            // (the pointer's diamond, the frame and its marker) and the hint strip are away while it is open, back after =========
            {
                var notes = new List<string>();
                var problems = new List<string>();
                FxSettings.ReducedMotionOverride = false; // (the entrance's first, see-through frames count too)
                foreach (var (w, h) in sizes)
                    foreach (var style in new[] { PadStyle.Cursor, PadStyle.Highlight })
                    {
                        yield return Resize(w, h);
                        Fresh();
                        BoardDisplay.Override = null;
                        PadSettings.Style = style;
                        PadFocus.DebugReset();
                        yield return Frames(3);
                        string where = $"{w}x{h} {style}";
                        var probe = BoardChooser.Open(_view.PadRoot!, _ => { });
                        yield return Wait(0.3f);
                        var useClear = probe.DebugLayout!.Value.clearButton.center;
                        probe.Close();
                        yield return Frames(3);
                        // The two options as drawn now, hover and all.
                        string Alike(BoardChooser c)
                        {
                            var (a, b) = (c.DebugOptionLook(0), c.DebugOptionLook(1));
                            return a == b ? "" : $"the options differ (card {(a.card == b.card ? "same" : "DIFFERENT")}, button {(a.button == b.button ? "same" : "DIFFERENT")}, words {(a.words == b.words ? "same" : "DIFFERENT")})";
                        }
                        // What is drawn of the board's own pad marks now ("" none).
                        string Marks() => string.Join(", ", new[]
                        {
                            ControllerSupport.DebugCursorShown ? "pointer" : "", PadFocus.DebugFrameRect != null ? "frame" : "",
                            PadFocus.DebugMarkerCenter != null ? "marker" : "", ControllerSupport.DebugLegendShown ? "strip" : "",
                        }.Where(m => m.Length > 0));
                        // The pad in use on the board first: its marks and its strip show.
                        yield return Pad(GamepadButton.DpadDown);
                        yield return Pad(GamepadButton.DpadRight);
                        yield return new WaitForEndOfFrame();
                        string before = Marks();
                        // The Cursor style's pointer rests where "Use Clear" will be: hidden, it must not light it or take the focus.
                        if (style == PadStyle.Cursor)
                        {
                            ControllerSupport.Instance!.DebugMoveTo(useClear);
                            yield return Frames(3);
                        }
                        string wantBefore = style == PadStyle.Cursor ? "pointer, strip" : "frame, marker, strip";
                        if (before != wantBefore) problems.Add($"{where}: on the board \"{before}\" (want \"{wantBefore}\": the row can't see them go)");
                        var chooser = BoardChooser.Open(_view.PadRoot!, _ => { });
                        var seen = new List<string>();
                        for (int f = 0; f < 20; f++)
                        {
                            yield return new WaitForEndOfFrame();
                            if (Marks() is { Length: > 0 } marks) seen.Add($"frame {f}: {marks}");
                            if (chooser.Focus != 0) { problems.Add($"{where}: the focus jumped to Clear on frame {f}"); break; }
                        }
                        yield return Wait(0.3f); // (past the entrance)
                        yield return new WaitForEndOfFrame();
                        // Open, then D-pad right, then left: the frame shown round the focused option, the options alike.
                        void Look(string when, int option)
                        {
                            var wrong = new[] { chooser.Focus == option ? "" : $"focus {chooser.Focus} (want {option})", FrameProblem(chooser, option), Alike(chooser), Marks() is { Length: > 0 } m ? $"over the chooser \"{m}\"" : "" };
                            if (wrong.Any(x => x.Length > 0)) problems.Add($"{where}, {when}: {string.Join(", ", wrong.Where(x => x.Length > 0))}");
                        }
                        Look("open", 0);
                        if (seen.Count > 0) problems.Add($"{where}: over the chooser on {seen.Count} of 20 frames ({seen[0]})");
                        yield return Pad(GamepadButton.DpadRight);
                        yield return new WaitForEndOfFrame();
                        Look("after D-pad right", 1);
                        yield return Shot($"s3-chooser-pad-{style}-{w}x{h}");
                        yield return Pad(GamepadButton.DpadLeft);
                        yield return new WaitForEndOfFrame();
                        Look("after D-pad left", 0);
                        if (style == PadStyle.Cursor)
                        {
                            // The stick brings the pointer back: what it is over lights up and takes the focus, as a mouse does.
                            yield return Stick(new Vector2(0.3f, 0), 6);
                            yield return new WaitForEndOfFrame();
                            bool back = ControllerSupport.DebugCursorShown && chooser.Focus == 1 && Alike(chooser).Length > 0;
                            if (!back) problems.Add($"{where}, after the stick: pointer {(ControllerSupport.DebugCursorShown ? "shown" : "NOT shown")}, focus {chooser.Focus} (want 1), \"Use Clear\" {(Alike(chooser).Length > 0 ? "lit" : "NOT lit")}");
                        }
                        yield return Pad(Bound(PadAction.Back));
                        yield return Frames(3);
                        yield return new WaitForEndOfFrame();
                        string after = Marks();
                        if (BoardChooser.IsOpen || after != before) problems.Add($"{where}: after B {(BoardChooser.IsOpen ? "still open, " : "")}\"{after}\" (want \"{before}\")");
                        notes.Add($"{where}: \"{before}\", then {(seen.Count == 0 ? "none" : "STILL THERE")}, then \"{after}\"");
                        if (BoardChooser.Current is BoardChooser left) left.Close();
                    }
                PadSettings.Style = PadStyle.Cursor;
                Report($"S3-7d the chooser has one highlight, one diamond and one hint line; the board's pad marks and strip: {string.Join("; ", notes)}"
                       + (problems.Count > 0 ? $": {problems.Count} problems: {string.Join("; ", problems.Take(8))}" : ""), problems.Count == 0);
            }

            // ==== S3-7g: A picks and is never a click: not in the chooser, not on the board card under it, then or after ==========
            {
                var notes = new List<string>();
                bool ok = true;
                FxSettings.ReducedMotionOverride = true;
                yield return Resize(1920, 1080);
                var pendingSet = _view.Prompt.Current;
                var staged = StageBoard(6, 0, Ygo.Engine.Phase.Main1, 8000, 8000);
                if (BoardChooser.MiniCards().attack is { } info)
                    staged.Players[0].Monsters[1] = new FieldCard { Code = info.Code, Position = 0x1, Type = info.Type, Level = info.Level & 0xff, Attack = info.Attack, Defense = info.Defense, IsPublic = true };
                foreach (var (how, style, stick) in new[] { ("Cursor", PadStyle.Cursor, false), ("Cursor, the pointer brought back", PadStyle.Cursor, true), ("Highlight", PadStyle.Highlight, false) })
                {
                    Fresh();
                    BoardDisplay.Override = null;
                    PadSettings.Style = style;
                    PadFocus.DebugReset();
                    _view.Render(staged);
                    _view.ShowChoices(new ChoiceSet { Title = "", Prompt = new IdlePrompt() }, false);
                    yield return Pad(GamepadButton.DpadDown); // (the pad is in use)
                    // The pointer (the Highlight style's rests on its frame) over your monster.
                    IEnumerator OverCard()
                    {
                        if (style != PadStyle.Cursor) yield break;
                        ControllerSupport.Instance!.DebugMoveTo(Centre((RectTransform)_view.ViewAt(0, Location.MZone, 1)!));
                        yield return Frames(3);
                    }
                    yield return OverCard();
                    bool over = style == PadStyle.Cursor ? CardView.PointerCard != null : PadFocus.DebugFrameRect != null;
                    int calls = 0, clicks0 = CardView.DebugClicks, presses = 0;
                    var got = (BoardMode)(-1);
                    BoardChooser.Open(_view.PadRoot!, m => { calls++; got = m; });
                    yield return Frames(3);
                    yield return Pad(GamepadButton.DpadRight);
                    if (stick) yield return Stick(new Vector2(0.3f, 0), 4);
                    bool pointer = ControllerSupport.DebugCursorShown;
                    var focus = BoardChooser.Current != null && BoardChooser.Current.Focus == 0 ? BoardMode.Classic : BoardMode.Clear;
                    // A down for 4 frames, then 10 more after it is let go.
                    pad.MakeCurrent();
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(Bound(PadAction.Select)));
                    for (int f = 0; f < 14; f++)
                    {
                        if (f == 4) InputSystem.QueueStateEvent(pad, new GamepadState());
                        yield return null;
                        if (ControllerSupport.VirtualMouse?.leftButton.isPressed == true) presses++;
                    }
                    int clicks = CardView.DebugClicks - clicks0;
                    bool closed = !BoardChooser.IsOpen && calls == 1;
                    if (BoardChooser.Current is BoardChooser left) left.Close();
                    yield return Frames(3);
                    // The same A on the same card without the chooser is a click (so one would have been seen).
                    int control0 = CardView.DebugClicks;
                    if (style == PadStyle.Cursor)
                    {
                        yield return OverCard();
                        yield return Pad(Bound(PadAction.Select));
                        yield return Frames(2);
                    }
                    int control = CardView.DebugClicks - control0;
                    bool good = over && closed && got == focus && (stick || got == BoardMode.Clear) && pointer == stick && clicks == 0 && presses == 0 && (style != PadStyle.Cursor || control == 1);
                    notes.Add($"{how}: {(closed ? $"picked {got}" : $"NOT picked (done {calls}x)")}, {clicks} clicks on the board, the pointer's button down on {presses} frames"
                              + (style == PadStyle.Cursor ? $"; the same A without the chooser: {control} click" : "")
                              + (good ? "" : $" (WRONG: over a card {over}, pointer {(pointer ? "out" : "hidden")}, focus {focus})"));
                    ok &= good;
                    PadSettings.Style = PadStyle.Cursor;
                }
                FxSettings.ReducedMotionOverride = false;
                _view.Render(_board);
                _view.ShowChoices(pendingSet, false);
                yield return Frames(2);
                Report($"S3-7g pad A on Clear over a board card: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-7e: Esc, pad B and a click outside close the chooser alone: a pile viewer and the log under it stay open =====
            {
                var notes = new List<string>();
                bool ok = true;
                FxSettings.ReducedMotionOverride = true;
                yield return Resize(1920, 1080);
                var pendingSet = _view.Prompt.Current;
                bool log0 = _view.LogOpen;
                var staged = StageBoard(6, 0, Ygo.Engine.Phase.Main1, 8000, 8000);
                foreach (var info in new[] { BoardChooser.MiniCards().attack, BoardChooser.MiniCards().defense })
                    if (info != null) staged.Players[0].Graveyard.Add(new FieldCard { Code = info.Code, Position = 0x1, Type = info.Type, Level = info.Level & 0xff, Attack = info.Attack, Defense = info.Defense, IsPublic = true });
                foreach (var how in new[] { "Esc", "pad B", "a click outside" })
                {
                    Fresh();
                    BoardDisplay.Override = null;
                    _view.Render(staged);
                    _view.ShowChoices(new ChoiceSet { Title = "", Prompt = new IdlePrompt() }, false);
                    if (!_view.LogOpen) _view.ToggleLog();
                    _view.DebugPileClick(0, Location.Grave);
                    yield return Wait(0.6f); // (past the double-click time: a click on the viewer's dim would close it)
                    bool up = _view.PileViewerOpen && _view.LogOpen;
                    if (how == "pad B") { PadSettings.Style = PadStyle.Highlight; PadFocus.DebugReset(); yield return Frames(2); }
                    int calls = 0;
                    BoardChooser.Open(_view.PadRoot!, _ => calls++);
                    yield return Frames(3);
                    if (how == "Esc") yield return Key(UnityEngine.InputSystem.Key.Escape);
                    else if (how == "pad B") yield return Pad(Bound(PadAction.Back));
                    else yield return Click(new Vector2(Screen.width * 0.05f, Screen.height * 0.05f));
                    yield return Frames(4);
                    bool viewer = _view.PileViewerOpen, log = _view.LogOpen, closed = !BoardChooser.IsOpen && calls == 1;
                    if (BoardChooser.Current is BoardChooser left) left.Close();
                    yield return Frames(3);
                    // The next Esc is the board's again: it closes the viewer (so the viewer could have been closed).
                    yield return Key(UnityEngine.InputSystem.Key.Escape);
                    bool then = !_view.PileViewerOpen;
                    PadSettings.Style = PadStyle.Cursor;
                    notes.Add($"{how}: chooser {(closed ? "closed" : $"NOT closed (done {calls}x)")}, viewer {(viewer ? "open" : "CLOSED")}, log {(log ? "open" : "CLOSED")}; the next Esc {(then ? "closes" : "does NOT close")} the viewer{(up ? "" : " (NOT both open before)")}");
                    ok &= up && closed && viewer && log && then;
                    _view.ClosePileViewer();
                }
                if (_view.LogOpen != log0) _view.ToggleLog();
                _view.Render(_board);
                _view.ShowChoices(pendingSet, false);
                yield return Frames(2);
                Report($"S3-7e the chooser's dismissals leave the board's overlays alone: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-7f: the window resized with the chooser open: centred, inside the screen, the focus and its frame kept =======
            {
                var notes = new List<string>();
                bool ok = true;
                yield return Resize(1920, 1080);
                Fresh();
                var chooser = BoardChooser.Open(_view.PadRoot!, _ => { });
                yield return Frames(3);
                yield return Key(UnityEngine.InputSystem.Key.RightArrow);
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1024, 768), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    yield return Frames(3);
                    yield return new WaitForEndOfFrame();
                    float k = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
                    var panel = BoardChooser.ScreenRect(chooser.DebugPanel);
                    var frame = BoardChooser.ScreenRect(chooser.DebugFocusFrame);
                    bool centred = Mathf.Abs(panel.center.x - Screen.width / 2f) <= 1 && Mathf.Abs(panel.center.y - Screen.height / 2f) <= 1 && Mathf.Abs(panel.width - 1240 * k) <= 1;
                    bool inside = panel.xMin >= -0.5f && panel.yMin >= -0.5f && panel.xMax <= Screen.width + 0.5f && panel.yMax <= Screen.height + 0.5f;
                    string wrong = FrameProblem(chooser, 1);
                    bool framed = wrong.Length == 0;
                    bool good = Screen.width == w && Screen.height == h && centred && inside && framed && chooser.Focus == 1 && BoardChooser.IsOpen;
                    notes.Add($"{Screen.width}x{Screen.height}: panel {F(panel)}{(centred ? "" : " NOT centred")}{(inside ? "" : " OFF the screen")}, focus {chooser.Focus}, frame {F(frame)}{(framed ? " shown round it" : $" WRONG: {wrong}")}{(good ? "" : $" (want {w}x{h})")}");
                    ok &= good;
                    if (h != 1080) yield return Shot($"s3-chooser-resized-{w}x{h}");
                }
                chooser.Close();
                FxSettings.ReducedMotionOverride = false;
                yield return Frames(2);
                Report($"S3-7f the window resized with the chooser open, Clear focused: {string.Join("; ", notes)}", ok);
            }
#endif

            // ==== S3-7c: shown once, before the first step; never for a watched duel or a replay ============================
            {
                var notes = new List<string>();
                bool ok = true;
                kit.DuelReplaced = true;
                _chooserInRows = true;
                FxSettings.ReducedMotionOverride = true;
                _view.Dialogs.SetHidden(true);
                IEnumerator Begin(Action begin, float seconds)
                {
                    begin();
                    _paused = false;
                    speedIndex = 5;
                    UpdateControls();
                    yield return Wait(seconds);
                }
                void You() { _pickCharacter[0] = -1; _pickDeck[0] = "classic"; }
                // Free Duel's start (the toss's NewDuel), not chosen: it opens, and the duel waits under it.
                Fresh();
                BoardDisplay.Override = null;
                int opens0 = _chooserOpens;
                seed = 11;
                You();
                yield return Begin(() => NewDuel(), 1.0f);
                bool opened = BoardChooser.IsOpen && _chooserOpens == opens0 + 1;
                int responses = _recording?.Responses.Count ?? -1, ticks = _ticks;
                bool waiting = _view.Prompt.Current == null;
                notes.Add($"Free Duel start, not chosen: opened {opened}; after 1 s open the duel has {ticks} steps, {responses} answers, prompt {(waiting ? "none" : "SHOWN")}");
                ok &= opened && ticks == 0 && responses == 0 && waiting;
                var stagedReplay = _recording;
                // Dismissed (as Esc, pad B or a click outside): the mode stays, and it counts as the answer.
                BoardChooser.Current?.DebugDismiss();
                yield return Wait(1.0f);
                notes.Add($"dismissed: the duel goes on ({_ticks} steps), {BoardDisplay.Describe()}, answered {BoardDisplay.Chosen}");
                ok &= _ticks > 0 && !BoardChooser.IsOpen && BoardDisplay.Chosen && BoardDisplay.Mode == BoardMode.Classic;
                // Answered: a second start does not open it.
                int opens1 = _chooserOpens;
                seed = 12;
                yield return Begin(() => NewDuel(), 1.0f);
                bool second = BoardChooser.IsOpen || _chooserOpens != opens1;
                notes.Add($"a second start, answered by the dismissal: {(second ? "OPENED" : "not opened")} ({_ticks} steps)");
                ok &= !second && _ticks > 0;
                if (BoardChooser.Current is BoardChooser c2) c2.Close();
                // A watched duel and a replay, not chosen: never.
                Fresh();
                int bots = _roster.FindIndex(p => p.Skill < 0.9);
                _pickCharacter[0] = Math.Max(0, bots);
                _pickDeck[0] = _roster[Math.Max(0, bots)].Decks.FirstOrDefault(_library.Contains) ?? _pickDeck[1];
                int opens2 = _chooserOpens;
                yield return Begin(() => NewDuel(), 1.0f);
                bool watched = BoardChooser.IsOpen || _chooserOpens != opens2;
                notes.Add($"a watched duel ({_players[0].Name} vs {_players[1].Name}), not chosen: {(watched ? "OPENED" : "not opened")}");
                ok &= !watched;
                if (BoardChooser.Current is BoardChooser c3) c3.Close();
                if (stagedReplay != null)
                {
                    WatchReplay(stagedReplay, 0);
                    _paused = false;
                    UpdateControls();
                    yield return Wait(1.0f);
                    bool replay = BoardChooser.IsOpen || _chooserOpens != opens2;
                    notes.Add($"a replay, not chosen: {(replay ? "OPENED" : "not opened")}");
                    ok &= !replay;
                    if (BoardChooser.Current is BoardChooser c4) c4.Close();
                }
                else { notes.Add("no replay to watch"); ok = false; }
                // A campaign duel's start (its own NewDuel), not chosen: it opens.
                // (Staged with no campaign loaded, so nothing is written: no save, no live-duel record, no campaign deck. A
                // loaded profile is set aside for it and put back below and, whatever happens, by the rows' restore.)
                string campaign;
                int opens3 = _chooserOpens;
                var profileHeld = _campaign.Profile;
                try
                {
                    if (profileHeld != null) Stage3aSetProfile(null);
                    var match = _campaign.Circuits.All[0].Matches[0];
                    _pickCharacter[0] = -1;
                    _pickDeck[0] = "classic";
                    _pickCharacter[1] = Math.Max(0, _roster.FindIndex(p => p.Id == match.Character.Id));
                    _pickDeck[1] = match.Deck;
                    campaign = $"{match.Character.Name}, circuit 1 match 1";
                }
                catch (Exception ex) { campaign = $"could not stage ({ex.GetType().Name}: {ex.Message})"; }
                Fresh();
                yield return Begin(() => NewDuel((0, 0)), 1.0f);
                bool campaignOpened = BoardChooser.IsOpen && _chooserOpens == opens3 + 1 && _ticks == 0;
                notes.Add($"a campaign duel's start ({campaign}), not chosen: {(campaignOpened ? "opened, no step" : $"NOT opened ({_ticks} steps)")}");
                ok &= campaignOpened;
                if (BoardChooser.Current is BoardChooser c5) c5.DebugPick(BoardMode.Classic);
                _paused = true;
                UpdateControls();
                yield return Frames(2);
                seed = 14;
                You();
                NewDuel(); // (the campaign duel goes before its profile comes back: nothing of it is settled into the save)
                yield return Frames(2);
                if (!ReferenceEquals(_campaign.Profile, profileHeld)) Stage3aSetProfile(profileHeld);
                _chooserInRows = false;
                FxSettings.ReducedMotionOverride = false;
                Report($"S3-7c shown once: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-8: old settings see the chooser once; dismissing it keeps the board, Use Classic takes the tags off ======
            // Each from the store of S3-1c, at a decision of yours with a playable card highlighted (your duel run to its first
            // decision first, the chooser opened over it then). Owner decision 2026-12-20: a dismissal keeps the mode the player
            // has, so with no keys it stays Classic and with the old ▶ tabs on (read as Custom, Action tags on) it stays Custom
            // with its tags, the board dump identical either way. Only "Use Classic" takes the tags off, and nothing else.
            {
                var notes = new List<string>();
                bool ok = true;
                var actLine = new System.Text.RegularExpressions.Regex("/Act[ /]");
                string NoTags(string dump) => string.Join("\n", dump.Split('\n').Where(l => !actLine.IsMatch(l)));
                // The board once it holds still (two dumps 10 frames apart the same, at most 4 s): the hand's cards may still be
                // sliding into place when a dump is taken.
                string stableDump = "";
                bool stable = false;
                IEnumerator Settle()
                {
                    var until = Time.realtimeSinceStartup + 4;
                    stableDump = _view.DebugDump();
                    stable = false;
                    while (Time.realtimeSinceStartup < until)
                    {
                        yield return Frames(10);
                        var next = _view.DebugDump();
                        if (next == stableDump) { stable = true; yield break; }
                        stableDump = next;
                    }
                }
                int BoardTags() => FindObjectsByType<CardView>(FindObjectsSortMode.None)
                    .Count(v => v.isActiveAndEnabled && (BoardChooser.Current == null || !v.transform.IsChildOf(BoardChooser.Current.transform)) && v.DebugActionTag.Length > 0);
                foreach (var (name, values, button) in new[]
                         {
                             ("no keys, dismissed", Array.Empty<(string, int)>(), false), ("playableTabs 1, dismissed", new[] { ("playableTabs", 1) }, false),
                             ("playableTabs 1, Use Classic", new[] { ("playableTabs", 1) }, true),
                         })
                {
                    Fresh(values);
                    BoardDisplay.Override = null;
                    var mode0 = BoardDisplay.Mode;
                    _pickCharacter[0] = -1; _pickDeck[0] = "classic";
                    seed = 13;
                    _chooserInRows = false; // (not at the start: the row opens it over your first decision below)
                    NewDuel();
                    _paused = false;
                    speedIndex = 5;
                    UpdateControls();
                    var until = Time.realtimeSinceStartup + 40;
                    while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current != null && _runner != null && _runner.IsWaiting)) yield return null;
                    _paused = true;
                    UpdateControls();
                    yield return Wait(0.5f); // (the decision's highlight and tags settle)
                    var prompt = _view.Prompt.Current?.Prompt.GetType().Name ?? "none";
                    int tagsBefore = BoardTags();
                    // "Before" is the board before the chooser opens (under it the board isn't in front, so its focused card
                    // isn't lifted: that look comes back with the board, whatever is picked).
                    yield return Settle();
                    string before = stableDump;
                    bool stableBefore = stable;
                    int opens = _chooserOpens;
                    _chooserInRows = true;
                    _chooserDue = true;
                    yield return Frames(3);
                    bool opened = BoardChooser.IsOpen && _chooserOpens == opens + 1;
                    if (button) BoardChooser.Current?.DebugPick(BoardMode.Classic);
                    else BoardChooser.Current?.DebugDismiss();
                    yield return Frames(3);
                    yield return Settle();
                    string after = stableDump;
                    if (!stableBefore || !stable) notes.Add($"(the board did not hold still within 4 s: before {stableBefore}, after {stable})");
                    int tagsAfter = BoardTags();
                    bool tabs = values.Length > 0;
                    bool same = button ? NoTags(before) == NoTags(after) : before == after; // (a dismissal: tags and all)
                    bool tagsRight = !tabs ? tagsBefore == 0 && tagsAfter == 0 : button ? tagsBefore > 0 && tagsAfter == 0 : tagsBefore > 0 && tagsAfter == tagsBefore;
                    var wantMode = tabs && !button ? BoardMode.Custom : BoardMode.Classic;
                    notes.Add($"{name}: read {mode0}, at {prompt}, {tagsBefore} action tags; chooser {(opened ? "opened" : "NOT opened")}, {(button ? "Use Classic" : "dismissed")}: now {BoardDisplay.Describe()}, "
                              + $"chosen {BoardDisplay.Chosen}, {tagsAfter} tags, the rest of the board dump {(same ? "the same" : $"CHANGED ({before.Length} -> {after.Length} chars)")}");
                    if (!same) Debug.Log($"board check: note S3-8 {name}: first difference at {FirstDiff(button ? NoTags(before) : before, button ? NoTags(after) : after)}");
                    ok &= opened && same && tagsRight && prompt != "none" && BoardDisplay.Mode == wantMode && BoardDisplay.Chosen
                          && mode0 == (tabs ? BoardMode.Custom : BoardMode.Classic);
                    _chooserInRows = false;
                }
                Report($"S3-8 old settings: {string.Join("; ", notes)}", ok);
            }

            // ==== S3-9: drawing only: one duel in Classic, Clear and Gentle plays the same, with the same holds =============
            // Two passes, each on one seed: two bots who don't plan ahead (TurnPlanner times itself, so a planner isn't
            // repeatable), in Classic, Clear and Gentle hits; then you at seat 0, answered by the check (AutoClick's rule:
            // a seeded random pick per decision), against a bot, in the same three. The two bots are made by the check
            // (CheckNonPlanners: since JAK-186 no character is below full strength).
            {
                var (a, b, restore) = CheckNonPlanners();
                try
                {
                if (a < 0 || b < 0) { Report($"S3-9 needs two characters with a deck in the library (found {a}, {b})", false); yield break; }
                string DeckOf(int i) => _roster[i].Decks.FirstOrDefault(_library.Contains) ?? _roster[i].Decks[0];
                Fresh();
                FxSettings.ReducedMotionOverride = false; // (Reduced motion would make every run's hits gentle: S3-7c turned it on)
                var results = new List<(string mode, string answers, int turn, int winner, string lp, float held, float batches, int steps, int hits)>();
                var planning = new List<string>();
                bool planned = false;
                IEnumerator Play(string name, BoardDisplay.Switches sw, bool human, int toTurn)
                {
                    BoardDisplay.Override = sw;
                    if (human) { _pickCharacter[0] = -1; _pickDeck[0] = "classic"; }
                    else { _pickCharacter[0] = a; _pickDeck[0] = DeckOf(a); }
                    _pickCharacter[1] = b; _pickDeck[1] = DeckOf(b);
                    seed = 21;
                    _nextFirstPlayer = 0;
                    NewDuel();
                    planning.Add($"{name}{(human ? " (you)" : "")}: {SeatsPlanning()}");
                    for (int i = human ? 1 : 0; i < 2; i++) if (_seatedStyles[i] == null || _seatedStyles[i]!.PlansAhead) planned = true;
                    _view.Fx.Clear();
                    _stage3aHitBatches = 0;
                    _stage3aWatch = true;
                    float held0 = _view.Fx.BannerHeld;
                    _paused = false;
                    speedIndex = 5;
                    UpdateControls();
                    int lastTick = _ticks, steps = 0, still = 0, lethalSkipped = 0;
                    float batches = 0;
                    var rng = new System.Random(seed);
                    object? answered = null;
                    // (A duel without a first step 20 s in never starts: `everyduel`'s chooser holds it. The row fails without the full wait.)
                    float deadline = Time.realtimeSinceStartup + 150, started = Time.realtimeSinceStartup + 20;
                    while (Time.realtimeSinceStartup < deadline && (steps > 0 || Time.realtimeSinceStartup < started) && _board.Turn < toTurn && _board.Winner < 0 && !_announcedResult)
                    {
                        yield return null;
                        if (_ticks != lastTick)
                        {
                            lastTick = _ticks;
                            steps++;
                            float len = Stage3aBatchLength();
                            // JAK-98: a batch with a lethal hit is left out (Bold and Gentle final blows hold differently by
                            // design, HIT-EFFECTS-SPEC 6.4); its step leaves a seat at 0 LP or less.
                            bool lethal = _board.Players[0].LifePoints <= 0 || _board.Players[1].LifePoints <= 0;
                            if (len > 0 && !lethal) batches += len;
                            else if (len > 0) lethalSkipped++;
                        }
                        if (!human) continue;
                        var set = _view.Prompt.Current;
                        if (set == null || _runner == null || !_runner.IsWaiting) { still = 0; continue; }
                        // One answer per decision shown (the same one again only if it is still waiting 20 frames later).
                        if (ReferenceEquals(set, answered) && ++still < 20) continue;
                        answered = set;
                        still = 0;
                        if (set.CanCancel && rng.NextDouble() < 0.3) { _view.Prompt.CancelSelection(); continue; }
                        switch (set.Mode)
                        {
                            case ChoiceMode.Multi:
                                foreach (var i in Enumerable.Range(0, set.Choices.Count).OrderBy(_ => rng.Next()).Take(Math.Max(set.Min, 1)))
                                    _view.Prompt.ClickChoice(i);
                                _view.Prompt.Confirm();
                                break;
                            case ChoiceMode.Incremental when set.CanFinish && rng.NextDouble() < 0.5:
                                _view.Prompt.FinishSelection();
                                break;
                            default:
                                var open = Enumerable.Range(0, set.Choices.Count).Where(i => !set.Choices[i].AlreadySelected).ToList();
                                _view.Prompt.ClickChoice(open.Count > 0 ? open[rng.Next(open.Count)] : 0);
                                break;
                        }
                    }
                    _stage3aWatch = false;
                    _paused = true;
                    UpdateControls();
                    if (lethalSkipped > 0) Debug.Log($"board check: note S3-9 {name}: {lethalSkipped} batches with a lethal hit left out of the holds");
                    var answers = string.Join(",", (_recording?.Responses ?? new List<byte[]>()).Select(r => BitConverter.ToString(r)));
                    results.Add((name, answers, _board.Turn, _board.Winner, $"{_board.Players[0].LifePoints}/{_board.Players[1].LifePoints}",
                        _view.Fx.BannerHeld - held0, batches, steps, _stage3aHitBatches));
                    yield return Wait(0.3f);
                }
                void Judge(string what, int toTurn, bool needHits)
                {
                    var r0 = results[0];
                    float frame = 1f / 60f;
                    bool same = results.All(r => r.answers == r0.answers && r.turn == r0.turn && r.winner == r0.winner && r.lp == r0.lp && r.steps == r0.steps && r.hits == r0.hits);
                    bool holds = results.All(r => Mathf.Abs(r.held - r0.held) <= frame && Mathf.Abs(r.batches - r0.batches) <= frame);
                    Report($"S3-9 drawing only ({what}, seed 21, to turn {toTurn}; seats {string.Join("; ", planning)}{(planned ? "; a seat PLANS AHEAD (want none)" : "")}): "
                           + string.Join("; ", results.Select(r => $"{r.mode}: {r.answers.Split(',').Length} answers (#{r.answers.GetHashCode() & 0xffff:x4}), turn {r.turn}, winner {r.winner}, LP {r.lp}, {r.steps} steps, {r.hits} batches with a hit, banners held {r.held:0.000} s, batches {r.batches:0.000} s")),
                        same && holds && r0.answers.Length > 0 && r0.steps > 20 && (!needHits || r0.hits > 0) && !planned);
                }
                yield return Play("Classic", BoardDisplay.Switches.Classic, false, 7);
                yield return Play("Clear", BoardDisplay.Switches.Clear, false, 7);
                yield return Play("Gentle", new BoardDisplay.Switches { GentleHits = true }, false, 7);
                Judge($"{_roster[a].Name} vs {_roster[b].Name}", 7, true);
                results.Clear();
                planning.Clear();
                planned = false;
                yield return Play("Classic", BoardDisplay.Switches.Classic, true, 5);
                yield return Play("Clear", BoardDisplay.Switches.Clear, true, 5);
                yield return Play("Gentle", new BoardDisplay.Switches { GentleHits = true }, true, 5);
                Judge($"you, answered by the check, vs {_roster[b].Name}", 5, true);
                BoardDisplay.Override = null;
                }
                finally { restore(); }
            }
        }

        private static string FirstDiff(string a, string b)
        {
            int n = Math.Min(a.Length, b.Length), i = 0;
            while (i < n && a[i] == b[i]) i++;
            string Around(string s) => s.Substring(Math.Max(0, i - 60), Math.Min(s.Length - Math.Max(0, i - 60), 160)).Replace("\n", " / ");
            return $"char {i}: \"{Around(a)}\" vs \"{Around(b)}\"";
        }
    }
}
