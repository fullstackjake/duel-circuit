using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

public static partial class Arbitrage
{
    /// <summary>
    /// The Album's loops (JAK-41, JAK-42; docs/dev/ALBUM-NEXT-ECONOMY-2026-11-29.md 8.2, the case and plate rows dropped with them):
    /// A1 every premium cover bought (and worn, switched), then everything sold: exactly 0 back. A2 a keepsake (a Starlight Rare
    /// Gem Mint slab, and a slab that matches Orvel's binder) through every path to DP: sold, Sell spares, graded standard and
    /// express, cracked and graded, staked at Orvel's and lost then claimed off the rail and sold, staked and won, bond-traded
    /// then the take sold, each also with Paid raised by hand (a downgraded build's grading fee): 0 DP back from it, and it's still
    /// owned. A3 an exhaustive search over 1-3 of 14 actions (shop and desk ones beside grant, sell, grade, crack and stake a
    /// keepsake, buy and wear a cover, check stamps), Ledger.Net == Dp - 1000 after every step, 0 DP-positive. A5 300 packs of
    /// one set with the stamps checked after each (and CheckSets) against the same packs unchecked: a delta of exactly 0 DP and
    /// 0 copies; Gus's first ten completed: its keepsake is the only copy added, and selling everything returns the same.
    /// A4 (JAK-45) the Road's 11 keepsakes (road:0..road:10, given by GiveKeepsake: the worst-case Starlight Gem Mint slab at every
    /// rank, a card picked from the data, not the Road's list) on one save, through every sell, stake, trade and desk route, also
    /// with Paid raised by hand: 0 DP back, all 11 still owned and the Road page still full. Returns the loops that fail.
    /// </summary>
    private static int AlbumLoops(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, List<Personality> roster,
        Circuits circuits, Library library, int seed)
    {
        Console.WriteLine("\nThe Album (JAK-41, JAK-42): premium covers, keepsakes on every path to DP, stamps (ALBUM-NEXT-ECONOMY 8.2):");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int bad = 0;
        int none(uint _) => 0;
        var today = new DateTime(2026, 11, 29);
        var covers = CoverCatalog.Load(Path.Combine(root, "campaign", CoverCatalog.FileName));
        var premium = covers.All.Where(c => c.Tier == CoverTier.Premium).ToList();
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck? LoadDeck(string name) { if (!deckFiles.TryGetValue(name, out var f)) return null; var d = Deck.LoadYdk(f); d.Name = name; return d; }
        var unlocks = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), LoadDeck, catalog);
        var s = AlleyTest.Load(cards, root, printings, roster, library);
        int orvel = s.Data.IndexOf("orvels-table");
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        starter.Name = "Starter";
        // The worst-case keepsake card: a Starlight Rare printing worth the most as a Gem Mint slab.
        uint starlight = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any(x => x.Rarity == Rarity.StarlightRare)).Select(c => c.Code)
            .OrderByDescending(c => Pricing.Basis(Rarity.StarlightRare, printings.Commonest(c, 0))).ThenBy(c => c).First();
        string trader = "";

        // The save every Album loop starts from: Orvel's Table open (his binder made), a spare of yours to stake, DP through the ledger.
        string TemplateText()
        {
            var p = AlleyTest.OrvelOpen(starter, cards, printings, library, (uint)seed * 2654435761u + 41, dp: 2_000_000);
            p.Exp = 50_000_000;
            p.Collection.Texts = VersionSetup.Texts;
            foreach (var o in BackAlley.Lineup(p, s.Data, orvel, s.Ctx)) Ante.Binder(p, o.Binder, s.Ctx);
            AlleyTest.SpareFor(p, s, 0.5);
            return AlleyTest.SaveText(p);
        }
        var template = TemplateText();
        Profile Fresh() => AlleyTest.FromText(template, printings, cards);
        int Liquidate(Profile p)
        {
            if (p.AnteLive != null) Ante.SettleAbandoned(p, s.Ctx);
            foreach (var c in GradingDesk.AtDesk(p).ToList()) { for (int d = 0; d < GradingDesk.Turnaround; d++) p.NoteResult("arb", 0); GradingDesk.Collect(p, c); }
            int got = 0;
            foreach (var c in p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk).ToList()) got += SellDesk.Sell(p, c, none);
            return got;
        }
        // The net DP a run moved (earned minus spent since the template), liquidation included.
        int Net(Profile p) => Ledger.Net(p);
        int baseNet;
        {
            var p0 = Fresh();
            int n0 = Net(p0);
            Liquidate(p0);
            baseNet = Net(p0) - n0;
        }

        // ---- A1. Premium covers -> liquidate --------------------------------------------------------------------------------
        // The five LINES covers first, as before (29,500); the capsule's sixth (Gus's Back Room, needs: capsule-level 4) is refused
        // below level 4, then bought at level 4 (34,500 in all); everything sold: exactly 0 back.
        {
            var p = Fresh();
            p.Capsule.LevelOpen = 0;
            var open5 = premium.Where(c => c.NeedsCapsuleLevel == 0).ToList();
            var gated = premium.Where(c => c.NeedsCapsuleLevel > 0).ToList();
            int n0 = Net(p), spent0 = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover);
            foreach (var c in premium) AlbumCovers.BuyCover(p, covers, c.Id);   // the gated one is refused here
            int spentFive = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover) - spent0;
            int ownedFive = p.CoversBought.Count;
            bool gatedRefused = gated.All(c => !AlbumCovers.Owns(p, covers, c.Id) && AlbumCovers.CoverBlocked(p, covers, c.Id) == AlbumCovers.RefuseNotListed);
            p.Capsule.LevelOpen = 4;
            foreach (var c in gated) AlbumCovers.BuyCover(p, covers, c.Id);
            foreach (var c in premium.Append(covers.Default)) AlbumCovers.WearCover(p, covers, c.Id);
            foreach (var c in premium) AlbumCovers.BuyCover(p, covers, c.Id); // again: refused
            int spent = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover) - spent0;
            Liquidate(p);
            int back = Net(p) - n0 + spent - baseNet;
            bool ok = spentFive == open5.Sum(c => c.Price) && spentFive == 29500 && ownedFive == 5 && gated.Count == 1 && gatedRefused
                      && spent == premium.Sum(c => c.Price) && spent == 34500 && back == 0 && p.CoversBought.Count == 6 && !p.DpEarned.Keys.Any(k => k.StartsWith("album"));
            if (!ok) bad++;
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} A1 every premium cover bought once (a second buy refused), worn and switched, then sell everything: the five for {spentFive:N0} "
                              + $"(29,500), the capsule's sixth refused below level 4 ({gatedRefused}) and bought at 4: {back:N0} back for {spent:N0} (exactly 0 on 34,500)");
        }

        // ---- A2. A keepsake on every path to DP ------------------------------------------------------------------------------
        // Each try runs on a fresh save with the keepsake granted; its DP back is the run's net over the template's own liquidation.
        CardCopy Grant(Profile p) => unlocks.GiveKeepsake(p, starlight, Rarity.StarlightRare, 10, Keepsakes.GusAlbum)!;
        // A keepsake that matches Orvel's binder (a stake he'd take, were it not a keepsake), flagged by hand.
        CardCopy OrvelMatch(Profile p)
        {
            var c = AlleyTest.SpareFor(p, s, 1.0);
            p.Collection.Remove(c);
            c.Keepsake = "road:7";
            p.Collection.Insert(c);
            return c;
        }
        // The bond trade: a character with two or more offers; the keepsake is the dearer offer's card, the take the cheaper.
        CardCopy TradeKeepsake(Profile p, out uint take)
        {
            if (trader.Length == 0)
                trader = roster.Select(r => r.Id).Where(id => id != "kit" && unlocks.DeckCards(id).Count > 0).OrderBy(id => id, StringComparer.Ordinal)
                    .First(id => { p.Unlocks.Add("bondtrade:" + id); var n = unlocks.TradeOffers(p, id).Count; p.Unlocks.Remove("bondtrade:" + id); return n >= 2; });
            p.Unlocks.Add("bondtrade:" + trader);
            var offers = unlocks.TradeOffers(p, trader);
            take = offers.Last();
            var c = p.Collection.NewCopy(offers.First(), Rarity.UltraRare, CopySource.Reward);
            c.Keepsake = "road:8";
            p.Collection.Insert(c);
            return c;
        }
        var tries = new List<(string what, Func<Profile, CardCopy> act)>
        {
            ("sell", p => { var k = Grant(p); SellDesk.Sell(p, k, none); return k; }),
            ("sell spares", p => { var k = Grant(p); SellDesk.SellSpares(p, p.Collection.Spares(none, new HashSet<int>()).Append(k).ToList()); return k; }),
            ("grade standard", p => { var k = Grant(p); GradingDesk.Submit(p, k, false, none); return k; }),
            ("grade express", p => { var k = Grant(p); GradingDesk.Submit(p, k, true, none); SellDesk.Sell(p, k, none); return k; }),
            ("crack and grade", p => { var k = Grant(p); GradingDesk.Crack(p, k); GradingDesk.Submit(p, k, true, none); SellDesk.Sell(p, k, none); return k; }),
            ("stake at Orvel's and lose, claim off the rail, sell", p =>
            {
                var k = OrvelMatch(p);
                if (AlleyTest.OrvelDuel(p, s, k, 1)?.Ante?.Railed is RailEntry e && Ante.BuyBack(p, e)) SellDesk.Sell(p, e.Copy, none);
                return k;
            }),
            ("stake at Orvel's and win", p => { var k = OrvelMatch(p); AlleyTest.OrvelDuel(p, s, k, 0); return k; }),
            ("bond trade, then sell what came", p =>
            {
                var k = TradeKeepsake(p, out var take);
                if (unlocks.Trade(p, trader, take, k, none, out _) is Grant g && g.Copy != null) SellDesk.Sell(p, g.Copy, none);
                return k;
            }),
        };
        var keepsakeRows = new List<string>();
        int keepsakeBad = 0;
        foreach (bool paidByHand in new[] { false, true })
            foreach (var (what, act) in tries)
            {
                var p = Fresh();
                int n0 = Net(p);
                CardCopy k;
                if (paidByHand)
                {
                    // Paid raised by hand (5,000: a fee or a buy-back from an older build): the flag still holds.
                    var flagged = what.StartsWith("stake") ? OrvelMatch(p) : what.StartsWith("bond") ? TradeKeepsake(p, out _) : Grant(p);
                    flagged.Paid = 5000;
                    k = RunOn(p, what, flagged);
                }
                else k = act(p);
                Liquidate(p);
                int back = Net(p) - n0 - baseNet;
                bool kept = p.Collection.All.Any(c => c.Id == k.Id && c.IsKeepsake);
                if (back != 0 || !kept) keepsakeBad++;
                keepsakeRows.Add($"{what}{(paidByHand ? " (Paid 5,000)" : "")} {back:+#,0;-#,0;0}{(kept ? "" : " GONE")}");
            }
        // The try's action on a given keepsake (for the Paid-by-hand runs).
        CardCopy RunOn(Profile p, string what, CardCopy k)
        {
            switch (what)
            {
                case "sell": SellDesk.Sell(p, k, none); break;
                case "sell spares": SellDesk.SellSpares(p, p.Collection.Spares(none, new HashSet<int>()).Append(k).ToList()); break;
                case "grade standard": GradingDesk.Submit(p, k, false, none); break;
                case "grade express": GradingDesk.Submit(p, k, true, none); SellDesk.Sell(p, k, none); break;
                case "crack and grade": GradingDesk.Crack(p, k); GradingDesk.Submit(p, k, true, none); SellDesk.Sell(p, k, none); break;
                case "stake at Orvel's and lose, claim off the rail, sell":
                    if (AlleyTest.OrvelDuel(p, s, k, 1)?.Ante?.Railed is RailEntry e && Ante.BuyBack(p, e)) SellDesk.Sell(p, e.Copy, none);
                    break;
                case "stake at Orvel's and win": AlleyTest.OrvelDuel(p, s, k, 0); break;
                default:
                    var offers = unlocks.TradeOffers(p, trader);
                    if (unlocks.Trade(p, trader, offers.Last(), k, none, out _) is Grant g && g.Copy != null) SellDesk.Sell(p, g.Copy, none);
                    break;
            }
            return k;
        }
        if (keepsakeBad > 0) bad++;
        Console.WriteLine($"  {(keepsakeBad == 0 ? "ok  " : "FAIL")} A2 a keepsake (a Starlight Gem Mint slab worth {(Fresh() is var vp ? vp.Collection.Value(Grant(vp)) : 0):N0}; a slab matching Orvel's binder; a bond-trade card) "
                          + $"on every path to DP, {keepsakeRows.Count} tries: 0 DP back and still owned in each ({string.Join(", ", keepsakeRows)})");

        // ---- A3. The exhaustive search with the Album's actions ---------------------------------------------------------------
        var best = catalog.Sets.Where(x => x.Price > 0).OrderByDescending(x => x.Pool.Values.Sum(v => v.Count)).First();
        CardCopy? K(Profile p) => p.Collection.All.FirstOrDefault(c => c.IsKeepsake);
        var actions = new List<(string name, Action<Profile> act)>
        {
            ("booster", p => { if (p.Spend(best.Sink, best.Price)) p.OpenPack(best, new Random(p.DpSpent.Values.Sum()), out _); }),
            ("grade best", p => { var c = p.Collection.All.Where(x => !x.AtDesk && !x.IsKeepsake).OrderByDescending(x => p.Collection.Value(x)).FirstOrDefault(); if (c != null) GradingDesk.Submit(p, c, true, none); }),
            ("crack+regrade", p => { var c = p.Collection.All.FirstOrDefault(x => x.IsSlab && !x.IsKeepsake); if (c != null) { GradingDesk.Crack(p, c); GradingDesk.Submit(p, c, true, none); } }),
            ("sell best", p => { var c = p.Collection.All.Where(x => x.Paid > 0 && !x.AtDesk).OrderByDescending(x => p.Collection.SellPrice(x)).FirstOrDefault(); if (c != null) SellDesk.Sell(p, c, none); }),
            ("sell spares", p => SellDesk.SellSpares(p, p.Collection.Spares(none, new HashSet<int>()))),
            ("wait 5 duels", p => { for (int d = 0; d < 5; d++) p.NoteResult("arb", 0); }),
            ("grant keepsake", p => Grant(p)),
            ("sell keepsake", p => { if (K(p) is CardCopy k) { k.Paid = Math.Max(k.Paid, 5000); SellDesk.Sell(p, k, none); } }),
            ("grade keepsake", p => { if (K(p) is CardCopy k) GradingDesk.Submit(p, k, true, none); }),
            ("crack keepsake", p => { if (K(p) is CardCopy k) { GradingDesk.Crack(p, k); GradingDesk.Submit(p, k, false, none); } }),
            ("stake keepsake", p => { var k = K(p) ?? OrvelMatch(p); AlleyTest.OrvelDuel(p, s, k, 1); }),
            ("buy cover", p => { var c = premium.FirstOrDefault(x => !p.CoversBought.Contains(x.Id)); if (c != null) AlbumCovers.BuyCover(p, covers, c.Id); }),
            ("wear cover", p => AlbumCovers.WearCover(p, covers, p.CoverWorn.Length > 0 ? covers.Default.Id : premium[0].Id)),
            ("check stamps", p => { unlocks.CheckSets(p); AlbumStamps.Check(p, null, catalog, today); }),
        };
        int seqCount = 0, positives = 0, unbalanced = 0;
        double bestRatio = 0;
        string bestSeq = "";
        foreach (var len in new[] { 1, 2, 3 })
            foreach (var seq in Sequences(actions.Count, len))
            {
                var p = Fresh();
                int n0 = Net(p), spent0 = p.DpSpent.Values.Sum();
                foreach (var i in seq)
                {
                    actions[i].act(p);
                    if (p.AnteLive == null && Ledger.Net(p) != p.Dp - Profile.StartingDp) unbalanced++;
                }
                Liquidate(p);
                if (Ledger.Net(p) != p.Dp - Profile.StartingDp) unbalanced++;
                int spent = p.DpSpent.Values.Sum() - spent0;
                int net = Net(p) - n0 - baseNet;
                seqCount++;
                if (net > 0) positives++;
                if (spent > 0 && (spent + net) / (double)spent > bestRatio) { bestRatio = (spent + net) / (double)spent; bestSeq = string.Join(" > ", seq.Select(i => actions[i].name)); }
            }
        bool searchOk = positives == 0 && unbalanced == 0 && seqCount == actions.Count + actions.Count * actions.Count + actions.Count * actions.Count * actions.Count;
        if (!searchOk) bad++;
        Console.WriteLine($"  {(searchOk ? "ok  " : "FAIL")} A3 the Album's own search (Orvel's Table open, the ledger checked after every step): every sequence of 1-3 of {actions.Count} actions (the Album's 8 among them), then sell all: {seqCount} sequences, {positives} DP-positive, "
                          + $"{unbalanced} steps where Ledger.Net != Dp - 1,000; best {bestRatio:P1} back ({bestSeq})");

        // ---- A4. The Road's 11 keepsakes on every path to DP (JAK-45) ---------------------------------------------------------
        {
            if (trader.Length == 0) TradeKeepsake(Fresh(), out _);
            var routes = new (string what, Action<Profile, CardCopy> act)[]
            {
                ("sell", (p, k) => SellDesk.Sell(p, k, none)),
                ("grade standard", (p, k) => GradingDesk.Submit(p, k, false, none)),
                ("grade express, sell", (p, k) => { GradingDesk.Submit(p, k, true, none); SellDesk.Sell(p, k, none); }),
                ("crack and grade, sell", (p, k) => { GradingDesk.Crack(p, k); GradingDesk.Submit(p, k, true, none); SellDesk.Sell(p, k, none); }),
                ("stake at Orvel's and lose, claim, sell", (p, k) => { if (AlleyTest.OrvelDuel(p, s, k, 1)?.Ante?.Railed is RailEntry e && Ante.BuyBack(p, e)) SellDesk.Sell(p, e.Copy, none); }),
                ("stake at Orvel's and win", (p, k) => AlleyTest.OrvelDuel(p, s, k, 0)),
                ("bond trade, sell what came", (p, k) =>
                {
                    p.Unlocks.Add("bondtrade:" + trader);
                    if (unlocks.Trade(p, trader, unlocks.TradeOffers(p, trader).Last(), k, none, out _) is Grant g && g.Copy != null) SellDesk.Sell(p, g.Copy, none);
                }),
            };
            var roadRows = new List<string>();
            int roadBad = 0;
            foreach (bool paidByHand in new[] { false, true })
                foreach (var (what, act) in routes.Append(("sell spares", (Action<Profile, CardCopy>)((_, _) => { }))))
                {
                    var p = Fresh();
                    int n0 = Net(p);
                    var road = Enumerable.Range(0, Keepsakes.RoadRanks).Select(r => unlocks.GiveKeepsake(p, starlight, Rarity.StarlightRare, 10, AlbumRoad.KeepsakeId(r))!).ToList();
                    if (paidByHand) foreach (var k in road) k.Paid = 5000;
                    if (what == "sell spares") SellDesk.SellSpares(p, p.Collection.Spares(none, new HashSet<int>()).Concat(road).Distinct().ToList());
                    else foreach (var k in road) act(p, k);
                    Liquidate(p);
                    int back = Net(p) - n0 - baseNet;
                    bool kept = road.All(k => p.Collection.All.Any(c => c.Id == k.Id && c.Keepsake == k.Keepsake)) && AlbumRoad.Filled(p) == Keepsakes.RoadRanks;
                    if (back != 0 || !kept) roadBad++;
                    roadRows.Add($"{what}{(paidByHand ? " (Paid 5,000)" : "")} {back:+#,0;-#,0;0}{(kept ? "" : " MOVED")}");
                }
            if (roadBad > 0) bad++;
            Console.WriteLine($"  {(roadBad == 0 ? "ok  " : "FAIL")} A4 the Road's 11 keepsakes (road:0..road:10, each a Starlight Gem Mint slab) on one save, every sell, stake, trade and desk route, "
                              + $"{roadRows.Count} tries: 0 DP back, all 11 still owned and the page full in each ({string.Join(", ", roadRows)})");
        }

        // ---- A5. Stamps (and Gus's first ten) pay nothing that sells ------------------------------------------------------
        {
            var set = catalog.Sets.Where(x => x.Price > 0).OrderBy(x => x.Info.Date, StringComparer.Ordinal).First();
            (int net, int copies, int stamps, int keepsakes) Run(bool album)
            {
                var p = Fresh();
                int n0 = Net(p), c0 = p.Collection.Total;
                for (int i = 0; i < 300; i++)
                {
                    if (p.Spend(set.Sink, set.Price)) p.OpenPack(set, new Random(seed + i), out _);
                    unlocks.CheckSets(p);
                    if (album) AlbumStamps.Check(p, Arbitrage.Index(p, cards, printings, catalog, i), catalog, today);
                }
                int copies = p.Collection.Total - c0;
                Liquidate(p);
                return (Net(p) - n0, copies, p.Stamps.Count, p.Collection.All.Count(c => c.IsKeepsake));
            }
            var off = Run(false);
            var on = Run(true);
            // Gus's first ten, completed by hand: the keepsake is the one copy added, and liquidating returns the same.
            var g0 = Fresh();
            int gn0 = Net(g0), gc0 = g0.Collection.Total;
            foreach (var x in Keepsakes.GusTen(catalog)) g0.SetsDone[x.Info.Code] = 0;
            unlocks.CheckSets(g0);
            var gusStamps = AlbumStamps.Check(g0, null, catalog, today);
            int gusAdded = g0.Collection.Total - gc0;
            Liquidate(g0);
            int gusBack = Net(g0) - gn0 - baseNet;
            bool ok = on.net == off.net && on.copies == off.copies && on.stamps > 0 && off.stamps == 0 && on.keepsakes == 0
                      && gusAdded == 1 && gusBack == 0 && g0.Collection.All.Count(c => c.IsKeepsake) == 1 && gusStamps.Contains(AlbumStamps.GusLastPage);
            if (!ok) bad++;
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} A5 300 packs of {set.Info.Code} with the stamps checked after each ({on.stamps} recorded) vs unchecked: {on.net - off.net:+#,0;-#,0;0} DP and "
                              + $"{on.copies - off.copies:+#,0;-#,0;0} copies (exactly 0); Gus's first ten completed: {gusAdded} copy added (the keepsake), {gusBack:+#,0;-#,0;0} DP back");
        }
        Console.WriteLine($"    (the Album's loops: {timer.Elapsed.TotalSeconds:0} s)");
        return bad;
    }

    /// <summary>The Album's index for A5's master-set check, every 50 packs (Build per pack would dominate the run); null between.</summary>
    private static AlbumIndex? Index(Profile p, ICardDataProvider cards, PrintingIndex printings, PackCatalog catalog, int pack) =>
        pack % 50 == 49 ? AlbumIndex.Build(p, cards, printings, catalog, null, 9999, new HashSet<int>(), _ => 0) : null;
}
