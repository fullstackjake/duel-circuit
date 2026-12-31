using System;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The controller's Highlight style on the campaign screen (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.7 (3)): the
    /// header (found, outside the zones), the district tabs, the circuit list and the detail panel (match rows, YOUR DECK and
    /// its arrows, Edit deck, New deck; the Library's, Ladder's, Alley's panels alike). The focus starts on the next-up Duel.
    /// LB / RB switch the district tabs; Left / Right on the Tag Cup partner's deck step it.
    /// Since C4c (JAK-77, E.10.4 Part 2): the hub's panels (New game, the Locker, Gus's bounty board, a bond trade) are a fourth
    /// zone, "panel", over the hub's (their scrims cover it, so the frame stays in them); B closes the panel, the frame back on
    /// the header button that opened it; B on the hub itself runs the header's Menu. Kit's bus (the Road's own overlay) names
    /// itself as "road" (<see cref="RoadPad"/>): LB / RB its four tabs, B its Back one step at a time. The hub's tooltips on
    /// things nothing clicks carry a <see cref="PadHoverStop"/> (<see cref="PadStop"/>).
    /// Since JAK-116 the header's buttons are a zone too ("header"): Left / Right walk them, Down goes to the next-up Duel (else the
    /// district tabs, else the circuit list); the detail panel's Up goes to the header and its Down to the day strip, whose Up
    /// comes back to the detail panel's last row.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        /// <summary>The screen's root (the Highlight style's).</summary>
        public RectTransform Root => _root;

        /// <summary>
        /// For checks (`-padmutant m:&lt;name&gt;`, -padcheck's Campaign rows M1 to M11): one Campaign pad behaviour switched off ("" none):
        /// m:panels (the panels wall the hub again: the pointer, as before C4c), m:start (the Locker's start on your plate), m:hubback
        /// (the hub's B), m:road (Kit's bus names nothing), m:stops (the tooltips' stops), m:unused (Y, View and idle LB / RB not taken), m:keepscroll (the Locker's scroll on a
        /// redraw), m:noteback (B leaves the day's note), m:notelayer (the note under the panels); WeekendScreen has m:weekend, m:weekendback,
        /// m:cursorback and m:unused. Set and cleared by those rows only.
        /// </summary>
        internal static string DebugPadMutant = "";

        /// <summary>
        /// A panel over the screen the Highlight style doesn't cover (the pointer is used). Since C4c none: the panels are framed
        /// (their zone, PadZones). The mutant m:panels gives the old answer (new game, locker, bounties, trade).
        /// </summary>
        public bool PadPanelOpen => DebugPadMutant == "m:panels" && PanelOpen;

        /// <summary>New game, the Locker, Gus's bounty board or a bond trade is over the hub.</summary>
        private bool PanelOpen => _newGame != null || _locker != null || _bounties != null || _trade != null;

        /// <summary>The panel over the hub now (its stretched scrim, a child of the root), else null.</summary>
        private RectTransform? PanelRoot => _newGame != null ? _newGame : _locker != null ? _locker : _bounties != null ? _bounties : _trade != null ? _trade : null;

        /// <summary>The header's Menu button (B on the hub runs it); New game's first choice and the Locker's tile on your plate (the panel's starts, set at each draw).</summary>
        private RectTransform? _menuButton, _newGameFirst, _lockerChosen;
        /// <summary>The Locker's tab as last drawn (0 posters, 1 mats, 2 titles): a redraw on the same tab keeps its scroll.</summary>
        private int _lockerDrawnTab = -1;

        private RectTransform? _partnerPrev, _partnerNext;
        private Action<int>? _partnerStep;

        /// <summary>The Tag Cup partner's deck stepper as drawn: its arrows and its step.</summary>
        private void PartnerStepper(RectTransform prev, RectTransform next, Action<int> step)
        {
            _partnerPrev = prev;
            _partnerNext = next;
            _partnerStep = step;
        }

        /// <summary>
        /// The hub's zones (Build, and again whenever a panel opens, redraws or closes): with a panel up, its own zone first (its
        /// start: New Game+, or the Locker's tile on your plate; else its first in reading order), then the hub's three.
        /// </summary>
        private void PadZones()
        {
#if ENABLE_INPUT_SYSTEM
            if (_root == null) return;
            var list = _circuitList.parent as RectTransform ?? _circuitList;
            // JAK-116 (owner 2026-12-12): the detail panel sits between the header and the day strip. Up from its first row: the
            // header; Down from its last row (YOUR DECK and its buttons): the day strip, whose Up comes back to that last row. (Down
            // from the header: the next-up Duel, IPadScreen.PadMove below.)
            bool headerDown = PadSettings.DebugFbMutant != "fb:headerdown";
            var detail = new PadZone { Id = "detail", Area = _detail, StartAt = NextUpDuel, Up = headerDown ? "header" : null, Down = headerDown ? "strip" : null };
            var tabs = new PadZone { Id = "tabs", Area = (RectTransform)_districts.transform };
            // (Up from the list's top: the district tabs over it, when shown; the header no longer passes Down through them.)
            var circuits = new PadZone { Id = "list", Area = list, Up = headerDown ? "tabs" : null };
            var zones = new System.Collections.Generic.List<PadZone>(7);
            var panel = PanelRoot;
            if (panel != null && DebugPadMutant != "m:panels") zones.Add(new PadZone { Id = "panel", Area = panel, StartAt = PanelStart });
            zones.Add(detail);
            zones.Add(tabs);
            zones.Add(circuits);
            // The header's buttons (the wallet, Guests to Trader, Menu): a zone of their own, listed (they sit on the root among the
            // rest), keyed as the frame always knew them. Left / Right walk them.
            if (headerDown && _headerBar != null) zones.Add(new PadZone { Id = "header", Area = _headerBar, Items = HeaderItems });
            // The day strip at the bottom (the chip's stop, Overtime, Close up, the Weekend Cup, the note's OK): a zone of its own, so
            // the header's things (outside every zone) never find the chip below them first and stop reaching the district tabs.
            if (_dayStrip != null) zones.Add(new PadZone { Id = "strip", Area = _dayStrip, Up = headerDown ? "detail" : null });
            // The day's note (on the root, over everything when it shows): its OK a zone of its own for the same reason.
            if (_dayNote != null) zones.Add(new PadZone { Id = "note", Area = _dayNote });
            PadFocus.Zones(_root, zones.ToArray());
            PadFocus.Register(this);
#endif
        }

        /// <summary>The header's bar (its zone's area; the buttons sit on the root, over it).</summary>
        private RectTransform? _headerBar;

        private readonly System.Collections.Generic.List<(string key, RectTransform rt)> _headerItems = new System.Collections.Generic.List<(string, RectTransform)>();
        /// <summary>Each header button's key as last made, with what it was made from (its place and label): made again only on a change.</summary>
        private readonly System.Collections.Generic.Dictionary<RectTransform, (Vector2 at, string? label, string key)> _headerKeys =
            new System.Collections.Generic.Dictionary<RectTransform, (Vector2, string?, string)>();

        /// <summary>
        /// The header zone's items (JAK-116): the wallet line, Guests to Trader as shown, then Menu; keyed as PadFocus keys a found
        /// thing (so the frame's memory of them is as it was). Made without garbage while nothing in the header changes.
        /// </summary>
        private System.Collections.Generic.IReadOnlyList<(string key, RectTransform rt)> HeaderItems()
        {
            _headerItems.Clear();
#if ENABLE_INPUT_SYSTEM
            void Add(RectTransform? rt)
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) return;
                var text = rt.GetComponentInChildren<Text>();
                string? label = text != null ? text.text : null;
                var at = rt.anchoredPosition;
                if (!_headerKeys.TryGetValue(rt, out var known) || known.at != at || !ReferenceEquals(known.label, label))
                {
                    known = (at, label, PadFocus.GenericKey(rt, rt, _root));
                    _headerKeys[rt] = known;
                }
                _headerItems.Add((known.key, rt));
            }
            Add(_walletButton);
            for (int i = 0; i < _nav.Length; i++) Add(_nav[i]);
            Add(_menuButton);
