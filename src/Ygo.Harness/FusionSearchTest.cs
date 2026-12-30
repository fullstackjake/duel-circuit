using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.Protocol;

namespace Ygo.Harness;

/// <summary>
/// `--fusion-search-test [--boards N] [--rounds N] [--duels N] [--mutant bitonly|forget|errors|restrict|must|sweep|wide|noload|early]` (JAK-233):
/// Duel Circuit's Fusion material search (FusionSearch.cs) answers exactly as the scripts' own, sooner. Must come first on the
/// command line.
/// 1. Fusion monsters: every one of the card data, over random boards with monsters that fit it: can it be made with these, and
///    each list of materials offered while choosing, asked both ways. Some boards have a card that restricts the other materials,
///    materials that must be used, cards that pass for another, a card's extra check, or script errors.
/// 2. Fusion cards: every card that Fusion Summons, on boards made for it, its own question asked with its own material pool and
///    its own extra check; again every question both ways.
/// 3. The ticket's question: a four-material Lunalight that a group of twelve can't make: sets tried, not milliseconds.
///    And groups about and over 60 cards, which are left to the scripts' own search.
/// 4. Loading, and 5. duels, as --link-search-test (ScriptPiece.cs).
/// The mutants break the search (a row must fail): bitonly keys a failed set by its last card, forget keeps nothing, errors
/// trusts the failed sets after a script error, restrict ignores material restrictions, must forgets the cards that must be
/// used, sweep keeps the failed sets for the next question, wide takes on any number of cards, noload can't load, early replaces the search before the end.
/// </summary>
internal static class FusionSearchTest
{
    private const uint Filler = 55144522 /* a Spell: the Deck holds only the monsters put there */, LigerDancer = 54701958;
    private static readonly uint[] Substitutes = { 79109599, 53493204, 43722862, 73941492 };
    private static readonly string[] Mutants = { "", "bitonly", "forget", "errors", "restrict", "must", "sweep", "wide", "noload", "early" };

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string root, string[] args)
    {
        int Number(string flag, int otherwise) { int i = Array.IndexOf(args, flag); return i >= 0 && i + 1 < args.Length ? int.Parse(args[i + 1], CultureInfo.InvariantCulture) : otherwise; }
        string mutant = Array.IndexOf(args, "--mutant") is var m && m >= 0 && m + 1 < args.Length ? args[m + 1] : "";
        if (!Mutants.Contains(mutant)) { Console.WriteLine($"unknown --mutant {mutant}"); return 2; }
        int bad = 0;
        void Check(string what, bool pass) { Console.WriteLine($"  {(pass ? "ok  " : "FAIL")} {what}"); if (!pass) bad++; }

        if (mutant is not ("noload" or "early"))
        {
            var pool = new Pool(cards, scripts);
            Monsters(pool, Number("--boards", 500), mutant, Check);
            Cards(pool, Number("--rounds", 3), mutant, Check);
            Ticket(pool, mutant, Check);
            Wide(pool, mutant, Check);
        }
        ScriptPiece.Fusion.Loading(cards, scripts, FusionDecks(cards, root), Source(mutant), mutant is "noload" or "early", Check);
        if (mutant == "") Duels(cards, scripts, root, Number("--duels", 24), Check);
        Console.WriteLine(bad == 0 ? "fusion search: all ok" : $"fusion search: {bad} FAILED");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>The search as shipped, or broken on purpose; run over the scripts' own.</summary>
    private static string Source(string mutant)
    {
        string Swap(string from, string to)
        {
            if (!FusionSearch.Source.Contains(from, StringComparison.Ordinal)) throw new InvalidOperationException($"the mutant's line is gone: {from}");
            return FusionSearch.Source.Replace(from, to, StringComparison.Ordinal);
        }
        return mutant switch
        {
            "bitonly" => Swap("local set=before|bit_of(state,c)", "local set=bit_of(state,c)"),
            "forget" => Swap("state.failed[set]=true", "state.failed[set]=false"),
            "errors" => Swap("state.broken=true", "state.broken=false"),
            "restrict" => Swap(" or mg:IsExists(restricts,1,nil) or sg:IsExists(restricts,1,nil)", ""),
            "must" => Swap(" and sg:Includes(mustg)", ""),
            "sweep" => Swap("rawequal(groups.mg,mg) and rawequal(groups.sg,sg) and rawequal(groups.mustg,mustg) and rawequal(groups.fc,fc)", "state.size==#sg and state.total==#{...}"),
            "wide" => Swap("state.in_order=#mg+#sg>60 or ", "state.in_order="),
            "early" => Swap("local in_order=Fusion.SelectMix", "local in_order=Fusion.SelectMix Fusion.SelectMix=nil"),
            "noload" => FusionSearch.Source + "\nif",
            _ => FusionSearch.Source,
        };
    }

    /// <summary>The card data, and what each script names: codes, archetypes, types, attributes (to find monsters that fit).</summary>
    private sealed class Pool
    {
        public readonly ICardDataProvider Cards;
        public readonly IScriptProvider Scripts;
        public readonly List<CardInfo> Fusions, Makers, Materials;
        private readonly Dictionary<string, ulong> _constants = new();
        private readonly Dictionary<uint, List<CardInfo>[]> _fits = new();

        public Pool(ICardDataProvider cards, IScriptProvider scripts)
        {
            Cards = cards; Scripts = scripts;
            foreach (var file in new[] { "constant.lua", "archetype_setcode_constants.lua" })
                foreach (Match x in Regex.Matches(Text(file), @"^\s*(\w+)\s*=\s*(0x[0-9a-fA-F]+|\d+)", RegexOptions.Multiline))
                    _constants[x.Groups[1].Value] = x.Groups[2].Value.StartsWith("0x", StringComparison.Ordinal)
                        ? ulong.Parse(x.Groups[2].Value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture) : ulong.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture);
            var real = cards.All.Where(c => c.Alias == 0 && scripts.Load($"c{c.Code}.lua") != null).OrderBy(c => c.Code).ToList();
            Fusions = real.Where(c => (c.Type & CardType.Fusion) != 0 && Script(c.Code).Contains("Fusion.AddProc", StringComparison.Ordinal)).ToList();
            Makers = real.Where(c => Regex.IsMatch(Script(c.Code), @"Fusion\.(\w*SummonEff\w*|CheckAdditional)|CheckFusionMaterial|FusionSpell|aux\.\w*Fusion")).ToList();
            Materials = cards.All.Where(c => (c.Type & CardType.Monster) != 0 && (c.Type & CardType.Token) == 0 && c.Alias == 0).OrderBy(c => c.Code).ToList();
        }

        private string Text(string name) => scriptsText.TryGetValue(name, out var t) ? t : scriptsText[name] = Encoding.UTF8.GetString(Scripts.Load(name) ?? Array.Empty<byte>());
        private readonly Dictionary<string, string> scriptsText = new();
        public string Script(uint code) => Text($"c{code}.lua");

        /// <summary>Monsters that fit what a card's script names: [0] by name, [1] by archetype, [2] by type or attribute, [3] by kind (Gemini, Tuner...).</summary>
        public List<CardInfo>[] Fits(uint code)
        {
            if (_fits.TryGetValue(code, out var known)) return known;
            var text = Script(code);
            var proc = string.Join("\n", Regex.Matches(text, @"Fusion\.AddProc.*").Select(x => x.Value));
            if (!proc.Contains("s.", StringComparison.Ordinal) && proc != "") text = proc;
            var codes = Regex.Matches(text, @"\b\d{4,9}\b").Select(x => uint.Parse(x.Value, CultureInfo.InvariantCulture)).ToHashSet();
            var sets = new HashSet<ulong>(); ulong races = 0, attributes = 0, types = 0;
            foreach (Match x in Regex.Matches(text, @"\b(CARD|SET|RACE|ATTRIBUTE|TYPE)_\w+"))
                if (_constants.TryGetValue(x.Value, out var v))
                    switch (x.Groups[1].Value) { case "CARD": codes.Add((uint)v); break; case "SET": sets.Add(v); break; case "RACE": races |= v; break; case "TYPE": types |= v; break; default: attributes |= v; break; }
            codes.Remove(code);
            types &= ~(ulong)(CardType.Monster | CardType.Effect | CardType.Spell | CardType.Trap | CardType.Token);
            bool In(CardInfo c, ulong set) => c.Setcodes.Any(s => ((ulong)s & 0xfff) == (set & 0xfff) && ((ulong)s & set) == set);
            return _fits[code] = new[]
            {
                Materials.Where(c => codes.Contains(c.Code)).ToList(),
                Materials.Where(c => sets.Any(s => In(c, s))).ToList(),
                Materials.Where(c => ((ulong)c.Race & races) != 0 || ((ulong)c.Attribute & attributes) != 0).ToList(),
                Materials.Where(c => ((ulong)c.Type & types) != 0).ToList(),
            };
        }

        private readonly Dictionary<uint, List<CardInfo>> _mention = new();

        /// <summary>Monsters whose text names what a card names (their scripts share a CARD_ name).</summary>
        private List<CardInfo> Mentioning(uint code)
        {
            if (_mention.TryGetValue(code, out var known)) return known;
            var names = Regex.Matches(Script(code), @"\bCARD_\w+").Select(x => x.Value).Distinct().ToList();
            return _mention[code] = names.Count == 0 ? new List<CardInfo>() : Materials.Where(c => names.Any(n => Script(c.Code).Contains(n, StringComparison.Ordinal))).ToList();
        }

        public CardInfo Fitting(uint code, Random rng, bool wide = false)
        {
            if (wide && Mentioning(code) is { Count: > 0 } named) return named[rng.Next(named.Count)];
            var fits = Fits(code).Where(l => l.Count > 0).ToList();
            var list = fits.Count == 0 || rng.Next(10) == 0 ? Materials : fits[rng.Next(fits.Count)];
            return list[rng.Next(list.Count)];
        }
    }

    // Keeps every material question a Fusion card's script builds (Fusion.SummonEffTG), for the cards that ask it later, inside
    // an effect of their own.
    private sealed class Recorded : IScriptProvider
    {
        private readonly IScriptProvider _inner;
        public Recorded(IScriptProvider inner) => _inner = inner;
        public byte[]? Load(string name)
        {
            var bytes = _inner.Load(name);
            return bytes == null || name != "utility.lua" ? bytes : bytes.Concat(Encoding.UTF8.GetBytes(
                "\nfusion_test_made={} local make=Fusion.SummonEffTG Fusion.SummonEffTG=function(...) local f=make(...) fusion_test_made[#fusion_test_made+1]=f return f end\n")).ToArray();
        }
    }

    private static Duel Board(Pool pool, IEnumerable<PlacedCard> placed, string mutant, Action<string> say)
    {
        var filler = new Deck { Name = "filler" };
        while (filler.Main.Count < 40) filler.Main.Add(Filler);
        var recipe = new DuelRecipe
        {
            Cards = pool.Cards, Scripts = new Recorded(pool.Scripts), Settings = new DuelSettings { Seed = 11, StartingHand = 0, FirstPlayer = 0 },
            Deck0 = filler, Deck1 = filler.Clone(),
        };
        recipe.Setup.AddRange(placed);
        var duel = recipe.Create();
        duel.Start();
        for (int i = 0; i < 300; i++)   // to the first Main Phase menu
        {
            var status = duel.Process();
            if (duel.GetMessages().Any(x => x[0] == Msg.SelectIdleCmd)) break;
            if (status == DuelStatus.End) break;
            if (status == DuelStatus.Awaiting) duel.SetResponse(BitConverter.GetBytes(-1));
        }
        duel.Log += (text, _) => say(text);
        if (mutant != "" && !duel.RunLua("mutant", "Fusion.SelectMix=Fusion.SelectMixInOrder " + Source(mutant)))
            throw new InvalidOperationException("the mutant didn't run");
        return duel;
    }

    // Every question (one sweep of Fusion.SelectMix over a group) is asked both ways as a whole list, then materials are chosen
    // one at a time the way Fusion.OperationMix does, each list compared. A group too large for the scripts' own search is cut
    // down first, for both. It runs inside an effect's condition, as the game asks: the core has a reason player then (without one
    // some questions crash it), and assumed properties last until it returns.
    private const string Compare = @"
