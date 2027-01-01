using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// The secrets' loops (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.4: X1, X2/X3, X6; SECRETS-R2-SPEC-2026-12-30.md 3.4: X7, X8; SECRETS-R3-SPEC-2026-12-30.md 3.4: X9; SECRETS-R4-SPEC-2026-12-30.md 3.4: X5, X5c, X5d; X5b is the Champion's Circuit's C2): finding or repeating a secret never pays DP.
/// Returns the loops that fail.
/// </summary>
public static partial class Arbitrage
{
    public static int SecretsLoops(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        List<Personality> roster, Circuits circuits, Library library)
    {
        Console.WriteLine("\nThe secrets (JAK-60; SECRETS-R1-SPEC to SECRETS-R4-SPEC 3.4): found, repeated, and the keepsake, Kit's recipe and the token cards on every path to DP:");
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-arb-secrets-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        try
        {
            var env = new SecretsTest.Env(root, cards, scratch);
            var hidden = Secrets.All(env.Data);

            // ---- X1. The data: what a secret can pay ----
            {
                var kinds = new HashSet<string> { "tokens", "title", "poster", "scene", "keepsake", "back", "tint", "recipe" };
                var pays = hidden.SelectMany(d => d.Pays.SelectMany(g => g).Select(r => (d.Id, r))).ToList();
                var wrong = pays.Where(x => !kinds.Contains(x.r.Kind)).Select(x => $"{x.Id} pays {x.r}")
                    .Concat(hidden.Where(d => d.Repeat.Count > 0).Select(d => $"{d.Id} repeats {string.Join(" ", d.Repeat)}")).ToList();
                var tokens = pays.Where(x => x.r.Kind == "tokens").ToList();
                Verdict($"X1 {hidden.Count} secrets (want 40): no DP, no repeat; tokens: {string.Join(", ", tokens.Select(x => $"{x.Id} {x.r}"))} (want two tokens:1)"
                        + (wrong.Count > 0 ? "; " + string.Join("; ", wrong) : ""), hidden.Count == 40 && wrong.Count == 0 && tokens.Count == 2 && tokens.All(x => x.r.Amount == 1));
            }

            // ---- X2, X3. All found, each met 100 times more, then New Game+ and again, against a twin with no secrets in its data ----
            {
                CalendarTest.Challenges Start(Accomplishments data) => env.Camp.Drive(env.Camp.Save(0), data: data);
                var with = Start(env.Data);
                var twin = Start(env.Listed);
                int leaks = 0, duels = 0, raises = 0, most = 0;
                string firstLeak = "";
                bool same = true;
                // Each week: the twin's most in the week's set, and the secrets met one-on-one. Variety Show pays at 5: a week with fewer
                // listed ones and 5 secrets or more is one where a secret in the set would pay.
                var weeks = new Dictionary<int, (int listed, HashSet<string> secrets)>();
                // A duel or an event, on its day of the week. The twin raises the event too: its data has no entry for it.
                void Meet(SecretsTest.Meeting how, bool morning = true)
                {
                    string id = how.Id;
                    int week = twin.C.Week;
                    bool tag = how.Make == null || how.Make(with.P).context.Tag;
                    env.Drive(with, how, morning);
                    env.Drive(twin, how, morning);
                    if (how.Make == null) raises++; else duels++;
                    if (!weeks.TryGetValue(week, out var w)) weeks[week] = w = (0, new HashSet<string>());
                    if (!tag) w.secrets.Add(id);
                    if (twin.C.Week == week) weeks[week] = (Math.Max(w.listed, twin.P.Career.WeekSetSize(CareerStats.Accs)), w.secrets);
                    most = Math.Max(most, with.P.Career.WeekSetSize(CareerStats.Accs));
                    if (!same || (with.P.Dp == twin.P.Dp && Totals(with.P) == Totals(twin.P))) return;
                    same = false;
                    leaks++;
                    firstLeak = $"; first apart at duel {duels} ({id}, week {with.C.Week}): {with.P.Dp:N0} DP to the twin's {twin.P.Dp:N0}";
                }
                string Totals(Profile p) => string.Join(" ", p.DpEarned.Where(x => x.Value != 0).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"+{x.Key} {x.Value}")
                    .Concat(p.DpSpent.Where(x => x.Value != 0).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"-{x.Key} {x.Value}")));
                // One duel each first, then 100 rounds of the secrets that meet hardly any listed accomplishment (so a week holds many
                // secrets and few listed ones), then 100 rounds of the three that can't avoid them.
                var loud = new[] { "one-to-spare", "four-hours", "overkill" };
                void Lap()
                {
                    foreach (var how in env.Meetings) Meet(how);
                    foreach (bool noisy in new[] { false, true })
                        for (int i = 0; i < 100; i++) foreach (var how in env.Meetings.Where(d => loud.Contains(d.Id) == noisy)) Meet(how, morning: false);
                }
                var rows = new List<string>();
                bool ok = true;
                foreach (var lap in new[] { "found and met 100 times more", "New Game+, 101 times again" })
                {
                    if (rows.Count > 0) { with.P.NewGamePlus(circuits); twin.P.NewGamePlus(circuits); }
                    Lap();
                    int tokens = with.P.Tokens - twin.P.Tokens;
                    var extra = with.P.Collection.All.ToList();
                    int copies = extra.Count - twin.P.Collection.All.Count();
                    int paid = extra.Where(c => c.IsKeepsake).Sum(c => c.Paid);
                    ok &= tokens == 2 && copies == 2 && paid == 0 && extra.Count(Keepsakes.IsSecret) == 2 && Secrets.FoundCount(with.P, env.Data) == hidden.Count;
                    rows.Add($"{lap}: tokens +{tokens}, copies +{copies} (paid {paid})");
                }
                int telling = weeks.Values.Count(w => w.listed < 5 && w.secrets.Count >= 5);
                int variety = with.P.DpEarned.GetValueOrDefault(Ledger.AccomplishWeek);
                Verdict($"X2/X3 {duels:N0} duels and {raises:N0} raised events with the calendar on ({with.C.Week + 1} weeks), {string.Join("; ", rows)} (want +2, +2, 0 both times); every ledger total equal: {(same ? "yes" : "no")} "
                        + $"({with.P.Dp:N0} DP, {variety:N0} of it weekly; at most {most} accomplishments in a week's set; {telling} weeks where a secret counted for Variety Show would pay){firstLeak}", ok && telling >= 20 && leaks == 0 && same && twin.CalendarDp > 0);
            }