#endif
            return _headerItems;
        }

        /// <summary>
        /// Down from a header button (JAK-116, owner 2026-12-12): the detail panel's start (the next-up Duel), else the district
        /// tabs, else the circuit list; never the day strip below them. False: not on a header button (PadFocus moves as usual).
        /// </summary>
        private bool PadHeaderDown(RectTransform current)
        {
#if ENABLE_INPUT_SYSTEM
            if (PadSettings.DebugFbMutant == "fb:headerdown") return false;
            bool header = current == _walletButton || current == _menuButton;
            for (int i = 0; !header && i < _nav.Length; i++) header = current == _nav[i];
            if (!header) return false;
            if (NextUpDuel() is RectTransform duel && PadFocus.FocusIfItem(duel)) return true;
            if (FirstItemIn(_detail)) return true;
            if (_districts != null && _districts.activeInHierarchy)
            {
                var shown = _alleyView ? _alleyTab : _libraryView ? _libraryTab : _circuitsTab;
                if (shown != null && PadFocus.FocusIfItem((RectTransform)shown.transform)) return true;
                if (FirstItemIn((RectTransform)_districts.transform)) return true;
            }
            if (FirstItemIn(_circuitList)) return true;
            return false;
#else
            return false;
#endif
        }

        /// <summary>The frame onto the first item under <paramref name="area"/> in reading order (top row first); false: none there.</summary>
        private static bool FirstItemIn(RectTransform? area)
        {
#if ENABLE_INPUT_SYSTEM
            if (area == null || !area.gameObject.activeInHierarchy) return false;
            RectTransform? first = null;
            Vector2 best = default;
            foreach (var b in area.GetComponentsInChildren<Selectable>())
            {
                var rt = (RectTransform)b.transform;
                if (!b.IsInteractable() || !PadFocus.IsItem(rt)) continue;
                var c = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                if (first == null || c.y > best.y + 8 || (Mathf.Abs(c.y - best.y) <= 8 && c.x < best.x)) { first = rt; best = c; }
            }
            return first != null && PadFocus.FocusIfItem(first);
#else
            return false;
#endif
        }

        /// <summary>The open panel's start: New game's New Game+, the Locker's tile on your plate; else none (its first in reading order).</summary>
        private RectTransform? PanelStart()
        {
            if (_newGame != null) return _newGameFirst;
            if (_locker != null) return DebugPadMutant == "m:start" ? null : _lockerChosen;
            return null;
        }

        /// <summary>The detail panel's next-up Duel (its red one), else its first Duel, else nothing.</summary>
        private RectTransform? NextUpDuel()
        {
            RectTransform? first = null;
            foreach (var button in _detail.GetComponentsInChildren<Button>())
            {
                var label = button.GetComponentInChildren<Text>();
                if (label == null || label.text != "Duel" || !button.interactable) continue;
                if (button.targetGraphic != null && button.targetGraphic.color == UiTheme.Current.Primary) return (RectTransform)button.transform;
                if (first == null) first = (RectTransform)button.transform;
            }
            return first;
        }

        /// <summary>The pad drives the Highlight frame now (false in the Cursor style and with the mouse in use).</summary>
        private static bool PadDriving
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return PadFocus.Driving;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// While the pad drives: the Highlight frame goes to <paramref name="target"/> as soon as it is an item (a button drawn this
        /// frame, a panel just over it). With the mouse in use nothing moves: when the pad takes over later, its zone's start
        /// (PanelStart, RoadStart) or PadFocus's own rules (the item near the mouse) place the frame.
        /// </summary>
        private static void PadFocusSoon(RectTransform? target)
        {
#if ENABLE_INPUT_SYSTEM
            if (target != null && PadFocus.Driving) PadFocus.FocusOn(target);
#endif
        }

        /// <summary>A panel closed while the pad drives: the frame back on the header button that opened it.</summary>
        private static void PadReturn(RectTransform? opener)
        {
#if ENABLE_INPUT_SYSTEM
            if (opener != null && opener.gameObject.activeInHierarchy && PadFocus.Driving) PadFocus.FocusOn(opener);
#endif
        }

        /// <summary>
        /// A tooltip's box nothing clicks becomes a stop for the Highlight frame (C4c, E.10.5): the frame may rest there, A clicks
        /// nothing, the parked pointer shows the tip. Called again on a box that lives across opens, it adds nothing twice; the
        /// check's mutant m:stops takes the stop off.
        /// </summary>
        internal static void PadStop(Component? at)
        {
            if (at == null) return;
            var stop = at.GetComponent<PadHoverStop>();
            if (DebugPadMutant == "m:stops")
            {
                if (stop != null) Destroy(stop);
                return;
            }
            if (stop == null) at.gameObject.AddComponent<PadHoverStop>();
        }

        // ---- The Locker's scroll ------------------------------------------------------------------------------------------------

        /// <summary>The Locker's grid's scroll (1 the top), or -1 without one.</summary>
        private float LockerScroll()
        {
            var scroll = _locker != null ? _locker.GetComponentInChildren<ScrollRect>() : null;
            return scroll != null ? scroll.verticalNormalizedPosition : -1;
        }

        /// <summary>
        /// While the pad drives: a redraw on the same tab scrolled where it was (<paramref name="keep"/>), a fresh open scrolled to
        /// the tile on your plate (the frame starts there; a tile out of the grid's window is no item).
        /// </summary>
        private void PadLockerScroll(float keep, bool fresh)
        {
            if (!PadDriving || _locker == null) return;
            var scroll = _locker.GetComponentInChildren<ScrollRect>();
            if (scroll == null || scroll.content == null) return;
            Canvas.ForceUpdateCanvases();
            if (keep >= 0) { scroll.verticalNormalizedPosition = keep; return; }
            if (!fresh || _lockerChosen == null || _lockerChosen.parent != scroll.content) return;
            var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float room = scroll.content.rect.height - view.rect.height;
            if (room <= 1) return;
            float top = -_lockerChosen.anchoredPosition.y - 10;
            scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(top / room);
        }

        // ---- IPadScreen: the hub and its panels -----------------------------------------------------------------------------

        RectTransform IPadScreen.Owner => _root;

        /// <summary>Left / Right on the partner deck's arrows step it (the focus stays on the arrow; Up / Down leave).</summary>
        bool IPadScreen.PadMove(Vector2Int dir, bool repeat)
        {
#if ENABLE_INPUT_SYSTEM
            // Down from the header: the duelists (the next-up Duel), not the day strip a search would find (JAK-116).
            if (dir.y < 0 && dir.x == 0 && !repeat && !PanelOpen && PadFocus.Current is RectTransform from && ArrowNav.InFront(_root, from) && PadHeaderDown(from)) return true;
            // (The bell left of the chalkboard's row needs no rule of its own: the shared search finds it, and the row again. The
            // mutant bellpad of -secretscheck keeps the frame on the row.)
            if (dir.x < 0 && CampaignState.SecretsMutant("bellpad") && _boardRow != null && PadFocus.Current == _boardRow) return true;
            if (dir.x == 0 || _partnerStep == null || repeat || PanelOpen) return false;
            var current = PadFocus.Current;
            if (current != null && !ArrowNav.InFront(_root, current)) return false;
            if (current == null || (current != _partnerPrev && current != _partnerNext)) return false;
            _partnerStep(dir.x);
            return true;
#else
            return false;
#endif
        }

        /// <summary>
        /// B: the panel up closes (one level), else the hub's Menu (C4c); always B's, so it never reaches the duel's prompt. LB / RB:
        /// the district tabs (Circuits, Library, Back Alley), when they're shown and in front; under a panel nothing.
        /// </summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            if (Picker.AnyOpen) return false; // (the keyboard counts) the Picker reads its own buttons
            if (action == PadAction.Back) return PadBack();
            if (KeyConfirm.AnyOpen) return false; // (a question over the hub reads its own buttons)
            // Y and View do nothing on the hub: taken, so they never reach the duel's Skip, phase picker or terms under it (C4c).
            if (action == PadAction.Extra || action == PadAction.Terms) return Unused;
            if (action != PadAction.PagePrev && action != PadAction.PageNext) return false;
            if (PanelOpen) return Unused; // (a panel over the hub: its LB / RB are nothing, never the duel's prompt under it)
            if (_districts == null || !_districts.activeInHierarchy) return Unused;
            // Not under anything over the screen (the day's note): the tabs must be the ones in front.
            if (!ArrowNav.InFront(_root, (RectTransform)_districts.transform)) return Unused;
            var tabs = new System.Collections.Generic.List<Button>();
            foreach (var tab in new[] { _circuitsTab, _libraryTab, _alleyTab })
                if (tab != null && tab.gameObject.activeInHierarchy) tabs.Add(tab);
            if (tabs.Count < 2) return Unused;
            int at = _alleyView ? tabs.IndexOf(_alleyTab) : _libraryView ? tabs.IndexOf(_libraryTab) : tabs.IndexOf(_circuitsTab);
            if (at < 0) at = 0;
            int to = Mathf.Clamp(at + (action == PadAction.PageNext ? 1 : -1), 0, tabs.Count - 1);
            if (to != at) tabs[to].onClick.Invoke();
            return true;
        }

        /// <summary>
        /// A pad button this screen has no use for here (Y, View, LB / RB with nothing to switch): taken and nothing done, so it
        /// never falls through to the duel's prompt under the screen. (The mutant m:unused lets them through, as before C4c.)
        /// </summary>
        private static bool Unused => DebugPadMutant != "m:unused";

        /// <summary>
        /// The hub's B (C4c): the day's note (on top of everything) dismissed, else the panel up closed (as its Close or Cancel),
        /// else the header's Menu (Default chosen). One level a press.
        /// </summary>
        private bool PadBack()
        {
            if (KeyConfirm.AnyOpen) return false; // its own B (the pad's Back isn't sent while one is up)
            // The day's note: dismissed here, by the bound Back (the note's own any-input rule reads the pad's physical buttons only).
            if (_dayNote != null && _dayNote.gameObject.activeSelf)
            {
                if (DebugPadMutant != "m:noteback") DismissDayNote();
                return true;
            }
            if (_newGame != null) { CloseNewGame(); return true; }
            if (_trade != null) { CloseTrade(); return true; }
            if (_bounties != null) { CloseBounties(); return true; }
            if (_locker != null) { CloseLocker(); return true; }
            if (DebugPadMutant == "m:hubback") return false;
            if (_menuButton != null && _menuButton.gameObject.activeInHierarchy && _menuButton.GetComponent<Button>() is Button menu && menu.interactable)
                menu.onClick.Invoke();
            return true;
        }

        string? IPadScreen.PadLegend => PanelOpen
            ? ControllerBindings.Cached("campaign.panel", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  close  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}")
            : _districts != null && _districts.activeInHierarchy
            ? ControllerBindings.Cached("campaign", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  D-pad / stick  move  ·  "
                + $"{ControllerBindings.Label(PadAction.PagePrev)} / {ControllerBindings.Label(PadAction.PageNext)}  districts  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}")
            : null;

        // ---- Kit's bus (the Road's overlay) ---------------------------------------------------------------------------------

