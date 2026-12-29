#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Resolution check's group 6 (JAK-217): the full-screen keys, and Alt+Enter that is never Enter. A test keyboard presses
    /// the keys; the window's changes are dropped (<see cref="WindowSize.DebugIgnoreSets"/>) and read from what was asked for,
    /// but for one real launch (`-launchcheck -launchkeys`) that goes full screen and back by F11, and on a Mac by Option+Return.
    /// `-resmutant altenter | f11dead | mactwice`: each fails its own row (the Enter row, the F11 row, the "not a Mac" row).
    /// </summary>
    public sealed partial class DuelController
    {
        private static readonly string[] ResolutionMutants = { "altenter", "f11dead", "mactwice" };

        /// <summary>Runs <paramref name="body"/> and what it yields; an exception anywhere in it is a FAIL and its end, never a hang.</summary>
        private static IEnumerator Guarded(string what, IEnumerator body, Action<string, bool> report)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                object? now;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    now = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    report($"{what} threw {e.GetType().Name}: {e.Message} ({e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()})", false);
                    yield break;
                }
                if (now is IEnumerator inner && !(now is CustomYieldInstruction)) stack.Push(inner);
                else yield return now;
            }
        }

        private IEnumerator KeyRows(string folder, ResCtx cx, Action<string, bool> report)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            if (WindowSize.DebugMutant != "")
            {
                Debug.Log($"res check: MUTANT \"{WindowSize.DebugMutant}\"");
                if (!ResolutionMutants.Contains(WindowSize.DebugMutant)) report($"6. -resmutant {WindowSize.DebugMutant} is no mutant ({string.Join(", ", ResolutionMutants)})", false);
            }
            var keys = InputSystem.AddDevice<Keyboard>("ResCheckKeys6");
            cx.Devices.Add(keys);
            IEnumerator Press(Key key, bool alt = false)
            {
                if (alt) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt)); yield return Frames(2); }
                InputSystem.QueueStateEvent(keys, alt ? new KeyboardState(Key.LeftAlt, key) : new KeyboardState(key));
                yield return Frames(2);
                if (alt) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt)); yield return Frames(2); }
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
            }
            var canvas = Ui.Overlay(transform, "ResCheckKeys", 90);
            int entered = 0;
            var field = Ui.Input(Ui.Placed("Box", canvas, new Vector2(0, 300), new Vector2(600, 44)), "test", 20, onSubmit: _ => entered++);

            // ---- The staged keys: what they ask for (the window itself is left alone) ----------------------------------------
            var native = Screen.currentResolution;
            (int, int, FullScreenMode) Plan(bool mac) => WindowSize.FullScreenPlan(WindowSize.RememberedChoice(), native.width, native.height, mac,
                Display.main.systemWidth, Display.main.systemHeight, Screen.width, Screen.height);
            bool realMac = Application.platform == RuntimePlatform.OSXPlayer;
            WindowSize.DebugIgnoreSets = 1000;
            int a0 = WindowSize.Asks;
            yield return Press(Key.F11);
            bool quiet = WindowSize.Asks == a0;
            WindowSize.DebugReadKeys = true;
            a0 = WindowSize.Asks;
            yield return Press(Key.F11);
            int full = WindowSize.Asks - a0;
            var fullAsk = WindowSize.LastAsked;
            WindowSize.DebugFull = true;
            a0 = WindowSize.Asks;
            yield return Press(Key.F11);
            int back = WindowSize.Asks - a0;
            var backAsk = WindowSize.LastAsked;
            var (rw, rh) = WindowSize.Remembered();
            WindowSize.DebugFull = null;
            EventSystem.current.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
            field.SetTextWithoutNotify("abc");
            yield return Frames(3);
            a0 = WindowSize.Asks;
            yield return Press(Key.F11);
            int typing = WindowSize.Asks - a0;
            bool kept = field.isFocused && field.text == "abc";
            field.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null);
            yield return Frames(2);
            bool staged = quiet && full == 1 && fullAsk == Plan(realMac) && back == 1 && backAsk == (rw, rh, FullScreenMode.Windowed) && typing == 1 && kept;
            string stagedWords = $"staged: nothing in a check run that doesn't ask ({quiet}); from a window it asks {full}x for {fullAsk} (the plan {Plan(realMac)}); "
                + $"from full screen {back}x for {backAsk} (remembered {rw}x{rh}); in a text box {typing}x, the box still typing \"{field.text}\" ({kept})";

            // Option+Return: on a Mac the same switch; elsewhere none of ours (the player's own Alt+Enter is there).
            WindowSize.DebugMac = true;
            a0 = WindowSize.Asks;
            yield return Press(Key.Enter, alt: true);
            int option = WindowSize.Asks - a0;
            var optionAsk = WindowSize.LastAsked;
            var macPlan = Plan(true);
            a0 = WindowSize.Asks;
            yield return Press(Key.Enter);
            int plain = WindowSize.Asks - a0;
            string macWords = WindowSize.KeysLine;
            WindowSize.DebugMac = false;
            a0 = WindowSize.Asks;
            yield return Press(Key.Enter, alt: true);
            yield return Press(Key.NumpadEnter, alt: true);
            int elsewhere = WindowSize.Asks - a0;
            WindowSize.DebugMac = null;
            WindowSize.DebugReadKeys = false;
            WindowSize.DebugIgnoreSets = 0;
            WindowSize.DebugClearPending();
            report($"6. not a Mac: Alt+Enter asks for no switch of ours ({elsewhere}; the player's own is there)", elsewhere == 0);

            // "Press any key": the full-screen keys aren't one.
            {
                int any = 0;
                IEnumerator Watch(IEnumerator press) { while (press.MoveNext()) { yield return press.Current; if (TitleScreen.AnyButton()) any++; } }
                IEnumerator Flat(Key key, bool alt)
                {
                    InputSystem.QueueStateEvent(keys, alt ? new KeyboardState(Key.LeftAlt) : new KeyboardState(key)); yield return null; yield return null;
                    if (alt) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt, key)); yield return null; yield return null; }
                    InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return null; yield return null;
                }
                yield return Watch(Flat(Key.F11, false));
                yield return Watch(Flat(Key.Enter, true));
                int switches = any;
                yield return Watch(Flat(Key.Enter, false));
                report($"6. \"press any key\" (the title's) doesn't take F11 or Alt+Enter ({switches}), and takes Enter ({any - switches})", switches == 0 && any - switches >= 1);
            }

            // Alt let go in another window (Alt+Tab): the keys still read it as down, and Enter must not stay dead.
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt));
                yield return Frames(3);
                bool held = EnterKey.AltHeld();
                EnterKey.FocusBack();
                bool stuck = EnterKey.AltHeld();
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt));
                yield return Frames(3);
                bool again = EnterKey.AltHeld();
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
                report($"6. an Alt that was down when the window came back doesn't count (held {held}, back {stuck}) until it is let go and pressed again ({again})", held && !stuck && again);
            }

            yield return AltEnterRow(canvas, field, keys, () => entered, report);
            StrayEnterRow(report);
            Destroy(canvas.parent.gameObject);

            // ---- One real launch: F11 and back, then Option+Return and back, from a window the player sized (1200x700 pt) ------
            SaveLaunchKeys();
            float ppp = WindowSize.PixelsPerPoint();
            int pw = Mathf.RoundToInt(1200 * ppp), ph = Mathf.RoundToInt(700 * ppp);
            StageLaunch(pw, ph, FullScreenMode.Windowed, 1200, 700, null);
            var trip = new LaunchResult();
            var extra = new List<string> { "-launchkeys" };
            if (WindowSize.DebugMutant != "") { extra.Add("-resmutant"); extra.Add(WindowSize.DebugMutant); }
            yield return RunLaunch(folder, "h-keys", extra.ToArray(), trip, seconds: 75f);
            _launchRestore?.Invoke();
            bool Trip(string key) => trip.Error == "" && trip.Get(key + ".start") == $"{pw}x{ph} Windowed Windowed" && trip.Get(key + ".back") == trip.Get(key + ".start")
                && trip.Get(key + ".full") == $"{trip.Get("native")} FullScreenWindow Full screen";
            string TripWords(string key) => trip.Error != "" ? trip.Error
                : $"real (screen, mode, Settings' Window row): {trip.Get(key + ".start")} -> {trip.Get(key + ".full")} -> {trip.Get(key + ".back")}";
            // (Off the Mac the display's own size and mode are the plan's: the staged half holds them; the trip there is full and back.)
            bool f11Trip = realMac ? Trip("f11") : trip.Error == "" && trip.Get("f11.full").EndsWith("Full screen") && trip.Get("f11.back") == trip.Get("f11.start");
            report($"6. F11 switches as Settings' Window row does; {stagedWords}; {TripWords("f11")}", staged && f11Trip);
            bool optionTrip = !realMac || Trip("option");
            report($"6. on a Mac Option+Return is the same switch: {option}x for {optionAsk} (the plan {macPlan}), a plain Return none ({plain}); the row says \"{macWords}\"; {(realMac ? TripWords("option") : "no real one: not a Mac")}",
                option == 1 && optionAsk == macPlan && plain == 0 && macWords.Contains("Option+Return") && optionTrip);
        }

        /// <summary>
        /// Every kind of place that takes Enter, on its real screen: with Alt staged down Enter confirms nothing; the same Enter
        /// without it does. One row (the mutant `altenter` fails it, and its line shows every place taking Alt+Enter).
        /// </summary>
        private IEnumerator AltEnterRow(RectTransform canvas, InputField field, Keyboard keys, Func<int> entered, Action<string, bool> report)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            var notes = new List<string>();
            bool all = true;
            int hits = 0;
            Coroutine? pump = null;
            IEnumerator Pump(Action each) { while (true) { each(); yield return null; } }
            void Select(GameObject go) => EventSystem.current.SetSelectedGameObject(go);
            IEnumerator Enter(bool alt, bool box)
            {
                if (alt) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt)); yield return Frames(2); }
                InputSystem.QueueStateEvent(keys, alt ? new KeyboardState(Key.LeftAlt, Key.Enter) : new KeyboardState(Key.Enter));
                // (A test keyboard makes no IMGUI events, which is what a text box reads: the box is handed the one the key makes.)
                if (box && field.isFocused) ((GameField)field).Take(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return, modifiers = alt ? EventModifiers.Alt : EventModifiers.None });
                yield return Frames(3);
                if (alt) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt)); yield return Frames(2); }
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(4);
            }
            // `state` changes when the place took the Enter.
            IEnumerator Place(string name, Func<IEnumerator> open, Func<string> state, Action close, bool box = false)
            {
                yield return open();
                string s0 = state();
                yield return Enter(true, box);
                string s1 = state();
                bool took = s1 != s0;
                if (took) { close(); yield return Frames(3); yield return open(); }
                string s2 = state();
                yield return Enter(false, box);
                bool plain = state() != s2;
                close();
                yield return Frames(3);
                all &= !took && plain;
                notes.Add($"{name}: Alt+Enter {(took ? "TAKEN" : "nothing")}, Enter {(plain ? "taken" : "NOTHING")}");
            }
            IEnumerator Then(Action act, int frames = 4) { act(); yield return Frames(frames); }
            void StopPump() { if (pump != null) StopCoroutine(pump); pump = null; }
            if (_menu.IsOpen) _menu.Close();

            bool shake = FxSettings.ShakeOn;
            yield return Place("a Settings row's button (Submit)", () => Then(() => { _settings.Open(); Select(_settings.DebugRowButton("Screen shake")!.gameObject); }),
                () => FxSettings.ShakeOn.ToString(), () => { Select(null!); _settings.Close(); });
            FxSettings.ShakeOn = shake;

            var box = Ui.Placed("Row", canvas, new Vector2(0, 100), new Vector2(300, 50));
            Ui.Image(box, Color.gray);
            Ui.Clickable(box, () => hits++);
            var row = Ui.Focusable(box);
            yield return Place("a selected Clickable (Submit)", () => Then(() => Select(row.gameObject)), () => hits.ToString(), () => Select(null!));

            yield return Place("a text box (its submit; Alt+Enter leaves it typing)", () => Then(() => { Select(field.gameObject); field.ActivateInputField(); }),
                () => $"{entered()} {field.isFocused}", () => { field.DeactivateInputField(); Select(null!); }, box: true);

            IEnumerator OpenAbout()
            {
                _about.Open();
                yield return Frames(4);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
            }
            yield return Place("a list (ArrowNav, About's buttons)", OpenAbout, () => _about.ReaderOpen.ToString(), () => { if (_about.ReaderOpen) _about.CloseReader(); _about.Close(); });

            var confirm = new KeyConfirm();
            yield return Place("a buy question (KeyConfirm)", () => Then(() => { StopPump(); confirm.Open(canvas, "Test?", "Yes", () => hits++); pump = StartCoroutine(Pump(() => confirm.Update())); }),
                () => hits.ToString(), () => { StopPump(); confirm.Close(); });

            yield return Place("an open Picker", () => Then(() => Picker.Open(canvas, new PickerSpec
                {
                    Id = "check.enter", Title = "TEST", PreviewPane = false,
                    Items = new[] { new PickerItem { Id = "a", Title = "One" }, new PickerItem { Id = "b", Title = "Two" } },
                }, _ => hits++)), () => hits.ToString(), Picker.Close);

            yield return Place("the duel's lesson menu (BoardView.Play)", () => Then(() => _view.ShowLessonMenu(new List<(string, Action)> { ("One", () => hits++), ("Two", () => { }) })),
                () => hits.ToString(), () => _view.CloseLessonMenu());

            var prompt = Ui.Button(canvas, "Prompt", new Vector2(0, 0), new Vector2(300, 50), () => hits++);
            yield return Place("a duel prompt's kind of button (Submit)", () => Then(() => Select(prompt.gameObject)), () => hits.ToString(), () => Select(null!));

            var store = BoardDisplay.Store;
            var over = BoardDisplay.Override;
            BoardDisplay.Store = new BoardDisplay.MemoryStore(); // (its answer is a setting: written to memory only)
            yield return Place("the board chooser", () => Then(() => BoardChooser.Open(_view.PadRoot!, _ => hits++), 40), () => hits.ToString(),
                () => { if (BoardChooser.Current is BoardChooser c) c.Close(); });
            BoardDisplay.Store = store;
            BoardDisplay.Override = over;

            canvas.parent.gameObject.SetActive(false); // (it is drawn over the screens from here on)
            int Cards() => _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
            void CloseEditor() { _editor.Close(); if (_menu.IsOpen) _menu.Close(); }
            yield return Place("the deck editor (adds the card)", () => Then(() => _editor.Open(null), 40), () => Cards().ToString(), CloseEditor);
            yield return Place("the editor's ban list menu", () => Then(() => { if (!_editor.IsOpen) _editor.Open(null); _editor.DebugOpenBanMenu(); }, 10), () => _editor.DebugBanMenuOpen.ToString(), CloseEditor);

            bool cover = AlbumScreen.DebugSkipCoverMoment, stamps = AlbumScreen.DebugHoldStamps, spreads = AlbumScreen.DebugHoldSpreads, invite = CampaignScreen.HoldRoadInvite;
            AlbumScreen.DebugSkipCoverMoment = AlbumScreen.DebugHoldStamps = AlbumScreen.DebugHoldSpreads = CampaignScreen.HoldRoadInvite = true;
            _campaign.Start(CampaignState.Starters[0]);
            void CloseAlbum() { _album.Close(); _campaignScreen.Close(); if (_menu.IsOpen) _menu.Close(); }
            yield return Place("the Album (opens a set)", () => Then(() => { _album.Open(); _album.DebugSwitchTab(AlbumScreen.Tab.Sets); }, 20), () => (_album.DebugOpenSet?.Set.Info.Code ?? "none"), CloseAlbum);
            AlbumScreen.DebugSkipCoverMoment = cover; AlbumScreen.DebugHoldStamps = stamps; AlbumScreen.DebugHoldSpreads = spreads; CampaignScreen.HoldRoadInvite = invite;

            canvas.parent.gameObject.SetActive(true);
            var spares = new SparesConfirm();
            var collection = _campaign.Profile!.Collection;
            yield return Place("Sell spares", () => Then(() =>
                {
                    StopPump();
                    spares.Open(canvas, collection.All.Take(3).ToList(), collection, _cardPack!, 0, () => hits++); // (its yes sells nothing here)
                    pump = StartCoroutine(Pump(() => spares.Update()));
                }), () => hits.ToString(), () => { StopPump(); spares.Close(); });

            report($"6. Alt+Enter is not Enter, in {notes.Count} places: {string.Join("; ", notes)}", all && notes.Count == 13);
        }

        /// <summary>
        /// No script but EnterKey.cs (and the checks, which press keys) reads Return or keypad Enter by itself. Needs the
        /// repository above the app (a check build under build/): without it the row is logged as skipped, not as passed.
        /// </summary>
        private static void StrayEnterRow(Action<string, bool> report)
        {
            string? scripts = null;
            for (var dir = new DirectoryInfo(Application.dataPath); dir != null && scripts == null; dir = dir.Parent)
                if (Path.Combine(dir.FullName, "unity", "Assets", "Scripts") is var at && File.Exists(Path.Combine(at, "EnterKey.cs"))) scripts = at;
            if (scripts == null) { Debug.Log("res check: SKIPPED 6. no stray Enter readers: no unity/Assets/Scripts above this app"); return; }
            // KeyCode.Return, k.enterKey, and Down(Key.Enter) / k[Key.Enter].
            var reads = new Regex(@"KeyCode\s*\.\s*(Return|KeypadEnter)\b|\b(enterKey|numpadEnterKey)\b|[\(\[]\s*(UnityEngine\.InputSystem\.)?Key\s*\.\s*(Enter|NumpadEnter)\s*[\)\]]");
            var files = Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories);
            var stray = new List<string>();
            int helper = 0;
            foreach (var file in files)
            {
                string name = Path.GetFileName(file);
                if (name.Contains("Check")) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!reads.IsMatch(lines[i].Split(new[] { "//" }, StringSplitOptions.None)[0])) continue;
                    if (name == "EnterKey.cs") helper++;
                    else stray.Add($"{name}:{i + 1}");
                }
            }
            report($"6. no script but EnterKey.cs reads Enter by itself ({files.Length} files; {helper} lines found in EnterKey.cs; elsewhere {(stray.Count == 0 ? "none" : string.Join(", ", stray))})",
                stray.Count == 0 && helper > 0 && files.Length > 200);
        }

        /// <summary>
        /// The real launch's part (`-launchkeys`): Settings open, F11 pressed on a test keyboard, then again, then the same with
        /// Option+Return on a Mac; each stop is the screen, the mode and what the Window row reads.
        /// </summary>
        private static IEnumerator LaunchKeys217(List<string> lines)
        {
            var dc = FindFirstObjectByType<DuelController>();
            var keys = InputSystem.AddDevice<Keyboard>("LaunchCheckKeys");
            dc._settings.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            WindowSize.DebugReadKeys = true;
            string Now() => $"{Screen.width}x{Screen.height} {Screen.fullScreenMode} {dc._settings.DebugRowValue("Window")}";
            IEnumerator Press(params Key[] held)
            {
                bool was = Screen.fullScreen;
                for (int i = 1; i <= held.Length; i++) { InputSystem.QueueStateEvent(keys, new KeyboardState(held.Take(i).ToArray())); yield return null; yield return null; }
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                for (float until = Time.realtimeSinceStartup + 5f; Screen.fullScreen == was && Time.realtimeSinceStartup < until;) yield return null;
                yield return new WaitForSecondsRealtime(2f); // (the system's own animation, and Settings' redraw)
            }
            IEnumerator Trip(string name, params Key[] held)
            {
                lines.Add($"{name}.start={Now()}");
                yield return Press(held);
                lines.Add($"{name}.full={Now()}");
                yield return Press(held);
                lines.Add($"{name}.back={Now()}");
            }
            yield return Trip("f11", Key.F11);
            if (Application.platform == RuntimePlatform.OSXPlayer) yield return Trip("option", Key.LeftAlt, Key.Enter);
            WindowSize.DebugReadKeys = false;
            dc._settings.Close();
            InputSystem.RemoveDevice(keys);
        }
    }
}
#endif
