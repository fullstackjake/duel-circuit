using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-calendarcheck &lt;folder&gt; [-calendarsave &lt;a copy of a real save&gt;]` (absolute; with -mods &lt;a fresh empty folder&gt;, -mute;
    /// docs/dev/CALENDAR-SPEC-2026-12-01.md 9.4 rows 1-10): the week at Gus's in the game, on scratch saves. Results are recorded
    /// by the check's hooks as the result branches record them (the record, AfterDuel with a context and the event, the save,
    /// the results screen); rows that play a real duel say so. The old save of row 9 is only read: it is copied into the
    /// scratch slot and its SHA-256 compared before and after. Lines: "calendar check: ok/FAIL".
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator CalendarCheck(string folder)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            int bad = 0, good = 0;
            // An exception in the rows stops their coroutine without the app-wide handler seeing it ("CalendarCheckRows" isn't
            // a "Check>d__" frame): log it as a FAIL and quit rather than hang.
            void Thrown(string message, string stack, LogType type)
            {
                if (type != LogType.Exception || !stack.Contains("CalendarCheckRows")) return;
                Debug.Log($"calendar check: FAIL the check stopped on an exception: {message}");
                Application.Quit(1);
            }
            Application.logMessageReceived += Thrown;
            try
            {
                yield return CalendarCheckRows(folder, ok => { if (ok) good++; else bad++; });
            }
            finally
            {
                Application.logMessageReceived -= Thrown;
                CampaignState.WeekdayOverride = null;
                Screen.SetResolution(width0, height0, mode0);
            }
            Debug.Log($"calendar check: done ({good} ok, {bad} FAIL)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(bad > 0 ? 1 : 0);
        }

        private IEnumerator CalendarCheckRows(string folder, Action<bool> tally)
        {
            Directory.CreateDirectory(folder);
            int shots = 0;
            void Report(string what, bool ok) { tally(ok); Debug.Log($"calendar check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"calendar-{shots++:00}-{name}.png"));
                yield return Frames(2);
            }
            IEnumerator ReadStory(string when)
            {
                string last = "";
                for (float t = Time.realtimeSinceStartup + 60; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    if (_storyScreen.DebugText != last) { last = _storyScreen.DebugText; Debug.Log($"calendar check: story ({when}) {last}"); }
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
            }
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            string Lines(Profile p) { var sb = new StringBuilder(); p.Calendar.Write(sb); return sb.ToString(); }
            bool YourTurnWaits() => _runner != null && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
            string Sha(string file) { using var sha = SHA256.Create(); using var f = File.OpenRead(file); return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""); }

            yield return new WaitForSecondsRealtime(0.5f);
            // Never a real save: -mods must be a fresh scratch folder, none of the game's own (the -championscheck rule).
            var mods = ChampionsModsFolder();
            var args = Environment.GetCommandLineArgs();
            int saveAt = Array.IndexOf(args, "-calendarsave");
            var oldSaveArg = saveAt >= 0 && saveAt + 1 < args.Length ? args[saveAt + 1] : "";
            string oldSave = "";
            try { if (oldSaveArg.Length > 0) oldSave = Path.GetFullPath(oldSaveArg); } catch (Exception) { oldSave = ""; }
            // The copy's folder and the one above it (a mods folder's save/ holds profile.txt): never a game's own mods folder.
            string Above(string path, int n)
            {
                for (int i = 0; i < n && path.Length > 0; i++) path = Path.GetDirectoryName(path) ?? "";
                return path;
            }
            bool OwnFolder(string folder) { try { return folder.Length > 1 && IsGameModsFolder(folder); } catch (Exception) { return true; } }
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\")"
                : oldSaveArg.Length > 0 && (oldSave.Length == 0 || !File.Exists(oldSave)) ? $"-calendarsave \"{oldSaveArg}\" is not a save file (give the absolute path of a copy)"
                : oldSave.Length > 0 && (OwnFolder(Above(oldSave, 1)) || OwnFolder(Above(oldSave, 2)) || oldSave.StartsWith(mods + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    ? $"-calendarsave must be a copy outside -mods and the game's own folders (\"{oldSave}\")" : null;
            if (refused != null) { Report($"refused: {refused}; the check wrote nothing", false); yield break; } // (quits with 1)
            CampaignScreen.HoldRoadInvite = true;
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            var circuits = _campaign.Circuits;
            var schedule = _campaign.Schedule;
            Report($"calendar.txt loads and checks: {schedule.Days.Count} days, {schedule.Events.Count} events, the calendar {(schedule.IsEmpty ? "off" : "on")}",
                !schedule.IsEmpty && schedule.Days.Count == 7 && schedule.Events.Count(e => !e.Target.StartsWith("weekend:", StringComparison.Ordinal)) == 12); // nine, the capsule's, Bryony's Mondays and Old Timers' Night (JAK-60); the Weekend Cup merges two more (weekend.txt)
            if (schedule.IsEmpty) yield break;

            // ---- A fresh save: every scene seen but the calendar's, no level-ups in the way ----------------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 400_000);
            profile.Exp = 50_000_000;
            foreach (var sc in _story.Scenes.Where(sc => sc.Id != Story.CalendarEvent)) Story.MarkSeen(profile, sc);
            _campaign.Save();
            var cal = _campaign.Calendar!;

            // The circuit branch's result, by hook: Record, AfterDuel with the duel's context (a single duel), the save, the results.
            IEnumerator HookWin(int c, int m, int winner = 0)
            {
                var p = _campaign.Profile!;
                _scenes.Close(); // (a results screen still up would answer the wait below for the next one)
                int shopBefore = circuits.ShopYear(p);
                var reward = circuits.Record(p, c, m, winner);
                _campaign.EndLiveDuel();
                var ctx = new CareerDuelContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = winner, Opponent = circuits.All[c].Matches[m].Character.Id, Reward = reward, DeckName = p.Deck };
                _campaign.AfterDuel(reward, circuits.All[c].Band, null, false, false, ctx, null);
                _campaign.Save();
                _campaignScreen.Close();
                // (No _campaignMatch: the title's exhibition duel finishing later would read as this match's result.)
                _pickDeck[0] = p.Deck;
                _duelSerial++;
                BeginCampaignResults(c, m, reward, shopBefore, winner, false, null);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 6);
                yield return Frames(2);
            }
            // The tag branch's result, by hook: wasUnwon read before the record, then the event passed (CALENDAR-SPEC 9.2).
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
                _campaign.PendingUnlocks.Clear(); // (unlock cards would show first and keep the screen shut: not this check's)
                _campaignScreen.Open();
                yield return Frames(3);
                yield return ReadStory("open");
                yield return Until(() => _campaignScreen.IsOpen, 4);
                yield return Frames(2);
            }
            IEnumerator ContinueResults()
            {
                if (_scenes.Buttons.TryGetValue("Continue", out var next)) next();
                yield return Until(() => _storyScreen.IsOpen || _campaignScreen.IsOpen, 4);
                yield return ReadStory("after-results");
                yield return Until(() => _campaignScreen.IsOpen, 4);
                yield return Frames(2);
            }
            CalendarChip? Chip() => _campaignScreen.DebugDayChip;

            // ---- 1. A new save: Wednesday, the first day, no Close up; the Beginner Circuit's clear turns the day ---------------------
            yield return OpenScreen();
            yield return Shot("new-save");
            Report($"1. a new save: chip \"{Chip()?.DebugText}\", tooltip \"{Chip()?.DebugTip}\", Close up shown {_campaignScreen.DebugCloseUpShown}, note shown {_campaignScreen.DebugDayNoteShown}; day {cal.Day}, weekday {cal.Weekday}",
                Chip()?.DebugText == "WED · Trade Night" && Chip()!.DebugTip.Contains("The first day runs through the Beginner Circuit") && !_campaignScreen.DebugCloseUpShown
                && !_campaignScreen.DebugDayNoteShown && cal.Day == 0 && cal.Weekday == 2 && cal.FirstDay);
            int beginner = Enumerable.Range(0, circuits.All.Count).First(i => circuits.All[i].Name == (schedule.FirstDayUntil.Length > 0 ? schedule.FirstDayUntil : "Beginner Circuit"));
            int results1 = 0, turnedAt = -1, clearedAt = -1, tooEarly = 0;
            string turnNote = "";
            for (int i = 0; i < 12 && turnedAt < 0; i++)
            {
                int m = i % circuits.All[beginner].Matches.Count;
                yield return HookWin(beginner, m);
                results1++;
                if (clearedAt < 0 && circuits.IsCleared(beginner, profile)) clearedAt = results1;
                if (_campaign.TurnLine != null)
                {
                    turnedAt = results1;
                    turnNote = Plain(_scenes.DebugNotes.FirstOrDefault() ?? "");
                    if (clearedAt < 0) tooEarly++;
                }
            }
            yield return Shot("results-turn");
            int wantTurn = Math.Max(clearedAt, schedule.DayTime);
            Report($"1. the Beginner Circuit's {circuits.All[beginner].Matches.Count} matches through results with contexts: cleared at result {clearedAt}, the day turned at result {turnedAt} (want {wantTurn}); the results' line \"{turnNote}\"",
                tooEarly == 0 && turnedAt == wantTurn && turnNote == "The sign turns: Wednesday is done. Thursday next." && cal.Day == 1 && !cal.FirstDay);
            bool queued = _campaign.AlleyNoticeEvents.Contains(Story.CalendarEvent) || _scenes.LastResults != null;
            if (_scenes.Buttons.TryGetValue("Continue", out var cont1)) cont1();
            yield return Until(() => _storyScreen.IsOpen || _campaignScreen.IsOpen, 4);
            bool scenePlayed = _storyScreen.IsOpen;
            yield return ReadStory("calendar");
            yield return Until(() => _campaignScreen.IsOpen, 4);
            yield return Frames(2);
            bool flipping = Chip()?.Playing == true;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("turn-ring");
            bool ring = Chip()?.DebugRingSeen == true, flip = Chip()?.DebugFlipSeen == true;
            yield return new WaitForSecondsRealtime(2.0f);
            yield return Shot("turn-new-day");
            Report($"1. the campaign screen after: the calendar scene played {scenePlayed} (seen {profile.Seen.Contains(Story.CalendarEvent)}); the chip flipped {flip} (playing at open {flipping}), ring {ring}, NEW DAY {Chip()?.DebugNewDayTag}; "
                   + $"chip \"{Chip()?.DebugText}\"; note \"{_campaignScreen.DebugDayNote}\"; seen day {profile.Calendar.SeenDay}",
                queued && scenePlayed && profile.Seen.Contains(Story.CalendarEvent) && flip && ring && Chip()?.DebugNewDayTag == true && Chip()?.DebugText == "THU · Scouting Night"
                && _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugDayNote.StartsWith("A new day: Thursday, Scouting Night.") && profile.Calendar.SeenDay == 1
                && Profile.Load(_campaign.SavePath)?.Calendar.SeenDay == 1);

            // ---- 2. Four singles light down four pips and turn the day once; what never counts changes nothing -----------------------
            var left = new List<int>();
            int turns2 = 0, day2 = cal.Day;
            cal.DayStarted += Turned;
            void Turned(int a, int b) => turns2++;
            for (int i = 0; i < 3; i++)
            {
                yield return HookWin(beginner, 0);
                left.Add(cal.TimeLeft);
            }
            yield return OpenScreen();
            int lit3 = Chip()?.DebugLit ?? -1;
            yield return Shot("one-left");
            var before2 = Lines(profile);
            // A real circuit duel, won by the CPU's concession (the check's way: Conceded never counts).
            _campaignScreen.DebugTryDuel(beginner, 0);
            yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
            var versusCost = LastVersusCost;
            if (_scenes.Buttons.TryGetValue("Duel!", out var go2)) go2();
            yield return Until(YourTurnWaits, 120);
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 30);
            yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 12);
            bool concededSame = Lines(profile) == before2;
            Debug.Log($"calendar check: (2. the conceded duel ended by reason 0x{_runner?.Result.Reason ?? 0:X2}, the last context's end {_campaign.DebugLastContext?.End}; lines before [{before2.Replace("\n", " | ")}] after [{Lines(profile).Replace("\n", " | ")}])");
            _scenes.Close();
            // A free duel, ended by a concession (free play never records anything).
            _pickCharacter[0] = -1;
            _pickDeck[0] = profile.Deck;
            _pickCharacter[1] = Math.Max(0, _roster.FindIndex(p => p.Decks.Contains("burning-abyss")));
            _pickDeck[1] = _roster[_pickCharacter[1]].Decks.FirstOrDefault() ?? profile.Deck;
            ShowFreeDuel();
            yield return Frames(3);
            if (_scenes.Buttons.TryGetValue("Duel!", out var free)) free();
            yield return Until(YourTurnWaits, 120);
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(0, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 30);
            yield return new WaitForSecondsRealtime(0.5f);
            bool freeSame = Lines(profile) == before2;
            Debug.Log($"calendar check: (2. after the free duel [{Lines(profile).Replace("\n", " | ")}])");
            // A result recorded with no context (the watched final's, the show duels', a replay's shape) and a settle at load (Left).
            var noCtx = circuits.Record(profile, beginner, 0, 0);
            _campaign.AfterDuel(noCtx, circuits.All[beginner].Band, null, false, false);
            _campaign.CountCareer(null, new CareerDuelContext { Mode = CareerMode.Alley, End = DuelEnd.Left, Winner = 1, Opponent = "x", DeckName = profile.Deck });
            bool otherSame = Lines(profile) == before2;
            yield return HookWin(beginner, 0);
            left.Add(cal.TimeLeft);
            Report($"2. four single results: time left {string.Join(", ", left)} (pips lit {lit3} at 1 left), the day turned {turns2} time(s) ({day2} -> {cal.Day}); the versus said \"{versusCost}\"; "
                   + $"a conceded campaign duel (played) {(concededSame ? "same" : "CHANGED")}, a free duel (played, conceded) {(freeSame ? "same" : "CHANGED")}, no-context and Left results {(otherSame ? "same" : "CHANGED")} (the calendar lines byte for byte)",
                left.Take(3).SequenceEqual(new[] { 3, 2, 1 }) && lit3 == 1 && turns2 == 1 && cal.Day == day2 + 1 && cal.Spent == 0 && versusCost == "Takes 1 of the 1 left today"
                && concededSame && freeSame && otherSame);
            cal.DayStarted -= Turned;
            _scenes.Close();

            // ---- 3. Friday: Tag Night after 3 singles; it starts with 1 left; the day waits until the cup is cleared ------------------
            int tagNight = circuits.TagCups.ToList().FindIndex(t => CalendarEvents.TagCup(t) == "tagcup:Card Shop Tag Night");
            var night = circuits.TagCups[Math.Max(0, tagNight)];
            for (int ci = 0; ci <= night.After; ci++)
                for (int mi = 0; mi < circuits.All[ci].Matches.Count; mi++)
                {
                    profile.MatchWins[Profile.MatchKey(ci, mi)] = Math.Max(1, profile.MatchWins.TryGetValue(Profile.MatchKey(ci, mi), out var w) ? w : 0);
                    profile.Wins[circuits.All[ci].Matches[mi].Character.Id] = Math.Max(1, profile.WinsAgainst(circuits.All[ci].Matches[mi].Character.Id));
                }
            _campaign.Save();
            bool friday = cal.Weekday == 4;
            for (int i = 0; i < 3; i++) yield return HookWin(beginner, 0);
            yield return OpenScreen();
            _campaignScreen.DebugShowTagCup(Math.Max(0, tagNight));
            yield return Frames(3);
            var rowCost = _campaignScreen.DebugDayCost;
            yield return Shot("tag-night-friday");
            var (lead0, second0) = night.Matches[0];
            var partner = _campaign.TagPartnerChoices().FirstOrDefault(x => x.Id != lead0.Character.Id && x.Id != second0.Character.Id);
            _campaignScreen.Close();
            if (partner != null) ShowTagVersus(Math.Max(0, tagNight), 0, partner.Id);
            yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
            bool versusOpen = _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!");
            var tagVersusCost = LastVersusCost;
            yield return Shot("tag-night-versus");
            _scenes.Close();
            int day3 = cal.Day;
            var held = new List<string>();
            foreach (var (m, w) in new[] { (0, 1), (0, 0), (1, 1), (1, 0) })
            {
                HookTag(Math.Max(0, tagNight), m, w);
                held.Add($"{(w == 0 ? "W" : "L")}{m + 1}: day {cal.Day} spent {cal.Spent} holding {cal.Holding}");
            }
            bool waited = cal.Day == day3 && cal.Holding && cal.HoldingName == "Card Shop Tag Night";
            HookTag(Math.Max(0, tagNight), 2, 0);
            var line3 = _campaign.TurnLine;
            Report($"3. Friday ({friday}), 1 left: the Tag Night row said \"{rowCost}\", its versus opened ({versusOpen}) saying \"{tagVersusCost}\"; {string.Join("; ", held)}; the clear turned the day: \"{line3}\" (day {day3} -> {cal.Day}, spent {cal.Spent})",
                tagNight >= 0 && friday && rowCost == "Takes 2: today has 1 left, so the day ends when it's over" && versusOpen && tagVersusCost == rowCost && waited
                && line3 == "The sign turns: Friday is done. Saturday next." && cal.Day == day3 + 1 && cal.Spent == 0);

            // ---- 4. Wednesday: Tag Night's unwon match greyed and refused everywhere; a won match's rematch spends 1 ---------------------
            CampaignState.WeekdayOverride = 2;
            profile.MatchWins.Remove(Circuits.TagKey(Math.Max(0, tagNight), 2));
            _campaign.Save();
            yield return OpenScreen();
            _campaignScreen.DebugShowTagCup(Math.Max(0, tagNight));
            yield return Frames(3);
            var offRows = _campaignScreen.DebugOffDayRows.ToList();
            yield return Shot("tag-night-wednesday");
            var said4 = Plain(_campaignScreen.DebugTryTagDuel(Math.Max(0, tagNight), 2) ?? "(it started)");
            bool stayed = _campaignScreen.IsOpen;
            // The versus opened on a Friday, then Duel! on a Wednesday: refused, nothing live, no duel.
            CampaignState.WeekdayOverride = 4;
            _campaignScreen.Close();
            if (partner != null) ShowTagVersus(Math.Max(0, tagNight), 2, partner.Id);
            yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
            CampaignState.WeekdayOverride = 2;
            int serial4 = _duelSerial;
            var runner4 = _runner;
            if (_scenes.Buttons.TryGetValue("Duel!", out var go4)) go4();
            yield return Frames(4);
            bool startRefused = _campaignScreen.IsOpen && profile.LiveDuel == null && ReferenceEquals(_runner, runner4) && Plain(_campaignScreen.StatusText).Contains("Fridays");
            // The board's Rematch path (straight to StartCampaignTag): refused too.
            _campaignScreen.Close();
            if (partner != null) StartCampaignTag(Math.Max(0, tagNight), 2, partner.Id);
            yield return Frames(3);
            bool directRefused = _campaignScreen.IsOpen && ReferenceEquals(_runner, runner4);
            // A won match: its rematch opens and spends 1 on any day.
            _campaignScreen.Close();
            if (partner != null) ShowTagVersus(Math.Max(0, tagNight), 0, partner.Id);
            yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
            bool rematchOpen = _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!");
            var rematchCost = LastVersusCost;
            _scenes.Close();
            int spent4 = cal.Spent;
            HookTag(Math.Max(0, tagNight), 0, 0);
            Report($"4. Wednesday: gated rows [{string.Join(", ", offRows)}]; its Duel said \"{said4}\" (screen stayed {stayed}); Duel! on its versus refused ({startRefused}), the direct start refused ({directRefused}); "
                   + $"the won match's rematch opened ({rematchOpen}, \"{rematchCost}\") and spent {cal.Spent - spent4}",
                offRows.SequenceEqual(new[] { "2:Fridays · in 2 days" }) && said4.Contains("Fridays · in 2 days") && stayed && startRefused && directRefused
                && rematchOpen && rematchCost.StartsWith("Takes 1 of") && cal.Spent - spent4 == 1 && _duelSerial >= serial4);
            CampaignState.WeekdayOverride = null;
            profile.MatchWins[Circuits.TagKey(Math.Max(0, tagNight), 2)] = 1;

            // ---- 5. The whole day and a small event: a Road run's offer and a Locals entry, on a fresh day -----------------------------
            _campaign.CloseUp();
            profile.LibraryOpen = true;
            var library = _campaign.Library;
            for (int m = 0; m < library.Cups[0].Matches.Count; m++) profile.LibraryWins[library.Key(0, m)] = 1;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            _campaign.Save();
            yield return OpenScreen();
            _campaignScreen.DebugLocals(0);
            yield return Frames(3);
            var localsCost = LastEntryCost;
            yield return Shot("locals-entry");
            _bracketScreen.Close();
            yield return OpenScreen();
            _campaignScreen.OpenRoad();
            yield return Frames(3);
            _campaignScreen.DebugRoadPress("offer");
            yield return Frames(12);
            var roadCost = _campaignScreen.DebugRoadCost;
            yield return Shot("road-offer");
            _campaignScreen.HideRoad();
            Report($"5. a fresh day (spent {cal.Spent}): the Road's offer says \"{roadCost}\"; the Locals entry says \"{localsCost}\"",
                cal.Spent == 0 && roadCost == "Takes the whole day" && localsCost == "Takes 2 of today's 4");

            // ---- 6. Close up: hidden at 0 spent, shown after 1, asks once; with Tag Night holding, the warning --------------------------
            yield return OpenScreen();
            bool hidden0 = !_campaignScreen.DebugCloseUpShown;
            yield return HookWin(beginner, 0);
            yield return OpenScreen();
            bool shown1 = _campaignScreen.DebugCloseUpShown;
            profile.Seen.Remove(GameCalendar.CloseUpSeenKey);
            int day6 = cal.Day;
            // (Stage 2: a daily this duel met and holds adds what Close up forfeits to every question, and asks even once seen.)
            string Forfeit(string? asked) { var f = _campaign.CloseUpForfeit(); return f == null ? asked ?? "" : asked == null ? $"Close up for the day? {f}" : $"{asked} {f}"; }
            var want1 = Forfeit("Close up for the day? Gus's Pick and today's counter deals go with it.");
            _campaignScreen.DebugCloseUp();
            yield return Frames(2);
            var ask1 = _campaignScreen.DebugCloseUpPrompt;
            bool askedOnly = cal.Day == day6 && _campaignScreen.DebugDayNoteShown;
            yield return Shot("close-up-asks");
            _campaignScreen.DebugCloseUp();
            yield return Frames(2);
            bool closed1 = cal.Day == day6 + 1 && Profile.Load(_campaign.SavePath)?.Calendar.Day == day6 + 1;
            yield return HookWin(beginner, 0);
            yield return OpenScreen();
            var wantAtOnce = Forfeit(null);
            _campaignScreen.DebugCloseUp();
            yield return Frames(2);
            if (wantAtOnce.Length > 0 && _campaignScreen.DebugCloseUpPrompt == wantAtOnce) { _campaignScreen.DebugCloseUp(); yield return Frames(2); } // asked: Sure?
            bool closedAtOnce = cal.Day == day6 + 2 && (wantAtOnce.Length == 0 ? _campaignScreen.DebugCloseUpPrompt == "" : _campaignScreen.DebugCloseUpPrompt == wantAtOnce);
            // Tag Night under way on a Friday (a loss), then Close up: the warning, every time.
            CampaignState.WeekdayOverride = 4;
            profile.MatchWins.Remove(Circuits.TagKey(Math.Max(0, tagNight), 1));
            profile.MatchWins.Remove(Circuits.TagKey(Math.Max(0, tagNight), 2));
            HookTag(Math.Max(0, tagNight), 1, 1);
            yield return OpenScreen();
            var wantWarn = Forfeit("Card Shop Tag Night is still on. Close up anyway? It picks up next Friday.");
            _campaignScreen.DebugCloseUp();
            yield return Frames(2);
            var warn = _campaignScreen.DebugCloseUpPrompt;
            yield return Shot("close-up-warning");
            int day6b = cal.Day;
            _campaignScreen.DebugCloseUp();
            yield return Frames(2);
            Report($"6. Close up: hidden at 0 spent ({hidden0}), shown after 1 ({shown1}); first asks \"{ask1}\" ({askedOnly}) then closes ({closed1}); the next closes at once ({closedAtOnce}); "
                   + $"with Tag Night under way: \"{warn}\", then closes ({cal.Day == day6b + 1})",
                hidden0 && shown1 && ask1 == want1 && askedOnly && closed1 && closedAtOnce
                && warn == wantWarn && cal.Day == day6b + 1);
            CampaignState.WeekdayOverride = null;
            profile.MatchWins[Circuits.TagKey(Math.Max(0, tagNight), 1)] = 1;
            profile.MatchWins[Circuits.TagKey(Math.Max(0, tagNight), 2)] = 1;
            _campaign.Save();

            // ---- 7. Never missed: results, Rematch x3 across two turns, the shop, then the campaign screen; then a relaunch -----------
            yield return OpenScreen();
            int seen7 = profile.Calendar.SeenDay, turnsShown7 = _campaignScreen.DebugTurnsShown, rematches = 0;
            yield return HookWin(beginner, 0);
            for (int i = 0; i < 12 && cal.Day < seen7 + 2; i++)
            {
                // Rematch on the results (its scenes back in the queue, the versus), then the next result by hook.
                if (_scenes.Buttons.TryGetValue("Rematch", out var again)) { again(); rematches++; }
                yield return Frames(3);
                yield return HookWin(beginner, 0);
            }
            bool notShownYet = profile.Calendar.SeenDay == seen7;
            _scenes.Close();
            _shop.Open();
            yield return Frames(5);
            yield return Shot("shop-between");
            _shop.Close();
            yield return OpenScreen();
            var note7 = _campaignScreen.DebugDayNote;
            yield return Shot("never-missed");
            bool two = note7.StartsWith("Since you were last here: 2 days went by (");
            // A turn by results again, then a relaunch (the save loaded as a launch does) before any campaign screen.
            int seen7b = profile.Calendar.SeenDay;
            for (int i = 0; i < 8 && cal.Day == seen7b; i++) yield return HookWin(beginner, 0);
            _scenes.Close();
            var relaunch = Path.Combine(folder, "relaunch-copy.txt");
            File.Copy(_campaign.SavePath, relaunch, overwrite: true);
            _campaignScreen.Close();
            bool reloaded = _campaign.DebugLoadSave(relaunch);
            profile = _campaign.Profile!;
            cal = _campaign.Calendar!;
            yield return OpenScreen();
            var note7b = _campaignScreen.DebugDayNote;
            Report($"7. never missed: {rematches} rematches, the screen not shown until the end ({notShownYet}); the note \"{note7}\"; after a relaunch ({reloaded}): \"{note7b}\" (turns shown {_campaignScreen.DebugTurnsShown - turnsShown7})",
                rematches >= 2 && notShownYet && two && reloaded && note7b.StartsWith("A new day: ") && _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugTurnsShown - turnsShown7 == 2);

            // ---- 8. Quit and reload mid-day: the same day, pips, events and Pick -----------------------------------------------------
            yield return HookWin(beginner, 0);
            int lib = 1 < library.Cups.Count ? 1 : 0;
            for (int m = 0; m < library.Cups[lib].Matches.Count; m++) profile.LibraryWins.Remove(library.Key(lib, m));
            bool cupUnwon = CalendarEvents.CupUnwon(profile, library, lib, 0); // read before the record, as the cup branch does
            var cupLoss = library.Record(profile, lib, 0, 1, loaner: false, built: false);
            _campaign.AfterDuel(cupLoss, "", null, false, false, new CareerDuelContext { Mode = CareerMode.Cup, End = DuelEnd.Natural, Winner = 1, Opponent = library.Cups[lib].Matches[0].Character.Id, Reward = cupLoss, DeckName = profile.Deck },
                null, dayEvent: CalendarEvents.ForCup(library, lib, cupUnwon));
            _campaign.Save();
            yield return OpenScreen();
            var lines8 = Lines(profile);
            int lit8 = Chip()?.DebugLit ?? -1;
            var pick8 = _campaign.TodayPick()?.Info.Code ?? "-";
            var mid = Path.Combine(folder, "midday-copy.txt");
            File.Copy(_campaign.SavePath, mid, overwrite: true);
            _campaignScreen.Close();
            _campaign.DebugLoadSave(mid);
            profile = _campaign.Profile!;
            cal = _campaign.Calendar!;
            yield return OpenScreen();
            var lines8b = Lines(profile);
            yield return Shot("reloaded-midday");
            Report($"8. reloaded mid-day: the calendar lines {(lines8 == lines8b ? "the same" : "CHANGED")} ({lines8.Replace("\n", " | ").Trim()}); pips {lit8} -> {Chip()?.DebugLit}; Pick {pick8} -> {_campaign.TodayPick()?.Info.Code ?? "-"}; an event today {lines8.Contains("calendarevent")}",
                lines8 == lines8b && lit8 == Chip()?.DebugLit && pick8 == (_campaign.TodayPick()?.Info.Code ?? "-") && lines8.Contains("calendarevent") && !_campaignScreen.DebugDayNoteShown);

            // ---- 8b. A concession that ends a hold never turns the day (review finding): the day past due turns at the next counted result
            {
                _campaign.CloseUp();
                int libB = 2 < library.Cups.Count ? 2 : 0;
                for (int m = 0; m < library.Cups[libB].Matches.Count; m++) profile.LibraryWins.Remove(library.Key(libB, m));
                void HookCup(int m, int winner, DuelEnd end)
                {
                    bool unwon = CalendarEvents.CupUnwon(profile, library, libB, m); // before the record, as the cup branch
                    var r = library.Record(profile, libB, m, winner, loaner: false, built: false);
                    _campaign.AfterDuel(r, "", null, false, false, new CareerDuelContext { Mode = CareerMode.Cup, End = end, Winner = winner, Opponent = library.Cups[libB].Matches[m].Character.Id, Reward = r, DeckName = profile.Deck },
                        null, dayEvent: CalendarEvents.ForCup(library, libB, unwon));
                    _campaign.Save();
                }
                yield return HookWin(beginner, 0);
                _scenes.Close();
                var required = Enumerable.Range(0, library.Cups[libB].Matches.Count).Where(m => !library.Cups[libB].Matches[m].Champion).ToList();
                HookCup(required[0], 1, DuelEnd.Natural); // the cup's event starts: 1 + 3 spent, it holds the day
                bool heldB = cal.Holding && cal.Spent >= cal.DayTime;
                int dayB = cal.Day;
                for (int i = 0; i < required.Count - 1; i++) HookCup(required[i], 0, DuelEnd.Natural);
                HookCup(required[required.Count - 1], 0, DuelEnd.Conceded); // the last match won by the CPU's concession: the cup clears
                bool concededKept = cal.Day == dayB && !cal.Holding && _campaign.TurnLine == null && library.IsCleared(libB, profile);
                _campaign.CountCareer(null, new CareerDuelContext { Mode = CareerMode.Alley, End = DuelEnd.Left, Winner = 1, Opponent = "x", DeckName = profile.Deck });
                bool leftKept = cal.Day == dayB;
                yield return HookWin(beginner, 0);
                Report($"8b. a hold ended by a concession: held {heldB} (spent {cal.Spent}), the conceded clear kept day {dayB} ({concededKept}), a Left settle kept it ({leftKept}); the next counted result turned it (day {cal.Day})",
                    heldB && concededKept && leftKept && cal.Day == dayB + 1);
                _scenes.Close();
            }

            // ---- 9. An old save (a copy): Friday, day 0, the note; the copy itself unchanged byte for byte --------------------------
            if (oldSave.Length == 0 || !File.Exists(oldSave)) Report("9. an old save: no -calendarsave <a copy of a save> given", false);
            else
            {
                var sha0 = Sha(oldSave);
                var original = Profile.Load(oldSave);
                bool hadCalendar = original?.Calendar.Started == true;
                _campaignScreen.Close();
                bool loaded = _campaign.DebugLoadSave(oldSave);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                var calKinds = new[] { Ledger.PickPacks, Ledger.TournamentPacks };
                bool calendarDp = profile.DpSpent.Keys.Concat(profile.DpEarned.Keys).Any(k => calKinds.Contains(k)) != (original?.DpSpent.Keys.Concat(original.DpEarned.Keys).Any(k => calKinds.Contains(k)) ?? false);
                var savedOld = Profile.Load(_campaign.SavePath);
                yield return OpenScreen();
                var note9 = _campaignScreen.DebugDayNote;
                yield return Shot("old-save");
                var sha1 = Sha(oldSave);
                Report($"9. an old save copy (had a calendar {hadCalendar}) loaded ({loaded}): day {cal.Day}, {GameCalendar.DayName(cal.Weekday)}, first day {cal.FirstDay} (Beginner cleared {circuits.IsCleared(beginner, profile)}); saved {savedOld?.Calendar.Started}; "
                       + $"DP {original?.Dp:N0} -> {profile.Dp:N0} (calendar kinds moved {calendarDp}); the note \"{note9}\"; the copy {(sha0 == sha1 ? "unchanged" : "CHANGED")}",
                    !hadCalendar && loaded && cal.Day == 0 && cal.Weekday == 4 && cal.FirstDay == !circuits.IsCleared(beginner, profile) && savedOld?.Calendar.Started == true
                    && !calendarDp && note9.StartsWith("Gus has started keeping a week. Today is Friday, Tag Night.") && sha0 == sha1);
            }

            // ---- 10. Layout at four sizes: the chip, Close up, the long wallet and the note fit; nothing under the floor ----------------
            // (On the save row 9 left loaded, as in Stage 1; 10b then the longest Close up note on it; the challenge rows come after.)
            if (cal.CloseUpBlocked() != null)
            {
                // (Close up shows after a duel's time: one single, recorded by hook, on whatever save is loaded.)
                int c0 = circuits.Current(profile);
                yield return HookWin(Math.Max(0, Math.Min(c0, circuits.All.Count - 1)), 0);
                if (cal.FirstDay) { cal.State.FirstDay = false; _campaign.Save(); }
            }
            var sizes = new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) };
            string wantWorst = "";
            IEnumerator Layout(int w, int h, bool worst)
            {
                Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.0f);
                yield return OpenScreen();
                if (!worst) profile.Seen.Remove(GameCalendar.CloseUpSeenKey);
                _campaignScreen.DebugCloseUp(); // the question in the note: its longest line (10b: the worst case's)
                yield return Frames(3);
                var wallet = _campaignScreen.DebugLongWallet();
                Canvas.ForceUpdateCanvases();
                yield return Frames(2);
                var (status, chip, closeUp, note) = _campaignScreen.DebugDayStripRects;
                var problems = new List<string>();
                bool Inside(Rect r) => r.xMin >= 0 && r.yMin >= 0 && r.xMax <= 1920 && r.yMax <= 1080;
                foreach (var (name, r) in new[] { ("status", status), ("chip", chip), ("close up", closeUp), ("note", note) })
                    if (r.width <= 0 || !Inside(r)) problems.Add($"{name} {r}");
                if (status.Overlaps(chip) || status.Overlaps(closeUp) || chip.Overlaps(closeUp) || note.Overlaps(chip) || note.Overlaps(closeUp)) problems.Add("boxes overlap");
                if (!_campaignScreen.DebugCloseUpShown || !_campaignScreen.DebugDayNoteShown || Chip() == null) problems.Add("chip, Close up or note not shown");
                if (worst && _campaignScreen.DebugCloseUpPrompt != wantWorst) problems.Add($"asked \"{_campaignScreen.DebugCloseUpPrompt}\"");
                var strip = new List<Text>();
                if (Chip() is CalendarChip shownChip) strip.AddRange(shownChip.GetComponentsInChildren<Text>(false));
                strip.AddRange(GetComponentsInChildren<Text>(false).Where(t => t.transform.IsChildOf(transform) && (t.GetComponentInParent<Button>()?.name == "CloseUpButton" || t.GetComponentsInParent<Transform>().Any(x => x.name == "DayNote"))));
                foreach (var t in strip.Where(t => t.text.Length > 0))
                {
                    // Best fit reports its size in screen pixels: back to the 1920x1080 canvas's units, as the floor is.
                    float scale = t.canvas != null && t.canvas.scaleFactor > 0 ? t.canvas.scaleFactor : 1;
                    float size = t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit / scale : t.fontSize;
                    if (size > 0 && size < UiTheme.Floor - 0.5f) problems.Add($"\"{t.text}\" at {size:0.0}");
                    if (!t.resizeTextForBestFit && t.horizontalOverflow == HorizontalWrapMode.Overflow && t.preferredWidth > t.rectTransform.rect.width + 1) problems.Add($"\"{t.text}\" runs {t.preferredWidth:0} > {t.rectTransform.rect.width:0}");
                    if (t.resizeTextForBestFit && size > 0)
                    {
                        // Best fit stops at its minimum even when the text still doesn't fit: measure the size it used, wrapped, unclipped.
                        var settings = t.GetGenerationSettings(t.rectTransform.rect.size);
                        settings.resizeTextForBestFit = false;
                        settings.fontSize = Mathf.RoundToInt(size);
                        settings.verticalOverflow = VerticalWrapMode.Overflow;
                        float tall = new TextGenerator().GetPreferredHeight(t.text, settings) / Mathf.Max(0.01f, t.pixelsPerUnit);
                        if (tall > t.rectTransform.rect.height + 1) problems.Add($"\"{Plain(t.text)}\" is {tall:0} tall in {t.rectTransform.rect.height:0}");
                    }
                }
                if (wallet.widest > wallet.room) problems.Add($"wallet {wallet.widest:0} > {wallet.room:0}");
                yield return Shot($"layout-{(worst ? "worst-" : "")}{w}x{h}");
                Report($"10{(worst ? "b" : "")}. {w}x{h}: chip {chip}, Close up {closeUp}, note {note}, status {status}; long wallet {wallet.widest:0} in {wallet.room:0} at {wallet.size}"
                       + $"{(worst ? $"; the note \"{_campaignScreen.DebugDayNote}\" ({_campaignScreen.DebugDayNote.Length} characters)" : "")}; problems [{string.Join("; ", problems)}]",
                    problems.Count == 0);
                _campaignScreen.Close();
                _campaignScreen.Open(); // the real wallet back
                yield return Frames(2);
            }
            foreach (var (w, h) in sizes) yield return Layout(w, h, false);

            // ---- 10b. The longest Close up note: Tag Night holding, a held daily and four held weeklies on the week's last day -----
            {
                var acc10 = _campaign.Career;
                var st = cal.State;
                st.FirstDay = false;
                int d = st.Day;
                while ((d + st.StartWeekday) % 7 != 6 || st.WeekOf(d) < 1) d++;
                st.Day = st.SeenDay = d;
                st.Spent = 1;
                st.DuelsToday = 1;
                st.DuelsWeek = 3;
                st.Events.Clear();
                st.Bought.Clear();
                int night10 = Math.Max(0, tagNight);
                profile.MatchWins.Remove(Circuits.TagKey(night10, 1));
                profile.MatchWins.Remove(Circuits.TagKey(night10, 2));
                st.Events[CalendarEvents.TagCup(circuits.TagCups[night10])] = new CalendarEventDay { Day = d, Duels = 1 };
                var longDaily = acc10.All.Where(x => x.Scope == AccScope.Day && !x.Hidden).OrderByDescending(x => x.Name.Length).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                var career10 = profile.Career;
                career10.ChallengeDay = d;
                career10.DayAccs.Clear();
                career10.ChallengeWeek = cal.Week;
                career10.WeekAccs.Clear();
                if (longDaily != null) { st.DailyId = longDaily.Id; st.DailyDay = d; career10.DayAccs[longDaily.Id] = false; }
                foreach (var wk in acc10.Weeklies.OrderByDescending(x => x.Name.Length).Take(4)) career10.WeekAccs[wk.Id] = false;
                _campaign.Save();
                var forfeit10 = _campaign.CloseUpForfeit() ?? "";
                wantWorst = $"{cal.CloseUpPrompt()} {forfeit10}";
                Debug.Log($"calendar check: (10b. the worst case: day {d} ({GameCalendar.DayName(cal.Weekday)}, week {cal.Week}), holding {cal.Holding}, \"{wantWorst}\" ({wantWorst.Length} characters); the engine's forfeit line {Career10Note()})");
                string Career10Note() => (acc10.ForfeitNote(profile, cal) ?? "").Length.ToString();
                Report($"10b. the worst case is set: Tag Night holding {cal.Holding}, a held daily ({longDaily?.Name}) and four held weeklies on the week's last day; the forfeit names two weeklies and \"2 more\"",
                    cal.Holding && longDaily != null && forfeit10.StartsWith($"{longDaily.Name} is met but needs one more duel today to pay.") && forfeit10.Contains(" and 2 more are met but need ")
                    && wantWorst.StartsWith("Card Shop Tag Night is still on."));
            }
            foreach (var (w, h) in sizes) yield return Layout(w, h, true);

            // ---- 11-16. Stage 2: the daily and the weeklies on screen (a fresh scratch save of their own) ---------------------------
            yield return ChallengeRows();

            // Rows 11-16 (CALENDAR-SPEC 9.5): each fails when its feature is broken. The check pins each day's daily to Opening Bell
            // ("won day.duels==1": met by the day's first counted win, with or without stats) so the rows are the same on any seed;
            // the natural choice is checked first. Results go through the circuit branch's hooks above.
            IEnumerator ChallengeRows()
            {
                _campaignScreen.Close();
                _scenes.Close();
                _campaign.Start(CampaignState.Starters[1]);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                DebugSetDp(profile, 400_000);
                profile.Exp = 50_000_000;
                foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
                cal.State.FirstDay = false; // (Close up and the turn without clearing the Beginner Circuit first)
                _campaign.Save();
                var acc = _campaign.Career;
                if (!cal.ChallengesOn || acc.Find("opening-bell") is not AccDef bell)
                {
                    Report($"11-15. Stage 2 is off: challenges on {cal.ChallengesOn}, opening-bell loaded {acc.Find("opening-bell") != null}", false);
                    yield break;
                }
                int quiet = 0;
                void Pin() { cal.State.DailyId = bell.Id; cal.State.DailyDay = cal.Day; }
                // A single circuit result by hook without its results screen (the branch's record, AfterDuel with a context, the save).
                // The check's own words for a held count, independent of the game's (7: "one more duel", "three more duels").
                string Words(int n) => (n >= 1 && n <= 12 ? new[] { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" }[n] : n.ToString())
                                       + (n == 1 ? " more duel" : " more duels");
                void HookQuiet(int winner = 0, bool pin = true)
                {
                    var p = _campaign.Profile!;
                    int m = quiet++ % circuits.All[beginner].Matches.Count;
                    var reward = circuits.Record(p, beginner, m, winner);
                    _campaign.EndLiveDuel();
                    var ctx = new CareerDuelContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = winner, Opponent = circuits.All[beginner].Matches[m].Character.Id, Reward = reward, DeckName = p.Deck };
                    int before = cal.Day;
                    _campaign.AfterDuel(reward, circuits.All[beginner].Band, null, false, false, ctx, null);
                    if (cal.Day != before && pin) Pin();
                    _campaign.Save();
                }
                int DayLedger() => _campaign.Profile!.DpEarned.TryGetValue(Ledger.AccomplishDay, out var v) ? v : 0;
                IEnumerator Both(string name, Func<IEnumerator>? redo = null)
                {
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                    {
                        Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.0f);
                        if (redo != null) yield return redo();
                        yield return Shot($"{name}-{w}x{h}");
                    }
                }
                IEnumerator ShowTip()
                {
                    TermTooltip.Hide();
                    if (Chip() is CalendarChip chip && chip.GetComponent<TipOnHover>() is TipOnHover tip)
                    {
                        Canvas.ForceUpdateCanvases();
                        var corners = new Vector3[4];
                        chip.Box.GetWorldCorners(corners);
                        var canvas = chip.GetComponentInParent<Canvas>()?.rootCanvas;
                        var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                        var at = RectTransformUtility.WorldToScreenPoint(cam, (corners[0] + corners[2]) / 2);
                        TermTooltip.Show(tip, tip.Title, tip.Body, at, cam);
                    }
                    yield return Frames(2);
                }
                string Tip() => Chip()?.DebugTip ?? "";

                // ---- 11 (open). The daily chosen at the day's start; the tooltip shows it, open -----------------------------------
                bool chosen = cal.State.DailyDay == cal.Day && (cal.State.DailyId == "-" || acc.Offerable(cal, m => _campaign.ModeOpen(profile, m)).Any(d => d.Id == cal.State.DailyId));
                var natural = cal.State.DailyId;
                Pin();
                _campaign.Save();
                string lineOpen = $"Today: {bell.Name} · {bell.Text}";
                yield return OpenScreen();
                var tipOpen = Tip();
                yield return Both("daily-tooltip-open", ShowTip);
                TermTooltip.Hide();

                // ---- 11 (met), 12. The day's first win meets it (held until the 2nd duel); Close up's question names it --------------
                yield return HookWin(beginner, 0);
                var heldState = acc.StateOf(profile, cal, bell);
                yield return OpenScreen();
                var tipHeld = Tip();
                yield return Both("daily-tooltip-held", ShowTip);
                TermTooltip.Hide();
                int day12 = cal.Day;
                profile.Seen.Add(GameCalendar.CloseUpSeenKey); // (the one-time question already seen: only the forfeit asks)
                _campaignScreen.DebugCloseUp();
                yield return Frames(2);
                var prompt12 = _campaignScreen.DebugCloseUpPrompt;
                bool noted = _campaignScreen.DebugDayNoteShown && _campaignScreen.DebugDayNote.Contains($"{bell.Name} is met but needs one more duel today to pay.");
                yield return Both("closeup-forfeit");
                _campaignScreen.Close(); // (not confirmed: the note goes, Close up disarms)
                Report($"12. Close up with {bell.Name} held: asked \"{prompt12}\" (in the note {noted}); the day stayed {day12 == cal.Day}",
                    prompt12 == $"Close up for the day? {bell.Name} is met but needs one more duel today to pay." && noted && cal.Day == day12);

                // ---- 13. The day's 2nd duel pays it: "Accomplishments +100", under accomplish.day ----------------------------------
                int ledger13 = DayLedger(), dp13 = profile.Dp;
                yield return HookWin(beginner, 0);
                var r13 = _scenes.LastResults;
                var last13 = _campaign.LastCareer;
                var row13 = r13?.Earnings.FirstOrDefault(e => e.what == CampaignState.CareerRowLabel) ?? default;
                var cardLines = r13?.Cards?.Where(c => c.Kind == UnlockKind.Accomplishment).SelectMany(c => c.Feats.Select(f => f.line)).ToList() ?? new List<string>();
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Both("results-daily-paid");
                Report($"13. the paying result: row \"{row13.what} +{row13.dp}\" (the count's Dp {last13?.Dp}, DayDp {last13?.DayDp}); accomplish.day +{DayLedger() - ledger13}; wallet {dp13:N0} -> {profile.Dp:N0}; card lines [{string.Join(" | ", cardLines)}]",
                    row13.what == CampaignState.CareerRowLabel && last13 != null && row13.dp == last13.Dp && last13.DayDp == 100 && row13.dp >= 100 && DayLedger() - ledger13 == 100
                    && cardLines.Contains($"Today's challenge: {bell.Name} · +100 DP") && acc.StateOf(profile, cal, bell) == Accomplishments.ChallengeState.Paid);
                yield return OpenScreen();
                var tipPaid = Tip();
                yield return Both("daily-tooltip-paid", ShowTip);
                TermTooltip.Hide();
                Report($"11. the daily chosen at the day's start ({chosen}: \"{natural}\", pinned to {bell.Id}); the tooltip: open \"{Plain(tipOpen)}\" / met \"{Plain(tipHeld)}\" / paid \"{Plain(tipPaid)}\"",
                    chosen && tipOpen.EndsWith(lineOpen) && heldState == Accomplishments.ChallengeState.Held && tipHeld.EndsWith($"{lineOpen} · met, pays after one more duel")
                    && tipPaid.EndsWith($"{lineOpen} · paid"));

                // ---- 14. The Scorebook: TODAY and THIS WEEK ("Weekly challenges start Monday" before the first Monday) ---------------
                IEnumerator Book(string shot, Action<IReadOnlyList<string>> read)
                {
                    _campaignScreen.Close();
                    OpenScorebook(ScorebookFrom.Campaign, ScorebookScreen.TabList);
                    yield return new WaitForSecondsRealtime(0.4f);
                    read(_scorebook.DebugChallengeLines.ToList());
                    yield return Both(shot);
                    _scorebook.Close();
                    yield return Frames(2);
                }
                List<string> before14 = new List<string>();
                yield return Book("scorebook-before-monday", l => before14 = l.ToList());
                bool beforeOk = before14.SequenceEqual(new[]
                {
                    $"TODAY · {GameCalendar.DayName(cal.Weekday)}", $"{bell.Name} | {bell.Text} | 100 DP | Paid", "THIS WEEK", ScorebookScreen.WeekliesLater,
                }) && !cal.WeekliesOpen;
                // To the first Monday (a duel and Close up a day), then 14 counted duels Monday to Thursday, the daily paid each day.
                for (int i = 0; i < 7 && cal.Weekday != 0; i++)
                {
                    if (cal.CloseUpBlocked() != null) HookQuiet();
                    _campaign.CloseUp();
                }
                Pin();
                _campaign.Save();
                bool monday = cal.Weekday == 0 && cal.WeekliesOpen && cal.DuelsThisWeek == 0;
                int paid0 = acc.PaidThisWeek(profile, cal);
                for (int i = 0; i < 14; i++) HookQuiet();
                List<string> week14 = new List<string>();
                yield return Book("scorebook-week", l => week14 = l.ToList());
                var wantWeek = new List<string> { $"TODAY · {GameCalendar.DayName(cal.Weekday)}", $"{bell.Name} | {bell.Text} | 100 DP | Paid",
                    $"THIS WEEK · 14 of 20 duels · {ScorebookScreen.N(acc.PaidThisWeek(profile, cal))} of 1,500 DP" };
                foreach (var w in acc.Weeklies.Where(w => !w.Hidden))
                {
                    var st = acc.StateOf(profile, cal, w);
                    int more = Math.Max(1, cal.WeeklyMin - cal.DuelsThisWeek);
                    wantWeek.Add($"{w.Name} | {w.Text} | {ScorebookScreen.RewardText(w, 0)} | {(st == Accomplishments.ChallengeState.Paid ? "Paid" : st == Accomplishments.ChallengeState.Held ? $"Met, pays after {Words(more)}" : "Open")}");
                }
                Report($"14. the Scorebook before the first Monday [{string.Join(" / ", before14)}]; on {GameCalendar.DayName(cal.Weekday)} of week {cal.Week} (Monday reached {monday}, paid at its start {paid0}) [{string.Join(" / ", week14)}]",
                    beforeOk && monday && paid0 == 0 && cal.DuelsThisWeek == 14 && acc.PaidThisWeek(profile, cal) == 400 && week14.SequenceEqual(wantWeek) && acc.Weeklies.Count == 5);

                // ---- 14b. Held rows reached by results, their counts the check's own; then a weekly paid ---------------------------------
                {
                    var five = acc.Weeklies.FirstOrDefault(x => x.Id == "five-days");
                    HookQuiet();
                    HookQuiet(); // Thursday's 3rd and 4th: the day turns (Opening Bell pinned for Friday)
                    bool fri = cal.Weekday == 4 && cal.DuelsThisWeek == 16 && cal.DuelsToday == 0;
                    HookQuiet(); // Friday's first win: the daily met (held) and the week's 5th win day (Five Good Days met, held)
                    int dailyMore = cal.DailyMin - cal.DuelsToday, weekMore = cal.WeeklyMin - cal.DuelsThisWeek; // 2 - 1, 20 - 17
                    var heldLines = new List<string>();
                    yield return Book("scorebook-held", l => heldLines = l.ToList());
                    string wantDaily = $"{bell.Name} | {bell.Text} | 100 DP | Met, pays after {Words(dailyMore)}";
                    string wantFive = five == null ? "(no five-days)" : $"{five.Name} | {five.Text} | 300 DP | Met, pays after {Words(weekMore)}";
                    for (int i = 0; i < 3; i++) HookQuiet(); // Friday's 2nd to 4th: the 20th counted duel of the week pays it; the day turns
                    int paidWeek = acc.PaidThisWeek(profile, cal);
                    var paidLines = new List<string>();
                    yield return Book("scorebook-weekly-paid", l => paidLines = l.ToList());
                    string wantPaid = five == null ? "(no five-days)" : $"{five.Name} | {five.Text} | 300 DP | Paid";
                    // Mon-Fri dailies 5 x 100, Five Good Days 300: the check's own sum.
                    string wantHeader = "THIS WEEK · 20 of 20 duels · 800 of 1,500 DP";
                    Report($"14b. held by results: Friday {fri}, the daily needs {dailyMore} more, the week {weekMore} more; rows [{string.Join(" / ", heldLines.Where(l => l.Contains("Met,")))}]; "
                           + $"after the 20th duel [{string.Join(" / ", paidLines.Where(l => l.StartsWith("THIS WEEK") || l.Contains("Paid") && five != null && l.StartsWith(five.Name)))}] (paid this week {paidWeek})",
                        five != null && fri && dailyMore == 1 && weekMore == 3 && heldLines.Contains(wantDaily) && heldLines.Contains(wantFive)
                        && wantDaily.EndsWith("Met, pays after one more duel") && wantFive.EndsWith("Met, pays after three more duels")
                        && paidWeek == 800 && paidLines.Contains(wantHeader) && paidLines.Contains(wantPaid));
                }

                // ---- 15. A save and reload between a daily's meet and its pay: still held, paid once --------------------------------
                _campaign.CloseUp();
                Pin();
                _campaign.Save();
                int ledger15 = DayLedger();
                HookQuiet();
                var copy1 = Path.Combine(folder, "daily-held-copy.txt");
                File.Copy(_campaign.SavePath, copy1, overwrite: true);
                bool reload1 = _campaign.DebugLoadSave(copy1);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                var heldAfter = acc.StateOf(profile, cal, bell);
                var daily15 = cal.DailyOffer;
                HookQuiet();
                int pay15 = DayLedger() - ledger15;
                var copy2 = Path.Combine(folder, "daily-paid-copy.txt");
                File.Copy(_campaign.SavePath, copy2, overwrite: true);
                bool reload2 = _campaign.DebugLoadSave(copy2);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                HookQuiet();
                int total15 = DayLedger() - ledger15;
                Report($"15. met, saved and reloaded ({reload1}): the daily \"{daily15}\" {heldAfter}; the 2nd duel paid {pay15}; reloaded again ({reload2}) and a 3rd duel: {total15} in all, now {acc.StateOf(profile, cal, bell)}",
                    reload1 && reload2 && heldAfter == Accomplishments.ChallengeState.Held && daily15 == bell.Id && pay15 == 100 && total15 == 100
                    && acc.StateOf(profile, cal, bell) == Accomplishments.ChallengeState.Paid && cal.DuelsToday == 3);

                // ---- 16. DayStarted -> Career.OnDayStarted, never pinned: a turn by a result, then one by Close up --------------------
                // Each new day: its daily chosen and saved for it (in Offerable, or "-"), the old day's held daily gone, in memory and on
                // disk. The result's turn drops a daily it met itself: its results say so (item: "...the day ended before it could pay.").
                string AfterTurn(int oldDay, string oldHeld, out bool ok)
                {
                    var st = cal.State;
                    var offer = acc.Offerable(cal, m => _campaign.ModeOpen(profile, m)).Select(x => x.Id).ToList();
                    var saved = Profile.Load(_campaign.SavePath);
                    bool mem = cal.Day == oldDay + 1 && st.DailyDay == cal.Day && (st.DailyId == "-" ? offer.Count == 0 : offer.Contains(st.DailyId));
                    bool disk = saved != null && saved.Calendar.Day == cal.Day && saved.Calendar.DailyDay == cal.Day && saved.Calendar.DailyId == st.DailyId;
                    bool gone = !(profile.Career.ChallengeDay == oldDay && profile.Career.DayAccs.ContainsKey(oldHeld))
                                && saved != null && !(saved.Career.ChallengeDay == oldDay && saved.Career.DayAccs.ContainsKey(oldHeld));
                    ok = mem && disk && gone;
                    return $"day {oldDay} -> {cal.Day}: calendardaily {st.DailyDay} {st.DailyId} (offerable [{string.Join(",", offer)}]) {mem}, saved {saved?.Calendar.DailyDay} {saved?.Calendar.DailyId} {disk}, {oldHeld} held on day {oldDay} gone {gone}";
                }
                if (cal.CloseUpBlocked() == null) _campaign.CloseUp(); // (a fresh day to work on)
                // a) A result that meets the daily and ends the day (one time left, as an event's cost leaves it).
                Pin();
                cal.State.Spent = cal.DayTime - 1;
                _campaign.Save();
                int dayA = cal.Day;
                yield return HookWin(beginner, 0);
                var notesA = _scenes.DebugNotes.Select(n => Plain(n)).ToList();
                var lineA = AfterTurn(dayA, bell.Id, out bool okA);
                string wantLost = $"{bell.Name} was met, but the day ended before it could pay.";
                bool lostNoted = notesA.Any(n => n.Contains(wantLost));
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Shot("results-daily-lost-at-turn");
                _scenes.Close();
                // b) Close up with the daily held (met by the day's first win).
                Pin();
                _campaign.Save();
                HookQuiet(pin: false);
                bool heldB = acc.StateOf(profile, cal, bell) == Accomplishments.ChallengeState.Held;
                int dayB = cal.Day;
                _campaign.CloseUp();
                var lineB = AfterTurn(dayB, bell.Id, out bool okB);
                Report($"16. the day's start chooses the daily (never pinned): by a result {lineA} (its notes [{string.Join(" | ", notesA)}]); by Close up (held first {heldB}) {lineB}",
                    okA && lostNoted && heldB && okB);

                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }
    }
}