#if ENABLE_INPUT_SYSTEM
        private RoadPad? _roadPad;
#endif

        /// <summary>Init's: Kit's bus names itself to the Highlight style (a source, asked after the menu) and takes its buttons.</summary>
        private void PadInit()
        {
#if ENABLE_INPUT_SYSTEM
            PadInitCapsule(); // Gus's back room, the same way (CampaignScreen.Capsule)
            if (_roadPad != null) return;
            _roadPad = new RoadPad(this);
            PadFocus.AddSource(_roadPad);
            PadFocus.Register(_roadPad);
#endif
        }

        /// <summary>BuildRoad's: the overlay's one zone (its start: the run's red action, else the tab shown). A new overlay each open.</summary>
        private void PadRoadZones()
        {
#if ENABLE_INPUT_SYSTEM
            if (_roadRoot == null) return;
            PadFocus.Zones(_roadRoot, new PadZone { Id = "road", Area = _roadRoot, StartAt = RoadStart });
#endif
        }

        /// <summary>The Road's start: the body's red (primary) button that can act, else the tab shown.</summary>
        private RectTransform? RoadStart()
        {
            if (_roadRoot == null) return null;
            var primary = UiTheme.Current.Primary;
            foreach (var b in _roadBody.GetComponentsInChildren<Button>())
            {
                if (!b.isActiveAndEnabled || !b.interactable || b.targetGraphic == null) continue;
                var c = b.targetGraphic.color;
                if (Mathf.Abs(c.r - primary.r) < 0.01f && Mathf.Abs(c.g - primary.g) < 0.01f && Mathf.Abs(c.b - primary.b) < 0.01f) return (RectTransform)b.transform;
            }
            return _roadTabs.TryGetValue(_roadTab, out var tab) && tab != null ? (RectTransform)tab.transform : null;
        }

        /// <summary>LB / RB on Kit's bus: the tab before or after (The run, The bus, Mabel's stand, Pilot's Log), none past the ends.</summary>
        private void PadRoadTab(int step)
        {
            int at = (int)_roadTab, to = Mathf.Clamp(at + step, (int)RoadTab.Run, (int)RoadTab.Log);
            if (to != at) ShowRoadTab((RoadTab)to);
        }

        /// <summary>For checks: the Road's tab shown ("run", "bus", "stand", "log"); its route code field (null when not drawn).</summary>
        public string DebugRoadTabShown => _roadTab.ToString().ToLowerInvariant();
        public InputField? DebugRoadCodeField => RoadShown && _roadBody != null ? _roadBody.GetComponentInChildren<InputField>() : null;
        /// <summary>For checks: the panel over the hub (null: none), the Locker's tile on your plate, the Locker's grid scroll (-1: none).</summary>
        public RectTransform? DebugPanel => PanelRoot;
        public RectTransform? DebugLockerChosen => _locker != null ? _lockerChosen : null;
        public float DebugLockerScroll => LockerScroll();
        /// <summary>For checks: the header's Menu, Locker and Bounties buttons.</summary>
        public RectTransform? DebugMenuButton => _menuButton;
        public RectTransform? DebugLockerButton => _lockerButton != null ? (RectTransform)_lockerButton.transform : null;
        public RectTransform? DebugBountiesHeader => _bountiesButton != null ? (RectTransform)_bountiesButton.transform : null;
        /// <summary>For checks: New game's first choice (New Game+) while the confirm is up; the day's note dismissed (as its OK).</summary>
        public RectTransform? DebugNewGameFirst => _newGame != null ? _newGameFirst : null;
        public void DebugDismissDayNote() => DismissDayNote();
        /// <summary>For checks: the day's note shown with this text (as a day's turn shows it); its OK button.</summary>
        public void DebugShowDayNote(string text) => ShowDayNote(text);
        public RectTransform? DebugDayNoteOk => _dayNoteOk;

