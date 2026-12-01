using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--campaign-test`'s concede checks (JAK-56, docs/dev/CONCEDE-FIX-SPEC-2026-12-01.md): in every mode that paid a loss (a
/// circuit match at the last circuit, a Tag Cup match, a guest one on one and in a tag duel, a Library cup match, an "Every
/// Era" round, a ladder seat), on one save a level short of a level-up: a loss played to the end pays exactly what it paid
/// before (<see cref="Circuits.LossDp"/>, EXP 20 + 5 a circuit, the level-up's DP while the match isn't won), a conceded
/// loss pays nothing (no DP, no EXP, no level-up, the ledger untouched) and still counts as the same loss (losses, the run
/// of losses, duels played, wins). Then a rematch (a match already won), New Game+ (every match reopened), a CPU's
/// concession (your win, paid in full) and a draw, which are never forfeits. The quit-settle rows are LiveDuelTest's.
/// </summary>
public static class ConcedeTest
{
    public static int Run(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster,
        Circuits circuits, Library library, GuestList guests, Deck starter)
    {
        int failures = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) failures++;
        }
        Console.WriteLine("\nConceding pays nothing (JAK-56):");
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var ladder = Ladder.Load(Path.Combine(root, "campaign", Ladder.FileName), roster, deckFiles.ContainsKey);

        // The save: the first Library cup cleared, one EXP short of a level (so the duel's EXP reaches one).
        var basis = AlleyTest.Opened(starter, cards, printings, library, 0xC0DE0056);
        var (into, needed) = Leveling.Progress(basis.Exp);
        Leveling.AddExp(basis, needed - into - 1);
        var basisText = AlleyTest.SaveText(basis);
        Profile Fresh() => AlleyTest.FromText(basisText, printings, cards);
        int next = basis.Level + 1, nextDp = 100 + 25 * next; // Leveling.RewardFor: the level reached pays 100 + 25 a level

        int last = circuits.All.Count - 1;
        var guest = guests.All[1];
        var tagGuest = guests.All.First();
        var seat = ladder.Rungs.Count > 0 ? ladder.Rungs[0] : null;
        // Each mode: its loss (conceded or played), its win (for a rematch), the circuit its EXP counts at, its ledger kind,
        // whether a first loss's level-up pays DP.
        var modes = new List<(string name, Func<Profile, int, bool, DuelReward> record, int expCircuit, string kind, bool levelDp)>
        {
            ($"a circuit match ({circuits.All[last].Name})", (p, w, c) => circuits.Record(p, last, 0, w, loaner: false, conceded: c), last, Ledger.Circuit, true),
            ($"a Tag Cup match ({circuits.TagCups[0].Name})", (p, w, c) => circuits.RecordTag(p, 0, 0, w, loaner: false, conceded: c), circuits.TagCups[0].After, Ledger.Tag, true),
            ($"a guest ({guest.Character.Name})", (p, w, c) => GuestList.Record(p, circuits, guest, false, w, loaner: false, conceded: c), -1, Ledger.Guest, true),
            ($"a guest's tag duel ({tagGuest.Character.Name})", (p, w, c) => GuestList.Record(p, circuits, tagGuest, true, w, loaner: false, conceded: c), -1, Ledger.Guest, true),
            ($"a Library cup match ({library.Cups[1].Name})", (p, w, c) => library.Record(p, 1, 0, w, loaner: false, built: true, deck: "classic", conceded: c), library.ExpCircuit, Ledger.Cup, true),
            ("an \"Every Era\" round", (p, w, c) => library.RecordFinal(p, 0, w, "classic", conceded: c), library.ExpCircuit, Ledger.Final, true),
            ($"a ladder seat ({seat?.Character.Name})", (p, w, c) => ladder.Record(p, p.Ladder, library, seat!, w, conceded: c)?.Reward ?? new DuelReward(), library.ExpCircuit, Ladder.LedgerKind, false),
        };
        Check($"the setup: a ladder seat, {guests.All.Count} guests, one EXP short of level {next}", seat != null && guests.All.Count > 1
              && Leveling.LevelFor(basis.Exp + 1) == next);

        // What a result left on the save's record (everything but DP, EXP, tokens and the ledger).
        static string RecordOf(Profile p) =>
            $"duels {p.DuelsPlayed} | losses {string.Join(",", p.Losses.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"))}"
            + $" | runs {string.Join(",", p.LossStreaks.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"))}"
            + $" | wins {string.Join(",", p.MatchWins.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}"))} {p.Ladder.Sitting}";

        foreach (var (name, record, expC, kind, levelDp) in modes)
        {
            int ec = expC >= 0 ? expC : circuits.Current(basis);
            int oldExp = 20 + 5 * ec; // Leveling.DuelExp of a loss
            // A loss played to the end: exactly as before.
            var played = Fresh();
            int dp0 = played.Dp, exp0 = played.Exp;
            var pr = record(played, 1, false);
            int wantDp = Circuits.LossDp + (levelDp ? nextDp : 0);
            Check($"{name}: a loss played out pays as before: +{played.Dp - dp0} DP (want {wantDp}: {Circuits.LossDp} + the level-up's {(levelDp ? nextDp : 0)}), +{played.Exp - exp0} EXP (want {oldExp}), level {next}",
                played.Dp - dp0 == wantDp && played.Exp - exp0 == oldExp && pr.LevelUps.Count == 1 && pr.LevelUps[0].Level == next && !pr.Conceded
                && played.DpEarned.GetValueOrDefault(Ledger.Loss(kind)) == Circuits.LossDp && pr.Summary.StartsWith($"+{Circuits.LossDp} DP for the duel"));
            // The same loss conceded: counted the same, paid nothing.
            var conceded = Fresh();
            int tokens0 = conceded.Tokens, net0 = Ledger.Net(conceded);
            var cr = record(conceded, 1, true);
            Check($"{name}: conceded, +{conceded.Dp - dp0} DP, +{conceded.Exp - exp0} EXP, {cr.LevelUps.Count} level-ups (\"{cr.Summary}\"); the loss counted as a played one",
                conceded.Dp == dp0 && conceded.Exp == exp0 && conceded.Tokens == tokens0 && Ledger.Net(conceded) == net0 && cr.Dp == 0 && cr.Exp == 0
                && cr.LevelUps.Count == 0 && cr.Conceded && cr.Summary.StartsWith(Circuits.ConcededSummary)
                && RecordOf(conceded) == RecordOf(played) && conceded.DuelsPlayed == basis.DuelsPlayed + 1);
        }

        // A rematch: the match already won. A played loss still pays its 50 and EXP (level-ups in Card Tokens); conceded, nothing.
        {
            var won = Fresh();
            circuits.Record(won, last, 0, 0);
            circuits.RecordTag(won, 0, 0, 0);
            var wonText = AlleyTest.SaveText(won);
            var a = AlleyTest.FromText(wonText, printings, cards);
            int dpA = a.Dp, expA = a.Exp;
            circuits.Record(a, last, 0, 1);
            circuits.RecordTag(a, 0, 0, 1);
            int playedDp = a.Dp - dpA, playedExp = a.Exp - expA;
            var b = AlleyTest.FromText(wonText, printings, cards);
            int dpB = b.Dp, expB = b.Exp, tokB = b.Tokens;
            var r1 = circuits.Record(b, last, 0, 1, conceded: true);
            var r2 = circuits.RecordTag(b, 0, 0, 1, conceded: true);
            Check($"a rematch (circuit and tag match already won): two played losses pay +{playedDp} DP, +{playedExp} EXP as before; two concessions +{b.Dp - dpB} DP, +{b.Exp - expB} EXP",
                playedDp == 2 * Circuits.LossDp && playedExp > 0 && b.Dp == dpB && b.Exp == expB && b.Tokens == tokB && r1.Conceded && r2.Conceded
                && RecordOf(a) == RecordOf(b));
        }

        // New Game+: every match reopened. A concession there pays nothing; a played loss pays as before.
        {
            var plus = Fresh();
            circuits.Record(plus, last, 0, 0);
            plus.NewGamePlus(circuits);
            var plusText = AlleyTest.SaveText(plus);
            var a = AlleyTest.FromText(plusText, printings, cards);
            int dpA = a.Dp;
            circuits.Record(a, last, 0, 1);
            var b = AlleyTest.FromText(plusText, printings, cards);
            int dpB = b.Dp, expB = b.Exp;
            for (int i = 0; i < 5; i++) circuits.Record(b, last, 0, 1, conceded: true);
            Check($"New Game+ (cycle {b.Cycle}, the match reopened: won {plus.HasWon(last, 0)}): a played loss +{a.Dp - dpA} DP; five concessions +{b.Dp - dpB} DP, +{b.Exp - expB} EXP, run of losses {b.LossesInARow(Profile.MatchKey(last, 0))}",
                b.Cycle >= 1 && !plus.HasWon(last, 0) && a.Dp - dpA >= Circuits.LossDp && b.Dp == dpB && b.Exp == expB
                && b.LossesInARow(Profile.MatchKey(last, 0)) == 5);
        }

        // Never a forfeit: the CPU's concession (your win: paid in full) and a draw, whatever the flag says.
        {
            var a = Fresh();
            var b = Fresh();
            var wa = circuits.Record(a, last, 1, 0);
            var wb = circuits.Record(b, last, 1, 0, conceded: true);
            var da = GuestList.Record(a, circuits, guest, false, 2);
            var db = GuestList.Record(b, circuits, guest, false, 2, conceded: true);
            Check($"the CPU conceding is your win, paid in full (+{wb.Dp} DP, as {wa.Dp}); a draw pays its {db.Dp} DP and EXP: neither is a forfeit",
                AlleyTest.SaveText(a) == AlleyTest.SaveText(b) && !wb.Conceded && !db.Conceded && wb.Dp == wa.Dp && wb.Dp > 0 && db.Dp == Circuits.DrawDp && db.Exp == da.Exp
                && Circuits.Forfeits(1, true) && !Circuits.Forfeits(0, true) && !Circuits.Forfeits(2, true) && !Circuits.Forfeits(1, false));
        }
        return failures;
    }
}
