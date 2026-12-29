using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The controller's Highlight style in the deck editor (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.7 (2), E.9; JAK-76).
    /// The editor is one <see cref="PadFocus"/> screen of kind FrameMarker: its two card grids carry the gold diamond, the
    /// buttons the frame alone. Zones: the open panel over the editor (a modal: the frame is trapped in it), the results, the
    /// deck (Main, Extra and Side as one), the top bar, the search and filters, the left card panel, and the middle column's
    /// links. Every zone lists its own items (keyed by data in the grids: a result "r:&lt;base code&gt;", a deck copy
    /// "d&lt;section&gt;:&lt;base code&gt;:&lt;copy&gt;"; by place elsewhere), so nothing outside them is an item.
    /// In the grids A, X and Y go through the keyboard's paths (KeyAdd, KeyRemove, KeySide, the favourite), never a click:
    /// the ban list, copy limit, owned-copy rules and the undo history stay the same. Elsewhere A and X are the virtual
    /// mouse's clicks. The editor's own focus (FocusZone) follows the frame and the frame follows it.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The editor's root (the Highlight style's screen).</summary>
        public RectTransform? PadRoot => _root;

        /// <summary>
        /// For the checks' mutant runs only (`-padcheck ... -padmutant &lt;name&gt;`, DuelController.PadCheck.Editor; and
        /// `-editormutant &lt;name&gt;` for -editorcheck, -focuscheck and -searchcheck, EDITOR-REDESIGN-SPEC 7): switches one behaviour
        /// off to show a row can fail. Never set in play (only a check sets it, and only from that argument). Outside the
        /// input-system block so the bar's and the menus' mutants (DeckEditor.Bar, .Files, .Names, .Question, .Leave) build everywhere.
        /// </summary>
        internal static string DebugMutant = "";
        private static bool Mutant(string name) => DebugMutant.Length > 0 && DebugMutant == name;