#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Kit's bus in the Highlight style (C4c): "road", the frame over its overlay (read live: BuildRoad makes a new one each
        /// open) while it shows and is in front. B is its Back (a spending click disarmed, the offer back to the ranks, a tab back
        /// to The run, else the hub; a result waits for its Continue), always B's. LB / RB its tabs. A on the route code box opens
        /// the on-screen keyboard (PadFocus's own hook for a framed field).
        /// </summary>
        private sealed class RoadPad : IPadSource, IPadScreen
        {
            private const string Id = "road";
            private readonly CampaignScreen _screen;
            public RoadPad(CampaignScreen screen) { _screen = screen; }

            public RectTransform Owner => _screen != null ? _screen._roadRoot! : null!;

            public PadScreen? PadScreenNow()
            {
                if (DebugPadMutant == "m:road" || _screen == null) return null;
                var root = _screen._roadRoot;
                if (root == null || !root.gameObject.activeInHierarchy || !PadFocus.InFront(root)) return null;
                return new PadScreen(Id, PadKind.Frame, root);
            }

            public bool PadMove(Vector2Int dir, bool repeat) => false;

            public bool PadButton(PadAction action)
            {
                if (Picker.AnyOpen || _screen == null) return false;
                switch (action)
                {
                    case PadAction.Back:
                        if (KeyConfirm.AnyOpen) return false;
                        _screen.RoadBack();
                        return true;
                    case PadAction.PagePrev:
                    case PadAction.PageNext:
                        if (KeyConfirm.AnyOpen) return false;
                        _screen.PadRoadTab(action == PadAction.PageNext ? 1 : -1);
                        return true;
                    case PadAction.Extra:
                    case PadAction.Terms:
                        return !KeyConfirm.AnyOpen && Unused; // (nothing here: never the duel's prompt under the bus)
                }
                return false;
            }

            public string? PadLegend => ControllerBindings.Cached("road", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
                + $"{ControllerBindings.Label(PadAction.PagePrev)} / {ControllerBindings.Label(PadAction.PageNext)}  tabs  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
        }
#endif

        /// <summary>For checks: which district shows ("circuits", "library", "alley").</summary>
        public string DebugDistrict => _alleyView ? "alley" : _libraryView ? "library" : "circuits";
        /// <summary>For checks: YOUR DECK's "&gt;" arrow and its select box.</summary>
        public RectTransform? DebugDeckNext => _deckNext;
        public RectTransform? DebugDeckBox => _deckBox;
        /// <summary>For checks (JAK-116): the header zone's buttons as listed now; the detail panel; the day strip (null when not shown).</summary>
        public System.Collections.Generic.List<RectTransform> DebugHeaderButtons()
        {
            var list = new System.Collections.Generic.List<RectTransform>();
            foreach (var (_, rt) in HeaderItems()) list.Add(rt);
            return list;
        }
        public RectTransform DebugDetail => _detail;
        public RectTransform? DebugDayStrip => _dayStrip;

        /// <summary>For checks: the next-up Duel button the Highlight style starts on.</summary>
        public RectTransform? DebugNextUpDuel => NextUpDuel();
        /// <summary>For checks: the partner deck stepper's arrows (null when not drawn).</summary>
        public (RectTransform? prev, RectTransform? next) DebugPartnerArrows => (_partnerPrev, _partnerNext);
    }
}
