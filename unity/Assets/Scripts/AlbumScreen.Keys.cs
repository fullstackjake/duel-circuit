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
            public bool Esc, Tab, Shift, Q, E, PageUp, PageDown, Home, End, S, R, F, C, G, T, X, W, P, L, Slash, Find, LT, RT, PadX, A, D, H, M, N, Del;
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
            k.A = K(UnityEngine.InputSystem.Key.A) && !mod;
            k.D = K(UnityEngine.InputSystem.Key.D) && !mod;
            k.H = K(UnityEngine.InputSystem.Key.H);
            k.M = K(UnityEngine.InputSystem.Key.M);
            k.N = K(UnityEngine.InputSystem.Key.N);
            k.Del = K(UnityEngine.InputSystem.Key.Delete) || K(UnityEngine.InputSystem.Key.Backspace);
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
            k.A = Input.GetKeyDown(KeyCode.A); k.D = Input.GetKeyDown(KeyCode.D); k.H = Input.GetKeyDown(KeyCode.H);
            k.M = Input.GetKeyDown(KeyCode.M); k.N = Input.GetKeyDown(KeyCode.N);
            k.Del = Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace);
#endif
            return k;
        }

        private void Update()
        {
            if (!IsOpen) return;
            PumpSpreadSounds();
            ArrowNav.DropButtonFocus(_root);
            if (_panelDirty && Time.unscaledTime - _panelDrawn >= 0.08f) DrawPanel();
            AdvanceTurn();
            PendingSweep();
            AnimateStamp();
            AlbumMaterials.Pump();
            AlbumMaterials.PushLight();
            AnimateMoments();
            if (AnimateRoad()) return; // JAK-45: the input that ends a Road reveal does nothing else this frame
            ShowNextQueued();
            if (_pendingSearch != null && Time.unscaledTime - _searchAt >= 0.15f) ApplySearch();
            // The Album menu or the on-screen keyboard over it (C4c, AlbumScreen.Pad): no key, no hint line of the Album's.
            if (PadStandsDown()) return;
#if ENABLE_INPUT_SYSTEM
            if (Pad) ControllerSupport.Legend = PadLegendCached();
#endif
            _hints.gameObject.SetActive(!Pad);
            // The Card Trader's question over Find in packs (AlbumScreen.FindPacks): Enter trades, Esc cancels, nothing else.
            if (_tradeConfirm.Update()) return;
            var arrows = StickArrows(_keys.Read(_root, _probe));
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
            FinishMoments(); // the closed cover, landings, a reveal: drawn at their end, then the key acts
            // The status line goes with the next action, except the line a moment this key just finished put there.
            if (!FinishedByInput) ClearStatus();
            CountKeys();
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
            CountKeys();
            if (turn) Keys(default, new AlbumKeys { E = held == Held.TurnOn, Q = held == Held.TurnBack });
            else Keys(new ArrowNav.Keys { Move = held == Held.Up ? Vector2Int.down : held == Held.Down ? Vector2Int.up : held == Held.Left ? Vector2Int.left : Vector2Int.right }, default);
        }

        /// <summary>For checks: how many held-key repeats acted.</summary>
        public int DebugRepeats { get; private set; }

        private static bool AnyLetter(AlbumKeys k) => k.Esc || k.Tab || k.Q || k.E || k.PageUp || k.PageDown || k.Home || k.End || k.S || k.R || k.F || k.C || k.G
            || k.T || k.X || k.W || k.P || k.L || k.Slash || k.Find || k.LT || k.RT || k.PadX || k.A || k.D || k.H || k.M || k.N || k.Del;

        private void Keys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            // Esc order (UI 15.1): the cover confirm, the cover drawer, the plate menu, place mode, ...
            if (_confirm != null) { ConfirmKeys(arrows, k); return; }
            if (DrawerOpen) { DrawerKeys(arrows, k); return; }
            if (_plateMenu != null) { PlateKeys(arrows, k); return; }
            if (FindOpen) { FindKeys(move.y < 0, move.y > 0, k.PageUp, k.PageDown, arrows.Enter, k.Esc || k.P, k.T); return; }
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
            if (_placing != null) { PlaceKeys(arrows, k); return; }
            if (k.Tab || k.LT || k.RT)
            {
                int delta = k.LT || (k.Tab && k.Shift) ? -1 : 1;
                SwitchTab((Tab)(((int)_tab + delta + 4) % 4));
                return;
            }
            if (k.Slash || k.Find) { FocusSearch(); return; }
            if (OnShelf) { ShelfKeys(arrows, k); return; }
            if (_focus == Focus.Related) { RelatedKeys(arrows, k); return; }
            if (_tab == Tab.Front) { FrontKeys(arrows, k); return; }
            if (_focus == Focus.Panel) { PanelKeys(arrows, k); return; }
            PageKeys(arrows, k);
        }

        // ---- The Front tab (UI doc 15.1) --------------------------------------------------------------------------------

        private void FrontKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            bool panel = _focus == Focus.Panel;
            if (panel && move.y != 0) { PanelStep(move.y); return; }
            if (move != Vector2Int.zero)
            {
                FrontStep(move);
                if (panel) { _focus = Focus.Panel; DrawPanel(); }
                return;
            }
            if (arrows.Enter)
            {
                if (panel) { if (_panelRows.Count > 0) _panelRows[Mathf.Clamp(_panelCursor, 0, _panelRows.Count - 1)].enter(); }
                else if (_fCursor == StopCover) OpenDrawer();
                else if (_fCursor >= StopGusRow) OpenGusRow(_fCursor - StopGusRow);
                else if (_fCursor >= StopStamp && _fCursor < StopCover) { }
                else FocusPanel(true);
                return;
            }
            // C (and the pad's X on the pages): the cover drawer.
            if (!panel && (k.C || k.PadX)) { OpenDrawer(); return; }
            if (k.Q || k.PageUp) { FrontTurnBy(-1); return; }
            if (k.E || k.PageDown) { FrontTurnBy(1); return; }
            if (panel && k.Home) { _panelCursor = 0; MarkPanel(scroll: true); return; }
            if (panel && k.End) { _panelCursor = Math.Max(0, _panelRows.Count - 1); MarkPanel(scroll: true); return; }
            if (k.Home) { FrontJump(0); return; }
            if (k.End) { FrontJump(FrontSpreads - 1); return; }
            int code = _fCursor;
            var copy = CopyOfStop(code);
            bool slot = code >= StopSlot && code < StopStand, stand = code >= StopStand && code < StopWell, well = code >= StopWell && code < StopGus;
            if (copy != null)
            {
                if (k.H && slot && code > StopSlot) { MakeHero(code - StopSlot); return; }
                if (k.M && (slot || stand)) { BeginPlace(copy, stand, from: code); return; }
                if (k.Del && slot) { TakeOffSlot(code - StopSlot); return; }
                if (k.Del && stand) { TakeOffStandAt(code - StopStand); return; }
                if (k.N && stand) { OpenPlateMenu(code - StopStand); return; }
                if (k.A && (well || stand)) { BeginPlace(copy, stand: false); return; }
                if (k.D && (well || (slot && copy.IsSlab))) { BeginPlace(copy, stand: true); return; }
                if (panel && k.PadX) { ToggleWish(copy.Code); return; }
            }
            CardKeys(k);
        }

        /// <summary>Place mode: the arrows between the targets, Enter puts it there; Q / E, tabs and the chips do nothing.</summary>
        private void PlaceKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (move != Vector2Int.zero) { FrontStep(move); return; }
            if (arrows.Enter) { if (_fStops.Any(s => s.code == _fCursor)) CommitPlace(_fCursor); return; }
            if (k.Home && _fStops.Count > 0) { SetFrontCursor(_fStops[0].code); return; }
            if (k.End && _fStops.Count > 0) { SetFrontCursor(_fStops[_fStops.Count - 1].code); return; }
        }

        private static Vector2 Center(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }

        private void FocusSearch()
        {
            var field = _tab == Tab.Cards ? _searchField : OnShelf && !_spreadsShelf ? _shelfSearch : null;
            if (field == null || !field.gameObject.activeInHierarchy) return;
            EventSystem.current?.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        /// <summary>Esc / B: the Related view, then panel focus, then an open set, then the album closes.</summary>
        private void Back()
        {
            if (_confirm != null) { CloseConfirm(); return; }
            if (DrawerOpen) { Flip(); CloseDrawer(); return; }
            if (_plateMenu != null) { ClosePlateMenu(); return; }
            if (_placing != null) { CancelPlace(restore: true); return; }
            if (FindOpen) { CloseFindPanel(); return; }
            if (MenuOpen) { CloseMenus(); BuildToolbar(); return; }
            if (_focus == Focus.Related) { CloseRelated(); return; }
            if (_focus == Focus.Panel) { FocusPanel(false); return; }
            if (_tab == Tab.Appraisal && _appraisalDetail) { _appraisalDetail = false; DrawPanel(); return; }
            if (_tab == Tab.Sets && _openSet != null) { CloseSet(); return; }
            if (_tab == Tab.Sets && _openSpread != null) { CloseSpread(); return; }
            Close();
        }

        // ---- The pages ----------------------------------------------------------------------------------------------

        private void PageKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (move != Vector2Int.zero) { if (SpreadPagesShown) SpreadStep(move); else PageMove(move); return; }
            if (arrows.Enter)
            {
                // The note card: its panel is already the spread's list (nothing to focus).
                if (_openSpread != null && CursorPocket?.Kind == PocketKind.Note) return;
                if (_tab == Tab.Appraisal) _appraisalDetail = true;
                FocusPanel(true);
                return;
            }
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
            if (_tab == Tab.Sets && (_openSet != null || _openSpread != null) && (k.X || k.PadX)) { SetCheckFilter((_checkFilter + 1) % 3); return; }
            CardKeys(k);
        }

        /// <summary>W, P, L on the selected card (pages or panel).</summary>
        private bool CardKeys(AlbumKeys k)
        {
            var p = CursorPocket;
            if (p == null || p.Kind == PocketKind.Divider || p.Kind == PocketKind.Sealed || p.Kind == PocketKind.Note || p.Code == 0 || RoadUnrevealed(p)) return false;
            if (k.W) { ToggleWish(p.Code); return true; }
            if (k.P) { OpenFindPanel(p.Code); return true; }
            if (k.L && p.Kind == PocketKind.Card && RelatedOf(p.Code).Count > 0) { OpenRelated(p.Code); return true; }
            if (p.Kind == PocketKind.Card && _tab != Tab.Front && p.Copy != null)
            {
                // A: Put on front page; D: Put on a stand (the shown copy a slab), from any owned-card pocket or its panel.
                var shown = _focus == Focus.Panel ? _shownCopy ?? p.Copy : p.Copy;
                if (k.A) { BeginPlace(shown, stand: false); return true; }
                if (k.D && shown.IsSlab) { BeginPlace(shown, stand: true); return true; }
            }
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
            if (k.PadX) { var p = CursorPocket; if (p != null && p.Kind != PocketKind.Divider && p.Kind != PocketKind.Sealed && p.Kind != PocketKind.Note && p.Code != 0 && !RoadUnrevealed(p)) ToggleWish(p.Code); return; }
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
            // T / Shift+T / pad X: Sets, Themes, Spreads (UI 9.1).
            if (k.T || k.PadX) { CycleShelf(k.Shift ? -1 : 1); return; }
            if (_spreadsShelf) { SpreadShelfKeys(arrows, k); return; }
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
            FinishMoments();
            Back();
        }

        /// <summary>LB / RB: the spread, the shelf, or the Related view's tiles.</summary>
        public void ControllerPage(int delta)
        {
            FinishTurn();
            FinishMoments();
            if (FindOpen || MenuOpen || _placing != null || _plateMenu != null || DrawerOpen || _confirm != null) return;
            if (OnShelf) { if (!_spreadsShelf) ShelfTurn(delta); }
            else if (_focus == Focus.Related) RelatedPage(delta);
            else { TurnBy(delta); if (_focus == Focus.Panel) DrawPanel(); }
        }

        /// <summary>Y: the View panel (sort and filters together); on the shelf, its sort.</summary>
        public void ControllerView()
        {
            FinishTurn();
            if (FindOpen || _tab == Tab.Front || _placing != null || _plateMenu != null || DrawerOpen) return;
            if (_filters != null) { CloseMenus(); BuildToolbar(); return; }
            if (_tab == Tab.Cards) OpenFilters(false, true);
            else if (OnShelf && !_spreadsShelf) NextShelfSort(1);
        }

        /// <summary>View: pages or grid.</summary>
        public void ControllerLayout()
        {
            if (FindOpen || MenuOpen || OnShelf || _tab == Tab.Front || _placing != null || _plateMenu != null) return;
            ToggleLayout();
        }

        // ---- Hints ----------------------------------------------------------------------------------------------

        private void Hints(bool typing = false)
        {
            string text;
            if (typing) text = _tab == Tab.Cards ? "Enter go to the first match · # starts a tag · Esc stop typing" : "Enter go to the first match · Esc stop typing";
            else if (_confirm != null) text = "Left/Right choose · Enter press · Esc not now";
            else if (DrawerOpen) text = "Arrows move · Enter wear or buy · Esc close the drawer";
            else if (_plateMenu != null) text = "Up/Down choose · Enter choose · Esc close";
            else if (_placing != null) text = _placeStand ? "Arrows pick a stand · Enter put it here · Esc go back" : "Arrows pick a pocket · Enter put it here · Esc go back";
            else if (_tab == Tab.Front && _focus == Focus.Panel)
                text = "Up/Down buttons and versions · Left/Right previous or next · P find in packs · W wishlist · L related · Esc back to the pages";
            else if (_tab == Tab.Front)
                text = PageAt(_fSpread * 2).kind switch
                {
                    FrontPage.Bookplate => "Arrows move · Q/E turn · Enter look closer · H make hero · M move · Del take off · C covers · Tab tabs · Esc back",
                    FrontPage.ShelfA => ShelfHint(),
                    FrontPage.Case => "Arrows move · Q/E turn · Enter look closer · A front page · D stand · Tab tabs · Esc back",
                    FrontPage.Gus => "Arrows move · Q/E turn · Enter open the set · Tab tabs · Esc back",
                    _ => "Arrows move · Q/E turn · Home/End first/last · Tab tabs · Esc back",
                };
            else if (OnShelf && _spreadsShelf)
                text = "Arrows move · Enter open · T sets, themes or spreads · Tab tabs · Esc back";
            else if (OnShelf)
                text = SpreadsOn ? "Arrows move · Q/E turn · Enter open · T sets, themes or spreads · S sort · / search · Tab tabs · Esc back"
                    : "Arrows move · Q/E turn · Enter open · T sets or themes · S sort · / search · Tab tabs · Esc back";
            else if (_focus == Focus.Related) text = "Arrows move · Q/E page · Enter go to it (owned) or find in packs (missing) · W wishlist · Esc back to the card";
            else if (_focus == Focus.Panel) text = "Up/Down versions and copies · Left/Right previous or next card · P find in packs · W wishlist · L related · A front page · D stand · Esc back to the pages";
            else if (_tab == Tab.Sets && _openSpread != null) text = "Arrows move · Enter look closer · X missing / owned · G grid · W wishlist · Esc all spreads";
            else if (_tab == Tab.Sets) text = "Arrows move · Q/E turn · Enter look closer · X missing / owned · G grid · W wishlist · Esc all sets";
            else if (_tab == Tab.Appraisal) text = "Arrows move · Q/E turn · Home/End first/last · Enter look closer · G grid · Tab tabs · Esc back";
            else text = "Arrows move · Q/E turn · Home/End first/last · Enter look closer · S sort · R order · F filters · T theme · C every copy · G grid · A front page · D stand · / search · Tab tabs · Esc back";
            if (_hints.text == text) return;
            _hints.text = text;
            _hints.fontSize = UiTheme.Size(TextRole.Caption);
            Ui.OneLine(_hints, UiTheme.Floor);
        }

        /// <summary>The shelf spread's hint follows the stop (JAK-43 leftover): M, Del and N only on a stand with your own copy.</summary>
        private string ShelfHint()
        {
            bool stand = _fCursor >= StopStand && _fCursor < StopWell;
            if (stand && CopyOfStop(_fCursor) != null && !PickAt(_fCursor))
                return "Arrows move · Q/E turn · Enter look closer · M move · Del take off · N choose plate · Tab tabs · Esc back";
            if (_fStops.Count == 0) return "Q/E turn · Tab tabs · Esc back";
            return "Arrows move · Q/E turn · Enter look closer · Tab tabs · Esc back";
        }

