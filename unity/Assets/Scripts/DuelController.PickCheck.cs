using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-pickcheck &lt;absolute folder&gt;` (docs/dev/CALENDAR-SPEC-2026-12-01.md 9.4, part E): the shop's day things on a fresh
    /// save, the weekday set in code (<see cref="CampaignState.WeekdayOverride"/>, never saved). Friday: the header's weekday,
    /// TODAY AT GUS'S first with the Pick's reason and "15% off · 10 left at Gus's price", the Pick's set once, the teaser.
    /// What each buy path charges, read from the ledger (packs.pick and the set's sink): Buy a pack, "Another", the keyboard's
    /// question, Buy 5 across the day's 10th, a box at full price, the Find in packs path's question and charge; a 2,100 Pick
    /// discounting all 10. Saturday: the Tournament Pack row ("5 left today", no box), five bought and opened, a 6th refused,
    /// also after a save reload; a Tournament pull in the Album. Sunday: no product, no teaser. The layout at 1280x720,
    /// 1600x900, 1920x1080 and 2560x1440 (no list row wider than its box or wrapped, the text rule), screenshots "pick-*.png".
    /// Logs "pick check: ok ..." / "pick check: FAIL ..." and quits.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator PickCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0, good = 0;
            void Report(string what, bool ok) { if (ok) good++; else bad++; Debug.Log($"pick check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"pick-{name}.png"));
                yield return TextRule($"pick-{name}", Report);
                yield return null; // taken at the end of this frame
                yield return null;
            }
            IEnumerator Visit(float wait = 0.5f)
            {
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();
                _shop.Open();
                yield return new WaitForSecondsRealtime(wait);
            }
            IEnumerator Back(float wait = 0.3f)
            {
                _shop.DebugBackToShop();
                yield return new WaitForSecondsRealtime(wait);
            }
            // Errors logged during a step (an exception on a Tournament pull, say).
            var errors = new List<string>();
            void OnLog(string message, string stack, LogType type)
            {
                if (type == LogType.Exception || type == LogType.Error) errors.Add(message.Split('\n')[0]);
            }
            Application.logMessageReceived += OnLog;
            int? weekday0 = CampaignState.WeekdayOverride;

            yield return new WaitForSecondsRealtime(0.5f);
            UiTheme.Current = UiTheme.MainStreet;
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            var cal = _campaign.Calendar;
            if (cal == null || _campaign.Shop == null || _campaign.Shop.Sets.Count == 0)
            {
                Report($"the calendar is on (campaign/calendar.txt: {(cal == null ? "off" : "on")}) and the shop has its card-set data", false);
                Application.logMessageReceived -= OnLog;
                Debug.Log($"pick check: done ({good} ok, {bad} FAIL)");
                Application.Quit(1);
                yield break;
            }
            int off = cal.Schedule.PickOff, limit = cal.Schedule.PickPacks;
            int Spent(string sink) => profile.DpSpent.TryGetValue(sink, out var n) ? n : 0;
            int Cheap(PackSet set) => Pricing.Round5(set.Price * (100 - off) / 100.0);
            void SetPick(PackSet set)
            {
                cal.State.Picks[cal.State.Day] = set.Info.Code;
                cal.State.Bought.Remove(GusPick.Thing);
            }
            void Bought(int n) => cal.State.Bought[GusPick.Thing] = new CalendarBought { Day = cal.State.Day, Count = n };
            void Fund(int dp) { if (profile.Dp < dp) profile.Earn(Ledger.Debug, dp - profile.Dp); }

            // ---- 1. Friday: the header, TODAY AT GUS'S, the Pick once, its reason, the teaser ---------------------------------
            CampaignState.WeekdayOverride = 4;
            yield return Visit();
            var shelves = _shop.DebugShelves!;
            // The Pick for the money rows: the featured shelf's first live set with Commons (it keeps its box).
            var pick = shelves.Featured.Where(r => !r.Locked && r.Set != null && !PackCatalog.IsRaritySet(r.Set)).Select(r => r.Set!).FirstOrDefault()
                       ?? shelves.Today.FirstOrDefault(r => r.Set != null)?.Set;
            if (pick == null)
            {
                Report("a featured set to be the Pick", false);
                Application.Quit(1);
                yield break;
            }
            SetPick(pick);
            yield return Visit();
            shelves = _shop.DebugShelves!;
            var rows = _shop.DebugRows;
            int cheap = Cheap(pick), full = pick.Price;
            var reason = GusPick.Reason(cal.Today, pick, shelves.Shelf);
            _shop.DebugSelectSet(pick);
            yield return new WaitForSecondsRealtime(0.3f);
            var list = _shop.DebugListText();
            var detail = _shop.DebugDetailText();
            yield return Shot("1-friday");
            Report($"the plate reads \"{_shop.DebugPlate}\" on one line", _shop.DebugPlate == "GUS'S CARDS · FRIDAY" && _shop.DebugPlateFits);
            int once = shelves.Today.Concat(shelves.Featured).Concat(shelves.NewArrivals).Concat(shelves.House).Concat(shelves.Imports).Concat(shelves.Back)
                .Count(r => r.Set != null && r.Set.Info.Code == pick.Info.Code);
            Report($"TODAY AT GUS'S comes first ({rows.FirstOrDefault()?.Header}), then the Pick {pick.Info.Code} (\"{rows.ElementAtOrDefault(1)?.Why}\"); the set is on the shelves {once} time(s)",
                rows.FirstOrDefault()?.Kind == ShelfRowKind.Header && rows[0].Header == ShopShelves.TodayHeader
                && rows.ElementAtOrDefault(1)?.Set == pick && rows[1].Why == reason && once == 1);
            Report($"its row: the {off}% OFF chip, {cheap} DP with {full} struck, the reason",
                list.Contains($"{off}% OFF") && list.Contains($"{cheap:N0} DP") && list.Contains($"{full:N0}") && list.Contains(reason));
            Report($"its detail: \"{off}% off · {limit} left at Gus's price\", Buy a pack · {cheap} DP, Buy 5 · {cheap * 5} DP, a box, \"Gus's price on {limit} more packs today\"",
                detail.Contains($"{off}% off · {limit} left at Gus's price") && detail.Contains($"Buy a pack · {cheap:N0} DP") && detail.Contains($"Buy 5 packs · {cheap * 5:N0} DP")
                && !detail.Contains("at Gus's price)") && detail.Contains("Buy a box") && detail.Contains($"Gus's price on {limit} more packs today"));
            var teaser = shelves.Today.FirstOrDefault(r => r.Kind == ShelfRowKind.Note);
            Report($"Friday's teaser row: \"{teaser?.Header}\" (and no Tournament Pack today)",
                teaser != null && teaser.Header == "Tomorrow: Tournament Packs at the counter." && list.Contains(teaser.Header) && _shop.DebugProduct == null);

            // ---- 2. Buy a pack, "Another", the keyboard's question: each at Gus's price ---------------------------------------
            Fund(20000);
            int pick0 = Spent(Ledger.PickPacks), sink0 = Spent(pick.Sink), dp0 = profile.Dp;
            _shop.DebugPress(pick, 1);
            yield return new WaitForSecondsRealtime(0.3f);
            int refund1 = _shop.DebugRefund;
            var another = _shop.DebugOpeningButtons();
            Report($"Buy a pack charged {Spent(Ledger.PickPacks) - pick0} at packs.pick and {Spent(pick.Sink) - sink0} at {pick.Sink} (want {cheap} and 0), DP {dp0} -> {profile.Dp} (refund {refund1}); 1 bought today",
                Spent(Ledger.PickPacks) - pick0 == cheap && Spent(pick.Sink) == sink0 && profile.Dp == dp0 - cheap + refund1 && GusPick.BoughtToday(cal) == 1 && _shop.DebugOpeningShown);
            Report($"the opening's Another says Gus's price ({string.Join(", ", another)})", another.Contains($"Another · {cheap} DP"));
            pick0 = Spent(Ledger.PickPacks);
            _shop.DebugNextPack();
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"Another charged {Spent(Ledger.PickPacks) - pick0} at packs.pick (want {cheap}); 2 bought today", Spent(Ledger.PickPacks) - pick0 == cheap && Spent(pick.Sink) == sink0 && GusPick.BoughtToday(cal) == 2);
            yield return Back();
            _shop.DebugAsk(pick);
            var asked = StripTags(_shop.DebugConfirm);
            pick0 = Spent(Ledger.PickPacks);
            _shop.DebugConfirmYes();
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"the keyboard asks \"{asked}\" and charges {Spent(Ledger.PickPacks) - pick0} (want {cheap})", asked.Contains($"for {cheap:N0} DP?") && Spent(Ledger.PickPacks) - pick0 == cheap);
            yield return Back();

            // ---- 3. Buy 5 across the day's 10th; then Gus's price is done -------------------------------------------------
            Bought(limit - 3);
            _shop.DebugRestock();
            yield return new WaitForSecondsRealtime(0.2f);
            int mixed = 3 * cheap + 2 * full;
            var buttons = _shop.DebugDetailButtons();
            var under = _shop.DebugDetailText();
            yield return Shot("2-buy5-across");
            Report($"with {limit - 3} bought: \"{buttons.FirstOrDefault(b => b.StartsWith("Buy 5"))}\", \"Gus's price on 3 more packs today\"",
                buttons.Contains($"Buy 5 packs · {mixed:N0} DP (3 at Gus's price)") && under.Contains("Gus's price on 3 more packs today"));
            pick0 = Spent(Ledger.PickPacks);
            sink0 = Spent(pick.Sink);
            int opened0 = profile.PacksOpened;
            _shop.DebugPress(pick, 5);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Back();
            Report($"Buy 5 charged {Spent(Ledger.PickPacks) - pick0} at packs.pick and {Spent(pick.Sink) - sink0} at {pick.Sink} (want {3 * cheap} and {2 * full}); {profile.PacksOpened - opened0} opened; {GusPick.BoughtToday(cal)} at Gus's price today",
                Spent(Ledger.PickPacks) - pick0 == 3 * cheap && Spent(pick.Sink) - sink0 == 2 * full && profile.PacksOpened - opened0 == 5 && GusPick.BoughtToday(cal) == limit);
            detail = _shop.DebugDetailText();
            buttons = _shop.DebugDetailButtons();
            list = _shop.DebugListText();
            yield return Shot("3-pick-done");
            Report($"then \"Gus's price is done for today\", Buy a pack · {full} DP, the row at {full} DP without its chip",
                detail.Contains("Gus's price is done for today") && buttons.Contains($"Buy a pack · {full:N0} DP") && buttons.Contains($"Buy 5 packs · {full * 5:N0} DP")
                && !list.Contains($"{off}% OFF"));
            sink0 = Spent(pick.Sink);
            pick0 = Spent(Ledger.PickPacks);
            _shop.DebugPress(pick, 1);
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"an 11th pack charges the set's own {Spent(pick.Sink) - sink0} (want {full}), nothing at packs.pick", Spent(pick.Sink) - sink0 == full && Spent(Ledger.PickPacks) == pick0);
            yield return Back();

            // ---- 4. A box of the Pick: the set's own box price, no Gus's price, not counted ---------------------------------
            SetPick(pick);
            _shop.DebugRestock();
            int boxPrice = ShopPrices.Box(pick);
            Fund(boxPrice + 1000);
            sink0 = Spent(Ledger.Boxes);
            pick0 = Spent(Ledger.PickPacks);
            int packSink0 = Spent(pick.Sink);
            bool boxButton = _shop.DebugDetailButtons().Any(b => b.StartsWith("Buy a box"));
            yield return _shop.DebugSeeded(pick.Info.Code, 7, box: true);
            Report($"the Pick's box ({(boxButton ? "its button shown" : "no button")}) charged {Spent(Ledger.Boxes) - sink0} at {Ledger.Boxes} (want {boxPrice}), {Spent(Ledger.PickPacks) - pick0} at packs.pick, {GusPick.BoughtToday(cal)} counted",
                boxButton && Spent(Ledger.Boxes) - sink0 == boxPrice && Spent(Ledger.PickPacks) == pick0 && Spent(pick.Sink) == packSink0 && GusPick.BoughtToday(cal) == 0);
            yield return Back();

            // ---- 5. Find in packs (the editor's and the Album's path): the question and the charge quote ---------------------
            var otherCopy = _campaign.Shelves()?.OnSale.FirstOrDefault(s => s.Info.Code == pick.Info.Code) ?? pick;
            _shop.Close();
            bool doneCalled = false;
            _shop.BuyAndOpenOver(otherCopy, () => doneCalled = true);
            yield return null;
            var overAsk = StripTags(_shop.DebugConfirm);
            pick0 = Spent(Ledger.PickPacks);
            _shop.DebugConfirmYes();
            yield return new WaitForSecondsRealtime(0.3f);
            var overButtons = _shop.DebugOpeningButtons();
            Report($"Find in packs asks \"{overAsk}\", charges {Spent(Ledger.PickPacks) - pick0} (want {cheap}), its Another \"{overButtons.FirstOrDefault(b => b.StartsWith("Another"))}\"",
                overAsk.Contains($"for {cheap:N0} DP?") && Spent(Ledger.PickPacks) - pick0 == cheap && overButtons.Contains($"Another · {cheap} DP"));
            _shop.DebugFinishOver();
            yield return new WaitForSecondsRealtime(0.2f);
            Report("Find in packs hands back (done called)", doneCalled && !_shop.DebugOverEditor);
            // Short of DP at Gus's price but not at the set's own: the path still buys (the quote, not the set's price).
            SetPick(pick);
            profile.Spend(Ledger.Debug, profile.Dp);
            profile.Earn(Ledger.Debug, cheap);
            doneCalled = false;
            _shop.BuyAndOpenOver(otherCopy, () => doneCalled = true);
            yield return null;
            var shortAsk = StripTags(_shop.DebugConfirm);
            Report($"with exactly {cheap} DP, Find in packs still asks (\"{shortAsk}\")", shortAsk.Contains($"for {cheap:N0} DP?") && !doneCalled);
            _shop.DebugConfirmYes();
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"and buys it ({profile.Dp} DP left after the refund {_shop.DebugRefund})", profile.Dp == _shop.DebugRefund && GusPick.BoughtToday(cal) == 1);
            _shop.DebugFinishOver();
            yield return new WaitForSecondsRealtime(0.2f);
            // The deck editor's Find in packs panel: the Pick's row shows Gus's price, and with exactly that much DP its Buy
            // hands the pack to the shop (the question at Gus's price), not "Not enough DP" (DeckEditor.FindPacks, FindPacksPanel).
            SetPick(pick);
            var findCode = pick.Pool.Values.SelectMany(c => c).Distinct().FirstOrDefault(c => _cardPack!.Get(c) != null);
            var findInfo = findCode != 0 ? _cardPack!.Get(findCode) : null;
            if (findInfo == null) Report("a card of the Pick's set to look up in the editor", false);
            else
            {
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();
                _editor.Open(profile.Deck, EditorCollection(profile.Deck));
                yield return new WaitForSecondsRealtime(0.5f);
                _editor.DebugShow(findInfo);
                yield return null;
                bool panel = _editor.DebugOpenFindPacks();
                yield return null;
                int at = _editor.DebugFindPacksOffers.FindIndex(o => o.Set.Info.Code == pick.Info.Code);
                var findRow = at >= 0 ? _editor.DebugFindPacksRows[at] : "";
                DebugSetDp(profile, cheap);
                // The panel again with that DP (its rows say what you can afford).
                _editor.DebugShow(findInfo);
                yield return null;
                _editor.DebugOpenFindPacks();
                yield return null;
                pick0 = Spent(Ledger.PickPacks);
                if (at >= 0) _editor.DebugFindPacksBuy(at);
                yield return null;
                yield return null;
                var editorAsk = StripTags(_shop.DebugConfirm);
                var editorMessage = _editor.DebugFindPacksMessage;
                _shop.DebugConfirmYes();
                yield return new WaitForSecondsRealtime(0.3f);
                Report($"the editor's Find in packs: the Pick's row \"{findRow}\" (panel {panel}); with exactly {cheap} DP its Buy asks \"{editorAsk}\" (the panel's message \"{editorMessage}\") and charges {Spent(Ledger.PickPacks) - pick0}",
                    panel && at >= 0 && findRow.Contains($"{cheap:N0} DP") && !findRow.Contains($"{full:N0} DP")
                    && editorAsk.Contains($"for {cheap:N0} DP?") && !editorMessage.StartsWith("Not enough DP") && Spent(Ledger.PickPacks) - pick0 == cheap);
                _shop.DebugFinishOver();
                yield return new WaitForSecondsRealtime(0.2f);
                _editor.Close();
                yield return null;
            }

            // ---- 7. Saturday: the Tournament Pack row, five bought and opened, a 6th refused --------------------------------
            CampaignState.WeekdayOverride = 5;
            SetPick(pick);
            yield return Visit();
            shelves = _shop.DebugShelves!;
            var product = _shop.DebugProduct;
            var tRow = shelves.Today.FirstOrDefault(r => r.Set != null && r.Set == product);
            if (product == null || tRow == null)
            {
                Report($"Saturday: a Tournament Pack row (product {product?.Info.Name ?? "none"})", false);
            }
            else
            {
                _shop.DebugSelectSet(product);
                yield return new WaitForSecondsRealtime(0.3f);
                list = _shop.DebugListText();
                detail = _shop.DebugDetailText();
                buttons = _shop.DebugDetailButtons();
                yield return Shot("4-saturday");
                Report($"the plate reads \"{_shop.DebugPlate}\"", _shop.DebugPlate == "GUS'S CARDS · SATURDAY" && _shop.DebugPlateFits);
                Report($"the row \"Tournament Pack · {product.Info.Name}\", {product.Price} DP, \"5 left today\" ({product.Info.Code}, {product.Info.Date}; not in the catalog: {!_campaign.Shop.Sets.Contains(product)})",
                    list.Contains($"Tournament Pack · ") && list.Contains($"{product.Price:N0} DP") && list.Contains("5 left today") && !_campaign.Shop.Sets.Contains(product)
                    && !shelves.Today.Any(r => r.Kind == ShelfRowKind.Note));
                Report($"its detail: Buy a pack · {product.Price} DP, no Buy 5, no box ({string.Join(" | ", buttons)})",
                    buttons.Contains($"Buy a pack · {product.Price:N0} DP") && !buttons.Any(b => b.StartsWith("Buy 5") || b.StartsWith("Buy a box")) && detail.Contains("5 left today"));
                Fund(product.Price * 6 + 1000);
                int t0 = Spent(Ledger.TournamentPacks);
                int dpT = profile.Dp, refunds = 0;
                errors.Clear();
                _shop.DebugPress(product, 1);
                yield return new WaitForSecondsRealtime(0.3f);
                refunds += _shop.DebugRefund;
                bool shown = _shop.DebugOpeningShown && _shop.DebugPack.Count == 9 && _shop.DebugOpeningText().Contains(product.Info.Name);
                yield return _shop.DebugRevealAll();
                yield return Shot("5-tournament-pack");
                for (int i = 0; i < 4; i++)
                {
                    _shop.DebugNextPack();
                    yield return new WaitForSecondsRealtime(0.2f);
                    refunds += _shop.DebugRefund;
                }
                var lastButtons = _shop.DebugOpeningButtons();
                Report($"five Tournament Packs bought and opened: {Spent(Ledger.TournamentPacks) - t0} at packs.tournament (want {5 * product.Price}), DP {dpT} -> {profile.Dp} (refunds {refunds}); the pack shown ({shown}); no errors ({string.Join("; ", errors.Take(2))})",
                    Spent(Ledger.TournamentPacks) - t0 == 5 * product.Price && profile.Dp == dpT - 5 * product.Price + refunds && shown && errors.Count == 0);
                Report($"after the 5th, no Another ({string.Join(", ", lastButtons)}), 0 left", !lastButtons.Any(b => b.StartsWith("Another")) && _shop.DebugProductLeft == 0);
                yield return Back();
                int dp6 = profile.Dp;
                _shop.DebugPress(product, 1);
                yield return null;
                list = _shop.DebugListText();
                buttons = _shop.DebugDetailButtons();
                Report($"a 6th is refused (\"{_shop.DebugStatus}\"), nothing paid ({dp6} -> {profile.Dp}); the row says \"None left today\"",
                    profile.Dp == dp6 && Spent(Ledger.TournamentPacks) - t0 == 5 * product.Price && _shop.DebugStatus.Contains("No Tournament Packs left today") && list.Contains("None left today"));
                // A Tournament pull in the Album, without a crash.
                var pulled = profile.Collection.All.OrderBy(c => c.Id).LastOrDefault();
                errors.Clear();
                _shop.Close();
                _campaignScreen.Close();
                _album.Open();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot("6-album");
                bool albumOpen = _album.IsOpen;
                _album.Close();
                yield return new WaitForSecondsRealtime(0.3f);
                Report($"the Album opens with Tournament pulls in the collection (last copy {pulled?.Code}, set {pulled?.Set}), no errors ({string.Join("; ", errors.Take(2))})",
                    albumOpen && errors.Count == 0);
                // The save reloaded: still Saturday (in code), still none left.
                _campaign.Save();
                var copy = Path.Combine(folder, "pick-save-copy.txt");
                File.Copy(_campaign.SavePath, copy, overwrite: true);
                bool loaded = _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                yield return Visit();
                product = _shop.DebugProduct;
                int dpR = profile.Dp, tR = Spent(Ledger.TournamentPacks);
                if (product != null) _shop.DebugPress(product, 1);
                yield return null;
                Report($"after a save reload: {_shop.DebugProductLeft} left, a buy refused ({dpR} -> {profile.Dp} DP)",
                    loaded && product != null && _shop.DebugProductLeft == 0 && profile.Dp == dpR && Spent(Ledger.TournamentPacks) == tR && _shop.DebugStatus.Contains("No Tournament Packs left today"));
            }

            // ---- 8. Sunday: no product, no teaser -------------------------------------------------------------------------
            CampaignState.WeekdayOverride = 6;
            yield return Visit();
            shelves = _shop.DebugShelves!;
            yield return Shot("7-sunday");
            Report($"Sunday: \"{_shop.DebugPlate}\", no Tournament Pack, no teaser ({shelves.Today.Count} TODAY row(s): {string.Join(", ", shelves.Today.Select(r => r.Set?.Info.Code ?? r.Header))})",
                _shop.DebugPlate == "GUS'S CARDS · SUNDAY" && _shop.DebugProduct == null && !shelves.Today.Any(r => r.Kind == ShelfRowKind.Note)
                && shelves.Today.All(r => r.Set != null && _campaign.Shop.Sets.Contains(r.Set)));

            // ---- 9. The layout at four window sizes: Friday's Pick (Gus's price on) and Saturday's counter --------------
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            var sizes = new List<string>();
            bool fits = true;
            try
            {
                foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
                {
                    Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    foreach (var day in new[] { 2, 4, 5 })
                    {
                        CampaignState.WeekdayOverride = day;
                        SetPick(pick);
                        Bought(limit - 3);
                        yield return Visit(0.4f);
                        var target = day == 5 && _shop.DebugProduct != null ? _shop.DebugProduct : pick;
                        if (day == 2) Bought(0);
                        _shop.DebugSelectSet(target);
                        yield return new WaitForSecondsRealtime(0.3f);
                        var over = _shop.DebugListOverflow();
                        sizes.Add($"{Screen.width}x{Screen.height} {GameCalendar.ShortName(day)}: {over.Count} row texts over"
                                  + (over.Count > 0 ? " (" + string.Join("; ", over.Take(3)) + ")" : ""));
                        fits &= over.Count == 0 && _shop.DebugPlateFits;
                        yield return Shot($"layout-{GameCalendar.ShortName(day).ToLowerInvariant()}-{w}x{h}");
                    }
                }
            }
            finally
            {
                Screen.SetResolution(width0, height0, mode0);
            }
            yield return new WaitForSecondsRealtime(1.0f);
            Report($"at four window sizes no row text runs over or wraps, the plate fits ({string.Join("; ", sizes)})", fits && sizes.Count == 12);

            // ---- 10. A 2,100 Pick (last: the post-game it needs queues story scenes): all 10 at Gus's price, no ceiling ----------------------------------------------------------
            var big = _campaign.Shelves()?.OnSale.FirstOrDefault(s => s.Price == 2100);
            if (big == null)
            {
                // The post-game opens every year's sets: each circuit's matches recorded as won.
                var all = _campaign.Circuits;
                for (int c = 0; c < all.All.Count; c++)
                    for (int m = 0; m < all.All[c].Matches.Count; m++)
                        if (!profile.HasWon(c, m)) all.Record(profile, c, m, 0);
                big = _campaign.Shelves()?.OnSale.FirstOrDefault(s => s.Price == 2100);
            }
            if (big == null)
            {
                var anyBig = _campaign.Shop.Sets.FirstOrDefault(s => s.Price == 2100);
                var q = anyBig == null ? new List<int>() : GusPick.Quote(cal, anyBig, anyBig, 10).ToList();
                Report($"a 2,100 set on sale to make the Pick (none; the engine's quote for {anyBig?.Info.Code}: {string.Join(", ", q)})", false);
            }
            else
            {
                CampaignState.WeekdayOverride = 4;
                SetPick(big);
                yield return Visit();
                var q = _shop.DebugQuote(big, 10);
                int bigCheap = Cheap(big);
                Fund(30000);
                pick0 = Spent(Ledger.PickPacks);
                sink0 = Spent(big.Sink);
                _shop.DebugPress(big, 5);
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Back();
                _shop.DebugPress(big, 5);
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Back();
                int saved = 10 * big.Price - (Spent(Ledger.PickPacks) - pick0);
                Report($"a 2,100 Pick ({big.Info.Code}): the shop quotes {string.Join(", ", q.Distinct())} for 10; two Buy 5 charged {Spent(Ledger.PickPacks) - pick0} at packs.pick, {Spent(big.Sink) - sink0} at its sink: {saved:N0} saved (want 3,150)",
                    bigCheap == 1785 && q.Count == 10 && q.All(p => p == 1785) && Spent(Ledger.PickPacks) - pick0 == 17850 && Spent(big.Sink) == sink0 && saved == 3150);
            }
            Report($"no set's price was written (the Pick {pick.Info.Code} still {full}, its box {ShopPrices.Box(pick)})", pick.Price == full && ShopPrices.Box(pick) == boxPrice);

            CampaignState.WeekdayOverride = weekday0;
            Application.logMessageReceived -= OnLog;
            if (_shop.IsOpen) _shop.Close();
            Debug.Log($"pick check: done ({good} ok, {bad} FAIL)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(bad > 0 ? 1 : 0);
        }
    }
}
