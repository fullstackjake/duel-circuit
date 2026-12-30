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
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-albumcheck`'s JAK-45 rows (docs/dev/ROAD-PAGE-SPEC-2026-11-30.md Part U): the Road page on its own test saves, through
    /// the test keyboard. No spine before the Road opens; the spine at "0 of 11" once `road-invite` is seen; 11 sealed pockets
    /// whose only words are "?????" and the rank, with no face asked for, and their panel; a real grant of rank 4
    /// (<see cref="CardUnlocks.GiveKeepsake"/>, a card picked from the card data) revealed once (a mid shot at 0.3 s), the
    /// keepsake panel line, Kit's tip once, "1 of 11"; a reload from the save file keeping the pocket with no reveal and no tip;
    /// a key ending a reveal; reduced motion with no frame between; all 11 with the stamp landing after the reveals; Gone; no
    /// DP or ledger line moved.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator AlbumRoadCheck(string folder, Action<string, bool> report, Keyboard keys)
        {
            // Every way out (the end, an early return, an exception) puts the clocks and reduced motion back.
            try { yield return AlbumRoadRows(folder, report, keys); }
            finally
            {
                AlbumScreen.DebugRoadAt = null;
                AlbumScreen.DebugLandAt = null;
                FxSettings.ReducedMotionOverride = null;
            }
        }

        private IEnumerator AlbumRoadRows(string folder, Action<string, bool> report, Keyboard keys)
        {
            static string Ascii(string s)
            {
                var sb = new System.Text.StringBuilder(s.Length);
                foreach (char ch in s) sb.Append(ch == '·' ? '-' : ch == '✓' ? 'v' : ch == '…' ? '.' : ch == '×' ? 'x' : ch < 128 ? ch : '?');
                return sb.ToString();
            }
            void Report(string what, bool ok) => report("JAK-45: " + Ascii(what), ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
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
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", report);
                yield return null;
            }
            IEnumerator ShotNow(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", report);
            }
            var album = _album;
            int exceptions = 0;
            Application.LogCallback onLog = (msg, st, type) => { if (type == LogType.Exception) exceptions++; };
            Application.logMessageReceived += onLog;
            AlbumScreen.DebugHoldSpreads = false;
            AlbumScreen.DebugHoldStamps = true;
            AlbumScreen.DebugSkipCoverMoment = true;
            AlbumScreen.DebugLandAt = null;
            AlbumScreen.DebugRoadAt = null;
            FxSettings.ReducedMotionOverride = false;
            string SaveText() => File.ReadAllText(_campaign.SavePath);
            string SavedLanded(string id)
            {
                var line = File.ReadAllLines(_campaign.SavePath).FirstOrDefault(l => l.StartsWith($"albumstamp {id} "));
                return line == null ? "" : line.Split(' ').Last();
            }
            int Glints() => Sounds.Log.Count(e => e.Name == "prize_glint");
            string Spine() => album.DebugSpreadSpines.FirstOrDefault(s => s.kind == "RoadSpine").words ?? "";
            (int rank, string kind, string words, bool face, bool slip) Pocket(int rank) => album.DebugRoadPockets.FirstOrDefault(x => x.rank == rank);
            HashSet<string> Words(string w) => new HashSet<string>(w.Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries));

            // ---- A fresh test save: the Road is shut ----------------------------------------------------------------------
            _campaign.Start(CampaignState.Starters[0]);
            var p = _campaign.Profile!;
            p.AlbumOpened = true;
            p.Seen.Add("album-gift");
            p.Seen.Add("album-tip:front");
            p.Seen.Add("album-tip:spreads");
            _campaign.Save();
            var c = p.Collection;
            int dp0 = p.Dp, spent0 = p.DpSpent.Values.Sum(), earned0 = p.DpEarned.Values.Sum();
            string Ledger() => string.Join("\n", SaveText().Split('\n').Where(l => l.StartsWith("spent ") || l.StartsWith("earned ")));
            string ledger0 = Ledger();
            var cat = _campaign.Spreads;
            var road = cat.Get(AlbumRoad.SpreadId);
            Report($"spreads.txt has the Road: \"{road?.Title}\", {road?.Slots.Count} slots, curator {road?.Curator}, counts {road?.Counts}", road != null && road.Slots.Count == 11 && road.Curator == "kit" && !road.Counts);
            if (road == null) { Application.logMessageReceived -= onLog; yield break; }
            _album.Open();
            yield return Frames(3);
            album.DebugSpreadShelf();
            yield return Frames(2);
            bool shutOpen = album.DebugOpenSpread(AlbumRoad.SpreadId);
            Report($"a fresh save: no Road spine ({album.DebugSpreadSpines.Count(s => s.kind == "RoadSpine")}), RoadOpen {album.DebugSpreadContext?.RoadOpen}, the page won't open ({shutOpen}), and no title shows (\"{album.DebugSummary}\")",
                album.DebugSpreadSpines.All(s => s.kind != "RoadSpine") && album.DebugSpreadContext?.RoadOpen == false && !shutOpen
                && !album.DebugSpreadSpines.Any(s => s.words.Contains("The Road")));
            Report($"a shut Road isn't a sealed spread: the summary reads \"{album.DebugSummary}\" (the 8 launch spreads' +4), one sealed spine ({album.DebugSpreadSpines.Count(s => s.kind == "SealedSpreadSpine")})",
                album.DebugSummary == "Spreads finished: 1 of 4 · +4 more later" && album.DebugSpreadSpines.Count(s => s.kind == "SealedSpreadSpine") == 1);
            var launch = cat.All.Where(s => s.Id != AlbumRoad.SpreadId && !s.Hidden).Select(s => AlbumSpreads.SeenKey(s.Id)).Where(k => !p.Seen.Contains(k)).ToList();
            foreach (var k in launch) p.Seen.Add(k);
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            var allOpen = album.DebugSpreadSpines;
            Report($"all 8 launch spreads open, the Road shut: 8 spines, no sealed spine, no Road spine, no \"more later\" (\"{album.DebugSummary}\")",
                allOpen.Count == 8 && allOpen.All(s => s.kind == "SpreadSpine") && !album.DebugSummary.Contains("more later") && album.DebugSummary.StartsWith("Spreads finished: "));
            foreach (var k in launch) p.Seen.Remove(k);
            album.DebugAfterBuy();
            yield return Frames(2);

            // ---- road-invite seen: the spine, "0 of 11" ----------------------------------------------------------------------
            p.Seen.Add(AlbumRoad.InviteScene);
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            var spine = Spine();
            var spines = album.DebugSpreadSpines;
            Report($"road-invite seen: the Road spine after the open spreads (\"{spine}\")",
                spine.Contains("RR") && spine.Contains("The Road") && spine.Contains("Kit · 11 pockets") && spine.Contains("0 of 11") && !spine.Contains("COMPLETE")
                && spines.FindIndex(s => s.kind == "RoadSpine") == spines.FindLastIndex(s => s.kind != "SealedSpreadSpine"));
            yield return Shot("road-spine");

            // ---- The page by the keyboard: 11 locked slips, "?????" and the rank only, no face --------------------------------
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return Frames(3);
            var pockets = album.DebugRoadPockets;
            var badWords = pockets.Where(x => !Words(x.words).SetEquals(new[] { "?????", AlbumRoad.LipWords(x.rank) })).Select(x => $"{x.rank}: {x.words}").ToList();
            Report($"End, Enter: the Road page ({album.DebugOpenSpreadId}); 11 Mystery pockets ranks {string.Join(",", pockets.Select(x => x.rank))}, words only \"?????\" and the rank ({badWords.Count} not: {string.Join("; ", badWords.Take(2))})",
                album.DebugOpenSpreadId == AlbumRoad.SpreadId && pockets.Count == 11 && pockets.Select(x => x.rank).SequenceEqual(Enumerable.Range(0, 11)) && pockets.All(x => x.kind == "Mystery") && badWords.Count == 0);
            Report($"the sealed pockets draw no face (faces on the pages {album.DebugSpreadFaces}, any pocket's face {pockets.Count(x => x.face)}), each under its slip ({pockets.Count(x => x.slip)}); the slips built only in Road pockets ({album.DebugRoadSlipsBuilt})",
                album.DebugSpreadFaces == 0 && pockets.All(x => !x.face && x.slip) && album.DebugRoadSlipsBuilt == 11);
            var data = album.DebugSpreadPockets.Skip(1).ToList();
            Report($"...and hold no card data (codes {string.Join(",", data.Select(x => x.code).Distinct())}; words \"{data.FirstOrDefault().words}\")",
                data.Count == 11 && data.All(x => x.code == 0) && data.Select((x, i) => x.words == AlbumRoad.SealedWords(i)).All(b => b));
            Report($"the dashed route on the page stock ({album.DebugRoadRoute} dashes)", album.DebugRoadRoute >= 10);
            album.DebugSpreadSelectSlot(4);
            yield return Frames(2);
            var sealedPanel = album.DebugPanelText;
            var sealedButtons = album.DebugPanelButtons;
            Report($"a sealed pocket's panel: \"{AlbumRoad.SealedWords(4)}\", no actions ({string.Join(",", sealedButtons)}), no card name",
                sealedPanel.Contains(AlbumRoad.SealedWords(4)) && sealedButtons.Count == 0 && !sealedPanel.Contains("WHERE TO GET IT") && !sealedPanel.Contains("THIS COPY"));
            yield return Shot("road-sealed");
            yield return Press(Key.Escape);
            yield return Frames(2);
            // Another spread drawn on the same pocket objects: nothing of the Road is left on them.
            AlbumScreen.DebugHoldSpreads = true; // (First Pages' own stamp isn't this row's business)
            album.DebugOpenSpread("first-pages");
            yield return new WaitForSecondsRealtime(0.6f);
            AlbumScreen.DebugHoldSpreads = false;
            Report($"then First Pages on the same pocket objects: no slip left ({album.DebugRoadSlipsShown}), no route dash ({album.DebugRoadRoute}), 8 faces ({album.DebugSpreadFaces})",
                album.DebugOpenSpreadId == "first-pages" && album.DebugRoadSlipsShown == 0 && album.DebugRoadRoute == 0 && album.DebugSpreadFaces == 8);
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- Grant rank 4 with the real call; the reveal plays once (held at 0.3 s for the mid shot) --------------------------
            uint Pick(int skip) => _cardPack!.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && !c.Owns(k.Code)).Select(k => k.Code).Skip(skip).First();
            uint code4 = Pick(0);
            var copy4 = _campaign.Unlocks.GiveKeepsake(p, code4, Rarity.UltraRare, 0, AlbumRoad.KeepsakeId(4));
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            Report($"GiveKeepsake(road:4) gives a copy ({copy4?.Id}, {copy4?.Keepsake}); the spine counts it before its reveal (\"{Spine()}\")", copy4 != null && copy4.Keepsake == "road:4" && Spine().Contains("1 of 11"));
            Sounds.ClearLog();
            AlbumScreen.DebugRoadAt = 0.3f;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return Frames(3);
            var mid = album.DebugRoadSlip(4);
            bool revealingMid = album.DebugRoadRevealing;
            string savedMid = SaveText();
            var others = album.DebugRoadPockets.Where(x => x.rank != 4).ToList();
            Report($"the reveal at 0.3 s: running ({revealingMid}), the keyhole turned {mid.turn:0} deg, the escutcheon gone ({mid.lockAlpha:0.00}), the slip lifting ({mid.lift:0.0} px, alpha {mid.alpha:0.00}); the other 10 still sealed ({others.Count(x => x.kind == "Mystery" && x.slip)})",
                revealingMid && mid.shown && Mathf.Abs(mid.turn - 90) < 1 && mid.lockAlpha < 0.01f && mid.lift > 2 && mid.lift < 5 && mid.alpha > 0.7f && mid.alpha < 0.85f && others.Count(x => x.kind == "Mystery" && x.slip) == 10);
            Report($"marked and saved when it starts (album-road:4 in the save: {savedMid.Contains("album-road:4")}; the tip key: {savedMid.Contains(AlbumRoad.FirstTip)})", savedMid.Contains("album-road:4") && savedMid.Contains(AlbumRoad.FirstTip));
            yield return ShotNow("road-reveal");
            AlbumScreen.DebugRoadAt = null;
            yield return new WaitForSecondsRealtime(1.0f);
            var p4 = Pocket(4);
            Report($"revealed: pocket 4 shows the copy ({p4.kind}, face {p4.face}, slip {p4.slip}), its lip \"{p4.words}\"; `prize_glint` x{Glints()}, the sweep ({album.DebugRoadLusters}), reveals {album.DebugRoadReveals}",
                !album.DebugRoadRevealing && p4.kind == "Card" && p4.face && !p4.slip && p4.words.Contains("Road Rank 4 · ×1") && Glints() == 1 && album.DebugRoadLusters == 1 && album.DebugRoadReveals == 1);
            Report($"Kit's tip (\"{album.DebugStatus}\")", album.DebugStatus == $"Kit: {AlbumRoad.FirstTipLine}");
            album.DebugSpreadSelectSlot(4);
            yield return Frames(2);
            var cardPanel = album.DebugPanelText;
            Report($"the panel is the owned card's, with the Road keepsake line", cardPanel.Contains("THIS COPY") && cardPanel.Contains("A Road keepsake. It can't be sold, staked, traded or graded.") && cardPanel.Contains(_cardPack!.Get(code4)?.Name ?? "?"));
            yield return Shot("road-revealed");
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report($"back on the shelf, the spine says \"1 of 11\" (\"{Spine()}\")", Spine().Contains("1 of 11"));
            Sounds.ClearLog();
            album.DebugOpenSpread(AlbumRoad.SpreadId);
            yield return new WaitForSecondsRealtime(0.7f);
            Report($"opened again: no reveal (reveals {album.DebugRoadReveals}, `prize_glint` x{Glints()}), pocket 4 filled ({Pocket(4).kind})", album.DebugRoadReveals == 1 && Glints() == 0 && Pocket(4).kind == "Card" && Pocket(4).face);
            album.Close();
            yield return Frames(2);

            // ---- Save, reload the campaign from the file: still filled, no reveal, no tip ------------------------------------------
            _campaign.Save();
            _campaign.DebugReload();
            AlbumScreen.DebugNewSession();
            p = _campaign.Profile!;
            c = p.Collection;
            var reloaded = AlbumRoad.CopyOf(p, 4);
            Sounds.ClearLog();
            _album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            string reloadSpine = Spine();
            int revealsBefore = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(0.7f);
            var r4 = Pocket(4);
            Report($"after a reload from the save file: the keepsake copy is the same ({reloaded?.Id} = {copy4?.Id}), the spine \"{reloadSpine}\", pocket 4 filled ({r4.kind}, face {r4.face}, slip {r4.slip}), no reveal ({revealsBefore} -> {album.DebugRoadReveals}, `prize_glint` x{Glints()}), no tip (\"{album.DebugStatus}\")",
                reloaded != null && copy4 != null && reloaded.Id == copy4.Id && reloadSpine.Contains("1 of 11") && r4.kind == "Card" && r4.face && !r4.slip
                && album.DebugRoadReveals == revealsBefore && !album.DebugRoadRevealing && Glints() == 0 && !album.DebugStatus.Contains(AlbumRoad.FirstTipLine) && !album.DebugQueue.Contains(AlbumRoad.FirstTipLine));
            yield return Shot("road-reloaded");
            yield return Press(Key.Escape);
            yield return Frames(2);

            // ---- A key during a reveal ends it ---------------------------------------------------------------------------------
            uint code5 = Pick(0);
            _campaign.Unlocks.GiveKeepsake(p, code5, Rarity.SuperRare, 0, AlbumRoad.KeepsakeId(5));
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            Sounds.ClearLog();
            AlbumScreen.DebugRoadAt = 0.1f;
            album.DebugOpenSpread(AlbumRoad.SpreadId);
            yield return Frames(3);
            bool running5 = album.DebugRoadRevealing && album.DebugRoadSlip(5).shown;
            bool saved5 = SaveText().Contains("album-road:5");
            int byInput = album.DebugRoadFinishedByInput;
            yield return Press(Key.Escape);
            AlbumScreen.DebugRoadAt = null;
            var p5 = Pocket(5);
            Report($"a key during a reveal ends it and does nothing else: running at 0.1 s ({running5}, already saved {saved5}), Esc: ended ({!album.DebugRoadRevealing}, by input {byInput} -> {album.DebugRoadFinishedByInput}), the page still open ({album.DebugOpenSpreadId}), pocket 5 shown ({p5.face}, slip {p5.slip}), `prize_glint` x{Glints()}; Kit's tip not again (\"{album.DebugStatus}\")",
                running5 && saved5 && !album.DebugRoadRevealing && album.DebugRoadFinishedByInput == byInput + 1 && album.DebugOpenSpreadId == AlbumRoad.SpreadId && p5.kind == "Card" && p5.face && !p5.slip && Glints() == 1 && !album.DebugStatus.Contains(AlbumRoad.FirstTipLine));
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- Reduced motion: no frame between sealed and revealed --------------------------------------------------------------
            uint code6 = Pick(0);
            _campaign.Unlocks.GiveKeepsake(p, code6, Rarity.SecretRare, 0, AlbumRoad.KeepsakeId(6));
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            FxSettings.ReducedMotionOverride = true;
            Sounds.ClearLog();
            int lusters = album.DebugRoadLusters, reveals6 = album.DebugRoadReveals;
            album.DebugOpenSpread(AlbumRoad.SpreadId);
            var p6now = Pocket(6); // the same frame as the open: no frame drawn yet
            bool rmRunning = album.DebugRoadRevealing;
            yield return Frames(2);
            var p6 = Pocket(6);
            Report($"reduced motion: revealed in the open's own frame (running {rmRunning}, pocket 6 {p6now.kind} slip {p6now.slip}; face {p6.face}), the calm luster ({lusters} -> {album.DebugRoadLusters}), `prize_glint` x{Glints()}, reveals {reveals6} -> {album.DebugRoadReveals}",
                !rmRunning && p6now.kind == "Card" && !p6now.slip && p6.face && !p6.slip && album.DebugRoadLusters == lusters + 1 && Glints() == 1 && album.DebugRoadReveals == reveals6 + 1);
            FxSettings.ReducedMotionOverride = false;
            album.DebugCloseSpread();
            yield return Frames(2);


            // ---- A reveal is never used up unseen: with "Missing only" a filled pocket isn't drawn, so it waits unmarked ------------
            uint Grant(int rank, Rarity rarity = Rarity.Rare)
            {
                uint code = Pick(0);
                _campaign.Unlocks.GiveKeepsake(p, code, rarity, 0, AlbumRoad.KeepsakeId(rank));
                _campaign.Save();
                return code;
            }
            album.DebugOpenSpread(AlbumRoad.SpreadId);
            yield return Frames(2);
            yield return Press(Key.X); // All -> Missing only
            int filterNow = album.DebugCheckFilterValue;
            Sounds.ClearLog();
            int revealsA2 = album.DebugRoadReveals;
            uint code1 = Grant(1);
            album.DebugAfterBuy();
            yield return new WaitForSecondsRealtime(0.4f);
            Report($"Missing only (filter {filterNow}), rank 1 earned and the page redrawn: not drawn, so nothing marked ({p.Seen.Contains(AlbumRoad.RevealKey(1))}, in the save {SaveText().Contains("album-road:1")}), no reveal ({revealsA2} -> {album.DebugRoadReveals}), no sound ({Glints()})",
                filterNow == 1 && !p.Seen.Contains(AlbumRoad.RevealKey(1)) && !SaveText().Contains("album-road:1") && album.DebugRoadReveals == revealsA2 && Glints() == 0 && !album.DebugRoadRevealing);
            AlbumScreen.DebugRoadAt = 0.1f;
            album.DebugCheckFilter(0); // back to All (as the All chip): it is drawn now, and its reveal plays
            yield return Frames(3);
            Report($"back to All: the reveal plays once ({revealsA2} -> {album.DebugRoadReveals}, ranks {string.Join(",", album.DebugRoadRevealed.Skip(album.DebugRoadRevealed.Count - 1))}, running {album.DebugRoadRevealing})",
                album.DebugRoadReveals == revealsA2 + 1 && album.DebugRoadRevealed.Last() == 1 && album.DebugRoadRevealing);
            // ...and a filter change mid-reveal (the chip, as a click) leaves nothing stuck.
            album.DebugCheckFilter(1);
            AlbumScreen.DebugRoadAt = null;
            yield return new WaitForSecondsRealtime(0.9f);
            bool endedHidden = !album.DebugRoadRevealing;
            album.DebugCheckFilter(0);
            yield return new WaitForSecondsRealtime(0.4f);
            var p1 = Pocket(1);
            Report($"a filter change mid-reveal: it ends while hidden ({endedHidden}); back on All pocket 1 is filled with no slip ({p1.kind}, face {p1.face}, slip {p1.slip}), no replay ({album.DebugRoadReveals})",
                endedHidden && p1.kind == "Card" && p1.face && !p1.slip && album.DebugRoadReveals == revealsA2 + 1 && !album.DebugRoadRevealing);

            // ---- Before its reveal a filled pocket reads as sealed: the grid tile and the panel ---------------------------------------
            album.DebugToggleGrid();
            yield return Frames(2);
            uint code2 = Grant(2);
            string name2 = _cardPack!.Get(code2)?.Name ?? "?";
            album.DebugAfterBuy();
            yield return Frames(3);
            int at2 = album.DebugSpreadPockets.FindIndex(x => x.slot == 2);
            var tile2 = album.DebugGridTiles.FirstOrDefault(t => t.index == at2);
            Report($"grid mode, rank 2 earned: no reveal, nothing marked ({p.Seen.Contains(AlbumRoad.RevealKey(2))}); its tile reads \"{tile2.name}\" with no face ({tile2.face})",
                album.DebugGrid && !album.DebugRoadRevealing && !p.Seen.Contains(AlbumRoad.RevealKey(2)) && tile2.name == AlbumRoad.SealedWords(2) && !tile2.face);
            album.DebugSpreadSelectSlot(2);
            yield return Frames(2);
            var pendingPanel = album.DebugPanelText;
            Report($"its panel is the sealed one (\"{AlbumRoad.SealedWords(2)}\"), no card name, no THIS COPY, no actions ({string.Join(",", album.DebugPanelButtons)})",
                pendingPanel.Contains(AlbumRoad.SealedWords(2)) && !pendingPanel.Contains(name2) && !pendingPanel.Contains("THIS COPY") && album.DebugPanelButtons.Count == 0);
            album.DebugSelectIndex(0);
            yield return Frames(2);
            Report($"the note card's list doesn't name it either", !album.DebugPanelText.Contains(name2) && album.DebugPanelText.Contains(AlbumRoad.SealedWords(2)));
            album.DebugSpreadSelectSlot(2);
            album.DebugToggleGrid(); // the pages: it reveals now
            yield return Frames(3);
            bool started2 = album.DebugRoadRevealing && p.Seen.Contains(AlbumRoad.RevealKey(2));
            album.DebugSpreadSelectSlot(2);
            yield return Frames(2);
            Report($"back on the pages its reveal starts ({started2}), and from then on its panel is the owned card's ({album.DebugPanelText.Contains("THIS COPY")})", started2 && album.DebugPanelText.Contains("THIS COPY") && album.DebugPanelText.Contains(name2));
            yield return new WaitForSecondsRealtime(0.8f);

            // ---- Close the Album mid-reveal, reopen: revealed, no replay ----------------------------------------------------------------
            IEnumerator ToRoadPage()
            {
                album.DebugSwitchTab(AlbumScreen.Tab.Sets);
                yield return Frames(2);
                album.DebugSpreadShelf();
                yield return Frames(2);
                album.DebugOpenSpread(AlbumRoad.SpreadId);
                yield return Frames(3);
            }
            Grant(7);
            AlbumScreen.DebugRoadAt = 0.1f;
            album.DebugAfterBuy();
            yield return Frames(3);
            bool running7 = album.DebugRoadRevealing && album.DebugRoadSlip(7).shown;
            int reveals7 = album.DebugRoadReveals;
            album.Close();
            AlbumScreen.DebugRoadAt = null;
            yield return Frames(2);
            Sounds.ClearLog();
            _album.Open();
            yield return Frames(3);
            yield return ToRoadPage();
            yield return new WaitForSecondsRealtime(0.6f);
            var p7 = Pocket(7);
            Report($"the Album closed mid-reveal ({running7}), reopened: pocket 7 revealed ({p7.kind}, face {p7.face}, slip {p7.slip}), no replay ({reveals7} -> {album.DebugRoadReveals}, `prize_glint` x{Glints()})",
                running7 && p7.kind == "Card" && p7.face && !p7.slip && album.DebugRoadReveals == reveals7 && Glints() == 0 && !album.DebugRoadRevealing);

            // ---- Reload from the save file mid-reveal (a quit): the same ----------------------------------------------------------------
            Grant(8);
            AlbumScreen.DebugRoadAt = 0.1f;
            album.DebugAfterBuy();
            yield return Frames(3);
            bool running8 = album.DebugRoadRevealing;
            _campaign.DebugReload();
            album.Close();
            AlbumScreen.DebugRoadAt = null;
            AlbumScreen.DebugNewSession();
            p = _campaign.Profile!;
            c = p.Collection;
            yield return Frames(2);
            Sounds.ClearLog();
            int reveals8 = album.DebugRoadReveals;
            _album.Open();
            yield return Frames(3);
            yield return ToRoadPage();
            yield return new WaitForSecondsRealtime(0.6f);
            var p8 = Pocket(8);
            Report($"reloaded from the save file mid-reveal ({running8}): pocket 8 revealed ({p8.kind}, face {p8.face}, slip {p8.slip}), no replay ({reveals8} -> {album.DebugRoadReveals}, `prize_glint` x{Glints()})",
                running8 && p8.kind == "Card" && p8.face && !p8.slip && album.DebugRoadReveals == reveals8 && Glints() == 0 && p.Seen.Contains(AlbumRoad.RevealKey(8)));

            // ---- Another tab mid-reveal (a click on the tab): it ends silently; the page is right when you come back ---------------------
            Grant(9);
            AlbumScreen.DebugRoadAt = 0.1f;
            album.DebugAfterBuy();
            yield return Frames(3);
            bool running9 = album.DebugRoadRevealing;
            Sounds.ClearLog();
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            bool ended9 = !album.DebugRoadRevealing;
            int glints9 = Glints();
            AlbumScreen.DebugRoadAt = null;
            yield return ToRoadPage();
            yield return new WaitForSecondsRealtime(0.4f);
            var p9 = Pocket(9);
            Report($"another tab mid-reveal ({running9}): it ends ({ended9}) with no sound ({glints9}); back on the page pocket 9 is filled, no slip ({p9.kind}, face {p9.face}, slip {p9.slip}), nothing running ({album.DebugRoadRevealing})",
                running9 && ended9 && glints9 == 0 && p9.kind == "Card" && p9.face && !p9.slip && !album.DebugRoadRevealing);

            // ---- The grid mid-reveal (the Grid chip): the same ---------------------------------------------------------------------------
            Grant(10);
            AlbumScreen.DebugRoadAt = 0.1f;
            album.DebugAfterBuy();
            yield return Frames(3);
            bool running10 = album.DebugRoadRevealing;
            Sounds.ClearLog();
            album.DebugToggleGrid();
            yield return Frames(2);
            bool ended10 = !album.DebugRoadRevealing;
            int glints10 = Glints();
            AlbumScreen.DebugRoadAt = null;
            album.DebugToggleGrid();
            yield return new WaitForSecondsRealtime(0.4f);
            var p10 = Pocket(10);
            Report($"the grid mid-reveal ({running10}): it ends ({ended10}) with no sound ({glints10}); back on the pages pocket 10 is filled, no slip ({p10.kind}, face {p10.face}, slip {p10.slip}); no exception so far ({exceptions})",
                running10 && ended10 && glints10 == 0 && p10.kind == "Card" && p10.face && !p10.slip && !album.DebugRoadRevealing && exceptions == 0);
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- All 11: the stamp lands after the reveals; it never counts for spread-1 or spreads-6 -------------------------------
            int finished0 = AlbumSpreads.FinishedCount(p, cat);
            var rest = new[] { 0, 3 };
            foreach (var rank in rest) _campaign.Unlocks.GiveKeepsake(p, Pick(0), Rarity.Common, 0, AlbumRoad.KeepsakeId(rank));
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            bool recorded = p.Stamps.TryGetValue("spread:the-road", out var rec);
            Report($"all 11 given: spread:the-road recorded ({recorded}, landed {rec?.Landed}); FinishedCount unchanged ({finished0} -> {AlbumSpreads.FinishedCount(p, cat)}); no spread-1 ({p.Stamps.ContainsKey("spread-1")}), spreads-6 ({p.Stamps.ContainsKey("spreads-6")}) or firstspread key",
                recorded && rec != null && !rec.Landed && AlbumSpreads.FinishedCount(p, cat) == finished0 && !p.Stamps.ContainsKey("spread-1") && !p.Stamps.ContainsKey("spreads-6") && !p.Seen.Any(k => k.StartsWith("album-firstspread:")));
            album.DebugSpreadShelf();
            yield return Frames(2);
            Sounds.ClearLog();
            int landings = album.DebugSpreadLandings;
            album.DebugOpenSpread(AlbumRoad.SpreadId);
            yield return Frames(2);
            bool landedDuring = false, landingDuring = false;
            float t0 = Time.unscaledTime;
            while (album.DebugRoadRevealing && Time.unscaledTime - t0 < 6)
            {
                if (album.DebugSpreadLanding) landingDuring = true;
                if (p.Stamps.TryGetValue("spread:the-road", out var r) && r.Landed) landedDuring = true;
                yield return null;
            }
            float ended = album.DebugRoadEnded;
            yield return new WaitForSecondsRealtime(0.8f);
            var glintTimes = Sounds.Log.Where(e => e.Name == "prize_glint").Select(e => e.Time).ToList();
            float stampAt = Sounds.Log.Where(e => e.Name == "stamp").Select(e => e.Time).DefaultIfEmpty(-1).First();
            var full = album.DebugRoadPockets;
            Report($"2 reveals staggered ({glintTimes.Count} `prize_glint`, {(glintTimes.Count > 1 ? glintTimes[1] - glintTimes[0] : 0):0.00} s apart); the stamp waited for them (landing during {landingDuring}, landed during {landedDuring}), then landed ({landings} -> {album.DebugSpreadLandings}, start {album.DebugSpreadLandStart - ended:0.000} s after the end, `stamp` {stampAt - ended:0.00} s after)",
                glintTimes.Count == 2 && Mathf.Abs(glintTimes[1] - glintTimes[0] - 0.3f) < 0.08f && !landingDuring && !landedDuring
                && album.DebugSpreadLandings == landings + 1 && album.DebugSpreadLandStart >= ended && stampAt >= ended);
            Report($"saved landed ({SavedLanded("spread:the-road")}); 11 filled pockets ({full.Count(x => x.kind == "Card" && x.face && !x.slip)}); the note card \"{album.DebugNoteStamp.count}\" with its stamp ({album.DebugNoteStamp.shown}); Kit's done line (\"{album.DebugStatus}\")",
                SavedLanded("spread:the-road") == "1" && full.Count(x => x.kind == "Card" && x.face && !x.slip) == 11 && album.DebugNoteStamp.shown && album.DebugStatus.StartsWith("Kit: " + road.Done));
            yield return Shot("road-full");
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report($"the spine: 11 of 11 and its stamp (\"{Spine()}\")", Spine().Contains("11 of 11") && Spine().Contains("COMPLETE"));

            // ---- Gone: a copy removed by hand (its key kept) is a ghost, not sealed, and can't be given again ----------------------
            var gone = AlbumRoad.CopyOf(p, 4)!;
            c.Remove(gone);
            var again = _campaign.Unlocks.GiveKeepsake(p, code4, Rarity.UltraRare, 0, AlbumRoad.KeepsakeId(4));
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugOpenSpread(AlbumRoad.SpreadId);
            yield return Frames(3);
            var g4 = Pocket(4);
            var gData = album.DebugSpreadPockets.FirstOrDefault(x => x.slot == 4);
            album.DebugSpreadSelectSlot(4);
            yield return Frames(2);
            var gonePanel = album.DebugPanelText;
            Report($"Gone: pocket 4 is a ghost (\"{g4.words}\", {g4.kind}, face {g4.face}, slip {g4.slip}, code {gData.code}); its panel \"{AlbumRoad.GoneWords(4, null)}\", no actions; it can't be given again ({again == null})",
                g4.kind == "Spread" && g4.words.Contains(AlbumRoad.GoneWords(4, null)) && !g4.face && !g4.slip && gData.code == 0 && gonePanel.Contains(AlbumRoad.GoneWords(4, null))
                && album.DebugPanelButtons.Count == 0 && again == null);
            album.DebugCloseSpread();
            yield return Frames(2);
            album.DebugShelf(false);
            yield return Frames(2);
            album.Close();
            yield return Frames(2);

            string ledgerNow = Ledger();
            Report($"no DP moved ({dp0} -> {p.Dp}; spent {p.DpSpent.Values.Sum() - spent0}, earned {p.DpEarned.Values.Sum() - earned0}), the save's ledger lines unchanged ({ledgerNow == ledger0}); no exceptions ({exceptions})",
                p.Dp == dp0 && p.DpSpent.Values.Sum() == spent0 && p.DpEarned.Values.Sum() == earned0 && ledgerNow == ledger0 && exceptions == 0);
            Application.logMessageReceived -= onLog;
            AlbumScreen.DebugRoadAt = null;
            FxSettings.ReducedMotionOverride = null;
        }

        /// <summary>
        /// `-roadsavecheck <folder>` (absolute; with -mods <a scratch COPY of a real mods folder>): JAK-45 on a real save. Part 1
        /// walks every existing Album page with the Road shut (nothing of the Road shows, the Spreads summary unchanged, DP, level,
        /// the ledger and every copy unchanged). Part 2 opens the Road, grants rank 4 with the real call, reveals it, saves, reloads
        /// from the file, and checks the pocket stays filled with no replay. It refuses the game's own mods folder.
        /// </summary>
        private IEnumerator RoadSaveCheck(string folder)
        {
            Application.logMessageReceived += RowsThrew("road save check", "RoadSaveRows"); // JAK-58, as -roadcheck's
            try { yield return RoadSaveRows(folder); }
            finally
            {
                AlbumScreen.DebugRoadAt = null;
                FxSettings.ReducedMotionOverride = null;
            }
        }

        private IEnumerator RoadSaveRows(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0;
            static string Ascii(string s)
            {
                var sb = new System.Text.StringBuilder(s.Length);
                foreach (char ch in s) sb.Append(ch == '·' ? '-' : ch == '✓' ? 'v' : ch == '…' ? '.' : ch == '×' ? 'x' : ch < 128 ? ch : '?');
                return sb.ToString();
            }
            void Raw(string what, bool ok) { if (!ok) bad++; Debug.Log($"road save check: {(ok ? "ok  " : "FAIL")} {Ascii(what)}"); }
            void Report(string what, bool ok) => Raw(what, ok);
            IEnumerator Quit()
            {
                Debug.Log($"road save check: done, {bad} failed");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
            }
            yield return new WaitForSecondsRealtime(1.5f);

            // ---- Guard: never the game's own mods folder, only a copy with a save in it -----------------------------------------------
            var args = Environment.GetCommandLineArgs();
            int mi = Array.IndexOf(args, "-mods");
            string mods = mi >= 0 && mi + 1 < args.Length ? Path.GetFullPath(args[mi + 1]) : "";
            string home = Environment.GetEnvironmentVariable("HOME") ?? "";
            string support = Path.GetFullPath(Path.Combine(home, "Library", "Application Support")) + Path.DirectorySeparatorChar;
            string gameDefault = Path.GetFullPath(Path.Combine(home, "Library", "Application Support", "YgoCampaign", "YgoCampaign", "mods"));
            bool real = mods.Length == 0 || (mods + Path.DirectorySeparatorChar).StartsWith(support, StringComparison.OrdinalIgnoreCase)
                || string.Equals(mods.TrimEnd(Path.DirectorySeparatorChar), gameDefault, StringComparison.OrdinalIgnoreCase)
                || string.Equals(mods.TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(Path.Combine(Application.persistentDataPath, "mods")), StringComparison.OrdinalIgnoreCase);
            string profileFile = mods.Length == 0 ? "" : Path.Combine(mods, "save", "profile.txt");
            if (real || !File.Exists(profileFile) || _campaign.Profile == null)
            {
                Report($"refused: -mods must be a scratch copy holding save/profile.txt, never the game's own mods folder or anything under Library/Application Support (\"{mods}\", save {File.Exists(profileFile)}, profile loaded {_campaign.Profile != null})", false);
                yield return Quit();
                yield break;
            }
            Debug.Log($"road save check: window {Screen.width}x{Screen.height}; mods {mods}");

            var album = _album;
            int exceptions = 0;
            Application.LogCallback onLog = (msg, st, type) => { if (type == LogType.Exception) exceptions++; };
            Application.logMessageReceived += onLog;
            var keys = InputSystem.AddDevice<Keyboard>("RoadSaveKeys");
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{name}.png"));
                yield return TextRule(name, (w, ok) => Report(w, ok));
                yield return null;
            }
            IEnumerator Story()
            {
                for (int i = 0; i < 80 && _storyScreen.IsOpen; i++) { _storyScreen.DebugAdvance(); yield return Frames(2); }
                if (_storyScreen.IsOpen) _storyScreen.DebugFinish();
                yield return Frames(3);
            }
            IEnumerator Settle()
            {
                // The Album's own moments (the closed cover, stamps landing, a reveal) as a player sees them, then on.
                yield return new WaitForSecondsRealtime(1.2f);
                album.DebugFinishMoments();
                yield return Frames(2);
            }
            List<string> Lines() => File.ReadAllLines(_campaign.SavePath).ToList();
            List<string> Copies(List<string> l) => l.Where(x => x.StartsWith("copy ")).ToList();
            List<string> Ledger(List<string> l) => l.Where(x => x.StartsWith("spent ") || x.StartsWith("earned ")).ToList();
            string Plain(string x) => System.Text.RegularExpressions.Regex.Replace(x ?? "", "<.*?>", "");
            // JAK-58: what B would meet: the screens up, and what a raycast at the Album button's centre hits first (the campaign
            // screen's B goes through ArrowNav.InFront there).
            string UnderAlbumButton()
            {
                var button = GameObject.Find("AlbumButton");
                string top = "no button";
                var events = UnityEngine.EventSystems.EventSystem.current;
                if (button != null && events != null)
                {
                    var rt = (RectTransform)button.transform;
                    var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                    events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)) }, hits);
                    top = "nothing";
                    if (hits.Count > 0)
                    {
                        var names = new List<string>();
                        for (var t = hits[0].gameObject.transform; t != null && names.Count < 5; t = t.parent) names.Add(t.name);
                        top = string.Join(" < ", names);
                    }
                }
                return $"campaign screen open {_campaignScreen.IsOpen}, story open {_storyScreen.IsOpen} (\"{Plain(_storyScreen.DebugText)}\"), Album button shown {button != null && button.activeInHierarchy}, a raycast at it hits {top}";
            }
            AlbumScreen.DebugHoldSpreads = false;
            AlbumScreen.DebugHoldStamps = false;
            AlbumScreen.DebugSkipCoverMoment = false;
            AlbumScreen.DebugRoadAt = null;

            var p = _campaign.Profile!;
            var c = p.Collection;
            var start = Lines();
            int dp0 = p.Dp, level0 = p.Level, total0 = c.Total, distinct0 = c.Distinct;
            var copies0 = Copies(start);
            var ledger0 = Ledger(start);
            var cat = _campaign.Spreads;
            Report($"the save copy loads: {distinct0} cards, {total0} copies ({copies0.Count} copy lines), {dp0} DP, level {level0}, {ledger0.Count} ledger lines, {start.Count} lines; the Road shut ({AlbumRoad.IsOpen(p)}); lines naming \"road\": {start.Count(l => l.ToLowerInvariant().Contains("road"))}",
                copies0.Count == total0 && !AlbumRoad.IsOpen(p));

            // ---- Part 1: every existing page, the Road shut -------------------------------------------------------------------------
            _campaignScreen.Open();
            yield return Frames(3);
            yield return Story();
            _campaignScreen.Open();
            yield return Frames(2);
            // JAK-58: an old save's first Opens play what it has waiting, one after another: the calendar's first day, then the
            // Scorebook's back-fill (Gus's old tally, "careerbackfill") and its unlock cards (FlushCareerCards) over the campaign
            // screen. B was pressed while the second scene, then the cards, were up, where B rightly does nothing (the Album button
            // isn't in front; a player clicks through them first). Clear everything waiting, as a player would, before B.
            for (int i = 0; i < 20; i++)
            {
                if (_storyScreen.IsOpen) { yield return Story(); continue; }
                if (_scenes.UnlockShowing) { _scenes.DebugSkipAll(); yield return Frames(3); continue; }
                if (!_campaignScreen.IsOpen) { _campaignScreen.Open(); yield return Frames(3); continue; }
                yield return Frames(3);
                if (!_storyScreen.IsOpen && !_scenes.UnlockShowing && _campaignScreen.IsOpen) break;
            }
            string under = UnderAlbumButton();
            Debug.Log($"road save check: before B: {under}");
            yield return Shot("road-save-before-b");
            yield return Press(Key.B);
            yield return Frames(3);
            yield return Story();
            yield return Settle();
            Report($"B opens the Album ({album.IsOpen}) on {album.DebugTab} (before the press: {under})", album.IsOpen);
            if (!album.IsOpen) { Application.logMessageReceived -= onLog; InputSystem.RemoveDevice(keys); yield return Quit(); yield break; }
            var seenWords = new System.Text.StringBuilder();
            void Seen() => seenWords.Append("\n" + album.DebugHeader + "\n" + album.DebugSummary + "\n" + album.DebugStatus + "\n" + album.DebugPanelText
                + "\n" + string.Join("\n", album.DebugSpreadSpines.Select(x => x.kind + " " + x.words)));
            if (album.DebugTab != AlbumScreen.Tab.Front) album.DebugSwitchTab(AlbumScreen.Tab.Front);
            yield return Settle();
            Seen();
            yield return Shot("road-save-before-front");
            yield return Press(Key.Tab); // Cards
            yield return Settle();
            Seen();
            var head = album.DebugHeader;
            Report($"Cards: the header \"{head}\" counts the profile's {distinct0:N0} cards and {total0:N0} copies", album.DebugTab == AlbumScreen.Tab.Cards && head.StartsWith($"{distinct0:N0} cards · {total0:N0} copies"));
            if (album.DebugGrid) album.DebugToggleGrid();
            yield return Frames(2);
            yield return Shot("road-save-before-cards");
            yield return Press(Key.E);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Press(Key.Q);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Press(Key.G);
            yield return Frames(3);
            Report($"Cards: a turn each way, then the grid ({album.DebugGrid})", album.DebugGrid);
            yield return Shot("road-save-before-cards-grid");
            yield return Press(Key.G);
            yield return Frames(2);
            yield return Press(Key.Tab); // Sets
            yield return Settle();
            if (album.DebugOpenSet != null) album.DebugCloseSet();
            if (album.DebugOpenSpreadId != null) album.DebugCloseSpread();
            album.DebugShelf(false);
            yield return Frames(2);
            Seen();
            yield return Shot("road-save-before-sets");
            yield return Press(Key.Home);
            yield return Press(Key.Enter);
            yield return Settle();
            Seen();
            Report($"the Sets shelf, Enter: a set's pages ({album.DebugOpenSet?.Set.Info.Code ?? "none (sealed or shut)"})", true);
            yield return Shot("road-save-before-set");
            yield return Press(Key.Escape);
            yield return Frames(2);
            if (album.DebugOpenSet != null) album.DebugCloseSet();
            yield return Press(Key.T); // Themes
            yield return Frames(2);
            Seen();
            yield return Shot("road-save-before-themes");
            yield return Press(Key.Home);
            yield return Press(Key.Enter);
            yield return Settle();
            Seen();
            yield return Shot("road-save-before-theme");
            yield return Press(Key.Escape);
            yield return Frames(2);
            if (album.DebugOpenSet != null) album.DebugCloseSet();
            yield return Press(Key.T); // Spreads
            yield return Settle();
            Seen();
            var spines = album.DebugSpreadSpines;
            var ctx = album.DebugSpreadContext;
            int shutLaunch = ctx == null ? -1 : cat.All.Count(s => s.Id != AlbumRoad.SpreadId && !s.Hidden && !AlbumSpreads.IsOpen(p, s, ctx)); // (a hidden spread is no "more later")
            string summary = album.DebugSummary;
            Report($"the Spreads shelf: {spines.Count(s => s.kind == "SpreadSpine")} open spines, no Road spine ({spines.Count(s => s.kind == "RoadSpine")}), no \"RR\"; the summary \"{summary}\" counts only the {shutLaunch} shut launch spreads",
                album.DebugShelfKind == 2 && spines.All(s => s.kind != "RoadSpine") && !spines.Any(s => s.words.Split(" | ").Contains("RR"))
                && (shutLaunch == 0 ? !summary.Contains("more later") : summary.EndsWith($"+{shutLaunch} more later")));
            yield return Shot("road-save-before-spreads");
            int openN = spines.Count(s => s.kind == "SpreadSpine");
            for (int i = 0; i < openN; i++)
            {
                yield return Press(Key.Home);
                for (int d = 0; d < i; d++) yield return Press(i < 11 ? Key.DownArrow : Key.RightArrow);
                yield return Press(Key.Enter);
                yield return Settle();
                Seen();
                string id = album.DebugOpenSpreadId ?? "none";
                Report($"spread {i + 1} of {openN} by the keyboard: {id}", id != "none" && id != AlbumRoad.SpreadId);
                yield return Shot($"road-save-before-spread-{id}");
                yield return Press(Key.Escape);
                yield return Frames(2);
            }
            yield return Press(Key.Tab); // Appraisal
            yield return Settle();
            Seen();
            Report($"Appraisal ({album.DebugTab})", album.DebugTab == AlbumScreen.Tab.Appraisal);
            yield return Shot("road-save-before-appraisal");
            var words = seenWords.ToString();
            Report($"nothing of the Road on any page (\"The Road\" {words.Contains("The Road")}, \"Road Rank\" {words.Contains("Road Rank")}, RoadSpine {words.Contains("RoadSpine")}); no exception ({exceptions})",
                !words.Contains("The Road") && !words.Contains("Road Rank") && !words.Contains("RoadSpine") && exceptions == 0);
            album.Close();
            yield return Frames(3);
            var after = Lines();
            var added = after.Except(start).ToList();
            var removed = start.Except(after).ToList();
            Report($"after the walk: DP {dp0} -> {p.Dp}, level {level0} -> {p.Level}, ledger lines unchanged ({Ledger(after).SequenceEqual(ledger0)}), every copy line unchanged ({Copies(after).SequenceEqual(copies0)}), no line names \"road\" ({after.Count(l => l.ToLowerInvariant().Contains("road"))})",
                p.Dp == dp0 && p.Level == level0 && Ledger(after).SequenceEqual(ledger0) && Copies(after).SequenceEqual(copies0) && !after.Any(l => l.ToLowerInvariant().Contains("road")));
            Debug.Log($"road save check: note the walk added {added.Count} lines: {string.Join(" | ", added)}");
            Debug.Log($"road save check: note the walk removed or changed {removed.Count} lines: {string.Join(" | ", removed)}");

            // ---- Part 2: the Road on this save ------------------------------------------------------------------------------------
            var before2 = Lines();
            var copies2 = Copies(before2);
            p.Seen.Add(AlbumRoad.InviteScene);
            _campaign.Save();
            _album.Open();
            yield return Frames(3);
            yield return Settle();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            spines = album.DebugSpreadSpines;
            var roadSpine = spines.FirstOrDefault(s => s.kind == "RoadSpine").words ?? "";
            Report($"road-invite seen: the Road spine \"{roadSpine}\" after the save's own {spines.Count(s => s.kind == "SpreadSpine")} open spines",
                roadSpine.Contains("0 of 11") && spines.FindIndex(s => s.kind == "RoadSpine") == spines.FindLastIndex(s => s.kind != "SealedSpreadSpine")
                && spines.Count(s => s.kind == "SpreadSpine") == openN);
            yield return Shot("road-save-spine");
            uint code = _cardPack!.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && !c.Owns(k.Code)).Select(k => k.Code).First();
            var given = _campaign.Unlocks.GiveKeepsake(p, code, Rarity.UltraRare, 0, AlbumRoad.KeepsakeId(4));
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            Sounds.ClearLog();
            int reveals = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.2f);
            var p4 = album.DebugRoadPockets.FirstOrDefault(x => x.rank == 4);
            album.DebugSpreadSelectSlot(4);
            yield return Frames(2);
            var panel = album.DebugPanelText;
            Report($"rank 4 granted ({given?.Keepsake}, {_cardPack.Get(code)?.Name}); End, Enter: the page ({album.DebugOpenSpreadId}), one reveal ({reveals} -> {album.DebugRoadReveals}, `prize_glint` x{Sounds.Log.Count(e => e.Name == "prize_glint")}), pocket 4 filled ({p4.kind}, face {p4.face}, slip {p4.slip}), the owned-card panel with the Road keepsake line",
                given != null && album.DebugOpenSpreadId == AlbumRoad.SpreadId && album.DebugRoadReveals == reveals + 1 && p4.kind == "Card" && p4.face && !p4.slip
                && panel.Contains("THIS COPY") && panel.Contains("A Road keepsake. It can't be sold, staked, traded or graded."));
            yield return Shot("road-save-revealed");
            album.Close();
            yield return Frames(2);
            _campaign.Save();
            _campaign.DebugReload();
            AlbumScreen.DebugNewSession();
            p = _campaign.Profile!;
            c = p.Collection;
            Sounds.ClearLog();
            _album.Open();
            yield return Frames(3);
            yield return Settle();
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            reveals = album.DebugRoadReveals;
            yield return Press(Key.End);
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(0.8f);
            var r4 = album.DebugRoadPockets.FirstOrDefault(x => x.rank == 4);
            Report($"saved, reloaded from the file: pocket 4 still filled ({r4.kind}, face {r4.face}, slip {r4.slip}), no reveal ({reveals} -> {album.DebugRoadReveals}, `prize_glint` x{Sounds.Log.Count(e => e.Name == "prize_glint")}), no tip (\"{album.DebugStatus}\")",
                r4.kind == "Card" && r4.face && !r4.slip && album.DebugRoadReveals == reveals && Sounds.Log.Count(e => e.Name == "prize_glint") == 0 && !album.DebugStatus.Contains(AlbumRoad.FirstTipLine));
            yield return Shot("road-save-reloaded");
            album.DebugShelf(false);
            yield return Frames(2);
            album.Close();
            yield return Frames(2);
            var end = Lines();
            var newCopies = Copies(end).Except(copies0).ToList();
            Report($"at the end: every starting copy line still there unchanged ({copies0.All(end.Contains)}), exactly one new copy ({newCopies.Count}: {string.Join(" | ", newCopies)}), DP {dp0} -> {p.Dp}, ledger unchanged ({Ledger(end).SequenceEqual(ledger0)}); no exception ({exceptions})",
                copies0.All(end.Contains) && newCopies.Count == 1 && newCopies[0].Contains("road:4") && p.Dp == dp0 && Ledger(end).SequenceEqual(ledger0) && exceptions == 0);
            Debug.Log($"road save check: note part 2 added {end.Except(before2).Count()} lines: {string.Join(" | ", end.Except(before2))}");
            Application.logMessageReceived -= onLog;
            InputSystem.RemoveDevice(keys);
            yield return Quit();
        }
    }
}
#endif