#if ENABLE_INPUT_SYSTEM

        private EditorPad? _pad;
        private FindPad? _padFind;
        private PadZone _zModal = null!, _zResults = null!, _zDeck = null!;
        private static readonly List<(string key, RectTransform rt)> PadNone = new List<(string, RectTransform)>();
        private readonly List<(string key, RectTransform rt)> _padResults = new List<(string, RectTransform)>(), _padDeck = new List<(string, RectTransform)>(),
            _padTop = new List<(string, RectTransform)>(), _padSearch = new List<(string, RectTransform)>(), _padPanel = new List<(string, RectTransform)>(),
            _padMiddle = new List<(string, RectTransform)>(), _padModal = new List<(string, RectTransform)>();
        /// <summary>The grids were redrawn since their items were listed (ShowRing runs at the end of every redraw).</summary>
        private bool _padGridsStale = true;
        private readonly Dictionary<uint, string> _padResultKeys = new Dictionary<uint, string>();
        private readonly Dictionary<long, string> _padDeckKeys = new Dictionary<long, string>();
        private readonly Dictionary<RectTransform, string> _padPlaceKeys = new Dictionary<RectTransform, string>();
        private Func<(float left, float right)?>? _padSpanFn, _padSpanPrev;

        /// <summary>The part of the editor a found clickable belongs to, by where it sits in the 1920x1080 layout.</summary>
        private enum PadPart { Top, Search, Panel, Middle }

        /// <summary>The Highlight style covers the editor in front now.</summary>
        private bool PadOwnsEditor => _root != null && PadFocus.FrontRoot == _root;

        /// <summary>The frame is up on the editor.</summary>
        private bool PadDrivingEditor => PadFocus.Driving && PadOwnsEditor;

        /// <summary>The white ring is drawn only while the frame isn't (one focus mark, not two): ShowRing asks this.</summary>
        private bool PadHidesRing() => !Mutant("ring") && PadSettings.Style == PadStyle.Highlight && PadFocus.Driving && _root != null && PadFocus.FrontRoot == _root;

        private void PadInit()
        {
            // (Only the topmost panel's items, and an item stays framed only while it's in the topmost panel: a panel opened over
            // another takes the frame. Review finding 1.)
            _zModal = new PadZone { Id = "modal", Area = _root, Items = PadModalItems, CoverLayer = _root, Marker = false, StartAt = PadStartAt, CanFocus = PadInTopPanel };
            _zResults = new PadZone { Id = "results", Area = _root, Items = PadResultItems, CoverLayer = _root, Marker = true, CanFocus = PadBaseFree };
            _zDeck = new PadZone { Id = "deck", Area = _root, Items = PadDeckItems, CoverLayer = _root, Marker = true, CanFocus = PadBaseFree };
            PadFocus.Zones(_root,
                _zModal, _zResults, _zDeck,
                new PadZone { Id = "top", Area = _root, Items = () => PadPartItems(PadPart.Top), CoverLayer = _root, Marker = false, CanFocus = PadBaseFree },
                new PadZone { Id = "search", Area = _root, Items = () => PadPartItems(PadPart.Search), CoverLayer = _root, Marker = false, CanFocus = PadBaseFree },
                new PadZone { Id = "panel", Area = _root, Items = () => PadPartItems(PadPart.Panel), CoverLayer = _root, Marker = false, CanFocus = PadBaseFree },
                new PadZone { Id = "middle", Area = _root, Items = () => PadPartItems(PadPart.Middle), CoverLayer = _root, Marker = false, CanFocus = PadBaseFree });
            _pad = new EditorPad(this, _root);
            PadFocus.Register(_pad);
            PadFocus.Register(_padFind = new FindPad(this)); // Find in packs (C4c, editor.find): its B
            _padSpanFn ??= () => PadSpan() ?? _padSpanPrev?.Invoke();
            PadFocus.KeepFrameWhileTyping(_root); // typing into a field the frame gave the keyboard keeps the frame (only here)
            PadFocus.StickScrollsOwn(_root); // the right stick scrolls the card text (DeckEditor.Focus Wheel), not the framed item's view too
        }

        /// <summary>
        /// The screen the resolver names while the editor is open (DuelController.Pad): the editor with the frame and the marker;
        /// Find in packs (C4c) as a Frame screen over the panel's own buttons (the Card Trader's question in it too; its root is
        /// remade by a buy or a trade, so it is read live). The Album over the editor names itself (AlbumScreen, a source asked
        /// before the editor); the shop's question and opening over Find in packs are the shop's (the resolver's rules below).
        /// </summary>
        public PadScreen PadScreenNow()
        {
            if (!Mutant("find"))
            {
                if (_find.Root is RectTransform find && AlbumScreen.DebugPadMutant != "a:find") return new PadScreen(FindPadId, PadKind.Frame, find);
                if (_find.IsOpen || BuyingLately) return PadScreen.Pointer(FindPadId);
            }
            return new PadScreen("editor", PadKind.FrameMarker, _root);
        }

        private const string FindPadId = "editor.find";

        /// <summary>
        /// Find in packs in the Highlight style (C4c): B closes the panel (one level; the Trader's question reads its own B and
        /// cancels), always B's, so it never reaches the editor's Back nor the duel's prompt. A and the d-pad are the frame's.
        /// </summary>
        private sealed class FindPad : IPadScreen
        {
            private readonly DeckEditor _editor;
            public FindPad(DeckEditor editor) { _editor = editor; }
            /// <summary>The panel's root now (null while shut: then no screen's root matches it).</summary>
            public RectTransform Owner => _editor._find.Root!;
            public bool PadMove(Vector2Int dir, bool repeat) => false;
            public bool PadButton(PadAction action)
            {
                if (action != PadAction.Back || Picker.AnyOpen) return false;
                if (KeyConfirm.AnyOpen || _editor.BuyingLately) return true;
                _editor.CloseFindPanel();
                return true;
            }
            public string? PadLegend => ControllerBindings.Cached("editor.find", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  close  ·  D-pad  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
        }

        /// <summary>The editor opened: the frame starts on the card the editor focused (the first result), not where it was last time.</summary>
        private void PadOpened()
        {
            _deckMenuPending = null;
            _padLastResultKey = _padLastDeckKey = null;
            _padGridsStale = true;
            _padPanels.Clear();
            _padTopSeen = null;
            _padStartWanted = false;
            _padReturnKey = null;
            // (No pending key in PadFocus: the next frame the frame drives the editor it goes to the start, PadUpdate. Review finding 8.)
            _padOpenStart = !Mutant("openstart");
        }

        // ---- The open panel (a modal: the frame is trapped in it) --------------------------------------------------------

        /// <summary>
        /// The panel over the editor the frame is trapped in, in the order B closes them (BackOne): the leave question, the
        /// Delete / Clear question, the name dialog, the label dialog, the name menu, the Import / Export menu, the ban menu,
        /// Save's bar, the reading view, the deck list, the test hand, More. Null: none.
        /// </summary>
        private RectTransform? PadModalRoot()
        {
            if (Mutant("trap")) return null;
            if (_leaveDialog != null) return _leaveDialog;
            if (_question != null) return _question;
            if (_nameDialog != null) return _nameDialog;
            if (_labelDialog != null) return _labelDialog;
            if (_nameMenu != null) return _nameMenu;
            if (_filesMenu != null && !Mutant("files:notrap")) return _filesMenu;
            if (_banMenu != null) return _banMenu;
            if (_savePrompt != null) return _savePrompt;
            if (_reading != null) return _reading;
            if (_browser != null) return _browser;
            if (_handOverlay != null && _handOverlay.gameObject.activeSelf) return _handOverlay;
            if (MoreOpen) return _more;
            return null;
        }

        /// <summary>An item of the panel on top now (one under a panel opened over it isn't).</summary>
        private bool PadInTopPanel(RectTransform rt) => Mutant("stack") || (PadModalRoot() is RectTransform top && rt.IsChildOf(top));

        /// <summary>The base screen's items may have the focus: no panel is open over them.</summary>
        private bool PadBaseFree(RectTransform _) => PadModalRoot() == null;

        private List<(string key, RectTransform rt)> PadModalItems()
        {
            var modal = PadModalRoot();
            if (modal == null) { _padModal.Clear(); return _padModal; }
            if (!PadFind(modal)) return _padModal;
            _padModal.Clear();
            for (int i = 0; i < _padFound.Count; i++)
            {
                var rt = _padFound[i];
                // A click-catcher over the whole screen (a menu's "click outside closes") is no item.
                var size = rt.rect.size;
                if (size.x > 1200 && size.y > 700) continue;
                _padModal.Add((PlaceKey(rt, "m:"), rt));
            }
            return _padModal;
        }

        /// <summary>Where the focus starts: in a panel, its own start (the leave question's Cancel); else the editor's focused card, else the first result, else the search box.</summary>
        private RectTransform? PadStartAt()
        {
            var modal = PadModalRoot();
            if (modal != null) return modal == _leaveDialog && !Mutant("cancel") ? LeaveCancel() : modal == _question ? QuestionStart() : null;
            return PadEditorFocusView() ?? (_resultViews.Count > 0 && _resultViews[0].view != null ? (RectTransform)_resultViews[0].view.transform : (RectTransform)_searchField.transform);
        }

        private RectTransform? LeaveCancel()
        {
            if (_leaveDialog == null) return null;
            foreach (var b in _leaveDialog.GetComponentsInChildren<Button>())
                if (b.GetComponentInChildren<Text>() is Text t && t.text == "Cancel") return (RectTransform)b.transform;
            return null;
        }

        // ---- The grids -------------------------------------------------------------------------------------------------

        private List<(string key, RectTransform rt)> PadResultItems()
        {
            if (PadModalRoot() != null) return PadNone;
            if (_padGridsStale) PadListGrids();
            return _padResults;
        }

        private List<(string key, RectTransform rt)> PadDeckItems()
        {
            if (PadModalRoot() != null) return PadNone;
            if (_padGridsStale) PadListGrids();
            return _padDeck;
        }

        /// <summary>Lists the grids' cards with their keys, once a redraw (the keys are made once per card and copy).</summary>
        private void PadListGrids()
        {
            _padGridsStale = false;
            _padResults.Clear();
            _padDeck.Clear();
            foreach (var r in _resultViews)
                if (r.view != null) _padResults.Add((Mutant("keyplace") ? "r@" + _padResults.Count : ResultKey(r.key), (RectTransform)r.view.transform));
            foreach (var d in _deckViews)
            {
                if (d.view == null) continue;
                var list = Section(_deck, d.section);
                if (d.index < 0 || d.index >= list.Count) continue;
                _padDeck.Add((Mutant("keyplace") ? $"d{(int)d.section}@{d.index}" : DeckKey(d.section, Key(list[d.index]), CopyOrdinal(list, d.index)), (RectTransform)d.view.transform));
            }
        }

        private string ResultKey(uint key)
        {
            if (!_padResultKeys.TryGetValue(key, out var s)) _padResultKeys[key] = s = "r:" + key;
            return s;
        }

        private string DeckKey(DeckSection section, uint key, int copy)
        {
            long id = ((long)section << 48) | ((long)copy << 32) | key;
            if (!_padDeckKeys.TryGetValue(id, out var s)) _padDeckKeys[id] = s = $"d{(int)section}:{key}:{copy}";
            return s;
        }

        /// <summary>A result tile's slot on the page, or -1.</summary>
        private int PadResultSlot(RectTransform? rt)
        {
            if (rt == null) return -1;
            for (int i = 0; i < _resultViews.Count; i++)
                if (_resultViews[i].view != null && _resultViews[i].view.transform == rt) return i;
            return -1;
        }

        /// <summary>A deck card's entry in the drawn views, or -1.</summary>
        private int PadDeckEntry(RectTransform? rt)
        {
            if (rt == null) return -1;
            for (int i = 0; i < _deckViews.Count; i++)
                if (_deckViews[i].view != null && _deckViews[i].view.transform == rt) return i;
            return -1;
        }

        private RectTransform? PadDeckView(DeckSection section, int index)
        {
            for (int i = 0; i < _deckViews.Count; i++)
                if (_deckViews[i].section == section && _deckViews[i].index == index && _deckViews[i].view != null) return (RectTransform)_deckViews[i].view.transform;
            return null;
        }

        private RectTransform? PadResultView(uint key)
        {
            for (int i = 0; i < _resultViews.Count; i++)
                if (_resultViews[i].key == key && _resultViews[i].view != null) return (RectTransform)_resultViews[i].view.transform;
            return null;
        }

        /// <summary>The view the editor's own focus is on (a result on this page, a deck copy), or null.</summary>
        private RectTransform? PadEditorFocusView()
        {
            if (_focusZone == FocusZone.Results) return PadResultView(_focusBase);
            if (_focusZone == FocusZone.Deck) { int slot = FocusedSlot(); return slot >= 0 ? PadDeckView(_focusSection, slot) : null; }
            return null;
        }

        // ---- The rest of the editor: its clickables, by where they sit -------------------------------------------------

        private static readonly List<MonoBehaviour> PadBehaviours = new List<MonoBehaviour>();
        private static readonly List<RaycastResult> PadHits = new List<RaycastResult>();
        private static PointerEventData? _padProbe;
        private readonly List<RectTransform> _padFound = new List<RectTransform>();
        private int _padFoundFrame = -1, _padFoundVersion = -1;
        private Transform? _padFoundUnder;

        /// <summary>For checks (the allocation row): the clickables are found afresh on the next look, as on a new frame.</summary>
        public void DebugPadForget() => _padFoundFrame = -1;

        /// <summary>
        /// The clickables under a part of the editor that the pointer could click now (a click handler or an interactable
        /// Selectable, the topmost thing at its centre, on screen; the grids' cards left out), as ClickTargets finds them but
        /// without its search of every graphic: nothing is made (review finding 4). Once a frame, and again after a press
        /// (ClickTargets.Version). False: nothing new (the list as it was).
        /// </summary>
        private bool PadFind(Transform under)
        {
            if (_padFoundFrame == Time.frameCount && _padFoundUnder == under && _padFoundVersion == ClickTargets.Version) return false;
            _padFoundFrame = Time.frameCount;
            _padFoundUnder = under;
            _padFoundVersion = ClickTargets.Version;
            _padFound.Clear();
            var events = EventSystem.current;
            if (events == null) return true;
            if (_padProbe == null || _padProbe.currentInputModule != events.currentInputModule) _padProbe = new PointerEventData(events);
            for (int c = 0; c < under.childCount; c++)
            {
                var child = under.GetChild(c);
                if (!child.gameObject.activeInHierarchy || child == _resultsLayer || child == _cardsLayer) continue;
                child.GetComponentsInChildren(false, PadBehaviours);
                for (int i = 0; i < PadBehaviours.Count; i++)
                {
                    var mb = PadBehaviours[i];
                    if (mb == null || !mb.isActiveAndEnabled) continue;
                    if (mb is Selectable selectable) { if (!selectable.IsInteractable()) continue; }
                    else if (!(mb is IPointerClickHandler)) continue;
                    if (!(mb.transform is RectTransform rt) || _padFound.Contains(rt)) continue;
                    Vector2 at = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                    if (at.x < 0 || at.y < 0 || at.x > Screen.width || at.y > Screen.height) continue;
                    _padProbe.position = at;
                    PadHits.Clear();
                    events.RaycastAll(_padProbe, PadHits);
                    if (PadHits.Count == 0 || !PadHits[0].gameObject.transform.IsChildOf(rt)) continue;
                    _padFound.Add(rt);
                }
            }
            PadBehaviours.Clear();
            PadHits.Clear();
            return true;
        }

        /// <summary>The base screen's clickables sorted into its parts (top bar, search, left panel, middle), once a look.</summary>
        private void PadParts()
        {
            if (!PadFind(_root)) return;
            _padTop.Clear(); _padSearch.Clear(); _padPanel.Clear(); _padMiddle.Clear();
            var r = _root.rect;
            for (int i = 0; i < _padFound.Count; i++)
            {
                var rt = _padFound[i];
                var local = _root.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
                float x = local.x - r.xMin, y = r.yMax - local.y;
                if (x < 400) _padPanel.Add((PlaceKey(rt, "p:"), rt));
                else if (x >= 1400) _padSearch.Add((PlaceKey(rt, "s:"), rt));
                else if (y < 138) _padTop.Add((PlaceKey(rt, "t:"), rt)); // the bar's two rows and the context row's ban list box
                else _padMiddle.Add((PlaceKey(rt, "x:"), rt));
            }
        }

        /// <summary>The clickables of one part of the editor now (none while a panel is open over it).</summary>
        private List<(string key, RectTransform rt)> PadPartItems(PadPart part)
        {
            if (PadModalRoot() != null) return PadNone;
            PadParts();
            return part == PadPart.Top ? _padTop : part == PadPart.Search ? _padSearch : part == PadPart.Panel ? _padPanel : _padMiddle;
        }

        /// <summary>
        /// A found thing's key: a text field by its hint; a thing named "#&lt;id&gt;" (the bar's buttons, the ▼ name menu, the ban
        /// list box) by that id, wherever it sits (EDITOR-REDESIGN-SPEC 6.2); else where it sits in the layout (8 px steps).
        /// Made once per object.
        /// </summary>
        private string PlaceKey(RectTransform rt, string prefix)
        {
            if (_padPlaceKeys.TryGetValue(rt, out var key)) return key;
            if (_padPlaceKeys.Count > 600) _padPlaceKeys.Clear();
            if (rt.TryGetComponent<InputField>(out var field) && field.placeholder is Text hint && hint.text.Length > 0) key = prefix + "field:" + hint.text;
            else if (rt.name.Length > 1 && rt.name[0] == '#') key = prefix + rt.name.Substring(1);
            else
            {
                var local = _root.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
                var r = _root.rect;
                key = $"{prefix}{Mathf.RoundToInt((local.x - r.xMin) / 8f)},{Mathf.RoundToInt((r.yMax - local.y) / 8f)}";
            }
            _padPlaceKeys[rt] = key;
            return key;
        }

        // ---- Each frame (Update) ------------------------------------------------------------------------------------------

        private bool _padRingHidden, _padWasDriving;
        /// <summary>The frame was on the bot test's Cancel (p:cancel) the frame before.</summary>
        private bool _padOnCancel;
        private RectTransform? _padSyncedView;
        private (FocusZone zone, uint key, DeckSection section, int copy) _padSeen;
        private string? _padLastResultKey, _padLastDeckKey;
        /// <summary>A Deck menu row picked, run once the editor is back in front with the frame on its item.</summary>
        private string? _deckMenuPending;
        private int _deckMenuWait;
        /// <summary>The panels open over the editor, bottom first, each with the key of the item that opened it (review finding 1).</summary>
        private readonly List<(RectTransform root, string opener, string? fallback)> _padPanels = new List<(RectTransform, string, string?)>();
        /// <summary>
        /// Where the frame goes when a closed panel's opener is no item any more: the ban list menu's is the ban list box (t:banlist).
        /// Its opener can go with the pick: "No ban list ▼" (x:legal) acts only while no list is picked (EDITOR-REDESIGN-SPEC 6.3).
        /// </summary>
        private string? _padReturnFallback;
        private RectTransform? _padTopSeen;
        /// <summary>The frame's key the last frame nothing opened or closed (a panel's opener).</summary>
        private string _padKeyBefore = "";
        /// <summary>The frame goes to the top panel's start (it just opened, or the pad woke over it), or to the editor's start (it opened).</summary>
        private bool _padStartWanted, _padOpenStart;
        /// <summary>The frame goes back to this key (the opener of a panel that closed).</summary>
        private string? _padReturnKey;
        private int _padTries;
        /// <summary>For checks: what the editor's pad path did on its own lately (a panel's start, a return, the frame following).</summary>
        public readonly List<string> DebugPadEvents = new List<string>();
        private void PadEvent(string what) { DebugPadEvents.Add(what); if (DebugPadEvents.Count > 12) DebugPadEvents.RemoveAt(0); }

        /// <summary>
        /// Each frame while the editor is open: its hint line (the pad's while the style covers it, the pointer's otherwise; never
        /// while a Picker holds the strip), the strip's place, the white ring hidden while the frame drives, the panels over the
        /// editor (a new one takes the frame to its start, a closed one gives it back to its opener), the editor's focus following
        /// the frame and the frame following the editor's focus while it's on a card, and a Deck menu row waiting to run.
        /// Makes nothing while nothing changes.
        /// </summary>
        private void PadUpdate()
        {
            // (A Picker over the editor holds the strip with its own words, set by Picker.Open: never written over. Finding 2.)
            if (!Picker.AnyOpen || Mutant("pickerlegend"))
            {
                var legend = PadFocus.Owns && !Mutant("cursorlegend") ? null : _cursorLegend;
                if (Mutant("cursorlegend") && PadSettings.Style == PadStyle.Cursor) legend = null;
                if (!ReferenceEquals(ControllerSupport.Legend, legend)) ControllerSupport.Legend = legend;
            }
            if (_padSpanFn != null && ControllerSupport.LegendSpan != _padSpanFn)
            {
                _padSpanPrev = ControllerSupport.LegendSpan;
                ControllerSupport.LegendSpan = _padSpanFn;
            }
            bool marker = !Mutant("marker");
            if (_zResults.Marker != marker) _zResults.Marker = _zDeck.Marker = marker;
            bool hide = PadHidesRing();
            if (hide != _padRingHidden) { _padRingHidden = hide; ShowRing(); }
            bool driving = PadDrivingEditor;
            var cur = driving ? PadFocus.Current : null;
            // The bot test's Cancel was framed (EDITOR-REDESIGN-SPEC 4.10): when it hides under the frame, the frame goes to Play.
            bool wasOnCancel = _padOnCancel;
            _padOnCancel = driving && PadFocus.DebugCurrentKey == "p:cancel";
            if (cur != null && ReferenceEquals(PadModalRoot(), _padTopSeen) && !_padStartWanted && _padReturnKey == null) _padKeyBefore = PadFocus.DebugCurrentKey;
            bool wake = driving && !_padWasDriving;
            if (wake && Mutant("wake") && _resultViews.Count > 0 && _resultViews[_resultViews.Count - 1].view != null)
                PadFocus.FocusIfItem((RectTransform)_resultViews[_resultViews.Count - 1].view.transform);
            _padWasDriving = driving;
            PadRunMenuRow(driving);
            var top = PadModalRoot();
            bool changed = PadPanelsChanged(top);
            // The pad picked up over a panel the mouse or the keys opened: the panel's start, not the thing nearest the mouse (finding 7).
            if (wake && top != null && (cur == null || !cur.IsChildOf(top)) && !Mutant("wakestart")) { _padStartWanted = true; _padTries = 0; }
            var seen = (_focusZone, _focusBase, _focusSection, _focusCopy);
            if (!driving)
            {
                _padSeen = seen;
                _padSyncedView = null;
                return;
            }
            if (_padOpenStart || _padStartWanted || _padReturnKey != null)
            {
                RectTransform? to = _padOpenStart ? (top == null ? PadStartAt() : null) : _padStartWanted ? PadPanelStart(top) : PadFindKey(_padReturnKey!);
                // The opener is gone (a pick turned the Legal chip off): after two looks (a redraw may list it again), its fallback.
                if (to == null && !_padOpenStart && !_padStartWanted && _padTries >= 2 && _padReturnFallback != null)
                    to = PadFindKey(_padReturnFallback);
                if (to != null || ++_padTries > 30)
                {
                    if (to != null) PadFocus.FocusOn(to);
                    PadEvent($"{(_padOpenStart ? "open start" : _padStartWanted ? "panel start" : "return to " + _padReturnKey)}: {(to != null ? to.name : "gave up")}");
                    _padOpenStart = _padStartWanted = false;
                    _padReturnKey = null;
                    _padReturnFallback = null;
                    _padTries = 0;
                    _padSyncedView = to;
                    if (to != null) PadSyncEditorTo(to);
                }
                _padSeen = (_focusZone, _focusBase, _focusSection, _focusCopy);
                return;
            }
            if (changed) { _padSeen = seen; return; }
            if (wasOnCancel && !_padOnCancel && top == null && PadFindKey("p:cancel") == null && PadFindKey("p:play") is RectTransform play)
            {
                PadEvent("Cancel hid: to Play");
                PadFocus.FocusOn(play);
                _padSyncedView = play;
                _padOnCancel = false;
                return;
            }
            // The editor moved its focus (a search's Enter, a removal by the keys): the frame follows only from a card (or from
            // nothing): a frame on a button stays on it (finding 3).
            if (seen != _padSeen)
            {
                _padSeen = seen;
                bool fromCard = cur == null || !cur.gameObject.activeInHierarchy || PadResultSlot(cur) >= 0 || PadDeckEntry(cur) >= 0;
                if ((fromCard || Mutant("followall")) && PadEditorFocusView() is RectTransform target && target != cur)
                {
                    PadEvent($"followed the editor's focus ({_focusZone} {_focusBase})");
                    PadFocus.FocusOn(target);
                    _padSyncedView = target;
                    return;
                }
            }
            if (cur == _padSyncedView) return;
            _padSyncedView = cur;
            // The frame moved onto a card: the editor's focus follows (the left panel shows it), not "viewed".
            PadSyncEditorTo(cur);
        }

        /// <summary>
        /// The panels over the editor changed (one opened, one or more closed): a new one is remembered with the frame's key before
        /// it (or with the opener of one that closed as it opened, the leave question's Save opening Save's bar); a closed one
        /// sends the frame back to its opener. False: as they were.
        /// </summary>
        private bool PadPanelsChanged(RectTransform? top)
        {
            // (By reference: a panel that was destroyed compares equal to null with Unity's ==, so its closing would go unseen.)
            if (ReferenceEquals(top, _padTopSeen)) return false;
            int topAt = -1;
            for (int i = 0; i < _padPanels.Count; i++) if (top != null && ReferenceEquals(_padPanels[i].root, top)) topAt = i;
            string? back = null;
            for (int i = _padPanels.Count - 1; i >= 0; i--)
            {
                var e = _padPanels[i];
                bool dead = e.root == null || !e.root.gameObject.activeInHierarchy;
                if (!dead && (topAt < 0 || i <= topAt)) continue;
                back = e.opener;
                _padReturnFallback = e.fallback;
                _padPanels.RemoveAt(i);
            }
            PadEvent($"panels: top {(top != null ? top.name : "none")}, opener back {back ?? "-"}, before {_padKeyBefore}");
            if (top != null && topAt < 0)
            {
                _padPanels.Add((top, back ?? _padKeyBefore, ReferenceEquals(top, _banMenu) ? "t:banlist" : null));
                _padStartWanted = !Mutant("panelstart") && !(Mutant("stack") && _padPanels.Count > 1);
                _padReturnKey = null;
            }
            else if (back != null && !Mutant("return"))
            {
                _padReturnKey = back;
                _padStartWanted = false;
            }
            _padTries = 0;
            _padTopSeen = top;
            return true;
        }

        /// <summary>A panel's start: the leave question's Cancel; else its first clickable in reading order.</summary>
        private RectTransform? PadPanelStart(RectTransform? top)
        {
            if (top == null) return null;
            if (top == _leaveDialog && !Mutant("cancel")) return LeaveCancel();
            if (top == _question) return QuestionStart(); // the Delete / Clear question starts on Cancel too
            RectTransform? first = null;
            Vector2 at = default;
            var items = PadModalItems();
            for (int i = 0; i < items.Count; i++)
            {
                var rt = items[i].rt;
                Vector2 c = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                if (first == null || c.y > at.y + 8 || (Mathf.Abs(c.y - at.y) <= 8 && c.x < at.x)) { first = rt; at = c; }
            }
            return first;
        }

        /// <summary>The item with a key now (the top panel's while one is open, else the grids' and the parts'), or null.</summary>
        private RectTransform? PadFindKey(string key)
        {
            if (PadModalRoot() != null) return Find(PadModalItems());
            return Find(PadResultItems()) ?? Find(PadDeckItems()) ?? Find(PadPartItems(PadPart.Top)) ?? Find(PadPartItems(PadPart.Search))
                   ?? Find(PadPartItems(PadPart.Panel)) ?? Find(PadPartItems(PadPart.Middle));
            RectTransform? Find(List<(string key, RectTransform rt)> list)
            {
                for (int i = 0; i < list.Count; i++) if (list[i].key == key) return list[i].rt;
                return null;
            }
        }

        /// <summary>For checks (the allocation row): the editor's focus doesn't follow the frame, so a step's pad path is measured without the detail redraw.</summary>
        internal bool DebugPadNoSync;

        /// <summary>The editor's focus on the card a view shows (a result or a deck copy); the last card of each grid remembered (LT / RT).</summary>
        private void PadSyncEditorTo(RectTransform? view)
        {
            if (view == null || DebugPadNoSync) return;
            int slot = PadResultSlot(view);
            if (slot >= 0)
            {
                var key = _resultViews[slot].key;
                _padLastResultKey = ResultKey(key);
                if (!Mutant("panel") && !(_focusZone == FocusZone.Results && _focusBase == key))
                {
                    var first = _page * ResultsPerPage + slot;
                    if (first < _results.Count) FocusResult(_results[first], viewed: false);
                }
            }
            else if (PadDeckEntry(view) is int at && at >= 0)
            {
                var d = _deckViews[at];
                var list = Section(_deck, d.section);
                if (d.index < list.Count) _padLastDeckKey = DeckKey(d.section, Key(list[d.index]), CopyOrdinal(list, d.index));
                if (!Mutant("panel") && FocusedSlot() != d.index | _focusSection != d.section | _focusZone != FocusZone.Deck) FocusDeck(d.section, d.index, viewed: false);
            }
            else return;
            _padSeen = (_focusZone, _focusBase, _focusSection, _focusCopy);
        }

        /// <summary>The frame onto a view now, and the editor's focus with it.</summary>
        private bool PadFocusView(RectTransform? view)
        {
            if (view == null || !PadFocus.FocusIfItem(view)) return false;
            _padSyncedView = view;
            PadSyncEditorTo(view);
            return true;
        }

        // ---- Moves --------------------------------------------------------------------------------------------------------

        private static readonly DeckSection[] PadSections = { DeckSection.Main, DeckSection.Extra, DeckSection.Side };

        /// <summary>
        /// The grids' own moves: the results' 5 x 5 by slot, the deck's rows by DeckStep (Main, Extra and Side as one zone,
        /// a column kept from section to section). At a grid's edge a fresh press goes out to the nearest thing that way in
        /// another zone; held, it stops. A text field with the keyboard lets it go first. False: PadFocus' own search.
        /// </summary>
        private bool PadMove(Vector2Int dir, bool repeat)
        {
            if (Typing()) { PadLeaveField(); return false; }
            if (PadModalRoot() != null) return false;
            var cur = PadFocus.Current;
            if (cur == null) return false;
            int slot = PadResultSlot(cur);
            if (slot >= 0)
            {
                int col = slot % ResultColumns, to = -1;
                if (dir.x != 0) { if (col + dir.x >= 0 && col + dir.x < ResultColumns) to = slot + dir.x; }
                else to = slot - dir.y * ResultColumns;
                if (to >= 0 && to < _resultViews.Count && _resultViews[to].view != null) { PadFocusView((RectTransform)_resultViews[to].view.transform); return true; }
                return repeat || PadExit(cur, dir, results: true);
            }
            int at = PadDeckEntry(cur);
            if (at >= 0)
            {
                var section = _deckViews[at].section;
                int index = _deckViews[at].index, count = Section(_deck, section).Count;
                if (dir.x != 0)
                {
                    int to = index + dir.x;
                    // Left / Right keep to the row: rows hold PerRow tiles, which differ by section and deck size (EDITOR-REDESIGN-SPEC 4.1).
                    int perRow = PerRow(section, count);
                    if (to >= 0 && to < count && to / perRow == index / perRow && PadDeckView(section, to) is RectTransform next) { PadFocusView(next); return true; }
                    return repeat || PadExit(cur, dir, results: false);
                }
                var (s2, i2) = DeckStep(section, index, 0, -dir.y);
                if ((s2 != section || i2 != index) && PadDeckView(s2, i2) is RectTransform step) { PadFocusView(step); return true; }
                return repeat || PadExit(cur, dir, results: false);
            }
            // The bar: Left / Right keep to the row (EDITOR-REDESIGN-SPEC 6.3), past the dimmed slots (Test hand's Right is Clear deck in
            // free play, not New on the row above); at the row's end, the usual move. (JAK-87 stage 1; the S1-12b row.)
            if (dir.x != 0 && !Mutant("barrow")) return PadAlongRow(cur, dir.x, repeat);
            return false;
        }

        /// <summary>The nearest item of the top part on <paramref name="cur"/>'s row that way, framed; at the row's end true (stay) for a held move, false for a fresh press (the usual move).</summary>
        private bool PadAlongRow(RectTransform cur, int dx, bool repeat)
        {
            var top = PadPartItems(PadPart.Top);
            bool inTop = false;
            for (int i = 0; i < top.Count && !inTop; i++) inTop = top[i].rt == cur;
            if (!inTop) return false;
            var from = (Vector2)RectTransformUtility.WorldToScreenPoint(null, cur.TransformPoint(cur.rect.center));
            float half = cur.rect.height * cur.lossyScale.y * 0.4f;
            RectTransform? best = null;
            float bestAlong = float.MaxValue;
            for (int i = 0; i < top.Count; i++)
            {
                var rt = top[i].rt;
                if (rt == null || rt == cur || !rt.gameObject.activeInHierarchy) continue;
                var c = (Vector2)RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                float along = (c.x - from.x) * dx;
                if (along > 1f && Mathf.Abs(c.y - from.y) <= half && along < bestAlong) { bestAlong = along; best = rt; }
            }
            // At the row's end a held move stays put (as the grids stop at their edges); a fresh press leaves the usual way.
            // A fresh press leaves the bar that way (the search column, the grids, the middle), never to the other bar row.
            if (best == null) return repeat && !Mutant("barrow:hold") || PadExit(cur, new Vector2Int(dx, 0), results: false, fromBar: true);
            return PadFocusView(best);
        }

        /// <summary>Out of a grid at its edge: the best thing that way in the other zones (a 45 degree cone first, then the half-plane), on screen.</summary>
        private bool PadExit(RectTransform cur, Vector2Int dir, bool results, bool fromBar = false)
        {
            var from = (Vector2)RectTransformUtility.WorldToScreenPoint(null, cur.TransformPoint(cur.rect.center));
            var d = new Vector2(dir.x, dir.y);
            RectTransform? best = null, wide = null;
            float bestScore = float.MaxValue, wideScore = float.MaxValue;
            void Look(List<(string key, RectTransform rt)> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var rt = list[i].rt;
                    if (rt == null || rt == cur || !rt.gameObject.activeInHierarchy) continue;
                    var c = (Vector2)RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                    if (c.x < 0 || c.y < 0 || c.x > Screen.width || c.y > Screen.height) continue;
                    var o = c - from;
                    float along = Vector2.Dot(o, d), across = Mathf.Abs(o.x * d.y - o.y * d.x);
                    if (along < 12f) continue;
                    float score = along + 2.5f * across;
                    if (across <= along) { if (score < bestScore) { bestScore = score; best = rt; } }
                    else if (score < wideScore) { wideScore = score; wide = rt; }
                }
            }
            Look(results ? PadDeckItems() : PadResultItems());
            if (fromBar) Look(PadDeckItems()); // (off the bar's row end: the bar's own rows are not that way)
            else Look(PadPartItems(PadPart.Top));
            Look(PadPartItems(PadPart.Search));
            Look(PadPartItems(PadPart.Panel));
            Look(PadPartItems(PadPart.Middle));
            var to = best ?? wide;
            if (to != null) PadFocus.FocusIfItem(to);
            return true; // (nothing that way: the frame stays; the grid's own cards are never searched past its edge)
        }

        // ---- Buttons ------------------------------------------------------------------------------------------------------

        /// <summary>The frame's text field (the search box, the deck name, the label, Archetype, a save-as name), or null.</summary>
        private static InputField? PadField(RectTransform? rt) => rt != null && rt.TryGetComponent<InputField>(out var f) ? f : null;

        /// <summary>A gives the framed field the keyboard (a physical keyboard types into it as before).</summary>
        private void PadTakeField(InputField field)
        {
            if (Mutant("field")) return;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(field.gameObject);
            field.ActivateInputField();
        }

        /// <summary>B or a move: the field the keyboard is in lets it go (its text stays).</summary>
        private static void PadLeaveField()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.TryGetComponent<InputField>(out var field)) field.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null!);
        }

        private bool PadButton(PadAction action)
        {
            var cur = PadFocus.Current;
            bool typing = Typing();
            if (typing)
            {
                // The field has the keyboard: B leaves it; nothing else acts (A, X, Y, Start are no letters).
                if (action == PadAction.Back) { if (!Mutant("leavefield")) PadLeaveField(); return true; }
                return action != PadAction.PagePrev && action != PadAction.PageNext && action != PadAction.Terms;
            }
            var modal = PadModalRoot();
            int slot = modal == null ? PadResultSlot(cur) : -1, entry = modal == null ? PadDeckEntry(cur) : -1;
            // A panel open: Y, LB / RB and View act on nothing under it (the editor's handlers check only their own Modal); View
            // still closes the More panel, whose button it is. Finding 5.
            if (modal != null && !Mutant("swallow"))
            {
                if (action == PadAction.Extra || action == PadAction.PagePrev || action == PadAction.PageNext) return true;
                if (action == PadAction.Terms) return modal != _more;
            }
            switch (action)
            {
                case PadAction.Select:
                    if (PadField(cur) is InputField field) { PadTakeField(field); return true; }
                    if (slot >= 0) { if (!Mutant("add")) { PadSyncEditorTo(cur); KeyAdd(); } return true; }
                    if (entry >= 0) { if (!Mutant("remove")) PadRemove(entry); return true; }
                    return false; // a click (the virtual mouse) on the framed button
                case PadAction.RightClick:
                    if (slot >= 0) { if (!Mutant("side")) { PadSyncEditorTo(cur); KeySide(); } return true; }
                    if (entry >= 0) { if (!Mutant("side")) PadMoveSection(entry); return true; }
                    return false;
                case PadAction.Extra:
                    if (slot >= 0 || entry >= 0) { if (!Mutant("fav")) { PadSyncEditorTo(cur); ToggleFavorite(); } return true; }
                    return false; // Y elsewhere: the card on the left's favourite, as before (ControllerFavorite)
                case PadAction.Back:
                    return Mutant("back") && modal != null; // B: the top thing closes, else Back (DuelController's ControllerBack, BackOne)
                case PadAction.Pause:
                    if (modal == null && !Picker.AnyOpen && !Mutant("menu")) OpenDeckMenu();
                    return true;
                case PadAction.Ask:
                    if (modal == null && !Mutant("jump")) PadJump(results: true);
                    return true;
                case PadAction.CheckField:
                    if (modal == null && !Mutant("jump")) PadJump(results: false);
                    return true;
                case PadAction.Reader:
                    if (Mutant("reader")) return true;
                    if (_reading != null) { CloseReading(); return true; }
                    if (modal != null) return true;
                    if (slot >= 0 || entry >= 0) PadSyncEditorTo(cur);
                    if ((slot >= 0 || entry >= 0 || _selected != null) && _selected is CardInfo info) ShowReading(info);
                    return true;
                default:
                    return false; // LB / RB page the results, View opens More (as in the Cursor style)
            }
        }

        /// <summary>A on a deck copy: it comes out (KeyRemove), and the frame lands as E.9 says (<see cref="PadLand"/>).</summary>
        private void PadRemove(int entry)
        {
            var d = _deckViews[entry];
            var list = Section(_deck, d.section);
            if (d.index >= list.Count) return;
            uint key = Key(list[d.index]);
            int copy = CopyOrdinal(list, d.index), before = list.Count;
            FocusDeck(d.section, d.index, viewed: false);
            KeyRemove();
            if (Section(_deck, d.section).Count < before && !Mutant("land")) PadLand(d.section, d.index, key, copy);
        }

        /// <summary>X on a deck copy: Main ↔ Side (KeySide); the frame goes with the card.</summary>
        private void PadMoveSection(int entry)
        {
            var d = _deckViews[entry];
            FocusDeck(d.section, d.index, viewed: false);
            KeySide();
            if (PadEditorFocusView() is RectTransform moved) { PadFocus.FocusOn(moved); _padSyncedView = moved; }
            _padSeen = (_focusZone, _focusBase, _focusSection, _focusCopy);
        }

        /// <summary>
        /// Where the frame goes when the copy it was on left the deck (E.9): the next copy of that card in the section, else the
        /// card now in that slot, else the slot before, else the nearest section with cards, else the card's result tile, else
        /// the first result, else the search box. Never nowhere. The editor's focus goes with it.
        /// </summary>
        private void PadLand(DeckSection section, int index, uint key, int copy)
        {
            var target = PadLandingFor(section, index, key, copy);
            if (target == null) return;
            if (PadDeckEntry(target) is int at && at >= 0) FocusDeck(_deckViews[at].section, _deckViews[at].index, viewed: false);
            else if (PadResultSlot(target) is int r && r >= 0 && _page * ResultsPerPage + r < _results.Count) FocusResult(_results[_page * ResultsPerPage + r], viewed: false);
            PadFocus.FocusOn(target);
            _padSyncedView = target;
            _padSeen = (_focusZone, _focusBase, _focusSection, _focusCopy);
        }

        private RectTransform? PadLandingFor(DeckSection section, int index, uint key, int copy)
        {
            var list = Section(_deck, section);
            int next = SlotOf(section, key, copy);
            if (!Mutant("land1") && next >= 0 && PadDeckView(section, next) is RectTransform same) return same;
            if (!Mutant("land2") && index < list.Count && PadDeckView(section, index) is RectTransform inSlot) return inSlot;
            if (!Mutant("land3") && index - 1 >= 0 && index - 1 < list.Count && PadDeckView(section, index - 1) is RectTransform before) return before;
            // The nearest section with cards: the one beside it first (Main: Extra, Side; Extra: Main, Side; Side: Extra, Main).
            int me = Array.IndexOf(PadSections, section);
            // "The same column" across sections is the nearest x: Main's rows and Extra's differ in pitch (4.1, risk 3). The slot the
            // copy left, by the geometry of its section as it is now (grid:column, a check's mutant: the index's column, as before).
            int fromPerRow = PerRow(section, list.Count);
            float fromX = 410 + (index % fromPerRow) * TilePitch(section, list.Count).x + TileSize(section, list.Count).x / 2;
            for (int step = 1; step <= 2 && !Mutant("land4"); step++)
                foreach (int s in section == DeckSection.Extra ? new[] { me - step, me + step } : section == DeckSection.Main ? new[] { me + step } : new[] { me - step })
                {
                    if (s < 0 || s >= PadSections.Length) continue;
                    var other = Section(_deck, PadSections[s]);
                    if (other.Count == 0) continue;
                    int perRow = PerRow(PadSections[s], other.Count);
                    // Below: its first row; above: its last row, on the tile nearest in x.
                    int row = s > me ? 0 : (other.Count - 1) / perRow;
                    int slot = Mutant("grid:column") ? Mathf.Min(row * perRow + index % perRow, other.Count - 1) : NearestInRow(PadSections[s], row, fromX);
                    if (slot >= 0 && PadDeckView(PadSections[s], slot) is RectTransform near) return near;
                }
            if (!Mutant("land5") && PadResultView(key) is RectTransform tile) return tile;
            if (!Mutant("land6") && _resultViews.Count > 0 && _resultViews[0].view != null) return (RectTransform)_resultViews[0].view.transform;
            return Mutant("land7") ? null : (RectTransform)_searchField.transform;
        }

        /// <summary>LT (Results) and RT (the Deck): the card last framed there, else its first; an empty grid says so on the status line.</summary>
        private void PadJump(bool results)
        {
            if (results)
            {
                RectTransform? to = null;
                if (_padLastResultKey != null)
                    foreach (var (k, rt) in PadResultItems()) if (k == _padLastResultKey) { to = rt; break; }
                if (to == null && _resultViews.Count > 0 && _resultViews[0].view != null) to = (RectTransform)_resultViews[0].view.transform;
                if (to == null) { SetStatus("No cards to go to in the results: change the search."); return; }
                PadFocusView(to);
                return;
            }
            RectTransform? deck = null;
            if (_padLastDeckKey != null)
                foreach (var (k, rt) in PadDeckItems()) if (k == _padLastDeckKey) { deck = rt; break; }
            foreach (var s in PadSections)
            {
                if (deck != null) break;
                if (Section(_deck, s).Count > 0) deck = PadDeckView(s, 0);
            }
            if (deck == null) { SetStatus("The deck is empty: add cards from the results first."); return; }
            PadFocusView(deck);
        }

        // ---- The Deck menu (Start) ------------------------------------------------------------------------------------------

        /// <summary>
        /// Start: a short Picker without a preview, each row the toolbar's (or the shortcut's) own method. A row that can't act
        /// now is shown disabled with its reason. The row runs once the editor is back in front (the frame on its item), so a
        /// panel it opens (the test hand, Save as) traps the frame and gives it back there.
        /// </summary>
        private void OpenDeckMenu()
        {
            if (Picker.AnyOpen || !IsOpen) return;
            var items = DeckMenuItems();
            // The cursor starts on the first row that can act now, never a disabled one.
            var start = items.Find(i => i.Enabled);
            var spec = new PickerSpec { Id = "editor.deck", Title = "DECK MENU", Items = items, PreviewPane = false, Noun = "actions", StartId = Mutant("menustart") ? "" : start?.Id ?? "" };
            Picker.Open(_root, spec, id => { _deckMenuPending = id; _deckMenuWait = 0; });
        }

        /// <summary>The Deck menu's rows now (Save as… not in a capsule: DeckEditor.Capsule).</summary>
        private List<PickerItem> DeckMenuItems()
        {
            int cards = _deck.Main.Count + _deck.Extra.Count + _deck.Side.Count;
            PickerItem Row(string id, string title, bool on, string why, string right = "") =>
                new PickerItem { Id = id, Title = title, Enabled = on, DisabledWhy = on ? "" : why, Right = on ? right : why };
            var items = new List<PickerItem>
            {
                Row("undo", "Undo", _undo.Count > 0, "Nothing to undo.", _undo.Count > 0 ? _undo.Peek().what : ""),
                Row("redo", "Redo", _redo.Count > 0, "Nothing to redo.", _redo.Count > 0 ? _redo.Peek().what : ""),
                Row("sort", "Sort", cards > 0, "The deck is empty."),
                Row("clear", "Clear deck", cards > 0, "The deck is empty.", cards > 0 ? $"{cards} card{(cards == 1 ? "" : "s")} out" : ""),
                Row("hand", "Test hand", _deck.Main.Count > 0, "Add cards to the Main Deck first."),
                Row("save", "Save", true, ""),
            };
            if (!InCapsule) items.Add(Row("saveas", "Save as…", true, ""));
            return items;
        }

        /// <summary>A picked Deck menu row runs once the Picker is gone and the frame is back on its item (or after 30 frames).</summary>
        private void PadRunMenuRow(bool driving)
        {
            if (_deckMenuPending == null || Picker.AnyOpen) return;
            if (driving && PadFocus.Current == null && ++_deckMenuWait < 30) return;
            var id = _deckMenuPending;
            _deckMenuPending = null;
            DeckMenuRow(id, driving);
        }

        private void DeckMenuRow(string id, bool driving)
        {
            var cur = driving ? PadFocus.Current : null;
            // Where the frame was (a deck copy may go: Clear, Undo), to land it as a removal does.
            int entry = PadDeckEntry(cur);
            (DeckSection section, int index, uint key, int copy)? was = null;
            if (entry >= 0)
            {
                var d = _deckViews[entry];
                var list = Section(_deck, d.section);
                if (d.index < list.Count) was = (d.section, d.index, Key(list[d.index]), CopyOrdinal(list, d.index));
            }
            int resultSlot = PadResultSlot(cur);
            uint resultKey = resultSlot >= 0 ? _resultViews[resultSlot].key : 0;
            switch (id)
            {
                case "undo": Undo(); break;
                case "redo": Redo(); break;
                case "sort": SortDeck(); break;
                case "clear": AskClearDeck(); break; // asks first with 10 or more cards (DeckEditor.Question)
                case "hand": ShowTestHand(true); break;
                case "save": Save(); break;
                case "saveas": OpenNameDialog(rename: false); break; // (closed in a capsule: DeckEditor.Names)
            }
            if (!driving || Mutant("reland")) return;
            // The card the frame was on is gone from its grid: it lands as after a removal (a result: on its slot's card, else the first).
            if (was is { } w && SlotOf(w.section, w.key, w.copy) < 0) PadLand(w.section, w.index, w.key, w.copy);
            else if (was is { } k && SlotOf(k.section, k.key, k.copy) is int now && now >= 0 && PadDeckView(k.section, now) is RectTransform same) { PadFocus.FocusOn(same); _padSyncedView = same; }
            else if (resultSlot >= 0 && PadResultView(resultKey) is RectTransform tile) { PadFocus.FocusOn(tile); _padSyncedView = tile; }
        }

        // ---- The hint line --------------------------------------------------------------------------------------------------

        /// <summary>The Cursor style's hint line for the editor (set on open, PadLegend), shown while the style doesn't cover it.</summary>
        private static string? _cursorLegend;

        private enum PadContext { Result, Deck, Field, Typing, Button, Modal, Leave }
        private PadContext _legendContext = (PadContext)(-1);
        private int _legendWidth = -2, _legendVersion = -1;
        private PadFamily _legendFamily;
        private bool _legendCapsule;
        private string _legendText = "";

        private PadContext PadContextNow()
        {
            if (Typing()) return PadContext.Typing;
            var cur = PadFocus.Current;
            if (PadField(cur) != null) return PadContext.Field;
            var modal = PadModalRoot();
            if (modal != null) return modal == _leaveDialog ? PadContext.Leave : PadContext.Modal;
            if (PadResultSlot(cur) >= 0) return PadContext.Result;
            if (PadDeckEntry(cur) >= 0) return PadContext.Deck;
            return PadContext.Button;
        }

        /// <summary>
        /// The editor's hint line in the pad family's words for what the frame is on, at most seven entries; dropped from the
        /// right while it doesn't fit the strip, never the first three. Made only when the context, the strip, the buttons or
        /// the family change.
        /// </summary>
        private string PadLegendNow(PadContext? forContext = null)
        {
            var context = forContext ?? PadContextNow(); // (a given context: the checks' read of one line)
            var span = PadSpan();
            int width = span is { } sp ? Mathf.RoundToInt(sp.right - sp.left) : -1;
            if (Mutant("alloc")) _legendText = new string('x', 4);
            if (context == _legendContext && width == _legendWidth && ControllerBindings.Version == _legendVersion && PadSettings.Family == _legendFamily && InCapsule == _legendCapsule && _legendText.Length > 0)
                return _legendText;
            _legendContext = context;
            _legendWidth = width;
            _legendVersion = ControllerBindings.Version;
            _legendFamily = PadSettings.Family;
            _legendCapsule = InCapsule;
            string L(PadAction a) => ControllerBindings.Label(a);
            string jump = $"{L(PadAction.Ask)} / {L(PadAction.CheckField)}  results / deck", menu = $"{L(PadAction.Pause)}  deck menu";
            string[] entries = context switch
            {
                PadContext.Result => new[] { $"{L(PadAction.Select)}  add", $"{L(PadAction.RightClick)}  add to Side", $"{L(PadAction.Extra)}  favorite",
                    $"{L(PadAction.PagePrev)} / {L(PadAction.PageNext)}  page", jump, menu, $"{L(PadAction.Reader)}  read" },
                PadContext.Deck => new[] { $"{L(PadAction.Select)}  take out", $"{L(PadAction.RightClick)}  Main / Side", $"{L(PadAction.Extra)}  favorite",
                    jump, menu, $"{L(PadAction.Reader)}  read", $"{L(PadAction.Back)}  back" },
                PadContext.Field => new[] { $"{L(PadAction.Select)}  type (on-screen keyboard)", $"{L(PadAction.Back)}  back", "D-pad  move", menu },
                PadContext.Typing => new[] { "Typing needs a keyboard for now", $"{L(PadAction.Back)} or D-pad  leave the field" },
                PadContext.Leave => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.Back)}  cancel", "D-pad  move" },
                PadContext.Modal => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.Back)}  close", "D-pad  move", $"{L(PadAction.RightClick)}  right-click" },
                _ => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.Back)}  back", jump, menu, $"{L(PadAction.Terms)}  more filters", $"{L(PadAction.RightClick)}  right-click" },
            };
            // A capsule deck has no Side Deck and no favorites: their lines go (the actions are refused there; DeckEditor.Capsule).
            if (InCapsule) entries = Array.FindAll(entries, e => !e.Contains("Side") && !e.EndsWith("favorite"));
            var all = new List<string>(entries) { ControllerBindings.SwitchHint(PadStyle.Cursor) };
            if (all.Count > 7) all.RemoveRange(6, all.Count - 7);
            string text = string.Join("  ·  ", all);
            for (int n = all.Count; n > 3 && !ControllerSupport.FitsStrip(text); n--) text = string.Join("  ·  ", all.GetRange(0, n - 1));
            _legendText = text;
            return text;
        }

        /// <summary>The strip's place while the style covers the editor: under the deck's column (screen pixels), clear of both grids and the top bar.</summary>
        private (float left, float right)? PadSpan()
        {
            if (Mutant("span") || _root == null || !IsOpen || !PadOwnsEditor) return null;
            var r = _root.rect;
            float left = RectTransformUtility.WorldToScreenPoint(null, _root.TransformPoint(new Vector3(r.xMin + 410, r.yMin, 0))).x;
            float right = RectTransformUtility.WorldToScreenPoint(null, _root.TransformPoint(new Vector3(r.xMin + 1390, r.yMin, 0))).x;
            return right > left ? (left, right) : ((float left, float right)?)null;
        }

        /// <summary>The editor as PadFocus sees it: the grids' moves, the cards' A / X / Y, B leaving a field, Start, LT / RT, R3.</summary>
        private sealed class EditorPad : IPadScreen
        {
            private readonly DeckEditor _editor;
            public EditorPad(DeckEditor editor, RectTransform root) { _editor = editor; Owner = root; }
            public RectTransform Owner { get; }
            public bool PadMove(Vector2Int dir, bool repeat) => _editor.PadMove(dir, repeat);
            public bool PadButton(PadAction action) => _editor.PadButton(action);
            public string? PadLegend => _editor.PadLegendNow();
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------

        /// <summary>For checks: what the editor's pad path does each frame at rest (to measure its garbage): the update, the hint line, the strip, the zone checks.</summary>
        public void DebugPadFrame()
        {
            PadUpdate();
            PadLegendNow();
            PadSpan();
            if (PadFocus.Current is RectTransform cur) { PadBaseFree(cur); PadResultSlot(cur); PadDeckEntry(cur); }
            PadModalRoot();
        }

        /// <summary>For checks: a held direction's repeat on the framed item (PadMove with repeat): at a grid's edge it only stops.</summary>
        public bool DebugPadHeldMove(Vector2Int dir) => PadMove(dir, repeat: true);

        /// <summary>For checks: the grids' items as listed now (results then deck), and the view for a key.</summary>
        public List<string> DebugPadGridKeys() { var keys = new List<string>(); foreach (var i in PadResultItems()) keys.Add(i.key); foreach (var i in PadDeckItems()) keys.Add(i.key); return keys; }
        public RectTransform? DebugPadView(string key)
        {
            foreach (var i in PadResultItems()) if (i.key == key) return i.rt;
            foreach (var i in PadDeckItems()) if (i.key == key) return i.rt;
            return null;
        }
        /// <summary>For checks: a part's items now ("top", "search", "panel", "middle", "modal").</summary>
        public List<(string key, RectTransform rt)> DebugPadPart(string part) => new List<(string, RectTransform)>(part switch
        {
            "top" => PadPartItems(PadPart.Top),
            "search" => PadPartItems(PadPart.Search),
            "panel" => PadPartItems(PadPart.Panel),
            "middle" => PadPartItems(PadPart.Middle),
            _ => PadModalItems(),
        });
        /// <summary>For checks: the key of a result slot or a deck slot.</summary>
        public string DebugPadResultKey(int slot) => slot >= 0 && slot < _resultViews.Count ? ResultKey(_resultViews[slot].key) : "";
        public string DebugPadDeckKey(DeckSection section, int index)
        {
            var list = Section(_deck, section);
            return index >= 0 && index < list.Count ? DeckKey(section, Key(list[index]), CopyOrdinal(list, index)) : "";
        }
        /// <summary>For checks: the open panel's name ("" with none), the context the hint line is for, the Deck menu opened.</summary>
        public string DebugPadModal => PadModalRoot() is RectTransform m ? m.name : "";
        public RectTransform? DebugPadModalRoot => PadModalRoot();
        public string DebugPadContext => PadContextNow().ToString();
        public void DebugOpenDeckMenu() => OpenDeckMenu();
        /// <summary>For checks: the screen rects (screen pixels) of the results grid, the deck's three sections, the top bar.</summary>
        public Rect DebugPadAreaOnScreen(string area)
        {
            var r = _root.rect;
            Rect Of(float x, float y, float w, float h)
            {
                Vector2 a = RectTransformUtility.WorldToScreenPoint(null, _root.TransformPoint(new Vector3(r.xMin + x, r.yMax - y - h, 0)));
                Vector2 b = RectTransformUtility.WorldToScreenPoint(null, _root.TransformPoint(new Vector3(r.xMin + x + w, r.yMax - y, 0)));
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            return area switch
            {
                "results" => Of(1410, 184, 500, 750),
                "deck" => Of(406, 148, 998, 636),
                "top" => Of(0, 0, 1920, 138),
                _ => Of(410, 0, 980, 1080),
            };
        }
        /// <summary>For checks: the search box, the deck name and the label fields.</summary>
        public InputField DebugSearchField => _searchField;
        public InputField DebugNameField => _nameField;
        /// <summary>For checks: the Card Trader's row in Find in packs clicked (its question opens), and whether that question is up.</summary>
        public void DebugFindTraderClick() => _find.DebugTraderClick();
        public bool DebugTradeAsking => _tradeConfirm.IsOpen;
        public int DebugUndoCount => _undo.Count;
#else
        private void PadInit() { }
        private void PadUpdate() { }
        private void PadOpened() { }
        private bool PadHidesRing() => false;
        private static string? _cursorLegend;
#endif
    }
}
