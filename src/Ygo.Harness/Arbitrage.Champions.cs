using Ygo.Engine.AI;
using Ygo.Engine.Campaign;

namespace Ygo.Harness;

public static partial class Arbitrage
{
    /// <summary>
    /// The Champion's Circuit's loops (docs/dev/CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md sections 3.2 and 6.4, JAK-31), on the engine's own
    /// Circuits.Record / RecordTag and Profile.NewGamePlus(circuits), every save past the top level (no level-up DP or tokens):
    /// C1 the early farm (clear the Beginner Circuit, New Game+, clear it again) run 50 times: circuit.prize never moves after the
    /// first clear, and each lap pays exactly 3 x ChampionWinDp; C2 a full first lap, then three champion laps: each earns at most
    /// <see cref="ChampionLapCeiling"/> DP of circuit + tag + circuit.prize + tag.prize (prizes 0), exactly 48 clear tokens (the
    /// first lap's count, 47 before the hidden Tag Cup), with the hidden cup exactly 1,125 DP and 1 token over the same lap without it (SECRETS-R4-SPEC 3.4, X5b), and DP moves only through those ledger kinds; C3 no sink is touched (DpSpent never changes) and the
    /// ledger balances (Dp - start == the earned totals) after every lap. Returns the loops that fail.
    /// </summary>
    private static int ChampionLoops(List<Personality> roster, Circuits circuits)
    {
        Console.WriteLine("\nThe Champion's Circuit (CHAMPIONS-CIRCUIT-SPEC 3.2): prizes once per save, champion laps capped:");
        int bad = 0;
        const int Top = 50_000_000;
        string[] paidKinds = { Ledger.Circuit, Ledger.Tag, Ledger.Prize(Ledger.Circuit), Ledger.Prize(Ledger.Tag) };
        int Earned(Profile p, string kind) => p.DpEarned.TryGetValue(kind, out var v) ? v : 0;
        int Paid(Profile p) => paidKinds.Sum(k => Earned(p, k));
        int AllEarned(Profile p) => p.DpEarned.Values.Sum();
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        if (circuits.All.Count == 0) { Verdict("no circuits: nothing to prove", false); return bad; }

        // C1. The early farm, 50 times.
        var farmer = new Profile { Exp = Top };
        for (int m = 0; m < circuits.All[0].Matches.Count; m++) circuits.Record(farmer, 0, m, 0);
        int prizeAfterFirst = Earned(farmer, Ledger.Prize(Ledger.Circuit)), spent0 = farmer.DpSpent.Values.Sum();
        int lapWant = circuits.All[0].Matches.Count * circuits.ChampionWinDp(0), worst = int.MinValue, best = int.MaxValue;
        for (int lap = 0; lap < 50; lap++)
        {
            farmer.NewGamePlus(circuits);
            int dp0 = farmer.Dp;
            for (int m = 0; m < circuits.All[0].Matches.Count; m++) circuits.Record(farmer, 0, m, 0);
            worst = Math.Max(worst, farmer.Dp - dp0);
            best = Math.Min(best, farmer.Dp - dp0);
        }
        Verdict($"C1 the early farm ({circuits.All[0].Name}, New Game+, again) x50: circuit.prize stays {prizeAfterFirst:N0} ({Earned(farmer, Ledger.Prize(Ledger.Circuit)):N0}); "
                + $"each lap {best:N0}-{worst:N0} DP (want {lapWant:N0}); no sink touched",
            Earned(farmer, Ledger.Prize(Ledger.Circuit)) == prizeAfterFirst && best == lapWant && worst == lapWant && farmer.DpSpent.Values.Sum() == spent0);

        // C2/C3. A first lap, then three champion laps.
        var champ = new Profile { Exp = Top };
        int start = champ.Dp, earned0 = AllEarned(champ);
        int PlayLap(Profile p, Circuits circuits)
        {
            int tokens0 = p.Tokens;
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++) circuits.Record(p, c, m, 0);
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++) circuits.RecordTag(p, t, m, 0);
            return p.Tokens - tokens0;
        }
        // The same save's twin, in a campaign with no hidden cup.
        var ordinary = new Circuits(circuits.All, circuits.TagCups.Where(t => !t.Hidden).ToList());
        var twin = new Profile { Exp = Top };
        PlayLap(twin, ordinary);
        int firstPaid0 = Paid(champ);
        int firstTokens = PlayLap(champ, circuits);
        int firstLap = Paid(champ) - firstPaid0;
        Console.WriteLine($"  info first lap: {firstLap:N0} DP of circuit + tag + prizes, {firstTokens} clear tokens; champion mark {champ.Unlocks.Contains(Circuits.ChampionKey)}");
        int spentBefore = champ.DpSpent.Values.Sum();
        for (int lap = 1; lap <= 3; lap++)
        {
            champ.NewGamePlus(circuits);
            int paid0 = Paid(champ), prize0 = Earned(champ, Ledger.Prize(Ledger.Circuit)) + Earned(champ, Ledger.Prize(Ledger.Tag)), other0 = AllEarned(champ) - paid0;
            int tokens = PlayLap(champ, circuits);
            int paid = Paid(champ) - paid0;
            int prizes = Earned(champ, Ledger.Prize(Ledger.Circuit)) + Earned(champ, Ledger.Prize(Ledger.Tag)) - prize0;
            int other = AllEarned(champ) - paid0 - paid - other0;
            bool balanced = champ.Dp - start == AllEarned(champ) - earned0 - (champ.DpSpent.Values.Sum() - 0);
            Verdict($"C2 champion lap {lap} (cycle {champ.Cycle}, champion lap {Circuits.IsChampionLap(champ)}): {paid:N0} DP of circuit + tag + prizes (at most {ChampionLapCeiling:N0}; "
                    + $"prizes {prizes:N0}, other kinds {other:N0}), {tokens} clear tokens (want 48, the first lap's {firstTokens})",
                Circuits.IsChampionLap(champ) && paid <= ChampionLapCeiling && paid > 0 && prizes == 0 && other == 0 && tokens == 48 && firstTokens == 48);
            Verdict($"C3 champion lap {lap}: no sink touched (DP spent {champ.DpSpent.Values.Sum() - spentBefore:N0}); the ledger balances ({balanced})",
                champ.DpSpent.Values.Sum() == spentBefore && balanced);
            twin.NewGamePlus(ordinary);
            int twinPaid0 = Paid(twin), twinTokens = PlayLap(twin, ordinary), twinPaid = Paid(twin) - twinPaid0;
            Verdict($"X5b champion lap {lap}: {paid:N0} DP (want 49,060) and {tokens} tokens with Old Timers' Night, {twinPaid:N0} and {twinTokens} without it: {paid - twinPaid:N0} DP (want 1,125) and {tokens - twinTokens} token (want 1) more",
                paid == 49_060 && paid - twinPaid == 1_125 && tokens - twinTokens == 1);
        }
        return bad;
    }

    /// <summary>The most a champion lap may pay in circuit + tag wins and prizes (spec 6.4: about 48,000 before level-ups).</summary>
    private const int ChampionLapCeiling = 80_000;
}
