#if ENABLE_INPUT_SYSTEM
using System.Collections.Generic;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The controller's Highlight style (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E, stage C1): which screen is in front,
    /// for <see cref="PadFocus"/>. An allowlist: only the screens the style covers are named (with the frame, their own
    /// highlight, or an ArrowNav list's; the duel board since C2 and the deck editor since C3, with the frame and the marker);
    /// every other screen (the Album, the Road page, the Free Duel setup...) gets the pointer, as in the Cursor style, so nothing can
    /// become unreachable.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>A check's test panel, in front of everything it covers while set (DuelController.PadCheck).</summary>
        private RectTransform? _padTestRoot;
        private PadKind _padTestKind = PadKind.Frame;

        /// <summary>The ArrowNav screens the style covers, by their overlay's name: their list's highlight, then the buttons around it.</summary>
        /// <remarks>Each walked by the check's reachability tour (-padcheck row 41).</remarks>
        private static readonly HashSet<string> PadLists = new HashSet<string>
        {
            "Shop", "RecipeBook", "Van", "GradingDesk", "Trader", "Scorebook", "About", "Import",
        };

        private RectTransform? _storyRoot, _padListRoot, _bracketRoot;
        private PadStory? _padStory;

        /// <summary>Beside the ControllerSupport: the focus core and its resolver. Checks never use the saved style.</summary>
        private void InitPad()
        {
            if (IsCheckRun)
            {
                // Every app check drives the pad in the style it was written for (Cursor), whatever the player saved and whatever
                // the default (Highlight since C2): only -padcheck's rows choose a style of their own.
                PadSettings.Persist = false;
                PadSettings.CheckStyle = PadStyle.Cursor;
                PadSettings.Reload();
            }
            gameObject.AddComponent<PadFocus>();
            PadFocus.Resolve = ResolvePadScreen;
        }

        /// <summary>The screen in front: its id (the focus memory's), its kind and its root. Pointer unless it's on the list.</summary>
        private PadScreen ResolvePadScreen()
        {
            if (_padTestRoot != null && _padTestRoot.gameObject.activeInHierarchy && PadFront(_padTestRoot))
                return new PadScreen("test", _padTestKind, _padTestRoot);
            // A Picker reads the pad itself (its cursor is the highlight; the stick steps it too).
            if (Picker.AnyOpen) return Picker.Root is RectTransform picker ? new PadScreen("picker", PadKind.Own, picker) : PadScreen.Pointer("picker");
            if (_storyScreen != null && _storyScreen.IsOpen && StoryRoot() is RectTransform story && PadFront(story))
            {
                _padStory ??= new PadStory(story, _storyScreen);
                return new PadScreen("story", PadKind.Own, story);
            }
            if (_title != null && _title.IsOpen && PadFront(_title.Root)) return new PadScreen("title", PadKind.Frame, _title.Root);
            if (_settings != null && _settings.IsOpen && PadFront(_settings.Root)) return new PadScreen("settings", PadKind.Frame, _settings.Root);
            if (_menu != null && _menu.IsOpen && PadFront(_menu.Root)) return new PadScreen(_menu.OverDuel ? "pause" : "menu", PadKind.Frame, _menu.Root);
            // The deck editor (C3, DeckEditor.Pad): the frame and the marker; the pointer under the Album and under Find in packs
            // (what DeckEditor.PadScreenNow names), and while something not its own covers it.
            if (_editor != null && _editor.IsOpen)
            {
                var editor = _editor.PadScreenNow();
                return editor.Root is RectTransform editorRoot && !PadFront(editorRoot) ? PadScreen.Pointer("editor") : editor;
            }
            // An ArrowNav screen in front (it read its keys this frame or the last): its list, then the buttons around it.
            if (ArrowNav.ScreenInFront && ArrowNav.FrontOwner is RectTransform owner && OverlayOf(owner) is RectTransform listRoot
                && PadLists.Contains(listRoot.name) && PadFront(listRoot))
            {
                _padListRoot = listRoot;
                return new PadScreen("list:" + listRoot.name, PadKind.List, listRoot);
            }
            // Its buy question (KeyConfirm) up: the list stops reading its keys, but the screen is still this one (A is yes,
            // B cancels, the d-pad leaves nothing, no pointer).
            if (KeyConfirm.AnyOpen && _padListRoot != null && _padListRoot.gameObject.activeInHierarchy && PadFront(_padListRoot))
                return new PadScreen("list:" + _padListRoot.name, PadKind.List, _padListRoot);
            _padListRoot = null;
            // The versus page, the results (their unlock cards too) and the guests' list.
            if (_scenes != null && _scenes.IsOpen && _scenes.ScreenRoot is RectTransform scenes && PadFront(scenes)
                && (_scenes.UnlockShowing || _scenes.PadView == "versus" || _scenes.PadView == "results" || _scenes.PadView == "guests"))
                return new PadScreen("scenes:" + (_scenes.UnlockShowing ? "unlock" : _scenes.PadView), PadKind.Frame, scenes);
            if (_bracketScreen != null && (_bracketScreen.IsOpen || _bracketScreen.EntryOpen) && BracketRoot() is RectTransform bracket && PadFront(bracket))
                return new PadScreen("bracket", PadKind.Frame, bracket);
            if (_campaignScreen != null && _campaignScreen.IsOpen && !_campaignScreen.PadPanelOpen && PadFront(_campaignScreen.Root))
                return new PadScreen("campaign", PadKind.Frame, _campaignScreen.Root);
            // The duel board (C2, BoardView.Pad): when nothing above is in front of it (a screen over it covers its middle).
            if (_view != null && _view.PadRoot is RectTransform board && PadFront(board) && !_view.AttractMode)
                return new PadScreen("board", PadKind.FrameMarker, board);
            return PadScreen.Pointer("other");
        }

        /// <summary>The topmost thing at the root's centre is the screen's own (nothing is over it there).</summary>
        private static bool PadFront(RectTransform root) => root != null && ArrowNav.InFront(root, root);

        /// <summary>The overlay a thing is drawn on (Ui.Overlay's root: the child of its top canvas).</summary>
        private static RectTransform? OverlayOf(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas == null) return null;
            var top = canvas.rootCanvas.transform;
            Transform t = rt;
            while (t.parent != null && t.parent != top) t = t.parent;
            return t.parent == top ? t as RectTransform : null;
        }

        private RectTransform? BracketRoot() => _bracketRoot != null ? _bracketRoot : _bracketRoot = _bracketScreen.transform.Find("BracketCanvas/Bracket") as RectTransform;
        private RectTransform? StoryRoot() => _storyRoot != null ? _storyRoot : _storyRoot = _storyScreen.transform.Find("StoryCanvas/Story") as RectTransform;

        /// <summary>A story scene in the Highlight style: A shows the next line (as a click on the scene does), once a press.</summary>
        private sealed class PadStory : IPadScreen
        {
            private readonly StoryScreen _story;
            public PadStory(RectTransform root, StoryScreen story)
            {
                Owner = root;
                _story = story;
                PadFocus.Register(this);
            }
            public RectTransform Owner { get; }
            public bool PadMove(Vector2Int dir, bool repeat) => true;
            /// <summary>A: the scene's click (the line typed out, else the next). B: its Skip button. Nothing else on it is clickable.</summary>
            public bool PadButton(PadAction action)
            {
                if (action == PadAction.Select) { _story.Advance(); return true; }
                if (action == PadAction.Back) { _story.Skip(); return true; }
                return false;
            }
            public string? PadLegend => ControllerBindings.Cached("story", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  next line  ·  {ControllerBindings.Label(PadAction.Back)}  skip  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
        }
    }
}
#endif
