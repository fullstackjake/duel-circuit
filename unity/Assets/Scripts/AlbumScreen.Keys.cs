using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Album's keys and pad (ALBUM-UI 8.2-8.3, 12.9). Letter keys and "/" act only when no text field has the keyboard
    /// and the album is the screen in front; the menus and panels over it take their keys first (Esc order: Find in packs,
    /// the sort menu, the filters, a text field, the Related view, panel focus, an open set, the album). The arrows and
    /// Enter come through <see cref="ArrowNav"/> (the d-pad and A with them); LT/RT and X are read here, LB/RB, B, Y and
    /// View come from DuelController's controller events (<see cref="ControllerPage"/>, <see cref="ControllerBack"/>,
    /// <see cref="ControllerView"/>, <see cref="ControllerLayout"/>).
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private readonly ArrowNav _keys = new ArrowNav();
        private bool _wasFront, _typedLast;

#if ENABLE_INPUT_SYSTEM
        private static bool K(UnityEngine.InputSystem.Key key)
        {
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k[key].wasPressedThisFrame) return true;
            return false;
        }

        /// <summary>Shift held on any keyboard (no allocation: read every frame a key is pressed).</summary>
        private static bool ShiftHeld()
        {
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.shiftKey.isPressed) return true;
            return false;
        }

        /// <summary>Ctrl or Cmd held on any keyboard.</summary>
        private static bool ModHeld()
        {
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && (k.ctrlKey.isPressed || k.leftCommandKey.isPressed || k.rightCommandKey.isPressed)) return true;
            return false;
        }

        private static bool Pad => ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive;
#else
        private static bool Pad => false;
