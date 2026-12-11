using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Borrowed Road's screens (docs/dev/ROAD-BUILD-SPEC-2026-11-30.md part D, ENDGAME-SPEC sections 2-4): "Kit's bus", the
    /// last tab of the hub's district switch once the Road opens (absent before: a shut Road changes nothing on the hub). It
    /// opens a screen of its own over the hub with four tabs: the run (the rank picker, the start offer, then the route strip
    /// over the fork, the versus, the swap, the boon offer and each duel's result), the bus (CampaignScreen.RoadStand), Mabel's
    /// stand and the Pilot's Log. Decks are shown by name and pin, never by a card. Every DP change is the engine's (the fare in
    /// <see cref="RoadPlay.Start"/>, a stage in <see cref="RoadPlay.PayBus"/>); a click that spends asks twice.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        // ---- Events to the controller ---------------------------------------------------------------------------------------

        /// <summary>Duel! on the road's versus: the run's next duel (the controller begins it live and saves). The screen has hidden itself.</summary>
        public event Action? RoadDuelStart;
        /// <summary>Road scenes to play (the invite's are the hub's): events, placeholders, then what follows. The screen has hidden itself.</summary>
        public event Action<string[], Dictionary<string, string>, Action>? RoadStory;
        /// <summary>The Scouting Report's deck lists (who, deck), in the game's scout view. The screen has hidden itself.</summary>
        public event Action<List<(string who, string deck)>>? RoadScout;

        /// <summary>-roadsavecheck: the hub doesn't raise the Road's invite (that check walks a save with the Road shut).</summary>
        public static bool HoldRoadInvite;

        private enum RoadTab { Run, Bus, Stand, Log }

        private RectTransform? _roadRoot;
        private RectTransform _roadBody = null!;
        private Text _roadWallet = null!, _roadStatus = null!;
        private readonly Dictionary<RoadTab, Button> _roadTabs = new Dictionary<RoadTab, Button>();
        private RoadTab _roadTab;
        private int _roadRank = -1;
        private bool _roadOffer;
        /// <summary>The route code the offer is for (bus stage 2: six letters or digits); null for an ordinary run.</summary>
        private string? _roadCode;
        /// <summary>The duel result on show (the run's result panel), and what its Continue does.</summary>
        private RoadDuelResult? _roadResult;
        private Action? _roadResultNext;
        private string _roadResultWho = "";
        /// <summary>A spending click armed, waiting for its second click (its key).</summary>
        private string? _roadArmed;
        /// <summary>Road events already raised this session (a champion's meeting), so a redraw never raises one twice.</summary>
        private readonly HashSet<string> _roadRaised = new HashSet<string>();

        /// <summary>For checks: what the Road screen shows: its panel, its rows as drawn, and its buttons by key.</summary>
        public string RoadPanel { get; private set; } = "";
        public List<string> RoadRows { get; } = new List<string>();
        public Dictionary<string, Action> RoadButtons { get; } = new Dictionary<string, Action>();
        public bool RoadShown => _roadRoot != null && _roadRoot.gameObject.activeSelf;

        private Road RoadData => _state.Road;
        private Profile RoadProfile => _state.Profile!;

        // ---- The hub's tab ----------------------------------------------------------------------------------------------------

        private Button? _busTab;

        /// <summary>The "Kit's bus" tab, built with the district switch and hidden until the Road opens (BuildDistricts' hook).</summary>
        private void BuildRoadTab(RectTransform box)
        {
            _busTab = Ui.BoxButton(box, 0, 0, 124, 36, "Kit's bus", () => OpenRoad(), TextRole.Label);
            _busTab.name = "KitsBusTab";
            _busTab.GetComponentInChildren<Text>().supportRichText = true;
            _busTab.gameObject.SetActive(false);
        }

        /// <summary>
        /// LayOutDistricts' hook: with the Road open, the bus's tab goes after the others and the switch widens left (the map's
        /// title shrinks to the room left, cut with "…" at the floor). With the Road shut nothing here runs.
        /// </summary>
        private void LayOutRoadTab(Profile profile)
        {
            if (_busTab == null) return;
            bool open = _state.Road.IsOpen(profile);
            _busTab.gameObject.SetActive(open);
            if (!open) return;
            // The box widens to the left by the tab's room; the other tabs keep their places from its left, the bus's goes last.
            var box = (RectTransform)_districts.transform;
            float right = box.anchoredPosition.x + box.sizeDelta.x, old = box.sizeDelta.x;
            float width = old + 6 + 124;
            box.anchoredPosition = new Vector2(right - width, box.anchoredPosition.y);
            box.sizeDelta = new Vector2(width, box.sizeDelta.y);
            ((RectTransform)_busTab.transform).anchoredPosition = new Vector2(old + 6, 0);
            _mapTitle.rectTransform.sizeDelta = new Vector2(Mathf.Max(200, right - width - 40 - 12), _mapTitle.rectTransform.sizeDelta.y);
            var T = UiTheme.Current;
            var label = _busTab.GetComponentInChildren<Text>();
            label.text = profile.Seen.Contains(RoadSeen) ? "Kit's bus" : $"Kit's bus <color={T.GoodHex}>(new)</color>";
            _busTab.targetGraphic.color = T.ButtonOff;
            label.color = T.TextDim;
        }

        /// <summary>After LayOutDistricts and the title's text: the title cut to one line in its room when the bus's tab took some.</summary>
        private void FitRoadTitle(Profile profile)
        {
            if (_busTab == null || !_state.Road.IsOpen(profile)) return;
            _mapTitle.resizeTextForBestFit = true;
            _mapTitle.resizeTextMinSize = UiTheme.Floor;
            _mapTitle.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_mapTitle, UiTheme.Floor);
        }

        /// <summary>Remembers Kit's bus was opened (its tab's "new" mark).</summary>
        private const string RoadSeen = "district:road";

        /// <summary>The end of every Open: the invite once the Road opens (as the Ladder's opening scene), when nothing else is playing; else
        /// Kit's own-deck scene when it was missed (JAK-28).</summary>
        private void RoadOnOpen()
        {
            if (HoldRoadInvite || !IsOpen || _state.Profile == null) return;
            if (_state.RoadDue) StoryEvents?.Invoke(new[] { Road.OpenEvent });
            // Kit's own deck (JAK-28): a save that has it but never saw its scene catches up once (TagPartners.OwnDeckSceneDue).
            else if (TagPartners.OwnDeckSceneDue(_state.Profile)) StoryEvents?.Invoke(new[] { TagPartners.OwnDeckEvent });
        }

        /// <summary>For checks: whether the hub shows the bus's tab, and the district tabs shown, left to right.</summary>
        public (bool bus, List<string> tabs) DebugDistricts()
        {
            Canvas.ForceUpdateCanvases();
            var tabs = new List<string>();
            if (_districts != null && _districts.activeInHierarchy)
                foreach (var b in _districts.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy).OrderBy(b => ((RectTransform)b.transform).position.x))
                    tabs.Add(System.Text.RegularExpressions.Regex.Replace(b.GetComponentInChildren<Text>().text, "<.*?>", ""));
            return (_busTab != null && _busTab.gameObject.activeInHierarchy, tabs);
        }

        /// <summary>For checks: the bus's tab clicked (false when it isn't there to click).</summary>
        public bool DebugClickBusTab()
        {
            if (_busTab == null || !_busTab.gameObject.activeInHierarchy || !_busTab.interactable) return false;
            _busTab.onClick.Invoke();
            return true;
        }

        /// <summary>For checks: one of the Road screen's buttons pressed by its key (false when it isn't on screen).</summary>
        public bool DebugRoadPress(string key)
        {
            if (!RoadShown || !RoadButtons.TryGetValue(key, out var act)) return false;
            act();
            return true;
        }

        /// <summary>For checks: the Road's screen on a tab ("run", "bus", "stand", "log").</summary>
        public void DebugRoadTab(string tab)
        {
            _roadTab = tab switch { "bus" => RoadTab.Bus, "stand" => RoadTab.Stand, "log" => RoadTab.Log, _ => RoadTab.Run };
            if (!RoadShown) OpenRoad(); else DrawRoad();
        }

        /// <summary>For checks: the status line under the Road's screen, tags out.</summary>
        public string DebugRoadStatus => _roadStatus == null ? "" : System.Text.RegularExpressions.Regex.Replace(_roadStatus.text, "<.*?>", "");

        /// <summary>For checks: the map's title as drawn.</summary>
        public string DebugMapTitle => _mapTitle.text;

        // ---- Open, close, keys --------------------------------------------------------------------------------------------

        /// <summary>
        /// Kit's bus: the Road's screen over the hub (the hub closes under it). A road duel still live here was left mid-way:
        /// it's settled as its strike first, with a line.
        /// </summary>
        public void OpenRoad(string? message = null)
        {
            if (_state.Profile is not Profile p || !_state.Road.IsOpen(p)) return;
            Close();
            UiTheme.Current = UiTheme.MainStreet;
            if (p.Seen.Add(RoadSeen)) _state.Save();
            if (p.Road.LiveDuel != null && _state.SettleRoadLive())
            {
                _state.Save();
                message = _state.AlleyNotice;
                _state.AlleyNotice = "";
                if (_state.RoadSettled is RoadDuelResult settled) { _roadResult = settled; _roadResultWho = ""; _roadResultNext = null; }
            }
            // A recorded duel's result the player hasn't seen (Rematch, the menu or the editor cut its wait short): it shows first.
            if (_roadPending is { } pend && _roadResult == null)
            {
                _roadResult = pend.result;
                _roadResultWho = pend.who;
                _roadResultNext = null;
                _roadTab = RoadTab.Run;
            }
            _roadPending = null;
            BuildRoad();
            DrawRoad();
            if (message != null) _roadStatus.text = message;
        }

        /// <summary>The Road's screen hidden for a duel, a scene or the scout view (it comes back with <see cref="OpenRoad"/>).</summary>
        public void HideRoad()
        {
            if (_roadRoot != null) _roadRoot.gameObject.SetActive(false);
        }

        /// <summary>Back to the hub.</summary>
        public void CloseRoad()
        {
            HideRoad();
            _roadArmed = null;
            _roadOffer = false;
            _state.Save();
            Open();
        }

        /// <summary>Escape or the pad's back: a spending click disarmed, the offer back to the ranks, else the hub.</summary>
        public void RoadBack()
        {
            if (!RoadShown) return;
            if (_roadArmed != null) { _roadArmed = null; DrawRoad(); return; }
            if (_roadTab == RoadTab.Run && _roadOffer && _state.Profile?.Road.Active == null) { _roadOffer = false; DrawRoad(); return; }
            if (_roadTab != RoadTab.Run) { ShowRoadTab(RoadTab.Run); return; }
            if (_roadResult != null) return; // a result waits for its Continue
            CloseRoad();
        }

        /// <summary>CampaignScreen.Update's hook: the Road's Escape. True when the Road screen is up (the hub's keys don't run).</summary>
        private bool RoadKeys()
        {
            if (!RoadShown) return false;
            if (_roadRoot == null || !ArrowNav.InFront(_roadRoot, _roadWallet.rectTransform) || ArrowNav.TypingSomewhere()) return true;
#if ENABLE_INPUT_SYSTEM
            bool esc = false;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled) esc |= k.escapeKey.wasPressedThisFrame;
