#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-roadcheck &lt;folder&gt;` (with -mods &lt;empty folder&gt;; docs/dev/ROAD-BUILD-SPEC-2026-11-30.md part D): the Borrowed Road as a
    /// player meets it, on its own scratch saves at 1280x720. The hub before the Gauntlet's clear (the same with the Road's data
    /// gone: tabs, buttons, title and pixels); the invite once; the Album's Road spine; the rank picker; the offer; the fare
    /// paid once; a reload mid-run; a fork; a real duel lost (a strike, the seat again) and a real one won; the swap and the
    /// boon; the champion; Kit, beaten in a real duel: the first clear's keepsake, then the Album's Road page through the test
    /// keyboard (one reveal), saved, reloaded (still filled, no reveal); a second clear (no second copy); forfeit; the bus's
    /// stage 1 and its scene; the stand; the equipped back and tint in a duel; a live road duel settled as a strike at load;
    /// the Pilot's Log; and no DP moved but fares and the bus. Rows that set results through RoadPlay.RecordDuel say so.
    /// `-roadsaveclear` runs a first rank-0 clear on a copy of a real save.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator RoadCheck(string folder)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            var keys = InputSystem.AddDevice<Keyboard>("RoadCheckKeys");
            // JAK-58: an exception in the rows stops their coroutine under a "<RoadCheckRows>d__" (or "<<RoadCheckRows>g__...")
            // frame, which the app-wide handler ("Check>d__") misses, and this finally never runs: the app sat there forever
            // (15b's RerollOffer[0] on a route with no reroll). Fail and quit instead.
            Application.logMessageReceived += RowsThrew("road check", "RoadCheckRows");
            try { yield return RoadCheckRows(folder, keys); }
            finally
            {
                InputSystem.RemoveDevice(keys);
                Screen.SetResolution(width0, height0, mode0);
            }
            Debug.Log("road check: done");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        /// <summary>`-roadmutant &lt;name&gt;` ("halo", "mark"): a difference put on the hub, so row 1 must fail (JAK-117).</summary>
        private static string RoadMutant
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-roadmutant");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
            }
        }

        private IEnumerator RoadCheckRows(string folder, Keyboard keys)
        {
            Directory.CreateDirectory(folder);
            int shots = 0, bad = 0, exceptions = 0;
            Application.logMessageReceived += (msg, st, type) => { if (type == LogType.Exception) exceptions++; };
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"road check: {(ok ? "ok  " : "FAIL")} {RoadAscii(what)}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Shot(string name, bool rule = true)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                var file = $"road-{shots++:00}-{name}";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, file + ".png"));
                if (rule) yield return TextRule(file, (w, ok) => Report(w, ok));
                yield return null;
            }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            var lines = new List<string>();
            IEnumerator ReadStory(string when, bool shoot)
            {
                bool first = true;
                string last = "";
                for (float t = Time.realtimeSinceStartup + 90; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    if (_storyScreen.DebugText != last)
                    {
                        last = _storyScreen.DebugText;
                        lines.Add($"{when}: {last}");
                        Debug.Log($"road check: story ({when}) {RoadAscii(last)}");
                        if (first && shoot) { yield return new WaitForSecondsRealtime(1.0f); yield return Shot($"{when}-story", rule: false); }
                        first = false;
                    }
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.15f);
                }
            }
            bool YourTurnWaits() => _runner != null && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
            var screen = _campaignScreen;
            bool Press1(string key) { bool ok = screen.DebugRoadPress(key); if (!ok) Debug.Log($"road check: (no button \"{key}\" on {screen.RoadPanel}: {string.Join(", ", screen.RoadButtons.Keys)})"); return ok; }
            bool Press2(string key) => Press1(key) && Press1(key);
            Profile? Saved() => Profile.Load(_campaign.SavePath);
            int CountOf(Profile pr, int rank) => pr.Collection.All.Count(c => c.Keepsake == AlbumRoad.KeepsakeId(rank));

            Screen.SetResolution(TourW(1280, 720), TourH(1280, 720), FullScreenMode.Windowed);
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            yield return new WaitForSecondsRealtime(1.2f);

            // ---- A fresh save, every scene seen but the Road's -----------------------------------------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var p = _campaign.Profile!;
            var road = _campaign.Road;
            DebugSetDp(p, 100_000);
            p.Exp = 50_000_000;
            // (Gus's Scorebook: every accomplishment and every career tier already earned, so a road win pays none and holds no
            // unlock card: this check's DP rows count the fares and the bus only. The Road's own Career pay is -careercheck's row 9.)
            foreach (var acc in _campaign.Career.All)
                p.Career.Earned[acc.Id] = new AccRecord { Id = acc.Id, Times = acc.Scope is AccScope.Duel or AccScope.Event ? 1 : 0, Tier = acc.Scope == AccScope.Career ? acc.Tiers.Count : 0, First = "2026-01-01" };
            p.AlbumOpened = true;
            foreach (var seen in new[] { "album-gift", "album-tip:front", "album-tip:spreads" }) p.Seen.Add(seen);
            foreach (var sc in _story.Scenes.Where(sc => !road.IsTrigger(sc.Trigger))) Story.MarkSeen(p, sc);
            _campaign.Save();
            Report($"road.txt loads: {road.Pool.Count} decks ({road.Pool.Count(d => d.Rentable)} rentals), {road.Champions.Count} champions, {road.Boons.Count} boons, {road.BusStages.Count} bus stages, {road.Rewards.Count} rewards; problems: {road.Problems.Count} {string.Join("; ", road.Problems.Take(3))}",
                road.Pool.Count > 0 && road.Problems.Count == 0 && road.BusStages.Count == 5 && road.Rewards.Count == 11);
            var roadScenes = _story.Scenes.Where(sc => road.IsTrigger(sc.Trigger)).Select(sc => sc.Id).ToList();
            Debug.Log($"road check: the Road's scenes in story.txt: {string.Join(", ", roadScenes)}");

            // ---- 1. The hub before the Gauntlet's clear: no bus, and the same as with no Road at all -------------------------------
            _campaignScreen.Open();
            yield return Frames(4);
            yield return Shot("hub-shut");
            (List<string>, List<string>, string, string, bool) Listing()
            {
                var d = screen.DebugDistricts();
                return (d.tabs, screen.DebugNavLabels, screen.DebugMapTitle, screen.StatusText, d.bus);
            }
            Texture2D Grab() => ScreenCapture.CaptureScreenshotAsTexture();
            // The next circuit's halo breathes on the clock (CampaignScreen's MapPulse), so two captures caught it at two points of
            // its breath: about 10,500 pixels, now and then (JAK-117). Held at one point in every capture; if none is found to
            // hold (renamed, moved), the row says so and fails.
            int Hold(float alpha, float scale)
            {
                int held = 0;
                foreach (var pulse in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == "MapPulse"))
                {
                    pulse.enabled = false;
                    if (pulse.TryGetComponent<UnityEngine.UI.RawImage>(out var halo)) { var c = halo.color; c.a = alpha; halo.color = c; }
                    pulse.transform.localScale = Vector3.one * scale;
                    held++;
                }
                return held;
            }
            int held1 = Hold(0.6f, 1);
            yield return new WaitForEndOfFrame();
            var withRoad = Listing();
            var px1 = Grab();
            // The hub's own motion between two frames with the same data: none, with the halo held.
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            var px0 = Grab();
            int noise = 0;
            { var b0 = px0.GetPixels32(); var b1 = px1.GetPixels32(); for (int i = 0; i < Math.Min(b0.Length, b1.Length); i++) if (b0[i].r != b1[i].r || b0[i].g != b1[i].g || b0[i].b != b1[i].b) noise++; }
            Destroy(px0);
            screen.Close();
            var real = _campaign.DebugSwapRoad(Road.Empty);
            screen.Open();
            yield return Frames(4);
            yield return new WaitForSecondsRealtime(0.3f);
            // `-roadmutant halo`: the halo at another point of its breath, as the flaky runs had it. `-roadmutant mark`: a small
            // mark on the hub, as leaked Road data might draw. The pixels must fail the row on both.
            int held2 = RoadMutant == "halo" ? Hold(0.95f, 1.06f) : Hold(0.6f, 1);
            GameObject? mark = null;
            if (RoadMutant == "mark")
            {
                var over = Ui.Overlay(null!, "RoadCheckMark", 95);
                mark = over.parent.gameObject;
                Ui.Image(Ui.Box(over, 900, 500, 30, 20), new Color(0.9f, 0.7f, 0.2f, 1));
            }
            if (RoadMutant.Length > 0) Debug.Log($"road check: MUTANT \"{RoadMutant}\"");
            yield return new WaitForEndOfFrame();
            var noRoad = Listing();
            var px2 = Grab();
            if (mark != null) DestroyImmediate(mark);
            screen.Close();
            _campaign.DebugSwapRoad(real);
            int diff = 0, wide = px1.width, left = int.MaxValue, right = -1, low = int.MaxValue, high = -1;
            var a1 = px1.GetPixels32(); var a2 = px2.GetPixels32();
            for (int i = 0; i < Math.Min(a1.Length, a2.Length); i++)
                if (a1[i].r != a2[i].r || a1[i].g != a2[i].g || a1[i].b != a2[i].b)
                {
                    diff++;
                    left = Math.Min(left, i % wide); right = Math.Max(right, i % wide);
                    low = Math.Min(low, i / wide); high = Math.Max(high, i / wide);
                }
            string where = diff == 0 ? "" : $", inside x {left}-{right}, y {low}-{high} from the bottom";
            Destroy(px1); Destroy(px2);
            bool same = withRoad.Item1.SequenceEqual(noRoad.Item1) && withRoad.Item2.SequenceEqual(noRoad.Item2) && withRoad.Item3 == noRoad.Item3 && withRoad.Item4 == noRoad.Item4;
            Report($"1. before the Gauntlet's clear the hub has no bus (tab shown {withRoad.Item5}, invite due {_campaign.RoadDue}) and lists the same as with no Road data: tabs [{string.Join(", ", withRoad.Item1)}], buttons [{string.Join(", ", withRoad.Item2)}], title \"{withRoad.Item3}\"; {diff} of {a1.Length} pixels differ{where} (two frames of the same hub differ by {noise}; the map's halo held still: {held1} and {held2})",
                !withRoad.Item5 && !_campaign.RoadDue && !road.IsOpen(p) && same && held1 > 0 && held2 == held1 && noise == 0 && diff == 0 && a1.Length == a2.Length);

            // ---- 2. The Gauntlet cleared: the invite plays once, the bus's tab is there ------------------------------------------
            p.LibraryOpen = true;
            _campaign.Save();
            screen.Open();
            yield return Until(() => _storyScreen.IsOpen, 4);
            bool invitePlayed = _storyScreen.IsOpen;
            yield return ReadStory("invite", true);
            yield return Until(() => screen.IsOpen, 4);
            bool seenInvite = p.Seen.Contains(Road.InviteScene) && Saved()?.Seen.Contains(Road.InviteScene) == true;
            screen.Close();
            screen.Open();
            yield return new WaitForSecondsRealtime(1.0f);
            Report($"2. the Gauntlet cleared: the next Open plays {Road.InviteScene} ({invitePlayed}) and records it in the save ({seenInvite}); the Open after plays nothing ({!_storyScreen.IsOpen})",
                invitePlayed && seenInvite && !_storyScreen.IsOpen && !_campaign.RoadDue && road.IsOpen(p));
            if (!screen.IsOpen) screen.Open();
            yield return Frames(3);
            var after = Listing();
            yield return Shot("hub-open");
            Report($"2. after: the hub lists the bus's tab last of the districts, before Gus's back room if that is open (tabs [{string.Join(", ", after.Item1)}]), the title in its room (\"{after.Item3}\"), the header unchanged ([{string.Join(", ", after.Item2)}])",
                after.Item5 && after.Item1.LastOrDefault(t => !t.Contains("ack room"))?.StartsWith("Kit's bus") == true && after.Item2.SequenceEqual(withRoad.Item2));

            // ---- 3. The Album's Road spine (B, then the Spreads shelf) ---------------------------------------------------------------
            var album = _album;
            yield return Press(Key.B);
            yield return Until(() => album.IsOpen || _storyScreen.IsOpen, 3);
            yield return ReadStory("album", false);
            yield return Until(() => album.IsOpen, 3);
            yield return new WaitForSecondsRealtime(1.0f);
            album.DebugFinishMoments();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(3);
            var spine = album.DebugSpreadSpines.FirstOrDefault(s => s.kind == "RoadSpine").words ?? "";
            yield return Shot("album-spine", rule: false);
            Report($"3. B opens the Album ({album.IsOpen}); the Road's spine is on the Spreads shelf (\"{spine}\")", album.IsOpen && spine.Contains("0 of 11"));
            album.Close();
            yield return Frames(3);
            if (!screen.IsOpen) screen.Open();
            yield return Frames(3);

            // ---- 4. The bus's tab: the rank picker ----------------------------------------------------------------------------------
            var dpStart = SnapshotDp(p);
            bool clicked = screen.DebugClickBusTab();
            yield return Frames(3);
            yield return Shot("ranks");
            var rankRows = screen.RoadRows.Where(r => r.StartsWith("rank ")).ToList();
            Report($"4. the bus's tab ({clicked}) opens the rank picker ({screen.RoadPanel}): {rankRows.Count} ranks; {rankRows.FirstOrDefault()} ... {rankRows.LastOrDefault()}",
                clicked && screen.RoadShown && screen.RoadPanel == "ranks" && rankRows.Count == 11 && rankRows[0].EndsWith("| Open") && rankRows.Skip(1).All(r => r.Contains("Locked: clear Road Rank"))
                && screen.RoadButtons.ContainsKey("rank:0") && !screen.RoadButtons.ContainsKey("rank:1"));

            // ---- 5. The start offer: three rentals, a reroll only when there is one; nothing paid yet ------------------------------
            int run0 = p.Road.RunNumber;
            var preview = RoadPlay.Preview(p, road, 0);
            Press1("offer");
            yield return Frames(3);
            yield return Shot("offer");
            var rentals = screen.RoadRows.Where(r => r.StartsWith("rental ")).ToList();
            Report($"5. the offer: {rentals.Count} rentals ({string.Join(" / ", rentals.Select(r => r.Split('|')[1].Trim()))}), reroll button {screen.RoadButtons.ContainsKey("reroll")} (the route has {preview.RerollOffer.Count} reroll decks); DP {p.Dp} and run {p.Road.RunNumber} unchanged",
                rentals.Count == 3 && screen.RoadButtons.ContainsKey("reroll") == (preview.RerollOffer.Count > 0) && p.Dp == dpStart.Dp && p.Road.RunNumber == run0
                && rentals.Select(r => r.Split(' ')[1]).SequenceEqual(preview.StartOffer));
            // The same offer after a reload from the file (nothing started).
            _campaign.DebugReload();
            p = _campaign.Profile!;
            var preview2 = RoadPlay.Preview(p, road, 0);
            Report("5. reloaded before paying: the same offer and route (Preview is pure)", preview2.Describe() == preview.Describe());
            screen.OpenRoad();
            Press1("offer");
            yield return Frames(2);

            // ---- 6. The fare, paid once ---------------------------------------------------------------------------------------------
            var rental = preview.StartOffer[0];
            int dp6 = p.Dp, fare6 = p.DpSpent.GetValueOrDefault(Ledger.RoadFare);
            bool armedOnly = Press1("rent:" + rental) && p.Road.Active == null && p.Dp == dp6;
            Press1("rent:" + rental);
            yield return Frames(3);
            var saved6 = Saved();
            Report($"6. rent: the first click arms only ({armedOnly}); the second pays the fare once: DP {dp6} -> {p.Dp}, road.fare +{p.DpSpent.GetValueOrDefault(Ledger.RoadFare) - fare6}; the run is on in the save (phase {saved6?.Road.Active?.Phase}, stop {saved6?.Road.Active?.Stop}, deck {saved6?.Road.Active?.Deck})",
                armedOnly && dp6 - p.Dp == road.Fare(0) && p.DpSpent.GetValueOrDefault(Ledger.RoadFare) - fare6 == road.Fare(0) && saved6?.Road.Active?.Phase == RoadPhase.Fork
                && saved6.Road.Active.Deck == rental && saved6.Road.RunNumber == run0 + 1);
            yield return Shot("fork");

            // ---- 7. Quit and reload mid-run: the same route, offer and phase; no second fare ------------------------------------------
            var describe = p.Road.Active!.Route.Describe();
            var offer7 = p.Road.Active.Route.StartOffer.ToList();
            int dp7 = p.Dp, fare7 = p.DpSpent.GetValueOrDefault(Ledger.RoadFare);
            screen.HideRoad();
            _campaign.DebugReload();
            p = _campaign.Profile!;
            screen.OpenRoad();
            yield return Frames(3);
            yield return Shot("reloaded-fork");
            Report($"7. reloaded from the file mid-run: the same route ({p.Road.Active?.Route.Describe() == describe}), offer ({p.Road.Active?.Route.StartOffer.SequenceEqual(offer7)}), phase {p.Road.Active?.Phase} on {screen.RoadPanel}; DP {dp7} -> {p.Dp}, no second fare",
                p.Road.Active?.Route.Describe() == describe && p.Road.Active.Route.StartOffer.SequenceEqual(offer7) && p.Road.Active.Phase == RoadPhase.Fork && screen.RoadPanel == "fork"
                && p.Dp == dp7 && p.DpSpent.GetValueOrDefault(Ledger.RoadFare) == fare7);

            // ---- 8. A fork pick ------------------------------------------------------------------------------------------------------
            var seats = RoadPlay.Seats(p.Road, road);
            var kind = seats[0].Kind;
            Press1("seat:" + kind);
            yield return Frames(3);
            yield return Shot("versus");
            var passed = seats.Skip(1).Select(x => x.Deck).ToList();
            Report($"8. a fork pick ({kind}): the versus ({screen.RoadPanel}: {screen.DebugRoadToss}); the other seat passed up ({string.Join(",", passed)})",
                screen.RoadPanel == "versus" && p.Road.Active!.Phase == RoadPhase.Duel && p.Road.Active.Chosen == kind && passed.All(p.Road.Active.PassedUp.Contains));

            // ---- 9. A real duel lost: a strike, the same seat again ----------------------------------------------------------------------
            int strikes9 = p.Road.Active.Strikes;
            int? first9 = RoadPlay.FirstPlayer(p.Road, road);
            Press1("duel");
            yield return Until(YourTurnWaits, 40);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("duel-real", rule: false);
            var live9 = Saved()?.Road.LiveDuel;
            bool dueling9 = _roadDuel != null && _runner != null && !screen.RoadShown && Saved()?.LiveDuel == null;
            // A road duel is a campaign duel: the menu over it has no way to the hub, the developer tools are off.
            OpenMenuFromDuel();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("duel-menu", rule: false);
            var allowed = new[] { MainMenu.Choice.BackToDuel, MainMenu.Choice.Concede, MainMenu.Choice.Settings, MainMenu.Choice.About, MainMenu.Choice.Quit };
            var open9 = _menu.DebugItems.Where(i => !i.locked).Select(i => i.choice).ToList();
            bool waiting = _menu.MidDuel?.Invoke() == "Your duel is waiting.";
            ResumeFromMenu();
            yield return Frames(2);
            bool startLocked = DuelToolRefused("Start Duel"), randomLocked = DuelToolRefused("Random");
            Report($"9. over a live road duel the menu offers only [{string.Join(", ", open9)}] (\"Your duel is waiting.\" {waiting}); the developer Start and Random are locked ({startLocked}, {randomLocked}); the duel still runs",
                CampaignDuelLive && waiting && open9.All(allowed.Contains) && !open9.Contains(MainMenu.Choice.Campaign) && startLocked && randomLocked && _runner != null && !_runner.IsFinished);
            ConcedeDuel();
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.RoadShown && screen.RoadPanel == "result", 10);
            yield return Shot("loss-result");
            var r9 = _lastRoadResult;
            Report($"9. a real road duel (live in the save as roadlive {live9}, never as Profile.LiveDuel: {dueling9}; toss {(first9 == null ? "coin" : "called")}, turn 1 to seat {FirstTurnPlayer}), conceded: a strike ({strikes9} -> {p.Road.Active?.Strikes}), the same seat again ({p.Road.Active?.Phase}, {p.Road.Active?.Chosen}), nothing live after",
                live9 != null && dueling9 && r9 != null && !r9.Won && p.Road.Active?.Strikes == strikes9 - 1 && p.Road.Active.Phase == RoadPhase.Duel && p.Road.Active.Chosen == kind
                && Saved()?.Road.LiveDuel == null && (first9 == null || FirstTurnPlayer == first9));
            Press1("continue");
            yield return Until(() => screen.RoadShown && screen.RoadPanel == "versus", 6);

            // ---- 10. A real duel won: Miles, then the swap -------------------------------------------------------------------------------
            int miles10 = p.Road.Miles;
            Press1("duel");
            yield return Until(YourTurnWaits, 40);
            yield return new WaitForSecondsRealtime(0.3f);
            _lastRoadResult = null;
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.RoadShown && screen.RoadPanel == "result", 10);
            yield return Shot("win-result");
            var r10 = _lastRoadResult;
            Report($"10. a real road duel won: +{r10?.MilesEarned} Miles ({miles10} -> {p.Road.Miles}; the low/high road pays {Road.MilesFor(kind, 0, false)}), on to the swap ({p.Road.Active?.Phase})",
                r10 != null && r10.Won && r10.MilesEarned == Road.MilesFor(kind, 0, false) && p.Road.Miles - miles10 == r10.MilesEarned && p.Road.Active?.Phase == RoadPhase.Swap);
            Press1("continue");
            yield return Until(() => screen.RoadShown && screen.RoadPanel == "swap", 6);
            yield return Shot("swap");
            var swapRows = screen.RoadRows.Where(r => r.StartsWith("swap ")).ToList();
            Report($"11. the swap: {string.Join(" / ", swapRows)}", screen.RoadPanel == "swap" && swapRows.Count >= 2 && swapRows[0].Contains("Keep") && swapRows.Any(r => r.Contains("The deck you beat")));
            Press1("keep");
            yield return Frames(3);
            yield return Shot("boon");
            var boonRows = screen.RoadRows.Where(r => r.StartsWith("boon ")).ToList();
            Report($"11. then the boon offer: {string.Join(" / ", boonRows)}", screen.RoadPanel == "boon" && boonRows.Count == road.RulesFor(0).BoonsShown && boonRows.All(r => road.Boons.Any(b => r.Contains(b.Name))));
            var takeBoon = screen.RoadButtons.Keys.FirstOrDefault(k => k.StartsWith("boon:rest")) ?? screen.RoadButtons.Keys.First(k => k.StartsWith("boon:"));
            Press1(takeBoon);
            yield return Frames(3);
            Report($"11. a boon taken ({takeBoon}): on to stop 2's fork", p.Road.Active?.Stop == 2 && p.Road.Active.Phase == RoadPhase.Fork && p.Road.Active.BoonsUsed.Count == 1);

            // ---- 12. Stops 2-5 through RoadPlay.RecordDuel (not real duels); the champion's meeting through the screen --------------
            void Drive(Func<bool> until)
            {
                for (int guard = 0; guard < 60 && p.Road.Active is RoadProgress a && !until(); guard++)
                {
                    switch (a.Phase)
                    {
                        case RoadPhase.Fork: RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind); break;
                        case RoadPhase.Duel: RoadPlay.BeginDuel(p.Road); _campaign.RecordRoad(0); break;
                        case RoadPhase.Swap: RoadPlay.Swap(p.Road, road, null); break;
                        case RoadPhase.Boon: RoadPlay.TakeBoon(p.Road, road, null); break;
                    }
                    _campaign.Save();
                }
            }
            Drive(() => p.Road.Active!.Stop == 3 && p.Road.Active.Phase == RoadPhase.Fork);
            screen.OpenRoad();
            yield return Frames(3);
            yield return Shot("champion-fork");
            var champ = RoadPlay.Seats(p.Road, road).FirstOrDefault();
            Press1("seat:Champion");
            yield return Until(() => _storyScreen.IsOpen || screen.RoadPanel == "versus" && screen.RoadShown, 4);
            bool met = _storyScreen.IsOpen;
            yield return ReadStory("champion", true);
            yield return Until(() => screen.RoadShown && screen.RoadPanel == "versus", 4);
            yield return Shot("champion-versus");
            Report($"12. stop 3: the house champion {champ?.Character} on {champ?.Deck}; the meeting scene before the versus (played {met}), then the versus ({screen.RoadPanel})",
                champ?.Kind == RoadSeatKind.Champion && screen.RoadPanel == "versus" && (met || !_story.Scenes.Any(sc => sc.Trigger == Road.ChampPrefix + champ.Deck)));
            screen.HideRoad();
            Drive(() => p.Road.Active!.Stop == 6 && p.Road.Active.Phase == RoadPhase.Fork);
            Report($"12. stops 2-5 recorded through RoadPlay.RecordDuel (not real duels): at Kit's stop ({p.Road.Active?.Stop}, {p.Road.Active?.Phase}), beaten {p.Road.Active?.Beaten.Count}",
                p.Road.Active?.Stop == 6 && p.Road.Active.Phase == RoadPhase.Fork && p.Road.Active.Beaten.Count == 5);

            // ---- 13. Kit, a real duel won: the first clear of rank 0 and its keepsake ---------------------------------------------------
            screen.OpenRoad();
            yield return Frames(3);
            yield return Shot("kit-fork");
            Press1("seat:Kit");
            yield return Frames(3);
            yield return Shot("kit-versus");
            var kitRow = screen.DebugRoadToss;
            Report($"13. Kit's versus: {kitRow}", screen.RoadPanel == "versus" && kitRow.Contains("versus |") && RoadPlay.KitLine(p.Road, road).Length > 0);
            int dp13 = p.Dp, copies13 = p.Collection.All.Count();
            uint code0 = road.RewardFor(0)?.Code ?? 0;
            var name0 = _cardPack!.Get(code0)?.Name ?? "?";
            Press1("duel");
            yield return Until(YourTurnWaits, 40);
            yield return new WaitForSecondsRealtime(0.3f);
            _lastRoadResult = null;
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.RoadShown && screen.RoadPanel == "result", 10);
            yield return Shot("cleared");
            var r13 = _lastRoadResult;
            var saved13 = Saved();
            var resultText = string.Join(" / ", screen.RoadRows.Where(r => r.StartsWith("result |")));
            Report($"13. Kit beaten in a real duel: run cleared ({r13?.RunCleared}), the keepsake given ({r13?.Keepsake?.Keepsake}, {name0}); the save holds {(saved13 == null ? -1 : CountOf(saved13, 0))} copy with road:0; DP {dp13} -> {p.Dp} (the keepsake moved none); copies {copies13} -> {p.Collection.All.Count()}",
                r13 != null && r13.RunCleared && r13.Keepsake != null && r13.Keepsake.Keepsake == "road:0" && saved13 != null && CountOf(saved13, 0) == 1 && p.Dp == dp13
                && p.Collection.All.Count() == copies13 + 1 && p.Road.Active == null && p.Road.Cleared.Contains(0) && p.Road.MaxRank == 1 && p.Road.Log.Count >= 1);
            Report($"13. the run-cleared panel points at the Album and names no card (\"{resultText}\")",
                resultText.Contains("A card is waiting on the Road page of your Album.") && !resultText.Contains(name0) && resultText.Contains("Road Rank 1 is open"));
            Press1("continue");
            yield return Until(() => _storyScreen.IsOpen || screen.RoadShown && screen.RoadPanel != "result", 5);
            yield return ReadStory("postcard-0", true);
            yield return Until(() => screen.RoadShown, 5);
            Report($"13. then postcard-0 (seen {p.Seen.Contains("postcard-0")})", p.Seen.Contains("postcard-0") || !_story.Scenes.Any(sc => sc.Id == "postcard-0"));

            // ---- 14. The Album's Road page through the test keyboard: pocket 0's reveal, then saved and reloaded ------------------------
            screen.CloseRoad();
            yield return Frames(3);
            yield return Press(Key.B);
            yield return Until(() => album.IsOpen, 3);
            yield return new WaitForSecondsRealtime(0.8f);
            album.DebugFinishMoments();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            int reveals0 = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.6f);
            var pocket = album.DebugRoadPockets.FirstOrDefault(x => x.rank == 0);
            yield return Shot("album-revealed", rule: false);
            Report($"14. B, the Spreads shelf, End, Enter: the Road page ({album.DebugOpenSpreadId}); pocket 0's reveal played ({reveals0} -> {album.DebugRoadReveals}) and it shows the copy ({pocket.kind}, face {pocket.face}, slip {pocket.slip})",
                album.DebugOpenSpreadId == AlbumRoad.SpreadId && album.DebugRoadReveals == reveals0 + 1 && pocket.kind == "Card" && pocket.face && !pocket.slip);
            album.Close();
            yield return Frames(3);
            _campaign.Save();
            _campaign.DebugReload();
            AlbumScreen.DebugNewSession();
            p = _campaign.Profile!;
            if (!screen.IsOpen) screen.Open();
            yield return Frames(3);
            yield return Press(Key.B);
            yield return Until(() => album.IsOpen, 3);
            yield return new WaitForSecondsRealtime(0.8f);
            album.DebugFinishMoments();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            int reveals1 = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.2f);
            var again = album.DebugRoadPockets.FirstOrDefault(x => x.rank == 0);
            yield return Shot("album-reloaded", rule: false);
            Report($"14. saved and reloaded from the file: pocket 0 still filled ({again.kind}, face {again.face}, slip {again.slip}), no second reveal ({reveals1} -> {album.DebugRoadReveals}), one copy ({CountOf(p, 0)})",
                again.kind == "Card" && again.face && !again.slip && album.DebugRoadReveals == reveals1 && CountOf(p, 0) == 1);
            album.Close();
            yield return Frames(3);

            // ---- 15. A second clear of rank 0 (RoadPlay.RecordDuel, not real duels): no second copy -------------------------------------
            var route15 = RoadPlay.Preview(p, road, 0);
            var run15 = RoadPlay.Start(p, road, 0, route15.StartOffer[0]);
            _campaign.Save();
            RoadDuelResult? last15 = null;
            for (int guard = 0; guard < 80 && p.Road.Active is RoadProgress a15; guard++)
            {
                if (a15.Phase == RoadPhase.Duel) { RoadPlay.BeginDuel(p.Road); last15 = _campaign.RecordRoad(0); }
                else if (a15.Phase == RoadPhase.Fork) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                else if (a15.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, null);
                else if (a15.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(p.Road, road, null);
            }
            _campaign.Save();
            Report($"15. a second clear of rank 0 (every duel through RoadPlay.RecordDuel): cleared {last15?.RunCleared}, no keepsake ({last15?.Keepsake == null}), still one road:0 copy ({CountOf(Saved()!, 0)})",
                run15 != null && last15 != null && last15.RunCleared && last15.Keepsake == null && CountOf(Saved()!, 0) == 1 && CountOf(p, 0) == 1);

            // ---- 15b. The one reroll, saved: back to the ranks, the offer again, a reload: still the second offer, no button ---------
            // JAK-58: the rank is one whose next route really has a reroll offer. Whether any has depends on the save's random
            // salt (a reroll offer that fails the winnability gate is dropped, RoadRoute.Passes): on some fresh saves ranks 0-1 had
            // none, FirstOrDefault fell back to rank 0 and RerollOffer[0] threw, and the app never quit. Then the salt moves on,
            // deterministically from the save's own, until a rank has one, so the row always tests a real reroll (and says so).
            bool Offers(int r) => RoadPlay.Preview(p, road, r).RerollOffer.Count > 0 && RoadPlay.Blocked(p, road, r) == null;
            int RerollRank() => Enumerable.Range(0, p.Road.MaxRank + 1).Where(Offers).DefaultIfEmpty(-1).First();
            int rr = RerollRank();
            uint salt15b = p.Collection.Salt;
            for (uint k = 1; rr < 0 && k <= 500; k++)
            {
                p.Collection.Salt = Hash.Mix(salt15b, 0x15Bu, k);
                rr = RerollRank();
            }
            if (p.Collection.Salt != salt15b)
            {
                _campaign.Save();
                Debug.Log($"road check: (15b: salt {salt15b} has no reroll offer at ranks 0-{p.Road.MaxRank} for run {p.Road.RunNumber + 1}; the row uses salt {p.Collection.Salt}, rank {rr})");
            }
            if (rr < 0) Report($"15b. a rank with a reroll offer for the next run (ranks 0-{p.Road.MaxRank}, run {p.Road.RunNumber + 1}, 500 salts tried): none", false);
            else
            {
                var pre = RoadPlay.Preview(p, road, rr);
                screen.DebugRoadTab("run");
                yield return Frames(2);
                Press1("rank:" + rr);
                Press1("offer");
                yield return Frames(2);
                bool button0 = screen.RoadButtons.ContainsKey("reroll");
                Press1("reroll");
                yield return Frames(2);
                Press1("ranks");
                Press1("offer");
                yield return Frames(2);
                List<string> Shown() => screen.RoadRows.Where(r => r.StartsWith("rental ")).Select(r => r.Split(' ')[1]).ToList();
                var afterBack = Shown();
                bool noButton = !screen.RoadButtons.ContainsKey("reroll");
                yield return Shot("offer-rerolled");
                screen.HideRoad();
                _campaign.DebugReload();
                p = _campaign.Profile!;
                screen.DebugRoadTab("run");
                yield return Frames(2);
                Press1("rank:" + rr);
                Press1("offer");
                yield return Frames(2);
                var afterLoad = Shown();
                Report($"15b. the reroll (rank {rr}, button first {button0}): back to the ranks and the offer again shows the second offer ({string.Join(",", afterBack)}) with no button ({noButton}); after a reload from the file the same ({string.Join(",", afterLoad)}, button {screen.RoadButtons.ContainsKey("reroll")}); the first offer can't be rented ({RoadPlay.Start(p, road, rr, pre.StartOffer.First(d => !pre.RerollOffer.Contains(d))) == null})",
                    pre.RerollOffer.Count > 0 && button0 && afterBack.SequenceEqual(pre.RerollOffer) && noButton && afterLoad.SequenceEqual(pre.RerollOffer)
                    && !screen.RoadButtons.ContainsKey("reroll") && RoadPlay.Rerolled(p.Road, rr) && p.Road.Active == null);
                Press2("rent:" + pre.RerollOffer[0]);
                yield return Frames(2);
                Report($"15b. renting from the second offer starts the run ({p.Road.Active?.Deck})", p.Road.Active?.Deck == pre.RerollOffer[0]);
            }

            // ---- 16. Forfeit, with its confirm -----------------------------------------------------------------------------------------
            _campaign.Save();
            int finished16 = p.Road.RunsFinished;
            screen.OpenRoad();
            yield return Frames(2);
            Press1("forfeit");
            yield return Frames(2);
            yield return Shot("forfeit-confirm");
            bool stillOn = p.Road.Active != null;
            var asks = screen.DebugRoadStatus;
            Press1("forfeit");
            yield return Frames(2);
            Report($"16. Forfeit asks first (the run still on after one click: {stillOn}, \"{asks}\"), the second click ends it (runs finished {finished16} -> {p.Road.RunsFinished})",
                stillOn && asks.Contains("Forfeit the run?") && p.Road.Active == null && p.Road.RunsFinished == finished16 + 1 && Saved()?.Road.Active == null);
            RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]);
            RoadPlay.Forfeit(p);
            _campaign.Save();

            // ---- 17. The bus: stage 1 paid, its scene on the bus ---------------------------------------------------------------------
            screen.DebugRoadTab("bus");
            yield return Frames(3);
            yield return Shot("bus");
            int dp17 = p.Dp, bus17 = p.DpSpent.GetValueOrDefault(Ledger.RoadBus);
            bool armed17 = Press1("pay:1") && p.Road.BusStage == 0;
            Press1("pay:1");
            yield return Until(() => _storyScreen.IsOpen, 3);
            var place = _storyScreen.DebugPlace;
            yield return ReadStory("bus-1", true);
            yield return Until(() => screen.RoadShown, 4);
            yield return Shot("bus-stage-1");
            Report($"17. the bus: the first click arms ({armed17}); the second pays stage 1 once (DP {dp17} -> {p.Dp}, road.bus +{p.DpSpent.GetValueOrDefault(Ledger.RoadBus) - bus17}); bus-1 plays on the bus (place \"{place}\", seen {p.Seen.Contains("bus-1")})",
                armed17 && p.Road.BusStage == 1 && dp17 - p.Dp == 10_000 && p.DpSpent.GetValueOrDefault(Ledger.RoadBus) - bus17 == 10_000 && Saved()?.Road.BusStage == 1
                && (place == StoryPlaces.Bus || !_story.Scenes.Any(sc => sc.Id == "bus-1")) && (p.Seen.Contains("bus-1") || !_story.Scenes.Any(sc => sc.Id == "bus-1")));

            // ---- 18. Mabel's stand: buy with Miles, wear a back and a tint ---------------------------------------------------------------
            int dp18 = p.Dp, miles18 = p.Road.Miles;
            screen.DebugStandKind("back");
            yield return Frames(3);
            yield return Shot("stand-backs");
            var back = Souvenirs.Catalogue(road, p.Road).First(i => i.Kind == "back" && i.Open);
            var tint = Souvenirs.Catalogue(road, p.Road).First(i => i.Kind == "tint" && i.Open);
            bool boughtBack = Press2("buy:" + back.Id);
            Press1("equip:" + back.Id);
            screen.DebugStandKind("tint");
            yield return Frames(2);
            bool boughtTint = Press2("buy:" + tint.Id);
            Press1("equip:" + tint.Id);
            yield return Frames(3);
            yield return Shot("stand-tints");
            Report($"18. the stand: {back.Name} ({back.Price} Miles) and {tint.Name} ({tint.Price}) bought ({boughtBack}, {boughtTint}) and worn ({string.Join(", ", p.Road.Equipped.Select(kv => kv.Key + "=" + kv.Value))}); Miles {miles18} -> {p.Road.Miles}; DP {dp18} -> {p.Dp}",
                boughtBack && boughtTint && p.Road.Miles == miles18 - back.Price - tint.Price && p.Dp == dp18 && p.Road.Equipped.GetValueOrDefault("back") == back.Id
                && p.Road.Equipped.GetValueOrDefault("tint") == tint.Id && Saved()?.Road.Equipped.GetValueOrDefault("back") == back.Id);
            screen.DebugStandKind("frame");
            yield return Frames(2);
            yield return Shot("stand-frames");
            screen.DebugStandKind("pin");
            yield return Frames(2);
            yield return Shot("stand-pins");

            // ---- 19. A duel wearing them; then the app gone mid-duel: a strike at the next load ------------------------------------------
            RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]);
            RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
            _campaign.Save();
            screen.DebugRoadTab("run");
            yield return Frames(2);
            Press1("duel");
            yield return Until(YourTurnWaits, 40);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("duel-equipped", rule: false);
            Report($"19. a duel wearing them: your cards' back is the Road's ({CardView.OwnBack?.name}), your half wears the tint ({_view.Mat.TintShown(0)}), theirs doesn't ({_view.Mat.TintShown(1)})",
                CardView.OwnBack != null && CardView.OwnBack.name.Contains(back.Id) && _view.Mat.TintShown(0) && !_view.Mat.TintShown(1));
            var live19 = Saved()?.Road;
            int strikes19 = live19?.Active?.Strikes ?? -1;
            // The app gone: the save as it is on disk is what the next launch reads.
            _campaign.DebugReload();
            p = _campaign.Profile!;
            var notice = _campaign.AlleyNotice;
            Report($"20. the app gone mid-road-duel (roadlive {live19?.LiveDuel}): the next load settles it as a strike ({strikes19} -> {p.Road.Active?.Strikes}), nothing live, 0 DP; the notice \"{notice}\"",
                live19?.LiveDuel != null && p.Road.LiveDuel == null && p.Road.Active?.Strikes == strikes19 - 1 && Saved()?.Road.LiveDuel == null && notice.Contains("road duel mid-way"));
            ConcedeDuel();
            yield return Until(() => _announcedResult, 20);
            yield return new WaitForSecondsRealtime(0.4f);
            Report($"20. the dropped duel's own end records nothing more (strikes {p.Road.Active?.Strikes})", p.Road.Active?.Strikes == strikes19 - 1);
            screen.Open();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("live-notice");
            Report($"20. the hub shows the notice once (\"{System.Text.RegularExpressions.Regex.Replace(screen.StatusText, "<.*?>", "")}\")", screen.StatusText.Contains("road duel mid-way"));
            screen.Close();
            int strikesOnce = p.Road.Active?.Strikes ?? -1;
            _campaign.DebugReload();
            p = _campaign.Profile!;
            Report("20. launched again: nothing more", p.Road.Active?.Strikes == strikesOnce && _campaign.AlleyNotice.Length == 0);
            RoadPlay.Forfeit(p);
            _campaign.Save();

            // ---- 20b. Route codes (bus stage 2): no fare, the same code the same offer, a cleared code run counts for nothing ---------
            {
                screen.DebugRoadTab("run");
                yield return Frames(2);
                bool hiddenBelow = !screen.RoadButtons.ContainsKey("code:");
                RoadPlay.PayBus(p, road); // stage 2 (road.bus; counted in row 22)
                _campaign.Save();
                screen.DebugRoadTab("run");
                yield return Frames(2);
                bool shown = screen.RoadButtons.ContainsKey("code:");
                yield return Shot("ranks-route-code");
                List<string> Offer() => screen.RoadRows.Where(r => r.StartsWith("rental ")).Select(r => r.Split(' ')[1]).ToList();
                screen.DebugRoadCode?.Invoke("road12");
                yield return Frames(2);
                var first = Offer();
                yield return Shot("offer-route-code");
                Press1("ranks");
                yield return Frames(2);
                screen.DebugRoadCode?.Invoke("ROAD12");
                yield return Frames(2);
                var second = Offer();
                int dpC = p.Dp, milesC = p.Road.Miles, logC = p.Road.Log.Count, maxC = p.Road.MaxRank, runC = p.Road.RunNumber, finishedC = p.Road.RunsFinished;
                int keepC = p.Collection.All.Count(x => x.Keepsake.StartsWith("road:"));
                Press2("rent:" + first.FirstOrDefault());
                yield return Frames(2);
                bool codeRun = p.Road.Active?.RouteCode == true && p.Dp == dpC;
                RoadDuelResult? lastC = null;
                for (int guard = 0; guard < 80 && p.Road.Active is RoadProgress ac; guard++)
                {
                    if (ac.Phase == RoadPhase.Duel) { RoadPlay.BeginDuel(p.Road); lastC = _campaign.RecordRoad(0); }
                    else if (ac.Phase == RoadPhase.Fork) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                    else if (ac.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, null);
                    else if (ac.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(p.Road, road, null);
                }
                _campaign.Save();
                Report($"20b. route codes: no entry below bus stage 2 ({hiddenBelow}), the entry at stage 2 ({shown}); \"road12\" and \"ROAD12\" give the same offer ({string.Join(",", first)} = {string.Join(",", second)}); the code run starts with no fare ({codeRun}); cleared through RoadPlay.RecordDuel ({lastC?.RunCleared}): Miles {milesC} -> {p.Road.Miles}, Log {logC} -> {p.Road.Log.Count}, max rank {maxC} -> {p.Road.MaxRank}, run {runC} -> {p.Road.RunNumber}, keepsakes {keepC} -> {p.Collection.All.Count(x => x.Keepsake.StartsWith("road:"))}, DP {dpC} -> {p.Dp}",
                    hiddenBelow && shown && first.Count == 3 && first.SequenceEqual(second) && codeRun && lastC != null && lastC.RunCleared && lastC.Keepsake == null
                    && p.Road.Miles == milesC && p.Road.Log.Count == logC && p.Road.MaxRank == maxC && p.Road.RunNumber == runC && p.Road.RunsFinished == finishedC
                    && p.Collection.All.Count(x => x.Keepsake.StartsWith("road:")) == keepC && p.Dp == dpC && p.Road.Active == null);
            }

            // ---- 21. The Pilot's Log ----------------------------------------------------------------------------------------------------
            screen.DebugRoadTab("log");
            yield return Frames(3);
            yield return Shot("log");
            var logRows = screen.RoadRows.Where(r => r.StartsWith("log ")).ToList();
            var marks = screen.RoadRows.Where(r => r.StartsWith("mark ")).ToList();
            Report($"21. the Pilot's Log: {logRows.Count} rentals, {logRows.Count(r => r.Contains("Logged"))} logged (the save: {p.Road.Log.Count}); marks {string.Join(", ", marks)}",
                logRows.Count == road.Pool.Count(d => d.Rentable) && logRows.Count(r => r.Contains("Logged")) == p.Road.Log.Count && marks.Count == 4);
            screen.DebugRoadTab("run");
            yield return Frames(2);
            yield return Shot("ranks-after");

            // ---- 22. No DP moved but fares and the bus -----------------------------------------------------------------------------------
            int fares = p.DpSpent.GetValueOrDefault(Ledger.RoadFare) - dpStart.Spent.GetValueOrDefault(Ledger.RoadFare);
            int bus = p.DpSpent.GetValueOrDefault(Ledger.RoadBus) - dpStart.Spent.GetValueOrDefault(Ledger.RoadBus);
            int earned = p.DpEarned.Values.Sum() - dpStart.Earned.Values.Sum();
            var otherSpent = p.DpSpent.Where(kv => kv.Key != Ledger.RoadFare && kv.Key != Ledger.RoadBus && kv.Value != dpStart.Spent.GetValueOrDefault(kv.Key)).Select(kv => kv.Key).ToList();
            Report($"22. DP over the whole Road: {dpStart.Dp} -> {p.Dp} = -{fares} in fares -{bus} for the bus; earned +{earned}; other sinks moved: [{string.Join(",", otherSpent)}]",
                dpStart.Dp - p.Dp == fares + bus && earned == 0 && otherSpent.Count == 0 && fares > 0);
            // ---- 23. Kit's own deck (JAK-28): the missed scene caught up on the next Open, then the Tag Cup picker --------------------
            {
                screen.CloseRoad();
                screen.Close();
                p.Road.Cleared.Add(TagPartners.OwnDeckRank);
                p.Seen.Add("postcard-10");
                p.Seen.Remove(TagPartners.OwnDeckScene);
                _campaign.Save();
                bool due = TagPartners.OwnDeckSceneDue(p);
                screen.Open();
                yield return Until(() => _storyScreen.IsOpen, 4);
                bool played = _storyScreen.IsOpen;
                int linesBefore = lines.Count;
                yield return ReadStory("kit-own-deck", true);
                bool kitSpoke = lines.Skip(linesBefore).Any(l => l.Contains("radiator table"));
                yield return Until(() => screen.IsOpen, 4);
                bool seenOwn = p.Seen.Contains(TagPartners.OwnDeckScene) && Saved()?.Seen.Contains(TagPartners.OwnDeckScene) == true;
                screen.Close();
                screen.Open();
                yield return new WaitForSecondsRealtime(1.0f);
                Report($"23. Rank 10 cleared, its postcard seen, Kit's own-deck scene not (due {due}): the next Open plays it ({played}, its first line read: {kitSpoke}), records it ({seenOwn}); the Open after plays nothing ({!_storyScreen.IsOpen})",
                    due && played && kitSpoke && seenOwn && !_storyScreen.IsOpen && !TagPartners.OwnDeckSceneDue(p));
                if (!screen.IsOpen) screen.Open();
                // The first Tag Cup open (a match marked won: no DP moves), Kit picked with their own deck.
                p.MatchWins[Circuits.TagKey(0, 0)] = 1;
                _campaign.Save();
                screen.DebugShowTagCup(0);
                yield return Frames(3);
                var kitChoices = _campaign.PartnerDeckChoices(_campaign.ShopRegular!);
                var (shownKit, shownDeck) = screen.DebugPickPartner(TagPartners.ShopRegularId, TagPartners.KitOwnDeck);
                yield return Frames(3);
                yield return Shot("kit-own-deck-picker");
                var texts = screen.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
                bool title = texts.Any(t => t.Contains("Kit's Swordsouls")), note = texts.Any(t => t.Contains("plays as built, whatever the list")),
                     bond = texts.Any(t => t.Contains("their own deck, one of your other decks"));
                Report($"23. the Tag Cup picker: Kit's choices [{string.Join(", ", kitChoices)}]; picked {shownKit} with {shownDeck}; the deck shows as \"Kit's Swordsouls\" ({title}), "
                       + $"with the own-deck note ({note}) and the bond line ({bond}); Kit's greeting \"{TagPartners.Greeting(_campaign.ShopRegular!, shownDeck, "", false, p)}\"",
                    kitChoices.Contains(TagPartners.KitOwnDeck) && shownKit == TagPartners.ShopRegularId && shownDeck == TagPartners.KitOwnDeck && title && note && bond
                    && TagPartners.Greeting(_campaign.ShopRegular!, shownDeck, "", false, p) == TagPartners.OwnDeckLine);
                // Lending again: one of your decks, and the note goes.
                var lend = kitChoices.FirstOrDefault(d => d != TagPartners.KitOwnDeck && !Loaners.IsLoaner(d)) ?? kitChoices.FirstOrDefault(d => d != TagPartners.KitOwnDeck);
                if (lend != null)
                {
                    var (_, lentShown) = screen.DebugPickPartner(TagPartners.ShopRegularId, lend);
                    yield return Frames(3);
                    bool noteGone = !screen.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.gameObject.activeInHierarchy && t.text.Contains("plays as built, whatever the list"));
                    Report($"23. picking another of Kit's decks still works ({lend} -> shown {lentShown}) and the own-deck note goes ({noteGone})", lentShown == lend && noteGone);
                }
                else Report("23. picking another of Kit's decks: none offered on this save", false);
                screen.Close();
            }

            File.WriteAllLines(Path.Combine(folder, "road-story.txt"), lines);
            Report($"no exception in the whole check ({exceptions})", exceptions == 0);
            Debug.Log($"road check: {bad} failed");
            screen.CloseRoad();
        }

        private static string RoadAscii(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char ch in s) sb.Append(ch == '·' ? '-' : ch == '✓' ? 'v' : ch == '…' ? '.' : ch == '★' ? '*' : ch == '●' ? 'o' : ch == '“' || ch == '”' ? '"' : ch == '’' ? '\'' : ch < 128 ? ch : '?');
            return sb.ToString();
        }

        // ---- -roadsaveclear -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// JAK-58: a log hook for a check whose rows run in a coroutine of their own (<paramref name="rows"/>, the method's name):
        /// an exception there (or in a TextRule it waits on) logs "&lt;check&gt;: FAIL the check stopped on an exception" and quits,
        /// as docs/DEVELOPING.md says every check does. Unity drops a coroutine that throws (its finally never runs), and the
        /// app-wide handler only knows "...Check&gt;d__" frames.
        /// </summary>
        private static Application.LogCallback RowsThrew(string check, string rows) => (message, stack, type) =>
        {
            if (type != LogType.Exception || !(stack.Contains(rows) || stack.Contains("<TextRule>d__"))) return;
            Debug.Log($"{check}: FAIL the check stopped on an exception: {message}");
            Application.Quit(1);
        };

        /// <summary>
        /// `-roadsaveclear <folder>` (absolute; with -mods <a scratch COPY of a real mods folder>): on that save, the Road open, the
        /// invite if due, a rank-0 run started (the fare, or Kit's spare seat) and driven to a first clear through RoadPlay.RecordDuel
        /// (not real duels), the keepsake road:0 and its Album pocket through the test keyboard, saved, reloaded, checked again;
        /// DP before and after (only the fare). It refuses the game's own mods folder, as -roadsavecheck does.
        /// </summary>
        private IEnumerator RoadSaveClear(string folder)
        {
            var keys = InputSystem.AddDevice<Keyboard>("RoadClearKeys");
            Application.logMessageReceived += RowsThrew("road save clear", "RoadSaveClearRows"); // JAK-58, as RoadCheck's
            try { yield return RoadSaveClearRows(folder, keys); }
            finally { InputSystem.RemoveDevice(keys); }
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private IEnumerator RoadSaveClearRows(string folder, Keyboard keys)
        {
            Directory.CreateDirectory(folder);
            int bad = 0, shots = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"road save clear: {(ok ? "ok  " : "FAIL")} {RoadAscii(what)}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"road-clear-{shots++:00}-{name}.png"));
                yield return null;
            }
            IEnumerator Story()
            {
                for (int i = 0; i < 120 && _storyScreen.IsOpen; i++)
                {
                    if (i % 8 == 0) Debug.Log($"road save clear: story {RoadAscii(_storyScreen.DebugText)}");
                    _storyScreen.DebugAdvance();
                    yield return Frames(2);
                }
                if (_storyScreen.IsOpen) _storyScreen.DebugFinish();
                yield return Frames(3);
            }
            yield return new WaitForSecondsRealtime(1.5f);
            // Never the game's own mods folder, only a copy with a save in it.
            var args = Environment.GetCommandLineArgs();
            int mi = Array.IndexOf(args, "-mods");
            string mods = mi >= 0 && mi + 1 < args.Length ? Path.GetFullPath(args[mi + 1]) : "";
            string home = Environment.GetEnvironmentVariable("HOME") ?? "";
            string support = Path.GetFullPath(Path.Combine(home, "Library", "Application Support")) + Path.DirectorySeparatorChar;
            // Every folder the game itself would use with no -mods (the Mac's, persistentDataPath's, the editor's <repo>/mods), and no -mods at all.
            string Norm(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var own = new[]
            {
                Path.Combine(home, "Library", "Application Support", "YgoCampaign", "YgoCampaign", "mods"),
                Path.Combine(Application.persistentDataPath, "mods"),
                Path.Combine(Application.dataPath, "..", "..", "mods"),
                Path.Combine(Application.dataPath, "..", "..", "..", "mods"),
                Path.Combine(Application.dataPath, "..", "..", "..", "..", "mods"),
                Path.Combine(Application.dataPath, "..", "..", "..", "..", "..", "mods"),
            }.Select(Norm).ToList();
            bool real = mods.Length == 0 || (home.Length > 0 && (mods + Path.DirectorySeparatorChar).StartsWith(support, StringComparison.OrdinalIgnoreCase))
                || own.Any(o => string.Equals(Norm(mods), o, StringComparison.OrdinalIgnoreCase))
                || Path.GetFileName(Norm(mods)) == "mods" && File.Exists(Path.Combine(Path.GetDirectoryName(Norm(mods)) ?? "", "CLAUDE.md"));
            if (real || !File.Exists(Path.Combine(mods, "save", "profile.txt")) || _campaign.Profile == null)
            {
                Report($"refused: -mods must be a scratch copy holding save/profile.txt, never the game's own mods folder (\"{mods}\")", false);
                yield break;
            }
            var p = _campaign.Profile!;
            var road = _campaign.Road;
            var screen = _campaignScreen;
            var album = _album;
            int dp0 = p.Dp, copies0 = p.Collection.All.Count();
            var spent0 = new Dictionary<string, int>(p.DpSpent);
            var earned0 = new Dictionary<string, int>(p.DpEarned);
            Report($"the save copy loads ({p.Dp:N0} DP, {copies0} copies, Library open {p.LibraryOpen}); the Road is open ({road.IsOpen(p)}); no Road data on it yet ({p.Road.IsDefault})",
                road.IsOpen(p) || Array.IndexOf(args, "-roadopen") >= 0);
            // `-roadopen`: a save that hasn't cleared the Gauntlet gets the Library opened on this scratch copy (as the clear does), said here.
            if (!road.IsOpen(p) && Array.IndexOf(args, "-roadopen") >= 0)
            {
                p.LibraryOpen = true;
                _campaign.Save();
                Report($"-roadopen: this copy hadn't cleared the Gauntlet; its Library is opened here (the copy only), so the Road opens ({road.IsOpen(p)})", road.IsOpen(p));
            }
            if (!road.IsOpen(p)) yield break;
            screen.Open();
            yield return Until(() => _storyScreen.IsOpen, 3);
            bool due = _storyScreen.IsOpen;
            yield return Story();
            yield return Until(() => screen.IsOpen, 3);
            for (int i = 0; i < 4 && _storyScreen.IsOpen; i++) { yield return Story(); yield return Until(() => screen.IsOpen, 3); }
            Report($"the invite: played now ({due}), recorded ({p.Seen.Contains(Road.InviteScene)})", p.Seen.Contains(Road.InviteScene));
            yield return Shot("hub");
            screen.DebugClickBusTab();
            yield return Frames(3);
            screen.DebugRoadPress("offer");
            yield return Frames(2);
            yield return Shot("offer");
            var route = RoadPlay.Preview(p, road, 0);
            bool free = RoadPlay.FreeSeat(p, road, 0);
            int dpFare = p.Dp;
            var run = RoadPlay.Start(p, road, 0, route.StartOffer[0]);
            _campaign.Save();
            Report($"a rank-0 run started ({run != null}): {(free ? "Kit's spare seat" : $"the fare {dpFare - p.Dp:N0} DP")}", run != null && dpFare - p.Dp == (free ? 0 : road.Fare(0)));
            RoadDuelResult? last = null;
            for (int guard = 0; guard < 80 && p.Road.Active is RoadProgress a; guard++)
            {
                if (a.Phase == RoadPhase.Duel) { RoadPlay.BeginDuel(p.Road); last = _campaign.RecordRoad(0); }
                else if (a.Phase == RoadPhase.Fork) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                else if (a.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, null);
                else if (a.Phase == RoadPhase.Boon) RoadPlay.TakeBoon(p.Road, road, null);
            }
            _campaign.Save();
            var saved = Profile.Load(_campaign.SavePath)!;
            int Count(Profile pr) => pr.Collection.All.Count(c => c.Keepsake == AlbumRoad.KeepsakeId(0));
            Report($"driven to Kit and cleared through RoadPlay.RecordDuel (not real duels): cleared {last?.RunCleared}, keepsake {last?.Keepsake?.Keepsake} ({_cardPack!.Get(last?.Keepsake?.Code ?? 0)?.Name}); the save holds {Count(saved)} road:0 copy",
                last != null && last.RunCleared && last.Keepsake?.Keepsake == "road:0" && Count(saved) == 1);
            if (last != null && last.Events.Count > 0)
            {
                screen.HideRoad();
                bool done = false;
                PlayStory(last.Events, "", () => done = true);
                yield return Story();
                yield return Until(() => done, 3);
            }
            screen.Open();
            yield return Frames(3);
            for (int i = 0; i < 4 && _storyScreen.IsOpen; i++) { yield return Story(); yield return Until(() => screen.IsOpen, 3); }
            yield return Press(Key.B);
            yield return Until(() => album.IsOpen || _storyScreen.IsOpen, 3);
            yield return Story();
            yield return Until(() => album.IsOpen, 3);
            yield return new WaitForSecondsRealtime(1.2f);
            album.DebugFinishMoments();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            int reveals = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.6f);
            var pocket = album.DebugRoadPockets.FirstOrDefault(x => x.rank == 0);
            yield return Shot("album");
            Report($"the Album through the keyboard: the Road page ({album.DebugOpenSpreadId}), pocket 0 revealed ({reveals} -> {album.DebugRoadReveals}) with the copy ({pocket.kind}, face {pocket.face})",
                album.DebugOpenSpreadId == AlbumRoad.SpreadId && album.DebugRoadReveals == reveals + 1 && pocket.kind == "Card" && pocket.face);
            album.Close();
            yield return Frames(3);
            _campaign.Save();
            _campaign.DebugReload();
            AlbumScreen.DebugNewSession();
            p = _campaign.Profile!;
            if (!screen.IsOpen) screen.Open();
            yield return Frames(3);
            yield return Press(Key.B);
            yield return Until(() => album.IsOpen || _storyScreen.IsOpen, 3);
            yield return Story();
            yield return Until(() => album.IsOpen, 3);
            yield return new WaitForSecondsRealtime(1.0f);
            album.DebugFinishMoments();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            reveals = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.2f);
            var again = album.DebugRoadPockets.FirstOrDefault(x => x.rank == 0);
            yield return Shot("album-reloaded");
            Report($"saved and reloaded: pocket 0 still filled ({again.kind}, face {again.face}), no second reveal ({reveals} -> {album.DebugRoadReveals}), one copy ({Count(p)})",
                again.kind == "Card" && again.face && album.DebugRoadReveals == reveals && Count(p) == 1);
            album.Close();
            yield return Frames(2);
            var otherSpent = p.DpSpent.Where(kv => kv.Key != Ledger.RoadFare && kv.Value != spent0.GetValueOrDefault(kv.Key)).Select(kv => kv.Key).ToList();
            int earned = p.DpEarned.Values.Sum() - earned0.Values.Sum();
            Report($"DP before {dp0:N0}, after {p.Dp:N0}: -{dp0 - p.Dp} = the fare only (road.fare +{p.DpSpent.GetValueOrDefault(Ledger.RoadFare) - spent0.GetValueOrDefault(Ledger.RoadFare)}); earned +{earned}; other sinks moved [{string.Join(",", otherSpent)}]; copies {copies0} -> {p.Collection.All.Count()}",
                dp0 - p.Dp == (free ? 0 : road.Fare(0)) && earned == 0 && otherSpent.Count == 0 && p.Collection.All.Count() == copies0 + 1);
            Debug.Log($"road save clear: done, {bad} failed");
        }
    }
}
#endif