#endif

        /// <summary>Enter was pressed this frame (a search box's Enter: go to the first match).</summary>
        private static bool EnterHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return K(UnityEngine.InputSystem.Key.Enter) || K(UnityEngine.InputSystem.Key.NumpadEnter);
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        private struct AlbumKeys
        {
            public bool Esc, Tab, Shift, Q, E, PageUp, PageDown, Home, End, S, R, F, C, G, T, X, W, P, L, Slash, Find, LT, RT, PadX;
        }

        private static AlbumKeys ReadLetters()
        {
            var k = new AlbumKeys();
#if ENABLE_INPUT_SYSTEM
            k.Esc = K(UnityEngine.InputSystem.Key.Escape);
            k.Tab = K(UnityEngine.InputSystem.Key.Tab);
            k.Shift = ShiftHeld();
            bool mod = ModHeld();
            k.Q = K(UnityEngine.InputSystem.Key.Q);
            k.E = K(UnityEngine.InputSystem.Key.E);
            k.PageUp = K(UnityEngine.InputSystem.Key.PageUp);
            k.PageDown = K(UnityEngine.InputSystem.Key.PageDown);
            k.Home = K(UnityEngine.InputSystem.Key.Home);
            k.End = K(UnityEngine.InputSystem.Key.End);
            k.S = K(UnityEngine.InputSystem.Key.S);
            k.R = K(UnityEngine.InputSystem.Key.R);
            k.F = K(UnityEngine.InputSystem.Key.F) && !mod;
            k.Find = K(UnityEngine.InputSystem.Key.F) && mod;
            k.C = K(UnityEngine.InputSystem.Key.C);
            k.G = K(UnityEngine.InputSystem.Key.G);
            k.T = K(UnityEngine.InputSystem.Key.T);
            k.X = K(UnityEngine.InputSystem.Key.X);
            k.W = K(UnityEngine.InputSystem.Key.W);
            k.P = K(UnityEngine.InputSystem.Key.P);
            k.L = K(UnityEngine.InputSystem.Key.L);
            k.Slash = K(UnityEngine.InputSystem.Key.Slash);
            if (UnityEngine.InputSystem.Gamepad.current != null)
            {
                k.LT = ControllerSupport.WasPressed(PadAction.Ask);
                k.RT = ControllerSupport.WasPressed(PadAction.CheckField);
                k.PadX = ControllerSupport.HighlightMode && ControllerSupport.WasPressed(PadAction.RightClick);
            }
#else
            k.Esc = Input.GetKeyDown(KeyCode.Escape);
            k.Tab = Input.GetKeyDown(KeyCode.Tab);
            k.Shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            k.Q = Input.GetKeyDown(KeyCode.Q); k.E = Input.GetKeyDown(KeyCode.E);
            k.PageUp = Input.GetKeyDown(KeyCode.PageUp); k.PageDown = Input.GetKeyDown(KeyCode.PageDown);
            k.Home = Input.GetKeyDown(KeyCode.Home); k.End = Input.GetKeyDown(KeyCode.End);
            k.S = Input.GetKeyDown(KeyCode.S); k.R = Input.GetKeyDown(KeyCode.R); k.F = Input.GetKeyDown(KeyCode.F);
            k.C = Input.GetKeyDown(KeyCode.C); k.G = Input.GetKeyDown(KeyCode.G); k.T = Input.GetKeyDown(KeyCode.T);
            k.X = Input.GetKeyDown(KeyCode.X); k.W = Input.GetKeyDown(KeyCode.W); k.P = Input.GetKeyDown(KeyCode.P);
            k.L = Input.GetKeyDown(KeyCode.L); k.Slash = Input.GetKeyDown(KeyCode.Slash);
#endif
            return k;
        }

        private void Update()
        {
            if (!IsOpen) return;
            ArrowNav.DropButtonFocus(_root);
            if (_panelDirty && Time.unscaledTime - _panelDrawn >= 0.08f) DrawPanel();
            AdvanceTurn();
            AnimateStamp();
            if (_pendingSearch != null && Time.unscaledTime - _searchAt >= 0.15f) ApplySearch();
#if ENABLE_INPUT_SYSTEM
            if (Pad) ControllerSupport.Legend = PadLegendCached();
#endif
            _hints.gameObject.SetActive(!Pad);
            var arrows = _keys.Read(_root, _probe);
            bool front = ArrowNav.InFront(_root, _probe);
            bool wasFront = _wasFront;
            _wasFront = front;
            if (!front || !wasFront || Time.frameCount - _buyDoneFrame <= 1 || Time.frameCount - _openedAt <= 1) return;
            // Typing, or the frame after (the Esc or Enter that ended it is the box's, not the album's).
            bool typing = ArrowNav.TypingSomewhere(), typedLast = _typedLast;
            _typedLast = typing;
            if (typing) { Hints(typing: true); return; }
            if (typedLast) { Hints(); return; }
            var k = ReadLetters();
            if (!arrows.Any && !AnyLetter(k)) { Repeat(); Prefetch(); return; }
            FinishTurn(); // a key during a turn finishes it first, then acts
            ClearStatus();
            Keys(arrows, k);
            StartRepeat();
        }

        // ---- Held keys repeat (UI doc 2.4): a held E / Q / PageDown / PageUp / RB / LB turns every 0.2 s, a held arrow or
        // d-pad direction moves the cursor every 0.1 s, after a short first delay. Each repeat is a whole action (a turn
        // in progress finishes first). Read without allocating.
        private enum Held { None, TurnBack, TurnOn, Up, Down, Left, Right }
        private Held _held;
        private float _repeatAt;

        private static Held HeldNow()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k) || !k.enabled) continue;
                if (k.eKey.isPressed || k.pageDownKey.isPressed) return Held.TurnOn;
                if (k.qKey.isPressed || k.pageUpKey.isPressed) return Held.TurnBack;
                if (k.upArrowKey.isPressed) return Held.Up;
                if (k.downArrowKey.isPressed) return Held.Down;
                if (k.leftArrowKey.isPressed) return Held.Left;
                if (k.rightArrowKey.isPressed) return Held.Right;
            }
            if (UnityEngine.InputSystem.Gamepad.current is UnityEngine.InputSystem.Gamepad pad && pad.enabled)
            {
                if (ControllerSupport.IsHeld(PadAction.PageNext)) return Held.TurnOn;
                if (ControllerSupport.IsHeld(PadAction.PagePrev)) return Held.TurnBack;
                if (pad.dpad.up.isPressed) return Held.Up;
                if (pad.dpad.down.isPressed) return Held.Down;
                if (pad.dpad.left.isPressed) return Held.Left;
                if (pad.dpad.right.isPressed) return Held.Right;
            }
