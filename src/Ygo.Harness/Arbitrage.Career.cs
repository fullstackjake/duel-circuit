using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// The Career's loops (JAK-57, docs/dev/CAREER-SPEC-2026-12-01.md 7.3): K1-K11 and K13-K15 on the engine's own record methods and
/// <see cref="Accomplishments.AfterDuel"/> with hand-built "full stats" (<see cref="CareerTest.Full"/>: every one-on-one in-duel
/// accomplishment that can be met together, 16 of them repeatable). Each farm runs on twin profiles (same steps, one without
/// AfterDuel) and enforces the bound of ECONOMY-TARGETS 4 (choice c, JAK-154): the Career adds at most the win's DP to a duel
/// (with it at most twice the twin's), the record methods pay the twin's DP exactly (circuit, tag, prizes, losses, level-ups), and
/// on every win accomplish.repeat equals the rule: the eligible repeats' own amounts, the four highest, capped at the win's DP in
/// 25s (<see cref="CareerTest.RepeatFormula"/>). First-times and career tiers are the once-per-save pool (52,150 DP and 24 tokens):
/// each loop prints what of it a loop paid, and K6 proves none of it pays twice. Returns the loops that fail.
/// </summary>
public static partial class Arbitrage
{
    public static int CareerLoops(ICardDataProvider cards, string root, List<Personality> roster, Circuits circuits, Library library)
    {
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        Console.WriteLine("\nThe Career (JAK-57, CAREER-SPEC 7.3; JAK-154): with the Career a duel pays at most the same duel without it + the win's DP:");
        var campaignDir = Path.Combine(root, "campaign");
        var story = Story.Load(Path.Combine(campaignDir, "story.txt"));
        bool SceneExists(string id) => story.Scenes.Any(s => s.Id == id);
        var data = Accomplishments.Load(campaignDir, SceneExists);
        if (data.All.Count == 0 || data.Problems.Count > 0) { Verdict($"campaign/accomplishments.txt loads ({data.All.Count} entries, {data.Problems.Count} problems)", false); return bad; }
        var guests = GuestList.Load(Path.Combine(campaignDir, "guests.txt"), roster, library);
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var ladder = Ladder.Load(Path.Combine(campaignDir, Ladder.FileName), roster, deckFiles.ContainsKey);
        const int Top = 50_000_000;

        int Kind(Profile p, string kind) => p.DpEarned.TryGetValue(kind, out var v) ? v : 0;
        int Acc(Profile p) => p.DpEarned.Where(e => e.Key.StartsWith("accomplish.", StringComparison.Ordinal)).Sum(e => e.Value);
        int Base(Profile p) => p.DpEarned.Where(e => !e.Key.StartsWith("accomplish.", StringComparison.Ordinal)).Sum(e => e.Value);
        int Pool(Profile p) => Kind(p, Ledger.AccomplishDuel) + Kind(p, Ledger.AccomplishCareer) + Kind(p, Ledger.AccomplishBackfill);
        Profile Fresh(int exp) => CareerTest.Fresh(exp);
        int Formula(DuelReward r, IEnumerable<int> amounts, Accomplishments d) =>
            CareerTest.RepeatFormula(r.WinDp, amounts, d.Rules.Share, d.Rules.Slots, r.FirstWin, d.Rules.RepeatRematches);
        // The repeat amounts a full-stats duel is eligible for: the ones met before (a first-time doesn't take a slot).
        List<int> Eligible(Accomplishments d, Profile p, IEnumerable<string> ids) =>
            ids.Where(id => p.Career.Earned.TryGetValue(id, out var r) && r.Times > 0).Select(id => d.Find(id)?.RepeatDp ?? 0).ToList();
        var fullAmounts = CareerTest.FullAmounts(data);
        string Mode(CareerMode m) => m.ToString().ToLowerInvariant();

        // One counted duel on the career profile: AfterDuel with full stats after the record; checks the repeat formula on a win.
        int formulaMisses = 0, formulaWant = 0;
        // Tag duels: only `tag: yes` entries count (Closing Act, the one repeatable): eligible is at most 1.
        var tagRepeats = data.All.Where(x => x.Scope == AccScope.Duel && x.Tag && x.Repeats).Select(x => x.Id).ToList();
        CareerResult Count(Accomplishments d, Profile p, DuelReward? r, CareerMode mode = CareerMode.Circuit, int winner = 0, bool loaner = false, bool tag = false,
            DuelStats? stats = null, DuelEnd end = DuelEnd.Natural)
        {
            var eligible = Eligible(d, p, tag ? tagRepeats : CareerTest.FullRepeats);
            var s = stats ?? (tag ? null : CareerTest.Full(cards));
            if (tag && stats == null)
            {
                var full = CareerTest.Full(cards);
                s = new DuelStats(full.Tally, cards, () => true) { YouFinished = true, Monsters = full.Monsters, Dealt = full.Dealt };
            }
            var res = d.AfterDuel(p, s, new CareerContext { Mode = mode, Winner = winner, Reward = r, Loaner = loaner, Tag = tag, End = end, DeckName = "farm", Opponent = "vera" });
            if (winner == 0 && end == DuelEnd.Natural && r != null)
            {
                int want = Formula(r, eligible, d);
                formulaWant += want;
                if (res.RepeatDp != want) formulaMisses++;
            }
            return res;
        }

        // ---- K1 / K1b: the rematch farm, levels 40 and 99 ----
        var shipped = File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName));
        foreach (var (label, d, wantDuel) in new[]
        {
            ("K1", data, 150 + CareerTest.RepeatFormula(150, fullAmounts)),
            ("K1b repeat-rematches no", Accomplishments.Parse(shipped.Replace("rule: repeat-rematches yes", "rule: repeat-rematches no"), SceneExists), 150),
            ("K1b repeat-share 2", Accomplishments.Parse(shipped.Replace("rule: repeat-share 1", "rule: repeat-share 2"), SceneExists), 150 + CareerTest.RepeatFormula(150, fullAmounts, share: 2)),
        })
            foreach (int level in new[] { 40, 99 })
            {
                var with = Fresh(ExpFor(level));
                var twin = Fresh(ExpFor(level));
                for (int m = 0; m < circuits.All[0].Matches.Count; m++)
                {
                    Count(d, with, circuits.Record(with, 0, m, 0));
                    circuits.Record(twin, 0, m, 0);
                }
                int b0 = Base(with), t0 = Base(twin), rep0 = Kind(with, Ledger.AccomplishRepeat), duel0 = Kind(with, Ledger.AccomplishDuel), pool0 = Pool(with);
                formulaMisses = 0;
                for (int i = 0; i < FarmDuels; i++)
                {
                    Count(d, with, circuits.Record(with, 0, 0, 0));
                    circuits.Record(twin, 0, 0, 0);
                }
                int repeat = Kind(with, Ledger.AccomplishRepeat) - rep0, baseWith = Base(with) - b0, baseTwin = Base(twin) - t0;
                double perDuel = (baseWith + repeat) / (double)FarmDuels, twinDuel = baseTwin / (double)FarmDuels;
                int wantRepeat = (wantDuel - 150) * FarmDuels;
                Verdict($"{label} at level {level}: {FarmDuels} rematch wins (Beginner match 0, full stats) pay {perDuel:0.#} a duel with the Career, {twinDuel:0.#} without "
                        + $"(want {wantDuel} and 150); accomplish.repeat {repeat:N0} (want {wantRepeat:N0}); accomplish.duel after the clear {Kind(with, Ledger.AccomplishDuel) - duel0}; "
                        + $"tiers paid meanwhile {Pool(with) - pool0:N0} (the once-per-save pool); repeat formula missed {formulaMisses}",
                    baseWith == baseTwin && twinDuel == 150 && perDuel == wantDuel && repeat == wantRepeat && Kind(with, Ledger.AccomplishDuel) == duel0 && formulaMisses == 0
                    && perDuel <= 2 * twinDuel);
            }

        // ---- K2: one first win in each band (own and loaner), a Library first win, a Ladder first climb ----
        {
            var rows = new List<string>();
            bool ok = true;
            formulaMisses = 0;
            void Row(string name, Func<Profile, DuelReward?> record, CareerMode mode)
            {
                var p = Fresh(Top);
                foreach (var e in data.All.Where(x => x.Scope == AccScope.Duel)) p.Career.Earned[e.Id] = new AccRecord { Id = e.Id, Times = 1, First = "2026-12-01" };
                var r = record(p);
                if (r == null) { rows.Add($"{name}: not recorded"); ok = false; return; }
                var res = Count(data, p, r, mode);
                int want = CareerTest.RepeatFormula(r.WinDp, fullAmounts);
                rows.Add($"{name} w {r.WinDp}: {res.RepeatDp}");
                ok &= res.RepeatDp == want && res.FirstDp == 0;
            }
            for (int c = 0; c < circuits.All.Count; c++)
            {
                int cc = c;
                Row($"{circuits.All[c].Name}", p => circuits.Record(p, cc, 0, 0), CareerMode.Circuit);
                Row($"{circuits.All[c].Name} loaner", p => circuits.Record(p, cc, 0, 0, loaner: true), CareerMode.Circuit);
            }
            Row("Library first win", p => { p.LibraryOpen = true; return library.Record(p, 0, 0, 0, loaner: false, built: true); }, CareerMode.Cup);
            Row("Ladder first climb", p =>
            {
                for (int r = 0; r < library.Rounds.Count; r++) p.LibraryWins[library.FinalKey(r)] = 1;
                if (ladder.Opener != null) p.Wins[ladder.Opener.Id] = 1;
                var seat = ladder.Next(p, p.Ladder, library);
                return seat == null ? null : ladder.Record(p, p.Ladder, library, seat, 0)?.Reward;
            }, CareerMode.Ladder);
            var first = Fresh(Top);
            int firstPaid = Count(data, first, circuits.Record(first, 0, 0, 0)).FirstDp, firstAgain = Count(data, first, circuits.Record(first, 0, 1, 0)).FirstDp;
            Verdict($"K2 first wins, every accomplishment met before: repeat = min(the win, the four highest amounts) each ({string.Join("; ", rows)}); a fresh save's first-times pay once in full ({firstPaid:N0}, then {firstAgain})",
                ok && firstPaid > 0 && firstAgain == 0 && formulaMisses == 0);
        }

        // ---- K3: 200 loaner rematches ----
        {
            var with = Fresh(Top);
            var twin = Fresh(Top);
            for (int m = 0; m < circuits.All[0].Matches.Count; m++) { Count(data, with, circuits.Record(with, 0, m, 0, loaner: true)); circuits.Record(twin, 0, m, 0, loaner: true); }
            int b0 = Base(with), t0 = Base(twin), rep0 = Kind(with, Ledger.AccomplishRepeat);
            for (int i = 0; i < FarmDuels; i++) { Count(data, with, circuits.Record(with, 0, 0, 0, loaner: true)); circuits.Record(twin, 0, 0, 0, loaner: true); }
            int repeat = Kind(with, Ledger.AccomplishRepeat) - rep0;
            double per = (Base(with) - b0 + repeat) / (double)FarmDuels, twinPer = (Base(twin) - t0) / (double)FarmDuels;
            Verdict($"K3 {FarmDuels} loaner rematches: repeat {repeat / FarmDuels} each (want 75: the whole win); {per:0.#} a duel (want 150), {twinPer:0.#} without",
                repeat == 75 * FarmDuels && per == 150 && twinPer == 75);
        }

        // ---- K4: 200 concessions and 200 quit-settled losses with full stats passed ----
        {
            var p = Fresh(ExpFor(40));
            int last = circuits.All.Count - 1;
            var allowed = new HashSet<string> { "duels", "losses", "conceded", "left" };
            int tiers0 = p.Career.Earned.Count;
            for (int i = 0; i < FarmDuels; i++)
            {
                Count(data, p, circuits.Record(p, last, 0, 1, conceded: true), winner: 1, end: DuelEnd.Conceded);
                p.LiveDuel = new LiveDuel { Kind = LiveDuels.Circuit, Event = last, Match = 0 };
                LiveDuels.Settle(p, circuits, library, guests, career: data);
            }
            var moved = p.Career.Totals.Where(t => t.Value != 0).Select(t => t.Key).ToList();
            Verdict($"K4 {FarmDuels} concessions (full stats passed) and {FarmDuels} quits settled at load: accomplish.* {Acc(p)}; moved {string.Join(", ", moved.Select(k => $"{k} {p.Career.Total(k)}"))}; "
                    + $"deck duels {p.Career.Decks.GetValueOrDefault("farm")?.Duels}; tiers {p.Career.Earned.Count - tiers0}; streak {p.Career.Total("streak")}",
                Acc(p) == 0 && moved.All(allowed.Contains) && p.Career.Total("duels") == 2 * FarmDuels && p.Career.Total("conceded") == FarmDuels
                && p.Career.Total("left") == FarmDuels && p.Career.Earned.Count == tiers0 && p.Career.Total("streak") == 0 && p.Career.Total("monsters") == 0);
        }

        // ---- K5: the modes that pay no win DP, on their real record paths: a Locals title run (twin profiles: the entry stays
        // DP-negative with the Career), an alley stake win, an Alley Brawl win, a No Limits win, a Road win; then a draw and a loss.
        // Each result's DuelReward is the one the record path returns (the Road's RoadDuelResult carries none: Reward null, as the
        // app passes); WinDp must stay 0 on every one, so repeat pays 0 there.
        {
            var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
            var ratings = DeckRatings.Load(Path.Combine(campaignDir, DeckRatings.FileName));
            Deck? LoadDeck(string name) { if (!deckFiles.TryGetValue(name, out var f)) return null; var dk = Deck.LoadYdk(f); dk.Name = name; return dk; }
            var prizes = new PrizePacks(cards, printings, LoadDeck);
            var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
            starter.Name = "Starter";
            var rows = new List<string>();
            bool ok = true;
            void ModeRow(string name, IReadOnlyList<CareerResult> results, IReadOnlyList<int> winDps, bool drove)
            {
                if (!drove || results.Count < 2) { rows.Add($"{name}: NOT DRIVEN"); ok = false; return; }
                int repeat = results.Sum(x => x.RepeatDp), firstLater = results.Skip(1).Sum(x => x.FirstDp);
                rows.Add($"{name}: {results.Count} wins, WinDp {string.Join("/", winDps.Distinct())}, first-times {results[0].FirstDp} then {firstLater}, repeat {repeat}");
                ok &= winDps.All(w => w == 0) && repeat == 0 && results[0].FirstDp > 0 && firstLater == 0;
            }
            // Locals: a library champion enters a cup's Locals and takes the title, twice; the twin does the same without the Career.
            {
                Profile Champ()
                {
                    var p = CareerTest.Fresh(Top);
                    p.LibraryOpen = true;
                    p.Earn(Ledger.Debug, 100_000);
                    for (int c = 0; c < library.Cups.Count; c++)
                        for (int m = 0; m < library.Cups[c].Matches.Count; m++) library.Record(p, c, m, 0, loaner: false, built: true, deck: "mine");
                    return p;
                }
                var with = Champ();
                var twin = Champ();
                int cup = Enumerable.Range(0, library.Cups.Count).FirstOrDefault(c => library.Cups[c].Locals.Count == Brackets.LocalsPerCup);
                var results = new List<CareerResult>();
                var winDps = new List<int>();
                var nets = new List<(int with, int twin)>();
                var pools = new List<int>();
                bool drove = true;
                for (int run = 0; run < 2 && drove; run++)
                {
                    int Run(Profile p, bool career)
                    {
                        int dp0 = p.Dp;
                        var b = Brackets.EnterLocals(p, library, cup, ratings, library.Cups[cup].Matches.Last().Deck);
                        if (b == null) { drove = false; return 0; }
                        while (!b.Done && b.YourMatch() >= 0)
                        {
                            Brackets.StartYours(b);
                            var r = Brackets.RecordYours(p, library, b, 0, loaner: false);
                            if (r == null) { drove = false; break; }
                            if (career) { winDps.Add(r.Reward.WinDp); results.Add(Count(data, p, r.Reward, CareerMode.Locals)); }
                        }
                        Brackets.SkipToEnd(b);
                        Brackets.Finish(p, library, b, prizes);
                        return p.Dp - dp0;
                    }
                    int pool0 = Pool(with);
                    nets.Add((Run(with, true), Run(twin, false)));
                    pools.Add(Pool(with) - pool0);
                }
                ModeRow("Locals title runs", results, winDps, drove);
                // With the Career an entry nets the twin's plus only the once-per-save pool (first-times, tiers): no repeat, and with the
                // pool taken out it is below 0.
                bool negative = drove && nets.Count == 2 && pools.Count == 2 && Enumerable.Range(0, 2).All(i => nets[i].with - pools[i] == nets[i].twin && nets[i].twin < 0);
                rows.Add($"Locals entry net with/without the Career: run 1 {nets.ElementAtOrDefault(0).with:+#,0;-#,0;0}/{nets.ElementAtOrDefault(0).twin:+#,0;-#,0;0} "
                         + $"(once-per-save pool {pools.ElementAtOrDefault(0):N0}), run 2 {nets.ElementAtOrDefault(1).with:+#,0;-#,0;0}/{nets.ElementAtOrDefault(1).twin:+#,0;-#,0;0} "
                         + $"(pool {pools.ElementAtOrDefault(1):N0}): with the pool out, equal to the twin and below 0 (prize cards kept, not sold)");
                ok &= negative;
            }
            // The alley: a stake win at Dumpster Row, an Alley Brawl won, a No Limits stake win.
            {
                var a = AlleyTest.Load(cards, root, printings, roster, library);
                int dumpster = a.Data.IndexOf("dumpster-row");
                var p = AlleyTest.OrvelOpen(starter, cards, printings, library, 0xCA4EE5, dp: 200_000);
                p.Exp = Top;
                p.Career.BackfillDone = true;
                var results = new List<CareerResult>();
                var winDps = new List<int>();
                for (int i = 0; i < 2; i++)
                {
                    var r = AlleyTest.Duel(p, a, dumpster, 0);
                    if (r == null) break;
                    winDps.Add(r.Reward.WinDp);
                    results.Add(Count(data, p, r.Reward, CareerMode.Alley));
                }
                ModeRow("alley stake wins (Dumpster Row)", results, winDps, results.Count == 2);

                var q = AlleyTest.OrvelOpen(starter, cards, printings, library, 0xB4A771, dp: 200_000);
                q.Exp = Top;
                q.Career.BackfillDone = true;
                results = new List<CareerResult>();
                winDps = new List<int>();
                string? blocked = Brackets.EnterBlocked(q, a.Data, Brackets.BrawlKind);
                var bracket = blocked == null ? Brackets.EnterAlley(q, a.Data, Brackets.BrawlKind, a.Ctx) : null;
                while (bracket != null && bracket.YourMatch() >= 0)
                {
                    Brackets.StartYours(bracket);
                    var r = Brackets.RecordYours(q, library, bracket, 0, loaner: false);
                    if (r == null) break;
                    winDps.Add(r.Reward.WinDp);
                    results.Add(Count(data, q, r.Reward, CareerMode.Bracket));
                }
                ModeRow($"an Alley Brawl won{(blocked != null ? $" (entry refused: {blocked})" : "")}", results, winDps, bracket != null);

                var nl = AlleyTest.ReadyNoLimits(a, cards);
                int nlt = nl.Data.IndexOf("no-limits");
                var n = AlleyTest.NoLimitsOpen(starter, cards, printings, library, 0x9011, dp: 200_000);
                n.Exp = Top;
                n.Career.BackfillDone = true;
                results = new List<CareerResult>();
                winDps = new List<int>();
                for (int i = 0; i < 2; i++)
                {
                    var r = AlleyTest.Duel(n, nl, nlt, 0);
                    if (r == null) break;
                    winDps.Add(r.Reward.WinDp);
                    results.Add(Count(data, n, r.Reward, CareerMode.Alley));
                }
                ModeRow("No Limits stake wins", results, winDps, results.Count == 2);
            }
            // The Road: a rank-0 run's duels won through RoadPlay (its result type has no DuelReward, so the app passes none).
            {
                var road = Road.Load(campaignDir, roster, deckFiles.ContainsKey);
                var p = CareerTest.Fresh(Top);
                p.LibraryOpen = true;
                p.Earn(Ledger.Debug, 100_000);
                p.Road.MaxRank = Road.Ranks - 1;
                var results = new List<CareerResult>();
                bool started = road.Pool.Count > 0 && RoadPlay.Preview(p, road, 0).StartOffer is { Count: > 0 } offer && RoadPlay.Start(p, road, 0, offer[0]) != null;
                for (int duel = 0; started && duel < 2; duel++)
                {
                    for (int g = 0; g < 10 && p.Road.Active is RoadProgress act && act.Phase is RoadPhase.Fork or RoadPhase.Swap or RoadPhase.Boon; g++)
                    {
                        if (act.Phase == RoadPhase.Fork) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                        else if (act.Phase == RoadPhase.Swap) RoadPlay.Swap(p.Road, road, null);
                        else RoadPlay.TakeBoon(p.Road, road, null);
                    }
                    if (p.Road.Active?.Phase != RoadPhase.Duel) break;
                    RoadPlay.Next(p.Road, road, roster);
                    RoadPlay.BeginDuel(p.Road);
                    RoadPlay.RecordDuel(p, road, 0);
                    results.Add(Count(data, p, null, CareerMode.Road));
                }
                bool noReward = !typeof(RoadDuelResult).GetFields().Any(f => f.FieldType == typeof(DuelReward));
                ModeRow($"Road wins (RoadDuelResult carries no DuelReward: {noReward})", results, results.Select(_ => 0).ToList(), started && noReward);
            }
            // A draw and a loss: never an accomplishment, never repeat.
            foreach (var (name, winner) in new[] { ("a circuit draw", 2), ("a circuit loss", 1) })
            {
                var p = CareerTest.Fresh(Top);
                var r1 = Count(data, p, circuits.Record(p, 0, 0, winner), winner: winner);
                var r2 = Count(data, p, circuits.Record(p, 0, 0, winner), winner: winner);
                rows.Add($"{name}: first {r1.FirstDp}/{r2.FirstDp}, repeat {r1.RepeatDp + r2.RepeatDp}");
                ok &= r1.FirstDp + r2.FirstDp + r1.RepeatDp + r2.RepeatDp == 0;
            }
            Verdict($"K5 the modes with no win DP, on their real record paths: {string.Join("; ", rows)}", ok);
        }

        // ---- K6: every first-time and tier already earned; New Game+; a champion lap ----
        {
            var p = Fresh(Top);
            foreach (var e in data.All)
                p.Career.Earned[e.Id] = e.Scope == AccScope.Duel ? new AccRecord { Id = e.Id, Times = 1, First = "2026-12-01" }
                    : new AccRecord { Id = e.Id, Tier = e.Tiers.Count, First = "2026-12-01" };
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++) circuits.Record(p, c, m, 0);
            p.NewGamePlus(circuits);
            int pool0 = Pool(p), rep0 = Kind(p, Ledger.AccomplishRepeat), wins = 0;
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++) { Count(data, p, circuits.Record(p, c, m, 0)); wins++; }
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++) { Count(data, p, circuits.RecordTag(p, t, m, 0), CareerMode.Tag, tag: true); wins++; }
            p.Career.BackfillDone = false;
            int bf = data.Backfill(p).Dp;
            Verdict($"K6 every first-time and tier earned, New Game+, a champion lap ({wins} wins): accomplish.duel/.career/.backfill moved {Pool(p) - pool0} (a back-fill on top: {bf}); "
                    + $"repeat kept paying ({Kind(p, Ledger.AccomplishRepeat) - rep0:N0})",
                Pool(p) == pool0 && bf == 0 && Kind(p, Ledger.AccomplishRepeat) > rep0);
        }

        // ---- K7: an old save back-filled twice ----
        {
            var p = new Profile { Exp = 20000 };
            for (int i = 0; i < 32; i++) p.Wins[$"old-{i:00}"] = 1;
            p.Wins["old-00"] += 6;
            int a = data.Backfill(p).BackfillDp;
            var path = Path.Combine(Path.GetTempPath(), "ygo-k7-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt");
            p.Save(path, backup: false);
            var text = File.ReadAllText(path);
            var back = Profile.Load(path)!;
            File.Delete(path);
            int b = data.Backfill(back).BackfillDp;
            Verdict($"K7 a fixture old save (38 wins, 32 beaten): accomplish.backfill {Kind(p, Ledger.AccomplishBackfill)} after the first back-fill ({a}), then {b} after a save and load; careerbf written ({text.Contains("\ncareerbf 1")})",
                a == 600 && Kind(p, Ledger.AccomplishBackfill) == 600 && b == 0 && text.Contains("\ncareerbf 1"));
        }

        // ---- K8: the static data check ----
        {
            var spending = new System.Text.RegularExpressions.Regex(@"(dp|pack|sale|sell|sold|owned|token|stamp|bount|spent|price|buy|trade|slab|grade)");
            var keys = data.All.SelectMany(d => d.Need.Select(n => System.Text.RegularExpressions.Regex.Match(n, @"^([a-z.]+)(>=|<=|==)").Groups[1].Value).Append(d.Count))
                .Where(k => k.Length > 0).Distinct().ToList();
            var spendKeys = keys.Where(k => spending.IsMatch(k)).ToList();
            bool hiddenDp = data.All.Any(d => d.Hidden && d.Pays.Any(g => g.Any(r => r.Kind == "dp")));
            var noRepeat = data.All.Where(d => d.Scope == AccScope.Duel && !d.Hidden && !d.Repeats).Select(d => d.Id).OrderBy(s => s).ToList();
            bool amounts = CareerTest.DuelTable.All(t => data.Find(t.id) is { } d && string.Join(" ", d.Pays[0].Select(r => r.ToString())) == t.first)
                           && CareerTest.CareerTable.All(t => data.Find(t.id) is { } d && d.Tiers.SequenceEqual(t.tiers)
                               && d.Pays.Take(4).Select(g => g.Where(r => r.Kind == "dp").Sum(r => r.Amount)).SequenceEqual(new[] { 100, 400, 0, 1500 }));
            var r = data.Rules;
            bool repeats = CareerTest.DuelTable.All(t => data.Find(t.id) is { } d && string.Join(" ", d.Repeat.Select(x => x.ToString())) == t.repeat);
            Verdict($"K8 static data: no stat key from the spending set ({keys.Count} keys read{(spendKeys.Count > 0 ? "; spending: " + string.Join(", ", spendKeys) : "")}); no dp: on a hidden entry ({!hiddenDp}); "
                    + $"repeat: none on the nine ({noRepeat.Count}); amounts equal 3.5-3.6 ({amounts}); repeat amounts rated as JAK-154 ({repeats}); rules unit 25, slots 4, share 1 "
                    + $"({r.Unit}/{r.Slots}/{r.Share}/{r.RepeatRematches})",
                spendKeys.Count == 0 && !hiddenDp && noRepeat.SequenceEqual(CareerTest.NoRepeat.OrderBy(s => s)) && amounts && repeats && r.Unit == 25 && r.Slots == 4 && r.Share == 1 && r.RepeatRematches);
        }

        // ---- K9: Many Hands ----
        {
            var p = Fresh(Top);
            var deck = Enumerable.Range(1000, 40).Select(i => (uint)i).ToList();
            var variants = new[] { deck, deck, deck.Take(31).Concat(Enumerable.Range(5000, 9).Select(i => (uint)i)).ToList(), deck.Take(30).Concat(Enumerable.Range(6000, 10).Select(i => (uint)i)).ToList() };
            var names = new[] { "Warriors", "Warriors renamed", "Warriors 9", "Warriors 10" };
            var counts = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                data.AfterDuel(p, CareerTest.Blank(cards), new CareerContext { Mode = CareerMode.Circuit, Winner = 0, DeckName = names[i], MainDeck = variants[i] });
                counts.Add(p.Career.Total("owndeckswon"));
            }
            Verdict($"K9 Many Hands: a deck, its rename, a 9-card and a 10-card variant count {string.Join(", ", counts)} (want 1, 1, 1, 2)", counts.SequenceEqual(new[] { 1, 1, 1, 2 }));
        }

        // ---- K10: the streak ----
        {
            var p = Fresh(Top);
            for (int m = 0; m < 3; m++) Count(data, p, circuits.Record(p, 0, m, 0));
            for (int i = 0; i < 50; i++) Count(data, p, circuits.Record(p, 0, 0, 0));
            p.NewGamePlus(circuits);
            for (int i = 0; i < 50; i++) Count(data, p, new DuelReward { WinDp = circuits.ChampionWinDp(0), FirstWin = true, Champion = true });
            int best = p.Career.Bests.TryGetValue("streak", out var b) ? b.Value : 0, now = p.Career.Total("streak");
            Count(data, p, circuits.Record(p, 0, 0, 1), winner: 1);
            Verdict($"K10 a 3-win streak, then 50 rematch and 50 champion-rate wins: best {best}, current {now} (want 3, 3); a loss sets it to {p.Career.Total("streak")}",
                best == 3 && now == 3 && p.Career.Total("streak") == 0);
        }

        // ---- K11: tier tokens traded and sold ----
        {
            var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
            var p = Fresh(Top);
            p.Collection.CommonestOf = c => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
            p.Collection.Printings = printings;
            p.Career.Totals["traps"] = 999;
            p.Career.Totals["spells"] = 1999;
            var s = CareerTest.Blank(cards);
            s.Traps = 1;
            s.Spells = 1;
            int tokens0 = p.Tokens;
            data.AfterDuel(p, s, new CareerContext { Mode = CareerMode.Circuit, Winner = 1 });
            int granted = p.Tokens - tokens0;
            var cheap = cards.All.Where(c => c.Alias == 0 && (c.Type & CardType.Monster) != 0).Select(c => c.Code)
                .FirstOrDefault(c => CardTrader.Cost(c, printings, cards) == 1);
            int before = p.Dp, copies0 = p.Collection.All.Count();
            int traded = 0;
            while (cheap != 0 && p.Tokens >= 1 && CardTrader.Trade(cheap, p, 2026, printings, cards)) traded++;
            int sold = 0;
            foreach (var copy in p.Collection.All.Skip(copies0).ToList()) sold += SellDesk.Sell(p, copy, _ => 0);
            Verdict($"K11 {granted} tokens from Trapsmith III and Spellwright III, traded for {traded} card(s), both sold: DP back {p.Dp - before} (sale {sold})",
                granted == 2 && traded == 2 && p.Dp - before == 0);
        }

        // ---- K13: the New Game+ early farm, 30 laps at levels 20, 40, 60 and 99 ----
        foreach (int level in new[] { 20, 40, 60, 99 })
        {
            var with = Fresh(ExpFor(level));
            var twin = Fresh(ExpFor(level));
            int n = circuits.All[0].Matches.Count;
            for (int m = 0; m < n; m++) { Count(data, with, circuits.Record(with, 0, m, 0)); circuits.Record(twin, 0, m, 0); }
            formulaMisses = 0;
            formulaWant = 0;
            int b0 = Base(with), t0 = Base(twin), rep0 = Kind(with, Ledger.AccomplishRepeat), pool0 = Pool(with), duel0 = Kind(with, Ledger.AccomplishDuel);
            const int Laps = 30;
            for (int lap = 0; lap < Laps; lap++)
            {
                with.NewGamePlus(circuits);
                twin.NewGamePlus(circuits);
                for (int m = 0; m < n; m++) { Count(data, with, circuits.Record(with, 0, m, 0)); circuits.Record(twin, 0, m, 0); }
            }
            int duels = Laps * n, repeat = Kind(with, Ledger.AccomplishRepeat) - rep0;
            double per = (Base(with) - b0 + repeat) / (double)duels, twinPer = (Base(twin) - t0) / (double)duels;
            Verdict($"K13 early farm at level {level} (from level {level}, {Laps} laps x {n} first wins at the champion rate): {per:0.#} a duel with the Career, {twinPer:0.#} without "
                    + $"(+{per - twinPer:0.#}); accomplish.repeat {repeat / (double)duels:0.#} a win (the rule: {formulaWant / (double)duels:0.#}); first-times after the first lap "
                    + $"{Kind(with, Ledger.AccomplishDuel) - duel0}; tiers meanwhile {Pool(with) - pool0:N0}; repeat formula missed {formulaMisses}",
                Base(with) - b0 == Base(twin) - t0 && repeat == formulaWant && repeat > 0 && Kind(with, Ledger.AccomplishDuel) == duel0 && per <= 2 * twinPer && formulaMisses == 0);
        }

        // ---- K14: three champion laps at levels 40 and 99 ----
        foreach (int level in new[] { 40, 99 })
        {
            var with = Fresh(ExpFor(level));
            var twin = Fresh(ExpFor(level));
            string[] paidKinds = { Ledger.Circuit, Ledger.Tag, Ledger.Prize(Ledger.Circuit), Ledger.Prize(Ledger.Tag) };
            int Paid(Profile p) => paidKinds.Sum(k => Kind(p, k));
            int soloWins = 0, tagWins = 0;
            int Lap(Profile p, bool career)
            {
                int firstWins = 0;
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    {
                        var r = circuits.Record(p, c, m, 0);
                        if (r.FirstWin) firstWins++;
                        if (career) { Count(data, p, r); soloWins++; }
                    }
                for (int t = 0; t < circuits.TagCups.Count; t++)
                    for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                    {
                        var r = circuits.RecordTag(p, t, m, 0);
                        if (r.FirstWin) firstWins++;
                        if (career) { Count(data, p, r, CareerMode.Tag, tag: true); tagWins++; }
                    }
                return firstWins;
            }
            Lap(with, true);
            Lap(twin, false);
            formulaMisses = 0;
            var laps = new List<string>();
            bool ok = true;
            for (int lap = 1; lap <= 3; lap++)
            {
                with.NewGamePlus(circuits);
                twin.NewGamePlus(circuits);
                int pw = Paid(with), pt = Paid(twin), rep0 = Kind(with, Ledger.AccomplishRepeat), duel0 = Kind(with, Ledger.AccomplishDuel), pool0 = Pool(with);
                soloWins = tagWins = 0;
                formulaWant = 0;
                int wins = Lap(with, true);
                Lap(twin, false);
                int paid = Paid(with) - pw, twinPaid = Paid(twin) - pt, repeat = Kind(with, Ledger.AccomplishRepeat) - rep0;
                // Every win's repeat by the rule (summed by Count): a one-on-one win meets 16 repeatable accomplishments (the four
                // highest amounts, capped at the win), a Tag Cup win only Closing Act. The Career never adds more than the wins paid.
                laps.Add($"lap {lap}: circuit + tag + prizes {paid:N0} (twin {twinPaid:N0}), {wins} first wins ({soloWins} one-on-one, {tagWins} tag), repeat {repeat:N0} "
                         + $"(formula {formulaWant:N0}), first-times {Kind(with, Ledger.AccomplishDuel) - duel0}, tiers {Pool(with) - pool0:N0}");
                ok &= paid == twinPaid && paid <= ChampionLapCeiling && Kind(with, Ledger.AccomplishDuel) == duel0 && repeat == formulaWant && repeat > 0 && repeat <= paid
                      && soloWins + tagWins == wins;
            }
            Verdict($"K14 three champion laps from level {level}: {string.Join("; ", laps)}; repeat formula missed {formulaMisses}", ok && formulaMisses == 0);
        }

        // ---- K15: the sweep ----
        {
            var kinds = new List<(string name, Func<Profile, bool, DuelReward?> record, CareerMode mode)>
            {
                ("circuit first win", (p, l) => circuits.Record(p, 1, 0, 0, loaner: l), CareerMode.Circuit),
                ("circuit rematch", (p, l) => { circuits.Record(p, 1, 0, 0, loaner: l); return circuits.Record(p, 1, 0, 0, loaner: l); }, CareerMode.Circuit),
                ("champion-rate win", (p, l) => { for (int m = 0; m < circuits.All[0].Matches.Count; m++) circuits.Record(p, 0, m, 0); p.NewGamePlus(circuits); return circuits.Record(p, 0, 0, 0, loaner: l); }, CareerMode.Circuit),
                ("Tag Cup first win", (p, l) => circuits.RecordTag(p, 0, 0, 0, loaner: l), CareerMode.Tag),
                ("guest first win", (p, l) => GuestList.Record(p, circuits, guests.All[0], false, 0, loaner: l), CareerMode.Guest),
                ("guest rematch", (p, l) => { GuestList.Record(p, circuits, guests.All[0], false, 0, loaner: l); return GuestList.Record(p, circuits, guests.All[0], false, 0, loaner: l); }, CareerMode.Guest),
                ("Library first win", (p, l) => { p.LibraryOpen = true; return library.Record(p, 0, 0, 0, loaner: l, built: !l); }, CareerMode.Cup),
                ("Library rematch", (p, l) => { p.LibraryOpen = true; library.Record(p, 0, 0, 0, loaner: l, built: !l); return library.Record(p, 0, 0, 0, loaner: l, built: !l); }, CareerMode.Cup),
                ("final first win", (p, l) => library.RecordFinal(p, 0, 0, "classic"), CareerMode.Final),
                ("final repeat", (p, l) => { library.RecordFinal(p, 0, 0, "classic"); return library.RecordFinal(p, 0, 0, "classic"); }, CareerMode.Final),
            };
            int cases = 0, wrong = 0, over = 0;
            var byLevel = new Dictionary<(string, bool, int), HashSet<int>>();
            var examples = new List<string>();
            foreach (var (name, record, mode) in kinds)
                foreach (bool loaner in new[] { false, true })
                    foreach (int level in new[] { 20, 40, 60, 99 })
                        for (int e = 0; e <= 5; e++)
                        {
                            var p = Fresh(ExpFor(level));
                            var r = record(p, loaner);
                            if (r == null) { wrong++; continue; }
                            foreach (var id in CareerTest.FullRepeats.Take(e)) p.Career.Earned[id] = new AccRecord { Id = id, Times = 1, First = "2026-12-01" };
                            var res = data.AfterDuel(p, CareerTest.Full(cards), new CareerContext { Mode = mode, Winner = 0, Reward = r, Loaner = loaner, DeckName = "sweep" });
                            int want = CareerTest.RepeatFormula(r.WinDp, fullAmounts.Take(e));
                            cases++;
                            if (res.RepeatDp != want) { wrong++; if (examples.Count < 4) examples.Add($"{name}{(loaner ? " loaner" : "")} L{level} x{e}: {res.RepeatDp} (want {want}, w {r.WinDp})"); }
                            if (res.RepeatDp > data.Rules.Slots * 100 || res.RepeatDp > r.WinDp) over++;
                            var key = (name, loaner, e);
                            if (!byLevel.TryGetValue(key, out var set)) byLevel[key] = set = new HashSet<int>();
                            set.Add(res.RepeatDp);
                        }
            int levelDiffs = byLevel.Count(kv => kv.Value.Count > 1);
            Verdict($"K15 sweep: {kinds.Count} win kinds x own/loaner x levels 20/40/60/99 x eligible 0-5 ({cases} cases): repeat equals the rule ({wrong} off"
                    + $"{(examples.Count > 0 ? ": " + string.Join("; ", examples) : "")}), never above 4 x 100 or the win's DP ({over}), the same at every level ({levelDiffs} differ)",
                cases > 0 && wrong == 0 && over == 0 && levelDiffs == 0);
        }
        return bad;
    }
}
