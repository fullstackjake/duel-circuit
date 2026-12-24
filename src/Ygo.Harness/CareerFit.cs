using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// `--career-fit [--games N] [--seed S]`: the Scorebook's fitting measure (docs/dev/CAREER-ECONOMY-2026-11-30.md 2.2; JAK-154, the
/// rescale of docs/dev/ECONOMY-TARGETS-2026-12-23.md 4). Seeded CPU-vs-CPU duels in seven pairings (a champion deck against the
/// weakest opponent's, even pairings of built-in decks, a trap/burn deck) run through DuelRunner with one <see cref="DuelStats"/>
/// a seat. Each winner's stats go through <see cref="Accomplishments.AfterDuel"/> on a fresh save that has every in-duel
/// accomplishment already earned once, so every one met is a repeat: once with a rematch's reward (150 DP) and once with a first
/// win's (800 DP, the cap out of the way). Prints, per pairing and overall, the repeat-eligible stunts met per win, the stunt DP a
/// won rematch and a won first win pays under the shipped rules, what the old rules (25 each, 3 slots, half the win) paid, the
/// share of wins meeting each entry, and the rematch farm's stunt DP an hour at 6 and 12 wins. Read only: no file is written.
/// </summary>
public static class CareerFit
{
    private static readonly (string a, string b)[] Pairings =
    {
        ("mekk-knight-invoked", "classic"),   // a champion deck against Rookie Ryo's first deck
        ("kit-swordsoul", "warriors"),         // a champion deck against Rookie Ryo's second deck
        ("eldlich", "altergeist"),
        ("nekroz", "dino-rabbit"),
        ("zoodiac", "shaddoll"),
        ("bystial-dragon-link", "plant-synchro"),
        ("stall-burn", "modern"),              // the trap/burn deck
    };

    public static int Run(string root, string[] args)
    {
        string? Arg(string flag) => Array.IndexOf(args, flag) is var at and >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        int games = int.TryParse(Arg("--games"), out var g0) ? Math.Max(1, g0) : 20;
        int seed0 = int.TryParse(Arg("--seed"), out var s0) ? s0 : 1;
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts"));
        var campaignDir = Path.Combine(root, "campaign");
        var story = Story.Load(Path.Combine(campaignDir, "story.txt"));
        var data = Accomplishments.Load(campaignDir, id => story.Scenes.Any(s => s.Id == id));
        if (data.Problems.Count > 0) { Console.WriteLine("accomplishments.txt: " + string.Join(" | ", data.Problems)); return 1; }
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck Load(string name) { var d = Deck.LoadYdk(deckFiles[name]); d.Name = name; return d; }
        var duelDefs = data.All.Where(d => d.Scope == AccScope.Duel && !d.Tag).ToList();
        var r = data.Rules;
        Console.WriteLine($"Scorebook fitting measure: {Pairings.Length} pairings x {games} duels (seeds from {seed0}), CPUs at full strength; "
                          + $"rules unit {r.Unit}, slots {r.Slots}, share {r.Share}; {duelDefs.Count(d => d.Repeats)} one-on-one entries repeat");

        // One finished duel: the winner's seat, turns and stats (null when it didn't finish).
        var jobs = Pairings.SelectMany((p, pi) => Enumerable.Range(0, games).Select(g => (pi, p.a, p.b, seed: seed0 + pi * 1000 + g))).ToList();
        var results = new (int pi, DuelStats? stats, int turns)[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
        {
            var (pi, a, b, seed) = jobs[i];
            try
            {
                var decks = new[] { Load(a), Load(b) };
                var settings = new DuelSettings { Seed = (ulong)seed, FirstPlayer = seed % 2 };
                var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = settings, Deck0 = decks[0], Deck1 = decks[1] };
                using var duel = recipe.Create();
                var context = new DuelContext(duel, cards);
                IDuelist Bot(int s) => new SmartDuelist(decks[s].Name, seed * 4 + s, context, null, Personality.Balanced, Playbooks.ForDeck(decks[s]));
                var runner = new DuelRunner(duel, Bot(0), Bot(1));
                runner.MessageReceived += context.Observe;
                var tallies = new[] { new DuelTally(cards, 0), new DuelTally(cards, 1) };
                var stats = new[] { new DuelStats(tallies[0], cards), new DuelStats(tallies[1], cards) };
                for (int s = 0; s < 2; s++) { runner.MessageReceived += tallies[s].Observe; runner.MessageReceived += stats[s].Observe; }
                var result = runner.Run(20000);
                results[i] = (pi, result.Winner is 0 or 1 ? stats[result.Winner] : null, result.Turns);
            }
            catch (Exception ex) { Console.WriteLine($"  {a} vs {b} seed {seed}: stopped ({ex.Message})"); results[i] = (pi, null, 0); }
        });

