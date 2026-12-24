using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-weekendcheck &lt;absolute folder&gt;` (docs/dev/DAYTIME-SPEC-2026-12-02.md 12.3, parts D3 and E3): Gus's Weekend Cup on a
    /// fresh save in its own -mods folder. D3's rows (state, duels' results, the turn, the load): a too-early save (no cup, no
    /// room); the cup's first Saturday plays the "weekend" scene; the entry (DP down by the fee under weekend.entry); the rounds
    /// holding Saturday from entry with no Overtime; a draw replayed, then win, loss, win through the real result branch's record
    /// (event id first, the record, AfterDuel with a Weekend context and the event): standings, into the top four, the pay, two
    /// packs owed, the note's line; Sunday: the semi won, the final lost 1-2: 2nd and the difference, the board; the packs-owed
    /// line at Monday's turn; Collect (price 0, every copy sells for 0: data only, no card view); a Saturday Close up with the
    /// rounds unplayed through REAL press-then-release clicks on Close up and its "Sure?" (the warning, then the forfeit line
    /// in the next note); Overtime bought then the cup entered; the Midnight Open entered on Saturday Late beside the cup; the
    /// cup's warning kept when another holding event's question is the prompt; a quit mid-round and a relaunch through the real
    /// load path ("liveduel weekend 0 ..."): a lost, unplayed round, no time spent, the cup going on; Weekend Table pinned and met
    /// by a Saturday cup win; the board; weekend.txt broken in memory through the load path (no cup, the calendar chip still
    /// there); an old-save fixture without weekend lines (nothing owed, DP as saved, the fixture byte-identical). Then E3's rows
    /// (<c>WeekendCheckScreens</c>, DuelController.WeekendCheck.Screens.cs). Lines "weekend check: ok/FAIL"; quits.
    /// </summary>
    public sealed partial class DuelController
    {
        private int _weekendGood, _weekendBad, _weekendShots;
        /// <summary>
        /// The cup's two ledger kinds as the save writes them ("weekend.entry" spent, "weekend" earned), read by the rows. Named here
        /// as text: the harness's source scan keeps the engine's Ledger names for them out of every Unity file (nothing here moves DP).
        /// </summary>
        private const string EntryKind = "weekend.entry", PayKind = "weekend";
        /// <summary>The finish bonus's kind (JAK-156: paid when round 3 is decided, every round of yours played), as the save writes it.</summary>
        private const string FinishKind = "weekend.finish";

        /// <summary>One row of -weekendcheck (D3's and E3's): "weekend check: ok  ..." / "weekend check: FAIL ...", counted in the final line.</summary>
        private void WeekendReport(string what, bool ok)
        {
            if (ok) _weekendGood++; else _weekendBad++;
            Debug.Log($"weekend check: {(ok ? "ok  " : "FAIL")} {what}");
        }

        /// <summary>A screenshot "weekend-NN-&lt;name&gt;.png" in <paramref name="folder"/>, then the text rule on it.</summary>
        private IEnumerator WeekendShot(string folder, string name)
        {
            yield return new WaitForSecondsRealtime(0.25f);
            yield return new WaitForEndOfFrame();
            var file = $"weekend-{_weekendShots++:00}-{name}";
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, file + ".png"));
            yield return TextRule(file, WeekendReport);
            yield return null;
            yield return null;
        }

        /// <summary>
        /// The calendar's day on the save for a check: <paramref name="weekday"/> through <see cref="CampaignState.WeekdayOverride"/>,
        /// the day moved forward (never back) to the first one at least 3 whose real weekday is that one (so the week counts agree),
        /// not the first day, <paramref name="spent"/> spent. Saved. Don't move the day while an entry runs: use Close up.
        /// </summary>
        private void WeekendFixture(int weekday, int spent)
        {
            CampaignState.WeekdayOverride = weekday;
            var cal = _campaign.Calendar;
            if (cal == null) return;
            var st = cal.State;
            st.FirstDay = false;
            int day = Math.Max(3, st.Day);
            while ((day + st.StartWeekday) % 7 != weekday) day++;
            if (day != st.Day) { st.Day = day; st.SeenDay = day; st.Events.Clear(); st.DuelsToday = 0; }
            st.Spent = spent;
            _campaign.Save();
        }

        /// <summary>A fresh save past the Rookie Cup on a Saturday: every scene seen (the cup's open scene too), 400,000 DP, no entry; saved.</summary>
        private Profile WeekendFreshSave()
        {
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 400_000);
            profile.Exp = 50_000_000;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            var circuits = _campaign.Circuits;
            foreach (var name in new[] { "Beginner Circuit", "Rookie Cup" })
            {
                int i = circuits.All.ToList().FindIndex(c => c.Name == name);
                if (i < 0) continue;
                for (int m = 0; m < circuits.All[i].Matches.Count; m++) if (!profile.HasWon(i, m)) circuits.Record(profile, i, m, 0);
            }
            profile.Seen.Add(WeekendCup.OpenSeen);
            DebugSetDp(profile, 400_000);
            _campaign.Save();
            WeekendFixture(5, 0);
            return profile;
        }

        private IEnumerator WeekendCheck(string folder)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            _weekendGood = _weekendBad = _weekendShots = 0;
            void Thrown(string message, string stack, LogType type)
            {
                if (type != LogType.Exception || !stack.Contains("WeekendCheck")) return;
                Debug.Log($"weekend check: FAIL the check stopped on an exception: {message}");
                Application.Quit(1);
            }
            Application.logMessageReceived += Thrown;
            try
            {
                yield return WeekendCheckRows(folder);
                // E3's rows: the cup's screens, the strip, the editor's notice and their screenshots.
                yield return WeekendCheckScreens(folder);
            }
            finally
            {
                Application.logMessageReceived -= Thrown;
                CampaignState.WeekdayOverride = null;
                Screen.SetResolution(width0, height0, mode0);
            }
            Debug.Log($"weekend check: done ({_weekendGood} ok, {_weekendBad} FAIL)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(_weekendBad > 0 ? 1 : 0);
        }

        private IEnumerator WeekendCheckRows(string folder)
        {
            Directory.CreateDirectory(folder);
            var fixtures = Path.Combine(folder, "fixture");
            Directory.CreateDirectory(fixtures);
            void Report(string what, bool ok) => WeekendReport(what, ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Shot(string name) => WeekendShot(folder, name);
            IEnumerator ReadStory()
            {
                for (float t = Time.realtimeSinceStartup + 60; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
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
                for (int i = 0; i < 12 && !_campaignScreen.IsOpen; i++)
                {
                    if (_scenes.IsOpen && _scenes.Buttons.TryGetValue("Continue", out var next)) next();
                    yield return Frames(3);
                    yield return ReadStory();
                }
                yield return Until(() => _campaignScreen.IsOpen, 4);
                for (float t = Time.realtimeSinceStartup + 4; (_campaignScreen.DebugSlotFading || _campaignScreen.DebugDayChip?.Playing == true) && Time.realtimeSinceStartup < t;) yield return null;
                yield return Frames(2);
            }
            string Sha(string file) { using var sha = SHA256.Create(); using var f = File.OpenRead(file); return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""); }
            string N(int dp) => dp.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            string[] SaveLinesOf(string prefix) => File.ReadAllText(_campaign.SavePath).Replace("\r", "").Split('\n').Where(l => l.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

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

            // ---- 0. weekend.txt loaded after the calendar: the cup on, its two events merged (cost 3 Saturday, 2 Sunday) ----------
            var cup = _campaign.Cup;
            var roundsEv = cup == null ? null : _campaign.Schedule.EventFor(cup.Block.RoundsEventId);
            var cutEv = cup == null ? null : _campaign.Schedule.EventFor(cup.Block.CutEventId);
            Report($"0. weekend.txt: {_campaign.WeekendData.Blocks.Count} block(s), {_campaign.WeekendData.Problems.Count} problem(s), {_campaign.WeekendData.Notes.Count} note(s); the calendar {(_campaign.Schedule.IsEmpty ? "off" : "on")}; "
                   + $"cup {cup?.Block.Id ?? "none"} with {cup?.Block.Divisions.Count} rooms; rounds event cost {roundsEv?.Cost} days [{string.Join(",", roundsEv?.Days ?? Array.Empty<int>())}] from entry {roundsEv?.HoldsFromEntry}; "
                   + $"cut cost {cutEv?.Cost} days [{string.Join(",", cutEv?.Days ?? Array.Empty<int>())}]; Tournament shelf {(_campaign.Tournament == null ? "none" : _campaign.Tournament.Sets.Count + " sets")}",
                cup != null && !_campaign.Schedule.IsEmpty && _campaign.WeekendData.Problems.Count == 0 && cup.Block.Divisions.Count == 8
                && roundsEv != null && roundsEv.Cost == 3 && roundsEv.Days.SequenceEqual(new[] { 5 }) && roundsEv.HoldsFromEntry && !roundsEv.Resumes
                && cutEv != null && cutEv.Cost == 2 && cutEv.Days.SequenceEqual(new[] { 6 }) && cutEv.HoldsFromEntry);
            if (cup == null || _campaign.Schedule.IsEmpty) yield break;
            var block = cup.Block;

            // ---- 1. A too-early save (before the Rookie Cup), a Saturday: no cup, no room, no scene --------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 400_000);
            profile.Exp = 50_000_000;
            foreach (var sc in _story.Scenes.Where(s => s.Id != WeekendCup.StoryEvent && s.Id != WeekendCup.TitleEvent)) Story.MarkSeen(profile, sc);
            _campaign.Save();
            // Stage 2 off for the pay rows (a daily or weekly paying DP would sit in the same results); row 13 turns it on.
            _campaign.DebugSchedule("nochallenges");
            var circuits = _campaign.Circuits;
            int beginner = circuits.All.ToList().FindIndex(c => c.Name == "Beginner Circuit");
            int rookie = circuits.All.ToList().FindIndex(c => c.Name == block.Opens);
            for (int m = 0; beginner >= 0 && m < circuits.All[beginner].Matches.Count; m++) circuits.Record(profile, beginner, m, 0);
            WeekendFixture(5, 0);
            var cal = _campaign.Calendar!;
            {
                var copy = Path.Combine(fixtures, "too-early.txt");
                File.Copy(_campaign.SavePath, copy, true);
                _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                var why = _campaign.CupEnterBlocked(block.Divisions[0], profile.Deck);
                Report($"1. a too-early save (Beginner Circuit cleared, {block.Opens} not), a Saturday (day {cal.Day}): cup open {_campaign.CupOpen}, rooms {_campaign.CupDivisions().Count}, shown today {_campaign.CupShownToday()}, "
                       + $"Enter blocked \"{why}\", scene queued {_campaign.AlleyNoticeEvents.Contains(WeekendCup.StoryEvent)}, seen {WeekendCup.OpenSeen} {profile.Seen.Contains(WeekendCup.OpenSeen)}",
                    cal.Weekday == 5 && !cal.FirstDay && !_campaign.CupOpen && _campaign.CupDivisions().Count == 0 && !_campaign.CupShownToday()
                    && why == $"Gus's {block.Name} opens after you clear the {block.Opens}." && !_campaign.AlleyNoticeEvents.Contains(WeekendCup.StoryEvent) && !profile.Seen.Contains(WeekendCup.OpenSeen));
            }

            // ---- 2. The cup's first Saturday: the "weekend" scene plays on the campaign screen, once ------------------------------
            {
                for (int m = 0; rookie >= 0 && m < circuits.All[rookie].Matches.Count; m++) circuits.Record(profile, rookie, m, 0);
                _campaign.Save();
                var copy = Path.Combine(fixtures, "first-saturday.txt");
                File.Copy(_campaign.SavePath, copy, true);
                _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                bool queued = _campaign.AlleyNoticeEvents.Contains(WeekendCup.StoryEvent);
                _scenes.Close();
                _campaignScreen.Close();
                _campaignScreen.Open();
                yield return Frames(3);
                bool playing = _storyScreen.IsOpen;
                if (playing) yield return Shot("first-saturday-scene");
                yield return OpenScreen();
                bool seenScene = profile.Seen.Contains(WeekendCup.StoryEvent);
                // A second show and a reload: never again.
                File.Copy(_campaign.SavePath, copy, true);
                _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                bool again = _campaign.AlleyNoticeEvents.Contains(WeekendCup.StoryEvent);
                yield return OpenScreen();
                yield return Shot("first-saturday-strip");
                Report($"2. {block.Opens} cleared, a Saturday: cup open {_campaign.CupOpen}, rooms [{string.Join(", ", _campaign.CupDivisions().Select(d => d.Name))}]; the scene queued at load {queued}, playing on the screen {playing}, seen after {seenScene}, "
                       + $"{WeekendCup.OpenSeen} {profile.Seen.Contains(WeekendCup.OpenSeen)}; queued again after a reload {again}",
                    _campaign.CupOpen && _campaign.CupDivisions().Count >= 1 && _campaign.CupDivisions()[0].Id == "beginner" && queued && playing && seenScene
                    && profile.Seen.Contains(WeekendCup.OpenSeen) && !again);
            }

            // ---- 3. Enter the Beginner room with your deck: DP down by the fee under weekend.entry; round 1 paired ----------------
            DebugSetDp(profile, 400_000);
            _campaign.Save();
            var room = _campaign.CupDivisions()[0];
            var deck = profile.Deck;
            WeekendEntry? entry;
            int week1;
            {
                int dp0 = profile.Dp, spent0 = profile.DpSpent.GetValueOrDefault(EntryKind);
                var preview = _campaign.CupRoom(room).Select(s => s.Character + "/" + s.Deck).ToList();
                var problem = _campaign.CupDeckProblem(room, deck);
                var cost = _campaign.CupCostText();
                entry = _campaign.EnterCup(room, deck);
                week1 = _campaign.CupWeek;
                var seated = entry?.Seats.Skip(1).Select(s => s.Character + "/" + s.Deck).ToList() ?? new List<string>();
                var again = _campaign.CupEnterBlocked(room, deck);
                Report($"3. entered the {room.Name} with \"{deck}\" (legal: {problem ?? "yes"}): entry {(entry == null ? "REFUSED " + _campaign.CupEnterBlocked(room, deck) : "made")}, DP {N(dp0)} -> {N(profile.Dp)}, {EntryKind} +{N(profile.DpSpent.GetValueOrDefault(EntryKind) - spent0)}; "
                       + $"seats {entry?.Seats.Length}, the preview = the room {preview.SequenceEqual(seated)}; round 1 tables {entry?.Rounds.TablesIn(0).Count()}; prize set {entry?.PrizeSet}; cost line \"{cost}\"; "
                       + $"a second entry: \"{again}\"; save lines weekend {SaveLinesOf("weekend ").Length}, weekendseat {SaveLinesOf("weekendseat ").Length}",
                    entry != null && problem == null && dp0 - profile.Dp == room.Entry && profile.DpSpent.GetValueOrDefault(EntryKind) - spent0 == room.Entry && entry.Seats.Length == 8
                    && preview.SequenceEqual(seated) && entry.Rounds.TablesIn(0).Count() == 4 && entry.PrizeSet.Length > 0 && cost == "Takes 3 of today's 4"
                    && again == "One entry a week" && SaveLinesOf("weekend ").Length == 1 && SaveLinesOf("weekendseat ").Length == 8);
                if (entry == null) yield break;
            }

            // ---- 4. The rounds hold Saturday from entry, no duel played: no Overtime at Late, Close up warns --------------------
            {
                cal.State.Spent = 3; // Late
                _campaign.Save();
                yield return OpenScreen();
                bool shown = _campaignScreen.DebugOvertimeShown;
                var why = _campaign.OvertimeBlocked();
                var holding = cal.HoldingName;
                var forfeit = _campaign.CloseUpForfeit();
                var prompt = cal.CloseUpPrompt();
                yield return Shot("held-from-entry-late");
                Report($"4. entered, no duel yet, Late: holding \"{holding}\" ({cal.Holding}); Overtime shown {shown}, blocked \"{why}\"; Close up asks \"{prompt}\" + \"{forfeit}\"",
                    cal.Holding && !shown && why != null && prompt == $"The {block.Name}'s rounds are Saturday only. Close up anyway?"
                    && forfeit != null && forfeit.StartsWith("Your unplayed rounds count as losses."));
                cal.State.Spent = 0;
                _campaign.Save();
            }

            // ---- 5. A draw replayed; then win, loss, win through the result's record with contexts --------------------------------
            {
                int earned0 = profile.DpEarned.GetValueOrDefault(PayKind), spent0 = cal.Spent, finish0 = profile.DpEarned.GetValueOrDefault(FinishKind);
                var draw = WeekendHookResult(2);
                var drawEvent = _lastCupResult?.dayEvent;
                bool replay = draw != null && draw.Replay && _campaign.CupCurrentMatch == 0;
                int spentAfterDraw = cal.Spent;
                var r1 = WeekendHookResult(0);
                var ctx1 = _campaign.DebugLastContext;
                var news1 = _campaign.CupNews;
                var standings1 = _campaign.CupStandings();
                var r2 = WeekendHookResult(1);
                var r3 = WeekendHookResult(0);
                var ctx3 = _campaign.DebugLastContext;
                var e = _campaign.CupEntry!;
                int you = CampaignState.YouSeat(e);
                var news3 = _campaign.CupNews ?? "";
                int paid = profile.DpEarned.GetValueOrDefault(PayKind) - earned0;
                var standings = _campaign.CupStandings();
                int rank = standings.FirstOrDefault(s => s.Seat == you)?.Rank ?? -1;
                // The finish bonus at 2-1 (JAK-156), all three rounds played: under weekend.finish, never under weekend. The note's
                // "+X DP" is the placement alone, and the bonus is its own sentence.
                int finishPaid = profile.DpEarned.GetValueOrDefault(FinishKind) - finish0, finishWant = WeekendCup.FinishFor(room, 2);
                var wantLine = $"Weekend Cup: 2-1. Into Sunday's top four. +{N(room.Pay[2])} DP. Finish bonus +{N(finishWant)} DP (all three rounds played). {CampaignState.Packs(room.Packs[2])} at the counter.";
                Report($"5. a draw: replay {replay} (event \"{drawEvent}\", spent {spent0} -> {spentAfterDraw}); round 1 won: news \"{news1}\", standings 1-0 at rank {standings1.FirstOrDefault(s => s.Seat == you)?.Rank}; "
                       + $"round 2 lost, round 3 won: record {e.Rounds.WinsOf(you)}-{e.Rounds.LossesOf(you)}, rank {rank}, made the cut {r3?.MadeCut}, cut built {e.Cut != null} (your slot {e.Cut?.YourSlot}); "
                       + $"{PayKind} +{N(paid)} (want {N(room.Pay[2])}), owed {profile.Weekend.Owed.Count} (want {room.Packs[2]}); spent {cal.Spent} (once: {spent0 + 3}); "
                       + $"contexts {ctx1?.Mode}/{ctx1?.End}/{ctx1?.Winner} and {ctx3?.Mode}/{ctx3?.Winner}, event \"{_lastCupResult?.dayEvent}\"; note \"{news3}\"",
                    replay && drawEvent == block.RoundsEventId && r1 != null && r2 != null && r3 != null && news1 != null && news1.Contains("Weekend Cup: 1-0 after round 1. Round 2 is next.")
                    && e.Rounds.Done && e.Rounds.WinsOf(you) == 2 && e.Rounds.LossesOf(you) == 1 && r3.MadeCut && e.Cut != null && e.Cut.YourSlot >= 0 && rank >= 1 && rank <= 4
                    && paid == room.Pay[2] && profile.Weekend.Owed.Count == room.Packs[2] && cal.Spent == spent0 + 3
                    && ctx1 != null && ctx1.Mode == CareerMode.Weekend && ctx1.Winner == 0 && ctx3 != null && ctx3.Mode == CareerMode.Weekend
                    && _lastCupResult?.dayEvent == block.RoundsEventId && news3.Contains(wantLine) && !cal.Holding);
                yield return OpenScreen();
                yield return Shot("after-round-3");
                var summary3 = r3?.Reward.Summary ?? "";
                var wantPart = $"Finish bonus +{N(finishWant)} DP (all three rounds played)";
                Report($"5f. 2-1, all three rounds played: the finish bonus ({room.Name}'s list [{string.Join(",", room.Finish)}]) {FinishKind} +{N(finishPaid)} (want {N(finishWant)}), {PayKind} +{N(paid)} (placement only); "
                       + $"the entry's PaidFinish {e.PaidFinish}, news Finish {r3?.Paid?.Finish}; the result's summary \"{summary3}\" names it {summary3.Contains(wantPart)}",
                    room.Finish.Length == e.Rounds.Rounds + 1 && finishWant > 0 && finishPaid == finishWant && paid == room.Pay[2] && e.PaidFinish == finishWant
                    && r3?.Paid?.Finish == finishWant && summary3.Contains(wantPart) && !summary3.Contains($"+{N(room.Pay[2] + finishWant)} DP"));
            }

            // ---- 5c. The finish bonus's catch-up (JAK-156, decision W6): an old save's Saturday, done 2-1 and all played, with a
            // two-number "weekendpaid" line and no weekend.finish, loaded later. Sunday: paid at the load, its own note line. Monday:
            // the same load also settles the unplayed semi, and the bonus stays out of that line. The real save is put back after.
            {
                var backup = Path.Combine(fixtures, "after-round-3.txt");
                _campaign.Save();
                File.Copy(_campaign.SavePath, backup, true);
                int finishWant = WeekendCup.FinishFor(room, 2);
                var catchLine = $"Weekend Cup: finish bonus +{N(finishWant)} DP (all three rounds played).";
                string OldSave(int days, string name)
                {
                    // The day moved on (the chip's day seen with it, so the note is the cup's own), then the line written as before JAK-156.
                    var st = cal.State;
                    int day0 = st.Day, seen0 = st.SeenDay;
                    st.Day = day0 + days;
                    st.SeenDay = seen0 + days;
                    _campaign.Save();
                    st.Day = day0;
                    st.SeenDay = seen0;
                    var lines = File.ReadAllText(_campaign.SavePath).Replace("\r", "").Split('\n').ToList();
                    File.Copy(backup, _campaign.SavePath, true);
                    int finishDp = profile.DpEarned.GetValueOrDefault(FinishKind);
                    for (int i = 0; i < lines.Count; i++)
                    {
                        var parts = lines[i].Split(' ');
                        if (parts[0] == "weekendpaid" && parts.Length >= 4) lines[i] = string.Join(" ", parts.Take(3));
                        else if (parts[0] == "dp" && parts.Length == 2 && int.TryParse(parts[1], out var dp)) lines[i] = $"dp {dp - finishDp}";
                    }
                    lines.RemoveAll(l => l.StartsWith($"earned {FinishKind} ", StringComparison.Ordinal));
                    var path = Path.Combine(fixtures, name);
                    File.WriteAllText(path, string.Join("\n", lines));
                    return path;
                }
                var sunday = OldSave(1, "catch-up-sunday.txt");
                var monday = OldSave(2, "catch-up-monday.txt");
                var paidLine = File.ReadAllText(sunday).Split('\n').FirstOrDefault(l => l.StartsWith("weekendpaid ", StringComparison.Ordinal)) ?? "";

                var old = Profile.Load(sunday);
                _campaignScreen.Close();
                _campaign.TakeCupNews();
                CampaignState.WeekdayOverride = 6;
                bool loaded = _campaign.DebugLoadSave(sunday);
                var p1 = _campaign.Profile!;
                var e1 = _campaign.CupEntry;
                var note1 = _campaign.CupNews ?? "";
                int up1 = p1.Dp - (old?.Dp ?? 0), fin1 = p1.DpEarned.GetValueOrDefault(FinishKind) - (old?.DpEarned.GetValueOrDefault(FinishKind) ?? 0);
                int pay1 = p1.DpEarned.GetValueOrDefault(PayKind) - (old?.DpEarned.GetValueOrDefault(PayKind) ?? 0);
                yield return OpenScreen();
                yield return Shot("catch-up-sunday-note");
                Report($"5c. the catch-up, an old save (\"{paidLine}\", no {FinishKind}) loaded on Sunday ({loaded}): DP +{N(up1)}, {FinishKind} +{N(fin1)}, {PayKind} +{N(pay1)} (want {N(finishWant)}, {N(finishWant)}, 0); "
                       + $"PaidFinish {e1?.PaidFinish}, the cut still to play {e1?.Cut != null && !e1.Cut.Done}; note \"{note1}\"",
                    loaded && old != null && old.Weekend.Entry != null && old.Weekend.Entry.PaidFinish == 0 && paidLine.Split(' ').Length == 3
                    && finishWant > 0 && up1 == finishWant && fin1 == finishWant && pay1 == 0 && e1 != null && e1.PaidFinish == finishWant && e1.Cut != null && !e1.Cut.Done
                    && note1.Contains(catchLine) && !note1.Contains($"+{N(room.Pay[2] + finishWant)} DP"));

                var oldM = Profile.Load(monday);
                _campaignScreen.Close();
                _campaign.TakeCupNews();
                CampaignState.WeekdayOverride = 0;
                bool loadedM = _campaign.DebugLoadSave(monday);
                var p2 = _campaign.Profile!;
                var note2 = _campaign.CupNews ?? "";
                int up2 = p2.Dp - (oldM?.Dp ?? 0), fin2 = p2.DpEarned.GetValueOrDefault(FinishKind) - (oldM?.DpEarned.GetValueOrDefault(FinishKind) ?? 0);
                int pay2 = p2.DpEarned.GetValueOrDefault(PayKind) - (oldM?.DpEarned.GetValueOrDefault(PayKind) ?? 0);
                yield return OpenScreen();
                yield return Shot("catch-up-monday-note");
                Report($"5d. the catch-up loaded on Monday ({loadedM}), the unplayed semi settled the same load: DP +{N(up2)}, {FinishKind} +{N(fin2)}, {PayKind} +{N(pay2)} (want {N(finishWant)}, {N(finishWant)}, 0); note \"{note2}\"",
                    loadedM && oldM != null && up2 == finishWant && fin2 == finishWant && pay2 == 0 && note2.Contains(catchLine)
                    && note2.Contains("Weekend Cup: you didn't play Sunday. You keep 3rd-4th.") && !note2.Contains("DP more"));

                // The real save back, as row 5 left it (Saturday).
                _campaignScreen.Close();
                _campaign.TakeCupNews();
                CampaignState.WeekdayOverride = 5;
                _campaign.DebugLoadSave(backup);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                Report($"5e. the save after round 3 put back: day {cal.Day}, weekday {cal.Weekday}, PaidFinish {_campaign.CupEntry?.PaidFinish}, {FinishKind} {profile.DpEarned.GetValueOrDefault(FinishKind)}",
                    cal.Weekday == 5 && _campaign.CupEntry?.PaidFinish == finishWant && profile.DpEarned.GetValueOrDefault(FinishKind) == finishWant && _campaign.CupEntry?.Cut is Bracket cut5 && !cut5.Done && cut5.YourSlot >= 0);
            }

            // ---- 6. Sunday: the semi won, the final lost 1-2: 2nd, the difference paid, one more pack, the board ------------------
            {
                int earned0 = profile.DpEarned.GetValueOrDefault(PayKind), owed0 = profile.Weekend.Owed.Count;
                cal.State.Spent = Math.Max(1, cal.State.Spent);
                CampaignState.WeekdayOverride = 6;
                bool closed = _campaign.CloseUp();
                cal = _campaign.Calendar!;
                _campaign.TakeCupNews();
                var next = _campaign.CupNext();
                int spent0 = cal.Spent;
                var semi = WeekendHookResult(0);
                var semiEvent = _lastCupResult?.dayEvent;
                var g1 = WeekendHookResult(0);
                var g2 = WeekendHookResult(1);
                var g3 = WeekendHookResult(1);
                var e = profile.Weekend.Entry!;
                int paid = profile.DpEarned.GetValueOrDefault(PayKind) - earned0;
                var board = profile.Weekend.Board.LastOrDefault();
                var news = _campaign.CupNews ?? "";
                Report($"6. Sunday (closed up {closed}, day {cal.Day}, weekday {cal.Weekday}): next {(next == null ? "none" : $"match {next.Value.match} (cut {next.Value.cut})")}; semi won (event \"{semiEvent}\", through {semi != null && !semi.Out}); "
                       + $"final game 1 won (next game {g1?.NextGame}), games 2 and 3 lost: out {g3?.Out} at {g3?.Placement} ({_campaign.CupPlaceText(g3?.Placement ?? -1)}); {PayKind} +{N(paid)} (want {N(room.Pay[1] - room.Pay[2])}); "
                       + $"owed {owed0} -> {profile.Weekend.Owed.Count} (want {room.Packs[1]}); spent {spent0} -> {cal.Spent}; board \"week {board.week} {board.division} {board.placement} {board.champion}\"; note \"{news}\"",
                    closed && next != null && next.Value.cut && semi != null && !semi.Out && semiEvent == block.CutEventId && g1 != null && g1.NextGame && g2 != null && g2.NextGame
                    && g3 != null && g3.Out && g3.Placement == 1 && paid == room.Pay[1] - room.Pay[2] && profile.Weekend.Owed.Count == room.Packs[1] && cal.Spent == spent0 + block.CutCost
                    && board.week == week1 && board.division == room.Id && board.placement == 1 && board.champion != BracketEntrant.YouId
                    && news.Contains($"Weekend Cup: final lost 1-2. 2nd: +{N(room.Pay[1] - room.Pay[2])} DP more, {room.Packs[1] - room.Packs[2]} more Tournament Pack at the counter."));
            }

            // ---- 7. Monday's turn: the packs-owed line; Collect opens them at price 0, every copy sells for 0 ----------------------
            {
                cal.State.Spent = Math.Max(1, cal.State.Spent);
                CampaignState.WeekdayOverride = 0;
                _campaign.CloseUp();
                cal = _campaign.Calendar!;
                var news = _campaign.CupNews ?? "";
                bool shown = _campaign.CupShownToday();
                bool entryGone = profile.Weekend.Entry == null;
                int owed = profile.Weekend.Owed.Count, collectable = _campaign.CupCollectable;
                int maxId0 = profile.Collection.All.Any() ? profile.Collection.All.Max(c => c.Id) : 0;
                int dp0 = profile.Dp;
                var opened = _campaign.CollectCupPacks();
                var sets = _campaign.LastCollectedSets;
                var pulled = opened.SelectMany(p => p).ToList();
                var added = profile.Collection.All.Where(c => c.Id > maxId0).ToList();
                bool free = added.All(c => c.Paid == 0) && added.All(c => profile.Collection.SellPrice(c) == 0);
                Report($"7. Monday (day {cal.Day}): note \"{news}\"; button shown {shown}; the finished entry dropped {entryGone}; owed {owed} ({collectable} collectable) -> collected {opened.Count} packs "
                       + $"({string.Join(", ", sets.Select(s => s.Info.Name).Distinct())}), {pulled.Count} pulls, {added.Count} copies added, all Paid 0 and selling for 0 {free}; DP {N(dp0)} -> {N(profile.Dp)}; owed now {profile.Weekend.Owed.Count}, weekendowed lines {SaveLinesOf("weekendowed ").Length}",
                    news.Contains($"Weekend Cup: {CampaignState.Packs(owed)} are still at the counter. The Weekend Cup button opens them.") && shown && entryGone
                    && owed == room.Packs[1] && collectable == owed && opened.Count == owed && sets.Count == owed && pulled.Count > 0 && added.Count > 0 && free
                    && profile.Dp == dp0 && profile.Weekend.Owed.Count == 0 && SaveLinesOf("weekendowed ").Length == 0);
            }

            // A day on: Close up from today's weekday to the next (real weekday kept in step), Spent 1 first.
            void Advance()
            {
                var c = _campaign.Calendar!;
                c.State.Spent = Math.Max(1, c.State.Spent);
                CampaignState.WeekdayOverride = (c.State.Day + 1 + c.State.StartWeekday) % 7;
                _campaign.CloseUp();
            }
            void ToWeekday(int weekday)
            {
                for (int guard = 0; guard < 8 && (_campaign.Calendar!.State.Day + _campaign.Calendar.State.StartWeekday) % 7 != weekday; guard++) Advance();
                WeekendFixture(weekday, 0);
            }

            // ---- 8. Week 2: a Saturday Close up with the rounds unplayed, through REAL clicks: the warning, then the forfeits --------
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
            string CuLabel() => GameObject.Find("CloseUpButton")?.GetComponentInChildren<Text>()?.text ?? "";
            try
            {
                ToWeekday(5);
                cal = _campaign.Calendar!;
                {
                    var e2 = _campaign.EnterCup(room, deck);
                    cal.State.Spent = 1; // (a single duel earlier today: Close up is offered)
                    _campaign.Save();
                    int day0 = cal.Day, earned0 = profile.DpEarned.GetValueOrDefault(PayKind), owed0 = profile.Weekend.Owed.Count;
                    int finish0 = profile.DpEarned.GetValueOrDefault(FinishKind);
                    yield return OpenScreen();
                    var at = _campaignScreen.DebugCloseUpOnScreen;
                    yield return Click(at);
                    var asked = _campaignScreen.DebugCloseUpPrompt;
                    bool armed = CuLabel() == "Sure?" && _campaignScreen.DebugDayNoteShown && cal.Day == day0;
                    var note0 = _campaignScreen.DebugDayNote;
                    yield return Shot("closeup-rounds-unplayed");
                    yield return Click(_campaignScreen.DebugCloseUpOnScreen);
                    yield return Frames(3);
                    cal = _campaign.Calendar!;
                    yield return Until(() => _campaignScreen.DebugDayNoteShown, 2);
                    var note1 = _campaignScreen.DebugDayNote;
                    var e = profile.Weekend.Entry;
                    int you = e == null ? 0 : CampaignState.YouSeat(e);
                    var mine = e?.Rounds.Tables.Where(t => t.Has(you)).ToList() ?? new List<SwissTable>();
                    var board = profile.Weekend.Board.LastOrDefault();
                    yield return Shot("closeup-forfeits-note");
                    var want = $"The {block.Name}'s rounds are Saturday only. Close up anyway? Your unplayed rounds count as losses.";
                    Report($"8. week 2, entered (made {e2 != null}), no duel: a real click on Close up (at {at}) asks \"{asked}\" (armed {armed}, note \"{note0}\"); a real click on \"Sure?\": day {day0} -> {cal.Day}; "
                           + $"rounds {string.Join(",", mine.Select(t => $"{(t.Winner == you ? "W" : "L")}{(t.Played ? "p" : "")}"))}, {PayKind} +{N(profile.DpEarned.GetValueOrDefault(PayKind) - earned0)}, owed {owed0} -> {profile.Weekend.Owed.Count}; "
                           + $"board \"{board.week} {board.division} {board.placement} {board.champion}\"; the next note \"{note1}\"",
                        e2 != null && at != null && asked.StartsWith(want) && armed && note0.StartsWith(want) && cal.Day == day0 + 1 && mine.Count == 3 && mine.All(t => t.Winner != you && !t.Played)
                        && profile.DpEarned.GetValueOrDefault(PayKind) == earned0 && profile.Weekend.Owed.Count == owed0 && board.placement == 4
                        && note1.Contains("Weekend Cup: your unplayed rounds were lost. 0-3: 8th."));
                    Report($"8f. the rounds lost to Close up pay no finish bonus: {FinishKind} +{N(profile.DpEarned.GetValueOrDefault(FinishKind) - finish0)}, PaidFinish {e?.PaidFinish}, alive {(e != null && cup.FinishAlive(e))}",
                        e != null && profile.DpEarned.GetValueOrDefault(FinishKind) == finish0 && e.PaidFinish == 0 && !cup.FinishAlive(e) && room.Finish.Length > 0);
                }

                // ---- 9. Week 3, Saturday Late: Overtime bought first, then the cup entered: it holds; Overtime gone; DayTime 5 ------
                ToWeekday(5);
                cal = _campaign.Calendar!;
                cal.State.Spent = 3;
                _campaign.Save();
                {
                    bool bought = _campaign.BuyOvertime();
                    int dayTime = cal.DayTime;
                    var e3 = _campaign.EnterCup(room, deck);
                    yield return OpenScreen();
                    bool shown = _campaignScreen.DebugOvertimeShown;
                    var why = _campaign.OvertimeBlocked();
                    var cost = _campaign.CupCostText();
                    Report($"9. week 3, Saturday Late: Overtime bought {bought} (day-time {dayTime}), then entered {(e3 != null)}: holding {cal.Holding} (\"{cal.HoldingName}\"), day-time {cal.DayTime}, Overtime shown {shown} (\"{why}\"); cost line \"{cost}\"",
                        bought && dayTime == 5 && e3 != null && cal.Holding && cal.DayTime == 5 && !shown && why != null);
                }

                // ---- 10. The Midnight Open entered on Saturday Late while in the cup (the cup is not Profile.Bracket) ----------------
                {
                    var data = _campaign.AlleyData;
                    profile.AlleyOpen = true;
                    foreach (var t in data.Tables) profile.AlleyTables[t.Id] = new AlleyTableState { Cleared = true };
                    var legal = Loaners.Adjust(_library.Load(deck), _campaign.AlleyRules.List!, _cardPack!).Deck;
                    legal.Side.Clear();
                    legal.Name = "Weekend Check Alley";
                    legal.Campaign = true;
                    legal.Notes.Remove("loaner");
                    foreach (var g in legal.Main.Concat(legal.Extra).GroupBy(c => Banlist.BaseCode(c, _cardPack!)))
                        for (int k = profile.Collection.Count(g.Key); k < g.Count(); k++)
                            profile.Collection.Insert(new CardCopy { Code = g.Key, Rarity = Rarity.Common, Grade = 8, Id = profile.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                    _library.Save(legal);
                    profile.Deck = legal.Name;
                    _campaign.Save();
                    int dp0 = profile.Dp;
                    _campaignScreen.Close();
                    _campaignScreen.DebugShowAlley(_campaignScreen.DebugChalkboard);
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return ReadStory();
                    _campaignScreen.DebugChalkboardButton(Brackets.MidnightKind);
                    yield return new WaitForSecondsRealtime(0.5f);
                    bool enterable = _bracketScreen.EntryOpen && _bracketScreen.DebugEntryEnterable;
                    _bracketScreen.DebugEnter();
                    yield return Until(() => _storyScreen.IsOpen || _bracketScreen.IsOpen, 4);
                    yield return ReadStory();
                    yield return Until(() => _bracketScreen.IsOpen, 4);
                    var open = profile.Bracket;
                    _bracketScreen.Close();
                    profile.Deck = deck;
                    _campaign.Save();
                    Report($"10. Saturday Late, in the cup: the Open's entry dialog enterable {enterable}; entered {open?.Kind ?? "nothing"} (DP {N(dp0)} -> {N(profile.Dp)}); the cup entry kept {(_campaign.CupEntry != null)}, its match {_campaign.CupCurrentMatch}, shown today {_campaign.CupShownToday()}",
                        enterable && open?.Kind == Brackets.MidnightKind && dp0 - profile.Dp == Brackets.EntryFor(Brackets.MidnightKind) && _campaign.CupEntry != null && _campaign.CupCurrentMatch == 0 && _campaign.CupShownToday());
                }

                // ---- 11. Two events hold the day (the Open's question is the prompt): the cup's warning is still there -------------
                {
                    var openId = CalendarEvents.Bracket(Brackets.MidnightKind);
                    cal.State.Events[openId] = new CalendarEventDay { Day = cal.Day, Duels = 1 }; // (a duel of the Open played today)
                    _campaign.Save();
                    yield return OpenScreen();
                    int day0 = cal.Day;
                    yield return Click(_campaignScreen.DebugCloseUpOnScreen);
                    var asked = _campaignScreen.DebugCloseUpPrompt;
                    var prompt = cal.CloseUpPrompt() ?? "";
                    var cupQ = $"The {block.Name}'s rounds are Saturday only. Close up anyway?";
                    yield return Shot("closeup-two-holders");
                    yield return Click(_campaignScreen.DebugNoteOnScreen);
                    bool disarmed = CuLabel() == "Close up" && cal.Day == day0;
                    Report($"11. the Open and the cup both hold the day: the prompt's question \"{prompt}\"; Close up asked \"{asked}\"; the cup's question and clause in it {asked.Contains(cupQ + " Your unplayed rounds count as losses.")}; disarmed {disarmed}",
                        !prompt.Contains(cupQ) && asked.StartsWith(prompt) && asked.Contains(cupQ + " Your unplayed rounds count as losses.") && disarmed);
                    cal.State.Events.Remove(openId);
                    _campaign.Save();
                }

                // ---- 12. Quit mid-round, relaunch (the real load path, a "liveduel weekend 0" line): a lost round, no time spent ---
                {
                    uint duelSeed = cup.StartYours(profile);
                    profile.LiveDuel = new LiveDuel { Kind = LiveDuels.Weekend, Event = 0, Match = -1 };
                    _campaign.Save();
                    var live = SaveLinesOf("liveduel ").FirstOrDefault() ?? "";
                    var copy = Path.Combine(fixtures, "quit-mid-round.txt");
                    File.Copy(_campaign.SavePath, copy, true);
                    int spent0 = cal.Spent, day0 = cal.Day;
                    _campaignScreen.Close();
                    _campaign.DebugLoadSave(copy);
                    profile = _campaign.Profile!;
                    cal = _campaign.Calendar!;
                    var e = _campaign.CupEntry;
                    int you = e == null ? 0 : CampaignState.YouSeat(e);
                    var t0 = e?.Rounds.TableOf(0, you);
                    var left = _campaign.TakeCupLeftLine();
                    var notice = _campaign.AlleyNotice;
                    var next = _campaign.CupNext();
                    Report($"12. quit mid-round 1 (seed {duelSeed}, \"{live}\"), relaunched: live duel {(profile.LiveDuel == null ? "settled" : "STILL LIVE")}; round 1 {(t0 == null ? "?" : t0.Winner == you ? "won" : t0.Decided ? "lost" : "undecided")} (played {t0?.Played}); "
                           + $"day {day0} -> {cal.Day}, spent {spent0} -> {cal.Spent}; line \"{left}\"; notice \"{notice}\"; the cup goes on: next {(next == null ? "none" : $"round {next.Value.match + 1}")}",
                        duelSeed != 0 && live == "liveduel weekend 0 -1 0 0 -" && profile.LiveDuel == null && t0 != null && t0.Decided && t0.Winner != you && !t0.Played
                        && cal.Day == day0 && cal.Spent == spent0 && left == "Your round 1 duel was left: it counts as a loss." && notice.Contains("mid-duel") && next != null && next.Value.match == 1);
                }

                // ---- 13. Weekend Table offered (pinned as today's daily) and met by a Saturday cup win --------------------------------
                {
                    _campaign.DebugSchedule("on");
                    cal = _campaign.Calendar!;
                    var def = _campaign.Career.All.FirstOrDefault(x => x.Id == "weekend-table");
                    var career = profile.Career;
                    career.ChallengeDay = cal.Day;
                    career.DayAccs.Clear();
                    if (def != null) { cal.State.DailyId = def.Id; cal.State.DailyDay = cal.Day; }
                    _campaign.Save();
                    bool modeOpen = _campaign.ModeOpen(profile, "weekend");
                    var before = def == null ? Accomplishments.ChallengeState.Open : _campaign.Career.StateOf(profile, cal, def);
                    var r = WeekendHookResult(0);
                    var after = def == null ? Accomplishments.ChallengeState.Open : _campaign.Career.StateOf(profile, cal, def);
                    Report($"13. Weekend Table ({def?.Name ?? "MISSING"}) today's daily {(_campaign.Career.DailyDef(cal)?.Id ?? "none")}, mode weekend open {modeOpen}: {before} -> {after} after a Saturday cup win (round {(r != null ? "2 won" : "not recorded")})",
                        def != null && modeOpen && _campaign.Career.DailyDef(cal)?.Id == def.Id && before == Accomplishments.ChallengeState.Open && after != Accomplishments.ChallengeState.Open && r != null);
                    _campaign.DebugSchedule("nochallenges");
                    cal = _campaign.Calendar!;
                }

                // ---- 14. The board: newest first; the places in words --------------------------------------------------------------
                {
                    var board = _campaign.CupBoard();
                    Report($"14. Gus's board: [{string.Join(" | ", board.Select(b => $"week {b.week + 1} · {_campaign.CupDivision(b.division)?.Name} · {_campaign.CupPlaceText(b.placement)} · {b.champion}"))}]; places {string.Join(",", Enumerable.Range(0, 5).Select(_campaign.CupPlaceText))}",
                        board.Count == 2 && board[0].placement == 4 && board[1].placement == 1 && board[0].week > board[1].week
                        && string.Join(",", Enumerable.Range(0, 5).Select(_campaign.CupPlaceText)) == "1st,2nd,3rd-4th,5th-7th,8th");
                }

                // ---- 15. weekend.txt broken in memory (through the load's steps): no cup; the calendar and its chip stay ---------------
                {
                    var text = File.ReadAllText(Path.Combine(_campaign.DataFolder, WeekendSchedule.FileName)).Replace("seats: 8", "seats: 10");
                    bool on = _campaign.DebugWeekend(text);
                    cal = _campaign.Calendar!;
                    yield return OpenScreen();
                    var chip = _campaignScreen.DebugDayChip;
                    bool events = _campaign.Schedule.Events.Any(x => x.Id.StartsWith("weekend:", StringComparison.Ordinal));
                    yield return Shot("weekend-broken");
                    Report($"15. weekend.txt broken (seats 10): cup on {on} ({(_campaign.Cup == null ? "none" : "STILL THERE")}), problems {_campaign.WeekendData.Problems.Count}; the calendar on {!_campaign.Schedule.IsEmpty}, chip shown {chip != null} \"{chip?.DebugText}\"; "
                           + $"weekend events in the schedule {events}; shown today {_campaign.CupShownToday()}; the entry kept on the save {profile.Weekend.Entry != null}",
                        !on && _campaign.Cup == null && !_campaign.Schedule.IsEmpty && _campaign.Calendar != null && chip != null && !events && !_campaign.CupShownToday() && profile.Weekend.Entry != null);
                    bool back = _campaign.DebugWeekend(null);
                    cal = _campaign.Calendar!;
                    Report($"15b. the shipped weekend.txt again: cup on {back}, the entry's match {_campaign.CupCurrentMatch}", back && _campaign.Cup != null && _campaign.CupCurrentMatch == 2);
                }

                // ---- 16. An old-save fixture without weekend lines: loads, nothing owed, DP as saved, the file byte-identical ----------
                {
                    var fixture = Path.Combine(fixtures, "old-profile.txt");
                    var oldText = string.Join("\n", File.ReadAllText(_campaign.SavePath).Replace("\r", "").Split('\n')
                        .Where(l => !l.StartsWith(WeekendState.Prefix, StringComparison.Ordinal) && !l.StartsWith("liveduel weekend", StringComparison.Ordinal)));
                    File.WriteAllText(fixture, oldText);
                    var sha0 = Sha(fixture);
                    var original = Profile.Load(fixture);
                    _campaignScreen.Close();
                    bool loaded = _campaign.DebugLoadSave(fixture);
                    profile = _campaign.Profile!;
                    yield return OpenScreen();
                    var sha1 = Sha(fixture);
                    Report($"16. an old-save fixture without weekend lines loaded ({loaded}): weekend state default {profile.Weekend.IsDefault}, owed {profile.Weekend.Owed.Count}, DP {N(original?.Dp ?? -1)} -> {N(profile.Dp)}, "
                           + $"{PayKind} {original?.DpEarned.GetValueOrDefault(PayKind)} -> {profile.DpEarned.GetValueOrDefault(PayKind)}; the fixture {(sha0 == sha1 ? "unchanged" : "CHANGED")}",
                        loaded && original != null && original.Weekend.IsDefault && profile.Weekend.IsDefault && profile.Weekend.Owed.Count == 0 && profile.Dp == original.Dp
                        && profile.DpEarned.GetValueOrDefault(PayKind) == original.DpEarned.GetValueOrDefault(PayKind) && sha0 == sha1);
                }
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                _campaign.DebugSchedule("on");
            }
            _campaignScreen.Close();
        }
    }
}
