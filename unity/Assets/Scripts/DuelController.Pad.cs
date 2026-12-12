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
        /// <remarks>Runs every frame: no allocation (ids are made once, no LINQ; C4c E.10.6 trap 9).</remarks>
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
            // The screens that name themselves (C4c, IPadSource): the first open and in front, in the order they were added.
            var mutant = PadFocus.DebugPadMutant;
            if (mutant != "x:nosources")
            {
                var sources = PadFocus.Sources;
                bool live = true;
                if (mutant == "x:alloc") { sources = new List<IPadSource>(sources); live = false; } // (the mutant: a copy a frame, for -padcheck X9)
                for (int i = 0; i < sources.Count; i++)
                {
                    var source = sources[i];
                    // A screen destroyed without RemoveSource (a MonoBehaviour source): dropped.
                    if (source == null || (source is UnityEngine.Object unity && unity == null))
                    {
                        PadFocus.RemoveSource(source!);
                        if (live) i--;
                        continue;
                    }
                    PadScreen? named;
                    try { named = source.PadScreenNow(); }
                    catch (System.Exception e)
                    {
                        // One broken screen never turns every screen into the pointer: it is skipped (and said once).
                        if (_padSourceFailed.Add(source)) Debug.LogWarning($"PadFocus: a screen's PadScreenNow failed ({e.Message}); it is skipped");
                        continue;
                    }
                    if (named is PadScreen found && found.Root != null) return found;
                }
            }
            // The deck editor (C3, DeckEditor.Pad): the frame and the marker; the pointer under the Album and under Find in packs
            // (what DeckEditor.PadScreenNow names). Something not its own over it (the shop's question and opening, C4c): the rules
            // below name it, and only when none does is it the editor's pointer.
            PadScreen? underEditor = null;
            if (_editor != null && _editor.IsOpen)
            {
                var editor = _editor.PadScreenNow();
                if (editor.Root is RectTransform editorRoot)
                {
                    if (PadFront(editorRoot)) return editor;
                    underEditor = PadScreen.Pointer("editor");
                }
                else underEditor = editor;
                if (mutant == "x:editorwall") return underEditor.Value; // (as before C4c: the editor walled what covered it)
            }
            // A list screen's panel that went (destroyed): its zone and model go too.
            if (_padPanel == null && !ReferenceEquals(_padPanel, null)) DropPadPanel();
            int frame = Time.frameCount;
            // An ArrowNav screen in front (it read its keys this frame or the last): its list, then the buttons around it.
            if (ArrowNav.ScreenInFront && ArrowNav.FrontOwner is RectTransform owner && OverlayOf(owner) is RectTransform listRoot
                && PadListIds(listRoot, out var ids) && PadFront(listRoot))
            {
                _padListRoot = listRoot;
                _padListSeen = frame;
                return new PadScreen(ids.list, PadKind.List, listRoot);
            }
            if (_padListRoot != null && _padListRoot.gameObject.activeInHierarchy && PadFront(_padListRoot) && PadListIds(_padListRoot, out var was))
            {
                // The frames it has been in front without a read: counted from its last read, or from when it came back in front
                // (a cover over it, the pause menu or a Picker, just closed), whichever is later.
                if (_padListSeen < frame - 1 && mutant != "x:quietfrom") _padListQuietFrom = frame;
                _padListSeen = frame;
                int quiet = frame - Mathf.Max(ArrowNav.FrontFrame, _padListQuietFrom - 1);
                // Its buy question (KeyConfirm) up: the list stops reading its keys, but the screen is still this one (A is yes,
                // B cancels, the d-pad leaves nothing, no pointer). A gap of a few frames in its reads (a buy just done, its own
                // keys acting) is still the list.
                if (mutant == "x:nopanel" || quiet <= (mutant == "x:noframes" ? 1 : 3) || (KeyConfirm.AnyOpen && KeyConfirm.IsUnder(TopOf(_padListRoot))))
                    return new PadScreen(was.list, PadKind.List, _padListRoot);
                // The screen's own panel over its list (Sell spares, the desk's special order and slab reveal, C4c): the list reads
                // nothing for more than 3 frames and a panel of its own covers it, so the frame takes the panel's buttons (found
                // under it; it starts on its primary; B closes it). No panel (a list with nothing to read): as before C4c.
                if (PadPanelRoot(_padListRoot) is RectTransform panel) return new PadScreen(was.panel, PadKind.Frame, panel);
            }
            // A list screen's buy question with no list read before it (the shop's, over the deck editor's Find in packs).
            else if (KeyConfirm.AnyOpen && ListQuestionInFront() is RectTransform asked && PadListIds(asked, out var askedIds))
            {
                _padListRoot = asked;
                _padListSeen = frame;
                return new PadScreen(askedIds.list, PadKind.List, asked);
            }
            _padListRoot = null;
            // The versus page, the results (their unlock cards too), the guests' list, and every other view that names itself.
            if (_scenes != null && _scenes.IsOpen && _scenes.ScreenRoot is RectTransform scenes && PadFront(scenes)
                && (_scenes.UnlockShowing || _scenes.PadView != null))
                return new PadScreen(ScenesId(_scenes.UnlockShowing ? "unlock" : _scenes.PadView!), PadKind.Frame, scenes);
            if (_bracketScreen != null && (_bracketScreen.IsOpen || _bracketScreen.EntryOpen) && BracketRoot() is RectTransform bracket && PadFront(bracket))
                return new PadScreen("bracket", PadKind.Frame, bracket);
            if (_campaignScreen != null && _campaignScreen.IsOpen && !_campaignScreen.PadPanelOpen && PadFront(_campaignScreen.Root))
                return new PadScreen("campaign", PadKind.Frame, _campaignScreen.Root);
            // The duel board (C2, BoardView.Pad): when nothing above is in front of it (a screen over it covers its middle).
            if (_view != null && _view.PadRoot is RectTransform board && PadFront(board) && !_view.AttractMode)
                return new PadScreen("board", PadKind.FrameMarker, board);
            return underEditor ?? PadScreen.Pointer("other");
        }

        /// <summary>The topmost thing at the root's centre is the screen's own (nothing is over it there).</summary>
        private static bool PadFront(RectTransform root) => root != null && PadFocus.InFront(root);

        // ---- Hold B to skip to your turn (JAK-116, owner 2026-12-12) ------------------------------------------------------------

        /// <summary>How long B must be held on the opponent's turn to skip to yours (seconds, real time).</summary>
        public const float HoldSkipSeconds = 1.5f;
        /// <summary>The panel shows once B has been held this long (a tap shows nothing).</summary>
        private const float HoldSkipShowAfter = 0.12f;

        private bool _holdSkipOn;
        private float _holdSkipFor;
        /// <summary>For checks: skips the hold has asked for (each one RequestSkip).</summary>
        internal int DebugHoldSkips;

        /// <summary>
        /// Whether a press of B may start the hold now: your own duel on the opponent's turn where "Skip to my turn" applies
        /// (CanSkipTurn), nothing asked of you, nothing over the field, the board in front, and no B closed something this press.
        /// </summary>
        private bool PadHoldSkipCan() =>
            PadSettings.DebugFbMutant != "fb:holdskip" && !Picker.AnyOpen && _human != null && CanSkipTurn() && _view.Prompt.Current == null
            && _view.NothingOverField && !_view.BackClosedThisFrame && BoardInFront;

        /// <summary>B pressed where the hold may start: it starts (the panel shows once it's held a moment).</summary>
        private void PadHoldSkipStart()
        {
            _holdSkipOn = true;
            _holdSkipFor = 0;
        }

        private void PadHoldSkipStop()
        {
            _holdSkipOn = false;
            _holdSkipFor = 0;
            _view.HideHoldSkip();
        }

        /// <summary>
        /// Each frame while the hold is on: B let go, or skipping no longer allowed (a decision of yours, something over the field,
        /// another screen in front), ends it with nothing done; held <see cref="HoldSkipSeconds"/>, the turn is skipped, once
        /// (as "Skip to my turn" does: RequestSkip).
        /// </summary>
        private void PadHoldSkipUpdate()
        {
            if (!_holdSkipOn) return;
            bool still = ControllerSupport.IsHeld(PadAction.Back) && !Picker.AnyOpen && _human != null && CanSkipTurn() && _view.Prompt.Current == null
                         && _view.NothingOverField && BoardInFront;
            if (!still) { PadHoldSkipStop(); return; }
            _holdSkipFor += Time.unscaledDeltaTime;
            if (_holdSkipFor >= HoldSkipSeconds)
            {
                PadHoldSkipStop();
                DebugHoldSkips++;
                _view.RequestSkip();
                return;
            }
            if (_holdSkipFor >= HoldSkipShowAfter)
                _view.ShowHoldSkip(_holdSkipFor / HoldSkipSeconds, ControllerBindings.Cached("holdskip", () => $"Hold {ControllerBindings.Label(PadAction.Back)} to skip turn"));
        }

        /// <summary>For checks: the hold is under way, and for how long (seconds).</summary>
        internal (bool on, float seconds) DebugHoldSkip => (_holdSkipOn, _holdSkipFor);

        /// <summary>A list overlay's ids, made once ("list:Shop", "list:Shop:panel"); false when it isn't on the list.</summary>
        private readonly Dictionary<RectTransform, (string? list, string? panel)> _padListIds = new Dictionary<RectTransform, (string?, string?)>();
        private bool PadListIds(RectTransform root, out (string list, string panel) ids)
        {
            if (!_padListIds.TryGetValue(root, out var known))
            {
                var name = root.name; // (Unity makes a new string each time it is read: once a root)
                known = PadLists.Contains(name) ? ("list:" + name, "list:" + name + ":panel") : ((string?)null, (string?)null);
                _padListIds[root] = known;
            }
            ids = (known.list ?? "", known.panel ?? "");
            return known.list != null;
        }

        private static readonly Dictionary<string, string> ScenesIds = new Dictionary<string, string>();
        private static string ScenesId(string view)
        {
            if (!ScenesIds.TryGetValue(view, out var id)) ScenesIds[view] = id = "scenes:" + view;
            return id;
        }

        /// <summary>The topmost thing at a root's centre (null: nothing).</summary>
        private static Transform? TopOf(RectTransform root) =>
            PadFocus.TopAt(RectTransformUtility.WorldToScreenPoint(null, root.TransformPoint(root.rect.center)));

        /// <summary>A KeyConfirm in front at the screen's middle, on a list screen's overlay: that overlay (else null).</summary>
        private RectTransform? ListQuestionInFront()
        {
            var top = PadFocus.TopAt(new Vector2(Screen.width / 2f, Screen.height / 2f));
            if (!KeyConfirm.IsUnder(top) || !(top is RectTransform topRt)) return null;
            return OverlayOf(topRt);
        }

        private int _padListSeen = -10, _padListQuietFrom = -10;
        private readonly HashSet<IPadSource> _padSourceFailed = new HashSet<IPadSource>();

        /// <summary>
        /// A list screen's own panel: the child of its overlay on top at the overlay's centre, when it is a panel (stretched over
        /// the whole screen, as Sell spares, the special order and the slab reveal are; never a KeyConfirm), else null. A zone over
        /// it starts the frame on its primary button (the red one); a model of its own takes B (its Close or Cancel).
        /// </summary>
        private RectTransform? PadPanelRoot(RectTransform listRoot)
        {
            Transform? t = TopOf(listRoot);
            while (t != null && t.parent != listRoot) t = t.parent;
            if (!(t is RectTransform panel) || !IsPanel(panel)) return null;
            if (panel != _padPanel) TakePadPanel(panel);
            return panel;
        }

        /// <summary>A new panel: its zone and model. (Apart, so the lambda's closure is made only here, not on every frame's call.)</summary>
        private void TakePadPanel(RectTransform panel)
        {
            DropPadPanel();
            _padPanel = panel;
            PadFocus.Zones(panel, new PadZone { Id = "panel", Area = panel, StartAt = () => PrimaryIn(panel) });
            _padPanelModel = new PadListPanel(panel);
        }
        private RectTransform? _padPanel;
        private PadListPanel? _padPanelModel;

        /// <summary>A child stretched over its whole parent (a panel over the screen), not a KeyConfirm.</summary>
        private static bool IsPanel(RectTransform rt) =>
            rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one && rt.sizeDelta.sqrMagnitude < 1f && !KeyConfirm.IsUnder(rt);

        /// <summary>The last panel's zone and model go (it closed, or another came).</summary>
        private void DropPadPanel()
        {
            if (!ReferenceEquals(_padPanel, null)) PadFocus.Clear(_padPanel!);
            if (_padPanelModel != null) PadFocus.Unregister(_padPanelModel);
            _padPanel = null;
            _padPanelModel = null;
        }

        /// <summary>For checks: the list panel's zone and model are still held (a destroyed panel's must not be).</summary>
        internal bool DebugPadPanelHeld => !ReferenceEquals(_padPanel, null);

        /// <summary>
        /// A list screen's own panel in the Highlight style (C4c): B is its Close or Cancel (one level), and always B's, so it never
        /// reaches the screen under it nor the duel's prompt. Everything else is the frame's.
        /// </summary>
        private sealed class PadListPanel : IPadScreen
        {
            public PadListPanel(RectTransform panel)
            {
                Owner = panel;
                PadFocus.Register(this);
            }
            public RectTransform Owner { get; }
            public bool PadMove(Vector2Int dir, bool repeat) => false;
            public bool PadButton(PadAction action)
            {
                if (action != PadAction.Back || Picker.AnyOpen) return false;
                if (Owner == null) return true;
                foreach (var b in Owner.GetComponentsInChildren<UnityEngine.UI.Button>())
                {
                    if (!b.isActiveAndEnabled || !b.interactable) continue;
                    var label = b.GetComponentInChildren<UnityEngine.UI.Text>()?.text ?? "";
                    if (label.StartsWith("Close") || label.StartsWith("Cancel") || label.StartsWith("Back")) { b.onClick.Invoke(); break; }
                }
                return true;
            }
            public string? PadLegend => ControllerBindings.Cached("listpanel", () =>
                $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  close  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
        }

        /// <summary>A panel's primary button (coloured the theme's Primary: Sell, Order...), the frame's start there; else null.</summary>
        private static RectTransform? PrimaryIn(RectTransform panel)
        {
            if (panel == null) return null;
            var primary = UiTheme.Current.Primary;
            foreach (var b in panel.GetComponentsInChildren<UnityEngine.UI.Button>())
            {
                if (!b.isActiveAndEnabled || !b.interactable || b.targetGraphic == null) continue;
                var c = b.targetGraphic.color;
                if (Mathf.Abs(c.r - primary.r) < 0.01f && Mathf.Abs(c.g - primary.g) < 0.01f && Mathf.Abs(c.b - primary.b) < 0.01f) return (RectTransform)b.transform;
            }
            return null;
        }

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
