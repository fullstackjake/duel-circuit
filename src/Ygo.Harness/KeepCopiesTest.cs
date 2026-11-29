using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// Keep extra copies (JAK-38, docs/dev/KEEP-COPIES-SPEC-2026-11-28.md; the economy doc's section 5): the version rule's
/// ledger checks (run by `--campaign-test` through <see cref="LedgerCheck"/>), deck pins in <see cref="Collection.Assign(Deck, ICardDataProvider)"/>
/// (`--copies-test`) and the "#pins" note in deck files (`--deckbuilding-test`).
/// </summary>
public static class KeepCopiesTest
{
    private const uint SanganBase = 26202165, SanganPre = 511002631;

    private static Func<string, bool, int> Counter(out Func<int> failures)
    {
        int n = 0;
        failures = () => n;
        return (what, ok) =>
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) n++;
            return n;
        };
    }

    /// <summary>
    /// The economy doc's LedgerCheck checks 1-5: a 4th identical pull sells on arrival under refund.pack, capped, the owned
    /// copies untouched; a 4th copy differing in one part of its version is kept for 0 DP; slabs and desk copies neither
    /// count toward nor leave a version's three; Sell spares pays the sum under sell and keeps what the rule keeps; an old
    /// save loads with every copy, id and Paid. Each followed by the ledger's balance. With YGO_SAVE_COPY (a copy of a real
    /// save's profile.txt, never the original) it also loads that save and checks the same.
    /// </summary>
    public static int Ledger(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, Deck starter, IReadOnlyList<Personality> roster, Library library)
    {
        var check = Counter(out var failures);
        void Check(string what, bool ok) => check(what, ok);
        Console.WriteLine("\nKeep extra copies (JAK-38): the version rule and the ledger:");
        var texts = VersionSetup.Load(cards, root);
        Profile Fresh(uint salt)
        {
            var p = Profile.New(starter, cards, printings, texts);
            p.Collection.Salt = salt;
            p.Earn(Engine.Campaign.Ledger.Debug, 1_000_000);
            return p;
        }
        bool Balanced(Profile p) => Engine.Campaign.Ledger.Net(p) == p.Dp - Profile.StartingDp;
        Dictionary<int, int> PaidById(Profile p) => p.Collection.All.ToDictionary(c => c.Id, c => c.Paid);
        bool Same(Dictionary<int, int> a, Dictionary<int, int> b) => a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out var v) && v == x.Value);

        // 1. A 4th identical pull sells on arrival. Three copies of every pulled card at every condition word, each the
        // pack's own printing (so every pull is identical to three you own): every pull sells, the pack's refund is the sum
        // of their Sell prices capped at half its price, and no copy you owned moves.
        {
            var set = catalog.Sets.First(s => s.Price > 0 && !SelectionPacks.IsHousePack(s) && !ImportShelf.IsImport(s)
                                              && PackCatalog.Open(s, new Random(41)).Any(x => Profile.PackPrint(s, x, printings).setCode.Length > 0));
            var p = Fresh(0x4E5E1);
            var pulls = PackCatalog.Open(set, new Random(41)).ToList();
            foreach (var pull in pulls.Distinct())
            {
                var (setCode, printed) = Profile.PackPrint(set, pull, printings);
                foreach (var grade in new[] { 9, 8, 6, 4, 2 })
                    for (int k = 0; k < Collection.IdenticalCopies; k++)
                    {
                        var c = p.Collection.NewCopy(pull.Code, pull.Rarity, CopySource.Shop);
                        c.Grade = grade;
                        c.Paid = 100;
                        p.Collection.Stamp(c, setCode, printed);
                        p.Spend(Engine.Campaign.Ledger.Order, 100);
                        p.Collection.Insert(c);
                    }
            }
            var before = PaidById(p);
            int next0 = p.Collection.NextId, refund0 = p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.PackRefund);
            p.Spend(set.Sink, set.Price);
            var opened = p.OpenPack(set, new Random(41), out var refund);
            // What each pull sold for, rebuilt from its id (seed, grade) and its share of the price.
            var shares = Pricing.Shares(set.Price, pulls.Select(x => Pricing.Basis(x.Rarity, p.Collection.CommonestOf?.Invoke(x.Code) ?? x.Rarity)).ToList());
            int expected = 0;
            for (int i = 0; i < pulls.Count; i++)
            {
                int id = next0 + i;
                var source = pulls[i].Rarity >= Rarity.SuperRare ? CopySource.Foil : CopySource.Pack;
                uint seed = Hash.Mix(p.Collection.Salt, (uint)id, pulls[i].Code);
                var probe = new CardCopy { Code = pulls[i].Code, Rarity = pulls[i].Rarity, Grade = Grades.Roll(source, seed) };
                expected += Math.Min(p.Collection.Value(probe) / 4, shares[i] / 2);
            }
            int sold = opened.Sum(o => o.added.Dp);
            Check($"1. a 4th identical pull sells on arrival ({set.Info.Code}: {opened.Count(o => !o.added.Kept)} of {opened.Count} pulls sold for {sold} DP, rebuilt {expected}); "
                  + $"{Engine.Campaign.Ledger.PackRefund} {refund} = min(sum, {set.Price / 2}); the new copy is the one that goes, every owned copy keeps its id and Paid; balanced",
                opened.Select(o => o.pull).SequenceEqual(pulls) && opened.All(o => !o.added.Kept && o.added.Replaced == null && o.added.Copy == null)
                && sold == expected && refund == Math.Min(expected, set.Price / 2) && p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.PackRefund) == refund0 + refund
                && Same(before, PaidById(p)) && Balanced(p));
        }

        // 2. A 4th copy differing only in rarity, printing, text or condition word (or with no printing recorded) is kept, 0 DP.
        //    Bought as used-market listings beside three Raw Near Mint current-text Commons of one printing; the control, an
        //    identical one, is refused.
        {
            var p = Fresh(0x4E5E2);
            CardCopy Make(Rarity rarity, int grade, string setCode, string printed)
            {
                var c = p.Collection.NewCopy(SanganBase, rarity, CopySource.Used);
                c.Grade = grade;
                c.Paid = 0;
                p.Collection.Stamp(c, setCode, printed);
                return c;
            }
            for (int k = 0; k < 3; k++) { var c = Make(Rarity.Common, 8, "MRD-EN069", "2023-04-20"); c.Paid = 50; p.Spend(Engine.Campaign.Ledger.Order, 50); p.Collection.Insert(c); }
            var variants = new (string what, CardCopy copy)[]
            {
                ("rarity", Make(Rarity.Rare, 8, "MRD-EN069", "2023-04-20")),
                ("printing", Make(Rarity.Common, 8, "LCJW-EN000", "2023-04-20")),
                ("text", Make(Rarity.Common, 8, "MRD-069", "2002-06-26")),
                ("condition word", Make(Rarity.Common, 9, "MRD-EN069", "2023-04-20")),
                ("printing not recorded", Make(Rarity.Common, 8, "", "")),
            };
            int slot = 900, used0 = p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.UsedRefund);
            var kept = new List<string>();
            foreach (var (what, copy) in variants)
            {
                var l = new Listing { Slot = slot++, Copy = copy, Price = 120 };
                int owned = p.Collection.Owned(SanganBase), dp = p.Dp;
                int back = UsedMarket.Blocked(p, l) == null ? UsedMarket.Buy(p, l) : -1;
                if (back == 0 && p.Collection.Owned(SanganBase) == owned + 1 && p.Dp == dp - l.Price) kept.Add(what);
            }
            var twin = new Listing { Slot = slot++, Copy = Make(Rarity.Common, 7, "MRD-EN069", "2023-04-20"), Price = 120 };
            int dpTwin = p.Dp, ownedTwin = p.Collection.Owned(SanganBase);
            var says = UsedMarket.Blocked(p, twin);
            bool refused = says == Collection.ExactCopyRefusal && UsedMarket.Buy(p, twin) == -1 && p.Dp == dpTwin && p.Collection.Owned(SanganBase) == ownedTwin;
            var direct = p.Collection.Take(Make(Rarity.Common, 8, "MRD-EN069", "2023-04-20"));
            Check($"2. a 4th copy differing only in {string.Join(", ", kept)} is kept ({p.Collection.Owned(SanganBase)} owned, {p.Collection.Versions(SanganBase).Count} versions), "
                  + $"{Engine.Campaign.Ledger.UsedRefund} +{p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.UsedRefund) - used0}; an identical one is refused (\"{says}\") "
                  + $"and, taken directly, sells ({direct.Kept}, {direct.Dp} DP); balanced",
                kept.Count == variants.Length && refused && !direct.Kept && direct.Replaced == null && p.Collection.Owned(SanganBase) == 3 + variants.Length
                && p.Collection.Versions(SanganBase).Count == 1 + variants.Length && p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.UsedRefund) == used0 && Balanced(p));
        }

        // 3. Slabs and desk copies neither count toward nor leave a version's three.
        {
            var p = Fresh(0x4E5E3);
            CardCopy Raw(int grade)
            {
                var c = p.Collection.NewCopy(SanganBase, Rarity.Common, CopySource.Shop);
                c.Grade = grade;
                c.Paid = 50;
                p.Collection.Stamp(c, "MRD-EN069", "2023-04-20");
                return c;
            }
            // Two Raw Near Mint and one slab of it (graded 8): a third Raw one arrives and stays (the slab doesn't count).
            p.Collection.Insert(Raw(8));
            p.Collection.Insert(Raw(8));
            var slab = Raw(8);
            slab.Slab = slab.Floor = 8;
            p.Collection.Insert(slab);
            var third = p.Collection.Take(Raw(7));
            // One at the desk: send a Raw one away, and a new Raw one stays (the desk copy doesn't count).
            var away = p.Collection.CopiesOf(SanganBase).First(c => !c.IsSlab);
            GradingDesk.Submit(p, away, express: false, _ => 0);
            var fourth = p.Collection.Take(Raw(8));
            int identicalNow = p.Collection.Identical(Raw(8));
            // Now three Raw ones not at the desk: a 4th Raw sells, a slab of the same card and printing stays.
            var sold = p.Collection.Take(Raw(8));
            var newSlab = Raw(8);
            newSlab.Slab = newSlab.Floor = 7;
            var slabIn = p.Collection.Take(newSlab);
            bool stay = p.Collection.CopiesOf(SanganBase).Contains(slab) && p.Collection.CopiesOf(SanganBase).Contains(away) && away.AtDesk;
            Check($"3. slabs and desk copies don't count toward a version's three (beside a slab: kept {third.Kept}; beside a desk copy: kept {fourth.Kept}; {identicalNow} identical "
                  + $"Raw ones then, so the next sells: kept {sold.Kept}) and never leave it (a slab arriving is kept: {slabIn.Kept}; the slab and the desk copy stay: {stay}); balanced",
                third.Kept && fourth.Kept && identicalNow == 3 && !sold.Kept && slabIn.Kept && stay && p.Collection.Owned(SanganBase) == 6 && Balanced(p));
        }

        // 4. Sell spares: one card held 12 ways. It keeps the best 3 of each text, the best of each version, slabs, the desk
        //    copy, the gift and the pinned copy; it sells the rest under sell (each at most half its Paid), and never below
        //    what the saved decks need.
        {
            var p = Fresh(0x4E5E4);
            CardCopy Put(int grade, bool original, int paid = 60, int slab = 0, bool desk = false)
            {
                var c = p.Collection.NewCopy(SanganBase, Rarity.Common, CopySource.Shop);
                c.Grade = grade;
                c.Paid = paid;
                if (slab > 0) c.Slab = c.Floor = slab;
                if (desk) c.ReadyAt = 99999;
                p.Collection.Stamp(c, original ? "MRD-069" : "MRD-EN069", original ? "2002-06-26" : "2023-04-20");
                if (paid > 0) p.Spend(Engine.Campaign.Ledger.Order, paid);
                p.Collection.Insert(c);
                return c;
            }
            var mint = Put(9, false);
            var slab = Put(9, false, slab: 9);
            var nm = Enumerable.Range(0, 4).Select(_ => Put(8, false)).ToList();
            var exc = Enumerable.Range(0, 2).Select(_ => Put(6, false)).ToList();
            var played = Put(4, false);
            var orig = Enumerable.Range(0, 2).Select(_ => Put(8, true)).ToList();
            var gift = Put(8, false, paid: 0);
            var desk = Put(3, false, desk: true);
            var pinned = new Deck { Name = "pins" };
            CopyPins.Write(pinned, new Dictionary<(uint code, int k), int> { [(SanganBase, 0)] = nm[2].Id });
            var pins = CopyPins.PinnedIds(new[] { pinned });
            var spares = p.Collection.Spares(_ => 3, pins);
            var want = new HashSet<CardCopy> { nm[1], nm[3], exc[1] };
            var tight = p.Collection.Spares(_ => p.Collection.Count(SanganBase) - 1, pins);
            var none = p.Collection.Spares(_ => p.Collection.Count(SanganBase), pins);
            int price = spares.Sum(c => p.Collection.SellPrice(c)), paidSold = spares.Sum(c => c.Paid);
            int sell0 = p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.Sell), dp0 = p.Dp;
            int got = SellDesk.SellSpares(p, spares);
            var left = p.Collection.CopiesOf(SanganBase).ToHashSet();
            var keep = new[] { mint, slab, nm[0], nm[2], exc[0], played, orig[0], orig[1], gift, desk };
            Check($"4. Sell spares sells {spares.Count} of {left.Count + spares.Count} copies (the 2nd and 4th Near Mint, the 2nd Excellent; the 3rd Near Mint is pinned) for {got} DP "
                  + $"under sell (sum of Sell prices {price}, at most half of the {paidSold} paid); it keeps the best 3 of each text, the best of each version, the slab, the desk copy "
                  + $"and the gift; with a deck needing all but one it sells only the worst ({string.Join(",", tight.Select(c => c.Id))}), needing all, nothing; balanced",
                spares.Count == 3 && spares.ToHashSet().SetEquals(want) && got == price && got <= paidSold / 2 && got > 0
                && p.DpEarned.GetValueOrDefault(Engine.Campaign.Ledger.Sell) == sell0 + got && p.Dp == dp0 + got && keep.All(left.Contains) && !want.Any(left.Contains)
                && tight.Count == 1 && tight[0] == exc[1] && none.Count == 0 && SellDesk.SellSpares(p, spares) == 0 && Balanced(p));
        }

        // 4b. A version whose best copy is at the Grading Desk: its Raw copy still in hand is that version's best and stays (the
        //     desk copy may come back a slab, another version). Three better current-text copies fill the text's playset.
        {
            var p = Fresh(0x4E5E5);
            CardCopy Put(Rarity rarity, bool desk = false)
            {
                var c = p.Collection.NewCopy(SanganBase, rarity, CopySource.Shop);
                c.Grade = 8;
                c.Paid = 60;
                if (desk) c.ReadyAt = 99999;
                p.Collection.Stamp(c, "MRD-EN069", "2023-04-20");
                p.Spend(Engine.Campaign.Ledger.Order, 60);
                p.Collection.Insert(c);
                return c;
            }
            var atDesk = Put(Rarity.Common, desk: true);   // A: the version's best (the older id), away at the desk
            var inHand = Put(Rarity.Common);               // B: the same version, in hand
            for (int k = 0; k < 3; k++) Put(Rarity.UltraRare);
            var spares = p.Collection.Spares(_ => 0, new HashSet<int>());
            Check($"4b. a version whose best copy is at the desk keeps its copy in hand: Sell spares sells {spares.Count} ({string.Join(",", spares.Select(c => c.Id))}), "
                  + $"not #{inHand.Id} (#{atDesk.Id} at the desk)",
                atDesk.AtDesk && !spares.Contains(inHand) && !spares.Contains(atDesk) && spares.Count == 0);
        }

        // 5. An old save: at most 3 copies a card, copy lines without printings, without Paid or source, and legacy card lines.
        {
            var path = Path.Combine(Path.GetTempPath(), $"ygo-oldsave-{Guid.NewGuid():N}.txt");
            File.WriteAllText(path, string.Join("\n", new[]
            {
                "# an old save", "version 1", "dp 1500", "earned debug 600", "spent packs 100", "copies 12345 20",
                // Out of order on purpose: the load sorts each card's list once.
                "copy 26202165 Rare 5 113 2 Pack 90 0 0 0 0",
                "copy 26202165 Common 8 111 3 Pack 40 0 0 0 0",
                "copy 26202165 Common 9 112 1 Pack 40 0 0 0 0",
                "copy 89631139 UltraRare 7 114 4",
                "copy 89631139 Common 6 115 5 Shop",
                "card 46986414 Common 2",
                "card 46986414 Rare 1",
            }) + "\n");
            var old = Profile.Load(path)!;
            // Sorted by the load itself (before CommonestOf is set: its setter sorts every list again).
            bool sorted = new[] { SanganBase, 89631139u, 46986414u }.All(code =>
            {
                var list = old.Collection.CopiesOf(code);
                return list.Zip(list.Skip(1), (a, b) => old.Collection.Compare(a, b) < 0).All(x => x);
            });
            old.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            var ids = old.Collection.All.ToDictionary(c => c.Id, c => c.Paid);
            bool copiesOk = ids.Count == 8 && ids[1] == 40 && ids[2] == 90 && ids[3] == 40 && ids[4] == 2 * Collection.SellValue(Rarity.UltraRare) && ids[5] == 2 * Collection.SellValue(Rarity.Common)
                            && old.Collection.Owned(SanganBase) == 3 && old.Collection.Owned(89631139) == 2 && old.Collection.Owned(46986414) == 3
                            && old.Collection.CopiesOf(46986414).All(c => c.Source == CopySource.Old && c.Id >= 20);
            var again = Path.Combine(Path.GetTempPath(), $"ygo-oldsave-{Guid.NewGuid():N}.txt");
            old.Save(again);
            var back = Profile.Load(again)!;
            File.Delete(path); File.Delete(again); File.Delete(again + ".bak");
            bool roundTrip = Same(ids, back.Collection.All.ToDictionary(c => c.Id, c => c.Paid)) && back.Collection.NextId == old.Collection.NextId;
            // Unstamped copies are "printing not recorded": a stamped pull of the same card is another version, kept.
            old.Collection.Texts = texts;
            old.Collection.Printings = printings;
            var stamped = old.Collection.AddPulled(SanganBase, Rarity.Common, CopySource.Pack, 30, "MRD-EN069", "2023-04-20");
            Check($"5. an old save (3 copies a card, unstamped lines, lines without Paid or source, legacy card lines) loads with all {ids.Count} copies, ids and Paid unchanged, "
                  + $"each card's list best first, and round-trips a save; the ledger balances; a stamped pull beside its unstamped copies is kept ({stamped.Kept})",
                copiesOk && sorted && roundTrip && Balanced(old) && Balanced(back) && stamped.Kept);
        }

        // 6. A copy keeps its id through Orvel's Table: staked and won, it comes home as itself; staked and lost, it hangs on Moth's
        //    rail as itself, through a save, and a buy-back brings it home with that id, so a deck's pick of it plays again.
        {
            var alley = AlleyTest.Load(cards, root, printings, roster, library);
            var p = AlleyTest.OrvelOpen(starter, cards, printings, library, 0x4E5E6, dp: 5_000_000);
            var spare = AlleyTest.SpareFor(p, alley, 0.5);
            int id = spare.Id;
            var picked = new Deck { Main = { spare.Code } };
            CopyPins.Write(picked, new Dictionary<(uint code, int k), int> { [(spare.Code, 0)] = id });
            var railed = AlleyTest.OrvelDuel(p, alley, spare, 1)?.Ante?.Railed;
            bool away = railed != null && railed.Copy.Id == id && !p.Collection.All.Any(c => c.Id == id) && p.Collection.Assign(picked, cards)[0]?.Id != id;
            var reloaded = AlleyTest.RoundTrip(p, printings, cards);
            var entry = reloaded.Rail.FirstOrDefault(r => r.Copy.Id == id);
            bool home = entry != null && Ante.BuyBack(reloaded, entry) && reloaded.Collection.All.Count(c => c.Id == id) == 1 && reloaded.Collection.Assign(picked, cards)[0]?.Id == id;
            var q = AlleyTest.OrvelOpen(starter, cards, printings, library, 0x4E5E7, dp: 5_000_000);
            var staked = AlleyTest.SpareFor(q, alley, 0.5);
            var won = AlleyTest.OrvelDuel(q, alley, staked, 0);
            bool back = won?.Ante?.Outcome == "win" && q.Collection.All.Any(c => ReferenceEquals(c, staked) && c.Id == staked.Id);
            Check($"6. a staked copy keeps its id (#{id}): lost, it hangs on the rail as itself ({away}); after a save and a buy-back it's home with that id and its pick plays again ({home}); "
                  + $"won, it comes home as itself ({back}); balanced", away && home && back && Balanced(reloaded) && Balanced(q));
        }

        // 7. Moth's rail: own 3 Raw copies identical to a Raw copy on the rail, and its buy-back is refused (no DP, nothing added).
        {
            var p = Fresh(0x4E5E8);
            CardCopy Raw()
            {
                var c = p.Collection.NewCopy(SanganBase, Rarity.Common, CopySource.Shop);
                c.Grade = 8;
                c.Paid = 60;
                p.Collection.Stamp(c, "MRD-EN069", "2023-04-20");
                return c;
            }
            var entry = new RailEntry { Copy = Raw(), Price = 300, ExpiresAt = p.DuelsPlayed + 5 };
            p.Rail.Add(entry);
            bool openBefore = Ante.BuyBackBlocked(p, entry) == null;
            for (int k = 0; k < Collection.IdenticalCopies; k++) p.Collection.Insert(Raw());
            int dp = p.Dp, owned = p.Collection.Owned(SanganBase), railSpent = p.DpSpent.GetValueOrDefault(Engine.Campaign.Ledger.AlleyRail);
            var says = Ante.BuyBackBlocked(p, entry);
            bool bought = Ante.BuyBack(p, entry);
            Check($"7. a rail buy-back of a 4th identical Raw copy is refused (\"{says}\"; with none owned it was open: {openBefore}): no DP, nothing added, still on the rail; balanced",
                openBefore && says == Collection.ExactCopyRefusal && !bought && p.Dp == dp && p.Collection.Owned(SanganBase) == owned && p.Rail.Contains(entry)
                && p.DpSpent.GetValueOrDefault(Engine.Campaign.Ledger.AlleyRail) == railSpent && entry.Copy.Paid == 60 && Balanced(p));
        }

        // 8. Special orders: three orders of one printing are three identical Raw Near Mint copies; a 4th is refused by
        //    OrderBlocked and by Order (no DP, nothing added).
        {
            var p = Fresh(0x4E5E9);
            var code = cards.All.Where(c => c.Alias == 0).Select(c => c.Code).OrderBy(c => c)
                .First(c => p.Collection.Owned(c) == 0 && UsedMarket.Orderable(c, printings, cards).Count > 0);
            var rarity = UsedMarket.Orderable(code, printings, cards)[0];
            var firstSays = UsedMarket.OrderBlocked(p, code, rarity, 2026, printings, cards);
            var three = Enumerable.Range(0, Collection.IdenticalCopies).Select(_ => UsedMarket.Order(p, code, rarity, 2026, printings, cards)).ToList();
            bool identical = three.All(c => c != null) && three.All(c => p.Collection.KeyOf(c!) == p.Collection.KeyOf(three[0]!));
            int dp = p.Dp, owned = p.Collection.Owned(code), orderSpent = p.DpSpent.GetValueOrDefault(Engine.Campaign.Ledger.Order);
            var says = UsedMarket.OrderBlocked(p, code, rarity, 2026, printings, cards);
            var fourth = UsedMarket.Order(p, code, rarity, 2026, printings, cards);
            Check($"8. a special order of a 4th identical copy ({cards.Get(code)?.Name} {rarity}, three ordered: identical {identical}) is refused (\"{says}\"; the first was open: {firstSays ?? "null"}): "
                  + $"Order returns null, no DP, nothing added; balanced",
                firstSays == null && identical && says == Collection.ExactCopyRefusal && fourth == null && p.Dp == dp && p.Collection.Owned(code) == owned && owned == 3
                && p.DpSpent.GetValueOrDefault(Engine.Campaign.Ledger.Order) == orderSpent && Balanced(p));
        }

        // Optional: a copy of a real save (never the original), loaded, saved to scratch and loaded again.
        if (Environment.GetEnvironmentVariable("YGO_SAVE_COPY") is { Length: > 0 } copyPath && File.Exists(copyPath))
        {
            var lines = File.ReadAllLines(copyPath).Select(l => l.Trim()).Where(l => l.StartsWith("copy ")).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
            var save = Profile.Load(copyPath)!;
            var loaded = save.Collection.All.ToDictionary(c => c.Id, c => (c.Code, c.Paid, c.Grade, c.Slab, c.Set));
            bool all = lines.Count == loaded.Count && lines.All(f => int.TryParse(f[5], out var id) && loaded.TryGetValue(id, out var c) && c.Code.ToString() == f[1]
                                                                    && (f.Length <= 7 || c.Paid.ToString() == f[7]));
            int perCard = save.Collection.Codes.Max(c => save.Collection.Owned(c));
            var scratch = Path.Combine(Path.GetTempPath(), $"ygo-savecopy-{Guid.NewGuid():N}.txt");
            save.Save(scratch);
            var reread = Profile.Load(scratch)!;
            File.Delete(scratch); File.Delete(scratch + ".bak");
            bool same = reread.Collection.All.All(c => loaded.TryGetValue(c.Id, out var o) && o.Paid == c.Paid && o.Code == c.Code) && reread.Collection.Total == loaded.Count;
            Check($"a copy of a real save ({lines.Count} copy lines, at most {perCard} a card) loads with every copy, id and Paid, and round-trips; ledger net {Engine.Campaign.Ledger.Net(save):N0} "
                  + $"against Dp {save.Dp:N0} - {Profile.StartingDp:N0}", all && same);
        }
        return failures();
    }

    /// <summary>
    /// Deck pins (picks, in pick order) in <see cref="Collection.Assign(Deck, ICardDataProvider)"/>: picks are honoured; a pick
    /// falls back best-first when its copy is at the desk, sold, already placed or fits no free slot's text; a picked original
    /// goes to the slot asking for its text; picks survive a sort and a removal; a partner's assignment (usePins false)
    /// ignores them; Side slots have none; and <see cref="Added.NewVersion"/>.
    /// </summary>
    public static int Pins(ICardDataProvider cards, string root)
    {
        var check = Counter(out var failures);
        void Check(string what, bool ok) => check(what, ok);
        Console.WriteLine("\nDeck pins (JAK-38): which copy a slot plays:");
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var texts = VersionSetup.Load(cards, root);
        Collection Owning()
        {
            var col = new Profile().Collection;
            col.Salt = 0x9175;
            col.Texts = texts;
            col.Printings = printings;
            col.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            foreach (var (rarity, original) in new[] { (Rarity.UltraRare, false), (Rarity.SuperRare, false), (Rarity.Common, false), (Rarity.Common, true) })
            {
                var c = col.NewCopy(SanganBase, rarity, CopySource.Shop);
                c.Grade = 8;
                c.Paid = 50;
                col.Stamp(c, original ? "MRD-069" : "MRD-EN069", original ? "2002-06-26" : "2023-04-20");
                col.Insert(c);
            }
            return col;
        }
        CardCopy Of(Collection col, Rarity r, bool original) => col.CopiesOf(SanganBase).First(c => c.Rarity == r && (c.Text != 0) == original);
        Deck Pinned(Deck d, params ((uint, int) slot, int id)[] pins)
        {
            CopyPins.Write(d, pins.ToDictionary(x => x.slot, x => x.id));
            return d;
        }
        string Ids(IEnumerable<CardCopy?> a) => string.Join(",", a.Select(c => c == null ? "-" : c.Id.ToString()));

        var col = Owning();
        var ultra = Of(col, Rarity.UltraRare, false);
        var super = Of(col, Rarity.SuperRare, false);
        var common = Of(col, Rarity.Common, false);
        var original = Of(col, Rarity.Common, true);
        var plain = new Deck { Main = { SanganBase, SanganBase, SanganBase } };
        var unpinned = col.Assign(plain, cards);
        // Picks in pick order: the current Common, then the original.
        var deck = Pinned(new Deck { Main = { SanganBase, SanganBase, SanganBase } }, ((SanganBase, 0), common.Id), ((SanganBase, 1), original.Id));
        var honoured = col.Assign(deck, cards);
        Check($"unpinned, 3 current slots play the best current copies [{Ids(unpinned)}]; with the Common and the original picked they play [{Ids(honoured)}]: "
              + "the picks first, in pick order, the free slot the best copy left",
            unpinned.SequenceEqual(new[] { ultra, super, common }) && honoured.SequenceEqual(new[] { common, original, ultra }));

        // The picked copy away at the Grading Desk, then sold: its slot falls back best-first; back again, the pick plays again.
        common.ReadyAt = 99999;
        var atDesk = col.Assign(deck, cards);
        common.ReadyAt = 0;
        var back = col.Assign(deck, cards);
        col.Remove(common);
        var sold = col.Assign(deck, cards);
        col.Insert(common);
        Check($"the picked copy away at the desk: it falls back best-first [{Ids(atDesk)}]; back, it plays again [{Ids(back)}]; sold: falls back [{Ids(sold)}]",
            atDesk.SequenceEqual(new[] { original, ultra, super }) && back.SequenceEqual(honoured) && sold.SequenceEqual(new[] { original, ultra, super }));

        // Text passes: a picked original goes to the slot asking for its text wherever it is; a picked current copy can't play an
        // original-text slot, so with no current slot it falls back (the slot takes the original).
        var asks = Pinned(new Deck { Main = { SanganBase, SanganPre } }, ((SanganBase, 0), original.Id));
        var toAsking = col.Assign(asks, cards);
        var onlyPre = Pinned(new Deck { Main = { SanganPre } }, ((SanganBase, 0), ultra.Id));
        var mismatch = col.Assign(onlyPre, cards);
        var mixed = Pinned(new Deck { Main = { SanganPre, SanganBase } }, ((SanganBase, 0), ultra.Id));
        var mixedGot = col.Assign(mixed, cards);
        Check($"a picked original goes to the slot asking for its text ([current, original-text] plays [{Ids(toAsking)}]); a picked current copy fits no original-text slot: alone it "
              + $"falls back [{Ids(mismatch)}], beside a current slot it plays there [{Ids(mixedGot)}]",
            toAsking[1] == original && toAsking[0] == ultra && mismatch[0] == original && mixedGot[0] == original && mixedGot[1] == ultra);

        // A deck sort and a removal don't lose or misplace a pick: picks belong to the card, not to a slot.
        var sortedDeck = Pinned(new Deck { Main = { SanganPre, 89631139, SanganBase, 89631139, SanganBase } }, ((SanganBase, 0), common.Id), ((SanganBase, 1), original.Id));
        var before = col.Assign(sortedDeck, cards).Where(c => c != null && c.Code == SanganBase).ToList();
        var resorted = sortedDeck.Clone();
        resorted.Main = sortedDeck.Main.OrderBy(c => c).ToList();
        var after = col.Assign(resorted, cards);
        int preSlot = resorted.Main.IndexOf(SanganPre);
        var trimmed = sortedDeck.Clone();
        trimmed.Main.Remove(SanganBase);
        var afterRemove = col.Assign(trimmed, cards);
        var oneLeft = Pinned(new Deck { Main = { SanganBase } }, ((SanganBase, 0), common.Id), ((SanganBase, 1), original.Id));
        Check($"a sort keeps the picks on the slots they fit (the original on the original-text slot, at {preSlot} now; [{Ids(after)}]); removing a copy keeps both picks "
              + $"([{Ids(afterRemove)}]); one slot left plays the first pick only ([{Ids(col.Assign(oneLeft, cards))}])",
            before.Contains(common) && before.Contains(original) && after[preSlot] == original && after.Contains(common)
            && afterRemove.Contains(common) && afterRemove[trimmed.Main.IndexOf(SanganPre)] == original && col.Assign(oneLeft, cards).SequenceEqual(new[] { common }));

        // One copy picked twice: placed once. A partner's lent deck (usePins false) ignores pins. Side slots have none.
        var twice = Pinned(new Deck { Main = { SanganBase, SanganBase }, Side = { SanganBase } }, ((SanganBase, 0), original.Id), ((SanganBase, 1), original.Id), ((SanganBase, 2), original.Id));
        var doubled = col.Assign(twice, cards);
        var partner = col.Assign(twice, cards, usePins: false);
        Check($"one copy picked twice is placed once, the other slot best-first [{Ids(doubled)}]; usePins false plays best-first [{Ids(partner)}]; the Side slot isn't assigned ({doubled.Count} slots)",
            doubled.Count == 2 && doubled[0] == original && doubled[1] == ultra && partner.SequenceEqual(col.Assign(new Deck { Main = { SanganBase, SanganBase } }, cards)));

        // NewVersion: the first kept copy of its version says so; a second of it doesn't; a sold one never does.
        var fresh = Owning();
        Added Arrive(int grade, string setCode, string printed)
        {
            var c = fresh.NewCopy(SanganBase, Rarity.Common, CopySource.Pack);
            c.Grade = grade;
            fresh.Stamp(c, setCode, printed);
            return fresh.Take(c);
        }
        var firstMint = Arrive(9, "MRD-EN069", "2023-04-20");
        var secondMint = Arrive(10, "MRD-EN069", "2023-04-20");
        var nmAgain = Arrive(8, "MRD-EN069", "2023-04-20");
        Arrive(8, "MRD-EN069", "2023-04-20");
        var soldNm = Arrive(7, "MRD-EN069", "2023-04-20");
        var newPrint = Arrive(8, "LCJW-EN000", "2023-04-20");
        Check($"Added.NewVersion: a first Raw Mint Common is new ({firstMint.NewVersion}), a second (a Raw 10) isn't ({secondMint.NewVersion}), another Near Mint isn't ({nmAgain.NewVersion}), "
              + $"a 4th identical sold isn't ({soldNm.NewVersion}), a new printing is ({newPrint.NewVersion})",
            firstMint.NewVersion && !secondMint.NewVersion && !nmAgain.NewVersion && !soldNm.Kept && !soldNm.NewVersion && newPrint.NewVersion);

        // Read tolerates junk, Write sorts and drops an empty map, PinnedIds unions decks.
        var junk = new Deck();
        junk.Notes[CopyPins.NoteKey] = "26202165:0:5 bad 1:x:2 :1:3 26202165:1:0 89631139:2:7 26202165:0:6";
        var read = CopyPins.Read(junk);
        var w = new Deck();
        CopyPins.Write(w, new Dictionary<(uint code, int k), int> { [(89631139, 1)] = 9, [(26202165, 2)] = 4, [(26202165, 0)] = 3 });
        string note = w.Note(CopyPins.NoteKey);
        CopyPins.Write(w, new Dictionary<(uint code, int k), int>());
        Check($"#pins: junk skipped ({read.Count} read: {string.Join(" ", read.Select(x => $"{x.Key.code}:{x.Key.k}:{x.Value}"))}), written sorted (\"{note}\"), an empty map removes the note; "
              + "PinnedIds unions decks",
            read.Count == 2 && read[(26202165, 0)] == 6 && read[(89631139, 2)] == 7 && note == "26202165:0:3 26202165:2:4 89631139:1:9" && !w.Notes.ContainsKey(CopyPins.NoteKey)
            && CopyPins.PinnedIds(new[] { junk, deck }).SetEquals(new[] { 6, 7, common.Id, original.Id }));
        return failures();
    }

    /// <summary>The "#pins" note in deck files: it's a <see cref="Deck.NoteKeys"/> entry, round-trips .ydk, survives a rename and a copy.</summary>
    public static int DeckFiles()
    {
        var check = Counter(out var failures);
        void Check(string what, bool ok) => check(what, ok);
        Console.WriteLine("\nDeck pins in deck files (JAK-38):");
        var deck = new Deck { Name = "Pinned", Campaign = true, Main = { 26202165, 26202165, 89631139 }, Extra = { 63977008 } };
        deck.Notes["era"] = "2005";
        CopyPins.Write(deck, new Dictionary<(uint code, int k), int> { [(26202165, 1)] = 42, [(63977008, 0)] = 7 });
        var text = DeckCodes.ToYdk(deck);
        var parsed = Deck.ParseYdk(text, "Pinned");
        bool trip = Deck.NoteKeys.Contains(CopyPins.NoteKey) && text.Contains("#pins 26202165:1:42 63977008:0:7\n")
                    && CopyPins.Read(parsed).Count == 2 && CopyPins.Read(parsed)[(26202165, 1)] == 42 && parsed.Main.SequenceEqual(deck.Main) && parsed.Note("era") == "2005"
                    && DeckCodes.ToYdk(parsed) == text && CopyPins.Read(parsed.Clone()).Count == 2;
        var temp = Path.Combine(Path.GetTempPath(), "ygo-pins-" + Guid.NewGuid().ToString("N"));
        bool renamed = false, copied = false;
        try
        {
            var lib = new DeckLibrary(Path.Combine(temp, "decks"), Path.Combine(temp, "mods", "decks"));
            lib.Save(deck);
            renamed = lib.Rename("Pinned", "Renamed", out var final, out _) && CopyPins.Read(lib.Load(final)).SequenceEqual(CopyPins.Read(deck));
            var copy = lib.Load("Renamed").Clone();
            copy.Name = "Copy of Renamed";
            lib.Save(copy);
            copied = CopyPins.Read(lib.Load("Copy of Renamed")).SequenceEqual(CopyPins.Read(deck));
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); }
        Check($"#pins is a deck note: written in .ydk, read back the same, kept by Clone, a rename (DeckLibrary.Rename) and Save as ({renamed}, {copied})", trip && renamed && copied);
        return failures();
    }
}
