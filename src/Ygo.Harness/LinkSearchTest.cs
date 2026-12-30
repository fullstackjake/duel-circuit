using System.Diagnostics;
using System.Globalization;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Protocol;
using Ygo.Engine.Scratch;

namespace Ygo.Harness;

/// <summary>
/// `--link-search-test [--boards N] [--duels N] [--mutant bitonly|extras|forget|errors|noload|early]` (JAK-132): Duel Circuit's Link material search
/// (LinkSearch.cs) answers exactly as the scripts' own, sooner. Must come first on the command line.
/// 1. Boards: random boards (monsters of one type, attribute, archetype or none; Link monsters; monsters that lend materials from
///    the hand) with every Link monster of the card data in the Extra Deck in turn: each summon condition, and each list of
///    materials offered while choosing, asked both ways. Some monsters pass for another type, attribute, name or Link Rating
///    (as Formud Skipper makes them), some must be used, and on some boards the special check raises script errors.
/// 2. The ticket's board: The Arrival Cyberse @Ignister over six monsters that can't make it: goals tried, not milliseconds.
/// 3. Duels: the same seeds played with the search off and on: same answers, same messages (so the same menus).
/// 4. Loading: the piece is in place in a real duel and in a scratch lane; one that can't load, or fails at any of its
///    statements, warns once, leaves the scripts' own search whole, and duels play on with the same answers.
/// The mutants break the search (rows 1 or 2 must fail): bitonly keys a failed set by its last card, extras skips the scripts'
/// search when a material comes from elsewhere, forget keeps nothing, errors trusts the failed sets after a script error,
/// noload ships a source that can't load, early replaces the search before the source has finished (row 4 must fail for both).
/// </summary>
internal static class LinkSearchTest
{
    // Lend themselves (or others) as Link materials from outside the field, or change what a material counts as.
    private static readonly uint[] Lenders = { 30114823, 61168637, 37119142, 2347477, 75130221, 64865, 16684346, 53782828, 77189532, 59185998 };
    private static readonly uint[] OnField = { 50366775, 67556500, 71818935, 4993187, 65351555, 12450071 };

