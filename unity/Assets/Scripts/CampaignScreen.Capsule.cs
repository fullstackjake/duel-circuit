using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Time Capsule's screens (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.3, stage U1): "Gus's back room", a tab after the
    /// hub's district tabs once the mode opens (owner decision 2; absent before: a shut mode changes nothing on the hub). It opens
    /// a screen of its own over the hub: the boxes, a box's shelf of labels (a Tape picked), the pay confirm, the pack replay
    /// (CampaignScreen.CapsulePacks), the build step (Auto-build in U1; the hand editor is U2's, behind <see cref="CapsuleEditDeck"/>),
    /// the seat card, each round's result, the end card and the Log. Every DP change is the engine's (the entry in
    /// <see cref="CapsulePlay.Start"/>); nothing here pays, and the pile's cards never reach your binder.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        // ---- Events to the controller ---------------------------------------------------------------------------------------

        /// <summary>Duel! on the seat card: the round's duel (the controller begins it live and saves). The screen has hidden itself.</summary>
        public event Action? CapsuleDuelStart;
        /// <summary>Capsule scenes to play: events, placeholders, then what follows. The screen has hidden itself.</summary>
        public event Action<List<string>, Dictionary<string, string>, Action>? CapsuleStory;
        /// <summary>Build by hand (stage U2's capsule editor). With nobody listening (U1) the button isn't drawn.</summary>
        public event Action? CapsuleEditDeck;

        /// <summary>For checks: the hub doesn't raise the capsule's unlock scene (a check walking a save with the mode shut).</summary>
        public static bool HoldCapsuleInvite;

        /// <summary>For checks (the mutant rows): called after a paid capsule's Start, with the DP before it (null: nothing).</summary>
        public static Action<int>? DebugAfterCapsulePay;

        /// <summary>For checks: the screen acts as if nobody listens to <see cref="CapsuleEditDeck"/> (U1's state: no hand editor).</summary>
        public static bool DebugNoHandEditor;

        /// <summary>Whether "Build by hand" can be offered: someone listens to <see cref="CapsuleEditDeck"/> (stage U2's editor).</summary>
        private bool CapsuleHandEditor => CapsuleEditDeck != null && !DebugNoHandEditor;

        private enum CapView { Boxes, Shelf, Log, Wall }

        private RectTransform? _capRoot;
        private RectTransform _capBody = null!;
        private Text _capWallet = null!, _capStatus = null!;
        private CapView _capView;
        private string _capBox = "";
        private int _capLevel = -1;
        /// <summary>The label waiting on the pay confirm (null: none).</summary>
        private int? _capConfirm;
        /// <summary>A click asked twice (Leave the capsule), waiting for its second click.</summary>
        private string? _capArmed;
        /// <summary>True while LeaveClicked redraws to arm itself: any other redraw disarms.</summary>
        private bool _capArming;
        private CapsuleDuelResult? _capResult;
        private string _capResultWho = "", _capResultLine = "";
        /// <summary>The day's turn the shown result's own count made (null: none; a settled round never has one).</summary>
        private string? _capResultTurn;
        private Action? _capResultNext;
        /// <summary>A recorded capsule duel whose result hasn't shown yet: the next OpenCapsule shows it first.</summary>
        private (CapsuleDuelResult result, string who, string line, string? turn)? _capPending;
        /// <summary>The sitting (its counter) whose last pack was just opened: its cards stay on show until "To the build".</summary>
        private int? _capLastPack;
        /// <summary>The button the focus goes back to at the next draw (a confirm's label, a picker's select box), by key.</summary>
        private string? _capFocusKey;
        /// <summary>The focusable things drawn, by key (buttons and the two select boxes).</summary>
        private readonly Dictionary<string, RectTransform> _capFocusables = new Dictionary<string, RectTransform>();
        /// <summary>The seat card's day cost line (refreshed while it shows) and Update's frame count for it.</summary>
        private Text? _capCost;
        private int _capCostTick;

        /// <summary>For checks: the key of the thing the last draw (or a picker's close) put the focus on ("" none).</summary>
        public string DebugCapsuleFocusKey { get; private set; } = "";
        /// <summary>For checks: whether Leave is armed (its "click again").</summary>
        public bool DebugCapsuleArmed => _capArmed != null;
        /// <summary>For checks: a tape picked as its picker would.</summary>
        public void DebugCapsulePickTape(int level) => CapPickedTape(level.ToString());
        /// <summary>For checks: the box picker closed with no choice, as its Escape would.</summary>
        public void DebugCapsulePickerClosed(string key) => CapPickerClosed(key);

        /// <summary>For checks: what the capsule screen shows: its panel, its rows as drawn, and its buttons by key.</summary>
        public string CapsulePanel { get; private set; } = "";
        public List<string> CapsuleRows { get; } = new List<string>();
        public Dictionary<string, Action> CapsuleButtons { get; } = new Dictionary<string, Action>();
        public bool CapsuleShown => _capRoot != null && _capRoot.gameObject.activeSelf;

        private Capsules CapData => _state.Capsules;
        private Profile CapProfile => _state.Profile!;

        /// <summary>Whether the way in shows: the mode open, or a capsule still on the table (its box shut since).</summary>
        private bool CapsuleReachable(Profile p) => _state.CapsuleOpen || p.Capsule.Active != null;

        // ---- The hub's tab ----------------------------------------------------------------------------------------------------

        private Button? _capsuleTab;
        private const float CapsuleTabW = 176;
        private const string CapsuleSeen = "district:capsule";

        /// <summary>The "Gus's back room" tab, built with the district switch and hidden until the mode opens (BuildDistricts' hook).</summary>
        private void BuildCapsuleTab(RectTransform box)
        {
            _capsuleTab = Ui.BoxButton(box, 0, 0, CapsuleTabW, 36, "Gus's back room", () => OpenCapsule(), TextRole.Label);
            _capsuleTab.name = "CapsuleTab";
            var label = _capsuleTab.GetComponentInChildren<Text>();
            label.supportRichText = true;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = UiTheme.Floor;
            label.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            _capsuleTab.gameObject.SetActive(false);
        }

        /// <summary>
        /// ShowDistricts' hook after the Road's: with the mode open, the back room's tab goes last and the switch widens left again
        /// (the map's title shrinks to the room left). With the mode shut nothing here runs.
        /// </summary>
        private void LayOutCapsuleTab(Profile profile)
        {
            if (_capsuleTab == null) return;
            bool open = CapsuleReachable(profile);
            _capsuleTab.gameObject.SetActive(open);
            if (!open) return;
            var box = (RectTransform)_districts.transform;
            float right = box.anchoredPosition.x + box.sizeDelta.x, old = box.sizeDelta.x;
            float width = old + 6 + CapsuleTabW;
            box.anchoredPosition = new Vector2(right - width, box.anchoredPosition.y);
            box.sizeDelta = new Vector2(width, box.sizeDelta.y);
            ((RectTransform)_capsuleTab.transform).anchoredPosition = new Vector2(old + 6, 0);
            _mapTitle.rectTransform.sizeDelta = new Vector2(Mathf.Max(90, right - width - 40 - 12), _mapTitle.rectTransform.sizeDelta.y);
            var T = UiTheme.Current;
            var label = _capsuleTab.GetComponentInChildren<Text>();
            label.text = profile.Seen.Contains(CapsuleSeen) ? "Gus's back room" : $"Back room <color={T.GoodHex}>(new)</color>";
            _capsuleTab.targetGraphic.color = T.ButtonOff;
            label.color = T.TextDim;
        }

        /// <summary>After the title's text: cut to one line in its room when the back room's tab took some.</summary>
        private void FitCapsuleTitle(Profile profile)
        {
            if (_capsuleTab == null || !CapsuleReachable(profile)) return;
            _mapTitle.resizeTextForBestFit = true;
            _mapTitle.resizeTextMinSize = UiTheme.Floor;
            _mapTitle.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_mapTitle, UiTheme.Floor);
            // With the back room's tab the title rarely fits: never cut mid-word ("climb from the loc…"). It keeps its head
            // ("THE CIRCUIT MAP"), the part before its first "  ·  ", and drops the rest when the whole line doesn't fit.
            var text = _mapTitle.text;
            int dot = text.IndexOf("  ·  ", StringComparison.Ordinal);
            if (text.EndsWith("…", StringComparison.Ordinal) && dot > 0)
            {
                _mapTitle.text = text.Substring(0, dot);
                _mapTitle.resizeTextForBestFit = true; // (OneLine turned it off: the head gets its full size back)
                Ui.OneLine(_mapTitle, UiTheme.Floor);
            }
        }

        /// <summary>For checks: whether the hub's map title had to be cut (an ellipsis on show).</summary>
        public bool DebugMapTitleCut => _mapTitle.text.EndsWith("…", StringComparison.Ordinal);

        /// <summary>The end of every Open: the back room's unlock scene once the mode opens, when nothing else closed the screen.</summary>
        private void CapsuleOnOpen()
        {
            if (HoldCapsuleInvite || !IsOpen || _state.Profile == null) return;
            if (_state.CapsuleDue) StoryEvents?.Invoke(new[] { Capsules.OpenEvent });
        }

        /// <summary>For checks: the back room's tab clicked (false when it isn't there to click).</summary>
        public bool DebugClickCapsuleTab()
        {
            if (_capsuleTab == null || !_capsuleTab.gameObject.activeInHierarchy || !_capsuleTab.interactable) return false;
            _capsuleTab.onClick.Invoke();
            return true;
        }

        /// <summary>For checks: the capsule screen's overlay (null before it is first built).</summary>
        public RectTransform? DebugCapsuleRoot => _capRoot;

        /// <summary>For checks: whether the hub shows the back room's tab.</summary>
        public bool DebugCapsuleTabShown => _capsuleTab != null && _capsuleTab.gameObject.activeInHierarchy;

        /// <summary>For checks: one of the capsule screen's buttons pressed by its key (false when it isn't on screen).</summary>
        public bool DebugCapsulePress(string key)
        {
            if (!CapsuleShown || !CapsuleButtons.TryGetValue(key, out var act)) return false;
            act();
            return true;
        }

        /// <summary>For checks: the status line under the capsule screen, tags out.</summary>
        public string DebugCapsuleStatus => _capStatus == null ? "" : System.Text.RegularExpressions.Regex.Replace(_capStatus.text, "<.*?>", "");

        /// <summary>For checks: a view shown ("boxes", "shelf:&lt;box&gt;", "log").</summary>
        public void DebugCapsuleView(string view)
        {
            _capConfirm = null;
            _capArmed = null;
            if (view == "log") _capView = CapView.Log;
            else if (view == "wall") { _capView = CapView.Wall; _capWallPin = null; }
            else if (view.StartsWith("shelf:")) { _capView = CapView.Shelf; _capBox = view.Substring(6); }
            else _capView = CapView.Boxes;
            if (!CapsuleShown) OpenCapsule(); else DrawCapsule();
        }

        // ---- Open, close, keys --------------------------------------------------------------------------------------------

        /// <summary>
        /// Gus's back room over the hub (the hub closes under it). A capsule duel still live here was left mid-way: settled as
        /// its round's loss first, with a line; a recorded result not yet seen shows first.
        /// </summary>
        public void OpenCapsule(string? notice = null)
        {
            if (_state.Profile is not Profile p || !CapsuleReachable(p)) return;
            Close();
            UiTheme.Current = UiTheme.MainStreet;
            if (p.Seen.Add(CapsuleSeen)) _state.Save();
            if (p.Capsule.Live != null && _state.SettleCapsuleLive())
            {
                _state.Save();
                notice = string.Join("  ·  ", new[] { notice ?? "", _state.AlleyNotice }.Where(s => s.Length > 0));
                _state.AlleyNotice = "";
            }
            if (_state.CapsuleSettled is CapsuleDuelResult settled && _capResult == null)
            {
                _capResult = settled;
                _capResultWho = "";
                _capResultLine = "";
                _capResultTurn = null; // (a settled round made no turn: never another duel's line)
                // Its Continue plays the scenes the settle queued (the controller's CapsuleStory), then the capsule again.
                var events = settled.Events.ToList();
                var fill = _state.CapsuleFill(p.Capsule.Active?.Box ?? _capBox, settled.Wins);
                _capResultNext = events.Count == 0 ? null : () =>
                {
                    if (CapsuleStory != null) CapsuleStory.Invoke(events, fill, () => OpenCapsule());
                    else OpenCapsule();
                };
            }
            _state.CapsuleSettled = null;
            if (_capPending is { } pend && _capResult == null)
            {
                _capResult = pend.result;
                _capResultWho = pend.who;
                _capResultLine = pend.line;
                _capResultTurn = pend.turn;
                _capResultNext = null;
            }
            _capPending = null;
            if (_capLevel < 0 || _capLevel > p.Capsule.LevelOpen) _capLevel = p.Capsule.LevelOpen;
            BuildCapsule();
            DrawCapsule();
            if (!string.IsNullOrEmpty(notice)) _capStatus.text = notice;
        }

        /// <summary>The capsule's screen hidden for a duel or a scene (it comes back with <see cref="OpenCapsule"/>).</summary>
        public void HideCapsule()
        {
            if (_capRoot != null) _capRoot.gameObject.SetActive(false);
        }

        /// <summary>Back to the hub.</summary>
        public void CloseCapsule()
        {
            HideCapsule();
            _capArmed = null;
            _capConfirm = null;
            CapWallLeft(); // (from the wall or a list: the next visit starts on the boxes)
            _state.Save();
            Open();
        }

        /// <summary>Escape or the pad's back, one step at a time: a click asked twice disarmed, the confirm cancelled, a view back to the boxes, else the hub.</summary>
        public void CapsuleBack()
        {
            if (!CapsuleShown) return;
            if (_capArmed != null) { _capFocusKey = _capArmed; _capArmed = null; DrawCapsule(); return; } // (the frame stays on what was armed)
            if (_capConfirm != null) { CapConfirmCancel(); return; }
            if (_capResult != null) return; // a result waits for its Continue
            if (_capView == CapView.Wall) { CapWallBack(); return; } // (CampaignScreen.CapsuleWall: a list back to the wall, the wall back where it opened from)
            if (_capView == CapView.Shelf) _capFocusKey = "box:" + _capBox; // (the frame back on the box's own "See the shelf")
            if (_capView != CapView.Boxes) { _capView = CapView.Boxes; DrawCapsule(); return; }
            CloseCapsule();
        }

        private CapsuleRun? CapsuleActive => _state.Profile?.Capsule.Active;

        /// <summary>CampaignScreen.Update's hook: the capsule's Escape. True when its screen is up (the hub's keys don't run).</summary>
        private bool CapsuleKeys()
        {
            if (!CapsuleShown) return false;
            CapsuleCostUpdate();
            if (_capRoot == null || !ArrowNav.InFront(_capRoot, _capWallet.rectTransform) || ArrowNav.TypingSomewhere() || Picker.AnyOpen) return true;
#if ENABLE_INPUT_SYSTEM
            bool esc = false;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled) esc |= k.escapeKey.wasPressedThisFrame;