        // Each win through AfterDuel with every in-duel entry earned before: what is met, and what a rematch and a first win pay.
        Profile Seasoned()
        {
            var p = new Profile();
            p.Career.BackfillDone = true;
            foreach (var d in data.All.Where(x => x.Scope == AccScope.Duel)) p.Career.Earned[d.Id] = new AccRecord { Id = d.Id, Times = 1, First = "2026-12-01" };
            return p;
        }
        (List<AccDef> met, int rematch, int first) Score(DuelStats s)
        {
            var ctx = new CareerContext { Mode = CareerMode.Circuit, Winner = 0, End = DuelEnd.Natural, DeckName = "fit", Opponent = "vera" };
            var res = data.AfterDuel(Seasoned(), s, Ctx(ctx, new DuelReward { WinDp = Circuits.RepeatWinDp, FirstWin = false }));
            var res2 = data.AfterDuel(Seasoned(), s, Ctx(ctx, new DuelReward { WinDp = 800, FirstWin = true }));
            var met = res.Earned.Where(e => !e.First && e.Tier == 0 && e.Def.Scope == AccScope.Duel).Select(e => e.Def).ToList();
            return (met, res.RepeatDp, res2.RepeatDp);
        }
        static CareerContext Ctx(CareerContext c, DuelReward reward) => new CareerContext
            { Mode = c.Mode, Winner = c.Winner, End = c.End, DeckName = c.DeckName, Opponent = c.Opponent, Reward = reward };
        // The rules before JAK-154: 25 each, 3 slots, half the win's DP in 25s, over the entries of that time (no card: stunt).
        static bool IsCard(AccDef d) => d.Need.Any(n => n.StartsWith("card:", StringComparison.Ordinal));
        static int Old(List<AccDef> met, int w) => Math.Min(75, Math.Min(w / 2 / 25 * 25, 25 * met.Count(d => d.Repeats && !IsCard(d))));
        // The new rules without the card: stunts (they depend on the deck's list, not on play).
        int NoCards(List<AccDef> met) => data.RepeatPay(new DuelReward { WinDp = Circuits.RepeatWinDp }, met.Where(d => d.Repeats && !IsCard(d)).Select(d => d.RepeatDp));

        var all = new List<(int pi, List<AccDef> met, int rematch, int first, int turns)>();
        foreach (var (pi, stats, turns) in results)
            if (stats != null) { var (met, rematch, first) = Score(stats); all.Add((pi, met, rematch, first, turns)); }
        int unfinished = results.Count(x => x.stats == null);

        void Line(string name, IReadOnlyList<(int pi, List<AccDef> met, int rematch, int first, int turns)> wins)
        {
            if (wins.Count == 0) { Console.WriteLine($"  {name,-38} no wins"); return; }
            double elig = wins.Average(w => w.met.Count(d => d.Repeats));
            double rem = wins.Average(w => w.rematch), fst = wins.Average(w => w.first);
            double oldRem = wins.Average(w => Old(w.met, Circuits.RepeatWinDp));
            double oldFst = wins.Average(w => Old(w.met, 800));
            double atLeastOne = wins.Count(w => w.met.Any(d => d.Repeats)) / (double)wins.Count;
            Console.WriteLine($"  {name,-38} {wins.Count,3} wins, {wins.Average(w => w.turns),4:0.0} turns: eligible met {elig:0.00}; "
                              + $"stunt DP a rematch win {rem,5:0.0} (old {oldRem:0.0}), a first win {fst,5:0.0} (old {oldFst:0.0}); at least one {atLeastOne:P0}");
        }
        Console.WriteLine($"\nPer pairing ({all.Count} wins; {unfinished} duels without a winner):");
        for (int pi = 0; pi < Pairings.Length; pi++) Line($"{Pairings[pi].a} vs {Pairings[pi].b}", all.Where(w => w.pi == pi).ToList());
        Line("ALL", all);

        Console.WriteLine("\nPer entry (share of wins meeting it; its repeat amount):");
        foreach (var d in duelDefs)
        {
            int n = all.Count(w => w.met.Contains(d));
            Console.WriteLine($"  {d.Id,-16} {(d.Repeats ? d.RepeatDp.ToString() : "none"),5}  {n,3} of {all.Count} ({n / (double)Math.Max(1, all.Count):P0})");
        }
        if (all.Count > 0)
        {
            double rem = all.Average(w => w.rematch), oldRem = all.Average(w => Old(w.met, Circuits.RepeatWinDp)), noCards = all.Average(w => NoCards(w.met));
            var hist = all.GroupBy(w => w.rematch).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}");
            Console.WriteLine($"\nA won rematch ({Circuits.RepeatWinDp} DP): stunts {rem:0.0} a win (old rules {oldRem:0.0}; +{rem - oldRem:0.0}; without the card stunts {noCards:0.0}); spread {string.Join(", ", hist)}");
            Console.WriteLine($"The rematch farm, stunts only: {rem * 6:N0} DP an hour at 6 wins, {rem * 12:N0} at 12 (old rules {oldRem * 6:N0} / {oldRem * 12:N0}); "
                              + $"with the win's {Circuits.RepeatWinDp}: {(Circuits.RepeatWinDp + rem) * 6:N0} / {(Circuits.RepeatWinDp + rem) * 12:N0}");
            double fst = all.Average(w => w.first);
            Console.WriteLine($"A won first win (800 DP, the cap out of the way): stunts {fst:0.0} a win; the most any win paid {all.Max(w => w.first)}");
        }
        return unfinished == jobs.Count ? 1 : 0;
    }
}
