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
    /// `-resmutant altenter | f11dead | mactwice`: each fails its own row (the Enter row, the F11 row, the "not a Mac" row);
    /// `scrolltop | rowlost | bindpress`: Settings' own (JAK-221, <see cref="SettingsKeepRows"/>);
    /// `keypadbreak | keypadsubmit`: the keypad's Enter (JAK-222), its text box row and its row of every place.
    /// </summary>
    public sealed partial class DuelController
    {
        private static readonly string[] ResolutionMutants = { "altenter", "f11dead", "mactwice", "altstuck", "scrolltop", "rowlost", "bindpress", "keypadbreak", "keypadsubmit" };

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

            yield return CompositionRow(field, () => entered, report);
            yield return AltEnterRow(cx, canvas, field, keys, () => entered, report);
            StrayEnterRow(cx, report);
            Destroy(canvas.parent.gameObject);
            yield return SettingsKeepRows(folder, cx, keys, report);

            // ---- One real launch: F11 and back, then Option+Return and back, from a window the player sized (1200x700 pt) ------
            SaveLaunchKeys();
            float ppp = WindowSize.PixelsPerPoint();
            int pw = Mathf.RoundToInt(1200 * ppp), ph = Mathf.RoundToInt(700 * ppp);
            StageLaunch(pw, ph, FullScreenMode.Windowed, 1200, 700, null);
            var trip = new LaunchResult();
            var extra = new List<string> { "-launchkeys" };
            if (WindowSize.DebugMutant != "") { extra.Add("-resmutant"); extra.Add(WindowSize.DebugMutant); }
            yield return RunLaunch(folder, "h-keys", extra.ToArray(), trip, seconds: 120f);
            _launchRestore?.Invoke();
            bool Trip(string key) => trip.Error == "" && trip.Get(key + ".start") == $"{pw}x{ph} Windowed Windowed" && trip.Get(key + ".back") == trip.Get(key + ".start")
                && trip.Get(key + ".full") == $"{trip.Get("native")} FullScreenWindow Full screen";
            string TripWords(string key) => trip.Error != "" ? trip.Error
                : $"real (screen, mode, Settings' Window row): {trip.Get(key + ".start")} -> {trip.Get(key + ".full")} -> {trip.Get(key + ".back")}";
            string At(string key) => trip.Get(key) is var v && v != "" ? v : "?";
            string Size(string key) => At(key).Split(' ')[0];
            string dragWords = trip.Error != "" ? trip.Error : $"real: {At("drag.start")} -> {At("drag.full")} -> {At("drag.back")}; {At("small.start")} -> {At("small.full")} -> {At("small.back")}, kept {At("small.kept")} pt";
            report($"6. a size dragged just before the switch is the one it comes back to, one under the minimum isn't ({dragWords})",
                trip.Error == "" && Size("drag.start") == $"{pw * 11 / 10}x{ph * 11 / 10}" && At("drag.full").EndsWith("Full screen") && At("drag.back") == At("drag.start")
                && Size("small.start") == $"{pw * 6 / 10}x{ph * 6 / 10}" && At("small.back") == At("drag.start"));
            // (Off the Mac the display's own size and mode are the plan's: the staged half holds them; the trip there is full and back.)
            bool f11Trip = realMac ? Trip("f11") : trip.Error == "" && trip.Get("f11.full").EndsWith("Full screen") && trip.Get("f11.back") == trip.Get("f11.start");
            report($"6. F11 switches as Settings' Window row does; {stagedWords}; {TripWords("f11")}", staged && f11Trip);
            float[] scrolls = trip.Get("f11.scroll").Split(' ').Select(v => float.TryParse(v, out float y) ? y : -1f).ToArray();
            report($"6. F11 leaves Settings scrolled where it was, there and back (JAK-221; real, no controller: {(trip.Error != "" ? trip.Error : $"its unseen frame on \"{At("f11.frame")}\", {At("f11.scroll")}")})",
                f11Trip && trip.Get("f11.frame") == "Foils" && scrolls.Length == 3 && scrolls[0] > 100 && scrolls.All(y => Mathf.Abs(y - scrolls[0]) < 1f));
            bool optionTrip = !realMac || Trip("option");
            report($"6. on a Mac Option+Return is the same switch: {option}x for {optionAsk} (the plan {macPlan}), a plain Return none ({plain}); the row says \"{macWords}\"; {(realMac ? TripWords("option") : "no real one: not a Mac")}",
                option == 1 && optionAsk == macPlan && plain == 0 && macWords.Contains("Option+Return") && optionTrip);
        }

        /// <summary>
        /// Every kind of place that takes Enter, on its real screen: with Alt staged down Enter confirms nothing; the same Enter
        /// without it does. One row (the mutant `altenter` fails it, and its line shows every place taking Alt+Enter).
        /// </summary>
        private IEnumerator AltEnterRow(ResCtx cx, RectTransform canvas, InputField field, Keyboard keys, Func<int> entered, Action<string, bool> report)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            var notes = new List<string>();
            var keypads = new List<string>(); // the keypad's Enter in the same places (JAK-222)
            bool all = true, keypadAll = true;
            int hits = 0;
            Coroutine? pump = null;
            IEnumerator Pump(Action each) { while (true) { each(); yield return null; } }
            void Select(GameObject go) => EventSystem.current.SetSelectedGameObject(go);
            bool real = false; // a text box gets a key event from the system itself
            IEnumerator Enter(bool alt, bool box, bool keypad = false)
            {
                if (box && real) { if (keypad) WindowSize.DebugPostKey("\u0003", 76, alt); else WindowSize.DebugPostKey("\r", 36, alt); yield return Frames(8); yield break; }
                var key = keypad ? Key.NumpadEnter : Key.Enter;
                if (alt) { InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt)); yield return Frames(2); }
                InputSystem.QueueStateEvent(keys, alt ? new KeyboardState(Key.LeftAlt, key) : new KeyboardState(key));
                // (A test keyboard makes no IMGUI events, which is what a text box reads: the box is handed the one the key makes.)
                var held = alt ? EventModifiers.Alt : EventModifiers.None;
                if (box && field.isFocused)
                {
                    if (keypad) ((GameField)field).TakeAll(new Event { type = EventType.KeyDown, keyCode = KeyCode.KeypadEnter, modifiers = held }, new Event { type = EventType.KeyDown, character = '\u0003', modifiers = held });
                    else ((GameField)field).Take(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return, modifiers = held });
                }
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
                yield return open();
                string s3 = state();
                yield return Enter(false, box, keypad: true);
                bool pressed = state() != s3;
                close();
                yield return Frames(3);
                keypadAll &= pressed;
                keypads.Add($"{name}: {(pressed ? "taken" : "NOTHING")}");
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

            // A letter first: does a macOS key event posted to this app reach the box (its window has to be the one in front)?
            field.SetTextWithoutNotify("");
            Select(field.gameObject);
            field.ActivateInputField();
            yield return Frames(4);
            bool posted = WindowSize.DebugPostKey("a", 0, false);
            yield return Frames(8);
            real = field.text == "a";
            if (!real) { Skip(cx, $"6. a text box by the system's own key events: a posted letter {(posted ? "did not arrive (is the window in front?)" : "can't be posted here")}; the events are handed to the box instead, past InputField's own queue"); }
            field.DeactivateInputField();
            Select(null!);
            yield return Frames(3);
            yield return Place($"a text box (its submit; Alt+Enter leaves it typing; {(real ? "macOS key events through the app's own queue" : "events HANDED to the box, not through its queue")})", () => Then(() => { Select(field.gameObject); field.ActivateInputField(); }),
                () => $"{entered()} {field.isFocused}", () => { field.DeactivateInputField(); Select(null!); }, box: true);

            // The keypad's Enter with Alt: its second event has no key code, only the character.
            field.SetTextWithoutNotify("abc");
            Select(field.gameObject);
            field.ActivateInputField();
            yield return Frames(4);
            int before = entered();
            if (real) WindowSize.DebugPostKey("\u0003", 76, true);
            else ((GameField)field).TakeAll(new Event { type = EventType.KeyDown, keyCode = KeyCode.KeypadEnter, modifiers = EventModifiers.Alt },
                new Event { type = EventType.KeyDown, character = '\u0003', modifiers = EventModifiers.Alt });
            yield return Frames(8);
            bool pad = field.text == "abc" && field.isFocused && entered() == before;
            all &= pad;
            notes.Add($"a text box, Alt+keypad Enter: {(pad ? "nothing" : $"TAKEN (text {field.text.Length} long, typing {field.isFocused}, submits {entered() - before})")}");
            field.DeactivateInputField();
            Select(null!);
            yield return Frames(3);

            // The same key without Alt: the box submits once and ends, its text as it was, as the main Enter leaves it (JAK-222).
            var ends = new List<string>();
            foreach (bool keypad in new[] { false, true })
            {
                field.SetTextWithoutNotify("abc");
                Select(field.gameObject);
                field.ActivateInputField();
                yield return Frames(4);
                before = entered();
                // (Handed over, the events come alone: a test keyboard's Enter a frame later would open the box again.)
                if (real) yield return Enter(false, box: true, keypad);
                else if (keypad) ((GameField)field).TakeAll(new Event { type = EventType.KeyDown, keyCode = KeyCode.KeypadEnter }, new Event { type = EventType.KeyDown, character = '\u0003' });
                else ((GameField)field).TakeAll(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return }, new Event { type = EventType.KeyDown, character = '\n' });
                yield return Frames(4);
                ends.Add($"text \"{field.text.Replace("\n", "\\n")}\", {entered() - before} submit, typing {field.isFocused}");
                field.DeactivateInputField();
                Select(null!);
                yield return Frames(3);
            }
            field.SetTextWithoutNotify("");
            report($"6. the keypad's Enter leaves a text box as the main Enter does, with no line break (JAK-222; {(real ? "macOS key events through the app's own queue" : "events HANDED to the box, not through its queue")}): Enter {ends[0]}; keypad {ends[1]}",
                ends[0] == "text \"abc\", 1 submit, typing False" && ends[1] == ends[0]);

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
            yield return Place("the Album (opens a set)", () => Then(() => { _album.Open(); _album.DebugSwitchTab(AlbumScreen.Tab.Sets); if (_album.DebugOpenSet != null) _album.DebugCloseSet(); }, 20), () => (_album.DebugOpenSet?.Set.Info.Code ?? "none"), CloseAlbum);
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

            // Back from another window. The game may still read Alt as down there (it was let go over there, unseen), or as up while
            // it is held. `believed`: what the game reads when the window comes back; a key event changes only its own key.
            var ask = new KeyConfirm();
            int yes = 0;
            bool Believed() => keys.leftAltKey.isPressed;
            KeyboardState With(params Key[] more) => new KeyboardState((Believed() ? more.Append(Key.LeftAlt) : more).Distinct().ToArray());
            IEnumerator Return(bool mac, float away, bool held, float wait, bool freshAlt, Action<int, int> done)
            {
                WindowSize.DebugMac = mac;
                WindowSize.DebugOption = mac ? held : (bool?)null;
                StopPump();
                ask.Open(canvas, "Test?", "Yes", () => yes++);
                pump = StartCoroutine(Pump(() => ask.Update()));
                yield return Frames(3);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt));
                yield return Frames(3);
                var window = FindFirstObjectByType<WindowSize>(); // (the real hook, as Unity calls it)
                window.SendMessage("OnApplicationFocus", false);
                if (away > 0) yield return new WaitForSecondsRealtime(away); else yield return null;
                window.SendMessage("OnApplicationFocus", true);
                if (wait > 0) yield return new WaitForSecondsRealtime(wait); else yield return Frames(2);
                int y0 = yes, a0 = WindowSize.Asks;
                if (freshAlt) { if (mac) WindowSize.DebugOption = true; InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftAlt)); yield return Frames(3); }
                InputSystem.QueueStateEvent(keys, With(Key.Enter));
                yield return Frames(3);
                int y = yes - y0, asks = WindowSize.Asks - a0;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
                StopPump();
                ask.Close();
                yield return Frames(2);
                done(y, asks);
            }
            WindowSize.DebugReadKeys = true;
            WindowSize.DebugIgnoreSets = 1000;
            bool never = true, alive = true;
            var backs = new List<string>();
            var lives = new List<string>();
            foreach (bool mac in new[] { true, false })
                foreach (float away in new[] { 0.4f, 0f })
                {
                    string where = $"{(mac ? "Mac" : "not a Mac")}, {(away > 0 ? "0.4 s away" : "a blink")}";
                    yield return Return(mac, away, false, mac ? 0 : 0.7f, true, (y, asks) =>
                    {
                        never &= y == 0;
                        backs.Add($"{where}, then Alt+Enter: {(y == 0 ? "nothing" : "TAKEN")}");
                        if (mac) { alive &= asks == 1; lives.Add($"{where}, then Option+Return switches {asks}x"); }
                    });
                    yield return Return(mac, away, true, 0, false, (y, asks) =>
                    {
                        never &= y == 0;
                        backs.Add($"{where}, Alt still held, Enter: {(y == 0 ? "nothing" : "TAKEN")}");
                        if (mac) { alive &= asks == 1; lives.Add($"{where}, Option still held, Return switches {asks}x"); }
                    });
                    yield return Return(mac, away, false, mac ? 0 : 0.7f, false, (y, asks) =>
                    {
                        alive &= y == 1 && (!mac || asks == 0);
                        lives.Add($"{where}, Alt let go over there, Enter: {(y == 1 ? "taken" : "NOTHING")}{(mac && asks != 0 ? $", SWITCHES {asks}x" : "")}");
                    });
                }
            WindowSize.DebugMac = WindowSize.DebugOption = null;
            WindowSize.DebugReadKeys = false;
            WindowSize.DebugIgnoreSets = 0;
            WindowSize.DebugClearPending();

            report($"6. Alt+Enter is not Enter, in {notes.Count} places: {string.Join("; ", notes)}; and back from another window: {string.Join("; ", backs)}", all && never && notes.Count == 14 && backs.Count == 8);
            report($"6. the keypad's Enter confirms in the same {keypads.Count} places as the main one (JAK-222): {string.Join("; ", keypads)}", keypadAll && keypads.Count == 13);
            report($"6. back from another window the keys work at once: {string.Join("; ", lives)}", alive && lives.Count == 8);
        }

        /// <summary>
        /// Settings redraws (a value stepped, the window resized) and stays where it was scrolled to, with the row that was
        /// selected still selected (JAK-221). The Highlight style with no controller is what a mouse player has: its unseen
        /// frame is on the first row. Mutants: `scrolltop` fails the first row (and F11's), `rowlost` the second, `bindpress` the third.
        /// </summary>
        private IEnumerator SettingsKeepRows(string folder, ResCtx cx, Keyboard keys, Action<string, bool> report)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator PressKey(Key key)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(4);
            }
            int w0 = Screen.width, h0 = Screen.height;
            var other = (w0, h0) == (1280, 800) ? (w: 1280, h: 720) : (w: 1280, h: 800);
            IEnumerator Resize(int w, int h) // and Settings' redraw, 0.3 s after the size has settled
            {
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                for (int i = 0; i < 90 && (Screen.width != w || Screen.height != h); i++) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
                WindowSize.DebugClearPending();
            }
            float At() => _settings.Rows.anchoredPosition.y;
            var real = Gamepad.all.Where(p => p.enabled).ToList();
            foreach (var p in real) InputSystem.DisableDevice(p);
            cx.StyleSet = true; // (put back by the check's end)
            PadSettings.Persist = false;
            bool shake = FxSettings.ShakeOn, bindPersist = ControllerBindings.Persist;
            ControllerBindings.Persist = false;
            Gamepad? pad = null;
            try
            {

            // The scroll, in both controller styles: a value stepped from code, then a resize and back.
            bool stays = true;
            var notes = new List<string>();
            foreach (var style in new[] { PadStyle.Highlight, PadStyle.Cursor })
            {
                PadSettings.Style = style;
                PadFocus.DebugReset(); // (no row remembered from a step above: the frame is on the first, far from Window)
                _settings.Open();
                yield return Frames(6);
                float top = At();
                string frame = PadFocus.DebugKeptKey;
                _settings.DebugShowRow("Window");
                yield return Frames(6);
                float y0 = At();
                var before = _settings.DebugPadRow("Window");
                _settings.DebugRowButton("Screen shake")!.GetComponent<Button>().onClick.Invoke();
                yield return Frames(6);
                float y1 = At();
                bool drawn = before == null; // (the old row went with the redraw)
                before = _settings.DebugPadRow("Window");
                yield return Resize(other.w, other.h);
                float y2 = At();
                drawn &= before == null;
                if (style == PadStyle.Highlight) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "res-6-settings-kept.png")); yield return Frames(3); }
                yield return Resize(w0, h0);
                float y3 = At();
                _settings.DebugRowButton("Screen shake")!.GetComponent<Button>().onClick.Invoke();
                _settings.Close();
                _settings.Open();
                yield return Frames(6);
                float again = At();
                _settings.Close();
                yield return Frames(3);
                stays &= drawn && frame == (style == PadStyle.Highlight ? "Foils" : "") && top == 0 && y0 > 100 && new[] { y1, y2, y3 }.All(y => Mathf.Abs(y - y0) < 1f) && again == 0;
                notes.Add($"{style} (its unseen frame on \"{frame}\"): at {y0:0}, a value stepped {y1:0}, resized to {other.w}x{other.h} {y2:0}, back {y3:0} (redrawn each time {drawn}); opened {top:0}, opened again {again:0}");
            }
            report($"6. Settings stays where it is scrolled when its rows are drawn again, no controller there (JAK-221): {string.Join("; ", notes)}", stays);

            // The selected row: Enter on it, again on the same row as drawn anew, a resize, a slider, and the Resolution list shut.
            PadSettings.Style = PadStyle.Highlight;
            InputMode.DebugReset(); // (the mouse last used, as F11 leaves it: a resting mouse is elsewhere in the new window)
            _settings.Open();
            _settings.DebugShowRow("Screen shake");
            yield return Frames(6);
            GameObject? Selected() => EventSystem.current.currentSelectedGameObject;
            bool On(string row) => Selected() != null && _settings.DebugRowButton(row) is RectTransform b && Selected() == b.gameObject;
            EventSystem.current.SetSelectedGameObject(_settings.DebugRowButton("Screen shake")!.gameObject);
            yield return Frames(2);
            FxSettings.ShakeOn = true;
            yield return PressKey(Key.Enter);
            bool once = !FxSettings.ShakeOn && On("Screen shake");
            yield return PressKey(Key.Enter);
            bool twice = FxSettings.ShakeOn && On("Screen shake");
            yield return Resize(other.w, other.h);
            bool sized = On("Screen shake");
            var slider = _settings.DebugPadRow("Music")!.GetComponentInChildren<Slider>();
            EventSystem.current.SetSelectedGameObject(slider.gameObject);
            yield return Resize(w0, h0);
            bool slid = slider == null && Selected() != null && Selected() == _settings.DebugPadRow("Music")!.GetComponentInChildren<Slider>().gameObject;
            EventSystem.current.SetSelectedGameObject(_settings.DebugRowButton("Resolution")!.gameObject);
            yield return PressKey(Key.Enter);
            bool listed = Picker.AnyOpen;
            yield return PressKey(Key.Escape);
            yield return Frames(4);
            bool shut = !Picker.AnyOpen && On("Resolution");
            report($"6. the row selected in Settings stays selected when the rows are drawn again (JAK-221): Enter on Screen shake steps it and keeps it ({once}), Enter again steps it back ({twice}), "
                + $"a resize ({sized}), Music's slider over a resize ({slid}), Resolution's list opened by Enter ({listed}) and shut by Esc ({shut})", once && twice && sized && slid && listed && shut);

            // Binding a button from the keyboard with a controller there: its d-pad and A reach no other row (Reset buttons is
            // right under Read card), only the binding asked for changes, and the row is selected again after.
            pad = InputSystem.AddDevice<Gamepad>("ResCheckPad6");
            cx.Devices.Add(pad);
            IEnumerator PadPress(GamepadButton button)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(4);
            }
            InputSystem.QueueStateEvent(pad, new GamepadState());
            ControllerBindings.Reload();
            string page = ControllerBindings.Get(PadAction.PagePrev);
            ControllerBindings.Bind(PadAction.Extra, page); // (a binding of the player's own: Reset would undo it)
            string bindRow = ControllerBindings.Name(PadAction.Reader);
            _settings.DebugShowRow(bindRow);
            yield return Frames(4);
            EventSystem.current.SetSelectedGameObject(_settings.DebugRowButton(bindRow)!.gameObject);
            yield return PressKey(Key.Enter);
            bool waits = ControllerBindings.Capturing == PadAction.Reader;
            yield return PadPress(GamepadButton.DpadDown);
            yield return PadPress(GamepadButton.South);
            bool bound = ControllerBindings.Capturing == null && ControllerBindings.Get(PadAction.Reader) == "buttonSouth", own = ControllerBindings.Get(PadAction.Extra) == page, returned = On(bindRow);
            report($"6. binding Read card from the keyboard (waiting {waits}), the controller's d-pad down and A bind it ({bound}) and press no other row (the player's own binding kept {own}); the row is selected again ({returned})",
                waits && bound && own && returned);
            ControllerBindings.Reload();
            InputSystem.RemoveDevice(pad);
            cx.Devices.Remove(pad);
            pad = null;

            // A mouse player: a click leaves nothing for Enter to press again; a controller plugged in moves nothing until it is
            // used, and its first press shows the frame near the mouse, not back on the first row.
            InputMode.DebugReset();
            var button = _settings.DebugRowButton("Screen shake")!;
            EventSystem.current.SetSelectedGameObject(button.gameObject);
            button.GetComponent<Button>().onClick.Invoke();
            yield return Frames(3);
            bool none = Selected() == null;
            _settings.DebugScroll(0);
            yield return Frames(6);
            float low = At();
            var view = (RectTransform)_settings.Rows.parent;
            if (cx.Devices.OfType<Mouse>().FirstOrDefault() is Mouse mouse)
                foreach (float x in new[] { 40f, 0f })
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = RectTransformUtility.WorldToScreenPoint(null, view.TransformPoint(view.rect.center)) + new Vector2(x, 0) });
                    yield return Frames(3);
                }
            pad = InputSystem.AddDevice<Gamepad>("ResCheckPad6b");
            cx.Devices.Add(pad);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return Frames(4);
            bool still = Mathf.Abs(At() - low) < 1f;
            yield return PadPress(GamepadButton.DpadUp);
            bool seen = PadFocus.Current != null && RectTransformUtility.RectangleContainsScreenPoint(view, RectTransformUtility.WorldToScreenPoint(null, PadFocus.Current.TransformPoint(PadFocus.Current.rect.center)), null);
            report($"6. a click on a Settings row leaves nothing selected for Enter ({none}); a controller plugged in with the list at its end ({low:0}) moves nothing until used ({still}), and its first press shows the frame in view "
                + $"({seen}, on \"{PadFocus.DebugCurrentKey}\", the list at {At():0})", none && low > 100 && still && seen && At() > 100);

            }
            finally // (an exception in a row too)
            {
                _settings.Close();
                FxSettings.ShakeOn = shake;
                ControllerBindings.Persist = bindPersist;
                ControllerBindings.Reload();
                InputMode.DebugReset();
                if (pad != null) { InputSystem.RemoveDevice(pad); cx.Devices.Remove(pad); }
                foreach (var p in real) InputSystem.EnableDevice(p);
                PadSettings.Style = cx.Style0;
                PadSettings.Persist = cx.Persist0;
                cx.StyleSet = false;
            }
            yield return Frames(4);
        }

        /// <summary>
        /// The end of a composition (an accent, an input method), whose empty key events InputField drops: GameField drops the same
        /// ones. The composition is staged through the input module's BaseInput; the events are handed to the box.
        /// </summary>
        private IEnumerator CompositionRow(InputField field, Func<int> entered, Action<string, bool> report)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            var module = EventSystem.current.currentInputModule;
            var input = module.gameObject.AddComponent<StagedInput>();
            module.inputOverride = input;
            var box = (GameField)field;
            Event Empty() => new Event { type = EventType.KeyDown };
            Event Return() => new Event { type = EventType.KeyDown, keyCode = KeyCode.Return };
            IEnumerator Compose()
            {
                field.SetTextWithoutNotify("");
                EventSystem.current.SetSelectedGameObject(field.gameObject);
                field.ActivateInputField();
                yield return Frames(3);
                input.Text = "x";
                box.TakeAll(new Event { type = EventType.KeyDown, character = 'b' });
                yield return Frames(2);
                input.Text = "";
            }
            yield return Compose();
            int e0 = entered();
            box.TakeAll(Empty(), Return(), Empty());
            bool dropped = entered() == e0 && field.isFocused;
            if (!field.isFocused) { field.ActivateInputField(); yield return Frames(3); }
            int e1 = entered();
            box.TakeAll(Return());
            bool next = entered() == e1 + 1;
            yield return Frames(3);
            yield return Compose();
            field.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null);
            yield return Frames(2);
            EventSystem.current.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
            yield return Frames(3);
            int e2 = entered();
            box.TakeAll(Return());
            bool clicked = entered() == e2 + 1;
            field.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null);
            field.SetTextWithoutNotify("");
            module.inputOverride = null;
            Destroy(input);
            yield return Frames(2);
            report($"6. a text box after a composition (staged; its events handed over): every empty key of the frame it ends in is dropped, a Return among them ({dropped}); the next Return submits ({next}); "
                + $"after one ended by a click elsewhere the first Return submits ({clicked})", dropped && next && clicked);
        }

        private sealed class StagedInput : BaseInput
        {
            public string Text = "";
            public override string compositionString => Text;
        }

        private static void Skip(ResCtx cx, string what) { cx.Skipped++; Debug.Log($"res check: SKIPPED {what}"); }

        /// <summary>What only EnterKey.cs may do: read Enter or "any key", make a text box or an input module that takes Alt+Enter.</summary>
        private static readonly (string what, Regex form)[] StrayForms =
        {
            ("Enter", new Regex(@"\bKeyCode\s*\.\s*(Return|KeypadEnter)\b|\b(enterKey|numpadEnterKey)\b|\bKey\s*\.\s*(Enter|NumpadEnter)\b")),
            ("any key", new Regex(@"\banyKey\s*\.\s*wasPressedThisFrame\b")),
            ("a plain InputField", new Regex(@"AddComponent\s*<\s*([\w.]+\.)?InputField\s*>|\bnew\s+([\w.]+\.)?InputField\b|typeof\s*\(\s*([\w.]+\.)?InputField\s*\)|:\s*([\w.]+\.)?InputField\b")),
            ("a plain input module", new Regex(@"AddComponent\s*<\s*([\w.]+\.)?InputSystemUIInputModule\s*>|\bnew\s+([\w.]+\.)?InputSystemUIInputModule\b|typeof\s*\(\s*([\w.]+\.)?InputSystemUIInputModule\s*\)|:\s*([\w.]+\.)?InputSystemUIInputModule\b")),
        };

        /// <summary>The lines that name one of those and take nothing by it: the file, what the line holds, and why it may.</summary>
        private static readonly (string file, string line, string why)[] StrayAllowed =
        {
            ("DuelController.Shop.cs", "var Enter = UnityEngine.InputSystem.Key.Enter;", "the shop check presses it"),
            ("DuelController.cs", "foreach (var key in new[] { UnityEngine.InputSystem.Key.RightArrow, UnityEngine.InputSystem.Key.Enter })", "the board chooser's launch proof presses it"),
            ("PadFocus.cs", "k.anyKey.wasPressedThisFrame && _engaged) Disengage();", "any key hides the pad's frame; it confirms nothing"),
        };

        private static string? StrayIn(string line)
        {
            string code = line.Split(new[] { "//" }, StringSplitOptions.None)[0];
            foreach (var (what, form) in StrayForms) if (form.IsMatch(code)) return what;
            return null;
        }

        /// <summary>
        /// No script but EnterKey.cs (and the checks, which press keys) does any of <see cref="StrayForms"/>. Needs the repository
        /// above the app (a check build under build/): without it the row is logged and counted as skipped, not as passed.
        /// </summary>
        private static void StrayEnterRow(ResCtx cx, Action<string, bool> report)
        {
            string? scripts = null;
            for (var dir = new DirectoryInfo(Application.dataPath); dir != null && scripts == null; dir = dir.Parent)
                if (Path.Combine(dir.FullName, "unity", "Assets", "Scripts") is var at && File.Exists(Path.Combine(at, "EnterKey.cs"))) scripts = at;
            if (scripts == null) { Skip(cx, "6. no stray Enter readers: no unity/Assets/Scripts above this app"); return; }
            // The forms it must see, and near ones it must not.
            var seen = new[] { "var x = Key.Enter;", "{ Key.A, Key.Enter }", "Down(Key.NumpadEnter)", "k[Key.Enter]", "k.enterKey.isPressed", "Input.GetKeyDown(KeyCode.Return)", "k.anyKey.wasPressedThisFrame",
                "go.AddComponent<InputField>()", "typeof(UnityEngine.UI.InputField)", "class Box : InputField", "AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>()", "class M : InputSystemUIInputModule" };
            var unseen = new[] { "ScreenKey.Enter => 1", "GetComponent<InputField>()", "AddComponent<GameField>()", "is InputSystemUIInputModule module", "k.anyKey.isPressed", "// Key.Enter" };
            var wrong = seen.Where(l => StrayIn(l) == null).Concat(unseen.Where(l => StrayIn(l) != null)).ToList();
            var files = Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories);
            var stray = new List<string>();
            var allowed = new HashSet<int>();
            int helper = 0;
            foreach (var file in files)
            {
                string name = Path.GetFileName(file);
                if (name.Contains("Check")) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!(StrayIn(lines[i]) is string what)) continue;
                    int ok = Array.FindIndex(StrayAllowed, a => a.file == name && lines[i].Contains(a.line));
                    if (name == "EnterKey.cs") helper++;
                    else if (ok >= 0) allowed.Add(ok);
                    else stray.Add($"{name}:{i + 1} ({what})");
                }
            }
            var gone = StrayAllowed.Where((_, i) => !allowed.Contains(i)).Select(a => a.file).ToList();
            report($"6. no script but EnterKey.cs reads Enter or \"any key\" by itself, or makes a plain text box or input module ({files.Length} files; {helper} lines in EnterKey.cs; allowed: "
                + $"{string.Join(", ", StrayAllowed.Select(a => $"{a.file} ({a.why})"))}; elsewhere {(stray.Count == 0 ? "none" : string.Join(", ", stray))}"
                + $"{(gone.Count > 0 ? $"; allowed but gone: {string.Join(", ", gone)}" : "")}{(wrong.Count > 0 ? $"; the scan misjudges: {string.Join(" | ", wrong)}" : "")})",
                stray.Count == 0 && gone.Count == 0 && wrong.Count == 0 && helper > 0 && files.Length > 200);
        }

        /// <summary>
        /// The real launch's part (`-launchkeys`): Settings open, F11 pressed on a test keyboard, then again, then the same with
        /// Option+Return on a Mac; each stop is the screen, the mode and what the Window row reads.
        /// </summary>
        private static IEnumerator LaunchKeys217(List<string> lines)
        {
            var dc = FindFirstObjectByType<DuelController>();
            var keys = InputSystem.AddDevice<Keyboard>("LaunchCheckKeys");
            if (dc._title.IsOpen) dc._title.Close(); // (a player has left it: the screen in front is Settings)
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
                float y0 = dc._settings.Rows.anchoredPosition.y;
                lines.Add($"{name}.start={Now()}");
                yield return Press(held);
                float y1 = dc._settings.Rows.anchoredPosition.y;
                lines.Add($"{name}.full={Now()}");
                yield return Press(held);
                lines.Add($"{name}.back={Now()}");
                lines.Add($"{name}.scroll={y0:0} {y1:0} {dc._settings.Rows.anchoredPosition.y:0}"); // (JAK-221)
            }
            // A mouse player's settings: the Highlight style (kept out of the saved one: a check run) and the list scrolled to Window.
            // (No controller: one that is only plugged in would hide the fault. This process's own devices.)
            foreach (var p in Gamepad.all.ToList()) InputSystem.DisableDevice(p);
            PadSettings.Style = PadStyle.Highlight;
            for (float until = Time.realtimeSinceStartup + 8f; PadFocus.DebugKeptKey == "" && Time.realtimeSinceStartup < until;) yield return null; // (it waits for the launch's end)
            lines.Add($"f11.frame={PadFocus.DebugKeptKey}");
            lines.Add($"f11.front={PadFocus.DebugScreenId}");
            dc._settings.DebugShowRow("Window");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Trip("f11", Key.F11);
            if (Application.platform == RuntimePlatform.OSXPlayer) yield return Trip("option", Key.LeftAlt, Key.Enter);
            WindowSize.DebugReadKeys = false;
            // A size as a drag leaves it (not asked for through WindowSize), and the switch in the first frames after it.
            IEnumerator Drag(string name, int w, int h)
            {
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                for (float until = Time.realtimeSinceStartup + 3f; Screen.width != w && Time.realtimeSinceStartup < until;) yield return null;
                yield return null;
                lines.Add($"{name}.start={Now()}");
                WindowSize.Toggle();
                yield return new WaitForSecondsRealtime(4f);
                lines.Add($"{name}.full={Now()}");
                WindowSize.Toggle();
                yield return new WaitForSecondsRealtime(4f);
                lines.Add($"{name}.back={Now()}");
                var kept = WindowSize.Remembered();
                lines.Add($"{name}.kept={kept.w / WindowSize.PixelsPerPoint():0}x{kept.h / WindowSize.PixelsPerPoint():0}");
            }
            int w0 = Screen.width, h0 = Screen.height;
            yield return Drag("drag", w0 * 11 / 10, h0 * 11 / 10);
            yield return Drag("small", w0 * 6 / 10, h0 * 6 / 10);
            dc._settings.Close();
            InputSystem.RemoveDevice(keys);
        }
    }
}
#endif