#endif
            return Held.None;
        }

        /// <summary>A key went down and acted: its repeat starts after the first delay.</summary>
        private void StartRepeat()
        {
            _held = HeldNow();
            _repeatAt = Time.unscaledTime + (_held == Held.TurnOn || _held == Held.TurnBack ? 0.3f : 0.4f);
        }

        /// <summary>Every frame the album is in front and no key went down: a key still held repeats its action.</summary>
        private void Repeat()
        {
            var held = HeldNow();
            if (held == Held.None || held != _held) { _held = held == _held ? held : Held.None; return; }
            if (Time.unscaledTime < _repeatAt) return;
            bool turn = held == Held.TurnOn || held == Held.TurnBack;
            _repeatAt = Time.unscaledTime + (turn ? 0.2f : 0.1f);
            FinishTurn();
            DebugRepeats++;
            if (turn) Keys(default, new AlbumKeys { E = held == Held.TurnOn, Q = held == Held.TurnBack });
            else Keys(new ArrowNav.Keys { Move = held == Held.Up ? Vector2Int.down : held == Held.Down ? Vector2Int.up : held == Held.Left ? Vector2Int.left : Vector2Int.right }, default);
        }

        /// <summary>For checks: how many held-key repeats acted.</summary>
        public int DebugRepeats { get; private set; }

        private static bool AnyLetter(AlbumKeys k) => k.Esc || k.Tab || k.Q || k.E || k.PageUp || k.PageDown || k.Home || k.End || k.S || k.R || k.F || k.C || k.G
            || k.T || k.X || k.W || k.P || k.L || k.Slash || k.Find || k.LT || k.RT || k.PadX;

        private void Keys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (FindOpen) { FindKeys(move.y < 0, move.y > 0, k.PageUp, k.PageDown, arrows.Enter, k.Esc || k.P); return; }
            if (_sortMenu != null)
            {
                if (k.Esc) { CloseMenus(); BuildToolbar(); return; }
                if (move.y != 0) { _menuCursor = Mathf.Clamp(_menuCursor + move.y, 0, _menuStops.Count - 1); MarkMenu(); }
                if (arrows.Enter && _menuCursor < _menuStops.Count) _menuStops[_menuCursor].act();
                return;
            }
            if (_filters != null)
            {
                if (k.Esc) { CloseMenus(); BuildToolbar(); return; }
                if (k.T && _archetypeBox != null) { EventSystem.current?.SetSelectedGameObject(_archetypeBox.gameObject); _archetypeBox.ActivateInputField(); return; }
                if (move != Vector2Int.zero && _menuStops.Count > 0)
                {
                    var points = _menuStops.Select(s => { var c = Center(s.rt); return new Vector2(c.x, -c.y); }).ToList();
                    int to = ArrowNav.Step(points, _menuCursor, move, 12);
                    if (to >= 0) { _menuCursor = to; MarkMenu(); }
                }
                if (arrows.Enter && _menuCursor < _menuStops.Count) _menuStops[_menuCursor].act();
                return;
            }
            if (k.Esc) { Back(); return; }
            if (k.Tab || k.LT || k.RT)
            {
                int delta = k.LT || (k.Tab && k.Shift) ? -1 : 1;
                SwitchTab((Tab)(((int)_tab + delta + 3) % 3));
                return;
            }
            if (k.Slash || k.Find) { FocusSearch(); return; }
            bool shelf = _tab == Tab.Sets && _openSet == null;
            if (shelf) { ShelfKeys(arrows, k); return; }
            if (_focus == Focus.Related) { RelatedKeys(arrows, k); return; }
            if (_focus == Focus.Panel) { PanelKeys(arrows, k); return; }
            PageKeys(arrows, k);
        }

        private static Vector2 Center(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }

        private void FocusSearch()
        {
            var field = _tab == Tab.Cards ? _searchField : _tab == Tab.Sets && _openSet == null ? _shelfSearch : null;
            if (field == null || !field.gameObject.activeInHierarchy) return;
            EventSystem.current?.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        /// <summary>Esc / B: the Related view, then panel focus, then an open set, then the album closes.</summary>
        private void Back()
        {
            if (FindOpen) { CloseFindPanel(); return; }
            if (MenuOpen) { CloseMenus(); BuildToolbar(); return; }
            if (_focus == Focus.Related) { CloseRelated(); return; }
            if (_focus == Focus.Panel) { FocusPanel(false); return; }
            if (_tab == Tab.Appraisal && _appraisalDetail) { _appraisalDetail = false; DrawPanel(); return; }
            if (_tab == Tab.Sets && _openSet != null) { CloseSet(); return; }
            Close();
        }

        // ---- The pages ----------------------------------------------------------------------------------------------

        private void PageKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (move != Vector2Int.zero) { PageMove(move); return; }
            if (arrows.Enter) { if (_tab == Tab.Appraisal) _appraisalDetail = true; FocusPanel(true); return; }
            if (k.Q || k.PageUp) { TurnBy(-1); return; }
            if (k.E || k.PageDown) { TurnBy(1); return; }
            if (k.Home) { MoveCursor(0, animate: false); return; }
            if (k.End) { MoveCursor(Count - 1, animate: false); return; }
            if (k.G) { ToggleLayout(); return; }
            if (_tab == Tab.Cards)
            {
                if (k.S) { NextSort(k.Shift ? -1 : 1); return; }
                if (k.R) { Reverse(); return; }
                if (k.F) { OpenFilters(); return; }
                if (k.T) { OpenFilters(true, false); return; }
                if (k.C || k.PadX) { ToggleEveryCopy(); return; }
            }
            if (_tab == Tab.Sets && _openSet != null && (k.X || k.PadX)) { SetCheckFilter((_checkFilter + 1) % 3); return; }
            CardKeys(k);
        }

        /// <summary>W, P, L on the selected card (pages or panel).</summary>
        private bool CardKeys(AlbumKeys k)
        {
            var p = CursorPocket;
            if (p == null || p.Kind == PocketKind.Divider || p.Kind == PocketKind.Sealed) return false;
            if (k.W) { ToggleWish(p.Code); return true; }
            if (k.P) { OpenFindPanel(p.Code); return true; }
            if (k.L && p.Kind == PocketKind.Card && RelatedOf(p.Code).Count > 0) { OpenRelated(p.Code); return true; }
            return false;
        }

        /// <summary>An arrow on the pages: along the page, off its edge onto the facing page or the next spread (2.4).</summary>
        private void PageMove(Vector2Int move)
        {
            int n = Count;
            if (n == 0) return;
            int i = CurrentView.Cursor, to;
            if (_grid)
            {
                int pg = i / PerGrid, local = i % PerGrid, r = local / 5, c = local % 5;
                if (move.x > 0) to = c < 4 ? i + 1 : (pg + 1) * PerGrid + r * 5;
                else if (move.x < 0) to = c > 0 ? i - 1 : (pg - 1) * PerGrid + r * 5 + 4;
                else to = r + move.y >= 0 && r + move.y < 5 ? i + 5 * move.y : -1;
                if (to < 0) return;
                if (to >= n) { if (to / PerGrid == pg || (n - 1) / PerGrid != to / PerGrid) return; to = n - 1; }
                MoveCursor(to);
                return;
            }
            int spread = i / PerSpread, inSpread = i % PerSpread, page = inSpread / PerPage, slot = inSpread % PerPage, row = slot / 3, col = slot % 3;
            int baseIndex = spread * PerSpread;
            if (move.x > 0) to = col < 2 ? i + 1 : page == 0 ? baseIndex + PerPage + row * 3 : (spread + 1) * PerSpread + row * 3;
            else if (move.x < 0) to = col > 0 ? i - 1 : page == 1 ? baseIndex + row * 3 + 2 : (spread - 1) * PerSpread + PerPage + row * 3 + 2;
            else to = row + move.y >= 0 && row + move.y < 3 ? i + 3 * move.y : -1;
            if (to < 0) return;
            if (to >= n)
            {
                // Past the last pocket: onto it when that's on another spread (Right off the page), else stay.
                if (to / PerSpread == spread || (n - 1) / PerSpread == spread) return;
                to = n - 1;
            }
            MoveCursor(to);
        }

        // ---- The panel ----------------------------------------------------------------------------------------------

        private void PanelKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (move.y != 0) { PanelStep(move.y); return; }
            if (move.x != 0)
            {
                // Left / Right: the previous / next card (the pages turn), focus stays here.
                int to = CurrentView.Cursor + move.x;
                if (to < 0 || to >= Count) return;
                MoveCursor(to);
                _focus = Focus.Panel;
                DrawPanel();
                return;
            }
            if (arrows.Enter && _panelRows.Count > 0) { _panelRows[Mathf.Clamp(_panelCursor, 0, _panelRows.Count - 1)].enter(); return; }
            if (k.Q || k.PageUp) { TurnBy(-1); _focus = Focus.Panel; DrawPanel(); return; }
            if (k.E || k.PageDown) { TurnBy(1); _focus = Focus.Panel; DrawPanel(); return; }
            if (k.Home) { _panelCursor = 0; MarkPanel(scroll: true); return; }
            if (k.End) { _panelCursor = Math.Max(0, _panelRows.Count - 1); MarkPanel(scroll: true); return; }
            if (k.PadX) { var p = CursorPocket; if (p != null && p.Kind != PocketKind.Divider && p.Kind != PocketKind.Sealed) ToggleWish(p.Code); return; }
            CardKeys(k);
        }

        private void RelatedKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (move != Vector2Int.zero && _relatedTiles.Count > 0)
            {
                var points = Enumerable.Range(0, _relatedTiles.Count).Select(i => new Vector2((i % 4) * 188, (i / 4) * 196)).ToList();
                int to = ArrowNav.Step(points, _relatedCursor, move, 40);
                if (to >= 0) { _relatedCursor = to; ArrowNav.Mark(ref _panelMark, _panel, _relatedTiles[to], 2); }
                else if (move.x != 0) RelatedPage(move.x);
                return;
            }
            if (arrows.Enter) { RelatedEnter(); return; }
            if (k.Q || k.PageUp) { RelatedPage(-1); return; }
            if (k.E || k.PageDown) { RelatedPage(1); return; }
            if (k.W || k.PadX)
            {
                uint code = RelatedCode;
                if (code != 0 && (Collection.Owned(code) < Collection.DeckCopies || Profile.Wishlist.ContainsKey(code))) { ToggleWish(code); }
            }
        }

        // ---- The shelf ----------------------------------------------------------------------------------------------

        private void ShelfKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var list = ShelfList();
            var move = arrows.Move;
            if (k.T || k.PadX) { SwitchShelf(!_themesShelf); return; }
            if (k.S) { NextShelfSort(k.Shift ? -1 : 1); return; }
            if (k.Q || k.PageUp) { ShelfTurn(-1); return; }
            if (k.E || k.PageDown) { ShelfTurn(1); return; }
            if (list.Count == 0) return;
            if (k.Home) { _shelfCursor = 0; _shelfPage = 0; DrawShelf(); return; }
            if (k.End) { _shelfCursor = list.Count - 1; _shelfPage = _shelfCursor / 22; DrawShelf(); return; }
            if (arrows.Enter) { if (_shelfCursor < list.Count) OpenSpine(list[_shelfCursor]); return; }
            if (move == Vector2Int.zero) return;
            int local = _shelfCursor - _shelfPage * 22, bay = local / 11, row = local % 11, to;
            if (move.y != 0) to = row + move.y < 0 || row + move.y > 10 ? -1 : _shelfCursor + move.y;
            else to = bay + move.x is 0 or 1 ? _shelfCursor + 11 * move.x : -1;
            if (to < 0 || to >= list.Count) return;
            _shelfCursor = to;
            MarkShelf();
        }

        // ---- The pad's events (DuelController) ------------------------------------------------------------------

        /// <summary>B: as Esc.</summary>
        public void ControllerBack()
        {
            FinishTurn();
            Back();
        }

        /// <summary>LB / RB: the spread, the shelf, or the Related view's tiles.</summary>
        public void ControllerPage(int delta)
        {
            FinishTurn();
            if (FindOpen || MenuOpen) return;
            if (_tab == Tab.Sets && _openSet == null) ShelfTurn(delta);
            else if (_focus == Focus.Related) RelatedPage(delta);
            else { TurnBy(delta); if (_focus == Focus.Panel) DrawPanel(); }
        }

        /// <summary>Y: the View panel (sort and filters together); on the shelf, its sort.</summary>
        public void ControllerView()
        {
            FinishTurn();
            if (FindOpen) return;
            if (_filters != null) { CloseMenus(); BuildToolbar(); return; }
            if (_tab == Tab.Cards) OpenFilters(false, true);
            else if (_tab == Tab.Sets && _openSet == null) NextShelfSort(1);
        }

        /// <summary>View: pages or grid.</summary>
        public void ControllerLayout()
        {
            if (FindOpen || MenuOpen || (_tab == Tab.Sets && _openSet == null)) return;
            ToggleLayout();
        }

        // ---- Hints ----------------------------------------------------------------------------------------------

        private void Hints(bool typing = false)
        {
            string text;
            if (typing) text = "Enter go to the first match · Esc stop typing";
            else if (_tab == Tab.Sets && _openSet == null)
                text = "Arrows move · Q/E turn · Enter open · T sets or themes · S sort · / search · Tab tabs · Esc back";
            else if (_focus == Focus.Related) text = "Arrows move · Q/E page · Enter go to it (owned) or find in packs (missing) · W wishlist · Esc back to the card";
            else if (_focus == Focus.Panel) text = "Up/Down versions and copies · Left/Right previous or next card · P find in packs · W wishlist · L related · Esc back to the pages";
            else if (_tab == Tab.Sets) text = "Arrows move · Q/E turn · Enter look closer · X missing / owned · G grid · W wishlist · Esc all sets";
            else if (_tab == Tab.Appraisal) text = "Arrows move · Q/E turn · Home/End first/last · Enter look closer · G grid · Tab tabs · Esc back";
            else text = "Arrows move · Q/E turn · Home/End first/last · Enter look closer · S sort · R order · F filters · T theme · C every copy · G grid · / search · Tab tabs · Esc back";
            if (_hints.text == text) return;
            _hints.text = text;
            _hints.fontSize = UiTheme.Size(TextRole.Caption);
            Ui.OneLine(_hints, UiTheme.Floor);
        }

