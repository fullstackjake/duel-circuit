#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-albumcheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;): the Album (docs/dev/ALBUM-SPEC-2026-11-29.md, JAK-39,
    /// Part U; ALBUM-UI-2026-11-29.md). Through a test keyboard: the header's Album button (and New game gone from it), Gus's
    /// first-open scene once, B, the New chip; one pocket per card and Every copy's one per copy; each sort's order (Theme with
    /// dividers, a two-archetype card under both); the filters (rarity, type, state OR'd, archetype, set, search); the page
    /// turn with reduced motion off (a leaf, 27 pocket objects, a key during a turn finishes it) and on (instant); the panel's
    /// every version and Related cards; a set's count against the shop row's; Every rarity counting only that set's printing;
    /// a ghost's name and where-to-get with no card text; sealed sets and sealed theme pockets showing nothing; the COMPLETE
    /// stamp landing once; the Appraisal's #1; the shop's Open in Album and its clickable count; New game in the Menu (its
    /// confirm only); and that the Album changed no DP and no copy. Screenshots of every tab and mode, each under the text
    /// rule; with no pictures, the face audit.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator AlbumCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"album check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", Report);
                yield return null;
            }
            IEnumerator ShotNow(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
            }
            yield return new WaitForSecondsRealtime(1.5f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mods") < 0)
            {
                Report("needs -mods <empty folder> (it saves a campaign there)", false);
                Application.Quit();
                yield break;
            }
            Debug.Log($"album check: window {Screen.width}x{Screen.height}");
            var keys = InputSystem.AddDevice<Keyboard>("AlbumCheckKeys");
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");
            var album = _album;

            // ==== A campaign ==============================================================================================
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            var printings = _campaign.Printings!;
            CardCopy Add(uint code, Rarity rarity, int grade, int paid, int slab = 0, string set = "", CopySource source = CopySource.Pack)
            {
                var prefix = set.Length > 0 ? PrintingIndex.SetPrefix(set) : "";
                var printed = prefix.Length > 0 && printings.Sets.TryGetValue(prefix, out var si) && si.Date.Length >= 7 ? si.Date.Substring(0, 7) : "2002-03";
                var copy = new CardCopy
                {
                    Code = code, Rarity = rarity, Grade = grade, Slab = slab, Floor = slab, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++,
                    Source = source, Paid = paid, Set = set, Printed = printed,
                };
                c.Insert(copy);
                return copy;
            }
            Printing? PrintingOf(uint code, string? prefix = null) =>
                printings.Of(code, _cardPack!.Get(code)?.Alias ?? 0).Where(p => prefix == null || string.Equals(PrintingIndex.SetPrefix(p.SetCode), prefix, StringComparison.OrdinalIgnoreCase))
                    .Select(p => (Printing?)p).FirstOrDefault();

            // ==== The header: Album between Recipe Book and Locker, New game gone; the first open plays Gus's scene ============
            _campaignScreen.Open();
            yield return Frames(3);
            var nav = _campaignScreen.DebugNavLabels.Select(Plain).ToList();
            int recipes = nav.FindIndex(n => n.StartsWith("Recipe Book")), albumAt = nav.FindIndex(n => n.StartsWith("Album")), locker = nav.FindIndex(n => n.StartsWith("Locker"));
            Report($"the campaign header has Album between Recipe Book and Locker and no New game ({string.Join(" | ", nav)})",
                albumAt > recipes && albumAt < locker && recipes >= 0 && !nav.Any(n => n.Contains("New game")));
            var wallet = _campaignScreen.DebugLongWallet();
            Report($"the wallet still fits with the Album button (widest {wallet.widest:0} of {wallet.room:0} at {wallet.size})", wallet.widest <= wallet.room + 0.5f);
            _campaignScreen.Open();
            yield return Frames(2);
            var albumButton = transform.Find("CampaignCanvas")?.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "AlbumButton");
            Report("the Album button is on the campaign screen", albumButton != null && albumButton.gameObject.activeInHierarchy);
            albumButton?.onClick.Invoke();
            yield return Frames(3);
            bool scene = _storyScreen.IsOpen && _storyScreen.DebugText.Contains("Albums are for keeping");
            yield return Shot("first-open-scene");
            for (int i = 0; i < 20 && _storyScreen.IsOpen; i++) { _storyScreen.DebugAdvance(); yield return Frames(2); }
            if (_storyScreen.IsOpen) _storyScreen.DebugFinish();
            yield return Frames(4);
            Report($"the first open plays Gus's scene (\"{_storyScreen.DebugText}\": {scene}), then the Album opens on Cards with his tip (\"{album.DebugStatus}\")",
                scene && album.IsOpen && album.DebugTab == AlbumScreen.Tab.Cards && album.DebugStatus.Contains("turn the pages") && profile.AlbumOpened && profile.Seen.Contains("album-gift"));
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report("Esc closes the Album, back to the campaign screen", !album.IsOpen && _campaignScreen.IsOpen);
            albumButton?.onClick.Invoke();
            yield return Frames(3);
            Report("the second open plays no scene", album.IsOpen && !_storyScreen.IsOpen);
            yield return Press(Key.Escape);
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            Report("B on the campaign screen opens the Album", album.IsOpen);
            yield return Press(Key.Escape);
            yield return Frames(2);

            // ==== The test copies (new since that visit) ==================================================================
            uint dmg = 38033121, dm = 46986414;
            if (_cardPack!.Get(dmg) == null || _cardPack.Get(dm) == null) { Report("Dark Magician Girl and Dark Magician are in the card data", false); Application.Quit(); yield break; }
            var dmgPrint = PrintingOf(dmg);
            Add(dmg, dmgPrint?.Rarity ?? Rarity.UltraRare, 9, 300, set: dmgPrint?.SetCode ?? "");
            Add(dmg, Rarity.SecretRare, 10, 400, slab: 10, set: dmgPrint?.SetCode ?? "");
            Add(dmg, Rarity.Common, 5, 20);
            var dmPrint = PrintingOf(dm);
            Add(dm, dmPrint?.Rarity ?? Rarity.UltraRare, 8, 300, set: dmPrint?.SetCode ?? "");
            Add(dm, Rarity.UltraRare, 6, 300);
            // Shown, not Grade: a Raw 10 and a Raw 9 read Mint like a Grade 9 slab, and a slab goes first at equal Shown.
            var spare = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && !c.Owns(k.Code) && k.Code != dmg && k.Code != dm)
                .Select(k => k.Code).Take(3).ToList();
            var raw10 = Add(spare[0], Rarity.Common, 10, 20);
            var raw9 = Add(spare[1], Rarity.Common, 9, 20);
            var slab9 = Add(spare[2], Rarity.Common, 9, 20, slab: 9);
            // Twelve rarities owned (the Appraisal's rarity bars run on past eight).
            uint mst = 5318639;
            foreach (var r in new[] { Rarity.ShortPrint, Rarity.StarfoilRare, Rarity.MosaicRare, Rarity.GoldRare, Rarity.PlatinumRare })
                Add(mst, r, 6, 20);
            // A prize piece: Odile's #1.
            var prize = Add(89631139, Rarity.GhostRare, 10, 2000, slab: 10, set: PrintingOf(89631139)?.SetCode ?? "");
            _campaign.Save();
            var index0 = _campaign.BuildAlbum(null, null).index!;
            // A small open set to complete (Gus's stamp), another to count Every rarity in, a sealed one to own a card of.
            var openSets = index0.Sets.Where(s => !s.Sealed && s.Total > 0).ToList();
            var complete = openSets.Where(s => s.Total <= 80).OrderBy(s => s.Total - s.Owned).FirstOrDefault();
            var sealedOwned = index0.Sets.FirstOrDefault(s => s.Sealed && s.Total > 0 && s.Slots.Count > 0);
            if (complete == null || sealedOwned == null) { Report($"an open set to complete ({complete?.Set.Info.Code}) and a sealed set ({sealedOwned?.Set.Info.Code})", false); Application.Quit(); yield break; }
            foreach (var pair in complete.Set.Pool)
                foreach (var code in pair.Value.Distinct())
                    if (!c.Owns(code)) Add(code, pair.Key, 8, 20, set: PrintingOf(code, complete.Set.Info.Code)?.SetCode ?? "");
            string grants = _campaign.CheckSets();
            var sealedCard = sealedOwned.Set.Pool.SelectMany(p => p.Value).First(code => !c.Owns(code));
            Add(sealedCard, Rarity.Common, 7, 20, set: PrintingOf(sealedCard, sealedOwned.Set.Info.Code)?.SetCode ?? "");
            var every = openSets.Where(s => s.Set.Info.Code != complete.Set.Info.Code && s.Set.Pool.Count > 0).Select(s =>
            {
                foreach (var pair in s.Set.Pool.OrderBy(p => p.Key))
                    foreach (var code in pair.Value)
                        if (!c.CopiesOf(code).Any(x => x.Rarity == pair.Key && PrintingIndex.SetPrefix(x.Set) == s.Set.Info.Code) && PrintingOf(code, s.Set.Info.Code) != null)
                            return (set: s, code, rarity: pair.Key);
                return (set: (SetChecklist?)null, code: 0u, rarity: Rarity.Common);
            }).FirstOrDefault(x => x.set != null);
            if (every.set == null) { Report("a set with a card at a rarity you hold no printing of", false); Application.Quit(); yield break; }
            Add(every.code, every.rarity, 8, 50, set: "TST-001"); // that card at that rarity, printed elsewhere: Every rarity ignores it
            _campaign.Save();
            Report($"the setup: {c.Distinct} cards, {c.Total} copies; {complete.Set.Info.Code} completed ({grants}: SetsDone {profile.SetsDone.ContainsKey(complete.Set.Info.Code)}); a card of sealed {sealedOwned.Set.Info.Code}; Every rarity in {every.set.Set.Info.Code}",
                profile.SetsDone.ContainsKey(complete.Set.Info.Code));
            int dpBefore = profile.Dp;
            var spentBefore = profile.DpSpent.Values.Sum();
            List<int> Ids() => c.All.Select(x => x.Id).OrderBy(x => x).ToList();
            var idsBefore = Ids();

            // ==== Cards: one pocket per card, Every copy, the New chip ======================================================
            _campaignScreen.Open();
            yield return Frames(2);
            int news = c.All.Where(x => x.Id > profile.AlbumLastSeen).Select(x => x.Code).Distinct().Count();
            var buttonLabel = Plain(_campaignScreen.DebugAlbumButton.label);
            Report($"the header button counts the new cards (\"{buttonLabel}\")", buttonLabel == $"Album ({news})");
            yield return Press(Key.B);
            yield return Frames(4);
            Report($"the New chip: \"{album.DebugNewChip}\" ({news} cards with a copy newer than the last visit)", news > 0 && album.DebugNewChip == $"{news} new since last time");
            List<(string kind, uint code, int copy, string theme)> Cards() => album.DebugPockets.Where(p => p.kind == "Card").ToList();
            var cards = Cards();
            Report($"one pocket per card: {cards.Count} pockets, {cards.Select(p => p.code).Distinct().Count()} cards, the collection's {c.Distinct}",
                cards.Count == c.Distinct && cards.Select(p => p.code).Distinct().Count() == c.Distinct && album.DebugPockets.Count == c.Distinct);
            Report($"the header: \"{album.DebugHeader}\"", album.DebugHeader.StartsWith($"{c.Distinct:N0} cards · {c.Total:N0} copies"));
            yield return Shot("cards-pages");
            yield return FaceAudit(Report, "the Album's pages", ScreenRoot("AlbumCanvas"), Math.Min(18, cards.Count));
            yield return Press(Key.C);
            yield return Frames(2);
            var copies = Cards();
            Report($"Every copy (C): {copies.Count} pockets, the collection's {c.Total} copies, each once; status \"{album.DebugStatus}\"",
                album.DebugQuery.EveryCopy && copies.Count == c.Total && copies.Select(p => p.copy).Distinct().Count() == c.Total && album.DebugStatus.StartsWith("Every copy:"));
            yield return Shot("cards-every-copy");
            yield return Press(Key.C);
            yield return Frames(2);
            Report("C again: one pocket per card", !album.DebugQuery.EveryCopy && Cards().Count == c.Distinct);

            // ==== Sorts ===================================================================================================
            var idx = album.DebugIndex!;
            var entries = idx.Pockets(new AlbumQuery()).ToDictionary(e => e.Code);
            string Name(uint code) => _cardPack.Get(code)?.Name ?? "";
            bool Sorted<T>(List<T> keys, Comparison<T> cmp) { for (int i = 1; i < keys.Count; i++) if (cmp(keys[i - 1], keys[i]) > 0) return false; return true; }
            CardCopy FaceOf((string kind, uint code, int copy, string theme) p) => c.All.First(x => x.Id == p.copy);
            var setOrder = Cards().Select(p => p.code).ToList();
            Report($"the default sort is Set number (\"{album.DebugSummary}\")", album.DebugQuery.Sort == AlbumSort.SetNumber && album.DebugSummary.Contains("Set number, oldest first"));
            yield return Press(Key.S);
            var byName = Cards();
            Report($"the summary and status keep \"A to Z\" (\"{album.DebugSummary}\", \"{album.DebugStatus}\")", album.DebugSummary.Contains("Name, A to Z") && album.DebugStatus == "Sorted by Name, A to Z.");
            Report($"S: Name, A to Z ({Name(byName.First().code)} … {Name(byName.Last().code)})", album.DebugQuery.Sort == AlbumSort.Name
                && Sorted(byName.Select(p => Name(p.code)).ToList(), (a, b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase)) && !byName.Select(p => p.code).SequenceEqual(setOrder));
            yield return Press(Key.S);
            var byRarity = Cards();
            Report($"S: Rarity, rarest first (by price: {FaceOf(byRarity.First()).Rarity} … {FaceOf(byRarity.Last()).Rarity})", album.DebugQuery.Sort == AlbumSort.Rarity
                && Sorted(byRarity.Select(p => Pricing.Unit(FaceOf(p).Rarity)).ToList(), (a, b) => b.CompareTo(a)));
            yield return Press(Key.S);
            var byCondition = Cards();
            int atSlab9 = byCondition.FindIndex(p => p.copy == slab9.Id), atRaw10 = byCondition.FindIndex(p => p.copy == raw10.Id), atRaw9 = byCondition.FindIndex(p => p.copy == raw9.Id);
            Report($"S: Condition, best first (Shown, never the true grade: {FaceOf(byCondition.First()).Shown} … {FaceOf(byCondition.Last()).Shown}); the Grade 9 slab #{atSlab9} before the Raw 10 #{atRaw10} and Raw 9 #{atRaw9}",
                album.DebugQuery.Sort == AlbumSort.Condition && Sorted(byCondition.Select(p => FaceOf(p).Shown).ToList(), (a, b) => b.CompareTo(a))
                && atSlab9 >= 0 && atRaw10 > atSlab9 && atRaw9 > atSlab9);
            yield return Press(Key.S);
            var byValue = Cards();
            Report($"S: Value, highest first ({c.Value(FaceOf(byValue.First())):N0} … {c.Value(FaceOf(byValue.Last())):N0} DP)", album.DebugQuery.Sort == AlbumSort.Value
                && Sorted(byValue.Select(p => c.Value(FaceOf(p))).ToList(), (a, b) => b.CompareTo(a)) && byValue.First().code == prize.Code);
            yield return Shot("sort-value");
            yield return Press(Key.R);
            var lowest = Cards();
            Report($"R: Value, lowest first (\"{album.DebugStatus}\")", album.DebugQuery.Descending && Sorted(lowest.Select(p => c.Value(FaceOf(p))).ToList(), (a, b) => a.CompareTo(b))
                && album.DebugStatus.Contains("lowest first"));
            yield return Press(Key.R);
            yield return Press(Key.S);
            var byNewest = Cards();
            Report("S: Newest, newest first (copy id)", album.DebugQuery.Sort == AlbumSort.Newest && Sorted(byNewest.Select(p => p.copy).ToList(), (a, b) => b.CompareTo(a)));
            yield return Press(Key.S);
            var themed = album.DebugPockets;
            var dividers = themed.Where(p => p.kind == "Divider").ToList();
            var dmgThemes = new List<string>();
            for (int i = 0; i < themed.Count; i++)
                if (themed[i].kind == "Card" && themed[i].code == dmg)
                {
                    for (int j = i; j >= 0; j--) if (themed[j].kind == "Divider") { dmgThemes.Add(themed[j].theme); break; }
                }
            Report($"S: Theme: {dividers.Count} divider pockets, \"No archetype\" last ({dividers.LastOrDefault().theme}); Dark Magician Girl under {string.Join(" and ", dmgThemes)}",
                album.DebugQuery.Sort == AlbumSort.Theme && dividers.Count >= 2 && themed[0].kind == "Divider" && dividers.Last().theme == AlbumIndex.NoArchetype
                && dmgThemes.Distinct().Count() >= 2 && dmgThemes.Contains("Dark Magician"));
            yield return Shot("cards-theme");
            int noneAt = themed.FindIndex(p => p.kind == "Divider" && p.theme == AlbumIndex.NoArchetype);
            album.DebugSelectIndex(noneAt);
            yield return Frames(2);
            var noneDivider = album.DebugDividers.FirstOrDefault(d => d.name == "No archetype");
            int noneCount = themed.Skip(noneAt + 1).Count(p => p.kind == "Card");
            Report($"the No archetype divider ({noneCount} cards, past its spread) says no \"on these pages\" (\"{noneDivider.here}\")",
                noneDivider.name == "No archetype" && noneCount > 18 && noneDivider.here.Length == 0);
            album.DebugSort(AlbumSort.SetNumber, false);
            yield return Frames(2);
            album.DebugSelect(dmg);
            yield return Press(Key.S);
            Report($"a sort change keeps the selected card selected ({album.DebugCursorPocket.code})", album.DebugCursorPocket.code == dmg);
            album.DebugSort(AlbumSort.SetNumber, false);

            // ==== Filters =================================================================================================
            yield return Press(Key.F);
            yield return Frames(2);
            Report($"F opens the filters panel ({album.DebugMenuOpen})", album.DebugMenuOpen && album.DebugFiltersText.Contains("RARITY") && album.DebugFiltersText.Contains("ARCHETYPE"));
            Report($"the filters panel ends under its set box (gap {album.DebugFiltersGap:0} px)", album.DebugFiltersGap >= 0 && album.DebugFiltersGap <= 24);
            yield return Shot("filters");
            yield return Press(Key.Escape);
            Report("Esc closes it", !album.DebugMenuOpen && album.IsOpen);
            album.DebugFilter("rarity", nameof(Rarity.SecretRare), true);
            var secret = Cards();
            int secretCards = c.Codes.Count(code => c.CopiesOf(code).Any(x => x.Rarity == Rarity.SecretRare));
            Report($"Rarity: Secret Rare: {secret.Count} cards (you have {secretCards} with one), each shown at a Secret Rare copy", secret.Count == secretCards && secret.All(p => FaceOf(p).Rarity == Rarity.SecretRare));
            album.DebugFilter("rarity", nameof(Rarity.SecretRare), false);
            album.DebugFilter("type", "Spell", true);
            var spells = Cards();
            Report($"Card type: Spell: {spells.Count} cards, all spells", spells.Count > 0 && spells.All(p => (_cardPack.Get(p.code)!.Type & CardType.Spell) != 0)
                && spells.Count == c.Codes.Count(code => (_cardPack.Get(code)?.Type & CardType.Spell) != 0));
            album.DebugFilter("type", "Spell", false);
            album.DebugFilter("state", "Slabs", true);
            var slabs = Cards();
            int slabCards = c.Codes.Count(code => c.CopiesOf(code).Any(x => x.IsSlab));
            Report($"State: Slabs: {slabs.Count} cards ({slabCards} have a slab), each shown at a slab", slabs.Count == slabCards && slabs.All(p => FaceOf(p).IsSlab));
            album.DebugFilter("state", "New", true);
            var slabsOrNew = Cards();
            int slabOrNewCards = c.Codes.Count(code => c.CopiesOf(code).Any(x => x.IsSlab || x.Id > profile.AlbumLastSeen));
            Report($"two state values OR: Slabs or New: {slabsOrNew.Count} cards ({slabOrNewCards} have a slab or a new copy; {slabCards} slabs alone)",
                slabsOrNew.Count == slabOrNewCards && slabOrNewCards > slabCards && slabsOrNew.All(p => FaceOf(p).IsSlab || FaceOf(p).Id > profile.AlbumLastSeen));
            album.DebugFilter("state", "New", false);
            album.DebugFilter("state", "Slabs", false);
            ushort dmCode = _album.Archetypes.All.Where(a => a.name == "Dark Magician").Select(a => a.code).FirstOrDefault();
            album.DebugArchetype(dmCode);
            var theme = Cards();
            Report($"Archetype: Dark Magician ({dmCode:x}): {theme.Count} cards, Dark Magician and Dark Magician Girl among them, all of the theme",
                dmCode != 0 && theme.Any(p => p.code == dm) && theme.Any(p => p.code == dmg) && theme.All(p => Archetypes.IsIn(_cardPack.Get(p.code)!, dmCode)));
            yield return Shot("filter-archetype");
            album.DebugArchetype(null);
            album.DebugFilter("set", complete.Set.Info.Code, true);
            var inSet = Cards();
            int inSetExpected = c.Codes.Count(code => c.CopiesOf(code).Any(x => x.Set.Length > 0 && PrintingIndex.SetPrefix(x.Set) == complete.Set.Info.Code)
                || printings.Of(code, _cardPack.Get(code)?.Alias ?? 0).Any(p => PrintingIndex.SetPrefix(p.SetCode) == complete.Set.Info.Code));
            Report($"Set: {complete.Set.Info.Code}: {inSet.Count} cards, exactly the {inSetExpected} you own printed in it", inSet.Count == inSetExpected && inSet.Count < c.Distinct);
            album.DebugClearFilters();
            album.DebugSearch("dark magician");
            var found = Cards();
            Report($"search \"dark magician\": {found.Count} cards, every name matching", found.Count >= 2 && found.All(p => Name(p.code).IndexOf("dark magician", StringComparison.OrdinalIgnoreCase) >= 0));
            album.DebugSearch("");
            Report("cleared: every card again", Cards().Count == c.Distinct);

            // ==== The page turn ===========================================================================================
            album.DebugSelectIndex(0);
            yield return Frames(2);
            Report($"enough pockets for three spreads ({Cards().Count})", Cards().Count > 36);
            FxSettings.ReducedMotionOverride = false;
            yield return Press(Key.E);
            bool turning = album.DebugTurning;
            float leaf = album.DebugLeafScale;
            yield return ShotNow("turning");
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"E turns with a leaf (turning {turning}, leaf scale {leaf:0.00}), done in 0.2 s on spread {album.DebugShown + 1} (\"{album.DebugPageText}\"), {album.DebugTurnBinds} binds, {album.DebugPoolSize} pocket objects",
                turning && leaf >= 0 && leaf < 1 && !album.DebugTurning && album.DebugShown == 1 && album.DebugPageText.StartsWith("Pages 3-4") && album.DebugPoolSize == 27 && album.DebugTurnBinds == 18);
            yield return Press(Key.E);
            bool second = album.DebugTurning;
            yield return Press(Key.Q);
            Report($"a key during a turn finishes it first (Q during the turn to spread 3: on spread {album.DebugShown + 1}, turning back {album.DebugTurning}, first {second})",
                second && album.DebugShown == 2 && album.DebugTurning);
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"…and its own turn ends on spread {album.DebugShown + 1}", album.DebugShown == 1 && !album.DebugTurning);
            FxSettings.ReducedMotionOverride = true;
            yield return Press(Key.Q);
            Report($"reduced motion: Q turns at once (turning {album.DebugTurning}, spread {album.DebugShown + 1})", !album.DebugTurning && album.DebugShown == 0);
            // The pad: RB / LB turn (DuelController's Page event), Y the View panel, B closes it.
            var pad = InputSystem.AddDevice<Gamepad>("AlbumCheckPad");
            IEnumerator Pad(GamepadButton button)
            {
                pad.MakeCurrent();
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }
            yield return Pad(GamepadButton.RightShoulder);
            int afterRb = album.DebugShown;
            yield return Pad(GamepadButton.LeftShoulder);
            int afterLb = album.DebugShown;
            yield return Pad(GamepadButton.North);
            bool viewPanel = album.DebugMenuOpen && album.DebugFiltersText.Contains("SORT AND FILTERS");
            yield return Shot("pad-view-panel");
            yield return Pad(GamepadButton.East);
            Report($"the pad: RB turns (spread {afterRb + 1}), LB back ({afterLb + 1}), Y opens the View panel ({viewPanel}), B closes it ({!album.DebugMenuOpen})",
                afterRb == 1 && afterLb == 0 && viewPanel && !album.DebugMenuOpen && album.IsOpen);
            InputSystem.RemoveDevice(pad);
            yield return Frames(3);
            // Held keys repeat: E held for 0.75 s turns several spreads; Right held moves several pockets.
            {
                album.DebugSelectIndex(0);
                int repeats0 = album.DebugRepeats;
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
                yield return new WaitForSecondsRealtime(0.75f);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
                int turned = album.DebugShown;
                album.DebugSelectIndex(0);
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow));
                yield return new WaitForSecondsRealtime(0.8f);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(3);
                Report($"held E turns every 0.2 s ({turned} spreads in 0.75 s), a held Right repeats ({album.DebugCursor} pockets in 0.8 s); {album.DebugRepeats - repeats0} repeats",
                    turned >= 3 && album.DebugCursor >= 4 && album.DebugRepeats - repeats0 >= 5);
                album.DebugSelectIndex(0);
            }
            yield return Press(Key.End);
            int last = Cards().Count - 1;
            Report($"End: the last pocket ({album.DebugCursor} of {last})", album.DebugCursor == last);
            yield return Press(Key.Home);
            FxSettings.ReducedMotionOverride = null;
            // Right off the right page's right column: the next spread's left page.
            album.DebugSelectIndex(11);
            yield return Press(Key.RightArrow);
            int rightTo = album.DebugCursor;
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"Right off the right page goes to the next spread's left page ({rightTo}, spread {album.DebugShown + 1})", rightTo == 18 && album.DebugShown == 1);
            yield return Press(Key.G);
            Report($"G: the 5x5 grid (\"{album.DebugPageText}\")", album.DebugGrid && album.DebugPageText.StartsWith("Page "));
            yield return Shot("cards-grid");
            yield return Press(Key.G);
            Report("G again: the pages", !album.DebugGrid);

            // ==== The panel: every version, Related cards ==================================================================
            album.DebugSelect(dmg);
            yield return Frames(3);
            var versionRows = album.DebugVersionRows;
            int versions = c.Versions(dmg).Count;
            Report($"the panel lists every version of Dark Magician Girl: {versionRows.Count} rows, {versions} versions (\"{versionRows.FirstOrDefault()}\")", versionRows.Count == versions && versions >= 3);
            Report("the panel shows the copy's facts", album.DebugPanelText.Contains("THIS COPY") && album.DebugPanelText.Contains("VERSIONS"));
            album.DebugSelect(dm);
            yield return Frames(2);
            Report($"Dark Magician: \"{album.DebugPanelText.Split('\n').FirstOrDefault(l => l.StartsWith("First printed"))}\"", album.DebugPanelText.Contains("First printed: Legend of Blue Eyes White Dragon · 2002"));
            album.DebugSelect(dmg);
            yield return Frames(2);
            yield return Press(Key.Enter);
            Report("Enter gives the panel the keys", album.DebugPanelFocus);
            yield return Shot("panel");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Escape);
            Report("Esc gives them back to the pages", !album.DebugPanelFocus);
            yield return Press(Key.L);
            yield return Frames(2);
            var related = album.DebugRelated;
            Report($"L: Related cards for Dark Magician Girl: {related.Count}, Dark Magician among them ({related.Contains(dm)}), the index's list ({idx.Related(dmg).Count})",
                album.DebugRelatedOpen && related.Contains(dm) && related.Count == idx.Related(dmg).Count);
            yield return Shot("related");
            yield return Press(Key.Escape);
            Report("Esc closes Related", !album.DebugRelatedOpen);
            {
                int relatedAt = album.DebugRelatedComputed;
                album.DebugSelectIndex(0);
                album.DebugSelect(dmg);
                yield return Press(Key.L);
                yield return Press(Key.Escape);
                album.DebugSelect(dm);
                album.DebugSelect(dmg);
                Report($"Related is worked out once per card per build (the button and L: {relatedAt} -> {album.DebugRelatedComputed} computations after more visits)",
                    album.DebugRelatedComputed <= relatedAt + 1 && album.DebugRelatedComputed > 0);
            }

            // ==== Sets: the shelf, a set's count against the shop's, a ghost, sealed, the stamp ===================================
            int fresh = profile.SetsDone.Keys.Count(k => !profile.Seen.Contains("album-stamp:" + k));
            yield return Press(Key.Tab);
            yield return Frames(2);
            Report($"Tab: the Sets tab, labelled \"{album.DebugTabLabel(AlbumScreen.Tab.Sets)}\" with {fresh} stamp to land", album.DebugTab == AlbumScreen.Tab.Sets
                && album.DebugTabLabel(AlbumScreen.Tab.Sets) == $"Sets ({fresh})" && album.DebugStatus.Contains("Pencil marks"));
            var shelf = album.DebugSpines;
            Report($"the shelf: {shelf.Count} spines, sealed last ({shelf.FirstOrDefault().words})", shelf.Count > 0 && shelf.SkipWhile(s => s.kind != "SealedSpine").All(s => s.kind == "SealedSpine"));
            yield return Shot("sets-shelf");
            var target = album.DebugIndex!.Sets.First(s => s.Set.Info.Code == every.set.Set.Info.Code);
            var (owned, total) = _campaign.SetProgress(target.Set);
            album.DebugOpenChecklist(target);
            yield return Frames(3);
            Report($"{target.Set.Info.Code}'s checklist: \"{album.DebugSummary}\", the shop's Progress {owned}/{total}; {album.DebugPockets.Count} pockets",
                album.DebugSummary.Contains($"{owned} of {total}") && album.DebugPockets.Count == total && target.Owned == owned && target.Total == total);
            int everyBefore = target.EveryRarityOwned;
            var ghost = album.DebugCursorPocket;
            var ghostInfo = _cardPack.Get(ghost.code);
            var ghostText = album.DebugPanelText;
            string desc = (ghostInfo?.Text ?? "").Length > 24 ? ghostInfo!.Text.Substring(0, 24) : "(none)";
            Report($"a set opens on its first missing pocket, a ghost ({ghost.kind} {ghostInfo?.Name}): its name, number and where to get it, no card text",
                ghost.kind == "Ghost" && ghostInfo != null && ghostText.Contains(ghostInfo.Name) && ghostText.Contains("WHERE TO GET IT") && ghostText.Contains("Missing from your album.")
                && !ghostText.Contains(desc));
            yield return Shot("set-checklist");
            // Spoilers: a ghost whose card is also in a pack not on sale names no later set (one generic line), here and in Find in packs.
            {
                var spoiler = album.DebugPockets.Select((p, i) => (p, i)).FirstOrDefault(x => x.p.kind == "Ghost" && album.DebugOffers(x.p.code).Any(o => o.onSale) && album.DebugOffers(x.p.code).Any(o => !o.onSale));
                if (spoiler.p.code != 0)
                {
                    album.DebugSelectIndex(spoiler.i);
                    yield return Frames(2);
                    var laterSets = album.DebugOffers(spoiler.p.code).Where(o => !o.onSale).Select(o => o.set).Distinct().ToList();
                    var panelWords = album.DebugPanelText;
                    Report($"a ghost also in a later pack ({Name(spoiler.p.code)}: later {string.Join(", ", laterSets)}) says \"Also in a pack that arrives later.\" and names none of them",
                        panelWords.Contains("Also in a pack that arrives later.") && !laterSets.Any(n => panelWords.Contains(n)));
                    yield return Press(Key.P);
                    yield return Frames(2);
                    var findWords = album.DebugFindText;
                    Report($"its Find in packs lists only packs on sale ({album.DebugFindRows.Count} rows), then the one line, no later set",
                        album.DebugFindOpen && album.DebugFindRows.Count > 0 && findWords.Contains("Also in a pack that arrives later.") && !findWords.Contains("NOT ON SALE YET") && !laterSets.Any(n => findWords.Contains(n)));
                    yield return Shot("find-in-packs");
                    yield return Press(Key.Escape);
                }
                else Report("a ghost in this set whose card is also in a pack not on sale exists", false);
            }
            // Offers and the shelves are worked out once per card per build: a second pass over the same pockets computes nothing.
            {
                int shelvesAt = album.DebugShelvesBuilds;
                for (int i = 0; i < 12; i++) yield return Press(Key.RightArrow);
                for (int i = 0; i < 12; i++) yield return Press(Key.LeftArrow);
                int offersAfterFirst = album.DebugOffersComputed;
                for (int i = 0; i < 12; i++) yield return Press(Key.RightArrow);
                for (int i = 0; i < 12; i++) yield return Press(Key.LeftArrow);
                Report($"moving over the same pockets again computes no offers ({offersAfterFirst} -> {album.DebugOffersComputed}) and builds no shelves ({shelvesAt} -> {album.DebugShelvesBuilds})",
                    album.DebugOffersComputed == offersAfterFirst && album.DebugShelvesBuilds == shelvesAt);
            }
            yield return Press(Key.W);
            bool wished = profile.Wishlist.ContainsKey(ghost.code);
            yield return Press(Key.W);
            Report($"W wishlists the ghost's card ({wished}, \"{album.DebugPanelText.Contains("On wishlist")}\") and W again takes it off ({!profile.Wishlist.ContainsKey(ghost.code)})",
                wished && !profile.Wishlist.ContainsKey(ghost.code));
            album.DebugCloseSet();

            // The shop row says the same.
            album.Close();
            yield return Frames(2);
            MainStreetTheme();
            _campaignScreen.Close();
            _shop.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            _shop.DebugSelectSet(target.Set);
            yield return Frames(3);
            var rowLine = _shop.DebugRowLine(target.Set);
            Report($"the shop row says {owned}/{total} too (\"{rowLine}\")", rowLine.Contains($"{owned}/{total}"));
            // Open in Album, from the set's detail.
            var openIn = _shop.DebugOpenInAlbum;
            Report("the set's detail has Open in Album", openIn != null && openIn.gameObject.activeInHierarchy);
            yield return Shot("shop-open-in-album");
            openIn?.onClick.Invoke();
            yield return Frames(3);
            Report($"Open in Album: the Album on {album.DebugOpenSet?.Set.Info.Code}'s checklist", album.IsOpen && album.DebugTab == AlbumScreen.Tab.Sets && album.DebugOpenSet?.Set.Info.Code == target.Set.Info.Code);
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report("Esc twice: back to the shop", !album.IsOpen && _shop.IsOpen);
            // The row's count is a link too: the first one on the shop's page (a set you own a card of).
            yield return Frames(3);
            var link = transform.Find("ShopCanvas")?.GetComponentsInChildren<Clickable>().FirstOrDefault(k => k.name == "CountLink");
            var linkTip = link != null ? link.GetComponent<TipOnHover>().Body : "";
            var linked = album.DebugIndex!.Sets.FirstOrDefault(s => linkTip.StartsWith($"See {s.Set.Info.Name}'s checklist"));
            var linkedProgress = linked != null ? _campaign.SetProgress(linked.Set) : (0, 0);
            Report($"a row's count is a link (\"{linkTip}\"), on the row that shows {linkedProgress.Item1}/{linkedProgress.Item2}",
                link != null && linked != null && _shop.DebugRowLine(linked.Set).Contains($"{linkedProgress.Item1}/{linkedProgress.Item2}")
                && linkTip.Contains(linkedProgress.Item1 >= linkedProgress.Item2 ? "complete" : $"{linkedProgress.Item2 - linkedProgress.Item1} missing"));
            link?.Left?.Invoke();
            yield return Frames(3);
            Report($"a click on the count opens that set's checklist ({album.DebugOpenSet?.Set.Info.Code})", album.IsOpen && linked != null && album.DebugOpenSet?.Set.Info.Code == linked.Set.Info.Code);
            album.DebugCloseSet();

            // Every rarity: a copy at that rarity printed elsewhere didn't count; one printed in the set does.
            Report($"the Album changed no copy and no DP so far ({profile.Dp} DP, {c.Total} copies)", profile.Dp == dpBefore && Ids().SequenceEqual(idsBefore));
            album.Close();
            yield return Frames(2);
            Add(every.code, every.rarity, 8, 50, set: PrintingOf(every.code, every.set.Set.Info.Code)!.Value.SetCode);
            _campaign.Save();
            idsBefore = Ids();
            _album.Open(every.set.Set);
            yield return Frames(3);
            var after = album.DebugOpenSet!;
            Report($"Every rarity counts only copies printed in the set: {everyBefore} with a {every.rarity} printed elsewhere, {after.EveryRarityOwned} with one printed in {every.set.Set.Info.Code} (\"{album.DebugSummary}\")",
                after.EveryRarityOwned == everyBefore + 1 && album.DebugSummary.Contains($"Every rarity {after.EveryRarityOwned} of {after.EveryRarityTotal}"));
            album.DebugCloseSet();

            // Sealed: a spine you own nothing from stays shut; one you own a card of opens with sealed pockets that say nothing.
            var shut = album.DebugIndex!.Sets.FirstOrDefault(s => s.Sealed && s.Owned == 0);
            if (shut != null)
            {
                album.DebugOpenSpine(shut);
                yield return Frames(2);
                Report($"a sealed spine you own nothing from stays shut (\"{album.DebugStatus}\")", album.DebugOpenSet == null && album.DebugStatus.Contains("Sealed till"));
            }
            else Report("a sealed set you own nothing from exists", false);
            var some = album.DebugIndex!.Sets.First(s => s.Set.Info.Code == sealedOwned.Set.Info.Code);
            album.DebugOpenSpine(some);
            yield return Frames(3);
            var sealedPockets = album.DebugPockets.Where(p => p.kind == "Sealed").ToList();
            int firstSealed = album.DebugPockets.FindIndex(p => p.kind == "Sealed");
            if (firstSealed >= 0) album.DebugSelectIndex(firstSealed);
            yield return Frames(2);
            var sealedText = album.DebugPanelText;
            var poolNames = some.Set.Pool.SelectMany(p => p.Value).Distinct().Where(code => code != sealedCard).Select(Name).Where(n => n.Length > 3).ToList();
            Report($"{some.Set.Info.Code} sealed with one card owned: {album.DebugPockets.Count(p => p.kind == "Card")} owned pocket, {sealedPockets.Count} sealed with no code; the sealed panel names no card",
                album.DebugOpenSet != null && album.DebugPockets.Count(p => p.kind == "Card") == 1 && sealedPockets.Count == some.Total - 1 && sealedPockets.All(p => p.code == 0)
                && sealedText.Contains("Sealed") && !poolNames.Any(n => sealedText.Contains(n)) && album.DebugPockets.All(p => p.kind != "Ghost"));
            yield return Shot("sealed-set");
            album.DebugCloseSet();

            // The completed set: the stamp lands once.
            var done = album.DebugIndex!.Sets.First(s => s.Set.Info.Code == complete.Set.Info.Code);
            int landings = album.DebugStampLandings;
            FxSettings.ReducedMotionOverride = false;
            album.DebugOpenChecklist(done);
            yield return new WaitForSecondsRealtime(0.08f);
            yield return ShotNow("stamp-landing");
            yield return new WaitForSecondsRealtime(0.4f);
            Report($"the completed set's COMPLETE stamp lands (\"{album.DebugStatus}\")", album.DebugStampLandings == landings + 1 && album.DebugHeaderStamp && album.DebugStatus.Contains("That's the whole set"));
            yield return Shot("set-complete");
            album.DebugCloseSet();
            album.DebugOpenChecklist(done);
            yield return Frames(3);
            Report($"…once: opened again, no landing ({album.DebugStampLandings - landings}) and the stamp drawn", album.DebugStampLandings == landings + 1 && album.DebugHeaderStamp);
            album.DebugCloseSet();
            FxSettings.ReducedMotionOverride = null;
            Report($"the Sets tab's count is gone (\"{album.DebugTabLabel(AlbumScreen.Tab.Sets)}\")", album.DebugTabLabel(AlbumScreen.Tab.Sets) == "Sets");

            // A completed set whose card left the collection (traded, sold): the count is the shop's, the stamp stays.
            {
                uint gone = done.Slots.First(sl => sl.Owned && sl.Code != profile.SetsDone[done.Set.Info.Code]).Code;
                album.Close();
                foreach (var x in c.CopiesOf(gone).ToList()) c.Remove(x);
                _campaign.Save();
                idsBefore = Ids();
                _album.Open();
                album.DebugShelf(false);
                yield return Frames(2);
                var (now, all) = _campaign.SetProgress(done.Set);
                var spine = album.DebugSpines.FirstOrDefault(sp => sp.words.StartsWith(done.Set.Info.Code + " |")).words ?? "";
                Report($"after the loss the header counts sets by what you own now (\"{album.DebugHeader}\")", album.DebugHeader.Contains("· 0 of "));
                Report($"after losing {Name(gone)}: {done.Set.Info.Code}'s spine says \"{spine}\", the shop's {now}/{all}, stamp kept",
                    now == all - 1 && spine.Contains($"{now} of {all}") && !spine.Contains($"{all} of {all}") && spine.Contains("COMPLETE"));
                yield return Shot("spine-after-loss");
            }
            // The shop's links on a sealed set you own nothing from: the Album opens on the shelf, the set shut, Gus's note.
            {
                var shutSet = album.DebugIndex!.Sets.FirstOrDefault(sx => sx.Sealed && sx.Owned == 0);
                if (shutSet != null)
                {
                    album.Close();
                    _album.Open(shutSet.Set);
                    yield return Frames(2);
                    Report($"from the shop, sealed {shutSet.Set.Info.Code} with nothing owned stays shut (\"{album.DebugStatus}\")",
                        album.IsOpen && album.DebugTab == AlbumScreen.Tab.Sets && album.DebugOpenSet == null && album.DebugStatus.Contains("Sealed till"));
                }
                else Report("a sealed set you own nothing from exists", false);
            }
            // Find in packs end to end: the shop's question over the Album, the charge, the opening, Done back to the Album rebuilt.
            {
                album.DebugOpenChecklist(album.DebugIndex!.Sets.First(sx => sx.Set.Info.Code == target.Set.Info.Code));
                yield return Frames(2);
                int ghostAt = album.DebugPockets.FindIndex(p => p.kind == "Ghost" && album.DebugOffers(p.code).Any(o => o.onSale));
                album.DebugSelectIndex(ghostAt);
                yield return Press(Key.P);
                yield return Frames(2);
                var sale = album.DebugFindFirstSale;
                int dp0 = profile.Dp, earned0 = profile.DpEarned.Values.Sum(), copies0 = c.Total, builds0 = album.DebugShelvesBuilds;
                int spent0 = sale == null ? 0 : profile.DpSpent.GetValueOrDefault(sale.Sink);
                bool asked = album.DebugFindBuy();
                yield return Frames(3);
                var q = Plain(_shop.DebugConfirm);
                Report($"Buy in the Album's Find in packs: the shop asks (\"{q}\"), the Album steps aside ({!album.IsOpen}), nothing charged yet",
                    asked && sale != null && q == $"Buy a pack of {sale.Info.Name} for {sale.Price:N0} DP?" && !album.IsOpen && album.Buying && profile.Dp == dp0);
                yield return Press(Key.Enter);
                yield return Frames(3);
                int spentNow = sale == null ? 0 : profile.DpSpent.GetValueOrDefault(sale.Sink) - spent0;
                Report($"Enter buys: {sale?.Sink} spent grows by exactly the price ({spentNow} of {sale?.Price}); the opening shows ({_shop.DebugOpeningShown})",
                    sale != null && spentNow == sale.Price && _shop.DebugOpeningShown);
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Shot("find-opening");
                int refunds = profile.DpEarned.Values.Sum() - earned0;
                yield return Press(Key.Escape);
                yield return Frames(4);
                Report($"Done: back to the Album with its index rebuilt ({builds0} -> {album.DebugShelvesBuilds} builds; {copies0} -> {album.DebugIndex!.Stats.Copies} copies, the collection's {c.Total}); DP {dp0} -> {profile.Dp} (= -{sale?.Price} + {refunds} sold back); the panel back up",
                    sale != null && album.IsOpen && !album.Buying && album.DebugShelvesBuilds == builds0 + 1 && album.DebugIndex!.Stats.Copies == c.Total && c.Total > copies0
                    && profile.Dp == dp0 - sale.Price + refunds && album.DebugFindOpen);
                Report($"the purchase cleared the old status line (\"{album.DebugStatus}\")", !album.DebugStatus.Contains("Sealed till"));
                album.DebugCloseFind();
                album.DebugCloseSet();
                dpBefore = profile.Dp;
                spentBefore = profile.DpSpent.Values.Sum();
                idsBefore = Ids();
            }
            // Themes: the shelf, a theme checklist, a sealed theme pocket.
            yield return Press(Key.T);
            yield return Frames(2);
            Report($"T is an action: the status line no longer says \"Sealed till\" (\"{album.DebugStatus}\")", !album.DebugStatus.Contains("Sealed till"));
            var themeSpines = album.DebugSpines;
            Report($"T: the Themes shelf ({themeSpines.Count} spines, started only: \"{themeSpines.FirstOrDefault().words}\")", themeSpines.Count > 0 && themeSpines.All(s => s.kind == "ThemeSpine"));
            yield return Shot("themes-shelf");
            var dmTheme = album.DebugIndex!.ThemeChecklists.FirstOrDefault(t => t.Archetype == dmCode);
            if (dmTheme != null)
            {
                album.DebugOpenChecklist(dmTheme);
                yield return Frames(3);
                Report($"the Dark Magician theme's checklist: \"{album.DebugSummary}\"", album.DebugSummary.StartsWith($"Dark Magician · {dmTheme.Owned} of {dmTheme.Total}") && album.DebugPockets.Count == dmTheme.Total);
                yield return Shot("theme-checklist");
                album.DebugCloseSet();
            }
            else Report("the Dark Magician theme is listed", false);
            var sealedTheme = album.DebugIndex!.ThemeChecklists.FirstOrDefault(t => t.Slots.Any(s => s.Sealed));
            if (sealedTheme != null)
            {
                album.DebugOpenChecklist(sealedTheme);
                yield return Frames(2);
                int at = album.DebugPockets.FindIndex(p => p.kind == "Sealed");
                album.DebugSelectIndex(at);
                yield return Frames(2);
                var text = album.DebugPanelText;
                Report($"a theme's sealed pocket ({sealedTheme.Set.Info.Name}): \"Not in the shop yet\", no code, no name", at >= 0 && album.DebugPockets[at].code == 0
                    && text.Contains("Not in the shop yet") && text.Contains("It arrives with a later set."));
                album.DebugCloseSet();
            }
            else Report("a theme with a card not in the shop yet exists", false);
            album.DebugShelf(false);

            // The Appraisal starts on rank 1 after a rebuild, even when the copy that was #1 has slipped.
            {
                album.DebugSwitchTab(AlbumScreen.Tab.Appraisal);
                yield return Frames(2);
                album.DebugSelectIndex(0);
                album.Close();
                var best30 = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !c.Owns(k.Code)).Select(k => k.Code).Take(30).ToList();
                foreach (var code in best30) Add(code, Rarity.StarlightRare, 10, 2000, slab: 10);
                _campaign.Save();
                idsBefore = Ids();
                _album.Open();
                yield return Frames(3);
                Report($"after 30 better copies, the Appraisal opens on #1 (cursor {album.DebugCursor}, \"{album.DebugSummary}\")",
                    album.DebugTab == AlbumScreen.Tab.Appraisal && album.DebugCursor == 0 && album.DebugSummary.StartsWith("Ranks 1-18"));
                album.DebugSwitchTab(AlbumScreen.Tab.Sets);
                yield return Frames(2);
            }

            // ==== Appraisal ===============================================================================================
            yield return Press(Key.Tab);
            yield return Frames(3);
            var best = c.All.OrderByDescending(c.Value).ThenBy(x => x.IsSlab ? 0 : 1).ThenBy(x => x.Id).First();
            var first = album.DebugPockets.FirstOrDefault();
            Report($"Appraisal: #1 is the most valuable copy ({Name(best.Code)}, {c.Value(best):N0} DP: #{first.copy} of {best.Id}); 36 ranked",
                album.DebugTab == AlbumScreen.Tab.Appraisal && first.copy == best.Id && album.DebugPockets.Count == Math.Min(36, c.Total));
            int odile = album.DebugOdileComputed;
            yield return Press(Key.Tab);
            yield return Press(Key.Tab);
            yield return Press(Key.Tab);
            yield return Frames(2);
            Report($"Odile's line is worked out once per build ({odile} -> {album.DebugOdileComputed} after leaving and coming back)", album.DebugOdileComputed == odile && album.DebugTab == AlbumScreen.Tab.Appraisal);
            Report($"the stats: Odile's estimate {idx.Stats.Worth:N0} DP", album.DebugPanelText.Contains("ODILE'S ESTIMATE") && album.DebugPanelText.Contains($"{album.DebugIndex!.Stats.Worth:N0} DP"));
            var overlaps = album.DebugPanelOverlaps;
            int rarities = c.All.Select(x => x.Rarity).Distinct().Count();
            Report($"the stats with {rarities} rarities: no two texts overlap ({string.Join("; ", overlaps.Take(2))}), \"{album.DebugPanelText.Split('\n').FirstOrDefault(l => l.StartsWith("and "))}\"",
                rarities >= 12 && overlaps.Count == 0 && album.DebugPanelText.Contains($"and {rarities - 7} more rarities"));
            Report($"the stats count complete sets by what you own (\"Sets complete\" 0)", album.DebugPanelText.Contains("Sets complete\n0 of "));
            yield return Shot("appraisal");
            yield return Press(Key.Enter);
            yield return Frames(2);
            Report("Enter on a pocket swaps the stats for its panel", album.DebugPanelText.Contains("THIS COPY"));
            yield return Shot("appraisal-pocket");
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report("Esc: the stats again, then the Album closes", !album.IsOpen);

            // ==== New game in the Menu (its confirm only: nothing is replaced) ===========================================
            if (_shop.IsOpen) _shop.Close();
            yield return Frames(2);
            _campaignScreen.Close();
            _menu.Open();
            yield return Frames(3);
            var ng = _menu.DebugNewGame;
            yield return Press(Key.RightArrow);
            var focused = _menu.DebugNewGame.focused;
            yield return Shot("menu-new-game");
            yield return Press(Key.Enter);
            yield return Frames(3);
            Report($"New game is in the Menu's Campaign item (shown {ng.shown}, Right reaches it {focused}); Enter opens the campaign's New game confirm",
                ng.shown && focused && !_menu.IsOpen && _campaignScreen.IsOpen && _campaignScreen.DebugNewGameOpen);
            yield return Shot("new-game-confirm");
            int cycle = profile.Cycle;
            yield return Press(Key.Enter);
            yield return Frames(2);
            Report($"one more Enter on the confirm never confirms (still open {_campaignScreen.DebugNewGameOpen}, cycle {cycle} -> {profile.Cycle}, same save {_campaign.Profile == profile})",
                _campaignScreen.DebugNewGameOpen && profile.Cycle == cycle && _campaign.Profile == profile);
            _campaignScreen.DebugCancelNewGame();
            Report("the save is untouched", _campaign.Profile == profile && profile.Collection.Total == c.Total);

            // ==== The Album changed nothing ===============================================================================
            Report($"the Album never changed DP ({dpBefore} -> {profile.Dp}; spent {spentBefore} -> {profile.DpSpent.Values.Sum()}) or the collection ({idsBefore.Count} -> {c.Total} copies)",
                profile.Dp == dpBefore && profile.DpSpent.Values.Sum() == spentBefore && Ids().SequenceEqual(idsBefore));

            // An empty collection: no "No cards match." with Clear filters (there are none), and one page.
            {
                var all = c.All.ToList();
                foreach (var x in all) c.Remove(x);
                _album.Open();
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                yield return Frames(2);
                var cardsEmpty = album.DebugEmpty;
                string cardsPage = album.DebugPageText;
                album.DebugSwitchTab(AlbumScreen.Tab.Appraisal);
                yield return Frames(2);
                var appraisalEmpty = album.DebugEmpty;
                Report($"an empty collection: Cards says \"{cardsEmpty.text}\" ({cardsPage}), Appraisal \"{appraisalEmpty.text}\" (\"{album.DebugPageText}\", \"{album.DebugSummary}\"), no Clear filters",
                    cardsEmpty.shown && !cardsEmpty.button && !cardsEmpty.text.Contains("No cards match") && cardsPage == "Page 1 of 1"
                    && appraisalEmpty.shown && !appraisalEmpty.button && !appraisalEmpty.text.Contains("No cards match") && album.DebugPageText == "Page 1 of 1");
                yield return Shot("empty-appraisal");
                album.Close();
                foreach (var x in all) c.Insert(x);
                _campaign.Save();
            }
            // Over a live campaign duel the Menu has no New game.
            {
                _versusDeck = profile.Deck;
                _campaignScreen.Close();
                StartCampaignDuel(0, 0);
                yield return new WaitForSecondsRealtime(1.0f);
                _menu.Open();
                yield return Frames(3);
                var mid = _menu.DebugNewGame;
                yield return Press(Key.RightArrow);
                bool reached = _menu.DebugNewGame.focused;
                Report($"over a live campaign duel ({CampaignDuelLive}) the Menu's Campaign item is Back to the duel with no New game (shown {mid.shown}, Right reaches it {reached})",
                    CampaignDuelLive && !mid.shown && !reached && !_campaignScreen.DebugNewGameOpen);
                yield return Shot("menu-mid-duel");
                _menu.Close();
            }
            FaceAuditSummary("album");
            InputSystem.RemoveDevice(keys);
            Debug.Log($"album check: done, {bad} failed");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
#endif
