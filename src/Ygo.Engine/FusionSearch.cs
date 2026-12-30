namespace Ygo.Engine
{
    /// <summary>
    /// JAK-233: a faster search for the scripts' "can this be Fusion Summoned with these cards" question, with the same answers.
    /// proc_fusion.lua's Fusion.SelectMix tries the materials in every order (93,024 for four materials out of twenty, over 2 s
    /// of a menu for Lunalight Fusion), but whether a set of materials will do never depends on the order: only full sets are
    /// judged, and Fusion.CheckMix tries every order inside each. This piece of Lua, run in every duel right after the shared
    /// scripts, keeps the sets that failed and doesn't try them again.
    /// Left to the scripts' own search: a group with a card that restricts the other materials (Harmonizing Magician), over 60
    /// cards, and the "1 or more" procedures (SelectMixRep, SelectMixRepUnfix), which judge sets half built.
    /// </summary>
    internal static class FusionSearch
    {
        /// <summary>False: the scripts' own search everywhere. Tests only (--fusion-search-test compares the two).</summary>
        public static bool On { get; set; } = true;

        public const string Name = "fusion_search.lua";

        /// <summary>Tests only (--fusion-search-test): run instead of <see cref="Source"/>; null: that.</summary>
        public static string? Forced { get; set; }

        /// <summary>
        /// Follows Fusion.SelectMix line by line; --fusion-search-test fails if a script update makes the two differ. Its last
        /// statement is the replacement itself: a source that fails anywhere before it leaves the scripts' own search in place.
        /// </summary>
        public const string Source = @"
if not (Fusion and Fusion.SelectMix and Fusion.CheckMixGoal) then error('the scripts have no Fusion.SelectMix or Fusion.CheckMixGoal') end
local in_order=Fusion.SelectMix
-- A sweep: one question (one mg, sg and mustg, made for it by the scripts) asked of each first card in turn. The sets that
-- failed are kept for the whole sweep and no longer. The groups are held weakly: a new one can't pass for one that is gone.
local sweep
local groups=setmetatable({},{__mode='v'})
local function restricts(c) return c:IsHasEffect(EFFECT_FUSION_MAT_RESTRICTION) end
local function bit_of(state,c)
	local bit=state.bits[c]
	if not bit then
		bit=1<<state.count
		state.count=state.count+1
		state.bits[c]=bit
	end
	return bit
end
-- state: a bit for each card met, the set being tried, the sets that failed. size: how many cards sg should hold on entry.
-- The core catches a script error card by card and goes on, with the failing card left in sg: the sets on file no longer
-- match sg then, so the rest of that sweep goes without them, as the scripts' own does.
local function search(c,state,size,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
	if #sg~=size then state.broken=true end
	local before=state.set
	local set=before|bit_of(state,c)
	if state.failed[set] and not state.broken then return false end
	sg:AddCard(c)
	state.set=set
	local res
	if #sg<state.total then
		res=mg:IsExists(search,1,sg,state,size+1,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
	else
		res=Fusion.CheckMixGoal(tp,sg,fc,sub,sub2,contact,sumtype,chkf,...) and sg:Includes(mustg)
	end
	if #sg~=size+1 then state.broken=true end
	state.set=before
	sg:RemoveCard(c)
	if not res then state.failed[set]=true end
	return res
end
local function select_mix(c,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
	local state=sweep
	if not (state and rawequal(groups.mg,mg) and rawequal(groups.sg,sg) and rawequal(groups.mustg,mustg) and rawequal(groups.fc,fc)) then
		state={bits={},count=0,set=0,failed={},broken=false,size=#sg,total=#{...}}
		state.in_order=#mg+#sg>60 or mg:IsExists(restricts,1,nil) or sg:IsExists(restricts,1,nil)
		if not state.in_order then
			for tc in aux.Next(sg) do state.set=state.set|bit_of(state,tc) end
		end
		groups.mg,groups.sg,groups.mustg,groups.fc=mg,sg,mustg,fc
		sweep=state
	end
	if state.in_order or state.broken or #sg~=state.size or sg:IsContains(c) or not mg:IsContains(c) then
		return in_order(c,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
	end
	local total,must=state.total,#mustg
	if must>total then return false end
	if Fusion.CheckExact and (Fusion.CheckExact~=total or must>Fusion.CheckExact) then return false end
	if Fusion.CheckMax and (Fusion.CheckMax<total or must>Fusion.CheckMax) then return false end
	if Fusion.CheckMin and Fusion.CheckMin>total then return false end
	return search(c,state,state.size,tp,mg,sg,mustg,fc,sub,sub2,contact,sumtype,chkf,...)
end
Fusion.SelectMixInOrder=in_order
Fusion.SelectMix=select_mix
";
    }
}
