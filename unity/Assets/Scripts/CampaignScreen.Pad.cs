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
    /// </summary>
    public sealed partial class CampaignScreen
    {
        /// <summary>The screen's root (the Highlight style's).</summary>
        public RectTransform Root => _root;

        /// <summary>A panel over the screen the Highlight style doesn't cover yet (the pointer is used): new game, locker, bounties, trade.</summary>
        public bool PadPanelOpen => _newGame != null || _locker != null || _bounties != null || _trade != null;

        private RectTransform? _partnerPrev, _partnerNext;
        private Action<int>? _partnerStep;

        /// <summary>The Tag Cup partner's deck stepper as drawn: its arrows and its step.</summary>
        private void PartnerStepper(RectTransform prev, RectTransform next, Action<int> step)
        {
            _partnerPrev = prev;
            _partnerNext = next;
            _partnerStep = step;
        }

        private void PadZones()
        {
#if ENABLE_INPUT_SYSTEM
            var list = _circuitList.parent as RectTransform ?? _circuitList;
            PadFocus.Zones(_root,
                new PadZone { Id = "detail", Area = _detail, StartAt = NextUpDuel },
                new PadZone { Id = "tabs", Area = (RectTransform)_districts.transform },
                new PadZone { Id = "list", Area = list });
            PadFocus.Register(this);
#endif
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

        RectTransform IPadScreen.Owner => _root;

        /// <summary>Left / Right on the partner deck's arrows step it (the focus stays on the arrow; Up / Down leave).</summary>
        bool IPadScreen.PadMove(Vector2Int dir, bool repeat)
        {
#if ENABLE_INPUT_SYSTEM
            if (dir.x == 0 || _partnerStep == null || repeat) return false;
            var current = PadFocus.Current;
            if (current != null && !ArrowNav.InFront(_root, current)) return false;
            if (current == null || (current != _partnerPrev && current != _partnerNext)) return false;
            _partnerStep(dir.x);
            return true;
#else
            return false;
#endif
        }

        /// <summary>LB / RB: the district tabs (Circuits, Library, Back Alley), when they're shown.</summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            if (action != PadAction.PagePrev && action != PadAction.PageNext) return false;
            if (_districts == null || !_districts.activeInHierarchy) return false;
            // Not under anything over the screen (a panel, a dialog, the day's note): the tabs must be the ones in front.
            if (KeyConfirm.AnyOpen || !ArrowNav.InFront(_root, (RectTransform)_districts.transform)) return false;
            var tabs = new System.Collections.Generic.List<Button>();
            foreach (var tab in new[] { _circuitsTab, _libraryTab, _alleyTab })
                if (tab != null && tab.gameObject.activeInHierarchy) tabs.Add(tab);
            if (tabs.Count < 2) return false;
            int at = _alleyView ? tabs.IndexOf(_alleyTab) : _libraryView ? tabs.IndexOf(_libraryTab) : tabs.IndexOf(_circuitsTab);
            if (at < 0) at = 0;
            int to = Mathf.Clamp(at + (action == PadAction.PageNext ? 1 : -1), 0, tabs.Count - 1);
            if (to != at) tabs[to].onClick.Invoke();
            return true;
        }

        string? IPadScreen.PadLegend => _districts != null && _districts.activeInHierarchy
            ? ControllerBindings.Cached("campaign", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  D-pad / stick  move  ·  "
                + $"{ControllerBindings.Label(PadAction.PagePrev)} / {ControllerBindings.Label(PadAction.PageNext)}  districts  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}")
            : null;

        /// <summary>For checks: which district shows ("circuits", "library", "alley").</summary>
        public string DebugDistrict => _alleyView ? "alley" : _libraryView ? "library" : "circuits";
        /// <summary>For checks: YOUR DECK's "&gt;" arrow and its select box.</summary>
        public RectTransform? DebugDeckNext => _deckNext;
        public RectTransform? DebugDeckBox => _deckBox;
        /// <summary>For checks: the next-up Duel button the Highlight style starts on.</summary>
        public RectTransform? DebugNextUpDuel => NextUpDuel();
        /// <summary>For checks: the partner deck stepper's arrows (null when not drawn).</summary>
        public (RectTransform? prev, RectTransform? next) DebugPartnerArrows => (_partnerPrev, _partnerNext);
    }
}
