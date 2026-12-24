using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Weekend Cup's screens (docs/dev/WEEKEND-CUP-UI-2026-12-02.md; part E3): the cup's screen wired to the campaign screen's
    /// strip button and to D3's duels (<see cref="InitWeekendScreen"/>), and the screens' rows of <c>-weekendcheck</c>
    /// (<see cref="WeekendCheckScreens"/>, called at the end of D3's rows): each state of the design's section 10 with a
    /// screenshot and an assertion that fails when the screen is broken. The strip button's click, Enter's click, Collect's
    /// click and Close up's clicks go through a virtual Input System mouse (a press, then the release two frames later).
    /// </summary>
    public sealed partial class DuelController
    {
        private WeekendScreen _weekendScreen = null!;

        /// <summary>Called once by D3's init (after InitBrackets): the cup's screen and its wiring.</summary>
        private void InitWeekendScreen()
        {
            _weekendScreen = gameObject.AddComponent<WeekendScreen>();
            _weekendScreen.Init(_campaign, _library, _shop);
            ShowCupScreen = () => { MainStreetTheme(); _campaignScreen.Close(); _weekendScreen.Open(); };
            _campaignScreen.WeekendCupClicked += () => ShowCupScreen?.Invoke();
            _weekendScreen.BackClicked += () => { _weekendScreen.Close(); _campaignScreen.Open(); };
            _weekendScreen.DuelClicked += () => { _weekendScreen.Close(); StartCupDuel(); };
            _weekendScreen.ScoutClicked += seat => { _weekendScreen.Close(); ShowCupScout(seat); };
        }

        private IEnumerator WeekendCheckScreens(string folder)
        {
            static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
            void Report(string what, bool ok) => WeekendReport("E3 " + what, ok);
            IEnumerator Shot(string name) => WeekendShot(folder, name);
            // A state shot at 1280x720 and once more at 1920x1080 (the owner's list: every named state at two sizes).
            // After each resize the screen is laid out again, as the four-size loops do (a stale layout is no evidence).
            IEnumerator Shot2(string name)
            {
                yield return Shot(name);
                yield return Size(1920, 1080);
                yield return Relay();
                yield return Shot(name + "-1920x1080");
                yield return Size(1280, 720);
                yield return Relay();
            }
            IEnumerator Relay()
            {
                if (_weekendScreen.IsOpen) _weekendScreen.DebugRefresh(); else yield return OpenCampaign();
                Canvas.ForceUpdateCanvases();
                yield return Frames(3);
            }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Size(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.0f);
            }
            IEnumerator ReadStory()
            {
                for (float t = Time.realtimeSinceStartup + 60; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
            }
            IEnumerator Settle()
            {
                for (float t = Time.realtimeSinceStartup + 4; (_campaignScreen.DebugSlotFading || _campaignScreen.DebugDayChip?.Playing == true) && Time.realtimeSinceStartup < t;) yield return null;
                yield return Frames(2);
            }
            IEnumerator OpenCampaign()
            {
                _scenes.Close();
                if (_shop.IsOpen) _shop.Close();
                _weekendScreen.Close();
                _campaign.PendingUnlocks.Clear();
                _campaignScreen.Close();
                _campaignScreen.Open();
                yield return Frames(3);
                yield return ReadStory();
                for (int i = 0; i < 12 && !_campaignScreen.IsOpen; i++)
                {
                    if (_scenes.IsOpen && _scenes.Buttons.TryGetValue("Continue", out var next)) next();
                    yield return Frames(3);
                    yield return ReadStory();
                }
                yield return Until(() => _campaignScreen.IsOpen, 4);
                yield return Settle();
            }
            IEnumerator OpenCup()
            {
                _campaignScreen.Close();
                _weekendScreen.Open();
                yield return Frames(3);
            }
            float Used(Text t) => t.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, t.canvas != null ? t.canvas.scaleFactor : 1f);
            bool Inside(Rect r) => r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= 1920.5f && r.yMax <= 1080.5f;
            string Cut(string s, int n = 160) => s.Length <= n ? s : s.Substring(0, n) + "...";
            string Cup() => _weekendScreen.DebugPlainText;
            CalendarChip? Chip() => _campaignScreen.DebugDayChip;

            // Real input: a check-only Input System mouse; a click is a press on one frame and its release two frames later.
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("WeekendCheckMouse");
            void Put(Vector2 at, bool left = false) =>
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, left));
            IEnumerator Click(Vector2? where)
            {
                if (where is not Vector2 at) yield break;
                Put(at);
                yield return Frames(2);
                Put(at, true);
                yield return Frames(2);
                Put(at);
                yield return Frames(3);
            }

            // The strip's boxes as laid out: the cup button inside the strip row, 14 clear of the chip; nothing overlapping.
            List<string> StripProblems(bool cupWanted, float cupX, float chipX)
            {
                var problems = new List<string>();
                var (status, chip, closeUp, note) = _campaignScreen.DebugDayStripRects;
                var cup = _campaignScreen.DebugCupRect;
                var ot = _campaignScreen.DebugOvertimeRect;
                if (_campaignScreen.DebugCupShown != cupWanted) problems.Add($"cup button shown {_campaignScreen.DebugCupShown}");
                if (!Mathf.Approximately(chip.x, chipX)) problems.Add($"chip at {chip.x}");
                if (cupWanted)
                {
                    if (!Mathf.Approximately(cup.x, cupX) || cup.width != 180 || cup.height != 46 || !Mathf.Approximately(cup.y, 1020)) problems.Add($"cup button {cup}");
                    if (!Inside(cup)) problems.Add($"cup {cup} off the canvas");
                    if (cup.Overlaps(chip) || cup.xMax > chip.xMin - 13) problems.Add($"cup {cup.xMin:0}..{cup.xMax:0} not 14 clear of the chip at {chip.xMin:0}");
                    if (ot.width > 0 && cup.Overlaps(ot)) problems.Add("cup overlaps Overtime");
                    if (closeUp.width > 0 && cup.Overlaps(closeUp)) problems.Add("cup overlaps Close up");
                    if (status.xMax > cup.xMin - 13) problems.Add($"status ends at {status.xMax:0}, cup at {cup.xMin:0}");
                    if (_campaignScreen.DebugDayNoteShown && note.xMax > cup.xMin - 13) problems.Add($"note ends at {note.xMax:0}, cup at {cup.xMin:0}");
                    if (_campaignScreen.DebugCupText is Text label)
                    {
                        if (label.fontSize < UiTheme.Floor) problems.Add($"cup label at {label.fontSize}");
                        if (label.preferredWidth > 180 + 1) problems.Add($"cup label runs {label.preferredWidth:0}");
                    }
                }
                else if (status.xMax > chip.xMin - 13) problems.Add($"status ends at {status.xMax:0}, chip at {chip.xMin:0}");
                if (status.Overlaps(chip)) problems.Add("status overlaps the chip");
                return problems;
            }

            try
            {
                var circuits = _campaign.Circuits;
                CampaignState.WeekdayOverride = 5;
                yield return Size(1280, 720);

                // ---- 17. A too-early save (the Rookie Cup not cleared) on a Saturday: no button, the chip's line, no room ----------
                {
                    _campaign.Start(CampaignState.Starters[1]);
                    var early = _campaign.Profile!;
                    foreach (var sc in _story.Scenes) Story.MarkSeen(early, sc);
                    _campaign.Save();
                    WeekendFixture(5, 0);
                    yield return OpenCampaign();
                    var tip = Chip()?.DebugTip ?? "";
                    var rooms = _campaign.CupDivisions().Count;
                    yield return Shot2("e3-too-early-saturday");
                    Report($"17. too early (cup open {_campaign.CupOpen}): cup button shown {_campaignScreen.DebugCupShown}; rooms {rooms}; chip tooltip has \"opens after you clear the Rookie Cup\" {tip.Contains("Gus's Weekend Cup opens after you clear the Rookie Cup.")}",
                        _campaign.Cup != null && !_campaign.CupOpen && !_campaignScreen.DebugCupShown && rooms == 0 && tip.Contains("Gus's Weekend Cup opens after you clear the Rookie Cup."));
                }

                var profile = WeekendFreshSave();
                var cal = _campaign.Calendar!;
                var cupData = _campaign.Cup!;
                var block = cupData.Block;

                // ---- 2. Friday: no button; the chip's "Tomorrow: ..." ---------------------------------------------------------------
                {
                    WeekendFixture(4, 0);
                    yield return OpenCampaign();
                    var tip = Chip()?.DebugTip ?? "";
                    yield return Shot("e3-friday-strip");
                    Report($"2. Friday: cup button shown {_campaignScreen.DebugCupShown}; chip tooltip has \"Tomorrow: the Weekend Cup at Gus's.\" {tip.Contains("Tomorrow: the Weekend Cup at Gus's.")}",
                        !_campaignScreen.DebugCupShown && tip.Contains("Tomorrow: the Weekend Cup at Gus's."));
                }

                // ---- 1. Saturday's strip at four sizes: the cup at 1292 (no Overtime), at 1058 beside Overtime in Late --------------
                foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
                {
                    yield return Size(w, h);
                    WeekendFixture(5, 0);
                    yield return OpenCampaign();
                    Chip()?.HideTag();
                    Canvas.ForceUpdateCanvases();
                    yield return Frames(2);
                    var p1 = StripProblems(true, 1292, 1486);
                    var label1 = _campaignScreen.DebugCupLabel;
                    var tip1 = _campaignScreen.DebugCupTip;
                    if (label1 != "Weekend Cup") p1.Add($"label \"{label1}\"");
                    if (!tip1.Contains("Win 2 of 3 and you're in Sunday's top four. Pick a room and one of your decks.")) p1.Add($"tooltip \"{tip1}\"");
                    var status1 = _campaignScreen.DebugStatusRect;
                    if (!Mathf.Approximately(status1.xMax, 1278)) p1.Add($"status ends at {status1.xMax}");
                    yield return Shot($"e3-strip-saturday-{w}x{h}");
                    // Late, nothing holding: Overtime shows; the chip at 1252 and the cup at 1058.
                    WeekendFixture(5, 3);
                    yield return OpenCampaign();
                    Chip()?.HideTag();
                    Canvas.ForceUpdateCanvases();
                    yield return Frames(2);
                    bool ot = _campaignScreen.DebugOvertimeShown;
                    var p2 = ot ? StripProblems(true, 1058, 1252) : new List<string> { $"Overtime not shown (\"{_campaign.OvertimeBlocked()}\")" };
                    if (ot && !Mathf.Approximately(_campaignScreen.DebugStatusRect.xMax, 1044)) p2.Add($"status ends at {_campaignScreen.DebugStatusRect.xMax}");
                    yield return Shot($"e3-strip-saturday-overtime-{w}x{h}");
                    Report($"1. {w}x{h}: Saturday strip: cup {_campaignScreen.DebugCupRect}, problems [{string.Join("; ", p1)}]; with Overtime: problems [{string.Join("; ", p2)}]",
                        p1.Count == 0 && p2.Count == 0);
                }
                yield return Size(1280, 720);

                // ---- 3. The cup button by a real click: the Enter tab, a room picked; at four sizes --------------------------------
                WeekendFixture(5, 0);
                yield return OpenCampaign();
                var cupAt = _campaignScreen.DebugCupOnScreen;
                yield return Click(cupAt);
                yield return Until(() => _weekendScreen.IsOpen, 3);
                bool opened = _weekendScreen.IsOpen && _weekendScreen.DebugTab == 0;
                Report($"3a. a real click on the strip's Weekend Cup (at {cupAt}) opens the cup's screen on Enter: open {_weekendScreen.IsOpen}, tab {_weekendScreen.DebugTab}", cupAt != null && opened);
                if (!_weekendScreen.IsOpen) yield return OpenCup();
                var rooms3 = _campaign.CupDivisions();
                var room = rooms3.Count > 1 ? rooms3[1] : rooms3.FirstOrDefault();
                if (room == null) { Report("3. an open room", false); yield break; }
                // The empty board, before any entry (15).
                _weekendScreen.DebugPickTab(2);
                yield return Frames(2);
                bool emptyBoard = Cup().Contains("Nothing on the board yet. The weeks you enter show here.");
                yield return Shot("e3-board-empty");
                Report($"15a. the Board before any entry: the empty line {emptyBoard}", emptyBoard);
                _weekendScreen.DebugPickTab(0);
                _weekendScreen.DebugPickRoom(room.Id);
                yield return Frames(2);
                foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
                {
                    yield return Size(w, h);
                    _weekendScreen.DebugRefresh();
                    yield return Frames(3);
                    var text = Cup();
                    var problems = _weekendScreen.DebugProblems();
                    var (shown, on, label) = _weekendScreen.DebugEnter;
                    var want = $"Enter · {N(room.Entry)} DP";
                    if (!shown || !on || label != want) problems.Add($"Enter \"{label}\" shown {shown} on {on} (want \"{want}\": \"{_weekendScreen.DebugReason.text}\")");
                    foreach (var r in rooms3) if (!text.Contains(r.Name) || !text.Contains($"{N(r.Entry)} DP")) problems.Add($"room {r.Name} or its fee missing");
                    if (!text.Contains("THE ROOM · 8 SEATS") || _campaign.CupRoom(room).Count != 7) problems.Add($"seats ({_campaign.CupRoom(room).Count} CPUs)");
                    for (int p = 0; p < room.Pay.Length; p++)
                    {
                        if (room.Pay[p] >= room.Entry) problems.Add($"place {p} pays {room.Pay[p]} >= {room.Entry}");
                        if (!text.Contains(room.Pay[p] > 0 ? $"+{N(room.Pay[p])} DP" : "no DP")) problems.Add($"pay row {p} missing");
                    }
                    if (!text.Contains("Prize cards sell for nothing: they're for your binder and your decks.")) problems.Add("the sell sentence missing");
                    var entryWant = room.Finish.Length > 0 ? $"Entry: {N(room.Entry)} DP · the finish bonus pays it back" : $"Entry: {N(room.Entry)} DP (not refunded) · you have {N(profile.Dp)} DP";
                    if (!text.Contains(entryWant) || (room.Finish.Length > 0 && text.Contains("not refunded"))) problems.Add($"the entry line (want \"{entryWant}\")");
                    var (costText, costColor) = _weekendScreen.DebugCost;
                    if (costText != "Takes 3 of today's 4" || costColor != UiTheme.Current.TextMuted) problems.Add($"cost \"{costText}\"");
                    if (_weekendScreen.DebugDeck.Length == 0) problems.Add("no deck picked");
                    if (text.Contains("Swiss") || text.Contains("OMW")) problems.Add("a word that must not show");
                    int fresh = GameObject.Find("WeekendCanvas")?.GetComponentsInChildren<RectTransform>().Count(t => t.name == "NewFace") ?? 0;
                    // The finish row (JAK-156): "Play all three rounds" and the room's finish list, first to last, inside the screen.
                    var finishProblems = new List<string>();
                    var wantBack = room.Finish.Length > 0 ? $"+{N(room.Finish[0])} to +{N(room.Finish[room.Finish.Length - 1])} DP back" : "";
                    if (room.Finish.Length != 4) finishProblems.Add($"the {room.Name}'s finish list [{string.Join(",", room.Finish)}] (want 4 numbers)");
                    var finishRow = GameObject.Find("WeekendCanvas")?.GetComponentsInChildren<RectTransform>().FirstOrDefault(t => t.name == "FinishRow");
                    if (finishRow == null) finishProblems.Add("no finish row");
                    else
                    {
                        var words = string.Join(" / ", finishRow.GetComponentsInChildren<Text>().Select(t => t.text));
                        if (!words.Contains("Play all three rounds") || wantBack.Length == 0 || !words.Contains(wantBack)) finishProblems.Add($"the row reads \"{words}\" (want \"Play all three rounds\" and \"{wantBack}\")");
                        var corners = new Vector3[4];
                        finishRow.GetWorldCorners(corners);
                        var last = GameObject.Find("WeekendCanvas")?.GetComponentsInChildren<RectTransform>().FirstOrDefault(t => t.name == "CostLine");
                        if (last != null)
                        {
                            var lc = new Vector3[4];
                            last.GetWorldCorners(lc);
                            if (lc[1].y > corners[0].y + 0.5f) finishProblems.Add("the cost line sits above the finish row");
                        }
                    }
                    if (!text.Contains("a conceded or left round loses the finish bonus")) finishProblems.Add("the pay rule doesn't say a conceded round loses it");
                    yield return Shot($"e3-enter-{room.Id}-{w}x{h}");
                    Report($"3. {w}x{h}: Enter tab, the {room.Name} picked: {rooms3.Count} rooms, 7 CPUs ({fresh} new face(s)), deck \"{_weekendScreen.DebugDeck}\", \"{label}\", cost \"{costText}\"; problems [{string.Join("; ", problems)}]",
                        problems.Count == 0);
                    Report($"3f. {w}x{h}: the pay rows' finish row \"Play all three rounds · {wantBack}\" (shot e3-enter-{room.Id}-{w}x{h}); problems [{string.Join("; ", finishProblems)}]",
                        finishProblems.Count == 0);
                }
                yield return Size(1280, 720);

                // ---- 4. Enter blocked: too little DP; Sunday ---------------------------------------------------------------------
                {
                    int dp0 = profile.Dp;
                    DebugSetDp(profile, room.Entry - 1);
                    _weekendScreen.DebugRefresh();
                    yield return Frames(2);
                    var (_, onDp, _) = _weekendScreen.DebugEnter;
                    var whyDp = _weekendScreen.DebugReason.text;
                    yield return Shot("e3-enter-blocked-dp");
                    DebugSetDp(profile, dp0);
                    WeekendFixture(6, 0);
                    _weekendScreen.DebugPickTab(0);
                    _weekendScreen.DebugRefresh();
                    yield return Frames(2);
                    var (_, onSun, _) = _weekendScreen.DebugEnter;
                    var whySun = _weekendScreen.DebugReason.text;
                    yield return Shot("e3-enter-blocked-sunday");
                    var wantDp = $"Entry is {N(room.Entry)} DP; you have {N(room.Entry - 1)}.";
                    Report($"4. Enter off with its reason: DP short \"{whyDp}\" (on {onDp}); Sunday \"{whySun}\" (on {onSun})",
                        !onDp && whyDp == wantDp && !onSun && whySun == "Saturdays · in 6 days");
                }

                // ---- 5. Late with 1 left: the cost line in T.Warn, Enter still on ---------------------------------------------------
                {
                    WeekendFixture(5, 3);
                    _weekendScreen.DebugRefresh();
                    yield return Frames(2);
                    var (cost, color) = _weekendScreen.DebugCost;
                    var (_, on, _) = _weekendScreen.DebugEnter;
                    yield return Shot2("e3-enter-cost-overflow");
                    Report($"5. Late, 1 left: cost \"{cost}\" in Warn {color == UiTheme.Current.Warn}, Enter on {on}",
                        cost == "Takes 3: today has 1 left, so the day ends when it's over" && color == UiTheme.Current.Warn && on);
                }

                // ---- 6. Enter by a real click: DP down, Rounds, seed order, round 1's tables; the day held from entry ---------------
                WeekendFixture(5, 0);
                _weekendScreen.DebugPickTab(0);
                _weekendScreen.DebugPickRoom(room.Id);
                yield return Frames(2);
                {
                    int dp0 = profile.Dp;
                    var enterAt = _weekendScreen.DebugEnterOnScreen;
                    yield return Click(enterAt);
                    yield return Frames(2);
                    var entry = _campaign.CupEntry;
                    var text = Cup();
                    yield return Shot("e3-just-entered");
                    bool seedOrder = text.Contains("STANDINGS · BEFORE ROUND 1") && text.Contains("ROUND 1 · NOW") && text.Contains("—") && text.Contains("You're in the " + room.Name);
                    Report($"6. a real click on Enter (at {enterAt}): entered {entry != null} ({entry?.Division}), DP {N(dp0)} -> {N(profile.Dp)} (fee {N(room.Entry)}), tab {_weekendScreen.DebugTab}; seed order and round 1 shown {seedOrder}; \"{Cut(text.Replace("\n", " / "), 200)}\"",
                        enterAt != null && entry != null && entry.Division == room.Id && profile.Dp == dp0 - room.Entry && _weekendScreen.DebugTab == 1 && seedOrder);
                    _weekendScreen.DebugPickTab(0);
                    yield return Frames(2);
                    var readOnly = _weekendScreen.DebugReason;
                    bool hidden = !_weekendScreen.DebugEnter.shown;
                    yield return Shot("e3-enter-read-only");
                    Report($"4b. entered: the Enter tab read-only: Enter hidden {hidden}, \"{readOnly.text}\" in TextDim {readOnly.color == UiTheme.Current.TextDim}, \"locked until you're out\" {Cup().Contains("locked until you're out")}",
                        hidden && readOnly.text == "One entry a week" && readOnly.color == UiTheme.Current.TextDim && Cup().Contains("locked until you're out"));
                    yield return OpenCampaign();
                    var tip = Chip()?.DebugTip ?? "";
                    var cupLabel = _campaignScreen.DebugCupLabel;
                    yield return Shot2("e3-entered-strip-held");
                    Report($"6b. the day held from entry, no duel played: chip tooltip has \"is on: the day waits until it's done\" {tip.Contains("is on: the day waits until it's done")}; strip \"{cupLabel}\" underline {_campaignScreen.DebugCupUnderline}; cost line \"{_campaign.CupCostText()}\"",
                        tip.Contains("is on: the day waits until it's done") && cupLabel == "Weekend Cup · 0-0" && _campaignScreen.DebugCupUnderline && StripProblems(true, 1292, 1486).Count == 0);
                }

                // ---- 7. Rounds 1-3 (win, loss, win): reordered standings with ▲▼, the situation, the cut, This week, the badge -------
                {
                    var steps = new List<string>();
                    var finishSteps = new List<string>();
                    bool ok7 = true, ok7f = true;
                    int finish0 = profile.DpEarned.GetValueOrDefault(FinishKind);
                    int[] results = { 0, 1, 0 };
                    // The ranks the ▲▼ compare with (the screen's rule): seed order before round 1, then the round before. A round
                    // whose coined tables leave every rank where it was shows no mark, so marks are wanted exactly when one moved.
                    var prevRanks = Enumerable.Range(0, _campaign.CupEntry?.Seats.Length ?? 0).ToDictionary(s => s, s => s + 1);
                    for (int r = 0; r < 3; r++)
                    {
                        var res = WeekendHookResult(results[r]);
                        var ranksNow = _campaign.CupStandings().ToDictionary(x => x.Seat, x => x.Rank);
                        bool moved = ranksNow.Any(kv => prevRanks.TryGetValue(kv.Key, out var was) && was != kv.Value);
                        prevRanks = ranksNow;
                        yield return OpenCup();
                        _weekendScreen.DebugShowTree(false);
                        yield return Frames(2);
                        var text = Cup();
                        var problems = _weekendScreen.DebugProblems();
                        var rankText = text.Replace("TOP FOUR ▲", "");
                        bool marks = (rankText.Contains("▲") || rankText.Contains("▼")) == moved;
                        var rec = r == 0 ? "1-0" : r == 1 ? "1-1" : "2-1";
                        string want = r == 0 ? "Round 2 of 3 · your table: " : r == 1 ? "Round 3 of 3 · your table: " : "2-1: into Sunday's top four as seed ";
                        bool line = text.Contains(want) && (r != 1 || text.Contains("Win this one and you're in Sunday's top four."));
                        bool head = text.Contains(r < 2 ? $"STANDINGS · AFTER ROUND {r + 1}" : "STANDINGS · FINAL");
                        bool cut = r < 2 || text.Contains("TOP FOUR ▲") && text.Contains("This week: entry ") && text.Contains("2 Tournament Packs at the counter.");
                        // The finish bonus (JAK-156): "so far" at 1-0 and 1-1 (every round played); at 2-1 paid, in the line and This week.
                        int wins = r == 0 ? 1 : r == 1 ? 1 : 2;
                        int bonus = WeekendCup.FinishFor(room, wins);
                        bool finishOk = r < 2
                            ? text.Contains($"Finish bonus at {rec}: +{N(bonus)} DP so far") && !text.Contains("Finish bonus lost")
                            : text.Contains($"Finish bonus +{N(bonus)} DP (all three rounds played).") && text.Contains($"finish bonus +{N(bonus)} DP")
                              && profile.DpEarned.GetValueOrDefault(FinishKind) - finish0 == bonus;
                        yield return Shot2($"e3-after-round-{r + 1}-{rec}");
                        steps.Add($"round {r + 1} ({(results[r] == 0 ? "won" : "lost")}, result {res != null}): a rank moved {moved}, marks as wanted {marks}, line {line}, head {head}, cut {cut}, problems [{string.Join("; ", problems)}]");
                        finishSteps.Add($"{rec}: +{N(bonus)} {(r < 2 ? "so far" : "paid")} {finishOk}");
                        ok7 &= res != null && marks && line && head && cut && problems.Count == 0;
                        ok7f &= bonus > 0 && finishOk;
                    }
                    yield return OpenCampaign();
                    var badge = _campaignScreen.DebugCupBadge;
                    var label = _campaignScreen.DebugCupLabel;
                    yield return Shot("e3-strip-badge-2-packs");
                    Report($"7. three rounds: {string.Join("; ", steps)}; strip \"{label}\" badge \"{badge}\"", ok7 && badge == "2 PACKS" && label == "Weekend Cup · 2-1");
                    Report($"7f. the Saturday finish line (shots e3-after-round-1..3): {string.Join("; ", finishSteps)}; {FinishKind} +{N(profile.DpEarned.GetValueOrDefault(FinishKind) - finish0)}", ok7f);
                }

                // ---- 9. The cut on Saturday: the switch, the tree with seeds and records, the final undecided -----------------------
                {
                    yield return OpenCup();
                    _weekendScreen.DebugShowTree(true);
                    yield return Frames(2);
                    var text = Cup();
                    var problems = _weekendScreen.DebugProblems();
                    bool tree = text.Contains("SEMI-FINAL") && text.Contains("FINAL · BEST OF 3") && text.Contains("Winner of semi-final 1") && text.Contains("Winner of semi-final 2")
                                && text.Contains("Saturday's standings") && System.Text.RegularExpressions.Regex.IsMatch(text, @"#[1-4] · [0-3]-[0-3]");
                    yield return Shot2("e3-cut-saturday-tree");
                    Report($"9. the cut on Saturday: tree {tree}, problems [{string.Join("; ", problems)}]", tree && problems.Count == 0);
                }

                // ---- 10 and 12. Sunday: the semi (Collect secondary beside Duel), the final 1-0 and 1-1, lost 1-2: 2nd ---------------
                {
                    if (cal.Spent < 1) WeekendFixture(5, 1);
                    CampaignState.WeekdayOverride = 6; // (before the turn: its settle reads it)
                    _campaign.CloseUp();
                    yield return OpenCampaign();
                    var semiLabel = _campaignScreen.DebugCupLabel;
                    yield return OpenCup();
                    var duel0 = _weekendScreen.DebugDuelLabel;
                    var collect0 = _weekendScreen.DebugCollect;
                    yield return Shot("e3-sunday-semi-collect-secondary");
                    Report($"12a. Sunday, your semi: strip \"{semiLabel}\", tree {_weekendScreen.DebugTree}, \"{duel0}\"; Collect \"{collect0.label}\" shown {collect0.shown} primary {collect0.primary}",
                        semiLabel == "Weekend Cup · Semi" && _weekendScreen.DebugTree && duel0 == "Duel: Semi-final" && collect0.shown && !collect0.primary && collect0.label == "Collect 2 Tournament Packs");
                    WeekendHookResult(0);
                    var steps = new List<string>();
                    bool ok10 = true;
                    int[] games = { 0, 1 };
                    for (int g = 0; g < 2; g++)
                    {
                        WeekendHookResult(games[g]);
                        yield return OpenCup();
                        var label = _weekendScreen.DebugDuelLabel;
                        var text = _weekendScreen.DebugText;
                        var problems = _weekendScreen.DebugProblems();
                        bool pips = text.Contains("●");
                        bool path = text.Contains("♛ WON");
                        string want = $"Duel: Final, game {g + 2}";
                        yield return Shot2($"e3-sunday-final-{(g == 0 ? "1-0" : "1-1")}");
                        steps.Add($"game {g + 1}: \"{label}\", pips {pips}, ♛ WON {path}, problems [{string.Join("; ", problems)}]");
                        ok10 &= label == want && pips && path && problems.Count == 0;
                    }
                    int dp1 = profile.Dp;
                    WeekendHookResult(1);
                    yield return OpenCup();
                    var final = Cup();
                    var div = _campaign.CupDivision(room.Id)!;
                    bool second = final.Contains($"in the final. You finished 2nd: +{N(div.Pay[1] - div.Pay[2])} DP more, 1 more Tournament Pack at the counter.") && final.Contains("▶ 2nd:");
                    yield return Shot2("e3-sunday-final-lost-2nd");
                    Report($"10. Sunday: {string.Join("; ", steps)}; final lost: 2nd line and ▶ on the ladder {second}, DP {N(dp1)} -> {N(profile.Dp)}",
                        ok10 && second && profile.Dp - dp1 >= div.Pay[1] - div.Pay[2]);
                }

                // ---- 12. Prize packs waiting: Collect primary (Board), a real click, the opening's subtitle and the sell sentence ----
                {
                    _weekendScreen.DebugPickTab(2);
                    yield return Frames(2);
                    var collect = _weekendScreen.DebugCollect;
                    int owed = _campaign.CupOwed;
                    var board = Cup();
                    yield return Shot2("e3-board-collect-primary");
                    var wantLabel = $"Collect {owed} Tournament Pack{(owed == 1 ? "" : "s")}";
                    Report($"12b. the Board: Collect \"{collect.label}\" primary {collect.primary} on {collect.on} (owed {owed}); this week's row \"{Cut(board.Split('\n').FirstOrDefault(l => l.StartsWith("Week ")) ?? "", 120)}\" selected {GameObject.Find("BoardRowNow") != null}",
                        collect.shown && collect.primary && collect.on && collect.label == wantLabel && owed == 3 && board.Contains(" · 2nd · won by ") && GameObject.Find("BoardRowNow") != null);
                    var at = _weekendScreen.DebugCollectOnScreen;
                    yield return Click(at);
                    yield return Frames(3);
                    var sub = _shop.DebugPrizeLine.Split('\n')[0];
                    var sell = GameObject.Find("ShopCanvas")?.GetComponentsInChildren<Text>().Any(t => t.text.Contains("Prize cards sell for nothing: they're for your binder and your decks.")) == true;
                    var buttons = _shop.DebugOpeningButtons();
                    yield return Shot("e3-collect-opening-pack-1");
                    Report($"12c. a real click on Collect (at {at}): owed {owed} -> {_campaign.CupOwed}; the opening \"{sub}\", the sell sentence {sell}, buttons [{string.Join(", ", buttons)}]",
                        at != null && _campaign.CupOwed == 0 && sub == $"Weekend Cup prize · pack 1 of {owed}" && sell && buttons.Contains($"Next pack ({owed - 1} left)") && _shop.DebugOverEditor);
                    for (int i = 1; i < owed; i++) { _shop.DebugAnother(); yield return Frames(2); }
                    var last = _shop.DebugOpeningButtons();
                    yield return Shot("e3-collect-opening-last");
                    _shop.DebugFinishOver();
                    yield return Frames(3);
                    var after = Cup();
                    yield return Shot("e3-collected");
                    Report($"12d. the last pack [{string.Join(", ", last)}]; Done: back on the cup's screen {_weekendScreen.IsOpen}, \"Collected {owed} Tournament Packs.\" {after.Contains($"Collected {owed} Tournament Packs.")}, Collect gone {!_weekendScreen.DebugCollect.shown}",
                        !last.Any(b => b.StartsWith("Next pack")) && last.Contains("Done") && _weekendScreen.IsOpen && after.Contains($"Collected {owed} Tournament Packs.") && !_weekendScreen.DebugCollect.shown);
                }

                // A new week: Close up day by day until the finished entry is gone and the week turned.
                IEnumerator NextSaturday()
                {
                    int week0 = _campaign.CupWeek;
                    // (The day only moves by Close up while an entry may run: WeekendFixture on today's own weekday keeps it.)
                    for (int i = 0; i < 10 && (_campaign.CupWeek == week0 || _campaign.CupEntry != null); i++)
                    {
                        WeekendFixture((cal.Day + cal.State.StartWeekday) % 7, 1);
                        _campaign.CloseUp();
                    }
                    WeekendFixture(5, 0);
                    yield return Frames(1);
                }
                string Deck() => _campaign.CupDecks().FirstOrDefault(d => _campaign.CupDeckProblem(room, d) == null) ?? profile.Deck;

                // ---- 8 and 11. 1-2 with a concession (no pack: "needs all three rounds played"); Sunday out of the cut ----------
                {
                    yield return NextSaturday();
                    var entered = _campaign.EnterCup(room, Deck());
                    int finish0 = profile.DpEarned.GetValueOrDefault(FinishKind);
                    WeekendHookResult(1);
                    WeekendHookResult(1, DuelEnd.Conceded);
                    // Round 2 conceded (JAK-156): the Saturday line says the finish bonus is lost, before round 3 is played.
                    yield return OpenCup();
                    _weekendScreen.DebugShowTree(false);
                    yield return Frames(2);
                    var mid = Cup();
                    var midLine = GameObject.Find("FinishLine")?.GetComponent<Text>();
                    bool lostShown = mid.Contains("Finish bonus lost: a round wasn't played out") && !mid.Contains("so far") && midLine != null && midLine.color == UiTheme.Current.Warn;
                    var midProblems = _weekendScreen.DebugProblems();
                    yield return Shot2("e3-finish-lost-after-concession");
                    var last = WeekendHookResult(0);
                    yield return OpenCup();
                    _weekendScreen.DebugShowTree(false);
                    yield return Frames(2);
                    var text = Cup();
                    yield return Shot("e3-1-2-conceded-no-pack");
                    if (cal.Spent < 1) WeekendFixture(5, 1);
                    Report($"8b. 1-2 with a conceded round (entered {entered != null}): \"1-2: 5th-7th\" and \"needs all three rounds played\" {text.Contains("1-2: 5th-7th.") && text.Contains("The 5th-8th pack needs all three rounds played.")}",
                        entered != null && text.Contains("1-2: 5th-7th.") && text.Contains("The 5th-8th pack needs all three rounds played."));
                    int paidFinish = profile.DpEarned.GetValueOrDefault(FinishKind) - finish0;
                    var summary = last?.Reward.Summary ?? "";
                    Report($"8f. the conceded round loses the finish bonus: after round 2 the lost line in Warn {lostShown} (problems [{string.Join("; ", midProblems)}], shot e3-finish-lost-after-concession); at 1-2 {FinishKind} +{N(paidFinish)}, "
                           + $"the line \"No finish bonus: a round wasn't played out.\" {text.Contains("No finish bonus: a round wasn't played out.")}, This week \"no finish bonus\" {text.Contains("no finish bonus")}; the summary \"{summary}\"",
                        entered != null && room.Finish.Length > 0 && lostShown && midProblems.Count == 0 && paidFinish == 0 && text.Contains("No finish bonus: a round wasn't played out.")
                        && text.Contains("no finish bonus") && summary.Contains("No finish bonus: a round wasn't played out") && last?.Paid?.FinishMissed == true);
                    CampaignState.WeekdayOverride = 6; // (before the turn: its settle reads it)
                    _campaign.CloseUp();
                    yield return OpenCup();
                    var sunday = Cup();
                    yield return Shot("e3-sunday-out-of-cut");
                    Report($"11. Sunday out of the cut: tree {_weekendScreen.DebugTree}, no Duel {_weekendScreen.DebugDuelLabel.Length == 0}, \"The top four, for the board. You finished 5th-7th on Saturday.\" {sunday.Contains("The top four, for the board. You finished 5th-7th on Saturday.")}",
                        _weekendScreen.DebugTree && _weekendScreen.DebugDuelLabel.Length == 0 && sunday.Contains("The top four, for the board. You finished 5th-7th on Saturday."));
                }

                // ---- 8g. A 1-2 played out (win, loss, loss): the finish bonus at 1-2 under weekend.finish; the line and the results --
                {
                    yield return NextSaturday();
                    var entered = _campaign.EnterCup(room, Deck());
                    int finish0 = profile.DpEarned.GetValueOrDefault(FinishKind), pay0 = profile.DpEarned.GetValueOrDefault(PayKind);
                    WeekendHookResult(0);
                    WeekendHookResult(1);
                    int m3 = _campaign.CupCurrentMatch;
                    var e = _campaign.CupEntry;
                    int you = e == null ? 0 : CampaignState.YouSeat(e);
                    var them3 = e?.Rounds.TableOf(m3, you) is SwissTable t3 ? e.Seats[t3.Other(you)] : null;
                    var last = WeekendHookResult(1);
                    int bonus = WeekendCup.FinishFor(room, 1);
                    int paidFinish = profile.DpEarned.GetValueOrDefault(FinishKind) - finish0, paidPlace = profile.DpEarned.GetValueOrDefault(PayKind) - pay0;
                    var summary = last?.Reward.Summary ?? "";
                    var wantPart = $"Finish bonus +{N(bonus)} DP (all three rounds played)";
                    yield return OpenCup();
                    _weekendScreen.DebugShowTree(false);
                    yield return Frames(2);
                    var text = Cup();
                    var problems = _weekendScreen.DebugProblems();
                    yield return Shot2("e3-1-2-played-finish-bonus");
                    Report($"8g. 1-2 played out (entered {entered != null}): {FinishKind} +{N(paidFinish)} (want {N(bonus)}), {PayKind} +{N(paidPlace)} (want {N(room.Pay[3])}); the summary \"{summary}\"; "
                           + $"the line has \"1-2: 5th-7th.\" and \"{wantPart}.\" {text.Contains("1-2: 5th-7th.") && text.Contains(wantPart + ".")}, This week \"finish bonus +{N(bonus)} DP\" {text.Contains($"finish bonus +{N(bonus)} DP")}; problems [{string.Join("; ", problems)}]",
                        entered != null && last != null && bonus > 0 && paidFinish == bonus && paidPlace == room.Pay[3] && summary.Contains(wantPart) && last.Paid?.Finish == bonus
                        && text.Contains("1-2: 5th-7th.") && text.Contains(wantPart + ".") && text.Contains($"finish bonus +{N(bonus)} DP") && problems.Count == 0);
                    // The results screen of that round (as the real result branch shows it): the finish bonus its own earnings row.
                    if (last != null && them3 != null && e != null)
                    {
                        _weekendScreen.Close();
                        ShowCupResults(m3, CupStage(e, m3), CupCharacter(them3.Character), last, 1, "", new List<CampaignState.QueuedStory>());
                        yield return Until(() => _scenes.IsOpen, 3);
                        yield return new WaitForSecondsRealtime(0.4f);
                        var shown = _scenes.LastResults;
                        bool row = shown?.Earnings.Any(x => x.Item1 == "Finish bonus" && x.Item2 == bonus) == true;
                        bool place = room.Pay[3] <= 0 || shown?.Earnings.Any(x => x.Item2 == room.Pay[3]) == true;
                        bool words = shown?.Unlocks.Any(u => u.Contains(wantPart)) == true;
                        // (At 1280x720, then 1920x1080: the results screen lays itself out; Shot2's relayout would close it.)
                        yield return Shot("e3-1-2-played-results");
                        yield return Size(1920, 1080);
                        Canvas.ForceUpdateCanvases();
                        yield return Frames(3);
                        yield return Shot("e3-1-2-played-results-1920x1080");
                        yield return Size(1280, 720);
                        Report($"8h. that round's results (shot e3-1-2-played-results): earnings [{string.Join(", ", shown?.Earnings.Select(x => $"{x.Item1} {x.Item2}") ?? Array.Empty<string>())}]; the finish row {row}, the placement row {place}; the summary's words {words}",
                            row && place && words);
                        _scenes.Close();
                        yield return Frames(3);
                    }
                    else Report($"8h. that round's results: no round 3 to show (result {last != null}, opponent {them3 != null})", false);
                    if (cal.Spent < 1) WeekendFixture(5, 1);
                }

                // ---- 13. Close up on Saturday with the rounds unplayed: the rounds' clause first; the next note's forfeit line -------
                {
                    yield return NextSaturday();
                    var entered = _campaign.EnterCup(room, Deck());
                    WeekendFixture(5, 1);
                    yield return OpenCampaign();
                    int day = cal.Day;
                    var cuAt = _campaignScreen.DebugCloseUpOnScreen;
                    yield return Click(cuAt);
                    var ask = _campaignScreen.DebugCloseUpPrompt;
                    bool noted = _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugDayNote.Contains("Your unplayed rounds count as losses.");
                    int clause = ask.IndexOf("Your unplayed rounds count as losses.", StringComparison.Ordinal);
                    int lastCall = ask.IndexOf("Gus's last call goes with it.", StringComparison.Ordinal);
                    yield return Shot("e3-closeup-saturday-rounds"); // 1280x720 only: a redraw would disarm the note (Sunday's clause is shot at four sizes)
                    yield return Click(_campaignScreen.DebugCloseUpOnScreen);
                    yield return Frames(3);
                    yield return Settle();
                    var note = _campaignScreen.DebugDayNote;
                    yield return Shot("e3-closeup-saturday-forfeit-note");
                    Report($"13. Close up on Saturday, rounds unplayed (entered {entered != null}): asked \"{ask}\" (in the note {noted}); the cup's clause before the last call's {lastCall < 0 || clause < lastCall}; "
                           + $"confirmed: day {day} -> {cal.Day}; the next note \"{Cut(note, 220)}\"",
                        entered != null && cuAt != null && clause >= 0 && noted && (lastCall < 0 || clause < lastCall) && cal.Day == day + 1
                        && note.Contains("Weekend Cup: your unplayed rounds were lost."));
                }

                // ---- 8, 14, 15, 16. A 3-0 sweep; Sunday mid-cut Close up at four sizes; the Board's three weeks; the editor's lock ---
                {
                    yield return NextSaturday();
                    var entered = _campaign.EnterCup(room, Deck());
                    WeekendHookResult(0);
                    WeekendHookResult(0);
                    WeekendHookResult(0);
                    yield return OpenCup();
                    _weekendScreen.DebugShowTree(false);
                    yield return Frames(2);
                    var text = Cup();
                    yield return Shot("e3-3-0-sweep");
                    Report($"8a. 3-0 (entered {entered != null}): \"3-0: into Sunday's top four as seed 1\" and the sweep pack \"one for winning every round\" {text.Contains("3-0: into Sunday's top four as seed 1.") && text.Contains("3 Tournament Packs at the counter, one for winning every round.")}",
                        entered != null && text.Contains("3-0: into Sunday's top four as seed 1.") && text.Contains("3 Tournament Packs at the counter, one for winning every round."));
                    _weekendScreen.DebugPickTab(2);
                    yield return Frames(2);
                    var rows = Cup().Split('\n').Where(l => l.StartsWith("Week ")).ToList();
                    bool newest = rows.Count >= 4 && rows.Select(l => int.Parse(l.Substring(5, l.IndexOf(' ', 5) - 5), CultureInfo.InvariantCulture)).SequenceEqual(rows.Select(l => int.Parse(l.Substring(5, l.IndexOf(' ', 5) - 5), CultureInfo.InvariantCulture)).OrderByDescending(x => x));
                    yield return Shot("e3-board-weeks");
                    Report($"15b. the Board: {rows.Count} rows, newest first {newest}, this week's selected {GameObject.Find("BoardRowNow") != null}: [{Cut(string.Join(" | ", rows), 300)}]",
                        newest && GameObject.Find("BoardRowNow") != null && rows[0].Contains("in the top four"));

                    if (cal.Spent < 1) WeekendFixture(5, 1);
                    CampaignState.WeekdayOverride = 6; // (before the turn: its settle reads it)
                    _campaign.CloseUp();
                    if (cal.Spent < 1) WeekendFixture(6, 1);
                    foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
                    {
                        yield return Size(w, h);
                        yield return OpenCampaign();
                        Chip()?.HideTag();
                        yield return Click(_campaignScreen.DebugCloseUpOnScreen);
                        Canvas.ForceUpdateCanvases();
                        yield return Frames(2);
                        var ask = _campaignScreen.DebugCloseUpPrompt;
                        var problems = StripProblems(true, _campaignScreen.DebugOvertimeShown ? 1058 : 1292, _campaignScreen.DebugOvertimeShown ? 1252 : 1486);
                        var (_, _, _, note) = _campaignScreen.DebugDayStripRects;
                        if (!_campaignScreen.DebugDayNoteShown) problems.Add("the note isn't shown");
                        if (!Inside(note)) problems.Add($"note {note} off the canvas");
                        var noteText = GameObject.Find("DayNote")?.GetComponentsInChildren<Text>().FirstOrDefault(t => t.text.Length > 4);
                        if (noteText != null)
                        {
                            float used = Used(noteText);
                            if (used < UiTheme.Floor - 0.5f) problems.Add($"note at {used:0.0}");
                            // The note's text at the size best fit used, laid out in its box: taller than the box means clipped.
                            var rect = noteText.rectTransform.rect;
                            var settings = noteText.GetGenerationSettings(rect.size);
                            settings.resizeTextForBestFit = false;
                            settings.scaleFactor = 1;
                            settings.fontSize = Mathf.FloorToInt(used + 0.01f);
                            float need = new TextGenerator().GetPreferredHeight(noteText.text, settings);
                            if (need > rect.height + 1) problems.Add($"note needs {need:0} > {rect.height:0} at {settings.fontSize}");
                        }
                        else problems.Add("no note text");
                        if (!ask.Contains("Your unplayed matches count as losses; you keep what you've won.")) problems.Add($"asked \"{ask}\"");
                        yield return Shot($"e3-closeup-sunday-cut-{w}x{h}");
                        Report($"14. {w}x{h}: Close up on Sunday mid-cut: \"{Cut(ask, 200)}\"; problems [{string.Join("; ", problems)}]", problems.Count == 0);
                        yield return Click(_campaignScreen.DebugNoteOnScreen); // disarmed: the day stays
                    }
                    yield return Size(1280, 720);

                    // 16. The editor: the locked deck's notice on open; Save and Delete refused; Save as new works.
                    var deck = _campaign.CupEntry?.Deck ?? "";
                    _campaignScreen.Close();
                    _editor.Open(deck, profile.Collection, _campaign.Rules(-1));
                    yield return Frames(3);
                    var onOpen = _editor.DebugCupLockNotice;
                    var (_, saved) = _editor.DebugSaveUnchanged();
                    var deleted = _editor.DebugDelete();
                    bool renamed = _editor.DebugRename(deck + " renamed"); // the entry is saved by name: a rename would strand it
                    var copy = _editor.DebugSaveAsNew(deck + " cup copy");
                    // (No screenshot here: the editor draws the game's card pictures, and checks never capture them.)
                    var want = $"{deck} is in the Weekend Cup until you're out: it can't be saved over or deleted. Save as new keeps your changes.";
                    Report($"16. the editor on the cup's deck \"{deck}\": notice \"{onOpen}\"; Save \"{Cut(saved, 120)}\"; Delete \"{Cut(deleted, 120)}\"; renamed {renamed} (entry's deck \"{_campaign.CupEntry?.Deck}\", still locked {DeckEditor.CupLocked?.Invoke(deck)}); Save as new \"{copy}\" (saved {_library.Contains(copy)}, locked {DeckEditor.CupLocked?.Invoke(copy)})",
                        deck.Length > 0 && onOpen == want && saved == want && deleted == want && !renamed && _campaign.CupEntry?.Deck == deck && DeckEditor.CupLocked?.Invoke(deck) == true && !_library.Contains(deck + " renamed") && _library.Contains(deck) && copy != deck && _library.Contains(copy) && DeckEditor.CupLocked?.Invoke(copy) == false);
                    _editor.Close();
                }
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                CampaignState.WeekdayOverride = null;
            }
            yield return Size(1280, 720);
        }
    }
}
