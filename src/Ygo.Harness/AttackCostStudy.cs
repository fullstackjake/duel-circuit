using System.Collections.Concurrent;
using System.Diagnostics;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Campaign;

namespace Ygo.Harness;

/// <summary>
/// `--attack-cost-study [--per-pair N] [--seed N] [--skill X] [--planner] [--trains] [--break name[,name]]` (JAK-124, JAK-185): the c2008 Time Capsule pools whose decks hold a monster with an
/// attack cost paid with our own cards (Hydra Viper, Panther Warrior, Insect Queen, Super Express Bullet Train, Mist Valley
/// Falcon, D.D. Assault Carrier, Alba System Dogmatikalamity) against every pool without one, both seats, fixed seeds. Each seat
/// is a character from personalities/ (their knobs, in turn) at `--skill` (0.7 unless given; no profile is under 0.9 since JAK-186), built as the game builds one
/// (DuelController's Character: no planner, the deck's playbook when the character knows its deck). Run it from the builds before
/// and after a bot change: the cost pools' win rate is the comparison. Prints how often a CPU called a cost attack off.
/// `--skill 1.0`: full strength, but still with no planner; `--planner`: skill 1.0 with the planner, as the game seats every CPU.
/// `--trains`: three Super Express Bullet Trains take the place of the last three Main Deck cards of each cost pool (its cost
/// takes two cards, and the vault rarely holds one). `--break`: play with a rule turned back (<see cref="CpuLoopBreaks"/>):
/// "atonce" is the bot before JAK-185.
/// </summary>
public static class AttackCostStudy
{
    private const uint BulletTrain = 52481437;
    private static readonly HashSet<uint> CostAttackers = new() { 37869028, 42035044, 91512835, 52481437, 82199284, 56790702, 93053159 };

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string root, string[] args)
    {
        int perPair = 2, seed = 124;
        double skill = 0.7;
        bool planner = args.Contains("--planner"), trains = args.Contains("--trains");
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--per-pair") perPair = int.Parse(args[i + 1]);
            if (args[i] == "--seed") seed = int.Parse(args[i + 1]);
            if (args[i] == "--skill") skill = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
            if (args[i] == "--break")
                foreach (var b in args[i + 1].Split(','))
                {
                    if (!CpuLoopBreaks.Names.Contains(b)) { Console.WriteLine($"--break: unknown rule {b} (known: {string.Join(", ", CpuLoopBreaks.Names)})"); return 2; }
                    CpuLoopBreaks.Set(b, true);
                }
        }
        if (planner) skill = Personality.FullSkill;
        var characters = Personality.LoadFolder(Path.Combine(root, "personalities")).Select(p => { p.Skill = skill; return p; }).OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
        var vault = CapsuleVault.Load(Path.Combine(root, "campaign", "capsule-vault", "c2008.txt"));
        var pools = vault.Pools.Where(p => !p.Disabled && p.Deck.Main.Count >= 40).ToList();
        var costs = pools.Where(p => p.Deck.Main.Any(CostAttackers.Contains)).ToList();
        var others = pools.Where(p => !p.Deck.Main.Any(CostAttackers.Contains)).ToList();
        var jobs = new List<(VaultPool cost, VaultPool other, bool costFirst, long seed)>();
        foreach (var c in costs)
            foreach (var o in others)
                for (int g = 0; g < perPair; g++)
                    for (int first = 0; first < 2; first++)
                        jobs.Add((c, o, first == 0, seed * 1_000_000L + c.Index * 10_000L + o.Index * 100L + g * 2 + first));
        Console.WriteLine($"--attack-cost-study: c2008, {costs.Count} cost pools ({string.Join(", ", costs.Select(c => c.Index))}) v {others.Count} others, "
                          + $"{perPair} per pair per seat order, {characters.Count} characters at skill {skill:0.0#} {(planner ? "with the planner" : "with no planner")} in turn{(trains ? ", three Bullet Trains in each cost pool" : "")}, seed {seed}: {jobs.Count} duels");
        Deck CostDeck(VaultPool pool)
        {
            var deck = pool.Deck.Clone();
            if (!trains) return deck;
            deck.Main.RemoveRange(deck.Main.Count - 3, 3);
            deck.Main.AddRange(new uint[] { BulletTrain, BulletTrain, BulletTrain });
            return deck;
        }
        var timer = Stopwatch.StartNew();
        var failures = new ConcurrentQueue<string>();
        var results = new ConcurrentDictionary<int, (int costWins, int otherWins, int draws, int calledOff, int errors, int turns)>();
        Parallel.ForEach(Enumerable.Range(0, jobs.Count), new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, k =>
        {
            var (cost, other, costFirst, s) = jobs[k];
            int winner = 2, calledOff = 0, errors = 0, turns = 0;
            try
            {
                var recipe = new DuelRecipe
                {
                    Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)s },
                    Deck0 = costFirst ? CostDeck(cost) : other.Deck, Deck1 = costFirst ? other.Deck : CostDeck(cost),
                };
                using var duel = recipe.Create();
                var context = new DuelContext(duel, cards);
                var answers = new ResponseLog();
                IDuelist Bot(int seat)
                {
                    // As DuelController.Character does for a character without the planner.
                    var style = characters[(k + seat) % characters.Count].Copy();
                    var deck = seat == 0 ? recipe.Deck0 : recipe.Deck1;
                    var book = style.PlansAhead || style.KnowsDeck ? Playbooks.ForDeck(deck) : null;
                    return new SmartDuelist(style.Name, (int)(s * 4 + seat), context,
                        line => { if (line.Contains("calls off the attack with", StringComparison.Ordinal) && line.Contains("doesn't pay its cost", StringComparison.Ordinal)) calledOff++; },
                        style, book, planner ? new TurnPlanner(recipe, answers, style, () => book) : null);
                }
                var runner = new DuelRunner(duel, Bot(0), Bot(1), answers);
                runner.MessageReceived += context.Observe;
                var result = runner.Run(6000);
                turns = result.Turns;
                int costSeat = costFirst ? 0 : 1;
                winner = result.Winner is 0 or 1 ? (result.Winner == costSeat ? 0 : 1) : 2;
            }
            catch (Exception ex) { errors = 1; failures.Enqueue($"duel {k} (pool {cost.Index} v {other.Index}, seed {s}): {ex.GetType().Name}: {ex.Message}"); }
            results[k] = (winner == 0 ? 1 : 0, winner == 1 ? 1 : 0, winner == 2 ? 1 : 0, calledOff, errors, turns);
        });
        var all = results.Values.ToList();
        int n = all.Count, cw = all.Sum(r => r.costWins), ow = all.Sum(r => r.otherWins), dr = all.Sum(r => r.draws);
        double p = (double)cw / Math.Max(1, n), se = Math.Sqrt(p * (1 - p) / Math.Max(1, n));
        Console.WriteLine($"  cost pools won {cw} of {n} ({100 * p:0.0}% +- {100 * se:0.0} se), lost {ow}, draws/unfinished {dr}, errors {all.Sum(r => r.errors)}, "
                          + $"avg {all.Average(r => (double)r.turns):0.0} turns; cost attacks called off {all.Sum(r => r.calledOff)} times in {all.Count(r => r.calledOff > 0)} duels ({timer.Elapsed:mm\\:ss})");
        foreach (var c in costs)
        {
            var mine = Enumerable.Range(0, jobs.Count).Where(k => jobs[k].cost == c).Select(k => results[k]).ToList();
            Console.WriteLine($"  pool {c.Index,2}: won {mine.Sum(r => r.costWins),3} of {mine.Count} ({100.0 * mine.Sum(r => r.costWins) / Math.Max(1, mine.Count):0.0}%), called off {mine.Sum(r => r.calledOff)}");
        }
        foreach (var f in failures.OrderBy(f => f, StringComparer.Ordinal)) Console.WriteLine("  error: " + f);
        // Per-duel outcomes in job order, so two builds' runs can be compared duel by duel.
        Console.WriteLine("  outcomes: " + string.Concat(Enumerable.Range(0, jobs.Count).Select(k => results[k].costWins == 1 ? 'W' : results[k].otherWins == 1 ? 'L' : 'D')));
        return 0;
    }
}