#else
            bool esc = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (esc) RoadBack();
            return true;
        }

        // ---- Layout ---------------------------------------------------------------------------------------------------------

        private void BuildRoad()
        {
            if (_roadRoot != null)
            {
#if ENABLE_INPUT_SYSTEM
                PadFocus.Clear(_roadRoot); // (the old overlay's zone goes with it; the id "road" keeps the frame's memory)
#endif
                Destroy(_roadRoot.parent != null ? _roadRoot.parent.gameObject : _roadRoot.gameObject);
            }
            var T = UiTheme.Current;
            _roadRoot = Ui.Overlay(transform, "Road", 13);
            Ui.Image(_roadRoot, T.Base);
            Ui.Image(Ui.Box(_roadRoot, 0, 0, 1920, 90), T.Deep);
            Typography.Strong(Ui.Text(Ui.Box(_roadRoot, 40, 0, 360, 90), "KIT'S BUS", TextRole.Title, T.Sign, TextAnchor.MiddleLeft));
            _roadWallet = Ui.Text(Ui.Box(_roadRoot, 300, 0, 520, 90), "", TextRole.Heading, T.Gold, TextAnchor.MiddleLeft);
            _roadWallet.supportRichText = true;
            _roadTabs.Clear();
            float x = 860;
            foreach (var (tab, label, w) in new[] { (RoadTab.Run, "The run", 150f), (RoadTab.Bus, "The bus", 150f), (RoadTab.Stand, "Mabel's stand", 196f), (RoadTab.Log, "Pilot's Log", 176f) })
            {
                var t = tab;
                _roadTabs[tab] = Ui.BoxButton(_roadRoot, x, 22, w, 46, label, () => ShowRoadTab(t), TextRole.Label);
                x += w + 14;
            }
            Ui.BoxButton(_roadRoot, 1760, 22, 120, 46, "Back", CloseRoad, TextRole.Label);
            _roadStatus = Ui.Text(Ui.Box(_roadRoot, 40, 1018, 1840, 50), "", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            _roadStatus.supportRichText = true;
            _roadBody = Ui.Box(_roadRoot, 0, 96, 1920, 916);
            PadRoadZones(); // the controller's Highlight style on this overlay (CampaignScreen.Pad)
        }

        private void ShowRoadTab(RoadTab tab)
        {
            _roadTab = tab;
            _roadArmed = null;
            DrawRoad();
        }

        /// <summary>Redraws the tab shown (the wallet, the tab lights, the body).</summary>
        private void DrawRoad()
        {
            if (_roadRoot == null || _state.Profile is not Profile p) return;
            var T = UiTheme.Current;
            _roadRoot.gameObject.SetActive(true);
            for (int i = _roadBody.childCount - 1; i >= 0; i--) Destroy(_roadBody.GetChild(i).gameObject);
            RoadButtons.Clear();
            DebugRoadCode = null;
            RoadRows.Clear();
            _roadWallet.text = $"{p.Road.Miles:N0} Miles   <size={UiTheme.Size(TextRole.Body)}><color={T.TextDimHex}>{p.Dp:N0} DP · Road Rank {p.Road.MaxRank} open</color></size>";
            foreach (var pair in _roadTabs)
            {
                var tab = pair.Key;
                var button = pair.Value;
                bool on = tab == _roadTab;
                button.targetGraphic.color = on ? T.TabOn : T.ButtonOff;
                var label = button.GetComponentInChildren<Text>();
                label.color = on ? T.Gold : T.TextDim;
                Typography.Weight(label, on);
                RoadButtons["tab:" + tab.ToString().ToLowerInvariant()] = () => ShowRoadTab(tab);
            }
            RoadButtons["back"] = CloseRoad;
            _roadStatus.text = "";
            switch (_roadTab)
            {
                case RoadTab.Bus: DrawBus(); break;
                case RoadTab.Stand: DrawStand(); break;
                case RoadTab.Log: DrawLog(); break;
                default: DrawRun(); break;
            }
            FocusFirst();
        }

        /// <summary>With the keys driving, the focus starts on the panel's first primary button (as the New game confirm's).</summary>
        private void FocusFirst()
        {
            if (InputMode.Pointer || _roadRoot == null) return;
            var first = _roadBody.GetComponentsInChildren<Button>().FirstOrDefault(b => b.interactable);
            if (first != null) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(first.gameObject);
        }

        /// <summary>A button on the Road's screen, kept by its key for the checks (a disabled one isn't kept).</summary>
        private Button RoadButton(Transform parent, float x, float y, float w, float h, string label, string key, Action act, bool primary = false,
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
            else RoadButtons[key] = act;
            return b;
        }

        /// <summary>A text in the body, best fit down to the floor.</summary>
        private Text RoadText(Transform parent, float x, float y, float w, float h, string text, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool strong = false, bool italic = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, role, color, anchor);
            t.supportRichText = true;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = UiTheme.Floor;
            t.resizeTextMaxSize = UiTheme.Size(role);
            if (strong) Typography.Strong(t);
            if (italic) Typography.Italic(t);
            return t;
        }

        /// <summary>"★★★☆☆" as gold stars and dim ones: 1 under 1,325 Elo up to 5 from 1,700.</summary>
        private static int Stars(double elo) => Mathf.Clamp(1 + (int)Math.Floor((elo - 1325) / 125.0) + 1, 1, 5);

        private string StarLine(RoadDeck d)
        {
            var T = UiTheme.Current;
            int n = Stars(d.Elo);
            return $"<color={T.GoldHex}>{new string('★', n)}</color><color={T.TextDimHex}>{new string('★', 5 - n)}</color>";
        }

        private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>"2014 · Combo · Xyz" (Main deck for a main-deck engine).</summary>
        private static string DeckFacts(RoadDeck d) =>
            $"{(d.Era > 0 ? d.Era.ToString() : "?")} · {Cap(d.Style)} · {(d.Mechanic == "main" ? "Main deck" : Cap(d.Mechanic))}";

        private string DeckName(string slug) => _state.RoadDeckName(slug);

        // ---- The run tab ----------------------------------------------------------------------------------------------------

        private void DrawRun()
        {
            var p = RoadProfile;
            if (_roadResult != null) { DrawRoadResult(); return; }
            var a = p.Road.Active;
            if (a == null || !p.Road.ActiveValid)
            {
                if (_roadOffer && _roadRank >= 0) DrawOffer();
                else DrawRanks();
                return;
            }
            DrawRoute(a);
            switch (a.Phase)
            {
                case RoadPhase.Duel: DrawVersus(a); break;
                case RoadPhase.Swap: DrawSwap(a); break;
                case RoadPhase.Boon: DrawBoon(a); break;
                default: DrawFork(a); break;
            }
        }

        // ---- The rank picker --------------------------------------------------------------------------------------------------

        private void DrawRanks()
        {
            RoadPanel = "ranks";
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            var s = p.Road;
            if (_roadRank < 0 || _roadRank > s.MaxRank) _roadRank = s.MaxRank;
            RoadText(_roadBody, 40, 10, 800, 40, "ROAD RANKS", TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, 48, 800, 26, "Clear a rank (beat Kit at the end of the line) to open the next. Every opened rank stays yours.", TextRole.Caption, T.TextMuted);
            const float top = 84, step = 74, rowH = 68;
            for (int r = 0; r < Road.Ranks; r++)
            {
                int rank = r;
                bool open = r <= s.MaxRank, cleared = s.Cleared.Contains(r), selected = r == _roadRank;
                var row = Ui.Box(_roadBody, 40, top + r * step, 800, rowH);
                Ui.Image(row, selected ? T.RowPlayable : cleared ? T.RowWon : r % 2 == 0 ? T.RowA : T.RowB);
                if (selected) Ui.Image(Ui.Box(row, 0, 0, 4, rowH), T.Highlight).raycastTarget = false;
                RoadText(row, 14, 0, 70, rowH, r.ToString(), TextRole.Subhead, open ? (selected ? T.Highlight : T.TextBody) : T.TextDim, TextAnchor.MiddleCenter, strong: true);
                RoadText(row, 96, 6, 520, 30, RankWords(r), TextRole.Small, open ? T.Text : T.TextDim);
                var state = cleared ? "Cleared" : open ? "Open" : $"Locked: clear Road Rank {r - 1}";
                RoadText(row, 96, 36, 520, 26, $"Fare {road.Fare(r):N0} DP" + (RoadPlay.FreeSeat(p, road, r) ? " · Kit's spare seat" : ""), TextRole.Caption, T.TextFaint);
                RoadText(row, 620, 0, 168, rowH, state, TextRole.Caption, cleared ? T.Good : open ? T.Gold : T.TextDim, TextAnchor.MiddleRight);
                if (open)
                {
                    Ui.Clickable(row, () => { _roadRank = rank; DrawRoad(); }, style: HoverStyle.Tile);
                    Ui.Focusable(row);
                    RoadButtons["rank:" + r] = () => { _roadRank = rank; DrawRoad(); };
                }
                RoadRows.Add($"rank {r} | {RankWords(r)} | {state}");
            }
            // The rank picked, on the right: its rule, its fare (or Kit's spare seat), why it can't start, and the offer.
            var panel = Ui.Box(_roadBody, 880, 10, 1000, 900);
            Ui.Image(panel, T.Panel);
            int pick = _roadRank;
            RoadText(panel, 30, 20, 940, 50, $"ROAD RANK {pick}", TextRole.Title, T.Gold, strong: true);
            RoadText(panel, 30, 74, 940, 60, RankWords(pick), TextRole.Body, T.Text);
            bool free = RoadPlay.FreeSeat(p, road, pick);
            RoadText(panel, 30, 140, 940, 34, free ? "Kit's spare seat: a free ride tonight, at half Miles." : $"Fare: {road.Fare(pick):N0} DP, paid when you rent a deck. No refunds.",
                TextRole.Body, free ? T.Good : T.TextSoft);
            var rules = road.RulesFor(pick);
            RoadText(panel, 30, 180, 940, 30, $"{rules.Strikes} strike{(rules.Strikes == 1 ? "" : "s")} · six stops · the house champion at stop 3 · Kit at the end of the line", TextRole.Small, T.TextMuted);
            var why = RoadPlay.Blocked(p, road, pick);
            if (why != null) RoadText(panel, 30, 222, 940, 30, why, TextRole.Small, T.Warn);
            RoadButton(panel, 30, 270, 420, 60, "See tonight's offer", "offer", () => { _roadOffer = true; _roadCode = null; DrawRoad(); }, primary: true, enabled: why == null, role: TextRole.Subhead);
            // What the Road has given so far.
            var st = p.Road;
            RoadText(panel, 30, 380, 940, 30, "YOUR ROAD", TextRole.Small, T.Caption, strong: true);
            RoadText(panel, 30, 414, 940, 30, $"Runs finished: {st.RunsFinished} · Kit beaten: {st.KitWins} · Decks logged: {st.Log.Count}", TextRole.Small, T.TextSoft);
            RoadText(panel, 30, 446, 940, 30, $"Miles: {st.Miles:N0} (earned {st.MilesEarned:N0}) · Bus stage {st.BusStage} of {Road.MaxBusStage}", TextRole.Small, T.TextSoft);
            if (p.Road.BusStage >= 2) DrawCodeEntry(panel, pick);
            RoadText(panel, 30, 500, 940, 120, "House rules: you play off the shop's deck wall, never your own binder. Beat a deck and it can ride with you. "
                + "Kit waits at the end of the line with the strongest deck you passed up.", TextRole.Small, T.TextMuted, TextAnchor.UpperLeft);
            _roadStatus.text = $"<color={T.GoldSoftHex}>Kit:</color> Next question: can you win with a deck you've never shuffled?";
        }

        /// <summary>A rank's rule words: rank 0's base, then each rank's own (road.txt).</summary>
        private string RankWords(int rank) => RoadData.Ranks_.FirstOrDefault(r => r.Rank == rank)?.Rule ?? (rank == 0 ? "The base road." : "");

        /// <summary>Bus stage 2's route codes: a six-character field and its offer, at the rank picked (no fare; it counts for nothing).</summary>
        private void DrawCodeEntry(RectTransform panel, int rank)
        {
            var T = UiTheme.Current;
            RoadText(panel, 30, 640, 940, 30, "ROUTE CODE", TextRole.Small, T.Caption, strong: true);
            RoadText(panel, 30, 672, 940, 28, "The same six letters or digits give the same six towns. No fare, and it counts for nothing (no Miles, Log, rank or card).",
                TextRole.Caption, T.TextMuted);
            string typed = "";
            var field = Ui.Input(Ui.Box(panel, 30, 712, 300, 54), "ABC123", UiTheme.Size(TextRole.Subhead), v => typed = v);
            field.characterLimit = 6;
            field.onValidateInput = (text, index, ch) => char.IsLetterOrDigit(ch) && ch < 128 ? char.ToUpperInvariant(ch) : '\0';
            void Ride(string value)
            {
                var code = RoadPlay.NormalCode(value);
                var why = code == null ? "A route code is six letters or digits." : RoadPlay.Blocked(RoadProfile, RoadData, rank, code);
                if (why != null) { _roadStatus.text = $"<color={T.WarnHex}>{why}</color>"; return; }
                _roadCode = code;
                _roadOffer = true;
                DrawRoad();
            }
            RoadButton(panel, 350, 712, 300, 54, "Ride this code", "code", () => Ride(typed));
            RoadButtons["code:"] = () => { }; // (a marker for checks: the entry is drawn)
            DebugRoadCode = Ride;
        }

        /// <summary>For checks: a route code typed into the field and ridden (the entry must be drawn: bus stage 2).</summary>
        public Action<string>? DebugRoadCode { get; private set; }

        // ---- The start offer --------------------------------------------------------------------------------------------------

        private void DrawOffer()
        {
            RoadPanel = "offer";
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            int rank = _roadRank;
            var code = _roadCode;
            var route = RoadPlay.Preview(p, road, rank, code);
            bool rerolled = code == null && RoadPlay.Rerolled(p.Road, rank);
            var offer = rerolled ? route.RerollOffer : route.StartOffer;
            bool free = code == null && RoadPlay.FreeSeat(p, road, rank);
            var poster = road.Posters.FirstOrDefault(x => x.Id == route.PosterId);
            RoadText(_roadBody, 40, 10, 1400, 46, $"TONIGHT'S OFFER · ROAD RANK {rank}", TextRole.Title, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, 58, 1840, 30, poster != null ? $"This week's poster: <b>{poster.Name}</b>. {SpokenLine(poster.Line)}" : "Pick one deck off the wall to fly for the whole run.",
                TextRole.Small, T.TextSoft);
            if (code != null) RoadText(_roadBody, 40, 90, 1840, 28, $"Route code {code}: no fare, and the run counts for nothing (no Miles, Log, rank or card).", TextRole.Caption, T.Warn);
            else RoadText(_roadBody, 40, 90, 1840, 28, free ? "Kit's spare seat: this run is free, at half Miles." : $"Renting a deck pays the fare: {road.Fare(rank):N0} DP (you have {p.Dp:N0}).",
                TextRole.Caption, free ? T.Good : T.TextMuted);
            for (int i = 0; i < offer.Count; i++)
            {
                var slug = offer[i];
                var d = road.Deck(slug);
                var card = Ui.Box(_roadBody, 40 + i * 620, 130, 600, 640);
                Ui.Image(card, T.Panel);
                if (d != null)
                {
                    RoadArt.Pin(card, 20, 20, 140, d, p.Road.Log.ContainsKey(slug));
                    RoadText(card, 180, 24, 400, 46, DeckName(slug), TextRole.Heading, T.Text, strong: true);
                    RoadText(card, 180, 72, 400, 30, DeckFacts(d), TextRole.Small, T.TextSoft);
                    RoadText(card, 180, 104, 400, 30, StarLine(d), TextRole.Body, T.Gold);
                    if (d.Easy)
                    {
                        var chip = Ui.Box(card, 180, 140, 150, 28);
                        Ui.Image(chip, T.Good.WithAlpha(0.25f)).raycastTarget = false;
                        RoadText(chip, 0, 0, 150, 28, "Easy to fly", TextRole.Caption, T.Good, TextAnchor.MiddleCenter, strong: true);
                    }
                    var how = d.How.Length > 0 ? d.How : "No notes on this one. Shuffle and see.";
                    var area = Ui.Box(card, 24, 190, 552, 320);
                    var t = Ui.FitOrScroll(area, how, UiTheme.Size(TextRole.Body), UiTheme.Floor, T.TextBody, TextAnchor.UpperLeft);
                    t.font = Typography.Font(Typography.FaceOf(TextRole.Body));
                    RoadText(card, 24, 520, 552, 28, p.Road.Log.ContainsKey(slug) ? "In your Pilot's Log" : p.Road.EverHeld.Contains(slug) ? "Flown before" : "New to you",
                        TextRole.Caption, T.TextFaint);
                }
                var label = code != null ? "Fly it: no fare" : free ? "Rent it: Kit's spare seat" : $"Rent it: {road.Fare(rank):N0} DP";
                var key = "rent:" + slug;
                bool armed = _roadArmed == key;
                RoadButton(card, 24, 566, 552, 56, armed ? "Click again to rent it" : label, key, () => RentClicked(rank, slug, key), primary: armed || i == 0,
                    enabled: RoadPlay.Blocked(p, road, rank, code) == null, role: TextRole.Subhead);
                RoadRows.Add($"rental {slug} | {DeckName(slug)} | {(d != null ? DeckFacts(d) : "?")} | stars {(d != null ? Stars(d.Elo) : 0)}{(d?.Easy == true ? " | easy" : "")}");
            }
            // One reroll a run, when the offer has one (some routes don't).
            // One reroll a run, saved (RoadPlay.Reroll), when the route has a second offer (some don't).
            if (code == null && !rerolled && route.RerollOffer.Count > 0)
                RoadButton(_roadBody, 40, 800, 420, 56, "Reroll the offer (once)", "reroll", () =>
                {
                    if (RoadPlay.Reroll(RoadProfile, RoadData, rank)) _state.Save();
                    _roadArmed = null;
                    DrawRoad();
                });
            else if (rerolled) RoadText(_roadBody, 40, 800, 600, 56, "Rerolled: this is the run's second offer.", TextRole.Small, T.TextMuted);
            RoadButton(_roadBody, 1460, 800, 420, 56, "Back to the ranks", "ranks", () => { _roadOffer = false; _roadCode = null; _roadArmed = null; DrawRoad(); });
            _roadStatus.text = $"<color={T.GoldSoftHex}>Kit:</color> Every deck on every wall plays a little like whoever built it.";
        }

        /// <summary>A "speaker: text" line as shown: a narration line's text alone, a speaker's in quotes.</summary>
        private static string SpokenLine(string line)
        {
            var colon = line.IndexOf(':');
            if (colon <= 0) return line;
            var who = line.Substring(0, colon).Trim();
            var text = line.Substring(colon + 1).Trim();
            return who == "-" ? text : $"{Cap(who)}: “{text}”";
        }

        /// <summary>Rent: the first click arms, the second starts the run (the fare paid by the engine), saved at once.</summary>
        private void RentClicked(int rank, string slug, string key)
        {
            if (_roadArmed != key) { _roadArmed = key; DrawRoad(); return; }
            _roadArmed = null;
            var p = RoadProfile;
            int dp = p.Dp;
            var code = _roadCode;
            var run = RoadPlay.Start(p, RoadData, rank, slug, code);
            if (run == null) { DrawRoad(); _roadStatus.text = $"<color={UiTheme.Current.BadHex}>{RoadPlay.Blocked(p, RoadData, rank, code) ?? "That deck isn't on the offer."}</color>"; return; }
            _roadCode = null;
            _state.Save();
            _roadOffer = false;
            _roadRaised.Clear();
            DrawRoad();
            _roadStatus.text = run.RouteCode ? $"Route code run with {DeckName(slug)}: no fare. The bus pulls out." : run.FreeSeat ? $"You took Kit's spare seat with {DeckName(slug)}. The bus pulls out."
                : $"Fare paid: {dp - p.Dp:N0} DP. You rented {DeckName(slug)}. The bus pulls out.";
        }

        // ---- The route strip ------------------------------------------------------------------------------------------------

        private void DrawRoute(RoadProgress a)
        {
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            var rules = road.RulesFor(a.Route.Rank);
            var poster = road.Posters.FirstOrDefault(x => x.Id == a.Route.PosterId);
            const float w = 300, gap = 8;
            for (int i = 1; i <= Road.Stops; i++)
            {
                var stop = a.Route.Stop(i);
                bool done = i < a.Stop, here = i == a.Stop;
                var box = Ui.Box(_roadBody, 40 + (i - 1) * (w + gap), 8, w, 112);
                Ui.Image(box, here ? T.RowPlayable : done ? T.RowWon : T.RowA);
                if (here) Ui.Image(Ui.Box(box, 0, 0, w, 4), T.Highlight).raycastTarget = false;
                var town = i == Road.Stops ? "The end of the line" : stop.Town;
                RoadText(box, 12, 6, w - 24, 30, $"{i} · {town}", TextRole.Small, here ? T.Highlight : done ? T.Good : T.TextSoft, strong: true);
                string what = i == 3 ? "House champion" : i == Road.Stops ? "Kit" : "A fork: two seats";
                string beaten = done && a.Beaten.Count >= i ? "Beat " + DeckName(a.Beaten[i - 1]) : "";
                RoadText(box, 12, 40, w - 24, 28, what, TextRole.Caption, T.TextMuted);
                RoadText(box, 12, 72, w - 24, 30, beaten.Length > 0 ? beaten : here ? "You are here" : "", TextRole.Caption, done ? T.Good : T.Gold);
                RoadRows.Add($"stop {i} | {town} | {what}{(done ? " | done" : here ? " | here" : "")}");
            }
            // The run's line: the deck you fly, strikes, Miles, the poster, Forfeit.
            var mine = road.Deck(a.Deck);
            RoadArt.Pin(_roadBody, 40, 132, 72, mine, p.Road.Log.ContainsKey(a.Deck));
            RoadText(_roadBody, 124, 132, 640, 36, $"Flying: <b>{DeckName(a.Deck)}</b>", TextRole.Body, T.Text);
            RoadText(_roadBody, 124, 170, 640, 30, mine != null ? DeckFacts(mine) + "   " + StarLine(mine) : "", TextRole.Small, T.TextSoft);
            var strikes = new string('●', Math.Max(0, a.Strikes)) + new string('○', Math.Max(0, rules.MaxStrikes - a.Strikes));
            RoadText(_roadBody, 780, 132, 420, 36, $"Strikes left: <color={T.BadHex}>{strikes}</color>", TextRole.Body, T.Text);
            RoadText(_roadBody, 780, 170, 420, 30, $"Miles this run: {a.MilesThisRun:N0}{(a.FreeSeat ? " (spare seat: half)" : "")}", TextRole.Small, T.TextSoft);
            RoadText(_roadBody, 1210, 132, 470, 36, $"Road Rank {a.Route.Rank}" + (poster != null ? $" · {poster.Name}" : ""), TextRole.Body, T.Gold);
            var flags = new List<string>();
            if (a.RestStop) flags.Add("Rest Stop held");
            if (a.CallToss || a.PlayerGoesFirst != null) flags.Add("You call the next toss");
            if (a.Scouted) flags.Add("Scouting Report ready");
            if (a.SecondLook) flags.Add("Second Look ready");
            RoadText(_roadBody, 1210, 170, 470, 30, flags.Count > 0 ? string.Join(" · ", flags) : "", TextRole.Small, T.Good);
            bool armed = _roadArmed == "forfeit";
            RoadButton(_roadBody, 1700, 140, 180, 56, armed ? "Sure? No refund" : "Forfeit", "forfeit", ForfeitClicked, primary: armed);
            Ui.Image(Ui.Box(_roadBody, 40, 214, 1840, 2), T.Divider).raycastTarget = false;
            RoadRows.Add($"flying {a.Deck} | strikes {a.Strikes} | miles {a.MilesThisRun} | phase {a.Phase} | stop {a.Stop}");
        }

        private void ForfeitClicked()
        {
            if (_roadArmed != "forfeit")
            {
                _roadArmed = "forfeit";
                DrawRoad();
                _roadStatus.text = $"<color={UiTheme.Current.WarnHex}>Forfeit the run? The fare isn't refunded. Click Forfeit again to give it up.</color>";
                return;
            }
            _roadArmed = null;
            RoadPlay.Forfeit(RoadProfile);
            _state.Save();
            _roadOffer = false;
            DrawRoad();
            _roadStatus.text = "Run forfeited. The bus turns round for home.";
        }

        // ---- The fork -----------------------------------------------------------------------------------------------------------

        private const float PanelTop = 230;

        private static string SeatWords(RoadSeatKind kind) => kind switch
        {
            RoadSeatKind.Low => "The low road",
            RoadSeatKind.High => "The high road",
            RoadSeatKind.Third => "The long way round",
            RoadSeatKind.Champion => "The house champion",
            _ => "Kit",
        };

        private string WhoName(RoadSeat seat) =>
            seat.Kind == RoadSeatKind.Kit ? (_state.RoadCharacter(RoadData.Host)?.Name ?? "Kit")
            : _state.RoadCharacter(seat.Character)?.Name ?? CampaignState.SlugTitle(seat.Character);

        private void DrawFork(RoadProgress a)
        {
            RoadPanel = "fork";
            var T = UiTheme.Current;
            var road = RoadData;
            var seats = RoadPlay.Seats(RoadProfile.Road, road);
            var stop = a.Route.Stop(a.Stop);
            string head = a.Stop == 3 ? $"STOP 3 · {stop.Town.ToUpperInvariant()}: THE HOUSE CHAMPION" : a.Stop == Road.Stops ? "THE END OF THE LINE: KIT"
                : $"STOP {a.Stop} · {stop.Town.ToUpperInvariant()}: PICK YOUR SEAT";
            RoadText(_roadBody, 40, PanelTop, 1840, 44, head, TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, PanelTop + 44, 1840, 28, seats.Count > 1 ? "Two tables tonight. The seat you don't take is passed up, and Kit remembers what you pass up."
                : "One table at this stop.", TextRole.Caption, T.TextMuted);
            float w = seats.Count >= 3 ? 600 : 900, gap = seats.Count >= 3 ? 20 : 40;
            for (int i = 0; i < seats.Count; i++)
            {
                var seat = seats[i];
                var d = road.Deck(seat.Deck);
                var card = Ui.Box(_roadBody, 40 + i * (w + gap), PanelTop + 84, w, 520);
                Ui.Image(card, T.Panel);
                var face = Ui.Box(card, 20, 20, 150, 150);
                Ui.Image(face, T.Well);
                face.gameObject.AddComponent<RectMask2D>();
                Portraits.Place(face, seat.Kind == RoadSeatKind.Kit ? road.Host : seat.Character);
                RoadText(card, 190, 20, w - 210, 30, SeatWords(seat.Kind), TextRole.Small, T.Caption, strong: true);
                RoadText(card, 190, 52, w - 210, 44, WhoName(seat), TextRole.Heading, T.Text, strong: true);
                if (d != null)
                {
                    RoadArt.Pin(card, 190, 100, 64, d, RoadProfile.Road.Log.ContainsKey(seat.Deck));
                    RoadText(card, 264, 100, w - 284, 32, DeckName(seat.Deck), TextRole.Body, T.Text, strong: true);
                    RoadText(card, 264, 134, w - 284, 28, DeckFacts(d) + "   " + StarLine(d), TextRole.Small, T.TextSoft);
                    var how = d.How.Length > 0 ? d.How : "";
                    if (how.Length > 0)
                    {
                        var area = Ui.Box(card, 20, 190, w - 40, 210);
                        Ui.FitOrScroll(area, how, UiTheme.Size(TextRole.Small), UiTheme.Floor, T.TextMuted, TextAnchor.UpperLeft);
                    }
                }
                var kind = seat.Kind;
                RoadButton(card, 20, 440, (w - 60) / 2, 60, seats.Count > 1 ? "Sit here" : "Take the seat", "seat:" + kind, () => SeatClicked(kind), primary: i == 0, role: TextRole.Subhead);
                if (a.Scouted && seats.Count > 1)
                {
                    var them = new List<(string who, string deck)> { (WhoName(seat), seat.Deck) };
                    RoadButton(card, 40 + (w - 60) / 2, 440, (w - 60) / 2, 60, "Scouting Report", "scout:" + kind, () => { HideRoad(); RoadScout?.Invoke(them); });
                }
                RoadRows.Add($"seat {kind} | {WhoName(seat)} | {seat.Deck}");
            }
            if (seats.Count == 0) RoadText(_roadBody, 40, PanelTop + 100, 1000, 40, "Nobody's at this stop. That shouldn't happen: forfeit and tell the driver.", TextRole.Body, T.Warn);
            _roadStatus.text = a.Stop == 3 ? $"{RoadData.Champions.FirstOrDefault(c => c.Deck == seats.FirstOrDefault()?.Deck)?.Town ?? stop.Town}: the town's champion keeps the best deck off the wall."
                : "Pick a seat. After a win, you may swap your deck for the one you beat.";
        }

        private void SeatClicked(RoadSeatKind kind)
        {
            var s = RoadProfile.Road;
            RoadPlay.PickSeat(s, RoadData, kind);
            _state.Save();
            DrawRoad();
        }

        // ---- The versus ---------------------------------------------------------------------------------------------------------

        private void DrawVersus(RoadProgress a)
        {
            RoadPanel = "versus";
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            var s = p.Road;
            var (seat, opponent, deck) = RoadPlay.Next(s, road, _state.RoadRoster);
            // At the end of the line it's Kit across the table, whoever's deck Kit is flying (the deck's own player sets the style).
            var who = (seat.Kind == RoadSeatKind.Kit ? _state.RoadCharacter(road.Host) : _state.RoadCharacter(opponent.Id)) ?? opponent;
            var stop = a.Route.Stop(a.Stop);
            // The house champion's meeting scene, once, before the versus.
            var meet = RoadPlay.MeetEvent(s, road);
            if (meet.Length > 0 && _roadRaised.Add($"{a.Route.RunNumber}:{meet}"))
            {
                HideRoad();
                RoadStory?.Invoke(new[] { meet }, new Dictionary<string, string> { ["town"] = stop.Town, ["deck"] = DeckName(deck) }, () => OpenRoad());
                return;
            }
            RoadText(_roadBody, 40, PanelTop, 1840, 44, a.Stop == Road.Stops ? "THE END OF THE LINE" : $"STOP {a.Stop} · {stop.Town.ToUpperInvariant()}", TextRole.Heading, T.LibraryGold, strong: true);
            // You.
            var mine = road.Deck(a.Deck);
            var left = Ui.Box(_roadBody, 40, PanelTop + 56, 860, 480);
            Ui.Image(left, T.Panel);
            Ui.Image(Ui.Box(left, 0, 0, 860, 6), T.Info).raycastTarget = false;
            RoadText(left, 30, 24, 800, 44, "You", TextRole.Title, T.Text, strong: true);
            RoadArt.Pin(left, 30, 84, 120, mine, s.Log.ContainsKey(a.Deck));
            RoadText(left, 170, 90, 660, 40, DeckName(a.Deck), TextRole.Heading, T.Text, strong: true);
            if (mine != null) RoadText(left, 170, 134, 660, 30, DeckFacts(mine) + "   " + StarLine(mine), TextRole.Small, T.TextSoft);
            RoadText(left, 30, 220, 800, 30, "A rental, played as built. Your own decks and cards stay home.", TextRole.Small, T.TextMuted);
            // Them.
            var theirs = road.Deck(deck);
            var right = Ui.Box(_roadBody, 1020, PanelTop + 56, 860, 480);
            Ui.Image(right, T.Panel);
            Ui.Image(Ui.Box(right, 0, 0, 860, 6), T.Bad).raycastTarget = false;
            var face = Ui.Box(right, 690, 24, 140, 140);
            Ui.Image(face, T.Well);
            face.gameObject.AddComponent<RectMask2D>();
            Portraits.Place(face, who.Id);
            RoadText(right, 30, 24, 640, 44, who.Name, TextRole.Title, T.Text, strong: true);
            if (who.Title.Length > 0) RoadText(right, 30, 68, 640, 28, who.Title, TextRole.Small, T.TextSoft, italic: true);
            RoadArt.Pin(right, 30, 110, 96, theirs, false);
            RoadText(right, 140, 112, 540, 36, DeckName(deck), TextRole.Heading, T.Text, strong: true);
            if (theirs != null) RoadText(right, 140, 150, 540, 30, DeckFacts(theirs) + "   " + StarLine(theirs), TextRole.Small, T.TextSoft);
            RoadText(right, 30, 220, 800, 30, (seat.Kind == RoadSeatKind.Kit && who.Id != opponent.Id ? $"Flying it the way {opponent.Name} does: " : "") + opponent.StyleSummary + " · full strength", TextRole.Small, T.TextMuted);
            if (seat.Kind == RoadSeatKind.Kit && seat.Deck2 != null)
                RoadText(right, 30, 254, 800, 30, $"One sitting: {DeckName(seat.Deck)}, then {DeckName(seat.Deck2)} ({(a.KitIndex == 0 ? "first" : "second")} now)", TextRole.Small, T.Warn);
            var line = seat.Kind == RoadSeatKind.Kit ? RoadPlay.KitLine(s, road) : "";
            var quote = line.Length > 0 ? SpokenLine(line) : who.IntroFor(p.WinsAgainst(who.Id) + (p.Losses.TryGetValue(who.Id, out var l) ? l : 0) > 0);
            if (quote.Length > 0) RoadText(right, 30, 300, 800, 120, line.Length > 0 ? quote : $"“{quote}”", TextRole.Body, T.Quote, TextAnchor.UpperLeft, italic: true);
            // The toss: called (by you through Call the Toss, or by a CPU that calls), else a coin.
            var first = RoadPlay.FirstPlayer(s, road);
            var toss = TossWords(a, who.Name, first);
            RoadText(_roadBody, 40, PanelTop + 548, 1840, 34, toss, TextRole.Body, first == null ? T.TextSoft : T.Warn, TextAnchor.MiddleCenter);
            RoadButton(_roadBody, 760, PanelTop + 590, 400, 64, "Duel!", "duel", () => { HideRoad(); RoadDuelStart?.Invoke(); }, primary: true, role: TextRole.Heading);
            RoadRows.Add($"versus | {who.Name} | {deck} | toss {(first == null ? "coin" : first == 0 ? "you first" : "they first")} | {toss}");
            _roadStatus.text = $"Strikes left: {a.Strikes}. A loss costs one and replays this seat; a draw replays it free.";
        }

        /// <summary>Who calls the toss: "You call the toss: you go first." / "Kit calls the toss: you go second." / the coin.</summary>
        private static string TossWords(RoadProgress a, string them, int? first)
        {
            if (first == null) return "A coin toss decides who goes first.";
            bool yours = a.PlayerGoesFirst != null || a.CallToss;
            var side = first == 0 ? "you go first" : "you go second";
            return yours ? $"You call the toss: {side}." : $"{them} calls the toss: {side}.";
        }

        /// <summary>For checks: the toss line the versus shows ("" before it's drawn).</summary>
        public string DebugRoadToss => RoadRows.FirstOrDefault(r => r.StartsWith("versus |")) ?? "";
    }
}