#else
            bool esc = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (esc) CapsuleBack();
            return true;
        }

        /// <summary>The seat card's day cost line, every few frames while it shows (the day may turn or another event spend under it).</summary>
        private void CapsuleCostUpdate()
        {
            if (_capCost == null || CapsulePanel != "seat" || ++_capCostTick % 5 != 0) return;
            var text = _state.CostText(CalendarEvents.Capsule);
            if (_capCost.text != text) _capCost.text = text;
            var T = UiTheme.Current;
            _capCost.color = _state.CostOverflows(CalendarEvents.Capsule) ? T.Warn : T.TextMuted;
            DebugCapsuleCost = text;
        }

        /// <summary>For checks: the seat card's cost line as last refreshed.</summary>
        public string DebugCapsuleCost { get; private set; } = "";
        /// <summary>For checks: the cost line's text on screen now ("" with no seat card).</summary>
        public string DebugCapsuleCostShown => _capCost != null ? _capCost.text : "";
        /// <summary>For checks: puts stale words on the cost line, so a check sees the refresh write it back.</summary>
        public void DebugCapsuleCostStale() { if (_capCost != null) _capCost.text = "stale"; }

        // ---- Layout ---------------------------------------------------------------------------------------------------------

        private void BuildCapsule()
        {
            if (_capRoot != null)
            {
#if ENABLE_INPUT_SYSTEM
                PadFocus.Clear(_capRoot);
#endif
                Destroy(_capRoot.parent != null ? _capRoot.parent.gameObject : _capRoot.gameObject);
            }
            var T = UiTheme.Current;
            _capRoot = Ui.Overlay(transform, "Capsule", 13);
            Ui.Image(_capRoot, T.Base);
            Ui.Image(Ui.Box(_capRoot, 0, 0, 1920, 90), T.Deep);
            Typography.Strong(Ui.Text(Ui.Box(_capRoot, 40, 0, 560, 90), "GUS'S TIME CAPSULE", TextRole.Title, T.Sign, TextAnchor.MiddleLeft));
            _capWallet = Ui.Text(Ui.Box(_capRoot, 620, 0, 600, 90), "", TextRole.Heading, T.Gold, TextAnchor.MiddleLeft);
            _capWallet.supportRichText = true;
            _capWallet.resizeTextForBestFit = true;
            _capWallet.resizeTextMinSize = UiTheme.Floor;
            _capWallet.resizeTextMaxSize = UiTheme.Size(TextRole.Heading);
            _capWallButton = Ui.BoxButton(_capRoot, 1240, 22, 160, 46, "The wall", OpenCapWall, TextRole.Label); // (CampaignScreen.CapsuleWall)
            _capLogButton = Ui.BoxButton(_capRoot, 1420, 22, 170, 46, "The Log", () => { if (_capResult != null) return; _capConfirm = null; _capArmed = null; _capView = CapView.Log; DrawCapsule(); }, TextRole.Label);
            Ui.BoxButton(_capRoot, 1610, 22, 270, 46, "Back to the shop", CloseCapsule, TextRole.Label);
            _capStatus = Ui.Text(Ui.Box(_capRoot, 40, 1018, 1840, 50), "", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            _capStatus.supportRichText = true;
            _capStatus.resizeTextForBestFit = true;
            _capStatus.resizeTextMinSize = UiTheme.Floor;
            _capStatus.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            _capBody = Ui.Box(_capRoot, 0, 96, 1920, 916);
            PadCapsuleZones();
        }

        /// <summary>Redraws the view shown (the wallet and the body).</summary>
        private void DrawCapsule()
        {
            if (_capRoot == null || _state.Profile is not Profile p) return;
            var T = UiTheme.Current;
            _capRoot.gameObject.SetActive(true);
            // (Off first: Destroy waits for the frame's end, and the old view's buttons must not be the new view's start or focus.)
            for (int i = _capBody.childCount - 1; i >= 0; i--) { var old = _capBody.GetChild(i).gameObject; old.SetActive(false); Destroy(old); }
            CapsuleButtons.Clear();
            CapsuleRows.Clear();
            _capFocusables.Clear();
            _capCost = null;
            // Leave's "click again" lasts only until something else happens: any redraw but its own arming disarms it.
            if (!_capArming) _capArmed = null;
            var s = p.Capsule;
            _capWallet.text = $"{p.Dp:N0} DP   <size={UiTheme.Size(TextRole.Body)}><color={T.TextDimHex}>Tape {s.LevelOpen} open · {s.Finished} capsule{(s.Finished == 1 ? "" : "s")} finished</color></size>";
            CapsuleButtons["back"] = CloseCapsule;
            CapsuleButtons["log"] = () => { _capConfirm = null; _capArmed = null; _capView = CapView.Log; DrawCapsule(); };
            CapsuleButtons["wall"] = OpenCapWall;
            CapHeaderFor(_capResult != null); // (a result waits for its Continue: The wall and The Log are off under it)
            _capStatus.text = "";
            if (_capResult != null) DrawCapResult();
            else if (_capView == CapView.Log) DrawCapLog();
            else if (_capView == CapView.Wall) DrawCapWall();
            else if (s.Active is CapsuleRun a)
            {
                switch (a.Phase)
                {
                    case CapsulePhase.Open: DrawCapPacks(a); break;
                    // (The last pack's cards stay on show until "To the build": RevealPack moves the sitting on at the last pack.)
                    case CapsulePhase.Build when _capLastPack == a.Counter && a.Opened >= a.Packs.Count: DrawCapPacks(a); break;
                    case CapsulePhase.Build: DrawCapBuild(a); break;
                    default: DrawCapSeat(a); break;
                }
            }
            else if (_capConfirm is int pool) DrawCapConfirm(pool);
            else if (_capView == CapView.Shelf && CapData.Box(_capBox) is CapsuleBox) DrawCapShelf();
            else DrawCapBoxes();
            CapFocusFirst();
        }

        /// <summary>
        /// With the keys driving, the focus goes back to the thing that opened what just closed (a confirm's label after "Not yet",
        /// a picker's select box), else to the panel's first primary button, else its first.
        /// </summary>
        private void CapFocusFirst()
        {
            if (_capRoot == null) return;
            var back = _capFocusKey;
            _capFocusKey = null;
            if (back != null && _capFocusables.TryGetValue(back, out var opener) && opener != null) { CapFocusOn(back, opener); return; }
            var primary = UiTheme.Current.Primary;
            var buttons = _capBody.GetComponentsInChildren<Button>().Where(b => b.interactable).ToList();
            var first = buttons.FirstOrDefault(b => b.targetGraphic != null && b.targetGraphic.color == primary) ?? buttons.FirstOrDefault();
            if (first == null) { DebugCapsuleFocusKey = ""; return; }
            CapFocusOn(_capFocusables.FirstOrDefault(kv => kv.Value == (RectTransform)first.transform).Key ?? "", (RectTransform)first.transform);
        }

        private void CapFocusOn(string key, RectTransform target)
        {
            DebugCapsuleFocusKey = key;
            if (!InputMode.Pointer) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(target.gameObject);
            PadFocusSoon(target);
        }

        /// <summary>A button on the capsule screen, kept by its key for the checks (a disabled one isn't kept).</summary>
        private Button CapButton(Transform parent, float x, float y, float w, float h, string label, string key, Action act, bool primary = false,
            bool enabled = true, TextRole role = TextRole.Label)
        {
            var T = UiTheme.Current;
            var b = Ui.BoxButton(parent, x, y, w, h, label, act, role);
            b.targetGraphic.color = primary ? T.Primary : T.Button;
            b.interactable = enabled;
            var text = b.GetComponentInChildren<Text>();
            text.supportRichText = true;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = UiTheme.Floor;
            text.resizeTextMaxSize = UiTheme.Size(role);
            if (!enabled) text.color = T.Text.WithAlpha(0.35f);
            else { CapsuleButtons[key] = act; _capFocusables[key] = (RectTransform)b.transform; }
            return b;
        }

        /// <summary>A text in the body, best fit down to the floor.</summary>
        private Text CapText(Transform parent, float x, float y, float w, float h, string text, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool strong = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, role, color, anchor);
            t.supportRichText = true;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = UiTheme.Floor;
            t.resizeTextMaxSize = UiTheme.Size(role);
            if (strong) Typography.Strong(t);
            return t;
        }

        /// <summary>Gus's words: "Gus: line" in the status colour, or "" when the line is empty.</summary>
        private string GusSays(string line)
        {
            var T = UiTheme.Current;
            var name = _state.CapsuleCharacter(CapData.Host)?.Name ?? "Gus";
            return line.Length == 0 ? "" : $"<color={T.GoldSoftHex}>{name}:</color> {line}";
        }

        /// <summary>A capsules.txt line filled for a box, the placeholder tag dropped; <paramref name="fallback"/> when the file has none.</summary>
        private string CapLine(string key, string box, int wins = 0, string fallback = "")
        {
            var line = _state.CapsuleLine(key, _state.CapsuleFill(box, wins));
            return line.Length > 0 ? line : fallback;
        }

        /// <summary>"★★★☆☆": gold stars and dim ones.</summary>
        private static string CapStars(int n)
        {
            var T = UiTheme.Current;
            n = Mathf.Clamp(n, 0, 5);
            return $"<color={T.GoldHex}>{new string('★', n)}</color><color={T.TextDimHex}>{new string('★', 5 - n)}</color>";
        }

        /// <summary>"LOB 4 · MRD 4 · MRL 4".</summary>
        private static string MixWords(CapsuleBox b) => string.Join(" · ", b.Mix.Select(m => $"{m.set} {m.packs}"));

        private static string BoxName(CapsuleBox b) => $"The {b.Years} box";

        // ---- The boxes ------------------------------------------------------------------------------------------------------

        private void DrawCapBoxes()
        {
            CapsulePanel = "boxes";
            var T = UiTheme.Current;
            var p = CapProfile;
            var boxes = CapData.Open.ToList();
            CapText(_capBody, 40, 10, 1840, 46, "GUS'S BACK ROOM", TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 58, 1840, 30, "Sealed boxes of old packs. Pick a box, pick a label, open twelve packs and play five rounds with what's inside.",
                TextRole.Small, T.TextSoft);
            if (boxes.Count == 0)
            {
                CapText(_capBody, 40, 140, 1840, 40, "No box is on the shelf yet. Gus is still sorting them.", TextRole.Body, T.TextMuted);
                CapsuleRows.Add("boxes | none");
                return;
            }
            const float w = 440, h = 250, gap = 20;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                float x = 40 + (i % 4) * (w + gap), y = 110 + (i / 4) * (h + gap);
                var tile = Ui.Box(_capBody, x, y, w, h);
                Ui.Image(tile, T.Panel);
                Ui.Image(Ui.Box(tile, 0, 0, w, 6), T.Gold).raycastTarget = false;
                CapText(tile, 20, 18, w - 40, 46, BoxName(b), TextRole.Heading, T.Text, strong: true);
                CapText(tile, 20, 66, w - 40, 30, MixWords(b), TextRole.Small, T.TextSoft);
                var st = p.Capsule.Boxes.TryGetValue(b.Id, out var bs) ? bs : null;
                var record = st == null || st.Played == 0 ? "Not opened yet" : $"Played {st.Played} · best {st.BestWins}-{CapData.Rules.Rounds - st.BestWins} on Tape {st.BestLevel}";
                CapText(tile, 20, 100, w - 40, 30, record, TextRole.Small, st != null && st.Played > 0 ? T.Good : T.TextMuted);
                var id = b.Id;
                CapButton(tile, 20, h - 84, w - 40, 64, "See the shelf", "box:" + id, () => { _capBox = id; _capView = CapView.Shelf; DrawCapsule(); }, primary: i == 0, role: TextRole.Subhead);
                CapsuleRows.Add($"box {id} | {b.Years} | {MixWords(b)} | {record}");
            }
            _capStatus.text = GusSays(CapLine("h1", boxes[0].Id));
        }

        // ---- A box's shelf ----------------------------------------------------------------------------------------------------

        private void DrawCapShelf()
        {
            CapsulePanel = "shelf";
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            var b = data.Box(_capBox)!;
            int level = Mathf.Clamp(_capLevel, 0, p.Capsule.LevelOpen);
            var labels = CapsulePlay.Shelf(p, data, b.Id, level);
            _state.Save(); // (a first look fills the shelf once, with nothing paid: kept)
            CapText(_capBody, 40, 10, 900, 46, BoxName(b).ToUpperInvariant(), TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 58, 900, 30, $"{MixWords(b)} · {data.Rules.Packs} packs a capsule", TextRole.Small, T.TextSoft);
            // The two choices (box, tape) through the Picker (spec 4.4).
            _capFocusables["pick:box"] = Picker.SelectBox(_capBody, 980, 12, 420, 56, BoxName(b), () => OpenBoxPicker(), "Pick another box");
            CapsuleButtons["pick:box"] = OpenBoxPicker;
            _capFocusables["pick:tape"] = Picker.SelectBox(_capBody, 1420, 12, 460, 56, TapeWords(level), () => OpenTapePicker(), "Pick a tape: the higher, the harder the seats");
            CapsuleButtons["pick:tape"] = OpenTapePicker;
            CapsuleRows.Add($"tape {level} | {TapeWords(level)}");
            // Gus's note on the box.
            var note = CampaignState.CapsuleWords(b.Note);
            if (note.Length > 0)
            {
                var area = Ui.Box(_capBody, 40, 100, 1840, 70);
                Ui.FitOrScroll(area, $"<color={T.GoldSoftHex}>Gus's note:</color> “{note}”", UiTheme.Size(TextRole.Body), UiTheme.Floor, T.TextBody, TextAnchor.UpperLeft);
            }
            // The labels: one row of three.
            const float w = 600, gap = 20, top = 186, h = 330;
            for (int i = 0; i < labels.Count; i++)
            {
                var l = labels[i];
                var card = Ui.Box(_capBody, 40 + i * (w + gap), top, w, h);
                Ui.Image(card, T.Panel);
                Ui.Image(Ui.Box(card, 0, 0, w, 6), T.Gold).raycastTarget = false;
                CapText(card, 24, 18, w - 48, 40, $"Label {i + 1}: the {b.Years} box", TextRole.Subhead, T.Text, strong: true);
                CapText(card, 24, 60, w - 48, 30, string.Join(" / ", b.Mix.Select(m => m.packs.ToString())) + " packs: " + string.Join(", ", b.Mix.Select(m => m.set)), TextRole.Small, T.TextSoft);
                CapText(card, 24, 96, w - 48, 40, $"The pile {CapStars(l.Stars)}", TextRole.Body, T.Text);
                CapText(card, 24, 140, w - 48, 34, l.FreeSeat ? "Free seat tonight" : $"Entry: {l.Entry:N0} DP", TextRole.Body, l.FreeSeat ? T.Good : T.Gold);
                var why = CapsulePlay.Blocked(p, data, b.Id, l.Pool, level) ?? NoWayToBuild(level);
                if (why != null) CapText(card, 24, 180, w - 48, 56, why, TextRole.Small, T.Warn, TextAnchor.UpperLeft);
                int pool = l.Pool, at = i;
                CapButton(card, 24, h - 84, w - 48, 64, l.FreeSeat ? "Take this one: free seat" : $"Take this one: {l.Entry:N0} DP", "label:" + i,
                    () => { _capConfirm = pool; _capConfirmFrom = "label:" + at; DrawCapsule(); }, primary: i == 0 && why == null, enabled: why == null, role: TextRole.Subhead);
                CapsuleRows.Add($"label {i} | pool {l.Pool} | stars {l.Stars} | entry {l.Entry} | {(l.FreeSeat ? "free" : "paid")}{(why != null ? " | blocked: " + why : "")}");
            }
            // Under the labels: the stars line and the house rules, before anything is paid.
            float y = top + h + 20;
            CapText(_capBody, 40, y, 1840, 32, CapLine("h2", b.Id, fallback: "Stars rate the pile, not your odds."), TextRole.Body, T.TextSoft);
            y += 44;
            CapText(_capBody, 40, y, 1840, 30, "HOUSE RULES", TextRole.Small, T.Caption, strong: true);
            y += 34;
            foreach (var rule in HouseRules())
            {
                CapText(_capBody, 60, y, 1820, 34, "·  " + rule, TextRole.Body, T.Text);
                CapsuleRows.Add("rule | " + rule);
                y += 38;
            }
            bool free = labels.Count > 0 && labels[0].FreeSeat;
            _capStatus.text = GusSays(free ? CapLine("r7", b.Id) : CapLine("h1", b.Id));
            if (labels.Count == 0) CapText(_capBody, 40, top, 1840, 40, "This box has no labels left on the shelf.", TextRole.Body, T.TextMuted);
        }

        /// <summary>What the capsule spec's rule 2 says before paying (its last item reworded for owner decision 1).</summary>
        private List<string> HouseRules()
        {
            var r = CapData.Rules;
            return new List<string>
            {
                $"{r.Packs} packs, opened at Gus's table. You build one deck from them and nothing else.",
                $"{r.Rounds} rounds, always all played. A draw replays the same seat.",
                "Everything goes back in the box at the end. Nothing joins your binder.",
                "The capsule itself pays no DP, no cards and no tokens.",
                "Its duels count in your Scorebook and on the day, like any duel.",
                $"Leave early and the entry isn't refunded. Finish {r.OpenAt} or more wins to open the next tape.",
            };
        }

        /// <summary>
        /// Why a tape can't be paid for here: it has no Auto-build and nobody can build by hand yet (U1 without U2's editor), so
        /// a paid capsule could never reach its seat. Null when a deck can be built.
        /// </summary>
        private string? NoWayToBuild(int level) =>
            CapData.Level(level) is CapsuleLevel l && !l.AutoBuild && !CapsuleHandEditor
                ? $"Tape {level} has no Auto-build, and building by hand isn't ready yet. Pick a lower tape." : null;

        /// <summary>The label whose button opened the confirm (the focus goes back to it on "Not yet").</summary>
        private string? _capConfirmFrom;

        private string TapeWords(int level)
        {
            var l = CapData.Level(level);
            if (l == null) return $"Tape {level}";
            var bits = new List<string> { $"Tape {level}" };
            if (l.Toss == TossMode.Cpu) bits.Add("the seat calls the toss");
            if (l.Gus) bits.Add("Gus sits round " + CapData.Rules.Rounds);
            if (!l.AutoBuild) bits.Add("no Auto-build");
            return string.Join(" · ", bits);
        }

        private void OpenBoxPicker()
        {
            if (_capRoot == null) return;
            var p = CapProfile;
            var items = CapData.Open.Select(b => new PickerItem
            {
                Id = b.Id, Title = BoxName(b), Second = MixWords(b),
                Right = p.Capsule.Boxes.TryGetValue(b.Id, out var st) && st.Played > 0 ? $"played {st.Played}" : "",
            }).ToList();
            Picker.Open(_capRoot, new PickerSpec { Id = "capsule.box", Title = "Pick a box", Items = items, CurrentId = _capBox, Noun = "boxes", PreviewPane = false },
                CapPickedBox, () => CapPickerClosed("pick:box"));
        }

        private void CapPickedBox(string id)
        {
            _capBox = id;
            _capView = CapView.Shelf;
            _capFocusKey = "pick:box";
            DrawCapsule();
        }

        private void CapPickedTape(string id)
        {
            if (int.TryParse(id, out var n)) _capLevel = n;
            _capFocusKey = "pick:tape";
            DrawCapsule();
        }

        /// <summary>A picker closed with no choice: the focus back on its select box (nothing redrawn).</summary>
        private void CapPickerClosed(string key)
        {
            if (_capFocusables.TryGetValue(key, out var box) && box != null) CapFocusOn(key, box);
        }

        private void OpenTapePicker()
        {
            if (_capRoot == null) return;
            var p = CapProfile;
            var items = CapData.Levels.Select(l => new PickerItem
            {
                Id = l.Level.ToString(), Title = $"Tape {l.Level}", Second = TapeWords(l.Level),
                Right = $"{CapsulePlay.Entry(CapData, l.Level):N0} DP",
                Enabled = l.Level <= p.Capsule.LevelOpen,
                DisabledWhy = $"Finish {CapData.Rules.OpenAt} or more wins on Tape {l.Level - 1} first.",
            }).ToList();
            Picker.Open(_capRoot, new PickerSpec { Id = "capsule.tape", Title = "Pick a tape", Items = items, CurrentId = _capLevel.ToString(), Noun = "tapes", PreviewPane = false },
                CapPickedTape, () => CapPickerClosed("pick:tape"));
        }

        // ---- The pay confirm ------------------------------------------------------------------------------------------------

        private void DrawCapConfirm(int pool)
        {
            CapsulePanel = "confirm";
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            var b = data.Box(_capBox);
            int level = Mathf.Clamp(_capLevel, 0, p.Capsule.LevelOpen);
            if (b == null) { _capConfirm = null; DrawCapBoxes(); return; }
            var label = CapsulePlay.Shelf(p, data, b.Id, level).FirstOrDefault(l => l.Pool == pool);
            var panel = Ui.Box(_capBody, 360, 30, 1200, 840);
            Ui.Image(panel, T.Panel);
            Ui.Image(Ui.Box(panel, 0, 0, 1200, 8), T.Gold).raycastTarget = false;
            CapText(panel, 40, 30, 1120, 60, "OPEN THIS CAPSULE?", TextRole.Display, T.Gold, TextAnchor.MiddleCenter, strong: true);
            CapText(panel, 40, 100, 1120, 40, $"{BoxName(b)} · {TapeWords(level)}", TextRole.Subhead, T.Text, TextAnchor.MiddleCenter);
            CapText(panel, 40, 146, 1120, 36, label != null ? $"The pile {CapStars(label.Stars)}" : "", TextRole.Body, T.Text, TextAnchor.MiddleCenter);
            bool free = label?.FreeSeat == true;
            int entry = CapsulePlay.Entry(data, level);
            CapText(panel, 40, 190, 1120, 40, free ? "Free seat: this one costs nothing." : $"Entry: {entry:N0} DP (you have {p.Dp:N0}). No refund.",
                TextRole.Body, free ? T.Good : T.Gold, TextAnchor.MiddleCenter);
            float y = 250;
            foreach (var rule in HouseRules())
            {
                CapText(panel, 80, y, 1040, 34, "·  " + rule, TextRole.Body, T.TextSoft);
                y += 40;
            }
            var why = CapsulePlay.Blocked(p, data, b.Id, pool, level) ?? NoWayToBuild(level);
            if (why != null) CapText(panel, 40, y + 6, 1120, 34, why, TextRole.Body, T.Warn, TextAnchor.MiddleCenter);
            CapButton(panel, 140, 700, 500, 76, free ? "Open it: free seat" : $"Pay {entry:N0} DP and open it", "pay", () => PayClicked(pool, level),
                primary: true, enabled: why == null, role: TextRole.Heading);
            CapButton(panel, 680, 700, 380, 76, "Not yet", "cancel", CapConfirmCancel, role: TextRole.Heading);
            CapsuleRows.Add($"confirm | {b.Id} | pool {pool} | tape {level} | {(free ? "free" : entry + " DP")}{(why != null ? " | blocked: " + why : "")}");
            _capStatus.text = GusSays(CapLine("r2", b.Id));
        }

        /// <summary>"Not yet" (or B): the confirm gone, the focus back on the label that opened it.</summary>
        private void CapConfirmCancel()
        {
            _capConfirm = null;
            _capFocusKey = _capConfirmFrom;
            _capConfirmFrom = null;
            DrawCapsule();
        }

        /// <summary>The confirm's Pay: the engine takes the entry (or the free seat) and opens the sitting; saved at once.</summary>
        private void PayClicked(int pool, int level)
        {
            var p = CapProfile;
            var data = CapData;
            int dp = p.Dp;
            var box = _capBox;
            // (A tape nobody could build a deck for is never paid: its button is off with the reason; a stale press does nothing.)
            if (NoWayToBuild(level) is string noWay) { DrawCapsule(); _capStatus.text = $"<color={UiTheme.Current.BadHex}>{noWay}</color>"; return; }
            var run = CapsulePlay.Start(p, data, box, pool, level);
            if (run == null)
            {
                DrawCapsule();
                _capStatus.text = $"<color={UiTheme.Current.BadHex}>{CapsulePlay.Blocked(p, data, box, pool, level) ?? "That capsule can't be opened now."}</color>";
                return;
            }
            // (-capsulemutant shelf: paying turns the shelf over, which the shelf row must catch.)
            if (CampaignState.DebugCapsuleMutant == "shelf" && p.Capsule.Boxes.TryGetValue(box, out var after) && after.Shelf.Count > 1) after.Shelf.Reverse();
            if (!run.Free) DebugAfterCapsulePay?.Invoke(dp);
            _state.Save();
            _capConfirm = null;
            _capView = CapView.Boxes;
            DrawCapsule();
            _capStatus.text = run.Free ? "Free seat. Gus cuts the tape." : $"Entry paid: {dp - p.Dp:N0} DP. Gus cuts the tape.";
        }

        // ---- Build (U1: Auto-build) ---------------------------------------------------------------------------------------------

        private void DrawCapBuild(CapsuleRun a)
        {
            CapsulePanel = "build";
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            int pulls = a.Packs.Sum(k => k.Pulls.Count);
            CapRunLine(a);
            CapText(_capBody, 40, 150, 1840, 46, "BUILD YOUR DECK", TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 198, 1840, 32, $"Your pile: {pulls} cards from {a.Packs.Count} packs. A deck is 40 to 60 cards from the pile, at most 3 of a card, no Side Deck.",
                TextRole.Small, T.TextSoft);
            bool auto = CapsulePlay.AutoBuildAllowed(p.Capsule, data);
            float y = 260;
            if (auto)
            {
                CapButton(_capBody, 40, y, 520, 76, "Auto-build my deck", "autobuild", AutoBuildClicked, primary: true, role: TextRole.Heading);
                CapText(_capBody, 580, y, 1300, 76, "Gus's way: the strongest 40 the pile allows, the Extra Deck only what it can summon.", TextRole.Body, T.TextSoft);
                y += 96;
            }
            else
            {
                CapText(_capBody, 40, y, 1840, 40, $"Tape {a.Level} has no Auto-build: you build this one by hand.", TextRole.Body, T.Warn);
                y += 56;
            }
            if (CapsuleHandEditor)
            {
                CapButton(_capBody, 40, y, 520, 76, "Build by hand", "edit", () => { if (_state.Profile is not Profile || CapsuleEditDeck == null) return; HideCapsule(); CapsuleEditDeck.Invoke(); }, primary: !auto, role: TextRole.Heading);
                y += 96;
            }
            else if (!auto)
            {
                CapText(_capBody, 40, y, 1840, 40, "Building by hand isn't ready yet. Leave the capsule, or come back after an update.", TextRole.Body, T.TextMuted);
                y += 56;
            }
            if (a.Deck != null)
            {
                CapButton(_capBody, 40, y, 520, 76, "Keep the deck I have", "keep", () => { CapsulePlay.ToSeat(CapProfile.Capsule); _state.Save(); DrawCapsule(); }, role: TextRole.Heading);
                y += 96;
            }
            CapLeaveButton(_capBody, 40, 800);
            CapsuleRows.Add($"build | pile {pulls} | auto {(auto ? "yes" : "no")} | deck {(a.Deck != null ? a.Deck.Main.Count + "+" + a.Deck.Extra.Count : "none")}");
        }

        private void AutoBuildClicked()
        {
            var s = CapProfile.Capsule;
            var deck = CapsulePlay.AutoBuild(s, _cards);
            if (!CapsulePlay.SetDeck(s, deck, _cards))
            {
                DrawCapsule();
                var problems = CapsulePlay.DeckProblems(s, deck, _cards);
                _capStatus.text = $"<color={UiTheme.Current.BadHex}>Auto-build couldn't make a legal deck: {problems.FirstOrDefault() ?? "no pile"}</color>";
                return;
            }
            CapsulePlay.ToSeat(s);
            _state.Save();
            DrawCapsule();
            _capStatus.text = $"Deck built: {deck.Main.Count} in the Main Deck, {deck.Extra.Count} in the Extra Deck.";
        }

        // ---- The sitting's line and the seat card ------------------------------------------------------------------------------

        /// <summary>The sitting's line over its views: the box, the tape, the record so far, round dots.</summary>
        private void CapRunLine(CapsuleRun a)
        {
            var T = UiTheme.Current;
            var data = CapData;
            var b = data.Box(a.Box);
            _capBox = a.Box; // (the box the result and the shelf after it name)
            CapText(_capBody, 40, 10, 1000, 46, $"{(b != null ? BoxName(b) : a.Box)} · Tape {a.Level}", TextRole.Heading, T.Text, strong: true);
            var dots = string.Concat(Enumerable.Range(0, data.Rules.Rounds).Select(i =>
                i < a.Results.Length ? (a.Results[i] == 'W' ? $"<color={T.GoodHex}>W</color> " : $"<color={T.BadHex}>L</color> ") : $"<color={T.TextDimHex}>·</color> "));
            CapText(_capBody, 40, 58, 1000, 40, $"Record {a.Wins}-{a.Losses}   {dots}", TextRole.Body, T.TextSoft);
            if (CapsulePlay.StampChanged(a, data))
                CapText(_capBody, 1060, 58, 820, 40, "Gus re-rated this box since you paid. Your capsule plays on as it was.", TextRole.Small, T.Warn);
            Ui.Image(Ui.Box(_capBody, 40, 112, 1840, 2), T.Divider).raycastTarget = false;
            CapsuleRows.Add($"run | {a.Box} | pool {a.Pool} | tape {a.Level} | round {a.Round} | {a.Results} | phase {a.Phase}");
        }

        private void DrawCapSeat(CapsuleRun a)
        {
            CapsulePanel = "seat";
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            CapRunLine(a);
            var seat = _state.CapsuleNextSeat();
            var card = Ui.Box(_capBody, 40, 140, 1180, 620);
            Ui.Image(card, T.Panel);
            CapText(card, 30, 20, 1120, 44, $"ROUND {a.Round} OF {data.Rules.Rounds}{(a.Replays > 0 ? $" · REPLAY {a.Replays}" : "")}", TextRole.Heading, T.LibraryGold, strong: true);
            if (seat.Pool < 0)
            {
                CapText(card, 30, 90, 1120, 80, "Nobody can sit at this table now: the box has no seat left. Leave the capsule.", TextRole.Body, T.Warn);
                CapLeaveButton(_capBody, 40, 800);
                CapsuleRows.Add("seat | none");
                return;
            }
            var face = Ui.Box(card, 30, 80, 200, 200);
            Ui.Image(face, T.Well);
            face.gameObject.AddComponent<RectMask2D>();
            Portraits.Place(face, seat.Opponent.Id);
            CapText(card, 260, 80, 880, 30, seat.IsGus ? "The host's seat" : "A regular", TextRole.Small, T.Caption, strong: true);
            CapText(card, 260, 112, 880, 50, seat.Opponent.Name, TextRole.Title, T.Text, strong: true);
            CapText(card, 260, 166, 880, 36, $"Their pile, from the same box {CapStars(seat.Stars)}", TextRole.Body, T.Text);
            CapText(card, 260, 206, 880, 34, $"Your chance, by Gus's book: about {Mathf.RoundToInt((float)seat.Chance * 100)}%", TextRole.Body, T.TextSoft);
            var toss = data.Level(a.Level)?.Toss == TossMode.Cpu ? $"{seat.Opponent.Name} calls the toss." : "A coin decides who goes first.";
            CapText(card, 260, 244, 880, 34, toss, TextRole.Small, T.TextMuted);
            var open = CampaignState.CapsuleWords(data.SeatLine(seat.Opponent.Id, "open", (uint)(a.Round * 31 + seat.Pool)));
            if (open.Length > 0)
            {
                var area = Ui.Box(card, 30, 300, 1120, 90);
                Ui.FitOrScroll(area, $"“{open}”", UiTheme.Size(TextRole.Body), UiTheme.Floor, T.TextBody, TextAnchor.UpperLeft);
            }
            // Your deck: its size, and the stars of an Auto-build deck (the pile's own stars).
            var mine = a.Deck;
            var auto = mine != null && IsAutoBuild(a, mine);
            var pileStars = data.Box(a.Box)?.Vault.Pools.FirstOrDefault(x => x.Index == a.Pool) is VaultPool vp ? CapsulePlay.Stars(data.Box(a.Box)!.Vault, vp) : 0;
            CapText(card, 30, 404, 1120, 36, mine == null ? "No deck yet." : $"Your deck: {mine.Main.Count} Main, {mine.Extra.Count} Extra"
                + (auto ? $" · Auto-build {CapStars(pileStars)}" : " · built by hand"), TextRole.Body, T.Text);
            // The day's cost line, as the Road's (CALENDAR-SPEC 3.7).
            var cost = _state.CostText(CalendarEvents.Capsule);
            // (Always drawn, refreshed while the card shows (CapsuleCostUpdate), as the Road's versus keeps its line.)
            _capCost = CapText(card, 30, 446, 1120, 34, cost, TextRole.Small, _state.CostOverflows(CalendarEvents.Capsule) ? T.Warn : T.TextMuted);
            CapButton(card, 30, 520, 520, 76, "Duel!", "duel", CapDuelClicked, primary: true, enabled: mine != null && p.Capsule.Live == null, role: TextRole.Heading);
            CapButton(card, 580, 520, 300, 76, "Rebuild", "rebuild", () => { CapsulePlay.ToBuild(CapProfile.Capsule); _state.Save(); DrawCapsule(); },
                enabled: p.Capsule.Live == null, role: TextRole.Subhead);
            CapLeaveButton(_capBody, 40, 800);
            // On the right: the five seats so far.
            var side = Ui.Box(_capBody, 1260, 140, 620, 620);
            Ui.Image(side, T.Inset);
            CapText(side, 24, 16, 572, 34, "THE TABLE TONIGHT", TextRole.Small, T.Caption, strong: true);
            var who = CapsulePlay.Characters(a, data);
            for (int i = 0; i < data.Rules.Rounds; i++)
            {
                bool gusRound = i == data.Rules.Rounds - 1 && data.Level(a.Level)?.Gus == true;
                var id = gusRound ? data.Host : i < who.Count ? who[i] : "";
                var name = _state.CapsuleCharacter(id)?.Name ?? CampaignState.SlugTitle(id);
                var state = i < a.Results.Length ? (a.Results[i] == 'W' ? "won" : "lost") : i == a.Round - 1 ? "now" : "";
                CapText(side, 24, 64 + i * 60, 400, 50, $"Round {i + 1}: {name}", TextRole.Body, i == a.Round - 1 ? T.Highlight : T.Text);
                CapText(side, 430, 64 + i * 60, 166, 50, state, TextRole.Small, state == "won" ? T.Good : state == "lost" ? T.Bad : T.Gold, TextAnchor.MiddleRight);
            }
            CapsuleRows.Add($"seat | round {seat.Round} | {seat.Opponent.Id} | pool {seat.Pool} | stars {seat.Stars} | gus {(seat.IsGus ? "yes" : "no")} | chance {seat.Chance:0.00}");
            if (cost.Length > 0) CapsuleRows.Add("cost | " + cost);
            _capStatus.text = seat.IsGus ? GusSays(CampaignState.CapsuleWords(data.SeatLine(data.Host, "open", 0))) : "";
        }

        /// <summary>The Auto-build of the sitting on show, made once a sitting (the pile never changes): its counter and its deck.</summary>
        private (int counter, Deck deck)? _capAuto;

        private bool IsAutoBuild(CapsuleRun a, Deck mine)
        {
            if (_capAuto == null || _capAuto.Value.counter != a.Counter) _capAuto = (a.Counter, CapsulePlay.AutoBuild(CapProfile.Capsule, _cards));
            return SameDeck(mine, _capAuto.Value.deck);
        }

        private static bool SameDeck(Deck a, Deck b) => a.Main.OrderBy(x => x).SequenceEqual(b.Main.OrderBy(x => x)) && a.Extra.OrderBy(x => x).SequenceEqual(b.Extra.OrderBy(x => x));

        private void CapDuelClicked()
        {
            _capArmed = null;
            HideCapsule();
            CapsuleDuelStart?.Invoke();
        }

        /// <summary>"Leave the capsule", asked twice: no refund, the same capsule back on the shelf.</summary>
        private void CapLeaveButton(Transform parent, float x, float y)
        {
            bool armed = _capArmed == "leave";
            CapButton(parent, x, y, 520, 64, armed ? "Sure? Click again to leave" : "Leave the capsule", "leave", LeaveClicked, primary: false, role: TextRole.Subhead);
        }

        private void LeaveClicked()
        {
            var box = CapsuleActive?.Box ?? _capBox;
            if (_capArmed != "leave")
            {
                _capArmed = "leave";
                _capArming = true;
                _capFocusKey = "leave"; // (the frame stays on Leave: a second A leaves, never the Duel! the redraw would start on)
                try { DrawCapsule(); } finally { _capArming = false; }
                _capStatus.text = GusSays(CapLine("h3", box, fallback: "Leaving it? It goes back on the shelf as it was. No refund."));
                return;
            }
            _capArmed = null;
            _state.ForfeitCapsule();
            _capBox = box;
            _capView = CapView.Shelf;
            DrawCapsule();
            _capStatus.text = "You left the capsule. It's back on the shelf, taped as it was. The entry isn't refunded.";
        }

        // ---- A round's result and the end card ------------------------------------------------------------------------------------

        /// <summary>
        /// After a capsule duel (recorded, counted and saved by the controller): the result panel over the capsule's screen;
        /// Continue plays its scenes (<paramref name="then"/>), then the capsule's next view.
        /// </summary>
        /// <paramref name="line"/> is the seat's line after the duel; <paramref name="turn"/> the day's turn this duel's own count made (null none).
        public void OpenCapsuleResult(CapsuleDuelResult result, string opponent, Action then, string line = "", string? turn = null)
        {
            _capPending = null;
            _capResult = result;
            _capResultWho = opponent;
            _capResultLine = line;
            _capResultTurn = turn;
            _capResultNext = then;
            OpenCapsule();
        }

        /// <summary>The controller, as soon as a capsule duel is recorded: its result waits here until a result panel shows it.</summary>
        public void CapsuleResultPending(CapsuleDuelResult result, string opponent, string line = "", string? turn = null) => _capPending = (result, opponent, line, turn);

        private void DrawCapResult()
        {
            var T = UiTheme.Current;
            var r = _capResult!;
            var p = CapProfile;
            var data = CapData;
            CapsulePanel = r.Over ? "end" : "result";
            string head = r.Over ? "THE CAPSULE IS CLOSED" : r.Won ? "VICTORY" : r.Draw ? "DRAW" : "DEFEAT";
            var panel = Ui.Box(_capBody, 360, 30, 1200, 840);
            Ui.Image(panel, T.Panel);
            Ui.Image(Ui.Box(panel, 0, 0, 1200, 8), r.Over || r.Won ? T.Gold : r.Draw ? T.Info : T.Bad).raycastTarget = false;
            CapText(panel, 40, 30, 1120, 70, head, TextRole.Display, r.Over || r.Won ? T.Gold : T.Text, TextAnchor.MiddleCenter, strong: true);
            var lines = new List<string>();
            var box = p.Capsule.Active?.Box ?? _capBox;
            if (_capResultWho.Length > 0 && !r.Over) lines.Add(r.Won ? $"You beat {_capResultWho}." : r.Draw ? $"A draw with {_capResultWho}." : $"{_capResultWho} won.");
            else if (_capResultWho.Length == 0) lines.Add("You left a capsule duel mid-way: that round counts as a loss.");
            // The seat's own words after the duel (capsules.txt's close, or the host's win or lose), under the round's line.
            var seatSays = _capResultLine.Length > 0 ? $"<color={T.GoldSoftHex}>{_capResultWho.Split('.')[0]}:</color> “{_capResultLine}”" : "";
            if (seatSays.Length > 0 && !r.Over) lines.Add(seatSays);
            if (r.Draw) lines.Add("A draw: the same seat again, with a fresh shuffle.");
            if (!r.Over && !r.Draw) lines.Add($"Record {r.Wins}-{r.Losses}. Round {r.Round} of {data.Rules.Rounds} is next.");
            if (r.Over)
            {
                if (_capResultWho.Length > 0) lines.Add(r.Won ? $"Last round: you beat {_capResultWho}." : $"Last round: {_capResultWho} won.");
                if (seatSays.Length > 0) lines.Add(seatSays);
                lines.Add($"Final record: {r.Wins}-{r.Losses}.");
                var record = CapLine("r4", box, r.Wins);
                if (record.Length > 0) lines.Add(GusSays(record));
                if (r.Pinned && !r.KeptFramed) lines.Add(GusSays(CapLine("r5", box, r.Wins, "Five and oh. Pinned on the board."))); // (a kept framed list: the wall line says it stays up)
                if (r.NewBest) lines.Add("A new best for this box.");
                if (r.LevelOpened is int opened) lines.Add($"Tape {opened} is open.");
                lines.Add(GusSays(CapLine("r1", box, r.Wins, "That's the lot. Back in the box.")));
                if (data.ArcLine(p.Capsule.Finished) is string arc && CampaignState.CapsuleWords(arc).Length > 0) lines.Add(GusSays(CampaignState.CapsuleWords(arc)));
                CapEndWallLines(r, box, lines); // (the keepsake's line under the arc lines: CampaignScreen.CapsuleWall)
            }
            float y = 130;
            foreach (var l in lines)
            {
                CapText(panel, 60, y, 1080, 48, l, TextRole.Subhead, T.Text, TextAnchor.MiddleCenter);
                CapsuleRows.Add("result | " + System.Text.RegularExpressions.Regex.Replace(l, "<.*?>", ""));
                y += 56;
            }
            CapsuleRows.Add($"record | {r.Wins}-{r.Losses} | over {(r.Over ? "yes" : "no")} | pinned {(r.Pinned ? "yes" : "no")}");
            var go = CapButton(panel, r.Over ? 180 : 400, 720, 400, 76, "Continue", "continue", CapResultContinue, primary: true, role: TextRole.Heading);
            if (r.Over) CapEndWallButton(panel); // ("See the wall": CampaignScreen.CapsuleWall)
            PadFocusSoon((RectTransform)go.transform);
            // The day's turn under the result (CALENDAR-SPEC 3.7), as the board's result line says it: only the turn this
            // duel's own count made (a settled round shows none, never a later duel's).
            if (_capResultTurn is string turned) _capStatus.text = turned;
        }

        private void CapResultContinue()
        {
            var next = _capResultNext;
            bool over = _capResult?.Over == true;
            _capResult = null;
            _capResultNext = null;
            _capResultWho = "";
            _capResultLine = "";
            _capResultTurn = null;
            if (over)
            {
                _capView = _capAfterEnd ?? CapView.Shelf;
                if (_capView == CapView.Wall) { _capWallFrom = CapView.Shelf; _capWallPin = null; }
            }
            _capAfterEnd = null;
            if (next != null) { HideCapsule(); next(); }
            else DrawCapsule();
        }

        // ---- The Log ----------------------------------------------------------------------------------------------------------

        private void DrawCapLog()
        {
            CapsulePanel = "log";
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            var s = p.Capsule;
            CapText(_capBody, 40, 10, 1400, 46, "THE LOG", TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 58, 1840, 30, $"Capsules finished: {s.Finished} · 5-0 pins: {s.Pins.Count} · Tape {s.LevelOpen} open", TextRole.Small, T.TextSoft);
            float y = 110;
            int row = 0;
            foreach (var b in data.Boxes)
            {
                bool open = b.Ships && b.Vault.Playable;
                var st = s.Boxes.TryGetValue(b.Id, out var bs) ? bs : null;
                if (!open && (st == null || st.Played == 0)) continue;
                var line = Ui.Box(_capBody, 40, y, 1840, 64);
                Ui.Image(line, row % 2 == 0 ? T.RowA : T.RowB);
                CapText(line, 20, 0, 420, 64, BoxName(b), TextRole.Subhead, T.Text, strong: true);
                string played = st == null || st.Played == 0 ? "Not finished yet" : $"Finished {st.Played}";
                string best = st == null || st.BestWins < 0 ? "" : $"Best {st.BestWins}-{data.Rules.Rounds - st.BestWins} on Tape {st.BestLevel}";
                string pin = st?.Best50Level is int fifty ? $"5-0 on Tape {fifty}" + (s.Frames.TryGetValue(b.Id, out var framed) ? $" · Tape {framed} framed" : "") : "";
                CapText(line, 460, 0, 380, 64, played, TextRole.Body, st != null && st.Played > 0 ? T.Good : T.TextMuted);
                CapText(line, 860, 0, 520, 64, best, TextRole.Body, T.TextSoft);
                CapText(line, 1400, 0, 420, 64, pin, TextRole.Body, T.Gold);
                CapsuleRows.Add($"log {b.Id} | {played} | {best} | {pin}");
                y += 72;
                row++;
            }
            if (row == 0) CapText(_capBody, 40, y, 1840, 40, "Nothing in the Log yet. Finish a capsule to start it.", TextRole.Body, T.TextMuted);
            if (s.Active is CapsuleRun a && CapsulePlay.StampChanged(a, data))
                CapText(_capBody, 40, 840, 1840, 40, "Gus re-rated the box of the capsule you have open since you paid. It plays on as it was.", TextRole.Small, T.Warn);
            CapButton(_capBody, 1460, 800, 420, 64, s.Active != null ? "Back to the table" : "Back to the boxes", "boxes", () => { _capView = CapView.Boxes; DrawCapsule(); }, role: TextRole.Subhead);
        }

        // ---- The controller -------------------------------------------------------------------------------------------------

        /// <summary>BuildCapsule's: the overlay's one zone (its start: the view's red action). A new overlay each open.</summary>
        private void PadCapsuleZones()
        {
#if ENABLE_INPUT_SYSTEM
            if (_capRoot == null) return;
            PadFocus.Zones(_capRoot, new PadZone { Id = "capsule", Area = _capRoot, StartAt = CapsuleStart });
#endif
        }

        /// <summary>The capsule's start: the body's red (primary) button that can act, else its first.</summary>
        private RectTransform? CapsuleStart()
        {
            if (_capRoot == null) return null;
            var primary = UiTheme.Current.Primary;
            Button? first = null;
            foreach (var b in _capBody.GetComponentsInChildren<Button>())
            {
                if (!b.isActiveAndEnabled || !b.interactable || b.targetGraphic == null) continue;
                first ??= b;
                var c = b.targetGraphic.color;
                if (Mathf.Abs(c.r - primary.r) < 0.01f && Mathf.Abs(c.g - primary.g) < 0.01f && Mathf.Abs(c.b - primary.b) < 0.01f) return (RectTransform)b.transform;
            }
            return first != null ? (RectTransform)first.transform : null;
        }

