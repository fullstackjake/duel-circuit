#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s Album rows A1 to A12 (JAK-77, C4c Part 3; docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.10.4, E.10.7): the
    /// Album as an Own screen that names itself, its Start menu and the rows that run the letter keys' paths, the on-screen
    /// keyboard on its fields, the left stick, the Album over the deck editor, Find in packs in the editor as a Frame screen with
    /// the Trader's question, the shots, and one highlight under the menu and the keyboard (JAK-109). In the Highlight style
    /// with the check's test gamepad. `-padrows album` runs only these (and row 99); `-padmutant a:&lt;name&gt;` switches one Part 3
    /// behaviour off (AlbumScreen.DebugPadMutant).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The Album mutants (`-padmutant`), and the rows each must fail.</summary>
        private static readonly (string name, string rows)[] PadAlbumMutantNames =
        {
            ("a:source", "A1, A8"), ("a:menu", "A2, A4, A6, A7"), ("a:standdown", "A3"), ("a:stick", "A5"), ("a:find", "A9, A10"), ("a:twomarks", "A9, A12"),
            ("a:pickermark", "A13"), ("a:suggest", "A14"),
            ("a:stalefield", "A4"), ("a:doublemove", "A9"), ("a:keysopen", "A15"), ("a:twopicks", "A16"), ("a:stylepick", "A16"),
        };

        partial void PadRowsAlbum(PadEditorKit k, ref IEnumerator? rows) { rows = PadAlbumRows(k); }

        private IEnumerator PadAlbumRows(PadEditorKit k)
        {
            var report = k.Report;
            var mutant = PadMutantArg;
            AlbumScreen.DebugPadMutant = mutant.StartsWith("a:", StringComparison.Ordinal) ? mutant : "";
            if (PadAlbumMutantNames.Any(m => m.name == mutant))
                Debug.Log($"pad check: MUTANT \"{mutant}\" (one Album behaviour off for this run: rows {PadAlbumMutantNames.First(m => m.name == mutant).rows} must fail)");
            Picker.DebugKeepMark = mutant == "a:pickermark";
            bool skipCoverWas = AlbumScreen.DebugSkipCoverMoment;
            AlbumScreen.DebugSkipCoverMoment = true;

            IEnumerator Frames(int n) => k.Frames(n);
            IEnumerator Press(GamepadButton b)
            {
                k.State(new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(2);
            }
            // A key on the check's test keyboard (down one frame, then up).
            IEnumerator KeyPress(Key key)
            {
                InputSystem.QueueStateEvent(k.Keys, new KeyboardState(key));
                yield return k.Frames(1);
                InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                yield return k.Frames(2);
            }
            string Id() => PadFocus.DebugScreenId;
            PadKind Kind() => PadFocus.DebugScreenKind;
            string LabelOf(RectTransform? rt) => rt != null && rt.GetComponentInChildren<Text>() is Text t ? t.text : "(none)";
            string Where(RectTransform? rt) => rt == null ? "none" : $"{rt.name}@row{_editor.DebugFindRowOf(rt)}";
            string Short(string s) => s.Length > 90 ? s.Substring(0, 90) + "..." : s;
            bool FrameHolds() => PadFocus.DebugFrameRect is Rect f && PadFocus.DebugItemRect is Rect it
                                 && f.xMin <= it.xMin + 1 && f.yMin <= it.yMin + 1 && f.xMax >= it.xMax - 1 && f.yMax >= it.yMax - 1;
            IEnumerator FrameOn(RectTransform? rt)
            {
                yield return k.Engage();
                if (rt == null) yield break;
                PadFocus.FocusOn(rt);
                yield return k.Until(() => PadFocus.Current == rt, 15);
                yield return Frames(1);
            }
            // Everything a row may have left open, closed; a fresh focus.
            IEnumerator Clean()
            {
                if (PadKeyboard.Current is PadKeyboard kb) kb.Cancel();
                if (Picker.AnyOpen) Picker.Close();
                if (_album.IsOpen) _album.Close();
                _albumFromEditor = false;
                if (_shop.DebugOverEditor) _shop.DebugFinishOver();
                if (_shop.IsOpen) _shop.Close();
                if (_editor.IsOpen) _editor.Close();
                if (_scenes.IsOpen) _scenes.Close();
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                if (_menu.IsOpen) _menu.Close();
                k.State(new GamepadState());
                yield return Frames(3);
                PadFocus.DebugReset();
                yield return Frames(2);
            }
            // The Album on its Cards tab, pages, sorted by name, no filters, the cursor on the first pocket, the pad driving it.
            IEnumerator OpenAlbumCards()
            {
                yield return Clean();
                _album.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                _album.DebugFinishMoments();
                if (_album.DebugTab != AlbumScreen.Tab.Cards) _album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                _album.DebugClearFilters();
                _album.DebugSearch("");
                if (_album.DebugGrid) _album.DebugToggleGrid();
                _album.DebugSort(AlbumSort.Name, false);
                _album.DebugEveryCopy(false);
                _album.DebugSelectIndex(0);
                yield return Frames(3);
                yield return k.Engage(); // (the d-pad's Up: on the first row the Album's cursor stays)
                yield return Frames(3);
            }
            // A row of the Album menu by pad: Start, the cursor to it, A. Whether it was found.
            bool menuFound = false;
            IEnumerator MenuPick(string title)
            {
                menuFound = false;
                yield return Press(GamepadButton.Start);
                yield return k.Until(() => Picker.AnyOpen && Picker.DebugSpecId == "album.menu", 15);
                for (int i = 0; i < 30 && Picker.AnyOpen && !Picker.DebugCursor.StartsWith(title); i++) yield return Press(GamepadButton.DpadDown);
                for (int i = 0; i < 30 && Picker.AnyOpen && !Picker.DebugCursor.StartsWith(title); i++) yield return Press(GamepadButton.DpadUp);
                menuFound = Picker.DebugCursor.StartsWith(title);
                yield return Press(GamepadButton.South);
                yield return k.Until(() => !Picker.AnyOpen || PadKeyboard.IsOpen, 15);
                yield return Frames(3);
            }
            // Text on the on-screen keyboard by the d-pad (it starts on "a"), each letter with A.
            IEnumerator Type(string text)
            {
                foreach (var ch in text)
                {
                    for (int guard = 0; guard < 30 && PadKeyboard.IsOpen; guard++)
                    {
                        string cur = PadFocus.CurrentKey;
                        if (cur == "k:" + ch || !cur.StartsWith("k:")) break;
                        var (r, col) = PadKeyboard.CellOf(cur.Substring(2));
                        var (tr, tc) = PadKeyboard.CellOf(ch.ToString());
                        if (r == -1) { yield return Press(GamepadButton.DpadDown); continue; }
                        if (col < tc) yield return Press(GamepadButton.DpadRight);
                        else if (col > tc) yield return Press(GamepadButton.DpadLeft);
                        else if (r < tr) yield return Press(GamepadButton.DpadDown);
                        else yield return Press(GamepadButton.DpadUp);
                    }
                    if (PadKeyboard.IsOpen) yield return Press(GamepadButton.South);
                }
            }
            // Find in packs in the campaign's editor, opened by pad from the left panel's button (the first result selected).
            string findOpener = "";
            IEnumerator OpenFind()
            {
                if (!_editor.IsOpen)
                {
                    OpenCampaignEditor(_campaign.Profile!.Deck);
                    yield return new WaitForSecondsRealtime(0.6f);
                }
                yield return k.Engage();
                yield return FrameOn(_editor.DebugPadView(_editor.DebugPadResultKey(0)));
                var opener = _editor.DebugPadPart("panel").Select(i => i.rt).FirstOrDefault(rt => LabelOf(rt) == "Find in packs");
                yield return FrameOn(opener);
                findOpener = opener != null && PadFocus.Current == opener ? PadFocus.DebugCurrentKey : "";
                yield return Press(GamepadButton.South);
                yield return k.Until(() => _editor.DebugFindPacksOpen, 15);
                yield return Frames(4);
                yield return k.Until(() => PadFocus.Current != null && _editor.DebugFindRoot != null && PadFocus.Current.IsChildOf(_editor.DebugFindRoot), 30);
            }

            PadSettings.Style = PadStyle.Highlight;
            yield return PadEnsureCampaign();
            var profile = _campaign.Profile!;
            try
            {
                yield return Clean();

                // ---- A1. The Album resolves album, Own; the hint line has its words and the Start menu's, not "Pointer used here" ----
                {
                    yield return OpenAlbumCards();
                    string id = Id(), legend = ControllerSupport.DebugLegend;
                    var kind = Kind();
                    int entries = legend.Split(new[] { " · " }, StringSplitOptions.None).Length;
                    report($"A1. the Album: \"{id}\" ({kind}); hints \"{Short(legend)}\" ({entries} entries)",
                        id == "album" && kind == PadKind.Own && !legend.StartsWith("Pointer used here") && legend.Contains("menu") && legend.Contains("turn") && entries <= 7);
                }

                // ---- A2. Start opens ALBUM MENU with the rows for the cursor's place (the Cards tab's pages); B closes it; nothing changed
                {
                    yield return OpenAlbumCards();
                    int cur0 = _album.DebugCursor;
                    var tab0 = _album.DebugTab;
                    var view0 = _album.DebugView;
                    yield return Press(GamepadButton.Start);
                    yield return k.Until(() => Picker.AnyOpen && Picker.DebugSpecId == "album.menu", 15);
                    bool opened = Picker.AnyOpen && Picker.DebugSpecId == "album.menu";
                    string title = Picker.DebugTitle, at = Picker.DebugCursor, id = Id();
                    var rows = Picker.DebugRows();
                    bool hasRows = new[] { "Search…", "Theme…", "Set…", "Sort", "Reverse order", "Filters", "Every copy", "Pages or grid", "First page", "Last page", "Find in packs", "Wishlist" }
                        .All(t => rows.Any(r => r.StartsWith(t)));
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !Picker.AnyOpen, 15);
                    yield return Frames(3);
                    bool same = _album.IsOpen && _album.DebugCursor == cur0 && _album.DebugTab == tab0 && _album.DebugView.Equals(view0) && Id() == "album";
                    // The rows by place: enabled and greyed with their reasons (the pages, the docked panel, the shelf).
                    string Row(List<(string id, string title, bool enabled, string why)> list, string rid) =>
                        list.FirstOrDefault(x => x.id == rid) is var row && row.id != null ? (row.enabled ? "on" : "off: " + row.why) : "absent";
                    var onPages = _album.DebugPadMenuRows();
                    string pagesSearch = Row(onPages, "search"), pagesStand = Row(onPages, "stand"), pagesTheme = Row(onPages, "theme");
                    yield return Press(GamepadButton.South); // (A: look closer, the docked panel)
                    yield return Frames(3);
                    var onPanel = _album.DebugPadMenuRows();
                    string panelSearch = Row(onPanel, "search"), panelTheme = Row(onPanel, "theme"), panelSet = Row(onPanel, "set");
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    _album.DebugShelf(false);
                    yield return Frames(3);
                    var onShelf = _album.DebugPadMenuRows();
                    string shelfSort = Row(onShelf, "sort"), shelfTheme = Row(onShelf, "theme"), shelfToggle = Row(onShelf, "incomplete");
                    bool byPlace = pagesSearch == "on" && pagesTheme == "on" && pagesStand == "off: Only a slab goes on a stand."
                                   && panelSearch == "on" && panelTheme == "off: Back to the pages first." && panelSet == "off: Back to the pages first."
                                   && shelfSort == "on" && shelfToggle == "on" && shelfTheme == "absent";
                    report($"A2. Start over the Album: the menu opened ({opened}, \"{title}\", screen \"{id}\", the cursor on \"{at}\"), {rows.Count(r => !r.StartsWith("# "))} rows ({string.Join(" | ", rows.Where(r => !r.StartsWith("# ")).Select(r => r.Split(new[] { " · " }, StringSplitOptions.None)[0]))}), the Cards tab's all there ({hasRows}); B closed it ({!Picker.AnyOpen}), nothing changed ({same}); by place: pages search {pagesSearch}, theme {pagesTheme}, stand {pagesStand}; the panel search {panelSearch}, theme {panelTheme}, set {panelSet}; the shelf sort {shelfSort}, incomplete {shelfToggle}, theme {shelfTheme}",
                        opened && title == "ALBUM MENU" && id == "picker" && at == "Search…" && hasRows && !Picker.AnyOpen && same && byPlace);
                }

                // ---- A3. Search… from the menu: the keyboard on the search box, "dr" and Done filter the pages; the Album stood down -----
                {
                    yield return OpenAlbumCards();
                    yield return MenuPick("Search…");
                    bool picked = menuFound;
                    bool keyboard = PadKeyboard.IsOpen && Id() == "keyboard";
                    string kbLegend = PadKeyboard.Current != null ? PadKeyboard.Current.PadLegend ?? "" : "";
                    int acted0 = _album.DebugKeysActed, cur0 = _album.DebugCursor;
                    yield return Type("dr");
                    yield return Frames(3);
                    bool legendKept = kbLegend.Length > 0 && ControllerSupport.DebugLegend == kbLegend;
                    int acted = _album.DebugKeysActed - acted0;
                    yield return Press(GamepadButton.Start); // Done
                    yield return Frames(8);
                    string text = _album.DebugSearchText, summary = _album.DebugSummary, idAfter = Id();
                    report($"A3. Search… from the menu (found {picked}): the keyboard opened on the search box ({keyboard}); while typing the hint line stayed the keyboard's ({legendKept}) and the Album's keys acted {acted} time(s) (its cursor {cur0} -> {_album.DebugCursor}); Done set \"{text}\", the summary \"{Short(summary)}\", back on \"{idAfter}\"",
                        picked && keyboard && legendKept && acted == 0 && text == "dr" && summary.Contains("\"dr\"") && !PadKeyboard.IsOpen && idAfter == "album");
                }

                // ---- A4. Theme… and Set… from the menu: the filters open, the keyboard on the theme box, then the set box ---------------
                {
                    yield return OpenAlbumCards();
                    yield return MenuPick("Theme…");
                    bool themePicked = menuFound, themeKb = PadKeyboard.IsOpen, themeFilters = _album.DebugMenuOpen;
                    yield return Type("d");
                    string themeText = _album.DebugArchetypeBoxText;
                    yield return Press(GamepadButton.East); // (the keyboard's cancel)
                    yield return Frames(4);
                    yield return MenuPick("Set…");
                    bool setPicked = menuFound, setKb = PadKeyboard.IsOpen, setFilters = _album.DebugMenuOpen;
                    yield return Type("d");
                    string setText = _album.DebugSetBoxText;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool stale = _album.DebugPadFieldWaiting; // (cancelled: no field waits for a Done)
                    yield return Press(GamepadButton.East); // (the Album's B: the filters close)
                    yield return Frames(4);
                    report($"A4. Theme… (found {themePicked}): the filters open ({themeFilters}), the keyboard up ({themeKb}), \"d\" in the theme box (\"{themeText}\"); Set… (found {setPicked}): filters ({setFilters}), keyboard ({setKb}), the set box \"{setText}\"; B closed the keyboard (a field still waiting for its Done {stale}) then the filters ({!_album.DebugMenuOpen}, the Album open {_album.IsOpen})",
                        themePicked && themeFilters && themeKb && themeText == "d" && setPicked && setFilters && setKb && setText == "d" && !stale && !PadKeyboard.IsOpen && !_album.DebugMenuOpen && _album.IsOpen);
                }

                // ---- A5. The left stick moves the Album's cursor one pocket; held, it repeats ----------------------------------------
                {
                    yield return OpenAlbumCards();
                    int c0 = _album.DebugCursor, n = _album.DebugPockets.Count;
                    k.State(new GamepadState { leftStick = new Vector2(1f, 0f) });
                    yield return Frames(6);
                    k.State(new GamepadState());
                    yield return Frames(4);
                    int c1 = _album.DebugCursor;
                    k.State(new GamepadState { leftStick = new Vector2(1f, 0f) });
                    yield return new WaitForSecondsRealtime(1.0f);
                    k.State(new GamepadState());
                    yield return Frames(4);
                    int c2 = _album.DebugCursor;
                    report($"A5. the left stick on the Album ({n} pockets): tapped right, the cursor {c0} -> {c1}; held 1 s, -> {c2}",
                        n > 10 && c1 == c0 + 1 && c2 >= c1 + 3);
                }

                // ---- A6. Put on front page from the menu starts place mode; B cancels it ---------------------------------------------
                {
                    yield return OpenAlbumCards();
                    int owned = _album.DebugPockets.FindIndex(p => p.kind == "Card" && p.copy != 0);
                    if (owned >= 0) _album.DebugSelectIndex(owned);
                    yield return Frames(2);
                    yield return MenuPick("Put on front page");
                    bool picked = menuFound, placing = _album.DebugPlacing;
                    var tabPlacing = _album.DebugTab;
                    var placeRows = _album.DebugPadMenuRows();
                    bool placeMenu = placeRows.Count == 2 && placeRows.All(r => r.enabled) && placeRows[0].id == "first" && placeRows[1].id == "last";
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool cancelled = !_album.DebugPlacing && _album.IsOpen;
                    report($"A6. Put on front page from the menu (an owned pocket {owned}, found {picked}): place mode ({placing}, on the {tabPlacing} tab; the menu's rows there {string.Join(", ", placeRows.Select(r => r.id + (r.enabled ? "" : " off")))}); B cancelled it ({cancelled})",
                        owned >= 0 && picked && placing && placeMenu && cancelled);
                }

                // ---- A7. First page and Last page from the menu ----------------------------------------------------------------------
                {
                    yield return OpenAlbumCards();
                    int n = _album.DebugPockets.Count;
                    yield return MenuPick("Last page");
                    bool lastPicked = menuFound;
                    int atLast = _album.DebugCursor;
                    yield return MenuPick("First page");
                    bool firstPicked = menuFound;
                    int atFirst = _album.DebugCursor;
                    report($"A7. Last page then First page from the menu (found {lastPicked}, {firstPicked}): the cursor at {atLast} of {n}, then {atFirst}",
                        lastPicked && firstPicked && n > 9 && atLast == n - 1 && atFirst == 0);
                }

                // ---- A8. The Album opened from the deck editor resolves album (the source is asked before the editor); B gets back ------
                {
                    yield return Clean();
                    OpenCampaignEditor(profile.Deck);
                    yield return new WaitForSecondsRealtime(0.6f);
                    uint code = profile.Collection.All.Select(c => c.Code).FirstOrDefault();
                    _albumFromEditor = true;
                    _album.OpenFromEditor(code);
                    yield return new WaitForSecondsRealtime(0.6f);
                    _album.DebugFinishMoments();
                    yield return Frames(3);
                    yield return Press(GamepadButton.DpadUp); // (the hint line is shown afresh on a frame the pad is used)
                    yield return Frames(2);
                    string id = Id(), legend = ControllerSupport.DebugLegend;
                    var kind = Kind();
                    bool over = _album.IsOpen && _editor.IsOpen;
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !_album.IsOpen, 30);
                    yield return Frames(4);
                    string idBack = Id();
                    report($"A8. the Album over the deck editor (both open {over}): \"{id}\" ({kind}), hints \"{Short(legend)}\"; B closed it ({!_album.IsOpen}), \"{idBack}\" again",
                        over && id == "album" && kind == PadKind.Own && !legend.StartsWith("Pointer used here") && legend.Contains("menu") && !_album.IsOpen && _editor.IsOpen && idBack == "editor");
                }

                // ---- A9. Find in packs in the editor: editor.find, Frame, the frame on its start (Buy); each d-pad Down moves only the
                //      frame, down the Buys of the packs on sale, then to Close; B closes it and the frame is back on the editor's opener ----
                {
                    yield return Clean();
                    profile.Tokens = Math.Max(profile.Tokens, 1);
                    DebugAddDp(profile, 20000);
                    yield return OpenFind();
                    string opener = findOpener, id = Id(), legend = ControllerSupport.DebugLegend;
                    var kind = Kind();
                    var start = _editor.DebugFindStart;
                    var on = PadFocus.Current;
                    string onLabel = LabelOf(on), onWhere = Where(on), startWhere = Where(start), startLabel = LabelOf(start);
                    bool onStart = on != null && on == start, rowMark = _editor.DebugFindMarkShown;
                    int cursor0 = _editor.DebugFindCursor;
                    // The panel's cursor goes with the frame onto a Buy (pointing at a row moves it), so there one press and two look
                    // alike. The press onto Close tells them apart: the cursor stays on the last Buy's row, and Find's own list would
                    // have gone on to the greyed row under it (there must be one).
                    // (`a:doublemove`: Core's ArrowNav stand-down off for these presses, so Find's own list would move as well.)
                    var offers = _editor.DebugFindPacksOffers;
                    int buys = offers.Count(o => o.State == OfferState.OnSale), greyed = offers.Count - buys;
                    var steps = new List<string>();
                    bool stepsOk = buys > 0 && cursor0 == 0;
                    if (mutant == "a:doublemove") PadFocus.DebugPadMutant = "x:arrowpad";
                    for (int i = 1; i <= buys; i++)
                    {
                        yield return k.Move(GamepadButton.DpadDown);
                        var moved = PadFocus.Current;
                        int cursor = _editor.DebugFindCursor, rowOf = _editor.DebugFindRowOf(moved);
                        string label = LabelOf(moved);
                        steps.Add($"\"{label}\" (row {rowOf}, the panel's cursor {cursor})");
                        stepsOk &= i < buys ? label == "Buy" && rowOf == i && cursor == i : label == "Close" && rowOf < 0 && cursor == buys - 1;
                    }
                    if (mutant == "a:doublemove") PadFocus.DebugPadMutant = "";
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !_editor.DebugFindPacksOpen, 15);
                    yield return Frames(4);
                    yield return k.Until(() => PadFocus.Current != null, 15);
                    string idBack = Id(), keyBack = PadFocus.DebugCurrentKey;
                    report($"A9. Find in packs (opener \"{opener}\"): \"{id}\" ({kind}), the frame on \"{onLabel}\" ({onWhere}; its start \"{startLabel}\" {startWhere}: {onStart}, the panel's cursor {cursor0}; its own row frame drawn too {rowMark}), hints \"{Short(legend)}\"; {buys} on sale and {greyed} greyed, Down moved the frame to {string.Join(", then ", steps)}; B closed it ({!_editor.DebugFindPacksOpen}), \"{idBack}\", the frame on \"{keyBack}\"",
                        opener.Length > 0 && id == "editor.find" && kind == PadKind.Frame && onStart && !rowMark
                        && legend.Contains("close") && stepsOk && greyed > 0
                        && !_editor.DebugFindPacksOpen && idBack == "editor" && keyBack == opener);
                }

                // ---- A10. The Card Trader's question over Find in packs: the frame on its buttons; B cancels it; B again closes Find ---
                {
                    yield return Clean();
                    profile.Tokens = Math.Max(profile.Tokens, 1);
                    yield return OpenFind();
                    bool findUp = _editor.DebugFindPacksOpen;
                    _editor.DebugFindTraderClick();
                    yield return k.Until(() => _editor.DebugTradeAsking, 15);
                    yield return Frames(4);
                    yield return k.Until(() => KeyConfirm.IsUnder(PadFocus.Current), 30);
                    bool asking = _editor.DebugTradeAsking;
                    string id = Id(), on = LabelOf(PadFocus.Current);
                    var kind = Kind();
                    bool onQuestion = KeyConfirm.IsUnder(PadFocus.Current);
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool cancelled = !_editor.DebugTradeAsking && _editor.DebugFindPacksOpen;
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !_editor.DebugFindPacksOpen, 15);
                    yield return Frames(3);
                    report($"A10. the Trader's question in Find in packs (Find up {findUp}, asking {asking}): \"{id}\" ({kind}), the frame on \"{on}\" (on the question {onQuestion}); B cancelled it ({cancelled}); B again closed Find ({!_editor.DebugFindPacksOpen}), \"{Id()}\"",
                        findUp && asking && id == "editor.find" && kind == PadKind.Frame && onQuestion && cancelled && !_editor.DebugFindPacksOpen && Id() == "editor");
                }

                // ---- A12. One highlight (JAK-109): the Album's own marks hidden under its menu and under the keyboard over its filters ---
                {
                    yield return OpenAlbumCards();
                    yield return k.Move(GamepadButton.DpadRight);
                    yield return k.Move(GamepadButton.DpadLeft);
                    yield return Frames(2);
                    int before = _album.DebugMarksShown;
                    yield return Press(GamepadButton.Start);
                    yield return k.Until(() => Picker.AnyOpen && Picker.DebugSpecId == "album.menu", 15);
                    yield return Frames(3);
                    bool menu = Picker.AnyOpen;
                    int underMenu = _album.DebugMarksShown;
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !Picker.AnyOpen, 15);
                    yield return Frames(4);
                    int after = _album.DebugMarksShown;
                    yield return MenuPick("Set…");
                    yield return Frames(3);
                    bool kb = PadKeyboard.IsOpen, filters = _album.DebugMenuOpen, frame = PadFocus.DebugFrameRect != null;
                    int underKb = _album.DebugMarksShown;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    int back = _album.DebugMarksShown;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    // The cover drawer: its own frame only (not the book's cursor as well).
                    _album.DebugSwitchTab(AlbumScreen.Tab.Front);
                    yield return Frames(3);
                    yield return k.Move(GamepadButton.DpadRight);
                    _album.DebugOpenDrawer();
                    yield return Frames(3);
                    yield return k.Move(GamepadButton.DpadRight);
                    yield return Frames(2);
                    bool drawerOpen = _album.DebugDrawerOpen;
                    int underDrawer = _album.DebugMarksShown;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    report($"A12. one highlight: the Album's own {before} before; under its menu (up {menu}) {underMenu}; after {after}; the keyboard over its filters (up {kb}, filters {filters}): the Album's {underKb}, the keyboard's frame drawn {frame}; the keyboard closed, the filters' own only: {back}; the cover drawer (open {drawerOpen}): {underDrawer}",
                        before >= 1 && menu && underMenu == 0 && after >= 1 && kb && filters && underKb == 0 && frame && back == 1 && drawerOpen && underDrawer == 1);
                }

                // ---- A13. One highlight over a Picker (JAK-109, the Picker half): X opens the keyboard on the Album menu's search; the
                //      Picker's own cursor mark hides under it and comes back when it closes ---------------------------------------
                {
                    yield return OpenAlbumCards();
                    yield return Press(GamepadButton.Start);
                    yield return k.Until(() => Picker.AnyOpen && Picker.DebugSpecId == "album.menu", 15);
                    yield return Frames(3);
                    bool search = Picker.DebugSearchShown, markBefore = Picker.DebugMarkShown;
                    yield return Press(GamepadButton.West);
                    yield return k.Until(() => PadKeyboard.IsOpen, 15);
                    yield return Frames(3);
                    bool kb = PadKeyboard.IsOpen, markUnder = Picker.DebugMarkShown, frame = PadFocus.DebugFrameRect != null;
                    yield return Press(GamepadButton.East); // (the keyboard's cancel)
                    yield return Frames(4);
                    bool still = Picker.AnyOpen && !PadKeyboard.IsOpen, markAfter = Picker.DebugMarkShown;
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !Picker.AnyOpen, 15);
                    yield return Frames(3);
                    report($"A13. one highlight over a Picker: the menu's search row shown ({search}), its cursor mark drawn ({markBefore}); X opened the keyboard ({kb}): the Picker's mark drawn {markUnder}, the keyboard's frame drawn {frame}; B closed the keyboard (the menu still up {still}), the mark back ({markAfter})",
                        search && markBefore && kb && !markUnder && frame && still && markAfter);
                }

                // ---- A14. The set box's suggestions by the d-pad: Done with several leaves the filters' cursor on the first, Down moves
                //      among them, A adds that set's filter -------------------------------------------------------------------------
                {
                    yield return OpenAlbumCards();
                    int sets0 = _album.DebugSetFilterCount;
                    yield return MenuPick("Set…");
                    bool kb = PadKeyboard.IsOpen;
                    yield return Type("e");
                    yield return Press(GamepadButton.Start); // Done
                    yield return Frames(6);
                    bool onFirst = _album.DebugCursorOnSetSuggestion;
                    int c0 = _album.DebugMenuCursor;
                    yield return k.Move(GamepadButton.DpadDown);
                    yield return Frames(2);
                    bool onNext = _album.DebugCursorOnSetSuggestion;
                    int c1 = _album.DebugMenuCursor;
                    yield return Press(GamepadButton.South);
                    yield return Frames(6);
                    int sets1 = _album.DebugSetFilterCount;
                    bool filters = _album.DebugMenuOpen;
                    if (filters) { yield return Press(GamepadButton.East); yield return Frames(4); }
                    report($"A14. the set box's suggestions by pad: the keyboard up ({kb}), \"e\" and Done: the filters' cursor on the first suggestion ({onFirst}, stop {c0}); Down: stop {c1} (a suggestion {onNext}); A: set filters {sets0} -> {sets1} (the filters still open {filters})",
                        kb && onFirst && onNext && c1 != c0 && sets1 == sets0 + 1);
                }

                // ---- A15. Keyboard only in the Highlight style (the check's test keyboard): F opens the filters with no field stops; T
                //      gives the theme box the physical keyboard (no on-screen one); typing and Enter pick the theme once, as before C4c ----
                {
                    yield return OpenAlbumCards();
                    var (one, _) = _album.DebugThemeWords();
                    int picks0 = _album.DebugArchetypePicks;
                    yield return KeyPress(Key.F); // (a key: the pad stops driving)
                    yield return Frames(3);
                    bool driving = PadFocus.Driving, filters = _album.DebugMenuOpen;
                    int fieldStops = _album.DebugFieldStops;
                    yield return KeyPress(Key.DownArrow);
                    yield return KeyPress(Key.DownArrow);
                    yield return KeyPress(Key.T);
                    yield return Frames(3);
                    bool onScreen = PadKeyboard.IsOpen, typingIn = _album.DebugTypingInArchetype;
                    _album.DebugSetArchetypeText(one); // (as typed)
                    yield return Frames(2);
                    // Enter: down this frame; the box's end of edit as a real Enter gives it (the field's own key events are IMGUI's).
                    InputSystem.QueueStateEvent(k.Keys, new KeyboardState(Key.Enter));
                    yield return k.Frames(4);
                    InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                    yield return Frames(3);
                    // The field took the Enter itself, or (its key events are IMGUI's, which the test keyboard may not make) its end of
                    // edit as a real Enter gives it, on a frame Enter is down.
                    bool fieldOwn = _album.DebugArchetypePicks != picks0;
                    if (!fieldOwn)
                    {
                        InputSystem.QueueStateEvent(k.Keys, new KeyboardState(Key.Enter));
                        yield return k.Frames(1);
                        _album.DebugEndEditArchetype();
                        InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                    }
                    yield return Frames(4);
                    int picks = _album.DebugArchetypePicks - picks0;
                    bool picked = _album.DebugArchetypeOn != null, everOnScreen = onScreen || PadKeyboard.IsOpen;
                    if (PadKeyboard.Current is PadKeyboard stray) stray.Cancel();
                    report($"A15. keyboard only, Highlight style (one theme \"{one}\"): F opened the filters ({filters}; the pad driving {driving}) with {fieldStops} field stop(s); T gave the theme box the physical keyboard ({typingIn}), the on-screen one opened {everOnScreen}; typed and Enter ({(fieldOwn ? "the field's own Enter" : "its end of edit, as Enter gives it")}): {picks} pick(s), the theme on {picked}",
                        one.Length > 0 && filters && !driving && fieldStops == 0 && typingIn && !everOnScreen && picks == 1 && picked);
                }

                // ---- A16. Theme… by pad: Done with one match picks it; with several (Done by a physical Enter) the cursor goes to the first
                //      suggestion and nothing is picked twice; A picks it; a style switch (L3) with the keyboard up picks nothing ----------
                {
                    yield return OpenAlbumCards();
                    var (one, several) = _album.DebugThemeWords();
                    int picks0 = _album.DebugArchetypePicks;
                    // One match: Done (Start).
                    yield return MenuPick("Theme…");
                    bool kb1 = PadKeyboard.IsOpen;
                    _album.DebugSetArchetypeText(one);
                    yield return Frames(2);
                    yield return Press(GamepadButton.Start);
                    yield return Frames(4);
                    int picksOne = _album.DebugArchetypePicks - picks0;
                    bool onePicked = _album.DebugArchetypeOn != null;
                    // Several: Done by a physical Enter (the box's end of edit then sees Enter held).
                    _album.DebugArchetype(null);
                    yield return Frames(2);
                    yield return k.Engage();
                    yield return MenuPick("Theme…");
                    bool kb2 = PadKeyboard.IsOpen;
                    _album.DebugSetArchetypeText(several);
                    yield return Frames(2);
                    int picks1 = _album.DebugArchetypePicks;
                    InputSystem.QueueStateEvent(k.Keys, new KeyboardState(Key.Enter));
                    yield return k.Frames(1);
                    if (PadKeyboard.Current is PadKeyboard open) open.Done(); // (if the keyboard has not read this Enter itself)
                    InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                    yield return Frames(4);
                    int picksSeveral = _album.DebugArchetypePicks - picks1;
                    bool onSuggestion = _album.DebugCursorOnThemeSuggestion, nonePicked = _album.DebugArchetypeOn == null;
                    yield return Press(GamepadButton.South); // (A on the first suggestion; no d-pad first, it would move the cursor)
                    yield return Frames(4);
                    bool aPicked = _album.DebugArchetypeOn != null && _album.DebugArchetypePicks - picks1 == 1;
                    // L3 with the keyboard up: the style switches, the keyboard closes as Done; nothing is picked.
                    _album.DebugArchetype(null);
                    yield return Frames(2);
                    yield return k.Engage();
                    yield return MenuPick("Theme…");
                    bool kb3 = PadKeyboard.IsOpen;
                    _album.DebugSetArchetypeText(one);
                    yield return Frames(2);
                    int picks2 = _album.DebugArchetypePicks;
                    PadSettings.Style = PadStyle.Cursor;
                    yield return Frames(4);
                    bool closed = !PadKeyboard.IsOpen, styleNone = _album.DebugArchetypePicks == picks2 && _album.DebugArchetypeOn == null;
                    PadSettings.Style = PadStyle.Highlight;
                    yield return Frames(3);
                    report($"A16. Theme… by pad (one \"{one}\", several \"{several}\"): one match, Done: {picksOne} pick(s) (the theme on {onePicked}, keyboard {kb1}); several, Done by Enter: {picksSeveral} pick(s), the cursor on the first suggestion ({onSuggestion}, none picked {nonePicked}, keyboard {kb2}); A on it picked once ({aPicked}); L3 with the keyboard up (keyboard {kb3}, closed {closed}): nothing picked ({styleNone})",
                        one.Length > 0 && several.Length > 0 && kb1 && picksOne == 1 && onePicked && kb2 && picksSeveral == 0 && onSuggestion && nonePicked && aPicked && kb3 && closed && styleNone);
                }

                // ---- A11. Shots of A1, A2, A3 and A9 at 1280x800 and 1920x1080, the frame on its item where there is one -----------------
                {
                    var notes = new List<string>();
                    bool allOk = true;
                    foreach (var (w, h) in new[] { (1280, 800), (1920, 1080) })
                    {
                        if (Screen.width != w || Screen.height != h) { Screen.SetResolution(w, h, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(1.2f); }
                        yield return OpenAlbumCards();
                        bool album = Id() == "album";
                        yield return k.Shot("album");
                        yield return Press(GamepadButton.Start);
                        yield return k.Until(() => Picker.AnyOpen && Picker.DebugSpecId == "album.menu", 15);
                        yield return Frames(3);
                        bool menu = Picker.AnyOpen;
                        yield return k.Shot("menu");
                        yield return Press(GamepadButton.East);
                        yield return k.Until(() => !Picker.AnyOpen, 15);
                        yield return Frames(3);
                        yield return MenuPick("Search…");
                        yield return Frames(3);
                        bool kb = PadKeyboard.IsOpen, kbHolds = FrameHolds();
                        yield return k.Shot("keyboard");
                        yield return Press(GamepadButton.East);
                        yield return Frames(4);
                        yield return Clean();
                        yield return OpenFind();
                        yield return Frames(4);
                        bool find = Id() == "editor.find", findHolds = FrameHolds();
                        yield return k.Shot("find");
                        yield return Clean();
                        notes.Add($"{Screen.width}x{Screen.height}: album {album}, menu {menu}, keyboard {kb} (framed {kbHolds}), find {find} (framed {findHolds})");
                        allOk &= Screen.width == w && Screen.height == h && album && menu && kb && kbHolds && find && findHolds;
                    }
                    k.RestoreWindow();
                    yield return new WaitForSecondsRealtime(1.2f);
                    report($"A11. shots (pad-album-album, -menu, -keyboard, -find): {string.Join("; ", notes)}", allOk);
                }
            }
            finally
            {
                AlbumScreen.DebugPadMutant = "";
                Picker.DebugKeepMark = false;
                AlbumScreen.DebugSkipCoverMoment = skipCoverWas;
                _albumFromEditor = false;
            }
            yield return Clean();
        }
    }
}
#endif