#if ENABLE_INPUT_SYSTEM
        private string _legend = "";
        private int _legendState = -1;

        /// <summary>The pad legend, built again only when what it depends on (tab, level, focus) changes, not every frame.</summary>
        private string PadLegendCached()
        {
            int state = (int)_tab * 100 + (_openSet == null && _openSpread == null ? 0 : 10) + (_spreadsShelf ? 20 : 0) + (int)_focus + (_placing != null ? 1000 : 0) + (_plateMenu != null ? 2000 : 0)
                        + (DrawerOpen ? 4000 : 0) + (_confirm != null ? 8000 : 0) + (PadSettings.Style == PadStyle.Highlight ? 16000 : 0);
            if (state != _legendState || _legend.Length == 0) { _legendState = state; _legend = PadLegend(); }
            return _legend;
        }

        /// <summary>
        /// The pad legend; in the Highlight style with "Start menu" (C4c: the Album menu) after the first three entries, seven at
        /// most, dropped from the right (what drops is in the menu).
        /// </summary>
        private string PadLegend()
        {
            var words = PadLegendWords();
            if (PadSettings.Style != PadStyle.Highlight) return words;
            var parts = new List<string>(words.Split(new[] { " · " }, StringSplitOptions.None));
            parts.Insert(Math.Min(3, parts.Count), $"{ControllerBindings.Label(PadAction.Pause)} menu");
            if (parts.Count > 7) parts.RemoveRange(7, parts.Count - 7);
            return string.Join(" · ", parts);
        }

        private string PadLegendWords()
        {
            string L(PadAction a) => ControllerBindings.Label(a);
            if (_confirm != null) return $"D-pad choose · {L(PadAction.Select)} press · {L(PadAction.Back)} not now";
            if (DrawerOpen) return $"D-pad move · {L(PadAction.Select)} wear or buy · {L(PadAction.Back)} close";
            if (_plateMenu != null) return $"D-pad choose · {L(PadAction.Select)} choose · {L(PadAction.Back)} close";
            if (_placing != null) return $"D-pad pick a pocket · {L(PadAction.Select)} put it here · {L(PadAction.Back)} cancel";
            if (_tab == Tab.Front && _focus == Focus.Pages)
                return $"{L(PadAction.PagePrev)}/{L(PadAction.PageNext)} turn · {L(PadAction.Ask)}/{L(PadAction.CheckField)} tab · {L(PadAction.Select)} look closer · {L(PadAction.Back)} back · {L(PadAction.RightClick)} covers";
            if (OnShelf && _spreadsShelf) return $"D-pad move · {L(PadAction.Select)} open · {L(PadAction.RightClick)} sets, themes or spreads · {L(PadAction.Back)} back";
            if (OnShelf) return $"{L(PadAction.PagePrev)}/{L(PadAction.PageNext)} turn · {L(PadAction.Select)} open · {L(PadAction.Back)} back · {L(PadAction.Extra)} sort";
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
