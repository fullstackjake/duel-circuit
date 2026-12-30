using System.Diagnostics;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Protocol;
using Ygo.Engine.Scratch;

namespace Ygo.Harness;

/// <summary>
/// What --link-search-test and --fusion-search-test share: one of our Lua replacements for a slow function of the shared
/// scripts, how it loads (and what happens when it can't), and duels played with it off and on.
/// </summary>
internal sealed class ScriptPiece
{
    public string Name = "";
    /// <summary>The scripts' function it replaces, e.g. "Link.CheckRecursive"; the old one is kept as that + "InOrder".</summary>
    public string Function = "";
    public Action<string?> Force = _ => { };
    public Action<bool> Turn = _ => { };

    public static readonly ScriptPiece Link = new() { Name = LinkSearch.Name, Function = "Link.CheckRecursive", Force = x => LinkSearch.Forced = x, Turn = x => LinkSearch.On = x };
    public static readonly ScriptPiece Fusion = new() { Name = FusionSearch.Name, Function = "Fusion.SelectMix", Force = x => FusionSearch.Forced = x, Turn = x => FusionSearch.On = x };

    /// <summary>The scripts as they are, with a second name kept for their own search before ours can touch it.</summary>
    private sealed class Marked : IScriptProvider
    {
        private readonly IScriptProvider _inner;
        private readonly string _function;
        public Marked(IScriptProvider inner, string function) { _inner = inner; _function = function; }
        public byte[]? Load(string name)
        {
            var bytes = _inner.Load(name);
            return bytes == null || name != "utility.lua" ? bytes : bytes.Concat(Encoding.UTF8.GetBytes($"\npiece_test_own={_function}\n")).ToArray();
        }
    }

    // Which search a duel has: "ours", "own" (the scripts'), or what is wrong.
    private const string Which = @"
local kind='neither'
if not piece_test_own then kind='unmarked'
elseif FUNCTION==piece_test_own then kind='own'
elseif type(FUNCTION)=='function' and FUNCTIONInOrder==piece_test_own then kind='ours' end
Debug.Message('which '..kind)";

    private string Has(Duel duel)
    {
        string kind = "no answer";
        void Hear(string text, int type) { if (text.StartsWith("which ", StringComparison.Ordinal)) kind = text[6..]; }
        duel.Log += Hear;
        duel.RunLua("which", Which.Replace("FUNCTION", Function, StringComparison.Ordinal));
        duel.Log -= Hear;
        return kind;
    }