#if ENABLE_INPUT_SYSTEM
        private string _legend = "";
        private int _legendState = -1;

        /// <summary>The pad legend, built again only when what it depends on (tab, level, focus) changes, not every frame.</summary>
        private string PadLegendCached()
        {
            int state = (int)_tab * 100 + (_openSet == null ? 0 : 10) + (int)_focus;
            if (state != _legendState || _legend.Length == 0) { _legendState = state; _legend = PadLegend(); }
            return _legend;
        }

        private string PadLegend()
        {
            string L(PadAction a) => ControllerBindings.Label(a);
            if (_tab == Tab.Sets && _openSet == null) return $"{L(PadAction.PagePrev)}/{L(PadAction.PageNext)} turn · {L(PadAction.Select)} open · {L(PadAction.Back)} back · {L(PadAction.Extra)} sort";
            if (_focus == Focus.Related) return $"D-pad move · {L(PadAction.PagePrev)}/{L(PadAction.PageNext)} page · {L(PadAction.Select)} go or find · {L(PadAction.RightClick)} wishlist · {L(PadAction.Back)} back to the card";
            if (_focus == Focus.Panel) return $"D-pad versions and cards · {L(PadAction.RightClick)} wishlist · {L(PadAction.Select)} press · {L(PadAction.Back)} back to the pages";
            return $"{L(PadAction.PagePrev)}/{L(PadAction.PageNext)} turn · {L(PadAction.Ask)}/{L(PadAction.CheckField)} tab · {L(PadAction.Select)} look closer · {L(PadAction.Back)} back · "
                   + $"{L(PadAction.RightClick)} every copy · {L(PadAction.Extra)} sort and filters · {L(PadAction.Terms)} pages or grid";
        }
#endif

        // ---- For checks ---------------------------------------------------------------------------------------------

        public int DebugShelfCursor => _shelfCursor;
        public int DebugShown => _shown;
    }
}
