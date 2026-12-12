#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s deck editor rows (JAK-76 stage C3, docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.7 (2), E.9): rows 74 to
    /// 98, run after row 20 and before the window row 99, in the Highlight style with the check's test gamepad, mouse and
    /// keyboard. Free play and the campaign's editor; no card pictures (the run's empty art folder); the window goes back on
    /// every way out. `-padrows editor` runs only row 17 and these (with 99); `-padmutant &lt;name&gt;` switches one of the
    /// editor's pad behaviours off (DeckEditor.DebugMutant), to show the rows that must fail do.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>What the editor rows need from -padcheck's run (its test devices and helpers).</summary>
        private sealed class PadEditorKit
        {
            public Action<string, bool> Report = null!;
            public Func<int, IEnumerator> Frames = null!;
            public Action<GamepadState> State = null!;
            /// <summary>The test mouse to a point (screen pixels) with its left and right buttons.</summary>
            public Action<Vector2, bool, bool> Mouse = null!;
            public Func<float> FrameError = null!;
            public Func<Vector2, Vector2, Vector2> ExpectSnap = null!;
            public Action RestoreWindow = null!;
            public Gamepad Pad = null!;
            public Keyboard Keys = null!;
            public Vector2 Park;
            public string Folder = "";
            // C4c (spec E.10.7): what the parts' rows need too.
            /// <summary>The frame up (the press that brings it back only does that), as row 41's tour engages it.</summary>
            public Func<IEnumerator> Engage = null!;
            /// <summary>One d-pad press (held 3 frames, then 2 more frames).</summary>
            public Func<GamepadButton, IEnumerator> Move = null!;
            /// <summary>A screenshot: pad-&lt;part&gt;-&lt;name&gt;-&lt;w&gt;x&lt;h&gt;.png in the run's folder.</summary>
            public Func<string, IEnumerator> Shot = null!;
            /// <summary>Frames until the test holds, at most that many.</summary>
            public Func<Func<bool>, int, IEnumerator> Until = null!;
            /// <summary>
            /// Row 41's reachability tour (DuelController.PadCheck.Tour) on a screen: every click target reached by the frame (a
            /// list's by its highlight); its line and verdict land in <see cref="TourLine"/> and <see cref="TourOk"/>.
            /// </summary>
            public Func<string, RectTransform, bool, Func<RectTransform, string?>, IEnumerator> Tour = null!;
            /// <summary>The part whose rows run now ("core", "scenes", "campaign", "album"): its screenshots' names.</summary>
            public string Part = "";
            public string TourLine = "";
            public bool TourOk;
        }

        /// <summary>`-padrows editor`: only the editor rows (17, 74 to 98) and the window row (a mutant's quick run).</summary>
        private static bool PadEditorOnly
        {
            get
            {
                return PadRowsArg == "editor"; // (the one -padrows argument C4c's parts read too)
            }
        }

        /// <summary>`-padmutant &lt;name&gt;` (only with -padcheck): the one editor pad behaviour switched off for this run, or "".</summary>
        private static string PadMutantArg
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-padmutant");
                return at >= 0 && at + 1 < args.Length && Array.IndexOf(args, "-padcheck") >= 0 ? args[at + 1] : "";
            }
        }

        private IEnumerator PadEditorRows(PadEditorKit k)
        {
            var report = k.Report;
            var mutant = PadMutantArg;
            DeckEditor.DebugMutant = mutant;
            PadFocus.DebugNoTypingKeep = mutant == "keepframe";
            PadFocus.DebugStickBoth = mutant == "stickboth";
            PadKeyboard.DebugDisabled = mutant == "nokeyboard";
            PadKeyboard.DebugNoModal = mutant == "nomodal";
            if (mutant.Length > 0) Debug.Log($"pad check: MUTANT \"{mutant}\" (one editor pad behaviour off for this run)");
            var shots = new List<string>();
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                var path = Path.Combine(k.Folder, $"pad-editor-{name}-{Screen.width}x{Screen.height}.png");
                ScreenCapture.CaptureScreenshot(path);
                shots.Add(path);
                yield return null;
                yield return null;
            }
            IEnumerator Until(Func<bool> done, int frames) { for (int i = 0; i < frames && !done(); i++) yield return null; }
            IEnumerator Press(GamepadButton b)
            {
                // (The triggers are axes: pulled all the way.)
                k.State(b == GamepadButton.LeftTrigger ? new GamepadState { leftTrigger = 1f } : b == GamepadButton.RightTrigger ? new GamepadState { rightTrigger = 1f } : new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(2);
            }
            IEnumerator Engage()
            {
                if (PadFocus.Driving && PadFocus.Current != null) yield break;
                yield return Press(GamepadButton.DpadUp); // (the press that brings the frame back only does that)
                yield return Until(() => PadFocus.Current != null, 10);
            }
            IEnumerator FrameOn(RectTransform? rt)
            {
                yield return Engage();
                if (rt == null) yield break;
                PadFocus.FocusOn(rt);
                yield return Until(() => PadFocus.Current == rt, 15);
                yield return k.Frames(1);
            }
            IEnumerator KeyPress(params Key[] held)
            {
                InputSystem.QueueStateEvent(k.Keys, new KeyboardState(held));
                yield return k.Frames(2);
                InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                yield return k.Frames(2);
            }
            Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            Rect ScreenRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(null, c[0]), b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            string FKey() => PadFocus.DebugCurrentKey;
            string LabelOf(RectTransform? rt) => rt != null && rt.GetComponentInChildren<Text>() is Text t ? t.text : "";
            // A bar item by its pad key (t:save, t:files…; JAK-87 stage 1), or null.
            RectTransform? TopKey(string key) => _editor.DebugPadPart("top").FirstOrDefault(i => i.key == key).rt;
            // A rect in the editor's 1920x1080 layout units, y down from its top (as DeckEditor.DebugBar's).
            Rect? LayRect(RectTransform? rt)
            {
                var root = _editor.PadRoot;
                if (rt == null || root == null) return null;
                var r = root.rect;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(a.x - r.xMin, r.yMax - b.y, b.x - r.xMin, r.yMax - a.y);
            }
            int Count(DeckSection s) => _editor.CardCount(s);
            string Status() => _editor.DebugStatusLine;
            string Short(string s) => s.Length > 80 ? s.Substring(0, 80) + "..." : s;

            // Cards by name (base cards), and fixed sets for the full sections.
            var all = _cardPack!.All;
            CardInfo Card(uint code) => _cardPack!.Get(code)!;
            var celtic = Card(PbCeltic);
            var blue = Card(PbBlueEyes);
            var mains = all.Where(c => c.Alias == 0 && DeckRules.HomeSection(c) == DeckSection.Main && c.Code != PbCeltic && c.Code != PbBlueEyes && (c.Type & 0x1) != 0 && c.Name.Length < 30)
                .GroupBy(c => c.Name).Select(g => g.First()).Take(22).ToList();
            var extras = all.Where(c => c.Alias == 0 && DeckRules.HomeSection(c) == DeckSection.Extra && c.Name.Length < 30)
                .GroupBy(c => c.Name).Select(g => g.First()).Take(6).ToList();
            var third = mains[0];
            IEnumerable<uint> Times(IEnumerable<CardInfo> cards, int n) => cards.SelectMany(c => Enumerable.Repeat(c.Code, n));

            // The result view of a card (searched by its name, the Name switch), or null.
            RectTransform? Result(CardInfo card)
            {
                _editor.DebugSearch(card.Name, CardSearch.SearchMode.NameOnly);
                int slot = _editor.DebugPageNames().IndexOf(card.Name);
                return slot >= 0 ? _editor.DebugPadView(_editor.DebugPadResultKey(slot)) : null;
            }
            RectTransform? DeckView(DeckSection s, int index) => _editor.DebugPadView(_editor.DebugPadDeckKey(s, index));
            string RKey(CardInfo c) => "r:" + c.Code;
            string DKey(DeckSection s, CardInfo c, int copy) => $"d{(int)s}:{c.Code}:{copy}";

            IEnumerator OpenEditor(string? deck = null)
            {
                if (Picker.AnyOpen) Picker.Close();
                if (_editor.IsOpen) _editor.Close();
                if (_menu.IsOpen) _menu.Close();
                yield return k.Frames(2);
                PadSettings.Style = PadStyle.Highlight;
                _editor.Open(deck);
                yield return k.Frames(3);
                yield return Engage();
            }
            void SetDeck(IEnumerable<uint> main, IEnumerable<uint>? side = null) => _editor.DebugSetDeck(main, side ?? Array.Empty<uint>());
            IEnumerator Settle() { yield return k.Frames(3); yield return Until(() => PadFocus.Current != null, 10); }
            // The Deck menu by pad: Start, the cursor down to a row, A.
            IEnumerator MenuRow(string title)
            {
                yield return Engage();
                yield return Press(GamepadButton.Start);
                yield return Until(() => Picker.AnyOpen && Picker.DebugSpecId == "editor.deck", 10);
                for (int i = 0; i < 10 && Picker.DebugCursor != title; i++) yield return Press(GamepadButton.DpadDown);
                yield return Press(GamepadButton.South);
                yield return Until(() => !Picker.AnyOpen, 10);
                yield return k.Frames(4);
                yield return Until(() => PadFocus.Current != null, 30);
            }

            PadSettings.Style = PadStyle.Highlight;
            PadFocus.DebugReset();
            if (_menu.IsOpen) _menu.Close();
            if (_campaign.Profile == null)
            {
                _campaign.Start(CampaignState.Starters[0]);
                foreach (var sc in _story.Scenes) Story.MarkSeen(_campaign.Profile!, sc);
                _campaign.Save();
            }
            var profile = _campaign.Profile!;
            try
            {
            // ---- 74. The editor is a Highlight screen (from the menu, the campaign, the duel screen's Deck Editor button, and reopened) ---
            // (The Highlight line starts "A  add  ·  X  add to Side" on a result; the Cursor style's starts "A  look".)
            {
                var notes = new List<string>();
                bool ok = true;
                var editorButton = Resources.FindObjectsOfTypeAll<Button>().FirstOrDefault(b => b.transform.IsChildOf(_view.transform) && b.GetComponentInChildren<Text>()?.text == "Deck Editor");
                foreach (var from in new[] { "the main menu", "the campaign", "the duel screen's Deck Editor button", "reopened at once, no reset" })
                {
                    if (from == "reopened at once, no reset")
                    {
                        // The frame elsewhere first (the top bar's Save: not a card, so nothing follows the editor's focus back), then
                        // closed and opened again in the same frame.
                        yield return FrameOn(_editor.DebugPadPart("top").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "Save"));
                        _editor.Close();
                        _editor.Open(_pickDeck[0]);
                    }
                    else
                    {
                        if (_editor.IsOpen) _editor.Close();
                        PadFocus.DebugReset();
                        yield return k.Frames(2);
                        if (from == "the main menu") { _menu.Open(); yield return k.Frames(2); _menu.Close(); _editorFromMenu = true; _editor.Open(_pickDeck[0]); }
                        else if (from == "the campaign") { _editorFromCampaign = true; OpenCampaignEditor(profile.Deck); }
                        else editorButton?.onClick.Invoke(); // (the duel screen's own entry: BoardView's DecksClicked, refused in a campaign duel)
                    }
                    yield return k.Frames(3);
                    yield return Engage();
                    yield return k.Frames(3);
                    var legend = ControllerSupport.DebugLegend;
                    string start = _editor.DebugPadResultKey(0);
                    bool here = _editor.IsOpen && PadFocus.DebugScreenId == "editor" && PadFocus.DebugScreenKind == PadKind.FrameMarker && PadFocus.DebugFrameRect != null
                                && FKey() == start && legend.StartsWith("A  add  ·  X  add to Side") && _editor.DebugRing == null && PadFocus.DebugMarkerCenter != null;
                    notes.Add($"{from}{(from.StartsWith("the duel") ? $" (found {editorButton != null})" : "")}: screen \"{PadFocus.DebugScreenId}\" {PadFocus.DebugScreenKind}, frame {(PadFocus.DebugFrameRect != null ? "up" : "none")} on {FKey()} (start {start}), ring {(_editor.DebugRing == null ? "hidden" : "drawn")}, hints \"{Short(legend)}\"");
                    ok &= here && (!from.StartsWith("the duel") || editorButton != null);
                    _editorFromMenu = _editorFromCampaign = false;
                }
                report($"74. the deck editor is a Highlight screen with the frame and the marker, starting on its focused card, the Highlight hints, no white ring: {string.Join("; ", notes)}", ok);
            }

            yield return OpenEditor();
            // ---- 75. A in Results adds (KeyAdd) -------------------------------------------------------------------------------
            {
                SetDeck(Array.Empty<uint>());
                var view = Result(celtic);
                bool found = view != null; // (the add draws the grids again: this view goes)
                yield return FrameOn(view);
                int main = Count(DeckSection.Main), undo = _editor.DebugUndoCount;
                var status0 = Status();
                yield return Press(GamepadButton.South);
                yield return Settle();
                // (Stage 2, 4.9: said once: the add is the change message "+ {name} ({k} of {limit})"; the status line isn't written.)
                var added = _editor.DebugPill?.text;
                int limit = _editor.DebugList.Allowed(celtic.Code, _cardPack!);
                report($"75. A on a result adds it: Main {main} -> {Count(DeckSection.Main)}, undo steps {undo} -> {_editor.DebugUndoCount}, the message \"{added}\", the status line \"{status0}\" -> \"{Status()}\"; the frame stays on {FKey()}",
                    found && Count(DeckSection.Main) == main + 1 && _editor.DebugUndoCount == undo + 1 && added == $"+ {celtic.Name} (1 of {Math.Min(3, limit)})"
                    && (Status() == status0 || Status() == "") && !Status().StartsWith("Added") && FKey() == RKey(celtic));
            }

            // ---- 76. X in Results adds to the Side; Y favourites (and back) -----------------------------------------------------
            {
                var view = _editor.DebugPadView(RKey(celtic));
                yield return FrameOn(view);
                int side = Count(DeckSection.Side), main = Count(DeckSection.Main);
                yield return Press(GamepadButton.West);
                yield return Settle();
                report($"76a. X on a result adds it to the Side: Side {side} -> {Count(DeckSection.Side)}, Main {main} -> {Count(DeckSection.Main)}, \"{Status()}\"",
                    Count(DeckSection.Side) == side + 1 && Count(DeckSection.Main) == main && FKey() == RKey(celtic));
                bool fav0 = _editor.DebugSelectedFavorite;
                yield return Press(GamepadButton.North);
                yield return Settle();
                bool fav1 = _editor.DebugSelectedFavorite;
                yield return Press(GamepadButton.North);
                yield return Settle();
                bool fav2 = _editor.DebugSelectedFavorite;
                report($"76b. Y on a result marks it a favourite and again unmarks it ({fav0} -> {fav1} -> {fav2}), the card on the left the framed one ({_editor.DebugFocus.panel})",
                    fav1 != fav0 && fav2 == fav0 && _editor.DebugFocus.panel == celtic.Name);
            }

            // ---- 77. A in the Deck takes that copy out (KeyRemove) ---------------------------------------------------------------
            {
                SetDeck(new[] { PbCeltic, PbBlueEyes, PbCeltic });
                yield return Settle();
                var view = DeckView(DeckSection.Main, 1);
                bool found = view != null;
                yield return FrameOn(view);
                int main = Count(DeckSection.Main);
                var status0 = Status();
                yield return Press(GamepadButton.South);
                yield return Settle();
                // (Stage 2, 4.9: "− {name}" in the change message; the status line isn't written.)
                var taken = _editor.DebugPill?.text;
                report($"77. A on a deck copy takes it out: Main {main} -> {Count(DeckSection.Main)} (Blue-Eyes gone: {_editor.DebugDeckCard(DeckSection.Main, 1)}), the message \"{taken}\", the status line \"{status0}\" -> \"{Status()}\"",
                    found && Count(DeckSection.Main) == main - 1 && taken == $"− {blue.Name}" && (Status() == status0 || Status() == "") && !Status().StartsWith("Took out") && _editor.DebugDeckCard(DeckSection.Main, 1) == celtic.Name);
            }

            // ---- 77b. A on the left panel's "Remove one" twice: two copies out, the frame stays on the button (it doesn't follow the
            // editor's focus when that moves off a removed copy) ----
            {
                SetDeck(new[] { PbCeltic, PbCeltic });
                yield return Settle();
                yield return FrameOn(DeckView(DeckSection.Main, 0)); // (the editor's focus on a copy: its removal moves that focus)
                var removeOne = _editor.DebugPadPart("panel").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "Remove one");
                yield return FrameOn(removeOne);
                string was = FKey();
                yield return Press(GamepadButton.South);
                yield return Settle();
                string after1 = FKey();
                yield return Press(GamepadButton.South);
                yield return Settle();
                yield return k.Frames(2);
                string after2 = FKey();
                report($"77b. A twice on \"Remove one\" with two copies: Main {Count(DeckSection.Main)}; the frame stays on the button ({was} -> {after1} -> {after2})",
                    removeOne != null && Count(DeckSection.Main) == 0 && after1 == was && after2 == was);
            }

            // ---- 78. X moves a deck copy Main -> Side and back; the frame goes with it -------------------------------------------
            {
                SetDeck(new[] { PbCeltic, PbCeltic });
                yield return Settle();
                yield return FrameOn(DeckView(DeckSection.Main, 0));
                yield return Press(GamepadButton.West);
                yield return Settle();
                string toSide = FKey();
                int side1 = Count(DeckSection.Side), main1 = Count(DeckSection.Main);
                yield return Press(GamepadButton.West);
                yield return Settle();
                string back = FKey();
                report($"78. X moves a copy Main -> Side (Main {main1}, Side {side1}, frame on {toSide}) and back (Main {Count(DeckSection.Main)}, Side {Count(DeckSection.Side)}, frame on {back})",
                    side1 == 1 && main1 == 1 && toSide == DKey(DeckSection.Side, celtic, 0) && Count(DeckSection.Main) == 2 && Count(DeckSection.Side) == 0 && back == DKey(DeckSection.Main, celtic, 1));
            }

            // ---- 79. The Deck menu (Start): its rows; Undo and Redo after pad changes ---------------------------------------------
            {
                SetDeck(Array.Empty<uint>());
                yield return FrameOn(Result(celtic));
                // An empty deck with no history: every row but Save and Save as can't act; the cursor starts on Save, never a disabled row.
                yield return Press(GamepadButton.Start);
                yield return Until(() => Picker.AnyOpen, 10);
                string emptyCursor = Picker.DebugCursor;
                if (Picker.AnyOpen) Picker.Close();
                yield return k.Frames(3);
                yield return Engage();
                yield return Press(GamepadButton.South);
                yield return Press(GamepadButton.South);
                yield return Settle();
                int after = Count(DeckSection.Main);
                yield return Press(GamepadButton.Start);
                yield return Until(() => Picker.AnyOpen, 10);
                var rows = Picker.DebugRows();
                string spec = Picker.DebugSpecId, preview = Picker.DebugPreview;
                yield return Shot("deck-menu");
                bool rowsOk = spec == "editor.deck" && new[] { "Undo", "Redo", "Sort", "Clear deck", "Test hand", "Save", "Save as…" }.All(t => rows.Any(r => r.StartsWith(t + " ·")))
                              && rows.Any(r => r.StartsWith("Redo ·") && r.EndsWith("Nothing to redo.")) && preview.Length == 0;
                if (Picker.AnyOpen) Picker.Close();
                yield return k.Frames(3);
                yield return MenuRow("Undo");
                int undone = Count(DeckSection.Main);
                yield return MenuRow("Redo");
                int redone = Count(DeckSection.Main);
                report($"79. Start opens the Deck menu ({spec}, no preview: {preview.Length == 0}; on an empty deck the cursor starts on \"{emptyCursor}\"; rows {string.Join(" / ", rows.Select(r => r.Split('·')[0].Trim()))}; Redo disabled with its reason); after two pad adds (Main {after}) Undo gives {undone} and Redo {redone}",
                    rowsOk && emptyCursor == "Save" && after == 2 && undone == 1 && redone == 2);
            }

            // ---- 79b. A Picker over the editor keeps its own words on the strip, in both styles (the editor never writes over them) ----
            {
                var notes = new List<string>();
                bool ok = true;
                foreach (var style in new[] { PadStyle.Highlight, PadStyle.Cursor })
                {
                    PadSettings.Style = style;
                    yield return k.Frames(2);
                    var box = _editor.DebugPadPart("panel").Select(i => i.rt).FirstOrDefault(rt => rt.name == "OpponentBox" || (rt.parent != null && rt.parent.name == "OpponentBox"));
                    if (style == PadStyle.Cursor) { _controller.DebugMoveTo(new Vector2(Screen.width / 2f, Screen.height / 2f)); yield return k.Frames(2); }
                    string? set = null;
                    if (box != null)
                    {
                        ExecuteEvents.Execute(box.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                        set = ControllerSupport.Legend; // what Picker.Open set
                    }
                    yield return k.Frames(6);
                    string now = ControllerSupport.Legend ?? "(none)", strip = ControllerSupport.DebugLegend;
                    bool good = Picker.AnyOpen && set != null && ReferenceEquals(ControllerSupport.Legend, set) && strip == set;
                    notes.Add($"{style}: Picker.Open set \"{Short(set ?? "-")}\", after 6 frames \"{Short(now)}\", the strip \"{Short(strip)}\"");
                    ok &= good;
                    if (Picker.AnyOpen) Picker.Close();
                    yield return k.Frames(3);
                }
                PadSettings.Style = PadStyle.Highlight;
                yield return k.Frames(2);
                yield return Engage();
                report($"79b. a Picker over the editor keeps its words on the strip: {string.Join("; ", notes)}", ok);
            }

            // ---- 80. Limits: a card at its copy limit is refused with the keyboard's words; a ban list's limit says the same as the keys ----
            {
                SetDeck(new[] { PbCeltic, PbCeltic, PbCeltic });
                yield return FrameOn(Result(celtic));
                yield return Press(GamepadButton.South);
                yield return Settle();
                string byPad = Status();
                var pill = _editor.DebugPill;
                int main = Count(DeckSection.Main);
                yield return KeyPress(Key.Enter);
                string byKeys = Status();
                report($"80a. a card at 3 copies is refused by pad with the keys' words (pad \"{byPad}\", keys \"{byKeys}\", the message \"{pill?.text}\"), Main stays {main}",
                    byPad == byKeys && byPad.StartsWith($"You already have 3 copies of {celtic.Name}") && pill?.text == "You already have 3." && main == 3 && Count(DeckSection.Main) == 3);
                // A card the ban list limits to 1: the editor adds a second copy and says the list allows 1 (not a refusal, as with the keys).
                CardInfo? limited = null;
                string? list = null;
                foreach (var b in _editor.DebugBanlists.Reverse())
                {
                    if (!b.Name.Contains("TCG")) continue;
                    limited = all.FirstOrDefault(c => c.Alias == 0 && DeckRules.HomeSection(c) == DeckSection.Main && b.Allowed(c.Code, _cardPack) == 1);
                    if (limited != null) { list = _editor.DebugBanlist(x => x.Name == b.Name); break; }
                }
                // (Stage 2, 4.9: the add writes no status line; the message counts against the list, over its limit "(2, 1 allowed)" (decided 2026-12-11), and the Legal chip
                // and the problems block say what is wrong.)
                string pad2 = "", key2 = "", chip2 = "", problems2 = "", padWords = "", keyWords = "";
                // (The drawn message may cut the name with "…"; the tail stays whole. The whole words are DebugPillWords.)
                bool DrawnOf(string drawn, string words, string name, string tail) => drawn.StartsWith("+ ") && drawn.EndsWith(tail)
                    && drawn.Length > 2 + tail.Length && (drawn == words || (drawn.Contains("…") && name.StartsWith(drawn.Substring(2, drawn.Length - 2 - tail.Length).TrimEnd('…').TrimEnd())));
                if (limited != null)
                {
                    SetDeck(new[] { limited.Code });
                    yield return FrameOn(Result(limited));
                    yield return Press(GamepadButton.South);
                    yield return Settle();
                    pad2 = _editor.DebugPill?.text ?? "";
                    padWords = _editor.DebugPillWords;
                    chip2 = _editor.DebugLegalChip?.text ?? "";
                    problems2 = System.Text.RegularExpressions.Regex.Replace(_editor.DebugProblemsText, "<.*?>", "");
                    _editor.DebugUndo();
                    _editor.DebugClearSignals();
                    yield return k.Frames(2);
                    yield return KeyPress(Key.Enter);
                    key2 = _editor.DebugPill?.text ?? "";
                    keyWords = _editor.DebugPillWords;
                }
                report($"80b. a card {list} limits to 1 ({limited?.Name}): a second copy by pad shows \"{pad2}\" (whole: \"{padWords}\"), by the keys \"{key2}\" (\"{keyWords}\"); the Legal chip \"{chip2}\", the problems block names it ({problems2.Contains(limited?.Name ?? "?")})",
                    limited != null && padWords == keyWords && padWords == $"+ {limited.Name} (2, 1 allowed)"
                    && DrawnOf(pad2, padWords, limited.Name, " (2, 1 allowed)") && DrawnOf(key2, keyWords, limited.Name, " (2, 1 allowed)") && chip2 == $"2 of {DeckRules.MainMin} to {DeckRules.MainMax} · 2 problems ▼" && problems2.Contains(limited.Name));
            }

            // ---- 81. Full sections refuse with the keys' words: Main at 60, Extra at 15, Side at 15 -------------------------------
            {
                var notes = new List<string>();
                bool ok = true;
                foreach (var (what, main, side, card, button) in new (string, IEnumerable<uint>, IEnumerable<uint>, CardInfo, GamepadButton)[]
                         {
                             ("Main", Times(mains.Skip(1).Take(20), 3), Array.Empty<uint>(), third, GamepadButton.South),
                             ("Extra", Times(extras.Take(5), 3), Array.Empty<uint>(), extras[5], GamepadButton.South),
                             ("Side", Array.Empty<uint>(), Times(mains.Skip(1).Take(5), 3), third, GamepadButton.West),
                         })
                {
                    SetDeck(main, side);
                    yield return FrameOn(Result(card));
                    int before = Count(DeckSection.Main) + Count(DeckSection.Extra) + Count(DeckSection.Side);
                    yield return Press(button);
                    yield return Settle();
                    string byPad = Status();
                    if (button == GamepadButton.West) yield return KeyPress(Key.LeftShift, Key.Enter);
                    else yield return KeyPress(Key.Enter);
                    string byKeys = Status();
                    int now = Count(DeckSection.Main) + Count(DeckSection.Extra) + Count(DeckSection.Side);
                    bool good = byPad == byKeys && byPad.StartsWith($"The {what} Deck is full") && now == before;
                    notes.Add($"{what}: pad \"{byPad}\", keys \"{byKeys}\" ({before} cards, {now} after)");
                    ok &= good;
                }
                report($"81. a full section refuses the add by pad with the keys' words: {string.Join("; ", notes)}", ok);
            }

            // ---- 82. The campaign: a card you don't own is refused with the keys' words ------------------------------------------
            {
                _editor.Close();
                PadFocus.DebugReset();
                yield return k.Frames(2);
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
                yield return k.Frames(3);
                _editor.DebugScope(0);
                _editor.DebugSearch("dragon");
                yield return k.Frames(2);
                var names = _editor.DebugPageNames();
                int unowned = names.FindIndex(n => all.FirstOrDefault(c => c.Name == n && c.Alias == 0) is CardInfo c && !profile.Collection.Owns(c.Code));
                if (unowned < 0)
                {
                    _editor.DebugPage((_editor.DebugResults.Count - 1) / 25);
                    yield return k.Frames(2);
                    names = _editor.DebugPageNames();
                    unowned = names.FindIndex(n => all.FirstOrDefault(c => c.Name == n && c.Alias == 0) is CardInfo c && !profile.Collection.Owns(c.Code));
                }
                string byPad = "", byKeys = "";
                var deck0 = Count(DeckSection.Main);
                if (unowned >= 0)
                {
                    yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(unowned)));
                    yield return Press(GamepadButton.South);
                    yield return Settle();
                    byPad = Status();
                    yield return KeyPress(Key.Enter);
                    byKeys = Status();
                }
                report($"82. campaign: a card you don't own ({(unowned >= 0 ? names[unowned] : "none found")}) is refused by pad with the keys' words (pad \"{Short(byPad)}\", keys \"{Short(byKeys)}\"); Main stays {deck0} ({Count(DeckSection.Main)})",
                    unowned >= 0 && byPad == byKeys && byPad.StartsWith($"You don't own {names[unowned]} yet.") && Count(DeckSection.Main) == deck0);
            }

            yield return OpenEditor();
            // ---- 83. The frame survives a repage (on the same slot) and a refilter (on the same card, else a result) ---------------
            {
                _editor.DebugSearch("");
                _editor.DebugPage(0);
                yield return k.Frames(2);
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(7)));
                string k7 = FKey();
                yield return Press(GamepadButton.RightShoulder);
                yield return Settle();
                string paged = FKey(), expect = _editor.DebugPadResultKey(7);
                int pageNow = _editor.ResultsPage;
                yield return FrameOn(Result(celtic));
                _editor.DebugSearch("Celtic");
                yield return Settle();
                string kept = FKey();
                _editor.DebugSearch(blue.Name, CardSearch.SearchMode.NameOnly);
                yield return Settle();
                string moved = FKey();
                report($"83. RB repages with the frame on slot 7 ({k7} -> {paged}, the new page's slot 7 {expect}); refiltered with its card still shown it stays ({kept}), without it it lands on a result ({moved})",
                    k7 != paged && paged == expect && pageNow == 1 && kept == RKey(celtic) && moved.StartsWith("r:") && moved != RKey(celtic));
            }

            // ---- 84. Sort and Clear from the Deck menu with the frame in the Deck ------------------------------------------------------
            {
                SetDeck(new[] { PbBlueEyes, PbCeltic, third.Code });
                yield return Settle();
                _editor.DebugSearch(celtic.Name, CardSearch.SearchMode.NameOnly);
                yield return FrameOn(_editor.DebugPadView(DKey(DeckSection.Main, celtic, 0)));
                var before = _editor.DebugDeckCard(DeckSection.Main, 1);
                yield return MenuRow("Sort");
                string sorted = FKey();
                var cur = PadFocus.Current;
                bool onIt = cur != null && cur == _editor.DebugPadView(DKey(DeckSection.Main, celtic, 0));
                yield return MenuRow("Clear deck"); // (3 cards: under 10 it clears at once, no question)
                string cleared = FKey();
                string expect = _editor.DebugPadView(RKey(celtic)) != null ? RKey(celtic) : _editor.DebugPadResultKey(0);
                report($"84a. Sort keeps the frame on the same copy ({sorted}, on its view {onIt}): kept by the copy's key (PadFocus finds it again; no PadLand here, the keyplace mutant aims at it)",
                    sorted == DKey(DeckSection.Main, celtic, 0) && onIt);
                report($"84b. Clear lands the frame on the card's result ({cleared}, expected {expect}; deck now {Count(DeckSection.Main)}): PadLand after a Deck menu row (the reland mutant aims at it)",
                    cleared == expect && Count(DeckSection.Main) == 0);
            }

            // ---- 85. The framed copy taken out: where the frame lands (E.9, exact keys) ---------------------------------------------
            {
                var x = extras[0];
                // (e: a card whose result isn't the first, so its own tile and the first result differ.)
                _editor.DebugSearch("Guardian", CardSearch.SearchMode.NameOnly);
                var eName = _editor.DebugPageNames().ElementAtOrDefault(3) ?? celtic.Name;
                var eCard = all.First(c => c.Name == eName && c.Alias == 0);
                var cases = new (string what, uint[] main, uint[] side, Func<RectTransform?> from, string query, Func<string> expect)[]
                {
                    ("a. the next copy, not the card now in its slot (land1)", new[] { PbCeltic, PbBlueEyes, PbCeltic }, Array.Empty<uint>(), () => DeckView(DeckSection.Main, 0), celtic.Name, () => DKey(DeckSection.Main, celtic, 0)),
                    ("b. the card now in its slot (land2)", new[] { PbCeltic, PbBlueEyes, third.Code }, Array.Empty<uint>(), () => DeckView(DeckSection.Main, 1), celtic.Name, () => DKey(DeckSection.Main, third, 0)),
                    ("c. the slot before (land3)", new[] { PbCeltic, PbBlueEyes }, Array.Empty<uint>(), () => DeckView(DeckSection.Main, 1), celtic.Name, () => DKey(DeckSection.Main, celtic, 0)),
                    ("d. the nearest section, Extra (land4)", new[] { PbCeltic, x.Code }, new[] { PbBlueEyes }, () => DeckView(DeckSection.Side, 0), celtic.Name, () => DKey(DeckSection.Extra, x, 0)),
                    ("d2. the nearest section with cards, Main (land4)", new[] { PbCeltic }, new[] { PbBlueEyes }, () => DeckView(DeckSection.Side, 0), celtic.Name, () => DKey(DeckSection.Main, celtic, 0)),
                    ("e. its result tile, not the first result (land5)", new[] { eCard.Code }, Array.Empty<uint>(), () => DeckView(DeckSection.Main, 0), "Guardian", () => RKey(eCard)),
                    ("f. the first result (land6)", new[] { PbBlueEyes }, Array.Empty<uint>(), () => DeckView(DeckSection.Main, 0), celtic.Name, () => _editor.DebugPadResultKey(0)),
                    ("g. the search box (land7)", new[] { PbBlueEyes }, Array.Empty<uint>(), () => DeckView(DeckSection.Main, 0), "zzqqxxnothing", () => "s:field:" + (_editor.DebugSearchField.placeholder as Text)?.text),
                };
                foreach (var c in cases)
                {
                    _editor.DebugSearch(c.query, CardSearch.SearchMode.NameOnly);
                    SetDeck(c.main, c.side);
                    yield return Settle();
                    yield return FrameOn(c.from());
                    string was = FKey();
                    yield return Press(GamepadButton.South);
                    yield return Settle();
                    yield return k.Frames(2);
                    string landed = FKey(), expect = c.expect();
                    report($"85{c.what.Substring(0, c.what.IndexOf('.'))}. the framed copy taken out, the frame lands on {c.what.Substring(c.what.IndexOf('.') + 2)}: {was} -> {landed} (expected {expect})",
                        landed == expect && was.StartsWith("d") && PadFocus.DebugFrameRect != null);
                }
            }

            yield return OpenEditor();
            // ---- 86. LT / RT: Results and the Deck, on the card last framed there; an empty grid says so ------------------------------
            {
                SetDeck(new[] { PbCeltic, PbBlueEyes });
                var r = Result(blue);
                yield return Settle();
                yield return FrameOn(_editor.DebugPadView(RKey(blue)));
                yield return Press(GamepadButton.RightTrigger);
                yield return Settle();
                string toDeck = FKey();
                yield return Press(GamepadButton.DpadRight);
                yield return Settle();
                string moved = FKey();
                yield return Press(GamepadButton.LeftTrigger);
                yield return Settle();
                string toResults = FKey();
                yield return Press(GamepadButton.RightTrigger);
                yield return Settle();
                string again = FKey();
                SetDeck(Array.Empty<uint>());
                yield return Settle();
                Result(blue);
                yield return Settle();
                yield return FrameOn(_editor.DebugPadView(RKey(blue)));
                yield return Press(GamepadButton.RightTrigger);
                yield return Settle();
                string emptyDeck = FKey(), emptyWords = Status();
                SetDeck(new[] { PbCeltic });
                _editor.DebugSearch("zzqqxxnothing");
                yield return Settle();
                yield return FrameOn(DeckView(DeckSection.Main, 0));
                yield return Press(GamepadButton.LeftTrigger);
                yield return Settle();
                string noResults = FKey(), noWords = Status();
                report($"86. RT goes to the Deck's first card ({toDeck}), LT back to the result framed last ({toResults}), RT to the copy framed last ({again}); an empty deck refuses ({emptyDeck}, \"{emptyWords}\"), so do empty results ({noResults}, \"{noWords}\")",
                    toDeck == DKey(DeckSection.Main, celtic, 0) && moved == DKey(DeckSection.Main, blue, 0) && toResults == RKey(blue) && again == moved
                    && emptyDeck == RKey(blue) && emptyWords.StartsWith("The deck is empty") && noResults == DKey(DeckSection.Main, celtic, 0) && noWords.StartsWith("No cards to go to"));
            }

            // ---- 87. The marker at the focused card's lower right in Results, Main and Side; none on a top-bar button ---------------------
            {
                _editor.DebugSearch("");
                SetDeck(new[] { PbCeltic, PbBlueEyes }, new[] { PbCeltic });
                yield return Settle();
                var lines = new List<string>();
                bool ok = true;
                foreach (var (what, view) in new (string, Func<RectTransform?>)[]
                         { ("a result", () => _editor.DebugPadView(_editor.DebugPadResultKey(6))), ("a Main card", () => DeckView(DeckSection.Main, 1)), ("a Side card", () => DeckView(DeckSection.Side, 0)) })
                {
                    var rt = view();
                    yield return FrameOn(rt);
                    bool At() => PadFocus.DebugMarkerCenter is Vector2 m && PadFocus.DebugItemRect is Rect i && Vector2.Distance(m, new Vector2(i.xMax, i.yMin)) <= 2f;
                    yield return Until(At, 30);
                    var mc = PadFocus.DebugMarkerCenter;
                    var ir = PadFocus.DebugItemRect;
                    float err = k.FrameError();
                    lines.Add($"{what} ({FKey()}): marker {mc}, item corner {(ir is Rect rr ? new Vector2(rr.xMax, rr.yMin).ToString() : "-")}, frame off by {err:0.0} px");
                    ok &= rt != null && At() && err <= 1f;
                }
                var save = _editor.DebugPadPart("top").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "Save");
                yield return FrameOn(save);
                yield return k.Frames(2);
                lines.Add($"the Save button ({FKey()}): marker {(PadFocus.DebugMarkerCenter == null ? "none" : "shown")}, frame {(PadFocus.DebugFrameRect != null ? "up" : "none")}");
                ok &= save != null && PadFocus.Current == save && PadFocus.DebugMarkerCenter == null && PadFocus.DebugFrameRect != null;
                report($"87. the marker: {string.Join("; ", lines)}", ok);
            }

            // ---- 88. The left panel shows the framed card (moved by the D-pad in Results and in the Deck) -----------------------------
            {
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                yield return Press(GamepadButton.DpadRight);
                yield return Settle();
                var name1 = _editor.DebugPageNames().ElementAtOrDefault(1) ?? "";
                var f1 = _editor.DebugFocus;
                yield return FrameOn(DeckView(DeckSection.Main, 0));
                yield return Press(GamepadButton.DpadRight);
                yield return Settle();
                var f2 = _editor.DebugFocus;
                report($"88. the left panel follows the frame: a result moved onto by Right shows {f1.panel} ({f1.zone}, expected {name1}); a deck card {f2.panel} ({f2.zone}, expected {blue.Name}); the frame on {FKey()}",
                    f1.panel == name1 && f1.zone == "Results" && f1.card == name1 && f2.panel == blue.Name && f2.zone == "Deck" && FKey() == DKey(DeckSection.Main, blue, 0));
                // 88b. The right stick with the frame on the card's text: it scrolls the text once (the editor's own scroll), not
                // also PadFocus' scroll of the framed item's view (that was double). A card with a long text first.
                var longCard = _editor.DebugFocusLongText(40);
                var text = _editor.DebugCardDetail.DebugTextView;
                yield return FrameOn(text);
                bool framed = PadFocus.Current == text;
                float from = _editor.DebugCardDetail.DebugScroll.offset;
                int padScrolls = PadFocus.DebugScrolled;
                k.State(new GamepadState { rightStick = new Vector2(0, -1) });
                yield return k.Frames(6);
                k.State(new GamepadState());
                yield return k.Frames(2);
                float moved = _editor.DebugCardDetail.DebugScroll.offset - from;
                int padNow = PadFocus.DebugScrolled - padScrolls;
                report($"88b. the right stick on the card's text ({longCard}, framed {framed}): the text scrolls {moved:0} px, by the editor's own scroll only (PadFocus scrolled the framed view {padNow} times)",
                    longCard != null && framed && moved > 5 && padNow == 0);
            }

            // ---- 89. R3 opens the reading view for the framed card; B closes it; the frame comes back ---------------------------------
            {
                var view = _editor.DebugPadView(RKey(celtic)) ?? Result(celtic);
                yield return FrameOn(view);
                string was = FKey();
                yield return Press(GamepadButton.RightStick);
                yield return Until(() => _editor.DebugReadingOpen, 10);
                yield return k.Frames(3);
                bool open = _editor.DebugReadingOpen;
                uint reading = _editor.DebugEditorState.reading;
                var readingRoot = _editor.DebugPadModalRoot;
                bool inside = PadFocus.Current != null && readingRoot != null && readingRoot.name == "Reading" && PadFocus.Current.IsChildOf(readingRoot);
                yield return Press(GamepadButton.East);
                yield return Settle();
                report($"89. R3 reads the framed card (open {open}, reading {reading}, the frame inside it {inside}); B closes it ({!_editor.DebugReadingOpen}) and the frame is back on {FKey()} (was {was})",
                    open && Banlist.BaseCode(reading, _cardPack) == celtic.Code && inside && !_editor.DebugReadingOpen && FKey() == was);
            }

            // ---- 90. The unsaved-changes question traps the frame and starts on Cancel ----------------------------------------------
            {
                var view = _editor.DebugPadView(RKey(celtic)) ?? Result(celtic);
                yield return FrameOn(view);
                yield return Press(GamepadButton.South); // a change: the deck has unsaved changes
                yield return Settle();
                string opener = FKey();
                yield return Press(GamepadButton.East);
                yield return Until(() => _editor.DebugLeaveDialogOpen, 10);
                yield return k.Frames(3);
                string first = LabelOf(PadFocus.Current);
                bool trapped = true;
                var seen = new List<string>();
                foreach (var dir in new[] { GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight, GamepadButton.DpadLeft, GamepadButton.DpadUp, GamepadButton.DpadRight, GamepadButton.DpadDown })
                {
                    yield return Press(dir);
                    yield return k.Frames(1);
                    var cur = PadFocus.Current;
                    bool inQuestion = cur != null && _editor.DebugPadModal == "LeaveDialog" && cur.GetComponentsInParent<RectTransform>().Any(p => p.name == "LeaveDialog");
                    trapped &= inQuestion;
                    seen.Add(LabelOf(cur));
                }
                string context = _editor.DebugPadContext, legend = ControllerSupport.DebugLegend;
                yield return Press(GamepadButton.East);
                yield return Settle();
                report($"90. B with unsaved changes asks: the frame starts on \"{first}\", eight moves stay in the question ({string.Join(", ", seen)}; {trapped}), hints \"{Short(legend)}\" ({context}); B is Cancel ({!_editor.DebugLeaveDialogOpen}, the editor open {_editor.IsOpen}) and the frame is back on {FKey()} (was {opener})",
                    first == "Cancel" && trapped && context == "Leave" && !_editor.DebugLeaveDialogOpen && _editor.IsOpen && FKey() == opener);

                // 90b. Stacked: the leave question opened over the Decks list (A on a deck's row with unsaved changes) takes the frame,
                // starts on Cancel, keeps it, and B gives it back to that row.
                var decksButton = _editor.DebugPadPart("top").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "Decks…");
                yield return FrameOn(decksButton);
                yield return Press(GamepadButton.South);
                yield return Until(() => _editor.DebugBrowserOpen, 10);
                yield return k.Frames(3);
                var row = _editor.DebugPadPart("modal").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt).Length > 0 && LabelOf(rt) != "Close" && !LabelOf(rt).Contains("Cancel"));
                yield return FrameOn(row);
                string rowKey = FKey();
                yield return Press(GamepadButton.South);
                yield return Until(() => _editor.DebugLeaveDialogOpen, 10);
                yield return k.Frames(3);
                string firstB = LabelOf(PadFocus.Current);
                bool trappedB = true;
                foreach (var dir in new[] { GamepadButton.DpadUp, GamepadButton.DpadLeft, GamepadButton.DpadDown, GamepadButton.DpadRight })
                {
                    yield return Press(dir);
                    yield return k.Frames(1);
                    trappedB &= PadFocus.Current != null && _editor.DebugPadModalRoot is RectTransform lq && lq.name == "LeaveDialog" && PadFocus.Current.IsChildOf(lq);
                }
                yield return Press(GamepadButton.East);
                yield return Settle();
                yield return k.Frames(2);
                string backB = FKey();
                bool listStill = _editor.DebugBrowserOpen;
                report($"90b. stacked: A on a Decks list row ({rowKey}) with unsaved changes asks over the list: the frame starts on \"{firstB}\", moves stay in the question ({trappedB}); B is Cancel and the frame is back on the row ({backB}; the list still open {listStill})",
                    row != null && firstB == "Cancel" && trappedB && !_editor.DebugLeaveDialogOpen && listStill && backB == rowKey);
                yield return Press(GamepadButton.East); // (the list closes)
                yield return Settle();

                // 90c. Stacked: Save as… from the name menu (the menu closes as the dialog opens): the dialog has the frame; closed, the
                // frame goes back to the ▼ that opened the menu.
                var nameMenu = _editor.DebugPadPart("top").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "▼");
                yield return FrameOn(nameMenu);
                string menuKey = FKey();
                yield return Press(GamepadButton.South);
                yield return Until(() => _editor.DebugPadModal == "NameMenu", 10);
                yield return k.Frames(3);
                var saveAs = _editor.DebugPadPart("modal").Select(i => i.rt).FirstOrDefault(rt => rt.name == "SaveAsItem" || LabelOf(rt).StartsWith("Save as"));
                bool saveAsFound = saveAs != null; // (it goes as the menu closes)
                yield return FrameOn(saveAs);
                yield return Press(GamepadButton.South);
                yield return Until(() => _editor.DebugNameDialogOpen, 10);
                yield return k.Frames(3);
                bool inDialog = PadFocus.Current != null && _editor.DebugPadModalRoot is RectTransform nd && nd.name == "NameDialog" && PadFocus.Current.IsChildOf(nd);
                for (int i = 0; i < 3 && _editor.DebugNameDialogOpen; i++) { yield return Press(GamepadButton.East); yield return k.Frames(2); }
                yield return Settle();
                yield return k.Frames(2);
                report($"90c. stacked: Save as… (found {saveAsFound}) from the name menu opens the name dialog with the frame in it ({inDialog}); closed by B ({!_editor.DebugNameDialogOpen}), the frame is back on the ▼ ({FKey()}, was {menuKey}); events {string.Join(" | ", _editor.DebugPadEvents)}",
                    saveAsFound && inDialog && !_editor.DebugNameDialogOpen && FKey() == menuKey);

                // 90d. The question opened by the keys (Esc), the mouse then moved to its Save: the pad picks up on Cancel, not under the mouse.
                yield return FrameOn(_editor.DebugPadView(RKey(celtic)) ?? Result(celtic));
                yield return Press(GamepadButton.South);
                yield return Settle();
                yield return KeyPress(Key.Escape);
                yield return Until(() => _editor.DebugLeaveDialogOpen, 10);
                yield return k.Frames(2);
                if (_editor.DebugButtonOnScreen("Save") is Vector2 saveAt) { k.Mouse(saveAt + new Vector2(-30, 0), false, false); yield return k.Frames(2); k.Mouse(saveAt, false, false); }
                yield return k.Frames(3);
                bool frameHidden = PadFocus.DebugFrameRect == null;
                yield return Press(GamepadButton.DpadDown);
                yield return k.Frames(4);
                string woke = LabelOf(PadFocus.Current);
                yield return Press(GamepadButton.East);
                yield return Settle();
                report($"90d. the question opened by Esc with the mouse then on its Save: the frame was hidden ({frameHidden}); the pad wakes it on \"{woke}\"",
                    frameHidden && woke == "Cancel" && !_editor.DebugLeaveDialogOpen);
                k.Mouse(k.Park, false, false);
                yield return k.Frames(2);
            }

            // ---- 91. B gets back from every panel the editor opens (by name) ------------------------------------------------------------
            {
                IEnumerator Panel(string name, Func<RectTransform?>? opener, Func<IEnumerator> open, Func<bool> isOpen, bool pointer, int presses = 1, Func<bool>? openedAs = null, Func<bool>? insideAs = null)
                {
                    // The frame on the opener first (or where it is), its key kept: B must bring it back there.
                    yield return Engage();
                    var openerRt = opener?.Invoke();
                    if (opener != null) yield return FrameOn(openerRt);
                    yield return k.Frames(1);
                    string before = FKey();
                    bool onOpener = opener == null || (openerRt != null && PadFocus.Current == openerRt);
                    yield return open();
                    yield return Until(isOpen, 15);
                    yield return k.Frames(3);
                    bool opened = (openedAs ?? isOpen)();
                    string screen = PadFocus.DebugScreenId, legend = ControllerSupport.DebugLegend, modal = _editor.DebugPadModal;
                    var modalRoot = _editor.DebugPadModalRoot;
                    bool inside = insideAs != null ? insideAs()
                        : pointer ? screen != "editor" && legend.StartsWith("Pointer used here")
                        : Picker.AnyOpen ? PadFocus.DebugScreenId == "picker"
                        : PadFocus.Current != null && modalRoot != null && PadFocus.Current.IsChildOf(modalRoot);
                    int used = 0;
                    for (int i = 0; i < presses + 2 && isOpen(); i++) { yield return Press(GamepadButton.East); used++; yield return k.Frames(3); }
                    yield return Until(() => !isOpen(), 15);
                    yield return k.Frames(3);
                    yield return Engage();
                    yield return k.Frames(2);
                    bool back = !isOpen() && _editor.IsOpen && PadFocus.DebugScreenId == "editor" && _editor.DebugPadModal.Length == 0 && FKey() == before;
                    if (!(onOpener && opened && inside && used == presses && back)) Debug.Log($"pad diag 91 {name}: events {string.Join(" | ", _editor.DebugPadEvents)}");
                    report($"91 {name}: opened {opened} ({(insideAs != null ? $"screen \"{screen}\", its own question up: {inside}" : pointer ? $"pointer: screen \"{screen}\", hints \"{Short(legend)}\"" : $"the frame inside: {(Picker.AnyOpen ? "the Picker" : modal)} {inside}")}); B {used} time{(used == 1 ? "" : "s")} closes it ({!isOpen()}), the frame back on its opener ({FKey()}, was {before})",
                        onOpener && opened && inside && used == presses && back);
                }
                IEnumerator Do(Action a) { a(); yield break; }
                IEnumerator PressA() { yield return Press(GamepadButton.South); }
                RectTransform? Part(string part, string label) => _editor.DebugPadPart(part).Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == label);

                yield return OpenEditor();
                SetDeck(new[] { PbCeltic, PbBlueEyes, PbCeltic, third.Code, third.Code });
                yield return Settle();
                // A change by pad first: the deck has unsaved changes (B then asks).
                yield return FrameOn(Result(blue));
                yield return Press(GamepadButton.South);
                yield return Settle();
                yield return Panel("the unsaved-changes question (B asks, B again is Cancel)", null, () => Press(GamepadButton.East), () => _editor.DebugLeaveDialogOpen, false);
                // Save's bar: the deck saved under a name, the name field changed, then A on Save (it asks: rename, or save as new).
                {
                    _editor.DebugTextFields().First(f => f.name == "deck name").field.text = "padcheck bar deck";
                    yield return k.Frames(1);
                    yield return FrameOn(Part("top", "Save"));
                    yield return PressA(); // (the first Save saves it under that name)
                    yield return Settle();
                    _editor.DebugTextFields().First(f => f.name == "deck name").field.text = "padcheck bar deck renamed";
                    yield return k.Frames(1);
                    yield return Panel("Save's bar (A on Save with the name changed)", () => Part("top", "Save"), PressA, () => _editor.DebugRenameBarOpen, false);
                }
                yield return Panel("Save as (the name dialog: B leaves its field, B again closes it)", null, () => MenuRow("Save as…"), () => _editor.DebugNameDialogOpen, false, presses: 2);
                yield return Panel("the name menu (▼)", () => Part("top", "▼"), PressA, () => _editor.DebugPadModal == "NameMenu", false);
                yield return Panel("the ban list menu (A on the ban list box)", () => _editor.DebugPadPart("top").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt).StartsWith("Ban list")), PressA, () => _editor.DebugBanMenuOpen, false);
                yield return Panel("the reading view (R3)", () => _editor.DebugPadView(_editor.DebugPadResultKey(0)), () => Press(GamepadButton.RightStick), () => _editor.DebugReadingOpen, false);
                yield return Panel("the Decks list", () => Part("top", "Decks…"), PressA, () => _editor.DebugBrowserOpen, false);
                yield return Panel("the test hand (from the Deck menu)", () => _editor.DebugPadView(_editor.DebugPadResultKey(2)), () => MenuRow("Test hand"), () => _editor.TestHandOpen, false);
                yield return Panel("the More filters panel (View)", null, () => Press(GamepadButton.Select), () => _editor.DebugMoreOpen, false);
                yield return Panel("the Deck menu (a Picker)", null, () => Press(GamepadButton.Start), () => Picker.AnyOpen && Picker.DebugSpecId == "editor.deck", false);
                // 91b. The test hand with one of its cards focused (A on it): B gives the frame back to what opened it, the toolbar's
                // Test hand and the Deck menu's item (not the card's result tile, where the editor's focus goes as it closes).
                foreach (var how in new[] { "the toolbar's Test hand", "the Deck menu" })
                {
                    var openerRt = how.StartsWith("the toolbar") ? Part("top", "Test hand") : _editor.DebugPadView(_editor.DebugPadResultKey(3));
                    yield return FrameOn(openerRt);
                    string openerKey = FKey();
                    if (how.StartsWith("the toolbar")) yield return PressA(); else yield return MenuRow("Test hand");
                    yield return Until(() => _editor.TestHandOpen, 10);
                    yield return k.Frames(3);
                    var handCard = _editor.DebugPadPart("modal").Select(i => i.rt).FirstOrDefault(rt => rt.GetComponent<CardView>() != null);
                    yield return FrameOn(handCard);
                    yield return PressA();
                    yield return k.Frames(2);
                    bool handFocused = _editor.DebugFocus.zone == "Hand";
                    yield return Press(GamepadButton.East);
                    yield return Settle();
                    yield return k.Frames(2);
                    report($"91b. the test hand from {how}, a hand card focused ({handFocused}): B closes it ({!_editor.TestHandOpen}) and the frame is back on its opener ({FKey()}, was {openerKey})",
                        openerRt != null && handCard != null && handFocused && !_editor.TestHandOpen && FKey() == openerKey);
                }
                // 91c. Under an open panel (the Decks list), Y, RB and View change nothing in the editor beneath it.
                {
                    yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                    bool fav0 = _editor.DebugSelectedFavorite;
                    int page0 = _editor.ResultsPage;
                    yield return FrameOn(Part("top", "Decks…"));
                    yield return PressA();
                    yield return Until(() => _editor.DebugBrowserOpen, 10);
                    yield return k.Frames(3);
                    yield return Press(GamepadButton.North);
                    yield return Press(GamepadButton.RightShoulder);
                    yield return Press(GamepadButton.Select);
                    yield return k.Frames(3);
                    bool fav1 = _editor.DebugSelectedFavorite, more = _editor.DebugMoreOpen;
                    int page1 = _editor.ResultsPage;
                    bool still = _editor.DebugBrowserOpen;
                    yield return Press(GamepadButton.East);
                    yield return Settle();
                    report($"91c. with the Decks list open, Y, RB and View change nothing beneath it: favourite {fav0} -> {fav1}, page {page0} -> {page1}, More open {more}; the list still open {still}",
                        fav1 == fav0 && page1 == page0 && !more && still);
                }
                yield return Panel("the bot test's duelist (a Picker)", () => _editor.DebugPadPart("panel").Select(i => i.rt).FirstOrDefault(rt => rt.name == "OpponentBox" || (rt.parent != null && rt.parent.name == "OpponentBox")), PressA, () => Picker.AnyOpen && Picker.DebugSpecId == "editor.bot", false);
                // The campaign's editor: the recipe Picker, Find in packs and what it opens, the Album.
                _editor.Close();
                PadFocus.DebugReset();
                yield return k.Frames(2);
                profile.Tokens = Math.Max(profile.Tokens, 1);
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
                yield return k.Frames(3);
                yield return Engage();
                yield return Panel("the recipe Picker", () => Part("top", "Recipe"), PressA, () => Picker.AnyOpen && Picker.DebugSpecId == "editor.recipe", false);
                // A card you own on the left (the first owned result).
                _editor.DebugScope(1);
                _editor.DebugSearch("");
                yield return Settle();
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                // (C4c Part 3: Find in packs is a Frame screen, editor.find, the frame on its own buttons; the Trader's question in it too.)
                yield return Panel("Find in packs (editor.find, the frame)", () => Part("panel", "Find in packs"), PressA, () => _editor.DebugFindPacksOpen, false,
                    insideAs: () => PadFocus.DebugScreenId == "editor.find" && PadFocus.DebugScreenKind == PadKind.Frame && PadFocus.Current != null
                                    && _editor.DebugFindRoot != null && PadFocus.Current.IsChildOf(_editor.DebugFindRoot));
                yield return Panel("the Card Trader's question in Find in packs (editor.find, the frame on its buttons)", () => Part("panel", "Find in packs"), () => PressA().Concat(Do(() => _editor.DebugFindTraderClick())),
                    () => _editor.DebugTradeAsking || _editor.DebugFindPacksOpen, false, presses: 2, openedAs: () => _editor.DebugTradeAsking,
                    insideAs: () => PadFocus.DebugScreenId == "editor.find" && PadFocus.DebugScreenKind == PadKind.Frame && KeyConfirm.AnyOpen && KeyConfirm.IsUnder(PadFocus.Current));
                // (C4c Core: the shop's question over the editor is the shop's own screen, list:Shop, its highlight on the question.)
                yield return Panel("the shop's question over Find in packs (list:Shop)", () => Part("panel", "Find in packs"), () => PressA().Concat(Do(() => _editor.DebugFindPacksBuy(0))),
                    () => _editor.DebugBuying || _editor.DebugFindPacksOpen, false, presses: 2, openedAs: () => _editor.DebugBuying,
                    insideAs: () => PadFocus.DebugScreenId == "list:Shop" && PadFocus.DebugScreenKind == PadKind.List && KeyConfirm.AnyOpen && PadFocus.ScreenReadsPad);
                // (C4c Part 3: the Album over the editor names itself, album, Own, with its own legend and the Start menu's word.)
                yield return Panel("the Album (C4c: album, Own)", () => _editor.DebugPadView(_editor.DebugPadResultKey(0)), () => Press(GamepadButton.RightStick).Concat(Do(() => _editor.DebugAlbumClick())),
                    () => _album.IsOpen || _editor.DebugReadingOpen, false, presses: 2, openedAs: () => _album.IsOpen,
                    insideAs: () => PadFocus.DebugScreenId == "album" && PadFocus.DebugScreenKind == PadKind.Own && !ControllerSupport.DebugLegend.StartsWith("Pointer used here")
                                    && ControllerSupport.DebugLegend.Contains("menu"));
            }

            // ---- S1-12 to S1-14 (JAK-87 stage 1, EDITOR-REDESIGN-SPEC 7.1): the new top bar by pad ------------------------------------
            {
                const string padDeck = "padcheck redesign deck";
                string PadDeckFile(string name) => Path.Combine(_library.OwnFolder, DeckLibrary.SafeName(name) + ".ydk");
                IEnumerator OpenCampaignEditor2()
                {
                    if (Picker.AnyOpen) Picker.Close();
                    if (_editor.IsOpen) _editor.Close();
                    PadFocus.DebugReset();
                    yield return k.Frames(2);
                    PadSettings.Style = PadStyle.Highlight;
                    _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
                    yield return k.Frames(3);
                    yield return Engage();
                    yield return Settle();
                }
                // A free deck of your own, saved (Delete deck… needs one), the frame up.
                IEnumerator OpenSaved(string name, IEnumerable<uint> main)
                {
                    yield return OpenEditor();
                    if (File.Exists(PadDeckFile(name))) { File.Delete(PadDeckFile(name)); _library.Refresh(); }
                    _editor.DebugNewDeck();
                    SetDeck(main);
                    _editor.DebugTextFields().First(f => f.name == "deck name").field.text = name;
                    yield return k.Frames(1);
                    _editor.DebugSaveUnchanged();
                    yield return Settle();
                }
                bool InModal(string name) => PadFocus.Current != null && _editor.DebugPadModalRoot is RectTransform m && m.name == name && PadFocus.Current.IsChildOf(m);
                IEnumerator Moves(string modal, List<string> seen, Action<bool> trapped)
                {
                    bool all = true;
                    foreach (var dir in new[] { GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight, GamepadButton.DpadDown })
                    {
                        yield return Press(dir);
                        yield return k.Frames(1);
                        all &= InModal(modal);
                        seen.Add(PadFocus.Current != null ? (LabelOf(PadFocus.Current).Length > 0 ? LabelOf(PadFocus.Current) : PadFocus.Current.name) : "none");
                    }
                    trapped(all);
                }
                // Down in an open menu until the frame is on the row named so (at most 5 moves).
                IEnumerator DownTo(Func<RectTransform?, bool> isRow) { for (int i = 0; i < 5 && !isRow(PadFocus.Current); i++) yield return Press(GamepadButton.DpadDown); }
                var mainCards = Times(mains.Take(4), 3).ToList(); // 12 cards: the Clear deck question asks

                // S1-12a. Each bar item's key is t:<id>, in both modes; the dimmed three are no items in free play; the ban list box t:banlist.
                {
                    var lines = new List<string>();
                    var keysOf = new List<Dictionary<string, string>>();
                    bool ok = true;
                    foreach (var campaign in new[] { false, true })
                    {
                        if (campaign) yield return OpenCampaignEditor2(); else yield return OpenSaved(padDeck, mainCards);
                        var top = _editor.DebugPadPart("top");
                        var keys = new Dictionary<string, string>();
                        var wrong = new List<string>();
                        foreach (var b in _editor.DebugBar())
                        {
                            var item = top.FirstOrDefault(i => LayRect(i.rt) is Rect r && Vector2.Distance(r.center, b.rect.center) < 1f && Mathf.Abs(r.width - b.rect.width) < 1f);
                            if (item.rt != null) keys[b.id] = item.key;
                            bool good = b.interactable ? item.key == "t:" + b.id : item.rt == null;
                            if (!good) wrong.Add($"{b.id}: {(item.rt == null ? "no item" : item.key)}{(b.interactable ? "" : " (dimmed)")}");
                        }
                        bool ban = top.Any(i => i.key == "t:banlist" && LabelOf(i.rt).StartsWith("Ban list"));
                        if (!ban) wrong.Add("no t:banlist");
                        keysOf.Add(keys);
                        lines.Add($"{(campaign ? "campaign" : "free play")}: {string.Join(" ", keys.Values)}" + (wrong.Count > 0 ? $" WRONG {string.Join("; ", wrong)}" : ""));
                        ok &= wrong.Count == 0 && keys.Count == (campaign ? 15 : 12); // the ▼ and the buttons (free play: the three dimmed ones aren't items)
                    }
                    bool stable = keysOf.Count == 2 && keysOf[0].All(kv => keysOf[1].TryGetValue(kv.Key, out var v) && v == kv.Value);
                    report($"S1-12a. the bar's pad keys are its ids, the same in both modes ({stable}): {string.Join("; ", lines)}", ok && stable);
                }

                // S1-12b. The D-pad along the rows: from Save right through New, Decks…, Copy, Import / Export, Back; row 2 from Sort,
                // skipping the dimmed three in free play. And a screenshot with the frame on Build around card (campaign).
                {
                    var lines = new List<string>();
                    bool ok = true;
                    foreach (var campaign in new[] { false, true })
                    {
                        if (campaign) yield return OpenCampaignEditor2(); else yield return OpenSaved(padDeck, mainCards);
                        foreach (var (from, want) in new[]
                                 {
                                     ("t:save", new[] { "t:new", "t:decks", "t:copy", "t:files", "t:back" }),
                                     ("t:sort", campaign ? new[] { "t:hand", "t:recipe", "t:build", "t:autofix", "t:clear" } : new[] { "t:hand", "t:clear" }),
                                 })
                        {
                            yield return FrameOn(TopKey(from));
                            string start = FKey();
                            var seen = new List<string>();
                            foreach (var unused in want) { yield return Press(GamepadButton.DpadRight); yield return k.Frames(1); seen.Add(FKey()); }
                            bool good = start == from && seen.SequenceEqual(want);
                            lines.Add($"{(campaign ? "campaign" : "free")} {start} → {string.Join(" → ", seen)}{(good ? "" : " (WANTED " + string.Join(" → ", want) + ")")}");
                            ok &= good;
                        }
                        if (campaign)
                        {
                            yield return FrameOn(TopKey("t:build"));
                            yield return k.Frames(3);
                            yield return new WaitForEndOfFrame();
                            var path = Path.Combine(k.Folder, $"redesign-pad-bar-{Screen.width}x{Screen.height}.png");
                            ScreenCapture.CaptureScreenshot(path);
                            shots.Add(path);
                            yield return k.Frames(2);
                        }
                    }
                    report($"S1-12b. the D-pad along the bar: {string.Join("; ", lines)}", ok);
                }

                // S1-12c. Every bar button's job by pad: the frame on t:<id>, A (the virtual mouse's click), then B for a panel.
                {
                    var notes = new List<string>();
                    IEnumerator Job(string id, Func<bool> done, bool panel = false, Action? after = null)
                    {
                        yield return FrameOn(TopKey("t:" + id));
                        bool on = FKey() == "t:" + id;
                        yield return Press(GamepadButton.South);
                        yield return k.Frames(4);
                        bool ok = on && done();
                        notes.Add($"{id} {(ok ? "ok" : on ? "FAIL" : $"FAIL (frame on {FKey()}, modal \"{_editor.DebugPadModal}\", a Picker {Picker.AnyOpen} {Picker.DebugSpecId}, leave question {_editor.DebugLeaveDialogOpen}, status \"{Short(Status())}\")")}");
                        if (_editor.DebugLeaveDialogOpen) _editor.DebugLeaveAnswer("discard"); // (New asks first with unsaved changes: that's its job too)
                        if (Picker.AnyOpen) Picker.Close();
                        for (int i = 0; i < 3 && _editor.DebugNameDialogOpen; i++) { yield return Press(GamepadButton.East); yield return k.Frames(2); } // (a build's Save as)
                        if (Picker.AnyOpen) Picker.Close();
                        for (int i = 0; i < 3 && panel && (_editor.DebugFilesMenuOpen || _editor.DebugNameMenuOpen || _editor.DebugBanMenuOpen || _editor.DebugBrowserOpen || _editor.TestHandOpen); i++)
                        { yield return Press(GamepadButton.East); yield return k.Frames(2); }
                        after?.Invoke();
                        yield return Settle();
                    }
                    yield return OpenSaved(padDeck, mainCards);
                    int c0 = Count(DeckSection.Main);
                    yield return FrameOn(Result(blue));
                    yield return Press(GamepadButton.South);
                    yield return Settle();
                    yield return Job("undo", () => Count(DeckSection.Main) == c0);
                    yield return Job("redo", () => Count(DeckSection.Main) == c0 + 1);
                    yield return Job("save", () => !_editor.DebugDirty);
                    var order0 = string.Join(",", _editor.DebugDeck.deck.Main);
                    yield return Job("sort", () => string.Join(",", _editor.DebugDeck.deck.Main) != order0 || Status().StartsWith("Sorted") || _editor.DebugDirty);
                    yield return Job("hand", () => _editor.TestHandOpen, panel: true);
                    yield return Job("decks", () => _editor.DebugBrowserOpen, panel: true);
                    yield return Job("files", () => _editor.DebugFilesMenuOpen, panel: true);
                    yield return Job("namemenu", () => _editor.DebugNameMenuOpen, panel: true);
                    yield return Job("banlist", () => _editor.DebugBanMenuOpen, panel: true);
                    yield return Job("save", () => !_editor.DebugDirty);
                    yield return Job("copy", () => _editor.CurrentDeckName == padDeck + " (copy)" && File.Exists(PadDeckFile(padDeck + " (copy)")));
                    SetDeck(mainCards.Take(3));
                    yield return Settle();
                    yield return Job("clear", () => Count(DeckSection.Main) == 0);
                    _editor.DebugSaveUnchanged();
                    yield return Job("new", () => (_editor.CurrentDeckName != padDeck + " (copy)" && Count(DeckSection.Main) == 0) || _editor.DebugLeaveDialogOpen);
                    yield return OpenCampaignEditor2();
                    yield return Job("recipe", () => Picker.DebugSpecId == "editor.recipe" || _editor.DebugRecipeMenuOpen);
                    yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                    string s0 = Status();
                    yield return Job("build", () => Status() != s0);
                    string s1 = Status();
                    yield return Job("autofix", () => Status() != s1);
                    _editor.Close(); // (nothing saved: Close leaves the campaign deck as it was on disk)
                    if (File.Exists(PadDeckFile(padDeck + " (copy)"))) { File.Delete(PadDeckFile(padDeck + " (copy)")); _library.Refresh(); }
                    report($"S1-12c. every bar button's job by pad (frame on t:<id>, A): {string.Join(", ", notes)}", notes.Count == 16 && notes.All(n => n.EndsWith(" ok")));
                }

                // S1-13. The new panels by pad: A opens, the frame is trapped, B closes, the frame back on its opener; the questions start on Cancel.
                {
                    // (Export by pad uses the clipboard: the owner's text is put back however this ends, a throw included: the steps
                    // run flattened, so an exception in any of them unwinds through the finally. Only text can be kept.)
                    var clip0 = GUIUtility.systemCopyBuffer;
                    IEnumerator Steps()
                    {
                        var lines = new List<string>();
                        bool ok = true;
                        yield return OpenSaved(padDeck, mainCards);
                        // The Import / Export menu.
                        {
                            yield return FrameOn(TopKey("t:files"));
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugFilesMenuOpen, 10);
                            yield return k.Frames(3);
                            bool startIn = InModal("FilesMenu");
                            var seen = new List<string>();
                            bool trapped = false;
                            yield return Moves("FilesMenu", seen, t => trapped = t);
                            yield return Press(GamepadButton.East);
                            yield return Settle();
                            bool back = !_editor.DebugFilesMenuOpen && FKey() == "t:files";
                            // Export by pad: down to its row, A.
                            yield return FrameOn(TopKey("t:files"));
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugFilesMenuOpen, 10);
                            yield return k.Frames(3);
                            var exportAt = _editor.DebugFilesRowOnScreen("export");
                            yield return DownTo(cur => cur != null && exportAt is Vector2 e && Vector2.Distance(Centre(cur), e) < 2f);
                            yield return Press(GamepadButton.South);
                            yield return k.Frames(4);
                            bool exported = GUIUtility.systemCopyBuffer == DeckCodes.ToYdke(_editor.DebugDeck.deck) && !_editor.DebugFilesMenuOpen;
                            GUIUtility.systemCopyBuffer = clip0;
                            yield return Settle();
                            lines.Add($"Import / Export: the frame in it {startIn}, moves stay ({trapped}: {string.Join(", ", seen)}), B back on {FKey()} ({back}); Export by pad {exported}");
                            ok &= startIn && trapped && back && exported;
                        }
                        // The name menu, then Delete deck… : the question starts on Cancel, B cancels, the frame back on t:namemenu; then deletes.
                        {
                            yield return FrameOn(TopKey("t:namemenu"));
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugNameMenuOpen, 10);
                            yield return k.Frames(3);
                            bool menuIn = InModal("NameMenu");
                            var seenM = new List<string>();
                            bool trappedM = false;
                            yield return Moves("NameMenu", seenM, t => trappedM = t);
                            yield return Press(GamepadButton.East);
                            yield return Settle();
                            bool menuBack = !_editor.DebugNameMenuOpen && FKey() == "t:namemenu";
                            string menuKey = $"{FKey()} (menu open {_editor.DebugNameMenuOpen}; seen {string.Join(", ", seenM)}; events {string.Join(" | ", _editor.DebugPadEvents)})";
                            yield return FrameOn(TopKey("t:namemenu"));
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugNameMenuOpen, 10);
                            yield return k.Frames(3);
                            yield return DownTo(cur => cur != null && cur.name == "DeleteItem");
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugQuestion != null, 10);
                            yield return k.Frames(3);
                            string first = LabelOf(PadFocus.Current);
                            var seenQ = new List<string>();
                            bool trappedQ = false;
                            yield return Moves("Question", seenQ, t => trappedQ = t);
                            yield return Press(GamepadButton.East);
                            yield return Settle();
                            bool kept = _editor.DebugQuestion == null && File.Exists(PadDeckFile(padDeck));
                            string backKey = FKey();
                            yield return FrameOn(TopKey("t:namemenu"));
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugNameMenuOpen, 10);
                            yield return k.Frames(3);
                            yield return DownTo(cur => cur != null && cur.name == "DeleteItem");
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugQuestion != null, 10);
                            yield return k.Frames(3);
                            yield return Press(GamepadButton.DpadLeft);
                            string onAct = LabelOf(PadFocus.Current);
                            yield return Press(GamepadButton.South);
                            yield return Settle();
                            bool deleted = !File.Exists(PadDeckFile(padDeck)) && _editor.DebugQuestion == null;
                            lines.Add($"name menu: the frame in it {menuIn}, moves stay ({trappedM}), B back on {menuKey} ({menuBack}); Delete deck… asks with the frame on \"{first}\", moves stay ({trappedQ}: {string.Join(", ", seenQ)}), B keeps the file ({kept}) and the frame goes back to {backKey}; Left to \"{onAct}\", A deletes ({deleted})");
                            ok &= menuIn && trappedM && menuBack && first == "Cancel" && trappedQ && kept && backKey == "t:namemenu" && onAct == "Delete deck" && deleted;
                        }
                        // The label dialog from the name menu.
                        {
                            yield return OpenSaved(padDeck, mainCards);
                            yield return FrameOn(TopKey("t:namemenu"));
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugNameMenuOpen, 10);
                            yield return k.Frames(3);
                            yield return DownTo(cur => cur != null && cur.name == "LabelItem");
                            yield return Press(GamepadButton.South);
                            yield return Until(() => _editor.DebugLabelDialogOpen, 10);
                            yield return k.Frames(3);
                            bool inDialog = InModal("LabelDialog");
                            int used = 0;
                            for (int i = 0; i < 4 && _editor.DebugLabelDialogOpen; i++) { yield return Press(GamepadButton.East); used++; yield return k.Frames(2); }
                            yield return Settle();
                            yield return k.Frames(2);
                            bool back = !_editor.DebugLabelDialogOpen && FKey() == "t:namemenu" && _editor.DebugDeck.deck.Note("label") == "";
                            lines.Add($"label dialog: the frame in it {inDialog}; B {used} times closes it, nothing set, the frame back on {FKey()} ({back})");
                            ok &= inDialog && back && used <= 2;
                        }
                        // The Clear deck question from the Deck menu (12 cards).
                        {
                            SetDeck(mainCards);
                            yield return Settle();
                            yield return MenuRow("Clear deck");
                            yield return Until(() => _editor.DebugQuestion != null, 10);
                            yield return k.Frames(3);
                            string first = LabelOf(PadFocus.Current);
                            bool inQ = InModal("Question");
                            yield return Press(GamepadButton.East);
                            yield return Settle();
                            bool kept = _editor.DebugQuestion == null && Count(DeckSection.Main) == 12;
                            yield return MenuRow("Clear deck");
                            yield return Until(() => _editor.DebugQuestion != null, 10);
                            yield return k.Frames(3);
                            yield return Press(GamepadButton.DpadLeft);
                            yield return Press(GamepadButton.South);
                            yield return Settle();
                            bool cleared = _editor.DebugQuestion == null && Count(DeckSection.Main) == 0;
                            lines.Add($"Clear deck (Deck menu, 12 cards): the question with the frame on \"{first}\" ({inQ}), B keeps them ({kept}); Left, A clears ({cleared})");
                            ok &= first == "Cancel" && inQ && kept && cleared;
                        }
                        report($"S1-13. the new panels by pad: {string.Join("; ", lines)}", ok);
                    }
                    var flat = FlatCoroutine(Steps());
                    try { while (flat.MoveNext()) yield return flat.Current; }
                    finally { GUIUtility.systemCopyBuffer = clip0; }
                }

                // S1-14. Under each new panel, Y, LB, RB, View and Start act on nothing: no favourite, no page, no More, no Deck menu.
                // (JAK-115 6: a guard on the outcome, not on one switch. Two guards block these buttons: PadButton's modal rule
                // (DeckEditor.Pad, the `swallow` mutant takes it away) and each handler's own Modal test (ControllerFavorite, the
                // paging, More, the Deck menu in DeckEditor.cs / .Keys.cs). With `swallow` alone the second still holds, so this row
                // passes under `swallow` by design; it fails only when both go. A switch that would make it fail: `swallow:all`,
                // `swallow` plus the handlers' Modal test (part 2D, DeckEditor.cs and DeckEditor.Pad.cs). The row is no mutant's.)
                {
                    var lines = new List<string>();
                    bool ok = true;
                    foreach (var (what, open, isOpen) in new (string, Func<IEnumerator>, Func<bool>)[]
                             {
                                 ("Import / Export", () => FrameOn(TopKey("t:files")).Concat(Press(GamepadButton.South)), () => _editor.DebugFilesMenuOpen),
                                 ("the name menu", () => FrameOn(TopKey("t:namemenu")).Concat(Press(GamepadButton.South)), () => _editor.DebugNameMenuOpen),
                                 ("the label dialog", () => FrameOn(TopKey("t:namemenu")).Concat(Press(GamepadButton.South)).Concat(Until(() => _editor.DebugNameMenuOpen, 10))
                                     .Concat(DownTo(cur => cur != null && cur.name == "LabelItem")).Concat(Press(GamepadButton.South)), () => _editor.DebugLabelDialogOpen),
                                 ("the Delete question", () => FrameOn(TopKey("t:namemenu")).Concat(Press(GamepadButton.South)).Concat(Until(() => _editor.DebugNameMenuOpen, 10))
                                     .Concat(DownTo(cur => cur != null && cur.name == "DeleteItem")).Concat(Press(GamepadButton.South)), () => _editor.DebugQuestion?.id == "delete"),
                                 ("the Clear question", () => MenuRow("Clear deck"), () => _editor.DebugQuestion?.id == "clear"),
                             })
                    {
                        yield return OpenSaved(padDeck, mainCards);
                        _editor.DebugSearch("");
                        yield return Settle();
                        yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0))); // the left card: its favourite
                        bool fav0 = _editor.DebugSelectedFavorite;
                        int page0 = _editor.ResultsPage;
                        yield return open();
                        yield return Until(isOpen, 10);
                        yield return k.Frames(3);
                        bool opened = isOpen();
                        if (_editor.DebugLabelDialogOpen) { yield return Press(GamepadButton.East); yield return k.Frames(2); } // (B leaves its field first: the buttons then are no letters)
                        foreach (var b in new[] { GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.Select, GamepadButton.Start })
                        { yield return Press(b); yield return k.Frames(2); }
                        yield return k.Frames(3);
                        bool fav1 = _editor.DebugSelectedFavorite, more = _editor.DebugMoreOpen, deckMenu = Picker.AnyOpen && Picker.DebugSpecId == "editor.deck";
                        int page1 = _editor.ResultsPage;
                        bool still = isOpen();
                        bool good = opened && fav1 == fav0 && page1 == page0 && !more && !deckMenu && still;
                        lines.Add($"{what}: opened {opened}, favourite {fav0}->{fav1}, page {page0}->{page1}, More {more}, Deck menu {deckMenu}, still open {still}");
                        ok &= good;
                        if (Picker.AnyOpen) Picker.Close();
                        if (_editor.DebugMoreOpen) _editor.DebugToggleMore();
                        for (int i = 0; i < 4 && (isOpen() || _editor.DebugNameMenuOpen); i++) { yield return Press(GamepadButton.East); yield return k.Frames(2); }
                        yield return Settle();
                    }
                    if (File.Exists(PadDeckFile(padDeck))) { File.Delete(PadDeckFile(padDeck)); _library.Refresh(); }
                    report($"S1-14. nothing under the new panels: {string.Join("; ", lines)}", ok);
                }
            }

            // ---- S1-15 (fix round 5): the name menu's off rows are no controller targets, keep their reason, and a click on one keeps the menu (names:offpad)
            {
                var builtIn = _library.Names.FirstOrDefault(n => !_library.IsOwn(n) && !_library.IsCampaign(n));
                yield return OpenEditor(builtIn);
                yield return Settle();
                yield return FrameOn(TopKey("t:namemenu"));
                yield return Press(GamepadButton.South);
                yield return Until(() => _editor.DebugNameMenuOpen, 10);
                yield return k.Frames(3);
                bool opened = _editor.DebugNameMenuOpen;
                bool item = _editor.DebugPadPart("modal").Any(i => i.rt != null && i.rt.name == "DeleteItem");
                var seen = new List<string>();
                for (int i = 0; i < 8; i++)
                {
                    yield return Press(GamepadButton.DpadDown);
                    yield return k.Frames(1);
                    seen.Add(PadFocus.Current != null ? PadFocus.Current.name : "none");
                }
                var del = _editor.DebugPadModalRoot?.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "DeleteItem");
                string tip = del != null ? del.GetComponent<TipOnHover>()?.Body ?? "" : "";
                bool noHover = del != null && del.GetComponent<UiHover>() == null;
                bool keptOpen = false;
                if (del != null)
                {
                    var at = Centre(del);
                    k.Mouse(at, false, false); yield return k.Frames(2);
                    k.Mouse(at, true, false); yield return k.Frames(2);
                    k.Mouse(at, false, false); yield return k.Frames(3);
                    keptOpen = _editor.DebugNameMenuOpen && _editor.DebugQuestion == null;
                    k.Mouse(k.Park, false, false);
                    yield return k.Frames(2);
                }
                for (int i = 0; i < 3 && _editor.DebugNameMenuOpen; i++) { yield return Press(GamepadButton.East); yield return k.Frames(2); }
                yield return Settle();
                report($"S1-15. a built-in deck's name menu by pad (opened {opened}): Delete deck… is no pad item ({!item}) and Down never frames it ({string.Join(", ", seen)}); its reason is still its tooltip (\"{tip}\"); it has no hover ({noHover}); a click on it keeps the menu open ({keptOpen})",
                    builtIn != null && opened && !item && !seen.Contains("DeleteItem") && tip == "Built-in decks can't be deleted (only your own decks in mods/decks)." && noHover && keptOpen);
            }

            // ---- S1-16 (fix round 6): Right held along a bar row walks it and stops at its end (the repeat never leaves the bar); a fresh
            // press at the end leaves it as before (barrow:hold)
            {
                yield return OpenEditor();
                yield return Settle();
                var lines = new List<string>();
                bool ok = true;
                foreach (var (from, end) in new[] { ("t:save", "t:back"), ("t:sort", "t:clear") })
                {
                    yield return FrameOn(TopKey(from));
                    string start = FKey();
                    var held = new List<string>();
                    k.State(new GamepadState().WithButton(GamepadButton.DpadRight));
                    for (var until = Time.realtimeSinceStartup + 2.5f; Time.realtimeSinceStartup < until;)
                    {
                        yield return null;
                        if (held.Count == 0 || held[held.Count - 1] != FKey()) held.Add(FKey());
                    }
                    k.State(new GamepadState());
                    yield return k.Frames(3);
                    string afterHold = FKey();
                    yield return Press(GamepadButton.DpadRight);
                    yield return k.Frames(3);
                    string afterPress = FKey();
                    bool good = start == from && held.All(x => x.StartsWith("t:")) && afterHold == end && afterPress != end && !afterPress.StartsWith("t:");
                    lines.Add($"{from}: held Right {string.Join(" → ", held)}, stopped on {afterHold}; a fresh press to {afterPress}");
                    ok &= good;
                }
                report($"S1-16. Right held along a bar row stops at its end, a fresh press there leaves the bar: {string.Join("; ", lines)}", ok);
            }

            yield return OpenEditor();
            // ---- S2-2 (JAK-88 stage 2, EDITOR-REDESIGN-SPEC 4.1, grid:column): the d-pad across rows of different pitch -------------
            // Main 40 is 12 large tiles a row (its last row Main 36 to 39), Extra small ones 15 a row: Down from Main 39 (centre x 679)
            // frames Extra 4 (705), the nearest in x, not Extra 3 (the same column index, 639); Up goes back to Main 39.
            {
                yield return OpenEditor();
                SetDeck(Times(mains, 2).Take(40).Concat(extras.Select(c => c.Code)));
                yield return Settle();
                string main39 = _editor.DebugPadDeckKey(DeckSection.Main, 39), extra4 = _editor.DebugPadDeckKey(DeckSection.Extra, 4);
                yield return FrameOn(DeckView(DeckSection.Main, 39));
                string from = FKey();
                yield return Press(GamepadButton.DpadDown);
                yield return Settle();
                string down = FKey();
                yield return Press(GamepadButton.DpadUp);
                yield return Settle();
                string up = FKey();
                report($"S2-2. the d-pad across rows: from {from} (Main 39) Down frames {down} (want Extra 4, {extra4}), Up frames {up} (want {main39})",
                    extras.Count >= 5 && from == main39 && down == extra4 && up == main39);
            }

            // ---- S2-2b (4.1, risk 3): the frame's landing across sections after the last copy of a section goes ------------------------
            // Main 40 (large, its last row Main 36 to 39) and one Extra card: A on that Extra copy takes it out, Extra is empty, and the
            // frame lands on Main's last row on the tile nearest in x (Main 36). (Note: `grid:column`'s half in DeckEditor.Pad.cs, the
            // landing, can't make this fail: the frame only crosses sections when the section it left is empty, so the removed copy was
            // its index 0, and index 0's column and the nearest x pick the same tile. The row guards the landing itself.)
            {
                yield return OpenEditor();
                SetDeck(Times(mains, 2).Take(40).Append(extras[0].Code));
                yield return Settle();
                string main36 = _editor.DebugPadDeckKey(DeckSection.Main, 36);
                yield return FrameOn(DeckView(DeckSection.Extra, 0));
                yield return Press(GamepadButton.South);
                yield return Settle();
                report($"S2-2b. the last Extra copy taken out by A: Extra {Count(DeckSection.Extra)}, the frame lands on {FKey()} (want Main 36, {main36})",
                    Count(DeckSection.Extra) == 0 && FKey() == main36);
            }

            // ---- 4.10: the frame on the bot test's Cancel goes to Play when Cancel hides (p:cancel to p:play) -------------------------
            {
                yield return OpenEditor();
                SetDeck(Times(mains, 2).Take(40));
                yield return Settle();
                _editor.DebugSetup(null, runTest: true, testHand: false);
                RectTransform? PanelKey(string key) => _editor.DebugPadPart("panel").FirstOrDefault(i => i.key == key).rt;
                yield return Until(() => PanelKey("p:cancel") != null, 120);
                var cancel = PanelKey("p:cancel");
                yield return FrameOn(cancel);
                string on = FKey();
                yield return Press(GamepadButton.South);
                yield return Until(() => PanelKey("p:cancel") == null, 120);
                yield return Settle();
                yield return k.Frames(3);
                report($"4.10. the bot test running, the frame on {on}; A cancels, Cancel hides ({PanelKey("p:cancel") == null}) and the frame moves to {FKey()} (want p:play)",
                    cancel != null && on == "p:cancel" && PanelKey("p:cancel") == null && FKey() == "p:play");
            }

            // ---- Review H (4.2, 2D's fix): pad A on "No ban list ▼" opens the ban menu; a list picked, the frame is on a live item ------
            // (the ban list box, t:banlist), never on the chip, which no longer acts once a real list is picked.
            {
                yield return OpenEditor();
                _editor.DebugBanlist(b => b.Name == Banlist.None.Name);
                SetDeck(Times(mains, 2).Take(40));
                yield return Settle();
                var chipItem = _editor.DebugPadPart("middle").FirstOrDefault(i => i.key == "x:legal").rt;
                string chipWords = _editor.DebugLegalChip?.text ?? "";
                yield return FrameOn(chipItem);
                string onChip = FKey();
                yield return Press(GamepadButton.South);
                yield return Until(() => _editor.DebugBanMenuOpen, 10);
                bool opened = _editor.DebugBanMenuOpen;
                yield return Press(GamepadButton.DpadDown);
                yield return Press(GamepadButton.South);
                yield return Until(() => !_editor.DebugBanMenuOpen, 10);
                yield return Settle();
                yield return k.Frames(3);
                string after = FKey();
                bool live = PadFocus.Current != null && PadFocus.Current.gameObject.activeInHierarchy;
                report($"H. \"{chipWords}\" by pad: the frame on {onChip}, A opens the ban menu ({opened}); a list picked ({_editor.BanlistName}), the frame is on {after} (live {live}), the chip now \"{_editor.DebugLegalChip?.text}\"",
                    chipItem != null && onChip == "x:legal" && opened && !_editor.DebugBanMenuOpen && after == "t:banlist" && live && _editor.BanlistName != Banlist.None.Name);
            }

            // ---- S2-14 (4.12, hints:both): only the hints for the last input: the mouse's (help lines, keys line), or the pad's line ---
            {
                yield return OpenEditor();
                yield return Settle();
                bool HelpDrawn() => _editor.PadRoot != null && _editor.PadRoot.GetComponentsInChildren<Text>().Any(t => t.gameObject.activeInHierarchy && t.color.a > 0.1f && t.text.StartsWith("Click a card to see it.", StringComparison.Ordinal));
                bool KeysDrawn() => _editor.PadRoot != null && _editor.PadRoot.GetComponentsInChildren<Text>().Any(t => t.gameObject.activeInHierarchy && t.color.a > 0.1f && t.text.StartsWith("Enter add", StringComparison.Ordinal));
                var centre = new Vector2(Screen.width / 2f, Screen.height / 2f);
                k.Mouse(centre, false, false);
                yield return k.Frames(2);
                k.Mouse(centre + new Vector2(30, 20), false, false);
                yield return k.Frames(4);
                var mouseHints = _editor.DebugHints;
                bool mouseHelp = HelpDrawn(), mouseKeys = KeysDrawn();
                bool padUpAfterMouse = ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive;
                yield return Press(GamepadButton.DpadRight);
                yield return Settle();
                yield return k.Frames(3);
                var padHints = _editor.DebugHints;
                bool padHelp = HelpDrawn(), padKeys = KeysDrawn();
                bool padLine = ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive && ControllerSupport.DebugLegend.Length > 0;
                report($"S2-14. after a mouse move: help {mouseHints.help} (drawn {mouseHelp}), keys line {mouseHints.keysLine} (drawn {mouseKeys}), pad line {mouseHints.padLegend} (controller up {padUpAfterMouse}); "
                       + $"after a pad press: help {padHints.help} (drawn {padHelp}), keys line {padHints.keysLine} (drawn {padKeys}), pad line {padHints.padLegend} (\"{Short(ControllerSupport.DebugLegend)}\")",
                    mouseHints.help && mouseHints.keysLine && !mouseHints.padLegend && mouseHelp && mouseKeys && !padUpAfterMouse
                    && !padHints.help && !padHints.keysLine && padHints.padLegend && !padHelp && !padKeys && padLine);
                k.Mouse(k.Park, false, false);
                yield return k.Frames(2);
            }

            // ---- 92. Reachability tour: every clickable in the top bar, the search and filters and the left panel, by moves -----------
            {
                // Four copies of a card (a problem line naming it: a link in the middle) and a change just made (its message's Undo).
                SetDeck(new[] { PbCeltic, PbCeltic, PbCeltic, PbCeltic, PbBlueEyes });
                _editor.DebugSearch("");
                yield return Settle();
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(4)));
                yield return Press(GamepadButton.South);
                yield return Settle();
                yield return k.Frames(2);
                var targets = new List<(string part, RectTransform rt, string label)>();
                foreach (var part in new[] { "top", "search", "panel", "middle" })
                    foreach (var (key, rt) in _editor.DebugPadPart(part)) targets.Add((part, rt, LabelOf(rt).Length > 0 ? LabelOf(rt) : key));
                var reached = new HashSet<RectTransform>();
                var queue = new Queue<RectTransform>();
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                if (PadFocus.Current is RectTransform start) { reached.Add(start); queue.Enqueue(start); }
                int gridCards = 0, probes = 0, misses = 0;
                var dirs = new[] { GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight };
                while (queue.Count > 0 && probes < 700)
                {
                    var from = queue.Dequeue();
                    foreach (var dir in dirs)
                    {
                        if (from == null) break;
                        PadFocus.FocusOn(from);
                        yield return null;
                        if (PadFocus.Current != from) { if (from.gameObject.activeInHierarchy) misses++; break; }
                        k.State(new GamepadState().WithButton(dir));
                        yield return null;
                        k.State(new GamepadState());
                        yield return null;
                        yield return null;
                        probes++;
                        var now = PadFocus.Current;
                        if (now == null || reached.Contains(now)) continue;
                        bool grid = _editor.DebugPadGridKeys().Contains(FKey());
                        reached.Add(now);
                        // (Grids: entered once each way, not walked: their own moves have rows of their own.)
                        if (grid && gridCards++ > 6) continue;
                        queue.Enqueue(now);
                    }
                }
                // (A target gone by the end, the change message's Undo once it fades, isn't missed: it's no longer there to reach.)
                var still = new HashSet<RectTransform>(new[] { "top", "search", "panel", "middle" }.SelectMany(p => _editor.DebugPadPart(p)).Select(i => i.rt));
                var missed = targets.Where(t => !reached.Contains(t.rt) && t.rt != null && still.Contains(t.rt)).Select(t => $"{t.part}:{t.label}").ToList();
                int middle = targets.Count(t => t.part == "middle"), middleReached = targets.Count(t => t.part == "middle" && reached.Contains(t.rt));
                report($"92. reachability tour: {targets.Count} clickables in the top bar, the search, the left panel and the middle ({targets.Count(t => t.part == "top")} / {targets.Count(t => t.part == "search")} / {targets.Count(t => t.part == "panel")} / {middle}, {middleReached} of the middle reached), {targets.Count - missed.Count} reached or gone, by D-pad moves from the start ({probes} moves, {misses} probes the frame couldn't be put on)"
                       + (missed.Count > 0 ? $"; MISSED {string.Join(", ", missed)}" : ""),
                    targets.Count > 40 && middle > 0 && missed.Count == 0 && misses == 0);
            }

            // ---- 93. A text field: A opens the on-screen keyboard (C4a; it was "the keyboard" before), typing refilters, Start keeps, B restores -----
            {
                var field = _editor.DebugSearchField;
                _editor.DebugSearch("");
                yield return FrameOn((RectTransform)field.transform);
                string fieldContext = _editor.DebugPadContext, fieldLegend = ControllerSupport.DebugLegend;
                yield return Press(GamepadButton.South);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                bool took = PadKeyboard.IsOpen && !field.isFocused;
                int before = _editor.DebugResults.Count;
                foreach (var ch in "celtic g")
                {
                    InputSystem.QueueTextEvent(k.Keys, ch); // a physical keyboard types into the overlay
                    yield return k.Frames(2);
                }
                string typed = field.text;
                int after = _editor.DebugResults.Count;
                string typingLegend = ControllerSupport.DebugLegend;
                yield return Press(GamepadButton.East); // B: cancel, the text the field had comes back
                yield return k.Frames(2);
                bool leftByB = !PadKeyboard.IsOpen && field.text == "" && PadFocus.Current == (RectTransform)field.transform && _editor.IsOpen && _editor.DebugResults.Count == before;
                yield return Press(GamepadButton.South);
                yield return Until(() => PadKeyboard.IsOpen, 10);
                InputSystem.QueueTextEvent(k.Keys, 'x');
                yield return k.Frames(2);
                yield return Press(GamepadButton.Start); // Start: done, the text stays, the frame is back on the field
                yield return k.Frames(2);
                bool kept = !PadKeyboard.IsOpen && field.text == "x" && PadFocus.Driving && PadFocus.Current == (RectTransform)field.transform && PadFocus.DebugFrameRect != null;
                report($"93. a text field: framed it says \"{Short(fieldLegend)}\" ({fieldContext}); A opens the on-screen keyboard ({took}); typed \"{typed}\" on the test keyboard refilters ({before} -> {after} results), hints \"{Short(typingLegend)}\"; B restores the text ({leftByB}); Start keeps \"x\" and the frame returns to the field ({kept}, now {FKey()})",
                    fieldContext == "Field" && fieldLegend.Contains("on-screen keyboard") && took && typed == "celtic g" && after < before && after > 0
                    && typingLegend.Contains("backspace") && leftByB && kept);
                _editor.DebugSearch("");
            }

            // ---- 94. The Cursor style in the editor: the pointer, the d-pad jumps by Snap, the editor's own hints (old row 17) -------
            {
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0))); // (the editor's focus on a card on this page: its ring)
                PadSettings.Style = PadStyle.Cursor;
                yield return k.Frames(3);
                var from = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                _controller.DebugMoveTo(from);
                yield return k.Frames(3);
                var expect = k.ExpectSnap(from, Vector2.right);
                yield return Press(GamepadButton.DpadRight);
                yield return k.Frames(2);
                var got = _controller.CursorPosition;
                var legend = ControllerSupport.DebugLegend;
                bool pointer = !PadFocus.Owns && ControllerSupport.DebugCursorShown && PadFocus.DebugFrameRect == null;
                report($"94. the Cursor style in the editor: the pointer ({pointer}), the d-pad jumps by Snap ({got} vs {expect}), the ring drawn ({_editor.DebugRing != null}), the hints \"{Short(legend)}\"",
                    pointer && Vector2.Distance(got, expect) < 0.5f && expect != from && legend.StartsWith("A  look") && _editor.DebugRing != null);
                PadSettings.Style = PadStyle.Highlight;
                yield return k.Frames(2);
            }

            // ---- 95. The pad unplugged lets go of the frame; the mouse moved, then the pad, brings it back on the same card -----------
            {
                yield return OpenEditor();
                var view = _editor.DebugPadView(_editor.DebugPadResultKey(3));
                yield return FrameOn(view);
                string was = FKey();
                // A real pad attached too would become the current one once the test pad is removed: then the test pad is switched
                // off instead (PadFocus treats a disabled current pad as gone), and it stays the current one.
                int pads = Gamepad.all.Count;
                bool removePath = pads <= 1;
                if (removePath) InputSystem.RemoveDevice(k.Pad); else InputSystem.DisableDevice(k.Pad);
                yield return k.Frames(4);
                bool precondition = removePath ? Gamepad.current == null : Gamepad.current == k.Pad && !k.Pad.enabled;
                bool gone = precondition && !PadFocus.Driving && PadFocus.DebugFrameRect == null && _editor.DebugRing != null;
                if (removePath) InputSystem.AddDevice(k.Pad); else InputSystem.EnableDevice(k.Pad);
                k.Pad.MakeCurrent();
                yield return k.Frames(3);
                yield return Engage();
                yield return k.Frames(2);
                string back = FKey();
                report($"95a. the pad unplugged ({(removePath ? "the test pad removed: no other pad attached" : $"{pads} pads attached: the test pad switched off, still the current one")}): the frame goes ({gone}: driving {PadFocus.Driving}, the white ring back); plugged in, a press brings it back on {back} (was {was})", gone && back == was);
                k.Mouse(k.Park + new Vector2(300, 200), false, false);
                yield return k.Frames(2);
                k.Mouse(k.Park + new Vector2(340, 240), false, false);
                yield return k.Frames(4);
                bool hidden = PadFocus.DebugFrameRect == null && !PadFocus.Driving && _editor.DebugRing != null;
                yield return Press(GamepadButton.DpadDown);
                yield return k.Frames(3);
                report($"95b. the mouse moved: the frame hides and the ring shows ({hidden}); the D-pad brings the frame back on the same card ({FKey()}, was {was}) without moving it",
                    hidden && FKey() == was && PadFocus.DebugFrameRect != null);
                k.Mouse(k.Park, false, false);
                yield return k.Frames(2);
            }

            // ---- 96. Allocations: PadFocus's whole frame on the editor at rest and held at an edge are 0; a step's pad path is 0 ------------
            // (Exact: 5000 calls with the collector off, the median of five, PadAllocPerCall. A step's pad path is measured as PadMove
            // with the editor's own detail redraw left out (DebugPadNoSync), the items listed afresh each call as a new frame would;
            // the detail redraw a step costs, the keyboard arrows' too, is measured and logged, not asserted.)
            {
                yield return OpenEditor();
                SetDeck(new[] { PbCeltic, PbBlueEyes, PbCeltic, third.Code });
                _editor.DebugSearch("");
                _editor.DebugPage(0);
                yield return Settle();
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                var focus = FindFirstObjectByType<PadFocus>();
                var focusUpdate = (Action)Delegate.CreateDelegate(typeof(Action), focus, typeof(PadFocus).GetMethod("Update", F)!);
                var focusLate = (Action)Delegate.CreateDelegate(typeof(Action), focus, typeof(PadFocus).GetMethod("LateUpdate", F)!);
                var supportUpdate = (Action)Delegate.CreateDelegate(typeof(Action), _controller, typeof(ControllerSupport).GetMethod("Update", F)!);
                var de = typeof(DeckEditor);
                T Make<T>(string name) where T : Delegate => (T)Delegate.CreateDelegate(typeof(T), _editor, de.GetMethod(name, F)!);
                var padMove = Make<Func<Vector2Int, bool, bool>>("PadMove");
                var focusResult = Make<Action<CardInfo, bool>>("FocusResult");
                long probe = -1, rest = -1, restSupport = -1, held = -1, stepResults = -1, stepDeck = -1, detail = -1;
                yield return PadAllocPerCall(() => { DebugSink = new byte[64]; }, v => probe = v);
                // At rest on a result: PadFocus's Update and LateUpdate (Validate, the frame, the marker) and the editor's own path.
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(12)));
                yield return k.Frames(10);
                yield return PadAllocPerCall(() => { focusUpdate(); focusLate(); _editor.DebugPadFrame(); }, v => rest = v);
                yield return PadAllocPerCall(supportUpdate, v => restSupport = v);
                // (ControllerSupport's parts on their own, on record: its hint line, the strip's place, the virtual mouse's state.)
                var supportParts = new List<string>();
                {
                    var cs = typeof(ControllerSupport);
                    var showLegend = (Action)Delegate.CreateDelegate(typeof(Action), _controller, cs.GetMethod("ShowLegend", F)!);
                    var placeLegend = (Action)Delegate.CreateDelegate(typeof(Action), _controller, cs.GetMethod("PlaceLegend", F)!);
                    var send = (Action<bool, bool>)Delegate.CreateDelegate(typeof(Action<bool, bool>), _controller, cs.GetMethod("Send", F)!);
                    foreach (var (name, act) in new (string, Action)[] { ("ShowLegend", showLegend), ("PlaceLegend", placeLegend), ("Send", () => send(false, false)) })
                    {
                        long v = -1;
                        yield return PadAllocPerCall(act, r => v = r);
                        supportParts.Add($"{name} {v}");
                    }
                }
                // Held at an edge (the results' last row, Down held): the same frame with the d-pad down, and the repeat's PadMove.
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(24)));
                k.State(new GamepadState().WithButton(GamepadButton.DpadDown));
                yield return k.Frames(3);
                yield return PadAllocPerCall(() => { focusUpdate(); focusLate(); _editor.DebugPadFrame(); _editor.DebugPadHeldMove(Vector2Int.down); }, v => held = v);
                k.State(new GamepadState());
                yield return k.Frames(3);
                // A step that moves: Right then Left inside Results, Up then Down inside the Deck; the items listed afresh each call.
                _editor.DebugPadNoSync = true;
                try
                {
                    yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(12)));
                    int flip = 0;
                    yield return PadAllocPerCall(() => { PadFocus.DebugForgetItems(); _editor.DebugPadForget(); padMove(++flip % 2 == 0 ? Vector2Int.left : Vector2Int.right, false); }, v => stepResults = v, 300);
                    yield return FrameOn(DeckView(DeckSection.Main, 1));
                    yield return PadAllocPerCall(() => { PadFocus.DebugForgetItems(); _editor.DebugPadForget(); padMove(++flip % 2 == 0 ? Vector2Int.left : Vector2Int.right, false); }, v => stepDeck = v, 300);
                }
                finally { _editor.DebugPadNoSync = false; }
                bool moved = FKey().StartsWith("d0:");
                // The editor's own detail redraw on a step (FocusResult, as the arrow keys do): on record.
                var results = _editor.DebugResults;
                int which = 0;
                yield return PadAllocPerCall(() => focusResult(results[++which % 2], false), v => detail = v, 300);
                report($"96. allocations, bytes a call (the measure saw {probe} for a 64-byte array): PadFocus's frame on the editor at rest {rest} (ControllerSupport's Update {restSupport}, on record: {string.Join(", ", supportParts)}); held at an edge {held}; "
                       + $"a step's pad path inside Results {stepResults}, inside the Deck {stepDeck} (still in the Deck after: {moved}); the editor's detail redraw a step costs (as the keyboard arrows) {detail}, on record",
                    probe >= 64 && rest == 0 && held == 0 && stepResults == 0 && stepDeck == 0 && moved);
            }

            // ---- 97. A deck built by pad saves the same .ydk bytes as the same deck built by mouse ----------------------------------------
            {
                var paths = new List<string>();
                foreach (var how in new[] { "mouse", "pad" })
                {
                    yield return OpenEditor();
                    _editor.DebugNewDeck();
                    var name = $"padcheck ydk {how}";
                    _editor.DebugTextFields().First(f => f.name == "deck name").field.text = name;
                    yield return k.Frames(2);
                    IEnumerator Click(Func<RectTransform?> find, bool right = false)
                    {
                        yield return k.Frames(1);
                        var rt = find(); // (found afresh: every change draws the grids again)
                        if (rt == null) yield break;
                        var at = Centre(rt);
                        k.Mouse(at, false, false);
                        yield return k.Frames(2);
                        k.Mouse(at, !right, right);
                        yield return k.Frames(2);
                        k.Mouse(at, false, false);
                        yield return k.Frames(3);
                    }
                    if (how == "mouse")
                    {
                        Result(celtic);
                        yield return k.Frames(2);
                        Func<RectTransform?> c = () => _editor.DebugPadView(RKey(celtic)), b = () => _editor.DebugPadView(RKey(blue));
                        yield return Click(c); yield return Click(c); yield return Click(c);
                        Result(blue);
                        yield return k.Frames(2);
                        yield return Click(b); yield return Click(b);
                        yield return Click(b, right: true);
                        yield return Click(() => DeckView(DeckSection.Main, 0), right: true);
                        yield return Click(() => DeckView(DeckSection.Main, 1)); yield return Click(() => DeckView(DeckSection.Main, 1));
                        if (_editor.DebugButtonOnScreen("Save") is Vector2 save)
                        {
                            k.Mouse(save, false, false); yield return k.Frames(2);
                            k.Mouse(save, true, false); yield return k.Frames(2);
                            k.Mouse(save, false, false); yield return k.Frames(3);
                        }
                    }
                    else
                    {
                        // Only presses from here: LT to the results (the searched card is the first), A, X, RT, D-pad, Start.
                        Result(celtic);
                        yield return Settle();
                        yield return Press(GamepadButton.LeftTrigger);
                        yield return Settle();
                        yield return Press(GamepadButton.South); yield return Settle();
                        yield return Press(GamepadButton.South); yield return Settle();
                        Result(blue);
                        yield return Settle();
                        yield return Press(GamepadButton.LeftTrigger); yield return Settle();
                        yield return Press(GamepadButton.South); yield return Settle();
                        yield return Press(GamepadButton.West); yield return Settle();
                        yield return Press(GamepadButton.RightTrigger); yield return Settle();
                        yield return Press(GamepadButton.West); yield return Settle(); // Main 0 (Celtic) to the Side; the frame goes with it
                        yield return Press(GamepadButton.DpadUp); yield return Settle(); // up to Main, the same column: Blue-Eyes
                        yield return Press(GamepadButton.South); yield return Settle(); // out
                        yield return MenuRow("Save");
                    }
                    yield return k.Frames(3);
                    paths.Add(Path.Combine(_library.OwnFolder, DeckLibrary.SafeName(name) + ".ydk"));
                }
                k.Mouse(k.Park, false, false);
                var bytes = paths.Select(p => File.Exists(p) ? File.ReadAllBytes(p) : Array.Empty<byte>()).ToList();
                var text = bytes.Select(b => System.Text.Encoding.UTF8.GetString(b).Replace("\n", " | ")).ToList();
                bool same = bytes.Count == 2 && bytes[0].Length > 0 && bytes[0].SequenceEqual(bytes[1]);
                report($"97. the same deck built by mouse clicks and by pad presses saves the same .ydk bytes ({same}): mouse \"{text.ElementAtOrDefault(0)}\", pad \"{text.ElementAtOrDefault(1)}\"",
                    same && text[0].Contains($"#main | {PbCeltic} | #extra | !side | {PbBlueEyes} | {PbCeltic}"));
            }

            // ---- 98. The hint strip clear of both grids and the top bar, and screenshots, at 1280x720 and 1920x1080 ------------------------
            {
                var lines = new List<string>();
                bool ok = true;
                try
                {
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                    {
                        if (Screen.width != w || Screen.height != h)
                        {
                            Screen.SetResolution(w, h, FullScreenMode.Windowed);
                            yield return new WaitForSecondsRealtime(1.2f);
                        }
                        yield return OpenEditor();
                        SetDeck(new[] { PbCeltic, PbBlueEyes, third.Code }, new[] { PbCeltic });
                        _editor.DebugSearch("");
                        yield return Settle();
                        var strip = ControllerSupport.Instance?.Overlay?.Find("Legend") as RectTransform;
                        var spanOk = true;
                        foreach (var (what, view) in new (string, Func<RectTransform?>)[]
                                 { ("result", () => _editor.DebugPadView(_editor.DebugPadResultKey(6))), ("main", () => DeckView(DeckSection.Main, 1)), ("side", () => DeckView(DeckSection.Side, 0)) })
                        {
                            yield return FrameOn(view());
                            yield return Until(() => PadFocus.DebugMarkerCenter is Vector2 m && PadFocus.DebugItemRect is Rect i && Vector2.Distance(m, new Vector2(i.xMax, i.yMin)) <= 2f, 30);
                            yield return Shot($"{what}-card");
                        }
                        var sr = strip != null && strip.gameObject.activeInHierarchy ? ScreenRect(strip) : Rect.zero;
                        Rect results = _editor.DebugPadAreaOnScreen("results"), deck = _editor.DebugPadAreaOnScreen("deck"), top = _editor.DebugPadAreaOnScreen("top"), column = _editor.DebugPadAreaOnScreen("column");
                        bool clear = sr.width > 0 && !sr.Overlaps(results) && !sr.Overlaps(deck) && !sr.Overlaps(top);
                        spanOk = sr.xMin >= column.xMin - 2 && sr.xMax <= column.xMax + 2;
                        lines.Add($"{Screen.width}x{Screen.height}: strip {sr} (results {results}, deck {deck}, top bar {top}; under the deck's column {column.xMin:0}-{column.xMax:0}: {spanOk})");
                        ok &= clear && spanOk && Screen.width == w;
                        yield return Press(GamepadButton.Start);
                        yield return Until(() => Picker.AnyOpen, 10);
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return Shot("deck-menu");
                        if (Picker.AnyOpen) Picker.Close();
                        yield return k.Frames(3);
                        yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                        yield return Press(GamepadButton.South);
                        yield return Settle();
                        yield return Press(GamepadButton.East);
                        yield return Until(() => _editor.DebugLeaveDialogOpen, 10);
                        yield return k.Frames(3);
                        yield return Shot("unsaved-question");
                        yield return Press(GamepadButton.East);
                        yield return Settle();
                        _editor.DebugOpenBanMenu();
                        yield return k.Frames(4);
                        yield return Shot("ban-menu");
                        yield return Press(GamepadButton.East);
                        yield return Settle();
                        yield return FrameOn(_editor.DebugPadPart("top").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "Save"));
                        yield return k.Frames(2);
                        yield return Shot("top-bar-button");
                        // (JAK-87 stage 1, spec 7.3: the frame on the campaign's Build around card, the new bar's look by pad.)
                        _editor.Close();
                        PadFocus.DebugReset();
                        yield return k.Frames(2);
                        _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
                        yield return k.Frames(3);
                        yield return Engage();
                        yield return FrameOn(TopKey("t:build"));
                        yield return k.Frames(3);
                        yield return new WaitForEndOfFrame();
                        var padBar = Path.Combine(k.Folder, $"redesign-pad-bar-{Screen.width}x{Screen.height}.png");
                        ScreenCapture.CaptureScreenshot(padBar);
                        shots.Add(padBar);
                        yield return k.Frames(2);
                        lines.Add($"{Screen.width}x{Screen.height}: frame on {FKey()} for the bar's shot");
                        ok &= FKey() == "t:build";
                    }
                }
                finally
                {
                    k.RestoreWindow();
                }
                yield return new WaitForSecondsRealtime(1.2f);
                bool written = shots.Count >= 14 && shots.All(File.Exists);
                foreach (var s in shots) Debug.Log($"pad check: screenshot {s}");
                report($"98. the hint strip covers neither grid nor the top bar and sits under the deck's column: {string.Join("; ", lines)}; {shots.Count} screenshots written ({written})", ok && written);
            }
            }
            finally
            {
                DeckEditor.DebugMutant = "";
                PadFocus.DebugNoTypingKeep = false;
                PadFocus.DebugStickBoth = false;
            }
            if (Picker.AnyOpen) Picker.Close();
            if (_editor.IsOpen) _editor.Close();
            PadSettings.Style = PadStyle.Cursor;
            yield return k.Frames(3);
        }

        /// <summary>Bytes a call of an action (as row 72): 5000 calls with the collector off, by the managed heap's used size, the median of five tries.</summary>
        private static IEnumerator PadAllocPerCall(Action act, Action<long> result, int calls = 5000)
        {
            // (An exception in the measured call fails the row with -2 and is logged: this frame isn't the check's, so the
            // check's own catch wouldn't see it and the run would wait for the watchdog.)
            try { for (int i = 0; i < 5; i++) act(); }
            catch (Exception e) { Debug.Log($"pad check: the measured call threw: {e}"); result(-2); yield break; }
            yield return null;
            var trials = new List<long>();
            var mode = UnityEngine.Scripting.GarbageCollector.GCMode;
            try
            {
                UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Disabled;
                for (int trial = 0; trial < 5; trial++)
                {
                    long b0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                    for (int i = 0; i < calls; i++) act();
                    trials.Add((UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - b0) / calls);
                }
            }
            catch (Exception e) { Debug.Log($"pad check: the measured call threw: {e}"); trials.Clear(); }
            finally { UnityEngine.Scripting.GarbageCollector.GCMode = mode; }
            trials.Sort();
            result(trials.Count == 5 ? Math.Max(0, trials[2]) : -2);
        }
    }

    internal static class PadEditorEnumerators
    {
        /// <summary>One coroutine after another (a panel opened in two steps).</summary>
        public static IEnumerator Concat(this IEnumerator first, IEnumerator second)
        {
            while (first.MoveNext()) yield return first.Current;
            while (second.MoveNext()) yield return second.Current;
        }
    }
}
#endif
