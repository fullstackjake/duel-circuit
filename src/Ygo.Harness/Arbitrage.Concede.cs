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
/// loss pays nothing (section 16).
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
        return bad;
    }
}
