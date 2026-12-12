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
using Ygo.Engine;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-editorcheck`'s rows for the deck editor's new top bar (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md 7.1, S1-1 to S1-11,
    /// JAK-87 stage 1), run at the end of the check: the bar's slots in both modes, its groups' colours, icons and gaps, the fit
    /// at three window sizes, the "● Unsaved" words, the Import / Export menu, the deck name menu and its label dialog, the
    /// Delete and Clear deck questions, the tooltips, the ban list box on the context row with its arrows gone, every old
    /// control's job by mouse and by keyboard, and Esc closing each new panel in order. Through the check's test mouse and
    /// keyboard. Screenshots `redesign-*-&lt;w&gt;x&lt;h&gt;.png` (spec 7.3), the text rule on each. `-editormutant &lt;name&gt;` switches one
    /// behaviour off (DeckEditor.DebugMutant): each row names the mutants that must fail it.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator EditorBarRows(string folder, Action<string, bool> Report, Func<Key[], IEnumerator> Press, Func<int, IEnumerator> Frames, Mouse mouse)
        {
            // The rows use the clipboard (Export, Import from clipboard): the owner's text is put back however the rows end, a throw
            // included (the rows run flattened, so an exception anywhere in them unwinds through this finally). Only text can be
            // kept: a clipboard holding a picture or files comes back empty of it (GUIUtility.systemCopyBuffer is text only). A
            // run killed from outside (the alarm) can't put it back.
            var clipboard0 = GUIUtility.systemCopyBuffer;
            var rows = FlatCoroutine(EditorBarRowsBody(folder, Report, Press, Frames, mouse, clipboard0));
            try { while (rows.MoveNext()) yield return rows.Current; }
            finally
            {
                GUIUtility.systemCopyBuffer = clipboard0;
                var restore = EditorBarRestore;
                EditorBarRestore = null;
                restore?.Invoke();
            }
        }

        /// <summary>What a bar row changed outside the editor and must put back (the cup's lock), run by EditorBarRows' finally.</summary>
        private Action? EditorBarRestore;

        /// <summary>
        /// A coroutine and every coroutine it yields, run as one: an exception in a nested step comes out of this MoveNext (so the
        /// caller's finally runs), where a coroutine started by Unity for a nested step would just stop the chain.
        /// </summary>
        internal static IEnumerator FlatCoroutine(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                yield return top.Current;
            }
        }

        private IEnumerator EditorBarRowsBody(string folder, Action<string, bool> Report, Func<Key[], IEnumerator> Press, Func<int, IEnumerator> Frames, Mouse mouse, string clipboard0)
        {
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            var off = new Vector2(-50, -50);
            void Put(Vector2 at, bool left = false) => InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, left));
            IEnumerator Click(Vector2? at)
            {
                if (at == null) yield break;
                Put(at.Value);
                yield return Frames(2);
                Put(at.Value, true);
                yield return Frames(2);
                Put(at.Value);
                yield return Frames(2);
                Put(off); // (away: a hover tint never reads as a fill)
                yield return Frames(2);
            }
            IEnumerator RightClick(Vector2? at)
            {
                if (at == null) yield break;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at.Value });
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at.Value }.WithButton(MouseButton.Right, true));
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at.Value });
                yield return Frames(2);
                Put(off);
                yield return Frames(2);
            }
            IEnumerator Bar(string id) => Click(_editor.DebugBarButtonOnScreen(id));
            // A step made when it runs, not when the chain is built (a menu's row has no place until the menu is open).
            IEnumerator Then(Func<IEnumerator> step) { yield return step(); }
            var cursorLeft = new List<string>();
            IEnumerator Shot(string name)
            {
                Put(off);
                yield return Frames(2);
                // (JAK-115 10: the check's cursor diamond off the shot; a row at the end says if one stayed.)
                bool gone = true;
                yield return HideCheckCursor(mouse, off, Frames, g => gone = g);
                if (!gone) cursorLeft.Add(name);
                yield return Frames(3);
                yield return new WaitForEndOfFrame();
                var file = $"redesign-{name}-{Screen.width}x{Screen.height}";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, file + ".png"));
                yield return TextRule(file, Report, EditorShotFloor, folder); // (S2-5: the editor's own texts at 18)
                yield return null;
            }
            var T = UiTheme.Current;
            var own = _library.OwnFolder;
            string DeckFile(string name) => Path.Combine(own, DeckLibrary.SafeName(name) + ".ydk");
            string Deck() { var d = _editor.DebugDeck.deck; return $"{string.Join(",", d.Main)}|{string.Join(",", d.Extra)}|{string.Join(",", d.Side)}"; }
            int Cards() => _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
            string Status() => Plain(_editor.DebugDeck.status);
            bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;
            string Hex(Color c) => ColorUtility.ToHtmlStringRGBA(c);
            var root = _editor.PadRoot!;
            // A rect in the 1920x1080 layout's units, y down from its top (as DebugBar's).
            Rect Lay(RectTransform rt)
            {
                var r = root.rect;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(a.x - r.xMin, r.yMax - b.y, b.x - r.xMin, r.yMax - a.y);
            }
            Button? BarButtonAt(Rect rect) => root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => Vector2.Distance(Lay((RectTransform)b.transform).center, rect.center) < 1f
                                                                                                         && Mathf.Abs(Lay((RectTransform)b.transform).width - rect.width) < 1f);
            RectTransform? Named(string name) => root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name && r.gameObject.activeInHierarchy);
            RectTransform? BanBox() => Named("#banlist") ?? Named("BanSelect");
            string Shown(Rect r) => $"{r.x:0},{r.y:0},{r.width:0}x{r.height:0}";
            // A menu's rows as drawn (JAK-115 8): each row's visible Texts, in order, joined " · " (not the menu's content list).
            List<string> Drawn(Func<RectTransform, bool> isRow) => root.GetComponentsInChildren<RectTransform>().Where(r => r.gameObject.activeInHierarchy && isRow(r))
                .OrderBy(r => Lay(r).y).Select(r => string.Join(" · ", r.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && t.text.Length > 0).Select(t => Plain(t.text)))).ToList();
            string[] nameRows = { "SaveAsItem", "RenameItem", "LabelItem", "DeleteItem" };
            // Forty Normal monsters no list limits (a legal deck), and ten of them for the Clear question.
            var forty = _cardPack!.All.Where(c => c.Alias == 0 && (c.Type & CardType.Monster) != 0 && (c.Type & 0x10) != 0 && (c.Type & 0x20) == 0
                                                  && (c.Type & 0x4000) == 0 && !c.IsExtraDeckMonster && c.Code < 100000000)
                .Take(14).SelectMany(c => Enumerable.Repeat(c.Code, 3)).Take(40).ToList();
            // A Main in a known unsorted order for Sort: a Trap, a Spell, then two Normal monsters; and the order Sort's rule gives it.
            var trapCard = _cardPack.All.First(c => c.Alias == 0 && (c.Type & CardType.Trap) != 0);
            var spellCard = _cardPack.All.First(c => c.Alias == 0 && (c.Type & CardType.Spell) != 0);
            var unsorted = new List<uint> { trapCard.Code, spellCard.Code, forty[39], forty[0] };
            var sortedOrder = DeckRules.Sorted(unsorted, _cardPack!).ToList();
            var profile = _campaign.Profile!;
            // (clipboard0: the owner's clipboard text, put back after each step that used it and, whatever happens, by EditorBarRows.)
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            const string barDeck = "redesign bar deck";

            IEnumerator OpenFree(string name, IEnumerable<uint>? main = null)
            {
                if (_editor.IsOpen) _editor.Close();
                yield return Frames(2);
                // (A fresh deck under that name: one left from a step before goes first, or Save would refuse the name.)
                if (File.Exists(DeckFile(name))) { File.Delete(DeckFile(name)); _library.Refresh(); }
                _editor.Open(null);
                yield return Frames(3);
                _editor.DebugSetDeck(main ?? forty, Array.Empty<uint>());
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = name;
                yield return Frames(2);
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                if (_editor.DebugRenameBarOpen) _editor.DebugRenameAnswer("new");
                if (_editor.DebugTextFields().Any(t => t.name == "save-as name")) { _editor.DebugAskHowToSave(false); _editor.DebugSaveUnchanged(); }
                yield return Frames(3);
                Put(off);
            }
            IEnumerator OpenCampaign()
            {
                if (_editor.IsOpen) _editor.Close();
                yield return Frames(2);
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
                yield return Frames(4);
                Put(off);
            }

            // ==== S1-1 bar slots: the same ids in the same rects in free play and the campaign ===========================
            yield return OpenFree(barDeck);
            var free = _editor.DebugBar();
            yield return OpenCampaign();
            var camp = _editor.DebugBar();
            {
                var notes = new List<string>();
                bool ok = free.Count == camp.Count && free.Count == 15; // the ▼ and 14 buttons
                for (int i = 0; i < Math.Min(free.Count, camp.Count); i++)
                {
                    var (f, c) = (free[i], camp[i]);
                    bool same = f.id == c.id && Mathf.Abs(f.rect.x - c.rect.x) < 0.5f && Mathf.Abs(f.rect.y - c.rect.y) < 0.5f && Mathf.Abs(f.rect.width - c.rect.width) < 0.5f && Mathf.Abs(f.rect.height - c.rect.height) < 0.5f;
                    bool campaignOnly = f.id is "recipe" or "build" or "autofix";
                    bool on = f.shown && c.shown && c.interactable && f.interactable == !campaignOnly;
                    if (!same || !on) notes.Add($"{f.id} free {Shown(f.rect)} shown {f.shown} on {f.interactable} / campaign {c.id} {Shown(c.rect)} shown {c.shown} on {c.interactable}");
                    ok &= same && on;
                }
                // (JAK-115 9) And the slots are the ones the code documents (spec "As built", DeckEditor.Bar's BarButton calls): x, y, w; all 40 tall.
                var slots = new Dictionary<string, (float x, float y, float w)>
                {
                    { "namemenu", (612, 10, 36) }, { "save", (656, 10, 80) }, { "new", (842, 10, 74) }, { "decks", (920, 10, 102) }, { "copy", (1026, 10, 78) },
                    { "files", (1116, 10, 180) }, { "back", (1310, 10, 80) }, { "undo", (410, 56, 82) }, { "redo", (496, 56, 82) }, { "sort", (590, 56, 76) },
                    { "hand", (670, 56, 118) }, { "recipe", (800, 56, 94) }, { "build", (898, 56, 180) }, { "autofix", (1082, 56, 106) }, { "clear", (1268, 56, 122) },
                };
                foreach (var b in free.Concat(camp))
                    if (!slots.TryGetValue(b.id, out var want) || Mathf.Abs(b.rect.x - want.x) > 0.5f || Mathf.Abs(b.rect.y - want.y) > 0.5f || Mathf.Abs(b.rect.width - want.w) > 0.5f || Mathf.Abs(b.rect.height - 40) > 0.5f)
                        notes.Add($"{b.id} at {Shown(b.rect)} (documented {(slots.TryGetValue(b.id, out var d) ? $"{d.x:0},{d.y:0},{d.w:0}x40" : "nothing")})");
                Report($"S1-1. the bar's {free.Count} targets sit in the same slots in free play and the campaign, each at its documented x, y and width ({string.Join(" ", free.Select(b => $"{b.id}@{b.rect.x:0},{b.rect.y:0}"))}); each shown; Recipe, Build around card and Auto-fix usable only in the campaign"
                       + (notes.Count > 0 ? $": DIFFER {string.Join("; ", notes.Distinct())}" : ""), ok && notes.Count == 0);
            }

            // ==== S1-2 bar groups: fills, Save the only blue, Clear deck's red edge, the gaps ===============================
            {
                // (In the campaign, every Build for me button lit.)
                var notes = new List<string>();
                bool ok = true;
                Color FillOf(string g) => g switch { "Save" => EditorPalette.Action, "Your decks" => EditorPalette.DecksFill, "Check this deck" => EditorPalette.CheckFill, "Build for me" => EditorPalette.BuildFill, "Removes cards" => new Color(0, 0, 0, 0), _ => T.Button };
                Color TextOf(string g) => g switch { "Save" or "Check this deck" or "Build for me" => Color.white, "Your decks" => EditorPalette.DecksText, "Removes cards" => EditorPalette.RemoveText, _ => T.Text };
                int blue = 0;
                foreach (var b in camp.Where(b => b.id != "namemenu"))
                {
                    var look = _editor.DebugBarLook(b.id);
                    if (look == null) { notes.Add($"{b.id}: no look"); ok = false; continue; }
                    var l = look.Value;
                    if (Same(l.fill, EditorPalette.Action)) blue++;
                    bool fillOk = Same(l.fill, FillOf(b.group)) && Same(l.text, TextOf(b.group));
                    bool edgeOk = b.group == "Removes cards" ? l.edge is Color e && Same(e, EditorPalette.RemoveEdge) : l.edge == null;
                    if (!fillOk || !edgeOk) notes.Add($"{b.id} ({b.group}) fill {Hex(l.fill)} text {Hex(l.text)} edge {(l.edge is Color ee ? Hex(ee) : "none")}");
                    ok &= fillOk && edgeOk;
                }
                // Gaps: along each row (the ▼ hugs the name field, so it's left out), 4 inside a group's run, 12 or more between groups.
                var gaps = new List<string>();
                foreach (var row in camp.Where(b => b.id != "namemenu").GroupBy(b => Mathf.Round(b.rect.y)))
                {
                    var items = row.OrderBy(b => b.rect.x).ToList();
                    for (int i = 1; i < items.Count; i++)
                    {
                        float gap = items[i].rect.xMin - items[i - 1].rect.xMax;
                        bool sameGroup = items[i].group == items[i - 1].group;
                        bool good = sameGroup ? Mathf.Abs(gap - 4) < 0.5f || gap >= 12 - 0.5f : gap >= 12 - 0.5f;
                        gaps.Add($"{items[i - 1].id}-{items[i].id} {gap:0}{(good ? "" : "!")}");
                        ok &= good;
                    }
                    // A group's buttons sit together: no group shows up again after another group came between (except Everything else).
                    var order = new List<string>();
                    foreach (var b in items) if (order.Count == 0 || order[order.Count - 1] != b.group) order.Add(b.group);
                    bool together = order.Where(g => g != "Everything else").GroupBy(g => g).All(g => g.Count() == 1);
                    if (!together) notes.Add($"row {row.Key}: groups split {string.Join(" > ", order)}");
                    ok &= together;
                }
                Report($"S1-2. each bar button wears its group's colours (Save {Hex(EditorPalette.Action)}, Your decks {Hex(EditorPalette.DecksFill)}, Check this deck {Hex(EditorPalette.CheckFill)}, Build for me {Hex(EditorPalette.BuildFill)}, the rest the theme's button); Save the only blue one ({blue}); Clear deck no fill and a {Hex(EditorPalette.RemoveEdge)} edge; gaps {string.Join(", ", gaps)}"
                       + (notes.Count > 0 ? $"; WRONG {string.Join("; ", notes)}" : ""), ok && blue == 1 && notes.Count == 0);
            }

            // ==== S1-3 bar icons: a drawn icon on each button, a known key, its group's icon colour =========================
            {
                var notes = new List<string>();
                Color IconOf(string g) => g switch { "Save" => Color.white, "Your decks" => EditorPalette.DecksIcon, "Check this deck" => EditorPalette.CheckIcon, "Build for me" => EditorPalette.BuildIcon, "Removes cards" => EditorPalette.RemoveText, _ => T.TextSoft };
                int good = 0;
                var buttons = camp.Where(b => b.id != "namemenu").ToList();
                foreach (var b in buttons)
                {
                    var button = BarButtonAt(b.rect);
                    var icon = button != null ? button.transform.Find("Icon")?.GetComponent<RawImage>() : null;
                    bool known = b.icon.Length > 0 && Icons.Known(b.icon);
                    bool ok = icon != null && icon.texture != null && known && Same(icon.color, IconOf(b.group)) && !icon.raycastTarget
                              && button!.GetComponentInChildren<Text>()?.text == b.label; // the label stays the first Text (the icon is no Text)
                    if (ok) good++;
                    else notes.Add($"{b.id}: icon {(icon == null ? "none" : $"{(icon.texture != null ? "drawn" : "empty")} {Hex(icon.color)}")} key {b.icon} known {known} first text \"{button?.GetComponentInChildren<Text>()?.text}\"");
                }
                // Free play's dimmed three at 40%.
                var dim = free.Where(b => b.id is "recipe" or "build" or "autofix").Select(b => BarButtonAt(b.rect)).ToList();
                Report($"S1-3. every bar button has its icon (a RawImage \"Icon\" drawn in code, a key Icons knows, its group's icon colour), its label still its first Text: {good} of {buttons.Count}"
                       + (notes.Count > 0 ? $"; WRONG {string.Join("; ", notes)}" : ""), good == buttons.Count && buttons.Count == 14);
            }

            // ==== S1-10 tooltips: Build around card's and Auto-fix's; free play's three dimmed ones =======================
            {
                var build = _editor.DebugBarLook("build");
                var fix = _editor.DebugBarLook("autofix");
                bool campOk = build?.tipBody == "Build a whole deck from the cards you own, around the card on the left (Undo reverts). A full, legal deck asks first."
                              && fix?.tipBody == "Make this deck legal under the picked ban list with cards you own: what breaks the list goes, owned cards fill the gaps (Undo reverts)."
                              && build?.tipTitle == "Build around card" && fix?.tipTitle == "Auto-fix";
                yield return OpenFree(barDeck);
                var r = _editor.DebugBarLook("recipe");
                var b2 = _editor.DebugBarLook("build");
                var f2 = _editor.DebugBarLook("autofix");
                bool freeOk = r?.tipBody == "Campaign only: Recipe builds a deck from one of your recipes, from the cards you own."
                              && b2?.tipBody == "Campaign only: it builds from the cards you own." && f2?.tipBody == "Campaign only: it fixes the deck with cards you own."
                              && r is { } rl && Mathf.Abs(rl.text.a - 0.4f) < 0.02f && Mathf.Abs(rl.icon.a - 0.4f) < 0.02f;
                Report($"S1-10. the campaign's tooltips: Build around card \"{build?.tipBody}\", Auto-fix \"{fix?.tipBody}\"; free play's dimmed (label {r?.text.a:0.00}, icon {r?.icon.a:0.00}): Recipe \"{r?.tipBody}\", Build \"{b2?.tipBody}\", Auto-fix \"{f2?.tipBody}\"",
                    campOk && freeOk);
            }

            // ==== S1-5 the unsaved words ===================================================================================
            {
                bool before = _editor.DebugUnsavedMark;
                var tip0 = _editor.DebugUnsavedWords.saveTip;
                yield return Click(_editor.DebugResultOnScreen(0)); // a result focused
                yield return Click(_editor.DebugResultOnScreen(0)); // and added: a change
                yield return Frames(2);
                bool after = _editor.DebugUnsavedMark;
                var (words, tip1) = _editor.DebugUnsavedWords;
                var wordsText = root.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "UnsavedWords");
                var save = camp.First(b => b.id == "save");
                var newB = camp.First(b => b.id == "new");
                var wordsRect = wordsText != null ? Lay((RectTransform)wordsText.transform) : Rect.zero;
                float ink = wordsText != null ? Ui.LineWidth(wordsText.text, wordsText.font, wordsText.fontSize) : 0;
                bool beside = wordsText != null && wordsRect.xMin >= save.rect.xMax && wordsRect.xMin + ink <= newB.rect.xMin && Mathf.Abs(wordsRect.center.y - save.rect.center.y) < 1
                              && BarButtonAt(save.rect) is Button saveButton && !wordsText.transform.IsChildOf(saveButton.transform) && Same(wordsText.color, T.Warn) && !wordsText.raycastTarget;
                yield return Shot("bar-free-unsaved");
                yield return Bar("save");
                bool cleared = !_editor.DebugUnsavedMark && !_editor.DebugDirty;
                var tip2 = _editor.DebugUnsavedWords.saveTip;
                // A built-in deck: Save's tooltip says Save makes your own copy.
                var builtIn = _library.Names.FirstOrDefault(n => !_library.IsOwn(n) && !_library.IsCampaign(n));
                string tip3 = "";
                if (builtIn != null)
                {
                    _editor.Close();
                    _editor.Open(builtIn);
                    yield return Frames(3);
                    tip3 = _editor.DebugUnsavedWords.saveTip;
                }
                const string saveTip = "Save this deck (Cmd+S).", saveTipWin = "Save this deck (Ctrl+S).";
                bool tipsOk = (tip0 == saveTip || tip0 == saveTipWin) && tip1.EndsWith("\nIt has changes you haven't saved.") && (tip2 == saveTip || tip2 == saveTipWin)
                              && tip3.EndsWith("\nBuilt-in decks are read-only: Save makes your own copy.");
                Report($"S1-5. a change shows \"{words}\" (before {before}, after {after}) beside Save, its own Text ({beside}: {Shown(wordsRect)}, ink {ink:0}, Save ends {save.rect.xMax:0}, New starts {newB.rect.xMin:0}); Save's tooltip says so (\"{tip1.Replace("\n", " | ")}\"); Save clears both ({cleared}, \"{tip2}\"); a built-in deck's tooltip: \"{tip3.Replace("\n", " | ")}\"",
                    !before && after && words == "● Unsaved" && beside && cleared && tipsOk && builtIn != null);
            }

            // ==== S1-6 the Import / Export menu ============================================================================
            {
                yield return OpenFree(barDeck);
                var deckBefore = Deck();
                yield return Bar("files");
                bool opened = _editor.DebugFilesMenuOpen;
                var freeRows = _editor.DebugFilesMenuRows();
                var freeDrawn = Drawn(r => r.name == "FilesRow");
                var cursor = _editor.DebugFilesCursor;
                yield return Click(_editor.DebugFilesRowOnScreen("export"));
                var copied = GUIUtility.systemCopyBuffer;
                var expect = DeckCodes.ToYdke(_editor.DebugDeck.deck);
                bool exported = !_editor.DebugFilesMenuOpen && copied == expect && Status().StartsWith("Copied a YDKE link to the clipboard");
                // Import by the keyboard: the deck emptied, the menu opened, Enter on its first row (the clipboard).
                _editor.DebugClearDeck();
                yield return Frames(2);
                yield return Bar("files");
                var cursorImport = _editor.DebugFilesCursor;
                yield return Press(new[] { Key.Enter });
                yield return Frames(2);
                bool imported = !_editor.DebugFilesMenuOpen && Deck() == deckBefore && Status().StartsWith("Imported 40 / 0 / 0 cards from the clipboard");
                // Esc closes it with nothing run.
                yield return Bar("files");
                var deckEsc = Deck();
                yield return Press(new[] { Key.Escape });
                bool escClosed = !_editor.DebugFilesMenuOpen && _editor.IsOpen && Deck() == deckEsc && !_editor.DebugLeaveDialogOpen;
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                // The campaign: the clipboard row and Export off (they say why), the file row on; off rows do nothing.
                yield return OpenCampaign();
                GUIUtility.systemCopyBuffer = "redesign check clipboard";
                yield return Bar("files");
                var campRows = _editor.DebugFilesMenuRows();
                var campDrawn = Drawn(r => r.name == "FilesRow");
                var campCursor = _editor.DebugFilesCursor;
                yield return Press(new[] { Key.UpArrow });
                var afterUp = _editor.DebugFilesCursor;
                yield return Press(new[] { Key.DownArrow });
                var afterDown = _editor.DebugFilesCursor;
                var campDeck = Deck();
                var statusBefore = Status();
                // An off row has no hover (spec 3.4): its fill is the same with the pointer on it.
                var exportRow = root.GetComponentsInChildren<RectTransform>().Where(rt => rt.name == "FilesRow").ElementAtOrDefault(2);
                var exportFill = exportRow != null ? exportRow.GetComponent<Image>().color : Color.clear;
                if (_editor.DebugFilesRowOnScreen("export") is Vector2 hoverAt) { Put(hoverAt); yield return Frames(4); }
                bool noHover = exportRow != null && exportRow.GetComponent<UiHover>() == null && Same(exportRow.GetComponent<Image>().color, exportFill);
                Put(off);
                yield return Frames(2);
                yield return Click(_editor.DebugFilesRowOnScreen("export"));
                yield return Click(_editor.DebugFilesRowOnScreen("clipboard"));
                bool offNothing = _editor.DebugFilesMenuOpen && GUIUtility.systemCopyBuffer == "redesign check clipboard" && Deck() == campDeck && Status() == statusBefore;
                if (!offNothing) Debug.Log($"editor check: diag S1-6b: menu open {_editor.DebugFilesMenuOpen}, clipboard \"{GUIUtility.systemCopyBuffer}\", deck kept {Deck() == campDeck}, status \"{statusBefore}\" -> \"{Status()}\", rows at {_editor.DebugFilesRowOnScreen("export")} {_editor.DebugFilesRowOnScreen("clipboard")}");
                var tips = root.GetComponentsInChildren<RectTransform>(true).Where(rt => rt.name == "FilesRow").Select(rt => rt.GetComponent<TipOnHover>()?.Body ?? "").Where(t => t.Length > 0).ToList();
                yield return Press(new[] { Key.Escape });
                bool rowsOk = freeRows.SequenceEqual(new[]
                    {
                        "clipboard · Import from clipboard · YDKE link or .ydk text · on", "file · Import a .ydk file… · pick a file · on", "export · Export to clipboard · copies a YDKE link · on",
                    })
                    && campRows.SequenceEqual(new[]
                    {
                        "clipboard · Import from clipboard · Free play only · off", "file · Import a .ydk file… · becomes a recipe · on", "export · Export to clipboard · Free play only · off",
                    });
                bool tipsOk = tips.SequenceEqual(new[] { "In the campaign, bring decks in as .ydk files: each becomes one of your recipes.", "Free play only." });
                // (JAK-115 8: what the rows draw, not only the content list.)
                rowsOk &= freeDrawn.SequenceEqual(new[] { "Import from clipboard · YDKE link or .ydk text", "Import a .ydk file… · pick a file", "Export to clipboard · copies a YDKE link" })
                          && campDrawn.SequenceEqual(new[] { "Import from clipboard · Free play only", "Import a .ydk file… · becomes a recipe", "Export to clipboard · Free play only" });
                if (!rowsOk) Debug.Log($"editor check: diag S1-6: drawn free {string.Join(" / ", freeDrawn)}; drawn campaign {string.Join(" / ", campDrawn)}");
                Report($"S1-6. Import / Export by mouse opens its menu ({opened}): free play {string.Join(" / ", freeRows)}; the campaign {string.Join(" / ", campRows)}; Export copies the deck's YDKE link ({exported}: \"{Status()}\"); Enter on the cursor's row ({cursor}, {cursorImport}) imports it back ({imported}); Esc closes it ({escClosed})",
                    opened && rowsOk && cursor == "clipboard" && exported && cursorImport == "clipboard" && imported && escClosed);
                Report($"S1-6b. in the campaign the off rows say why ({string.Join(" | ", tips)}), show no hover ({noHover}), a click on them does nothing ({offNothing}), the keys skip them (cursor {campCursor}, Up {afterUp}, Down {afterDown})",
                    tipsOk && noHover && offNothing && campCursor == "file" && afterUp == "file" && afterDown == "file" && !_editor.DebugFilesMenuOpen);
                GUIUtility.systemCopyBuffer = clipboard0;
            }

            // ==== S1-7 the deck name menu and the label dialog ============================================================
            {
                yield return OpenFree(barDeck);
                var file = DeckFile(barDeck);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                var rows = _editor.DebugNameMenuRows();
                var drawnRows = Drawn(r => nameRows.Contains(r.name));
                bool rowsOk = rows.Count == 4 && Regex.IsMatch(rows[0], @"^Save as… · (Cmd|Ctrl)\+Shift\+S · on$") && rows[1] == "Rename… · F2 · on"
                              && rows[2] == "Label / folder… · none · on" && rows[3] == "Delete deck… ·  · on"
                              // (JAK-115 8: what the rows draw.)
                              && drawnRows.Count == 4 && Regex.IsMatch(drawnRows[0], @"^Save as… · (Cmd|Ctrl)\+Shift\+S$") && drawnRows[1] == "Rename… · F2"
                              && drawnRows[2] == "Label / folder… · none" && drawnRows[3] == "Delete deck…";
                if (!rowsOk) Debug.Log($"editor check: diag S1-7: drawn {string.Join(" / ", drawnRows)}");
                yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                var dialog = _editor.DebugLabelDialog;
                bool dialogOk = _editor.DebugLabelDialogOpen && dialog.title == $"Label / folder for {barDeck}" && dialog.body == "Decks with the same label sit together in Decks…\nLeave it empty for none." // (JAK-115 4: no "…." any more)
                                && dialog.field == "" && dialog.buttons.SequenceEqual(new[] { "Set label", "Cancel" });
                var field = _editor.DebugTextFields().FirstOrDefault(f => f.name == "label").field;
                if (field != null) field.text = "Redesign Folder"; // as typing does
                yield return Click(_editor.DebugButtonOnScreen("Set label"));
                var setStatus = Status();
                bool set = !_editor.DebugLabelDialogOpen && _editor.DebugDeck.deck.Note("label") == "Redesign Folder" && _editor.DebugDirty && setStatus == "Label set to Redesign Folder. Save to keep it.";
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                bool written = File.ReadAllLines(file).Any(l => l.StartsWith("#label") && l.Contains("Redesign Folder"));
                _editor.Close();
                _editor.Open(barDeck);
                yield return Frames(3);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                var reloaded = _editor.DebugNameMenuRows().ElementAtOrDefault(2);
                yield return Press(new[] { Key.Escape });
                // Cancel (Esc) changes nothing; then the label cleared by Set label with the field empty.
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                var fieldNow = _editor.DebugLabelDialog.field;
                field = _editor.DebugTextFields().FirstOrDefault(f => f.name == "label").field;
                if (field != null) field.text = "not kept";
                yield return Press(new[] { Key.Escape });
                bool cancelled = !_editor.DebugLabelDialogOpen && _editor.DebugDeck.deck.Note("label") == "Redesign Folder" && !_editor.DebugDirty && _editor.IsOpen;
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                field = _editor.DebugTextFields().FirstOrDefault(f => f.name == "label").field;
                if (field != null) field.text = "";
                yield return Press(new[] { Key.Enter });
                var clearStatus = Status();
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                bool clearedFile = !File.ReadAllLines(file).Any(l => l.StartsWith("#label"));
                _editor.Close();
                _editor.Open(barDeck);
                yield return Frames(3);
                var rowsAfter = _editor.DebugNameMenuRows();
                // A built-in deck: Delete deck… off, with the reason as its tooltip.
                var builtIn = _library.Names.FirstOrDefault(n => !_library.IsOwn(n) && !_library.IsCampaign(n));
                string builtRow = "", builtTip = "";
                bool builtNothing = false;
                if (builtIn != null)
                {
                    _editor.Close();
                    _editor.Open(builtIn);
                    yield return Frames(3);
                    yield return Click(_editor.DebugNameMenuButtonOnScreen);
                    builtRow = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                    builtTip = Named("DeleteItem")?.GetComponent<TipOnHover>()?.Body ?? "";
                    yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                    builtNothing = _editor.DebugNameMenuOpen && _editor.DebugQuestion == null && _library.Contains(builtIn);
                    yield return Press(new[] { Key.Escape });
                }
                Report($"S1-7. the ▼ menu's rows: {string.Join(" / ", rows)}; Label / folder… opens its dialog ({dialogOk}: \"{dialog.title}\" / \"{dialog.body}\" / {string.Join(",", dialog.buttons)}); Set label sets it ({set}, \"{setStatus}\") and Save writes #label ({written}); reopened the row says \"{reloaded}\"",
                    rowsOk && dialogOk && set && written && reloaded == "Label / folder… · Redesign Folder · on");
                Report($"S1-7b. the label dialog: it opens with the label (\"{fieldNow}\"); Esc cancels ({cancelled}); emptied, Enter clears it (\"{clearStatus}\"), Save drops #label ({clearedFile}), reopened \"{rowsAfter.ElementAtOrDefault(2)}\"; a built-in deck's Delete deck… is off (\"{builtRow}\", tooltip \"{builtTip}\") and a click on it does nothing ({builtNothing})",
                    fieldNow == "Redesign Folder" && cancelled && clearStatus == "Label cleared. Save to keep it." && clearedFile && rowsAfter.ElementAtOrDefault(2) == "Label / folder… · none · on"
                    && builtRow == "Delete deck… ·  · off" && builtTip == "Built-in decks can't be deleted (only your own decks in mods/decks)." && builtNothing);
            }

            // ==== S1-8 the Delete question =================================================================================
            {
                const string doomed = "redesign delete me";
                yield return OpenFree(doomed);
                var file = DeckFile(doomed);
                bool saved = File.Exists(file);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                var q = _editor.DebugQuestion;
                bool words = q is { } qq && qq.id == "delete" && qq.title == $"Delete {doomed}?" && qq.body == "Its file is deleted for good. Undo can't bring it back."
                             && qq.buttons.SequenceEqual(new[] { "Delete deck", "Cancel" }) && qq.highlighted == "Cancel";
                yield return Press(new[] { Key.LeftArrow });
                var left = _editor.DebugQuestion?.highlighted;
                yield return Press(new[] { Key.RightArrow });
                var right = _editor.DebugQuestion?.highlighted;
                yield return Press(new[] { Key.Escape });
                bool escKept = _editor.DebugQuestion == null && File.Exists(file) && _editor.IsOpen && _editor.CurrentDeckName == doomed;
                // Enter on the start (Cancel) keeps it too.
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                yield return Press(new[] { Key.Enter });
                bool enterKept = _editor.DebugQuestion == null && File.Exists(file);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck"));
                bool deleted = !File.Exists(file) && _editor.DebugQuestion == null && _editor.CurrentDeckName != doomed && Status() == $"Deleted {doomed}.";
                Report($"S1-8. Delete deck… asks first (\"{q?.title}\" / \"{q?.body}\" / {string.Join(",", q?.buttons ?? Array.Empty<string>())}, on {q?.highlighted}); Left {left}, Right {right}; Esc keeps the file ({escKept}), so does Enter on Cancel ({enterKept}); Delete deck deletes it, opens a new deck ({_editor.CurrentDeckName}) and says \"{Status()}\"",
                    saved && words && left == "Delete deck" && right == "Cancel" && escKept && enterKept && deleted);
            }

            // ==== S1-9 the Clear deck question ============================================================================
            {
                yield return OpenFree(barDeck);
                var ten = forty.Take(10).ToList();
                _editor.DebugSetDeck(ten, Array.Empty<uint>());
                yield return Frames(2);
                yield return Bar("clear");
                var q = _editor.DebugQuestion;
                bool words = q is { } qq && qq.id == "clear" && qq.title == $"Clear all 10 cards from {barDeck}?" && qq.body == "Main, Extra and Side empty out. Undo brings them back."
                             && qq.buttons.SequenceEqual(new[] { "Clear deck", "Cancel" }) && qq.highlighted == "Cancel";
                yield return Click(_editor.DebugQuestionButtonOnScreen("Cancel"));
                bool kept = _editor.DebugQuestion == null && Cards() == 10;
                yield return Bar("clear");
                yield return Click(_editor.DebugQuestionButtonOnScreen("Clear deck"));
                bool cleared = _editor.DebugQuestion == null && Cards() == 0;
                yield return Press(new[] { Key.LeftCtrl, Key.Z });
                bool undone = Cards() == 10;
                _editor.DebugSetDeck(ten.Take(9), Array.Empty<uint>());
                yield return Frames(2);
                yield return Bar("clear");
                bool nine = _editor.DebugQuestion == null && Cards() == 0;
                Report($"S1-9. Clear deck with 10 cards asks (\"{q?.title}\" / \"{q?.body}\" / {string.Join(",", q?.buttons ?? Array.Empty<string>())}, on {q?.highlighted}); Cancel keeps them ({kept}); Clear deck clears ({cleared}) and Undo brings them back ({undone}); 9 cards clear at once ({nine})",
                    words && kept && cleared && undone && nine);
                _editor.DebugSetDeck(forty, Array.Empty<uint>());
                yield return Press(new[] { Key.LeftCtrl, Key.S });
            }

            // ==== Fix round 1: Delete acts on the open deck's file only, never on the name typed in the field (delete:byname) ===
            {
                const string delA = "redesign delete a", delB = "redesign delete b";
                string? DeleteTip() => Named("DeleteItem")?.GetComponent<TipOnHover>()?.Body;
                IEnumerator OpenMenu() { yield return Click(_editor.DebugNameMenuButtonOnScreen); }
                IEnumerator CloseMenu() { if (_editor.DebugNameMenuOpen) yield return Press(new[] { Key.Escape }); }
                void TypeName(string n) => _editor.DebugTextFields().First(f => f.name == "deck name").field.text = n; // as typing does (no save)
                const string noFile = "This deck has no file yet, so there is nothing to delete.";

                // (a) Saved as A, then New and A's name typed: Delete deck… is off (no file yet) and A's file stays.
                yield return OpenFree(delA);
                bool aSaved = File.Exists(DeckFile(delA));
                yield return Bar("new");
                if (_editor.DebugLeaveDialogOpen) _editor.DebugLeaveAnswer("discard");
                yield return Frames(2);
                TypeName(delA);
                yield return Frames(2);
                yield return OpenMenu();
                var rowA = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                var tipA = DeleteTip();
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                bool askedA = _editor.DebugQuestion != null;
                if (askedA) yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck")); // (the bug's path: it must not have been offered)
                yield return CloseMenu();
                var statusA = _editor.DebugDelete(); // and Delete's own path (the Deck menu, the keys) refuses too
                if (_editor.DebugQuestion != null) _editor.DebugAnswerQuestion("Delete deck");
                yield return Frames(2);
                Report($"Delete (a): a new deck named like your saved {delA}: Delete deck… is off (\"{rowA}\", tooltip \"{tipA}\"), a click asks nothing ({!askedA}), Delete itself says \"{Plain(statusA)}\"; {delA}.ydk still there ({File.Exists(DeckFile(delA))})",
                    aSaved && rowA == "Delete deck… ·  · off" && tipA == noFile && !askedA && Plain(statusA) == noFile && File.Exists(DeckFile(delA)));

                // (b) A open, B's name typed (not saved): the question names A, Delete deck removes A only.
                yield return OpenFree(delB);
                yield return OpenFree(delA);
                TypeName(delB);
                yield return Frames(2);
                yield return OpenMenu();
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                var titleB = _editor.DebugQuestion?.title ?? "";
                yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck"));
                Report($"Delete (b): {delA} open with {delB} typed in the name field: the question reads \"{titleB}\"; Delete deck removes {delA}.ydk ({!File.Exists(DeckFile(delA))}) and keeps {delB}.ydk ({File.Exists(DeckFile(delB))}); \"{Status()}\"",
                    titleB == $"Delete {delA}?" && !File.Exists(DeckFile(delA)) && File.Exists(DeckFile(delB)) && Status() == $"Deleted {delA}.");

                // (c) The campaign: New, the campaign deck's own name typed: nothing to delete, its file stays.
                yield return OpenCampaign();
                var campFile = DeckFile(profile.Deck);
                bool campThere = File.Exists(campFile);
                var campBytes = campThere ? File.ReadAllText(campFile) : "";
                yield return Bar("new");
                if (_editor.DebugLeaveDialogOpen) _editor.DebugLeaveAnswer("discard");
                yield return Frames(2);
                TypeName(profile.Deck);
                yield return Frames(2);
                yield return OpenMenu();
                var rowC = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                if (_editor.DebugQuestion != null) yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck"));
                yield return CloseMenu();
                var statusC = _editor.DebugDelete();
                if (_editor.DebugQuestion != null) _editor.DebugAnswerQuestion("Delete deck");
                yield return Frames(2);
                Report($"Delete (c): the campaign, New with the campaign deck's name {profile.Deck} typed: Delete deck… off (\"{rowC}\"), Delete says \"{Plain(statusC)}\"; the campaign deck's file is untouched ({campThere}: {File.Exists(campFile) && File.ReadAllText(campFile) == campBytes})",
                    campThere && rowC == "Delete deck… ·  · off" && File.Exists(campFile) && File.ReadAllText(campFile) == campBytes);
                if (_editor.IsOpen) _editor.Close();

                // (d) The cup's lock (DeckEditor.CupLocked, as the Weekend Cup's screen sets it): another deck open with the locked
                // deck's name typed: the question names the open deck, and the locked file survives its delete.
                var lockedBefore = DeckEditor.CupLocked;
                EditorBarRestore = () => DeckEditor.CupLocked = lockedBefore; // (put back by EditorBarRows' finally if a step throws)
                yield return OpenFree(delA); // the locked deck
                yield return OpenFree(delB);
                DeckEditor.CupLocked = n => n == delA;
                TypeName(delA);
                yield return Frames(2);
                yield return OpenMenu();
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                var titleD = _editor.DebugQuestion?.title ?? "";
                yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck"));
                Report($"Delete (d): {delB} open with the cup-locked {delA}'s name typed: the question reads \"{titleD}\"; Delete deck removes {delB} ({!File.Exists(DeckFile(delB))}) and the locked file survives ({File.Exists(DeckFile(delA))})",
                    titleD == $"Delete {delB}?" && !File.Exists(DeckFile(delB)) && File.Exists(DeckFile(delA)));

                // The refusals: a cup-locked deck open, and a campaign deck in free play.
                _editor.Close();
                _editor.Open(delA);
                yield return Frames(3);
                yield return OpenMenu();
                var rowLock = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                var tipLock = DeleteTip();
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                bool lockAsked = _editor.DebugQuestion != null;
                if (lockAsked) _editor.DebugAnswerQuestion("Cancel");
                yield return CloseMenu();
                var lockWords = $"{delA} is in the Weekend Cup until you're out: it can't be saved over or deleted. Save as new keeps your changes.";
                Report($"a cup-locked deck: Delete deck… off (\"{rowLock}\") with the lock notice as its tooltip (\"{tipLock}\"); a click asks nothing ({!lockAsked}); the file stays ({File.Exists(DeckFile(delA))})",
                    rowLock == "Delete deck… ·  · off" && tipLock == lockWords && !lockAsked && File.Exists(DeckFile(delA)));
                DeckEditor.CupLocked = lockedBefore;
                EditorBarRestore = null;
                _editor.Close();
                _editor.Open(profile.Deck); // a campaign deck, in free play
                yield return Frames(3);
                yield return OpenMenu();
                var rowCamp = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                var tipCamp = DeleteTip();
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                bool campAsked = _editor.DebugQuestion != null;
                if (campAsked) _editor.DebugAnswerQuestion("Cancel");
                yield return CloseMenu();
                Report($"a campaign deck in free play: Delete deck… off (\"{rowCamp}\"), tooltip \"{tipCamp}\"; a click asks nothing ({!campAsked}); the file stays ({File.Exists(campFile)})",
                    rowCamp == "Delete deck… ·  · off" && tipCamp == "Campaign decks are deleted from the campaign (Campaign > Edit deck)." && !campAsked && File.Exists(campFile));
                _editor.Close();

                // The deck you play in the campaign (owner, 2026-12-12, JAK-115 item 2): Delete deck… is off with the reason, Delete says
                // it and asks nothing, the file and the campaign's pick stay; another campaign deck still asks (delete:current).
                {
                    var playing = profile.Deck;
                    yield return OpenCampaign();
                    var playBytes = File.Exists(campFile) ? File.ReadAllText(campFile) : "";
                    yield return OpenMenu();
                    var rowPlay = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                    var tipPlay = DeleteTip();
                    yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                    bool playAsked = _editor.DebugQuestion != null;
                    if (playAsked) _editor.DebugAnswerQuestion("Cancel");
                    yield return CloseMenu();
                    var statusPlay = _editor.DebugDelete();
                    bool playAsked2 = _editor.DebugQuestion != null;
                    if (playAsked2) _editor.DebugAnswerQuestion("Cancel");
                    yield return Frames(2);
                    var playWords = $"{playing} is the deck you play in the campaign. Choose another deck on the campaign page first, then delete this one.";
                    bool playKept = File.Exists(campFile) && File.ReadAllText(campFile) == playBytes && profile.Deck == playing;
                    // Another campaign deck (saved as a copy here, so not the one played): offered, and its question opens.
                    const string otherCamp = "redesign other campaign deck";
                    _editor.DebugSaveAsNew(otherCamp);
                    yield return Frames(2);
                    var otherName = _editor.CurrentDeckName;
                    yield return OpenMenu();
                    var rowOther = _editor.DebugNameMenuRows().ElementAtOrDefault(3) ?? "";
                    yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                    var otherTitle = _editor.DebugQuestion?.title ?? "";
                    if (_editor.DebugQuestion != null) _editor.DebugAnswerQuestion("Cancel");
                    yield return CloseMenu();
                    bool otherKept = File.Exists(DeckFile(otherName));
                    Report($"the deck you play in the campaign ({playing}): Delete deck… off (\"{rowPlay}\") with the reason as its tooltip (\"{tipPlay}\"); a click asks nothing ({!playAsked}); Delete says \"{Plain(statusPlay)}\" and asks nothing ({!playAsked2}); the file and the campaign's pick stay ({playKept}); another campaign deck ({otherName}): the row \"{rowOther}\", its question \"{otherTitle}\" (Cancel: the file stays {otherKept})",
                        rowPlay == "Delete deck… ·  · off" && tipPlay == playWords && !playAsked && Plain(statusPlay) == playWords && !playAsked2 && playKept
                        && rowOther == "Delete deck… ·  · on" && otherTitle == $"Delete {otherName}?" && otherKept);
                    _editor.Close();
                    if (File.Exists(DeckFile(otherName))) File.Delete(DeckFile(otherName));
                    _library.Refresh();
                }
                foreach (var n in new[] { delA, delB }) if (File.Exists(DeckFile(n))) File.Delete(DeckFile(n));
                _library.Refresh();
            }

            // ==== Fix round 2: a recovery bar left up doesn't hide the change messages (recovery:covers) ================
            {
                yield return OpenFree(barDeck);
                _editor.Close();
                var recovery = Path.Combine(own, "recovery.txt");
                File.WriteAllText(recovery, "#recovery " + barDeck + "\n#recovery-time 2026-12-11 10:00\n#created by check\n#main\n" + string.Join("\n", forty.Take(10)) + "\n#extra\n!side\n");
                _editor.Open(barDeck);
                yield return Frames(4);
                bool offered = _editor.DebugRecoveryOffered;
                var extraCard = _cardPack.All.First(c => c.Alias == 0 && c.IsExtraDeckMonster && c.Code < 100000000);
                // Cards the deck doesn't hold yet (its forty are 3 copies each: one more would be refused, a different message).
                var fresh = _cardPack.All.Where(c => c.Alias == 0 && (c.Type & CardType.Monster) != 0 && (c.Type & 0x10) != 0 && (c.Type & 0x20) == 0
                                                     && (c.Type & 0x4000) == 0 && !c.IsExtraDeckMonster && c.Code < 100000000 && !forty.Contains(c.Code)).Take(2).ToList();
                var lines = new List<string>();
                bool ok = offered;
                var box = BanBox();
                var boxRect = box != null ? Lay(box) : new Rect(-1, -1, 0, 0);
                foreach (var (where, search, right) in new[] { ("Main", fresh[0].Code, false), ("Extra", extraCard.Code, false), ("Side", fresh[1].Code, true) })
                {
                    var name = _cardPack.Get(search)!.Name;
                    _editor.DebugSearch(name, CardSearch.SearchMode.NameOnly);
                    yield return Frames(3);
                    int slot = Math.Max(0, _editor.DebugPageNames().IndexOf(name));
                    if (right) yield return RightClick(_editor.DebugResultOnScreen(slot));
                    else { yield return Click(_editor.DebugResultOnScreen(slot)); yield return Click(_editor.DebugResultOnScreen(slot)); }
                    yield return Frames(3);
                    // The message fades in over DeckEditor.PillIn (0.12 s) and then holds: wait for it to pass half (up to 120
                    // frames), or three fast frames read it at 0.49 and the row fails on frame timing. Hidden, it stays at 0.
                    for (int f = 0; f < 120 && !(_editor.DebugPill is { } fading && fading.section == where && fading.alpha > 0.5f); f++) yield return null;
                    var pill = _editor.DebugPill;
                    var pillRt = Named("ChangePill");
                    var bar = Named("RecoveryBar");
                    bool shows = pill is { } p && p.section == where && p.alpha > 0.5f && pillRt != null;
                    bool clear = where != "Main" || (pillRt != null && bar != null && !Lay(pillRt).Overlaps(Lay(bar)) && !Lay(pillRt).Overlaps(boxRect));
                    lines.Add($"{where}: message {(pill is { } pp ? $"\"{pp.text}\" ({pp.section}, alpha {pp.alpha:0.00})" : "none")}{(where == "Main" ? $", at {(pillRt != null ? Shown(Lay(pillRt)) : "-")} (the bar {(bar != null ? Shown(Lay(bar)) : "gone")}, the ban list box {Shown(boxRect)}): clear {clear}" : "")}");
                    ok &= shows && clear && _editor.DebugRecoveryOffered;
                }
                Report($"with the recovery bar left up ({offered}, still up {_editor.DebugRecoveryOffered}), a change to Main, Extra and Side each shows its message: {string.Join("; ", lines)}", ok);
                _editor.DebugSearch("");
                _editor.Close();
                if (File.Exists(recovery)) File.Delete(recovery);
            }

            // ==== Fix round 3: a click on a dialog's panel isn't Cancel (dialog:panelclick) =============================
            {
                // The Text that reads exactly this (a dialog's title: a prefix would also find its buttons, "Delete deck").
                Vector2? TextOnScreen(string exactly)
                {
                    var t = root.GetComponentsInChildren<Text>().LastOrDefault(x => x.text == exactly && x.gameObject.activeInHierarchy);
                    if (t == null) return null;
                    var rt = (RectTransform)t.transform;
                    return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                }
                var scrim = new Vector2(12, 12); // the window's corner: only the scrim is there
                var lines = new List<string>();
                bool ok = true;
                // The label dialog: "Combo" typed, clicks on the title and on the gap between the field and the buttons.
                yield return OpenFree(barDeck);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                var field = _editor.DebugTextFields().FirstOrDefault(f => f.name == "label").field;
                if (field != null) field.text = "Combo";
                yield return Click(TextOnScreen($"Label / folder for {barDeck}"));
                bool afterTitle = _editor.DebugLabelDialogOpen && _editor.DebugLabelDialog.field == "Combo";
                Vector2? gap = null;
                if (field != null)
                {
                    var frt = (RectTransform)field.transform;
                    var under = frt.TransformPoint(new Vector3(frt.rect.xMin + 20, frt.rect.yMin - 6, 0)); // 6 under the field, left of the buttons
                    gap = RectTransformUtility.WorldToScreenPoint(null, under);
                }
                yield return Click(gap);
                bool afterGap = _editor.DebugLabelDialogOpen && _editor.DebugLabelDialog.field == "Combo";
                yield return Click(scrim);
                bool scrimCancels = !_editor.DebugLabelDialogOpen && _editor.DebugDeck.deck.Note("label") == "";
                lines.Add($"label dialog: title click keeps it {afterTitle}, gap click keeps it {afterGap} (text \"Combo\"), the scrim cancels {scrimCancels}");
                ok &= afterTitle && afterGap && scrimCancels && gap != null;
                // The Delete and Clear questions, the leave question, the name dialog: a click on the title keeps each open.
                IEnumerator Check(string what, Func<IEnumerator> open, Func<bool> isOpen, Func<string> title, Func<IEnumerator> close)
                {
                    yield return open();
                    yield return Frames(2);
                    bool opened = isOpen();
                    var shownTitle = title();
                    var at = TextOnScreen(shownTitle);
                    yield return Click(at);
                    bool still = isOpen();
                    lines.Add($"{what}: opened {opened}, a click on its title (\"{shownTitle}\", found {at != null}) keeps it {still}");
                    ok &= opened && at != null && still;
                    yield return close();
                    yield return Frames(2);
                }
                yield return Check("the Delete question", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Then(() => Click(_editor.DebugNameMenuItemOnScreen(3)))),
                    () => _editor.DebugQuestion?.id == "delete", () => _editor.DebugQuestion?.title ?? "", () => Press(new[] { Key.Escape }));
                yield return Check("the Clear question", () => Bar("clear"), () => _editor.DebugQuestion?.id == "clear", () => _editor.DebugQuestion?.title ?? "", () => Press(new[] { Key.Escape }));
                yield return Check("the name dialog (Save as)", () => Press(new[] { Key.LeftCtrl, Key.LeftShift, Key.S }), () => _editor.DebugNameDialogOpen, () => _editor.DebugNameDialogTitle, () => Press(new[] { Key.Escape }));
                yield return Click(_editor.DebugResultOnScreen(0));
                yield return Click(_editor.DebugResultOnScreen(0)); // a change: Back asks
                yield return Check("the leave question", () => Bar("back"), () => _editor.DebugLeaveDialogOpen, () => _editor.DebugLeaveDialogTitle, () => Then(() => { _editor.DebugLeaveAnswer("cancel"); return Frames(1); }));
                Report($"a click on a dialog's panel isn't Cancel: {string.Join("; ", lines)}", ok);
                yield return Press(new[] { Key.LeftCtrl, Key.S });
            }

            // ==== Fix round 4: Set label with the label unchanged isn't a change (label:alwaysdirty) ====================
            {
                yield return OpenFree(barDeck);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                yield return Press(new[] { Key.Enter }); // Set label, the field as it opened (no label)
                yield return Frames(2);
                bool sameClean = !_editor.DebugLabelDialogOpen && !_editor.DebugUnsavedMark && !_editor.DebugDirty;
                yield return Bar("back");
                bool leftAtOnce = !_editor.IsOpen && !_editor.DebugLeaveDialogOpen;
                if (_editor.DebugLeaveDialogOpen) _editor.DebugLeaveAnswer("discard");
                yield return Frames(2);
                _editor.Open(barDeck);
                yield return Frames(3);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                var lf = _editor.DebugTextFields().FirstOrDefault(f => f.name == "label").field;
                if (lf != null) lf.text = "Changed";
                yield return Press(new[] { Key.Enter });
                yield return Frames(2);
                bool changedDirty = _editor.DebugUnsavedMark && _editor.DebugDirty && _editor.DebugDeck.deck.Note("label") == "Changed";
                Report($"Set label with the label as it was: no \"● Unsaved\" ({sameClean}) and Back leaves without asking ({leftAtOnce}); a changed label is a change ({changedDirty})",
                    sameClean && leftAtOnce && changedDirty);
                _editor.DebugSetLabel("");
                _editor.Close();
            }

            // ==== S1-11 the ban list box on the context row; the arrows gone =============================================
            {
                yield return OpenFree(barDeck);
                var bar = _editor.DebugBar();
                var box = BanBox();
                var boxRect = box != null ? Lay(box) : Rect.zero;
                bool arrowsGone = _editor.DebugButtonOnScreen("<") == null && _editor.DebugButtonOnScreen(">") == null;
                bool clear = box != null && bar.All(b => !b.rect.Overlaps(boxRect)) && boxRect.yMin >= bar.Max(b => b.rect.yMax) && boxRect.yMax <= 138 && boxRect.xMin >= 410 && boxRect.xMax <= 1390 + 0.5f;
                var orderRows = _editor.DebugMenuOrder();
                yield return Press(new[] { Key.L });
                var menuRows = _editor.DebugBanMenuRows().Where(r => !r.StartsWith("# ")).Select(r => r.TrimStart('✓', ' ').Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
                bool byL = _editor.DebugBanMenuOpen;
                yield return Press(new[] { Key.Escape });
                Report($"S1-11. no < or > button anywhere ({arrowsGone}); the ban list box sits on the context row under the bar ({Shown(boxRect)}, clear of every bar button and inside the middle column: {clear}); L opens its menu ({byL}); the stepping order is the menu's ({orderRows.Count} lists, same: {orderRows.SequenceEqual(menuRows)})",
                    arrowsGone && clear && byL && orderRows.Count > 3 && orderRows.SequenceEqual(menuRows));
            }

            // ==== The context row's bars and the change message: clear of the ban list box and the bar ====================
            {
                yield return OpenFree(barDeck);
                var bar = _editor.DebugBar();
                var box = BanBox();
                var boxRect = box != null ? Lay(box) : new Rect(-1, -1, 0, 0);
                float barBottom = bar.Max(b => b.rect.yMax);
                var seen = new List<string>();
                bool ok = box != null;
                // (Stage 2, 4.13: Save's bars lie over the whole context row, the ban list box included, at 406,98,998x40; what they
                // must clear is the bar above and the Main header below. The change message and the header still clear the box.)
                Rect headerRect = new Rect(-1, -1, 0, 0);
                void Look(string what, Rect r, bool overContextRow = false)
                {
                    bool good = (overContextRow ? !r.Overlaps(headerRect) && Mathf.Abs(r.y - 98) < 0.6f && Mathf.Abs(r.height - 40) < 0.6f : !r.Overlaps(boxRect)) && r.yMin >= barBottom && r.width > 0;
                    seen.Add($"{what} {Shown(r)}{(good ? "" : " OVERLAPS")}");
                    ok &= good;
                }
                // The change message (a card added by click) and the Main header's ink.
                yield return Click(_editor.DebugResultOnScreen(1));
                yield return Click(_editor.DebugResultOnScreen(1));
                yield return Frames(3);
                var pill = Named("ChangePill");
                if (pill != null)
                {
                    Look("change message", Lay(pill));
                    // (Stage 2, 4.9: Main's message ends 8 left of the Legal chip; it never lies over it. `context:pill` puts it back.)
                    if (_editor.DebugLegalChip is { } chip && Lay(pill).Overlaps(chip.rect)) { seen.Add($"change message OVER the Legal chip {Shown(chip.rect)}"); ok = false; }
                }
                else { seen.Add("change message MISSING"); ok = false; }
                var header = Plain(_editor.DebugHeader(DeckSection.Main));
                var headerText = root.GetComponentsInChildren<Text>().FirstOrDefault(t => Plain(t.text) == header && header.Length > 0);
                if (headerText != null)
                {
                    var hr = Lay((RectTransform)headerText.transform);
                    headerRect = hr;
                    float ink = Ui.LineWidth(Plain(headerText.text), headerText.font, headerText.fontSize);
                    Look("Main header's ink", new Rect(hr.x, hr.y, Mathf.Min(ink, hr.width), hr.height));
                }
                else { seen.Add("Main header MISSING"); ok = false; }
                // Save's bar (how to save), the rename bar, the recovery bar.
                _editor.DebugAskHowToSave(true);
                yield return Frames(2);
                if (Named("SaveBar") is RectTransform sb) Look("Save's bar", Lay(sb), overContextRow: true); else { seen.Add("Save's bar MISSING"); ok = false; }
                _editor.DebugAskHowToSave(false);
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = barDeck + " renamed";
                yield return Bar("save");
                if (Named("RenameBar") is RectTransform rb) Look("the rename bar", Lay(rb), overContextRow: true); else { seen.Add("the rename bar MISSING"); ok = false; }
                var shown = _editor.DebugRenameBarShown;
                _editor.DebugRenameAnswer("cancel");
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = barDeck;
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                Report($"the context row: {string.Join("; ", seen)}; the message and the header clear of the ban list box {Shown(boxRect)}, Save's bars over the context row and clear of the Main header, none over the bar (its bottom {barBottom:0}); the rename bar shows \"{shown}\"",
                    ok && Regex.IsMatch(shown, @"^Rename .+ to .+\?$"));
            }

            // ==== Every old control's job, by mouse (spec 3.8's table) ====================================================
            {
                var notes = new List<string>();
                yield return OpenFree(barDeck);
                // A step passes only when its check was false before it and true after: nothing left by the step before counts.
                IEnumerator Job(string what, Func<IEnumerator> act, Func<bool> done)
                {
                    bool already = done();
                    yield return act();
                    yield return Frames(3);
                    bool ok = !already && done();
                    notes.Add($"{what} {(ok ? "ok" : already ? "FAIL (already true before the step)" : "FAIL")}");
                }
                int c0 = Cards();
                yield return Click(_editor.DebugResultOnScreen(2));
                yield return Click(_editor.DebugResultOnScreen(2));
                yield return Job("Undo", () => Bar("undo"), () => Cards() == c0);
                yield return Job("Redo", () => Bar("redo"), () => Cards() == c0 + 1);
                string savedFile() => File.Exists(DeckFile(barDeck)) ? File.ReadAllText(DeckFile(barDeck)) : "";
                var fileBefore = savedFile();
                yield return Job("Save", () => Bar("save"), () => !_editor.DebugDirty && savedFile() != fileBefore && savedFile().Contains(_editor.DebugDeck.deck.Main.Last().ToString()));
                // Sort from a known unsorted order (a Trap, a Spell, two monsters): after, the order Sort's rule gives.
                _editor.DebugSetDeck(unsorted, Array.Empty<uint>());
                yield return Frames(2);
                yield return Job("Sort", () => Bar("sort"), () => _editor.DebugDeck.deck.Main.SequenceEqual(sortedOrder) && !sortedOrder.SequenceEqual(unsorted));
                yield return Job("Test hand", () => Bar("hand"), () => _editor.TestHandOpen);
                yield return Press(new[] { Key.Escape });
                // (The forty back before saving: Save over the file with Sort's 4 cards would rightly ask how to save, "replaces most".)
                _editor.DebugSetDeck(forty, Array.Empty<uint>());
                yield return Bar("save");
                bool savedPlain = !_editor.DebugDirty && !_editor.DebugTextFields().Any(t => t.name == "save-as name");
                if (!savedPlain) notes.Add("(Save before Decks… left the deck unsaved or Save's bar up) FAIL");
                yield return Job("Decks…", () => Bar("decks"), () => _editor.DebugBrowserOpen);
                yield return Press(new[] { Key.Escape });
                var copyName = $"{barDeck} (copy)";
                yield return Job("Copy", () => Bar("copy"), () => _editor.CurrentDeckName == copyName && File.Exists(DeckFile(copyName)));
                yield return Job("Rename… (▼ row 1)", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Then(() => Click(_editor.DebugNameMenuItemOnScreen(1)))), () => _editor.DebugNameDialogOpen);
                yield return Press(new[] { Key.Escape });
                yield return Job("Save as… (▼ row 0)", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Then(() => Click(_editor.DebugNameMenuItemOnScreen(0)))), () => _editor.DebugNameDialogOpen);
                yield return Press(new[] { Key.Escape });
                yield return Job("Delete (▼ row 3, then Delete deck)", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Then(() => Click(_editor.DebugNameMenuItemOnScreen(3)))).Concat(Then(() => Click(_editor.DebugQuestionButtonOnScreen("Delete deck")))),
                    () => !File.Exists(DeckFile(copyName)));
                yield return OpenFree(barDeck);
                GUIUtility.systemCopyBuffer = "redesign check sentinel"; // (Export must write it: a link left by a step before can't pass)
                yield return Job("Export (Import / Export ▼)", () => Bar("files").Concat(Then(() => Click(_editor.DebugFilesRowOnScreen("export")))), () => GUIUtility.systemCopyBuffer == DeckCodes.ToYdke(_editor.DebugDeck.deck));
                _editor.DebugSetDeck(forty.Take(3), Array.Empty<uint>());
                yield return Job("Import (Import / Export ▼)", () => Bar("files").Concat(Then(() => Click(_editor.DebugFilesRowOnScreen("clipboard")))), () => Cards() == 40);
                GUIUtility.systemCopyBuffer = clipboard0;
                yield return Job("the ban list box", () => Click(_editor.DebugBanSelectOnScreen), () => _editor.DebugBanMenuOpen);
                yield return Press(new[] { Key.Escape });
                yield return Job("Clear deck", () => Bar("clear").Concat(Then(() => Click(_editor.DebugQuestionButtonOnScreen("Clear deck")))), () => Cards() == 0);
                yield return Press(new[] { Key.LeftCtrl, Key.Z });
                yield return Bar("save");
                yield return Job("New", () => Bar("new"), () => _editor.CurrentDeckName != barDeck && Cards() == 0);
                // The campaign's Build for me.
                yield return OpenCampaign();
                yield return Job("Recipe", () => Bar("recipe"), () => _editor.DebugRecipeMenuOpen);
                if (Picker.AnyOpen) Picker.Close();
                yield return Frames(3);
                yield return Click(_editor.DebugResultOnScreen(0)); // a card on the left (Build builds around it)
                var s0 = Status();
                yield return Job("Build around card", () => Bar("build"), () => Status() != s0);
                yield return Press(new[] { Key.LeftCtrl, Key.Z });
                var s1 = Status();
                yield return Job("Auto-fix", () => Bar("autofix"), () => Status() != s1);
                yield return Press(new[] { Key.LeftCtrl, Key.Z });
                // Back last: with the changes undone it may still ask (Undo is a change): Don't save leaves.
                yield return Job("Back", () => Bar("back"), () => !_editor.IsOpen || _editor.DebugLeaveDialogOpen);
                if (_editor.DebugLeaveDialogOpen) { _editor.DebugLeaveAnswer("discard"); yield return Frames(3); }
                Report($"every old control's job by mouse through the new bar and its menus: {string.Join(", ", notes)}", notes.All(n => n.EndsWith(" ok")) && !_editor.IsOpen);
            }

            // ==== ... and by keyboard: the keys, and the menus' own keys ==================================================
            {
                var notes = new List<string>();
                // A step passes only when its check was false before it and true after: nothing left by the step before counts.
                IEnumerator Job(string what, Func<IEnumerator> act, Func<bool> done)
                {
                    bool already = done();
                    yield return act();
                    yield return Frames(3);
                    bool ok = !already && done();
                    notes.Add($"{what} {(ok ? "ok" : already ? "FAIL (already true before the step)" : "FAIL")}");
                }
                IEnumerator Keys(params Key[] k) { yield return Press(k); }
                yield return OpenFree(barDeck);
                int c0 = Cards();
                yield return Click(_editor.DebugResultOnScreen(2));
                yield return Click(_editor.DebugResultOnScreen(2));
                yield return Job("Undo (Ctrl+Z)", () => Keys(Key.LeftCtrl, Key.Z), () => Cards() == c0);
                yield return Job("Redo (Ctrl+Y)", () => Keys(Key.LeftCtrl, Key.Y), () => Cards() == c0 + 1);
                var keysFileBefore = File.Exists(DeckFile(barDeck)) ? File.ReadAllText(DeckFile(barDeck)) : "";
                yield return Job("Save (Ctrl+S)", () => Keys(Key.LeftCtrl, Key.S),
                    () => !_editor.DebugDirty && File.Exists(DeckFile(barDeck)) && File.ReadAllText(DeckFile(barDeck)) != keysFileBefore);
                yield return Job("Save as… (Ctrl+Shift+S)", () => Keys(Key.LeftCtrl, Key.LeftShift, Key.S), () => _editor.DebugNameDialogOpen);
                yield return Press(new[] { Key.Escape });
                yield return Job("Rename… (F2)", () => Keys(Key.F2), () => _editor.DebugNameDialogOpen);
                yield return Press(new[] { Key.Escape });
                yield return Job("the ban list (L)", () => Keys(Key.L), () => _editor.DebugBanMenuOpen);
                yield return Press(new[] { Key.Escape });
                // The name menu by the keys once open: Down to Label / folder…, Enter; Down to Delete deck…, Enter, Left, Enter.
                yield return Job("Label / folder… (▼, Down Down, Enter)", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Keys(Key.DownArrow)).Concat(Keys(Key.DownArrow)).Concat(Keys(Key.Enter)),
                    () => _editor.DebugLabelDialogOpen);
                yield return Press(new[] { Key.Escape });
                GUIUtility.systemCopyBuffer = "redesign check sentinel";
                yield return Job("Export (Import / Export ▼, Down Down, Enter)", () => Bar("files").Concat(Keys(Key.DownArrow)).Concat(Keys(Key.DownArrow)).Concat(Keys(Key.Enter)),
                    () => GUIUtility.systemCopyBuffer == DeckCodes.ToYdke(_editor.DebugDeck.deck) && !_editor.DebugFilesMenuOpen);
                GUIUtility.systemCopyBuffer = clipboard0;
                const string doomed = "redesign delete by keys";
                yield return OpenFree(doomed);
                yield return Job("Delete (▼, Down ×3, Enter; Left, Enter)", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Keys(Key.DownArrow)).Concat(Keys(Key.DownArrow)).Concat(Keys(Key.DownArrow)).Concat(Keys(Key.Enter))
                        .Concat(Keys(Key.LeftArrow)).Concat(Keys(Key.Enter)),
                    () => !File.Exists(DeckFile(doomed)));
                yield return OpenCampaign();
                yield return Job("Recipe (R)", () => Keys(Key.R), () => _editor.DebugRecipeMenuOpen);
                if (Picker.AnyOpen) Picker.Close();
                yield return Frames(3);
                yield return Job("Back (Esc)", () => Keys(Key.Escape), () => !_editor.IsOpen || _editor.DebugLeaveDialogOpen);
                if (_editor.DebugLeaveDialogOpen) { _editor.DebugLeaveAnswer("discard"); yield return Frames(3); }
                Report($"the jobs that have keys, by keyboard (and the new menus by their own keys): {string.Join(", ", notes)}", notes.All(n => n.EndsWith(" ok")));
            }

            // ==== Esc closes each new panel, the top one first =============================================================
            {
                string Open()
                {
                    var o = new List<string>();
                    if (_editor.DebugQuestion != null) o.Add("question");
                    if (_editor.DebugLabelDialogOpen) o.Add("label");
                    if (_editor.DebugNameMenuOpen) o.Add("namemenu");
                    if (_editor.DebugFilesMenuOpen) o.Add("files");
                    if (_editor.TestHandOpen) o.Add("hand");
                    if (_editor.DebugMoreOpen) o.Add("more");
                    if (_editor.DebugLeaveDialogOpen) o.Add("leave");
                    if (_editor.IsOpen) o.Add("editor");
                    return string.Join(" ", o);
                }
                var lines = new List<string>();
                bool ok = true;
                foreach (var (what, open) in new (string, Func<IEnumerator>)[]
                         {
                             ("files", () => Bar("files")),
                             ("namemenu", () => Click(_editor.DebugNameMenuButtonOnScreen)),
                             ("label", () => Click(_editor.DebugNameMenuButtonOnScreen).Concat(Then(() => Click(_editor.DebugNameMenuItemOnScreen(2))))),
                             ("question", () => Bar("clear")),
                         })
                {
                    yield return OpenFree(barDeck);
                    _editor.DebugToggleMore();
                    _editor.DebugShowTestHand();
                    yield return Frames(3);
                    yield return open();
                    var seen = new List<string> { Open() };
                    for (int i = 0; i < 4; i++) { yield return Press(new[] { Key.Escape }); yield return Frames(2); seen.Add(Open()); }
                    var want = new[] { $"{what} hand more editor", "hand more editor", "more editor", "editor", "" };
                    bool good = seen.SequenceEqual(want);
                    lines.Add($"{what}: {string.Join(" | ", seen)}{(good ? "" : " (WANTED " + string.Join(" | ", want) + ")")}");
                    ok &= good;
                }
                Report($"Esc closes each new panel first (over the test hand and More), then the rest one at a time, then leaves: {string.Join("; ", lines)}", ok);
            }

            // ==== S1-4 the fit, and the screenshots, at 1280x720, 1280x800 and 1920x1080 ==================================
            {
                var lines = new List<string>();
                bool ok = true;
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    if (Screen.width != w || Screen.height != h)
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                    }
                    foreach (var campaign in new[] { false, true })
                    {
                        if (campaign) yield return OpenCampaign(); else yield return OpenFree(barDeck);
                        yield return Frames(3);
                        var bar = _editor.DebugBar();
                        float scale = root.lossyScale.x;
                        var notes = new List<string>();
                        float smallest = float.MaxValue;
                        foreach (var b in bar)
                        {
                            float sw = b.rect.width * scale, sh = b.rect.height * scale;
                            smallest = Mathf.Min(smallest, Mathf.Min(sw, sh));
                            if (sw < 24 - 0.05f || sh < 24 - 0.05f) notes.Add($"{b.id} {sw:0.0}x{sh:0.0} px");
                            if (b.rect.xMin < 410 - 0.5f || b.rect.xMax > 1390 + 0.5f) notes.Add($"{b.id} outside 410-1390 ({Shown(b.rect)})");
                            foreach (var o in bar) if (string.CompareOrdinal(o.id, b.id) > 0 && o.rect.Overlaps(b.rect)) notes.Add($"{b.id} overlaps {o.id}");
                            if (b.id == "namemenu") continue;
                            var look = _editor.DebugBarLook(b.id);
                            var text = BarButtonAt(b.rect)?.GetComponentInChildren<Text>();
                            if (look == null || text == null) { notes.Add($"{b.id}: no label"); continue; }
                            // (Best fit's size is in screen pixels: back to the layout's units by the canvas's scale.)
                            float size = look.Value.fontSize / scale;
                            float need = Ui.LineWidth(b.label, text.font, Mathf.Max(18, Mathf.RoundToInt(size)));
                            if (size < 17.5f || need > look.Value.labelWidth + 0.5f) notes.Add($"{b.id} \"{b.label}\" needs {need:0} at {size:0.0}, has {look.Value.labelWidth:0}");
                        }
                        lines.Add($"{Screen.width}x{Screen.height} {(campaign ? "campaign" : "free")}: smallest {smallest:0.0} px" + (notes.Count > 0 ? $" WRONG {string.Join("; ", notes)}" : ""));
                        ok &= notes.Count == 0 && Screen.width == w && Screen.height == h;
                        yield return Shot(campaign ? "bar-campaign" : "bar-free");
                        if (campaign) continue;
                        // The new panels, each shot.
                        yield return Click(_editor.DebugResultOnScreen(0));
                        yield return Click(_editor.DebugResultOnScreen(0));
                        if (w != 1280 || h != 800) yield return Shot("bar-free-unsaved"); // (1280x800's is S1-5's)
                        yield return Press(new[] { Key.LeftCtrl, Key.S });
                        yield return Bar("files");
                        yield return Shot("files-menu");
                        yield return Press(new[] { Key.Escape });
                        yield return Click(_editor.DebugNameMenuButtonOnScreen);
                        yield return Shot("name-menu");
                        yield return Click(_editor.DebugNameMenuItemOnScreen(2));
                        yield return Shot("label-dialog");
                        yield return Press(new[] { Key.Escape });
                        yield return Click(_editor.DebugNameMenuButtonOnScreen);
                        yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                        yield return Shot("delete-question");
                        yield return Press(new[] { Key.Escape });
                        yield return Bar("clear");
                        yield return Shot("clear-question");
                        yield return Press(new[] { Key.Escape });
                        bool closed = _editor.DebugQuestion == null && !_editor.DebugNameMenuOpen && !_editor.DebugFilesMenuOpen && !_editor.DebugLabelDialogOpen;
                        if (!closed) { lines.Add($"{w}x{h}: a panel left open"); ok = false; }
                    }
                }
                if (Screen.width != width0 || Screen.height != height0) Screen.SetResolution(width0, height0, mode0);
                yield return new WaitForSecondsRealtime(1.2f);
                Report($"S1-4. the bar fits: every target 24 px or more both ways, none overlapping, all inside x 410-1390, each label whole at 18 or more: {string.Join("; ", lines)}", ok);
            }

            Report($"the check's cursor diamond is off every redesign bar shot (JAK-115 10){(cursorLeft.Count > 0 ? $": STILL ON {string.Join(", ", cursorLeft)}" : "")}", cursorLeft.Count == 0);

            // Tidy: the decks this part saved go; the clipboard as it was.
            foreach (var n in new[] { barDeck, barDeck + " (copy)", "redesign delete me", "redesign delete by keys", "redesign delete a", "redesign delete b" })
                if (File.Exists(DeckFile(n))) File.Delete(DeckFile(n));
            _library.Refresh();
            GUIUtility.systemCopyBuffer = clipboard0;
            if (_editor.IsOpen) _editor.Close();
            yield return Frames(3);
        }
    }
}
#endif