    private const uint Arrival = 11738489, Stone = 43096270;
    private static readonly uint[] TicketBoard = { 60303688, 12571621, 11637481, 31588572, 9798352, 12450071 };

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string root, string[] args)
    {
        int Number(string flag, int otherwise) { int i = Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? int.Parse(args[i + 1], CultureInfo.InvariantCulture) : otherwise; }
        string mutant = Array.IndexOf(args, "--mutant") is var m && m >= 0 && m + 1 < args.Length ? args[m + 1] : "";
        if (mutant is not ("" or "bitonly" or "extras" or "forget" or "errors" or "noload" or "early")) { Console.WriteLine($"unknown --mutant {mutant}"); return 2; }
        int bad = 0;
        void Check(string what, bool pass) { Console.WriteLine($"  {(pass ? "ok  " : "FAIL")} {what}"); if (!pass) bad++; }

        if (mutant is not ("noload" or "early"))
        {
            Boards(cards, scripts, Number("--boards", 400), mutant, Check);
            Ticket(cards, scripts, mutant, Check);
        }
        Loading(cards, scripts, root, mutant, Check);
        if (mutant == "") Duels(cards, scripts, root, Number("--duels", 24), Check);
        Console.WriteLine(bad == 0 ? "link search: all ok" : $"link search: {bad} FAILED");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>The search as shipped, or broken on purpose; run over the scripts' own.</summary>
    private static string Source(string mutant)
    {
        string Swap(string from, string to)
        {
            if (!LinkSearch.Source.Contains(from, StringComparison.Ordinal)) throw new InvalidOperationException($"the mutant's line is gone: {from}");
            return LinkSearch.Source.Replace(from, to, StringComparison.Ordinal);
        }
        return mutant switch
        {
            "bitonly" => Swap("local set=before|bit", "local set=bit"),
            "extras" => Swap(" or #(mg-og)>0 then", " then"),
            "errors" => Swap("state.broken=true", "state.broken=false"),
            "forget" => Swap("state.failed[set]=true", "state.failed[set]=false"),
            "early" => Swap("local in_order=Link.CheckRecursive", "local in_order=Link.CheckRecursive Link.CheckRecursive=nil"),
            "noload" => LinkSearch.Source + "\nif",
            _ => LinkSearch.Source,
        };
    }

    /// <summary>The scripts as they are, with a second name kept for their own search before ours can touch it.</summary>
    private sealed class Marked : IScriptProvider
    {
        private readonly IScriptProvider _inner;
        public Marked(IScriptProvider inner) => _inner = inner;
        public byte[]? Load(string name)
        {
            var bytes = _inner.Load(name);
            return bytes == null || name != "utility.lua" ? bytes : bytes.Concat(Encoding.UTF8.GetBytes("\nlink_test_own=Link.CheckRecursive\n")).ToArray();
        }
    }

    // Which search a duel has: "ours", "own" (the scripts'), or what is wrong.
    private const string Which = @"
local kind='neither'
if not link_test_own then kind='unmarked'
elseif Link.CheckRecursive==link_test_own then kind='own'
elseif type(Link.CheckRecursive)=='function' and Link.CheckRecursiveInOrder==link_test_own then kind='ours' end
Debug.Message('which '..kind)";

    private static string Has(Duel duel)
    {
        string kind = "no answer";
        void Hear(string text, int type) { if (text.StartsWith("which ", StringComparison.Ordinal)) kind = text[6..]; }
        duel.Log += Hear;
        duel.RunLua("which", Which);
        duel.Log -= Hear;
        return kind;
    }

    private static void Loading(ICardDataProvider cards, IScriptProvider scripts, string root, string mutant, Action<string, bool> check)
    {
        Console.WriteLine("Loading: in place in every duel, and harmless when it can't be");
        var decks = LinkDecks(cards, root);
        var marked = new Marked(scripts);
        DuelRecipe Recipe() => new DuelRecipe { Cards = cards, Scripts = marked, Settings = new DuelSettings { Seed = 5 }, Deck0 = decks[0].Clone(), Deck1 = decks[1].Clone() };
        var source = Source(mutant);
        var warnings = new List<string>();
        void Warned(string text) => warnings.Add(text);
        ScratchPool.ResetWarnings();
        ScratchPool.Warning += Warned;
        try
        {
            if (mutant is "noload" or "early") LinkSearch.Forced = source;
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
                LinkSearch.Forced = bad;
                ScratchPool.ResetWarnings();
                warnings.Clear();
                using var first = Recipe().Create();
                using var second = Recipe().Create();
                var has = Has(first);
                if (has == "own") whole++; else other.Add(has);
                if (warnings.Count == 1 && warnings[0].Contains(LinkSearch.Name, StringComparison.Ordinal)) once++;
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
                LinkSearch.Forced = null;
                var own = Play(cards, scripts, a, b, 70 + g, planner: g == 0, search: false);
                LinkSearch.Forced = broken[g % 2 == 0 ? 0 : broken.Count - 1];
                ScratchPool.ResetWarnings();
                warnings.Clear();
                var with = Play(cards, scripts, a, b, 70 + g, planner: g == 0, search: true);
                told += warnings.Count;
                answers += with.Answers.Count;
                if (Same(own, with)) same++;
            }
            check($"{same} of {duels} duels with a broken source play as the scripts' own do ({answers} answers), {told} of them warning", same == duels && told == duels);
        }
        finally
        {
            ScratchPool.Warning -= Warned;
            LinkSearch.Forced = null;
            ScratchPool.ResetWarnings();
        }
    }

    private static bool Same(Played x, Played y) => x.Winner == y.Winner && x.Turns == y.Turns && x.Messages == y.Messages
        && x.Answers.Count == y.Answers.Count && x.Answers.Zip(y.Answers).All(p => p.First.SequenceEqual(p.Second));

    /// <summary>The built-in decks that Link Summon.</summary>
    private static List<Deck> LinkDecks(ICardDataProvider cards, string root) =>
        Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk").OrderBy(f => f, StringComparer.Ordinal).Select(Deck.LoadYdk)
            .Where(d => d.Main.Count >= 40 && d.Extra.Count(c => (cards.Get(c)?.Type & CardType.Link) != 0 && cards.Get(c) != null) >= 2).ToList();

    private static Duel Board(ICardDataProvider cards, IScriptProvider scripts, IEnumerable<PlacedCard> placed, string mutant, Action<string> say)
    {
        var filler = new Deck { Name = "filler" };
        while (filler.Main.Count < 40) filler.Main.Add(Stone);
        var recipe = new DuelRecipe
        {
            Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = 11, StartingHand = 0, FirstPlayer = 0 },
            Deck0 = filler, Deck1 = filler.Clone(),
        };
        recipe.Setup.AddRange(placed);
        var duel = recipe.Create();
        duel.Log += (text, _) => say(text);
        duel.Start();
        // To the first Main Phase menu.
        for (int i = 0; i < 200; i++)
        {
            var status = duel.Process();
            var messages = duel.GetMessages();
            if (messages.Any(x => x[0] == Msg.SelectIdleCmd)) break;
            if (status == DuelStatus.End) throw new InvalidOperationException("the board's duel ended before a menu");
            if (status == DuelStatus.Awaiting) duel.SetResponse(BitConverter.GetBytes(-1));
        }
        if (mutant != "" && !duel.RunLua("mutant", "Link.CheckRecursive=Link.CheckRecursiveInOrder " + Source(mutant)))
            throw new InvalidOperationException("the mutant didn't run");
        return duel;
    }

    // Every first call of a search is asked both ways, then materials are chosen one at a time the way Link.Target does, each
    // list compared. It runs inside a card callback: assumed properties last until the outermost one returns. rnd: a small
    // generator of its own (the duel's isn't touched).
    private const string Compare = @"
