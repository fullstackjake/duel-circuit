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
/// AfterDuel) and enforces the bound of decision 2: a loop's DP a duel with the Career is at most the twin's + 75, the record
/// methods pay the twin's DP exactly (circuit, tag, prizes, losses, level-ups), and on every win accomplish.repeat equals
/// min(75, floor(w / 50) x 25, 25 x eligible). First-times and career tiers are the once-per-save pool (51,850 DP and 24
/// tokens): each loop prints what of it a loop paid, and K6 proves none of it pays twice. Returns the loops that fail.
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
        Console.WriteLine("\nThe Career (JAK-57, CAREER-SPEC 7.3): with the Career a duel pays at most the same duel without it + 75:");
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
        int Formula(DuelReward r, int eligible, Accomplishments d) =>
            Math.Min(d.Rules.Slots * d.Rules.Unit, Math.Min((!d.Rules.RepeatRematches && !r.FirstWin) ? 0 : r.WinDp / d.Rules.Share / d.Rules.Unit * d.Rules.Unit, d.Rules.Unit * eligible));
        int Eligible(Profile p) => CareerTest.FullRepeats.Count(id => p.Career.Earned.TryGetValue(id, out var r) && r.Times > 0);
        string Mode(CareerMode m) => m.ToString().ToLowerInvariant();

        // One counted duel on the career profile: AfterDuel with full stats after the record; checks the repeat formula on a win.
        int formulaMisses = 0;
        CareerResult Count(Accomplishments d, Profile p, DuelReward? r, CareerMode mode = CareerMode.Circuit, int winner = 0, bool loaner = false, bool tag = false,
            DuelStats? stats = null, DuelEnd end = DuelEnd.Natural)
        {
            int eligible = Eligible(p);
            var s = stats ?? (tag ? null : CareerTest.Full(cards));
            if (tag && stats == null)
            {
                var full = CareerTest.Full(cards);
                s = new DuelStats(full.Tally, cards, () => true) { YouFinished = true, Monsters = full.Monsters, Dealt = full.Dealt };
            }
            var res = d.AfterDuel(p, s, new CareerContext { Mode = mode, Winner = winner, Reward = r, Loaner = loaner, Tag = tag, End = end, DeckName = "farm", Opponent = "vera" });
            if (winner == 0 && end == DuelEnd.Natural && !tag && r != null && res.RepeatDp != Formula(r, eligible, d)) formulaMisses++;
            return res;
        }

        // ---- K1 / K1b: the rematch farm, levels 40 and 99 ----
        foreach (var (label, d, wantDuel) in new[]
        {
            ("K1", data, 225),
            ("K1b repeat-rematches no", Accomplishments.Parse(File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName)).Replace("rule: repeat-rematches yes", "rule: repeat-rematches no"), SceneExists), 150),
            ("K1b repeat-share 6", Accomplishments.Parse(File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName)).Replace("rule: repeat-share 2", "rule: repeat-share 6"), SceneExists), 175),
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
                    && perDuel <= twinDuel + 75);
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
                int want = Math.Min(75, r.WinDp / 50 * 25);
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
            Verdict($"K2 first wins, every accomplishment met before: repeat = min(75, half) each ({string.Join("; ", rows)}); a fresh save's first-times pay once in full ({firstPaid:N0}, then {firstAgain})",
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
            Verdict($"K3 {FarmDuels} loaner rematches: repeat {repeat / FarmDuels} each (want 25); {per:0.#} a duel (want 100), {twinPer:0.#} without",
                repeat == 25 * FarmDuels && per == 100 && twinPer == 75);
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

        // ---- K5: the modes that pay no win DP (w = 0), a draw and a loss, each twice ----
        {
            var rows = new List<string>();
            bool ok = true;
            foreach (var (name, mode, winner) in new[]
            {
                ("a Locals title run's win", CareerMode.Locals, 0), ("an alley stake win", CareerMode.Alley, 0), ("an Alley Brawl win", CareerMode.Bracket, 0),
                ("a No Limits win", CareerMode.Alley, 0), ("a Road win", CareerMode.Road, 0), ("a draw", CareerMode.Circuit, 2), ("a loss", CareerMode.Circuit, 1),
            })
            {
                var p = Fresh(Top);
                // The record methods set WinDp only for the six win kinds: these rewards carry 0 (the Road and settled stakes pass none).
                DuelReward? reward = mode == CareerMode.Road ? null : new DuelReward();
                var r1 = Count(data, p, reward, mode, winner);
                var r2 = Count(data, p, reward, mode, winner);
                rows.Add($"{name}: first {r1.FirstDp}/{r2.FirstDp}, repeat {r1.RepeatDp + r2.RepeatDp}");
                ok &= r1.RepeatDp == 0 && r2.RepeatDp == 0 && r2.FirstDp == 0 && (winner == 0 ? r1.FirstDp > 0 : r1.FirstDp == 0);
            }
            // A Locals entry stays DP-negative: its title run pays nothing the Career adds to after its first-times.
            Verdict($"K5 w = 0 everywhere: {string.Join("; ", rows)}; a Locals entry's DP is unchanged by the Career after the first-times (repeat 0)", ok);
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
            var noRepeat = data.All.Where(d => d.Scope == AccScope.Duel && !d.Repeats).Select(d => d.Id).OrderBy(s => s).ToList();
            bool amounts = CareerTest.DuelTable.All(t => data.Find(t.id) is { } d && string.Join(" ", d.Pays[0].Select(r => r.ToString())) == t.first)
                           && CareerTest.CareerTable.All(t => data.Find(t.id) is { } d && d.Tiers.SequenceEqual(t.tiers)
                               && d.Pays.Take(4).Select(g => g.Where(r => r.Kind == "dp").Sum(r => r.Amount)).SequenceEqual(new[] { 100, 400, 0, 1500 }));
            var r = data.Rules;
            Verdict($"K8 static data: no stat key from the spending set ({keys.Count} keys read{(spendKeys.Count > 0 ? "; spending: " + string.Join(", ", spendKeys) : "")}); no dp: on a hidden entry ({!hiddenDp}); "
                    + $"repeat: none on the nine ({noRepeat.Count}); amounts equal 3.5-3.6 ({amounts}); rules at their defaults ({r.Unit}/{r.Slots}/{r.Share}/{r.RepeatRematches})",
                spendKeys.Count == 0 && !hiddenDp && noRepeat.SequenceEqual(CareerTest.NoRepeat.OrderBy(s => s)) && amounts && r.Unit == 25 && r.Slots == 3 && r.Share == 2 && r.RepeatRematches);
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
                    + $"(+{per - twinPer:0.#}); accomplish.repeat {repeat / duels} a win; first-times after the first lap {Kind(with, Ledger.AccomplishDuel) - duel0}; "
                    + $"tiers meanwhile {Pool(with) - pool0:N0}; repeat formula missed {formulaMisses}",
                Base(with) - b0 == Base(twin) - t0 && repeat == 75 * duels && Kind(with, Ledger.AccomplishDuel) == duel0 && per == twinPer + 75 && formulaMisses == 0);
        }

        // ---- K14: three champion laps at levels 40 and 99 ----
        foreach (int level in new[] { 40, 99 })
        {
            var with = Fresh(ExpFor(level));
            var twin = Fresh(ExpFor(level));
            string[] paidKinds = { Ledger.Circuit, Ledger.Tag, Ledger.Prize(Ledger.Circuit), Ledger.Prize(Ledger.Tag) };
            int Paid(Profile p) => paidKinds.Sum(k => Kind(p, k));
            int Lap(Profile p, bool career)
            {
                int firstWins = 0;
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    {
                        var r = circuits.Record(p, c, m, 0);
                        if (r.FirstWin) firstWins++;
                        if (career) Count(data, p, r);
                    }
                for (int t = 0; t < circuits.TagCups.Count; t++)
                    for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                    {
                        var r = circuits.RecordTag(p, t, m, 0);
                        if (r.FirstWin) firstWins++;
                        if (career) Count(data, p, r, CareerMode.Tag, tag: true);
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
                int wins = Lap(with, true);
                Lap(twin, false);
                int paid = Paid(with) - pw, twinPaid = Paid(twin) - pt, repeat = Kind(with, Ledger.AccomplishRepeat) - rep0;
                // Tag Cup wins count only Closing Act (the tag-closer, repeatable): 25 each; one-on-one first wins 75.
                laps.Add($"lap {lap}: circuit + tag + prizes {paid:N0} (twin {twinPaid:N0}), {wins} first wins, repeat {repeat:N0}, first-times {Kind(with, Ledger.AccomplishDuel) - duel0}, tiers {Pool(with) - pool0:N0}");
                ok &= paid == twinPaid && paid <= ChampionLapCeiling && Kind(with, Ledger.AccomplishDuel) == duel0 && repeat <= 75 * wins && repeat > 0;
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
                            int want = Math.Min(75, Math.Min(r.WinDp / 50 * 25, 25 * e));
                            cases++;
                            if (res.RepeatDp != want) { wrong++; if (examples.Count < 4) examples.Add($"{name}{(loaner ? " loaner" : "")} L{level} x{e}: {res.RepeatDp} (want {want}, w {r.WinDp})"); }
                            if (res.RepeatDp > 75 || res.RepeatDp > r.WinDp / 2) over++;
                            var key = (name, loaner, e);
                            if (!byLevel.TryGetValue(key, out var set)) byLevel[key] = set = new HashSet<int>();
                            set.Add(res.RepeatDp);
                        }
            int levelDiffs = byLevel.Count(kv => kv.Value.Count > 1);
            Verdict($"K15 sweep: {kinds.Count} win kinds x own/loaner x levels 20/40/60/99 x eligible 0-5 ({cases} cases): repeat equals the 4.1 formula ({wrong} off"
                    + $"{(examples.Count > 0 ? ": " + string.Join("; ", examples) : "")}), never above 75 or half of w ({over}), the same at every level ({levelDiffs} differ)",
                cases > 0 && wrong == 0 && over == 0 && levelDiffs == 0);
        }
        return bad;
    }
}
