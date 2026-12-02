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
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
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
            _campaignScreen.Close();
        }
    }
}