    public void Loading(ICardDataProvider cards, IScriptProvider scripts, List<Deck> decks, string source, bool shipBroken, Action<string, bool> check)
    {
        Console.WriteLine("Loading: in place in every duel, and harmless when it can't be");
        var marked = new Marked(scripts, Function);
        DuelRecipe Recipe() => new DuelRecipe { Cards = cards, Scripts = marked, Settings = new DuelSettings { Seed = 5 }, Deck0 = decks[0].Clone(), Deck1 = decks[1].Clone() };
        var warnings = new List<string>();
        void Warned(string text) => warnings.Add(text);
        ScratchPool.ResetWarnings();
        ScratchPool.Warning += Warned;
        try
        {
            if (shipBroken) Force(source);
            using (var duel = Recipe().Create()) { var has = Has(duel); check($"a real duel has our search ({has})", has == "ours"); }
            if (Duel.SnapshotSupported)
                using (var lane = Recipe().Create(arena: true)) { var has = Has(lane); check($"a scratch lane has our search ({has})", has == "ours"); }
            else Console.WriteLine("       (this core has no scratch lanes)");
            check($"nothing was warned about ({string.Join("; ", warnings)})", warnings.Count == 0);

            // Broken sources: one that isn't Lua, and one that fails before each line outside a function, the last two included.
            var lines = source.Split('\n').ToList();
            var tops = Enumerable.Range(0, lines.Count).Where(i => lines[i].Length > 0 && !char.IsWhiteSpace(lines[i][0]) && !lines[i].StartsWith("end", StringComparison.Ordinal)
                && !lines[i].StartsWith("--", StringComparison.Ordinal)).ToList();
            var broken = new List<string> { source + "\nif" };
            foreach (int i in tops) broken.Add(string.Join("\n", lines.Take(i).Append("error('cut')").Concat(lines.Skip(i))));
            int whole = 0, once = 0;
            var other = new List<string>();
            foreach (var bad in broken)
            {
                Force(bad);
                ScratchPool.ResetWarnings();
                warnings.Clear();
                using var first = Recipe().Create();
                using var second = Recipe().Create();
                var has = Has(first);
                if (has == "own") whole++; else other.Add(has);
                if (warnings.Count == 1 && warnings[0].Contains(Name, StringComparison.Ordinal)) once++;
            }
            check($"{whole} of {broken.Count} broken sources (unreadable, or failing at one of {tops.Count} statements) leave the scripts' own search whole{(other.Count > 0 ? ": " + string.Join(", ", other) : "")}",
                whole == broken.Count && tops.Count >= 6);
            check($"{once} of {broken.Count} warn exactly once over two duels ({(warnings.Count > 0 ? warnings[0] : "nothing")})", once == broken.Count);

            // Said before anyone listens, a warning isn't lost.
            ScratchPool.ResetWarnings();
            ScratchPool.Warning -= Warned;
            warnings.Clear();
            using (Recipe().Create()) { }
            ScratchPool.Warning += Warned;
            using (Recipe().Create()) { }
            check($"a first duel made before anyone listens doesn't use the warning up ({warnings.Count} heard)", warnings.Count == 1);

            // Nor does a listener that throws stop the duel.
            static void Throws(string text) => throw new InvalidOperationException("the listener broke");
            ScratchPool.ResetWarnings();
            ScratchPool.Warning += Throws;
            string stopped = "";
            try { using var duel = Recipe().Create(); stopped = Has(duel) == "own" ? "" : "not the scripts' own search"; }
            catch (InvalidOperationException e) { stopped = e.Message; }
            finally { ScratchPool.Warning -= Throws; }
            check($"a listener that throws doesn't stop the duel ({(stopped == "" ? "made" : stopped)})", stopped == "");

            int same = 0, answers = 0, told = 0;
            const int duels = 6;
            for (int g = 0; g < duels; g++)
            {
                var (a, b) = (decks[(g * 5) % decks.Count], decks[(g * 5 + 2) % decks.Count]);
                Force(null);
                var own = Play(cards, scripts, a, b, 70 + g, planner: g == 0, search: false);
                Force(broken[g % 2 == 0 ? 0 : broken.Count - 1]);
                ScratchPool.ResetWarnings();
                warnings.Clear();
                var with = Play(cards, scripts, a, b, 70 + g, planner: g == 0, search: true);
                told += warnings.Count;
                answers += with.Answers.Count;
                if (Same(own, with)) same++;
                else
                {
                    int at = own.Answers.Zip(with.Answers).TakeWhile(p => p.First.SequenceEqual(p.Second)).Count();
                    Console.WriteLine($"       duel {g} {a.Name} vs {b.Name}, planner {g == 0}: winner {own.Winner}/{with.Winner}, turns {own.Turns}/{with.Turns}, answers {own.Answers.Count}/{with.Answers.Count}, first other answer {at}, {own.Ms:F0}/{with.Ms:F0} ms");
                }
            }
            check($"{same} of {duels} duels with a broken source play as the scripts' own do ({answers} answers), {told} of them warning", same == duels && told == duels);
        }
        finally
        {
            ScratchPool.Warning -= Warned;
            Force(null);
            ScratchPool.ResetWarnings();
        }
    }

    public static bool Same(Played x, Played y) => x.Winner == y.Winner && x.Turns == y.Turns && x.Messages == y.Messages
        && x.Answers.Count == y.Answers.Count && x.Answers.Zip(y.Answers).All(p => p.First.SequenceEqual(p.Second));

    public sealed record Played(int Winner, int Turns, List<byte[]> Answers, ulong Messages, int Menus, double Ms);

    public Played Play(ICardDataProvider cards, IScriptProvider scripts, Deck a, Deck b, int seed, bool planner, bool search)
    {
        Turn(search);
        try
        {
            var sw = Stopwatch.StartNew();
            var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)seed }, Deck0 = a.Clone(), Deck1 = b.Clone() };
            using var duel = recipe.Create();
            var context = new DuelContext(duel, cards);
            var answers = new ResponseLog();
            IDuelist Bot(int seat, Deck deck)
            {
                var style = new Personality { Name = $"p{seat}", Skill = 1.0 };
                Playbook? Book() => Playbooks.ForDeck(deck);
                return new SmartDuelist(style.Name, seed * 2 + seat, context, null, style, Book(), planner ? new TurnPlanner(recipe, answers, style, Book) : null);
            }
            var runner = new DuelRunner(duel, Bot(0, a), Bot(1, b), answers);
            ulong hash = 14695981039346656037, hints = 0;
            int menus = 0;
            runner.MessageReceived += context.Observe;
            runner.MessageReceived += message =>
            {
                if (message[0] == Msg.SelectIdleCmd) menus++;
                // The core walks a card's effects by address when they reset (card::reset) or its hand is shuffled, so the hint
                // texts it drops together can swap between two runs: hints in a row count as a bag, whatever their order.
                ulong one = 14695981039346656037;
                foreach (var x in message) one = (one ^ x) * 1099511628211;
                if (message[0] == Msg.CardHint) { hints += one; return; }
                hash = (hash ^ hints) * 1099511628211;
                hash = (hash ^ one) * 1099511628211;
                hints = 0;
            };
            var result = runner.Run(6000);
            return new Played(result.Winner, result.Turns, answers.Responses.ToList(), hash ^ hints, menus, sw.Elapsed.TotalMilliseconds);
        }
        finally { Turn(true); }
    }
}