local ours,theirs=Fusion.SelectMix,Fusion.SelectMixInOrder
local seed,errors,maker=SEED,ERRORS,MAKER
local function rnd(n) seed=(seed*1103515245+12345)&0x7fffffff return (seed>>8)%n+1 end
local asked,yes,lists,musts,restricted,checks,raised,cut,wrong=0,0,0,0,0,0,0,0,0
local limits={40,22,12,8,7}
local function same(a,b) return #a==#b and #(a-b)==0 end
local function restricts(c) return c:IsHasEffect(EFFECT_FUSION_MAT_RESTRICTION) end
local both
local function compare(tp,mg,sg,mustg,fc,...)
	local more={...}
	local function ask(fn)
		local mine=sg:Clone()
		Fusion.SelectMix=fn
		local r=mg:Filter(fn,sg,tp,mg,mine,mustg,fc,table.unpack(more))
		Fusion.SelectMix=both
		return r,mine
	end
	local a,left=ask(ours)
	local b,left2=ask(theirs)
	if not same(a,b) or not same(left,left2) then wrong=wrong+1 Debug.Message('wrong '..fc:GetCode()..' over '..#sg..': '..#a..' for '..#b) end
	return b
end
local now,made={},{}
function both(c,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
	if not (rawequal(now.mg,mg) and rawequal(now.sg,sg)) then
		local funs={...}
		local few,limit=mg,limits[math.min(#funs,#limits)]
		if #mg>limit then
			few=mustg:Clone()
			local all={}
			for tc in mg:Iter() do all[#all+1]=tc end
			while #few<limit and #all>0 do few:AddCard(table.remove(all,rnd(#all))) end
			cut=cut+1
		end
		local check=Fusion.CheckAdditional
		if check then checks=checks+1 end
		if errors then
			local salt=rnd(1000)
			Fusion.CheckAdditional=function(tp,g,...)
				local sum=salt
				for tc in g:Iter() do sum=sum+tc:GetCardID()*7 end
				if sum%3==0 then raised=raised+1 error('on purpose') end
				return sum%5==0 and (not check or check(tp,g,...))
			end
			local first=funs[1]
			funs[1]=function(tc,...) if (tc:GetCardID()+salt)%11==0 then raised=raised+1 error('on purpose') end return first(tc,...) end
		end
		local y=compare(tp,few,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,table.unpack(funs))
		asked=asked+1
		if #y>0 then yes=yes+1 end
		if #mustg>0 then musts=musts+1 end
		if few:IsExists(restricts,1,nil) then restricted=restricted+1 end
		if not made[fc:GetOriginalCode()] or #y>0 then made[fc:GetOriginalCode()]=#y>0 and 2 or 1 end
		if #y>0 or errors then
			local got=mustg:Clone()
			while #got<#funs do
				local list=compare(tp,few,got,mustg-got,fc,sub,sub2,contact,sumtype,chkf,table.unpack(funs))
				lists=lists+1
				-- after a script error, go on with any card: what the failed sets say about a larger choice matters too
				if #list==0 and errors then list=few:Filter(function(tc) return not got:IsContains(tc) end,nil) end
				if #list==0 then break end
				local n,pick=rnd(#list),list:GetFirst()
				for i=2,n do pick=list:GetNext() end
				got:AddCard(pick)
			end
		end
		Fusion.CheckAdditional=check
		now={mg=mg,sg=sg,few=few,yes=y,all=rawequal(few,mg) and not errors}
	end
	if now.all then return now.yes:IsContains(c) end
	if errors then return false end
	Fusion.SelectMix=ours
	local r=ours(c,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
	Fusion.SelectMix=both
	return r
end
local function some(g)
	local n,tc=rnd(#g),g:GetFirst()
	for i=2,n do tc=g:GetNext() end
	return tc
end
local function monsters()
	local extra=Duel.GetFieldGroup(0,LOCATION_EXTRA,0)
	for fc in extra:Iter() do
		local k,g=rnd(6),nil
		if k==1 then g=Duel.GetFieldGroup(0,LOCATION_HAND|LOCATION_MZONE,0)
		elseif k==2 then g=Duel.GetFieldGroup(0,LOCATION_HAND|LOCATION_MZONE,LOCATION_MZONE)
		elseif k>3 then g=Duel.GetFieldGroup(0,LOCATION_HAND|LOCATION_MZONE|LOCATION_GRAVE|LOCATION_REMOVED,LOCATION_MZONE)
		else g=Duel.GetFieldGroup(0,LOCATION_HAND|LOCATION_MZONE|LOCATION_GRAVE|LOCATION_REMOVED|LOCATION_DECK,LOCATION_MZONE) end
		g=g:Filter(Card.IsMonster,fc)
		local chkf=({0,0,0,PLAYER_NONE,FUSPROC_NOTFUSION,FUSPROC_LISTEDMATS,PLAYER_NONE|FUSPROC_NOTFUSION})[rnd(7)]
		local salt=rnd(100)
		Fusion.CheckAdditional=({
			function(tp,sg) return sg:FilterCount(Card.IsLocation,nil,LOCATION_DECK|LOCATION_GRAVE)<=1 end,
			function(tp,sg) return sg:GetClassCount(Card.GetLocation)==#sg end,
			function(tp,sg) return sg:IsExists(function(tc) return (tc:GetCardID()+salt)%3==0 end,1,nil) end,
		})[rnd(6)]
		if rnd(10)==1 then Fusion.CheckExact=rnd(4) end
		if rnd(10)==1 then Fusion.CheckMin=rnd(4) end
		if rnd(10)==1 then Fusion.CheckMax=rnd(4) end
		local gc
		if #g>0 and rnd(4)==1 then
			gc=Group.FromCards(some(g))
			if rnd(3)==1 then gc:AddCard(some(g)) end
		end
		-- some want materials with a past (Summoned from the Extra Deck) or a high ATK: now and then any will do
		local from,above=Card.IsSummonLocation,Card.IsAttackAbove
		if rnd(4)==1 then Card.IsSummonLocation=aux.TRUE Card.IsAttackAbove=aux.TRUE end
		fc:CheckFusionMaterial(g,gc,chkf)
		Card.IsSummonLocation=from Card.IsAttackAbove=above
		Fusion.CheckAdditional=nil Fusion.CheckExact=nil Fusion.CheckMin=nil Fusion.CheckMax=nil
		for _,e in ipairs({fc:GetOwnEffects()}) do
			if e:GetCode()==EFFECT_SPSUMMON_PROC and e:GetCondition() then e:GetCondition()(e,fc) end
		end
	end
end
local function try(f,...)
	-- through a group, so an effect that can't be asked out of turn is only an error on the log
	local more={...}
	Group.FromCards(Duel.GetFieldGroup(0,LOCATION_DECK,0):GetFirst()):IsExists(function() f(table.unpack(more,1,9)) return false end,1,nil)
	Fusion.CheckAdditional=nil Fusion.CheckExact=nil Fusion.CheckMin=nil Fusion.CheckMax=nil Fusion.ExtraGroup=nil
end
local function cards()
	local x=Duel.GetMatchingGroup(function(c) return c:GetOriginalCode()==maker end,0,LOCATION_ALL,0,nil):GetFirst()
	if not x then return end
	local es={x:GetOwnEffects()}
	local none=Group.CreateGroup()
	local many=#fusion_test_made   -- asking one may build more
	for i=1,many do if es[1] then try(fusion_test_made[i],es[1],0,none,0,0,es[1],0,0,0) end end
	for _,e in ipairs(es) do
		if e:GetType()&(EFFECT_TYPE_ACTIVATE|EFFECT_TYPE_IGNITION|EFFECT_TYPE_QUICK_O|EFFECT_TYPE_QUICK_F|EFFECT_TYPE_TRIGGER_O|EFFECT_TYPE_TRIGGER_F)~=0 then
			if e:GetTarget() then try(e:GetTarget(),e,0,none,0,0,e,0,0,0) end
			if e:GetCondition() then try(e:GetCondition(),e,0,none,0,0,e,0,0) end
		end
	end
end
local field=Duel.GetFieldGroup(0,LOCATION_HAND|LOCATION_MZONE|LOCATION_GRAVE,LOCATION_MZONE):Filter(Card.IsMonster,nil)
if RESTRICT and #field>0 then
	for i=1,rnd(2) do
		local tc,salt=some(field),rnd(100)
		local e=Effect.CreateEffect(tc)
		e:SetType(EFFECT_TYPE_SINGLE)
		e:SetProperty(EFFECT_FLAG_CANNOT_DISABLE+EFFECT_FLAG_UNCOPYABLE)
		e:SetCode(EFFECT_FUSION_MAT_RESTRICTION)
		e:SetValue(function(e,c) return (c:GetCardID()+salt)%3~=0 end)
		tc:RegisterEffect(e)
	end
end
local done=false
local asker=Duel.GetFieldGroup(0,LOCATION_DECK,0):Filter(Card.IsCode,nil,FILLER):GetFirst()
local e=Effect.CreateEffect(asker)
e:SetType(EFFECT_TYPE_IGNITION)
e:SetRange(LOCATION_DECK)
e:SetCondition(function()
	if done then return false end
	done=true
	if ASSUME then
		for tc in field:Iter() do
			local k=rnd(6)
			if k==1 then tc:AssumeProperty(ASSUME_RACE,1<<(rnd(20)-1)) end
			if k==2 then tc:AssumeProperty(ASSUME_ATTRIBUTE,1<<(rnd(6)-1)) end
			if k==3 then tc:AssumeProperty(ASSUME_CODE,some(field):GetCode()) end
		end
	end
	Fusion.SelectMix=both
	if maker==0 then monsters() else cards() end
	return false
end)
asker:RegisterEffect(e)
e:IsActivatable(0,true,true)
Fusion.SelectMix=ours
if not done then Debug.Message('locked') end   -- a card forbids activating effects: nothing was asked
for code,k in pairs(made) do Debug.Message('made '..code..' '..k) end
Debug.Message('sum '..asked..' '..yes..' '..lists..' '..musts..' '..restricted..' '..checks..' '..raised..' '..cut..' '..wrong)
";

    private sealed class Tally
    {
        public readonly int[] Sum = new int[9];
        public readonly HashSet<uint> Asked = new(), Made = new();
        public readonly List<string> Problems = new();
        public readonly List<string> Said = new();
        public int Reported, Unexpected, Locked, Broken;
        public int Questions => Sum[0];
        public int Wrong => Sum[8];
        public override string ToString() => $"{Sum[0]} questions ({Sum[1]} yes, {Sum[0] - Sum[1]} no) and {Sum[2]} lists of materials: {Wrong} differ";
    }

    /// <summary>Asks one board; true if it finished. The questions it asked are added to the tally.</summary>
    private static int Ask(Pool pool, Tally tally, List<PlacedCard> placed, string mutant, string name, int seed, uint maker, bool errors, bool restrict, bool assume)
    {
        int before = tally.Questions;
        string? trace = null;   // an error's stack trace is logged just before the error: held until we see which
        void Unexpected(string? text) { if (text == null) return; tally.Unexpected++; if (text.StartsWith("[string \"compare\"]", StringComparison.Ordinal)) tally.Broken++; if (tally.Said.Count < 400) tally.Said.Add($"{name}: {text}"); }
        using var duel = Board(pool, placed, mutant, text =>
        {
            var part = text.Split(' ');
            if (part[0] == "sum") { for (int i = 0; i < 9; i++) tally.Sum[i] += int.Parse(part[i + 1], CultureInfo.InvariantCulture); tally.Reported++; }
            else if (part[0] == "made") { var code = uint.Parse(part[1], CultureInfo.InvariantCulture); tally.Asked.Add(code); if (part[2] == "2") tally.Made.Add(code); }
            else if (text == "locked") tally.Locked++;
            else if (part[0] == "wrong") { if (tally.Problems.Count < 5) tally.Problems.Add($"{name}: {text}"); }
            else if (text.Contains("on purpose", StringComparison.Ordinal)) trace = null;
            else
            {
                Unexpected(trace);
                trace = null;
                if (text.StartsWith("stack traceback", StringComparison.Ordinal)) trace = text; else Unexpected(text);
            }
        });
        duel.RunLua("compare", Compare.Replace("SEED", seed.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal).Replace("ERRORS", errors ? "true" : "false", StringComparison.Ordinal)
            .Replace("FILLER", Filler.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal).Replace("MAKER", maker.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal).Replace("if RESTRICT", restrict ? "if true" : "if false", StringComparison.Ordinal)
            .Replace("if ASSUME", assume ? "if true" : "if false", StringComparison.Ordinal));
        Unexpected(trace);
        return tally.Questions - before;
    }

    /// <summary>Monsters over the hand, both fields, the Graveyard, the banished cards and the Deck.</summary>
    private static List<PlacedCard> Spread(Pool pool, Random rng, List<CardInfo> leads, int count, bool wide = false)
    {
        var placed = new List<PlacedCard>();
        uint mine = 0, theirs = 0;
        for (int i = 0; i < count; i++)
        {
            uint code = rng.Next(12) switch
            {
                0 => Substitutes[rng.Next(Substitutes.Length)],
                1 when placed.Count > 0 => placed[rng.Next(placed.Count)].Code,   // two of a name: "different names" checks
                _ => pool.Fitting(leads[i % leads.Count].Code, rng, wide).Code,
            };
            int where = rng.Next(10);
            if (where < 3 && mine < 4) placed.Add(new PlacedCard(0, code, Location.MZone, mine++));
            else if (where == 3 && theirs < 3) placed.Add(new PlacedCard(1, code, Location.MZone, theirs++));
            else if (where == 4) placed.Add(new PlacedCard(0, code, Location.Grave));
            else if (where == 5) placed.Add(new PlacedCard(0, code, Location.Deck, 0, Position.FaceDownDefense));
            else if (where == 6 && rng.Next(3) == 0) placed.Add(new PlacedCard(0, code, Location.Removed));
            else placed.Add(new PlacedCard(0, code, Location.Hand));
        }
        // An Extra Deck monster can't be in the hand or Deck: those go to the field or Graveyard.
        foreach (var p in placed)
            if (p.Location is Location.Hand or Location.Deck && pool.Cards.Get(p.Code)!.IsExtraDeckMonster) { p.Location = Location.Grave; p.Position = Position.FaceUpAttack; }
        return placed;
    }

    private static void Monsters(Pool pool, int boards, string mutant, Action<string, bool> check)
    {
        Console.WriteLine($"Fusion monsters: all {pool.Fusions.Count}, {boards} random boards");
        var rng = new Random(233);
        var tally = new Tally();
        var sw = Stopwatch.StartNew();
        int next = 0, assumed = 0, ran = boards + 4000;
        var alone = new Dictionary<uint, int>();
        // Those of the "1 or more" procedures keep the scripts' own search and never come here.
        var mix = pool.Fusions.Where(f => !Regex.IsMatch(pool.Script(f.Code), @"Fusion\.AddProc(MixRep|MixRepUnfix)\b")).ToList();
        for (int b = 0; b < boards + 4000; b++)
        {
            // Past the random boards: one by one, those that haven't asked anything yet (no material turned up).
            var left = b < boards ? null : mix.FirstOrDefault(f => !tally.Asked.Contains(f.Code) && alone.GetValueOrDefault(f.Code) < 60);
            if (b >= boards && left == null) { ran = b; break; }
            if (left != null) alone[left.Code] = alone.GetValueOrDefault(left.Code) + 1;
            var extra = left != null ? new List<CardInfo> { left } : Enumerable.Range(0, 5).Select(_ => pool.Fusions[next++ % pool.Fusions.Count]).ToList();
            var placed = Spread(pool, rng, extra, 9 + rng.Next(8), wide: left != null && alone[left.Code] > 10);
            foreach (var x in extra) placed.Add(new PlacedCard(0, x.Code, Location.Extra, 0, Position.FaceDownDefense));
            bool assume = b % 4 == 1;
            if (assume) assumed++;
            Ask(pool, tally, placed, mutant, $"board {b}", 1000 + b, 0, errors: b % 4 == 3, restrict: b % 6 == 2, assume);
        }
        foreach (var p in tally.Problems) Console.WriteLine($"       {p}");
        if (mutant == "") foreach (var p in tally.Said.Take(5)) Console.WriteLine($"       {p[..Math.Min(p.Length, 300)]}");
        check($"{tally}, {tally.Unexpected} script messages, {tally.Locked} boards where no effect can be activated ({sw.Elapsed.TotalSeconds:F0}s)", tally.Wrong == 0 && tally.Unexpected == 0 && tally.Reported == ran && tally.Locked * 50 < ran);
        var missed = mix.Where(f => !tally.Asked.Contains(f.Code)).ToList();
        check($"they asked enough ({ran - boards} boards more for those left): {mix.Count - missed.Count} of {mix.Count} Fusion monsters with fixed materials ({mix.Count(f => tally.Made.Contains(f.Code))} of them could be made at least once; "
              + $"{pool.Fusions.Count - mix.Count} more have \"1 or more\" materials), {tally.Sum[3]} with materials that must be used, {tally.Sum[4]} with a restricting card, {tally.Sum[5]} with an extra check, "
              + $"{assumed} boards with assumed properties, {tally.Sum[6]} script errors on purpose; {tally.Sum[7]} groups cut down",
            missed.Count == 0 && tally.Sum[1] > 200 && tally.Sum[3] > 50 && tally.Sum[4] > 50 && tally.Sum[5] > 200 && tally.Sum[6] > 500);
        if (missed.Count > 0) Console.WriteLine("       not asked: " + string.Join(", ", missed.Take(20).Select(f => $"{f.Code} {f.Name}")));
    }

    private static void Cards(Pool pool, int rounds, string mutant, Action<string, bool> check)
    {
        Console.WriteLine($"Fusion cards: {pool.Makers.Count}, up to {rounds} boards made for each");
        var rng = new Random(2330);
        var tally = new Tally();
        var sw = Stopwatch.StartNew();
        var silent = new List<CardInfo>();
        int withYes = 0, ran = 0;
        foreach (var maker in pool.Makers)
        {
            int asked = 0, yes = tally.Sum[1];
            var named = pool.Fits(maker.Code).SelectMany(l => l).Where(c => (c.Type & CardType.Fusion) != 0).ToList();
            for (int r = 0; r < rounds + 25 && (r < rounds || asked == 0); r++)   // a few more boards for a card that hasn't asked yet
            {
                var extra = Enumerable.Range(0, 8).Select(i => i < 6 && named.Count > 0 ? named[rng.Next(named.Count)] : pool.Fusions[rng.Next(pool.Fusions.Count)]).Where(c => c.Code != maker.Code).ToList();
                var placed = Spread(pool, rng, extra.Take(3).Concat(new[] { maker }).ToList(), 10 + rng.Next(6));
                foreach (var x in extra) placed.Add(new PlacedCard(0, x.Code, Location.Extra, 0, Position.FaceDownDefense));
                bool monster = (maker.Type & CardType.Monster) != 0;
                placed.RemoveAll(p => p.Team == 0 && p.Location == Location.MZone && p.Sequence == 3);
                placed.Add(monster ? new PlacedCard(0, maker.Code, Location.MZone, 3) : new PlacedCard(0, maker.Code, r % 2 == 0 ? Location.SZone : Location.Hand, r % 2 == 0 ? 2u : 0));
                var one = Stopwatch.StartNew();
                ran++;
                asked += Ask(pool, tally, placed, mutant, $"{maker.Code} {maker.Name}", 5000 + r, maker.Code, errors: r == 1, restrict: r == 2, assume: false);
                if (one.Elapsed.TotalSeconds > 5) Console.WriteLine($"       slow: {maker.Code} {maker.Name}, board {r}: {one.Elapsed.TotalSeconds:F0}s");
            }
            if (asked == 0) silent.Add(maker);
            if (tally.Sum[1] > yes) withYes++;
        }
        foreach (var p in tally.Problems) Console.WriteLine($"       {p}");
        check($"{tally} ({sw.Elapsed.TotalSeconds:F0}s; {tally.Unexpected} messages from effects asked out of turn, {tally.Broken} from the comparison itself)", tally.Wrong == 0 && tally.Broken == 0 && tally.Reported == ran);
        check($"they asked enough: {pool.Makers.Count - silent.Count} of {pool.Makers.Count} cards asked something ({withYes} could make something), {tally.Asked.Count} Fusion monsters, {tally.Sum[5]} questions with a card's own check",
            silent.Count <= pool.Makers.Count / 10 && tally.Sum[5] > 100);
        if (mutant == "") Console.WriteLine($"       asked nothing: {string.Join(", ", silent.Select(c => $"{c.Code} {c.Name}"))}");
    }

    private static void Ticket(Pool pool, string mutant, Action<string, bool> check)
    {
        Console.WriteLine("The ticket's question: Lunalight Liger Dancer from twelve Lunalight monsters in the Deck, one of them at most");
        var lunalights = pool.Fits(LigerDancer)[1].Where(c => !c.IsExtraDeckMonster).Take(11).ToList();
        var placed = lunalights.Select(c => new PlacedCard(0, c.Code, Location.Deck, 0, Position.FaceDownDefense)).ToList();
        foreach (var c in pool.Fits(LigerDancer)[0]) placed.Add(new PlacedCard(0, c.Code, Location.Grave));
        placed.Add(new PlacedCard(0, LigerDancer, Location.Extra, 0, Position.FaceDownDefense));
        string said = "";
        using var duel = Board(pool, placed, mutant, text => said = text);
        (int sets, int cards, bool can, double ms) Asked(bool inOrder)
        {
            said = "";
            var sw = Stopwatch.StartNew();
            duel.RunLua("goals", (inOrder ? "local ours=Fusion.SelectMix Fusion.SelectMix=Fusion.SelectMixInOrder " : "local ours=Fusion.SelectMix ")
                + "local goals,goal=0,Fusion.CheckMixGoal Fusion.CheckMixGoal=function(...) goals=goals+1 return goal(...) end "
                + "Fusion.CheckAdditional=function(tp,sg) return sg:FilterCount(Card.IsLocation,nil,LOCATION_DECK)<=1 end "
                + "local g=Duel.GetMatchingGroup(Card.IsSetCard,0,LOCATION_DECK|LOCATION_GRAVE,0,nil,SET_LUNALIGHT) "
                + "local fc=Duel.GetFieldGroup(0,LOCATION_EXTRA,0):GetFirst() local r=fc:CheckFusionMaterial(g,nil,0) "
                + "Fusion.CheckAdditional=nil Fusion.CheckMixGoal=goal Fusion.SelectMix=ours Debug.Message(goals..' '..#g..' '..tostring(r))");
            double ms = sw.Elapsed.TotalMilliseconds;
            var parts = said.Split(' ');
            return parts.Length == 3 && int.TryParse(parts[0], out var n) ? (n, int.Parse(parts[1], CultureInfo.InvariantCulture), parts[2] == "true", ms) : (-1, 0, false, ms);
        }
        var theirs = Asked(inOrder: true);
        var ours = Asked(inOrder: false);
        check($"it can't be made, and says so after {ours.sets} material sets ({ours.ms:F1} ms) instead of {theirs.sets} orders ({theirs.ms:F1} ms), from {ours.cards} cards",
            !ours.can && !theirs.can && ours.cards == 12 && theirs.sets == 12 * 11 * 10 * 9 && ours.sets == 12 * 11 * 10 * 9 / 24);
    }

    /// <summary>Two materials out of many cards, only the last three of which will do: a set is a bit per card, and there are 64.</summary>
    private static void Wide(Pool pool, string mutant, Action<string, bool> check)
    {
        var placed = Enumerable.Range(0, 40).Select(_ => new PlacedCard(0, Filler, Location.Deck, 0, Position.FaceDownDefense)).ToList();
        placed.Add(new PlacedCard(0, LigerDancer, Location.Extra, 0, Position.FaceDownDefense));
        string said = "";
        using var duel = Board(pool, placed, mutant, text => said = text);
        duel.RunLua("wide", @"
local out={}
for _,size in ipairs({59,60,61,64,70}) do
	local mg,all=Group.CreateGroup(),Duel.GetFieldGroup(0,LOCATION_DECK,0)
	for tc in all:Iter() do if #mg<size then mg:AddCard(tc) end end
	local last,i={},0
	for tc in mg:Iter() do i=i+1 if i>size-3 then last[tc]=true end end
	Fusion.CheckAdditional=function(tp,sg) return not sg:IsExists(function(tc) return not last[tc] end,1,nil) end
	local fc=Duel.GetFieldGroup(0,LOCATION_EXTRA,0):GetFirst()
	local function ask(fn)
		local was=Fusion.SelectMix
		Fusion.SelectMix=fn
		local r=mg:Filter(fn,nil,0,mg,Group.CreateGroup(),Group.CreateGroup(),fc,false,false,false,MATERIAL_FUSION,PLAYER_NONE,aux.TRUE,aux.TRUE)
		Fusion.SelectMix=was
		return #r
	end
	out[#out+1]=#mg..':'..ask(Fusion.SelectMix)..'/'..ask(Fusion.SelectMixInOrder)
end
Fusion.CheckAdditional=nil
Debug.Message(table.concat(out,' '))");
        check($"large groups, of which three cards will do (cards:ours/the scripts'): {said}", said == "59:3/3 60:3/3 61:3/3 64:3/3 70:3/3");
    }

    /// <summary>The built-in decks that Fusion Summon.</summary>
    private static List<Deck> FusionDecks(ICardDataProvider cards, string root) =>
        Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).Select(Deck.LoadYdk)
            .Where(d => d.Main.Count >= 40 && d.Extra.Count(c => (cards.Get(c)?.Type & CardType.Fusion) != 0 && cards.Get(c) != null) >= 4).ToList();

    private static void Duels(ICardDataProvider cards, IScriptProvider scripts, string root, int duels, Action<string, bool> check)
    {
        var decks = FusionDecks(cards, root);
        Console.WriteLine($"Duels: {duels} seeds with the search off and on, {decks.Count} Fusion decks");
        int same = 0, answers = 0, menus = 0;
        var differ = new List<string>();
        double off = 0, on = 0;
        for (int g = 0; g < duels; g++)
        {
            var (a, b) = (decks[g % decks.Count], decks[(g * 7 + 3) % decks.Count]);
            bool planner = g % 4 == 0;
            var x = ScriptPiece.Fusion.Play(cards, scripts, a, b, 1 + g, planner, search: false);
            var y = ScriptPiece.Fusion.Play(cards, scripts, a, b, 1 + g, planner, search: true);
            answers += y.Answers.Count; menus += y.Menus; off += x.Ms; on += y.Ms;
            if (ScriptPiece.Same(x, y)) same++;
            else differ.Add($"seed {1 + g} {a.Name} vs {b.Name}");
        }
        check($"{same} of {duels} duels the same: winner, turns, every message and all {answers} answers ({menus} Main Phase menus; {off / 1000:F0}s off, {on / 1000:F0}s on)"
              + (differ.Count > 0 ? $"; differ: {string.Join(", ", differ)}" : ""), same == duels && duels > 0);
    }
}
