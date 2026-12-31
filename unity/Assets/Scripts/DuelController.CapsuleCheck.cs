#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-capsulecheck &lt;folder&gt;` (with -mods &lt;empty folder&gt;; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.5, stage U1): Gus's
    /// Time Capsule as a player meets it, on its own scratch save at the window's size. Every box ships "no" today, so the check
    /// first proves the shut mode changes nothing, then writes a fixture vault (box c2002: real packs opened from the pack
    /// catalog, sealed builds that pass the gate, made-up ratings; the harness's CapsuleFixtures, ported) into its own -mods
    /// folder and swaps it in. Rows: the unlock scene once and the hub's tab; the boxes; the shelf (filled once, nothing paid);
    /// the pay confirm; the entry paid once and the shelf unchanged by paying; the pack replay (display only, saved per pack,
    /// nothing in your binder; all twelve packs shown, the last before "To the build"); a reload mid-capsule (no reroll, no second
    /// charge); a tape with no Auto-build and no hand editor can't be paid; the focus after a confirm or a picker; Leave's arming
    /// cleared by any other action; Auto-build; five rounds (real duels: a conceded loss, one left by a reload (one loss, counted
    /// once, no clock), a draw in the app, wins); the seat's close line; the free play's picks back; the day's count; the quit
    /// warning; the end card and capsuleall's scene; the Log; the free seat; Leave (the same capsule back, no refund, the same
    /// seed); a 5-0 pin (round 5 a real duel); your record, binder, seen.txt and deck library untouched; a free duel after it;
    /// a save with no capsule lines, in the app too; the pad's back; DP moved only by the capsule's own kinds. Every shot goes
    /// through the text rule. JAK-153's pay rows (5c, 6c, 10p, 11p, 11c, 12p, 14p, 16p, 16w, 16b, 17p, 18): the shelf's seat,
    /// deposit and pay table, the confirm's total taken now, a conceded or left round paying nothing (marked C, "conceded"), a
    /// played win's pay, the finish's bonus, prize and deposit back, the free seat's table, Leave's warning (the deposit lost, the
    /// round pay kept), each number on screen checked against the engine's result fields, the level data and SittingPay.
    /// `-capsulemutant &lt;name&gt;` switches one rule off (count, nopay, shelf, left, quit) so its row must fail.
    /// Stage U3 (after U2's E rows): Gus's wall, rows W1-W9: the way in from the shelf and the end card, a pin's list in the card
    /// view (exactly the saved list, read only), a frame asked twice and paid once at capsule.frame with its trim, a re-frame for a
    /// higher tape, short of DP, the cover's line, save and load, the Log, B; `-capsulemutant wall:noarm` / `wall:list` fail W3 / W2.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator CapsuleCheck(string folder, string mutant)
        {
            CampaignState.DebugCapsuleMutant = mutant;
            if (CampaignState.DebugCapsuleMutant.Length > 0) Debug.Log($"capsule check: MUTANT {CampaignState.DebugCapsuleMutant}");
            Application.logMessageReceived += RowsThrew("capsule check", "CapsuleCheckRows");
            // (seen.txt may be written in this run, as a player's would be: the rows prove the capsule's duels never write it.)
            bool seenInChecks = DeckEditor.SeenInChecks;
            DeckEditor.SeenInChecks = true;
            try { yield return CapsuleCheckRows(folder); }
            finally
            {
                CampaignScreen.DebugAfterCapsulePay = null;
                CampaignScreen.DebugNoHandEditor = false;
                CampaignScreen.HoldRoadInvite = false;
                DeckEditor.SeenInChecks = seenInChecks;
            }
            Debug.Log("capsule check: done");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private IEnumerator CapsuleCheckRows(string folder)
        {
            Directory.CreateDirectory(folder);
            int shots = 0, bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"capsule check: {(ok ? "ok  " : "FAIL")} {RoadAscii(what)}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            string size = $"{Screen.width}x{Screen.height}";
            IEnumerator Shot(string name, bool rule = true)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                var file = $"capsule-{size}-{shots++:00}-{name}";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, file + ".png"));
                if (rule) yield return TextRule(file, (w, ok) => Report(w, ok), listFolder: folder);
                yield return null;
            }
            IEnumerator ReadStory(string when)
            {
                for (float t = Time.realtimeSinceStartup + 90; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                Debug.Log($"capsule check: story ({when}) read");
            }
            bool YourTurnWaits() => _runner != null && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
            var screen = _campaignScreen;
            bool Press1(string key)
            {
                bool ok = screen.DebugCapsulePress(key);
                if (!ok) Debug.Log($"capsule check: (no button \"{key}\" on {screen.CapsulePanel}: {string.Join(", ", screen.CapsuleButtons.Keys)})");
                return ok;
            }
            Profile? Saved() => Profile.Load(_campaign.SavePath);
            List<string> Rows(string prefix) => screen.CapsuleRows.Where(r => r.StartsWith(prefix)).ToList();
            // The texts on the capsule's screen now, tags out (the words a player reads, JAK-153's pay rows).
            List<string> CapsuleTexts() => screen.DebugCapsuleRoot == null ? new List<string>()
                : screen.DebugCapsuleRoot.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled).Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).ToList();
            // A result's pay box as drawn (its "paybox |" rows, one line each) and the engine's fields under it.
            string PayBox() => string.Join(" / ", Rows("paybox |").Select(r => r.Substring(9)));
            CampaignScreen.HoldRoadInvite = true;
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            yield return new WaitForSecondsRealtime(1.2f);
            Debug.Log($"capsule check: window {size}");

            // ---- 0. A fresh save: the Library open, every scene seen but the capsule's ---------------------------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var p = _campaign.Profile!;
            var real = _campaign.Capsules;
            DebugSetDp(p, 20_000);
            int ledgerStart = p.Dp - Ledger.Net(p); // (DP - the ledger's net: fixed while every DP move goes through the ledger)
            p.LibraryOpen = true;
            // (Every accomplishment and career tier already earned: a capsule duel then pays nothing in the Scorebook, so the DP
            // rows see the entries alone, as -roadcheck does.)
            foreach (var acc in _campaign.Career.All)
                p.Career.Earned[acc.Id] = new AccRecord { Id = acc.Id, Times = acc.Scope is AccScope.Duel or AccScope.Event ? 1 : 0, Tier = acc.Scope == AccScope.Career ? acc.Tiers.Count : 0, First = "2026-01-01" };
            p.AlbumOpened = true;
            foreach (var seen in new[] { "album-gift", "album-tip:front", "album-tip:spreads" }) p.Seen.Add(seen);
            foreach (var sc in _story.Scenes.Where(sc => !real.IsTrigger(sc.Trigger))) Story.MarkSeen(p, sc);
            _campaign.Save();
            var capScenes = _story.Scenes.Where(sc => real.IsTrigger(sc.Trigger)).Select(sc => sc.Id).ToList();
            Report($"0. capsules.txt loads: {real.Boxes.Count} boxes ({real.Boxes.Count(b => b.Ships)} ship), {real.Levels.Count} tapes, {real.Seats.Count} seats, host {real.Host}; "
                + $"problems that aren't a missing vault: {real.Problems.Count(x => !x.Contains("vault"))}; the capsule's scenes in story.txt: {string.Join(", ", capScenes)}",
                real.Boxes.Count > 0 && real.Levels.Count > 0 && real.Seats.Count > 0 && real.Host.Length > 0);

            // ---- 1. Shut: no box ships, so the hub is the same as with no capsule data at all -------------------------------------------
            // (The check's own data: capsules.txt with every box "ships no", whatever the real file ships.)
            var capsulesText = File.ReadAllText(Path.Combine(_campaign.DataFolder, Capsules.FileName));
            var shutText = capsulesText.Replace("| ships yes", "| ships no");
            var shut = Capsules.Parse(shutText, _roster, id => (string?)null, c => _cardPack!.Get(c) != null);
            _campaign.DebugSwapCapsules(shut);
            screen.Open();
            yield return Frames(4);
            var shutTabs = screen.DebugDistricts().tabs;
            bool shutTab = screen.DebugCapsuleTabShown;
            string shutTitle = screen.DebugMapTitle;
            screen.Close();
            _campaign.DebugSwapCapsules(Capsules.Empty);
            screen.Open();
            yield return Frames(4);
            var emptyTabs = screen.DebugDistricts().tabs;
            string emptyTitle = screen.DebugMapTitle;
            screen.Close();
            _campaign.DebugSwapCapsules(shut);
            Report($"1. every box ships no: the mode is shut (open {_campaign.CapsuleOpen}, due {_campaign.CapsuleDue}), no back room tab ({shutTab}); the hub lists [{string.Join(", ", shutTabs)}] as with no capsule data [{string.Join(", ", emptyTabs)}]",
                !_campaign.CapsuleOpen && !_campaign.CapsuleDue && !shutTab && shutTabs.SequenceEqual(emptyTabs) && shutTitle == emptyTitle && !shutTabs.Any(t => t.IndexOf("back room", StringComparison.OrdinalIgnoreCase) >= 0));

            // ---- 2. The fixture vault, written into this run's -mods folder and swapped in ---------------------------------------------
            var catalog = _campaign.Shop;
            if (catalog == null) { Report("2. the pack catalog is loaded (the fixture opens real packs)", false); yield break; }
            const string box = "c2002";
            var mix = CapsuleVault.Boxes(capsulesText).First(b => b.id == box).mix;
            var vaultFolder = Path.Combine(_campaign.ModsRoot, "capsule-check-vault");
            Directory.CreateDirectory(vaultFolder);
            var vaultPath = Path.Combine(vaultFolder, box + ".txt");
            float t0 = Time.realtimeSinceStartup;
            File.WriteAllText(vaultPath, CapsuleFixtureVault(_cardPack!, catalog, box, mix, 48, 1));
            var shipped = string.Join("\n", shutText.Split('\n').Select(l => l.StartsWith("box: " + box + " ", StringComparison.Ordinal) ? l.Replace("| ships no", "| ships yes") : l));
            var fixture = Capsules.Parse(shipped, _roster, id => id == box ? File.ReadAllText(vaultPath) : null, c => _cardPack!.Get(c) != null);
            _campaign.DebugSwapCapsules(fixture);
            var fb = fixture.Box(box);
            Report($"2. the fixture vault ({vaultPath}, {(Time.realtimeSinceStartup - t0):0.0} s): box {box} playable {fb?.Vault.Playable}, {fb?.Vault.Pools.Count} pools; the mode opens ({_campaign.CapsuleOpen}), its scene due ({_campaign.CapsuleDue})",
                fb != null && fb.Ships && fb.Vault.Playable && _campaign.CapsuleOpen && _campaign.CapsuleDue && vaultPath.StartsWith(_campaign.ModsRoot));

            // ---- 3. The unlock scene once; the hub's tab last --------------------------------------------------------------------------
            screen.Open();
            yield return Until(() => _storyScreen.IsOpen, 4);
            bool played = _storyScreen.IsOpen;
            yield return ReadStory("unlock");
            yield return Until(() => screen.IsOpen, 4);
            bool seenSaved = Saved()?.Seen.Contains(Capsules.UnlockScene) == true;
            if (screen.IsOpen) screen.Close();
            screen.Open();
            yield return new WaitForSecondsRealtime(0.8f);
            bool again = _storyScreen.IsOpen;
            if (!screen.IsOpen) screen.Open();
            yield return Frames(3);
            var tabs = screen.DebugDistricts().tabs;
            yield return Shot("hub");
            Report($"3. the next Open plays {Capsules.UnlockScene} ({played}), saved as seen ({seenSaved}); the Open after plays nothing ({!again}); the hub lists the back room last: [{string.Join(", ", tabs)}]; title \"{screen.DebugMapTitle}\" never cut mid-line ({!screen.DebugMapTitleCut})",
                played && seenSaved && !again && !_campaign.CapsuleDue && screen.DebugCapsuleTabShown && tabs.LastOrDefault()?.IndexOf("back room", StringComparison.OrdinalIgnoreCase) >= 0
                && !screen.DebugMapTitleCut && screen.DebugMapTitle.Length > 0);

            // ---- 4. The boxes -------------------------------------------------------------------------------------------------------
            var dpStart = SnapshotDp(p);
            bool clicked = screen.DebugClickCapsuleTab();
            yield return Frames(3);
            yield return Shot("boxes");
            var boxRows = Rows("box ");
            Report($"4. the tab ({clicked}) opens the boxes ({screen.CapsulePanel}): {string.Join(" / ", boxRows)}",
                clicked && screen.CapsuleShown && screen.CapsulePanel == "boxes" && boxRows.Count == 1 && boxRows[0].StartsWith("box " + box));

            // ---- 5. The shelf: filled once on the first look, nothing paid; the house rules before paying ----------------------------------
            Press1("box:" + box);
            yield return Frames(3);
            yield return Shot("shelf");
            var labels = Rows("label ");
            var rules = Rows("rule | ");
            var shelf5 = p.Capsule.Boxes.TryGetValue(box, out var bs5) ? bs5.Shelf.ToList() : new List<int>();
            var savedShelf = Saved()?.Capsule.Boxes.TryGetValue(box, out var sbs) == true ? sbs!.Shelf.ToList() : new List<int>();
            Report($"5. the shelf ({screen.CapsulePanel}): {labels.Count} labels ({string.Join(" / ", labels)}), saved as [{string.Join(",", savedShelf)}]; {rules.Count} house rules; DP {dpStart.Dp} -> {p.Dp}",
                screen.CapsulePanel == "shelf" && labels.Count == fixture.Rules.Shelf && shelf5.Count == fixture.Rules.Shelf && savedShelf.SequenceEqual(shelf5)
                && rules.Count == 7 && rules.Any(r => r.Contains("nothing joins your binder")) && rules.Any(r => r.Contains("Scorebook"))
                && labels.All(l => l.Contains("stars ")) && p.Dp == dpStart.Dp && p.Capsule.Active == null);
            // ---- 5c. JAK-153: the house rules say how it pays; each label names the seat and the deposit; the pay table is the tape's own --
            {
                var lv5 = fixture.Level(0)!;
                int dep0 = CapsulePlay.Deposit(fixture, 0), seat0 = CapsulePlay.Entry(fixture, 0);
                string wantPay = $"pay | tape 0 | win {lv5.WinPay} | loss {lv5.LossPay} | finish {lv5.FinishBonus} | prize4 {lv5.Prize4} | prize5 {lv5.Prize5} | deposit {dep0} | best {CapsulePlay.SittingPay(fixture, 0, "WWWWW", false)}";
                var payRow = Rows("pay |").FirstOrDefault() ?? "(none)";
                bool says = rules.Any(r => r.Contains("Conceding pays nothing")) && rules.Any(r => r.Contains("A loss you play out pays a little"))
                    && rules.Any(r => r.Contains("of the finish bonus for each round played out") && r.Contains("deposit back")) && !rules.Any(r => r.Contains("Finish all")) && rules.Any(r => r.Contains("Leave early and you lose the seat and the deposit") && r.Contains("yours to keep"))
                    && !rules.Any(r => r.Contains("pays no DP"));
                bool depositShown = labels.All(l => l.Contains($"| entry {seat0} | deposit {dep0} | paid"));
                var labelTexts = CapsuleTexts().Where(t => t.Contains("Seat ") && t.Contains("deposit")).ToList();
                Report($"5c. the shelf pays (JAK-153): the rules say so ({says}); each label: seat {seat0} and deposit {dep0} ({depositShown}; on screen \"{labelTexts.FirstOrDefault()}\"); the pay table \"{payRow}\" = the tape's (\"{wantPay}\")",
                    dep0 > 0 && lv5.WinPay > 0 && says && depositShown && labelTexts.Count == fixture.Rules.Shelf && labelTexts.All(t => t.Contains($"{seat0:N0} DP") && t.Contains($"{dep0:N0} DP"))
                    && payRow == wantPay && CapsuleTexts().Any(t => t == $"{lv5.WinPay:N0} DP") && CapsuleTexts().Any(t => t == $"+{lv5.Prize5:N0} DP"));
            }
            screen.HideCapsule();
            _campaign.DebugReload();
            p = _campaign.Profile!;
            screen.DebugCapsuleView("shelf:" + box);
            yield return Frames(2);
            Report($"5. reloaded: the same shelf [{string.Join(",", p.Capsule.Boxes[box].Shelf)}] (a second look never changes it)", p.Capsule.Boxes[box].Shelf.SequenceEqual(shelf5) && Rows("label ").SequenceEqual(labels));
            bool back5 = CapsuleControllerBack();
            yield return Frames(2);
            Report($"5. the pad's B on the shelf: back one step to the boxes ({back5}, {screen.CapsulePanel})", back5 && screen.CapsulePanel == "boxes" && screen.CapsuleShown);
            Press1("box:" + box);
            yield return Frames(2);

            // ---- 5b. A tape with no Auto-build while nobody can build by hand: its labels can't be paid for, with the reason --------
            {
                int levelOpen = p.Capsule.LevelOpen;
                var noAuto = fixture.Levels.FirstOrDefault(l => !l.AutoBuild);
                if (noAuto == null) Report("5b. capsules.txt has a tape with autobuild no (Tape 4)", false);
                else
                {
                    CampaignScreen.DebugNoHandEditor = true;
                    p.Capsule.LevelOpen = noAuto.Level;
                    screen.DebugCapsulePickTape(noAuto.Level);
                    yield return Frames(2);
                    var blocked = Rows("label ");
                    bool none = !screen.CapsuleButtons.Keys.Any(k => k.StartsWith("label:", StringComparison.Ordinal));
                    yield return Shot("no-autobuild");
                    Report($"5b. Tape {noAuto.Level} (autobuild no) with no hand editor: no label can be paid for ({none}), each says why: {blocked.FirstOrDefault()}",
                        none && blocked.Count > 0 && blocked.All(l => l.Contains("blocked: ") && l.Contains("no Auto-build")) && p.Capsule.Active == null);
                    CampaignScreen.DebugNoHandEditor = false;
                    p.Capsule.LevelOpen = levelOpen;
                    screen.DebugCapsulePickTape(0);
                    yield return Frames(2);
                    Report($"5b. the focus after picking a tape goes back to its select box ({screen.DebugCapsuleFocusKey})", screen.DebugCapsuleFocusKey == "pick:tape");
                    Press1("pick:box");
                    yield return Frames(2);
                    bool pickerOpen = Picker.AnyOpen;
                    Picker.Close();
                    yield return Frames(3);
                    Report($"5b. the box picker ({pickerOpen}) closed with no choice: the focus back on its select box ({screen.DebugCapsuleFocusKey}), still the shelf ({screen.CapsulePanel})",
                        pickerOpen && screen.DebugCapsuleFocusKey == "pick:box" && screen.CapsulePanel == "shelf");
                }
            }

            // ---- 6. The pay confirm; the entry paid once; the shelf unchanged by paying ---------------------------------------------------
            int pool = shelf5[0];
            int entry = CapsulePlay.Entry(fixture, 0), deposit = CapsulePlay.Deposit(fixture, 0);
            Press1("label:0");
            yield return Frames(3);
            yield return Shot("confirm");
            Report($"6. a label asks first ({screen.CapsulePanel}: {Rows("confirm").FirstOrDefault()}); nothing paid yet (DP {p.Dp})",
                screen.CapsulePanel == "confirm" && p.Dp == dpStart.Dp && p.Capsule.Active == null);
            {
                // JAK-153: the confirm names the total taken now (the seat and the deposit), on its line and its Pay button, and the pay.
                var confirmRow = Rows("confirm").FirstOrDefault() ?? "";
                var texts6 = CapsuleTexts();
                string payLabel = texts6.FirstOrDefault(t => t.StartsWith("Pay ")) ?? "(none)";
                string totalLine = texts6.FirstOrDefault(t => t.Contains("taken now")) ?? "(none)";
                var payLine6 = Rows("payline |").FirstOrDefault() ?? "(none)";
                var lv = fixture.Level(0)!;
                Report($"6c. the confirm's total taken now: \"{totalLine}\", the button \"{payLabel}\" ({confirmRow}); {payLine6}",
                    confirmRow.Contains($"seat {entry} | deposit {deposit} | taken {entry + deposit}") && payLabel == $"Pay {entry + deposit:N0} DP and open it"
                    && totalLine.Contains($"{entry:N0} DP") && totalLine.Contains($"{deposit:N0} DP") && totalLine.Contains($"{entry + deposit:N0} DP taken now")
                    && payLine6.Contains($"{lv.WinPay:N0} a win") && payLine6.Contains($"{lv.LossPay:N0} a loss played out") && payLine6.Contains($"finish bonus {lv.FinishBonus:N0}")
                    && texts6.Any(t => t.Contains("The deposit comes back") && t.Contains("or if nobody's left to seat you")));
            }
            Press1("cancel");
            yield return Frames(2);
            Report($"6. \"Not yet\": back on the shelf ({screen.CapsulePanel}), the focus on the label that opened it ({screen.DebugCapsuleFocusKey})",
                screen.CapsulePanel == "shelf" && screen.DebugCapsuleFocusKey == "label:0" && p.Capsule.Active == null);
            Press1("label:0");
            yield return Frames(2);
            bool back6 = CapsuleControllerBack();
            yield return Frames(2);
            Report($"6. B on the confirm ({back6}): the confirm gone, the shelf ({screen.CapsulePanel}), the focus on its label ({screen.DebugCapsuleFocusKey}), nothing paid",
                back6 && screen.CapsulePanel == "shelf" && screen.DebugCapsuleFocusKey == "label:0" && p.Dp == dpStart.Dp && p.Capsule.Active == null);
            Press1("label:0");
            yield return Frames(2);
            int dp6 = p.Dp, ledger6 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry), counter6 = p.Capsule.Counter, held6 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit);
            if (CampaignState.DebugCapsuleMutant == "nopay") CampaignScreen.DebugAfterCapsulePay = before => DebugSetDp(_campaign.Profile!, before);
            Press1("pay");
            yield return Frames(3);
            var saved6 = Saved();
            var shelf6 = p.Capsule.Boxes[box].Shelf.ToList();
            Report($"6. Pay: the seat and the deposit once, DP {dp6} -> {p.Dp} (seat {entry}, deposit {deposit}), {Ledger.CapsuleEntry} +{p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - ledger6}, {Ledger.CapsuleDeposit} +{p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) - held6}; the ledger reconciles (DP - net {p.Dp - Ledger.Net(p)} = {ledgerStart} at the start); the sitting saved (pool {saved6?.Capsule.Active?.Pool}, phase {saved6?.Capsule.Active?.Phase}, deposit {saved6?.Capsule.Active?.Deposit}, counter {counter6} -> {saved6?.Capsule.Counter}); the status \"{screen.DebugCapsuleStatus}\"",
                dp6 - p.Dp == entry + deposit && p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - ledger6 == entry && p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) - held6 == deposit
                && p.Dp - Ledger.Net(p) == ledgerStart && saved6?.Capsule.Active?.Pool == pool && saved6.Capsule.Active.Deposit == deposit
                && saved6.Capsule.Active.Phase == CapsulePhase.Open && saved6.Capsule.Counter == counter6 + 1 && saved6.Dp == p.Dp && screen.DebugCapsuleStatus.Contains($"Paid {entry + deposit:N0} DP"));
            Report($"6. the shelf is unchanged by paying: [{string.Join(",", shelf5)}] -> [{string.Join(",", shelf6)}]", shelf6.SequenceEqual(shelf5));

            // ---- 7. The pack replay: one pack a press, saved each time, nothing in your binder, no value or new mark -----------------------
            var a = p.Capsule.Active!;
            int binder = p.Collection.All.Count(), seenCount = p.Seen.Count;
            yield return Shot("packs-cut");
            Press1("leave");
            bool armed7 = screen.DebugCapsuleArmed;
            Press1("openone");
            yield return Frames(3);
            Report($"7. Leave armed ({armed7}), then a pack opened: the \"click again\" is gone ({!screen.DebugCapsuleArmed}), the capsule still on ({p.Capsule.Active != null})",
                armed7 && !screen.DebugCapsuleArmed && p.Capsule.Active != null);
            yield return Shot("pack");
            var pulls = Rows("pull ");
            var expect = a.Packs[0].Pulls.Select((x, i) => $"pull 0.{i} | {x.Code} | {x.Rarity}").ToList();
            var texts = screen.DebugCapsuleRoot != null ? screen.DebugCapsuleRoot.GetComponentsInChildren<Text>().Select(x => x.text).ToList() : new List<string>();
            bool noValue = !texts.Any(x => x.Contains("(new)") || x.Contains("NEW") || x.Contains("Sell") || x.Contains("worth") || x.Contains("value"));
            Report($"7. one press, one pack ({screen.CapsulePanel}): {pulls.Count} pulls, as stored at payment ({pulls.SequenceEqual(expect)}); saved opened {Saved()?.Capsule.Active?.Opened}; your binder {binder} -> {p.Collection.All.Count()} cards; no value, sell or new mark on screen ({noValue})",
                screen.CapsulePanel == "packs" && pulls.Count == 9 && pulls.SequenceEqual(expect) && Saved()?.Capsule.Active?.Opened == 1 && p.Collection.All.Count() == binder && noValue);

            // ---- 8. A reload mid-capsule: the same sitting, no reroll, no second charge ---------------------------------------------------
            var seed8 = a.Seed;
            var packs8 = string.Join(";", a.Packs.SelectMany(k => k.Pulls).Select(x => x.Code));
            int dp8 = p.Dp, ledger8 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry);
            screen.HideCapsule();
            _campaign.DebugReload();
            p = _campaign.Profile!;
            screen.OpenCapsule();
            yield return Frames(3);
            a = p.Capsule.Active!;
            Report($"8. reloaded mid-capsule: the same seed ({a.Seed == seed8}), the same packs ({string.Join(";", a.Packs.SelectMany(k => k.Pulls).Select(x => x.Code)) == packs8}), pack {a.Opened} on {screen.CapsulePanel}; DP {dp8} -> {p.Dp}, no second entry",
                a.Seed == seed8 && string.Join(";", a.Packs.SelectMany(k => k.Pulls).Select(x => x.Code)) == packs8 && a.Opened == 1 && screen.CapsulePanel == "packs"
                && p.Dp == dp8 && p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == ledger8);
            Press1("leave");
            bool armed8 = screen.DebugCapsuleArmed;
            bool back8 = CapsuleControllerBack();
            yield return Frames(2);
            Report($"8. B on an armed Leave ({armed8}, {back8}): disarmed ({!screen.DebugCapsuleArmed}), still the packs ({screen.CapsulePanel}), the capsule kept ({p.Capsule.Active != null})",
                armed8 && back8 && !screen.DebugCapsuleArmed && screen.CapsulePanel == "packs" && p.Capsule.Active != null);

            // ---- 9. Every pack one at a time, the last one too; To the build; Auto-build; the seat card --------------------------------
            {
                var shown = new List<int>();
                bool same = true;
                for (int k = a.Opened; k < a.Packs.Count; k++)
                {
                    Press1("openone");
                    yield return Frames(2);
                    var got = Rows("pull ");
                    var want = a.Packs[k].Pulls.Select((x, i) => $"pull {k}.{i} | {x.Code} | {x.Rarity}").ToList();
                    if (screen.CapsulePanel == "packs" && got.SequenceEqual(want)) shown.Add(k + 1); else same = false;
                }
                yield return Shot("last-pack");
                bool lastPack = screen.CapsulePanel == "packs" && screen.CapsuleButtons.ContainsKey("tobuild") && !screen.CapsuleButtons.ContainsKey("openone");
                Report($"9. one pack a press, each pack's cards those stored ({same}): packs {a.Opened - shown.Count + 1}..{a.Opened} shown, the last (12th) too, then \"To the build\" ({lastPack}); saved opened {Saved()?.Capsule.Active?.Opened} of {a.Packs.Count}",
                    same && lastPack && a.Opened == a.Packs.Count && Saved()?.Capsule.Active?.Opened == a.Packs.Count && shown.Contains(a.Packs.Count));
                Press1("tobuild");
                yield return Frames(3);
                Report($"9. To the build: the build ({screen.CapsulePanel}: {Rows("build").FirstOrDefault()})", screen.CapsulePanel == "build" && screen.CapsuleButtons.ContainsKey("autobuild"));
            }
            yield return Shot("build");
            Press1("leave");
            bool armed9 = screen.DebugCapsuleArmed;
            Press1("autobuild");
            yield return Frames(3);
            bool disarmedAuto = !screen.DebugCapsuleArmed;
            var deck9 = p.Capsule.Active?.Deck;
            var problems9 = deck9 != null ? CapsulePlay.DeckProblems(p.Capsule, deck9, _cardPack!) : new List<string> { "no deck" };
            yield return Shot("seat");
            var seatRow = Rows("seat |").FirstOrDefault() ?? "";
            var costRow = Rows("cost |").FirstOrDefault() ?? "";
            Report($"9. Auto-build: a legal deck ({deck9?.Main.Count}+{deck9?.Extra.Count}, problems: {string.Join("; ", problems9)}), saved; the seat card ({screen.CapsulePanel}): {seatRow}; the day's cost line \"{costRow}\"; your binder unchanged ({p.Collection.All.Count()})",
                deck9 != null && problems9.Count == 0 && Saved()?.Capsule.Active?.Deck != null && screen.CapsulePanel == "seat" && seatRow.Contains("round 1") && screen.CapsuleButtons.ContainsKey("duel")
                && screen.CapsuleButtons.ContainsKey("rebuild") && screen.CapsuleButtons.ContainsKey("leave") && p.Collection.All.Count() == binder);
            // The cost line is rewritten while the seat card shows: stale words on it are gone within a few frames.
            screen.DebugCapsuleCostStale();
            var stale9 = screen.DebugCapsuleCostShown;
            yield return Frames(12);
            var want9 = _campaign.CostText(CalendarEvents.Capsule);
            Report($"9c. the seat card's cost line refreshes itself: \"{stale9}\" -> \"{screen.DebugCapsuleCostShown}\" (the day's line \"{want9}\")",
                stale9 == "stale" && want9.Length > 0 && screen.DebugCapsuleCostShown == want9);
            // Leave's "click again" lasts until anything else happens: Auto-build, Rebuild, Keep.
            Press1("leave");
            bool armedSeat = screen.DebugCapsuleArmed;
            Press1("rebuild");
            yield return Frames(2);
            bool disarmedRebuild = !screen.DebugCapsuleArmed && screen.CapsulePanel == "build";
            Press1("leave");
            bool armedBuild = screen.DebugCapsuleArmed;
            Press1("keep");
            yield return Frames(2);
            Report($"9. Leave armed then Auto-build ({armed9} -> disarmed {disarmedAuto}), then Rebuild ({armedSeat} -> {disarmedRebuild}), then Keep ({armedBuild} -> {!screen.DebugCapsuleArmed}): never left armed; back on the seat ({screen.CapsulePanel}), the capsule kept",
                armed9 && disarmedAuto && armedSeat && disarmedRebuild && armedBuild && !screen.DebugCapsuleArmed && screen.CapsulePanel == "seat" && p.Capsule.Active != null);
            // What the capsule's duels must never touch (rows 18): your record, EXP, binder, seen.txt and the deck library.
            int exp0 = p.Exp, played0 = p.DuelsPlayed;
            string record0 = CapsuleRecordWords(p), binder0 = CapsuleBinderWords(p);
            string seenPath = Path.Combine(_library.OwnFolder, "seen.txt"), seen0 = File.Exists(seenPath) ? File.ReadAllText(seenPath) : "(none)";
            string library0 = CapsuleFolderWords(_library.OwnFolder);
            var picks0 = (_pickCharacter[0], _pickDeck[0], _pickCharacter[1], _pickDeck[1]);

            // ---- 10. Round 1, a real duel, conceded: a loss, counted once ------------------------------------------------------------------
            int duels0 = p.Career.Total("duels"), left0 = p.Career.Total("left"), conceded0 = p.Career.Total("conceded");
            int deckDuels() => p.Career.Decks.TryGetValue(CampaignState.CapsuleDeckName(box), out var cd) ? cd.Duels : 0;
            int deck0 = deckDuels();
            var seat10 = _campaign.CapsuleNextSeat();
            var cal = _campaign.Calendar;
            int week0 = cal?.State.DuelsWeek ?? -1, ev0 = CapsuleEventDuels(cal);
            var seatPay10 = Rows("roundpay |").FirstOrDefault() ?? "(none)";
            var lv0 = fixture.Level(0)!;
            int dp10 = p.Dp;
            Press1("duel");
            yield return Until(YourTurnWaits, 60);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("duel", rule: false);
            var live10 = Saved()?.Capsule.Live;
            bool quitWarns = _menu.QuitLoses();
            bool dueling = _capsuleDuel != null && _runner != null && !screen.CapsuleShown && Saved()?.LiveDuel == null && CampaignDuelLive;
            // The live seat (what the duel's CPU was given, DuelController.Character) at Capsules.Skill, full strength.
            var seated10 = _seatedStyles[1];
            bool versus = _players.Length > 1 && _players[1].Id == seat10.Opponent.Id && Math.Abs(_players[1].Skill - Capsules.Skill) < 1e-9
                          && seated10 != null && seated10.Id == seat10.Opponent.Id && seated10.Skill == Capsules.Skill && Capsules.Skill == Ygo.Engine.AI.Personality.FullSkill;
            Report($"10. Duel!: a real capsule duel against {seat10.Opponent.Name} (skill {(_players.Length > 1 ? _players[1].Skill : -1)}, the live seat {seated10?.Skill ?? -1:0.00}), live in the save as capsulelive {live10}, never as Profile.LiveDuel ({dueling}); the menu's Quit warns the round is lost ({quitWarns})",
                live10 != null && dueling && versus && quitWarns);
            _lastCapsuleResult = null;
            ConcedeDuel();
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "result", 10);
            yield return Shot("loss-result");
            var r10 = _lastCapsuleResult;
            Report($"10. conceded: a loss ({p.Capsule.Active?.Results}: C, a loss conceded), round {p.Capsule.Active?.Round}; the Scorebook counts it once: duels {duels0} -> {p.Career.Total("duels")}, conceded {conceded0} -> {p.Career.Total("conceded")}, the \"Capsule {box}\" row {deck0} -> {deckDuels()}; nothing live after",
                r10 != null && r10.Recorded && !r10.Won && p.Capsule.Active?.Results == "C" && p.Capsule.Active.Round == 2 && p.Career.Total("duels") == duels0 + 1
                && p.Career.Total("conceded") == conceded0 + 1 && deckDuels() == deck0 + 1 && Saved()?.Capsule.Live == null && screen.CapsulePanel == "result");
            // JAK-153: the seat card said what the round pays; a conceded loss pays nothing, and its result says so.
            Report($"10p. the seat card before it: \"{seatPay10}\"; conceded: pays nothing (round pay {r10?.RoundPay}, played {r10?.Played}, DP {dp10} -> {p.Dp}); the pay box \"{PayBox()}\"",
                seatPay10.Contains($"a win pays {lv0.WinPay:N0} DP") && seatPay10.Contains($"a loss played out {lv0.LossPay:N0} DP") && seatPay10.Contains("Conceding pays nothing")
                && r10 != null && r10.RoundPay == 0 && !r10.Played && r10.FinishPay == 0 && r10.PrizePay == 0 && r10.DepositBack == 0 && p.Dp == dp10
                && Rows("paybox |").FirstOrDefault() == "paybox | Conceded: this round paid nothing." && PayBox().Contains($"Round pay so far: 0 DP") && PayBox().Contains($"{deposit:N0} DP deposit"));
            // The day: a conceded loss moves no clock (GameCalendar.Counts: natural ends only, as for any duel); row 13's draw does.
            Report($"10. a conceded round moves no clock: duels this week {week0} -> {cal?.State.DuelsWeek}, the capsule event's duels today {ev0} -> {CapsuleEventDuels(cal)} (day {cal?.Day})",
                cal != null && cal.State.DuelsWeek == week0 && CapsuleEventDuels(cal) == ev0);
            // The seat's words: a regular's close line from capsules.txt, on the board and the result panel.
            var closes = capsulesText.Split('\n').Where(l => l.StartsWith($"seatline: {seat10.Opponent.Id} | close | ", StringComparison.Ordinal))
                .Select(l => l.Substring(l.IndexOf("| close | ", StringComparison.Ordinal) + 10).Trim()).ToList();
            Report($"10. {seat10.Opponent.Id}'s line after the duel is one of its close lines ({closes.Count}): \"{_lastCapsuleLine}\", on the result panel ({Rows("result |").Any(r => r.Contains(_lastCapsuleLine))})",
                seat10.IsGus || (closes.Contains(_lastCapsuleLine) && Rows("result |").Any(r => r.Contains(_lastCapsuleLine))));
            // Gus's own seat: his win line when he wins, his lose line when you do (the line picker asked directly, no duel played).
            string GusWord(string when) => capsulesText.Split('\n').Where(l => l.StartsWith($"seatline: old-gus | {when} | ", StringComparison.Ordinal))
                .Select(l => l.Substring(l.IndexOf($"| {when} | ", StringComparison.Ordinal) + when.Length + 5).Trim()).FirstOrDefault() ?? "";
            var gusWon = CampaignState.CapsuleEndLine(_campaign.Capsules, "old-gus", true, 1, 7, null);
            var gusLost = CampaignState.CapsuleEndLine(_campaign.Capsules, "old-gus", true, 0, 7, null);
            Report($"10b. Gus's own lines: he wins \"{gusWon}\", he loses \"{gusLost}\"",
                gusWon.Length > 0 && gusLost.Length > 0 && gusWon != gusLost && gusWon == GusWord("win") && gusLost == GusWord("lose"));
            // The free play's picks are back as soon as the result is handled (never the capsule's two keys).
            Report($"10. the picks are back: you {_pickCharacter[0]}/{_pickDeck[0]}, them {_pickCharacter[1]}/{_pickDeck[1]} (before: {picks0})",
                (_pickCharacter[0], _pickDeck[0], _pickCharacter[1], _pickDeck[1]) == picks0 && !CampaignState.IsCapsuleDeck(_pickDeck[0]) && !CampaignState.IsCapsuleDeck(_pickDeck[1]));
            // The Scorebook's deck row keeps one hash: the deck as base codes.
            uint hash10 = p.Career.Decks.TryGetValue(CampaignState.CapsuleDeckName(box), out var row10) ? row10.Hash : 0;
            uint hashWant = CareerStats.Hash(p.Capsule.Active!.Deck!.Main.Select(c => Ygo.Engine.DeckBuilding.Banlist.BaseCode(c, _cardPack!)).ToList());
            bool back10 = CapsuleControllerBack();
            yield return Frames(2);
            Report($"10. B on a result ({back10}): it waits for its Continue ({screen.CapsulePanel})", back10 && screen.CapsulePanel == "result");
            Press1("continue");
            yield return Until(() => _storyScreen.IsOpen || (screen.CapsuleShown && screen.CapsulePanel == "seat"), 6);
            yield return ReadStory("round 1");
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "seat", 6);

            // ---- 11. Round 2, a real duel left by a reload: one loss at load, counted once as left; the duel's end records nothing ---------
            int duels11 = p.Career.Total("duels"), left11 = p.Career.Total("left");
            int week11 = _campaign.Calendar?.State.DuelsWeek ?? -1, ev11 = CapsuleEventDuels(_campaign.Calendar);
            Press1("duel");
            yield return Until(YourTurnWaits, 60);
            yield return new WaitForSecondsRealtime(0.3f);
            bool live11 = Saved()?.Capsule.Live != null;
            _campaign.DebugReload(); // (the app closed mid-duel and opened again)
            p = _campaign.Profile!;
            var results11 = p.Capsule.Active?.Results;
            bool settledNow = p.Capsule.Live == null && Saved()?.Capsule.Live == null;
            Report($"11. a capsule duel left live ({live11}): the load settles it as that round's loss ({results11}, live now {p.Capsule.Live ?? "none"}), counted once as left: left {left11} -> {p.Career.Total("left")}, duels {duels11} -> {p.Career.Total("duels")}",
                live11 && settledNow && results11 == "CC" && p.Career.Total("left") == left11 + 1 && p.Career.Total("duels") == duels11 + 1);
            uint hash11 = p.Career.Decks.TryGetValue(CampaignState.CapsuleDeckName(box), out var row11) ? row11.Hash : 0;
            Report($"11. the duel left moves no clock (duels this week {week11} -> {_campaign.Calendar?.State.DuelsWeek}, the capsule event's {ev11} -> {CapsuleEventDuels(_campaign.Calendar)}); the Scorebook's \"Capsule {box}\" row keeps one hash, the deck's base codes ({hash10:X8} -> {hash11:X8}, want {hashWant:X8})",
                _campaign.Calendar?.State.DuelsWeek == week11 && CapsuleEventDuels(_campaign.Calendar) == ev11 && hash10 == hashWant && hash11 == hashWant);
            _lastCapsuleResult = null;
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 20);
            yield return new WaitForSecondsRealtime(0.5f);
            Report($"11. the left duel then ends on the board (a win there): nothing recorded ({_lastCapsuleResult == null}), still {p.Capsule.Active?.Results}; counted once in all: duels {duels11} -> {p.Career.Total("duels")}",
                _lastCapsuleResult == null && p.Capsule.Active?.Results == "CC" && p.Career.Total("duels") == duels11 + 1);
            screen.OpenCapsule();
            yield return Frames(3);
            yield return Shot("left-result");
            Report($"11. the capsule screen shows the settled round first ({screen.CapsulePanel}: {string.Join(" / ", Rows("result |"))}), with no day line of another duel (status \"{screen.DebugCapsuleStatus}\")",
                screen.CapsulePanel == "result" && Rows("result |").Any(r => r.Contains("left a capsule duel")) && (_campaign.TurnLine == null || !screen.DebugCapsuleStatus.Contains(_campaign.TurnLine)));
            Report($"11p. the round left pays nothing: the pay box \"{PayBox()}\" ({Rows("paid |").FirstOrDefault()}); DP {dp10} -> {p.Dp}",
                Rows("paybox |").FirstOrDefault() == "paybox | Left mid-way: this round paid nothing." && (Rows("paid |").FirstOrDefault() ?? "").StartsWith("paid | round 0 | finish 0 | prize 0 | deposit 0 | played no") && p.Dp == dp10);
            Press1("continue");
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "seat", 6);
            {
                // The table tonight marks the two losses "conceded", the record line's dots C (their own look: they paid nothing).
                var table11 = Rows("table |");
                var dotLine = CapsuleTexts().FirstOrDefault(t => t.StartsWith("Record ")) ?? "(none)";
                Report($"11c. the seat card: [{string.Join(" / ", table11)}]; \"{dotLine}\"; {Rows("runpay |").FirstOrDefault()}",
                    table11.SequenceEqual(new[] { "table | round 1 | conceded", "table | round 2 | conceded" }) && dotLine.StartsWith("Record 0-2   C C ") && dotLine.Contains("C: conceded, paid nothing")
                    && Rows("runpay |").FirstOrDefault() == $"runpay | paid 0 | deposit {deposit} | free no");
            }

            // ---- 12. Round 3, a real duel won ------------------------------------------------------------------------------------------------
            int dp12 = p.Dp, round12 = p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound);
            Press1("duel");
            yield return Until(YourTurnWaits, 60);
            yield return new WaitForSecondsRealtime(0.3f);
            _lastCapsuleResult = null;
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "result", 10);
            yield return Shot("win-result");
            var r12 = _lastCapsuleResult;
            Report($"12. round 3, a real duel won: {p.Capsule.Active?.Results}, the result panel ({string.Join(" / ", Rows("result |"))})",
                r12 != null && r12.Won && p.Capsule.Active?.Results == "CCW" && Rows("result |").Any(r => r.Contains("You beat")));
            // JAK-153: a win pays as it lands: the engine's RoundPay, the table's win, on the pay box and in DP.
            Report($"12p. the win paid {r12?.RoundPay} (the table's {lv0.WinPay}): DP {dp12} -> {p.Dp}, {Ledger.CapsuleRound} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - round12}; the pay box \"{PayBox()}\"",
                r12 != null && r12.RoundPay == lv0.WinPay && r12.Played && p.Dp == dp12 + r12.RoundPay && p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - round12 == r12.RoundPay
                && Rows("paybox |").FirstOrDefault() == $"paybox | +{r12.RoundPay:N0} DP for the win." && PayBox().Contains($"Round pay so far: {lv0.WinPay:N0} DP") && p.Dp - Ledger.Net(p) == ledgerStart);
            Press1("continue");
            yield return Until(() => _storyScreen.IsOpen || (screen.CapsuleShown && screen.CapsulePanel == "seat"), 6);
            yield return ReadStory("round 3");
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "seat", 6);

            // ---- 13. Round 4: a draw played in the app (the board's end set to a draw) replays the seat; then a win through the engine ------
            var seat13 = _campaign.CapsuleNextSeat();
            int duels13 = p.Career.Total("duels");
            var cal13 = _campaign.Calendar;
            int week13 = cal13?.State.DuelsWeek ?? -1, ev13 = CapsuleEventDuels(cal13);
            Press1("duel");
            yield return Until(YourTurnWaits, 60);
            yield return new WaitForSecondsRealtime(0.3f);
            _lastCapsuleResult = null;
            if (_runner != null && !_announcedResult) { _board.Winner = 2; AnnounceResult(); }
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "result", 10);
            yield return Shot("draw-result");
            var draw = _lastCapsuleResult;
            Report($"13. round 4, a draw in the app: recorded ({draw?.Recorded}, draw {draw?.Draw}), the panel says so ({string.Join(" / ", Rows("result |"))}); counted as one more duel ({duels13} -> {p.Career.Total("duels")}); results still {p.Capsule.Active?.Results}",
                draw != null && draw.Recorded && draw.Draw && Rows("result |").Any(r => r.Contains("draw")) && p.Career.Total("duels") == duels13 + 1 && p.Capsule.Active?.Results == "CCW"
                && draw.RoundPay == 0 && Rows("paybox |").FirstOrDefault() == "paybox | A draw pays nothing. The same seat again.");
            Report($"13. the day counts the draw (a natural end, CalendarEvents.Capsule): duels this week {week13} -> {cal13?.State.DuelsWeek}, the capsule event's duels today {ev13} -> {CapsuleEventDuels(cal13)}, spent {cal13?.Spent} of {cal13?.DayTime}",
                cal13 != null && cal13.State.DuelsWeek == week13 + 1 && CapsuleEventDuels(cal13) == ev13 + 1);
            Press1("continue");
            yield return Until(() => _storyScreen.IsOpen || (screen.CapsuleShown && screen.CapsulePanel == "seat"), 6);
            yield return ReadStory("draw");
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "seat", 6);
            var seat13b = _campaign.CapsuleNextSeat();
            Report($"13. the seat card again: the same round ({p.Capsule.Active?.Round}) and seat ({seat13.Pool} -> {seat13b.Pool}, {seat13.Opponent.Id} -> {seat13b.Opponent.Id}), replay {p.Capsule.Active?.Replays} ({Rows("seat |").FirstOrDefault()})",
                screen.CapsulePanel == "seat" && p.Capsule.Active?.Round == 4 && seat13b.Pool == seat13.Pool && seat13b.Opponent.Id == seat13.Opponent.Id && p.Capsule.Active.Replays == 1
                && (Rows("seat |").FirstOrDefault() ?? "").Contains("round 4"));
            CapsulePlay.BeginDuel(p.Capsule, fixture);
            _campaign.RecordCapsule(0, DuelEnd.Natural);
            _campaign.Save();
            screen.OpenCapsule();
            yield return Frames(3);

            // ---- 14. Round 5, a real duel won: the end card ------------------------------------------------------------------------------------
            int dp14 = p.Dp;
            var earned14 = (round: p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound), finish: p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish), back: p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack));
            Press1("duel");
            yield return Until(YourTurnWaits, 60);
            yield return new WaitForSecondsRealtime(0.3f);
            _lastCapsuleResult = null;
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "end", 10);
            yield return Shot("end");
            var r14 = _lastCapsuleResult;
            var st14 = p.Capsule.Boxes[box];
            Report($"14. round 5 won: the capsule is over ({r14?.Over}, {r14?.Wins}-{r14?.Losses}), the end card ({screen.CapsulePanel}: {string.Join(" / ", Rows("result |"))}); the box played {st14.Played}, best {st14.BestWins}; nothing open ({p.Capsule.Active == null})",
                r14 != null && r14.Over && r14.Wins == 3 && r14.Losses == 2 && screen.CapsulePanel == "end" && st14.Played == 1 && st14.BestWins == 3 && p.Capsule.Active == null
                && Saved()?.Capsule.Active == null && Saved()?.Capsule.Finished == 1 && !p.Capsule.Boxes[box].Shelf.Contains(pool));
            {
                // JAK-153: the finish of "CCWWW": round 5's win, the finish bonus for the three rounds played (3 fifths), no prize at 3 wins,
                // the deposit back; each on the end card's pay box and in DP, equal to the engine's fields and to SittingPay.
                int want14 = CapsulePlay.SittingPay(fixture, 0, "CCWWW", false);
                int bonus14 = lv0.FinishBonus * 3 / fixture.Rules.Rounds;
                int got14 = p.Dp - dp14;
                var box14 = Rows("paybox |");
                Report($"14p. the finish of CCWWW: round {r14?.RoundPay}, finish bonus {r14?.FinishPay} (3 of {fixture.Rules.Rounds} played: {bonus14}), prize {r14?.PrizePay}, deposit back {r14?.DepositBack}; DP {dp14} -> {p.Dp} (+{got14}); "
                    + $"{Ledger.CapsuleRound} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - earned14.round}, {Ledger.CapsuleFinish} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) - earned14.finish}, {Ledger.CapsuleDepositBack} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - earned14.back}; "
                    + $"the night's pay {3 * lv0.WinPay + (r14?.FinishPay ?? 0) + (r14?.PrizePay ?? 0)} = SittingPay {want14}; the pay box \"{PayBox()}\"",
                    r14 != null && r14.RoundPay == lv0.WinPay && r14.FinishPay == bonus14 && r14.PrizePay == 0 && r14.DepositBack == deposit
                    && got14 == r14.RoundPay + r14.FinishPay + r14.PrizePay + r14.DepositBack && 3 * lv0.WinPay + r14.FinishPay + r14.PrizePay == want14
                    && p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - earned14.round == r14.RoundPay && p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) - earned14.finish == r14.FinishPay + r14.PrizePay
                    && p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - earned14.back == r14.DepositBack
                    && box14.Count == 3 && box14[0] == $"paybox | Round {fixture.Rules.Rounds}: +{r14.RoundPay:N0} DP for the win."
                    && box14[1] == $"paybox | Finish bonus +{r14.FinishPay:N0} DP  ·  no prize under {fixture.Rules.Rounds - 1} wins" && box14[2] == $"paybox | Deposit back +{r14.DepositBack:N0} DP"
                    && p.Dp - Ledger.Net(p) == ledgerStart);
            }
            // The first finished capsule leaves every open box finished: capsuleall, its scene (story.txt's) played after Continue.
            var allScene = _story.Scenes.FirstOrDefault(sc => sc.Trigger == Capsules.AllEvent)?.Id ?? "";
            bool allRaised = r14 != null && r14.Events.Contains(Capsules.AllEvent);
            Press1("continue");
            yield return Until(() => _storyScreen.IsOpen || screen.CapsuleShown, 6);
            bool allPlayed = _storyScreen.IsOpen;
            yield return ReadStory("end");
            yield return Until(() => screen.CapsuleShown, 6);
            Report($"14. {Capsules.AllEvent} raised by the record ({allRaised}) and its scene {allScene} played after Continue ({allPlayed}), saved as seen ({Saved()?.Seen.Contains(allScene)})",
                allRaised && allScene.Length > 0 && allPlayed && Saved()?.Seen.Contains(allScene) == true);
            if (!screen.CapsuleShown) screen.OpenCapsule();
            yield return Frames(3);

            // ---- 15. The Log ---------------------------------------------------------------------------------------------------------------------
            Press1("log");
            yield return Frames(3);
            yield return Shot("log");
            var logRows = Rows("log ");
            Report($"15. the Log ({screen.CapsulePanel}): {string.Join(" / ", logRows)}",
                screen.CapsulePanel == "log" && logRows.Count == 1 && logRows[0].Contains("Finished 1") && logRows[0].Contains("Best 3-2"));
            Press1("boxes");
            yield return Frames(2);

            // ---- 16. The free seat; Leave: no refund, the same capsule back, the same seed --------------------------------------------------------
            var dpFree = SnapshotDp(p);
            DebugSetDp(p, 500);
            _campaign.Save();
            screen.DebugCapsuleView("shelf:" + box);
            yield return Frames(3);
            var shelf16 = p.Capsule.Boxes[box].Shelf.ToList();
            var freeLabels = Rows("label ");
            Report($"16. under {fixture.Rules.FreeBelow} DP the labels offer the free seat: {string.Join(" / ", freeLabels)}", freeLabels.Count > 0 && freeLabels.All(l => l.EndsWith("free")));
            {
                // JAK-153: the free seat holds no deposit; its pay table is what each record played out pays at the finish (SittingPay, free).
                yield return Shot("free-shelf");
                Press1("pick:tape");
                yield return Frames(3);
                var pickTape = Rows("picktape |");
                var pickSecond = Rows("picksecond |");
                Canvas.ForceUpdateCanvases();
                var pickCut = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None)
                    .Where(t => t.isActiveAndEnabled && (t.text.Contains("…") || (t.horizontalOverflow == HorizontalWrapMode.Overflow && t.preferredWidth > t.rectTransform.rect.width + 1f)))
                    .Select(t => t.text).ToList();
                yield return Shot("free-tape-picker");
                Picker.Close();
                yield return Frames(2);
                Report($"16t. the tape picker under {fixture.Rules.FreeBelow} DP: [{string.Join(" / ", pickTape)}]; middle column [{string.Join(" / ", pickSecond)}]; cut or too wide: [{string.Join(" / ", pickCut)}]",
                    pickTape.Count > 0 && pickTape[0] == "picktape | 0 | free seat, no deposit"
                    && pickTape.Skip(1).All(t => !t.Contains("free") && t.Contains("deposit")) && pickCut.Count == 0
                    && pickSecond.Count == pickTape.Count && pickSecond.All(t => !t.Contains("Tape ")) && pickSecond.Any(t => t.EndsWith("+ Gus sits")));
                var freePay = Rows("pay |").FirstOrDefault() ?? "(none)";
                int n = fixture.Rules.Rounds;
                string wantFree = $"pay | tape 0 | free | " + string.Join(" | ", Enumerable.Range(0, n + 1).Select(i => n - i)
                    .Select(w => $"{w}-{n - w} {CapsulePlay.SittingPay(fixture, 0, new string('W', w) + new string('L', n - w), true)}"));
                var freeRules = Rows("rule | ");
                Report($"16p. the free seat's shelf: no deposit on its labels ({freeLabels.All(l => l.Contains("| deposit 0 | free"))}); its pay table \"{freePay}\" = \"{wantFree}\"; the rules say it pays only at the finish ({freeRules.Any(r => r.Contains("free seat holds no deposit") && r.Contains("only at the finish"))})",
                    freeLabels.All(l => l.Contains("| deposit 0 | free")) && freePay == wantFree && freeRules.Any(r => r.Contains("free seat holds no deposit") && r.Contains("only at the finish"))
                    && !CapsuleTexts().Any(t => t.Contains("deposit comes back")) && CapsuleTexts().Any(t => t == "Free seat tonight: no deposit"));
            }
            Press1("label:0");
            yield return Frames(2);
            Press1("pay");
            yield return Frames(3);
            var run16 = p.Capsule.Active;
            Report($"16. the free seat: no DP ({p.Dp}), the sitting marked free ({run16?.Free}), the shelf unchanged ([{string.Join(",", p.Capsule.Boxes[box].Shelf)}])",
                run16 != null && run16.Free && p.Dp == 500 && p.Capsule.Boxes[box].Shelf.SequenceEqual(shelf16));
            uint seed16 = run16?.Seed ?? 0;
            int pool16 = run16?.Pool ?? -1, played16 = p.Capsule.Boxes[box].Played;
            var chars16 = run16 != null ? string.Join(",", CapsulePlay.Characters(run16, fixture)) : "";
            bool armedOnly = Press1("leave") && p.Capsule.Active != null;
            var freeWarn = Rows("leavewarn |").FirstOrDefault() ?? "(none)";
            var freeGus = System.Text.RegularExpressions.Regex.Replace(screen.DebugCapsuleStatus, "<.*?>", "");
            var freeGusWant = System.Text.RegularExpressions.Regex.Replace(_campaign.CapsuleLine("h3f", _campaign.CapsuleFill(box, 0)), "<.*?>", "");
            Press1("leave");
            yield return Frames(3);
            yield return Shot("left-shelf");
            Report($"16. Leave asks twice ({armedOnly}); then the capsule is gone (active {p.Capsule.Active != null}), back on the shelf as it was ([{string.Join(",", p.Capsule.Boxes[box].Shelf)}]), no refund (DP {p.Dp}), the Log unchanged (played {played16} -> {p.Capsule.Boxes[box].Played})",
                armedOnly && p.Capsule.Active == null && Saved()?.Capsule.Active == null && p.Capsule.Boxes[box].Shelf.SequenceEqual(shelf16) && p.Dp == 500 && p.Capsule.Boxes[box].Played == played16);
            Report($"16w. the free seat's Leave says what it costs: \"{freeWarn}\" (Gus \"{freeGus}\"); then \"{screen.DebugCapsuleStatus}\"",
                freeWarn == "leavewarn | Leaving now pays nothing. The free seat holds no deposit." && screen.DebugCapsuleStatus.Contains("The free seat paid nothing")
                && freeGusWant.Length > 0 && freeGus.Contains(freeGusWant) && !freeGus.Contains("deposit stay with me"));
            Press1("label:0");
            yield return Frames(2);
            Press1("pay");
            yield return Frames(3);
            var run16b = p.Capsule.Active;
            Report($"16. the same label again: the same seed ({run16b?.Seed == seed16}) and seats ({(run16b != null ? string.Join(",", CapsulePlay.Characters(run16b, fixture)) : "")} = {chars16})",
                run16b != null && run16b.Pool == pool16 && run16b.Seed == seed16 && string.Join(",", CapsulePlay.Characters(run16b, fixture)) == chars16);
            _campaign.ForfeitCapsule();
            DebugSetDp(p, dpFree.Dp);
            _campaign.Save();

            // ---- 16b. JAK-153: Leave on a paid seat after a round won: its confirm warns the deposit is lost (the amount) and the
            //      round pay is kept; the second click loses the deposit and takes nothing back --------------------------------------
            {
                screen.DebugCapsuleView("shelf:" + box);
                yield return Frames(2);
                foreach (var key in new[] { "label:0", "pay", "openall", "tobuild", "autobuild" }) { Press1(key); yield return Frames(2); }
                CapsulePlay.BeginDuel(p.Capsule, fixture);
                var r16b = _campaign.RecordCapsule(0, DuelEnd.Natural);
                _campaign.Save();
                screen.OpenCapsule();
                yield return Frames(3);
                int dpLeave = p.Dp, backLeave = p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack), finishLeave = p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish);
                int roundLeave = p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound);
                string panel16b = screen.CapsulePanel;
                Press1("leave");
                yield return Frames(2);
                var warn16b = Rows("leavewarn |").FirstOrDefault() ?? "(none)";
                var gus16b = System.Text.RegularExpressions.Regex.Replace(screen.DebugCapsuleStatus, "<.*?>", "");
                var gus16bWant = System.Text.RegularExpressions.Regex.Replace(_campaign.CapsuleLine("h3", _campaign.CapsuleFill(box, 0)), "<.*?>", "");
                var leave16b = Rows("leave |").FirstOrDefault() ?? "(none)";
                bool warnShown = CapsuleTexts().Any(t => "leavewarn | " + t == warn16b);
                yield return Shot("leave-armed");
                Press1("leave");
                yield return Frames(3);
                Report($"16b. a paid seat, round 1 won (+{r16b?.RoundPay}): Leave on the {panel16b} asks: \"{warn16b}\" (on screen {warnShown}; {leave16b}; Gus \"{gus16b}\"); "
                    + $"then left: DP {dpLeave} -> {p.Dp}, {Ledger.CapsuleDepositBack} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - backLeave}, {Ledger.CapsuleFinish} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) - finishLeave}, "
                    + $"{Ledger.CapsuleRound} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - roundLeave}; \"{screen.DebugCapsuleStatus}\"",
                    r16b != null && r16b.RoundPay == lv0.WinPay && panel16b == "seat" && leave16b == $"leave | armed | deposit {deposit} | kept {lv0.WinPay} | free no"
                    && warn16b.Contains($"your {deposit:N0} DP deposit") && warn16b.Contains($"You keep the {lv0.WinPay:N0} DP of round pay you've earned") && warnShown
                    && gus16bWant.Length > 0 && gus16b.Contains(gus16bWant)
                    && p.Capsule.Active == null && p.Dp == dpLeave && p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) == backLeave
                    && p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == finishLeave && p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) == roundLeave
                    && screen.DebugCapsuleStatus.Contains($"{deposit:N0} DP deposit are lost") && p.Dp - Ledger.Net(p) == ledgerStart);
            }

            // ---- 16c. JAK-153: Leave while round 5 is still live: leaving settles it as a loss (a C) and that finishes the capsule.
            //      The confirm says what the finish pays (and the deposit back), Gus's line says he'll settle up, and the status says
            //      what it paid: the free seat its table for WWWLC; a paid seat the finish bonus's share, the prize and the deposit; a
            //      sitting with no deposit (as one open at the update) the bonus's share and the prize only, its round pay not taken off
            //      twice -------------------------------------------------------------------------------------------------------------------
            string GusLine(string key) => System.Text.RegularExpressions.Regex.Replace(_campaign.CapsuleLine(key, _campaign.CapsuleFill(box, 0)), "<.*?>", "");
            string StatusPlain() => System.Text.RegularExpressions.Regex.Replace(screen.DebugCapsuleStatus, "<.*?>", "");
            foreach (var mode in new[] { "free", "paid", "nodeposit" })
            {
                var dpKeep = SnapshotDp(p);
                if (mode == "free") DebugSetDp(p, 500);
                _campaign.Save();
                screen.DebugCapsuleView("shelf:" + box);
                yield return Frames(2);
                foreach (var key in new[] { "label:0", "pay", "openall", "tobuild", "autobuild" }) { Press1(key); yield return Frames(2); }
                bool free = p.Capsule.Active?.Free == true;
                if (mode == "nodeposit" && p.Capsule.Active != null) p.Capsule.Active.Deposit = 0; // (its deposit paid, then dropped: the ledger keeps it as lost)
                int held = p.Capsule.Active?.Deposit ?? 0;
                for (int r = 0; r < fixture.Rules.Rounds - 1 && p.Capsule.Active != null; r++)
                {
                    CapsulePlay.BeginDuel(p.Capsule, fixture);
                    _campaign.RecordCapsule(r == fixture.Rules.Rounds - 2 ? 1 : 0, DuelEnd.Natural); // WWWL: under 4 wins, so no tape opens before row 17
                }
                _campaign.Save();
                screen.OpenCapsule();
                yield return Frames(3);
                var results = p.Capsule.Active?.Results ?? "(none)";
                CapsulePlay.BeginDuel(p.Capsule, fixture); // round 5 goes live and stays live
                int dpLive = p.Dp;
                Press1("leave");
                yield return Frames(2);
                var warn = Rows("leavewarn |").FirstOrDefault() ?? "(none)";
                string gus = StatusPlain();
                yield return Shot("leave-live-" + mode);
                Press1("leave");
                yield return Frames(3);
                int paidLive = p.Dp - dpLive;
                var settledRow = Rows("leftsettled |").FirstOrDefault() ?? "(none)";
                string last5 = results + "C";
                int landed = free ? 0 : results.Count(c => c == 'W') * lv0.WinPay + results.Count(c => c == 'L') * lv0.LossPay;
                int wantPaid = free ? CapsulePlay.SittingPay(fixture, 0, last5, true) : CapsulePlay.SittingPay(fixture, 0, last5, false) - landed + held;
                string wantWarn = free
                    ? $"leavewarn | Round {fixture.Rules.Rounds} is still live. Leaving counts it as a loss and finishes the capsule: the free seat pays {wantPaid:N0} DP."
                    : held > 0 ? $"leavewarn | Round {fixture.Rules.Rounds} is still live. Leaving counts it as a loss and finishes the capsule: it pays {wantPaid - held:N0} DP and hands back your {held:N0} DP deposit."
                    : $"leavewarn | Round {fixture.Rules.Rounds} is still live. Leaving counts it as a loss and finishes the capsule: it pays {wantPaid:N0} DP.";
                string status = screen.DebugCapsuleStatus;
                bool statusOk = free ? status.Contains($"The free seat paid {wantPaid:N0} DP.")
                    : held > 0 ? status.Contains($"your {held:N0} DP deposit back") && status.Contains("finish bonus")
                    : status.Contains("finish bonus") && !status.Contains("deposit back");
                bool gusOk = gus.Contains(GusLine("h3l")) && GusLine("h3l").Length > 0 && !gus.Contains("deposit stay with me");
                Report($"16c. {mode}: left with round {fixture.Rules.Rounds} live ({results} + live, deposit {held}): the confirm \"{warn}\"; Gus \"{gus}\"; then DP {dpLive} -> {p.Dp} (+{paidLive}, the table's {wantPaid}); "
                       + $"{settledRow}; \"{status}\"",
                    free == (mode == "free") && (mode != "nodeposit" || held == 0) && results.Length == fixture.Rules.Rounds - 1 && warn == wantWarn && paidLive == wantPaid && statusOk && gusOk
                    && !status.Contains("paid nothing") && !status.Contains("are lost") && p.Capsule.Active == null && p.Dp - Ledger.Net(p) == ledgerStart);
                DebugSetDp(p, dpKeep.Dp);
                _campaign.Save();
            }

            // ---- 16s. JAK-153: a paid sitting whose box is gone can't be seated: the seat card and Leave say the deposit comes back, and
            //      leaving hands it back (CapsulePlay.StrandedDeposit); the seat stays Gus's -------------------------------------------------
            {
                screen.DebugCapsuleView("shelf:" + box);
                yield return Frames(2);
                foreach (var key in new[] { "label:0", "pay", "openall", "tobuild", "autobuild" }) { Press1(key); yield return Frames(2); }
                var gone = p.Capsule.Active;
                bool hadGone = p.Capsule.Boxes.ContainsKey("gone-check");
                if (gone != null) gone.Box = "gone-check"; // in memory: the box gone from the data, as a mod removed it
                int stranded = CapsulePlay.StrandedDeposit(p.Capsule, fixture);
                screen.OpenCapsule();
                yield return Frames(3);
                var seatNone = Rows("seat |").FirstOrDefault() ?? "(none)";
                var seatWords = CapsuleTexts().FirstOrDefault(t => t.StartsWith("Nobody can sit")) ?? "(none)";
                Press1("leave");
                yield return Frames(2);
                var warnS = Rows("leavewarn |").FirstOrDefault() ?? "(none)";
                string gusS = StatusPlain();
                yield return Shot("leave-stranded");
                int dpS = p.Dp, backS = p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack);
                Press1("leave");
                yield return Frames(3);
                string statusS = screen.DebugCapsuleStatus;
                Report($"16s. a paid sitting with its box gone: stranded {stranded} (the deposit {deposit}); {seatNone}, \"{seatWords}\"; Leave asks \"{warnS}\" (Gus \"{gusS}\"); "
                       + $"then DP {dpS} -> {p.Dp}, {Ledger.CapsuleDepositBack} +{p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - backS}; \"{statusS}\"",
                    stranded == deposit && seatNone == "seat | none" && seatWords.Contains($"your {deposit:N0} DP deposit comes back")
                    && warnS == $"leavewarn | Nobody can sit at this table now. Leaving hands back your {deposit:N0} DP deposit; the seat isn't refunded."
                    && GusLine("h3n").Length > 0 && gusS.Contains(GusLine("h3n")) && !gusS.Contains("deposit stay with me")
                    && p.Capsule.Active == null && p.Dp == dpS + deposit && p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) == backS + deposit
                    && statusS.Contains($"Gus handed back your {deposit:N0} DP deposit") && p.Dp - Ledger.Net(p) == ledgerStart);
                if (!hadGone) p.Capsule.Boxes.Remove("gone-check");
                _campaign.Save();
            }

            // ---- 17. A 5-0: four rounds through the engine, the fifth a real duel won: the pin through FinishCapsuleDuel ----------------------
            screen.DebugCapsuleView("shelf:" + box);
            yield return Frames(2);
            Press1("label:0");
            yield return Frames(2);
            Press1("pay");
            yield return Frames(2);
            Press1("openall");
            yield return Frames(2);
            bool lastShown17 = screen.CapsulePanel == "packs" && screen.CapsuleButtons.ContainsKey("tobuild");
            Press1("tobuild");
            yield return Frames(2);
            Press1("autobuild");
            yield return Frames(2);
            for (int r = 0; r < fixture.Rules.Rounds - 1 && p.Capsule.Active != null; r++)
            {
                CapsulePlay.BeginDuel(p.Capsule, fixture);
                _campaign.RecordCapsule(0, DuelEnd.Natural);
            }
            _campaign.Save();
            screen.OpenCapsule();
            yield return Frames(3);
            int dp17 = p.Dp;
            Press1("duel");
            yield return Until(YourTurnWaits, 60);
            yield return new WaitForSecondsRealtime(0.3f);
            _lastCapsuleResult = null;
            if (_runner != null && !_runner.IsFinished) { _runner.Concede(1, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
            yield return Until(() => _announcedResult, 20);
            yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "end", 10);
            var last = _lastCapsuleResult;
            var pinSaved = Saved()?.Capsule.Pins.FirstOrDefault(x => x.Box == box);
            yield return Shot("end-pin");
            Report($"17. a 5-0 (rounds 1-4 RecordDuel, round 5 a real duel won; Open all showed the last pack first: {lastShown17}): pinned ({last?.Pinned}; saved pin tape {pinSaved?.Level}, {pinSaved?.List.Main.Count} cards), Tape {last?.LevelOpened} opened; the end card says so ({string.Join(" / ", Rows("result |"))}). Frames are U3's",
                lastShown17 && last != null && last.Over && last.Pinned && pinSaved != null && last.LevelOpened == 1 && Rows("result |").Any(r => r.Contains("Tape 1 is open")));
            {
                // JAK-153: a 5-0's finish: round 5's win, the full finish bonus, the 4+ prize and the 5-0 extra, the deposit back; the night
                // equal to SittingPay's 5-0, each on the end card's pay box and in DP.
                var box17 = Rows("paybox |");
                int want17 = CapsulePlay.SittingPay(fixture, 0, "WWWWW", false);
                Report($"17p. the 5-0's finish: round {last?.RoundPay}, finish bonus {last?.FinishPay}, prizes {last?.PrizePay} ({lv0.Prize4} + {lv0.Prize5}), deposit back {last?.DepositBack}; DP {dp17} -> {p.Dp}; "
                    + $"the night {5 * lv0.WinPay + (last?.FinishPay ?? 0) + (last?.PrizePay ?? 0)} = SittingPay {want17}; the pay box \"{PayBox()}\"",
                    last != null && last.RoundPay == lv0.WinPay && last.FinishPay == lv0.FinishBonus && last.PrizePay == lv0.Prize4 + lv0.Prize5 && last.DepositBack == deposit
                    && p.Dp == dp17 + last.RoundPay + last.FinishPay + last.PrizePay + last.DepositBack && 5 * lv0.WinPay + last.FinishPay + last.PrizePay == want17
                    && box17.Count == 3 && box17[0] == $"paybox | Round {fixture.Rules.Rounds}: +{last.RoundPay:N0} DP for the win."
                    && box17[1] == $"paybox | Finish bonus +{last.FinishPay:N0} DP  ·  Prizes +{last.PrizePay:N0} DP ({fixture.Rules.Rounds - 1}+ wins and the {fixture.Rules.Rounds}-0)"
                    && box17[2] == $"paybox | Deposit back +{last.DepositBack:N0} DP" && p.Dp - Ledger.Net(p) == ledgerStart);
            }
            Press1("continue");
            yield return Until(() => _storyScreen.IsOpen || screen.CapsuleShown, 6);
            yield return ReadStory("pin");
            yield return Until(() => screen.CapsuleShown, 6);
            yield return Frames(3);

            // ---- 18. DP moved only by the capsule's own kinds (JAK-153): three paid seats and their deposits; the round pay, the finish and two
            //      deposits back by the table (CCWWW finished, W then left, WWWWW finished); the free seats nothing ------------------------------------
            {
                var spent = p.DpSpent.Where(kv => kv.Value != dpStart.Spent.GetValueOrDefault(kv.Key)).Select(kv => $"{kv.Key} +{kv.Value - dpStart.Spent.GetValueOrDefault(kv.Key)}").ToList();
                var earned = p.DpEarned.Where(kv => kv.Value != dpStart.Earned.GetValueOrDefault(kv.Key)).Select(kv => $"{kv.Key} +{kv.Value - dpStart.Earned.GetValueOrDefault(kv.Key)}").ToList();
                int Spent(string kind) => p.DpSpent.GetValueOrDefault(kind) - dpStart.Spent.GetValueOrDefault(kind);
                int Earned(string kind) => p.DpEarned.GetValueOrDefault(kind) - dpStart.Earned.GetValueOrDefault(kind);
                int entries = Spent(Ledger.CapsuleEntry), held = Spent(Ledger.CapsuleDeposit), back = Earned(Ledger.CapsuleDepositBack);
                int rounds = Earned(Ledger.CapsuleRound), finish = Earned(Ledger.CapsuleFinish);
                // (16c's three: the free seat's WWWLC, a paid WWWLC and a no-deposit WWWLC, all finished by Leave.)
                int wantPay = CapsulePlay.SittingPay(fixture, 0, "CCWWW", false) + CapsulePlay.SittingPay(fixture, 0, "WWWWW", false) + lv0.WinPay
                    + 2 * CapsulePlay.SittingPay(fixture, 0, "WWWLC", false) + CapsulePlay.SittingPay(fixture, 0, "WWWLC", true);
                var spends = new[] { Ledger.CapsuleEntry, Ledger.CapsuleDeposit, Ledger.Debug };
                var earns = new[] { Ledger.CapsuleRound, Ledger.CapsuleFinish, Ledger.CapsuleDepositBack, Ledger.Debug };
                Report($"18. DP moved only by the capsule's kinds (and the check's own {Ledger.Debug}): spent [{string.Join(", ", spent)}], earned [{string.Join(", ", earned)}]; "
                    + $"seats {entries} = 6 x {entry}, deposits {held} = 6 x {deposit}, back {back} = 4 x {deposit}; round pay {rounds} = 15 wins x {lv0.WinPay} + 2 losses played out x {lv0.LossPay}; round pay + finish {rounds + finish} = the table's {wantPay}",
                    entries == 6 * entry && held == 6 * deposit && back == 4 * deposit && rounds == 15 * lv0.WinPay + 2 * lv0.LossPay && rounds + finish == wantPay
                    && spent.All(s => spends.Any(k => s.StartsWith(k + " "))) && earned.All(s => earns.Any(k => s.StartsWith(k + " "))) && p.Dp - Ledger.Net(p) == ledgerStart);
            }

            // ---- 18b. After every real capsule duel: your record, EXP, binder, seen.txt and the deck library as they were -------------
            {
                string record1 = CapsuleRecordWords(p), binder1 = CapsuleBinderWords(p), library1 = CapsuleFolderWords(_library.OwnFolder);
                string seen1 = File.Exists(seenPath) ? File.ReadAllText(seenPath) : "(none)";
                Report($"18b. after the real capsule duels: EXP {exp0} -> {p.Exp}, duels played {played0} -> {p.DuelsPlayed}, wins/losses/match wins {(record1 == record0 ? "unchanged" : record0 + " -> " + record1)}, "
                    + $"the binder {(binder1 == binder0 ? "unchanged" : "CHANGED")} ({p.Collection.All.Count()} cards), seen.txt {(seen1 == seen0 ? "unchanged" : "CHANGED")} (written in this run: {DeckEditor.SeenInChecks}), the deck library {(library1 == library0 ? "unchanged" : library0 + " -> " + library1)}",
                    p.Exp == exp0 && p.DuelsPlayed == played0 && record1 == record0 && binder1 == binder0 && seen1 == seen0 && library1 == library0);
            }

            // ---- 18c. A free duel after the capsule's: the library's picks, never the capsule's keys -------------------------------------------
            {
                screen.HideCapsule();
                bool picksBack = (_pickCharacter[0], _pickDeck[0], _pickCharacter[1], _pickDeck[1]) == picks0;
                NewDuel();
                yield return Until(() => _runner != null && (_runner.IsWaiting || _runner.IsFinished), 30);
                var names = _recording?.DeckNames ?? Array.Empty<string>();
                bool library = _capsuleDuel == null && names.Length == 2 && names[0] == picks0.Item2 && names[1] == picks0.Item4 && !names.Any(n => n.StartsWith("capsule:", StringComparison.Ordinal));
                Report($"18c. a free duel after the capsule: the picks as before it ({picksBack}), the decks played [{string.Join(", ", names)}] are the library's ({library}), no capsule duel ({_capsuleDuel == null})",
                    picksBack && library);
                if (_runner != null && !_runner.IsFinished) { _runner.Concede(0, DuelRunner.ReasonConceded); _paused = false; _answerReady = true; }
                yield return Until(() => _announcedResult, 20);
                yield return new WaitForSecondsRealtime(0.5f);
            }

            // ---- 19. A save with no capsule lines (an old save) loads, the mode open for it, nothing paid -------------------------------------------------
            var oldPath = Path.Combine(_campaign.ModsRoot, "capsule-check-old-save.txt");
            File.WriteAllLines(oldPath, File.ReadAllLines(_campaign.SavePath).Where(l => !l.StartsWith("capsule")));
            var old = Profile.Load(oldPath);
            Report($"19. a save with no capsule lines loads ({old != null}): capsule state default ({old?.Capsule.IsDefault}), DP {old?.Dp} as written, the back room open for it ({(old != null && fixture.IsOpen(old))})",
                old != null && old.Capsule.IsDefault && old.Dp == p.Dp && fixture.IsOpen(old));

            // ---- 19b. That old save in the app: loaded, the hub opened, saved again: the save's text unchanged, no capsule line written ---
            {
                var keep = Path.Combine(_campaign.ModsRoot, "capsule-check-save-before-19b.txt");
                File.Copy(_campaign.SavePath, keep, true);
                if (screen.CapsuleShown) screen.HideCapsule();
                if (screen.IsOpen) screen.Close();
                File.WriteAllLines(_campaign.SavePath, File.ReadAllLines(keep).Where(l => !l.StartsWith("capsule", StringComparison.Ordinal)));
                _campaign.DebugReload();
                _campaign.Save(); // (the save as this build writes it, before the hub: the baseline)
                var before19 = File.ReadAllText(_campaign.SavePath);
                screen.Open();
                yield return Frames(6);
                bool tab19 = screen.DebugCapsuleTabShown;
                _campaign.Save();
                var after19 = File.ReadAllText(_campaign.SavePath);
                var diff = after19.Split('\n').Except(before19.Split('\n')).Concat(before19.Split('\n').Except(after19.Split('\n'))).Take(4).ToList();
                Report($"19b. the old save in the app: the hub opened (back room tab {tab19}), saved: the text unchanged ({after19 == before19}{(diff.Count > 0 ? "; differs at " + string.Join(" / ", diff) : "")}), no capsule line ({!after19.Split('\n').Any(l => l.StartsWith("capsule", StringComparison.Ordinal))})",
                    after19 == before19 && !after19.Split('\n').Any(l => l.StartsWith("capsule", StringComparison.Ordinal)) && _campaign.Profile!.Capsule.IsDefault);
                screen.Close();
                File.Copy(keep, _campaign.SavePath, true);
                _campaign.DebugReload();
                p = _campaign.Profile!;
            }

            // ==== U2 (JAK-54): the capsule deck editor, rows E1-E25 =============================================================================
            // (-capsulemutant ed:offlist / ed:illegal / ed:libwrite / ed:leak switches one editor rule off: E2 / E4 / E7 / E7-E8 must fail.)
            // (JAK-123: ed:legend / ed:sidepill / ed:hint / ed:band / ed:sidezone fail E16 / E17 / E18 / E19 / E20; ed:clear / ed:tips / ed:star / ed:line fail E21 / E22 / E23 / E24; ed:scope fails E25.)
            {
                var eKeys = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("CapsuleEditorKeys");
                var ePad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("CapsuleEditorPad");
                IEnumerator EKey(params UnityEngine.InputSystem.Key[] held)
                {
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(eKeys, new UnityEngine.InputSystem.LowLevel.KeyboardState(held));
                    yield return Frames(2);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(eKeys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                    yield return Frames(2);
                }
                IEnumerator EPadB()
                {
                    ePad.MakeCurrent();
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(ePad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East));
                    yield return Frames(3);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(ePad, new UnityEngine.InputSystem.LowLevel.GamepadState());
                    yield return Frames(3);
                }
                // The deck library's folder, every file with its size, time and a hash of its bytes.
                string Listing()
                {
                    var dir = _library.OwnFolder;
                    if (!Directory.Exists(dir)) return "(no folder)";
                    return string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Select(f =>
                    {
                        var info = new FileInfo(f);
                        uint h = 2166136261;
                        foreach (var b in File.ReadAllBytes(f)) h = (h ^ b) * 16777619;
                        return $"{f.Substring(dir.Length).TrimStart('/', '\\')} {info.Length} bytes {info.LastWriteTimeUtc:yyyy-MM-dd HH:mm:ss.fff} {h:x8}";
                    }));
                }
                var editor = _editor;
                yield return ReadStory("before the editor");
                if (!screen.CapsuleShown) screen.OpenCapsule();
                yield return Frames(2);
                // A new sitting to the build: the shelf's label, Pay, Open all.
                DebugSetDp(p, Math.Max(p.Dp, 20_000));
                _campaign.Save();
                screen.DebugCapsuleView("shelf:" + box);
                yield return Frames(2);
                Press1("label:0");
                yield return Frames(2);
                Press1("pay");
                yield return Frames(2);
                Press1("openall");
                yield return Frames(3);
                if (screen.CapsulePanel == "packs" && screen.CapsuleButtons.ContainsKey("tobuild")) { Press1("tobuild"); yield return Frames(3); }
                var aE = p.Capsule.Active;
                var pileE = aE?.Pile;
                var listingBefore = Listing();
                var modeBefore = editor.DebugModeState;
                bool atBuild = screen.CapsulePanel == "build" && screen.CapsuleButtons.ContainsKey("edit");

                // ---- E1. Build by hand: the editor over the pile ----------------------------------------------------------------------------
                Press1("edit");
                yield return Frames(4);
                var results = editor.DebugResultCodes();
                bool pileOnly = pileE != null && results.Count > 0 && results.All(c => pileE.Count(c) > 0);
                bool allPile = pileE != null && pileE.All.Select(c => c.Code).Distinct().All(c => results.Contains(Ygo.Engine.DeckBuilding.Banlist.BaseCode(c, _cardPack!)));
                yield return Shot("editor");
                Report($"E1. Build by hand ({atBuild}) opens the capsule editor (open {editor.IsOpen}, capsule {editor.DebugInCapsule}, the capsule screen hidden {!screen.CapsuleShown}): "
                    + $"the search shows {results.Count} cards, all from the pile ({pileOnly}), every pile card there ({allPile}); ban list {editor.BanlistName}; status \"{editor.DebugDeck.status}\"",
                    atBuild && editor.IsOpen && editor.DebugInCapsule && !screen.CapsuleShown && pileOnly && allPile && editor.BanlistName == Ygo.Engine.DeckBuilding.Banlist.None.Name);
                if (!editor.IsOpen || !editor.DebugInCapsule) Report("E2-E8. not run: the capsule editor didn't open", false);
                else {

                // ---- E2. The off list: hidden, not in the pad's parts, no route or key opens it --------------------------------------------------
                var reach = editor.DebugCapsuleOffReachable();
                var menuIds = editor.DebugDeckMenuIds();
                var offNames = editor.DebugOffNames();
                var padAll = new[] { "top", "search", "panel", "middle" }.SelectMany(part => editor.DebugPadPart(part).Select(i => i.rt.name)).ToList();
                int padTop = editor.DebugPadPart("top").Count;
                var padHits = padAll.Where(offNames.Contains).ToList();
                var hints2 = editor.DebugCapsuleHints();
                bool noSide = !hints2.help.Contains("Side") && hints2.help.Contains("Click a card") && hints2.legendResult.Length > 0 && !hints2.legendResult.Contains("Side")
                    && !hints2.legendDeck.Contains("Side") && !hints2.legendResult.Contains("favorite") && hints2.row1.SequenceEqual(new[] { "Add", "Remove one" });
                bool searchFree = !editor.DebugSearchHasKeyboard;
                var keyOpened = new List<string>();
                var albumWas = _album.IsOpen;
                foreach (var (what, keys) in new (string, UnityEngine.InputSystem.Key[])[]
                {
                    ("L", new[] { UnityEngine.InputSystem.Key.L }), ("R", new[] { UnityEngine.InputSystem.Key.R }), ("F2", new[] { UnityEngine.InputSystem.Key.F2 }),
                    ("Ctrl+Shift+S", new[] { UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.LeftShift, UnityEngine.InputSystem.Key.S }),
                    ("P", new[] { UnityEngine.InputSystem.Key.P }), ("C", new[] { UnityEngine.InputSystem.Key.C }), ("A", new[] { UnityEngine.InputSystem.Key.A }),
                })
                {
                    yield return EKey(keys);
                    if (editor.DebugOverlayOpen.Length > 0 || (_album.IsOpen && !albumWas)) keyOpened.Add($"{what}: {editor.DebugOverlayOpen}{(_album.IsOpen ? " album" : "")}");
                    if (!editor.IsOpen) { keyOpened.Add($"{what} closed the editor"); break; }
                }
                Report($"E2. the off list is shut: reachable [{string.Join("; ", reach)}]; the Deck menu [{string.Join(", ", menuIds)}]; off items in the pad's parts [{string.Join(", ", padHits)}] (of {padAll.Count} items, {padTop} on the bar); "
                    + $"keys (search box free {searchFree}) that opened something [{string.Join("; ", keyOpened)}]; the tools shown [{string.Join(", ", editor.DebugToolsShown.shown)}]; "
                    + $"no Side Deck words ({noSide}): the help \"{hints2.help.Replace("\n", " / ")}\", the pad's line on a result \"{hints2.legendResult}\" and on a deck card \"{hints2.legendDeck}\", the left row [{string.Join(", ", hints2.row1)}]",
                    reach.Count == 0 && !menuIds.Contains("saveas") && menuIds.Contains("save") && padHits.Count == 0 && padTop >= 4 && noSide && searchFree && keyOpened.Count == 0 && editor.DebugToolsShown.shown.Count == 0 && editor.IsOpen);

                // ---- E3. Refusals: a card not in the pile, the Side Deck, more copies than the pile has --------------------------------------------
                uint notInPile = _cardPack!.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && pileE != null && pileE.Count(k.Code) == 0).Select(k => k.Code).FirstOrDefault();
                var pileMain = pileE == null ? new List<uint>() : pileE.All.Select(c => c.Code).Distinct().Where(c => _cardPack.Get(c) is CardInfo i && !i.IsExtraDeckMonster && (i.Type & CardType.Token) == 0).ToList();
                int main0 = editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Main);
                var notStatus = editor.DebugAddCard(notInPile, side: false);
                int mainAfterNot = editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Main);
                uint sideCode = pileMain.FirstOrDefault();
                var sideStatus = editor.DebugAddCard(sideCode, side: true);
                int sideAfter = editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Side);
                uint few = pileMain.Where(c => pileE!.Count(c) < 3).DefaultIfEmpty(sideCode).First();
                int have = Math.Min(3, pileE?.Count(few) ?? 0);
                string lastStatus = "";
                for (int i = 0; i <= have; i++) lastStatus = editor.DebugAddCard(few, side: false);
                int fewIn = editor.DebugDeck.deck.Main.Count(c => c == few);
                var moveStatus = editor.DebugMoveToSide(0);
                Report($"E3. refused: a card not in the pile (\"{notStatus}\", Main {main0} -> {mainAfterNot}); To Side (\"{sideStatus}\", Side {sideAfter}); a drag to the Side (\"{moveStatus}\", Side {editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Side)}); "
                    + $"{have + 1} adds of a card the pile has {pileE?.Count(few)} of: {fewIn} in (\"{lastStatus}\")",
                    notInPile != 0 && notStatus.Contains("isn't in your pile") && mainAfterNot == main0 && sideStatus.Contains("No Side Deck") && sideAfter == 0
                    && moveStatus.Contains("No Side Deck") && editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Side) == 0 && fewIn == have && (lastStatus.Contains("all in the deck") || lastStatus.Contains("3 copies")));

                // ---- E4. An illegal deck can't be saved (Ctrl+S), and the editor says why --------------------------------------------------------
                int saves0 = editor.DebugCapsuleSaves;
                yield return EKey(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.S);
                var illegalStatus = editor.DebugDeck.status;
                var savedDeck4 = Saved()?.Capsule.Active?.Deck;
                Report($"E4. Ctrl+S on a {editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Main)}-card deck: refused (\"{illegalStatus}\"), the save callback not called ({editor.DebugCapsuleSaves - saves0} calls), nothing saved (deck {(savedDeck4 == null ? "none" : savedDeck4.Main.Count.ToString())}), still unsaved ({editor.DebugDirty})",
                    illegalStatus.Contains("Not saved") && illegalStatus.Contains("Main Deck") && editor.DebugCapsuleSaves == saves0 && savedDeck4 == null && editor.DebugDirty);

                // ---- E5. Auto-build, a change by hand, Ctrl+S: the deck goes to the save (Seat), nowhere else ------------------------------------
                var autoStatus = editor.DebugBuildButton();
                var auto = editor.DebugDeck.deck;
                editor.DebugRemoveFirstMain();
                var removed = auto.Main.Count > 0 ? auto.Main[0] : 0u;
                var now5 = editor.DebugDeck.deck;
                uint swap = pileMain.Where(c => c != removed && now5.Main.Count(x => x == c) < Math.Min(3, pileE!.Count(c))).DefaultIfEmpty(removed).First();
                editor.DebugAddCard(swap, side: false);
                var built = editor.DebugDeck.deck;
                var problems5 = editor.DebugCapsuleProblems();
                yield return EKey(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.S);
                var savedStatus = editor.DebugDeck.status;
                var savedRun = Saved()?.Capsule.Active;
                var savedMain = savedRun?.Deck?.Main.OrderBy(c => c).ToList() ?? new List<uint>();
                bool same = savedRun?.Deck != null && savedMain.SequenceEqual(built.Main.OrderBy(c => c)) && savedRun.Deck.Extra.OrderBy(c => c).SequenceEqual(built.Extra.OrderBy(c => c));
                bool byHand = !built.Main.OrderBy(c => c).SequenceEqual(auto.Main.OrderBy(c => c));
                Report($"E5. Auto-build (\"{autoStatus}\": {auto.Main.Count}+{auto.Extra.Count}); by hand: - {_cardPack.Get(removed)?.Name}, + {_cardPack.Get(swap)?.Name} (differs from Auto-build {byHand}; problems [{string.Join("; ", problems5)}]); "
                    + $"Ctrl+S: \"{savedStatus}\", one save call ({editor.DebugCapsuleSaves - saves0}), in the save as built ({same}, phase {savedRun?.Phase}), no unsaved mark ({!editor.DebugDirty})",
                    auto.Main.Count >= 40 && problems5.Count == 0 && savedStatus.StartsWith("Saved your capsule deck") && editor.DebugCapsuleSaves == saves0 + 1 && same
                    && savedRun!.Phase == CapsulePhase.Seat && !editor.DebugDirty && byHand);

                // ---- E6. The pad's B: through the leave question (Cancel stays; Don't save leaves to the capsule screen, the save as it was) -------
                editor.DebugRemoveFirstMain();
                bool dirty6 = editor.DebugDirty;
                yield return EPadB();
                bool asked = editor.DebugLeaveDialogOpen;
                var title6 = editor.DebugLeaveDialogTitle;
                yield return Shot("editor-leave");
                yield return EPadB();
                bool cancelled = !editor.DebugLeaveDialogOpen && editor.IsOpen;
                yield return EPadB();
                bool askedAgain = editor.DebugLeaveDialogOpen;
                editor.DebugLeaveAnswer("discard");
                yield return Frames(4);
                var savedMain6 = Saved()?.Capsule.Active?.Deck?.Main.OrderBy(c => c).ToList() ?? new List<uint>();
                Report($"E6. a change ({dirty6}), the pad's B asks (\"{title6}\"); B again cancels ({cancelled}); B, Don't save ({askedAgain}): the editor closes ({!editor.IsOpen}) to the capsule screen ({screen.CapsuleShown}, {screen.CapsulePanel}); the saved deck as saved ({savedMain6.SequenceEqual(savedMain)})",
                    dirty6 && asked && title6 == "Save your capsule deck?" && cancelled && askedAgain && !editor.IsOpen && screen.CapsuleShown && screen.CapsulePanel == "seat" && savedMain6.SequenceEqual(savedMain));

                // ---- E7. Nothing written to the deck library; the editor's mode back as it was ------------------------------------------------------
                var listingAfter = Listing();
                var modeAfter = editor.DebugModeState;
                Debug.Log($"capsule check: the deck library ({_library.OwnFolder}) after the capsule editor:\n{listingAfter}");
                Report($"E7. the deck library's folder unchanged by the capsule editor ({listingAfter.Split('\n').Length} entries, same {listingAfter == listingBefore}); the editor's mode as before ({modeBefore} -> {modeAfter}, capsule {editor.DebugInCapsule})",
                    listingAfter == listingBefore && modeAfter.Equals(modeBefore) && !editor.DebugInCapsule);

                // ---- E8. The normal editor after: every tool back, a normal deck saved to the library -----------------------------------------------
                editor.Open(null);
                yield return Frames(3);
                var tools = editor.DebugToolsShown;
                var free = editor.DebugModeState;
                var normalMenu = editor.DebugDeckMenuIds();
                var hints8 = editor.DebugCapsuleHints();
                bool sideBack = hints8.row1.SequenceEqual(new[] { "Add", "To Side", "Remove one" }) && hints8.legendResult.Contains("Side");
                editor.DebugAddCard(sideCode, side: false);
                int filesBefore = Directory.Exists(_library.OwnFolder) ? Directory.GetFiles(_library.OwnFolder, "*.ydk").Length : 0;
                yield return EKey(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.S);
                var normalStatus = editor.DebugDeck.status;
                var normalName = editor.CurrentDeckName;
                bool written = File.Exists(Path.Combine(_library.OwnFolder, normalName + ".ydk"));
                int filesAfter = Directory.Exists(_library.OwnFolder) ? Directory.GetFiles(_library.OwnFolder, "*.ydk").Length : 0;
                Report($"E8. the normal editor after (capsule {editor.DebugInCapsule}, collection {free.owned}, ban list {editor.BanlistName}): the tools shown [{string.Join(", ", tools.shown)}], name field {tools.nameField}, the Deck menu [{string.Join(", ", normalMenu)}]; the Side Deck back ({sideBack}: [{string.Join(", ", hints8.row1)}]); "
                    + $"Ctrl+S saved a normal deck (\"{normalStatus}\", {normalName}.ydk written {written}, files {filesBefore} -> {filesAfter})",
                    !editor.DebugInCapsule && !free.owned && tools.shown.Count == editor.DebugOffNames().Count - 7 && tools.nameField && normalMenu.Contains("saveas") && sideBack
                    && normalStatus.StartsWith("Saved") && written && filesAfter == filesBefore + 1);
                editor.Close();
                yield return Frames(2);

                // ---- The fix round's rows (E9-E15): sessions opened straight on the editor with the check's own save and closed callbacks ----
                IEnumerator EPadPress(UnityEngine.InputSystem.LowLevel.GamepadButton b)
                {
                    ePad.MakeCurrent();
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(ePad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(b));
                    yield return Frames(2);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(ePad, new UnityEngine.InputSystem.LowLevel.GamepadState());
                    yield return Frames(2);
                }
                int closedCalls = 0, saveCalls = 0;
                bool saveTakes = true;
                Ygo.Engine.Deck? lastSaved = null;
                string? lineAtClose = null; // the hint line the editor holds as its closed callback runs (E24)
                var legalDeck = Saved()?.Capsule.Active?.Deck ?? built;
                void OpenTest(Ygo.Engine.Deck start) => editor.OpenCapsule(start, pileE!, () => CapsulePlay.AutoBuild(p.Capsule, _cardPack!), true,
                    d => { saveCalls++; if (saveTakes) lastSaved = d.Clone(); return saveTakes; }, () => { closedCalls++; lineAtClose = ControllerSupport.Legend; }, d => CapsulePlay.DeckProblems(p.Capsule, d, _cardPack!));
                List<uint> MainSorted() => editor.DebugDeck.deck.Main.OrderBy(c => c).ToList();

                // (The hub and the capsule screen closed, as Build by hand leaves them: nothing over the editor takes the pad or the pointer.)
                if (screen.IsOpen) screen.Close();
                if (screen.CapsuleShown) screen.CloseCapsule();
                yield return Frames(2);

                // ---- E9. The capsule refuses a legal deck: "Not saved", still unsaved, the editor stays (Ctrl+S and the leave question's Save) ----
                saveTakes = false;
                int calls9 = saveCalls, shut9 = closedCalls;
                OpenTest(legalDeck);
                yield return Frames(3);
                uint first9 = editor.DebugDeck.deck.Main.FirstOrDefault();
                editor.DebugRemoveFirstMain();
                editor.DebugAddCard(first9, side: false);
                var eProblems9 = editor.DebugCapsuleProblems();
                yield return EKey(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.S);
                var status9 = editor.DebugDeck.status;
                bool dirty9 = editor.DebugDirty, open9 = editor.IsOpen && editor.DebugInCapsule;
                yield return EPadB();
                bool asked9 = editor.DebugLeaveDialogOpen;
                editor.DebugLeaveAnswer("save");
                yield return Frames(3);
                var status9b = editor.DebugDeck.status;
                bool stay9 = editor.IsOpen && editor.DebugInCapsule && editor.DebugDirty && closedCalls == shut9;
                Report($"E9. the capsule refuses a legal deck (problems [{string.Join("; ", eProblems9)}]): Ctrl+S says \"{status9}\", still unsaved ({dirty9}), open ({open9}); the leave question's Save ({asked9}) says \"{status9b}\" and stays ({stay9}); save calls {saveCalls - calls9}, nothing kept ({lastSaved == null})",
                    eProblems9.Count == 0 && status9.Contains("Not saved") && dirty9 && open9 && asked9 && status9b.Contains("Not saved") && stay9 && saveCalls == calls9 + 2 && lastSaved == null);
                saveTakes = true;

                // ---- E10. The ways out: Back with a legal deck, Save (saves, closes); Esc with an illegal deck, Save (stays, unsaved), then Don't save ----
                int calls10 = saveCalls, shut10 = closedCalls;
                editor.DebugClickBar("back");
                yield return Frames(2);
                bool asked10 = editor.DebugLeaveDialogOpen;
                editor.DebugLeaveAnswer("save");
                yield return Frames(3);
                bool closed10 = !editor.IsOpen && !editor.DebugInCapsule && closedCalls == shut10 + 1 && saveCalls == calls10 + 1 && lastSaved != null && lastSaved.Main.Count == legalDeck.Main.Count;
                OpenTest(legalDeck);
                yield return Frames(3);
                editor.DebugRemoveFirstMain();
                yield return EKey(UnityEngine.InputSystem.Key.Escape);
                bool asked10b = editor.DebugLeaveDialogOpen;
                editor.DebugLeaveAnswer("save");
                yield return Frames(3);
                var status10 = editor.DebugDeck.status;
                bool stay10 = editor.IsOpen && editor.DebugInCapsule && editor.DebugDirty && closedCalls == shut10 + 1 && saveCalls == calls10 + 1;
                yield return EKey(UnityEngine.InputSystem.Key.Escape);
                bool asked10c = editor.DebugLeaveDialogOpen;
                editor.DebugLeaveAnswer("discard");
                yield return Frames(3);
                bool closed10b = !editor.IsOpen && !editor.DebugInCapsule && closedCalls == shut10 + 2;
                Report($"E10. Back asks ({asked10}), Save saves and closes ({closed10}: save calls {saveCalls - calls10}, closed {closedCalls - shut10}); a 39-card deck: Esc asks ({asked10b}), Save stays open and unsaved ({stay10}, \"{status10}\"); Esc again ({asked10c}), Don't save closes ({closed10b})",
                    asked10 && closed10 && asked10b && stay10 && status10.Contains("Not saved") && asked10c && closed10b);

                // ---- E11. Auto-build, Undo past it, Redo, Save: the built deck saved (legal) or refused --------------------------------------------
                OpenTest(new Ygo.Engine.Deck { Name = "capsule:you", Campaign = true });
                yield return Frames(3);
                var auto11 = editor.DebugBuildButton();
                var autoDeck11 = MainSorted();
                editor.DebugUndo();
                int undone11 = editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Main);
                editor.DebugUndo();
                int undone11b = editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Main);
                editor.DebugRedo();
                var redo11 = MainSorted();
                lastSaved = null;
                int saves11 = saveCalls;
                yield return EKey(UnityEngine.InputSystem.Key.LeftCtrl, UnityEngine.InputSystem.Key.S);
                var status11 = editor.DebugDeck.status;
                bool saved11 = status11.StartsWith("Saved your capsule deck") && saveCalls == saves11 + 1 && lastSaved != null && lastSaved.Main.OrderBy(c => c).SequenceEqual(autoDeck11) && !editor.DebugDirty;
                bool refused11 = status11.Contains("Not saved") && saveCalls == saves11 && editor.DebugDirty;
                Report($"E11. Auto-build (\"{auto11}\", {autoDeck11.Count} in Main); Undo: {undone11}; Undo past it: {undone11b}; Redo: the built deck again ({redo11.SequenceEqual(autoDeck11)}); Ctrl+S: \"{status11}\" (saved as built {saved11}, refused {refused11})",
                    autoDeck11.Count >= 40 && undone11 == 0 && undone11b == 0 && redo11.SequenceEqual(autoDeck11) && (saved11 || refused11));
                editor.Close();
                yield return Frames(2);

                // ---- E12 and E13. A session over the campaign editor (your collection, a dated list, a scope): the card looks are the pile's, then all back ----
                editor.Open(null, p.Collection, editor.DebugDatedList);
                yield return Frames(3);
                editor.DebugSetScope(2);
                var mode12 = editor.DebugModeState;
                var owned12 = editor.DebugOwnedNow;
                var look12 = CardFoil.OwnedLook;
                var rarity12 = CardFoil.OwnedRarity;
                var copies12 = CardDetail.CopiesOf;
                bool style12 = editor.DebugStylePicker;
                int closed12 = closedCalls;
                OpenTest(legalDeck);
                yield return Frames(3);
                uint mine = p.Collection.All.Select(c => c.Code).FirstOrDefault(c => pileE!.Count(c) == 0);
                uint inPile13 = pileMain.FirstOrDefault();
                var mineLook = CardFoil.OwnedLook?.Invoke(mine);
                var mineRarity = CardFoil.OwnedRarity?.Invoke(mine);
                var pileRarity = CardFoil.OwnedRarity?.Invoke(inPile13);
                bool looks13 = mine != 0 && look12?.Invoke(mine) != null && mineLook == null && mineRarity == null && CardDetail.CopiesOf == null && !editor.DebugStylePicker
                    && pileRarity == pileE!.Best(inPile13) && editor.DebugInCapsule;
                Report($"E13. in a capsule the cards wear the pile's look: a card of yours not in the pile ({_cardPack.Get(mine)?.Name}: your look {look12?.Invoke(mine) != null}) shows none (look {mineLook != null}, rarity {mineRarity?.ToString() ?? "none"}); "
                    + $"a pile card shows the pile's rarity ({pileRarity}); your copies list off ({CardDetail.CopiesOf == null}); the art style switch off ({!editor.DebugStylePicker})", looks13);
                editor.Close();
                yield return Frames(2);
                bool back12 = editor.DebugModeState.Equals(mode12) && ReferenceEquals(editor.DebugOwnedNow, owned12) && owned12 == (object)p.Collection
                    && ReferenceEquals(CardFoil.OwnedLook, look12) && ReferenceEquals(CardFoil.OwnedRarity, rarity12) && ReferenceEquals(CardDetail.CopiesOf, copies12)
                    && editor.DebugStylePicker == style12 && closedCalls == closed12 + 1 && !editor.DebugInCapsule;
                Report($"E12. a session started over the campaign editor ({mode12}, your collection {owned12 == (object)p.Collection}) puts it all back: {editor.DebugModeState}, the same collection {ReferenceEquals(editor.DebugOwnedNow, owned12)}, "
                    + $"the looks {ReferenceEquals(CardFoil.OwnedLook, look12) && ReferenceEquals(CardFoil.OwnedRarity, rarity12) && ReferenceEquals(CardDetail.CopiesOf, copies12)}, the art switch {editor.DebugStylePicker}; closed once ({closedCalls - closed12})", back12);

                // ---- E14. The Highlight style: the frame driven across the bar and around never lands on an off-list tool --------------------------
                var styleWas = PadSettings.Style;
                if (screen.IsOpen) screen.Close(); // (the hub, opened again by the editor's own Closed after E12's campaign editor)
                if (screen.CapsuleShown) screen.CloseCapsule();
                yield return Frames(2);
                OpenTest(legalDeck);
                yield return Frames(3);
                PadSettings.Style = PadStyle.Highlight;
                PadFocus.DebugReset();
                yield return Frames(3);
                yield return EPadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp);
                yield return Frames(2);
                bool frameUp = PadFocus.DebugScreenId == "editor" && PadFocus.DebugScreenKind == PadKind.FrameMarker;
                var top14 = editor.DebugPadPart("top");
                var topNames = top14.Select(i => i.rt.name).ToList();
                if (top14.Count > 0) { PadFocus.FocusOn(top14[0].rt); yield return Frames(3); }
                var visited = new List<string>();
                if (PadFocus.Current is RectTransform start14) visited.Add(start14.name);
                foreach (var (dir, n) in new (UnityEngine.InputSystem.LowLevel.GamepadButton, int)[]
                {
                    (UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight, 25), (UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft, 25),
                    (UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown, 1), (UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight, 25),
                    (UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown, 3), (UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft, 25),
                })
                    for (int i = 0; i < n; i++)
                    {
                        yield return EPadPress(dir);
                        if (PadFocus.Current is RectTransform at) visited.Add(at.name);
                    }
                var places = visited.Distinct().ToList();
                var offHit = places.Where(offNames.Contains).ToList();
                int barSeen = places.Count(topNames.Contains);
                Report($"E14. Highlight style: the frame up ({frameUp}, screen \"{PadFocus.DebugScreenId}\" {PadFocus.DebugScreenKind}) and driven {visited.Count} steps over {places.Count} places, {barSeen} of the bar's {topNames.Count} items [{string.Join(", ", places.Take(30))}]; off-list tools framed [{string.Join(", ", offHit)}]; still open ({editor.IsOpen && editor.DebugInCapsule})",
                    frameUp && top14.Count > 0 && barSeen >= Math.Min(4, topNames.Count) && offHit.Count == 0 && editor.IsOpen && editor.DebugInCapsule);
                PadSettings.Style = styleWas;
                PadFocus.DebugReset();
                editor.Close();
                yield return Frames(2);

                // ---- E15. A throw while leaving or opening never strands the player; an Open from elsewhere ends the session through its callback ----
                var modeBase = editor.DebugModeState;
                var ownedBase = editor.DebugOwnedNow;
                var lookBase = CardFoil.OwnedLook;
                int c15 = closedCalls;
                // The charts, the problems block and the Side zone where the ordinary editor has them (E19's half too).
                bool Placed((bool sideHeader, bool sideZone, Rect extra, Rect charts, Rect problems, float text) b) => b.sideZone && b.charts.yMin == 872 && b.charts.yMax == 960 && b.problems.yMin == 964 && b.problems.yMax == 1040;
                bool Clean(int calls) => !editor.IsOpen && !editor.DebugInCapsule && closedCalls == calls && editor.DebugModeState.Equals(modeBase)
                    && ReferenceEquals(editor.DebugOwnedNow, ownedBase) && ReferenceEquals(CardFoil.OwnedLook, lookBase) && editor.DebugStylePicker
                    && Placed(editor.DebugDeckBands);
                OpenTest(legalDeck);
                yield return Frames(2);
                string? lineOpen = ControllerSupport.Legend;
                editor.DebugCapsuleFault("close");
                string threw1 = "";
                try { editor.Close(); } catch (Exception ex) { threw1 = ex.Message; }
                string? lineClose = lineAtClose;
                yield return Frames(2);
                string? lineClosed = ControllerSupport.Legend;
                bool ok1 = threw1.Contains("fault") && Clean(c15 + 1);
                editor.DebugCapsuleFault("open");
                string threw2 = "";
                try { OpenTest(legalDeck); } catch (Exception ex) { threw2 = ex.Message; }
                string? lineThrow = lineAtClose;
                yield return Frames(2);
                string? lineThrown = ControllerSupport.Legend;
                bool ok2 = threw2.Contains("fault") && Clean(c15 + 2);
                OpenTest(legalDeck);
                yield return Frames(2);
                editor.Open(null);
                yield return Frames(2);
                bool ok3 = editor.IsOpen && !editor.DebugInCapsule && closedCalls == c15 + 3 && editor.DebugToolsShown.shown.Count == editor.DebugOffNames().Count - 7 && editor.DebugStylePicker
                    && Placed(editor.DebugDeckBands) && editor.DebugDeckBands.sideHeader;
                editor.Close();
                yield return Frames(2);
                Report($"E15. a throw in Close (\"{threw1}\"): closed, the mode, looks and layout back, the callback run ({ok1}); a throw while opening (\"{threw2}\"): the same ({ok2}); "
                    + $"an Open from elsewhere mid-session: the normal editor, the session's callback run ({ok3}; callbacks {closedCalls - c15})", ok1 && ok2 && ok3);

                // ---- E16-E20 (JAK-123): the capsule editor beside the ordinary one, the same deck in both ---------------------------------------
                // A built-in deck with an archetype (the ordinary editor names its key cards).
                string archName = "", archLine = "";
                foreach (var name in _library.Names.Where(n => !_library.IsOwn(n)))
                {
                    editor.Open(name);
                    archLine = editor.DebugAnalysis().Split('\n').FirstOrDefault(l => l.Contains("key cards in the deck")) ?? "";
                    if (archLine.Length > 0 && editor.DebugDeck.deck.Extra.Count > 0) { archName = name; break; }
                    yield return null;
                }
                var archDeck = new Ygo.Engine.Deck { Name = "capsule:you", Campaign = true };
                archDeck.Main.AddRange(editor.DebugDeck.deck.Main);
                archDeck.Extra.AddRange(editor.DebugDeck.deck.Extra);
                yield return Frames(3);
                PadSettings.Style = PadStyle.Cursor;
                PadFocus.DebugReset();
                _controller.DebugMoveTo(new Vector2(Screen.width / 2f, Screen.height / 2f));
                yield return Frames(3);
                string legendFree = ControllerSupport.DebugLegend, blockFree = editor.DebugProblemsText;
                var bandsFree = editor.DebugDeckBands;
                float mostFree = editor.DebugProblemsScroll.most;
                var sideAt = editor.SideZoneOnScreen(); // (the Side zone's place: the same in both, the zone only switched off)
                string dropFree = editor.DebugZoneAt(sideAt);
                yield return Shot("editor-ordinary");
                OpenTest(archDeck);
                yield return Frames(3);
                _controller.DebugMoveTo(new Vector2(Screen.width / 2f, Screen.height / 2f));
                yield return Frames(3);
                string legendCap = ControllerSupport.DebugLegend, blockCap = editor.DebugProblemsText;
                var bandsCap = editor.DebugDeckBands;
                float mostCap = editor.DebugProblemsScroll.most;
                string dropCap = editor.DebugZoneAt(sideAt), dropMain = editor.DebugZoneAt(editor.DebugZoneOnScreen(Ygo.Engine.DeckBuilding.DeckSection.Main));
                yield return Shot("editor-deck");
                editor.Close();
                yield return Frames(2);
                editor.Open(null);
                yield return Frames(3);
                _controller.DebugMoveTo(new Vector2(Screen.width / 2f, Screen.height / 2f));
                yield return Frames(3);
                string legendBack = ControllerSupport.DebugLegend, dropBack = editor.DebugZoneAt(sideAt);
                var bandsBack = editor.DebugDeckBands;
                editor.Close();
                yield return Frames(2);

                Report($"E16. the Cursor style's hint line in a capsule offers no Side Deck and no favorite (\"{legendCap}\"); the ordinary editor's offers both (\"{legendFree}\"), and again after ({legendBack == legendFree})",
                    !legendCap.Contains("Side") && !legendCap.Contains("favorite") && new[] { "look", "add / remove", "drag", "back", "page", "more filters" }.All(legendCap.Contains)
                    && legendFree.Contains("X  to / from Side") && legendFree.Contains("Y  favorite") && legendBack == legendFree);

                // ---- E17. X pressed on a result, a Main card and an Extra card, in both styles ----------------------------------------------------
                OpenTest(archDeck);
                yield return Frames(3);
                var deck17 = MainSorted();
                var said17 = new List<string>();
                bool ok17 = deck17.Count > 0;
                string home17 = _cardPack.Get(editor.DebugResultCodes().FirstOrDefault()) is CardInfo ri && ri.IsExtraDeckMonster ? "Extra" : "Main";
                foreach (var style in new[] { PadStyle.Cursor, PadStyle.Highlight })
                {
                    PadSettings.Style = style;
                    PadFocus.DebugReset();
                    yield return Frames(3);
                    if (style == PadStyle.Highlight) { yield return EPadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadUp); yield return Frames(2); } // (wakes the frame)
                    foreach (var at in new[] { "result", "Main", "Extra" })
                    {
                        bool onDeck = at != "result";
                        editor.DebugClearSignals();
                        yield return Frames(2);
                        string key = onDeck ? editor.DebugPadDeckKey(at == "Extra" ? Ygo.Engine.DeckBuilding.DeckSection.Extra : Ygo.Engine.DeckBuilding.DeckSection.Main, 0) : editor.DebugPadResultKey(0);
                        var view = editor.DebugPadView(key);
                        if (view == null) { said17.Add($"{style} {(onDeck ? at + " card" : at)}: not there"); ok17 = false; continue; }
                        if (style == PadStyle.Cursor) _controller.DebugMoveTo(RectTransformUtility.WorldToScreenPoint(null, view.TransformPoint(view.rect.center)));
                        else PadFocus.FocusOn(view);
                        yield return Frames(4);
                        yield return EPadPress(UnityEngine.InputSystem.LowLevel.GamepadButton.West);
                        yield return Frames(4);
                        var pill = editor.DebugPill;
                        var box17 = editor.DebugPillBox;
                        bool clear = box17 is { } pb && !pb.box.Overlaps(editor.DebugDeckBands.charts);
                        bool same17 = MainSorted().SequenceEqual(deck17) && editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Extra) == archDeck.Extra.Count && editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Side) == 0 && !editor.DebugDirty;
                        bool frame17 = style == PadStyle.Cursor || PadFocus.DebugCurrentKey == key;
                        said17.Add($"{style} {(onDeck ? at + " card" : at)}: \"{editor.DebugPillWords}\" beside {pill?.section ?? "nothing"}, off the charts {clear}, the deck the same {same17}, the frame still on it {frame17}");
                        ok17 &= editor.DebugPillWords == "No Side Deck in a capsule." && pill?.section == (onDeck ? at : home17) && clear && same17 && frame17;
                    }
                }
                Report($"E17. the pad's X in a capsule only says why: {string.Join("; ", said17)}", ok17);
                PadSettings.Style = styleWas;
                PadFocus.DebugReset();
                editor.Close();
                yield return Frames(2);

                Report($"E18. {archName}: the ordinary editor names its archetype's key cards (\"{System.Text.RegularExpressions.Regex.Replace(archLine, "<.*?>", "")}\"), the capsule editor doesn't ({!blockCap.Contains("key cards")}) and still judges the Extra Deck ({blockCap.Contains("Extra Deck: ")})",
                    archName.Length > 0 && blockFree.Contains("key cards in the deck") && !blockCap.Contains("key cards") && blockCap.Contains("Extra Deck: "));

                string Bands((bool sideHeader, bool sideZone, Rect extra, Rect charts, Rect problems, float text) b) =>
                    $"Side header {b.sideHeader}, zone {b.sideZone}, Extra to {b.extra.yMax:0}, charts {b.charts.yMin:0}-{b.charts.yMax:0}, problems {b.problems.yMin:0}-{b.problems.yMax:0} ({b.text:0} of text)";
                // (Its content fills the block and scrolls only by what doesn't fit: the height the fit and the scroll read is the block's own.)
                bool Fits((bool sideHeader, bool sideZone, Rect extra, Rect charts, Rect problems, float text) b, float most) => b.text >= b.problems.height && Mathf.Abs(most - (b.text - b.problems.height)) < 0.5f;
                Report($"E19. no empty band where the Side Deck would be: in a capsule {Bands(bandsCap)}; the ordinary editor before: {Bands(bandsFree)}; after: {Bands(bandsBack)}; the block scrolls by {mostCap:0} in a capsule, {mostFree:0} in the ordinary editor",
                    !bandsCap.sideHeader && !bandsCap.sideZone && bandsCap.charts.yMin - bandsCap.extra.yMax == 4 && bandsCap.problems.yMin - bandsCap.charts.yMax == 4 && bandsCap.problems.yMax == 1040
                    && Fits(bandsCap, mostCap) && Fits(bandsFree, mostFree)
                    && Placed(bandsFree) && bandsFree.sideHeader && Placed(bandsBack) && bandsBack.sideHeader);
                Report($"E20. a card dropped where the Side Deck would be lands on {dropCap} in a capsule (the Main Deck's middle: {dropMain}), on {dropFree} in the ordinary editor and {dropBack} after",
                    dropCap == "None" && dropMain == "Main" && dropFree == "Side" && dropBack == "Side");

                // ---- E21-E23 (JAK-123's leftovers): Clear deck's question, Sort's and Clear's tooltips, the favorites' stars ---------------------
                (string sort, string clear) Tips() => (editor.DebugBarLook("sort")?.tipBody ?? "", editor.DebugBarLook("clear")?.tipBody ?? "");
                string Words() => editor.DebugQuestion is { } q ? $"{q.title} {q.body}" : "(no question)";
                int Cards21() => editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Main) + editor.CardCount(Ygo.Engine.DeckBuilding.DeckSection.Extra);
                editor.Open(archName);
                yield return Frames(3);
                var tipsFree = Tips();
                editor.DebugAskClearDeck();
                yield return Frames(2);
                string askFree = Words();
                editor.DebugAnswerQuestion("Cancel");
                editor.Close();
                yield return Frames(2);
                OpenTest(archDeck);
                yield return Frames(3);
                var tipsCap = Tips();
                int had21 = Cards21();
                editor.DebugAskClearDeck();
                yield return Frames(2);
                string askCap = Words();
                yield return Shot("editor-clear");
                editor.DebugAnswerQuestion("Clear deck");
                yield return Frames(2);
                int left21 = Cards21();
                editor.DebugUndo();
                yield return Frames(2);
                int back21 = Cards21();
                uint starred = editor.DebugResultCodes().First(); // (the pile's first result: on the capsule's first page)
                editor.Close();
                yield return Frames(2);
                editor.Open(null);
                yield return Frames(3);
                var tipsBack = Tips();
                Report($"E21. Clear deck asks in a capsule \"{askCap}\", clears {had21} to {left21} and Undo brings {back21} back; the ordinary editor asks \"{askFree}\"",
                    askCap == $"Clear all {had21} cards from your capsule deck? Main and Extra empty out. Undo brings them back." && had21 > 10 && left21 == 0 && back21 == had21
                    && askFree.Contains($"cards from {archName}?") && askFree.Contains("Main, Extra and Side empty out."));
                Report($"E22. Sort's and Clear deck's tooltips in a capsule: \"{tipsCap.sort}\" / \"{tipsCap.clear}\"; the ordinary editor's: \"{tipsFree.sort}\" / \"{tipsFree.clear}\", the same after ({tipsBack == tipsFree})",
                    tipsCap.sort.Contains("Main and Extra") && tipsCap.clear.Contains("Main and Extra") && !(tipsCap.sort + tipsCap.clear).Contains("Side")
                    && tipsFree.sort.Contains("Side") && tipsFree.clear.Contains("Side") && tipsBack == tipsFree);
                editor.DebugShowText(starred); // (on the left, nothing added)
                editor.DebugFavorite(); // (stars the card on the left and sets the scope to Favorites, so it's on the page)
                yield return Frames(2);
                bool starFree = editor.DebugResultStars().Contains(starred);
                editor.Close();
                yield return Frames(2);
                OpenTest(archDeck);
                yield return Frames(3);
                bool there23 = editor.DebugResultCodes().FirstOrDefault() == starred;
                int starsCap = editor.DebugResultStars().Count;
                yield return Shot("editor-stars");
                editor.Close();
                yield return Frames(2);
                editor.Open(null);
                yield return Frames(3);
                bool starBack = editor.DebugResultStars().Contains(starred);
                editor.DebugUnfavoriteAll();
                editor.Close();
                yield return Frames(2);
                Report($"E23. your favorite {_cardPack.Get(starred)?.Name}: its star in the ordinary editor ({starFree}), on the capsule's first page ({there23}) with {starsCap} stars there, its star again after ({starBack})",
                    starFree && there23 && starsCap == 0 && starBack);
                // (Taken at E15's throws; the open editor held a line, or the row would prove nothing.)
                string Line(string? l) => l == null ? "none" : $"\"{l.Substring(0, Math.Min(12, l.Length))}...\"";
                Report($"E24. a throw never leaves the editor's hint line behind: open {Line(lineOpen)}; a throw in Close: {Line(lineClose)} as the callback ran, {Line(lineClosed)} after; a throw while opening: {Line(lineThrow)}, {Line(lineThrown)}",
                    lineOpen != null && lineClose == null && lineClosed == null && lineThrow == null && lineThrown == null);

                // ---- E25 (JAK-123's leftovers): a search that finds nothing names the pile, as the scope button does --------------------------
                const string nothing25 = "zzqxzz";
                (string note, string button) Empty25() => (editor.DebugEmptyResults.note, editor.DebugScopeLabel);
                editor.Open(null, p.Collection, editor.DebugDatedList);
                yield return Frames(3);
                int scope25 = editor.DebugScopeIndex;
                bool owned25 = editor.DebugScope(1);
                editor.DebugSearch(nothing25);
                yield return Frames(2);
                var emptyFree = Empty25();
                editor.DebugSearch("");
                editor.DebugScope(scope25);
                editor.Close();
                yield return Frames(2);
                OpenTest(archDeck);
                yield return Frames(3);
                editor.DebugSearch(nothing25);
                yield return Frames(2);
                var emptyCap = Empty25();
                yield return Shot("editor-nomatch");
                editor.DebugSearch("");
                editor.Close();
                yield return Frames(2);
                Report($"E25. a search that finds nothing says \"{emptyCap.note.Replace("\n", " / ")}\" in a capsule under the button \"{emptyCap.button}\", and \"{emptyFree.note.Replace("\n", " / ")}\" under \"{emptyFree.button}\" in the campaign's editor",
                    owned25 && emptyCap.note.EndsWith("\nLooking in: Your pile.") && emptyCap.button.EndsWith("Your pile")
                    && emptyFree.note.EndsWith("\nLooking in: Owned only.") && emptyFree.button.EndsWith("Owned only"));
                }
                UnityEngine.InputSystem.InputSystem.RemoveDevice(eKeys);
                UnityEngine.InputSystem.InputSystem.RemoveDevice(ePad);
            }
            // ==== end of U2's rows ========================================================================================================

            // ==== U3 (JAK-54): Gus's wall (pins, frames, the cover), rows W1-W9 ============================================================
            // (-capsulemutant wall:noarm / wall:list switches one wall rule off: W3 / W2 must fail.)
            {
                if (_editor.IsOpen) _editor.Close();
                yield return Frames(2);
                yield return ReadStory("before the wall");
                p = _campaign.Profile!;
                if (p.Capsule.Active != null) _campaign.ForfeitCapsule(); // (U2's last sitting: left, as a player may)
                DebugSetDp(p, 20_000);
                _campaign.Save();
                if (!screen.CapsuleShown) screen.OpenCapsule();
                yield return Frames(2);
                var dpW = SnapshotDp(p);
                string recordW = CapsuleRecordWords(p), binderW = CapsuleBinderWords(p), libraryW = CapsuleFolderWords(_library.OwnFolder);
                string seenW = File.Exists(seenPath) ? File.ReadAllText(seenPath) : "(none)";
                int expW = p.Exp, playedW = p.DuelsPlayed, frame = fixture.Rules.Frame;
                // Texts on the capsule's screen cut with "…" (a card face's own name cut is the card view's, not a label's).
                List<string> Cuts() => screen.DebugCapsuleRoot == null ? new List<string>()
                    : screen.DebugCapsuleRoot.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && t.text.Contains("…") && t.GetComponentInParent<CardView>() == null).Select(t => t.text).ToList();
                string WallRow() => Rows("wallbox " + box).FirstOrDefault() ?? "(none)";

                // ---- W1. The way in from the shelf: the header's "The wall"; one pin (row 17's 5-0 on Tape 0), no frame yet; the cover's line ----
                screen.DebugCapsuleView("shelf:" + box);
                yield return Frames(3);
                bool wayIn = screen.CapsulePanel == "shelf" && Press1("wall");
                yield return Frames(3);
                yield return Shot("wall");
                var cut1 = Cuts();
                var cover1 = Rows("cover |").FirstOrDefault() ?? "(none)";
                Report($"W1. from the shelf, The wall ({wayIn}) shows the wall ({screen.CapsulePanel}): {WallRow()}; {cover1}; no label cut with \"…\" ({(cut1.Count == 0 ? "none" : string.Join(" / ", cut1))})",
                    wayIn && screen.CapsulePanel == "wall" && WallRow() == $"wallbox {box} | pins 0 | frame - | frameable 0" && screen.CapsuleButtons.ContainsKey("frame:" + box)
                    && cover1.StartsWith("cover | not yet") && cover1.Contains("Tape 4") && cut1.Count == 0);

                // ---- W2. A pin's list in the card view: exactly the saved 5-0 list, one card view a kind, read only (a click changes nothing) --
                {
                    var pin2 = Saved()?.Capsule.Pins.FirstOrDefault(x => x.Box == box && x.Level == 0);
                    var want = pin2 != null ? pin2.List.Main.Concat(pin2.List.Extra).OrderBy(c => c).ToList() : new List<uint>();
                    string saveBefore = File.ReadAllText(_campaign.SavePath);
                    bool opened = Press1($"pin:{box}:0");
                    yield return Frames(3);
                    yield return Shot("pin");
                    var drawn = screen.DebugCapsulePinCodes.OrderBy(c => c).ToList();
                    var views = screen.DebugCapsuleRoot != null ? screen.DebugCapsuleRoot.GetComponentsInChildren<CardView>().ToList() : new List<CardView>();
                    int kinds = want.Distinct().Count();
                    // The cards wear no copy of yours: drawn again with CardFoil.OwnedLook counted, it is never asked.
                    var ownedLook = CardFoil.OwnedLook;
                    int lookAsked = 0;
                    CardFoil.OwnedLook = c => { lookAsked++; return ownedLook?.Invoke(c); };
                    try { screen.DebugCapsuleView("wall"); Press1($"pin:{box}:0"); }
                    finally { CardFoil.OwnedLook = ownedLook; }
                    yield return Frames(2);
                    views = screen.DebugCapsuleRoot != null ? screen.DebugCapsuleRoot.GetComponentsInChildren<CardView>().ToList() : new List<CardView>();
                    string seen2 = File.Exists(seenPath) ? File.ReadAllText(seenPath) : "(none)", library2 = CapsuleFolderWords(_library.OwnFolder), binder2 = CapsuleBinderWords(p);
                    if (views.Count > 0)
                        UnityEngine.EventSystems.ExecuteEvents.Execute(views[0].gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                    yield return Frames(3);
                    var reader = screen.DebugCapsuleReader;
                    bool readerWasOpen = reader != null; // (read now: Unity's == calls a destroyed object null)
                    var readerButtons = reader != null ? reader.GetComponentsInChildren<Button>().Select(x => x.GetComponentInChildren<Text>()?.text ?? "").ToList() : new List<string>();
                    yield return Shot("pin-reader");
                    bool closed2 = CapsuleControllerBack();
                    yield return Frames(2);
                    bool readerShut = screen.DebugCapsuleReader == null && screen.CapsulePanel == "pin";
                    _campaign.Save();
                    bool sameSave = File.ReadAllText(_campaign.SavePath) == saveBefore;
                    bool sameFiles = (File.Exists(seenPath) ? File.ReadAllText(seenPath) : "(none)") == seen2 && CapsuleFolderWords(_library.OwnFolder) == library2 && CapsuleBinderWords(p) == binder2;
                    var cut2 = Cuts();
                    Report($"W2. the pin ({opened}, {screen.CapsulePanel}: {Rows("pin |").FirstOrDefault()}): {drawn.Count} cards drawn = the saved list's {want.Count} ({drawn.SequenceEqual(want)}), {views.Count} card views for {kinds} kinds; "
                           + $"your copies' look asked {lookAsked} times; a card chosen opens its details (open {readerWasOpen}, buttons [{string.Join(", ", readerButtons)}]), B closed them ({closed2}, still the list {readerShut}); "
                           + $"the save, seen.txt, the deck library and the binder unchanged ({sameSave}, {sameFiles}); no label cut ({cut2.Count == 0})",
                        opened && screen.CapsulePanel == "pin" && want.Count >= 40 && drawn.SequenceEqual(want) && views.Count == kinds && lookAsked == 0
                        && readerWasOpen && readerButtons.SequenceEqual(new[] { "Close" }) && closed2 && readerShut && sameSave && sameFiles && cut2.Count == 0);
                    bool back2 = CapsuleControllerBack();
                    yield return Frames(2);
                    Report($"W2. the pad's B on the list ({back2}): the wall ({screen.CapsulePanel}), the focus on its pin ({screen.DebugCapsuleFocusKey})",
                        back2 && screen.CapsulePanel == "wall" && screen.DebugCapsuleFocusKey == $"pin:{box}:0");
                }

                // ---- W3. A frame: the first click only asks (nothing paid); the second pays capsule.frame once and hangs Tape 0 in its trim ------
                {
                    int dp3 = p.Dp, spent3 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame);
                    Press1("frame:" + box);
                    yield return Frames(2);
                    bool asked = screen.DebugCapsuleArmed && p.Dp == dp3 && !p.Capsule.Frames.ContainsKey(box) && screen.DebugCapsuleFocusKey == "frame:" + box;
                    string status3 = screen.DebugCapsuleStatus;
                    Report($"W3. the first click on Frame asks first ({asked}: armed {screen.DebugCapsuleArmed}, DP {dp3} -> {p.Dp}, the focus on it {screen.DebugCapsuleFocusKey}); Gus: \"{status3}\"",
                        asked && status3.Length > 0);
                    if (screen.DebugCapsuleArmed) Press1("frame:" + box);
                    yield return Frames(3);
                    var saved3 = Saved();
                    yield return Shot("wall-framed");
                    var trim3 = Rows("trim " + box).FirstOrDefault() ?? "(none)";
                    Report($"W3. the second click: DP {dp3} -> {p.Dp} (the frame {frame}), {Ledger.CapsuleFrame} +{p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - spent3}; the ledger reconciles ({p.Dp - Ledger.Net(p)} = {ledgerStart}); "
                           + $"saved frame Tape {(saved3?.Capsule.Frames.TryGetValue(box, out var sf) == true ? sf.ToString() : "-")}; {WallRow()}; {trim3}; no frame button left ({!screen.CapsuleButtons.ContainsKey("frame:" + box)}); \"{screen.DebugCapsuleStatus}\"",
                        p.Dp == dp3 - frame && p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - spent3 == frame && p.Dp - Ledger.Net(p) == ledgerStart
                        && saved3?.Capsule.Frames.TryGetValue(box, out var sf3) == true && sf3 == 0 && WallRow() == $"wallbox {box} | pins 0 | frame 0 | frameable -"
                        && trim3 == $"trim {box} | tape 0 | wood" && !screen.CapsuleButtons.ContainsKey("frame:" + box) && screen.DebugCapsuleFocusKey == "framed:" + box
                        && _campaign.CapsuleLine("r6b").Length > 0 && screen.DebugCapsuleStatus.EndsWith(": " + _campaign.CapsuleLine("r6b")));
                    Press1("framed:" + box);
                    yield return Frames(3);
                    yield return Shot("pin-framed");
                    Report($"W3. the framed list shows its trim: {Rows("pintrim").FirstOrDefault()} ({Rows("pin |").FirstOrDefault()})",
                        screen.CapsulePanel == "pin" && Rows("pintrim").FirstOrDefault() == "pintrim | tape 0 | wood" && Rows("pin |").FirstOrDefault()?.Contains("framed yes") == true);
                    Press1("wall:back");
                    yield return Frames(2);
                }

                // ---- W4. A 5-0 on Tape 1 (rounds through the engine; a round's result shown between): the header's The wall and The Log are
                //      off under a result; its end card's frame line and "See the wall", which plays the queued scenes through the real
                //      PlayResultStory (capsule-first-pin, trigger capsulepin, once) and then shows the wall ------------------------------
                CapsuleDuelResult? last4 = null;
                string pinScene = _story.Scenes.FirstOrDefault(sc => sc.Trigger == Capsules.PinEvent)?.Id ?? "";
                // A sitting at a tape, built (the table shows), then rounds through the engine; the result of round 1 shown and continued.
                string headerLine = "";
                bool headerOk = false;
                IEnumerator Sitting(int level, int rounds)
                {
                    screen.DebugCapsuleView("shelf:" + box);
                    yield return Frames(2);
                    screen.DebugCapsulePickTape(level);
                    yield return Frames(2);
                    Press1("label:0");
                    yield return Frames(2);
                    Press1("pay");
                    yield return Frames(2);
                    Press1("openall");
                    yield return Frames(2);
                    Press1("tobuild");
                    yield return Frames(2);
                    Press1("autobuild");
                    yield return Frames(2);
                    for (int r = 0; r < rounds && p.Capsule.Active != null; r++)
                    {
                        CapsulePlay.BeginDuel(p.Capsule, fixture);
                        last4 = _campaign.RecordCapsule(0, DuelEnd.Natural);
                        if (r == 0 && last4 != null && !last4.Over)
                        {
                            _campaign.TakeQueuedStory();
                            screen.OpenCapsuleResult(last4, "a test seat", () => screen.OpenCapsule());
                            yield return Frames(2);
                            bool wallOff = screen.DebugCapsuleWallButton?.GetComponent<Button>()?.interactable == false && screen.DebugCapsuleLogButton?.GetComponent<Button>()?.interactable == false;
                            bool pressed = Press1("wall") || Press1("log");
                            if (screen.DebugCapsuleWallButton?.GetComponent<Button>() is Button wb) wb.onClick.Invoke(); // (as a click that got through would)
                            yield return Frames(2);
                            string under = screen.CapsulePanel;
                            Press1("continue");
                            yield return Frames(3);
                            headerLine = $"under round 1's result the header's The wall and The Log are off ({wallOff}), pressing them did nothing ({!pressed}, still {under}); Continue: {screen.CapsulePanel}";
                            headerOk = wallOff && !pressed && under == "result" && screen.CapsulePanel == "seat";
                        }
                    }
                    _campaign.Save();
                }
                {
                    p.Seen.Remove(pinScene); // (row 17's pin may have played it: this row proves it plays once from here)
                    _campaign.Save();
                    yield return Sitting(1, fixture.Rules.Rounds);
                    Report($"W10. {headerLine}", headerOk);
                    // (As FinishCapsuleDuel's ShowResultsSoon queues a round's scenes, then its result's Continue plays them.)
                    if (last4 != null) _campaign.QueueAlleyStory(last4.Events, _campaign.CapsuleFill(box, last4.Wins), new List<Grant>());
                    var story4 = _campaign.TakeQueuedStory();
                    if (last4 != null) screen.OpenCapsuleResult(last4, "a test seat", () => PlayResultStory(story4, () => screen.OpenCapsule()));
                    yield return Frames(3);
                    yield return Shot("end-frame");
                    var end4 = Rows("result |");
                    var line4 = end4.FirstOrDefault(r => r.Contains("Gus's wall")) ?? "(none)";
                    var cut4 = Cuts();
                    Report($"W4. a 5-0 on Tape 1 (pinned {last4?.Pinned}, tape {p.Capsule.Pins.FirstOrDefault(x => x.Box == box && x.Level == 1)?.Level}): the end card ({screen.CapsulePanel}) says \"{line4}\", "
                           + $"\"See the wall\" on it ({screen.CapsuleButtons.ContainsKey("towall")}); no label cut ({cut4.Count == 0})",
                        last4 != null && last4.Over && last4.Pinned && screen.CapsulePanel == "end" && line4.Contains(frame.ToString("N0")) && line4.Contains("Tape 1")
                        && screen.CapsuleButtons.ContainsKey("towall") && screen.CapsuleButtons.ContainsKey("continue") && cut4.Count == 0);
                    bool unseen4 = !p.Seen.Contains(pinScene);
                    Press1("towall");
                    yield return Until(() => _storyScreen.IsOpen, 6);
                    bool played4 = _storyScreen.IsOpen;
                    string sceneShown = _storyScreen.DebugPlace;
                    yield return ReadStory("after the end card");
                    yield return Until(() => screen.CapsuleShown && screen.CapsulePanel == "wall", 6);
                    Report($"W4. \"See the wall\": {pinScene} played first through PlayResultStory ({played4}, at \"{sceneShown}\", unseen before {unseen4}, seen after {p.Seen.Contains(pinScene)}), then the wall ({screen.CapsulePanel}): {WallRow()}",
                        pinScene.Length > 0 && played4 && unseen4 && p.Seen.Contains(pinScene) && screen.CapsulePanel == "wall" && WallRow() == $"wallbox {box} | pins 0,1 | frame 0 | frameable 1");
                }

                // ---- W5. Short of DP: the re-frame can't be paid (its button off, the reason said), nothing moves --------------------------------
                {
                    int dpKeep = p.Dp;
                    DebugSetDp(p, frame - 1);
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    bool pressed = screen.DebugCapsulePress("frame:" + box);
                    bool off = !pressed && p.Capsule.Frames.TryGetValue(box, out var f5) && f5 == 0 && p.Dp == frame - 1;
                    Report($"W5. with {frame - 1} DP the re-frame is off (pressed {pressed}), the frame still Tape 0, DP unchanged; \"{screen.DebugCapsuleStatus}\"",
                        off && screen.DebugCapsuleStatus.Contains(frame.ToString("N0")));
                    DebugSetDp(p, dpKeep);
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                }

                // ---- W6. The re-frame for the higher tape: two clicks, capsule.frame once more, the trim now Tape 1's ----------------------------------
                {
                    int dpW6 = p.Dp, spent6 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame);
                    var label6 = screen.DebugCapsuleButton("frame:" + box)?.GetComponentInChildren<Text>()?.text ?? "(none)";
                    Press1("frame:" + box);
                    yield return Frames(2);
                    if (screen.DebugCapsuleArmed) Press1("frame:" + box);
                    yield return Frames(3);
                    Report($"W6. \"{label6}\": DP {dpW6} -> {p.Dp}, {Ledger.CapsuleFrame} +{p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - spent6}; {WallRow()}; {Rows("trim " + box).FirstOrDefault()}",
                        label6.StartsWith("Re-frame for Tape 1") && p.Dp == dpW6 - frame && p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - spent6 == frame
                        && WallRow() == $"wallbox {box} | pins 0,1 | frame 1 | frameable -" && Rows("trim " + box).FirstOrDefault() == $"trim {box} | tape 1 | copper"
                        && Saved()?.Capsule.Frames.TryGetValue(box, out var sf6) == true && sf6 == 1);
                }

                // ---- W7. The cover: not in the Album's drawer below its tape; listed (and its line says so) once that tape is open --------------------
                {
                    var cover = _campaign.Covers.Get("gus-back-room");
                    int open7 = p.Capsule.LevelOpen;
                    bool listedBefore = cover != null && AlbumCovers.Listed(p, _campaign.Covers).Any(c => c.Id == cover.Id);
                    string row7 = Rows("cover |").FirstOrDefault() ?? "(none)";
                    p.Capsule.LevelOpen = Math.Max(open7, cover?.NeedsCapsuleLevel ?? 4);
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    bool listedAfter = cover != null && AlbumCovers.Listed(p, _campaign.Covers).Any(c => c.Id == cover.Id);
                    string row7b = Rows("cover |").FirstOrDefault() ?? "(none)";
                    yield return Shot("wall-cover");
                    p.Capsule.LevelOpen = open7;
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    Report($"W7. the cover ({cover?.Name}, needs Tape {cover?.NeedsCapsuleLevel}): at Tape {open7} open not listed ({!listedBefore}): \"{row7}\"; at its tape listed ({listedAfter}): \"{row7b}\"",
                        cover != null && open7 < cover.NeedsCapsuleLevel && !listedBefore && row7.StartsWith("cover | not yet") && listedAfter && row7b.StartsWith("cover | listed") && row7b.Contains(cover.Price.ToString("N0")));
                }

                // ---- W8. Saved and loaded: the same wall; B on the wall goes back to where it opened from ---------------------------------------------
                {
                    var rows8 = Rows("wallbox ").Concat(Rows("trim ")).ToList();
                    screen.HideCapsule();
                    _campaign.DebugReload();
                    p = _campaign.Profile!;
                    screen.OpenCapsule();
                    yield return Frames(2);
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    var rows8b = Rows("wallbox ").Concat(Rows("trim ")).ToList();
                    Report($"W8. reloaded: the same wall ({rows8b.SequenceEqual(rows8)}): {string.Join(" / ", rows8b)}; pins {p.Capsule.Pins.Count(x => x.Box == box)}, frame Tape {(p.Capsule.Frames.TryGetValue(box, out var f8) ? f8 : -1)}",
                        rows8b.SequenceEqual(rows8) && rows8.Count == 2 && p.Capsule.Frames.TryGetValue(box, out var f8b) && f8b == 1);
                    screen.DebugCapsulePress("log");
                    yield return Frames(2);
                    var logRow = Rows("log " + box).FirstOrDefault() ?? "(none)";
                    Report($"W8. the Log names the frame: {logRow}", logRow.Contains("5-0 on Tape 1") && logRow.Contains("Tape 1 framed"));
                    Press1("wall");
                    yield return Frames(2);
                    bool backW8 = CapsuleControllerBack();
                    yield return Frames(2);
                    Report($"W8. the wall opened from the Log, B ({backW8}): {screen.CapsulePanel}", backW8 && screen.CapsulePanel == "log");
                }

                // ---- W9. Since the wall's rows began: DP moved only by the Tape 1 seat and deposit, its 5-0's pay and deposit back (JAK-153), and two
                //      frames; record, EXP, binder, seen.txt and the deck library as they were ---------------------------------------------------
                {
                    var spentW = p.DpSpent.Where(kv => kv.Value != dpW.Spent.GetValueOrDefault(kv.Key)).Select(kv => $"{kv.Key} +{kv.Value - dpW.Spent.GetValueOrDefault(kv.Key)}").ToList();
                    var earnedW = p.DpEarned.Where(kv => kv.Value != dpW.Earned.GetValueOrDefault(kv.Key)).Select(kv => $"{kv.Key} +{kv.Value - dpW.Earned.GetValueOrDefault(kv.Key)}").ToList();
                    int frames9 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - dpW.Spent.GetValueOrDefault(Ledger.CapsuleFrame);
                    int entries9 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - dpW.Spent.GetValueOrDefault(Ledger.CapsuleEntry);
                    int held9 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) - dpW.Spent.GetValueOrDefault(Ledger.CapsuleDeposit);
                    int back9 = p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - dpW.Earned.GetValueOrDefault(Ledger.CapsuleDepositBack);
                    int paid9 = p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - dpW.Earned.GetValueOrDefault(Ledger.CapsuleRound)
                        + p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) - dpW.Earned.GetValueOrDefault(Ledger.CapsuleFinish);
                    int dep1 = CapsulePlay.Deposit(fixture, 1), pay1 = CapsulePlay.SittingPay(fixture, 1, "WWWWW", false);
                    string seen9 = File.Exists(seenPath) ? File.ReadAllText(seenPath) : "(none)";
                    bool same = CapsuleRecordWords(p) == recordW && CapsuleBinderWords(p) == binderW && CapsuleFolderWords(_library.OwnFolder) == libraryW && seen9 == seenW && p.Exp == expW && p.DuelsPlayed == playedW;
                    Report($"W9. DP since the wall: spent [{string.Join(", ", spentW)}], earned [{string.Join(", ", earnedW)}]: frames {frames9} (2 x {frame}), entries {entries9} (Tape 1: {CapsulePlay.Entry(fixture, 1)}), "
                           + $"deposit {held9} held and {back9} back (Tape 1: {dep1}), the 5-0's pay {paid9} (the table's {pay1}); record, EXP, binder, seen.txt and the deck library unchanged ({same})",
                        frames9 == 2 * frame && entries9 == CapsulePlay.Entry(fixture, 1) && held9 == dep1 && back9 == dep1 && paid9 == pay1
                        && spentW.All(s => new[] { Ledger.CapsuleEntry, Ledger.CapsuleDeposit, Ledger.CapsuleFrame, Ledger.Debug }.Any(k => s.StartsWith(k + " ")))
                        && earnedW.All(s => new[] { Ledger.CapsuleRound, Ledger.CapsuleFinish, Ledger.CapsuleDepositBack, Ledger.Debug }.Any(k => s.StartsWith(k + " "))) && same && p.Dp - Ledger.Net(p) == ledgerStart);
                }

                // ---- U3 review rows (W11-W18; W10 is in W4's sitting): after W9's DP count, so their own buys and stakes don't enter it -------
                // Labels that don't fit their box at their own full size (best fit would shrink them; one line measured by its preferred
                // width, a wrapping one by its preferred height at the box's width), card faces aside.
                List<string> TooWide()
                {
                    var bad = new List<string>();
                    var root = screen.DebugCapsuleRoot;
                    if (root == null) return bad;
                    var gen = new TextGenerator();
                    foreach (var t in root.GetComponentsInChildren<Text>())
                    {
                        if (!t.isActiveAndEnabled || t.text.Length == 0 || t.GetComponentInParent<CardView>() != null) continue;
                        var r = t.rectTransform.rect;
                        var set = t.GetGenerationSettings(new Vector2(r.width, r.height));
                        set.resizeTextForBestFit = false;
                        set.fontSize = t.resizeTextForBestFit ? t.resizeTextMaxSize : t.fontSize;
                        bool wraps = t.horizontalOverflow == HorizontalWrapMode.Wrap;
                        float need = wraps ? gen.GetPreferredHeight(t.text, set) / t.pixelsPerUnit : gen.GetPreferredWidth(t.text, set) / t.pixelsPerUnit;
                        float room = wraps ? r.height : r.width;
                        if (need > room + 0.5f) bad.Add($"\"{t.text.Replace("\n", " ")}\" needs {need:0} of {room:0} px");
                    }
                    return bad;
                }
                {
                    // ---- W11. A 5-0 again at the framed tape (1): it counts as a pin, but the framed list stays up; the end card says so
                    //      (no "pinned" line from Gus); the first-pin scene doesn't play again ------------------------------------------
                    DebugSetDp(p, 20_000);
                    var kept = p.Capsule.Pins.First(x => x.Box == box && x.Level == 1);
                    int keptCounter = kept.Counter;
                    var keptCards = kept.List.Main.Concat(kept.List.Extra).OrderBy(c => c).ToList();
                    int finished11 = p.Capsule.Finished;
                    yield return Sitting(1, fixture.Rules.Rounds);
                    if (last4 != null) _campaign.QueueAlleyStory(last4.Events, _campaign.CapsuleFill(box, last4.Wins), new List<Grant>());
                    var story11 = _campaign.TakeQueuedStory();
                    if (last4 != null) screen.OpenCapsuleResult(last4, "a test seat", () => PlayResultStory(story11, () => screen.OpenCapsule()));
                    yield return Frames(3);
                    yield return Shot("end-kept");
                    var end11 = Rows("result |");
                    var line11 = end11.FirstOrDefault(r => r.Contains("Gus's wall")) ?? "(none)";
                    var now11 = p.Capsule.Pins.First(x => x.Box == box && x.Level == 1);
                    bool same11 = now11.Counter == keptCounter && now11.List.Main.Concat(now11.List.Extra).OrderBy(c => c).SequenceEqual(keptCards);
                    bool noR5 = !end11.Any(r => r.Contains("Pinned in your row") || r.Contains("Pinned on the board"));
                    bool pinEvent11 = last4?.Events.Contains(Capsules.PinEvent) == true;
                    bool pinDue = _story.Scenes.Any(sc => sc.Trigger == Capsules.PinEvent && !p.Seen.Contains(sc.Id));
                    Press1("continue");
                    yield return Until(() => _storyScreen.IsOpen, 2);
                    bool replayed = _storyScreen.IsOpen;
                    yield return ReadStory("after the kept 5-0");
                    yield return Until(() => screen.CapsuleShown, 4);
                    var saved11 = Saved()?.Capsule.Pins.FirstOrDefault(x => x.Box == box && x.Level == 1);
                    Report($"W11. a 5-0 again at framed Tape 1 (pinned {last4?.Pinned}, kept framed {last4?.KeptFramed}, finished {finished11} -> {p.Capsule.Finished}): the pin is still capsule {now11.Counter} with the framed list ({same11}, saved {saved11?.Counter}); "
                           + $"the end card says \"{line11}\", no pinned line from Gus ({noR5}); the pin event raised ({pinEvent11}), {pinScene} due again ({pinDue}; a scene played: {replayed}); then {screen.CapsulePanel}",
                        last4 != null && last4.Over && last4.Pinned && last4.KeptFramed && same11 && saved11?.Counter == keptCounter && line11.Contains("stays up") && noR5 && pinEvent11 && !pinDue
                        && p.Capsule.Finished == finished11 + 1 && screen.CapsulePanel == "shelf");

                    // ---- W12. Leaving for the hub from a pin's list: the next visit starts on the boxes ------------------------------------
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    Press1($"pin:{box}:0");
                    yield return Frames(2);
                    string from12 = screen.CapsulePanel;
                    Press1("back");
                    yield return Frames(3);
                    bool hub12 = !screen.CapsuleShown && screen.IsOpen;
                    screen.OpenCapsule();
                    yield return Frames(3);
                    Report($"W12. from the list ({from12}) Back to the shop: the hub ({hub12}); the back room again: {screen.CapsulePanel}", from12 == "pin" && hub12 && screen.CapsulePanel == "boxes");

                    // ---- W13. The wall opened during a sitting: its back goes to the table ------------------------------------------------
                    yield return Sitting(0, 0);
                    string table = screen.CapsulePanel;
                    Press1("wall");
                    yield return Frames(2);
                    string back13 = screen.DebugCapsuleButton("wall:back")?.GetComponentInChildren<Text>()?.text ?? "(none)";
                    Press1("wall:back");
                    yield return Frames(2);
                    Report($"W13. during a sitting ({table}) The wall, then \"{back13}\": {screen.CapsulePanel}", table == "seat" && back13 == "Back to the table" && screen.CapsulePanel == "seat");
                    _campaign.ForfeitCapsule();
                    _campaign.Save();

                    // ---- W14. The widest labels fit at full size: a box with a frame (Tape 1) and a higher pin (Tape 4, added for the row):
                    //      "Re-frame for Tape 4", armed "Sure? Click again", and the list's own; every other label on the wall and list -------
                    p.Capsule.Pins.Add(new CapsulePin { Box = box, Level = 4, Counter = keptCounter, List = kept.List.Clone() });
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    var label14 = screen.DebugCapsuleButton("frame:" + box)?.GetComponentInChildren<Text>()?.text ?? "(none)";
                    var wide14 = TooWide();
                    Press1("frame:" + box);
                    yield return Frames(2);
                    var armed14 = screen.DebugCapsuleButton("frame:" + box)?.GetComponentInChildren<Text>()?.text ?? "(none)";
                    var wideArmed = TooWide();
                    yield return Shot("wall-armed-reframe");
                    CapsuleControllerBack();
                    yield return Frames(2);
                    Press1($"pin:{box}:4");
                    yield return Frames(2);
                    var widePin = TooWide();
                    Press1("frame:" + box);
                    yield return Frames(2);
                    var widePinArmed = TooWide();
                    yield return Shot("pin-armed");
                    CapsuleControllerBack();
                    yield return Frames(2);
                    var allWide = wide14.Concat(wideArmed).Concat(widePin).Concat(widePinArmed).Distinct().ToList();
                    Report($"W14. \"{label14}\" and armed \"{armed14}\" (and the list's) fit at full size; labels too wide on the wall, armed, the list, armed: {(allWide.Count == 0 ? "none" : string.Join("; ", allWide))}",
                        label14 == $"Re-frame for Tape 4: {frame:N0} DP" && armed14 == $"Sure? Click again: {frame:N0} DP" && allWide.Count == 0);

                    // ---- W15. Buying at exactly the price: DP to 0, the frame at Tape 4 -------------------------------------------------------
                    Press1("wall:back");
                    yield return Frames(2);
                    DebugSetDp(p, frame);
                    int spent15 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame);
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    bool on15 = Press1("frame:" + box);
                    yield return Frames(2);
                    Press1("frame:" + box);
                    yield return Frames(2);
                    Report($"W15. with exactly {frame:N0} DP the frame is on ({on15}) and buys: DP {p.Dp}, {Ledger.CapsuleFrame} +{p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - spent15}, frame Tape {p.Capsule.Frames.GetValueOrDefault(box, -1)}; the ledger reconciles ({p.Dp - Ledger.Net(p) == ledgerStart})",
                        on15 && p.Dp == 0 && p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - spent15 == frame && p.Capsule.Frames.GetValueOrDefault(box, -1) == 4 && p.Dp - Ledger.Net(p) == ledgerStart);
                    DebugSetDp(p, 20_000);

                    // ---- W16. A save with no pins: each box says how to earn one, nothing to frame, no frame button ---------------------------
                    var pinsKeep = p.Capsule.Pins.ToList();
                    var framesKeep = new Dictionary<string, int>(p.Capsule.Frames);
                    p.Capsule.Pins.Clear();
                    p.Capsule.Frames.Clear();
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    yield return Shot("wall-empty");
                    bool noButton = !screen.CapsuleButtons.Keys.Any(x => x.StartsWith("frame:") || x.StartsWith("pin:") || x.StartsWith("framed:"));
                    var wide16 = TooWide();
                    Report($"W16. no pins: {WallRow()}; no pin, plaque or frame button ({noButton}); too wide: {(wide16.Count == 0 ? "none" : string.Join("; ", wide16))}",
                        WallRow() == $"wallbox {box} | pins - | frame - | frameable -" && noButton && wide16.Count == 0);
                    p.Capsule.Pins.AddRange(pinsKeep);
                    foreach (var kv in framesKeep) p.Capsule.Frames[kv.Key] = kv.Value;

                    // ---- W17. A pinned box that no longer ships (the check's shut data, where it ships no): still on the wall, its list opens ----
                    _campaign.DebugSwapCapsules(shut);
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    string row17 = WallRow();
                    yield return Shot("wall-off-shelf");
                    bool opens17 = Press1($"pin:{box}:1");
                    yield return Frames(2);
                    string panel17 = screen.CapsulePanel;
                    Press1("wall:back");
                    yield return Frames(2);
                    _campaign.DebugSwapCapsules(fixture);
                    Report($"W17. the box off the shelf: {row17}; its list opens ({opens17}, {panel17})", row17.StartsWith($"wallbox {box} | pins 0,1,4 | frame 4") && row17.EndsWith("| off the shelf") && opens17 && panel17 == "pin");

                    // ---- W18. Fourteen more boxes (pins under ids the data doesn't have): the wall pages, six rows a page, none overlapping -----
                    for (int i = 1; i <= 14; i++) p.Capsule.Pins.Add(new CapsulePin { Box = $"zz{i:00}", Level = 0, Counter = keptCounter, List = kept.List.Clone() });
                    screen.DebugCapsuleView("wall");
                    yield return Frames(2);
                    var seenRows = new List<string>();
                    var overlaps = new List<string>();
                    var pagesSeen = new List<string>();
                    for (int pg = 0; pg < 5; pg++)
                    {
                        pagesSeen.Add(Rows("wallpage").FirstOrDefault() ?? "(none)");
                        seenRows.AddRange(Rows("wallbox ").Select(r => r.Split('|')[0].Trim()));
                        // Each row clear of the next and of the page bar and the back button under them (screen rects).
                        var rects = screen.DebugCapsuleWallRows.Select(r => { var c = new Vector3[4]; r.GetWorldCorners(c); return (top: c[1].y, bottom: c[0].y); }).ToList();
                        var under = new[] { screen.DebugCapsuleButton("wall:next"), screen.DebugCapsuleButton("wall:prev"), screen.DebugCapsuleButton("wall:back") }.Where(x => x != null)
                            .Select(x => { var c = new Vector3[4]; x!.GetWorldCorners(c); return c[1].y; }).ToList();
                        for (int i = 0; i + 1 < rects.Count; i++) if (rects[i].bottom < rects[i + 1].top - 0.5f) overlaps.Add($"page {pg + 1} rows {i + 1}/{i + 2}");
                        if (rects.Count > 0 && under.Any(t => rects[^1].bottom < t - 0.5f)) overlaps.Add($"page {pg + 1} last row over the buttons");
                        if (pg == 0) yield return Shot("wall-paged");
                        if (!Press1("wall:next")) break;
                        yield return Frames(2);
                    }
                    var wide18 = TooWide();
                    Report($"W18. 15 boxes: pages [{string.Join(", ", pagesSeen)}], {seenRows.Distinct().Count()} rows seen ({seenRows.Count} drawn); overlaps: {(overlaps.Count == 0 ? "none" : string.Join(", ", overlaps))}; too wide: {(wide18.Count == 0 ? "none" : string.Join("; ", wide18))}",
                        pagesSeen.Count == 3 && pagesSeen[0] == "wallpage | 1 of 3 | rows 6" && pagesSeen[2] == "wallpage | 3 of 3 | rows 3" && seenRows.Count == 15 && seenRows.Distinct().Count() == 15
                        && overlaps.Count == 0 && wide18.Count == 0);
                    // ---- W19. The real capsules.txt: the boxes list exactly the shipping boxes with a vault file; each opens its shelf; a
                    //      capsule of one not yet played, played whole, raises no capsuleall (the others aren't all finished) -----------------
                    _campaign.DebugSwapCapsules(real);
                    var withVault = real.Boxes.Where(b => b.Ships && File.Exists(Path.Combine(_campaign.DataFolder, Capsules.VaultFolder, b.Id + ".txt"))).Select(b => b.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    screen.DebugCapsuleView("boxes");
                    yield return Frames(2);
                    var listed19 = screen.CapsuleButtons.Keys.Where(x => x.StartsWith("box:")).Select(x => x.Substring(4)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    var shelves19 = new List<string>();
                    foreach (var id in listed19)
                    {
                        screen.DebugCapsuleView("boxes");
                        yield return Frames(1);
                        bool went = Press1("box:" + id);
                        yield return Frames(2);
                        shelves19.Add($"{id} {(went && screen.CapsulePanel == "shelf" && screen.CapsuleButtons.ContainsKey("label:0") ? "shelf" : screen.CapsulePanel)}");
                    }
                    var one = listed19.FirstOrDefault(id => !(p.Capsule.Boxes.TryGetValue(id, out var bs) && bs.Played > 0));
                    CapsuleDuelResult? last19 = null;
                    if (one != null)
                    {
                        DebugSetDp(p, 20_000);
                        screen.DebugCapsuleView("shelf:" + one);
                        yield return Frames(2);
                        screen.DebugCapsulePickTape(0);
                        foreach (var key in new[] { "label:0", "pay", "openall", "tobuild", "autobuild" }) { Press1(key); yield return Frames(2); }
                        for (int r = 0; r < real.Rules.Rounds && p.Capsule.Active != null; r++)
                        {
                            CapsulePlay.BeginDuel(p.Capsule, real);
                            last19 = _campaign.RecordCapsule(0, DuelEnd.Natural);
                        }
                        _campaign.Save();
                    }
                    int done19 = listed19.Count(id => p.Capsule.Boxes.TryGetValue(id, out var bs) && bs.Played > 0);
                    Report($"W19. the real data: vault files for [{string.Join(", ", withVault)}], the boxes list [{string.Join(", ", listed19)}]; shelves [{string.Join(", ", shelves19)}]; "
                           + $"a capsule of {one} played whole (over {last19?.Over}, events {string.Join(" ", last19?.Events ?? new List<string>())}): boxes played {done19} of {listed19.Count}, capsuleall raised {last19?.Events.Contains(Capsules.AllEvent)}",
                        withVault.Count >= 2 && listed19.SequenceEqual(withVault) && shelves19.All(x => x.EndsWith(" shelf")) && last19 != null && last19.Over
                        && done19 < listed19.Count && !last19.Events.Contains(Capsules.AllEvent));
                    _campaign.DebugSwapCapsules(fixture);
                    p.Capsule.Pins.RemoveAll(x => x.Box.StartsWith("zz"));
                    p.Capsule.Pins.RemoveAll(x => x.Box == box && x.Level == 4);
                    p.Capsule.Frames[box] = 1;
                    _campaign.Save();
                    screen.DebugCapsuleView("boxes");
                    yield return Frames(2);
                }
            }
            // ==== end of U3's rows ========================================================================================================

            screen.CloseCapsule();
            yield return Frames(2);
            Debug.Log($"capsule check: {bad} row(s) failed at {size}; shots in {folder}");
        }

        /// <summary>For the capsule check: the save's wins, losses and match wins, as one line (sorted).</summary>
        private static string CapsuleRecordWords(Profile p) =>
            string.Join(";", p.Wins.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"w {kv.Key} {kv.Value}"))
            + "|" + string.Join(";", p.Losses.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"l {kv.Key} {kv.Value}"))
            + "|" + string.Join(";", p.MatchWins.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"m {kv.Key} {kv.Value}"));

        /// <summary>For the capsule check: the binder as its copies (code, rarity, seed), sorted.</summary>
        private static string CapsuleBinderWords(Profile p) =>
            string.Join(";", p.Collection.All.Select(c => $"{c.Code}.{(int)c.Rarity}.{c.Seed}").OrderBy(x => x, StringComparer.Ordinal));

        /// <summary>For the capsule check: a folder's files (names and sizes, recursively, seen.txt included), sorted.</summary>
        private static string CapsuleFolderWords(string folder) => !Directory.Exists(folder) ? "(none)"
            : string.Join(";", Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => $"{Path.GetRelativePath(folder, f)}:{new FileInfo(f).Length}").OrderBy(x => x, StringComparer.Ordinal));

        /// <summary>For the capsule check: the capsule event's counted duels today (0 when it hasn't spent today, -1 with no calendar).</summary>
        private static int CapsuleEventDuels(GameCalendar? cal) =>
            cal == null ? -1 : cal.State.Events.TryGetValue(CalendarEvents.Capsule, out var e) && e.Day == cal.State.Day ? e.Duels : 0;

        /// <summary>
        /// The harness's CapsuleFixtures.VaultText, ported: a vault for <paramref name="box"/> of <paramref name="pools"/> gated pools
        /// opened from the pack catalog, sealed-built, with made-up ratings (a seeded normal spread) under a `rated:` line marked
        /// `fit fixture`. Deterministic for its arguments; never written under campaign/.
        /// </summary>
        private static string CapsuleFixtureVault(ICardDataProvider cards, PackCatalog catalog, string box, IReadOnlyList<(string set, int packs)> mix, int pools, int seed)
        {
            var sets = mix.Select(m => (set: catalog.Find(m.set) ?? throw new InvalidOperationException($"capsule fixture: set {m.set} is not in the pack catalog"), m.packs)).ToList();
            uint boxHash = 0x5EA1u;
            foreach (var ch in box) boxHash = Hash.Mix(boxHash, ch);
            var vault = new CapsuleVault { Box = box, Years = new string(box.Where(char.IsDigit).ToArray()) };
            vault.Mix.AddRange(mix.Select(m => (m.set, m.packs)));
            int attempts = pools * 4 + 20, rejected = 0, attempt = 0;
            for (; attempt < attempts && vault.Pools.Count < pools; attempt++)
            {
                var vp = new VaultPool { Index = vault.Pools.Count };
                var pile = new Collection();
                int k = 0;
                foreach (var (set, packs) in sets)
                    for (int n = 0; n < packs; n++, k++)
                    {
                        var rng = new System.Random((int)(Hash.Mix(Hash.Mix((uint)seed, boxHash), (uint)attempt, (uint)k) & 0x7FFFFFFF));
                        var pack = new VaultPack { Set = set.Info.Code };
                        foreach (var pull in PackCatalog.Open(set, rng))
                        {
                            pack.Pulls.Add(new VaultPull { Code = pull.Code, Rarity = pull.Rarity });
                            pile.Add(pull.Code, pull.Rarity);
                        }
                        vp.Packs.Add(pack);
                    }
                var deck = AutoDeck.BuildSealed(pile, cards, $"capsule:{box}:{vp.Index}").Deck;
                if (!AutoDeck.Gate(vp.Cards.ToList(), deck, cards).Ok) { rejected++; continue; }
                vp.Deck = deck;
                vault.Add(vp);
            }
            if (vault.Pools.Count < pools) throw new InvalidOperationException($"capsule fixture: only {vault.Pools.Count} of {pools} {box} piles passed the gate");
            vault.Made = $"2026-12-05 seed {seed} builder {AutoDeck.SealedVersion} pools {pools} rejected {rejected}";
            var r = new SeedRng(Hash.Mix((uint)seed, boxHash, 0xE10u));
            double Normal(double mean, double sd)
            {
                double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
                return mean + sd * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
            }
            foreach (var vp in vault.Pools)
            {
                vp.Rated = true;
                vp.Elo = Math.Round(Normal(1500, 100));
                vp.Se = 20 + r.Next(6);
                vp.HalfA = Math.Round(vp.Elo + Normal(0, 15));
                vp.HalfB = Math.Round(2 * vp.Elo - vp.HalfA);
                vp.FirstPct = Math.Round(Math.Max(0, Math.Min(100, 50 + (vp.Elo - 1500) / 8 + Normal(0, 4))));
                vp.SecondPct = Math.Round(Math.Max(0, Math.Min(100, 50 + (vp.Elo - 1500) / 8 + Normal(0, 4))));
                vp.Turns = Math.Round(Normal(13.8, 0.8), 1);
                vp.Games = 6 * (pools - 1);
            }
            vault.RatedStamp = $"2026-12-05 0 duels skilled seed {seed} fit fixture core - scripts -";
            return vault.Write();
        }
    }
}
#endif
