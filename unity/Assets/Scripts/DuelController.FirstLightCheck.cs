using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-firstlightcheck &lt;folder&gt;` (absolute; with -mods &lt;a fresh empty folder&gt;, -mute; docs/dev/DAYTIME-SPEC-2026-12-02.md
    /// 12.3): First Light's toss and the Midnight Open's Late gate in the game, on a scratch save. The toss rows play real toss
    /// screens (the check turns its auto toss off for them) and concede each duel; the day's part is set on the save's calendar
    /// between rows, as -calendarcheck does. Lines: "firstlight check: ok/FAIL".
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator FirstLightCheck(string folder)
        {
            int bad = 0, good = 0;
            bool autoToss0 = _autoToss;
            // An exception in the rows stops their coroutine without the app-wide handler seeing it: a FAIL, and quit.
            void Thrown(string message, string stack, LogType type)
            {
                if (type != LogType.Exception || !stack.Contains("FirstLightCheckRows")) return;
                Debug.Log($"firstlight check: FAIL the check stopped on an exception: {message}");
                Application.Quit(1);
            }
            Application.logMessageReceived += Thrown;
            try
            {
                yield return FirstLightCheckRows(folder, ok => { if (ok) good++; else bad++; });
            }
            finally
            {
                Application.logMessageReceived -= Thrown;
                _autoToss = autoToss0;
            }
            Debug.Log($"firstlight check: done ({good} ok, {bad} FAIL)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(bad > 0 ? 1 : 0);
        }

        private IEnumerator FirstLightCheckRows(string folder, Action<bool> tally)
        {
            Directory.CreateDirectory(folder);
            int shots = 0;
            void Report(string what, bool ok) { tally(ok); Debug.Log($"firstlight check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"firstlight-{shots++:00}-{name}.png"));
                yield return Frames(2);
            }
            IEnumerator ReadStory()
            {
                for (float t = Time.realtimeSinceStartup + 60; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
            }
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            string SaveText() => File.Exists(_campaign.SavePath) ? File.ReadAllText(_campaign.SavePath) : "";
            int FlLines(string text, int day) => text.Split('\n').Count(l => l.TrimEnd('\r') == $"calendarfl {day}");
            List<string> TossTexts() => _scenes.GetComponentsInChildren<Text>(false).Select(t => t.text).ToList();
            bool CoinShown() => _scenes.GetComponentsInChildren<RectTransform>(false).Any(rt => rt.name == "Coin");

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

            // ---- A fresh save: every scene seen, no level-ups, DP for the entries and the alley's stakes -------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 400_000);
            profile.Exp = 50_000_000;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            _campaign.Save();
            var cal = _campaign.Calendar;
            var daytime = _campaign.Daytime;
            Report($"0. daytime.txt loads: {daytime.Slots.Count} slots ({string.Join(", ", daytime.Slots.Select(s => $"{s.Name} {s.From}"))}), first-light \"{daytime.FirstLightSlot}\", the calendar {(cal == null ? "off" : "on")}",
                cal != null && !daytime.IsEmpty && daytime.Slots.Count == 4 && daytime.FirstLightSlot == "morning");
            if (cal == null || daytime.IsEmpty) yield break;
            var starter = profile.Deck;
            int firstDay = 3;

            // A day and part of it on the save (as -calendarcheck sets them): past the first day, nothing under way.
            void SetDay(int day, int spent, bool first = false)
            {
                var st = cal.State;
                st.FirstDay = first;
                st.Day = st.SeenDay = day;
                st.Spent = spent;
                st.DuelsToday = spent;
                st.Events.Clear();
                if (st.FirstLightDay != day) st.FirstLightDay = -1;
                _campaign.Save();
            }

            // A circuit match's toss screen: the versus of the Beginner Circuit's first match, Duel!, the toss's buttons.
            IEnumerator CircuitToss()
            {
                _scenes.Close();
                _campaignScreen.Close();
                yield return ReadStory();
                profile.Deck = starter;
                _versusDeck = null;
                ShowVersus(0, 0);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                yield return Frames(2);
                if (_scenes.Buttons.TryGetValue("Duel!", out var duel)) duel();
                yield return Until(() => _scenes.Buttons.ContainsKey("Go first") || _scenes.Buttons.ContainsKey("Continue"), 6);
                yield return Frames(2);
            }
            // The toss answered (Go first, Go second, or the lost toss's Continue), the duel started, conceded, its results closed.
            int turnOne = -1;
            IEnumerator PlayOut(string press)
            {
                turnOne = -1;
                FirstTurnPlayer = -1;
                if (_scenes.Buttons.TryGetValue(press, out var b) || _scenes.Buttons.TryGetValue("Continue", out b) || _scenes.Buttons.TryGetValue("Go first", out b)) b();
                yield return Until(() => FirstTurnPlayer >= 0, 20);
                turnOne = FirstTurnPlayer;
                for (float t = Time.realtimeSinceStartup + 30; Time.realtimeSinceStartup < t && !(_scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue")); )
                {
                    if (_runner != null && !_runner.IsFinished) ConcedeDuel();
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                if (_scenes.Buttons.TryGetValue("Continue", out var next)) next();
                yield return new WaitForSecondsRealtime(0.4f);
                yield return ReadStory();
                _scenes.Close();
                _campaignScreen.Close();
                yield return Frames(2);
            }
            string TossLine(string what) =>
                $"{what}: title \"{TossTexts().FirstOrDefault(t => t == FirstLightTitle || t == "COIN TOSS") ?? "?"}\", kind {LastTossKind}, coin {(CoinShown() ? "shown" : "hidden")}, "
                + $"buttons [{string.Join(", ", _scenes.Buttons.Keys.Where(k => k is "Go first" or "Go second" or "Continue"))}], line 2 \"{LastTossLine2}\"";

            _autoToss = false; // the toss rows play the real screen (a check's auto toss never takes First Light: 4.3)

            // ---- 1. An alley table in the Morning: a normal coin, and today's First Light still unused ------------------------------
            {
                SetDay(firstDay, 0);
                var data = _campaign.AlleyData;
                profile.AlleyOpen = true;
                foreach (var t in data.Tables) profile.AlleyTables[t.Id] = new AlleyTableState { Cleared = true };
                // A deck of yours legal under the Alley list, every card owned (as -alleycheck makes it).
                var legal = Loaners.Adjust(_library.Load(starter), _campaign.AlleyRules.List!, _cardPack!).Deck;
                legal.Side.Clear();
                legal.Name = "First Light Check Alley";
                legal.Campaign = true;
                legal.Notes.Remove("loaner");
                foreach (var g in legal.Main.Concat(legal.Extra).GroupBy(c => Banlist.BaseCode(c, _cardPack!)))
                    for (int k = profile.Collection.Count(g.Key); k < g.Count(); k++)
                        profile.Collection.Insert(new CardCopy { Code = g.Key, Rarity = Rarity.Common, Grade = 8, Id = profile.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                _library.Save(legal);
                profile.Deck = legal.Name;
                _campaign.Save();
                int dumpster = data.IndexOf("dumpster-row");
                bool reached = false;
                string alleyLine = "no toss";
                if (dumpster >= 0 && _campaign.AlleyReady)
                {
                    _versusDeck = legal.Name;
                    ShowAlleyVersus(dumpster, null);
                    yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                    yield return Frames(2);
                    if (_scenes.Buttons.TryGetValue("Duel!", out var duel)) duel();
                    yield return Until(() => _scenes.Buttons.ContainsKey("Go first") || _scenes.Buttons.ContainsKey("Continue"), 6);
                    yield return Frames(2);
                    reached = _scenes.Buttons.ContainsKey("Go first") || _scenes.Buttons.ContainsKey("Continue");
                    alleyLine = reached ? TossLine("the toss") : $"no toss (\"{Plain(_alleyLastNote)}\")";
                }
                var texts = TossTexts();
                bool normal = reached && texts.Contains("COIN TOSS") && !texts.Contains(FirstLightTitle) && CoinShown() && LastTossKind is TossKind.Won or TossKind.Lost;
                bool unused = cal.State.FirstLightDay != cal.Day && FlLines(SaveText(), cal.Day) == 0 && cal.FirstLightOpen;
                Report($"1. an alley table (Dumpster Row) in the Morning, First Light unused: {alleyLine}; First Light still unused {unused}", normal && unused);
                if (reached) yield return PlayOut("Go first");
                profile.Deck = starter;
                _campaign.Save();
            }

            // ---- 2. A Morning circuit match: FIRST LIGHT, no coin, both buttons; calendarfl written as the screen opens -------------
            SetDay(firstDay, 0);
            yield return CircuitToss();
            {
                var texts = TossTexts();
                var save = SaveText();
                bool screen = texts.Contains(FirstLightTitle) && texts.Contains(FirstLightSubtitle) && !texts.Contains("COIN TOSS") && !CoinShown()
                              && _scenes.Buttons.ContainsKey("Go first") && _scenes.Buttons.ContainsKey("Go second") && !_scenes.Buttons.ContainsKey("Continue")
                              && LastTossKind == TossKind.FirstLight && texts.Any(t => t == "You call it!");
                bool written = FlLines(save, firstDay) == 1 && cal.State.FirstLightDay == firstDay;
                yield return Shot("first-light-toss");
                Report($"2. {TossLine("a Morning circuit match")}; the save has \"calendarfl {firstDay}\" at the screen ({FlLines(save, firstDay)} line)", screen && written);
                yield return PlayOut("Go first");
                Report($"2. First Light's Go first: turn 1 is {(turnOne == 0 ? "yours" : turnOne == 1 ? "theirs" : "not started")}", turnOne == 0);
            }

            // ---- 3. Conceded, then a second match the same Morning: a normal coin (the call isn't given back) --------------------
            SetDay(firstDay, 0);
            yield return CircuitToss();
            {
                var texts = TossTexts();
                bool normal = texts.Contains("COIN TOSS") && !texts.Contains(FirstLightTitle) && CoinShown() && LastTossKind is TossKind.Won or TossKind.Lost && LastTossLine2.Length == 0;
                Report($"3. {TossLine("after a concession, a second Morning match")}; calendarfl lines {FlLines(SaveText(), firstDay)}",
                    normal && FlLines(SaveText(), firstDay) == 1);
                yield return PlayOut("Go first");
            }

            // ---- 4. The next Morning: First Light again, and its Go second works -----------------------------------------------
            SetDay(firstDay + 1, 0);
            yield return CircuitToss();
            {
                bool screen = TossTexts().Contains(FirstLightTitle) && LastTossKind == TossKind.FirstLight && _scenes.Buttons.ContainsKey("Go second");
                Report($"4. {TossLine("the next Morning")}", screen && FlLines(SaveText(), firstDay + 1) == 1);
                yield return PlayOut("Go second");
                Report($"4. First Light's Go second: turn 1 is {(turnOne == 0 ? "yours" : turnOne == 1 ? "theirs" : "not started")}", turnOne == 1);
            }

            // ---- 5. An Afternoon with First Light unused: a normal coin with the missed line, once a day ------------------------
            SetDay(firstDay + 2, 1);
            yield return CircuitToss();
            {
                const string missed = "First Light is a morning thing. Tomorrow.";
                var texts = TossTexts();
                bool shown = texts.Contains("COIN TOSS") && CoinShown() && LastTossKind is TossKind.Won or TossKind.Lost && LastTossLine2 == missed && texts.Contains(missed);
                yield return Shot("missed-line-toss");
                Report($"5. {TossLine("an Afternoon, First Light unused")}", shown && cal.State.FirstLightDay != cal.Day);
                yield return PlayOut("Go first");
            }
            SetDay(firstDay + 2, 1);
            yield return CircuitToss();
            {
                Report($"5. {TossLine("a second Afternoon toss the same day")} (the line once a day)",
                    TossTexts().Contains("COIN TOSS") && LastTossLine2.Length == 0 && !TossTexts().Contains("First Light is a morning thing. Tomorrow."));
                yield return PlayOut("Go first");
            }

            // ---- 6. The first day (slots off): no First Light, no missed line ---------------------------------------------------
            SetDay(firstDay + 3, 0, first: true);
            yield return CircuitToss();
            {
                Report($"6. {TossLine("the first day's Morning")}; slots on {cal.SlotsOn}",
                    !cal.SlotsOn && TossTexts().Contains("COIN TOSS") && LastTossKind != TossKind.FirstLight && LastTossLine2.Length == 0 && FlLines(SaveText(), cal.Day) == 0);
                yield return PlayOut("Go first");
            }

            // ---- 6b. A Morning Rematch from the board (the circuit match just played): FIRST LIGHT, taken at the screen -----------
            SetDay(firstDay + 3, 0);
            {
                _scenes.Close();
                _campaignScreen.Close();
                bool circuitLast = _campaignMatch != null;
                _view.DebugRematch();
                yield return Until(() => _scenes.Buttons.ContainsKey("Go first") || _scenes.Buttons.ContainsKey("Continue"), 6);
                yield return Frames(2);
                var texts = TossTexts();
                Report($"6b. {TossLine("a Morning Rematch from the board")} (the last duel a circuit match {circuitLast}); calendarfl lines {FlLines(SaveText(), firstDay + 3)}",
                    circuitLast && texts.Contains(FirstLightTitle) && !CoinShown() && LastTossKind == TossKind.FirstLight && _scenes.Buttons.ContainsKey("Go second")
                    && FlLines(SaveText(), firstDay + 3) == 1);
                yield return PlayOut("Go second");
            }
            _autoToss = true;

            // ---- 7. The Midnight Open in the Morning: the chalkboard row reads the gate; the dialog's Enter is off and refused --------
            int openDay = firstDay + 4;
            SetDay(openDay, 0);
            _scenes.Close();
            int board = _campaignScreen.DebugChalkboard;
            _campaignScreen.DebugShowAlley(board);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return ReadStory();
            var row = _campaignScreen.ChalkboardRows.FirstOrDefault(r => r.kind == Brackets.MidnightKind);
            yield return Shot("chalkboard-morning");
            Report($"7. the chalkboard in the Morning: the Open's row \"{row.label}\" ({(row.open ? "a button" : "no button")}); the gate \"{BracketScreen.NewEntryGate(_campaign, Brackets.MidnightKind)}\"",
                row.kind == Brackets.MidnightKind && row.label == "Late only · in 3 time" && !row.open);
            {
                int dp0 = profile.Dp;
                // (The row has no button now: the dialog is opened as the button would, to prove its own gate.)
                _bracketScreen.ShowAlleyEntry(Brackets.MidnightKind);
                EntryDayCost(CalendarEvents.Bracket(Brackets.MidnightKind));
                yield return new WaitForSecondsRealtime(0.4f);
                var text = _bracketScreen.DebugEntryText;
                bool lineShown = text.Contains("Late only · in 3 time");
                bool enterOff = !_bracketScreen.DebugEntryEnterable;
                yield return Shot("entry-blocked");
                _bracketScreen.DebugEnter();
                yield return new WaitForSecondsRealtime(0.3f);
                Report($"7. its entry dialog in the Morning: the gate's line {(lineShown ? "shown" : "MISSING")}, Enter {(enterOff ? "off" : "on")}, the cost line \"{LastEntryCost}\"; Enter refused "
                       + $"(bracket {(profile.Bracket == null ? "none" : profile.Bracket.Kind)}, DP {dp0:N0} -> {profile.Dp:N0})",
                    lineShown && enterOff && profile.Bracket == null && profile.Dp == dp0);
                _bracketScreen.Close();
            }

            // ---- 8. At Late: the row's Enter, the dialog's cost "Takes 1: ...", Enter works -----------------------------------------
            SetDay(openDay, 3);
            _campaignScreen.DebugShowAlley(board);
            yield return new WaitForSecondsRealtime(0.4f);
            row = _campaignScreen.ChalkboardRows.FirstOrDefault(r => r.kind == Brackets.MidnightKind);
            int entry = Brackets.EntryFor(Brackets.MidnightKind);
            {
                int dp0 = profile.Dp;
                _campaignScreen.DebugChalkboardButton(Brackets.MidnightKind);
                yield return new WaitForSecondsRealtime(0.5f);
                bool dialog = _bracketScreen.EntryOpen && _bracketScreen.DebugEntryEnterable && !_bracketScreen.DebugEntryText.Contains("Late only");
                var cost = LastEntryCost;
                yield return Shot("entry-late");
                _bracketScreen.DebugEnter();
                yield return Until(() => _storyScreen.IsOpen || _bracketScreen.IsOpen, 4);
                yield return ReadStory();
                yield return Until(() => _bracketScreen.IsOpen, 4);
                var open = profile.Bracket;
                Report($"8. at Late: the row \"{row.label}\" ({(row.open ? "a button" : "no button")}); the dialog's Enter on {dialog}, its cost line \"{cost}\"; entered "
                       + $"({open?.Kind ?? "nothing"}, DP {dp0:N0} -> {profile.Dp:N0})",
                    row.open && row.label == $"Enter · {entry:N0}" && dialog && cost.StartsWith("Takes 1") && open?.Kind == Brackets.MidnightKind && dp0 - profile.Dp == entry);
                _bracketScreen.Close();
            }

            // ---- 9. The next Morning: the running Open resumes (never gated) ----------------------------------------------------
            SetDay(openDay + 1, 0);
            {
                _campaignScreen.DebugShowAlley(board);
                yield return new WaitForSecondsRealtime(0.4f);
                row = _campaignScreen.ChalkboardRows.FirstOrDefault(r => r.kind == Brackets.MidnightKind);
                var gate = BracketScreen.NewEntryGate(_campaign, Brackets.MidnightKind);
                _campaignScreen.DebugChalkboardButton(Brackets.MidnightKind);
                yield return Until(() => _bracketScreen.IsOpen, 3);
                Report($"9. the next Morning ({cal.SlotLabel}): the running Open's row \"{row.label}\" ({(row.open ? "a button" : "no button")}), gate {gate ?? "none"}, the bracket screen {(_bracketScreen.IsOpen ? "opens" : "DIDN'T open")}",
                    cal.Spent == 0 && profile.Bracket?.Kind == Brackets.MidnightKind && row.open && row.label.EndsWith("▶") && gate == null && _bracketScreen.IsOpen);
                _bracketScreen.Close();
                _campaignScreen.Close();
            }

            // ---- 10. An old-save fixture: an Open running, no daytime lines, in the Morning: loads, nothing owed, not blocked ------------
            {
                var lines = SaveText().Replace("\r\n", "\n").Split('\n').Where(l => !l.StartsWith("calendarfl")).ToList();
                var fixture = Path.Combine(folder, "old-save-open-running.txt");
                File.WriteAllText(fixture, string.Join("\n", lines));
                var before = Profile.Load(fixture);
                bool loaded = _campaign.DebugLoadSave(fixture);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                var gate = BracketScreen.NewEntryGate(_campaign, Brackets.MidnightKind);
                bool owed = cal.State.Events.ContainsKey(CalendarEvents.Bracket(Brackets.MidnightKind));
                _campaignScreen.DebugShowAlley(_campaignScreen.DebugChalkboard);
                yield return new WaitForSecondsRealtime(0.4f);
                row = _campaignScreen.ChalkboardRows.FirstOrDefault(r => r.kind == Brackets.MidnightKind);
                Report($"10. an old-save fixture with the Open running and no daytime lines loads ({loaded}) in the {cal.SlotLabel}: DP {before?.Dp:N0} -> {profile.Dp:N0}, "
                       + $"an event charged today {owed}, gate {gate ?? "none"}, the row \"{row.label}\"",
                    loaded && before != null && profile.Bracket?.Kind == Brackets.MidnightKind && profile.Dp == before.Dp && !owed && gate == null && cal.Spent == 0
                    && cal.FirstLightOpen && row.open && row.label.EndsWith("▶"));
                _campaignScreen.Close();
            }
        }
    }
}
