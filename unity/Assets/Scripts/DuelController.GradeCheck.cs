#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-gradecheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;): the Grading Desk's hunt for a Gem Mint 10
    /// (JAK-160, docs/dev/RARITY-HUNT-SPEC-2026-12-24.md section 4) on a fresh campaign. An ordered Starlight on the Grade tab
    /// (the 1,000 / 2,000 fee, "back after 3 duels", Odile's notebook); a standard submit (3 pips, "Come back in 3 duels."),
    /// the notebook's sure try for a 9 at collect; the slab 9's gem odds, the 1-duel regrade and a gem try that missed (or
    /// landed); the sure gem try (express); the notebook through a save and reload; a keepsake with no odds and no notebook;
    /// (fix round) a 10's greyed Submit, and two slab 9s of one printing on the sure try (the second refused while the first is away);
    /// a 10 the notebook hadn't called, with Gem Finish unfound (Odile's hint) and found (her old line; JAK-60).
    /// Each row checks words or counts the desk didn't have before JAK-160 (see each Report). Screenshots grade-*.png.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator GradeCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"grade check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"grade-{name}.png"));
                yield return TextRule($"grade-{name}", Report, 0, folder);
                yield return null;
            }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            var desk = _gradingDesk;
            // A reveal: waits for Odile's word at the label (up to 10 s), then for the slab to rest.
            IEnumerator AwaitReveal(string before)
            {
                for (float t = 0; t < 10 && (!desk.DebugRevealing || desk.DebugStatusText == before || desk.DebugStatusText.StartsWith("Odile: Express.")); t += 0.1f)
                    yield return new WaitForSecondsRealtime(0.1f);
                yield return new WaitForSecondsRealtime(1.2f);
            }
            // Her word for a 10 the notebook hadn't called: Gem Finish's hint while that secret is unfound (JAK-60), then the old line.
            string UncalledTen() => Secrets.Found(_campaign.Profile!, "gem-finish") ? "Gem Mint. I don't say that often." : "A ten that only sits in the binder never sees a table.";
            IEnumerator EndReveal()
            {
                if (desk.DebugRevealing) desk.DebugFinishReveal();
                for (int i = 0; i < 100 && desk.DebugRevealing; i++) yield return null;
                yield return Frames(2);
            }

            yield return new WaitForSecondsRealtime(1.5f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mods") < 0)
            {
                Report("needs -mods <empty folder> (it saves a campaign there)", false);
                Application.Quit();
                yield break;
            }
            Debug.Log($"grade check: window {Screen.width}x{Screen.height}; gem tiers listed {GemTiers.Current.Count}");

            // ==== A fresh campaign with DP, and an ordered Starlight ==========================================================
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            _campaignScreen.Close();
            profile.Earn(Ledger.Debug, 20_000);
            var printings = _campaign.Printings!;
            uint code = 89631139; // Blue-Eyes White Dragon: its Starlight is tier B (960,000 DP a pull)
            var rarity = Rarity.StarlightRare;
            if (UsedMarket.OrderBlocked(profile, code, rarity, _campaign.ShopYear, printings, _cardPack!) != null
                || GemTiers.Current.Of(code, rarity) != GemTier.B)
            {
                var other = GemTiers.Current.Listed.Where(p => p.Value == GemTier.B && p.Key.rarity == Rarity.StarlightRare)
                    .Select(p => p.Key.code).FirstOrDefault(k => UsedMarket.OrderBlocked(profile, k, rarity, _campaign.ShopYear, printings, _cardPack!) == null);
                Debug.Log($"grade check: Blue-Eyes White Dragon's Starlight can't be ordered here ({UsedMarket.OrderBlocked(profile, code, rarity, _campaign.ShopYear, printings, _cardPack!)}); using {other} ({_cardPack!.Get(other)?.Name})");
                code = other;
            }
            int dp0 = profile.Dp;
            var copy = code == 0 ? null : UsedMarket.Order(profile, code, rarity, _campaign.ShopYear, printings, _cardPack!);
            var name = _cardPack!.Get(code)?.Name ?? "?";
            Report($"the setup: an ordered Starlight {name} ({code}, tier {GemTiers.Current.Of(code, rarity)}), Raw, {dp0} -> {profile.Dp} DP",
                copy != null && !copy.IsSlab && copy.Floor == 0 && GemTiers.Current.Of(code, rarity) == GemTier.B);
            if (copy == null) { Debug.Log($"grade check: done, {bad} failed"); Application.Quit(); yield break; }
            _campaign.Save();
            string Nine(int next) => $"To a 9: try {next} of 20 next · 1 in 10 a try for a Near Mint 8 · try 20 is sure";
            string Gem(int next) => $"To a 10: tier B · try {next} of 65 next · 1 in 40 a try once it has slabbed a 9 · try 65 is sure";
            const string Title = "ODILE'S NOTEBOOK · Starlight Rare";

            // ==== 1. The ordered Starlight on the Grade tab ===================================================================
            // (Before JAK-160: a 2,500 / 5,000 fee, the old fee caption, and no notebook.)
            desk.DebugShow(0);
            yield return Frames(2);
            desk.DebugExpress(false);
            desk.DebugSelect(copy);
            yield return Frames(2);
            var speed = desk.DebugSpeedCards;
            var notebook = desk.DebugNotebookText;
            var odds = desk.DebugOdds;
            Report($"1. the speed cards read \"{speed.standard}\" and \"{speed.express}\"",
                speed.standard == "Standard · 1,000 DP / back after 3 duels" && speed.express == "Express · 2,000 DP / back now");
            Report($"1. the fee caption \"{desk.DebugFeeCaption}\"", desk.DebugFeeCaption == "Fee by value: under 300 → 100 · under 900 → 300 · 900 and up → 1,000");
            Report($"1. Odile's notebook reads \"{notebook.Replace("\n", " / ")}\", one bar (the nine line's) at {desk.DebugNotebookFill:0.00}",
                notebook == $"{Title}\n{Nine(1)}\n{Gem(1)}" && desk.DebugNotebookBars == 1 && desk.DebugNotebookFill == 0);
            Report($"1. a Raw copy's odds as before, no caption ({string.Join(" · ", odds.labels)}; \"{odds.caption}\")",
                odds.labels.SequenceEqual(new[] { "one lower 15%", "its true grade 75%", "one higher 10%" }) && odds.caption == "");
            yield return Shot("1-ordered");

            // ==== 2. Submit standard; the sure try for a 9 =====================================================================
            // (Before: always "3 duels" and 3 pips (the same here), and no notebook: a try 20 that comes back 9 with "My notebook said it was time.")
            desk.DebugSubmit(copy);
            yield return Frames(2);
            desk.DebugSubmit(copy); // (the Confirm)
            yield return Frames(2);
            var row = desk.DebugDeskRow(copy);
            Report($"2. standard: at the desk ({copy.AtDesk}, ready at {copy.ReadyAt}, duels {profile.DuelsPlayed}), {row.pips} pips ({row.done} gold), \"{row.words}\"; Odile: \"{desk.DebugStatusText}\"",
                copy.AtDesk && copy.ReadyAt == profile.DuelsPlayed + 3 && row.pips == 3 && row.done == 0 && row.words.Contains("Standard · back in 3 duels")
                && desk.DebugStatusText.EndsWith($"Your {name} goes in the case room. Come back in 3 duels."));
            yield return Shot("2a-at-desk");
            profile.Notebook.Set(code, rarity, new GradeNotebook.Page { Nines = 19 });
            for (int i = 0; i < 3; i++) profile.NoteResult("gradecheck", 0);
            desk.DebugShow(0);
            yield return Frames(2);
            row = desk.DebugDeskRow(copy);
            Report($"2. three duels later it's ready: \"{row.words}\", {row.done} of {row.pips} pips gold", GradingDesk.IsReady(profile, copy) && row.words.Contains("Ready") && row.pips == 3 && row.done == 3);
            yield return Shot("2b-ready");
            var before = desk.DebugStatusText;
            desk.DebugCollect(copy);
            yield return AwaitReveal(before);
            var said = desk.DebugStatusText;
            Report($"2. collected on the notebook's try 20: a {copy.Slab}, Odile: \"{said}\"; the notebook's nines {profile.Notebook.Of(code, rarity).Nines}",
                copy.Slab == 9 && said.Contains("Mint. My notebook said it was time.") && profile.Notebook.Of(code, rarity).Nines == 0);
            yield return Shot("2c-reveal-nine");
            yield return EndReveal();

            // ==== 3. The slab 9: the gem roll, the 1-duel regrade, a gem try ==================================================
            // (Before: "stays 9: 90%" · "10: 10%", "back after 3 duels", 3 pips and "Come back in 3 duels.")
            desk.DebugExpress(false);
            desk.DebugSelect(copy);
            yield return Frames(2);
            odds = desk.DebugOdds;
            var widths = desk.DebugOddsWidths;
            notebook = desk.DebugNotebookText;
            speed = desk.DebugSpeedCards;
            Report($"3. the slab 9's odds: {string.Join(" · ", odds.labels)} (widths {string.Join(", ", widths.Select(w => w.ToString("0")))} px of 600); \"{odds.caption}\"",
                odds.labels.SequenceEqual(new[] { "stays 9", "10: 1 in 40" }) && widths.Count == 2 && widths[1] >= 600 * 0.08f - 0.5f
                && odds.caption == "Gem roll, tier B: 1 in 40 a try on top of the card's own chance. Never lower than 9.");
            Report($"3. the notebook: \"{notebook.Replace("\n", " / ")}\" (no line for a 9; the gem bar at {desk.DebugNotebookFill:0.00})",
                notebook == $"{Title}\n{Gem(1)}" && desk.DebugNotebookBars == 1 && desk.DebugNotebookFill == 0);
            Report($"3. a regrade's standard card: \"{speed.standard}\"", speed.standard == "Standard · 1,000 DP / back after 1 duel");
            yield return Shot("3a-slab9");
            desk.DebugSubmit(copy);
            yield return Frames(2);
            desk.DebugSubmit(copy);
            yield return Frames(2);
            row = desk.DebugDeskRow(copy);
            Report($"3. crack and resubmit, standard: floor {copy.Floor}, ready at {copy.ReadyAt} (duels {profile.DuelsPlayed}), {row.pips} pip ({row.done} gold), \"{row.words}\"; Odile: \"{desk.DebugStatusText}\"",
                copy.AtDesk && !copy.IsSlab && copy.Floor == 9 && copy.ReadyAt == profile.DuelsPlayed + 1 && row.pips == 1 && row.done == 0 && row.words.Contains("Standard · back in 1 duel")
                && !row.words.Contains("1 duels") && desk.DebugStatusText.EndsWith($"Your {name} goes in the case room. Come back in 1 duel."));
            yield return Shot("3b-regrade-desk");
            profile.NoteResult("gradecheck", 0);
            desk.DebugShow(0);
            yield return Frames(2);
            before = desk.DebugStatusText;
            desk.DebugCollect(copy);
            yield return AwaitReveal(before);
            said = desk.DebugStatusText;
            int gems = profile.Notebook.Of(code, rarity).Gems;
            Report($"3. after 1 duel it comes back a {copy.Slab}; Odile: \"{said}\"; the notebook's gem count {gems}",
                copy.Slab == 9 ? said.Contains("Still a 9. Try 1 of 65 in my notebook.") && gems == 1 : copy.Slab == 10 && gems == 0 && Plain(said) == "Odile: " + UncalledTen());
            yield return Shot("3c-reveal-gem-try");
            yield return EndReveal();

            // ==== 4. The sure gem try ==========================================================================================
            // (Before: no "10: sure" and no notebook, and a slab 9 sent express didn't have to come back 10.)
            var nine = copy;
            if (nine.Slab != 9)
            {
                nine = new CardCopy { Code = code, Rarity = rarity, Grade = 8, Slab = 9, Floor = 9, Seed = 4242, Id = profile.Collection.NextId++, Source = CopySource.Shop, Paid = copy.Paid };
                profile.Collection.Insert(nine);
                Debug.Log($"grade check: the regrade landed a 10, so a second slab 9 (#{nine.Id}) for row 4");
            }
            profile.Notebook.Set(code, rarity, new GradeNotebook.Page { Gems = 64 });
            desk.DebugShow(0);
            yield return Frames(2);
            desk.DebugSelect(nine);
            yield return Frames(2);
            odds = desk.DebugOdds;
            widths = desk.DebugOddsWidths;
            notebook = desk.DebugNotebookText;
            Report($"4. with 64 gem tries in the notebook the slab 9 shows {string.Join(" · ", odds.labels)} ({string.Join(", ", widths.Select(w => w.ToString("0")))} px); \"{odds.caption}\"",
                odds.labels.SequenceEqual(new[] { "10: sure" }) && widths.Count == 1 && widths[0] >= 599 && odds.caption == "Odile's notebook: try 65 is the sure one.");
            Report($"4. the notebook: \"{notebook.Replace("\n", " / ")}\" (the bar at {desk.DebugNotebookFill:0.000})",
                notebook == $"{Title}\n{Gem(65)}" && Mathf.Abs(desk.DebugNotebookFill - 64f / 65f) < 0.001f);
            yield return Shot("4a-sure");
            desk.DebugExpress(true);
            int dpExpress = profile.Dp;
            before = desk.DebugStatusText;
            desk.DebugSubmit(nine);
            yield return Frames(2);
            desk.DebugSubmit(nine);
            yield return AwaitReveal(before);
            said = desk.DebugStatusText;
            Report($"4. express ({dpExpress} -> {profile.Dp} DP): a {nine.Slab}; Odile: \"{said}\"; the gem count {profile.Notebook.Of(code, rarity).Gems}",
                nine.Slab == 10 && dpExpress - profile.Dp == 2000 && said.Contains("Gem Mint. My notebook said this one was due.") && profile.Notebook.Of(code, rarity).Gems == 0);
            yield return Shot("4b-reveal-sure");
            yield return EndReveal();
            desk.DebugExpress(false);
            desk.DebugSelect(nine);
            yield return Frames(2);
            odds = desk.DebugOdds;
            notebook = desk.DebugNotebookText;
            Report($"4. the 10: {string.Join(" · ", odds.labels)}; \"{notebook.Replace("\n", " / ")}\" ({desk.DebugNotebookBars} bars, fill {desk.DebugNotebookFill:0.00})",
                odds.labels.SequenceEqual(new[] { "stays 10" }) && odds.caption == "" && notebook == $"{Title}\nGem Mint. Nothing left to chase on this copy." && desk.DebugNotebookBars == 0
                && desk.DebugNotebookFill == -1);
            // (Fix round: before, a 10 offered "Crack and resubmit · 1,000 DP" for a regrade that always comes back 10.)
            Report($"4. the 10's Submit is greyed with \"{desk.DebugBlockedLine}\"", desk.DebugBlockedLine == "▲ " + GradingDeskScreen.GemMintLine);
            yield return Shot("4c-ten");

            // ==== 5. The notebook through a save and a reload =================================================================
            // (Before: no notebook line in the save, so the counts would come back 0.)
            var raw = UsedMarket.Order(profile, code, rarity, _campaign.ShopYear, printings, _cardPack!);
            profile.Notebook.Set(code, rarity, new GradeNotebook.Page { Nines = 7, Gems = 12 });
            desk.Close(); // (saves)
            yield return Frames(2);
            _campaign.Save();
            var saved = File.ReadAllLines(_campaign.SavePath).Where(l => l.StartsWith("notebook ")).ToList();
            _campaign.DebugReload();
            profile = _campaign.Profile!;
            var page = profile.Notebook.Of(code, rarity);
            var rawAgain = raw == null ? null : profile.Collection.All.FirstOrDefault(k => k.Id == raw.Id);
            desk.DebugShow(0);
            yield return Frames(2);
            if (rawAgain != null) desk.DebugSelect(rawAgain);
            yield return Frames(2);
            notebook = desk.DebugNotebookText;
            Report($"5. saved \"{string.Join(" / ", saved)}\"; reloaded: nines {page.Nines}, gems {page.Gems}; a second ordered copy (#{raw?.Id}) reads \"{notebook.Replace("\n", " / ")}\"",
                saved.Contains($"notebook {code} StarlightRare 7 12") && page.Nines == 7 && page.Gems == 12 && rawAgain != null && notebook == $"{Title}\n{Nine(8)}\n{Gem(13)}"
                && Mathf.Abs(desk.DebugNotebookFill - 7f / 20f) < 0.001f);
            yield return Shot("5-reloaded");

            // ==== 6. A keepsake: no odds, no notebook =========================================================================
            // (Fails if the notebook block or the odds were drawn for it.)
            var keep = new CardCopy { Code = code, Rarity = Rarity.UltraRare, Grade = 9, Slab = 9, Floor = 9, Seed = 99, Id = profile.Collection.NextId++, Source = CopySource.Prize, Keepsake = Keepsakes.GusAlbum };
            profile.Collection.Insert(keep);
            desk.DebugShow(0);
            yield return Frames(2);
            desk.DebugSelect(keep);
            yield return Frames(2);
            var controls = desk.DebugDeskControls;
            speed = desk.DebugSpeedCards;
            Report($"6. a keepsake slab 9: no odds ({controls.odds}, {desk.DebugOdds.labels.Count} labels), no notebook (\"{desk.DebugNotebookText}\"), speed cards as before (\"{speed.standard}\"), submit {controls.submit}",
                !controls.odds && desk.DebugOdds.labels.Count == 0 && desk.DebugNotebookText == "" && !controls.submit && speed.standard.EndsWith(" DP / back after 3 duels"));
            yield return Shot("6-keepsake");
            profile.Collection.Remove(keep);

            // ==== 7. Two copies of one printing on the sure try (fix round) ===================================================
            // (Before: both showed "10: sure"; X went standard, Y express took the 10, and X came back "try 1".)
            profile.Earn(Ledger.Debug, 10_000);
            CardCopy Slab9(uint seed) { var c = new CardCopy { Code = code, Rarity = rarity, Grade = 8, Slab = 9, Floor = 9, Seed = seed, Id = profile.Collection.NextId++, Source = CopySource.Shop, Paid = 5000 }; profile.Collection.Insert(c); return c; }
            var x = Slab9(7001);
            var y = Slab9(7002);
            profile.Notebook.Set(code, rarity, new GradeNotebook.Page { Gems = 64 });
            desk.DebugShow(0);
            yield return Frames(2);
            desk.DebugExpress(false);
            desk.DebugSelect(x);
            yield return Frames(2);
            var xOdds = desk.DebugOdds;
            desk.DebugSubmit(x);
            yield return Frames(2);
            desk.DebugSubmit(x);
            yield return Frames(2);
            desk.DebugSelect(y);
            yield return Frames(2);
            odds = desk.DebugOdds;
            Report($"7. X showed {string.Join(" · ", xOdds.labels)} and went standard ({x.AtDesk}); the second slab 9 Y now shows {string.Join(" · ", odds.labels)} and \"{desk.DebugBlockedLine}\"",
                xOdds.labels.SequenceEqual(new[] { "10: sure" }) && x.AtDesk && odds.labels.SequenceEqual(new[] { "stays 9", "10: 1 in 40" })
                && desk.DebugBlockedLine == "▲ " + GradingDesk.SureAtDeskRefusal);
            yield return Shot("7a-second-copy");
            int dpY = profile.Dp;
            desk.DebugExpress(true);
            desk.DebugSubmit(y);
            yield return Frames(2);
            desk.DebugSubmit(y);
            yield return Frames(2);
            Report($"7. Y can't go in express either: {y.Slab}, at the desk {y.AtDesk}, {dpY - profile.Dp} DP taken", y.Slab == 9 && !y.AtDesk && y.Submissions == 0 && profile.Dp == dpY);
            desk.DebugExpress(false);
            profile.NoteResult("gradecheck", 0);
            desk.DebugShow(0);
            yield return Frames(2);
            before = desk.DebugStatusText;
            desk.DebugCollect(x);
            yield return AwaitReveal(before);
            said = desk.DebugStatusText;
            Report($"7. X comes back on the sure try it was sent on: a {x.Slab}; Odile: \"{said}\"", x.Slab == 10 && said.Contains("Gem Mint. My notebook said this one was due."));
            yield return Shot("7b-x-back");
            yield return EndReveal();
            desk.DebugSelect(y);
            yield return Frames(2);
            Report($"7. then Y is free: no ▲ line (\"{desk.DebugBlockedLine}\"), {string.Join(" · ", desk.DebugOdds.labels)}, gem try {GradingDesk.NextGemTry(profile, y)}",
                desk.DebugBlockedLine == "" && desk.DebugOdds.labels.SequenceEqual(new[] { "stays 9", "10: 1 in 40" }) && GradingDesk.NextGemTry(profile, y) == 1);
            yield return Shot("7c-second-free");

            // ==== 8. A 10 the notebook hadn't called, before and after Gem Finish is found (JAK-60) ============================
            // (Two slab 9s whose card is a true 10, sent express: their seeds keep the 10 on the first try, so neither is luck.)
            profile.Earn(Ledger.Debug, 10_000);
            foreach (bool found in new[] { false, true })
            {
                if (found) profile.Career.Earned["gem-finish"] = new AccRecord { Id = "gem-finish", Times = 1, First = "2026-12-30" };
                uint tenSeed = (uint)Enumerable.Range(found ? 9000 : 8000, 500).First(s => Hash.Mix((uint)s, 0x9E3779B9u, 0) % 100 >= GradingDesk.OddsHigher + GradingDesk.OddsLower);
                var ten = Slab9(tenSeed);
                ten.Grade = 10;
                profile.Notebook.Set(code, rarity, new GradeNotebook.Page());
                desk.DebugShow(0);
                yield return Frames(2);
                desk.DebugExpress(true);
                desk.DebugSelect(ten);
                yield return Frames(2);
                before = desk.DebugStatusText;
                desk.DebugSubmit(ten);
                yield return Frames(2);
                desk.DebugSubmit(ten);
                yield return AwaitReveal(before);
                said = desk.DebugStatusText;
                var want = found ? "Odile: Gem Mint. I don't say that often." : "Odile: A ten that only sits in the binder never sees a table.";
                Report($"8. a 10 on gem try 1 of 65, Gem Finish found {Secrets.Found(profile, "gem-finish")}: a {ten.Slab}; \"{Plain(said)}\"",
                    ten.Slab == 10 && Secrets.Found(profile, "gem-finish") == found && Plain(said) == want);
                yield return Shot(found ? "8b-ten-found" : "8a-ten-unfound");
                yield return EndReveal();
            }
            desk.Close();

            Debug.Log($"grade check: done, {bad} failed");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
#endif
