using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-daytimecheck &lt;folder&gt;` (absolute; with -mods &lt;a fresh empty folder&gt;, -mute; docs/dev/DAYTIME-SPEC-2026-12-02.md 12.3
    /// rows 1-8): the parts of the day on screen, on scratch saves. Results are recorded by hook as the result branches record
    /// them (the record, AfterDuel with a context, the save). Row 7's old save is a fixture the check writes in its own folder;
    /// row 8 breaks daytime.txt in memory through the load's own steps (campaign data isn't read from -mods). Never takes First
    /// Light. Lines: "daytime check: ok/FAIL".
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator DaytimeCheck(string folder)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            int bad = 0, good = 0;
            void Thrown(string message, string stack, LogType type)
            {
                if (type != LogType.Exception || !stack.Contains("DaytimeCheckRows")) return;
                Debug.Log($"daytime check: FAIL the check stopped on an exception: {message}");
                Application.Quit(1);
            }
            Application.logMessageReceived += Thrown;
            try
            {
                yield return DaytimeCheckRows(folder, ok => { if (ok) good++; else bad++; });
            }
            finally
            {
                Application.logMessageReceived -= Thrown;
                CampaignState.WeekdayOverride = null;
                Screen.SetResolution(width0, height0, mode0);
            }
            Debug.Log($"daytime check: done ({good} ok, {bad} FAIL)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(bad > 0 ? 1 : 0);
        }

        private IEnumerator DaytimeCheckRows(string folder, Action<bool> tally)
        {
            Directory.CreateDirectory(folder);
            int shots = 0;
            void Report(string what, bool ok) { tally(ok); Debug.Log($"daytime check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Capture(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"daytime-{shots++:00}-{name}.png"));
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                yield return Capture(name);
            }
            IEnumerator ReadStory()
            {
                for (float t = Time.realtimeSinceStartup + 60; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
            }
            string Sha(string file) { using var sha = SHA256.Create(); using var f = File.OpenRead(file); return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""); }
            Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
            bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
            string Rgb(Color? c) => c is Color x ? "#" + ColorUtility.ToHtmlStringRGB(x) : "none";
            IEnumerator Size(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.0f);
            }

            yield return new WaitForSecondsRealtime(0.5f);
            // Never a real save: -mods must be a fresh scratch folder, none of the game's own (the -championscheck rule).
            var mods = ChampionsModsFolder();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\")" : null;
            if (refused != null) { Report($"refused: {refused}; the check wrote nothing", false); yield break; }
            CampaignScreen.HoldRoadInvite = true;
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            UiTheme.Current = UiTheme.MainStreet;
            var circuits = _campaign.Circuits;
            var daytime = _campaign.Daytime;
            var midnight = _campaign.Schedule.Events.FirstOrDefault(e => e.Id == "midnight-open");
            Report($"0. daytime.txt loads and checks: {daytime.Slots.Count} slots ({string.Join(", ", daytime.Slots.Select(s => $"{s.Name} {s.From}"))}), {daytime.Looks.Count} looks; "
                   + $"the calendar {(_campaign.Schedule.IsEmpty ? "off" : "on")}; midnight-open costs {midnight?.Cost} (slots {string.Join(",", midnight?.Slots ?? Array.Empty<string>())})",
                !daytime.IsEmpty && daytime.Slots.Count == 4 && daytime.Looks.Count == 4 && !_campaign.Schedule.IsEmpty && midnight?.Cost == 1 && midnight.Slots.Contains("late"));
            if (daytime.IsEmpty || _campaign.Schedule.IsEmpty) yield break;
            string[] slotIds = { "morning", "afternoon", "evening", "late" };

            // ---- A fresh save: every scene seen, no level-ups in the way --------------------------------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 400_000);
            profile.Exp = 50_000_000;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            _campaign.Save();
            var cal = _campaign.Calendar!;
            int beginner = Enumerable.Range(0, circuits.All.Count).First(i => circuits.All[i].Name == (_campaign.Schedule.FirstDayUntil.Length > 0 ? _campaign.Schedule.FirstDayUntil : "Beginner Circuit"));
            int quiet = 0;
            // A single circuit result by hook (the branch's record, AfterDuel with the duel's context, the save); no results screen.
            void HookWin()
            {
                var p = _campaign.Profile!;
                int m = quiet++ % circuits.All[beginner].Matches.Count;
                var reward = circuits.Record(p, beginner, m, 0);
                _campaign.EndLiveDuel();
                var ctx = new CareerDuelContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = 0, Opponent = circuits.All[beginner].Matches[m].Character.Id, Reward = reward, DeckName = p.Deck };
                _campaign.AfterDuel(reward, circuits.All[beginner].Band, null, false, false, ctx, null);
                _campaign.Save();
            }
            void HookTag(int cup, int match, int winner)
            {
                var p = _campaign.Profile!;
                bool unwon = CalendarEvents.TagUnwon(p, circuits, cup, match);
                var reward = circuits.RecordTag(p, cup, match, winner);
                var ctx = new CareerDuelContext { Mode = CareerMode.Tag, End = DuelEnd.Natural, Winner = winner, Opponent = circuits.TagCups[cup].Matches[match].lead.Character.Id, Reward = reward, DeckName = p.Deck, Tag = true };
                _campaign.AfterDuel(reward, "", null, false, true, ctx, null, dayEvent: CalendarEvents.ForTag(circuits, cup, unwon));
                _campaign.Save();
            }
            IEnumerator OpenScreen()
            {
                _scenes.Close();
                if (_shop.IsOpen) _shop.Close();
                _campaign.PendingUnlocks.Clear();
                _campaignScreen.Close();
                _campaignScreen.Open();
                yield return Frames(3);
                yield return ReadStory();
                // Unlock cards a result left waiting (a Scorebook card, say) show first: continue through them.
                for (int i = 0; i < 12 && !_campaignScreen.IsOpen; i++)
                {
                    if (_scenes.IsOpen && _scenes.Buttons.TryGetValue("Continue", out var next)) next();
                    yield return Frames(3);
                    yield return ReadStory();
                }
                yield return Until(() => _campaignScreen.IsOpen, 4);
                yield return Frames(2);
            }
            CalendarChip? Chip() => _campaignScreen.DebugDayChip;
            (Color wash, float shade) LookOf(string id)
            {
                var l = daytime.LookFor(id)!;
                var c = Hex(l.Wash);
                c.a = l.WashAlpha;
                return (c, l.Shade);
            }
            string LookText((Color wash, float shade) l) => $"wash {Rgb(l.wash)} {l.wash.a:0.000}, shade {l.shade:0.000}";
            bool LookIs((Color wash, float shade) now, (Color wash, float shade) want) =>
                Mathf.Abs(now.wash.a - want.wash.a) < 0.005f && Mathf.Abs(now.shade - want.shade) < 0.005f && (want.wash.a <= 0 || Near(now.wash, want.wash));

            // ---- 5. The first day: slots hidden, the map plain, the header without a part, no First Light ------------------------
            CampaignState.WeekdayOverride = null;
            yield return Size(1280, 720);
            yield return OpenScreen();
            yield return Shot("first-day");
            var look5 = _campaignScreen.DebugMapLook;
            // (Row 10, D2: Overtime on the first day, day 0: hidden, refused, nothing paid, no calendarot line.)
            bool ot0Shown = _campaignScreen.DebugOvertimeShown;
            var ot0Why = _campaign.OvertimeBlocked();
            int ot0Dp = profile.Dp, ot0Day = cal.Day;
            bool ot0Bought = _campaign.BuyOvertime();
            bool ot0Line = File.Exists(_campaign.SavePath) && File.ReadAllText(_campaign.SavePath).Contains("\ncalendarot ");
            bool ot0Ok = !ot0Shown && ot0Why == "No overtime on the first day" && !ot0Bought && profile.Dp == ot0Dp && !ot0Line && !cal.OvertimeToday && ot0Day == 0;
            string ot0Text = $"day {ot0Day} (first day {cal.FirstDay}): button shown {ot0Shown}, blocked \"{ot0Why}\", buy {ot0Bought}, DP {ot0Dp:N0} -> {profile.Dp:N0}, calendarot line {ot0Line}";
            bool fl5 = _campaign.FirstLightToss(null, CareerMode.Circuit);
            _campaignScreen.Close();
            _shop.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            var plate5 = _shop.DebugPlate;
            _shop.Close();
            Report($"5. the first day (day {cal.Day}, first day {cal.FirstDay}): slots on {cal.SlotsOn}, chip slot line \"{Chip()?.DebugSlot}\" ({Chip()?.DebugPips} pips), map {LookText(look5)} over {_campaignScreen.DebugSlotLayers} layer(s); "
                   + $"First Light offered {fl5} (FirstLightDay {profile.Calendar.FirstLightDay}); the shop plate \"{plate5}\"",
                cal.FirstDay && !cal.SlotsOn && cal.Slot == null && Chip() != null && Chip()!.DebugSlot == "" && Chip()!.DebugPips == cal.DayTime && look5.wash.a == 0 && look5.shade == 0
                && _campaignScreen.DebugSlotLayers > 0 && !fl5 && profile.Calendar.FirstLightDay == -1 && plate5 == $"GUS'S CARDS · {GameCalendar.DayName(cal.Weekday).ToUpperInvariant()}");

            // ---- To day 1: the Beginner Circuit's matches by hook until the first day ends --------------------------------------
            for (int i = 0; i < 16 && (cal.FirstDay || cal.Day < 1); i++) HookWin();
            if (cal.Spent != 0) { _campaign.CloseUp(); }
            if (cal.FirstDay || cal.Day < 1 || cal.Spent != 0)
            {
                Report($"to day 1: day {cal.Day}, first day {cal.FirstDay}, spent {cal.Spent}", false);
                yield break;
            }

            // ---- 1. Day 1, Morning: the chip, its pips in the Morning's colour, the tooltip; the map's Morning ---------------------
            yield return OpenScreen();
            yield return Until(() => !_campaignScreen.DebugSlotFading && Chip()?.Playing != true, 4);
            yield return new WaitForSecondsRealtime(0.3f);
            bool open1 = _campaignScreen.IsOpen;
            var chip1 = Chip();
            var tip1 = chip1?.DebugTip ?? "";
            var look1 = _campaignScreen.DebugMapLook;
            var pip1 = chip1?.DebugNextPipColour;
            yield return Shot("chip-morning-1280x720");
            var hollis = _campaign.DayCastName("hollis");
            Report($"1. day {cal.Day} Morning: chip \"{chip1?.DebugText}\" / \"{chip1?.DebugSlot}\", {chip1?.DebugLit} of {chip1?.DebugPips} pips lit, next pip {Rgb(pip1)} (want {daytime.LookFor("morning")?.Pip}); "
                   + $"tooltip \"{tip1.Replace("\n", " / ")}\"; map {LookText(look1)}",
                open1 && chip1 != null && chip1.DebugSlot == "Morning" && chip1.DebugPips == cal.DayTime && chip1.DebugLit == cal.DayTime && pip1 is Color pc1 && Near(pc1, Hex(daytime.LookFor("morning")!.Pip))
                && tip1.Contains("Morning · Afternoon · Evening · Late. Each counted duel moves the day on.") && tip1.Contains($"Morning · {cal.DayTime} of {cal.DayTime} time left today")
                && tip1.Contains("In now: ") && tip1.Contains(hollis) && LookIs(look1, LookOf("morning")));
            yield return Capture("map-morning");

            // ---- 2. Afternoon, Evening, Late through results: the crossfade, the intro once, a slotturn line each ------------------
            var steps = new List<string>();
            bool ok2 = true;
            string? missed1 = null, missed2 = null;
            int linesBefore = _campaignScreen.DebugSlotLines.Count;
            for (int s = 1; s < 4; s++)
            {
                var from = _campaignScreen.DebugMapLook;
                int fades = _campaignScreen.DebugSlotFades, lines = _campaignScreen.DebugSlotLines.Count;
                bool introBefore = profile.Seen.Contains(Ygo.Engine.Campaign.Daytime.IntroSeen);
                HookWin();
                var want = LookOf(slotIds[s]);
                _scenes.Close();
                _campaignScreen.Close();
                _campaign.PendingUnlocks.Clear();
                _campaignScreen.Open();
                bool fading = _campaignScreen.DebugSlotFading;
                yield return new WaitForSecondsRealtime(0.22f);
                yield return new WaitForEndOfFrame();
                var mid = _campaignScreen.DebugMapLook;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"daytime-{shots++:00}-fade-mid-{slotIds[s]}.png"));
                yield return Frames(2);
                yield return Until(() => !_campaignScreen.DebugSlotFading, 3);
                yield return Frames(2);
                var end = _campaignScreen.DebugMapLook;
                // Mid-way: strictly between the two ends on the layer that moves most.
                float span = Mathf.Abs(want.wash.a - from.wash.a) >= Mathf.Abs(want.shade - from.shade) ? want.wash.a - from.wash.a : want.shade - from.shade;
                float got = Mathf.Abs(want.wash.a - from.wash.a) >= Mathf.Abs(want.shade - from.shade) ? mid.wash.a - from.wash.a : mid.shade - from.shade;
                float k = Mathf.Abs(span) > 0.001f ? got / span : -1;
                var newLines = _campaignScreen.DebugSlotLines.Skip(lines).ToList();
                bool introNow = !introBefore && profile.Seen.Contains(Ygo.Engine.Campaign.Daytime.IntroSeen);
                // Shown again in the same slot: no fade, no line.
                _campaignScreen.Close();
                _campaignScreen.Open();
                yield return Frames(2);
                bool quietAgain = !_campaignScreen.DebugSlotFading && _campaignScreen.DebugSlotLines.Count == lines + newLines.Count;
                yield return Frames(2);
                if (s == 1) { missed1 = _campaign.FirstLightMissedLine(); missed2 = _campaign.FirstLightMissedLine(); }
                yield return Shot($"map-{slotIds[s]}");
                bool lineOk = newLines.Count == 1 && (s == 1 ? introNow && newLines[0].Contains("Afternoon already. Each pip's a part of the day, and some folks keep hours.")
                                                             : !introNow && !newLines[0].Contains("Each pip's a part of the day"));
                bool stepOk = cal.Slot?.Id == slotIds[s] && Chip()?.DebugSlot == daytime.Slots[s].Name && fading && _campaignScreen.DebugSlotFades == fades + 1
                              && k > 0.02f && k < 0.98f && LookIs(end, want) && lineOk && quietAgain
                              && Chip()?.DebugNextPipColour is Color np && Near(np, Hex(daytime.LookFor(slotIds[s])!.Pip));
                ok2 &= stepOk;
                steps.Add($"{daytime.Slots[s].Name}: fade {fading} (mid at {k:0.00}: {LookText(mid)}), end {LookText(end)}, line [{string.Join(" | ", newLines)}], again quiet {quietAgain}, pip {Rgb(Chip()?.DebugNextPipColour)}{(stepOk ? "" : " <- wrong")}");
            }
            Report($"2. three results by hook: {string.Join("; ", steps)}; the intro seen {profile.Seen.Contains(Ygo.Engine.Campaign.Daytime.IntroSeen)} ({_campaignScreen.DebugSlotLines.Count - linesBefore} line(s) in all); "
                   + $"First Light missed line \"{missed1}\" then {(missed2 == null ? "none" : $"\"{missed2}\"")}",
                ok2 && _campaignScreen.DebugSlotLines.Count - linesBefore == 3 && missed1 == "First Light is a morning thing. Tomorrow." && missed2 == null);

            // ---- 3. Late: the shop's header; an at: late line plays only in Late ---------------------------------------------
            _campaignScreen.Close();
            _shop.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            var plate3 = _shop.DebugPlate;
            bool fits3 = _shop.DebugPlateFits;
            yield return Shot("shop-late");
            _shop.Close();
            // The late slotturn lines, read from the file; then the real voice asked at Late and at Evening for a fresh profile.
            var hoursText = File.ReadAllText(Path.Combine(_campaign.DataFolder, CampaignState.ShopHoursFile)).Replace("\r", "");
            var lateLines = new List<string>();
            foreach (var block in hoursText.Split(new[] { "pool: slotturn\n" }, StringSplitOptions.None).Skip(1))
            {
                var rows = block.Split('\n').TakeWhile(l => l.Trim().Length > 0).ToList();
                if (rows.Any(l => l.Trim() == "at: late")) lateLines.AddRange(rows.Where(l => l.StartsWith("old-gus:")).Select(l => l.Substring("old-gus:".Length).Trim()));
            }
            string? Probe() => _campaign.Voice.Pick(ShopVoice.SlotTurnHook, new Profile(), circuits, new Dictionary<string, string>())?.Text;
            var atLate = Probe();
            int spent3 = cal.State.Spent;
            cal.State.Spent = 2;
            var atEvening = Probe();
            cal.State.Spent = spent3;
            var dayName = GameCalendar.DayName(cal.Weekday).ToUpperInvariant();
            Report($"3. Late (spent {cal.Spent}): the shop plate \"{plate3}\" (fits {fits3}); a slotturn line at Late \"{atLate}\", at Evening \"{atEvening}\" ({lateLines.Count} at: late lines in the file)",
                plate3 == $"GUS'S CARDS · {dayName} · LATE" && fits3 && atLate != null && lateLines.Contains(atLate) && atEvening != null && !lateLines.Contains(atEvening));

            // ---- 4. Friday: Tag Night started in the Evening holds past 4: "Late · running long" ---------------------------------
            int tagNight = circuits.TagCups.ToList().FindIndex(t => CalendarEvents.TagCup(t) == "tagcup:Card Shop Tag Night");
            if (tagNight < 0) Report("4. Card Shop Tag Night is in circuits.txt", false);
            else
            {
                var night = circuits.TagCups[tagNight];
                for (int ci = 0; ci <= night.After && ci < circuits.All.Count; ci++)
                    for (int mi = 0; mi < circuits.All[ci].Matches.Count; mi++)
                    {
                        profile.MatchWins[Profile.MatchKey(ci, mi)] = Math.Max(1, profile.MatchWins.TryGetValue(Profile.MatchKey(ci, mi), out var w) ? w : 0);
                        profile.Wins[circuits.All[ci].Matches[mi].Character.Id] = Math.Max(1, profile.WinsAgainst(circuits.All[ci].Matches[mi].Character.Id));
                    }
                _campaign.CloseUp();
                CampaignState.WeekdayOverride = 4;
                HookWin();
                HookWin();
                string startSlot = cal.Slot?.Id ?? "";
                HookTag(tagNight, 0, 1);
                HookTag(tagNight, 0, 0);
                var label4 = cal.SlotLabel;
                yield return OpenScreen();
                yield return Until(() => !_campaignScreen.DebugSlotFading && Chip()?.Playing != true, 4);
                bool open4 = _campaignScreen.IsOpen;
                bool closed4 = Chip()?.DebugFlipSeen == true && Chip()!.DebugClosedClean;
                var chipSlot4 = Chip()?.DebugSlot;
                bool on4 = Chip()?.DebugOn == true;
                yield return Shot("running-long-friday");
                Report($"4. Friday ({cal.Weekday == 4}): Tag Night started at {startSlot}, two duels: spent {cal.Spent} of {cal.DayTime}, holding {cal.Holding}; label \"{label4}\", chip \"{chipSlot4}\" (ON {on4}, screen open {open4}); the turn's CLOSED full height, no slot line under it {closed4}",
                    open4 && closed4 && startSlot == "evening" && cal.Spent >= cal.DayTime && cal.Holding && label4 == "Late · running long" && chipSlot4 == "Late · running long" && on4);
                int day4 = cal.Day;
                HookTag(tagNight, 1, 0);
                HookTag(tagNight, 2, 0);
                Debug.Log($"daytime check: (4. Tag Night cleared: day {day4} -> {cal.Day}, spent {cal.Spent})");
                CampaignState.WeekdayOverride = null;
            }

            // ---- 2b. A redraw that isn't an Open (a map click) after the slot moved: the map takes the new look at once, and the
            // next Open doesn't fade to it late ----------------------------------------------------------------------------------
            {
                _campaignScreen.DebugPlainMapPictures = true; // (the wash path: what a band without slot pictures shows)
                yield return OpenScreen();
                yield return Until(() => !_campaignScreen.DebugSlotFading && Chip()?.Playing != true, 4);
                var from = cal.Slot?.Id ?? "";
                HookWin(); // (the slot moves on while the screen stays open)
                yield return Frames(2);
                var to = cal.Slot?.Id ?? "";
                _campaignScreen.DebugRefresh();
                yield return Frames(2);
                var redrawn = _campaignScreen.DebugLayerLook;
                var want = to.Length > 0 ? LookOf(to) : (new Color(1, 1, 1, 0), 0f);
                int fades = _campaignScreen.DebugSlotFades;
                yield return OpenScreen();
                bool lateFade = _campaignScreen.DebugSlotFading || _campaignScreen.DebugSlotFades != fades;
                var reopened = _campaignScreen.DebugLayerLook;
                Report($"2b. {from} -> {to} with the screen open, then a redraw (no Open): layers {(redrawn is { } r ? LookText(r) : "none")} (want {LookText(want)}); the next Open faded late {lateFade}, layers {(reopened is { } o ? LookText(o) : "none")}",
                    from != to && to.Length > 0 && redrawn is { } rl && LookIs(rl, want) && !lateFade && reopened is { } ol && LookIs(ol, want));
                // ---- 2c. A band's own picture for the part of the day (JAK-70): shown as painted, no wash or shade over it ----
                _campaignScreen.DebugPlainMapPictures = false;
                _campaignScreen.DebugRefresh();
                yield return Frames(2);
                var own = _campaignScreen.DebugSlotPictures.ToList();
                var ownLayers = _campaignScreen.DebugLayerLook;
                string firstBand = _campaign.Circuits.All[0].Band.ToLowerInvariant();
                Report($"2c. at {to} the map draws each band's own picture for the part of the day ({string.Join(", ", own)}), with no wash over it (layers {(ownLayers is { } l2 ? LookText(l2) : "none")})",
                    to.Length > 0 && own.Contains(firstBand + "-" + to) && own.All(x => x.EndsWith("-" + to, StringComparison.Ordinal)) && ownLayers == null);
            }

            // ---- 6. Layout at four sizes: the chip with its slot line and 5 pips, the long wallet; nothing under the floor --------
            if (cal.Spent < 2) { HookWin(); HookWin(); }
            foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
            {
                yield return Size(w, h);
                yield return OpenScreen();
                yield return Until(() => !_campaignScreen.DebugSlotFading && Chip()?.Playing != true, 4);
                var problems = new List<string>();
                var chip = Chip();
                if (!_campaignScreen.IsOpen) problems.Add("the campaign screen isn't open");
                if (chip == null) { Report($"6. {w}x{h}: the chip shows", false); continue; }
                chip.HideTag();
                chip.DebugRedraw(5, "Late · running long", true); // (5 pips: Overtime's day, Stage D2; drawn by the chip as it will be)
                var wallet = _campaignScreen.DebugLongWallet();
                Canvas.ForceUpdateCanvases();
                yield return Frames(2);
                var (status, chipBox, closeUp, _) = _campaignScreen.DebugDayStripRects;
                bool Inside(Rect r) => r.xMin >= 0 && r.yMin >= 0 && r.xMax <= 1920 && r.yMax <= 1080;
                if (!Inside(chipBox)) problems.Add($"chip {chipBox}");
                if (status.Overlaps(chipBox) || closeUp.width > 0 && chipBox.Overlaps(closeUp)) problems.Add("chip overlaps the status line or Close up");
                var boxes = chip.DebugBoxes();
                var inner = new Rect(0, 0, CalendarChip.Width, CalendarChip.Height);
                foreach (var (what, r) in boxes)
                {
                    if (r.xMin < inner.xMin - 0.5f || r.xMax > inner.xMax + 0.5f || r.yMin < -0.5f || r.yMax > inner.yMax + 0.5f) problems.Add($"{what} {r} leaves the chip");
                    foreach (var (other, o) in boxes)
                        if (string.CompareOrdinal(what, other) < 0 && !(what.StartsWith("pip") && other.StartsWith("pip")) && !(what == "name" && other == "slot") && !(what == "on" && other.StartsWith("pip")) && r.Overlaps(o))
                            problems.Add($"{what} overlaps {other}");
                }
                if (boxes.Count(b => b.what.StartsWith("pip")) != 5) problems.Add($"{boxes.Count(b => b.what.StartsWith("pip"))} pips");
                if (chip.DebugSlot.Length == 0) problems.Add("no slot line");
                foreach (var t in chip.GetComponentsInChildren<Text>(false).Where(t => t.text.Length > 0))
                {
                    if (t.fontSize < UiTheme.Floor) problems.Add($"\"{t.text}\" at {t.fontSize}");
                    if (t.preferredWidth > t.rectTransform.rect.width + 1) problems.Add($"\"{t.text}\" runs {t.preferredWidth:0} > {t.rectTransform.rect.width:0}");
                }
                if (wallet.widest > wallet.room) problems.Add($"wallet {wallet.widest:0} > {wallet.room:0}");
                yield return Shot($"layout-{w}x{h}");
                Report($"6. {w}x{h}: chip {chipBox}, slot \"{chip.DebugSlot}\" ({chip.SlotText.fontSize}), name \"{chip.NameText.text}\" ({chip.NameText.fontSize}), {chip.DebugPips} pips; long wallet {wallet.widest:0} in {wallet.room:0}; problems [{string.Join("; ", problems)}]",
                    problems.Count == 0);
                _campaignScreen.Close();
            }
            yield return Size(1280, 720);

            // ---- 7. An old save (a fixture without the new lines): opens in its slot, nothing owed, the file unchanged ------------
            {
                var scratch = Path.Combine(folder, "fixture");
                Directory.CreateDirectory(scratch);
                var fixture = Path.Combine(scratch, "old-profile.txt");
                if (cal.Spent != 2) { _campaign.CloseUp(); HookWin(); HookWin(); }
                profile.Calendar.FirstLightDay = -1;
                profile.Seen.Remove(Ygo.Engine.Campaign.Daytime.IntroSeen);
                _campaign.Save();
                // An older build's file: no First Light line, no intro key.
                var oldText = string.Join("\n", File.ReadAllText(_campaign.SavePath).Replace("\r", "").Split('\n')
                    .Where(l => !l.StartsWith("calendarfl ", StringComparison.Ordinal) && l != "seen " + Ygo.Engine.Campaign.Daytime.IntroSeen));
                File.WriteAllText(fixture, oldText);
                var sha0 = Sha(fixture);
                var original = Profile.Load(fixture);
                _campaignScreen.Close();
                _campaignScreen.DebugForgetSlot(); // (as at a launch)
                bool loaded = _campaign.DebugLoadSave(fixture);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                yield return OpenScreen();
                bool fade7Start = _campaignScreen.DebugSlotFading;
                yield return Until(() => Chip()?.Playing != true, 4); // (a day that turned since: its animation first)
                yield return new WaitForSecondsRealtime(0.3f);
                bool open7 = _campaignScreen.IsOpen;
                var chip7 = Chip()?.DebugSlot;
                bool fade7 = _campaignScreen.DebugSlotFading;
                var look7 = _campaignScreen.DebugMapLook;
                yield return Shot("old-save");
                var sha1 = Sha(fixture);
                Report($"7. an old-save fixture (spent {original?.Calendar.Spent}, day {original?.Calendar.Day}) loaded ({loaded}): slot {cal.Slot?.Name}, chip \"{chip7}\", map {LookText(look7)} (fading {fade7}, at open {fade7Start}); "
                       + $"DP {original?.Dp:N0} -> {profile.Dp:N0}, day {cal.Day}, spent {cal.Spent}, FirstLightDay {profile.Calendar.FirstLightDay}; the fixture {(sha0 == sha1 ? "unchanged" : "CHANGED")}",
                    open7 && loaded && original != null && cal.Slot?.Id == "evening" && chip7 == "Evening" && !fade7 && !fade7Start && LookIs(look7, LookOf("evening")) && profile.Dp == original.Dp
                    && cal.Day == original.Calendar.Day && cal.Spent == original.Calendar.Spent && profile.Calendar.FirstLightDay == -1 && sha0 == sha1);
            }

            // ---- 8. daytime.txt broken: the calendar still runs and its chip shows; no slot line, no gate, no slot lines -----------
            {
                var broken = Path.Combine(folder, "fixture", "daytime-broken.txt");
                File.WriteAllText(broken, File.ReadAllText(Path.Combine(_campaign.DataFolder, DaytimeSchedule.FileName)).Replace("slot: morning | Morning | 0 |", "slot: morning | Morning | 5 |"));
                bool on = _campaign.DebugDaytime(File.ReadAllText(broken));
                cal = _campaign.Calendar!;
                yield return OpenScreen();
                yield return Until(() => !_campaignScreen.DebugSlotFading, 3);
                bool open8 = _campaignScreen.IsOpen;
                var chip8 = Chip();
                var look8 = _campaignScreen.DebugMapLook;
                var cost8 = _campaign.Schedule.Events.FirstOrDefault(e => e.Id == "midnight-open")?.Cost;
                var line8 = Probe();
                yield return Shot("daytime-broken");
                _campaignScreen.Close();
                _shop.Open();
                yield return new WaitForSecondsRealtime(0.4f);
                var plate8 = _shop.DebugPlate;
                _shop.Close();
                Report($"8. daytime.txt broken (the Morning from 5): parts on {on}, the calendar on {!_campaign.Schedule.IsEmpty} (day {cal.Day}, spent {cal.Spent}); chip shown {chip8 != null} \"{chip8?.DebugText}\" slot line \"{chip8?.DebugSlot}\", {chip8?.DebugPips} pips; "
                       + $"map {LookText(look8)}; midnight-open costs {cost8}; a slotturn line {(line8 == null ? "none" : $"\"{line8}\"")}; plate \"{plate8}\"",
                    open8 && !on && !_campaign.Schedule.IsEmpty && _campaign.Calendar != null && chip8 != null && chip8.DebugSlot == "" && chip8.DebugPips == cal.DayTime
                    && look8.wash.a == 0 && look8.shade == 0 && cost8 == 3 && line8 == null && plate8 == $"GUS'S CARDS · {GameCalendar.DayName(cal.Weekday).ToUpperInvariant()}");
                bool back = _campaign.DebugDaytime(null);
                Debug.Log($"daytime check: (8. the shipped daytime.txt back: {back})");
            }

            // ==== Stage D2: Overtime and Last call's day (rows 9-14) =============================================================
            yield return DaytimeCheckRowsD2(folder, Report, Shot, OpenScreen, HookWin, HookTag, Size, ot0Ok, ot0Text);
            _campaignScreen.Close();
        }

        /// <summary>`-daytimecheck` rows 9-14 (DAYTIME-SPEC 12.3, Stage D2): Overtime on the strip, its once-a-day buy, Close up's clauses, the reload, an event's Late, the layout.</summary>
        private IEnumerator DaytimeCheckRowsD2(string folder, Action<string, bool> Report, Func<string, IEnumerator> Shot, Func<IEnumerator> OpenScreen, Action HookWin,
            Action<int, int, int> HookTag, Func<int, int, IEnumerator> Size, bool ot0Ok, string ot0Text)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Settle()
            {
                for (float t = Time.realtimeSinceStartup + 4; (_campaignScreen.DebugSlotFading || _campaignScreen.DebugDayChip?.Playing == true) && Time.realtimeSinceStartup < t;) yield return null;
                yield return Frames(2);
            }
            CalendarChip? Chip() => _campaignScreen.DebugDayChip;
            string N(int dp) => dp.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            int SaveLines(string prefix) => File.ReadAllText(_campaign.SavePath).Replace("\r", "").Split('\n').Count(l => l.StartsWith(prefix, StringComparison.Ordinal));
            string SaveLine(string prefix) => File.ReadAllText(_campaign.SavePath).Replace("\r", "").Split('\n').FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal)) ?? "";
            var circuits = _campaign.Circuits;
            var daytime = _campaign.Daytime;
            var profile = _campaign.Profile!;
            var cal = _campaign.Calendar!;
            CampaignState.WeekdayOverride = 2; // a Wednesday: no weekday event in the way
            yield return Size(1280, 720);
            // Real input for the two-click confirms: a check-only Input System mouse; each click is a press on one frame and its
            // release two frames later (the press reaches CalendarChip.AnyInput, the release the UI module's click).
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("DaytimeCheckMouse");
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
            try
            {
                // A fresh day, then the Morning: Overtime is a Late thing.
                if (cal.Spent == 0) HookWin();
                _campaign.CloseUp();
                int dayM = cal.Day;
                yield return OpenScreen();
                yield return Settle();
                bool morningHidden = !_campaignScreen.DebugOvertimeShown && cal.Slot?.Id == "morning" && _campaign.OvertimeBlocked() == "Overtime is a Late thing";
                string morningText = $"day {dayM} {cal.Slot?.Name}: shown {_campaignScreen.DebugOvertimeShown}, blocked \"{_campaign.OvertimeBlocked()}\"";
                var lastLine0 = SaveLine("calendarlast ");

                // ---- 9. Late, nothing holding: the button with its price; two clicks buy: 5 pips, "Late · overtime", DP down -----------
                HookWin(); HookWin(); HookWin();
                yield return OpenScreen();
                yield return Settle();
                var band = Ygo.Engine.Campaign.Daytime.ReachedBand(profile, circuits);
                int want9 = daytime.OvertimePrices.TryGetValue(band, out var p9) ? p9 : -1;
                int price9 = _campaign.OvertimePrice();
                bool shown9 = _campaignScreen.DebugOvertimeShown;
                var label9 = _campaignScreen.DebugOvertimeLabel;
                var tip9 = Chip()?.DebugTip ?? "";
                var offer9 = _campaign.LastCallShown();
                var (status9, chip9, close9, _) = _campaignScreen.DebugDayStripRects;
                var ot9 = _campaignScreen.DebugOvertimeRect;
                yield return Shot("overtime-button");
                int dp9 = profile.Dp, spentKind9 = profile.DpSpent.GetValueOrDefault(Ledger.Overtime);
                // 9a. A real click asks; a press elsewhere (the note's empty left) disarms; the next click asks again.
                var otAt = _campaignScreen.DebugOvertimeOnScreen;
                yield return Click(otAt);
                var ask9 = _campaignScreen.DebugOvertimePrompt;
                bool asked9 = _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugDayNote.StartsWith(ask9) && _campaignScreen.DebugOvertimeLabel == "Sure?" && !cal.OvertimeToday;
                yield return Click(_campaignScreen.DebugNoteOnScreen);
                bool disarmed9 = !_campaignScreen.DebugDayNoteShown && _campaignScreen.DebugOvertimeLabel.StartsWith("Overtime · ") && !cal.OvertimeToday && profile.Dp == dp9;
                yield return Click(_campaignScreen.DebugOvertimeOnScreen);
                bool askedAgain9 = _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugOvertimeLabel == "Sure?" && !cal.OvertimeToday && profile.Dp == dp9;
                Report($"9a. real clicks on Overtime (a virtual Input System mouse at {otAt}): the first asks {asked9} (\"{ask9}\"); a press on the note's left disarms {disarmed9} (label \"{_campaignScreen.DebugOvertimeLabel}\"); "
                       + $"clicked again it asks again {askedAgain9}",
                    otAt != null && asked9 && disarmed9 && askedAgain9);
                yield return Shot("overtime-confirm");
                // 9b. A real click on "Sure?" buys.
                yield return Click(_campaignScreen.DebugOvertimeOnScreen);
                yield return Frames(2);
                Report($"9b. a real click on \"Sure?\": overtime today {cal.OvertimeToday}, DP {N(dp9)} -> {N(profile.Dp)}, label now \"{_campaignScreen.DebugOvertimeLabel}\" (shown {_campaignScreen.DebugOvertimeShown}), asked \"{_campaignScreen.DebugOvertimePrompt}\"",
                    cal.OvertimeToday && profile.Dp < dp9 && !_campaignScreen.DebugOvertimeShown);
                int paid9 = dp9 - profile.Dp, kind9 = profile.DpSpent.GetValueOrDefault(Ledger.Overtime) - spentKind9;
                var chipA = Chip();
                yield return Shot("overtime-bought");
                Report($"9. Late (day {cal.Day}, spent {cal.Spent}), nothing holding: button shown {shown9} \"{label9}\" (band {band}: want {N(want9)}), chip at x {chip9.x:0} (Overtime {ot9}, Close up {close9.x:0}); tooltip has the last call {tip9.Contains("Late: Gus's last call is on")} (offer {offer9?.Kind ?? "none"}); "
                       + $"asked \"{ask9}\" ({asked9}); bought: DP {N(dp9)} -> {N(profile.Dp)} (-{N(paid9)}), {Ledger.Overtime} +{N(kind9)}; chip {chipA?.DebugPips} pips, \"{chipA?.DebugSlot}\", {chipA?.DebugLit} lit; day-time {cal.DayTime}; button now shown {_campaignScreen.DebugOvertimeShown}; "
                       + $"note \"{_campaignScreen.DebugDayNote}\"; calendarot lines {SaveLines("calendarot ")}",
                    shown9 && want9 > 0 && price9 == want9 && label9 == $"Overtime · {N(want9)} DP" && Mathf.Approximately(chip9.x, 1486 - 234) && ot9.width == 220 && ot9.xMin >= chip9.xMax + 13 && ot9.xMax <= close9.xMin - 13
                    && !status9.Overlaps(chip9) && offer9 != null && !offer9.Bought && tip9.Contains("Late: Gus's last call is on")
                    && ask9 == $"One more time today for {N(want9)} DP? It buys time, not prizes." && asked9
                    && paid9 == want9 && kind9 == want9 && cal.OvertimeToday && cal.DayTime == 5 && chipA != null && chipA.DebugPips == 5 && chipA.DebugSlot == "Late · overtime" && chipA.DebugLit == 2
                    && !_campaignScreen.DebugOvertimeShown && Mathf.Approximately(_campaignScreen.DebugDayStripRects.chip.x, 1486) && SaveLines("calendarot ") == 1 && SaveLine("calendarot ") == $"calendarot {cal.Day}"
                    && (_campaign.OvertimeLine() == null || _campaignScreen.DebugDayNoteShown));

                // ---- 12. Reload after buying: one calendarot line, no second buy; the Last call as chosen ------------------------------
                {
                    var copy = Path.Combine(folder, "fixture", "after-overtime.txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                    File.Copy(_campaign.SavePath, copy, true);
                    int dayBefore = cal.Day, spentBefore = cal.Spent;
                    _campaignScreen.Close();
                    bool loaded = _campaign.DebugLoadSave(copy);
                    profile = _campaign.Profile!;
                    cal = _campaign.Calendar!;
                    int dp12 = profile.Dp;
                    bool again = _campaign.BuyOvertime();
                    var why12 = _campaign.OvertimeBlocked();
                    yield return OpenScreen();
                    yield return Settle();
                    bool shown12 = _campaignScreen.DebugOvertimeShown;
                    var lastLine12 = SaveLine("calendarlast ");
                    Report($"12. reloaded ({loaded}): day {cal.Day} spent {cal.Spent} (was {dayBefore}/{spentBefore}), overtime today {cal.OvertimeToday}, day-time {cal.DayTime}; calendarot lines {SaveLines("calendarot ")}; "
                           + $"a second buy {again} (\"{why12}\"), DP {N(dp12)} -> {N(profile.Dp)}; button shown {shown12}; Last call \"{lastLine12}\" (at the day's start \"{lastLine0}\")",
                        loaded && cal.Day == dayBefore && cal.Spent == spentBefore && cal.OvertimeToday && cal.DayTime == 5 && SaveLines("calendarot ") == 1 && !again
                        && why12 == "Overtime's bought for today" && profile.Dp == dp12 && !shown12 && lastLine0.Length > 0 && lastLine12 == lastLine0 && SaveLines("calendarlast ") == 1);
                }

                // ---- 11. Close up after Overtime with an unbought Last call: Stage 2's clause first, then both; nothing refunded ----------
                {
                    var daily = _campaign.Career.All.Where(x => x.Scope == AccScope.Day && !x.Hidden).OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                    var career = profile.Career;
                    career.ChallengeDay = cal.Day;
                    career.DayAccs.Clear();
                    career.WeekAccs.Clear();
                    if (daily != null) { cal.State.DailyId = daily.Id; cal.State.DailyDay = cal.Day; career.DayAccs[daily.Id] = false; }
                    profile.Seen.Add(GameCalendar.CloseUpSeenKey);
                    _campaign.Save();
                    var want11 = $"Close up for the day? {daily?.Name} is met but needs one more duel today to pay. Gus's last call goes with it. Your overtime goes with it.";
                    yield return OpenScreen();
                    yield return Settle();
                    int day11 = cal.Day, dp11 = profile.Dp, ot11 = profile.DpSpent.GetValueOrDefault(Ledger.Overtime);
                    // Real clicks: asks; a press elsewhere disarms; asks again; "Sure?" closes.
                    var cuAt = _campaignScreen.DebugCloseUpOnScreen;
                    string CuLabel() => _campaignScreen.DebugCloseUpOnScreen != null ? (GameObject.Find("CloseUpButton")?.GetComponentInChildren<Text>()?.text ?? "") : "";
                    yield return Click(cuAt);
                    var ask11 = _campaignScreen.DebugCloseUpPrompt;
                    bool asked11 = _campaignScreen.DebugDayNoteShown && CuLabel() == "Sure?" && cal.Day == day11;
                    yield return Click(_campaignScreen.DebugNoteOnScreen);
                    bool disarmed11 = !_campaignScreen.DebugDayNoteShown && CuLabel() == "Close up" && cal.Day == day11;
                    yield return Click(_campaignScreen.DebugCloseUpOnScreen);
                    bool noted11 = _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugDayNote.Contains("Gus's last call goes with it. Your overtime goes with it.") && CuLabel() == "Sure?" && cal.Day == day11;
                    yield return Shot("closeup-after-overtime");
                    yield return Click(_campaignScreen.DebugCloseUpOnScreen);
                    yield return Frames(2);
                    Report($"11a. real clicks on Close up (at {cuAt}): asks {asked11}; a press on the note's left disarms {disarmed11}; asks again {noted11}; a real click on \"Sure?\" turns the day {day11} -> {cal.Day}",
                        cuAt != null && asked11 && disarmed11 && noted11 && cal.Day == day11 + 1);
                    Report($"11. Close up after Overtime, Last call unbought, {daily?.Name} held: asked \"{ask11}\" (in the note {noted11}); confirmed: day {day11} -> {cal.Day}, DP {N(dp11)} -> {N(profile.Dp)}, {Ledger.Overtime} {N(ot11)} -> {N(profile.DpSpent.GetValueOrDefault(Ledger.Overtime))}; "
                           + $"overtime today {cal.OvertimeToday}, day-time {cal.DayTime}, calendarot lines {SaveLines("calendarot ")}",
                        daily != null && ask11 == want11 && noted11 && cal.Day == day11 + 1 && profile.Dp == dp11 && profile.DpSpent.GetValueOrDefault(Ledger.Overtime) == ot11
                        && !cal.OvertimeToday && cal.DayTime == 4 && SaveLines("calendarot ") == 0);
                }

                // ---- 10 and 13. Friday: Tag Night from the Evening holds the Late (hidden, the tooltip says why), then ends at Spent 4 ----
                int night = circuits.TagCups.ToList().FindIndex(t => CalendarEvents.TagCup(t) == "tagcup:Card Shop Tag Night");
                if (night < 0) { Report("10. Card Shop Tag Night is in circuits.txt", false); yield break; }
                {
                    CampaignState.WeekdayOverride = 4;
                    for (int m = 0; m < circuits.TagCups[night].Matches.Count; m++) profile.MatchWins.Remove(Circuits.TagKey(night, m));
                    _campaign.Save();
                    HookWin(); HookWin();
                    string start = cal.Slot?.Id ?? "";
                    HookTag(night, 0, 1);
                    HookTag(night, 0, 0);
                    yield return OpenScreen();
                    yield return Settle();
                    bool hold = cal.Holding && cal.Slot?.Id == "late";
                    var why10 = _campaign.OvertimeBlocked();
                    var tip10 = Chip()?.DebugTip ?? "";
                    bool shown10 = _campaignScreen.DebugOvertimeShown;
                    int dp10 = profile.Dp;
                    bool bought10 = _campaign.BuyOvertime();
                    yield return Shot("overtime-hidden-tag-night");
                    var waits = $"Overtime waits until {cal.HoldingName} lets go";
                    Report($"10. Overtime refused: {ot0Text}; {morningText}; Tag Night from the {start}: spent {cal.Spent} of {cal.DayTime}, {cal.Slot?.Name}, holding {cal.Holding}: shown {shown10}, blocked \"{why10}\", buy {bought10} (DP {N(dp10)} -> {N(profile.Dp)}); "
                           + $"tooltip has \"{waits}\" {tip10.Contains(waits)}",
                        ot0Ok && morningHidden && start == "evening" && hold && !shown10 && why10 == waits && tip10.Contains(waits) && !bought10 && profile.Dp == dp10 && cal.Spent == 4);

                    // 13. The event ends at Spent 4: the day turns at once; no Overtime offered.
                    int day13 = cal.Day;
                    HookTag(night, 1, 0);
                    HookTag(night, 2, 0);
                    yield return OpenScreen();
                    yield return Settle();
                    bool shown13 = _campaignScreen.DebugOvertimeShown;
                    var why13 = _campaign.OvertimeBlocked();
                    yield return Shot("tag-night-over-day-turned");
                    Report($"13. Tag Night cleared at spent 4: day {day13} -> {cal.Day}, spent {cal.Spent}, {cal.Slot?.Name}; Overtime shown {shown13}, blocked \"{why13}\", overtime today {cal.OvertimeToday}",
                        cal.Day == day13 + 1 && cal.Spent == 0 && !shown13 && why13 != null && !cal.OvertimeToday && SaveLines("calendarot ") == 0);
                }

                // ---- 14. The strip at four sizes, each on a fresh Late: Overtime shown (the chip moved left, the question armed), then
                // really bought by a real click (5 pips and "Late · overtime" from the save's state, the chip back); nothing overlapping ----
                CampaignState.WeekdayOverride = 2;
                float Used(Text t) => t.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, t.canvas != null ? t.canvas.scaleFactor : 1f);
                bool Inside(Rect r) => r.xMin >= 0 && r.yMin >= 0 && r.xMax <= 1920 && r.yMax <= 1080;
                void ChipProblems(CalendarChip chip, List<string> problems)
                {
                    foreach (var (what, r) in chip.DebugBoxes())
                        if (r.xMin < -0.5f || r.xMax > CalendarChip.Width + 0.5f || r.yMin < -0.5f || r.yMax > CalendarChip.Height + 0.5f) problems.Add($"{what} {r} leaves the chip");
                    foreach (var t in chip.GetComponentsInChildren<Text>(false).Where(t => t.text.Length > 0))
                    {
                        float size = t.resizeTextForBestFit ? Used(t) : t.fontSize;
                        if (size > 0 && size < UiTheme.Floor - 0.5f) problems.Add($"\"{t.text}\" at {size:0.0}");
                        if (!t.resizeTextForBestFit && t.preferredWidth > t.rectTransform.rect.width + 1) problems.Add($"\"{t.text}\" runs {t.preferredWidth:0} > {t.rectTransform.rect.width:0}");
                    }
                }
                foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
                {
                    if (cal.Spent >= 1) _campaign.CloseUp();
                    while (cal.Spent < 3) HookWin();
                    yield return Size(w, h);
                    yield return OpenScreen();
                    yield return Settle();
                    var problems = new List<string>();
                    var chip = Chip();
                    if (chip == null || !_campaignScreen.DebugOvertimeShown) { Report($"14. {w}x{h}: the chip and Overtime show (chip {chip != null}, Overtime {_campaignScreen.DebugOvertimeShown}, \"{_campaign.OvertimeBlocked()}\")", false); continue; }
                    chip.HideTag();
                    Canvas.ForceUpdateCanvases();
                    yield return Frames(2);
                    var otLabel = _campaignScreen.DebugOvertimeLabel;
                    float otSize = _campaignScreen.DebugOvertimeText is Text lt ? Used(lt) : 0;
                    if (otSize < UiTheme.Floor - 0.5f) problems.Add($"\"{otLabel}\" at {otSize:0.0}");
                    yield return Click(_campaignScreen.DebugOvertimeOnScreen);   // armed: the question in the note, the button reads Sure?
                    Canvas.ForceUpdateCanvases();
                    yield return Frames(2);
                    if (_campaignScreen.DebugOvertimeLabel != "Sure?") problems.Add($"not armed (\"{_campaignScreen.DebugOvertimeLabel}\")");
                    var (status, chipBox, closeUp, note) = _campaignScreen.DebugDayStripRects;
                    var ot = _campaignScreen.DebugOvertimeRect;
                    foreach (var (what, r) in new[] { ("chip", chipBox), ("Overtime", ot), ("Close up", closeUp), ("note", note) })
                        if (!Inside(r)) problems.Add($"{what} {r} off the canvas");
                    if (status.Overlaps(chipBox)) problems.Add("status overlaps the chip");
                    if (chipBox.Overlaps(ot)) problems.Add("chip overlaps Overtime");
                    if (ot.Overlaps(closeUp)) problems.Add("Overtime overlaps Close up");
                    if (ot.xMin < chipBox.xMax + 13 || ot.xMax > closeUp.xMin - 13) problems.Add($"Overtime {ot.xMin:0}..{ot.xMax:0} not 14 clear of the chip ({chipBox.xMax:0}) and Close up ({closeUp.xMin:0})");
                    if (note.Overlaps(chipBox)) problems.Add("the note overlaps the chip");
                    if (!Mathf.Approximately(chipBox.x, 1486 - 234)) problems.Add($"chip at x {chipBox.x}");
                    ChipProblems(chip, problems);
                    float sureSize = _campaignScreen.DebugOvertimeText is Text st ? Used(st) : 0;
                    if (sureSize < UiTheme.Floor - 0.5f) problems.Add($"\"Sure?\" at {sureSize:0.0}");
                    string before = $"chip {chipBox} ({chip.DebugPips} pips, \"{chip.DebugSlot}\"), Overtime {ot} \"{otLabel}\" ({otSize:0.0}) then \"Sure?\" ({sureSize:0.0}), Close up {closeUp}, note {note}";
                    yield return Shot($"overtime-layout-{w}x{h}");
                    // Bought for real: the second real click.
                    yield return Click(_campaignScreen.DebugOvertimeOnScreen);
                    yield return Frames(2);
                    chip = Chip();
                    if (chip == null) { Report($"14. {w}x{h}: the chip after buying", false); continue; }
                    chip.HideTag();
                    Canvas.ForceUpdateCanvases();
                    yield return Frames(2);
                    var (status2, chip2, closeUp2, note2) = _campaignScreen.DebugDayStripRects;
                    if (!cal.OvertimeToday) problems.Add("not bought");
                    if (chip.DebugPips != 5 || cal.DayTime != 5) problems.Add($"{chip.DebugPips} pips (day-time {cal.DayTime})");
                    if (chip.DebugSlot != "Late · overtime") problems.Add($"slot line \"{chip.DebugSlot}\"");
                    if (_campaignScreen.DebugOvertimeShown) problems.Add("Overtime still shown");
                    if (!Mathf.Approximately(chip2.x, 1486)) problems.Add($"bought: chip at x {chip2.x}");
                    if (!Inside(chip2)) problems.Add($"bought: chip {chip2} off the canvas");
                    if (status2.Overlaps(chip2) || chip2.Overlaps(closeUp2) || _campaignScreen.DebugDayNoteShown && note2.Overlaps(chip2)) problems.Add("bought: the chip overlaps the status line, the note or Close up");
                    ChipProblems(chip, problems);
                    yield return Shot($"overtime-bought-{w}x{h}");
                    Report($"14. {w}x{h}: shown: {before}; bought for real: chip {chip2}, {chip.DebugPips} pips, \"{chip.DebugSlot}\", {chip.DebugLit} lit; problems [{string.Join("; ", problems)}]",
                        problems.Count == 0);
                    _campaignScreen.Close();
                }
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
            }
            yield return Size(1280, 720);
        }
    }
}