local ours,theirs=Link.CheckRecursive,Link.CheckRecursiveInOrder
local seed,errors=SEED,ERRORS
local function rnd(n) seed=(seed*1103515245+12345)&0x7fffffff return (seed>>8)%n+1 end
local asked,yes,lists,outside,wrong,depth,musts,assumed,raised=0,0,0,0,0,0,0,0,0
local walked
local function same(a,b) return #a==#b and #(a-b)==0 end
local function both(c,tp,sg,mg,lc,minc,maxc,f,specialchk,og,emt,filt)
	if depth>0 then return ours(c,tp,sg,mg,lc,minc,maxc,f,specialchk,og,emt,filt) end
	local check=specialchk
	if errors then
		local salt=rnd(1000)
		check=function(g,...)
			local sum=salt
			for tc in g:Iter() do sum=sum+tc:GetCardID()*7 end
			if sum%3==0 then raised=raised+1 error('on purpose') end
			return sum%5==0 and (not specialchk or specialchk(g,...))
		end
	end
	-- asked through a group, as the scripts do: the core turns an error into a no. Both start from their own copy of sg.
	local function ask(fn,cands,sg)
		local mine=sg:Clone()
		depth=depth+1
		Link.CheckRecursive=fn
		local r=cands:Filter(fn,sg,tp,mine,mg,lc,minc,maxc,f,check,og,emt,{})
		Link.CheckRecursive=both
		depth=depth-1
		return r,mine
	end
	local function compare(cands,sg)
		local a,left=ask(ours,cands,sg)
		local b,left2=ask(theirs,cands,sg)
		if not same(a,b) or not same(left,left2) then wrong=wrong+1 Debug.Message('wrong '..lc:GetCode()..' over '..#sg) end
		return b
	end
	local b=#compare(Group.FromCards(c),sg)>0
	asked=asked+1
	if b then yes=yes+1 end
	if #(mg-og)>0 then outside=outside+1 end
	if #sg>0 then musts=musts+1 end
	if (b or errors) and not walked then
		walked=true
		local got=Group.CreateGroup()
		got:Merge(sg)
		while #got<maxc do
			local y=compare(mg,got)
			lists=lists+1
			if #y==0 then break end
			local n,pick=rnd(#y),y:GetFirst()
			for i=2,n do pick=y:GetNext() end
			got:AddCard(pick)
		end
	end
	return b
end
local function run()
	local mine=Duel.GetMatchingGroup(Card.IsFaceup,0,LOCATION_MZONE,0,nil)
	if ASSUME then
		for tc in mine:Iter() do
			local k=rnd(6)
			if k==1 then tc:AssumeProperty(ASSUME_RACE,1<<(rnd(20)-1)) end
			if k==2 then tc:AssumeProperty(ASSUME_ATTRIBUTE,1<<(rnd(6)-1)) end
			if k==3 then tc:AssumeProperty(ASSUME_CODE,mine:GetFirst():GetCode()) end
			if k==4 and tc:IsLinkMonster() then tc:AssumeProperty(ASSUME_LINK,rnd(4)) end
			if k<4 then assumed=assumed+1 end
		end
	end
	for lc in Duel.GetFieldGroup(0,LOCATION_EXTRA,0):Iter() do
		local must
		if rnd(5)==1 then
			must=Group.CreateGroup()
			local n,tc=rnd(#mine),mine:GetFirst()
			for i=2,n do tc=mine:GetNext() end
			must:AddCard(tc)
		end
		for _,e in ipairs({lc:GetOwnEffects()}) do
			if e:GetCode()==EFFECT_SPSUMMON_PROC then walked=false e:GetCondition()(e,lc,must) end
		end
	end
	return false
end
Link.CheckRecursive=both
local done=false
Duel.GetFieldGroup(0,LOCATION_EXTRA,0):IsExists(function() if not done then done=true run() end return false end,1,nil)
Link.CheckRecursive=ours
Debug.Message('sum '..asked..' '..yes..' '..lists..' '..outside..' '..musts..' '..assumed..' '..raised..' '..wrong)
";

    private static void Boards(ICardDataProvider cards, IScriptProvider scripts, int boards, string mutant, Action<string, bool> check)
    {
        Console.WriteLine($"Boards: every Link monster's materials, {boards} random boards");
        bool Real(CardInfo c) => c.Alias == 0 && scripts.Load($"c{c.Code}.lua") != null;
        var links = cards.All.Where(c => (c.Type & CardType.Link) != 0 && (c.Type & CardType.Monster) != 0 && Real(c)
            && Encoding.UTF8.GetString(scripts.Load($"c{c.Code}.lua")!).Contains("Link.AddProcedure", StringComparison.Ordinal)).OrderBy(c => c.Code).ToList();
        var monsters = cards.All.Where(c => (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster && (c.Type & CardType.Token) == 0 && c.Level > 0 && Real(c)).OrderBy(c => c.Code).ToList();
        var rng = new Random(132);
        int asked = 0, yes = 0, lists = 0, outside = 0, musts = 0, assumed = 0, raised = 0, wrong = 0, reported = 0, next = 0, unexpected = 0;
        var seen = new HashSet<uint>();
        var problems = new List<string>();
        var sw = Stopwatch.StartNew();
        for (int b = 0; b < boards; b++)
        {
            var extra = Enumerable.Range(0, 15).Select(_ => links[next++ % links.Count]).ToList();
            foreach (var x in extra) seen.Add(x.Code);
            // Monsters that fit one of the fifteen: its archetype, its type, its attribute, or anything.
            var lead = extra[rng.Next(extra.Count)];
            Func<CardInfo, bool> theme = rng.Next(5) switch
            {
                0 when lead.Setcodes.Length > 0 => c => c.Setcodes.Any(s => lead.Setcodes.Any(t => (s & 0xfff) == (t & 0xfff))),
                1 => c => c.Race == lead.Race,
                2 => c => c.Attribute == lead.Attribute,
                3 => c => (c.Type & CardType.Effect) != 0,
                _ => _ => true,
            };
            var fits = monsters.Where(theme).ToList();
            if (fits.Count < 3) fits = monsters;
            int size = rng.Next(20) switch { 0 => 6, < 4 => 2, < 8 => 3, < 14 => 4, _ => 5 };
            var placed = new List<PlacedCard>();
            for (int i = 0; i < size; i++)
            {
                uint code = rng.Next(8) switch
                {
                    0 => links[rng.Next(links.Count)].Code,
                    1 => OnField[rng.Next(OnField.Length)],
                    2 when placed.Count > 0 => placed[rng.Next(placed.Count)].Code,   // two of a name: "different names" checks
                    _ => fits[rng.Next(fits.Count)].Code,
                };
                placed.Add(new PlacedCard(0, code, Location.MZone, (uint)i));
            }
            if (rng.Next(3) == 0 && size < 6)
                for (int i = 0, n = 1 + rng.Next(2); i < n; i++) placed.Add(new PlacedCard(0, Lenders[rng.Next(Lenders.Length)], Location.Hand));
            foreach (var x in extra) placed.Add(new PlacedCard(0, x.Code, Location.Extra, 0, Position.FaceDownDefense));
            string? trace = null;   // an error's stack trace is logged just before the error: held until we see which
            void Unexpected(string? text)
            {
                if (text == null) return;
                unexpected++;
                if (problems.Count < 5) problems.Add($"board {b}: {text}");
            }
            using var duel = Board(cards, scripts, placed, mutant, text =>
            {
                if (text.StartsWith("sum ", StringComparison.Ordinal))
                {
                    var n = text.Split(' ').Skip(1).Select(int.Parse).ToArray();
                    asked += n[0]; yes += n[1]; lists += n[2]; outside += n[3]; musts += n[4]; assumed += n[5]; raised += n[6]; wrong += n[7]; reported++;
                }
                else if (text.Contains("on purpose", StringComparison.Ordinal)) trace = null;
                else
                {
                    Unexpected(trace);
                    trace = null;
                    if (text.StartsWith("stack traceback", StringComparison.Ordinal)) trace = text; else Unexpected(text);
                }
            });
            var lua = Compare.Replace("SEED", (1000 + b).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("ERRORS", b % 8 == 7 ? "true" : "false", StringComparison.Ordinal).Replace("ASSUME then", b % 3 == 1 ? "true then" : "false then", StringComparison.Ordinal);
            if (!duel.RunLua("compare", lua)) Unexpected("the comparison didn't run");
            Unexpected(trace);
        }
        foreach (var p in problems) Console.WriteLine($"       {p}");
        check($"{asked} searches ({yes} yes, {asked - yes} no; {outside} with a material from outside the field) and {lists} lists of materials: {wrong} differ, {unexpected} script messages ({sw.Elapsed.TotalSeconds:F0}s)",
            wrong == 0 && unexpected == 0 && reported == boards && asked > 0);
        check($"they asked enough: {seen.Count} of {links.Count} Link monsters, yes and no both common, {musts} with a must-use monster, {assumed} assumed properties, {raised} script errors on purpose",
            seen.Count == Math.Min(links.Count, boards * 15) && yes > asked / 50 && asked - yes > asked / 50 && outside > 0 && lists > 0 && musts > 0 && assumed > 0 && raised > 0);
    }

    private static void Ticket(ICardDataProvider cards, IScriptProvider scripts, string mutant, Action<string, bool> check)
    {
        Console.WriteLine("The ticket's board: The Arrival Cyberse @Ignister over six monsters");
        var placed = TicketBoard.Select((code, i) => new PlacedCard(0, code, Location.MZone, (uint)i)).ToList();
        placed.Add(new PlacedCard(0, Arrival, Location.Extra, 0, Position.FaceDownDefense));
        string said = "";
        using var duel = Board(cards, scripts, placed, mutant, text => said = text);
        (int goals, bool can, double ms) Ask(bool inOrder)
        {
            said = "";
            var sw = Stopwatch.StartNew();
            duel.RunLua("goals", (inOrder ? "local ours=Link.CheckRecursive Link.CheckRecursive=Link.CheckRecursiveInOrder " : "local ours=Link.CheckRecursive ")
                + "local goals,goal=0,Link.CheckGoal Link.CheckGoal=function(...) goals=goals+1 return goal(...) end local r=false "
                + $"for lc in Duel.GetFieldGroup(0,LOCATION_EXTRA,0):Iter() do if lc:IsCode({Arrival}) then for _,e in ipairs({{lc:GetOwnEffects()}}) do if e:GetCode()==EFFECT_SPSUMMON_PROC then r=e:GetCondition()(e,lc) end end end end "
                + "Link.CheckGoal=goal Link.CheckRecursive=ours Debug.Message(goals..' '..tostring(r))");
            double ms = sw.Elapsed.TotalMilliseconds;
            var parts = said.Split(' ');
            return (parts.Length == 2 && int.TryParse(parts[0], out var n) ? n : -1, parts[^1] == "true", ms);
        }
        var theirs = Ask(inOrder: true);
        var ours = Ask(inOrder: false);
        check($"it can't be summoned, and says so after {ours.goals} material sets ({ours.ms:F1} ms) instead of {theirs.goals} orders ({theirs.ms:F1} ms)",
            !ours.can && !theirs.can && theirs.goals == 1956 && ours.goals is > 0 and <= 192);
    }

    private static void Duels(ICardDataProvider cards, IScriptProvider scripts, string root, int duels, Action<string, bool> check)
    {
        Console.WriteLine($"Duels: {duels} seeds with the search off and on");
        var decks = LinkDecks(cards, root);
        int same = 0, answers = 0, menus = 0;
        var differ = new List<string>();
        double off = 0, on = 0;
        for (int g = 0; g < duels; g++)
        {
            var rng = new Random(1320 + g);
            var (a, b) = (decks[rng.Next(decks.Count)], decks[rng.Next(decks.Count)]);
            bool planner = g % 4 == 0;
            var x = Play(cards, scripts, a, b, 1 + g, planner, search: false);
            var y = Play(cards, scripts, a, b, 1 + g, planner, search: true);
            answers += y.Answers.Count; menus += y.Menus; off += x.Ms; on += y.Ms;
            if (Same(x, y)) same++;
            else differ.Add($"seed {1 + g} {a.Name} vs {b.Name}");
        }
        check($"{same} of {duels} duels the same: winner, turns, every message and all {answers} answers ({menus} Main Phase menus; {off / 1000:F0}s off, {on / 1000:F0}s on)"
              + (differ.Count > 0 ? $"; differ: {string.Join(", ", differ)}" : ""), same == duels && duels > 0);
    }

    private sealed record Played(int Winner, int Turns, List<byte[]> Answers, ulong Messages, int Menus, double Ms);

    private static Played Play(ICardDataProvider cards, IScriptProvider scripts, Deck a, Deck b, int seed, bool planner, bool search)
    {
        bool was = LinkSearch.On;
        LinkSearch.On = search;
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
            ulong hash = 14695981039346656037;
            int menus = 0;
            runner.MessageReceived += context.Observe;
            runner.MessageReceived += message =>
            {
                if (message[0] == Msg.SelectIdleCmd) menus++;
                foreach (var x in message) hash = (hash ^ x) * 1099511628211;
                hash = (hash ^ 0x100) * 1099511628211;
            };
            var result = runner.Run(6000);
            return new Played(result.Winner, result.Turns, answers.Responses.ToList(), hash, menus, sw.Elapsed.TotalMilliseconds);
        }
        finally { LinkSearch.On = was; }
    }
}