#if ENABLE_INPUT_SYSTEM
        private CapsulePad? _capsulePad;

        /// <summary>PadInit's: Gus's back room names itself to the Highlight style (a source) and takes its buttons.</summary>
        private void PadInitCapsule()
        {
            if (_capsulePad != null) return;
            _capsulePad = new CapsulePad(this);
            PadFocus.AddSource(_capsulePad);
            PadFocus.Register(_capsulePad);
        }

        /// <summary>
        /// Gus's back room in the Highlight style: "capsule", the frame over its overlay while it shows and is in front. B is
        /// <see cref="CapsuleBack"/> (one step a press; a result waits for its Continue), always B's. Y on the pack replay is Open
        /// all. LB / RB, View and Y elsewhere are taken and do nothing (never the duel's prompt under the screen).
        /// </summary>
        private sealed class CapsulePad : IPadSource, IPadScreen
        {
            private const string Id = "capsule";
            private readonly CampaignScreen _screen;
            public CapsulePad(CampaignScreen screen) { _screen = screen; }

            public RectTransform Owner => _screen != null ? _screen._capRoot! : null!;

            public PadScreen? PadScreenNow()
            {
                if (_screen == null) return null;
                var root = _screen._capRoot;
                if (root == null || !root.gameObject.activeInHierarchy || !PadFocus.InFront(root)) return null;
                return new PadScreen(Id, PadKind.Frame, root);
            }

            public bool PadMove(Vector2Int dir, bool repeat) => false;

            public bool PadButton(PadAction action)
            {
                if (Picker.AnyOpen || _screen == null) return false;
                if (KeyConfirm.AnyOpen) return false;
                switch (action)
                {
                    case PadAction.Back:
                        _screen.CapsuleBack();
                        return true;
                    case PadAction.Extra:
                        if (_screen.CapsuleButtons.TryGetValue("openall", out var all)) { all(); return true; }
                        return Unused;
                    case PadAction.PagePrev:
                    case PadAction.PageNext:
                    case PadAction.Terms:
                        return Unused;
                }
                return false;
            }

            public string? PadLegend => _screen != null && _screen.CapsulePanel == "packs"
                ? ControllerBindings.Cached("capsule.packs", () =>
                    $"{ControllerBindings.Label(PadAction.Select)}  open a pack  ·  {ControllerBindings.Label(PadAction.Extra)}  open all  ·  "
                    + $"{ControllerBindings.Label(PadAction.Back)}  back  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}")
                : ControllerBindings.Cached("capsule", () =>
                    $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
                    + $"D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
        }
#endif
    }
}
