namespace Ygo.Engine
{
    /// <summary>
    /// JAK-132: a faster search for the scripts' "can these monsters be Link Summoned with" question, with the same answers.
    /// proc_link.lua's Link.CheckRecursive tries the materials in every order (1,956 for 6 monsters, 300 ms of a menu for a
    /// Link-6 monster that can't be summoned), but whether a set of materials will do never depends on the order. This piece of
    /// Lua, run in every duel right after the shared scripts, keeps the sets that failed and doesn't try them again.
    /// Extra materials (from the hand, say) do have an order: their effects are asked as each card is added. With one among the
    /// materials the scripts' own search runs, unchanged.
    /// </summary>
    internal static class LinkSearch
    {
        /// <summary>False: the scripts' own search everywhere. Tests only (--link-search-test compares the two).</summary>
        public static bool On { get; set; } = true;

        public const string Name = "link_search.lua";

        /// <summary>Tests only (--link-search-test): run instead of <see cref="Source"/>; null: that.</summary>
        public static string? Forced { get; set; }

        /// <summary>
        /// Follows Link.CheckRecursive line by line; --link-search-test fails if a script update makes the two differ. Its last
        /// statement is the replacement itself: a source that fails anywhere before it leaves the scripts' own search in place.
        /// </summary>
        public const string Source = @"
if not (Link and Link.CheckRecursive and Link.CheckGoal) then error('the scripts have no Link.CheckRecursive or Link.CheckGoal') end
local in_order=Link.CheckRecursive
-- state: a bit for each card met, the set being tried, the sets that failed. size: how many cards sg should hold on entry.
-- The core catches a script error card by card and goes on, with the failing card left in sg: the sets on file no longer
-- match sg then, so the rest of that search goes without them, as the scripts' own does.
local function search(c,state,size,tp,sg,mg,lc,minc,maxc,f,specialchk,og)
	if #sg~=size then state.broken=true end
	if #sg>maxc then return false end
	local bit=state.bits[c]
	if not bit then
		bit=1<<state.count
		state.count=state.count+1
		state.bits[c]=bit
	end
	local before=state.set
	local set=before|bit
	if state.failed[set] and not state.broken then return false end
	sg:AddCard(c)
	state.set=set
	local res=Link.CheckGoal(tp,sg,lc,minc,f,specialchk,{})
		or (#sg<maxc and mg:IsExists(search,1,sg,state,size+1,tp,sg,mg,lc,minc,maxc,f,specialchk,og))
	if #sg~=size+1 then state.broken=true end
	state.set=before
	sg:RemoveCard(c)
	if not res then state.failed[set]=true end
	return res
end
local function check_recursive(c,tp,sg,mg,lc,minc,maxc,f,specialchk,og,emt,filt)
	if (filt and #filt>0) or #mg>60 or sg:IsContains(c) or not og:IsContains(c) or #(mg-og)>0 then
		return in_order(c,tp,sg,mg,lc,minc,maxc,f,specialchk,og,emt,filt)
	end
	return search(c,{bits={},count=0,set=0,failed={},broken=false},#sg,tp,sg,mg,lc,minc,maxc,f,specialchk,og)
end
Link.CheckRecursiveInOrder=in_order
Link.CheckRecursive=check_recursive
";
    }
}
