using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-lastcallcheck &lt;absolute folder&gt;` (docs/dev/DAYTIME-SPEC-2026-12-02.md 12.3, part E2): Gus's Last call in the shop on
    /// a fresh save in its own -mods folder, on fixture days (the calendar's state set in code: day 3, not the first day; the
    /// weekday through <see cref="CampaignState.WeekdayOverride"/>, never saved). Before Late: the section's footer, no row.
    /// Late: the row first in TODAY AT GUS'S with Gus's line and the price. Each of the five kinds forced through
    /// <see cref="CampaignState.DebugLastCall"/> (the real candidate and price code; last-tp on a Saturday, beside the
    /// counter's 5), a screenshot of its row, then bought through the row's button and question: DP down by the price under
    /// its ledger kind, copies added with Paid summing to it, the row "Bought", a second buy refused. Too little DP: the
    /// button off with the reason. The bag's row never names its sets before the buy. A reload: bought stays bought; an
    /// unbought deal is the same deal. The layout at 1280x720, 1600x900, 1920x1080 and 2560x1440. Screenshots "lastcall-*.png".
    /// Logs "lastcall check: ok ..." / "lastcall check: FAIL ..." and quits. No card pictures: the card views are the game's own.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator LastCallCheck(string folder)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            int? weekday0 = CampaignState.WeekdayOverride;
            int bad = 0, good = 0;
            void Thrown(string message, string stack, LogType type)
            {
                if (type != LogType.Exception || !stack.Contains("LastCallCheckRows")) return;
                Debug.Log($"lastcall check: FAIL the check stopped on an exception: {message}");
                Application.Quit(1);
            }
            Application.logMessageReceived += Thrown;
            try
            {
                yield return LastCallCheckRows(folder, ok => { if (ok) good++; else bad++; });
            }
            finally
            {
                Application.logMessageReceived -= Thrown;
                CampaignState.WeekdayOverride = weekday0;
                Screen.SetResolution(width0, height0, mode0);
            }
            if (_shop.IsOpen) _shop.Close();
            Debug.Log($"lastcall check: done ({good} ok, {bad} FAIL)");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(bad > 0 ? 1 : 0);
        }

        private IEnumerator LastCallCheckRows(string folder, Action<bool> tally)
        {
            Directory.CreateDirectory(folder);
            int shots = 0;
            void Report(string what, bool ok) { tally(ok); Debug.Log($"lastcall check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.2f);
                yield return new WaitForEndOfFrame();
                var file = $"lastcall-{shots++:00}-{name}";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, file + ".png"));
                yield return TextRule(file, Report);
                yield return null;
                yield return null;
            }
            IEnumerator Visit(float wait = 0.4f)
            {
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();
                _shop.Open();
                yield return new WaitForSecondsRealtime(wait);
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
            var daytime = _campaign.Daytime;
            Report($"0. the calendar {(_campaign.Schedule.IsEmpty ? "off" : "on")}, daytime.txt: lastcall {daytime.LastCallSlot}, {daytime.LastCallKinds.Count} kinds ({string.Join(", ", daytime.LastCallKinds.Select(k => k.Kind))}), {daytime.LastCallPacks} packs",
                !_campaign.Schedule.IsEmpty && !daytime.IsEmpty && daytime.LastCallSlot == "late" && daytime.LastCallKinds.Count == 5);
            if (_campaign.Schedule.IsEmpty || daytime.IsEmpty) yield break;

            // ---- The fixture: a fresh save, day 3 (not the first day), every scene seen ------------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            DebugSetDp(profile, 400_000);
            var cal = _campaign.Calendar!;
            void Fixture(int weekday, int spent)
            {
                CampaignState.WeekdayOverride = weekday;
                cal = _campaign.Calendar!;
                cal.State.FirstDay = false;
                cal.State.Day = Math.Max(3, cal.State.Day);
                cal.State.Spent = spent;
            }
            Fixture(2, 3);
            _campaign.Save();
            var circuits = _campaign.Circuits;
            int won = 0;
            // A kind with no candidate on this save: the next circuit won (the shop's year and shelves grow), then again.
            bool WinNext()
            {
                if (won >= circuits.All.Count) return false;
                for (int m = 0; m < circuits.All[won].Matches.Count; m++)
                    if (!profile.HasWon(won, m)) circuits.Record(profile, won, m, 0);
                won++;
                _campaign.Save();
                return true;
            }
            LastCallOffer? Force(string kind)
            {
                // A fresh deal on the same fixture day: today's buy mark cleared first (a check's reset, as -pickcheck's SetPick).
                cal.State.Bought.Remove(LastCall.Thing);
                var offer = _campaign.DebugLastCall(kind);
                while (offer == null && WinNext()) offer = _campaign.DebugLastCall(kind);
                return offer;
            }
            // A set named in a text: its name, or its code as a word ("AST", not the "AST" in "LAST CALL").
            bool Names(string text, PackSet set) => text.Contains(set.Info.Name)
                || System.Text.RegularExpressions.Regex.IsMatch(text, $@"(?<![A-Za-z0-9]){System.Text.RegularExpressions.Regex.Escape(set.Info.Code)}(?![A-Za-z0-9])");
            int Spent(string sink) => profile.DpSpent.TryGetValue(sink, out var n) ? n : 0;
            string[] sinks = { Ledger.LastCallCard, Ledger.LastCallBinder, Ledger.LastCallPacks };

            // ---- 1. Before Late: the footer, no row; at Late: no footer ---------------------------------------------------
            var first = Force(LastCall.BoxEnd);
            Fixture(2, 1);
            yield return Visit();
            yield return Shot("1-before-late");
            var rows = _shop.DebugRows;
            int teaserAt = _shop.DebugLastCallTeaserIndex;
            Report($"1. before Late (slot {cal.Slot?.Name}, deal {first?.Kind}): the footer \"{_shop.DebugLastCallTeaser}\" in TODAY AT GUS'S (row {teaserAt}), no row ({_shop.DebugLastCallIndex}); the shown offer {(_campaign.LastCallShown() == null ? "none" : "SHOWN")}",
                first != null && cal.Slot?.Id == "afternoon" && teaserAt > 0 && rows[teaserAt].Section == ShelfSection.Today
                && rows.Take(teaserAt).Any(r => r.Kind == ShelfRowKind.Header && r.Header == ShopShelves.TodayHeader)
                && _shop.DebugLastCallTeaser == ShopScreen.TeaserLine && _shop.DebugLastCallIndex < 0 && _shop.DebugLastCallRow == null && _campaign.LastCallShown() == null);
            Fixture(2, 0);
            yield return Visit();
            Report($"1b. in the Morning too: the footer (row {_shop.DebugLastCallTeaserIndex}), no row", _shop.DebugLastCallTeaserIndex > 0 && _shop.DebugLastCallIndex < 0);

            // ---- 2. Late: the row first in TODAY AT GUS'S, Gus's line, the price; no footer ------------------------------------
            Fixture(2, 3);
            yield return Visit();
            yield return Shot("2-late");
            rows = _shop.DebugRows;
            var row2 = _shop.DebugLastCallRow;
            int quote2 = _campaign.LastCallQuote();
            Report($"2. Late (slot {cal.Slot?.Name}): the row at {_shop.DebugLastCallIndex} under \"{rows.FirstOrDefault()?.Header}\": \"{row2?.title}\", \"{row2?.price}\" over \"{row2?.was}\", line \"{row2?.line}\", button \"{row2?.button}\" ({(row2?.enabled == true ? "on" : "off")}); no footer ({_shop.DebugLastCallTeaserIndex})",
                cal.Slot?.Id == "late" && _shop.DebugLastCallIndex == 1 && rows[0].Kind == ShelfRowKind.Header && rows[0].Header == ShopShelves.TodayHeader
                && row2 is { } r2 && r2.title.StartsWith("Box end · ") && r2.title.EndsWith($" · {daytime.LastCallPacks} packs") && r2.price == $"{quote2:N0} DP" && quote2 > 0
                && r2.line.Length > 0 && r2.line.Contains("\"") && r2.button == $"Buy · {quote2:N0} DP" && r2.enabled && _shop.DebugLastCallTeaserIndex < 0);
            // The Pick, when there is one today, stays beneath (never stacked with the deal).
            var pickAt = rows.ToList().FindIndex(r => r.Section == ShelfSection.Today && r.Set != null && r.Set == _shop.DebugPick);
            Report($"2b. the Pick's row stays beneath ({(_shop.DebugPick == null ? "no Pick today" : $"row {pickAt}")}), the deal never the Pick's set ({first?.Payload})",
                (_shop.DebugPick == null || pickAt > _shop.DebugLastCallIndex) && (_shop.DebugPick == null || first?.Payload != _shop.DebugPick.Info.Code));

            // Every set's price before any buy (the catalog's, today's shelves', the Tournament shelf's), for row 7.
            List<(string what, PackSet set, int price)> PricesNow() =>
                _campaign.Shop!.Sets.Select(x => ("catalog", x, x.Price))
                    .Concat((_campaign.Shelves()?.OnSale ?? (IReadOnlyList<PackSet>)Array.Empty<PackSet>()).Select(x => ("shelf", x, x.Price)))
                    .Concat((_campaign.Tournament?.Sets ?? (IReadOnlyList<PackSet>)Array.Empty<PackSet>()).Select(x => ("tournament", x, x.Price))).ToList();
            var prices0 = PricesNow();

            // ---- 3. Each kind: forced, its row (screenshot), bought, Bought, a second buy refused --------------------------
            LastCallPurchase? lastBought = null;
            foreach (var kind in new[] { LastCall.LastTp, LastCall.OneShort, LastCall.BoxEnd, LastCall.Binder, LastCall.Bag })
            {
                bool saturday = kind == LastCall.LastTp;
                Fixture(saturday ? 5 : 2, 3);
                if (kind == LastCall.OneShort)
                {
                    // A saved deck one copy short: one of the deck's cards (played 2 or 3 times) owned once less than it plays.
                    var deck = _campaign.SavedDecks().FirstOrDefault(d => d.Name == profile.Deck) ?? _campaign.SavedDecks().FirstOrDefault();
                    var cards = _cardPack!;
                    var group = deck?.Main.GroupBy(c => Ygo.Engine.DeckBuilding.Banlist.BaseCode(c, cards)).Where(g => g.Count() >= 2 && cards.Get(g.Key)?.Alias == 0 && profile.Collection.Owned(g.Key) >= g.Count())
                        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault();
                    if (group != null)
                        foreach (var copy in profile.Collection.CopiesOf(group.Key).ToList().Skip(group.Count() - 1)) profile.Collection.Remove(copy);
                    Debug.Log($"lastcall check: (one short fixture: deck {deck?.Name}, card {group?.Key} played {group?.Count()}, owned now {(group == null ? 0 : profile.Collection.Owned(group.Key))})");
                }
                var offer = Force(kind);
                if (offer == null)
                {
                    Report($"3. {kind}: a candidate on the fixture day (none, {won} circuits won)", false);
                    continue;
                }
                // The bag's sets, named nowhere before the buy.
                var bagSets = kind == LastCall.Bag ? offer.Payload.Split(',').Select(c => _campaign.Shelves()?.OnSale.FirstOrDefault(s => s.Info.Code == c)).Where(s => s != null).Select(s => s!).ToList() : new List<PackSet>();
                yield return Visit();
                var row = _shop.DebugLastCallRow;
                int price = _campaign.LastCallQuote();
                var title = row?.title ?? "";
                var productLeft = _shop.DebugProductLeft;
                var product = _shop.DebugProduct;
                rows = _shop.DebugRows;
                yield return Shot($"3-{kind}-row");
                bool titled = kind switch
                {
                    LastCall.OneShort => title.StartsWith("One short · ") && uint.TryParse(offer.Payload, out var oc) && title == $"One short · {_cardPack!.Get(oc)?.Name}",
                    LastCall.BoxEnd => title.StartsWith("Box end · ") && title.EndsWith($" · {daytime.LastCallPacks} packs"),
                    LastCall.Bag => title == $"Unmarked bag · {offer.Payload.Split(',').Length} packs",
                    LastCall.Binder => LastCall.ParseBinder(offer.Payload, _cardPack!) is { } pg && title == $"Binder page · {pg.copies.Count} card{(pg.copies.Count == 1 ? "" : "s")} from {pg.year}",
                    LastCall.LastTp => title.StartsWith("Last Tournament Pack · "),
                    _ => false,
                };
                bool struck = kind switch
                {
                    LastCall.LastTp => row?.was == "",
                    LastCall.BoxEnd or LastCall.Bag => int.TryParse((row?.was ?? "").Replace(",", ""), out var w) && w > price,
                    _ => row?.was == "" || int.TryParse((row?.was ?? "").Replace(",", ""), out var w2) && w2 > price,
                };
                string tipWant = kind switch
                {
                    LastCall.Bag => "Sealed. You'll see the sets when you open them.",
                    LastCall.OneShort => "Your deck ",
                    _ => "",
                };
                bool tipOk = kind != LastCall.OneShort ? row?.rowTip == tipWant || tipWant == ""
                    : (row?.rowTip ?? "").StartsWith("Your deck ") && uint.TryParse(offer.Payload, out var tc) && (row?.rowTip ?? "").EndsWith($"; you have {profile.Collection.Owned(tc)}.") && (row?.rowTip ?? "").Contains(" needs ");
                Report($"3. {kind} ({cal.Weekday}, day {cal.Day}, payload {offer.Payload}, saved {offer.Price}): row {_shop.DebugLastCallIndex} \"{title}\" \"{row?.price}\" over \"{row?.was}\", line \"{row?.line}\", button \"{row?.button}\", tip \"{row?.rowTip}\"",
                    row != null && _shop.DebugLastCallIndex == 1 && titled && price == offer.Price && row.Value.price == $"{price:N0} DP" && struck
                    && row.Value.line.Length > 0 && row.Value.button == $"Buy · {price:N0} DP" && row.Value.enabled && tipOk);
                if (saturday)
                {
                    int productAt = rows.ToList().FindIndex(r => r.Set != null && r.Set == product);
                    Report($"3. Saturday: the Last Tournament Pack row ({_shop.DebugLastCallIndex}) beside the counter's \"{product?.Info.Name}\" (row {productAt}, {productLeft} left today), the same set ({offer.Payload})",
                        product != null && productAt > _shop.DebugLastCallIndex && rows.Take(productAt).All(r => r.Section == ShelfSection.Today) && productLeft == 5 && offer.Payload == product.Info.Code);
                }
                if (kind == LastCall.Bag)
                {
                    // The row's own texts and tooltips (the shelves below list these sets as themselves, as they should).
                    var rowText = _shop.DebugLastCallRowText;
                    var seen = rowText + "\n" + (row?.rowTip ?? "") + "\n" + (row?.buttonTip ?? "");
                    var named = bagSets.Where(s => Names(seen, s)).Select(s => s.Info.Code).ToList();
                    Report($"3. the bag's row (\"{rowText.Replace("\n", " | ")}\") names none of its sets ({string.Join(", ", bagSets.Select(s => s.Info.Code))}) before the buy{(named.Count > 0 ? ": names " + string.Join(", ", named) : "")}",
                        rowText.Contains("Unmarked bag") && bagSets.Count == offer.Payload.Split(',').Length && named.Count == 0);
                }

                // Bought through the row's button and its one question.
                int dp0 = profile.Dp, opened0 = profile.PacksOpened, copies0 = profile.Collection.Total;
                var spent0 = sinks.ToDictionary(s => s, Spent);
                _shop.DebugLastCallPress();
                yield return null;
                var asked = StripTags(_shop.DebugConfirm);
                if (kind == LastCall.Bag)
                {
                    var namedAsk = bagSets.Where(s => Names(asked, s)).ToList();
                    Report($"3. the bag's question \"{asked}\" names none of its sets", namedAsk.Count == 0 && asked.Length > 0);
                }
                _shop.DebugConfirmYes();
                yield return new WaitForSecondsRealtime(0.4f);
                var bought = _shop.DebugLastCallBought;
                lastBought = bought;
                string sink = LastCall.SinkOf(kind);
                int refund = bought?.Refund ?? 0;
                var others = sinks.Where(s => s != sink).Where(s => Spent(s) != spent0[s]).ToList();
                int packs = kind == LastCall.BoxEnd || kind == LastCall.Bag ? daytime.LastCallPacks : kind == LastCall.LastTp ? 1 : 0;
                int expectCopies = kind == LastCall.OneShort ? 1 : kind == LastCall.Binder ? LastCall.ParseBinder(offer.Payload, _cardPack!)?.copies.Count ?? -1 : 0;
                // Every copy's Paid is its share of the price: they sum to it (less the shares of identical 4th copies sold on arrival).
                var paidCopies = bought == null ? new List<CardCopy>() : bought.Packs.Count > 0
                    ? bought.Packs.SelectMany(p => p).Where(p => p.added.Copy != null).Select(p => p.added.Copy!).ToList() : bought.Copies;
                bool allKept = bought != null && (bought.Packs.Count > 0 ? bought.Packs.SelectMany(p => p).All(p => p.added.Kept) : bought.Copies.Count == expectCopies);
                int paid = paidCopies.Sum(c => c.Paid);
                bool setsInOrder = bought != null && (kind != LastCall.Bag || bought.Sets.Select(s => s.Info.Code).SequenceEqual(offer.Payload.Split(',')))
                                   && (kind != LastCall.BoxEnd || bought.Sets.All(s => s.Info.Code == offer.Payload));
                Report($"3. {kind} bought (\"{asked}\"): DP {dp0} -> {profile.Dp} (price {price}, refund {refund}), {Spent(sink) - spent0[sink]} under {sink}{(others.Count > 0 ? ", ALSO under " + string.Join(", ", others) : "")}; "
                       + $"{bought?.Packs.Count} packs ({profile.PacksOpened - opened0} opened; sets {string.Join(",", bought?.Sets.Select(s => s.Info.Code) ?? Array.Empty<string>())}), {bought?.Copies.Count} copies; Paid sums to {paid} ({(allKept ? "all kept" : "some sold")})",
                    bought != null && asked.Contains(title) && asked.Contains($"for {price:N0} DP?") && profile.Dp == dp0 - price + refund && Spent(sink) - spent0[sink] == price && others.Count == 0
                    && bought.Packs.Count == packs && bought.Sets.Count == packs && profile.PacksOpened - opened0 == packs && setsInOrder
                    && (packs > 0 || bought.Copies.Count == expectCopies) && (allKept ? paid == price : paid <= price && paid > 0)
                    && paidCopies.All(c => profile.Collection.All.Contains(c)));
                // What came: the packs on the opening screen one at a time (a bag's set named only as it opens), or the copies.
                bool openingShown = _shop.DebugOpeningShown;
                var openingText = _shop.DebugOpeningText();
                int cardsShown = _shop.DebugPack.Count;
                bool firstNamed = bought != null && bought.Sets.Count > 0 ? openingText.Contains(bought.Sets[0].Info.Name) : openingText.Contains("Gus's last call");
                bool laterHidden = kind != LastCall.Bag || bought == null || bought.Sets.Skip(1).All(s => s.Info.Code == bought.Sets[0].Info.Code || !openingText.Contains(s.Info.Name));
                int wantCards = packs > 0 ? bought?.Packs[0].Count ?? -1 : bought?.Copies.Count ?? -1;
                yield return _shop.DebugRevealAll();
                yield return Shot($"4-{kind}-opened");
                int shownPacks = packs > 0 ? 1 : 0;
                for (int i = 0; i < 6 && _shop.DebugLastCallPacksLeft > 0; i++)
                {
                    _shop.DebugNextPack();
                    yield return new WaitForSecondsRealtime(0.2f);
                    shownPacks++;
                }
                Report($"3. {kind}'s opening: shown {openingShown}, {cardsShown} cards (want {wantCards}), \"{openingText.Split('\n').FirstOrDefault(l => l.Length > 0)}\"; first named {firstNamed}, the bag's later sets hidden {laterHidden}; {shownPacks} pack(s) shown of {packs}",
                    openingShown && cardsShown == wantCards && firstNamed && laterHidden && shownPacks == packs && opened0 + packs == profile.PacksOpened);
                _shop.DebugBackToShop();
                yield return new WaitForSecondsRealtime(0.3f);
                var after = _shop.DebugLastCallRow;
                Report($"3. {kind} after the buy: the row's button \"{after?.button}\" ({(after?.enabled == true ? "ON" : "off")}), the offer bought {_campaign.LastCallShown()?.Bought}",
                    after is { } a && a.button == "Bought" && !a.enabled && _campaign.LastCallShown()?.Bought == true);
                // A second buy: refused at the button and at the state, nothing paid.
                int dp2 = profile.Dp;
                _shop.DebugLastCallPress();
                yield return null;
                var ask2 = StripTags(_shop.DebugConfirm);
                var again = _campaign.BuyLastCall(price);
                Report($"3. {kind}: a second buy refused (status \"{_shop.DebugStatus}\", question \"{ask2}\", the state's buy {(again == null ? "null" : "BOUGHT")}), DP {dp2} -> {profile.Dp}",
                    ask2.Length == 0 && again == null && profile.Dp == dp2 && _shop.DebugStatus.Contains("Bought today") && _campaign.LastCallBlocked() == "Bought today");
                if (saturday)
                    Report($"3. the counter's Tournament Packs are untouched by it: {_shop.DebugProductLeft} left (want 5)", _shop.DebugProductLeft == 5);
            }

            // ---- 4. Too little DP: the button off with the reason; a press refused -------------------------------------------
            Fixture(2, 3);
            var poor = Force(LastCall.BoxEnd);
            int dpBefore = profile.Dp;
            if (poor != null) DebugSetDp(profile, poor.Price - 1);
            yield return Visit();
            var row4 = _shop.DebugLastCallRow;
            yield return Shot("5-too-little-dp");
            int dp4 = profile.Dp;
            _shop.DebugLastCallPress();
            yield return null;
            var ask4 = StripTags(_shop.DebugConfirm);
            Report($"4. with {dp4} DP for a {poor?.Price} DP deal: button \"{row4?.button}\" ({(row4?.enabled == true ? "ON" : "off")}), its tooltip \"{row4?.buttonTip}\"; a press: \"{_shop.DebugStatus}\", no question, DP {dp4} -> {profile.Dp}",
                poor != null && row4 is { } r4 && !r4.enabled && r4.button == $"Buy · {poor.Price:N0} DP" && r4.buttonTip == $"Last call is {poor.Price:N0} DP"
                && ask4.Length == 0 && profile.Dp == dp4 && _shop.DebugStatus.Contains($"Last call is {poor.Price:N0} DP"));
            DebugSetDp(profile, Math.Max(dpBefore, 400_000));

            // ---- 4b. A deal whose quote no longer matches its saved price: gone for the day, the saved price on the button ------
            {
                Fixture(2, 3);
                var moved = Force(LastCall.BoxEnd);
                int saved = 0;
                if (moved != null) { moved.Price += 5; saved = moved.Price; }   // the saved line no longer matches today's quote
                yield return Visit();
                var rowM = _shop.DebugLastCallRow;
                var why = _campaign.LastCallBlocked();
                int dpM = profile.Dp, spentM = Spent(Ledger.LastCallPacks);
                yield return Shot("5b-gone-for-today");
                _shop.DebugLastCallPress();
                yield return null;
                var askM = StripTags(_shop.DebugConfirm);
                var buyM = _campaign.BuyLastCall(saved);
                Report($"4b. a saved price of {saved} against today's quote {_campaign.LastCallQuote()}: the engine's reason \"{why}\"; the row \"{rowM?.price}\", button \"{rowM?.button}\" ({(rowM?.enabled == true ? "ON" : "off")}), tooltip \"{rowM?.buttonTip}\"; a press: \"{_shop.DebugStatus}\", no question, the state's buy {(buyM == null ? "refused" : "BOUGHT")}, DP {dpM} -> {profile.Dp}",
                    moved != null && why != null && rowM is { } rm && !rm.enabled && rm.price == $"{saved:N0} DP" && rm.button == $"Buy · {saved:N0} DP" && rm.buttonTip == why
                    && askM.Length == 0 && buyM == null && profile.Dp == dpM && Spent(Ledger.LastCallPacks) == spentM && _shop.DebugStatus.Contains(why));
            }

            // ---- 4c. A 4th identical copy sold on arrival: a binder page holding a card you own 3 identical copies of -------
            {
                Fixture(2, 3);
                var page = Force(LastCall.Binder);
                var parsed = page == null ? null : LastCall.ParseBinder(page.Payload, _cardPack!);
                var lcShop = _campaign.LastCallShop();
                string fixtureNote = "no binder page";
                if (parsed is { } pg && lcShop != null)
                {
                    // Three Raw copies identical to the one the page gives (its printing by the page's year, a shop copy's fixed condition).
                    var (code, rarity) = pg.copies[0];
                    var print = CopyPrints.Shop(code, rarity, pg.year, lcShop.Printings, lcShop.Cards);
                    profile.Collection.Add(code, rarity, 3, CopySource.Shop, 0, print?.SetCode ?? "", print is Printing pr ? lcShop.Printings.DateOf(pr) : "");
                    var probe = profile.Collection.CopiesOf(code).LastOrDefault(c => c.Rarity == rarity);
                    fixtureNote = $"card {code} {rarity}: {(probe == null ? 0 : profile.Collection.Identical(probe) + 1)} identical owned";
                }
                yield return Visit();
                int price = page?.Price ?? 0, dp0 = profile.Dp;
                int refund0 = profile.DpEarned.TryGetValue(Ledger.PackRefund, out var e0) ? e0 : 0, spent0 = Spent(Ledger.LastCallBinder);
                _shop.DebugLastCallPress();
                yield return null;
                _shop.DebugConfirmYes();
                yield return new WaitForSecondsRealtime(0.4f);
                var b4 = _shop.DebugLastCallBought;
                int refunded = (profile.DpEarned.TryGetValue(Ledger.PackRefund, out var e1) ? e1 : 0) - refund0;
                yield return _shop.DebugRevealAll();
                var summary = _shop.DebugSummary;
                var info = _shop.DebugCardInfo;
                var shown = _shop.DebugPack;
                yield return Shot("5c-fourth-copy-sold");
                Report($"4c. a 4th identical copy ({fixtureNote}) on a {price} DP binder page: refund {b4?.Refund} ({refunded} under {Ledger.PackRefund}, at most {price / 2}), DP {dp0} -> {profile.Dp}, {Spent(Ledger.LastCallBinder) - spent0} under {Ledger.LastCallBinder}; "
                       + $"{b4?.Copies.Count} kept of {parsed?.copies.Count}; the view: {shown.Count} cards, {shown.Count(c => !c.kept)} sold, \"{summary}\"",
                    b4 != null && b4.Refund > 0 && refunded == b4.Refund && b4.Refund <= price / 2 && profile.Dp == dp0 - price + b4.Refund && Spent(Ledger.LastCallBinder) - spent0 == price
                    && b4.Copies.Count < (parsed?.copies.Count ?? 0) && shown.Count == parsed?.copies.Count && shown.Count(c => !c.kept) == parsed?.copies.Count - b4.Copies.Count
                    && summary.Contains("sold for") && b4.Copies.Sum(c => c.Paid) < price);
                _shop.DebugBackToShop();
                yield return new WaitForSecondsRealtime(0.2f);
            }

            // ---- 4d. Leaving the opening midway (Back after the first pack; closing the shop): everything already yours, once -----
            foreach (var (kind, how) in new[] { (LastCall.BoxEnd, "back"), (LastCall.Bag, "close") })
            {
                Fixture(2, 3);
                var offer = Force(kind);
                yield return Visit();
                int opened0 = profile.PacksOpened;
                _shop.DebugLastCallPress();
                yield return null;
                _shop.DebugConfirmYes();
                yield return new WaitForSecondsRealtime(0.3f);
                var bm = _shop.DebugLastCallBought;
                int packN = _shop.DebugLastCallPackNumber, left = _shop.DebugLastCallPacksLeft;
                var all = bm?.Packs.SelectMany(p => p).Where(p => p.added.Copy != null).Select(p => p.added.Copy!).ToList() ?? new List<CardCopy>();
                bool inBefore = all.Count > 0 && all.All(c => profile.Collection.All.Contains(c));
                int total1 = profile.Collection.Total, opened1 = profile.PacksOpened;
                if (how == "back") _shop.DebugBackToShop();
                else
                {
                    _shop.Close();
                    yield return null;
                    _campaignScreen.Close();
                    _shop.Open();
                }
                yield return new WaitForSecondsRealtime(0.4f);
                var rowB = _shop.DebugLastCallRow;
                Report($"4d. {kind}, left after pack {packN} with {left} to show ({how}): all {all.Count} kept copies of the {bm?.Packs.Count} packs in the collection at the buy ({inBefore}); after: opening shown {_shop.DebugOpeningShown}, packs to show {_shop.DebugLastCallPacksLeft}, "
                       + $"packs opened {opened0} -> {opened1} -> {profile.PacksOpened}, copies {total1} -> {profile.Collection.Total}; the row \"{rowB?.button}\"{(how == "back" ? $"; status \"{_shop.DebugStatus}\"" : "")}",
                    offer != null && bm != null && packN == 1 && left == bm.Packs.Count - 1 && inBefore && opened1 - opened0 == bm.Packs.Count
                    && !_shop.DebugOpeningShown && _shop.DebugLastCallPacksLeft == 0 && profile.PacksOpened == opened1 && profile.Collection.Total == total1 && rowB?.button == "Bought"
                    && (how != "back" || _shop.DebugStatus.Contains("went straight into your collection")));
            }

            // ---- 5. Reload: bought stays bought; an unbought deal is the same deal ------------------------------------------
            {
                // Bought: today's box end bought, saved, reloaded.
                yield return Visit();
                _shop.DebugLastCallPress();
                yield return null;
                _shop.DebugConfirmYes();
                yield return new WaitForSecondsRealtime(0.3f);
                _shop.DebugBackToShop();
                var boughtOffer = cal.State.LastCall;
                _campaign.Save();
                var copy = Path.Combine(folder, "lastcall-save-bought.txt");
                File.Copy(_campaign.SavePath, copy, overwrite: true);
                bool loaded = _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                yield return Visit();
                var row5 = _shop.DebugLastCallRow;
                int dp5 = profile.Dp;
                var again5 = _campaign.BuyLastCall(boughtOffer?.Price ?? 0);
                Report($"5. after a reload ({loaded}): the deal {cal.State.LastCall?.Kind} {cal.State.LastCall?.Payload} bought {cal.State.LastCall?.Bought}, the row \"{row5?.button}\", a buy refused ({dp5} -> {profile.Dp})",
                    loaded && boughtOffer?.Bought == true && cal.State.LastCall is { } l5 && l5.Bought && l5.Kind == boughtOffer.Kind && l5.Payload == boughtOffer.Payload
                    && row5?.button == "Bought" && again5 == null && profile.Dp == dp5);
                // Unbought: a fresh deal, saved, reloaded: the same kind, payload and price, still buyable.
                Fixture(2, 3);
                var fresh = Force(LastCall.Binder) ?? Force(LastCall.BoxEnd);
                var want = fresh == null ? "" : $"{fresh.Day} {fresh.Kind} {fresh.Payload} {fresh.Price} {fresh.Bought}";
                _campaign.Save();
                var copy2 = Path.Combine(folder, "lastcall-save-unbought.txt");
                File.Copy(_campaign.SavePath, copy2, overwrite: true);
                bool loaded2 = _campaign.DebugLoadSave(copy2);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                var got = cal.State.LastCall is { } l ? $"{l.Day} {l.Kind} {l.Payload} {l.Price} {l.Bought}" : "none";
                yield return Visit();
                var row5b = _shop.DebugLastCallRow;
                Report($"5. an unbought deal after a reload ({loaded2}): \"{got}\" (want \"{want}\"), the row \"{row5b?.button}\" ({(row5b?.enabled == true ? "on" : "OFF")})",
                    loaded2 && fresh != null && got == want && row5b is { } rb && rb.enabled && rb.button == $"Buy · {fresh.Price:N0} DP");

                // The real case: a deal the game chose at the day's start (Close up turns the day; nothing forced), the shop
                // visited at Late, the save reloaded: the same kind, payload and price.
                int day0 = cal.Day;
                _campaign.CloseUp();
                cal = _campaign.Calendar!;
                var chosen = cal.State.LastCall;
                var wantReal = chosen == null ? "none" : $"{chosen.Day} {chosen.Kind} {chosen.Payload} {chosen.Price} {chosen.Bought}";
                cal.State.Spent = 3;
                yield return Visit();
                var rowReal = _shop.DebugLastCallRow;
                _campaign.Save();
                var copy3 = Path.Combine(folder, "lastcall-save-daystart.txt");
                File.Copy(_campaign.SavePath, copy3, overwrite: true);
                bool loaded3 = _campaign.DebugLoadSave(copy3);
                profile = _campaign.Profile!;
                cal = _campaign.Calendar!;
                var gotReal = cal.State.LastCall is { } lr ? $"{lr.Day} {lr.Kind} {lr.Payload} {lr.Price} {lr.Bought}" : "none";
                yield return Visit();
                var rowReal2 = _shop.DebugLastCallRow;
                yield return Shot("5c-day-start-deal");
                Report($"5. the day's own deal: Close up from day {day0} to {cal.Day}, chosen \"{wantReal}\" (row \"{rowReal?.title}\"); after a reload ({loaded3}) \"{gotReal}\", row \"{rowReal2?.title}\" \"{rowReal2?.button}\"",
                    loaded3 && chosen != null && chosen.Day == cal.Day && cal.Day == day0 + 1 && chosen.Kind != LastCallOffer.None && !chosen.Bought && gotReal == wantReal
                    && rowReal != null && rowReal2 is { } rr && rr.title == rowReal.Value.title && rr.button == $"Buy · {chosen.Price:N0} DP");
            }

            // ---- 6. The layout at four window sizes: the row (a long Box end title), nothing over or wrapped --------------
            var sizes = new List<string>();
            bool fits = true;
            Fixture(2, 3);
            Force(LastCall.BoxEnd);
            foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
            {
                Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Visit();
                var over = _shop.DebugListOverflow();
                var rects = _shop.DebugLastCallRects();
                var screen = new Rect(0, 0, Screen.width, Screen.height);
                Rect Of(string what) => rects.FirstOrDefault(x => x.what == what).rect;
                bool Inside(Rect inner, Rect outer) => inner.xMin >= outer.xMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMin >= outer.yMin - 1 && inner.yMax <= outer.yMax + 1;
                bool placed = rects.Count == 6 && rects.All(x => Inside(x.rect, screen)) && rects.Where(x => x.what != "row").All(x => Inside(x.rect, Of("row")))
                              && Of("title").xMax <= Of("price").xMin + 1 && Of("price").xMax <= Of("button").xMin + 1 && Of("line").xMax <= Of("button").xMin + 1 && Of("chip").xMax <= Of("title").xMin + 1;
                sizes.Add($"{Screen.width}x{Screen.height}: {over.Count} row texts over{(over.Count > 0 ? " (" + string.Join("; ", over.Take(3)) + ")" : "")}, row placed {placed}");
                fits &= over.Count == 0 && placed;
                yield return Shot($"6-layout-{w}x{h}");
            }
            Report($"6. at four window sizes the row fits: nothing over or wrapped, inside the screen and its row, no overlaps ({string.Join("; ", sizes)})", fits && sizes.Count == 4);
            // Every set snapshotted before the buys has its price still (the same objects), and today's shelves (built again) agree by code.
            var changed = prices0.Where(p => p.set.Price != p.price).Select(p => $"{p.what} {p.set.Info.Code} {p.price} -> {p.set.Price}").ToList();
            var byCode = prices0.Where(p => p.what != "tournament").GroupBy(p => p.set.Info.Code).ToDictionary(g => g.Key, g => g.First().price);
            var rebuilt = (_campaign.Shelves()?.OnSale ?? (IReadOnlyList<PackSet>)Array.Empty<PackSet>()).Where(x => byCode.TryGetValue(x.Info.Code, out var was) && was != x.Price)
                .Select(x => $"shelf {x.Info.Code} {byCode[x.Info.Code]} -> {x.Price}").ToList();
            Report($"7. no set's price was written: {prices0.Count} prices snapshotted before the buys ({prices0.Count(p => p.what == "tournament")} Tournament), {changed.Count + rebuilt.Count} changed{(changed.Count + rebuilt.Count > 0 ? ": " + string.Join("; ", changed.Concat(rebuilt).Take(4)) : "")}; the purchases' sets {string.Join(",", lastBought?.Sets.Select(x => x.Info.Code) ?? Array.Empty<string>())}",
                prices0.Count > 0 && prices0.Any(p => p.what == "tournament") && changed.Count == 0 && rebuilt.Count == 0);
        }
    }
}
