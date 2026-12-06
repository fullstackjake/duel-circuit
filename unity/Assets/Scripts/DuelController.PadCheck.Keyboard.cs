#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s on-screen keyboard rows (JAK-76 stage C4a, docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.5), named K1 to K7 and
    /// run after the editor rows, before the window row 99, in the check's own Highlight style with its test gamepad. A Picker over
    /// the campaign screen (X opens the keyboard) and the deck editor's deck name (A opens it). `-padmutant nokeyboard` (the
    /// keyboard never opens) and `-padmutant nomodal` (Picker.AnyOpen ignores it) show the rows that must fail do.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator PadKeyboardRows(PadEditorKit k)
        {
            var report = k.Report;
            IEnumerator Frames(int n) => k.Frames(n);
            IEnumerator Until(Func<bool> done, int frames) { for (int i = 0; i < frames && !done(); i++) yield return null; }
            IEnumerator Press(GamepadButton b)
            {
                k.State(b == GamepadButton.LeftTrigger ? new GamepadState { leftTrigger = 1f } : b == GamepadButton.RightTrigger ? new GamepadState { rightTrigger = 1f } : new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(2);
            }
            Rect ScreenRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(null, c[0]), b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            string Short(string s) => s.Length > 90 ? s.Substring(0, 90) + "..." : s;
            // The frame (it starts on "a") to a key, by D-pad moves: along the row, then down or up (Shift is above the last column).
            IEnumerator Go(string name)
            {
                var kb = PadKeyboard.Current;
                if (kb == null) yield break;
                for (int guard = 0; guard < 30; guard++)
                {
                    string cur = PadFocus.CurrentKey;
                    if (cur == "k:" + name || !cur.StartsWith("k:")) yield break;
                    var (r, c) = PadKeyboard.CellOf(cur.Substring(2));
                    var (tr, tc) = PadKeyboard.CellOf(name);
                    if (tr == -1) { if (r >= 0 && r > 0) yield return Press(GamepadButton.DpadUp); else if (r == 0) { if (c < 9) yield return Press(GamepadButton.DpadRight); else yield return Press(GamepadButton.DpadUp); } continue; }
                    if (r == -1) { yield return Press(GamepadButton.DpadDown); continue; }
                    if (c < tc) yield return Press(GamepadButton.DpadRight);
                    else if (c > tc) yield return Press(GamepadButton.DpadLeft);
                    else if (r < tr) yield return Press(GamepadButton.DpadDown);
                    else yield return Press(GamepadButton.DpadUp);
                }
            }
            IEnumerator TypeKeys(string text)
            {
                foreach (var ch in text)
                {
                    yield return Go(ch == ' ' ? "space" : ch.ToString());
                    yield return Press(GamepadButton.South);
                }
            }
            var items = new List<PickerItem>();
            var words = new[] { "Aster Burn", "Bramble Gate", "Cinder Burn", "Dune Control", "Ember Rush", "Fable Stall", "Glint Toolbox", "Harbor Gate" };
            for (int i = 0; i < 40; i++) items.Add(new PickerItem { Id = "id" + i, Title = $"{words[i % words.Length]} {i + 1:000}", Second = "owner", Group = "All" });
            string picked = "";
            IEnumerator OpenPicker()
            {
                if (Picker.AnyOpen) Picker.Close();
                if (_editor.IsOpen) _editor.Close();
                if (!_campaignScreen.IsOpen) { _campaignScreen.Open(); yield return new WaitForSecondsRealtime(0.4f); }
                PadSettings.Style = PadStyle.Highlight;
                picked = "";
                Picker.Open(_campaignScreen.Root, new PickerSpec { Id = "check.keyboard", Title = "CHECK LIST", Items = items, PreviewPane = false, Noun = "rows" }, id => picked = id);
                yield return Frames(4);
                // (the first press brings the pad into the Picker)
                yield return Press(GamepadButton.DpadDown);
            }
            List<string> Rows() => Picker.DebugRows().Where(r => !r.StartsWith("#")).ToList();
            IEnumerator OpenByX()
            {
                yield return Press(GamepadButton.West);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                yield return Frames(2);
            }
            IEnumerator OnNameField()
            {
                for (int i = 0; i < 3 && !(PadFocus.Driving && PadFocus.Current != null); i++) { yield return Press(GamepadButton.DpadUp); yield return Until(() => PadFocus.Current != null, 10); }
                PadFocus.FocusOn((RectTransform)_editor.DebugNameField.transform);
                yield return Until(() => PadFocus.Current == (RectTransform)_editor.DebugNameField.transform, 15);
                yield return Frames(1);
            }
            var wasStyle = PadSettings.Style;
            var wasDisabled = PadKeyboard.DebugDisabled;
            var allRows = new List<string>();

            // ---- K1. X on a Picker's search opens the overlay: 1000 x 430, 40 keys of 88 x 72 and Shift, fully on screen at three window sizes ---
            {
                var notes = new List<string>();
                bool ok = true;
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    if (Screen.width != w || Screen.height != h) { Screen.SetResolution(w, h, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(1.2f); }
                    yield return OpenPicker();
                    if (allRows.Count == 0) allRows = Rows();
                    yield return OpenByX();
                    var kb = PadKeyboard.Current;
                    var panel = kb != null ? kb.DebugPanel : null;
                    bool open = kb != null && panel != null && PadFocus.DebugScreenId == "keyboard" && PadFocus.CurrentKey == "k:a";
                    var screen = new Rect(0, 0, Screen.width, Screen.height);
                    var pr = panel != null ? ScreenRect(panel) : default;
                    bool inside = panel != null && pr.xMin >= -0.5f && pr.yMin >= -0.5f && pr.xMax <= screen.xMax + 0.5f && pr.yMax <= screen.yMax + 0.5f;
                    bool shape = panel != null && Mathf.Abs(pr.width / pr.height - 1000f / 430f) < 0.01f;
                    float scale = panel != null && panel.rect.width > 0 ? pr.width / 1000f : 1;
                    int fits = 0, sized = 0, keys = kb != null ? kb.DebugKeys.Count : 0;
                    if (kb != null)
                        foreach (var key in kb.DebugKeys)
                        {
                            var t = key.rt.GetComponentInChildren<Text>();
                            var kr = ScreenRect(key.rt);
                            bool right = key.key == "k:shift" || Mathf.Abs(kr.width / scale - 88) < 0.6f && Mathf.Abs(kr.height / scale - 72) < 0.6f;
                            if (key.key == "k:shift") right = Mathf.Abs(kr.width / scale - 88) < 0.6f && Mathf.Abs(kr.height / scale - 72) < 0.6f;
                            if (right) sized++;
                            if (t != null && t.preferredWidth <= key.rt.rect.width - 4 && t.preferredHeight <= key.rt.rect.height) fits++;
                        }
                    notes.Add($"{w}x{h}: open {open}, panel {pr.width:0}x{pr.height:0} at ({pr.xMin:0},{pr.yMin:0}) inside {inside}, shape {shape}, {keys} keys, {sized} at 88x72, {fits} labels fit");
                    ok &= open && inside && shape && keys == 41 && sized == 41 && fits == 41;
                    if (PadKeyboard.Current != null) PadKeyboard.Current.Cancel();
                    yield return Frames(2);
                    if (Picker.AnyOpen) Picker.Close();
                    yield return Frames(2);
                }
                k.RestoreWindow();
                yield return new WaitForSecondsRealtime(0.6f);
                report($"K1. X on a Picker's search opens the on-screen keyboard (the frame on a): {string.Join("; ", notes)}", ok);
            }

            // ---- K2. b, u, r by D-pad and A leave only matching rows (as -pickercheck row 4); X backspace restores them --------------------
            {
                yield return OpenPicker();
                yield return OpenByX();
                yield return TypeKeys("bur");
                var hits = Rows();
                var want = items.Where(i => i.Title.IndexOf("bur", StringComparison.OrdinalIgnoreCase) >= 0).Select(i => i.Title).ToList();
                bool filtered = Picker.DebugQuery == "bur" && PadKeyboard.Current != null && PadKeyboard.Current.DebugText == "bur" && hits.Count > 0 && hits.Count < allRows.Count
                                && hits.All(r => r.IndexOf("bur", StringComparison.OrdinalIgnoreCase) >= 0) && hits.Count == want.Count;
                string preview = PadKeyboard.Current != null ? PadKeyboard.Current.DebugPreview : "";
                yield return Press(GamepadButton.West);
                yield return Press(GamepadButton.West);
                yield return Press(GamepadButton.West);
                var back = Rows();
                bool restored = Picker.DebugQuery == "" && back.SequenceEqual(allRows);
                report($"K2. typing b, u, r with the D-pad and A leaves {hits.Count} of {allRows.Count} rows, all matching (query \"{Picker.DebugQuery}\" now; preview \"{preview}\"), X three times restores all {back.Count} ({restored})", filtered && restored);
                PadKeyboard.Current?.Cancel();
                yield return Frames(2);
            }

            // ---- K3. B cancels (the text the field had comes back); Start commits it and the frame goes back --------------------------
            {
                // Picker: a search typed before (the keys), then the keyboard opens on it.
                Picker.View!.Type("ur");
                yield return Frames(2);
                yield return OpenByX();
                var kb = PadKeyboard.Current;
                string opened = kb != null ? kb.DebugOriginal : "?";
                yield return TypeKeys("b");
                bool typed = Picker.DebugQuery == "urb";
                yield return Press(GamepadButton.East);
                bool cancelled = !PadKeyboard.IsOpen && Picker.DebugQuery == "ur" && Picker.AnyOpen && PadFocus.DebugScreenId == "picker";
                yield return OpenByX();
                yield return TypeKeys("n");
                yield return Press(GamepadButton.Start);
                yield return Frames(2);
                bool committed = !PadKeyboard.IsOpen && Picker.DebugQuery == "urn" && Picker.AnyOpen && PadFocus.DebugScreenId == "picker";
                report($"K3. B cancels (had \"{opened}\", typed -> \"urb\" {typed}, after B \"{Picker.DebugQuery}\", picker still open {cancelled}); Start commits (\"urn\" {committed}, screen {PadFocus.DebugScreenId})", typed && cancelled && committed && opened == "ur");
                Picker.Close();
                yield return Frames(3);
            }

            // ---- K4. LB / RB move the caret and a key lands there; Shift gives a capital; Y a space; X deletes before the caret -------------
            {
                yield return OpenPicker();
                yield return OpenByX();
                if (!PadKeyboard.IsOpen) report("K4. the keyboard did not open", false);
                else
                {
                yield return TypeKeys("br");
                yield return Press(GamepadButton.LeftShoulder);
                bool left = PadKeyboard.Current!.DebugCaret == 1;
                yield return TypeKeys("u");
                string mid = PadKeyboard.Current!.DebugText;
                yield return Press(GamepadButton.RightShoulder);
                yield return Press(GamepadButton.RightShoulder); // (at the end: stays)
                bool right = PadKeyboard.Current!.DebugCaret == 3;
                yield return Press(GamepadButton.North);
                string spaced = PadKeyboard.Current!.DebugText;
                yield return Go("shift");
                yield return Press(GamepadButton.South);
                bool shiftOn = PadKeyboard.Current!.DebugShift;
                string keyLabel = PadKeyboard.DebugLabelOf(PadKeyboard.Current!.DebugKey("a")!);
                yield return Go("a");
                yield return Press(GamepadButton.South);
                string shifted = PadKeyboard.Current!.DebugText;
                bool shiftOff = !PadKeyboard.Current!.DebugShift;
                yield return Press(GamepadButton.LeftShoulder);
                yield return Press(GamepadButton.West); // backspace before the caret: deletes the capital
                string deleted = PadKeyboard.Current!.DebugText; // (the caret was between the space and the capital: the space goes)
                report($"K4. LB moved the caret to 1 ({left}) and u landed there (\"{mid}\"); RB back to the end ({right}); Y typed a space (\"{spaced}\"); Shift on ({shiftOn}, key shows \"{keyLabel}\") then a gave \"{shifted}\" and Shift is off ({shiftOff}); LB then X deleted before the caret (\"{deleted}\")",
                    left && mid == "bur" && right && spaced == "bur " && shiftOn && keyLabel == "A" && shifted == "bur A" && shiftOff && deleted == "burA");
                }
                PadKeyboard.Current?.Cancel();
                yield return Frames(2);
                Picker.Close();
                yield return Frames(3);
            }

            // ---- K5. Modal: while it is open nothing underneath acts (Back, Page, North, Pause, View, the reader), over a Picker and over the editor ---
            {
                yield return OpenPicker();
                bool pickerStillNorth = false;
                int acts0 = _padActs;
                yield return OpenByX();
                foreach (var b in new[] { GamepadButton.RightShoulder, GamepadButton.LeftShoulder, GamepadButton.Select, GamepadButton.RightStick,
                                          GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.DpadDown, GamepadButton.DpadDown })
                    yield return Press(b);
                yield return Press(GamepadButton.North); // Y types a space into the search: not the Picker's second action
                pickerStillNorth = Picker.DebugQuery == " " && picked == "";
                bool pickerStill = PadKeyboard.IsOpen && Picker.AnyOpen && Picker.DebugSpecId == "check.keyboard" && picked == "" && pickerStillNorth;
                bool actsPicker = _padActs == acts0;
                yield return Press(GamepadButton.Start); // Start is the keyboard's Done, not the pause menu
                yield return Frames(2);
                bool closedByStart = !PadKeyboard.IsOpen && _padActs == acts0 && Picker.DebugSpecId == "check.keyboard";
                if (Picker.AnyOpen) Picker.Close();
                yield return Frames(3);

                // Over the deck editor: the keyboard on its deck name.
                _campaignScreen.Close();
                PadSettings.Style = PadStyle.Highlight;
                if (_menu.IsOpen) _menu.Close();
                _editor.Open(_pickDeck[0]);
                yield return Frames(4);
                yield return OnNameField();
                var nameField = _editor.DebugNameField;
                int main0 = _editor.CardCount(DeckSection.Main), acts1 = _padActs;
                yield return Press(GamepadButton.South);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                bool openOver = PadKeyboard.IsOpen && _editor.IsOpen;
                foreach (var b in new[] { GamepadButton.RightShoulder, GamepadButton.LeftShoulder, GamepadButton.North, GamepadButton.Select, GamepadButton.RightStick, GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.DpadUp })
                    yield return Press(b);
                bool editorStill = PadKeyboard.IsOpen && _editor.IsOpen && _editor.CardCount(DeckSection.Main) == main0 && _padActs == acts1 && Picker.DebugSpecId == "";
                yield return Press(GamepadButton.East); // B: the keyboard only
                yield return Frames(3);
                bool backOnlyKeyboard = !PadKeyboard.IsOpen && _editor.IsOpen && _padActs == acts1;
                report($"K5. over a Picker: LB, RB, Y, View, R3, LT, RT and the D-pad moved nothing under it (Picker open {pickerStill}, cursor kept, {_padActs - acts0} screen handlers ran {actsPicker}); over the editor's deck name: the same ({editorStill}, cards {main0}); B closed only the keyboard ({backOnlyKeyboard})",
                    openOver && pickerStill && actsPicker && closedByStart && editorStill && backOnlyKeyboard);
            }

            // ---- K6. The deck editor: A on the deck name opens it, Done changes the name, the frame is back on the field by its key -----------
            {
                if (!_editor.IsOpen) { PadSettings.Style = PadStyle.Highlight; _editor.Open(_pickDeck[0]); yield return Frames(4); }
                var nameField = _editor.DebugNameField;
                string nameBefore = nameField.text;
                yield return OnNameField();
                string keyBefore = PadFocus.CurrentKey;
                yield return Press(GamepadButton.South);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                bool opened = PadKeyboard.IsOpen && PadKeyboard.Current?.DebugOriginal == nameBefore;
                yield return TypeKeys("z");
                string during = nameField.text;
                yield return Press(GamepadButton.Start);
                yield return Frames(3);
                bool back = !PadKeyboard.IsOpen && PadFocus.Driving && PadFocus.CurrentKey == keyBefore && PadFocus.Current == (RectTransform)nameField.transform;
                bool named = nameField.text == nameBefore + "z" && during == nameField.text;
                report($"K6. [screen {PadFocus.DebugScreenId}] deck editor: A on the deck name opened it ({opened}; was \"{nameBefore}\"), z typed, Start left \"{nameField.text}\" ({named}) and the frame is back on the field by its key \"{PadFocus.CurrentKey}\" ({back})", opened && named && back && keyBefore.Contains("deck name"));
                // Cancel on the deck name puts the old one back.
                yield return Press(GamepadButton.South);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                yield return TypeKeys("q");
                yield return Press(GamepadButton.East);
                yield return Frames(2);
                report($"K6b. B on the deck name's keyboard restores \"{nameField.text}\" (was \"{nameBefore}z\")", nameField.text == nameBefore + "z" && !PadKeyboard.IsOpen);
                _editor.Close();
                yield return Frames(3);
            }

            // ---- K7. Cursor style unchanged: X in a Picker types nothing, no keyboard, the Picker's hint has no "X  type"; a field is not hijacked --
            {
                yield return OpenPicker();
                yield return Frames(2);
                string hlFooter = Picker.DebugFooter;
                PadSettings.Style = PadStyle.Cursor;
                yield return Frames(2);
                yield return Press(GamepadButton.West);
                bool noKeyboard = !PadKeyboard.IsOpen && PadKeyboard.OpenText("x", () => "", _ => { }, 5) == false;
                string footer = Picker.DebugFooter;
                Picker.View!.Type("b");
                bool still = Picker.DebugQuery == "b" && Picker.AnyOpen;
                Picker.Close();
                yield return Frames(3);
                var field = _editor.DebugNameField;
                bool fieldNo = !PadKeyboard.OpenField(field);
                report($"K7. Cursor style: X in a Picker opens no keyboard ({noKeyboard}), hint \"{Short(footer)}\" has no \"X  type\" ({!footer.Contains("X  type")}; the Highlight style's has it: {hlFooter.Contains("X  type")}), typing still filters ({still}), a field is refused the keyboard ({fieldNo})", noKeyboard && hlFooter.Contains("X  type") && !footer.Contains("X  type") && still && fieldNo);
                PadSettings.Style = wasStyle;
            }

            // ---- K8. Shots at 1280x800: the keyboard over a Picker and over the deck editor (pad-keyboard-*.png) ------------------------------
            {
                if (Screen.width != 1280 || Screen.height != 800) { Screen.SetResolution(1280, 800, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(1.2f); }
                var shots = new List<string>();
                IEnumerator Shot(string name)
                {
                    yield return new WaitForEndOfFrame();
                    var path = System.IO.Path.Combine(k.Folder, $"pad-keyboard-{name}-{Screen.width}x{Screen.height}.png");
                    ScreenCapture.CaptureScreenshot(path);
                    shots.Add(path);
                    yield return null;
                    yield return null;
                }
                yield return OpenPicker();
                yield return OpenByX();
                yield return TypeKeys("bur");
                yield return Go("m");
                bool a = PadKeyboard.IsOpen;
                yield return Shot("picker");
                PadKeyboard.Current?.Cancel();
                yield return Frames(2);
                Picker.Close();
                yield return Frames(3);
                _campaignScreen.Close();
                PadSettings.Style = PadStyle.Highlight;
                _editor.Open(_pickDeck[0]);
                yield return Frames(4);
                yield return OnNameField();
                yield return Press(GamepadButton.South);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                yield return Press(GamepadButton.LeftShoulder);
                yield return Go("shift");
                yield return Press(GamepadButton.South);
                yield return Go("n");
                bool b = PadKeyboard.IsOpen;
                yield return Shot("editor");
                PadKeyboard.Current?.Cancel();
                yield return Frames(2);
                _editor.Close();
                yield return Frames(3);
                k.RestoreWindow();
                yield return new WaitForSecondsRealtime(0.6f);
                report($"K8. shots at 1280x800 of the keyboard over a Picker ({a}) and over the deck editor ({b}): {string.Join(", ", shots)}", a && b && shots.Count == 2);
            }

            if (_campaignScreen.IsOpen) _campaignScreen.Close();
            PadKeyboard.DebugDisabled = wasDisabled;
            yield return Frames(3);
        }
    }
}
#endif
