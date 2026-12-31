using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The controller's Highlight style on the duel board (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.7 (1), E.8; JAK-75).
    /// The board is one <see cref="PadFocus"/> screen: its cards, piles and empty zones are items keyed by identity
    /// ("c&lt;controller&gt;:&lt;location&gt;:&lt;sequence&gt;", a pile "p&lt;controller&gt;:&lt;location&gt;"), so a redraw that recreates every
    /// card keeps the focus; the overlays over the field (a card's actions, a pile's viewer or picker, the dialogs, the phase
    /// bar, Concede, the reader) are modal item sets the focus is trapped in. Up / Down change rows by column, Left / Right
    /// walk a row onto the piles at its ends, LB / RB jump between the hand, your field, theirs, the piles and the prompt.
    /// A and X stay the virtual mouse's clicks on the framed thing (PadFocus): nothing here answers a prompt.
    /// </summary>
    public sealed partial class BoardView
    {
        /// <summary>The board's root (the Highlight style's screen), null before it's built.</summary>
        public RectTransform? PadRoot => _canvas as RectTransform;

        /// <summary>What each drawn card, pile and empty zone is (Register): the keys the focus remembers it by.</summary>
        private readonly Dictionary<RectTransform, (int owner, uint location, int sequence)> _padIds =
            new Dictionary<RectTransform, (int, uint, int)>();

        /// <summary>The frame the slots were last listed (-1: the cards changed since).</summary>
        private int _padSlotsFrame = -1;

        /// <summary>A card's (or pile's, or empty zone's) key: the focus keeps it across redraws.</summary>
        public static string PadKey(int owner, uint location, int sequence)
        {
            location &= 0x7f;
            return IsPile(location) ? $"p{owner}:{location}" : $"c{owner}:{location}:{sequence}";
        }

        /// <summary>R3 with the pointer's style (or nothing framed): the reader for the card the detail shows, or closes it.</summary>
        public void PadReadShown() => ToggleReader();

#if ENABLE_INPUT_SYSTEM
        private PadZone _zReader = null!;
        private BoardPad? _pad;

        /// <summary>The board is the screen the Highlight style covers in front.</summary>
        private bool PadOwnsBoard => _canvas != null && PadFocus.FrontRoot == (RectTransform)_canvas;

        /// <summary>The Highlight style drives the board now (the frame is up on it).</summary>
        private bool PadDriving => PadFocus.Driving && PadOwnsBoard;

        private struct PadSlot
        {
            public string Key;
            public RectTransform Rt;
            public int Owner, Sequence, Row;
            public uint Location;
            public string Group;
            public Vector2 At;
        }

        private readonly List<PadSlot> _padSlots = new List<PadSlot>();

        /// <summary>
        /// Every drawn card, pile and empty zone with its row (bottom to top: 0 your hand, 1 your back row with the Deck and Extra
        /// Deck, 2 your monster row with the Field Zone, the GY and banished pile and the Extra Monster Zones you control, then the
        /// same mirrored for the top player, 5 their hand) and its place on the mat. The top player's hand only while watching.
        /// </summary>
        private List<PadSlot> PadSlots()
        {
            // Listed once per redraw (Register and Render mark them stale): nothing is made each frame while the focus rests.
            if (_padSlotsFrame >= 0) return _padSlots;
            _padSlotsFrame = 0;
            _padSlots.Clear();
            foreach (var pair in _views)
            {
                var rt = pair.Value;
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var (owner, location, sequence) = pair.Key;
                bool bottom = owner == 0; // player 0 is drawn at the bottom (Mirror)
                string group;
                int row;
                if (location == Location.Hand)
                {
                    if (!bottom && _humanMode) continue; // their hidden hand: nothing to read or pick there
                    group = bottom ? "hand" : "theirs";
                    row = bottom ? 0 : 5;
                }
                else if (IsPile(location))
                {
                    group = "piles";
                    bool back = location == Location.Deck || location == Location.Extra;
                    row = bottom ? (back ? 1 : 2) : (back ? 4 : 3);
                }
                else
                {
                    group = bottom ? "mine" : "theirs";
                    bool back = location == Location.SZone && sequence != 5; // the Field Zone sits in the monster row
                    row = bottom ? (back ? 1 : 2) : (back ? 4 : 3);
                }
                _padSlots.Add(new PadSlot
                {
                    Key = PadKey(owner, location, sequence), Rt = rt, Owner = owner, Location = location, Sequence = sequence, Row = row, Group = group,
                    At = _positions.TryGetValue(pair.Key, out var at) ? at : rt.anchoredPosition,
                });
            }
            return _padSlots;
        }

        private List<(string key, RectTransform rt)> GroupItems(string group)
        {
            var items = new List<(string, RectTransform)>();
            foreach (var s in PadSlots())
                if (s.Group == group) items.Add((s.Key, s.Rt));
            return items;
        }

        // ---- What may have the focus now ----------------------------------------------------------------------------

        /// <summary>
        /// The overlay that traps the focus (topmost first): the reader, the lesson menu, then over the field a card's or pile's
        /// menu, a pile viewer or picker, the phase bar, Concede, the replay's moments, or a dialog (not a field pick, not hidden).
        /// </summary>
        private RectTransform? PadModal()
        {
            if (_reader != null) return _reader;
            if (_lessonMenu != null) return _lessonMenu;
            // Checking the field (the dialogs' ▼, or RT held): everything over the board is hidden; the board is free to read.
            if (CheckingField) return null;
            RectTransform? top = null;
            var dialog = Dialogs != null && Dialogs.Root != null && !Dialogs.Hidden && Dialogs.Kind.Length > 0 && Dialogs.Kind != "field" && Dialogs.Kind != "form" ? Dialogs.Root : null;
            Top(ref top, _actionMenu);
            Top(ref top, _pileViewer);
            Top(ref top, _phasePicker);
            Top(ref top, _concedeDialog);
            Top(ref top, _momentsPanel);
            Top(ref top, dialog);
            if (top == null) top = FormPadModal; // the summon form (JAK-119): nothing under it acts
            return top;
        }

        /// <summary>The topmost of two things over the field (siblings: the later one is drawn over).</summary>
        private static void Top(ref RectTransform? top, RectTransform? o)
        {
            if (o != null && o.gameObject.activeInHierarchy && (top == null || o.GetSiblingIndex() > top.GetSiblingIndex())) top = o;
        }

        private bool PadTrapped() => PadModal() != null;

        /// <summary>A selection is up (cards to pick, targets, a zone, a number...): only its legal cards and its own buttons.</summary>
        private bool PadNarrowed()
        {
            var set = Prompt?.Current;
            return set != null && !(set.Prompt is IdlePrompt) && !(set.Prompt is BattlePrompt);
        }

        private bool PadIsLegal(int owner, uint location, int sequence) =>
            IsPile(location) ? _actionablePiles.Contains((owner, location)) : _actionable.Contains((owner, location, (uint)sequence));

        /// <summary>A card, pile or zone may have the focus: not under a modal; during a selection only a legal one.</summary>
        private bool PadCardAllowed(RectTransform rt)
        {
            if (PadTrapped()) return false;
            if (CheckingField) return true; // looking at the field: every card, to read (A and X click nothing: BoardPad)
            if (!PadNarrowed() || !_padIds.TryGetValue(rt, out var id)) return true;
            return PadIsLegal(id.owner, id.location, id.sequence);
        }

        /// <summary>The board's other things (turn controls, header, gear, history): not under a modal, not during a selection.</summary>
        private bool PadFree(RectTransform rt) => CheckingField || (!PadTrapped() && !PadNarrowed());

        // ---- Items found under a thing (overlays, turn controls) ----------------------------------------------------

        private static readonly List<MonoBehaviour> PadBehaviours = new List<MonoBehaviour>();

        /// <summary>A part of the screen that takes no pointer now (a hidden panel, a phase you can't go to).</summary>
        private static bool PadBlocked(Transform t, Transform stop)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (x.TryGetComponent<CanvasGroup>(out var g) && (!g.blocksRaycasts || !g.interactable)) return true;
                if (x == stop) break;
            }
            return false;
        }

        /// <summary>The clickable things under <paramref name="root"/> (buttons you can press, cards, discs), keyed by name and place.</summary>
        private void PadClickables(RectTransform root, string prefix, List<(string key, RectTransform rt)> into, bool skipRoot = true, Transform? skip = null)
        {
            root.GetComponentsInChildren(false, PadBehaviours);
            foreach (var mb in PadBehaviours)
            {
                if (mb == null || !mb.isActiveAndEnabled) continue;
                if (mb is Selectable selectable) { if (!selectable.IsInteractable()) continue; }
                else if (!(mb is IPointerClickHandler)) continue;
                if (!(mb.transform is RectTransform rt) || (skipRoot && rt == root)) continue;
                if (skip != null && rt.IsChildOf(skip)) continue;
                if (PadBlocked(rt, root)) continue;
                bool seen = false;
                foreach (var (_, r) in into) if (r == rt) { seen = true; break; }
                if (seen) continue;
                into.Add((prefix + PadName(rt), rt));
            }
            PadBehaviours.Clear();
        }

        /// <summary>A found thing's key: its name and where it sits (in its scrolled content, else on the field), in 24 px steps.</summary>
        private string PadName(RectTransform rt)
        {
            var scroll = rt.GetComponentInParent<ScrollRect>();
            Transform space = scroll != null && scroll.content != null && rt.IsChildOf(scroll.content) ? scroll.content : _field;
            var local = space.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            // A disc's hit area ("Fill") is known by its disc ("Disc Summon").
            var name = rt.name == "Fill" && rt.parent != null ? rt.parent.name : rt.name;
            return $"{name}@{Mathf.RoundToInt(local.x / 24f)},{Mathf.RoundToInt(local.y / 24f)}";
        }

        /// <summary>The modal's things (or, with none, a field pick's banner and its Confirm / Cancel, or a hidden dialog's pill).</summary>
        private List<(string, RectTransform)> PadOverlayItems()
        {
            var items = new List<(string, RectTransform)>();
            var modal = PadModal();
            if (modal == _reader || modal == _lessonMenu) return items; // their own zone (they're over the whole board)
            var root = modal ?? (Dialogs.Root != null && Dialogs.Root.gameObject.activeInHierarchy ? Dialogs.Root : null);
            if (root != null) PadClickables(root, "o:" + root.name + ":", items);
            return items;
        }

        /// <summary>The reader's or the lesson menu's things (their own zone, over the whole board).</summary>
        private List<(string, RectTransform)> PadReaderItems()
        {
            var items = new List<(string, RectTransform)>();
            if (_zReader.Area != null && _zReader.Area.gameObject.activeInHierarchy) PadClickables(_zReader.Area, "r:", items);
            return items;
        }

        /// <summary>
        /// The field's own controls besides the cards and the overlays: the turn disc, Skip to my turn, the Chain prompts pill, the
        /// Hands pill, a skipped turn's recap, a lesson's Leave, the result's buttons, "Paused · click to resume".
        /// </summary>
        private List<(string, RectTransform)> PadTurnItems()
        {
            var items = new List<(string, RectTransform)>();
            for (int i = 0; i < _field.childCount; i++)
            {
                if (!(_field.GetChild(i) is RectTransform child) || !child.gameObject.activeInHierarchy) continue;
                if (child == _cardLayer || child == _fxLayer || (_arrow != null && child == _arrow.transform) || child == Dialogs.Root || child == _actionMenu
                    || child == _pileViewer || child == _phasePicker || child == _concedeDialog || child == _momentsPanel) continue;
                if (child == _waiting.rectTransform && IsPaused?.Invoke() != true) continue; // (a click on it only resumes a paused duel)
                PadClickables(child, "t:", items, skipRoot: false);
            }
            return items;
        }

        /// <summary>The side panel's controls in the developer layout (not the decision list's, nor the watch bar's).</summary>
        private List<(string, RectTransform)> PadSideItems()
        {
            var items = new List<(string, RectTransform)>();
            if (_side.gameObject.activeInHierarchy && !_playLayout) PadClickables(_side, "s:", items, skip: _promptRoot);
            items.RemoveAll(i => i.Item2.IsChildOf(_controlsRt));
            return items;
        }

        private static readonly List<(string, RectTransform)> PadNone = new List<(string, RectTransform)>();

        private void InitPad()
        {
            if (_canvas == null) return;
            var root = (RectTransform)_canvas;
            _zReader = new PadZone { Id = "reader", Area = null!, Items = PadReaderItems };
            PadFocus.Zones(root,
                new PadZone { Id = "hand", Area = _cardLayer, Items = () => GroupItems("hand"), CanFocus = PadCardAllowed, CoverLayer = _cardLayer, ClickTarget = PadHandPoint, StartAt = BoardStart },
                new PadZone { Id = "mine", Area = _cardLayer, Items = () => GroupItems("mine"), CanFocus = PadCardAllowed, CoverLayer = _cardLayer },
                new PadZone { Id = "theirs", Area = _cardLayer, Items = () => GroupItems("theirs"), CanFocus = PadCardAllowed, CoverLayer = _cardLayer },
                new PadZone { Id = "piles", Area = _cardLayer, Items = () => GroupItems("piles"), CanFocus = PadCardAllowed, CoverLayer = _cardLayer },
                new PadZone { Id = "overlay", Area = _field, Items = PadOverlayItems },
                new PadZone { Id = "turn", Area = _field, Items = PadTurnItems, CanFocus = PadFree },
                _zReader,
                new PadZone { Id = "prompt", Area = _promptRoot, Items = () => Prompt.PadItems(), CanFocus = _ => !PadTrapped(), Marker = false },
                new PadZone { Id = "watch", Area = _controlsRt, CanFocus = _ => !PadTrapped(), Marker = false },
                new PadZone { Id = "side", Area = _side, Items = PadSideItems, CanFocus = PadFree, Marker = false },
                new PadZone { Id = "header", Area = _headerRt, CanFocus = PadFree, Marker = false },
                new PadZone { Id = "gear", Area = _gearMenu, CanFocus = _ => !PadTrapped(), Marker = false },
                new PadZone { Id = "drawer", Area = _drawer, CanFocus = _ => !PadTrapped(), Marker = false },
                // Hover-only things the focus leaves alone: the recent-actions strip and the card detail (R3 reads, X pins).
                new PadZone { Id = "strip", Area = _strip, Items = () => PadNone },
                new PadZone { Id = "detail", Area = _detailGroup, Items = () => PadNone });
            _pad = new BoardPad(this, root);
            PadFocus.Register(_pad);
            // The hint strip keeps beside the hand on the board (it would cover the hand's lower edge in the middle).
            ControllerSupport.LegendSpan = PadLegendSpan;
            ControllerSupport.HoldPointerWhileDown = () => PadOwnsBoard;
        }

        /// <summary>Each frame: the reader's (or the lesson menu's) zone is the one that's open; a focus asked for lands.</summary>
        private void UpdatePad()
        {
            if (_zReader == null) return;
            _zReader.Area = _reader != null ? _reader : _lessonMenu;
            PadWantNow();
            PadHandOnTop();
        }

        /// <summary>
        /// Where A clicks (and the pointer rests) on a hand card: high on the card, not its centre. In a big hand the cards at the
        /// fan's ends dip below the screen's edge (their centres can't be clicked), and the top of a card is the part that shows.
        /// </summary>
        private RectTransform? PadHandPoint(RectTransform card)
        {
            var point = card.Find("PadPoint") as RectTransform;
            if (point == null)
            {
                point = Ui.Rect("PadPoint", card);
                point.anchorMin = point.anchorMax = new Vector2(0.5f, 0.5f);
                point.pivot = new Vector2(0.5f, 0.5f);
                point.sizeDelta = new Vector2(4, 4);
                point.anchoredPosition = new Vector2(0, card.rect.height * 0.36f);
            }
            return point;
        }

        /// <summary>
        /// The framed hand card drawn over its neighbours (as the pointer's hover lifts it): in a big hand a neighbour covers its
        /// centre, where the parked pointer rests and A clicks.
        /// </summary>
        private void PadHandOnTop()
        {
            var cur = PadDriving ? PadFocus.Current : null;
            bool hand = cur != null && _padIds.TryGetValue(cur, out var id) && id.location == Location.Hand;
            // The framed hand card lifts as the pointer's hover lifts it (a card at a big fan's end sits below the screen's edge
            // until it does); the one the frame left settles back.
            bool fresh = _padLifted != (hand ? cur : null);
            if (fresh && _padLifted != null && _padLifted.TryGetComponent<HandLift>(out var was)) was.OnPointerExit(null!);
            _padLifted = hand ? cur : null;
            if (!hand) return;
            if (fresh && cur!.TryGetComponent<HandLift>(out var lift)) lift.OnPointerEnter(null!);
            if (cur!.parent != null && cur.GetSiblingIndex() != cur.parent.childCount - 1) cur.SetAsLastSibling();
        }

        private RectTransform? _padLifted;

        private static readonly List<RaycastResult> PadHits = new List<RaycastResult>();
        private static PointerEventData? _padProbe;

        /// <summary>
        /// Whether A (or X) may click now: never while the field is being checked (the overlays are hidden: only the "Back"
        /// pill answers A); never when what's on top where the pointer rests isn't the framed thing (a covering card would get
        /// the click). A refused press clicks nothing until it's let go.
        /// </summary>
        private bool PadClickAllowed(PadAction action)
        {
            var cur = PadFocus.Current;
            if (cur == null) return true;
            if (CheckingField)
            {
                bool pill = action == PadAction.Select && _checkSticky && _checkPill != null && cur.IsChildOf(_checkPill);
                if (!pill) DebugRefusedClicks++;
                return pill;
            }
            if (!(PadFocus.ParkPoint is Vector2 at) || EventSystem.current == null) return true;
            PadHandOnTop();
            if (_padProbe == null || _padProbe.currentInputModule != EventSystem.current.currentInputModule) _padProbe = new PointerEventData(EventSystem.current);
            _padProbe.position = at;
            PadHits.Clear();
            EventSystem.current.RaycastAll(_padProbe, PadHits);
            bool ok = PadHits.Count > 0 && PadHits[0].gameObject.transform.IsChildOf(cur);
            if (!ok)
            {
                DebugRefusedClicks++;
                var top = PadHits.Count > 0 ? PadHits[0].gameObject.transform : null;
                DebugLastRefusal = top == null ? "nothing" : (top.parent != null ? top.parent.name + "/" : "") + top.name + " (sibling " + (top.parent != null ? top.GetSiblingIndex() : -1) + ")";
            }
            PadHits.Clear();
            return ok;
        }

        /// <summary>For checks: A / X presses the board refused (checking the field, or the framed thing not on top).</summary>
        public static int DebugRefusedClicks;
        public static string DebugLastRefusal = "";

        /// <summary>What the focus was on when the field check began (the ▼): it comes back there when the check ends.</summary>
        private RectTransform? _padCheckFrom;

        private void PadCheckToggled()
        {
            if (_checkSticky) { _padCheckFrom = PadFocus.Current; return; }
            var from = _padCheckFrom;
            _padCheckFrom = null;
            if (PadDriving) PadWant("back from checking the field", () => from != null && from.gameObject.activeInHierarchy ? from : BoardStart());
        }

        /// <summary>
        /// Where the board wants the focus (a decision's start, the card you came back to, a left card's neighbour): asked again
        /// each frame until it's an item (a redraw may recreate it meanwhile; one made this frame can't be hit yet), for a second.
        /// </summary>
        private Func<RectTransform?>? _padWant;
        private float _padWantUntil;
        private string _padWantWhat = "";

        private void PadWant(string what, Func<RectTransform?> find)
        {
            _padWant = find;
            _padWantWhat = what;
            _padWantUntil = Time.unscaledTime + 1f;
            PadWantNow();
        }

        private void PadWantNow()
        {
            if (_padWant == null) return;
            if (!PadDriving || Time.unscaledTime > _padWantUntil) { _padWant = null; return; }
            RectTransform? target = null;
            try { target = _padWant(); } catch (Exception) { target = null; }
            if (target != null && PadFocus.FocusIfItem(target)) { PadEvent($"{_padWantWhat} landed on {PadFocusedKey() ?? PadName(target)}"); _padWant = null; }
        }

        /// <summary>A key's view now (a card, a pile or an empty zone), else null.</summary>
        private RectTransform? PadViewOf(string key)
        {
            foreach (var s in PadSlots()) if (s.Key == key) return s.Rt;
            return null;
        }

        // ---- Where the focus starts --------------------------------------------------------------------------------

        /// <summary>The first in reading order (top row first, then left to right), on screen.</summary>
        private static RectTransform? PadReadingFirst(IEnumerable<RectTransform> things)
        {
            RectTransform? first = null;
            Vector2 at = default;
            foreach (var rt in things)
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var c = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                if (first == null || c.y > at.y + 8 || (Mathf.Abs(c.y - at.y) <= 8 && c.x < at.x)) { first = rt; at = c; }
            }
            return first;
        }

        /// <summary>
        /// The board's start: a modal's own start (Concede on Keep playing, a dialog on its first card or button, the rest in
        /// reading order); at a selection its first legal target as the decision lists them; at your turn's decision the first
        /// playable hand card, else (Battle) the first monster that can act, else the turn disc; with nothing asked, your hand.
        /// </summary>
        private RectTransform? BoardStart()
        {
            var modal = PadModal();
            if (modal != null) return PadOverlayStart(modal);
            var set = Prompt.Current;
            if (set != null)
            {
                if (set.Prompt is IdlePrompt || set.Prompt is BattlePrompt)
                {
                    // (Plain loops: a focus asked for runs this every frame until it lands, so it makes nothing.)
                    var slots = PadSlots();
                    RectTransform? hand = null, acting = null;
                    float handX = float.MaxValue, actX = float.MaxValue;
                    int actRow = -1;
                    for (int i = 0; i < slots.Count; i++)
                    {
                        var s = slots[i];
                        if (!PadIsLegal(s.Owner, s.Location, s.Sequence)) continue;
                        if (s.Group == "hand" && s.At.x < handX) { hand = s.Rt; handX = s.At.x; }
                        else if (s.Group == "mine" && (s.Row > actRow || (s.Row == actRow && s.At.x < actX))) { acting = s.Rt; actRow = s.Row; actX = s.At.x; }
                    }
                    if (hand != null) return hand;
                    if (set.Prompt is BattlePrompt && acting != null) return acting;
                    // The turn actions: the turn disc on the play board (its list is hidden there), the pinned ones in the list otherwise.
                    return !_playLayout && Prompt.PadFirstPinned() is RectTransform pinned ? pinned : _phaseRt;
                }
                foreach (var choice in set.Choices)
                    if (choice.Card is { } c && ViewAt(c.Controller, c.Location, (int)c.Sequence) is RectTransform v && PadCardAllowed(v)) return v;
                if (Dialogs.Root != null && Dialogs.PadStart is RectTransform d) return d;
                if (Prompt.PadFirst() is RectTransform row) return row;
                return PadReadingFirst(PadOverlayItems().Select(i => i.Item2));
            }
            foreach (var group in StartGroups)
                if (PadReadingFirstOf(group) is RectTransform first) return first;
            return null;
        }

        private static readonly string[] StartGroups = { "hand", "mine", "theirs", "piles" };

        /// <summary>A group's first card in reading order (top row first, then left to right), on screen; a loop over the slots.</summary>
        private RectTransform? PadReadingFirstOf(string group)
        {
            RectTransform? first = null;
            Vector2 at = default;
            var slots = PadSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                var rt = slots[i].Rt;
                if (slots[i].Group != group || rt == null || !rt.gameObject.activeInHierarchy) continue;
                var c = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                if (first == null || c.y > at.y + 8 || (Mathf.Abs(c.y - at.y) <= 8 && c.x < at.x)) { first = rt; at = c; }
            }
            return first;
        }

        private RectTransform? PadOverlayStart(RectTransform modal)
        {
            if (modal == _concedeDialog) return modal.GetComponentsInChildren<Button>().Where(b => b.name == "Keep playing").Select(b => (RectTransform)b.transform).FirstOrDefault();
            if (Dialogs.Root != null && modal == Dialogs.Root && Dialogs.PadStart is RectTransform start) return start;
            if (modal == _formRoot && FormPadStart() is RectTransform formStart) return formStart;
            var items = modal == _reader || modal == _lessonMenu ? PadReaderItems() : PadOverlayItems();
            // The reader: its close ring (the only way back besides B); else the first in reading order.
            if (modal == _reader) return items.Select(i => i.Item2).FirstOrDefault(rt => rt.name == "Close") ?? PadReadingFirst(items.Select(i => i.Item2));
            return PadReadingFirst(items.Select(i => i.Item2));
        }

        // ---- Keeping the focus across redraws and decisions --------------------------------------------------------

        private string? _padKeyBefore, _padGroupBefore;
        private Vector2 _padAtBefore;

        /// <summary>The focused card's key, if the focus is on one (null otherwise).</summary>
        private string? PadFocusedKey()
        {
            var cur = PadFocus.Current;
            return cur != null && _padIds.TryGetValue(cur, out var id) ? PadKey(id.owner, id.location, id.sequence) : null;
        }

        /// <summary>A redraw is about to recreate every card: which one the focus is on, and where it was.</summary>
        private void PadBeforeRender()
        {
            _padKeyBefore = null;
            if (!PadDriving) return;
            var cur = PadFocus.Current;
            if (cur == null || !_padIds.TryGetValue(cur, out var id)) return;
            _padKeyBefore = PadKey(id.owner, id.location, id.sequence);
            _padAtBefore = _positions.TryGetValue(id, out var at) ? at : cur.anchoredPosition;
            _padGroupBefore = PadSlots().FirstOrDefault(s => s.Rt == cur).Group;
        }

        /// <summary>
        /// After a redraw: the same card is there (PadFocus finds it by its key), or it left, and the focus goes to the nearest card
        /// of its zone (else the nearest anywhere).
        /// </summary>
        private void PadAfterRender()
        {
            var key = _padKeyBefore;
            _padKeyBefore = null;
            if (key == null || !PadDriving) return;
            var slots = PadSlots();
            if (slots.Any(s => s.Key == key)) return;
            var allowed = slots.Where(s => PadCardAllowed(s.Rt)).ToList();
            var same = allowed.Where(s => s.Group == _padGroupBefore).ToList();
            var pool = same.Count > 0 ? same : allowed;
            if (pool.Count == 0) return;
            var at = _padAtBefore;
            var nearest = pool.OrderBy(s => (s.At - at).sqrMagnitude).First();
            var to = nearest.Key;
            PadEvent($"{key} left: to {to}");
            PadWant($"{key} left", () => PadViewOf(to));
        }

        /// <summary>
        /// A decision of yours arrived (ShowChoices): the focus goes to its start unless it's already on something the decision
        /// can use (a card that can act, a legal target); a modal dialog always takes it. Nothing asked: a roaming focus stays.
        /// </summary>
        /// <summary>The card a decision took the focus from (roaming on their turn): it goes back there once nothing is asked.</summary>
        private string? _padReturnKey;

        private void PadPromptShown(ChoiceSet? set, string? keyBefore)
        {
            if (set == null)
            {
                // Answered and nothing asked now: back to the card it was on before the decision took it.
                if (_padReturnKey is string back && PadDriving) PadWant("back to " + back, () => Prompt.Current == null ? PadViewOf(back) : null);
                _padReturnKey = null;
                return;
            }
            if (!PadDriving) { PadEvent($"\"{set.Title}\": not driving (driving {PadFocus.Driving}, owns {PadOwnsBoard})"); return; }
            if (!PadTrapped() && keyBefore != null)
            {
                var slot = PadSlots().FirstOrDefault(s => s.Key == keyBefore);
                if (slot.Rt != null && PadIsLegal(slot.Owner, slot.Location, slot.Sequence) && PadCardAllowed(slot.Rt)) { PadEvent($"\"{set.Title}\": kept {keyBefore}"); return; }
            }
            if (keyBefore != null && PadTrapped()) _padReturnKey = keyBefore; // a dialog took it from a card
            var start = BoardStart();
            PadEvent($"\"{set.Title}\": from {keyBefore ?? "-"} to the start {(start != null ? PadName(start) : "none")}");
            // (Asked again as it redraws: the duel draws the board once more right after showing a decision.)
            if (start != null) PadWant($"\"{set.Title}\"", () => Prompt.Current == set ? BoardStart() : null);
        }

        /// <summary>For checks: the last things the board's focus did on its own (a decision arriving, a card leaving).</summary>
        public readonly List<string> DebugPadEvents = new List<string>();
        private void PadEvent(string what)
        {
            DebugPadEvents.Add(what);
            if (DebugPadEvents.Count > 16) DebugPadEvents.RemoveAt(0);
        }

        /// <summary>B opened the phase bar (OpenPhasesByBack): the frame onto the current phase's disc.</summary>
        private void PadFocusPhase(RectTransform here)
        {
            if (PadDriving) PadWant("the current phase", () => here != null && here.gameObject.activeInHierarchy ? here : null);
        }

        /// <summary>
        /// The Cursor style (JAK-116): a card's or pile's options opened by the pad's A put the pointer on the first of them (the
        /// leftmost: Activate, Summon, View...). A mouse click moves nothing; the Highlight style moves its frame there itself.
        /// </summary>
        private void PadPointerToFirst(RectTransform menu)
        {
            if (PadSettings.DebugFbMutant == "fb:pointer" || PadFocus.Owns || !ControllerSupport.PadClickedNow) return;
            var pad = ControllerSupport.Instance;
            if (pad == null) return;
            RectTransform? first = null;
            float x = float.MaxValue;
            for (int i = 0; i < menu.childCount; i++)
            {
                if (!(menu.GetChild(i) is RectTransform disc) || !disc.name.StartsWith("Disc ", StringComparison.Ordinal)) continue;
                var hit = disc.Find("Fill") as RectTransform ?? disc;
                var c = RectTransformUtility.WorldToScreenPoint(null, hit.TransformPoint(hit.rect.center));
                if (c.x < x) { x = c.x; first = hit; }
            }
            if (first != null) pad.FocusAt(RectTransformUtility.WorldToScreenPoint(null, first.TransformPoint(first.rect.center)));
        }

        /// <summary>A card's click narrowed the list to its actions (the developer layout's list): the focus goes to the first.</summary>
        private void PadAfterFilter()
        {
            if (PadDriving) PadWant("the card's actions", () => Prompt.PadFirst());
        }

        /// <summary>Back to the card you were using (B on its menu, a cancel): the frame too.</summary>
        private void PadFocusCard()
        {
            if (PadDriving && _focusCard is { } f) { var key = PadKey(f.controller, f.location, f.sequence); PadWant("back to " + key, () => PadViewOf(key)); }
        }

        // ---- The board's own moves and buttons ---------------------------------------------------------------------

        private static int SideOf(int row) => row == 0 ? 0 : row <= 2 ? 1 : row <= 4 ? 2 : 3;

        /// <summary>
        /// Up / Down: the next row that way with something to focus, the one nearest across; Left / Right: along the row (onto the
        /// piles at its ends; a fresh Right past its end goes on to the turn controls). Held, a move stops where the hand meets
        /// the field and at the middle line. False: not on a card (PadFocus searches), or Up past the top (the header).
        /// </summary>
        private bool PadMove(Vector2Int dir, bool repeat)
        {
            // A or X held (a click under way): no move, so the pad never drags (a hand card dropped on the field plays it).
            if (ControllerSupport.IsHeld(PadAction.Select) || ControllerSupport.IsHeld(PadAction.RightClick)) return true;
            _padWant = null; // the player moves: nothing asked for earlier lands later
            var cur = PadFocus.Current;
            if (cur == null || PadTrapped()) return false;
            if (!_padIds.ContainsKey(cur)) return PadMoveAround(cur, dir, repeat);
            var slots = PadSlots();
            int me = slots.FindIndex(s => s.Rt == cur);
            if (me < 0) return false;
            var from = slots[me];
            bool Ok(PadSlot s) => s.Rt != cur && PadFocus.IsItem(s.Rt);
            if (dir.x != 0)
            {
                var row = slots.Where(s => s.Row == from.Row && (s.Rt == cur || Ok(s))).OrderBy(s => s.At.x).ThenBy(s => s.At.y).ToList();
                int to = row.FindIndex(s => s.Rt == cur) + dir.x;
                if (to >= 0 && to < row.Count) { PadFocus.FocusIfItem(row[to].Rt); return true; }
                return repeat || dir.x < 0; // held, or Left at the row's start: stop; a fresh Right: on past the row's end
            }
            int step = dir.y > 0 ? 1 : -1;
            for (int r = from.Row + step; r >= 0 && r <= 5; r += step)
            {
                PadSlot best = default;
                float bestAcross = float.MaxValue;
                foreach (var s in slots)
                {
                    if (s.Row != r || !Ok(s)) continue;
                    float across = Mathf.Abs(s.At.x - from.At.x) + 0.01f * Mathf.Abs(s.At.y - from.At.y);
                    if (across < bestAcross) { bestAcross = across; best = s; }
                }
                if (best.Rt == null) continue;
                if (repeat && SideOf(r) != SideOf(from.Row)) return true;
                PadFocus.FocusIfItem(best.Rt);
                return true;
            }
            if (dir.y < 0) return true; // nothing below your hand
            return false; // Up past the top: the header, by PadFocus' search
        }

        /// <summary>
        /// From the field's other controls (the turn disc, Skip, the Chain pill...), the decision list or the watch bar: the board
        /// is one place for them, so a move searches its cards, piles and those controls together (else the scattered controls
        /// would hold the focus among themselves). False: from anything else (a modal, the header): PadFocus' search.
        /// </summary>
        private bool PadMoveAround(RectTransform cur, Vector2Int dir, bool repeat)
        {
            bool turn = cur.IsChildOf(_field) && !cur.IsChildOf(_cardLayer);
            bool around = turn || cur.IsChildOf(_promptRoot) || cur.IsChildOf(_controlsRt);
            if (!around || (Dialogs.Root != null && cur.IsChildOf(Dialogs.Root))) return false;
            // Inside the decision list, Up / Down stay in it (its rows); out of it sideways.
            if (cur.IsChildOf(_promptRoot) && dir.x == 0) return false;
            var candidates = new List<RectTransform>();
            foreach (var s in PadSlots()) candidates.Add(s.Rt);
            foreach (var (_, rt) in PadTurnItems()) candidates.Add(rt);
            foreach (var (_, rt) in Prompt.PadItems()) candidates.Add(rt);
            if (_controlsRt.gameObject.activeInHierarchy) foreach (var b in _controlsRt.GetComponentsInChildren<Button>()) candidates.Add((RectTransform)b.transform);
            var from = RectTransformUtility.WorldToScreenPoint(null, cur.TransformPoint(cur.rect.center));
            var d = new Vector2(dir.x, dir.y);
            RectTransform? best = null, wide = null;
            float bestScore = float.MaxValue, wideScore = float.MaxValue;
            foreach (var rt in candidates)
            {
                if (rt == null || rt == cur || !PadFocus.IsItem(rt)) continue;
                var offset = (Vector2)RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)) - from;
                float along = Vector2.Dot(offset, d), across = Mathf.Abs(offset.x * d.y - offset.y * d.x);
                if (along < 12f) continue;
                float score = along + 2.5f * across;
                if (across <= along) { if (score < bestScore) { bestScore = score; best = rt; } }
                else if (score < wideScore) { wideScore = score; wide = rt; }
            }
            var to = best ?? wide;
            if (to == null) return repeat; // nothing that way: held, stop; a fresh press, PadFocus' search (the header, the side)
            PadFocus.FocusIfItem(to);
            return true;
        }

        private static readonly string[] PadGroups = { "hand", "mine", "theirs", "piles", "prompt" };

        /// <summary>The group the focus is in (for LB / RB): a card's, or "prompt" for the decision list and the turn controls.</summary>
        private string PadGroupOf(RectTransform? rt)
        {
            if (rt == null) return "";
            if (_padIds.ContainsKey(rt)) return PadSlots().FirstOrDefault(s => s.Rt == rt).Group ?? "";
            if (rt.IsChildOf(_promptRoot) || rt.IsChildOf(_controlsRt) || rt.IsChildOf(_field)) return "prompt";
            return "";
        }

        /// <summary>A group's first item: one that can act (or a legal target) first, then in reading order.</summary>
        private RectTransform? PadGroupStart(string group)
        {
            if (group == "prompt")
            {
                var candidates = Prompt.PadItems().Select(i => i.rt).Concat(PadTurnItems().Select(i => i.Item2))
                    .Concat(_controlsRt.gameObject.activeInHierarchy ? _controlsRt.GetComponentsInChildren<Button>().Where(b => b.IsInteractable()).Select(b => (RectTransform)b.transform) : Enumerable.Empty<RectTransform>());
                foreach (var rt in candidates) if (PadFocus.IsItem(rt)) return rt;
                return null;
            }
            var slots = PadSlots().Where(s => s.Group == group && PadFocus.IsItem(s.Rt)).ToList();
            var legal = slots.Where(s => PadIsLegal(s.Owner, s.Location, s.Sequence)).Select(s => s.Rt).ToList();
            return PadReadingFirst(legal.Count > 0 ? legal : slots.Select(s => s.Rt));
        }

        /// <summary>LB / RB: a paged list pages (the usual handler), the effect tabs switch, else the next group with something in it.</summary>
        private bool PadPage(int delta)
        {
            var cur = PadFocus.Current;
            if (Dialogs.TabCount > 1 && PadModal() == Dialogs.Root)
            {
                int tab = Mathf.Clamp(Dialogs.Tab + delta, 0, Dialogs.TabCount - 1);
                if (tab != Dialogs.Tab) Dialogs.SelectTab(tab);
                return true;
            }
            if (cur != null && cur.IsChildOf(_promptRoot) && Prompt.Paged) return false;
            if (PadTrapped()) return true;
            int at = Array.IndexOf(PadGroups, PadGroupOf(cur));
            for (int k = 1; k <= PadGroups.Length; k++)
            {
                int i = at < 0 ? (delta > 0 ? k - 1 : PadGroups.Length - k) : ((at + delta * k) % PadGroups.Length + PadGroups.Length) % PadGroups.Length;
                if (PadGroupStart(PadGroups[i]) is RectTransform start && PadFocus.FocusIfItem(start)) return true;
            }
            return true;
        }

        /// <summary>B: closes what's over the field and isn't a decision's (the phase bar, a pile's viewer, Concede...); else as usual.</summary>
        private bool PadBack()
        {
            if (_reader != null || _lessonMenu != null) return false; // the usual Back closes them (DuelController.ControllerBack)
            // (Anything closed here: this press neither opens the phase bar nor starts the hold to skip. BackClosedThisFrame)
            if (_checkSticky) { _padBackClosedFrame = Time.frameCount; ToggleCheckField(); return true; } // back from checking the field to the question
            if (CheckingField) return true; // (RT held: let go of it to come back)
            if (FormLive) { FormCancelMove(); return true; } // the summon form on screen: B closes a pending move, else nothing
            if (_concedeDialog != null) { _padBackClosedFrame = Time.frameCount; CloseConcede(); return true; }
            if (_phasePicker != null) { _padBackClosedFrame = Time.frameCount; ClosePhasePicker(); return true; }
            // A pile picker is a selection: closed, and B goes on to the decision's own Back as the Cursor style's does; a viewer just closes.
            if (_pileViewer != null) { _padBackClosedFrame = Time.frameCount; bool picker = _pileViewer.name == "PilePicker"; ClosePileViewer(); return !picker; }
            if (_momentsPanel != null) { _padBackClosedFrame = Time.frameCount; CloseMoments(); return true; }
            if (_actionMenu != null) return false; // its card has the focus back (CloseActionMenu, FocusCard)
            if (_gearMenu.gameObject.activeSelf) { _padBackClosedFrame = Time.frameCount; _gearMenu.gameObject.SetActive(false); return true; }
            if (_historyOpen) { _padBackClosedFrame = Time.frameCount; ToggleHistory(); return true; }
            return false;
        }

        /// <summary>R3: the reader for the framed card (a pile: its top card), or closes it. A card you may not read: nothing.</summary>
        private void PadRead()
        {
            if (_reader != null) { CloseReader(); return; }
            var cur = PadFocus.Current;
            if (cur == null) return;
            CardInfo? info = null;
            if (_padIds.TryGetValue(cur, out var id))
            {
                if (!IsPile(id.location)) info = ReadableAt(id.owner, id.location, id.sequence);
                else if (_lastBoard != null && id.owner is 0 or 1)
                {
                    var pb = _lastBoard.Players[id.owner];
                    var pile = id.location == Location.Grave ? pb.Graveyard : id.location == Location.Removed ? pb.Banished : null;
                    var top = pile?.LastOrDefault(c => c != null);
                    if (top != null && (id.location == Location.Grave || top.IsFaceUp)) info = _cards.Get(top.Code);
                }
            }
            else if (cur.GetComponent<CardView>() is CardView view && CardView.PointerCard == view && CardView.Hovered.code != 0)
                info = _cards.Get(CardView.Hovered.code); // a card in a dialog, a viewer or a picker: the one under the parked pointer
            if (info != null) OpenReader(info);
        }

        /// <summary>For checks: what the board's pad path does each frame while the focus rests (to measure its garbage).</summary>
        public void DebugPadFrame()
        {
            UpdatePad();
            PadLegend();
            PadLegendSpan();
            if (PadFocus.Current is RectTransform cur) { PadCardAllowed(cur); PadFree(cur); }
        }

        /// <summary>For checks: opens a pile picker over the current decision for its choices of some cards (as a pile's menu does).</summary>
        public bool DebugOpenPilePicker(Func<CardRef, bool> which)
        {
            var set = Prompt.Current;
            if (set == null) return false;
            var matches = Enumerable.Range(0, set.Choices.Count).Where(i => set.Choices[i].Card is { } c && which(c)).ToList();
            if (matches.Count == 0) return false;
            ShowPilePicker("A staged picker", set, matches);
            return true;
        }
        public bool PilePickerOpen => _pileViewer != null && _pileViewer.name == "PilePicker";
        public bool PileViewerOpen => _pileViewer != null && _pileViewer.name == "PileViewer";

        /// <summary>For checks: the key the focus is on when it's a board card ("" otherwise).</summary>
        public string DebugPadKey => PadFocusedKey() ?? "";

        /// <summary>For checks: the views of a group ("hand", "mine", "theirs", "piles") and every card / pile key now.</summary>
        public List<RectTransform> DebugPadGroup(string group) => PadSlots().Where(s => s.Group == group).Select(s => s.Rt).ToList();
        public List<string> DebugPadKeys() => PadSlots().Select(s => s.Key).ToList();
        public RectTransform? DebugPadView(string key) => PadSlots().FirstOrDefault(s => s.Key == key).Rt;
        public string? DebugPadKeyOf(RectTransform rt) => _padIds.TryGetValue(rt, out var id) ? PadKey(id.owner, id.location, id.sequence) : null;
        /// <summary>For checks: why a card or pile is or isn't an item now (allowed, listed, what's on top at its centre).</summary>
        public string DebugPadWhy(string key)
        {
            var v = DebugPadView(key);
            if (v == null) return $"{key}: no view";
            var c = RectTransformUtility.WorldToScreenPoint(null, v.TransformPoint(v.rect.center));
            var hits = new List<RaycastResult>();
            if (EventSystem.current != null) EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = c }, hits);
            var top = hits.Count > 0 ? hits[0].gameObject.transform : null;
            string path = top == null ? "nothing" : (top.parent != null ? top.parent.name + "/" : "") + top.name;
            return $"{key}: allowed {PadCardAllowed(v)}, item {PadFocus.IsItem(v)}, at {c}, on top {path}";
        }

        /// <summary>For checks: whether a view may have the focus (a legal target, nothing trapping it).</summary>
        public bool DebugPadAllowed(RectTransform rt) => PadCardAllowed(rt);
        public bool DebugPadIsLegal(RectTransform rt) => _padIds.TryGetValue(rt, out var id) && PadIsLegal(id.owner, id.location, id.sequence);
        /// <summary>For checks: the modal the focus is trapped in, the overlay's things, the start, the turn disc.</summary>
        public RectTransform? DebugPadModal => PadModal();
        public List<RectTransform> DebugPadOverlay() => PadOverlayItems().Select(i => i.Item2).ToList();
        public RectTransform? DebugPadStart => BoardStart();
        public RectTransform DebugPhaseDisc => _phaseRt;
        public RectTransform DebugPromptRoot => _promptRoot;
        public RectTransform? DebugActionMenu => _actionMenu;
        public RectTransform? DebugPhasePickerRoot => _phasePicker;
        public RectTransform? DebugConcede => _concedeDialog;
        public RectTransform? DebugPileViewerRoot => _pileViewer;

        // ---- The hint line ----------------------------------------------------------------------------------------

        /// <summary>
        /// The strip's place on the board: beside your hand (right of it when there's room, else left), clear of the watch bar
        /// and the developer layout's side panel (ReservedRight); null with no hand (the usual place).
        /// </summary>
        private (float left, float right)? PadLegendSpan()
        {
            if (!PadOwnsBoard || !isActiveAndEnabled) return null;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var s in PadSlots())
            {
                if (s.Group != "hand") continue;
                // The card's resting place grown by its lift (1.28) and turn: the strip never meets a lifted card either.
                float half = HandCardSize.x * 0.75f;
                var a = RectTransformUtility.WorldToScreenPoint(null, _cardLayer.TransformPoint(new Vector3(s.At.x - half, s.At.y, 0)));
                var b = RectTransformUtility.WorldToScreenPoint(null, _cardLayer.TransformPoint(new Vector3(s.At.x + half, s.At.y, 0)));
                // (Two-argument Min / Max: the three-argument ones take a params array, made on every call.)
                min = Mathf.Min(min, Mathf.Min(a.x, b.x));
                max = Mathf.Max(max, Mathf.Max(a.x, b.x));
            }
            if (min > max) return null;
            var canvas = _canvas.GetComponent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1;
            float gap = 12 * scale;
            float reserved = Mathf.Max(0, ControllerSupport.ReservedRight?.Invoke() ?? 0) * scale;
            float rightEdge = Screen.width - gap - reserved, leftEdge = gap;
            float rightRoom = rightEdge - (max + gap), leftRoom = (min - gap) - leftEdge;
            return rightRoom >= leftRoom || rightRoom >= 400 * scale ? (max + gap, rightEdge) : (leftEdge, min - gap);
        }

        private string _legendText = "", _legendContext = "";
        private int _legendWidth = -2, _legendVersion = -1;
        private PadFamily _legendFamily;

        /// <summary>
        /// The board's hint line, in the pad family's words, seven entries at most: what A does here, B (on your turn with nothing
        /// open the phase bar, on theirs held to skip), then Y (details) and the rest; dropped from the right while it doesn't fit
        /// the strip, never the first three.
        /// </summary>
        private string PadLegend()
        {
            string context = CheckingField ? "check" : PadTrapped() ? (Dialogs.TabCount > 1 && PadModal() == Dialogs.Root ? "tabs"
                    // The summon form (JAK-130): X confirms there, and B only closes a pending move.
                    : FormPadModal != null && PadModal() == FormPadModal && DebugRevealMutant != "p:oldlegend" ? (_formMoving >= 0 ? "formmove" : "form") : "modal")
                : PadNarrowed() ? "pick"
                : !_humanMode ? "watch"
                : Prompt.Current == null ? "wait" : "play";
            var span = PadLegendSpan();
            int width = span is { } sp ? Mathf.RoundToInt(sp.right - sp.left) : -1;
            if ((object)context == _legendContext && width == _legendWidth && ControllerBindings.Version == _legendVersion && PadSettings.Family == _legendFamily) return _legendText;
            _legendContext = context;
            _legendWidth = width;
            _legendVersion = ControllerBindings.Version;
            _legendFamily = PadSettings.Family;
            string L(PadAction a) => ControllerBindings.Label(a);
            string page = $"{L(PadAction.PagePrev)} / {L(PadAction.PageNext)}";
            var entries = context switch
            {
                "check" => new[] { "D-pad  look", $"{L(PadAction.Back)}  back to the question", $"{L(PadAction.Reader)}  read", $"{page}  zones" },
                "modal" => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.Back)}  back", "D-pad  move", $"{L(PadAction.Reader)}  read", $"{L(PadAction.RightClick)}  pin", $"hold {L(PadAction.CheckField)}  check field" },
                "form" => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.RightClick)}  confirm", $"{L(PadAction.Back)}  back", "D-pad  move", $"{L(PadAction.Extra)}  read", $"hold {L(PadAction.CheckField)}  check field" },
                "formmove" => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.RightClick)}  confirm", $"{L(PadAction.Back)}  cancel move", "D-pad  move", $"{L(PadAction.Extra)}  read", $"hold {L(PadAction.CheckField)}  check field" },
                "tabs" => new[] { $"{L(PadAction.Select)}  choose", $"{L(PadAction.Back)}  back", $"{page}  effects", $"{L(PadAction.Reader)}  read", $"hold {L(PadAction.CheckField)}  check field" },
                "pick" => new[] { $"{L(PadAction.Select)}  pick", $"{L(PadAction.Back)}  cancel / finish", "D-pad  move", $"{L(PadAction.Reader)}  read", $"{L(PadAction.RightClick)}  pin", $"hold {L(PadAction.CheckField)}  check field" },
                "watch" => new[] { $"{L(PadAction.Select)}  choose", $"{page}  zones", $"{L(PadAction.Pause)}  pause", $"{L(PadAction.Reader)}  read", $"{L(PadAction.RightClick)}  pin", $"{L(PadAction.Back)}  back" },
                "wait" => new[] { $"{L(PadAction.Select)}  look", $"hold {L(PadAction.Back)}  skip turn", $"{L(PadAction.Extra)}  details", $"{page}  zones", $"{L(PadAction.RightClick)}  pin", $"hold {L(PadAction.Ask)}  ask to chain" },
                // (Your turn with nothing open: B is the phase bar, JAK-116; with something open the context is "modal": B back.)
                _ => new[] { $"{L(PadAction.Select)}  play", $"{L(PadAction.Back)}  phases", $"{L(PadAction.Extra)}  details", $"{page}  zones", $"{L(PadAction.Reader)}  read", $"{L(PadAction.RightClick)}  pin" },
            };
            var all = entries.Append(ControllerBindings.SwitchHint(PadStyle.Cursor)).ToList();
            string text = string.Join("  ·  ", all);
            for (int n = all.Count; n > 3 && !ControllerSupport.FitsStrip(text); n--) text = string.Join("  ·  ", all.Take(n - 1));
            _legendText = text;
            return text;
        }

        /// <summary>The board as PadFocus sees it: its own moves for the cards, its own B, LB / RB and R3.</summary>
        private sealed class BoardPad : IPadScreen
        {
            private readonly BoardView _board;
            public BoardPad(BoardView board, RectTransform root) { _board = board; Owner = root; }
            public RectTransform Owner { get; }
            public bool PadMove(Vector2Int dir, bool repeat) => _board.PadMove(dir, repeat);
            public bool PadButton(PadAction action)
            {
                if (action != PadAction.Reader) _board._padWant = null; // a button pressed: an earlier wish doesn't land later
                switch (action)
                {
                    case PadAction.RightClick when _board.FormPadConfirm(): return true; // the summon form: X confirms
                    // Start stays pause, also on the form (decision 12, owner 2026-12-18: X only). The mutant p:startconfirm: as before.
                    case PadAction.Pause when DebugRevealMutant == "p:startconfirm" && _board.FormPadConfirm(): return true;
                    case PadAction.Select:
                    case PadAction.RightClick: return !_board.PadClickAllowed(action);
                    case PadAction.Back: return _board.PadBack();
                    case PadAction.PagePrev: return _board.PadPage(-1);
                    case PadAction.PageNext: return _board.PadPage(+1);
                    case PadAction.Reader: _board.PadRead(); return true;
                    // Y (JAK-116): the card's full details, as R3 (the mutant fb:ydetails: Y as before, the phase bar or the skip).
                    case PadAction.Extra:
                        if (PadSettings.DebugFbMutant == "fb:ydetails") return false;
                        _board.PadRead();
                        return true;
                    default: return false; // A and X click (the virtual mouse); Start, View, LT, RT as in the Cursor style
                }
            }
            public string? PadLegend => _board.PadLegend();
        }
#else
        private void InitPad() { }
        private void UpdatePad() { }
        private void PadBeforeRender() { }
        private void PadAfterRender() { }
        private string? PadFocusedKey() => null;
        private void PadPromptShown(ChoiceSet? set, string? keyBefore) { }
        private void PadAfterFilter() { }
        private void PadFocusCard() { }
        private void PadCheckToggled() { }
        private void PadFocusPhase(RectTransform here) { }
        private void PadPointerToFirst(RectTransform menu) { }
#endif
    }
}
