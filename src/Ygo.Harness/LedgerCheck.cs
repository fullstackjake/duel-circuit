using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// `--campaign-test`'s DP ledger checks (plan step 11): a scripted mix of every way DP moves, then
/// sum(DpEarned) - sum(DpSpent) == Dp - StartingDp, each source and sink named as <see cref="Ledger"/> says, and the
/// "earned"/"spent" lines round-trip a save (with a bought Ban Pass refunded at load).
/// </summary>
public static class LedgerCheck
{
    /// <summary>JAK-153: the only capsule.* keys a save may have earned are the mode's three sources (round pay, the finish, the deposit back).</summary>
    internal static bool CapsuleEarnedOnlySources(Profile p) => p.DpEarned.Keys.Where(k => k.StartsWith("capsule", StringComparison.Ordinal))
        .All(k => k == Ledger.CapsuleRound || k == Ledger.CapsuleFinish || k == Ledger.CapsuleDepositBack);

    public static int Run(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, List<Personality> roster,
        Circuits circuits, Library library, GuestList guests, Deck starter)
    {
        int failures = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) failures++;
        }
        Console.WriteLine("\nThe DP ledger:");
        var p = Profile.New(starter, cards, printings);
        p.Collection.Salt = 20261101;
        p.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        int none(uint _) => 0;
        var rng = new Random(11);
        bool Balanced() => Ledger.Net(p) == p.Dp - Profile.StartingDp;

        // Duels of every kind: a loss, a circuit cleared (prize, level-ups), a Tag Cup match, a guest's first win.
        circuits.Record(p, 0, 0, 1);
        for (int m = 0; m < circuits.All[0].Matches.Count; m++) circuits.Record(p, 0, m, 0);
        circuits.Record(p, 0, 0, 2);
        if (circuits.TagCups.Count > 0) { circuits.RecordTag(p, 0, 0, 1); circuits.RecordTag(p, 0, 0, 0, loaner: true); }
        if (guests.All.Count > 0) { GuestList.Record(p, circuits, guests.All[0], false, 0); GuestList.Record(p, circuits, guests.All[0], false, 1); }
        bool duelsOk = Balanced();
        // The Career (docs/dev/CAREER-SPEC-2026-12-01.md 7.1): one counted win that earns a first-time (Heavy Hitter), a repeat
        // (Spotless, first earned in an earlier duel) and a tier (Trapsmith I, from 49 traps), then one back-fill of the save
        // made old (ten duelists beaten before the Career kept a record: Victor I and Well Met I).
        {
            var careerData = Accomplishments.Load(Path.Combine(root, "campaign"));
            p.Career.Earned["spotless"] = new AccRecord { Id = "spotless", Times = 1, First = "2026-12-01" };
            p.Career.Totals["traps"] = 49;
            var tally = new DuelTally(cards, 0) { FirstPlayer = 0, Turns = 8, Winner = 0, BiggestHit = 3000 };
            var stats = new DuelStats(tally, cards) { Traps = 1, LowestLpDamage = 8000 };
            var win = circuits.Record(p, 0, 0, 0);
            var counted = careerData.AfterDuel(p, stats, new Ygo.Engine.Campaign.DuelContext { Mode = CareerMode.Circuit, Winner = 0, Reward = win, Opponent = "vera", DeckName = "mix" });
            var oldIds = Enumerable.Range(0, 10).Select(i => $"ledger-old-{i}").ToList();
            foreach (var id in oldIds) p.Wins[id] = 1;
            p.Career.BackfillDone = false;
            var filled = careerData.Backfill(p);
            foreach (var id in oldIds) p.Wins.Remove(id);
            Check($"the Career: one AfterDuel pays {Ledger.AccomplishDuel} {counted.FirstDp}, {Ledger.AccomplishRepeat} {counted.RepeatDp}, {Ledger.AccomplishCareer} {counted.CareerDp}; "
                  + $"one Backfill pays {Ledger.AccomplishBackfill} {filled.BackfillDp}; the ledger balances",
                counted.FirstDp > 0 && counted.RepeatDp > 0 && counted.CareerDp > 0 && filled.BackfillDp > 0 && Balanced());
        }
        // Money for the shopping (a check's grant, in the ledger as "debug").
        p.Earn(Ledger.Debug, 200000);

        // Shopping: boosters, a selection pack, a booster box, a token, recipe packs, a recipe outright, Make it yours, a structure deck.
        var set = catalog.Sets.First(s => s.Price > 0);
        for (int i = 0; i < 4; i++) if (p.Spend(set.Sink, set.Price)) p.OpenPack(set, rng, out _);
        var recipe = Deck.LoadYdk(Path.Combine(root, "decks", "history", "mitsurugi.ydk"));
        recipe.Name = "mitsurugi";
        var selection = SelectionPacks.Build("mitsurugi", "SP-mitsurugi", recipe.Main.Select(c => Banlist.BaseCode(c, cards)), p, 2026, printings, cards);
        if (p.Spend(selection.Sink, selection.Price)) p.OpenPack(selection, rng, out _);
        // A booster box (SHOP-REWORK-SPEC section 4): its own sink, its refunds with the packs'.
        BoosterBox.Open(p, set, ShopPrices.Box(set), rng);
        DpServices.BuyToken(p);
        for (int i = 0; i < 2; i++) RecipeShop.OpenPack(recipe, p, Banlist.None, 2026, printings, cards, rng, 450);
        RecipeShop.Complete(recipe, p, Banlist.None, 2026, printings, cards, 450);
        var other = Deck.LoadYdk(Path.Combine(root, "decks", "history", "goat-control.ydk"));
        RecipeShop.Complete(other, p, Banlist.None, 9999, printings, cards, 300, Ledger.MakeItYours);
        var structureFile = Directory.GetFiles(Path.Combine(root, "decks", "structure"), "*.ydk").OrderBy(f => f).First();
        p.BuyStructureDeck(Deck.LoadYdk(structureFile), 1500, cards);
        p.BuyStructureDeck(Deck.LoadYdk(structureFile), 1500, cards); // the second one's copies are 4th copies: a refund
        bool shopOk = Balanced();

        // The grade economy: grade, sell, the used market, a special order.
        var paidCopy = p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk).OrderByDescending(c => p.Collection.Value(c)).First();
        GradingDesk.Submit(p, paidCopy, express: true, none);
        SellDesk.Sell(p, paidCopy, none);
        foreach (var c in p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk).Take(5).ToList()) SellDesk.Sell(p, c, none);
        var poolCodes = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Length > 1).Take(300).Select(c => c.Code).ToList();
        foreach (var l in UsedMarket.Listings(p, poolCodes, 2026, printings, cards).Where(l => UsedMarket.Blocked(p, l) == null).Take(3).ToList()) UsedMarket.Buy(p, l);
        var orderCard = poolCodes.First(c => UsedMarket.Orderable(c, printings, cards).Count > 0);
        UsedMarket.Order(p, orderCard, UsedMarket.Orderable(orderCard, printings, cards).Last(), 2026, printings, cards);
        bool gradeOk = Balanced();

        // The Library: a cup cleared, a final round, a mat, a plate, a Locals bracket played to its end.
        p.LibraryOpen = true;
        for (int m = 0; m < library.Cups[0].Matches.Count; m++) library.Record(p, 0, m, 0, loaner: false, built: true, deck: "my-goat");
        library.Record(p, 0, 0, 1, loaner: false, built: true);
        library.Record(p, 0, 0, 0, loaner: false, built: true, deck: "my-goat");
        if (library.Rounds.Count > 0) { library.RecordFinal(p, 0, 1, "my-goat"); library.RecordFinal(p, 0, 0, "my-goat"); }
        Cosmetics.BuyMat(p, library, 0);
        Cosmetics.Engrave(p, library, 0, "my-goat", "My Goat");
        // The Album's premium covers (JAK-41, ALBUM-NEXT-ECONOMY 8.1 checks 1-4): the first one bought once (album.cover), bought
        // again refused, worn and switched for free; a save without LibraryOpen can't buy one. Nothing ever earns album.*.
        var covers = CoverCatalog.Load(Path.Combine(root, "campaign", CoverCatalog.FileName));
        var cover1 = covers.All.First(c => c.Tier == CoverTier.Premium);
        int coverSpent0 = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover);
        bool coverBought = AlbumCovers.BuyCover(p, covers, cover1.Id) && Balanced();
        int coverPaid = p.DpSpent.GetValueOrDefault(Ledger.AlbumCover) - coverSpent0;
        var afterCover = (p.Dp, Ledger.Net(p), p.DpSpent.Count, p.DpEarned.Count);
        bool coverOnce = !AlbumCovers.BuyCover(p, covers, cover1.Id) && AlbumCovers.WearCover(p, covers, covers.Default.Id) == null
                         && AlbumCovers.WearCover(p, covers, cover1.Id) == null && AlbumCovers.WearCover(p, covers, covers.Default.Id) == null
                         && (p.Dp, Ledger.Net(p), p.DpSpent.Count, p.DpEarned.Count) == afterCover;
        var noLibrary = new Profile();
        noLibrary.Earn(Ledger.Debug, 50000);
        bool coverGated = !AlbumCovers.BuyCover(noLibrary, covers, cover1.Id) && noLibrary.Dp == Profile.StartingDp + 50000 && !noLibrary.DpSpent.ContainsKey(Ledger.AlbumCover);
        Check($"the Album's covers: {cover1.Name} pays {coverPaid:N0} once to {Ledger.AlbumCover} (the ledger balances), buying it again and wearing or switching covers move nothing, "
              + "and a save without the Library open can't buy one",
            coverBought && coverPaid == cover1.Price && coverOnce && coverGated && AlbumCovers.Worn(p, covers) == covers.Default);
        var ratings = DeckRatings.Load(Path.Combine(root, "campaign", DeckRatings.FileName));
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var prizes = new PrizePacks(cards, printings, name => deckFiles.TryGetValue(name, out var f) ? Deck.LoadYdk(f) : null);
        var b = Brackets.EnterLocals(p, library, 0, ratings, "goat-control");
        if (b != null)
        {
            // Win the first match, lose the next: a placement paid at the loss.
            for (int r = 0; r < 2 && !b.Done && b.YourMatch() >= 0; r++) { Brackets.StartYours(b); Brackets.RecordYours(p, library, b, r == 0 ? 0 : 1, loaner: false); }
            Brackets.SkipToEnd(b);
            Brackets.Finish(p, library, b, prizes);
        }
        bool libraryOk = Balanced();

        // The Champion's Ladder (docs/dev/CHAMPIONS-LADDER-SPEC-2026-11-06.md section 5), on a save of its own past the final (so the
        // mix above stays where it is): a loss, a draw, the climb to the top, a rematch. Its lines are "ladder", "ladder.loss" and
        // "ladder.prize", and nothing else moves.
        var ladder = Ladder.Load(Path.Combine(root, "campaign", Ladder.FileName), roster, deckFiles.ContainsKey);
        var ladderSources = new[] { Ledger.Ladder, Ledger.Loss(Ledger.Ladder), Ledger.Prize(Ledger.Ladder) };
        var lp = new Profile { Exp = p.Exp };
        foreach (var r in Enumerable.Range(0, library.Rounds.Count)) lp.LibraryWins[library.FinalKey(r)] = 1;
        if (ladder.Opener != null) lp.Wins[ladder.Opener.Id] = 1;
        if (ladder.Rungs.Count > 0) { ladder.Record(lp, lp.Ladder, library, ladder.Rungs[0], 1); ladder.Record(lp, lp.Ladder, library, ladder.Rungs[0], 2); }
        for (int guard = 0; guard < 100 && ladder.Next(lp, lp.Ladder, library) is LadderSeat next; guard++) ladder.Record(lp, lp.Ladder, library, next, 0);
        if (ladder.Rungs.Count > 0) ladder.Record(lp, lp.Ladder, library, ladder.Rungs[0], 0);
        var ladderOther = lp.DpEarned.Keys.Where(k => !ladderSources.Contains(k) && k != Ledger.LevelUp).Concat(lp.DpSpent.Keys).ToList();
        Check($"the Champion's Ladder pays under {string.Join(", ", ladderSources.Select(k => $"{k} {lp.DpEarned.GetValueOrDefault(k):N0}"))} (level-ups "
              + $"{lp.DpEarned.GetValueOrDefault(Ledger.LevelUp):N0}), spends nothing, and balances" + (ladderOther.Count > 0 ? $"; other lines: {string.Join(", ", ladderOther)}" : ""),
            ladder.HoldsTop(lp.Ladder) && ladderSources.All(lp.DpEarned.ContainsKey) && ladderOther.Count == 0 && Ledger.Net(lp) == lp.Dp - Profile.StartingDp);

        // The Back Alley (ALLEY-SPEC check 12): the cup cleared above opens it. Stakes held at a duel's start leave Dp with no
        // line, so mid-duel the ledger reconciles against Dp + held; settled, against Dp alone. One of each ending.
        var alley = AlleyTest.Load(cards, root, printings, roster, library);
        int dumpster = alley.Data.IndexOf("dumpster-row");
        bool opened = BackAlley.Open(p, library);
        bool heldOk = true;
        foreach (var (winner, turns, first) in new[] { (0, 12, 0), (1, 12, 0), (2, 41, 1), (1, 1, 1), (0, 9, 1) })
        {
            AlleyTest.Duel(p, alley, dumpster, winner, turns, first);
            heldOk &= Balanced();
        }
        var quitSeat = BackAlley.Lineup(p, alley.Data, dumpster, alley.Ctx).First(o => o.Seat == BackAlley.NextSeat(p, alley.Data, dumpster));
        var held = Ante.Hold(p, alley.Data, dumpster, quitSeat, null, none, alley.Ctx);
        heldOk &= held != null && held.Held > 0 && !Balanced() && Ledger.Net(p) == p.Dp + held.Held - Profile.StartingDp;
        Ante.SettleAbandoned(p, alley.Ctx);
        bool alleyOk = opened && heldOk && Balanced();

        // Phase B: Orvel's Table (a card staked and lost, then claimed off Moth's rail), the van's shelf and used tab, a 4th
        // copy of another version bought at the van (kept beside your three: Owned 4, 0 DP, nothing displaced), and a 4th
        // identical copy refused ("You have 3 of this exact copy."). The ledger balances after each.
        foreach (var id in new[] { "dumpster-row", "basement", "black-market" })
        {
            if (!p.AlleyTables.TryGetValue(id, out var st)) p.AlleyTables[id] = st = new AlleyTableState();
            st.Cleared = true;
        }
        var spare = AlleyTest.SpareFor(p, alley, 0.5);
        var lostAtOrvel = AlleyTest.OrvelDuel(p, alley, spare, 1);
        bool vanOk = lostAtOrvel?.Ante?.Railed is RailEntry railed && Balanced() && Ante.BuyBack(p, railed) && Balanced();
        var packs = alley.Packs;
        var shelfBuy = MothsVan.Shelf(p, packs, alley.Ctx).First(l => MothsVan.Blocked(p, l) == null);
        vanOk &= MothsVan.Buy(p, shelfBuy, shelf: true) == 0 && Balanced();
        var fourth = MothsVan.Used(p, packs, alley.Ctx).Where(l => !l.Sold && !l.Copy.IsSlab && l.Copy.Grade >= 5 && p.Collection.Owned(l.Copy.Code) == 0).OrderByDescending(l => l.Price).First();
        for (int i = 0; i < Collection.DeckCopies; i++)
        {
            var worn = p.Collection.NewCopy(fourth.Copy.Code, fourth.Copy.Rarity, CopySource.Shop);
            worn.Grade = 1;
            worn.Paid = 400;
            p.Spend(Ledger.Order, 400);
            p.Collection.Insert(worn);
        }
        int alleyRefund0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyRefund), vanDp0 = p.Dp;
        bool vanKept = MothsVan.Buy(p, fourth, shelf: false) == 0 && p.Collection.Owned(fourth.Copy.Code) == Collection.DeckCopies + 1
                       && p.Dp == vanDp0 - fourth.Price && p.DpEarned.GetValueOrDefault(Ledger.AlleyRefund) == alleyRefund0 && Balanced();
        // A 4th identical copy: three copies the same version as another Raw listing (rarity, printing, text, condition word).
        var twin = MothsVan.Used(p, packs, alley.Ctx).Where(l => !l.Sold && !l.Copy.IsSlab && p.Collection.Owned(l.Copy.Code) == 0).OrderByDescending(l => l.Price).First();
        for (int i = 0; i < Collection.IdenticalCopies; i++)
        {
            var alike = p.Collection.NewCopy(twin.Copy.Code, twin.Copy.Rarity, CopySource.Shop);
            alike.Grade = twin.Copy.Grade; alike.Text = twin.Copy.Text; alike.Set = twin.Copy.Set; alike.Printed = twin.Copy.Printed;
            alike.Paid = 400;
            p.Spend(Ledger.Order, 400);
            p.Collection.Insert(alike);
        }
        int twinDp = p.Dp;
        var twinSays = MothsVan.Blocked(p, twin);
        bool vanRefused = twinSays == Collection.ExactCopyRefusal && MothsVan.Buy(p, twin, shelf: false) == -1 && p.Dp == twinDp
                          && p.Collection.Owned(twin.Copy.Code) == Collection.IdenticalCopies && p.DpEarned.GetValueOrDefault(Ledger.AlleyRefund) == alleyRefund0 && Balanced();
        Check($"the van: a 4th copy of another version is kept beside your three (Owned {p.Collection.Owned(fourth.Copy.Code)}, 0 DP to {Ledger.AlleyRefund}); "
              + $"a 4th identical copy is refused (\"{twinSays}\"), nothing moves; the ledger balances", vanKept && vanRefused);
        vanOk &= vanKept && vanRefused;
        alleyOk &= vanOk;

        // Phase C: an Alley Brawl lost in the semi-finals (its placement paid at the loss) and a Midnight Open won 2-1 in the
        // final (paid at the end, its Contraband Packs opened, its first-title token): entries to alley.brackets, pay to alley.
        int bracketsBefore = p.DpSpent.GetValueOrDefault(Ledger.AlleyBrackets), alleyPayBefore = p.DpEarned.GetValueOrDefault(Ledger.Alley);
        bool bracketOk = p.Bracket == null;
        // JAK-156 (WEEKEND-OPEN-PAY-SPEC 2.2, 5): the Open's title played out adds its finish bonus under alley.finish; the Brawl none.
        var alleyFinishBy = new Dictionary<string, int>();
        foreach (var (kind, results) in new[] { (Brackets.BrawlKind, new[] { 0, 1 }), (Brackets.MidnightKind, new[] { 0, 0, 0, 0, 1, 0 }) })
        {
            int alleyFinish0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish);
            var ab = Brackets.EnterAlley(p, alley.Data, kind, alley.Ctx);
            bracketOk &= ab != null && Balanced();
            if (ab == null) continue;
            foreach (var r in results)
            {
                if (ab.YourMatch() < 0) break;
                Brackets.StartYours(ab);
                Brackets.RecordYours(p, library, ab, r, loaner: false);
                bracketOk &= Balanced();
            }
            Brackets.SkipToEnd(ab);
            bracketOk &= Brackets.Finish(p, library, ab, null, packs) != null && Balanced();
            alleyFinishBy[kind] = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) - alleyFinish0;
        }
        int bracketEntries = p.DpSpent.GetValueOrDefault(Ledger.AlleyBrackets) - bracketsBefore, bracketPay = p.DpEarned.GetValueOrDefault(Ledger.Alley) - alleyPayBefore;
        bracketOk &= bracketEntries == AlleyEconomy.BrawlEntry + AlleyEconomy.OpenEntry && bracketPay == AlleyEconomy.BrawlPay[2] + AlleyEconomy.OpenPay[0];
        alleyOk &= bracketOk;

        // No Limits (NO-LIMITS-ECONOMY 6.2): the wall open (Nyx's Table cleared, alley-closing seen, nolimits raised); a stake lost at the table and a
        // quit write nolimits.stake, never alley.stake; a win, a draw and the first-turn guard write no line. The ledger balances at every step.
        // The No Limits Invitational (NL-2) follows, below: entries to nolimits.entry, placement pay to nolimits.
        var nlSetup = AlleyTest.ReadyNoLimits(alley, cards);
        int noLimits = nlSetup.Data.IndexOf("no-limits");
        p.AlleyTables["nyx"] = new AlleyTableState { Cleared = true };
        p.Seen.Add(BackAlley.ClosingScene);
        p.Seen.Add(BackAlley.WallEvent);
        p.Earn(Ledger.Debug, 20000);
        int nlStake0 = p.DpSpent.GetValueOrDefault(Ledger.NoLimitsStake), alleyStake0 = p.DpSpent.GetValueOrDefault(Ledger.AlleyStake), nlDp0 = p.Dp;
        bool nlOk = true;
        foreach (var (winner, turns, first) in new[] { (0, 12, 0), (1, 12, 0), (2, 41, 0), (1, 1, 1), (0, 9, 1) })
        {
            nlOk &= AlleyTest.Duel(p, nlSetup, noLimits, winner, turns, first) != null && Balanced();
        }
        int nlLost = p.DpSpent.GetValueOrDefault(Ledger.NoLimitsStake) - nlStake0;
        var nlSeat = BackAlley.Lineup(p, nlSetup.Data, noLimits, nlSetup.Ctx).First(o => o.Seat == BackAlley.NextSeat(p, nlSetup.Data, noLimits));
        var nlHeld = Ante.Hold(p, nlSetup.Data, noLimits, nlSeat, null, none, nlSetup.Ctx);
        nlOk &= nlHeld != null && nlHeld.Held == AlleyEconomy.NoLimitsStake && Ledger.Net(p) == p.Dp + nlHeld.Held - Profile.StartingDp;
        Ante.SettleAbandoned(p, nlSetup.Ctx);
        bool noLimitsOk = nlOk && Balanced() && nlLost == AlleyEconomy.NoLimitsStake && p.DpSpent.GetValueOrDefault(Ledger.NoLimitsStake) == nlStake0 + 2 * AlleyEconomy.NoLimitsStake
                          && p.DpSpent.GetValueOrDefault(Ledger.AlleyStake) == alleyStake0 && p.Dp == nlDp0 - 2 * AlleyEconomy.NoLimitsStake;

        // The No Limits Invitational (every build forced ready in the test's own data; No Limits cleared): a semi-final lost (its 600 paid at the loss) and a title
        // won 3-2 in the final (1,500 paid at the end, 4 No Limits Packs opened, 2 tokens). Entries are nolimits.entry, pay is nolimits, never alley.brackets or alley.
        var invSetup = AlleyTest.ReadyInvitational(alley, cards);
        AlleyTest.ClearNoLimits(p);
        p.Earn(Ledger.Debug, 20000);
        int invEntry0 = p.DpSpent.GetValueOrDefault(Ledger.NoLimitsEntry), invPay0 = p.DpEarned.GetValueOrDefault(Ledger.NoLimits);
        int bracketsNow = p.DpSpent.GetValueOrDefault(Ledger.AlleyBrackets), alleyPayNow = p.DpEarned.GetValueOrDefault(Ledger.Alley);
        int invFinish0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish);
        var noLimitsPacks = ContrabandPacks.NoLimits(invSetup.Data, invSetup.Ctx);
        bool invOk = p.Bracket == null;
        foreach (var results in new[] { new[] { 0, 0, 1 }, new[] { 0, 0, 0, 0, 1, 0 } })
        {
            var ib = Brackets.EnterAlley(p, invSetup.Data, Brackets.InvitationalKind, invSetup.Ctx);
            invOk &= ib != null && Balanced();
            if (ib == null) continue;
            foreach (var r in results)
            {
                if (ib.YourMatch() < 0) break;
                Brackets.StartYours(ib);
                Brackets.RecordYours(p, library, ib, r, loaner: false);
                invOk &= Balanced();
            }
            Brackets.SkipToEnd(ib);
            invOk &= Brackets.Finish(p, library, ib, null, alley.Packs, noLimitsPacks) != null && Balanced();
        }
        int invEntries = p.DpSpent.GetValueOrDefault(Ledger.NoLimitsEntry) - invEntry0, invPay = p.DpEarned.GetValueOrDefault(Ledger.NoLimits) - invPay0;
        invOk &= invEntries == 2 * AlleyEconomy.InvitationalEntry && invPay == AlleyEconomy.InvitationalPay[2] + AlleyEconomy.InvitationalPay[0]
                 && p.DpSpent.GetValueOrDefault(Ledger.AlleyBrackets) == bracketsNow && p.DpEarned.GetValueOrDefault(Ledger.Alley) == alleyPayNow;
        alleyOk &= noLimitsOk && invOk;
        alleyFinishBy[Brackets.InvitationalKind] = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) - invFinish0;
        // The Open's finish (JAK-156): its own row, so the rest of the alley's mix stands apart from it (part B builds the engine side).
        Check($"the Midnight Open's title played out adds its finish bonus under {Ledger.AlleyFinish} ({alleyFinishBy.GetValueOrDefault(Brackets.MidnightKind):N0}, want "
              + $"AlleyEconomy.OpenFinish {AlleyEconomy.OpenFinish:N0}, 2,400 by the spec); {Ledger.AlleyFinish} only for midnight: the Brawl's semi-final {alleyFinishBy.GetValueOrDefault(Brackets.BrawlKind)}, "
              + $"the Invitational's two entries {alleyFinishBy.GetValueOrDefault(Brackets.InvitationalKind)}; the ledger balances",
            AlleyEconomy.OpenFinish == 2400 && alleyFinishBy.GetValueOrDefault(Brackets.MidnightKind) == AlleyEconomy.OpenFinish
            && alleyFinishBy.GetValueOrDefault(Brackets.BrawlKind) == 0 && alleyFinishBy.GetValueOrDefault(Brackets.InvitationalKind) == 0 && Balanced());
        Check($"No Limits: a loss and a quit spend the {AlleyEconomy.NoLimitsStake:N0} DP stake to {Ledger.NoLimitsStake} ({p.DpSpent.GetValueOrDefault(Ledger.NoLimitsStake):N0} DP), never {Ledger.AlleyStake}; "
              + "a win, a draw and the first-turn guard write no line; held mid-duel it reconciles as Dp + held, settled as Dp",
            noLimitsOk);
        Check($"the Invitational: two entries spend {Ledger.NoLimitsEntry} ({invEntries:N0}) and pay {Ledger.NoLimits} ({invPay:N0}: a semi-final's {AlleyEconomy.InvitationalPay[2]} at the loss, the title's {AlleyEconomy.InvitationalPay[0]:N0} at the end), "
              + $"nothing into {Ledger.AlleyBrackets} or {Ledger.Alley}; the ledger balances at every step",
            invOk);

        // The Borrowed Road (ENDGAME-ECONOMY 6, ROAD-BUILD-SPEC 2): on the mix's save an RR0 fare and an RR3 fare (each run forfeited) and
        // bus stage 1; on a broke save of its own (599 DP, spent through a real sink) Kit's spare seat. road.fare and road.bus are sinks,
        // nothing is ever earned under road.*, and the ledger balances after every step.
        var road = Road.Load(Path.Combine(root, "campaign"), roster, deckFiles.ContainsKey);
        bool roadOk = road.Pool.Count > 0 && road.BusStages.Count > 0;
        var roadRows = new List<string>();
        if (roadOk)
        {
            p.Earn(Ledger.Debug, 20000);
            p.Road.MaxRank = Math.Max(p.Road.MaxRank, 3); // ranks 0-3 opened (the climb itself is --road-test's)
            int fare0 = p.DpSpent.GetValueOrDefault(Ledger.RoadFare), bus0 = p.DpSpent.GetValueOrDefault(Ledger.RoadBus);
            foreach (var rank in new[] { 0, 3 })
            {
                int dpBefore = p.Dp;
                var started = RoadPlay.Start(p, road, rank, RoadPlay.Preview(p, road, rank).StartOffer[0]);
                roadOk &= started != null && Balanced() && dpBefore - p.Dp == road.Fare(rank);
                RoadPlay.Forfeit(p);
                roadOk &= Balanced() && p.Road.Active == null;
                roadRows.Add($"RR{rank} fare {dpBefore - p.Dp:N0}");
            }
            int busDp = p.Dp;
            roadOk &= RoadPlay.PayBus(p, road) && Balanced() && p.Road.BusStage == 1;
            roadRows.Add($"bus stage 1 {busDp - p.Dp:N0}");
            roadOk &= p.DpSpent.GetValueOrDefault(Ledger.RoadFare) - fare0 == road.Fare(0) + road.Fare(3) && p.DpSpent.GetValueOrDefault(Ledger.RoadBus) - bus0 == road.BusStages[0].Dp;
            var broke = new Profile { LibraryOpen = true };
            broke.Collection.Salt = 0x599;
            broke.Spend(Ledger.Mats, Profile.StartingDp - 599);
            bool brokeBalanced = Ledger.Net(broke) == broke.Dp - Profile.StartingDp;
            var seat = RoadPlay.Start(broke, road, 0, RoadPlay.Preview(broke, road, 0).StartOffer[0]);
            bool spareOk = seat != null && seat.FreeSeat && broke.Dp == 599 && !broke.DpSpent.ContainsKey(Ledger.RoadFare) && Ledger.Net(broke) == broke.Dp - Profile.StartingDp;
            RoadPlay.Forfeit(broke);
            spareOk &= brokeBalanced && broke.Dp == 599 && Ledger.Net(broke) == broke.Dp - Profile.StartingDp && !broke.DpEarned.Keys.Any(k => k.StartsWith("road", StringComparison.Ordinal));
            roadRows.Add($"spare seat at 599 DP {(spareOk ? "free" : "WRONG")}");
            roadOk &= spareOk;
        }
        Check($"the Borrowed Road: {string.Join(", ", roadRows)} under {Ledger.RoadFare} and {Ledger.RoadBus}; Kit's spare seat at 599 DP writes no line; the ledger balances after each "
              + $"and no road.* key is ever earned", roadOk && !p.DpEarned.Keys.Any(k => k.StartsWith("road", StringComparison.Ordinal)));

        // Gus's Time Capsule (CAPSULE-BUILD-SPEC 3.4, section 5 "The ledger"; JAK-153): on the mix's save, over the fixture vault, a paid
        // level-0 capsule (capsule.entry and capsule.deposit) played to a 5-0 through CapsulePlay alone, then its frame (capsule.frame).
        // The pay lands under the three capsule sources only, each the R2 table's (capsule.round as rounds land, capsule.finish and
        // capsule.deposit.back at the finish); the collection is untouched, and the ledger balances after every step.
        var capsuleData = CapsuleCheck.FixtureData(cards, catalog, root, roster);
        bool capsuleOk = capsuleData.Problems.Count == 0;
        var capsuleRows = new List<string>();
        if (capsuleOk)
        {
            p.LibraryOpen = true;
            p.Earn(Ledger.Debug, 5000);
            int entry0 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry), frame0 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame), deposit0 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit);
            int copies0 = p.Collection.Total, next0 = p.Collection.NextId, dpBefore = p.Dp;
            var shelf = CapsulePlay.Shelf(p, capsuleData, CapsuleCheck.FixtureBox, 0);
            capsuleOk &= shelf.Count > 0 && Balanced() && p.Dp == dpBefore;
            var run = shelf.Count > 0 ? CapsulePlay.Start(p, capsuleData, CapsuleCheck.FixtureBox, shelf[0].Pool, 0) : null;
            capsuleOk &= run != null && !run.Free && Balanced() && dpBefore - p.Dp == CapsuleCheck.R2[0][0] + CapsuleCheck.R2[0][1];
            capsuleRows.Add($"entry and deposit {dpBefore - p.Dp:N0}");
            if (run != null)
            {
                CapsuleCheck.QuickDeck(p, capsuleData);
                int payDp = p.Dp;
                for (int r = 0; r < capsuleData.Rules.Rounds; r++) { CapsuleCheck.Play(p, capsuleData, 0); capsuleOk &= Balanced(); }
                var t = CapsuleCheck.Table(capsuleData, 0, "WWWWW");
                capsuleOk &= p.Dp - payDp == t.Total + CapsuleCheck.R2[0][1] && p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) == t.Round
                             && p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == t.Bonus + t.Prizes && p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) == CapsuleCheck.R2[0][1];
                capsuleRows.Add($"a 5-0's pay {p.Dp - payDp:N0} ({Ledger.CapsuleRound} {t.Round:N0}, {Ledger.CapsuleFinish} {t.Bonus + t.Prizes:N0}, {Ledger.CapsuleDepositBack} {CapsuleCheck.R2[0][1]:N0})");
                int frameDp = p.Dp;
                capsuleOk &= CapsulePlay.BuyFrame(p, capsuleData, CapsuleCheck.FixtureBox) && Balanced() && frameDp - p.Dp == capsuleData.Rules.Frame;
                capsuleRows.Add($"frame {frameDp - p.Dp:N0}");
            }
            capsuleOk &= p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - entry0 == CapsulePlay.Entry(capsuleData, 0) && p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) - deposit0 == CapsuleCheck.R2[0][1]
                         && p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) - frame0 == capsuleData.Rules.Frame
                         && p.Collection.Total == copies0 && p.Collection.NextId == next0 && p.Capsule.Finished == 1 && p.Capsule.Pins.Count == 1;
        }
        Check($"Gus's Time Capsule (fixture vault): {string.Join(", ", capsuleRows)}; spent under {Ledger.CapsuleEntry}, {Ledger.CapsuleDeposit} and {Ledger.CapsuleFrame}, "
              + "a 5-0 played through CapsulePlay alone in between; the ledger balances after each step, the collection is untouched and only the three capsule sources are earned",
            capsuleOk && CapsuleEarnedOnlySources(p));
        // JAK-54 T5: the capsule's ledger after every single step and across saves (CAPSULE-BUILD-SPEC 5 "The ledger"). On a copy of the
        // mix's save (the mix plays on unchanged): a paid level-1 capsule with each pack revealed, the deck saved, a save and load at the seat,
        // a draw, a win, a duel left live and settled across a save and load (a C, unpaid), a forfeit (no refund line, the win's pay kept);
        // then on a broke save of its own (699 DP) the free seat (no line until the finish, then the table less 700 under capsule.finish).
        // After every step Ledger.Net == Dp - 1,000 and capsule.* is earned only under its three sources, before and after each load.
        {
            var rows = new List<string>();
            bool ok = capsuleData.Problems.Count == 0;
            int stepsOk = 0, stepsAll = 0, loads = 0;
            Profile CapsuleReload(Profile x)
            {
                var dir = Path.Combine(root, "build", "ledger-capsule");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"ledger-capsule-{Guid.NewGuid():N}.txt");
                x.Save(file, backup: false);
                var y = Profile.Load(file)!;
                File.Delete(file);
                loads++;
                return y;
            }
            bool Fine(Profile x) => Ledger.Net(x) == x.Dp - Profile.StartingDp && CapsuleEarnedOnlySources(x);
            void After(Profile x) { stepsAll++; if (Fine(x)) stepsOk++; }
            if (ok)
            {
                var c = CapsuleReload(p);
                c.Capsule.LevelOpen = Math.Max(c.Capsule.LevelOpen, 1);
                int capDp0 = c.Dp, capEarned0 = c.DpEarned.Values.Sum(), entry0 = c.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry), round0 = c.DpEarned.GetValueOrDefault(Ledger.CapsuleRound);
                int finish0 = c.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish), back0 = c.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack);
                var shelf = CapsulePlay.Shelf(c, capsuleData, CapsuleCheck.FixtureBox, 1);
                After(c);
                var run = shelf.Count > 0 ? CapsulePlay.Start(c, capsuleData, CapsuleCheck.FixtureBox, shelf[0].Pool, 1) : null;
                After(c);
                ok &= run != null;
                if (run != null)
                {
                    while (run.Phase == CapsulePhase.Open) { CapsulePlay.RevealPack(c.Capsule); After(c); }
                    var deck = capsuleData.Box(CapsuleCheck.FixtureBox)!.Vault.Pools.First(x => x.Index == run.Pool).Deck.Clone();
                    ok &= CapsulePlay.SetDeck(c.Capsule, deck, cards);
                    CapsulePlay.ToSeat(c.Capsule);
                    After(c);
                    c = CapsuleReload(c);
                    After(c);
                    ok &= c.Capsule.Active != null && c.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - entry0 == CapsulePlay.Entry(capsuleData, 1);
                    CapsuleCheck.Play(c, capsuleData, 2);
                    After(c);
                    CapsuleCheck.Play(c, capsuleData, 0);
                    After(c);
                    CapsulePlay.BeginDuel(c.Capsule, capsuleData);
                    After(c);
                    c = CapsuleReload(c);
                    After(c);
                    ok &= CapsulePlay.SettleLive(c, capsuleData) is CapsuleDuelResult settled && settled.Recorded;
                    After(c);
                    CapsulePlay.Forfeit(c, capsuleData);
                    After(c);
                    c = CapsuleReload(c);
                    After(c);
                    int win1 = CapsuleCheck.R2[1][2];
                    ok &= c.Capsule.Active == null && c.DpEarned.Values.Sum() == capEarned0 + win1 && c.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - round0 == win1
                          && c.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == finish0 && c.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) == back0
                          && capDp0 - c.Dp == CapsuleCheck.R2[1][0] + CapsuleCheck.R2[1][1] - win1;
                    rows.Add($"a level-1 capsule paid with its deposit, a draw, a win ({win1} under {Ledger.CapsuleRound}), a duel left (nothing) and forfeited with no refund (net {c.Dp - capDp0:N0})");
                }
                var broke = new Profile { LibraryOpen = true };
                broke.Collection.Salt = 0x699;
                broke.Spend(Ledger.Mats, Profile.StartingDp - 699);
                var free = CapsulePlay.Start(broke, capsuleData, CapsuleCheck.FixtureBox, CapsulePlay.Shelf(broke, capsuleData, CapsuleCheck.FixtureBox, 0)[0].Pool, 0);
                After(broke);
                bool brokeDeck = false;
                if (free != null)
                {
                    while (free.Phase == CapsulePhase.Open) { CapsulePlay.RevealPack(broke.Capsule); After(broke); }
                    brokeDeck = CapsulePlay.SetDeck(broke.Capsule, capsuleData.Box(CapsuleCheck.FixtureBox)!.Vault.Pools.First(x => x.Index == free.Pool).Deck.Clone(), cards);
                    CapsulePlay.ToSeat(broke.Capsule);
                    After(broke);
                }
                bool freeQuiet = true;
                for (int r = 0; r < capsuleData.Rules.Rounds; r++) { CapsuleCheck.Play(broke, capsuleData, 0); After(broke); if (r < capsuleData.Rules.Rounds - 1) freeQuiet &= broke.Dp == 699 && broke.DpEarned.Count == 0; }
                broke = CapsuleReload(broke);
                After(broke);
                var freePay = CapsuleCheck.Table(capsuleData, 0, "WWWWW", free: true).Total;
                bool freeOk = brokeDeck && free != null && free.Free && freeQuiet && broke.Dp == 699 + freePay && freePay == 6300 - 700 && !broke.DpSpent.ContainsKey(Ledger.CapsuleEntry)
                              && !broke.DpSpent.ContainsKey(Ledger.CapsuleDeposit) && broke.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == freePay && broke.DpEarned.Count == 1
                              && broke.Capsule.Finished == 1;
                rows.Add($"the free seat at 699 DP {(freeOk ? $"wrote no line until its 5-0's finish paid {freePay:N0}" : "WRONG")}");
                ok &= freeOk;
            }
            Check($"Gus's Time Capsule, every step and across saves: {string.Join("; ", rows)}; the ledger balances and capsule.* is earned only under its three sources after {stepsOk} of {stepsAll} steps "
                  + $"({loads} saves and loads among them)", ok && stepsOk == stepsAll && stepsAll > 20);
            try { var dir = Path.Combine(root, "build", "ledger-capsule"); if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch { }
        }

        // The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md 5.3, JAK-59): on one Saturday, a Gus's Pick pack at the day's
        // discount (packs.pick) and a Tournament Pack at the counter (packs.tournament), each opened at the price paid.
        var calendarRows = new List<string>();
        bool calendarOk;
        {
            var schedule = CalendarSchedule.Load(Path.Combine(root, "campaign"));
            var cal = new GameCalendar(schedule, p, () => true, id => CalendarEvents.InProgress(p, circuits, library, id)) { WeekdayOverride = 5 };
            var pickSet = catalog.Sets.First(s => s.Price >= 150 && !PackCatalog.IsRaritySet(s));
            p.Calendar.Picks[p.Calendar.Day] = pickSet.Info.Code;
            int pickSpent0 = p.DpSpent.GetValueOrDefault(Ledger.PickPacks), tourSpent0 = p.DpSpent.GetValueOrDefault(Ledger.TournamentPacks);
            var quote = GusPick.Quote(cal, pickSet, pickSet, 1);
            calendarOk = !schedule.IsEmpty && quote[0] < pickSet.Price && GusPick.Buy(p, cal, pickSet, pickSet, quote);
            if (calendarOk) p.OpenPack(pickSet, rng, quote[0], out _);
            calendarOk &= Balanced() && p.DpSpent.GetValueOrDefault(Ledger.PickPacks) - pickSpent0 == quote[0];
            calendarRows.Add($"a {pickSet.Info.Code} Pick pack {quote[0]} (shelf {pickSet.Price})");
            var shelf = new TournamentShelf(printings, cards, schedule.TournamentPrice);
            var product = schedule.ProductToday(5);
            var tset = shelf.For(circuits.ShopYear(p));
            calendarOk &= product != null && tset != null && shelf.Buy(p, cal, product, tset);
            if (calendarOk) p.OpenPack(tset!, rng, tset!.Price, out _);
            calendarOk &= Balanced() && tset != null && p.DpSpent.GetValueOrDefault(Ledger.TournamentPacks) - tourSpent0 == tset.Price;
            calendarRows.Add($"a {tset?.Info.Code ?? "-"} Tournament Pack {tset?.Price ?? 0}");
            p.Calendar.Picks.Remove(p.Calendar.Day);
        }
        Check($"the week at Gus's: {string.Join(", ", calendarRows)} under {Ledger.PickPacks} and {Ledger.TournamentPacks}; the ledger balances", calendarOk);

        // The day at Gus's, Stage D2 (docs/dev/DAYTIME-SPEC-2026-12-02.md 5, 8.2): on Saturdays at Late, Overtime (calendar.overtime) and
        // one Last call of each kind, each on its own day: One short (lastcall.card), Binder page (lastcall.binder), Box end, Unmarked bag and
        // the Last Tournament Pack (packs.lastcall), opened or added at the price paid. The save's own clock is put back after.
        var daytimeRows = new List<string>();
        bool daytimeOk;
        {
            var schedule = CalendarSchedule.Load(Path.Combine(root, "campaign"));
            var daytime = DaytimeSchedule.Load(Path.Combine(root, "campaign"));
            var keep = p.Calendar;
            p.Calendar = new CalendarState { Started = true, StartWeekday = 0, Day = 5, SeenDay = 5 };
            var cal = new GameCalendar(schedule.WithOverlays(daytime, null), p, () => true, id => CalendarEvents.InProgress(p, circuits, library, id))
            {
                Daytime = daytime, WeekdayOverride = 5,
            };
            p.Earn(Ledger.Debug, 50000);
            daytimeOk = !schedule.IsEmpty && !daytime.IsEmpty && daytime.Problems.Count == 0 && Balanced();
            p.Calendar.Spent = 3;
            int ot0 = p.DpSpent.GetValueOrDefault(Ledger.Overtime), otPrice = Overtime.Price(cal, p, circuits);
            daytimeOk &= Overtime.Buy(cal, p, circuits) && Balanced() && p.DpSpent.GetValueOrDefault(Ledger.Overtime) - ot0 == otPrice && otPrice > 0;
            daytimeRows.Add($"Overtime {otPrice:N0}");
            var featured = FeaturedShelves.Load(Path.Combine(root, "campaign", FeaturedShelves.FileName));
            var shelves = ShopShelves.Build(p, circuits, catalog, featured, Array.Empty<PackSet>(), Array.Empty<PackSet>());
            var tshelf = new TournamentShelf(printings, cards, schedule.TournamentPrice);
            var deckSet = shelves.OnSale.First(s => s.Price > 0 && !PackCatalog.IsRaritySet(s));
            var shortDeck = new Deck { Name = "ledger short" };
            foreach (var code in deckSet.Pool.Values.SelectMany(x => x).Distinct().Where(c => cards.Get(c)?.Alias == 0 && p.Collection.Owned(c) == 0).OrderBy(c => c).Take(4))
            { shortDeck.Main.Add(code); shortDeck.Main.Add(code); }
            foreach (var kind in new[] { LastCall.OneShort, LastCall.Binder, LastCall.BoxEnd, LastCall.Bag, LastCall.LastTp })
            {
                p.Calendar.Day += 7;
                p.Calendar.Spent = 3;
                var shop = new LastCallShop
                {
                    Shelves = shelves, Pick = null, Tournament = tshelf, Product = schedule.ProductToday(5), Catalog = catalog, Printings = printings, Cards = cards,
                    Circuits = circuits, ShopYear = circuits.ShopYear(p), SavedDecks = new[] { shortDeck }, Daytime = daytime,
                };
                var offer = LastCall.Choose(cal, p, shop, null, kind);
                string sink = kind switch { "one-short" => Ledger.LastCallCard, "binder" => Ledger.LastCallBinder, _ => Ledger.LastCallPacks };
                int sink0 = p.DpSpent.GetValueOrDefault(sink);
                var got = offer == null ? null : LastCall.Buy(p, cal, shop);
                daytimeOk &= got != null && Balanced() && p.DpSpent.GetValueOrDefault(sink) - sink0 == offer!.Price;
                daytimeRows.Add($"{kind} {offer?.Price ?? 0:N0} under {sink}");
            }
            p.Calendar = keep;
        }
        Check($"the day at Gus's: {string.Join(", ", daytimeRows)}; the ledger balances after each", daytimeOk);

        // The Weekend Cup, Stage D3 (docs/dev/DAYTIME-SPEC-2026-12-02.md 6.6, 8.2): on a Saturday, an entry to the first room
        // (weekend.entry), then three rounds won: the cut's 3rd-4th pay at once (weekend), outside the weekly cap. The save's own clock,
        // weekend state and Seen key are put back after.
        var weekendRows = new List<string>();
        bool weekendOk;
        {
            var campaignDir = Path.Combine(root, "campaign");
            var schedule = CalendarSchedule.Load(campaignDir);
            var weekend = WeekendSchedule.Load(campaignDir);
            var keepCal = p.Calendar;
            var keepWeekend = p.Weekend;
            bool hadOpen = p.Seen.Contains(WeekendCup.OpenSeen);
            p.Calendar = new CalendarState { Started = true, StartWeekday = 0, Day = 5, SeenDay = 5 };
            p.Weekend = new WeekendState();
            p.Seen.Add(WeekendCup.OpenSeen);
            weekendOk = !schedule.IsEmpty && weekend.Blocks.Count > 0 && weekend.Problems.Count == 0 && Balanced();
            if (weekendOk)
            {
                var block = weekend.Blocks[0];
                var cup = new WeekendCup(block, circuits, library, ratings);
                var cal = new GameCalendar(schedule.WithOverlays(DaytimeSchedule.Load(campaignDir), weekend.CalendarEvents()), p, () => true,
                    id => CalendarEvents.InProgress(p, circuits, library, id, new WeekendSlot(new IWeekendEvent[] { cup }), null));
                var div = block.Divisions[0];
                var tshelf = new TournamentShelf(printings, cards, schedule.TournamentPrice);
                p.Earn(Ledger.Debug, div.Entry);
                int entry0 = p.DpSpent.GetValueOrDefault(Ledger.WeekendEntry), pay0 = p.DpEarned.GetValueOrDefault(Ledger.Weekend), wdp0 = p.Dp;
                int finish0 = p.DpEarned.GetValueOrDefault(Ledger.WeekendFinish);
                var entered = cup.Enter(p, cal, div, "ledger deck", tshelf);
                weekendOk &= entered != null && Balanced() && p.DpSpent.GetValueOrDefault(Ledger.WeekendEntry) - entry0 == div.Entry && wdp0 - p.Dp == div.Entry;
                weekendRows.Add($"a {div.Name} entry {p.DpSpent.GetValueOrDefault(Ledger.WeekendEntry) - entry0:N0}{(entered == null ? " REFUSED: " + cup.EnterBlocked(p, cal, div, "ledger deck") : "")}");
                for (int r = 0; r < 3 && entered != null; r++)
                {
                    cup.RecordYours(p, library, 0, DuelEnd.Natural, null);
                    weekendOk &= Balanced();
                }
                int paid = p.DpEarned.GetValueOrDefault(Ledger.Weekend) - pay0, finish = p.DpEarned.GetValueOrDefault(Ledger.WeekendFinish) - finish0;
                // JAK-156: three rounds played pay the finish bonus beside the placement: the entry less 50 plus W a win (WEEKEND-OPEN-PAY-SPEC 2.1).
                int wantFinish = div.Entry - 50 + 3 * WeekendTest.FinishW.GetValueOrDefault(div.Id, int.MinValue / 8);
                weekendOk &= paid == div.Pay[2] && paid > 0 && paid < div.Entry && finish == wantFinish && finish == WeekendCup.FinishFor(div, 3) && entered?.PaidFinish == finish
                             && entered.PaidDp == paid;
                weekendRows.Add($"3-0 into the top four: {paid:N0} paid under {Ledger.Weekend} (3rd-4th) and {finish:N0} under {Ledger.WeekendFinish} (want {wantFinish:N0}: the entry less 50 plus 3 W)");
            }
            p.Calendar = keepCal;
            p.Weekend = keepWeekend;
            if (!hadOpen) p.Seen.Remove(WeekendCup.OpenSeen);
        }
        Check($"the Weekend Cup: {string.Join(", ", weekendRows)}; the entry under {Ledger.WeekendEntry}; the ledger balances after each", weekendOk);

        // Stage 2 (CALENDAR-SPEC 7.3, 5.3): a week from a Monday, four counted duels a day meeting every challenge, played as the app plays
        // a result; the dailies pay under accomplish.day and the weeklies, at the week's 20th counted duel, under accomplish.week (the
        // week's 1,500 cap between them). The save's own clock is put back after.
        bool challengesOk;
        string challengeRow;
        {
            var schedule = CalendarSchedule.Load(Path.Combine(root, "campaign"));
            var careerData = Accomplishments.Load(Path.Combine(root, "campaign"));
            var keep = p.Calendar;
            p.Calendar = new CalendarState { Started = true, StartWeekday = 0, SeenDay = 0 };
            int day0 = p.DpEarned.GetValueOrDefault(Ledger.AccomplishDay), week0 = p.DpEarned.GetValueOrDefault(Ledger.AccomplishWeek);
            var drive = new CalendarTest.Challenges(p, careerData, schedule, circuits, library, Path.GetTempPath(), cards);
            bool balancedDays = true;
            for (int d = 0; d < 5; d++) { drive.PlayDay(4); balancedDays &= Balanced(); }
            int dayPaid = p.DpEarned.GetValueOrDefault(Ledger.AccomplishDay) - day0, weekPaid = p.DpEarned.GetValueOrDefault(Ledger.AccomplishWeek) - week0;
            challengesOk = !schedule.IsEmpty && balancedDays && dayPaid > 0 && weekPaid > 0 && dayPaid == drive.Log.Sum(r => r.DayDp) && weekPaid == drive.Log.Sum(r => r.WeekDp)
                           && dayPaid + weekPaid <= schedule.WeekCap && Balanced();
            challengeRow = $"{drive.Log.Count(r => r.Counted)} counted duels from a Monday: {Ledger.AccomplishDay} {dayPaid:N0}, {Ledger.AccomplishWeek} {weekPaid:N0} (cap {schedule.WeekCap:N0})";
            p.Calendar = keep;
        }
        Check($"the week's challenges: {challengeRow}; the ledger balances after every day", challengesOk);

        string Show(Dictionary<string, int> d) => string.Join(", ", d.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value:N0}"));
        Console.WriteLine($"    earned: {Show(p.DpEarned)}");
        Console.WriteLine($"    spent:  {Show(p.DpSpent)}");
        Check($"after a scripted mix (duels, shop, grades, Library): sum(earned) {p.DpEarned.Values.Sum():N0} - sum(spent) {p.DpSpent.Values.Sum():N0} "
              + $"== Dp {p.Dp:N0} - {Profile.StartingDp:N0} at every step",
            duelsOk && shopOk && gradeOk && libraryOk && alleyOk && calendarOk && daytimeOk && weekendOk && challengesOk && Balanced());
        Check($"the alley's held stakes: a duel held mid-way reconciles as Dp + held ({AlleyEconomy.StreetStake} held), every settled one as Dp; lost stakes are {Ledger.AlleyStake} "
              + $"({p.DpSpent.GetValueOrDefault(Ledger.AlleyStake):N0} DP: two at Dumpster Row, one at Orvel's Table), stakes that come back write no line; Orvel's rail, the shelf, "
              + $"the used tab and a 4th copy of another version at the van balance ({Ledger.AlleyRail} {p.DpSpent.GetValueOrDefault(Ledger.AlleyRail):N0}, {Ledger.AlleyShelf} "
              + $"{p.DpSpent.GetValueOrDefault(Ledger.AlleyShelf):N0}, {Ledger.AlleyUsed} {p.DpSpent.GetValueOrDefault(Ledger.AlleyUsed):N0}, {Ledger.AlleyRefund} "
              + $"{p.DpEarned.GetValueOrDefault(Ledger.AlleyRefund):N0}); an Alley Brawl and a Midnight Open spend {Ledger.AlleyBrackets} ({bracketEntries:N0}) and pay {Ledger.Alley} "
              + $"({bracketPay:N0}: a semi-final's {AlleyEconomy.BrawlPay[2]} at the loss, the Open's {AlleyEconomy.OpenPay[0]} title at the end), nothing into Locals' lines",
            alleyOk && bracketOk && p.DpSpent.GetValueOrDefault(Ledger.AlleyStake) == 2 * AlleyEconomy.StreetStake + AlleyEconomy.OrvelStake);
        var wantSources = new[]
        {
            Ledger.Circuit, Ledger.Prize(Ledger.Circuit), Ledger.Loss(Ledger.Circuit), Ledger.Tag, Ledger.Loss(Ledger.Tag), Ledger.Guest,
            Ledger.Prize(Ledger.Guest), Ledger.Loss(Ledger.Guest), Ledger.Cup, Ledger.Prize(Ledger.Cup), Ledger.Loss(Ledger.Cup), Ledger.Final,
            Ledger.Loss(Ledger.Final), Ledger.Locals, Ledger.LevelUp, Ledger.Sell, Ledger.StructureRefund, Ledger.Debug, Ledger.Alley,
            Ledger.NoLimits, Ledger.AccomplishDuel, Ledger.AccomplishRepeat, Ledger.AccomplishCareer, Ledger.AccomplishBackfill,
            Ledger.AccomplishDay, Ledger.AccomplishWeek, Ledger.Weekend, Ledger.CapsuleRound, Ledger.CapsuleFinish, Ledger.CapsuleDepositBack,
            Ledger.WeekendFinish, Ledger.AlleyFinish,
        };
        var wantSinks = new[]
        {
            Ledger.Packs, Ledger.SelectionPacks, Ledger.Boxes, Ledger.Tokens, Ledger.RecipePack, Ledger.RecipeOutright, Ledger.MakeItYours, Ledger.Structure,
            Ledger.Grading, Ledger.Used, Ledger.Order, Ledger.Mats, Ledger.Engrave, Ledger.Brackets, Ledger.AlleyStake, Ledger.AlleyRail, Ledger.AlleyShelf,
            Ledger.AlleyUsed, Ledger.AlleyBrackets, Ledger.NoLimitsStake, Ledger.NoLimitsEntry, Ledger.AlbumCover, Ledger.RoadFare, Ledger.RoadBus,
            Ledger.PickPacks, Ledger.TournamentPacks, Ledger.Overtime, Ledger.LastCallCard, Ledger.LastCallBinder, Ledger.LastCallPacks,
            Ledger.WeekendEntry, Ledger.CapsuleEntry, Ledger.CapsuleDeposit, Ledger.CapsuleFrame,
        };
        var missing = wantSources.Where(s => !p.DpEarned.ContainsKey(s)).Concat(wantSinks.Where(s => !p.DpSpent.ContainsKey(s))).ToList();
        Check($"every source and sink the mix touched is counted under its name ({wantSources.Length} sources, {wantSinks.Length} sinks)"
              + (missing.Count > 0 ? $"; missing: {string.Join(", ", missing)}" : ""), missing.Count == 0);
        // Every ledger key is listed here: the mix's and the refunds the mix may not hit.
        // (No Limits, NO-LIMITS-ECONOMY 6.2: the mix has nolimits.stake and, from the Invitational, nolimits.entry and nolimits.)
        // refund.alley (like refund.used and refund.order) is unreachable since JAK-38: those shops refuse a 4th identical copy.
        var notInMix = new[] { Ledger.PackRefund, Ledger.RecipeRefund, Ledger.UsedRefund, Ledger.OrderRefund, Ledger.PassRefund, Ledger.AlleyRefund };
        var listed = wantSources.Concat(wantSinks).Concat(notInMix).Concat(ladderSources).ToHashSet();
        var keys = typeof(Ledger).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!).ToList();
        var unlisted = keys.Where(k => !listed.Contains(k)).ToList();
        Check($"every Ledger key ({keys.Count}) is listed in this check, the alley's 8 and No Limits' 3 included, all but {Ledger.AlleyRefund} in the mix ({Ledger.AlleyStake}, {Ledger.AlleyRail}, {Ledger.AlleyShelf}, "
              + $"{Ledger.AlleyUsed}, {Ledger.AlleyRefund}, {Ledger.AlleyBrackets}, {Ledger.Alley}, {Ledger.AlleyFinish}, {Ledger.NoLimitsStake}, {Ledger.NoLimitsEntry}, {Ledger.NoLimits}){(unlisted.Count > 0 ? "; unlisted: " + string.Join(", ", unlisted) : "")}",
            unlisted.Count == 0 && keys.Count == keys.Distinct().Count() && new[] { "alley.stake", "alley.rail", "alley.shelf", "alley.used", "alley.brackets", "alley", "alley.finish", "refund.alley", "nolimits.stake", "nolimits.entry", "nolimits" }.All(keys.Contains));
        {
            // JAK-156 (WEEKEND-OPEN-PAY-SPEC 5): the weekend's keys are exactly its entry and its two sources, and nothing in the mix earns a
            // weekend* key but weekend and weekend.finish; a source scan of the engine and unity/Assets/Scripts (comments and strings blanked):
            // Ledger.WeekendFinish only in WeekendCup.cs, Ledger.AlleyFinish only in Brackets.cs (the Open's two sites); the app checks aside.
            var weekendKeys = keys.Where(k => k.StartsWith("weekend", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var weekendEarned = p.DpEarned.Keys.Where(k => k.StartsWith("weekend", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var strays = new List<string>();
            var scanDirs = new[] { (Path.Combine(root, "src", "Ygo.Engine"), "engine"), (Path.Combine(root, "unity", "Assets", "Scripts"), "unity") };
            int files = 0;
            foreach (var (dir, label) in scanDirs.Where(d => Directory.Exists(d.Item1)))
                foreach (var file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                {
                    var name = Path.GetFileName(file);
                    // The app checks (DuelController.*Check*.cs) may read the ledger to verify a screen: only code that can move DP counts.
                    if (label == "unity" && name.Contains("Check", StringComparison.Ordinal)) continue;
                    files++;
                    var code = CodeOnly(File.ReadAllText(file));
                    foreach (var (rx, home) in new[] { (@"\bLedger\s*\.\s*WeekendFinish\b", "WeekendCup.cs"), (@"\bLedger\s*\.\s*AlleyFinish\b", "Brackets.cs") })
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(code, rx))
                            if (label != "engine" || name != home) strays.Add($"{label} {name}:{code.Take(m.Index).Count(c => c == '\n') + 1}: {m.Value} outside the engine's {home}");
                }
            Check($"the weekend's ledger keys are {string.Join(", ", weekendKeys)} (want weekend, weekend.entry, weekend.finish); the mix earned only {string.Join(", ", weekendEarned)} of them; "
                  + $"Ledger.WeekendFinish appears only in WeekendCup.cs and Ledger.AlleyFinish only in Brackets.cs ({files} files scanned){(strays.Count > 0 ? ": " + string.Join("; ", strays) : "")}",
                weekendKeys.SequenceEqual(new[] { "weekend", "weekend.entry", "weekend.finish" }) && weekendEarned.All(k => k == Ledger.Weekend || k == Ledger.WeekendFinish)
                && weekendEarned.Contains(Ledger.WeekendFinish) && strays.Count == 0 && files > 0);
        }

        // A 30-duel alley session from level 1 (so level-ups happen): every result kind at Dumpster Row, then The Basement
        // Game once it opens. The ledger reconciles at every step, held or not, and alley duels pay no DP at all (E7: at
        // most 0 all-in): level-ups pay tokens only, and lost stakes are the only lines.
        var session = AlleyTest.Opened(starter, cards, printings, library, 0x30D0E15);
        session.Earn(Ledger.Debug, 40000);
        var srng = new Random(30);
        int earned0 = session.DpEarned.Values.Sum(), dp0 = session.Dp, tokens0 = session.Tokens, level0 = session.Level, steps = 0, balancedSteps = 0, lostStakes = 0;
        var levelUps = new List<LevelUp>();
        for (int d = 0; d < 30; d++)
        {
            int table = BackAlley.IsUnlocked(session, alley.Data, alley.Data.IndexOf("basement")) && d % 2 == 1 ? alley.Data.IndexOf("basement") : dumpster;
            var seat = BackAlley.Lineup(session, alley.Data, table, alley.Ctx).First(o => o.Seat == BackAlley.NextSeat(session, alley.Data, table));
            var live = Ante.Hold(session, alley.Data, table, seat, null, none, alley.Ctx);
            steps += 2;
            if (live != null && Ledger.Net(session) == session.Dp + live.Held - Profile.StartingDp) balancedSteps++;
            int roll = srng.Next(10);
            if (roll == 9) { lostStakes += Ante.SettleAbandoned(session, alley.Ctx)?.Lost ?? 0; }
            else
            {
                var (winner, turns, first) = roll switch { < 6 => (0, 10, 0), 6 => (1, 10, 1), 7 => (2, 41, 0), _ => (1, 1, 1) };
                var r = BackAlley.Record(session, alley.Data, table, winner, turns, first, alley.Ctx);
                lostStakes += r.Ante?.Lost ?? 0;
                levelUps.AddRange(r.Reward.LevelUps);
            }
            if (Ledger.Net(session) == session.Dp - Profile.StartingDp) balancedSteps++;
        }
        int clearTokens = session.AlleyTables.Values.Count(t => t.Cleared) * AlleyEconomy.ClearTokens;
        Check($"a 30-duel alley session reconciles at all {steps} steps ({balancedSteps} balanced, held stakes counted); its duels earned {session.DpEarned.Values.Sum() - earned0} DP "
              + $"(E7: at most 0 all-in; {session.Dp - dp0:+#,0;-#,0;0} DP, all of it {lostStakes:N0} in lost stakes); {levelUps.Count} level-ups (level {level0} -> {session.Level}) "
              + $"paid {session.Tokens - tokens0 - clearTokens} tokens and no DP",
            balancedSteps == steps && session.DpEarned.Values.Sum() == earned0 && session.Dp - dp0 == -lostStakes && session.DpSpent.GetValueOrDefault(Ledger.AlleyStake) == lostStakes
            && levelUps.Count > 0 && levelUps.All(u => u.Dp == 0) && session.Tokens - tokens0 == levelUps.Sum(u => u.Tokens) + clearTokens && session.AlleyDuels == 30);

        // The save: "earned" and "spent" lines round-trip; a bought Ban Pass comes back as "passrefund" at load and still balances.
        p.PassesBought = 1;
        var path = Path.Combine(Path.GetTempPath(), $"ygo-ledger-{Guid.NewGuid():N}.txt");
        p.Save(path);
        var back = Profile.Load(path)!;
        File.Delete(path);
        bool same = p.DpEarned.All(e => back.DpEarned.GetValueOrDefault(e.Key) == e.Value) && p.DpSpent.All(s => back.DpSpent.GetValueOrDefault(s.Key) == s.Value);
        Check($"the ledger round-trips a save; a bought Ban Pass is refunded at load as {Ledger.PassRefund} ({back.DpEarned.GetValueOrDefault(Ledger.PassRefund):N0} DP) and it still balances",
            same && back.DpEarned.GetValueOrDefault(Ledger.PassRefund) == DpServices.BoughtPassRefund(1) && Ledger.Net(back) == back.Dp - Profile.StartingDp);
        Check($"no ledger key starting with road is ever earned (the mix's {p.DpEarned.Count} sources, and the same after a save and load); {Ledger.RoadFare} and {Ledger.RoadBus} "
              + $"come back as sinks ({back.DpSpent.GetValueOrDefault(Ledger.RoadFare):N0}, {back.DpSpent.GetValueOrDefault(Ledger.RoadBus):N0})",
            !p.DpEarned.Keys.Any(k => k.StartsWith("road", StringComparison.Ordinal)) && !back.DpEarned.Keys.Any(k => k.StartsWith("road", StringComparison.Ordinal))
            && back.DpSpent.GetValueOrDefault(Ledger.RoadFare) == p.DpSpent.GetValueOrDefault(Ledger.RoadFare) && p.DpSpent.ContainsKey(Ledger.RoadFare)
            && back.DpSpent.GetValueOrDefault(Ledger.RoadBus) == p.DpSpent.GetValueOrDefault(Ledger.RoadBus) && p.DpSpent.ContainsKey(Ledger.RoadBus));
        Check($"no ledger key starting with capsule is earned but its three sources ({Ledger.CapsuleRound}, {Ledger.CapsuleFinish}, {Ledger.CapsuleDepositBack}: the mix's "
              + $"{p.DpEarned.Count} sources, and the same after a save and load, each the same sum); {Ledger.CapsuleEntry}, {Ledger.CapsuleDeposit} and {Ledger.CapsuleFrame} "
              + $"come back as sinks ({back.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry):N0}, {back.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit):N0}, {back.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame):N0})",
            CapsuleEarnedOnlySources(p) && CapsuleEarnedOnlySources(back) && p.DpEarned.ContainsKey(Ledger.CapsuleRound)
            && new[] { Ledger.CapsuleRound, Ledger.CapsuleFinish, Ledger.CapsuleDepositBack }.All(k => back.DpEarned.GetValueOrDefault(k) == p.DpEarned.GetValueOrDefault(k))
            && back.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) == p.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) && p.DpSpent.ContainsKey(Ledger.CapsuleDeposit)
            && back.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) && p.DpSpent.ContainsKey(Ledger.CapsuleEntry)
            && back.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) == p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) && p.DpSpent.ContainsKey(Ledger.CapsuleFrame));
        Check($"no ledger key starting with album is ever earned (the mix's {p.DpEarned.Count} sources, and the same after a save and load); {Ledger.AlbumCover} is a sink only",
            !p.DpEarned.Keys.Any(k => k.StartsWith("album")) && !back.DpEarned.Keys.Any(k => k.StartsWith("album"))
            && back.DpSpent.GetValueOrDefault(Ledger.AlbumCover) == p.DpSpent.GetValueOrDefault(Ledger.AlbumCover) && p.DpSpent.ContainsKey(Ledger.AlbumCover));
        back.NewGamePlus();
        Check("New Game+ keeps the ledger", back.DpEarned.Count == p.DpEarned.Count + 1 && back.DpSpent.Count == p.DpSpent.Count);

        // The deck-completion services stop at a deck's 3, copies at the Grading Desk counted: own 3, send one away, and neither the trader nor a recipe takes a 4th.
        const uint ash = 14558127;
        var capped = Profile.New(starter, cards, printings);
        capped.Dp = 100000;
        capped.Tokens = 10;
        for (int i = 0; i < Collection.DeckCopies; i++) capped.Collection.Add(ash, printings.Commonest(ash, 0), 1, CopySource.Shop, 300);
        GradingDesk.Submit(capped, capped.Collection.CopiesOf(ash).First(), express: false, none);
        var ashRecipe = new Deck { Name = "ash-test" };
        for (int i = 0; i < Collection.DeckCopies; i++) ashRecipe.Main.Add(ash);
        var traderSays = CardTrader.Blocked(ash, capped, 2026, printings, cards);
        int completed = RecipeShop.Complete(ashRecipe, capped, Banlist.None, 2026, printings, cards, 300, Ledger.MakeItYours);
        Check($"own 3, send 1 to grading: the trader refuses a 4th (\"{traderSays}\"), the recipe misses nothing and Make it yours buys nothing",
            capped.Collection.Count(ash) == 2 && traderSays == $"you already have {Collection.DeckCopies}" && !CardTrader.Trade(ash, capped, 2026, printings, cards)
            && RecipeShop.Missing(ashRecipe, capped, Banlist.None, 2026, printings, cards).Count == 0 && completed == 0 && capped.Collection.Owned(ash) == 3);

        // A structure deck's refund for extra copies is at most half its price (a deck bought three times: the 2nd and 3rd are all extras).
        var builder = Profile.New(starter, cards, printings);
        builder.Earn(Ledger.Debug, 100000);
        var structureDeck = Deck.LoadYdk(structureFile);
        var refunds = new List<int>();
        foreach (var price in new[] { 1500, 1500, 1500, 400 })
        {
            int before = builder.DpEarned.GetValueOrDefault(Ledger.StructureRefund);
            builder.BuyStructureDeck(structureDeck, price, cards);
            refunds.Add(builder.DpEarned.GetValueOrDefault(Ledger.StructureRefund) - before);
        }
        var prices = new[] { 1500, 1500, 1500, 400 };
        Check($"a structure deck's refund is at most half its price (refunds {string.Join(", ", refunds.Select((r, i) => $"{r}/{prices[i]}"))})",
            refunds.Select((r, i) => r <= prices[i] / 2).All(x => x) && refunds[1] > 0);

        // These count their failures through Check (a closure over failures), so they run as statements: `failures += F(Check, ...)`
        // would read failures before F's checks add to it and lose them.
        KeepsakeChecks(Check, cards, root, printings, catalog, roster, circuits, library, starter);
        failures += KeepCopiesTest.Ledger(cards, root, printings, catalog, starter, roster, library);
        AcrossSaves(Check, cards, root, printings, catalog, starter);
        SourceGuard(Check, root);
        AlbumGuard(Check, root);
        RoadGuard(Check, root);
        CapsuleGuard(Check, root);
        failures += CampaignGates.Run(cards, root, printings, catalog, roster, circuits, library, guests, starter);
        return failures;
    }

    /// <summary>
    /// Every shop sink, one at a time, each followed by a save and a load (the next step plays on the loaded save): packs
    /// (a booster, a house pack, a box), a token, a recipe pack, a recipe outright, Make it yours, a structure deck, grading,
    /// a sale, a used-market buy, a special order. After each, the loaded save's Dp - StartingDp == Ledger.Net, the DP that
    /// moved is what the ledger moved, and the step's own sink or source moved by exactly the price the shop quoted before
    /// (no DP amount changed). Failures are counted by the caller's Check.
    /// </summary>
    private static int AcrossSaves(Action<string, bool> Check, ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, Deck starter)
    {
        Profile Prep(Profile x)
        {
            x.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            return x;
        }
        var s = Prep(Profile.New(starter, cards, printings));
        s.Collection.Salt = 20261105;
        s.Earn(Ledger.Debug, 400000);
        var rng = new Random(1105);
        int none(uint _) => 0;
        var rows = new List<string>();
        var bad = new List<string>();
        int saves = 0;
        // act: does the step on the save and returns the DP the shop quoted for it (before acting), or -1 when it failed.
        void Step(string kind, bool sink, Func<Profile, int> act)
        {
            int dp0 = s.Dp, net0 = Ledger.Net(s), k0 = (sink ? s.DpSpent : s.DpEarned).GetValueOrDefault(kind);
            int quoted = act(s);
            var path = Path.Combine(Path.GetTempPath(), $"ygo-ledger-saves-{Guid.NewGuid():N}.txt");
            s.Save(path);
            s = Prep(Profile.Load(path)!);
            File.Delete(path);
            saves++;
            int moved = (sink ? s.DpSpent : s.DpEarned).GetValueOrDefault(kind) - k0;
            bool ok = quoted > 0 && moved == quoted && s.Dp - dp0 == Ledger.Net(s) - net0 && Ledger.Net(s) == s.Dp - Profile.StartingDp;
            rows.Add($"{kind} {(sink ? "-" : "+")}{moved:N0}");
            if (!ok) bad.Add($"{kind} (quoted {quoted}, ledger {moved}, Dp {s.Dp - dp0:+#,0;-#,0;0}, net {Ledger.Net(s) - net0:+#,0;-#,0;0})");
        }

        var set = catalog.Sets.First(x => x.Price > 0);
        for (int i = 0; i < 3; i++)
            Step(set.Sink, true, p => { if (!p.Spend(set.Sink, set.Price)) return -1; p.OpenPack(set, rng, out _); return set.Price; });
        var recipe = Deck.LoadYdk(Path.Combine(root, "decks", "history", "mitsurugi.ydk"));
        recipe.Name = "mitsurugi";
        Step(Ledger.SelectionPacks, true, p =>
        {
            var house = SelectionPacks.Build("mitsurugi", "SP-mitsurugi", recipe.Main.Select(c => Banlist.BaseCode(c, cards)), p, 2026, printings, cards);
            if (!p.Spend(house.Sink, house.Price)) return -1;
            p.OpenPack(house, rng, out _);
            return house.Price;
        });
        Step(Ledger.Boxes, true, p => { int price = ShopPrices.Box(set); BoosterBox.Open(p, set, price, rng); return price; });
        for (int i = 0; i < 2; i++)
            Step(Ledger.Tokens, true, p => { int price = DpServices.TokenPrice(p); return DpServices.BuyToken(p) ? price : -1; });
        Step(Ledger.RecipePack, true, p => RecipeShop.OpenPack(recipe, p, Banlist.None, 2026, printings, cards, rng, 450).Count > 0 ? 450 : -1);
        Step(Ledger.RecipeOutright, true, p =>
        {
            int price = RecipeShop.CompletePrice(recipe, p, Banlist.None, 2026, printings, cards, 450);
            return RecipeShop.Complete(recipe, p, Banlist.None, 2026, printings, cards, 450) > 0 ? price : -1;
        });
        var other = Deck.LoadYdk(Path.Combine(root, "decks", "history", "goat-control.ydk"));
        Step(Ledger.MakeItYours, true, p =>
        {
            int price = RecipeShop.CompletePrice(other, p, Banlist.None, 9999, printings, cards, 300);
            return RecipeShop.Complete(other, p, Banlist.None, 9999, printings, cards, 300, Ledger.MakeItYours) > 0 ? price : -1;
        });
        var structureFile = Directory.GetFiles(Path.Combine(root, "decks", "structure"), "*.ydk").OrderBy(f => f).First();
        Step(Ledger.Structure, true, p => p.BuyStructureDeck(Deck.LoadYdk(structureFile), 1500, cards) > 0 ? 1500 : -1);
        Step(Ledger.Grading, true, p =>
        {
            var copy = p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk && !c.IsSlab).OrderByDescending(c => p.Collection.Value(c)).First();
            int fee = GradingDesk.FeeFor(p.Collection, copy, express: true);
            return GradingDesk.Submit(p, copy, express: true, none) > 0 ? fee : -1;
        });
        for (int i = 0; i < 2; i++)
            Step(Ledger.Sell, false, p =>
            {
                var copy = p.Collection.All.Where(c => c.Paid > 0 && !c.AtDesk && p.Collection.SellPrice(c) > 0).OrderByDescending(c => p.Collection.SellPrice(c)).First();
                int price = p.Collection.SellPrice(copy);
                return SellDesk.Sell(p, copy, none) == price ? price : -1;
            });
        var poolCodes = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Length > 1).Take(300).Select(c => c.Code).ToList();
        for (int i = 0; i < 2; i++)
            Step(Ledger.Used, true, p =>
            {
                var listing = UsedMarket.Listings(p, poolCodes, 2026, printings, cards).FirstOrDefault(l => UsedMarket.Blocked(p, l) == null);
                return listing != null && UsedMarket.Buy(p, listing) >= 0 ? listing.Price : -1;
            });
        Step(Ledger.Order, true, p =>
        {
            var code = poolCodes.First(c => UsedMarket.Orderable(c, printings, cards).Count > 0 && p.Collection.Owned(c) == 0);
            var rarity = UsedMarket.Orderable(code, printings, cards).Last();
            int price = UsedMarket.OrderPrice(code, rarity, printings, cards);
            return UsedMarket.Order(p, code, rarity, 2026, printings, cards) != null ? price : -1;
        });
        // The Borrowed Road (ENDGAME-ECONOMY 6): a fare (the run then saved and loaded mid-way, then forfeited in the next step) and bus stage 1.
        var roadRoster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var road = Road.Load(Path.Combine(root, "campaign"), roadRoster);
        if (road.Pool.Count > 0)
        {
            Step(Ledger.RoadFare, true, p =>
            {
                p.LibraryOpen = true;
                int fare = road.Fare(0);
                return RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]) != null ? fare : -1;
            });
            Step(Ledger.RoadBus, true, p =>
            {
                bool live = p.Road.Active != null; // the run came back through the save
                RoadPlay.Forfeit(p);
                int price = road.BusStages.FirstOrDefault(b => b.Stage == p.Road.BusStage + 1)?.Dp ?? -1;
                return live && RoadPlay.PayBus(p, road) ? price : -1;
            });
        }
        else Check("road.txt loads for the across-saves steps", false);
        // The Album's covers (JAK-41, ALBUM-NEXT-ECONOMY 8.1 check 6): two bought, each then saved and loaded; the albumcover and
        // albumwear lines come back, and an old save without them reads as Gus's Old Album and still balances.
        var covers = CoverCatalog.Load(Path.Combine(root, "campaign", CoverCatalog.FileName));
        var oldNoCovers = (s.CoverWorn, s.CoversBought.Count, Ledger.Net(s) == s.Dp - Profile.StartingDp);
        foreach (var cover in covers.All.Where(c => c.Tier == CoverTier.Premium).Take(2))
            Step(Ledger.AlbumCover, true, p => { p.LibraryOpen = true; return AlbumCovers.BuyCover(p, covers, cover.Id) ? cover.Price : -1; });
        var twoCovers = covers.All.Where(c => c.Tier == CoverTier.Premium).Take(2).Select(c => c.Id).ToList();
        Check($"covers across saves: an old save reads as the default cover ({(oldNoCovers.CoverWorn.Length == 0 ? "Gus's Old Album" : oldNoCovers.CoverWorn)}, {oldNoCovers.Count} bought) and balances; "
              + $"after two buys and loads, albumcover ({string.Join(", ", s.CoversBought.OrderBy(x => x))}) and albumwear ({s.CoverWorn}) came back",
            oldNoCovers.CoverWorn == "" && oldNoCovers.Count == 0 && oldNoCovers.Item3 && s.CoversBought.SetEquals(twoCovers) && s.CoverWorn == twoCovers[1]
            && AlbumCovers.Worn(s, covers).Id == twoCovers[1]);
        Check($"across {saves} saves (each sink, then save and load): the loaded save's Dp - {Profile.StartingDp:N0} == Ledger.Net every time "
              + $"(now {s.Dp - Profile.StartingDp:N0} == {Ledger.Net(s):N0}), and each step moved its own line by the price quoted ({string.Join(", ", rows)})"
              + (bad.Count > 0 ? "; WRONG: " + string.Join("; ", bad) : ""),
            bad.Count == 0 && rows.Count == saves && Ledger.Net(s) == s.Dp - Profile.StartingDp);
        return 0;
    }

    /// <summary>
    /// Keepsakes (JAK-42, ALBUM-NEXT-ECONOMY 8.1 checks 7-12, with spec change 3: no keepsake is ever graded): a profile granted
    /// gus-album as a Starlight Rare slab 10 (the worst case) and a Raw road:3. The grant writes no ledger line and gives once (also
    /// after New Game+); the Sell desk refuses both (still with Paid raised by hand), Sell spares skips them; the Grading Desk refuses
    /// submit (standard, express), crack and a Raw submit; Orvel's Stakeable leaves one out, Blocked refuses it, Hold moves nothing;
    /// the bond trade never offers or takes one; the arrival rule never counts or displaces one (under KeepRule.Three too). Each
    /// is set up so it would pass without its rule (the copy is worth enough, spare, and matches Orvel's binder). Check 13 (the
    /// copy line, the loaner clone) is `--album-test`'s section 13.6.
    /// </summary>
    private static int KeepsakeChecks(Action<string, bool> Check, ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        List<Personality> roster, Circuits circuits, Library library, Deck starter)
    {
        int none(uint _) => 0;
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck? LoadDeck(string name) { if (!deckFiles.TryGetValue(name, out var f)) return null; var d = Deck.LoadYdk(f); d.Name = name; return d; }
        var unlocks = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), LoadDeck, catalog);
        var alley = AlleyTest.Load(cards, root, printings, roster, library);
        var p = AlleyTest.OrvelOpen(starter, cards, printings, library, 0x4EE95A4E, dp: 200000);
        (int, int, int) Ledgers() => (p.Dp, p.DpSpent.Values.Sum(), p.DpEarned.Values.Sum());
        // The worst case (ALBUM-NEXT-ECONOMY 5.2): a Starlight Rare printing, granted as a Gem Mint slab.
        var starlight = cards.All.Where(c => c.Alias == 0 && printings.Of(c.Code, 0).Any(x => x.Rarity == Rarity.StarlightRare)).Select(c => c.Code)
            .OrderByDescending(c => Pricing.Basis(Rarity.StarlightRare, printings.Commonest(c, 0))).ThenBy(c => c).First();
        const uint blueEyes = 89631139;
        var l0 = Ledgers();
        var gus = unlocks.GiveKeepsake(p, starlight, Rarity.StarlightRare, 10, Keepsakes.GusAlbum);
        var road = unlocks.GiveKeepsake(p, blueEyes, printings.Commonest(blueEyes, 0), 0, "road:3");
        if (gus == null || road == null) { Check("the keepsakes for the checks are granted", false); return 0; }
        bool granted = Ledgers() == l0 && gus.Paid == 0 && gus.Source == CopySource.Reward && gus.Keepsake == Keepsakes.GusAlbum
                       && gus.Slab == 10 && road.Slab == 0 && road.Paid == 0 && p.Collection.Value(gus) >= 10000;
        var again = unlocks.GiveKeepsake(p, starlight, Rarity.StarlightRare, 10, Keepsakes.GusAlbum);
        var ngPath = Path.Combine(Path.GetTempPath(), $"ygo-keepsake-{Guid.NewGuid():N}.txt");
        p.Save(ngPath);
        var ng = Profile.Load(ngPath)!;
        File.Delete(ngPath);
        ng.NewGamePlus();
        Check($"a keepsake grant writes no ledger line: Paid 0, Source Reward, the flag (a Starlight Gem Mint slab worth {p.Collection.Value(gus):N0}, and a Raw road:3); "
              + "a second grant of the same id gives nothing, after New Game+ too",
            granted && again == null && unlocks.GiveKeepsake(ng, starlight, Rarity.StarlightRare, 10, Keepsakes.GusAlbum) == null && ng.Collection.All.Count(c => c.IsKeepsake) == 2);

        // 8. The Sell desk (and the van, through it), even once Paid has risen (a fee or a buy-back standing in).
        int sell0 = p.DpEarned.GetValueOrDefault(Ledger.Sell), dp0 = p.Dp;
        var says = SellDesk.Blocked(p, gus, none);
        bool sellOk = says == Keepsakes.SellGus && SellDesk.Sell(p, gus, none) == 0 && SellDesk.Blocked(p, road, none) == Keepsakes.SellRoad;
        gus.Paid = road.Paid = 5000;
        sellOk &= SellDesk.Blocked(p, gus, none) == Keepsakes.SellGus && SellDesk.Sell(p, gus, none) == 0 && SellDesk.Sell(p, road, none) == 0
                  && p.Collection.SellPrice(gus) == 0 && SellDesk.SellSpares(p, new[] { gus, road }) == 0
                  && !p.Collection.Spares(none, new HashSet<int>()).Any(c => c.IsKeepsake);
        Check($"the Sell desk refuses a keepsake first (\"{says}\"; the road's \"{Keepsakes.SellRoad}\"), still with Paid set to 5,000 by hand; Sell, Sell spares and Spares sell or list neither; DP and {Ledger.Sell} unchanged",
            sellOk && p.Dp == dp0 && p.DpEarned.GetValueOrDefault(Ledger.Sell) == sell0 && p.Collection.CopiesOf(gus.Code).Contains(gus) && p.Collection.CopiesOf(road.Code).Contains(road));

        // 9. The Grading Desk: submit (standard, express), crack, a Raw keepsake's submit (spec change 3).
        var before = (p.Dp, gus.Paid, gus.Slab, gus.Floor, gus.Submissions, p.DpSpent.GetValueOrDefault(Ledger.Grading));
        var deskSays = GradingDesk.Blocked(p, gus, false, none);
        int std = GradingDesk.Submit(p, gus, false, none), exp = GradingDesk.Submit(p, gus, true, none);
        GradingDesk.Crack(p, gus);
        int raw = GradingDesk.Submit(p, road, true, none);
        Check($"the Grading Desk refuses a keepsake (\"{deskSays}\"): submit standard and express return 0, crack leaves Slab {gus.Slab} (\"{GradingDesk.CrackBlocked(gus)}\"), "
              + $"a Raw keepsake's submit too (\"{GradingDesk.Blocked(p, road, true, none)}\"); DP, Paid, Slab, Floor and {Ledger.Grading} unchanged",
            deskSays == Keepsakes.DeskGus && std == 0 && exp == 0 && raw == 0 && GradingDesk.CrackBlocked(gus) == Keepsakes.DeskGus
            && GradingDesk.Blocked(p, road, true, none) == Keepsakes.DeskRoad && !gus.AtDesk && !road.AtDesk && road.Slab == 0
            && (p.Dp, gus.Paid, gus.Slab, gus.Floor, gus.Submissions, p.DpSpent.GetValueOrDefault(Ledger.Grading)) == before);

        // 10. Orvel's Table: a keepsake that matches his binder and is worth more than anything else you'd stake.
        int orvel = alley.Data.IndexOf("orvels-table");
        foreach (var o in BackAlley.Lineup(p, alley.Data, orvel, alley.Ctx)) Ante.Binder(p, o.Binder, alley.Ctx);
        var spare = AlleyTest.SpareFor(p, alley, 0.0);
        var match = AlleyTest.SpareFor(p, alley, 1.0);
        p.Collection.Remove(match);
        match.Keepsake = "road:7";
        p.Collection.Insert(match);
        var seat = BackAlley.Lineup(p, alley.Data, orvel, alley.Ctx).First(o => o.Seat == BackAlley.NextSeat(p, alley.Data, orvel));
        var stakeable = Ante.Stakeable(p, none, AlleyEconomy.OrvelMinCard);
        var theirs = Ante.Next(p, seat.Binder, alley.Ctx, match);
        var orvelSays = Ante.Blocked(p, AlleyTier.Orvel, theirs, match, none, alley.Ctx);
        int orvelDp = p.Dp;
        var held = Ante.Hold(p, alley.Data, orvel, seat, match, none, alley.Ctx);
        bool spareOk = stakeable.Contains(spare) && Ante.Blocked(p, AlleyTier.Orvel, Ante.Next(p, seat.Binder, alley.Ctx, spare), spare, none, alley.Ctx) == null;
        Check($"Orvel's Table: Stakeable leaves keepsakes out ({stakeable.Count} stakeable, the slab matching his binder not among them), Blocked refuses one ({orvelSays}), Hold returns null and nothing moves "
              + "(the copy still yours, no stake held); an ordinary spare still stakes",
            theirs != null && !stakeable.Any(c => c.IsKeepsake) && orvelSays == Keepsakes.OrvelRefusal && held == null && p.AnteLive == null && p.Dp == orvelDp
            && p.Collection.CopiesOf(match.Code).Contains(match) && spareOk);

        // 11. The bond trade: a keepsake worth the trade (its card dearer in tokens than the take) is never offered or taken.
        var trader = roster.Select(r => r.Id).Where(id => unlocks.DeckCards(id).Count > 0 && id != "kit").OrderBy(id => id, StringComparer.Ordinal)
            .First(id => { p.Unlocks.Add("bondtrade:" + id); var n = unlocks.TradeOffers(p, id).Count; p.Unlocks.Remove("bondtrade:" + id); return n >= 2; });
        p.Unlocks.Add("bondtrade:" + trader);
        var offers = unlocks.TradeOffers(p, trader);
        uint take = offers.Last();
        var gift = p.Collection.NewCopy(offers.First(), printings.Commonest(offers.First(), 0), CopySource.Reward);
        gift.Keepsake = "road:9";
        p.Collection.Insert(gift);
        var gives = unlocks.TradeGives(p, take, none);
        var traded = unlocks.Trade(p, trader, take, gift, none, out var tradeSays);
        Check($"the bond trade ({trader}, {cards.Get(take)?.Name} for a keepsake {cards.Get(gift.Code)?.Name}, dearer in tokens): TradeGives leaves it out ({gives.Count} offered), Trade refuses it (\"{tradeSays}\"); still owned, no trade spent",
            CardTrader.Cost(gift.Code, printings, cards) >= CardTrader.Cost(take, printings, cards) && !gives.Contains(gift) && !gives.Any(c => c.IsKeepsake) && traded == null
            && tradeSays == Keepsakes.TradeRefusal && p.Collection.CopiesOf(gift.Code).Contains(gift) && unlocks.CanTrade(p, trader));

        // 12. The arrival rule: a keepsake never counts toward a version's three, and is never displaced (KeepRule.Three too).
        var q = new Profile();
        q.Collection.Salt = 0xA77;
        q.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        CardCopy Raw(Profile owner, int grade, string keepsake = "")
        {
            var c = owner.Collection.NewCopy(blueEyes, Rarity.UltraRare, CopySource.Pack);
            c.Grade = grade;
            c.Paid = 100;
            c.Keepsake = keepsake;
            return c;
        }
        q.Collection.Insert(Raw(q, 8, "road:3"));
        q.Collection.Insert(Raw(q, 8));
        q.Collection.Insert(Raw(q, 8));
        int identicalWithTwo = q.Collection.Identical(Raw(q, 8));
        var third = q.Collection.Take(Raw(q, 8));
        int identicalWithThree = q.Collection.Identical(Raw(q, 8));
        var fourth = q.Collection.Take(Raw(q, 8));
        bool keepsakeArrives = q.Collection.WouldKeep(Raw(q, 8, "road:5")) && q.Collection.Take(Raw(q, 8, "road:5")).Kept;
        // KeepRule.Three: the keepsake is the lowest-valued Raw copy (Near Mint beside Mint ones), so the old rule would push it out.
        var r3 = new Profile();
        r3.Collection.Salt = 0xA78;
        r3.Collection.CommonestOf = q.Collection.CommonestOf;
        var low = Raw(r3, 7, "road:3");
        r3.Collection.Insert(low);
        r3.Collection.Insert(Raw(r3, 9));
        r3.Collection.Insert(Raw(r3, 9));
        var saved = Collection.Keep;
        Collection.Keep = Collection.KeepRule.Three;
        Added pulled, keepPulled;
        try { pulled = r3.Collection.Take(Raw(r3, 9)); keepPulled = r3.Collection.Take(Raw(r3, 7, "road:6")); }
        finally { Collection.Keep = saved; }
        Check($"arrival: beside a keepsake, two identical Raw copies count {identicalWithTwo} and a third is kept; with three, Identical counts {identicalWithThree} (not 4) and a 4th sells; "
              + $"a keepsake always arrives; under KeepRule.Three a 4th pull never displaces the keepsake ({(pulled.Replaced == null ? (pulled.Kept ? "nothing" : "the pull itself sold") : "a " + pulled.Replaced)} went) and a keepsake joins whatever is owned",
            identicalWithTwo == 2 && third.Kept && identicalWithThree == 3 && !fourth.Kept && keepsakeArrives
            && r3.Collection.CopiesOf(blueEyes).Contains(low) && pulled.Replaced == null && keepPulled.Kept && keepPulled.Replaced == null && r3.Collection.Owned(blueEyes) == 4);
        return 0;
    }

    /// <summary>
    /// SourceGuard for the Album (ALBUM-NEXT-ECONOMY 8.3): in the Album's engine files (Album*.cs, Covers.cs, Keepsakes.cs) no
    /// `.Earn(` and every `.Spend(` at an album.* kind (Ledger.AlbumCover); and `Keepsake =` is assigned, in the whole engine, only
    /// in CardUnlocks.GiveKeepsake, the save's readers (Profile.Load, Profile.ReadCopy), the loaner clone (Loaners.Borrowed) and the
    /// field's own declaration. Comments and strings are blanked first (<see cref="CodeOnly"/>). A probe file shows each form caught.
    /// </summary>
    private static int AlbumGuard(Action<string, bool> Check, string root)
    {
        var engine = Path.Combine(root, "src", "Ygo.Engine");
        if (!Directory.Exists(engine)) { Console.WriteLine("  (the Album source scan is skipped: no src/Ygo.Engine here)"); return 0; }
        var earn = new System.Text.RegularExpressions.Regex(@"\.\s*Earn\s*\(");
        var spend = new System.Text.RegularExpressions.Regex(@"\.\s*Spend\s*\(\s*(?<kind>[^,()]*)");
        var keep = new System.Text.RegularExpressions.Regex(@"(?<![\w])Keepsake\s*=(?![=>])");
        var allowedKeep = new HashSet<string> { "CardUnlocks.cs|GiveKeepsake", "Profile.cs|Load", "Profile.cs|ReadCopy", "DeckAccess.cs|Borrowed", "Profile.cs|(field)" };
        // RoadPlay.RecordDuel may set its result's Keepsake (RoadDuelResult.Keepsake: the CardCopy GiveKeepsake returned, ROAD-BUILD-SPEC 2),
        // and only on the result object (receiver res or result); a copy's Keepsake set there is caught like anywhere else.
        var resultKeep = new System.Text.RegularExpressions.Regex(@"\b(?:res|result)\s*\.\s*$");
        var allowedSpend = new HashSet<string> { "Ledger.AlbumCover", "Sink", "AlbumCovers.Sink" };
        bool IsAlbumFile(string name) => name.StartsWith("Album", StringComparison.Ordinal) || name is "Covers.cs" or "Keepsakes.cs";
        List<string> Scan(string fileName, string code)
        {
            var bad = new List<string>();
            var methodAt = MethodsOf(code);
            string At(int i) => $"{fileName}:{code.Take(i).Count(c => c == '\n') + 1}";
            if (IsAlbumFile(fileName))
            {
                foreach (System.Text.RegularExpressions.Match m in earn.Matches(code)) bad.Add($"{At(m.Index)}: an Earn in {methodAt(m.Index) ?? "(no method)"}");
                foreach (System.Text.RegularExpressions.Match m in spend.Matches(code))
                {
                    var kind = m.Groups["kind"].Value.Trim();
                    if (!allowedSpend.Contains(kind)) bad.Add($"{At(m.Index)}: a Spend at {kind}");
                }
            }
            foreach (System.Text.RegularExpressions.Match m in keep.Matches(code))
            {
                var where = fileName + "|" + (methodAt(m.Index) ?? "(field)");
                if (where == "RoadPlay.cs|RecordDuel" && resultKeep.IsMatch(code.Substring(Math.Max(0, m.Index - 40), m.Index - Math.Max(0, m.Index - 40)))) continue;
                if (!allowedKeep.Contains(where)) bad.Add($"{At(m.Index)}: Keepsake assigned in {where}");
            }
            return bad;
        }
        var stray = new List<string>();
        int scanned = 0, albumFiles = 0, spends = 0;
        foreach (var file in Directory.GetFiles(engine, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            scanned++;
            var name = Path.GetFileName(file);
            var code = CodeOnly(File.ReadAllText(file));
            if (IsAlbumFile(name)) { albumFiles++; spends += spend.Matches(code).Count; }
            stray.AddRange(Scan(name, code));
        }
        // The scan on made-up files: an Earn, a Spend at another kind, and Keepsake set outside the allowed methods are each caught;
        // the allowed forms, comparisons, comments and strings are not.
        const string probe = "static class AlbumProbe {\n void A(Profile p, CardCopy c) { p.Earn(Ledger.Sell, 5); p.Spend(Ledger.Mats, 5); p.Spend(Ledger.AlbumCover, 5); c.Keepsake = \"x\"; }\n"
            + " void B(CardCopy c) { var n = new CardCopy { Keepsake = \"y\" }; bool k = c.IsKeepsake; bool e = c.Keepsake == \"z\"; // p.Earn(1); c.Keepsake = \"w\";\n  var s = \"p.Earn( Keepsake = \"; }\n}\n";
        var probed = Scan("AlbumProbe.cs", CodeOnly(probe));
        const string allowedProbe = "class CardUnlocks {\n public CardCopy GiveKeepsake(CardCopy copy) { copy.Keepsake = \"gus\"; return copy; }\n}\n";
        bool probeOk = probed.Count == 4 && probed.Count(x => x.Contains("an Earn")) == 1 && probed.Count(x => x.Contains("Spend at Ledger.Mats")) == 1
                       && probed.Count(x => x.Contains("Keepsake assigned in AlbumProbe.cs|A")) == 1 && probed.Count(x => x.Contains("Keepsake assigned in AlbumProbe.cs|B")) == 1
                       && Scan("CardUnlocks.cs", CodeOnly(allowedProbe)).Count == 0;
        // RecordDuel: the result's Keepsake passes, a copy's Keepsake set in the same method is caught.
        const string recordProbe = "static class RoadPlay {\n static RoadDuelResult RecordDuel(CardCopy copy, RoadDuelResult res) { res.Keepsake = u.GiveKeepsake(); result.Keepsake = null; copy.Keepsake = \"road:1\"; return res; }\n}\n";
        var recordHits = Scan("RoadPlay.cs", CodeOnly(recordProbe));
        probeOk &= recordHits.Count == 1 && recordHits[0].Contains("Keepsake assigned in RoadPlay.cs|RecordDuel");
        if (!probeOk) stray.Add("the scan's own probe: " + string.Join(" | ", probed.Concat(recordHits)));
        Check($"the Album's engine files ({albumFiles}) never Earn and Spend only at {Ledger.AlbumCover} ({spends} Spend calls), and Keepsake is set only in GiveKeepsake, the save readers "
              + $"and the loaner clone ({scanned} engine files scanned; the probe catches each form)" + (stray.Count > 0 ? "; outside them: " + string.Join(" | ", stray) : ""),
            stray.Count == 0 && albumFiles >= 4 && spends >= 1);
        return 0;
    }

    /// <summary>
    /// Gus's Time Capsule's source rules (JAK-54 T5; CAPSULE-BUILD-SPEC 5 "The same, in source"), the Road guard's shape. Scanned: the
    /// engine's src/Ygo.Engine/Campaign/Capsule*.cs and the Unity capsule files named in <c>unityFiles</c> below (U1 only adds paths; a
    /// listed file not there yet is skipped and counted). Forbidden in them: PayDuel, AddExp, AddWin, AfterDuel(, Calendar.Count,
    /// Calendar?.Count, TurnIfDue, NoteResult, CheckSets, OpenPack, AddPulled, GiveKeepsake, HoldStake, _library.Save, RecordSeen, a
    /// LiveDuel write (the capsule's token is Live; reads are fine), writes to Tokens, Exp and DuelsPlayed, record writes (Wins[...],
    /// Losses[...], MatchWins, LibraryWins, LossStreaks, Unlocks), and the Road's collection rule (any Collection mention, and the
    /// collection mutators by name) with the allowed sites as built: Collection.Salt and the constant Collection.DeckCopies anywhere; the
    /// Collection type only inside CapsuleRun.Pile in Capsule.cs; in Unity, DeckEditor.OpenCapsule's pile parameter. .Spend( only with
    /// Ledger.CapsuleEntry and Ledger.CapsuleDeposit in CapsulePlay.cs|Start and Ledger.CapsuleFrame in CapsulePlay.cs|BuyFrame (none in
    /// Unity). .Earn( (JAK-153) at exactly three sites, one each: Ledger.CapsuleRound in CapsulePlay.cs|RecordDuel, Ledger.CapsuleFinish and
    /// Ledger.CapsuleDepositBack in CapsulePlay.cs|Finish; any other Earn, any second one, and any in Unity is caught. CountCareer( nowhere
    /// in the engine's capsule files; in Unity in exactly DuelController.Capsule.cs|FinishCapsuleDuel (with CalendarEvents.Capsule) and
    /// CampaignState.Capsule.cs|SettleCapsuleLive (without), each holding one when its file exists. A probe of made-up files proves each
    /// pattern is caught in the method it sits in, and that the allowed forms, a comparison, a comment and a string literal are not.
    /// </summary>
    private static int CapsuleGuard(Action<string, bool> Check, string root)
    {
        // The Unity capsule files, one list: stage U1 adds paths here (relative to unity/Assets/Scripts).
        string[] unityFiles =
        {
            "CampaignState.Capsule.cs", "CampaignScreen.Capsule.cs", "CampaignScreen.CapsulePacks.cs", "CampaignScreen.CapsuleWall.cs",
            "DuelController.Capsule.cs", "DeckEditor.Capsule.cs",
        };
        var campaignDir = Path.Combine(root, "src", "Ygo.Engine", "Campaign");
        if (!Directory.Exists(campaignDir)) { Console.WriteLine("  (the capsule source scan is skipped: no src/Ygo.Engine here)"); return 0; }
        const System.Text.RegularExpressions.RegexOptions O = System.Text.RegularExpressions.RegexOptions.None;
        System.Text.RegularExpressions.Regex R(string pattern) => new System.Text.RegularExpressions.Regex(pattern, O);
        var forbidden = new (string what, System.Text.RegularExpressions.Regex re)[]
        {
            ("PayDuel", R(@"\bPayDuel\s*\(")),
            ("AddExp", R(@"\bAddExp\s*\(")),
            ("AddWin", R(@"\bAddWin\s*\(")),
            ("AfterDuel(", R(@"\bAfterDuel\s*\(")),
            ("Calendar.Count", R(@"\bCalendar\s*\??\s*\.\s*Count\b")),
            ("TurnIfDue", R(@"\bTurnIfDue\s*\(")),
            ("NoteResult", R(@"\bNoteResult\s*\(")),
            ("CheckSets", R(@"\bCheckSets\s*\(")),
            ("OpenPack", R(@"\bOpenPack\s*\(")),
            ("AddPulled", R(@"\bAddPulled\s*\(")),
            ("GiveKeepsake", R(@"\bGiveKeepsake\s*\(")),
            ("HoldStake", R(@"\bHoldStake\s*\(")),
            ("_library.Save", R(@"\b_library\s*\.\s*Save\s*\(")),
            ("RecordSeen", R(@"\bRecordSeen\s*\(")),
            ("a LiveDuel write", R(@"\bLiveDuel\s*(?:=(?![=>])|\?\?=)")),
            ("a Tokens write", R(@"\bTokens\s*(?:\+=|-=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bTokens\b")),
            ("an Exp write", R(@"\bExp\s*(?:\+=|-=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bExp\b")),
            ("a DuelsPlayed write", R(@"\bDuelsPlayed\s*(?:\+=|-=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bDuelsPlayed\b")),
            ("a record write", R(@"\b(?:Wins|Losses|MatchWins|LibraryWins|LossStreaks|Unlocks)\s*(?:\[[^\]]*\]\s*(?:\+=|-=|=(?![=>])|\+\+|--)|\.\s*(?:Add|TryAdd|Remove|Clear)\s*\()|(?:\+\+|--)\s*[\w.]*\b(?:Wins|Losses|MatchWins|LibraryWins|LossStreaks)\s*\[")),
            ("a collection change", R(@"\bCollection\b(?!\s*\.\s*(?:Salt|DeckCopies)\b)|\.\s*(?:AddPulled|AddOld|InsertAll|NewCopy|Resort|GiveGusKeepsake|Grant|GiveCard)\s*\(")),
            // A direct Dp write (the engine-wide scan blanks strings, so it can't see one inside an interpolation hole; this rule runs there too).
            ("a Dp write", R(@"\bDp\s*(?:\+=|-=|\*=|/=|%=|\?\?=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bDp\b|\b(?:out|ref)\s+[\w.]*\bDp\b")),
            // Collection.Salt is read only: =, op=, ++/--, out/ref are writes.
            ("a Salt write", R(@"\bCollection\s*\.\s*Salt\s*(?:\+=|-=|\*=|/=|%=|\^=|\|=|&=|<<=|>>=|\?\?=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bCollection\s*\.\s*Salt\b|\b(?:out|ref)\s+[\w.]*\bCollection\s*\.\s*Salt\b")),
        };
        var spend = R(@"\.\s*Spend\s*\(\s*(?<kind>[^,()]*)");
        var countCareer = R(@"\bCountCareer\s*\(");
        var spendAt = new Dictionary<string, string> { ["Ledger.CapsuleEntry"] = "CapsulePlay.cs|Start", ["Ledger.CapsuleDeposit"] = "CapsulePlay.cs|Start", ["Ledger.CapsuleFrame"] = "CapsulePlay.cs|BuyFrame" };
        // JAK-153: the capsule's four Earn sites, one each (CAPSULE-PAY-PROPOSAL R7; the review added the stranded sitting's deposit in Forfeit).
        var earn = R(@"\.\s*Earn\s*\(\s*(?<kind>[^,()]*)");
        var earnSites = new List<(string kind, string site)>
        {
            ("Ledger.CapsuleRound", "CapsulePlay.cs|RecordDuel"), ("Ledger.CapsuleFinish", "CapsulePlay.cs|Finish"),
            ("Ledger.CapsuleDepositBack", "CapsulePlay.cs|Finish"), ("Ledger.CapsuleDepositBack", "CapsulePlay.cs|Forfeit"),
        };
        // Every allowed Earn the scans found (engine code only, not the holes), as kind@site: each site must hold its kind exactly once.
        List<string> EarnCount(List<string> found) => earnSites.Where(es => found.Count(f => f == es.kind + "@" + es.site) != 1)
            .Select(es => $"{found.Count(f => f == es.kind + "@" + es.site)} Earn calls at {es.kind} in {es.site}, want exactly one").ToList();
        // The two Unity counts: the method, and whether its call passes the capsule's day event.
        var countAt = new Dictionary<string, bool> { ["DuelController.Capsule.cs|FinishCapsuleDuel"] = true, ["CampaignState.Capsule.cs|SettleCapsuleLive"] = false };
        // From an opening bracket at <paramref name="open"/>: the index of its match (or the end).
        static int Match(string code, int open, char o, char c)
        {
            for (int i = open, depth = 0; i < code.Length; i++)
            {
                if (code[i] == o) depth++;
                else if (code[i] == c && --depth == 0) return i;
            }
            return code.Length;
        }
        // Where the Collection type may appear in a file: CapsuleRun.Pile's declaration and body (Capsule.cs), OpenCapsule's pile parameter (DeckEditor.Capsule.cs).
        List<(int from, int to)> CollectionSites(string fileName, string code)
        {
            var sites = new List<(int, int)>();
            if (fileName == "Capsule.cs")
            {
                var cls = R(@"\bclass\s+CapsuleRun\b").Match(code);
                if (cls.Success)
                {
                    int bodyOpen = code.IndexOf('{', cls.Index);
                    int bodyClose = bodyOpen < 0 ? code.Length : Match(code, bodyOpen, '{', '}');
                    var pile = R(@"\bCollection\s+Pile\b").Match(code, cls.Index);
                    if (pile.Success && pile.Index < bodyClose)
                    {
                        int open = code.IndexOf('{', pile.Index);
                        if (open >= 0 && open < bodyClose) sites.Add((pile.Index, Match(code, open, '{', '}')));
                    }
                }
            }
            if (fileName == "DeckEditor.Capsule.cs")
                foreach (System.Text.RegularExpressions.Match m in R(@"\bOpenCapsule\s*\(").Matches(code))
                {
                    int open = code.IndexOf('(', m.Index);
                    int close = Match(code, open, '(', ')');
                    foreach (System.Text.RegularExpressions.Match prm in R(@"\bCollection\s*\??\s+pile\b").Matches(code.Substring(0, close), open))
                        sites.Add((prm.Index, prm.Index + 10));
                }
            return sites;
        }
        // code: the text the patterns run over (CodeOnly's, or the interpolation holes'); structure: the CodeOnly text the methods are read from.
        List<string> Scan(string fileName, string code, bool unity, string? structure = null, List<string>? earns = null)
        {
            bool holes = structure != null;
            structure ??= code;
            string Hole(string what) => holes ? "(in an interpolated string) " + what : what;
            var bad = new List<string>();
            var methodAt = MethodsOf(structure);
            string Key(int i) => fileName + "|" + (methodAt(i) ?? "(field)");
            string At(int i) => $"{fileName}:{code.Take(i).Count(c => c == '\n') + 1}";
            var sites = CollectionSites(fileName, structure);
            foreach (var (what, re) in forbidden)
                foreach (System.Text.RegularExpressions.Match m in re.Matches(code))
                {
                    if (what == "a collection change" && m.Value.StartsWith("Collection", StringComparison.Ordinal) && sites.Any(s => s.from <= m.Index && m.Index <= s.to)) continue;
                    bad.Add($"{At(m.Index)}: {Hole(what)} in {Key(m.Index)}");
                }
            foreach (System.Text.RegularExpressions.Match m in spend.Matches(code))
            {
                var kind = m.Groups["kind"].Value.Trim();
                if (unity || !spendAt.TryGetValue(kind, out var where) || where != Key(m.Index)) bad.Add($"{At(m.Index)}: {Hole("a Spend")} at {kind} in {Key(m.Index)}");
            }
            foreach (System.Text.RegularExpressions.Match m in earn.Matches(code))
            {
                var kind = m.Groups["kind"].Value.Trim();
                if (holes || unity || !earnSites.Contains((kind, Key(m.Index)))) bad.Add($"{At(m.Index)}: {Hole("an Earn")} at {kind} in {Key(m.Index)}");
                else earns?.Add(kind + "@" + Key(m.Index));
            }
            var counted = new Dictionary<string, int>();
            foreach (System.Text.RegularExpressions.Match m in countCareer.Matches(code))
            {
                var key = Key(m.Index);
                if (holes || !unity || !countAt.TryGetValue(key, out var withEvent)) { bad.Add($"{At(m.Index)}: {Hole("CountCareer")} in {key}"); continue; }
                counted[key] = counted.GetValueOrDefault(key) + 1;
                var args = code.Substring(m.Index, Match(code, code.IndexOf('(', m.Index), '(', ')') - m.Index);
                var events = R(@"\bCalendarEvents\s*\.\s*(\w+)").Matches(args).Select(x => x.Groups[1].Value).ToList();
                // FinishCapsuleDuel: CalendarEvents.Capsule and no other event, no ?: or ?. in the arguments. SettleCapsuleLive: no dayEvent, no event at all.
                if (withEvent && (!events.Contains("Capsule") || events.Any(e => e != "Capsule") || args.Contains('?')))
                    bad.Add($"{At(m.Index)}: CountCareer in {key} must pass CalendarEvents.Capsule, no other event and no ?: ({string.Join(",", events)})");
                if (!withEvent && (events.Count > 0 || R(@"\bdayEvent\b").IsMatch(args)))
                    bad.Add($"{At(m.Index)}: CountCareer in {key} must pass no dayEvent and no CalendarEvents ({string.Join(",", events)})");
            }
            if (unity && !holes)
                foreach (var key in countAt.Keys.Where(k => k.StartsWith(fileName + "|", StringComparison.Ordinal)))
                    if (counted.GetValueOrDefault(key) != 1) bad.Add($"{fileName}: {counted.GetValueOrDefault(key)} CountCareer calls in {key}, want exactly one");
            return bad;
        }
        // CodeOnly blanks string literals whole, interpolation holes included: a second pass runs the same rules over the holes alone.
        static int SkipLiteral(string t, int i)
        {
            int n = t.Length, j = i;
            bool verbatim = false, interp = false;
            while (j < n && (t[j] == '$' || t[j] == '@')) { verbatim |= t[j] == '@'; interp |= t[j] == '$'; j++; }
            if (j < n && t[j] == '\'')
            {
                j++;
                if (j < n && t[j] == '\\') j += 2; else j++;
                while (j < n && t[j] != '\'' && t[j] != '\n') j++;
                return Math.Min(n, j + 1);
            }
            if (j + 2 < n && t[j] == '"' && t[j + 1] == '"' && t[j + 2] == '"') { int e = t.IndexOf("\"\"\"", j + 3, StringComparison.Ordinal); return e < 0 ? n : e + 3; }
            if (j >= n || t[j] != '"') return i + 1;
            for (j++; j < n; j++)
            {
                char c = t[j];
                if (verbatim) { if (c == '"') { if (j + 1 < n && t[j + 1] == '"') { j++; continue; } return j + 1; } }
                else { if (c == '\\') { j++; continue; } if (c == '"') return j + 1; if (c == '\n') return j; }
                if (interp && c == '{') { if (j + 1 < n && t[j + 1] == '{') { j++; continue; } j = HoleEnd(t, j + 1); }
            }
            return n;
        }
        // From just after a hole's '{': the index of its closing '}'.
        static int HoleEnd(string t, int k)
        {
            int n = t.Length;
            for (int depth = 1; k < n; k++)
            {
                char h = t[k];
                if (h == '"' || h == '\'' || (h == '$' || h == '@') && k + 1 < n && (t[k + 1] == '"' || t[k + 1] == '$' || t[k + 1] == '@')) { k = SkipLiteral(t, k) - 1; continue; }
                if (h == '{') depth++;
                else if (h == '}' && --depth == 0) return k;
            }
            return n;
        }
        // The holes of every interpolated string (nested ones too), as (start, end) in t; comments are skipped.
        static List<(int from, int to)> Holes(string t)
        {
            var holes = new List<(int, int)>();
            int n = t.Length;
            for (int i = 0; i < n;)
            {
                char c = t[i];
                if (c == '/' && i + 1 < n && t[i + 1] == '/') { int e = t.IndexOf('\n', i); i = e < 0 ? n : e; continue; }
                if (c == '/' && i + 1 < n && t[i + 1] == '*') { int e = t.IndexOf("*/", i + 2, StringComparison.Ordinal); i = e < 0 ? n : e + 2; continue; }
                bool starts = c == '"' || c == '\'' || (c == '$' || c == '@') && i + 1 < n && (t[i + 1] == '"' || t[i + 1] == '$' || t[i + 1] == '@');
                if (!starts) { i++; continue; }
                int end = SkipLiteral(t, i);
                int q = i;
                bool interp = false;
                while (q < end && (t[q] == '$' || t[q] == '@')) { interp |= t[q] == '$'; q++; }
                if (interp && q < end && t[q] == '"')
                    for (int j = q + 1; j < end; j++)
                    {
                        if (t[j] == '{' && j + 1 < end && t[j + 1] == '{') { j++; continue; }
                        if (t[j] != '{') continue;
                        int close = HoleEnd(t, j + 1);
                        holes.Add((j + 1, close));
                        foreach (var (a, b) in Holes(t.Substring(j + 1, close - j - 1))) holes.Add((a + j + 1, b + j + 1));
                        j = close;
                    }
                i = end;
            }
            return holes;
        }
        string HoleCode(string raw)
        {
            var o = raw.Select(ch => ch == '\n' ? '\n' : ' ').ToArray();
            foreach (var (from, to) in Holes(raw))
            {
                var inner = CodeOnly(raw.Substring(from, Math.Max(0, to - from)));
                for (int k = 0; k < inner.Length; k++) if (inner[k] != ' ' && inner[k] != '\n') o[from + k] = inner[k];
            }
            return new string(o);
        }
        List<string> ScanFile(string fileName, string raw, bool unity, List<string>? earns = null)
        {
            var code = CodeOnly(raw);
            return Scan(fileName, code, unity, earns: earns).Concat(Scan(fileName, HoleCode(raw), unity, structure: code)).ToList();
        }

        var stray = new List<string>();
        var engineFiles = Directory.GetFiles(campaignDir, "Capsule*.cs").OrderBy(f => f, StringComparer.Ordinal).ToList();
        var earnsFound = new List<string>();
        foreach (var file in engineFiles) stray.AddRange(ScanFile(Path.GetFileName(file), File.ReadAllText(file), unity: false, earns: earnsFound));
        stray.AddRange(EarnCount(earnsFound));
        var unityDir = Path.Combine(root, "unity", "Assets", "Scripts");
        int unityScanned = 0, unityMissing = 0;
        foreach (var name in unityFiles)
        {
            var file = Path.Combine(unityDir, name);
            if (!File.Exists(file)) { unityMissing++; continue; }
            unityScanned++;
            stray.AddRange(ScanFile(name, File.ReadAllText(file), unity: true));
        }
        var engineNames = engineFiles.Select(Path.GetFileName).ToList();
        bool fourThere = new[] { "Capsule.cs", "Capsules.cs", "CapsulePlay.cs", "CapsuleVault.cs" }.All(engineNames.Contains);

        // The probe: made-up files. Each forbidden form in its own method is caught there; the allowed forms, comparisons, a comment and a string are not.
        const string probe = "static class CapsuleProbe {\n"
            + " void A(Profile p) { p.Earn(Ledger.Sell, 5); }\n void A2(Profile p) { p.Earn(Ledger.CapsuleRound, 600); }\n void B(Profile p) { Circuits.PayDuel(p); }\n void C(Profile p) { Leveling.AddExp(p, 9); }\n void D(Profile p) { p.AddWin(\"x\"); }\n"
            + " void E(Profile p) { u.AfterDuel(p, s, ctx, cal); }\n void F(Profile p) { _campaign.Calendar.Count(end, ev); }\n void G(Profile p) { _campaign.Calendar?.Count(end, null); }\n"
            + " void H(Profile p) { cal.TurnIfDue(); }\n void I(Profile p) { p.NoteResult(\"a\", 0); }\n void J(Profile p) { u.CheckSets(p); }\n void K(Profile p) { p.OpenPack(set, rng, out _); }\n"
            + " void L(Profile p) { col.AddPulled(1, r); }\n void M(Profile p) { u.GiveKeepsake(p, 1, r, 0, \"capsule:1\"); }\n void N(Profile p) { p.HoldStake(live); }\n void O(Profile p) { _library.Save(deck); }\n"
            + " void P(Profile p) { u.RecordSeen(p, \"x\"); }\n void Q(Profile p) { p.LiveDuel = null; }\n void S(Profile p) { p.Tokens += 1; }\n void T(Profile p) { p.Exp += 5; }\n"
            + " void U(Profile p) { p.DuelsPlayed++; }\n void V(Profile p) { p.Wins[\"v\"] = 1; }\n void W(Profile p) { ++p.Losses[\"v\"]; }\n void X(Profile p) { p.MatchWins.Add(\"m\", 1); }\n"
            + " void Y(Profile p) { p.LibraryWins[\"k\"] += 1; }\n void Y2(Profile p) { p.LossStreaks[\"k\"] = 0; }\n void Y3(Profile p) { p.Unlocks.Add(\"u\"); }\n"
            + " void Z1(Profile p) { var c = p.Collection; c.Add(1, r); }\n void Z2(Profile p) { p.Collection.InsertAll(x); }\n void Z3(Profile p) { Collection pile = null; }\n"
            + " void Z4(Profile p) { p.Spend(Ledger.CapsuleEntry, 700); }\n void Z5(Profile p) { p.Spend(Ledger.Mats, 5); }\n void Z6(Profile p) { s.CountCareer(null, ctx); }\n void Z7(Profile p) { p.Spend(Ledger.CapsuleDeposit, 750); }\n"
            + " void H1(Profile p) { var t = $\"{p.Earn(Ledger.Sell, 500)}\"; }\n void H2(Profile p) { var t = $@\"x {p.Spend(Ledger.Mats, 5)} y\"; }\n"
            + " void H3(Profile p) { var t = $\"a {$\"{p.Tokens++}\"} b\"; }\n void H4(Profile p) { var t = $\"{(p.Collection.Salt = 9)}\"; }\n void H5(Profile p) { var t = $\"{c.CountCareer(null, x)}\"; }\n"
            + " void S1(Profile p) { p.Collection.Salt = 5; }\n void S2(Profile p) { p.Collection.Salt++; }\n void S3(Profile p) { p.Collection.Salt ^= 1u; }\n void S4(Profile p) { Read(out p.Collection.Salt); }\n"
            + " void D1(Profile p) { p.Dp += 1; }\n void D2(Profile p) { var t = $\"{p.Dp += 1}\"; }\n void D3(Profile p) { var t = $\"{p.Dp:N0} {(p.Dp < 700)}\"; bool lo = p.Dp < 5 && p.Dp == 3; int spent = p.DpSpent.Count; }\n"
            + " void Ok(Profile p) { uint salt = p.Collection.Salt; int k = Collection.DeckCopies; bool a = p.LiveDuel != null; bool b = p.Road.LiveDuel == null; int e = p.Exp; int t = p.Tokens;\n"
            + "  bool w = p.Wins.ContainsKey(\"v\") && p.Losses[\"v\"] > 0 && p.DuelsPlayed >= 3 && e == p.Exp; var live = s.Live; s.Live = \"1.1.0\"; res.Wins = 3; var n = new CapsuleDuelResult { Wins = 1, Losses = 2 };\n"
            + "  var u = $\"{p.Collection.Salt:x8} {{p.Earn(1)}} {Collection.DeckCopies} {p.Exp == 3} {(p.Collection.Salt == 2 ? 1 : 0)}\"; var v = @\"p.Earn(\"\"x\"\")\"; char ch = '{';\n"
            + "  // p.Earn(Ledger.Sell, 5); p.Collection.Add(1); CountCareer(x); p.Tokens = 9; $\"{p.Earn(1)}\"\n  var q = \"p.Earn(1); Calendar.Count( CountCareer( p.Tokens = 1 Collection\"; /* p.Exp = 1; */ }\n}\n";
        var probed = ScanFile("CapsuleProbe.cs", probe, unity: false);
        string[] want =
        {
            "an Earn at Ledger.Sell in CapsuleProbe.cs|A", "an Earn at Ledger.CapsuleRound in CapsuleProbe.cs|A2", "PayDuel in CapsuleProbe.cs|B", "AddExp in CapsuleProbe.cs|C", "AddWin in CapsuleProbe.cs|D", "AfterDuel( in CapsuleProbe.cs|E",
            "Calendar.Count in CapsuleProbe.cs|F", "Calendar.Count in CapsuleProbe.cs|G", "TurnIfDue in CapsuleProbe.cs|H", "NoteResult in CapsuleProbe.cs|I", "CheckSets in CapsuleProbe.cs|J",
            "OpenPack in CapsuleProbe.cs|K", "AddPulled in CapsuleProbe.cs|L", "GiveKeepsake in CapsuleProbe.cs|M", "HoldStake in CapsuleProbe.cs|N", "_library.Save in CapsuleProbe.cs|O",
            "RecordSeen in CapsuleProbe.cs|P", "a LiveDuel write in CapsuleProbe.cs|Q", "a Tokens write in CapsuleProbe.cs|S", "an Exp write in CapsuleProbe.cs|T",
            "a DuelsPlayed write in CapsuleProbe.cs|U", "a record write in CapsuleProbe.cs|V", "a record write in CapsuleProbe.cs|W", "a record write in CapsuleProbe.cs|X",
            "a record write in CapsuleProbe.cs|Y", "a record write in CapsuleProbe.cs|Y2", "a record write in CapsuleProbe.cs|Y3", "a collection change in CapsuleProbe.cs|Z1",
            "a collection change in CapsuleProbe.cs|Z2", "a collection change in CapsuleProbe.cs|Z3", "a Spend at Ledger.CapsuleEntry in CapsuleProbe.cs|Z4",
            "a Spend at Ledger.Mats in CapsuleProbe.cs|Z5", "CountCareer in CapsuleProbe.cs|Z6",
            "(in an interpolated string) an Earn at Ledger.Sell in CapsuleProbe.cs|H1", "a Spend at Ledger.CapsuleDeposit in CapsuleProbe.cs|Z7", "(in an interpolated string) a Spend at Ledger.Mats in CapsuleProbe.cs|H2",
            "(in an interpolated string) a Tokens write in CapsuleProbe.cs|H3", "(in an interpolated string) a Salt write in CapsuleProbe.cs|H4",
            "(in an interpolated string) CountCareer in CapsuleProbe.cs|H5",
            "a Salt write in CapsuleProbe.cs|S1", "a Salt write in CapsuleProbe.cs|S2", "a Salt write in CapsuleProbe.cs|S3", "a Salt write in CapsuleProbe.cs|S4",
            "a Dp write in CapsuleProbe.cs|D1", "(in an interpolated string) a Dp write in CapsuleProbe.cs|D2",
        };
        var missed = want.Where(w => !probed.Any(x => x.EndsWith(w, StringComparison.Ordinal))).ToList();
        var okFlagged = probed.Where(x => x.EndsWith("|Ok", StringComparison.Ordinal) || x.EndsWith("|D3", StringComparison.Ordinal)).ToList();
        // The allowed forms, each in the file and method that may hold it; then the same forms one step off, each caught.
        var allowed = new List<string>();
        var allowedEarns = new List<string>();
        allowed.AddRange(ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static CapsuleRun Start(Profile p) { if (!p.Spend(Ledger.CapsuleEntry, 700)) return null; if (!p.Spend(Ledger.CapsuleDeposit, 750)) return null; uint s = p.Collection.Salt; return null; }\n"
            + " static CapsuleDuelResult RecordDuel(Profile p) { if (landed > 0) p.Earn(Ledger.CapsuleRound, landed); return null; }\n"
            + " static void Finish(Profile p) { p.Earn(Ledger.CapsuleFinish, pay); p.Earn(Ledger.CapsuleDepositBack, a.Deposit); }\n"
            + " static void Forfeit(Profile p) { int back = StrandedDeposit(s, data); if (back > 0) p.Earn(Ledger.CapsuleDepositBack, back); }\n"
            + " static bool BuyFrame(Profile p) { return p.Spend(Ledger.CapsuleFrame, 2500); }\n static int Copies() => Collection.DeckCopies;\n static uint SeedOf(Profile p) => p.Collection.Salt;\n}\n"), unity: false, earns: allowedEarns));
        allowed.AddRange(EarnCount(allowedEarns));
        // The count rule on its own: a second round-pay Earn, and a missing deposit-back Earn, each caught.
        var twoEarns = new List<string>();
        ScanFile("CapsulePlay.cs", "static class CapsulePlay {\n static void RecordDuel(Profile p) { p.Earn(Ledger.CapsuleRound, 1); p.Earn(Ledger.CapsuleRound, 2); }\n"
            + " static void Finish(Profile p) { p.Earn(Ledger.CapsuleFinish, 1); }\n}\n", unity: false, earns: twoEarns);
        allowed.AddRange(ScanFile("Capsule.cs", ("sealed class CapsuleRun {\n public Collection Pile\n {\n  get { var pile = new Collection(); pile.Add(1, r); return pile; }\n }\n}\nsealed class CapsuleState { }\n"), unity: false));
        allowed.AddRange(ScanFile("DeckEditor.Capsule.cs", ("partial class DeckEditor {\n public void OpenCapsule(Collection pile, Deck deck) { int n = pile.Count(1); }\n}\n"), unity: true));
        allowed.AddRange(ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel(int w) { if (!r.Recorded) return; _campaign.CountCareer(_stats, ctx, dayEvent: CalendarEvents.Capsule); }\n}\n"), unity: true));
        allowed.AddRange(ScanFile("CampaignState.Capsule.cs", ("partial class CampaignState {\n void SettleCapsuleLive() { CountCareer(null, ctx, queueScenes: true); }\n}\n"), unity: true));
        var offByOne = new List<(string what, List<string> hits)>
        {
            ("a second round-pay Earn and no deposit-back Earn", EarnCount(twoEarns)),
            ("the round pay earned in Finish", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void Finish(Profile p) { p.Earn(Ledger.CapsuleRound, 1); }\n}\n"), unity: false)),
            ("the round pay earned in Forfeit (a free forfeit that pays)", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void Forfeit(Profile p) { p.Earn(Ledger.CapsuleRound, 600); }\n}\n"), unity: false)),
            ("the finish earned in Forfeit", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void Forfeit(Profile p) { p.Earn(Ledger.CapsuleFinish, 1); }\n}\n"), unity: false)),
            ("the deposit back earned in SettleLive", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void SettleLive(Profile p) { p.Earn(Ledger.CapsuleDepositBack, 1); }\n}\n"), unity: false)),
            ("the deposit back earned in RecordDuel", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void RecordDuel(Profile p) { p.Earn(Ledger.CapsuleDepositBack, 1); }\n}\n"), unity: false)),
            ("the finish earned in another capsule file", ScanFile("Capsule.cs", ("sealed class CapsuleState {\n void Finish(Profile p) { p.Earn(Ledger.CapsuleFinish, 1); }\n}\n"), unity: false)),
            ("an Earn in a Unity file", ScanFile("CampaignState.Capsule.cs", ("partial class CampaignState {\n void SettleCapsuleLive() { CountCareer(null, ctx); Profile.Earn(Ledger.CapsuleRound, 1); }\n}\n"), unity: true)),
            ("an Earn of the round pay in an interpolated string in RecordDuel", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void RecordDuel(Profile p) { var t = $\"{p.Earn(Ledger.CapsuleRound, 1)}\"; }\n}\n"), unity: false)),
            ("the deposit spent in BuyFrame", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static bool BuyFrame(Profile p) { return p.Spend(Ledger.CapsuleDeposit, 1); }\n}\n"), unity: false)),
            ("a Spend of the frame in Start", ScanFile("CapsulePlay.cs", ("static class CapsulePlay {\n static void Start(Profile p) { p.Spend(Ledger.CapsuleFrame, 1); }\n}\n"), unity: false)),
            ("a Spend in a Unity file", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx, dayEvent: CalendarEvents.Capsule); p.Spend(Ledger.CapsuleEntry, 1); }\n}\n"), unity: true)),
            ("the Collection type outside Pile", ScanFile("Capsule.cs", ("sealed class CapsuleRun {\n public Collection Pile { get { return new Collection(); } }\n}\nsealed class CapsuleState { Collection Other; }\n"), unity: false)),
            ("a Collection parameter not OpenCapsule's pile", ScanFile("DeckEditor.Capsule.cs", ("partial class DeckEditor {\n void OpenOther(Collection pile) { }\n void OpenCapsule(Collection binder) { }\n}\n"), unity: true)),
            ("a third CountCareer", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx, dayEvent: CalendarEvents.Capsule); }\n void Again() { _campaign.CountCareer(_stats, ctx); }\n}\n"), unity: true)),
            ("a finished duel counted without the day event", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx); }\n}\n"), unity: true)),
            ("a duel left counted with the day event", ScanFile("CampaignState.Capsule.cs", ("partial class CampaignState {\n void SettleCapsuleLive() { CountCareer(null, ctx, dayEvent: CalendarEvents.Capsule); }\n}\n"), unity: true)),
            ("a settle point with no count", ScanFile("CampaignState.Capsule.cs", ("partial class CampaignState {\n void SettleCapsuleLive() { }\n}\n"), unity: true)),
            ("two counts in FinishCapsuleDuel", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx, dayEvent: CalendarEvents.Capsule); "
                + "_campaign.CountCareer(_stats, ctx, dayEvent: CalendarEvents.Capsule); }\n}\n"), unity: true)),
            ("SettleCapsuleLive passing CalendarEvents.Road", ScanFile("CampaignState.Capsule.cs", ("partial class CampaignState {\n void SettleCapsuleLive() { CountCareer(null, ctx, CalendarEvents.Road); }\n}\n"), unity: true)),
            ("a ternary in FinishCapsuleDuel's count", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx, "
                + "dayEvent: won ? CalendarEvents.Capsule : null); }\n}\n"), unity: true)),
            ("FinishCapsuleDuel passing a second event", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx, "
                + "dayEvent: CalendarEvents.Capsule, also: CalendarEvents.Road); }\n}\n"), unity: true)),
            ("a count in an interpolated string in FinishCapsuleDuel", ScanFile("DuelController.Capsule.cs", ("partial class DuelController {\n void FinishCapsuleDuel() { _campaign.CountCareer(_stats, ctx, "
                + "dayEvent: CalendarEvents.Capsule); Log($\"{_campaign.CountCareer(_stats, ctx, dayEvent: CalendarEvents.Capsule)}\"); }\n}\n"), unity: true)),
        };
        var notCaught = offByOne.Where(x => x.hits.Count == 0).Select(x => x.what).ToList();
        bool probeOk = missed.Count == 0 && okFlagged.Count == 0 && allowed.Count == 0 && notCaught.Count == 0;
        if (!probeOk)
            stray.Add($"the scan's own probe: missed {string.Join(", ", missed)}; the allowed method flagged: {string.Join(" | ", okFlagged)}; allowed forms flagged: {string.Join(" | ", allowed)}; "
                      + $"not caught: {string.Join(", ", notCaught)}");
        Check($"Gus's Time Capsule's source rules: the capsule's files Earn only at its four sites, once each ({Ledger.CapsuleRound} in CapsulePlay.RecordDuel, {Ledger.CapsuleFinish} and "
              + $"{Ledger.CapsuleDepositBack} in CapsulePlay.Finish, {Ledger.CapsuleDepositBack} in CapsulePlay.Forfeit for a sitting that can't be seated; found {string.Join(", ", earnsFound)}), and never pay a duel, add EXP or wins, count a duel (AfterDuel, Calendar.Count, TurnIfDue), open a pack, "
              + $"give a keepsake, hold a stake, save a deck, write Tokens, Exp, DuelsPlayed, the record or LiveDuel, or touch the collection outside CapsuleRun.Pile (and OpenCapsule's pile); "
              + $"they spend only the entry and the deposit in CapsulePlay.Start and the frame in CapsulePlay.BuyFrame; CountCareer exactly once in FinishCapsuleDuel (CalendarEvents.Capsule only) and once in SettleCapsuleLive (no event); interpolated strings' holes scanned too "
              + $"({engineFiles.Count} engine files scanned: {string.Join(", ", engineNames)}; {unityScanned} Unity capsule files scanned, {unityMissing} of {unityFiles.Length} listed not there yet; "
              + $"the probe catches all {want.Length} forms, interpolation holes and Salt writes among them, and {offByOne.Count} near misses, and passes the allowed ones)" + (stray.Count > 0 ? "; found: " + string.Join(" | ", stray) : ""),
            stray.Count == 0 && fourThere);
        return 0;
    }

    /// <summary>
    /// SourceGuard for the Borrowed Road (ENDGAME-ECONOMY 4 and 6; ROAD-BUILD-SPEC 2 "Zero pay"), comments and strings blanked
    /// (<see cref="CodeOnly"/>): (1) Miles (the balance, and its MilesEarned/MilesSpent books on RoadState) are written only in
    /// RoadState.EarnMiles, SpendMiles and ReadLine, in the engine and in unity/Assets/Scripts; (2) EarnMiles is called only from
    /// RoadPlay.RecordDuel and the Postcard boon (RoadPlay.TakeBoon), SpendMiles only from Souvenirs.Buy; (3) no file named Road*.cs
    /// or Souvenirs.cs calls .Earn(, PayDuel, AddExp, AddWin, AfterDuel or NoteResult, writes Tokens or adds to the collection
    /// (Add, Insert, Take, NewCopy, Grant, GiveGusKeepsake), and it spends only at Ledger.RoadFare (in RoadPlay.Start) and
    /// Ledger.RoadBus (in RoadPlay.PayBus); (4) exactly one GiveKeepsake call there, in RoadPlay.RecordDuel; (5) no method both touches
    /// Miles and calls Spend/Earn. A probe file shows each form caught and the allowed forms passed. Skipped without the sources.
    /// </summary>
    private static int RoadGuard(Action<string, bool> Check, string root)
    {
        var engine = Path.Combine(root, "src", "Ygo.Engine");
        if (!Directory.Exists(engine)) { Console.WriteLine("  (the Road source scan is skipped: no src/Ygo.Engine here)"); return 0; }
        const System.Text.RegularExpressions.RegexOptions O = System.Text.RegularExpressions.RegexOptions.None;
        // A write to Miles, MilesEarned or MilesSpent: =, op=, ++/--, out/ref. (MilesThisRun and a result's MilesEarned are named apart below.)
        var milesWrite = new System.Text.RegularExpressions.Regex(
            @"(?<recv>[\w.]*?)\b(?<f>Miles|MilesEarned|MilesSpent)\s*(?:\+=|-=|\*=|/=|%=|\?\?=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*(?<recv>[\w.]*?)\b(?<f>Miles|MilesEarned|MilesSpent)\b|\b(?:out|ref)\s+(?<recv>[\w.]*?)\b(?<f>Miles|MilesEarned|MilesSpent)\b", O);
        var earnMiles = new System.Text.RegularExpressions.Regex(@"\bEarnMiles\s*\(", O);
        var spendMiles = new System.Text.RegularExpressions.Regex(@"\bSpendMiles\s*\(", O);
        var forbidden = new (string what, System.Text.RegularExpressions.Regex re)[]
        {
            (".Earn(", new System.Text.RegularExpressions.Regex(@"\.\s*Earn\s*\(", O)),
            ("PayDuel", new System.Text.RegularExpressions.Regex(@"\bPayDuel\s*\(", O)),
            ("AddExp", new System.Text.RegularExpressions.Regex(@"\bAddExp\s*\(", O)),
            ("AddWin", new System.Text.RegularExpressions.Regex(@"\bAddWin\s*\(", O)),
            ("AfterDuel", new System.Text.RegularExpressions.Regex(@"\bAfterDuel\s*\(", O)),
            ("NoteResult", new System.Text.RegularExpressions.Regex(@"\bNoteResult\s*\(", O)),
            ("a Tokens write", new System.Text.RegularExpressions.Regex(@"\bTokens\s*(?:\+=|-=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bTokens\b", O)),
            // Any use of a Collection but reading its Salt (so an alias can't hide a mutator), and every Collection mutator by name
            // (Add, AddPulled, AddOld, Insert, InsertAll, NewCopy, Take, Remove, Resort, Stamp), and the grants.
            ("a collection change", new System.Text.RegularExpressions.Regex(@"\bCollection\b(?!\s*\.\s*Salt\b)|\.\s*(?:AddPulled|AddOld|InsertAll|NewCopy|Resort|GiveGusKeepsake|Grant|GiveCard)\s*\(", O)),
            ("an Exp write", new System.Text.RegularExpressions.Regex(@"\bExp\s*(?:\+=|-=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bExp\b", O)),
            ("a DuelsPlayed write", new System.Text.RegularExpressions.Regex(@"\bDuelsPlayed\s*(?:\+=|-=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*[\w.]*\bDuelsPlayed\b", O)),
            ("a record write", new System.Text.RegularExpressions.Regex(
                @"\b(?:Wins|Losses|MatchWins|LibraryWins|LossStreaks|Unlocks)\s*(?:\[[^\]]*\]\s*(?:\+=|-=|=(?![=>])|\+\+|--)|\.\s*(?:Add|TryAdd|Remove|Clear)\s*\()|(?:\+\+|--)\s*[\w.]*\b(?:Wins|Losses|MatchWins|LibraryWins|LossStreaks)\s*\[", O)),
        };
        var spend = new System.Text.RegularExpressions.Regex(@"\.\s*Spend\s*\(\s*(?<kind>[^,()]*)", O);
        var give = new System.Text.RegularExpressions.Regex(@"\bGiveKeepsake\s*\(", O);
        bool IsRoadFile(string name) => name.StartsWith("Road", StringComparison.Ordinal) && name.EndsWith(".cs", StringComparison.Ordinal) || name == "Souvenirs.cs";
        var milesWriters = new HashSet<string> { "RoadState.cs|EarnMiles", "RoadState.cs|SpendMiles", "RoadState.cs|ReadLine" };
        var earnCallers = new HashSet<string> { "RoadPlay.cs|RecordDuel", "RoadPlay.cs|TakeBoon" };
        var spendCallers = new HashSet<string> { "Souvenirs.cs|Buy" };
        var spendAt = new Dictionary<string, string> { ["Ledger.RoadFare"] = "RoadPlay.cs|Start", ["Ledger.RoadBus"] = "RoadPlay.cs|PayBus" };
        // file name, code (from CodeOnly) -> what breaks a rule; gives counts the GiveKeepsake calls and where they sit.
        List<string> Scan(string fileName, string code, List<string> gives, bool unity = false)
        {
            var bad = new List<string>();
            var methodAt = MethodsOf(code);
            string Key(int i) => fileName + "|" + (methodAt(i) ?? "(field)");
            string At(int i) => $"{fileName}:{code.Take(i).Count(c => c == '\n') + 1}";
            var touchesMiles = new HashSet<string>();
            var movesDp = new HashSet<string>();
            foreach (System.Text.RegularExpressions.Match m in milesWrite.Matches(code))
            {
                var recv = m.Groups["recv"].Value.TrimEnd('.');
                var key = Key(m.Index);
                touchesMiles.Add(key);
                // A RoadDuelResult's own MilesEarned (what a duel paid, for the panel) is a report field, not the RoadState book:
                // allowed in RoadPlay.cs on a receiver named result/r/res or in an object initializer (no receiver, after "new RoadDuelResult").
                if (m.Groups["f"].Value == "MilesEarned" && fileName == "RoadPlay.cs" && (recv is "result" or "r" or "res" || recv.Length == 0 && IsResultInit(code, m.Index))) continue;
                if (unity || !milesWriters.Contains(key)) bad.Add($"{At(m.Index)}: {m.Groups["f"].Value} written in {key}");
            }
            foreach (System.Text.RegularExpressions.Match m in earnMiles.Matches(code))
            {
                var key = Key(m.Index);
                touchesMiles.Add(key);
                if (fileName == "RoadState.cs" && methodAt(m.Index) == null) continue; // the declaration
                if (unity || !earnCallers.Contains(key)) bad.Add($"{At(m.Index)}: EarnMiles called in {key}");
            }
            foreach (System.Text.RegularExpressions.Match m in spendMiles.Matches(code))
            {
                var key = Key(m.Index);
                touchesMiles.Add(key);
                if (fileName == "RoadState.cs" && methodAt(m.Index) == null) continue;
                if (unity || !spendCallers.Contains(key)) bad.Add($"{At(m.Index)}: SpendMiles called in {key}");
            }
            if (!unity && IsRoadFile(fileName))
            {
                foreach (var (what, re) in forbidden)
                    foreach (System.Text.RegularExpressions.Match m in re.Matches(code))
                    {
                        bad.Add($"{At(m.Index)}: {what} in {Key(m.Index)}");
                        if (what == ".Earn(") movesDp.Add(Key(m.Index));
                    }
                foreach (System.Text.RegularExpressions.Match m in spend.Matches(code))
                {
                    var kind = m.Groups["kind"].Value.Trim();
                    movesDp.Add(Key(m.Index));
                    if (!spendAt.TryGetValue(kind, out var where) || where != Key(m.Index)) bad.Add($"{At(m.Index)}: a Spend at {kind} in {Key(m.Index)}");
                }
                foreach (System.Text.RegularExpressions.Match m in give.Matches(code)) gives.Add($"{At(m.Index)} in {Key(m.Index)}");
                foreach (var key in touchesMiles.Intersect(movesDp)) bad.Add($"{key} both touches Miles and moves DP");
            }
            return bad;
        }
        static bool IsResultInit(string code, int at)
        {
            int open = code.LastIndexOf('{', at);
            if (open < 0) return false;
            var head = code.Substring(Math.Max(0, open - 40), open - Math.Max(0, open - 40));
            return head.Contains("RoadDuelResult") || head.TrimEnd().EndsWith("new");
        }
        var stray = new List<string>();
        var gives = new List<string>();
        int scanned = 0, roadFiles = 0, unityFiles = 0;
        foreach (var file in Directory.GetFiles(engine, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            scanned++;
            var name = Path.GetFileName(file);
            if (IsRoadFile(name)) roadFiles++;
            stray.AddRange(Scan(name, CodeOnly(File.ReadAllText(file)), gives));
        }
        var unityDir = Path.Combine(root, "unity", "Assets", "Scripts");
        if (Directory.Exists(unityDir))
            foreach (var file in Directory.GetFiles(unityDir, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                unityFiles++;
                stray.AddRange(Scan("unity/" + Path.GetFileName(file), CodeOnly(File.ReadAllText(file)), new List<string>(), unity: true));
            }
        bool oneGive = gives.Count == 1 && gives[0].EndsWith("in RoadPlay.cs|RecordDuel");
        if (!oneGive) stray.Add($"GiveKeepsake calls in the Road's files: {gives.Count} ({string.Join("; ", gives)}), want exactly one, in RoadPlay.RecordDuel");

        // The scan on made-up files: each forbidden form is caught in the method it sits in; the allowed forms, a comparison,
        // MilesThisRun, a comment and a string are not.
        const string probe = "static class RoadProbe {\n"
            + " void A(Profile p, RoadState s) { p.Earn(Ledger.Sell, 5); Circuits.PayDuel(p); Leveling.AddExp(p, 9); p.AddWin(\"x\"); u.AfterDuel(p); p.NoteResult(\"a\", 0); }\n"
            + " void B(Profile p, RoadState s) { p.Tokens += 1; s.Miles = 5; s.Miles++; s.MilesEarned += 3; p.Collection.Add(1, r, 1, src, 0); p.Collection.Insert(c); }\n"
            + " void F(Profile p) { var col = p.Collection; col.AddPulled(1, r); col.InsertAll(cs); col.AddOld(1, r, 1); }\n"
            + " void G(Profile p) { p.Exp += 5; }\n void H(Profile p) { p.DuelsPlayed++; }\n void I(Profile p) { p.Wins[\"vera\"] = 1; }\n void J(Profile p) { ++p.Losses[\"x\"]; }\n"
            + " void K(Profile p) { p.MatchWins[\"m\"] += 1; }\n void L(Profile p) { p.LibraryWins.Add(\"k\", 1); }\n void M(Profile p) { p.Tokens = 0; }\n"
            + " void N(Profile p) { uint salt = p.Collection.Salt; int k = s.KitWins++; int d = s.Duels++; bool w = p.Wins.ContainsKey(\"v\"); int e = p.Exp; }\n"
            + " void C(Profile p, RoadState s) { s.EarnMiles(5); p.Spend(Ledger.RoadFare, 600); }\n"
            + " void D(Profile p, RoadState s) { s.SpendMiles(5); p.Spend(Ledger.Mats, 5); u.GiveKeepsake(p, 1, r, 0, \"road:1\"); }\n"
            + " void E(RoadState s) { bool b = s.Miles == 5; var t = s.MilesThisRun; s.Active.MilesThisRun += 5; int x = s.Miles; // s.Miles = 9; p.Earn(\n  var q = \"s.Miles = 1; p.Earn(\"; }\n}\n";
        var probeGives = new List<string>();
        var probed = Scan("RoadProbe.cs", CodeOnly(probe), probeGives);
        string[] want =
        {
            ".Earn( in RoadProbe.cs|A", "PayDuel in RoadProbe.cs|A", "AddExp in RoadProbe.cs|A", "AddWin in RoadProbe.cs|A", "AfterDuel in RoadProbe.cs|A", "NoteResult in RoadProbe.cs|A",
            "a Tokens write in RoadProbe.cs|B", "Miles written in RoadProbe.cs|B", "MilesEarned written in RoadProbe.cs|B", "a collection change in RoadProbe.cs|B",
            "EarnMiles called in RoadProbe.cs|C", "a Spend at Ledger.RoadFare in RoadProbe.cs|C", "RoadProbe.cs|C both touches Miles and moves DP",
            "SpendMiles called in RoadProbe.cs|D", "a Spend at Ledger.Mats in RoadProbe.cs|D", "RoadProbe.cs|D both touches Miles and moves DP",
            "a collection change in RoadProbe.cs|F", "an Exp write in RoadProbe.cs|G", "a DuelsPlayed write in RoadProbe.cs|H", "a record write in RoadProbe.cs|I",
            "a record write in RoadProbe.cs|J", "a record write in RoadProbe.cs|K", "a record write in RoadProbe.cs|L", "a Tokens write in RoadProbe.cs|M",
        };
        int fCount = probed.Count(x => x.Contains("a collection change in RoadProbe.cs|F"));
        var missed = want.Where(w => !probed.Any(x => x.Contains(w))).ToList();
        bool eClean = !probed.Any(x => x.Contains("RoadProbe.cs|E") || x.Contains("RoadProbe.cs|N")) && fCount >= 4;
        const string allowed = "sealed class RoadState {\n internal void EarnMiles(int m) { Miles += m; MilesEarned += m; }\n internal bool SpendMiles(int m) { if (Miles < m) return false; Miles -= m; MilesSpent += m; return true; }\n"
            + " public bool ReadLine(string k, string[] p) { Miles = 1; return true; }\n}\n";
        const string allowedPlay = "static class RoadPlay {\n static RoadDuelResult RecordDuel(Profile p, RoadState s) { var r = new RoadDuelResult { MilesEarned = 5 }; s.EarnMiles(5); r.MilesEarned += 1; u.GiveKeepsake(p, 1, x, 0, \"road:0\"); return r; }\n"
            + " static RoadProgress Start(Profile p) { p.Spend(Ledger.RoadFare, 600); return null; }\n static bool PayBus(Profile p) { return p.Spend(Ledger.RoadBus, 10000); }\n"
            + " static void TakeBoon(RoadState s) { s.EarnMiles(25); }\n}\nstatic class Souvenirs { static bool Buy(RoadState s) { return s.SpendMiles(40); } }\n";
        var allowedGives = new List<string>();
        var allowedHits = Scan("RoadState.cs", CodeOnly(allowed), new List<string>()).Concat(Scan("RoadPlay.cs", CodeOnly(allowedPlay.Split("static class Souvenirs")[0]), allowedGives))
            .Concat(Scan("Souvenirs.cs", CodeOnly("static class Souvenirs" + allowedPlay.Split("static class Souvenirs")[1]), new List<string>())).ToList();
        bool probeOk = missed.Count == 0 && eClean && probeGives.Count == 1 && allowedHits.Count == 0 && allowedGives.Count == 1;
        if (!probeOk)
            stray.Add($"the scan's own probe: missed {string.Join(", ", missed)}; E clean {eClean}; allowed forms flagged: {string.Join(" | ", allowedHits)}");
        Check($"the Road's source rules (ENDGAME-ECONOMY 4 and 6): Miles written only in RoadState.EarnMiles/SpendMiles/ReadLine, EarnMiles called only from RoadPlay.RecordDuel "
              + $"and the Postcard boon, SpendMiles only from Souvenirs.Buy; the Road's {roadFiles} files never Earn, pay a duel, add EXP or wins, write Tokens or add to the collection, "
              + $"spend only the fare in Start and the bus in PayBus, give exactly one keepsake (in RecordDuel), and no method mixes Miles with DP "
              + $"({scanned} engine files and {unityFiles} unity scripts scanned; the probe catches each form)" + (stray.Count > 0 ? "; outside them: " + string.Join(" | ", stray) : ""),
            stray.Count == 0 && roadFiles >= 5);
        return 0;
    }

    /// <summary>
    /// The engine moves Profile.Dp only in Spend and Earn, and an alley stake's HoldStake/ReturnStake (the one move with no
    /// line), which only Ante.Hold and Ante's settlement call. A scan of src/Ygo.Engine (comments and string literals
    /// blanked) for every way to change a Dp field: an assignment or compound assignment, ++/--, and out/ref. Each hit is
    /// allowed by the method it sits in (not its line text), and each allowed method by how many hits it may have: Spend,
    /// Earn, HoldStake, ReturnStake, the save's "dp" line (out, in Profile.Load), Profile's field, and the Added and LevelUp
    /// constructors (their own Dp). A duel reward's Dp (receiver "reward") is a DuelReward's. HoldStake and ReturnStake
    /// are called nowhere else, in the engine or in unity/Assets/Scripts. Skipped when the sources aren't there.
    /// </summary>
    private static int SourceGuard(Action<string, bool> Check, string root)
    {
        var engine = Path.Combine(root, "src", "Ygo.Engine");
        if (!Directory.Exists(engine)) { Console.WriteLine("  (the DP source scan is skipped: no src/Ygo.Engine here)"); return 0; }
        var stakeCall = new System.Text.RegularExpressions.Regex(@"\b(HoldStake|ReturnStake)\s*\(");
        // file|method (or "(field)" outside any method) -> hits allowed there.
        var allowed = new Dictionary<string, int>
        {
            ["Profile.cs|Spend"] = 1, ["Profile.cs|Earn"] = 1, ["Profile.cs|HoldStake"] = 1, ["Profile.cs|ReturnStake"] = 1,
            ["Profile.cs|Load"] = 1, ["Profile.cs|(field)"] = 1, ["Profile.cs|Added"] = 1, ["Leveling.cs|LevelUp"] = 1,
        };
        // A road.txt bus stage's price (new RoadBusStage { Dp = ... } in Road.Parse; ROAD-BUILD-SPEC 2 names the field Dp): data, not a save's DP.
        // Allowed only as that initializer, so it doesn't count among the methods that must be hit.
        var dataDp = new Dictionary<string, string> { ["Road.cs|Parse"] = "RoadBusStage" };
        // The Weekend Cup's pay (DAYTIME-SPEC 6.6): WeekendCup.PayTo moves DP only through profile.Earn(Ledger.Weekend, dp), and its finish
        // bonus (JAK-156) WeekendCup.EarnFinish only through profile.Earn(Ledger.WeekendFinish, dp); beside it, each adds the same dp to the
        // settle's WeekendNews (news.Dp, the campaign note's number), which is no save's DP. Allowed only with that receiver and only while the
        // method's one DP move is that Earn; they don't count among the methods that must be hit.
        var newsDp = new Dictionary<string, string> { ["WeekendCup.cs|PayTo"] = "news.Dp", ["WeekendCup.cs|EarnFinish"] = "news.Dp" };
        var newsKind = new Dictionary<string, string> { ["WeekendCup.cs|PayTo"] = "Weekend", ["WeekendCup.cs|EarnFinish"] = "WeekendFinish" };
        var hits = new Dictionary<string, List<string>>();
        var stray = new List<string>();
        int scanned = 0;
        foreach (var file in Directory.GetFiles(engine, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            scanned++;
            var code = CodeOnly(File.ReadAllText(file));
            var methodAt = MethodsOf(code);
            string Where(int at) => $"{Path.GetRelativePath(root, file)}:{code.Take(at).Count(c => c == '\n') + 1}";
            foreach (var (key, at, what) in DpWrites(Path.GetFileName(file), code))
            {
                if (dataDp.TryGetValue(key, out var type))
                {
                    int brace = code.LastIndexOf('{', at);
                    if (brace > 0 && code.LastIndexOf(';', at) < brace && code.Substring(Math.Max(0, brace - 40), brace - Math.Max(0, brace - 40)).TrimEnd().EndsWith("new " + type, StringComparison.Ordinal)) continue;
                }
                if (newsDp.TryGetValue(key, out var recv) && what.StartsWith(recv, StringComparison.Ordinal) && NewsDpOk(code, at, key.Split('|')[1], newsKind[key])) continue;
                if (!hits.TryGetValue(key, out var list)) hits[key] = list = new List<string>();
                list.Add($"{Where(at)}: {what}");
            }
            foreach (System.Text.RegularExpressions.Match m in stakeCall.Matches(code))
            {
                var method = methodAt(m.Index);
                var name = Path.GetFileName(file);
                bool ok = name == "Ante.cs" && (method == "Hold" && m.Groups[1].Value == "HoldStake" || method == "SettleAs" && m.Groups[1].Value == "ReturnStake")
                          || name == "Profile.cs" && method == null; // the declarations
                if (!ok) stray.Add($"{Where(m.Index)}: a {m.Groups[1].Value} call in {method ?? "(no method)"}");
            }
        }
        foreach (var (key, list) in hits.OrderBy(h => h.Key, StringComparer.Ordinal))
            if (!allowed.TryGetValue(key, out var max) || list.Count > max) stray.AddRange(list.Select(l => $"{l} (in {key})"));
        int unityFiles = 0;
        var unity = Path.Combine(root, "unity", "Assets", "Scripts");
        if (Directory.Exists(unity))
            foreach (var file in Directory.GetFiles(unity, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                unityFiles++;
                var code = CodeOnly(File.ReadAllText(file));
                foreach (System.Text.RegularExpressions.Match m in stakeCall.Matches(code))
                    stray.Add($"{Path.GetRelativePath(root, file)}:{code.Take(m.Index).Count(c => c == '\n') + 1}: a {m.Groups[1].Value} call");
            }
        // The scan itself, on a made-up file: every form is caught, in the method it's in; comments, strings, interpolation
        // holes and a reward's Dp are not.
        const string probe = "class Profile {\n public int Dp = 1000;\n public bool Spend(string s, int dp) { Dp -= dp; return true; }\n"
            + " void Sneak(Profile profile, Profile p, Profile x, DuelReward reward) {\n  Dp++; profile.Dp = 5; Bump(ref p.Dp); --x.Dp; x.Dp *= 2; Dp = dp;\n"
            + "  var a = \"Dp = 1\"; var b = $\"{(a.Length > 0 ? \"}\" : \"{\")} Dp = 2\"; var c = '{'; // Dp = 3\n  /* Dp = 4 */ reward.Dp = 6; reward.Dp += 1;\n }\n}\n";
        var probed = DpWrites("Profile.cs", CodeOnly(probe)).GroupBy(h => h.key).ToDictionary(g => g.Key, g => g.Count());
        bool probeOk = probed.Count == 3 && probed.GetValueOrDefault("Profile.cs|(field)") == 1 && probed.GetValueOrDefault("Profile.cs|Spend") == 1
                       && probed.GetValueOrDefault("Profile.cs|Sneak") == 6;
        if (!probeOk) stray.Add("the scan's own probe: " + string.Join(", ", probed.Select(p => $"{p.Key} {p.Value}")));
        var found = allowed.Keys.Where(hits.ContainsKey).Count();
        Check($"the engine's {scanned} source files change a Dp field (=, op=, ++/--, out/ref) only in Spend, Earn, HoldStake, ReturnStake and the known "
              + $"others ({found} of {allowed.Count} allowed methods hit, each within its count), and HoldStake/ReturnStake are called only by Ante.Hold and its "
              + $"settlement ({unityFiles} unity scripts scanned too)" + (stray.Count > 0 ? "; outside them: " + string.Join(" | ", stray) : ""),
            stray.Count == 0 && scanned > 0 && found == allowed.Count);
        return 0;
    }

    /// <summary>
    /// WeekendCup.PayTo's (or EarnFinish's) news.Dp write (at <paramref name="at"/> in the blanked code): allowed when the method around it
    /// moves the save's DP once, through profile.Earn(Ledger.&lt;kind&gt;, ...) (PayTo: Weekend; EarnFinish: WeekendFinish), and spends nothing.
    /// </summary>
    private static bool NewsDpOk(string code, int at, string method = "PayTo", string kind = "Weekend")
    {
        int start = code.LastIndexOf("void " + method + "(", at, StringComparison.Ordinal);
        if (start < 0) return false;
        int open = code.IndexOf('{', start), depth = 0, end = code.Length;
        for (int i = open; i >= 0 && i < code.Length; i++)
        {
            if (code[i] == '{') depth++;
            else if (code[i] == '}' && --depth == 0) { end = i; break; }
        }
        var body = code.Substring(start, end - start);
        int earns = System.Text.RegularExpressions.Regex.Matches(body, @"\.Earn\s*\(").Count, spends = System.Text.RegularExpressions.Regex.Matches(body, @"\.Spend\s*\(").Count;
        return earns == 1 && spends == 0 && System.Text.RegularExpressions.Regex.IsMatch(body, @"\bprofile\.Earn\(\s*Ledger\." + kind + @"\s*,");
    }

    private static readonly System.Text.RegularExpressions.Regex DpWrite = new System.Text.RegularExpressions.Regex(
        @"(?<recv>[\w.]*?)\bDp\s*(?:\+=|-=|\*=|/=|%=|\?\?=|<<=|>>=|&=|\|=|\^=|=(?![=>])|\+\+|--)|(?:\+\+|--)\s*(?<recv>[\w.]*?)\bDp\b|\b(?:out|ref)\s+(?<recv>[\w.]*?)\bDp\b");

    /// <summary>
    /// Every write to a Dp field in <paramref name="code"/> (from <see cref="CodeOnly"/>): "file|method" (or "file|(field)"),
    /// its position and text. A receiver named reward is a DuelReward's Dp and is left out.
    /// </summary>
    internal static List<(string key, int at, string what)> DpWrites(string fileName, string code)
    {
        var methodAt = MethodsOf(code);
        var found = new List<(string, int, string)>();
        foreach (System.Text.RegularExpressions.Match m in DpWrite.Matches(code))
        {
            var recv = m.Groups["recv"].Value.TrimEnd('.');
            if (recv == "reward" || recv.EndsWith(".reward")) continue;
            found.Add((fileName + "|" + (methodAt(m.Index) ?? "(field)"), m.Index, m.Value.Trim()));
        }
        return found;
    }

    /// <summary>
    /// <paramref name="text"/> with comments and string and char literals (interpolation holes included) blanked to spaces,
    /// newlines kept, so positions and line numbers still match and braces and "Dp =" inside them don't count.
    /// </summary>
    internal static string CodeOnly(string text)
    {
        var o = text.ToCharArray();
        int n = text.Length;
        void Blank(int from, int to) { for (int k = from; k < to && k < n; k++) if (o[k] != '\n') o[k] = ' '; }
        // Returns the index just past a literal starting at i (a ", @", $", $@" or @$ string, or a char literal).
        int Literal(int i)
        {
            int j = i;
            bool verbatim = false, interp = false;
            while (j < n && (text[j] == '@' || text[j] == '$')) { verbatim |= text[j] == '@'; interp |= text[j] == '$'; j++; }
            if (j < n && text[j] == '\'')
            {
                j++;
                if (j < n && text[j] == '\\') j += 2; else j++;
                while (j < n && text[j] != '\'' && text[j] != '\n') j++;
                return Math.Min(n, j + 1);
            }
            if (j + 2 < n && text[j] == '"' && text[j + 1] == '"' && text[j + 2] == '"')
            {
                int end = text.IndexOf("\"\"\"", j + 3, StringComparison.Ordinal);
                return end < 0 ? n : end + 3;
            }
            j++; // the opening quote
            while (j < n)
            {
                char c = text[j];
                if (verbatim) { if (c == '"') { if (j + 1 < n && text[j + 1] == '"') { j += 2; continue; } return j + 1; } }
                else
                {
                    if (c == '\\') { j += 2; continue; }
                    if (c == '"') return j + 1;
                    if (c == '\n') return j;
                }
                if (interp && c == '{')
                {
                    if (j + 1 < n && text[j + 1] == '{') { j += 2; continue; }
                    j++;
                    for (int depth = 1; j < n && depth > 0;)
                    {
                        char h = text[j];
                        if (h == '"' || h == '\'' || (h == '@' || h == '$') && j + 1 < n && (text[j + 1] == '"' || text[j + 1] == '@' || text[j + 1] == '$')) { j = Literal(j); continue; }
                        if (h == '{') depth++;
                        else if (h == '}') depth--;
                        j++;
                    }
                    continue;
                }
                j++;
            }
            return n;
        }
        for (int i = 0; i < n;)
        {
            char c = text[i];
            if (c == '/' && i + 1 < n && text[i + 1] == '/') { int e = text.IndexOf('\n', i); e = e < 0 ? n : e; Blank(i, e); i = e; continue; }
            if (c == '/' && i + 1 < n && text[i + 1] == '*') { int e = text.IndexOf("*/", i + 2, StringComparison.Ordinal); e = e < 0 ? n : e + 2; Blank(i, e); i = e; continue; }
            if (c == '"' || c == '\'' || (c == '@' || c == '$') && i + 1 < n && (text[i + 1] == '"' || text[i + 1] == '@' || text[i + 1] == '$'))
            {
                int e = Literal(i);
                Blank(i, e);
                i = e;
                continue;
            }
            i++;
        }
        return new string(o);
    }

    /// <summary>
    /// For code from <see cref="CodeOnly"/>: a lookup from a position to the innermost method (or constructor, operator,
    /// accessor-bearing member) whose braced body holds it, null outside any (fields, declarations, types).
    /// </summary>
    /// <summary>A member header's end: its name, type parameters, parameter list, and a where clause or base/this call.</summary>
    private static readonly System.Text.RegularExpressions.Regex MemberHeader = new System.Text.RegularExpressions.Regex(
        @"(?<id>~?\b\w+)\s*(<[^(){};]*>)?\s*\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\)\s*(where\b.*|:\s*(base|this)\s*\(.*\))?$",
        System.Text.RegularExpressions.RegexOptions.Singleline);

    internal static Func<int, string?> MethodsOf(string code)
    {
        var spans = new List<(int open, int close, string name)>();
        var stack = new Stack<(int open, string? name)>();
        var notMembers = new HashSet<string> { "if", "for", "foreach", "while", "switch", "catch", "using", "lock", "fixed", "return", "nameof", "typeof", "sizeof", "default", "checked", "unchecked", "new", "when" };
        int headerStart = 0;
        for (int i = 0; i < code.Length; i++)
        {
            char c = code[i];
            if (c == ';') { headerStart = i + 1; continue; }
            if (c == '{')
            {
                var header = code.Substring(headerStart, i - headerStart).Trim();
                string? name = null;
                if (!header.EndsWith("=>"))
                {
                    var sig = MemberHeader.Match(header);
                    var id = sig.Success ? sig.Groups["id"].Value : "";
                    var prefix = sig.Success ? header.Substring(0, sig.Index).TrimEnd() : "";
                    if (id.Length > 0 && !notMembers.Contains(id) && !prefix.Contains('=') && !prefix.EndsWith("new") && !prefix.EndsWith("."))
                        name = id;
                }
                stack.Push((i, name));
                headerStart = i + 1;
                continue;
            }
            if (c == '}')
            {
                if (stack.Count > 0)
                {
                    var (open, name) = stack.Pop();
                    if (name != null) spans.Add((open, i, name));
                }
                headerStart = i + 1;
            }
        }
        return at => spans.Where(s => s.open < at && at < s.close).OrderByDescending(s => s.open).Select(s => s.name).FirstOrDefault();
    }
}
