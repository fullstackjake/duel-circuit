using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// The secrets' loops (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.4: X1, X2/X3, X6): finding or repeating a secret never pays DP.
/// Returns the loops that fail.
/// </summary>
public static partial class Arbitrage
{
    public static int SecretsLoops(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog,
        List<Personality> roster, Circuits circuits, Library library)
    {
        Console.WriteLine("\nThe secrets (JAK-60; SECRETS-R1-SPEC 3.4): found, repeated, and the keepsake on every path to DP:");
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
                var kinds = new HashSet<string> { "tokens", "title", "poster", "scene", "keepsake" };
                var pays = hidden.SelectMany(d => d.Pays.SelectMany(g => g).Select(r => (d.Id, r))).ToList();
                var wrong = pays.Where(x => !kinds.Contains(x.r.Kind)).Select(x => $"{x.Id} pays {x.r}")
                    .Concat(hidden.Where(d => d.Repeat.Count > 0).Select(d => $"{d.Id} repeats {string.Join(" ", d.Repeat)}")).ToList();
                var tokens = pays.Where(x => x.r.Kind == "tokens").ToList();
                Verdict($"X1 {hidden.Count} secrets (want 14): no DP, no repeat; tokens: {string.Join(", ", tokens.Select(x => $"{x.Id} {x.r}"))} (want one tokens:1)"
                        + (wrong.Count > 0 ? "; " + string.Join("; ", wrong) : ""), hidden.Count == 14 && wrong.Count == 0 && tokens.Count == 1 && tokens[0].r.Amount == 1);
            }

            // ---- X2, X3. All found, each met 100 times more, then New Game+ and again, against a twin with no secrets in its data ----
            {
                CalendarTest.Challenges Start(Accomplishments data) => env.Camp.Drive(env.Camp.Save(0), data: data);
                var with = Start(env.Data);
                var twin = Start(env.Listed);
                int leaks = 0, duels = 0, most = 0;
                string firstLeak = "";
                bool same = true;
                // Each week: the twin's most in the week's set, and the secrets met one-on-one. Variety Show pays at 5: a week with fewer
                // listed ones and 5 secrets or more is one where a secret in the set would pay.
                var weeks = new Dictionary<int, (int listed, HashSet<string> secrets)>();
                void Meet(string id, Func<Profile, (DuelStats stats, Ygo.Engine.Campaign.DuelContext context)> make)
                {
                    var (s1, c1) = make(with.P);
                    var (s2, c2) = make(twin.P);
                    int week = twin.C.Week;
                    bool tag = c1.Tag;
                    with.Duel(c1, s1);
                    twin.Duel(c2, s2);
                    duels++;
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
                    foreach (var (id, make) in env.Duels) Meet(id, make);
                    foreach (bool noisy in new[] { false, true })
                        for (int i = 0; i < 100; i++) foreach (var (id, make) in env.Duels.Where(d => loud.Contains(d.id) == noisy)) Meet(id, make);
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
                    ok &= tokens == 1 && copies == 1 && paid == 0 && extra.Count(Keepsakes.IsSecret) == 1 && Secrets.FoundCount(with.P, env.Data) == 14;
                    rows.Add($"{lap}: tokens +{tokens}, copies +{copies} (paid {paid})");
                }
                int telling = weeks.Values.Count(w => w.listed < 5 && w.secrets.Count >= 5);
                int variety = with.P.DpEarned.GetValueOrDefault(Ledger.AccomplishWeek);
                Verdict($"X2/X3 {duels:N0} duels with the calendar on ({with.C.Week + 1} weeks), {string.Join("; ", rows)} (want +1, +1, 0 both times); every ledger total equal: {(same ? "yes" : "no")} "
                        + $"({with.P.Dp:N0} DP, {variety:N0} of it weekly; at most {most} accomplishments in a week's set; {telling} weeks where a secret counted for Variety Show would pay){firstLeak}", ok && telling >= 20 && leaks == 0 && same && twin.CalendarDp > 0);
            }

            // ---- X6. The keepsake on every path to DP ----
            KeepsakeLoop(cards, root, printings, catalog, roster, library, env, Verdict);
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        return bad;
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
}
