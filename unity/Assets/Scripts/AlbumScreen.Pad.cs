using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Album in the controller's Highlight style (C4c Part 3, JAK-77; docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.10.4):
    /// an <see cref="PadKind.Own"/> screen that names itself (<see cref="IPadSource"/>) while open and in front, over the
    /// campaign, the shop or the deck editor. It keeps its own highlight and pad model (AlbumScreen.Keys: the d-pad and A
    /// through ArrowNav, LB/RB, LT/RT, X, Y, View); new here: the left stick moves its cursor, B is always the Album's (it never
    /// reaches the duel's prompt), and Start opens the ALBUM MENU (a Picker) whose rows run the letter keys' own paths, so a
    /// pad-only player reaches search, theme, set, sort, Home/End, front page, stand, hero, move, take off, plate, Find in
    /// packs, Related and the wishlist. While a Picker or the on-screen keyboard is over it the Album stands down: it reads no
    /// key, writes no hint line and draws none of its own highlights (one highlight on screen: JAK-109's Album half).
    /// </summary>
    public sealed partial class AlbumScreen : IPadSource
    {
        /// <summary>
        /// For -padcheck's Album rows only (`-padmutant a:&lt;name&gt;`, DuelController.PadCheck.Album): one Part 3 behaviour switched
        /// off ("" none): a:source, a:menu, a:standdown, a:stick, a:find (DeckEditor's Find in packs), a:twomarks, a:suggest. Never set in play.
        /// </summary>
        internal static string DebugPadMutant = "";
        private static bool PadMutant(string name) => DebugPadMutant.Length > 0 && DebugPadMutant == name;

        private const string PadId = "album";

        /// <summary>The Album while it is open and its root is in front (the resolver asks it before the deck editor). No allocation.</summary>
        public PadScreen? PadScreenNow()
        {
            if (PadMutant("a:source") || _root == null || !_root.gameObject.activeInHierarchy) return null;
#if ENABLE_INPUT_SYSTEM
            return PadFocus.InFront(_root) ? new PadScreen(PadId, PadKind.Own, _root) : (PadScreen?)null;
#else
            return null;
#endif
        }

        /// <summary>The stick's last move (ArrowNav's directions: y -1 up) and the frame it came on.</summary>
        private Vector2Int _stickMove;
        private int _stickFrame = -10;
        /// <summary>The field the on-screen keyboard was opened on from the Album (its Done then acts as Enter would).</summary>
        private InputField? _padField;
        /// <summary>The Album's own highlights hidden while something is over it (JAK-109), to show again after.</summary>
        private readonly List<RectTransform> _hiddenMarks = new List<RectTransform>();

        /// <summary>For checks: how many times the Album's keys acted (a key or a held key's repeat).</summary>
        internal int DebugKeysActed { get; private set; }

        private void PadInit()
        {
#if ENABLE_INPUT_SYSTEM
            PadFocus.AddSource(this);
            _padModel = new AlbumPad(this);
            PadFocus.Register(_padModel);
#endif
        }

        private void OnDestroy()
        {
#if ENABLE_INPUT_SYSTEM
            PadFocus.RemoveSource(this);
            if (_padModel != null) PadFocus.Unregister(_padModel);
#endif
        }

        /// <summary>
        /// A Picker (the Album menu) or the on-screen keyboard is over the Album: it reads no key and writes no hint line (the
        /// cover's own words stay), and the frame after it closes is skipped too (its closing press is its own).
        /// </summary>
        private bool PadStandsDown()
        {
            if (!Picker.AnyOpen || PadMutant("a:standdown")) return false;
            _wasFront = false;
            return true;
        }

        /// <summary>The stick's move this frame (handed in by PadFocus before the Album's Update) when no arrow or d-pad press came.</summary>
        private ArrowNav.Keys StickArrows(ArrowNav.Keys arrows)
        {
            if (arrows.Move != Vector2Int.zero || _stickFrame != Time.frameCount || _stickMove == Vector2Int.zero) return arrows;
            arrows.Move = _stickMove;
            _stickMove = Vector2Int.zero;
            InputMode.KeysUsed(); // (the Album's highlight shows, as for an arrow)
            return arrows;
        }

        /// <summary>Each of the Album's keys that acted (for checks).</summary>
        private void CountKeys() => DebugKeysActed++;

        // ---- One highlight (JAK-109): the Album's own marks hidden under a Picker or the keyboard -------------------------------

        /// <summary>
        /// In the Highlight style one highlight shows: under a Picker or the keyboard none of the Album's (the cover draws its
        /// own); under a panel of the Album's own (the sort menu, the filters, Find in packs, the plate menu, the cover's question)
        /// only that panel's, not the book's cursor or the docked panel's row as well. The Cursor style is as before.
        /// </summary>
        private void LateUpdate()
        {
            // The on-screen keyboard cancelled (B, Esc) leaves no field waiting for its Done (a later physical Enter is HEAD's).
            if (_padField != null && !PadKeyboard.IsOpen && !PadMutant("a:stalefield")) _padField = null;
            bool on = IsOpen && PadSettings.Style == PadStyle.Highlight && !PadMutant("a:twomarks");
            bool all = on && Picker.AnyOpen;
            bool under = on && !all && (MenuOpen || FindOpen || _plateMenu != null || _confirm != null || DrawerOpen);
            if (!all && _hiddenMarks.Count > 0)
            {
                foreach (var m in _hiddenMarks)
                    if (m != null) m.localScale = Vector3.one;
                _hiddenMarks.Clear();
            }
            if (!all && !under) return;
            Hide(_cursorFrame);
            Hide(_panelMark);
            Hide(_shelfMark);
            if (!all) return;
            Hide(_menuMark);
            Hide(_drawerMark);
            Hide(_confirmMark);
            Hide(_plateMark);
            Hide(_find.Mark);
        }

        /// <summary>A mark hidden (scaled to nothing, so the Album's own code may still move, show or hide it meanwhile).</summary>
        private void Hide(RectTransform? mark)
        {
            if (mark == null || mark.localScale == Vector3.zero) return;
            mark.localScale = Vector3.zero;
            if (!_hiddenMarks.Contains(mark)) _hiddenMarks.Add(mark);
        }

        /// <summary>For checks: the Album's own highlights drawn now (active, shown, not scaled away), under its root.</summary>
        internal int DebugMarksShown
        {
            get
            {
                if (_root == null || !IsOpen) return 0;
                int n = 0;
                foreach (var f in _root.GetComponentsInChildren<KeyFrame>())
                    if (f.isActiveAndEnabled && f.Shown && f.transform.lossyScale.x > 0.001f) n++;
                return n;
            }
        }

        // ---- The on-screen keyboard on the Album's fields ---------------------------------------------------------------------

        /// <summary>The search box the Album's "/" would take: the Cards tab's, or the shelf's (not on the Spreads shelf).</summary>
        private InputField? PadSearchField()
        {
            var field = _tab == Tab.Cards ? _searchField : OnShelf && !_spreadsShelf ? _shelfSearch : null;
            return field != null && field.gameObject.activeInHierarchy ? field : null;
        }

        /// <summary>
        /// The pad is the input in use: the Highlight style with the pad driving (PadFocus.Driving: a key or the mouse hands the
        /// screen back to them). Only then are the theme and set boxes and their suggestions stops and does a field open the
        /// on-screen keyboard; mouse and keyboard play in the Highlight style is as before C4c.
        /// </summary>
        private static bool PadDriving
        {
            get
            {
                if (PadMutant("a:keysopen")) return PadSettings.Style == PadStyle.Highlight;
#if ENABLE_INPUT_SYSTEM
                return PadSettings.Style == PadStyle.Highlight && PadFocus.Driving;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// A field takes the text: the on-screen keyboard while the pad drives (its Done is the field's submit), else the field
        /// takes the physical keyboard, as "/" and T do.
        /// </summary>
        private void PadOpenField(InputField? field)
        {
            if (field == null || !field.gameObject.activeInHierarchy) return;
            _padField = field;
#if ENABLE_INPUT_SYSTEM
            if (PadDriving && PadKeyboard.OpenField(field)) return;
#endif
            _padField = null;
            EventSystem.current?.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        /// <summary>
        /// The keyboard opened from the Album on <paramref name="field"/> was done with (its submit): true once, and only for a real
        /// Done (Start, Enter). The keyboard also calls Done when the style is switched (L3) or the field went: then nothing is
        /// picked (as a cancel; the typed text stays).
        /// </summary>
        private bool PadFieldDone(InputField field)
        {
            if (_padField == null || _padField != field) return false;
            _padField = null;
            if (!PadMutant("a:stylepick") && (PadSettings.Style != PadStyle.Highlight || field == null || !field.gameObject.activeInHierarchy)) return false;
            _padDoneFrame = Time.frameCount;
            return true;
        }

        /// <summary>The frame a Done picked (the field's end-of-edit that follows it, with a physical Enter held, picks nothing more).</summary>
        private int _padDoneFrame = -10;
        private bool PadDoneNow => _padDoneFrame == Time.frameCount && !PadMutant("a:twopicks");

        /// <summary>In the filters panel while the pad drives, the theme and set boxes are stops: A opens the keyboard on them.</summary>
        private bool PadFieldStops => PadDriving;

        /// <summary>
        /// The theme or set box's suggestion rows as the filters' stops (Highlight style): the old ones under that list go, the new
        /// ones join at the end, the cursor kept on the stop it was on (by its object).
        /// </summary>
        private void PadSuggestStops(RectTransform? list, List<(RectTransform rt, System.Action act)> rows)
        {
            if (list == null || PadMutant("a:suggest")) return;
            RectTransform? at = _menuCursor >= 0 && _menuCursor < _menuStops.Count ? _menuStops[_menuCursor].rt : null;
            // (Old suggestion stops always go; new ones join only while the pad drives: mouse and keyboard play has none, as before.)
            int removed = _menuStops.RemoveAll(s => s.rt == null || s.rt.IsChildOf(list));
            if (PadFieldStops) _menuStops.AddRange(rows);
            if (removed == 0 && !PadFieldStops) return;
            if (at != null)
            {
                int i = _menuStops.FindIndex(s => s.rt == at);
                if (i >= 0) _menuCursor = i;
            }
            if (_menuCursor >= _menuStops.Count) _menuCursor = Mathf.Max(0, _menuStops.Count - 1);
            // The mark goes on the cursor's stop as it is now (its row may have just been redrawn).
            if (_filters != null && _menuStops.Count > 0 && (removed > 0 || rows.Count > 0)) MarkMenu();
        }

        /// <summary>The keyboard's Done with several suggestions: the filters' cursor on the first (the d-pad and A choose).</summary>
        private void PadToSuggestions(RectTransform? list)
        {
            if (list == null) return;
            int i = _menuStops.FindIndex(s => s.rt != null && s.rt != list && s.rt.IsChildOf(list));
            if (i < 0) return;
            _menuCursor = i;
            MarkMenu();
        }

        /// <summary>For checks: the set filters on, and the filters' cursor stop is a suggestion row of the set box.</summary>
        internal int DebugSetFilterCount => _fSets.Count;
        internal bool DebugCursorOnSetSuggestion => _setList != null && _menuCursor >= 0 && _menuCursor < _menuStops.Count
                                                    && _menuStops[_menuCursor].rt != null && _menuStops[_menuCursor].rt.IsChildOf(_setList) && _menuStops[_menuCursor].rt != _setList;
        internal int DebugMenuCursor => _menuCursor;
        internal bool DebugCursorOnThemeSuggestion => _archetypeList != null && _menuCursor >= 0 && _menuCursor < _menuStops.Count
                                                      && _menuStops[_menuCursor].rt != null && _menuStops[_menuCursor].rt.IsChildOf(_archetypeList) && _menuStops[_menuCursor].rt != _archetypeList;
        /// <summary>For checks: the theme box's end of edit, as a physical Enter in it gives (call it on a frame Enter is down).</summary>
        internal void DebugEndEditArchetype()
        {
            if (_archetypeBox == null) return;
            // As Enter does: the field lets go of the keyboard, which sends its end of edit once (a manual Invoke on a field still
            // focused would send a second one when the pick destroys it).
            if (_archetypeBox.isFocused) _archetypeBox.DeactivateInputField();
            else _archetypeBox.onEndEdit.Invoke(_archetypeBox.text);
        }
        /// <summary>For checks: the filters' stops that are text fields, the field waiting for the keyboard's Done, the theme picks.</summary>
        internal int DebugFieldStops => _menuStops.FindAll(s => s.rt != null && s.rt.GetComponent<InputField>() != null).Count;
        internal bool DebugPadFieldWaiting => _padField != null;
        internal int DebugArchetypePicks { get; private set; }
        internal ushort? DebugArchetypeOn => _query.Archetype;
        internal bool DebugTypingInArchetype => _archetypeBox != null && _archetypeBox.isFocused;
        internal void DebugSetArchetypeText(string text) { if (_archetypeBox != null) _archetypeBox.text = text; }
        /// <summary>For checks: a theme word with one suggestion and one with several (from the index), or "" when there is none.</summary>
        internal (string one, string several) DebugThemeWords()
        {
            string one = "", several = "";
            var names = _index?.ThemeChecklists.Select(t => t.Set.Info.Name).Distinct().ToList() ?? new List<string>();
            foreach (var n in names) if (one.Length == 0 && n.Length >= 2 && ArchetypeHitsFor(n).Count == 1) one = n;
            foreach (var n in names)
                for (int i = 0; i + 2 <= n.Length && several.Length == 0; i++)
                {
                    var w = n.Substring(i, 2);
                    if (w.Trim().Length == 2 && ArchetypeHitsFor(w).Count >= 2) several = w;
                }
            return (one, several);
        }

        /// <summary>For checks: the theme and set boxes' text ("" with no box).</summary>
        internal string DebugArchetypeBoxText => _archetypeBox != null ? _archetypeBox.text : "";
        internal string DebugSetBoxText => _setBox != null ? _setBox.text : "";
        internal RectTransform? DebugRoot => _root;

        // ---- The Album menu (Start) -------------------------------------------------------------------------------------------

        private const string MenuFind = "Find", MenuView = "View", MenuGo = "Go to", MenuFront = "Front page", MenuCard = "This card";

        /// <summary>The ALBUM MENU over the Album: the rows for where the cursor is; a row that can't act now is greyed with why.</summary>
        private void OpenPadMenu()
        {
            if (!IsOpen) return;
            FinishTurn();
            FinishMoments();
            var items = PadMenuItems();
            string start = "";
            foreach (var i in items) if (i.Enabled && !i.IsNote) { start = i.Id; break; }
            Picker.Open(_root, new PickerSpec
            {
                Id = "album.menu",
                Title = "ALBUM MENU",
                Items = items,
                PreviewPane = false,
                StartId = start,
                Noun = "actions",
            }, RunPadMenuRow);
        }

        /// <summary>For checks: the menu's rows as built now (id, title, enabled), without opening it.</summary>
        internal List<(string id, string title, bool enabled, string why)> DebugPadMenuRows()
        {
            var list = new List<(string, string, bool, string)>();
            foreach (var i in PadMenuItems()) list.Add((i.Id, i.Title, i.Enabled, i.DisabledWhy));
            return list;
        }

        private List<PickerItem> PadMenuItems()
        {
            var items = new List<PickerItem>();
            string? over = _confirm != null ? "Answer the question first."
                : DrawerOpen ? "Close the cover drawer first."
                : _plateMenu != null ? "Close the plate menu first."
                : FindOpen ? "Close Find in packs first."
                : null;
            void Row(string id, string title, string group, string? why) =>
                items.Add(new PickerItem { Id = id, Title = title, Group = group, Enabled = over == null && why == null, DisabledWhy = over ?? why ?? "" });

            const string PagesFirst = "Back to the pages first.";
            bool panel = _focus == Focus.Panel;
            if (_placing != null)
            {
                Row("first", "First page", MenuGo, null);
                Row("last", "Last page", MenuGo, null);
                return items;
            }
            if (_focus == Focus.Related)
            {
                uint code = RelatedCode;
                bool can = code != 0 && (Collection.Owned(code) < Collection.DeckCopies || Profile.Wishlist.ContainsKey(code));
                Row("wish", "Wishlist", MenuCard, can ? null : "You have enough copies of this card.");
                return items;
            }
            if (OnShelf)
            {
                if (!_spreadsShelf)
                {
                    Row("search", "Search…", MenuFind, PadSearchField() != null ? null : "No search here.");
                    Row("sort", "Sort", MenuView, null);
                    // The shelf's two toggles (buttons with no key): their own actions.
                    Row("incomplete", ShelfIncomplete ? "Incomplete only: on" : "Incomplete only: off", MenuView, null);
                    Row("started", ShelfStarted ? "Started only: on" : "Started only: off", MenuView, null);
                }
                Row("first", "First page", MenuGo, null);
                Row("last", "Last page", MenuGo, null);
                return items;
            }
            if (_tab == Tab.Front)
            {
                Row("first", "First page", MenuGo, panel ? PagesFirst : null);
                Row("last", "Last page", MenuGo, panel ? PagesFirst : null);
                int stop = _fCursor;
                var copy = CopyOfStop(stop);
                bool slot = stop >= StopSlot && stop < StopStand, stand = stop >= StopStand && stop < StopWell, well = stop >= StopWell && stop < StopGus;
                string? none = copy == null ? "No copy here." : null;
                Row("front", "Put on front page", MenuFront, none ?? (well || stand ? null : "Pick a copy in the case or on a stand."));
                Row("stand", "Put on a stand", MenuFront, none ?? (well || (slot && copy!.IsSlab) ? null : slot ? "Only a slab goes on a stand." : "Pick a copy in the case or on the page."));
                Row("hero", "Make hero", MenuFront, none ?? (slot && stop > StopSlot ? null : "Pick a pocket on the front page (not the hero's)."));
                Row("move", "Move", MenuFront, none ?? (slot || stand ? null : "Pick a pocket or a stand."));
                Row("takeoff", "Take off", MenuFront, none ?? (slot || stand ? null : "Pick a pocket or a stand."));
                Row("plate", "Choose plate", MenuFront, none ?? (stand ? null : "Pick a stand."));
                CardRows(Row, front: true);
                return items;
            }
            bool cards = _tab == Tab.Cards;
            if (cards)
            {
                Row("search", "Search…", MenuFind, PadSearchField() != null ? null : "No search here.");
                Row("theme", "Theme…", MenuFind, panel ? PagesFirst : null); // (T acts from the pages only)
                Row("set", "Set…", MenuFind, panel ? PagesFirst : null);
                Row("sort", "Sort", MenuView, panel ? PagesFirst : null);
                Row("reverse", "Reverse order", MenuView, panel ? PagesFirst : null);
                Row("filters", "Filters", MenuView, panel ? PagesFirst : null);
                Row("every", "Every copy", MenuView, panel ? PagesFirst : null);
            }
            // Nothing shows (no match, an empty checklist): the empty page's buttons, as their clicks.
            if (_empty.gameObject.activeInHierarchy)
            {
                if (_emptyButton.gameObject.activeInHierarchy) Row("empty0", _emptyButton.GetComponentInChildren<Text>().text, MenuGo, null);
                if (_emptyButton2.gameObject.activeInHierarchy) Row("empty1", _emptyButton2.GetComponentInChildren<Text>().text, MenuGo, null);
            }
            Row("layout", "Pages or grid", MenuView, panel ? PagesFirst : null);
            Row("first", "First page", MenuGo, panel ? PagesFirst : null);
            Row("last", "Last page", MenuGo, panel ? PagesFirst : null);
            CardRows(Row, front: false);
            return items;
        }

        /// <summary>The card under the cursor's rows (CardKeys' guards): front page and stand off the Front tab, Find, Related, wishlist.</summary>
        private void CardRows(System.Action<string, string, string, string?> row, bool front)
        {
            var p = CursorPocket;
            bool ok = p != null && p.Kind != PocketKind.Divider && p.Kind != PocketKind.Sealed && p.Kind != PocketKind.Note && p.Code != 0 && !RoadUnrevealed(p);
            string? none = ok ? null : "No card here.";
            if (!front)
            {
                bool owned = ok && p!.Kind == PocketKind.Card && p.Copy != null;
                var shown = owned ? (_focus == Focus.Panel ? _shownCopy ?? p!.Copy : p!.Copy) : null;
                row("front", "Put on front page", MenuCard, none ?? (owned ? null : "You have no copy here."));
                row("stand", "Put on a stand", MenuCard, none ?? (!owned ? "You have no copy here." : shown!.IsSlab ? null : "Only a slab goes on a stand."));
            }
            row("find", "Find in packs", MenuCard, none);
            row("related", "Related cards", MenuCard, none ?? (p!.Kind == PocketKind.Card && RelatedOf(p.Code).Count > 0 ? null : "No related cards."));
            row("wish", "Wishlist", MenuCard, none);
        }

        /// <summary>A menu row: the letter key's own path (every guard it has), as that key would act.</summary>
        private void RunPadMenuRow(string id)
        {
            if (!IsOpen) return;
            FinishTurn();
            FinishMoments();
            if (!FinishedByInput) ClearStatus();
            // The rows that open a text field keep the filters open (they type into them); every other row acts on the book.
            if (id != "theme" && id != "set" && MenuOpen) { CloseMenus(); BuildToolbar(); }
            switch (id)
            {
                case "search":
                    if (MenuOpen) { CloseMenus(); BuildToolbar(); }
                    PadOpenField(PadSearchField());
                    break;
                case "theme":
                    // T's panel: the filters with the theme box (not the pad's View panel, which has no box). Not T's own focus on
                    // the box: that would hand it the physical keyboard a frame later, under the on-screen one.
                    if (_filters == null || _viewPanel) OpenFilters(false, false);
                    PadOpenField(_archetypeBox);
                    break;
                case "set":
                    if (_filters == null) OpenFilters();
                    PadOpenField(_setBox);
                    break;
                case "sort": Keys(default, new AlbumKeys { S = true }); break;
                case "reverse": Keys(default, new AlbumKeys { R = true }); break;
                case "filters": Keys(default, new AlbumKeys { F = true }); break;
                case "every": Keys(default, new AlbumKeys { C = true }); break;
                case "layout": Keys(default, new AlbumKeys { G = true }); break;
                case "first": Keys(default, new AlbumKeys { Home = true }); break;
                case "last": Keys(default, new AlbumKeys { End = true }); break;
                case "front": Keys(default, new AlbumKeys { A = true }); break;
                case "stand": Keys(default, new AlbumKeys { D = true }); break;
                case "hero": Keys(default, new AlbumKeys { H = true }); break;
                case "move": Keys(default, new AlbumKeys { M = true }); break;
                case "takeoff": Keys(default, new AlbumKeys { Del = true }); break;
                case "plate": Keys(default, new AlbumKeys { N = true }); break;
                case "find": Keys(default, new AlbumKeys { P = true }); break;
                case "related": Keys(default, new AlbumKeys { L = true }); break;
                case "wish": Keys(default, new AlbumKeys { W = true }); break;
                case "incomplete": ShelfIncomplete = !ShelfIncomplete; _shelfPage = 0; _shelfCursor = 0; Redraw(); break;
                case "started": ShelfStarted = !ShelfStarted; _shelfPage = 0; _shelfCursor = 0; Redraw(); break;
                case "empty0": EmptyAction(0); break;
                case "empty1": EmptyAction(1); break;
            }
            Hints();
        }

#if ENABLE_INPUT_SYSTEM
        private AlbumPad? _padModel;

        /// <summary>The left stick (PadFocus, C4c change 6): one pocket a move, the held repeat from PadFocus; read in Update.</summary>
        private bool PadStick(Vector2Int dir)
        {
            if (Picker.AnyOpen) return true;
            if (PadMutant("a:stick")) return true;
            _stickMove = new Vector2Int(dir.x, -dir.y);
            _stickFrame = Time.frameCount;
            return true;
        }

        /// <summary>
        /// The buttons the Album takes first: B (always: the Album's back, or the question's own cancel, never the duel's prompt
        /// under it) and Start (the Album menu). Everything else goes on as before (DuelController's events, ArrowNav, the letters).
        /// </summary>
        private bool PadButtonPressed(PadAction action)
        {
            if (Picker.AnyOpen) return false;
            switch (action)
            {
                case PadAction.Back:
                    if (KeyConfirm.AnyOpen) return true; // (the Trader's question reads its own B: it cancels)
                    ControllerBack();
                    return true;
                case PadAction.Pause:
                    if (KeyConfirm.AnyOpen) return true;
                    if (!PadMutant("a:menu")) OpenPadMenu();
                    return true;
            }
            return false;
        }

        /// <summary>The Album as PadFocus sees it (an Own screen): the stick, B and Start; its legend is the Album's.</summary>
        private sealed class AlbumPad : IPadScreen
        {
            private readonly AlbumScreen _album;
            public AlbumPad(AlbumScreen album) { _album = album; }
            public RectTransform Owner => _album._root;
            public bool PadMove(Vector2Int dir, bool repeat) => _album.PadStick(dir);
            public bool PadButton(PadAction action) => _album.PadButtonPressed(action);
            public string? PadLegend => _album.PadLegendCached();
        }
#endif
    }
}