            // ---- X6. The keepsake on every path to DP ----
            KeepsakeLoop(cards, root, printings, catalog, roster, library, env, Verdict);
            // ---- X7, X8. Kit's recipe, and the cards the two tokens buy ----
            GiftLoop(cards, printings, circuits, env, Verdict);
            TokenLoop(cards, printings, circuits, env, Verdict);
            // ---- X9. Bryony's Mondays, and the screen events ----
            BryonyLoop(circuits, env, Verdict);
            // ---- X5. The hidden Tag Cup: what it pays, what it leaves alone, and the three finds ----
            HiddenCupLoop(root, roster, circuits, env, Verdict);
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        return bad;
    }

    /// <summary>X9: two hundred Mondays of Bryony, with your own deck and a loaner, beside as many circuit rematches; and the four screen events a thousand times each.</summary>
    private static void BryonyLoop(Circuits circuits, SecretsTest.Env env, Action<string, bool> Verdict)
    {
        const int Mondays = 200;
        var bryony = env.Camp.Guests.All.First(g => g.Character.Id == "bryony");
        // The control: the same guest at a guest's ordinary rate, her first win of each cycle at the circuit's.
        var ordinary = new Guest { Character = bryony.Character, Decks = bryony.Decks, Unlock = bryony.Unlock, Hidden = true };
        int won = circuits.All.Count / 2;   // the circuit you are on, where a first win pays well over a rematch
        // The DP of 200 wins, one a Monday (six more days pass between them), the duel's own and what the Scorebook adds.
        (int duel, int career, int levels) Play(bool loaner, Func<Profile, DuelReward> record, CareerMode mode, string opponent)
        {
            var p = env.Camp.Save(0);
            for (int c = 0; c < won; c++) for (int m = 0; m < circuits.All[c].Matches.Count; m++) p.MatchWins[Profile.MatchKey(c, m)] = 1;
            env.Meet(p, "early-delivery");
            int duel = 0, career = 0, levels = 0;
            for (int i = 0; i < Mondays; i++)
            {
                p.Calendar.Day = 7 * i;
                p.Calendar.Spent = p.Calendar.DuelsToday = p.Calendar.DuelsWeek = 0;
                var calendar = env.Camp.Cal(p);
                if (calendar.Weekday != 0) throw new InvalidOperationException("not a Monday");
                int dp = p.Dp;
                var reward = record(p);
                levels += reward.LevelUps.Sum(u => u.Dp);
                duel += p.Dp - dp;
                dp = p.Dp;
                calendar.Count(DuelEnd.Natural, null);
                env.Data.AfterDuel(p, SecretsTest.Plain(env.Cards), CareerTest.Ctx(mode: mode, opponent: opponent, reward: reward, loaner: loaner), calendar);
                career += p.Dp - dp;
            }
            return (duel, career, levels);
        }
        var rows = new List<string>();
        bool ok = true, caught = true;
        var controls = new List<string>();
        foreach (bool loaner in new[] { false, true })
        {
            var hers = Play(loaner, p => GuestList.Record(p, circuits, bryony, false, 0, loaner), CareerMode.Guest, "bryony");
            var theirs = Play(loaner, p => circuits.Record(p, 0, 0, 0, loaner), CareerMode.Circuit, "bryony");
            var plain = Play(loaner, p => GuestList.Record(p, circuits, ordinary, false, 0, loaner), CareerMode.Guest, "bryony");
            int Sum((int duel, int career, int levels) x) => x.duel + x.career;
            string deck = loaner ? "a loaner" : "your own deck";
            ok &= Sum(hers) <= Sum(theirs) && hers.duel > 0 && hers.levels == 0;
            caught &= Sum(plain) > Sum(theirs);
            rows.Add($"{deck} {hers.duel:N0} + {hers.career:N0} from the Scorebook, a circuit's rematches {theirs.duel:N0} + {theirs.career:N0}");
            controls.Add($"{deck} {plain.duel:N0} + {plain.career:N0}");
        }
        Verdict($"X9 {Mondays} Mondays of Bryony beaten, DP: {string.Join("; ", rows)} (never more)", ok);
        Verdict($"X9 control: her first win at the circuit's rate pays more, and is caught: {string.Join("; ", controls)}", caught);

        var save = env.Camp.Save(0);
        int dp0 = save.Dp, tokens = save.Tokens, finds = 0;
        for (int i = 0; i < 1000; i++)
            foreach (var how in env.Meetings.Where(m => m.Make == null))
            {
                how.Ready(save);
                finds += env.Data.Raise(save, how.Raise, env.Day(save, how.Id)).Finds.Count;
            }
        Verdict($"X9 the four events raised 1,000 times each: {finds} finds (want 4), {save.Dp - dp0} DP, {save.Tokens - tokens} tokens, {save.DpEarned.Values.Sum()} DP in the ledger",
            finds == 4 && save.Dp == dp0 && save.Tokens == tokens && save.DpEarned.Values.Sum() == 0 && save.DpSpent.Values.Sum() == 0);
    }

    /// <summary>
    /// X5: Old Timers' Night cleared once, again, rematched and cleared in three later laps, past the top level (no level-up DP);
    /// X5c: every deck's recipe pack and house pack price with the cup in the data and without it; X5d: R4's three finds pay nothing.
    /// </summary>
    private static void HiddenCupLoop(string root, List<Personality> roster, Circuits circuits, SecretsTest.Env env, Action<string, bool> Verdict)
    {
        int cup = circuits.TagCups.ToList().FindIndex(t => t.Name == SecretsTest.OldTimersCup);
        if (cup < 0) { Verdict($"X5 no {SecretsTest.OldTimersCup} in circuits.txt", false); return; }
        int golden = circuits.All.ToList().FindIndex(c => c.Name == "Golden Age Championship");
        int prizeSet = circuits.TagCups[cup].Prize;
        Profile Ready(bool found)
        {
            var p = new Profile { Exp = 50_000_000 };
            if (found) SecretsTest.MarkFound(p, "old-timers");
            SecretsTest.Clear(p, circuits, golden);
            return p;
        }
        int Prizes(Profile p) => p.DpEarned.GetValueOrDefault(Ledger.Prize(Ledger.Tag));
        // The DP and tokens of one clear, three wins; with paidAgain, the broken rule: the save forgets that the prize was paid.
        (int dp, int tokens, int prize) Clear(Profile p, bool paidAgain = false)
        {
            if (paidAgain) p.Unlocks.Remove(Circuits.TagPrizeKey(circuits.TagCups[cup]));
            int dp = p.Dp, tokens = p.Tokens, prize = Prizes(p), earned = p.DpEarned.Values.Sum();
            for (int m = 0; m < circuits.TagCups[cup].Matches.Count; m++) circuits.RecordTag(p, cup, m, 0);
            if (p.Dp - dp != p.DpEarned.Values.Sum() - earned) throw new InvalidOperationException("the ledger doesn't balance");
            return (p.Dp - dp, p.Tokens - tokens, Prizes(p) - prize);
        }
        // The first clear, 200 rematches, New Game+ and three laps more.
        (string says, bool ok) Run(bool paidAgain)
        {
            var p = Ready(true);
            var first = Clear(p);
            bool ok = circuits.IsTagCupCleared(cup, p) && first == (7_100, 1, 3_800);
            var again = Clear(p);
            ok &= again == (450, 0, 0);
            int low = int.MaxValue, high = 0, tokens = p.Tokens;
            for (int i = 0; i < 200; i++)
            {
                int dp = p.Dp;
                circuits.RecordTag(p, cup, i % 3, 0);
                low = Math.Min(low, p.Dp - dp);
                high = Math.Max(high, p.Dp - dp);
            }
            ok &= low == 150 && high == 150 && p.Tokens == tokens;
            var laps = new List<string>();
            for (int lap = 0; lap < 3; lap++)
            {
                p.NewGamePlus(circuits);
                ok &= !circuits.IsTagCupOpen(cup, p);
                SecretsTest.Clear(p, circuits, golden);
                ok &= circuits.IsTagCupOpen(cup, p);
                var paid = Clear(p, paidAgain);
                ok &= paid == (1_125, 1, 0);
                laps.Add($"{paid.dp:N0} + {paid.tokens} token");
            }
            return ($"first clear {first.dp:N0} DP ({first.prize:N0} prize) + {first.tokens} token, cleared again {again.dp:N0} ({again.prize:N0} prize) + {again.tokens}, 200 rematches {low:N0}-{high:N0} each, three later laps {string.Join(", ", laps)}", ok);
        }
        Verdict($"X5 {SecretsTest.OldTimersCup}: open with Golden Age cleared and the secret unfound {circuits.IsTagCupOpen(cup, Ready(false))} (want False), found {circuits.IsTagCupOpen(cup, Ready(true))} (want True)",
            !circuits.IsTagCupOpen(cup, Ready(false)) && circuits.IsTagCupOpen(cup, Ready(true)));
        var real = Run(false);
        Verdict($"X5 {real.says} (want 7,100 with {prizeSet:N0} prize + 1; 450 + 0; 150; 1,125 + 1 each)", real.ok);
        {
            var lost = Ready(true);
            int dp = lost.Dp;
            circuits.RecordTag(lost, cup, 0, 1);
            int loss = lost.Dp - dp;
            dp = lost.Dp;
            circuits.RecordTag(lost, cup, 0, 1, false, true);
            int conceded = lost.Dp - dp;
            var loaned = Ready(true);
            dp = loaned.Dp;
            for (int m = 0; m < 3; m++) circuits.RecordTag(loaned, cup, m, 0, true);
            Verdict($"X5 a loss there {loss} (want 50), a concession {conceded} (want 0), the first clear with a loaner {loaned.Dp - dp:N0} (want 5,450)", loss == 50 && conceded == 0 && loaned.Dp - dp == 5_450);
        }
        var broken = Run(true);
        Verdict($"X5 control: a prize paid every lap is caught: {broken.says}", !broken.ok);

        // X5c. A cheaper pack would be DP too.
        var decks = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories).Select(f => Path.GetFileNameWithoutExtension(f)!).Distinct().OrderBy(d => d, StringComparer.Ordinal).ToList();
        string text = SecretsTest.CircuitsText(root);
        var without = Circuits.Parse(SecretsTest.WithoutCup(text), roster);
        List<string> Moved(Circuits with) => decks
            .Where(d => RecipeShop.PackPriceFor(d, with) != RecipeShop.PackPriceFor(d, without) || SelectionPacks.PriceFor(d, with) != SelectionPacks.PriceFor(d, without))
            .Select(d => $"{d} {RecipeShop.PackPriceFor(d, without):N0} to {RecipeShop.PackPriceFor(d, with):N0} (house {SelectionPacks.PriceFor(d, without):N0} to {SelectionPacks.PriceFor(d, with):N0})").ToList();
        var moved = Moved(circuits);
        Verdict($"X5c {decks.Count} decks, their recipe pack and house pack prices with the cup and without it: {moved.Count} moved (want 0){(moved.Count > 0 ? ": " + string.Join(", ", moved) : "")}", decks.Count > 100 && moved.Count == 0);
        // Last: it puts the cup's six on the process's list of who has a champion deck (all of them are on it already, from the circuits and the Library).
        var open = Moved(Circuits.Parse(SecretsTest.CupLine(text), roster));
        Verdict($"X5c control: the cup without its hidden: line moves {open.Count} (want 6), and is caught: {string.Join(", ", open)}", open.Count == 6);

        // X5d. The finds themselves, and the duels that make them beside a twin whose data has no secrets.
        var rows = new List<string>();
        bool free = true;
        foreach (var id in new[] { "counter-fresh", "all-week", "old-timers" })
        {
            var p = env.Camp.Save(0);
            int dp = p.Dp, tokens = p.Tokens;
            env.Data.FindNow(p, id);
            bool found = Secrets.Found(p, id);
            Profile a = env.Camp.Save(0), b = env.Camp.Save(0);
            int dpA = a.Dp, tokensA = a.Tokens, dpB = b.Dp, tokensB = b.Tokens;
            bool met = env.Meet(a, id).Finds.Any(e => e.Def.Id == id);
            env.Meet(b, id, env.Listed);
            int moreDp = a.Dp - dpA - (b.Dp - dpB), moreTokens = a.Tokens - tokensA - (b.Tokens - tokensB);
            free &= found && met && p.Dp == dp && p.Tokens == tokens && moreDp == 0 && moreTokens == 0 && p.DpEarned.Values.Sum() == 0;
            rows.Add($"{id} {p.Dp - dp} DP {p.Tokens - tokens} tokens, its duel {moreDp} DP {moreTokens} tokens over the twin's{(found && met ? "" : " NOT FOUND")}");
        }
        Verdict($"X5d {string.Join("; ", rows)}", free);
    }

    private static void KeepsakeLoop(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, List<Personality> roster, Library library,
        SecretsTest.Env env, Action<string, bool> Verdict)
    {
        int none(uint _) => 0;
        var s = AlleyTest.Load(cards, root, printings, roster, library);
        int orvel = s.Data.IndexOf("orvels-table");
        var start = AlleyTest.OrvelOpen(env.Camp.Starter, cards, printings, library, 0x5EC65EC6, dp: 200_000);
        start.Career.BackfillDone = true;
        start.Exp = 50_000_000;
        foreach (var o in BackAlley.Lineup(start, s.Data, orvel, s.Ctx)) Ante.Binder(start, o.Binder, s.Ctx);
        AlleyTest.SpareFor(start, s, 0.5);
        string template = AlleyTest.SaveText(start);
        Profile Fresh() => AlleyTest.FromText(template, printings, cards);
        CardCopy Find(Profile p)
        {
            env.Data.FindNow(p, "last-line");
            return p.Collection.All.Single(Keepsakes.IsSecret);
        }
        int Liquidate(Profile p)
        {
            if (p.AnteLive != null) Ante.SettleAbandoned(p, s.Ctx);
            foreach (var c in GradingDesk.AtDesk(p).ToList()) { for (int d = 0; d < GradingDesk.Turnaround; d++) p.NoteResult("arb", 0); GradingDesk.Collect(p, c); }
            int got = 0;
            foreach (var c in p.Collection.All.Where(c => !c.AtDesk).ToList()) got += SellDesk.Sell(p, c, none);
            return got;
        }
        // The finding trader: someone whose cheapest offer costs no more than a Mystical Elf, so only the keepsake flag refuses the trade.
        string Trader(Profile p) => roster.Select(r => r.Id).Where(id => id != "kit").OrderBy(id => id, StringComparer.Ordinal).First(id =>
        {
            p.Unlocks.Add("bondtrade:" + id);
            var plain = p.Collection.NewCopy(SecretsTest.MysticalElf, Rarity.SuperRare, CopySource.Reward);
            p.Collection.Insert(plain);
            var offers = env.Unlocks.TradeOffers(p, id);
            bool can = offers.Count > 0 && env.Unlocks.TradeGives(p, offers.Last(), none).Contains(plain);
            p.Collection.Remove(plain);
            if (!can) p.Unlocks.Remove("bondtrade:" + id);
            return can;
        });
        int baseNet;
        {
            var p = Fresh();
            int n = Ledger.Net(p);
            Liquidate(p);
            baseNet = Ledger.Net(p) - n;
        }
        // A copy Orvel has a match for, with the secret's flag set by hand: he'd take it, were it not a keepsake (an Elf may be too cheap).
        CardCopy Match(Profile p)
        {
            var c = AlleyTest.SpareFor(p, s, 1.0);
            p.Collection.Remove(c);
            c.Keepsake = Keepsakes.SecretPrefix + "last-line";
            p.Collection.Insert(c);
            return c;
        }
        CardCopy Ordinary(Profile p, CardCopy c)
        {
            p.Collection.Remove(c);
            c.Keepsake = "";
            p.Collection.Insert(c);
            return c;
        }
        // Each route, and whether it took the copy: paid for it, had it at the desk, at stake or in trade.
        var tries = new (string what, Func<Profile, CardCopy> copy, Func<Profile, CardCopy, bool> takes)[]
        {
            ("sell", Find, (p, k) => SellDesk.Sell(p, k, none) > 0),
            ("the van", Find, (p, k) => MothsVan.Sell(p, k, none) > 0),
            ("sell spares", Find, (p, k) => SellDesk.SellSpares(p, new List<CardCopy> { k }) > 0),
            ("sell among the spares", Find, (p, k) => { SellDesk.SellSpares(p, p.Collection.Spares(none, new HashSet<int>()).Append(k).ToList()); return !p.Collection.All.Contains(k); }),
            ("grade", Find, (p, k) => { GradingDesk.Submit(p, k, false, none); return k.AtDesk; }),
            ("grade express, sell", Find, (p, k) => { bool took = GradingDesk.Submit(p, k, true, none) > 0 || k.AtDesk || k.IsSlab; SellDesk.Sell(p, k, none); return took; }),
            ("stake the Elf and lose", Find, (p, k) => AlleyTest.OrvelDuel(p, s, k, 1) != null),
            ("stake a match and lose", Match, (p, k) => AlleyTest.OrvelDuel(p, s, k, 1) != null),
            ("stake a match and win", Match, (p, k) => AlleyTest.OrvelDuel(p, s, k, 0) != null),
            ("bond trade, sell what came", Find, (p, k) =>
            {
                var who = Trader(p);
                var g = env.Unlocks.Trade(p, who, env.Unlocks.TradeOffers(p, who).Last(), k, none, out _);
                if (g?.Copy != null) SellDesk.Sell(p, g.Copy, none);
                return g != null;
            }),
        };
        var rows = new List<string>();
        bool ok = true;
        foreach (int paid in new[] { 0, 5000 })   // 5,000: raised by hand, as a fee would
            foreach (var (what, copy, takes) in tries)
            {
                var p = Fresh();
                int n = Ledger.Net(p);
                var k = copy(p);
                k.Paid = paid;
                bool took = takes(p, k);
                bool desk = k.AtDesk;
                Liquidate(p);
                int back = Ledger.Net(p) - n - baseNet;
                bool kept = p.Collection.All.Any(c => c.Id == k.Id && Keepsakes.IsSecret(c));
                if (back != 0 || !kept || desk || took) ok = false;
                rows.Add($"{what}{(paid > 0 ? " (Paid 5,000)" : "")} {back:+#,0;-#,0;0}{(took ? " TAKEN" : "")}{(kept ? "" : " GONE")}{(desk ? " AT THE DESK" : "")}");
            }
        // The control: the same copy without the flag, Paid 5,000 (a copy with nothing paid is a gift, which no one buys), is taken on every
        // route, so the flag alone refuses the keepsake. The Elf is too cheap for Orvel either way: the match is his route's control.
        var taken = new List<string>();
        var refused = new List<string>();
        foreach (var (what, copy, takes) in tries.Where(t => t.what != "stake the Elf and lose"))
        {
            var p = Fresh();
            var k = Ordinary(p, copy(p));
            k.Paid = 5000;
            int dp = p.Dp;
            (takes(p, k) ? taken : refused).Add($"{what} {p.Dp - dp:+#,0;-#,0;0} DP");
        }
        Verdict($"X6 control: the same copy with no keepsake flag is taken on {taken.Count} of {tries.Length - 1} routes ({string.Join(", ", taken)}){(refused.Count > 0 ? "; REFUSED: " + string.Join(", ", refused) : "")}", refused.Count == 0 && taken.Count == tries.Length - 1);
        // The keepsake as a set's last missing card: the set pays its poster and framed card, never DP (against a plain Elf's completion).
        (int dp, bool done, int waste) Complete(bool keepsake)
        {
            var p = Fresh();
            var set = catalog.Sets.First(x => x.Info.Code == "LOB");
            foreach (var code in set.Pool.Values.SelectMany(v => v).Select(c => cards.Get(c)?.Alias is uint a && a != 0 ? a : c).Distinct().Where(c => c != SecretsTest.MysticalElf && !p.Collection.Owns(c)))
                p.Collection.Insert(p.Collection.NewCopy(code, Rarity.Common, CopySource.Reward));
            foreach (var elf in p.Collection.CopiesOf(SecretsTest.MysticalElf).ToList()) p.Collection.Remove(elf);
            env.Unlocks.CheckSets(p);
            bool early = p.SetsDone.ContainsKey("LOB");
            int n = Ledger.Net(p);
            if (keepsake) Find(p); else p.Collection.Insert(p.Collection.NewCopy(SecretsTest.MysticalElf, Rarity.SuperRare, CopySource.Reward));
            env.Unlocks.CheckSets(p);
            int direct = Ledger.Net(p) - n;
            Liquidate(p);
            return (direct, !early && p.SetsDone.ContainsKey("LOB"), Ledger.Net(p) - n - baseNet);
        }
        var by = Complete(true);
        var plainly = Complete(false);
        ok &= by.done && plainly.done && by.dp == 0 && by.waste == 0 && plainly.waste == 0;
        Verdict($"X6 The Last Line's Mystical Elf, {rows.Count} tries, DP back and still owned: {string.Join(", ", rows)}; as LOB's last missing card: set done {by.done}, {by.dp} DP, then all sold {by.waste} "
                + $"(a plain Elf's: {plainly.dp}, {plainly.waste})", ok);
    }

    /// <summary>X7: the recipe Kit gives you, bought every way and sold back, and lent for a win.</summary>
    private static void GiftLoop(ICardDataProvider cards, PrintingIndex printings, Circuits circuits, SecretsTest.Env env, Action<string, bool> Verdict)
    {
        int none(uint _) => 0;
        const int purse = 5_000_000, packs = 300;
        var gift = env.DeckFile("kit-swordsoul");
        int price = RecipeShop.PackPriceFor(gift.Name, circuits);
        Profile Start()
        {
            var p = CareerTest.Fresh();
            p.Dp = purse;
            RecipeBook.GiveGift(p, gift.Name);
            return p;
        }
        (int spent, int back) Measure(Action<Profile> buy)
        {
            var p = Start();
            int spent0 = p.DpSpent.Values.Sum();
            buy(p);
            foreach (var c in p.Collection.All.ToList()) SellDesk.Sell(p, c, none);
            int spent = p.DpSpent.Values.Sum() - spent0;
            return (spent, spent - (purse - p.Dp));
        }
        var rows = new List<string>();
        bool ok = true;
        void Row(string what, (int spent, int back) m)
        {
            ok &= m.spent > 0 && m.back <= m.spent / 2;
            rows.Add($"{what} {m.spent:N0} spent, {m.back:N0} back ({100.0 * m.back / Math.Max(1, m.spent):0.0}%)");
        }
        for (int t = 0; t < 5; t++)
        {
            int seed = 7000 + 1000 * t;
            var m = Measure(p => { for (int i = 0; i < packs; i++) RecipeShop.OpenPack(gift, p, Banlist.None, 2026, printings, cards, new Random(seed + i), price); });
            ok &= m.spent == packs * price;
            Row($"{packs} packs", m);
        }
        Row("outright", Measure(p => RecipeShop.Complete(gift, p, Banlist.None, 2026, printings, cards, price)));
        // The control: the price a deck nobody plays has, which is what the gift would cost if its price weren't looked up.
        int plain = RecipeShop.PackPriceFor("nobody-plays-this", circuits);
        int cheap = Measure(p => { for (int i = 0; i < packs; i++) RecipeShop.OpenPack(gift, p, Banlist.None, 2026, printings, cards, new Random(7000 + i), plain); }).spent;
        Verdict($"X7 Kit's recipe at {price:N0} DP a pack (want 2,500), bought and all sold: {string.Join("; ", rows)} (at most half back); control: at a plain deck's {plain} DP {packs} packs cost {cheap:N0}",
            ok && price == 2500 && plain == 300 && cheap == packs * plain && plain < price);

        // Lent for a win: the same DP as any recipe lent, less than your own deck's.
        int Win(IReadOnlyList<uint> main, bool loaner)
        {
            var p = Start();
            int dp = p.Dp;
            var reward = circuits.Record(p, 0, 0, 0, loaner);
            var stats = CareerTest.Full(cards);
            stats.Tally.Winner = 0;
            env.Data.AfterDuel(p, stats, CareerTest.Ctx(opponent: circuits.All[0].Matches[0].Character.Id, reward: reward, loaner: loaner, deck: "lent", main: main));
            return p.Dp - dp;
        }
        int lent = Win(env.Base(gift.Main), true), other = Win(env.Base(env.DeckFile("goat-control").Main), true), own = Win(env.Base(gift.Main), false);
        Verdict($"X7 a win with Kit's recipe on loan pays {lent:N0} DP, with another recipe on loan {other:N0}, with it as your own deck {own:N0}", lent == other && lent < own && lent > 0);
    }

    /// <summary>X8: what the secrets' two Card Tokens buy at the Trader, and what that sells for. Once a save: no third token.</summary>
    private static void TokenLoop(ICardDataProvider cards, PrintingIndex printings, Circuits circuits, SecretsTest.Env env, Action<string, bool> Verdict)
    {
        int none(uint _) => 0;
        var paying = new[] { "overkill", "whisperer" };
        var p = CareerTest.Fresh();
        foreach (var id in paying) env.Meet(p, id);
        int found = p.Tokens;
        // The dearest cards two tokens buy: two at one token each.
        var trial = CareerTest.Fresh();
        var best = printings.All.Select(x => Banlist.BaseCode(x.Key, cards)).Distinct().Where(c => cards.Get(c) != null && CardTrader.Cost(c, printings, cards) == 1)
            .Select(c => { trial.Tokens = 1; return (code: c, ok: CardTrader.Trade(c, trial, 2026, printings, cards)); }).Where(x => x.ok)
            .Select(x => (x.code, value: trial.Collection.Value(trial.Collection.CopiesOf(x.code).First()))).OrderByDescending(x => x.value).ThenBy(x => x.code).Take(2).ToList();
        int dp = p.Dp, traded = best.Count(b => CardTrader.Trade(b.code, p, 2026, printings, cards));
        var bought = best.SelectMany(b => p.Collection.CopiesOf(b.code)).ToList();
        var why = bought.Select(c => SellDesk.Blocked(p, c, none) ?? "sellable").Distinct().ToList();
        int left = p.Tokens, sold = bought.Sum(c => SellDesk.Sell(p, c, none));
        int van = bought.Where(c => p.Collection.All.Contains(c)).Sum(c => MothsVan.Sell(p, c, none));
        // Graded first, a copy has its fee paid into it: it can be sold then, and still loses.
        p.Dp = 10_000;
        int before = p.Dp;
        foreach (var c in bought.Where(c => p.Collection.All.Contains(c)).ToList()) { GradingDesk.Submit(p, c, express: true, none); SellDesk.Sell(p, c, none); }
        int graded = p.Dp - before;
        Verdict($"X8 the {found} secret tokens (want 2) buy {traded} cards worth {string.Join(" and ", best.Select(b => $"{b.value:N0}"))} DP; the Sell desk pays {sold} DP for them (\"{string.Join("\", \"", why)}\"), Moth's van {van}, graded first {graded:+#,0;-#,0;0}",
            found == 2 && left == 0 && traded == 2 && bought.Count == 2 && sold == 0 && van == 0 && graded < 0);

        // Both met 100 times more, and again in New Game+, beside a save whose data has no secrets: no third token.
        var with = CareerTest.Fresh();
        var twin = CareerTest.Fresh();
        void Meet(int times)
        {
            for (int i = 0; i < times; i++)
                foreach (var id in paying) { env.Meet(with, id); env.Meet(twin, id, env.Listed); }
        }
        var counts = new List<int>();
        Meet(1);
        counts.Add(with.Tokens - twin.Tokens);
        Meet(100);
        counts.Add(with.Tokens - twin.Tokens);
        with.NewGamePlus(circuits);
        twin.NewGamePlus(circuits);
        Meet(100);
        counts.Add(with.Tokens - twin.Tokens);
        Verdict($"X8 tokens from the two secrets: {counts[0]} found, {counts[1]} after 100 more of each, {counts[2]} after New Game+ and 100 more (want 2, 2, 2)", counts.All(n => n == 2));
    }
}
