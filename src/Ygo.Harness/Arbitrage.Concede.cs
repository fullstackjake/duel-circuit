using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;

namespace Ygo.Harness;

/// <summary>
/// The concede loop (JAK-56, docs/dev/CONCEDE-FIX-SPEC-2026-12-01.md): in every mode whose loss paid DP or EXP (a circuit
/// match at the last circuit, the last Tag Cup, a guest one on one and in a tag duel, the last Library cup, the last "Every
/// Era" round, a ladder seat), at level 40 on a match not yet won: 200 concessions, and 200 duels left mid-way and settled at
/// the next load (<see cref="LiveDuels.Settle"/>), must move DP, EXP and Card Tokens by exactly 0. Then the two places the old
/// loop never stopped: a match already won (the flat loss pay) and New Game+ (every match reopened). Beside each, what 200
/// losses played to the end pay (unchanged, and what a concession paid before the fix). Locals and the alley aren't here: a
/// Locals exit is measured above against its entry fee (section 11), an alley loss costs its stake (section 12), and a Road
/// loss pays nothing (section 16). The two finish bonuses are (JAK-156, WEEKEND-OPEN-PAY-SPEC 8): the Weekend Cup and the
/// Midnight Open, at level 40, 200 conceded and 200 left rounds or games each earn no finish bonus (weekend.finish, alley.finish)
/// and no EXP, beside the same weekends and Opens played out (which earn both).
/// </summary>
public static partial class Arbitrage
{
    /// <summary>The concede loops; the number that fail (0: every concession and quit paid nothing).</summary>
    public static int ConcedeLoops(string root, List<Personality> roster, Circuits circuits, Library library)
    {
        int bad = 0;
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        Console.WriteLine("\nThe concede loop (JAK-56):");
        var guests = GuestList.Load(Path.Combine(root, "campaign", "guests.txt"), roster, library);
        var ladder = Ladder.Load(Path.Combine(root, "campaign", Ladder.FileName), roster);
        if (circuits.All.Count == 0 || circuits.TagCups.Count == 0 || guests.All.Count == 0 || library.Cups.Count == 0 || library.Rounds.Count == 0 || ladder.Rungs.Count == 0)
        {
            Console.WriteLine("  FAIL a mode is missing its data: nothing to measure");
            return 1;
        }
        const int N = 200;
        int level40 = ExpFor(40);
        int last = circuits.All.Count - 1, tagCup = circuits.TagCups.Count - 1, cup = library.Cups.Count - 1, round = library.Rounds.Count - 1;
        var guest = guests.All[0];
        var seat = ladder.Rungs[0];
        // Each mode: one loss (conceded or played) and the live record a duel left mid-way leaves.
        var modes = new List<(string name, Action<Profile, bool> lose, LiveDuel live)>
        {
            ($"a circuit match ({circuits.All[last].Name})", (p, c) => circuits.Record(p, last, 0, 1, conceded: c),
                new LiveDuel { Kind = LiveDuels.Circuit, Event = last, Match = 0 }),
            ($"a Tag Cup match ({circuits.TagCups[tagCup].Name})", (p, c) => circuits.RecordTag(p, tagCup, 0, 1, conceded: c),
                new LiveDuel { Kind = LiveDuels.TagCup, Event = tagCup, Match = 0 }),
            ($"a guest ({guest.Character.Name})", (p, c) => GuestList.Record(p, circuits, guest, false, 1, conceded: c),
                new LiveDuel { Kind = LiveDuels.Guest, Guest = guest.Character.Id }),
            ($"a guest's tag duel ({guest.Character.Name})", (p, c) => GuestList.Record(p, circuits, guest, true, 1, conceded: c),
                new LiveDuel { Kind = LiveDuels.Guest, Guest = guest.Character.Id, Tag = true }),
            ($"a Library cup match ({library.Cups[cup].Name})", (p, c) => library.Record(p, cup, 0, 1, loaner: false, built: true, conceded: c),
                new LiveDuel { Kind = LiveDuels.Cup, Event = cup, Match = 0 }),
            ($"an \"Every Era\" round ({round + 1})", (p, c) => library.RecordFinal(p, round, 1, "", conceded: c),
                new LiveDuel { Kind = LiveDuels.Round, Event = round }),
            ($"a ladder seat ({seat.Character.Name})", (p, c) => ladder.Record(p, p.Ladder, library, seat, 1, conceded: c),
                new LiveDuel { Kind = LiveDuels.Ladder, Guest = seat.Key }),
        };
        Profile Fresh() => new Profile { Exp = level40, LibraryOpen = true };
        (int dp, int exp, int tokens, int duels) Farm(Action<Profile> setup, Action<Profile> duel)
        {
            var p = Fresh();
            setup(p);
            int dp0 = p.Dp, exp0 = p.Exp, tok0 = p.Tokens, duels0 = p.DuelsPlayed;
            for (int i = 0; i < N; i++) duel(p);
            return (p.Dp - dp0, p.Exp - exp0, p.Tokens - tok0, p.DuelsPlayed - duels0);
        }
        void Nothing(Profile _) { }

        foreach (var (name, lose, live) in modes)
        {
            var played = Farm(Nothing, p => lose(p, false));
            var conceded = Farm(Nothing, p => lose(p, true));
            var quit = Farm(Nothing, p =>
            {
                p.LiveDuel = new LiveDuel { Kind = live.Kind, Event = live.Event, Match = live.Match, Guest = live.Guest, Tag = live.Tag };
                LiveDuels.Settle(p, circuits, library, guests, ladder: ladder);
            });
            Verdict($"{name}, level 40, not won: {N} concessions {conceded.dp:+#,0;-#,0;0} DP, {conceded.exp:+#,0;-#,0;0} EXP, {conceded.tokens} tokens; "
                    + $"{N} quits settled {quit.dp:+#,0;-#,0;0} DP, {quit.exp:+#,0;-#,0;0} EXP ({N} losses played out: {played.dp:+#,0} DP, {played.dp / (double)N:0} a duel, unchanged)",
                conceded == (0, 0, 0, N) && quit == (0, 0, 0, N) && played.dp > 0);
        }

        // A match already won: the flat loss pay that never stopped. And New Game+, which reopens every match.
        {
            var played = Farm(p => circuits.Record(p, last, 0, 0), p => circuits.Record(p, last, 0, 1));
            var conceded = Farm(p => circuits.Record(p, last, 0, 0), p => circuits.Record(p, last, 0, 1, conceded: true));
            Verdict($"a circuit match already won: {N} concessions {conceded.dp:+#,0;-#,0;0} DP, {conceded.exp:+#,0;-#,0;0} EXP, {conceded.tokens} tokens ({N} played losses: {played.dp:+#,0} DP, unchanged)",
                conceded == (0, 0, 0, N) && played.dp == N * Circuits.LossDp);
            void Plus(Profile p)
            {
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++) circuits.Record(p, c, m, 0);
                p.NewGamePlus(circuits);
            }
            var plusPlayed = Farm(Plus, p => circuits.Record(p, last, 0, 1));
            var plusConceded = Farm(Plus, p => circuits.Record(p, last, 0, 1, conceded: true));
            Verdict($"New Game+ (the match reopened): {N} concessions {plusConceded.dp:+#,0;-#,0;0} DP, {plusConceded.exp:+#,0;-#,0;0} EXP ({N} played losses: {plusPlayed.dp:+#,0} DP, unchanged)",
                plusConceded == (0, 0, 0, N) && plusPlayed.dp > 0);
        }
        FinishConcedeLoops(root, roster, library, level40, Verdict);
        return bad;
    }

    /// <summary>
    /// The finish bonuses' concede loops (JAK-156, WEEKEND-OPEN-PAY-SPEC 8): the Weekend Cup (a shipped room, the real cup and calendar:
    /// <see cref="WeekendTest.Rig"/>) and the Midnight Open (<see cref="Brackets"/>), at level 40. 200 conceded rounds or games and 200 left
    /// mid-way (the cup: quit, relaunch, <see cref="LiveDuels.Settle"/>; the Open: <see cref="Brackets.SettleAbandoned"/>), each at every
    /// point of the run (round 1, 2, 3 or a cut game; the Open's games 1 to 5, the rest won): no weekend.finish or alley.finish on those runs,
    /// and 0 EXP from each conceded or left duel. Beside them, the same played out: the cup's finish on every Saturday played and EXP from
    /// played losses, so the loop can see what it measures.
    /// </summary>
    private static void FinishConcedeLoops(string root, List<Personality> roster, Library library, int level40, Action<string, bool> Verdict)
    {
        const int N = 200;
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-concede-finish-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            WeekendTest.Env env;
            try { env = new WeekendTest.Env(root, shipped: true) { Scratch = scratch }; }
            catch (Exception ex) { Verdict($"the finish bonus's concede loop: the campaign and card data load ({ex.GetType().Name}: {ex.Message})", false); return; }

            // The Weekend Cup: every room in turn, one save at level 40 (Saturday to Saturday). Each script's 'C'/'Q' is the conceded or left
            // duel: round 1, 2 or 3 (with the other rounds won), every round, or the first cut game after a 3-0 (its Saturday played: the
            // finish stands, the duel still earns no EXP).
            var divs = env.Block.Divisions;
            foreach (var mark in new[] { 'C', 'Q' })
            {
                string word = mark == 'C' ? "conceded" : "left mid-way and settled at the next load";
                var scripts = new[] { $"{mark}WW", $"W{mark}W", $"WW{mark}", $"{mark}{mark}{mark}", $"WWWU{mark}" };
                var p = env.Save();
                p.Exp = level40;
                int duels = 0, weekends = 0, expMoved = 0, finishWrong = 0, saturdayFinish = 0, errors = 0;
                var wrongAt = new List<string>();
                for (int i = 0; duels < N && i < 4 * N; i++)
                {
                    var d = divs[i % divs.Count];
                    var script = scripts[i % scripts.Length];
                    var rig = new WeekendTest.Rig(env, p);
                    if (rig.Cal.Weekday != WeekendTest.Saturday) rig.ToDay(rig.Day + ((WeekendTest.Saturday - rig.Cal.Weekday) % 7 + 7) % 7);
                    int finish0 = rig.FinishBack;
                    var e = rig.Enter(d.Id);
                    if (e == null) { errors++; p = rig.P; rig.ToDay(rig.Day + 1); continue; }
                    weekends++;
                    int day = e.Day;
                    foreach (var ch in script)
                    {
                        int exp0 = rig.P.Exp;
                        var err = rig.Play(ch.ToString());
                        if (err != null) { errors++; wrongAt.Add($"{d.Id} {script}: {err}"); break; }
                        if (ch == mark) { duels++; if (rig.P.Exp != exp0) { expMoved += rig.P.Exp - exp0; wrongAt.Add($"{d.Id} {script}: {rig.P.Exp - exp0:+0;-0} EXP"); } }
                    }
                    rig.ToDay(day + 2);
                    int finish = rig.FinishBack - finish0;
                    bool saturdayPlayed = script.StartsWith("WWWU", StringComparison.Ordinal);
                    int want = saturdayPlayed ? WeekendCup.FinishFor(d, 3) : 0;
                    if (saturdayPlayed) saturdayFinish += finish;
                    if (finish != want) { finishWrong++; wrongAt.Add($"{d.Id} {script}: finish {finish} (want {want})"); }
                    p = rig.P;
                }
                Verdict($"the Weekend Cup, level 40: {duels} duels {word} over {weekends} weekends (every room, rounds 1, 2, 3, all three, a cut game): "
                        + $"{expMoved:+#,0;-#,0;0} EXP from them, {finishWrong} weekends paying a finish they shouldn't ({Ledger.WeekendFinish} only after a 3-0 played out: "
                        + $"{saturdayFinish:N0}){(wrongAt.Count > 0 ? "; " + string.Join("; ", wrongAt.Take(4)) : "")}",
                    duels >= N && expMoved == 0 && finishWrong == 0 && errors == 0 && saturdayFinish > 0);
            }
            {
                // Played out: 0-3 in every room (losses played to the end): the finish at 0 wins and EXP from each loss.
                var p = env.Save();
                p.Exp = level40;
                int losses = 0, exp = 0, finish = 0, want = 0, errors = 0;
                for (int i = 0; losses < N && i < 2 * N; i++)
                {
                    var d = divs[i % divs.Count];
                    int exp0 = p.Exp;
                    var r = WeekendTest.RunPath(env, d.Id, "LLL", start: p);
                    if (r.Error != null) errors++;
                    losses += 3;
                    finish += r.Finish;
                    want += WeekendCup.FinishFor(d, 0);
                    p = r.Rig.P;
                    exp += p.Exp - exp0;
                }
                Verdict($"the Weekend Cup played out beside it: {losses} losses played to the end (0-3s) earn {exp:+#,0} EXP and {finish:N0} DP of finish bonus (want {want:N0}: the entry less 50 a weekend)",
                    errors == 0 && exp > 0 && finish == want && finish > 0);
            }

            // The Midnight Open: one save at level 40, the Open entered again and again; one game of yours conceded or left (game 1 to 5,
            // the rest won), then the bracket run to its end and finished. No alley.finish on any of them, no EXP from that game.
            var alley = AlleyTest.Load(env.Cards, root, env.Printings, roster, library);
            var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
            foreach (var quit in new[] { false, true })
            {
                string word = quit ? "left mid-way and settled at the next load" : "conceded";
                var p = AlleyTest.OrvelOpen(starter, env.Cards, env.Printings, library, 0x0FE4A1u + (quit ? 1u : 0u), dp: 0);
                p.Exp = level40;
                int games = 0, runs = 0, expMoved = 0, finish = 0, errors = 0;
                var wrongAt = new List<string>();
                for (int i = 0; games < N && i < 4 * N; i++)
                {
                    if (p.Dp < AlleyEconomy.OpenEntry) p.Earn(Ledger.Debug, 50_000);
                    var b = Brackets.EnterAlley(p, alley.Data, Brackets.MidnightKind, alley.Ctx);
                    if (b == null) { errors++; wrongAt.Add("entry refused: " + Brackets.EnterBlocked(p, alley.Data, Brackets.MidnightKind)); break; }
                    runs++;
                    int finish0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish), at = i % 5;
                    for (int g = 0; b.YourMatch() >= 0 && g < 20; g++)
                    {
                        Brackets.StartYours(b);
                        if (g != at) { Brackets.RecordYours(p, library, b, 0, loaner: false); continue; }
                        int exp0 = p.Exp;
                        var r = quit ? Brackets.SettleAbandoned(p, library) : Brackets.RecordYours(p, library, b, 1, loaner: false, null, DuelEnd.Conceded);
                        if (r == null) { errors++; wrongAt.Add($"game {g + 1}: nothing recorded"); break; }
                        games++;
                        if (p.Exp != exp0) { expMoved += p.Exp - exp0; wrongAt.Add($"game {g + 1}: {p.Exp - exp0:+0;-0} EXP"); }
                    }
                    Brackets.SkipToEnd(b);
                    if (Brackets.Finish(p, library, b, null, alley.Packs) == null) { errors++; wrongAt.Add("not finished"); p.Bracket = null; }
                    int paid = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) - finish0;
                    if (paid != 0) wrongAt.Add($"game {at + 1} {word}: {paid:N0} {Ledger.AlleyFinish}");
                    finish += paid;
                }
                Verdict($"the Midnight Open, level 40: {games} games {word} over {runs} Opens (game 1 to 5, the rest won): {expMoved:+#,0;-#,0;0} EXP from them, "
                        + $"{finish:N0} DP under {Ledger.AlleyFinish}{(wrongAt.Count > 0 ? "; " + string.Join("; ", wrongAt.Take(4)) : "")}",
                    games >= N && expMoved == 0 && finish == 0 && errors == 0);
            }
            {
                // Played out beside it: an Open won game by game earns its finish (AlleyEconomy.OpenFinish), and played losses earn EXP.
                var p = AlleyTest.OrvelOpen(starter, env.Cards, env.Printings, library, 0x0FE4A3u, dp: 50_000);
                p.Exp = level40;
                int finish0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish), exp0 = p.Exp, errors = 0;
                var b = Brackets.EnterAlley(p, alley.Data, Brackets.MidnightKind, alley.Ctx);
                if (b == null) errors++;
                else
                {
                    for (int g = 0; b.YourMatch() >= 0 && g < 20; g++) { Brackets.StartYours(b); Brackets.RecordYours(p, library, b, 0, loaner: false); }
                    Brackets.SkipToEnd(b);
                    if (Brackets.Finish(p, library, b, null, alley.Packs) == null) errors++;
                }
                int title = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) - finish0, titleExp = p.Exp - exp0;
                Verdict($"the Midnight Open played out beside it: a title won game by game earns {title:N0} under {Ledger.AlleyFinish} (want AlleyEconomy.OpenFinish {AlleyEconomy.OpenFinish:N0}) and {titleExp:+#,0} EXP",
                    errors == 0 && AlleyEconomy.OpenFinish > 0 && title == AlleyEconomy.OpenFinish && titleExp > 0);
            }
            {
                // The forfeit across a save (JAK-156 fix round, "bracketforfeit 1"): one game of yours forfeited (a round won by a concession
                // that didn't count, or the Bo3 final's game 1 or 2 conceded), the save written and loaded straight after, the rest won.
                // Every run takes the title, and no title pays alley.finish.
                int runs = 0, titles = 0, paid = 0, errors = 0;
                var wrongAt = new List<string>();
                for (int i = 0; i < 20; i++)
                {
                    var p = AlleyTest.OrvelOpen(starter, env.Cards, env.Printings, library, 0x0FE4B0u + (uint)i, dp: 50_000);
                    var b = Brackets.EnterAlley(p, alley.Data, Brackets.MidnightKind, alley.Ctx);
                    if (b == null) { errors++; continue; }
                    runs++;
                    int at = i % 5, finish0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish);
                    bool reloaded = false;
                    for (int g = 0; b.YourMatch() >= 0 && g < 20; g++)
                    {
                        Brackets.StartYours(b);
                        if (g != at) { Brackets.RecordYours(p, library, b, 0, loaner: false); continue; }
                        bool final = b.YourMatch() == b.Final;
                        Brackets.RecordYours(p, library, b, final ? 1 : 0, loaner: false, null, DuelEnd.Conceded);
                        if (!b.Forfeited) wrongAt.Add($"game {g + 1}: not forfeited");
                        p = AlleyTest.RoundTrip(p, env.Printings, env.Cards);
                        if (p.Bracket == null) { errors++; break; }
                        b = p.Bracket;
                        reloaded = true;
                    }
                    if (p.Bracket == null || !reloaded) { errors++; wrongAt.Add($"game {at + 1}: no reload"); continue; }
                    Brackets.SkipToEnd(b);
                    var end = Brackets.Finish(p, library, b, null, alley.Packs);
                    if (end == null) { errors++; wrongAt.Add($"game {at + 1}: not finished"); continue; }
                    if (end.Placement == 0) titles++;
                    int got = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) - finish0;
                    if (got != 0 || !end.FinishLost) wrongAt.Add($"game {at + 1}: {got:N0} {Ledger.AlleyFinish}, lost {end.FinishLost}");
                    paid += got;
                }
                Verdict($"the Midnight Open with one game forfeited, then saved and loaded before the rest: {titles} titles of {runs} runs earn {paid:N0} under {Ledger.AlleyFinish} "
                        + $"(want 0: the forfeit is kept by the save){(wrongAt.Count > 0 ? "; " + string.Join("; ", wrongAt.Take(4)) : "")}",
                    errors == 0 && runs == 20 && titles == runs && paid == 0 && wrongAt.Count == 0);
            }
            {
                // A loaner (the alley refuses them; the engine's rule holds anyway, spec decision 4): every placement played out with a loaner
                // in every game, 4 runs each; none earns alley.finish, each end says the loaner's reason.
                int runs = 0, paid = 0, errors = 0;
                var wrongAt = new List<string>();
                for (int loseIn = -1; loseIn < 4; loseIn++)
                    for (int k = 0; k < 4; k++)
                    {
                        var p = AlleyTest.OrvelOpen(starter, env.Cards, env.Printings, library, 0x0FE4D0u + (uint)((loseIn + 1) * 8 + k), dp: 50_000);
                        var b = Brackets.EnterAlley(p, alley.Data, Brackets.MidnightKind, alley.Ctx);
                        if (b == null) { errors++; continue; }
                        runs++;
                        int finish0 = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish);
                        var said = new List<string>();
                        for (int g = 0; b.YourMatch() >= 0 && g < 20; g++)
                        {
                            Brackets.StartYours(b);
                            var r = Brackets.RecordYours(p, library, b, b.RoundOf(b.YourMatch()) == loseIn ? 1 : 0, loaner: true);
                            if (r?.Out == true) said.Add(r.Reward.Summary);
                        }
                        Brackets.SkipToEnd(b);
                        var end = Brackets.Finish(p, library, b, null, alley.Packs);
                        if (end == null) { errors++; continue; }
                        if (end.Placement == 0) said.Add(end.Summary);
                        int got = p.DpEarned.GetValueOrDefault(Ledger.AlleyFinish) - finish0;
                        paid += got;
                        if (got != 0 || !b.Loaned || said.Count != 1 || !said[0].Contains(Brackets.FinishLoanedText))
                            wrongAt.Add($"place {end.Placement}: {got:N0} {Ledger.AlleyFinish} (\"{said.FirstOrDefault()}\")");
                    }
                Verdict($"the Midnight Open with a loaner, every placement played out ({runs} runs): {paid:N0} under {Ledger.AlleyFinish} (want 0), each end saying "
                        + $"\"{Brackets.FinishLoanedText}\"{(wrongAt.Count > 0 ? "; " + string.Join("; ", wrongAt.Take(4)) : "")}",
                    errors == 0 && runs == 20 && paid == 0 && wrongAt.Count == 0);
            }
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
    }
}
