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
        /// <summary>`-albummutant &lt;name&gt;`'s name ("" without one).</summary>
        private static string AlbumMutant
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-albummutant");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
            }
        }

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
            // `-albummutant oldcursor` (JAK-97): the cursor frame's bands as first built (set before the Album is first built).
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-albummutant");
                AlbumScreen.DebugOldCursorOffsets = at >= 0 && at + 1 < args.Length && args[at + 1] == "oldcursor";
                if (AlbumScreen.DebugOldCursorOffsets) Debug.Log("album check: MUTANT \"oldcursor\" (the cursor frame's bands as first built)");
                // `-albummutant oldfit` (JAK-110): a tile name's words measured at scale 1, not at the size the screen draws them.
                AlbumScreen.DebugOldFit = AlbumMutant == "oldfit";
                if (AlbumScreen.DebugOldFit) Debug.Log("album check: MUTANT \"oldfit\" (a tile name's words measured at scale 1)");
                // `-albummutant ruledfit` (JAK-114): a tile name's words must also fit at whole pixels, so names shrink too early.
                AlbumScreen.DebugRuledFit = AlbumMutant == "ruledfit";
                if (AlbumScreen.DebugRuledFit) Debug.Log("album check: MUTANT \"ruledfit\" (a tile name's words must also fit at whole pixels)");
                // `-albummutant widthonly` (JAK-210): a slab's label rows fitted by their width alone, so a line too tall is dropped.
                CardText.DebugWidthOnly = AlbumMutant == "widthonly";
                if (CardText.DebugWidthOnly) Debug.Log("album check: MUTANT \"widthonly\" (a slab's label rows fitted by width alone)");
                // `-albummutant oldclock` (JAK-227): the Album's moments on the real clock, so a long frame skips them.
                AlbumScreen.DebugOldClock = AlbumMutant == "oldclock";
                if (AlbumScreen.DebugOldClock) Debug.Log("album check: MUTANT \"oldclock\" (the Album's moments run on the real clock)");
                if (AlbumMutant == "oldquote") Debug.Log("album check: MUTANT \"oldquote\" (the Find in packs rows expect the shelf price under the set's sink)");
            }
            yield return new WaitForSecondsRealtime(1.5f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mods") < 0)
            {
                Report("needs -mods <empty folder> (it saves a campaign there)", false);
                Application.Quit();
                yield break;
            }
            Debug.Log($"album check: window {Screen.width}x{Screen.height}");
            // JAK-162: the rows that count sweeps and lusters need foils on, and the sweep is (by design) skipped with them off. The
            // check build's saved setting is whatever a run left (a random click on the board's Foils button saves it): this run
            // uses foils on, as a fresh install does, and leaves the saved setting alone. Rows that test foils off still set it.
            Debug.Log($"album check: note foils on for this run (the saved setting is {(CardFoil.Override == null ? CardFoil.Mode.ToString() : "overridden")})");
            CardFoil.Override = CardFoil.Display.On;
            // `-albummutant nosweep` (JAK-162): the Album's reveal sweeps (Gus's keepsake, the Road's lusters) switched off in the game.
            AlbumScreen.DebugNoSweep = AlbumMutant == "nosweep";
            if (AlbumScreen.DebugNoSweep) Debug.Log("album check: MUTANT \"nosweep\" (no reveal sweep on Gus's keepsake, no luster on a Road pocket)");
            // The older rows' saves meet stamps (100 cards...): their landings and the session's closed cover wait for the
            // JAK-41 rows, which ask for them (the rows before test what they always tested).
            AlbumScreen.DebugSkipCoverMoment = true;
            AlbumScreen.DebugHoldStamps = true;
            // The spreads (JAK-44) wait for their own rows too: any starter finishes First Pages at its first open.
            AlbumScreen.DebugHoldSpreads = true;
            // `-coversonly`: only the covers' look shots (ART section 8: look at them before the rest), then quit.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-coversonly") >= 0)
            {
                yield return AlbumCoverLookShots(folder, Report);
                Debug.Log($"album check: done, {bad} failed");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }
            // `-longnamesonly`: only JAK-110's long-names rows (a quick look at more window sizes), then quit.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-longnamesonly") >= 0)
            {
                yield return AlbumLongNamesCheck(folder, Report);
                Debug.Log($"album check: done, {bad} failed");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }
            // `-slablabelsonly`: only JAK-210's slab label rows, then quit.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-slablabelsonly") >= 0)
            {
                yield return AlbumSlabLabelCheck(Report);
                Debug.Log($"album check: done, {bad} failed");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }
            var keys = InputSystem.AddDevice<Keyboard>("AlbumCheckKeys");
            // `-coverrowsonly`: only the JAK-41 rows (covers, stamps, the closed cover, Gus's page), then quit.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-coverrowsonly") >= 0)
            {
                yield return AlbumCoverCheck(folder, Report, keys);
                Debug.Log($"album check: done, {bad} failed");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }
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

            // ==== JAK-40 first: the Front tab, place mode, the shelf, the case, plates (its own test saves) ================
            yield return AlbumFrontCheck(folder, Report, keys);
            AlbumScreen.DebugNewSession();
            // ==== JAK-41 + JAK-42: covers, stamps, the drawer, Gus's page and the keepsake (their own test saves) ============
            yield return AlbumCoverCheck(folder, Report, keys);
            AlbumScreen.DebugNewSession();
            AlbumScreen.DebugSkipCoverMoment = true;
            AlbumScreen.DebugHoldStamps = true;
            // ==== JAK-44: the themed spreads (their own test saves) =========================================================
            yield return AlbumSpreadCheck(folder, Report, keys);
            AlbumScreen.DebugNewSession();
            // ==== JAK-110 + JAK-53: grid tiles named with long single words (its own test save) ================================
            yield return AlbumLongNamesCheck(folder, Report);
            yield return AlbumSlabLabelCheck(Report);
            AlbumScreen.DebugNewSession();
            // ==== JAK-43: page-turn sounds, the arrival sweep, the view kept, # tags, the shared Find in packs (own saves) =====
            yield return AlbumPolishCheck(folder, Report, keys);
            AlbumScreen.DebugNewSession();
            CardFoil.Override = CardFoil.Display.On; // the JAK-43 rows end with the saved setting back (see the note at the start)
            // ==== JAK-45: the Road page (its own test saves) ==================================================================
            yield return AlbumRoadCheck(folder, Report, keys);
            AlbumScreen.DebugNewSession();
            AlbumScreen.DebugSkipCoverMoment = true;
            AlbumScreen.DebugHoldStamps = true;
            AlbumScreen.DebugHoldSpreads = true;
            FxSettings.ReducedMotionOverride = null;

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
            // JAK-40: the first open of a session opens on Front (it was Cards in v1); Gus's tip still comes first.
            Report($"the first open plays Gus's scene (\"{_storyScreen.DebugText}\": {scene}), then the Album opens on Front with his tip (\"{album.DebugStatus}\")",
                scene && album.IsOpen && album.DebugTab == AlbumScreen.Tab.Front && album.DebugStatus.Contains("turn the pages") && profile.AlbumOpened && profile.Seen.Contains("album-gift"));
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
            // (The Album opens where it was: Front, since this session's first open; the New chip is the Cards tab's.)
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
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
            // JAK-97: the cursor's white double frame lies wholly outside the pocket (or tile): no band over its caption, rarity
            // mark, chips, star or card, and the frame inside the book. Every pocket of the first spread (each row's first and
            // last, the top and bottom rows), then the grid's tiles. (`-albummutant oldcursor`: the bands as first built, 6 of
            // their 10 px over the pocket: must fail.)
            {
                var notes = new List<string>();
                int checkedSpots = 0, covered = 0, outside = 0;
                IEnumerator Spots(string layout, int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        album.DebugSelectIndex(i);
                        yield return Frames(2);
                        if (album.DebugCursorGeometry is not { } g) { notes.Add($"{layout} {i}: no cursor"); covered++; continue; }
                        checkedSpots++;
                        var hits = g.contents.Where(c => c.rect.xMin < g.inner.xMin - 0.5f || c.rect.xMax > g.inner.xMax + 0.5f || c.rect.yMin < g.inner.yMin - 0.5f || c.rect.yMax > g.inner.yMax + 0.5f)
                            .Select(c => c.name).ToList();
                        bool inBook = g.outer.xMin >= g.book.xMin - 0.5f && g.outer.xMax <= g.book.xMax + 0.5f && g.outer.yMin >= g.book.yMin - 0.5f && g.outer.yMax <= g.book.yMax + 0.5f;
                        if (hits.Count > 0) { covered++; if (notes.Count < 6) notes.Add($"{layout} {i} ({g.target}): bands over {string.Join(", ", hits)} (inner {g.inner}, {string.Join("; ", g.contents.Where(c => hits.Contains(c.name)).Select(c => $"{c.name} {c.rect}"))})"); }
                        if (!inBook) { outside++; if (notes.Count < 6) notes.Add($"{layout} {i}: frame {g.outer} outside its area {g.book}"); }
                    }
                }
                yield return Spots("pages", 18);
                album.DebugSelectIndex(17);
                yield return Frames(2);
                yield return Shot("pad-cursor-bottom-right");
                album.DebugSelectIndex(0);
                yield return Frames(2);
                yield return Shot("pad-cursor-top-left");
                album.DebugToggleGrid();
                yield return Frames(3);
                yield return Spots("grid", 10);
                yield return Shot("pad-cursor-grid");
                album.DebugToggleGrid();
                yield return Frames(3);
                album.DebugSelectIndex(0);
                Report($"JAK-97: the cursor's white double frame covers nothing in the pocket or tile and stays in its area (the book for pages, within 6 px of the grid for tiles): {checkedSpots} spots looked at (18 pockets of the first spread, 10 grid tiles), {covered} with a band over the pocket's words, mark, chips or card, {outside} outside their area{(notes.Count > 0 ? ": " + string.Join("; ", notes) : "")}",
                    checkedSpots == 28 && covered == 0 && outside == 0);
            }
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
                // Today's price and sink, as the JAK-111 rows below read them: Gus's price under packs.pick when this set is the
                // calendar's Pick today and a Gus's-price pack is left, else the set's own under its sink. (The Pick follows the
                // calendar, so a day whose Pick is this set charged 130 against the shelf's 150 and failed these three rows.)
                // JAK-162: the day is staged as Gus's Pick day for this set (the check's own save; put back after the buy), so the
                // discount path runs on every run, and on it the price must be under the shelf's and booked under packs.pick.
                // `-albummutant oldquote` expects the shelf price under the set's sink, as these rows did before: they must fail.
                var saleCal = _campaign.Calendar;
                string? pickWas = null;
                bool staged = false;
                if (sale != null && saleCal != null && !saleCal.Schedule.IsEmpty)
                {
                    saleCal.State.Picks.TryGetValue(saleCal.State.Day, out pickWas);
                    saleCal.State.Picks[saleCal.State.Day] = sale.Info.Code;
                    saleCal.State.Bought.Remove(GusPick.Thing);
                    staged = true;
                }
                Debug.Log(staged ? $"album check: the Find in packs buy: {sale!.Info.Code} staged as today's Pick (day {saleCal!.State.Day}; was {pickWas ?? "unset"})"
                    : "album check: note the Find in packs buy could not stage a Pick day (no calendar on this save): the shelf path only");
                var salePick = saleCal != null && _campaign.Shelves() is ShopShelves saleShelves ? GusPick.Today(saleCal, saleShelves) : null;
                bool saleOnPick = sale != null && saleCal != null && !saleCal.Schedule.IsEmpty && salePick != null && salePick.Info.Code == sale.Info.Code
                    && GusPick.LeftToday(saleCal) > 0;
                int salePrice = sale == null ? 0 : _shop.PriceToday(sale);
                string saleSink = sale == null ? "" : saleOnPick ? Ledger.PickPacks : sale.Sink;
                // On the staged day the discount itself: Gus's price under the shelf's, booked under packs.pick.
                bool discountOk = !staged || (saleOnPick && salePrice < sale!.Price && saleSink == Ledger.PickPacks);
                if (AlbumMutant == "oldquote" && sale != null) { salePrice = sale.Price; saleSink = sale.Sink; } // the rows as they were
                if (sale != null) Debug.Log($"album check: the Find in packs buy: {sale.Info.Code} at {salePrice} today (shelf {sale.Price}{(saleOnPick ? ", today's Pick" : "")}), booked under {saleSink}");
                int spent0 = sale == null ? 0 : profile.DpSpent.GetValueOrDefault(saleSink);
                bool asked = album.DebugFindBuy();
                yield return Frames(3);
                var q = Plain(_shop.DebugConfirm);
                Report($"Buy in the Album's Find in packs: the shop asks (\"{q}\"; {(staged ? $"Gus's Pick day staged, {salePrice} against the shelf's {sale?.Price}, under {saleSink}" : "no Pick day staged")}), the Album steps aside ({!album.IsOpen}), nothing charged yet",
                    asked && sale != null && discountOk && q == $"Buy a pack of {sale.Info.Name} for {salePrice:N0} DP?" && !album.IsOpen && album.Buying && profile.Dp == dp0);
                yield return Press(Key.Enter);
                yield return Frames(3);
                int spentNow = sale == null ? 0 : profile.DpSpent.GetValueOrDefault(saleSink) - spent0;
                Report($"Enter buys: {saleSink} spent grows by exactly today's price ({spentNow} of {salePrice}); the opening shows ({_shop.DebugOpeningShown})",
                    sale != null && spentNow == salePrice && _shop.DebugOpeningShown);
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Shot("find-opening");
                int refunds = profile.DpEarned.Values.Sum() - earned0;
                yield return Press(Key.Escape);
                yield return Frames(4);
                Report($"Done: back to the Album with its index rebuilt ({builds0} -> {album.DebugShelvesBuilds} builds; {copies0} -> {album.DebugIndex!.Stats.Copies} copies, the collection's {c.Total}); DP {dp0} -> {profile.Dp} (= -{salePrice} + {refunds} sold back); the panel back up",
                    sale != null && album.IsOpen && !album.Buying && album.DebugShelvesBuilds == builds0 + 1 && album.DebugIndex!.Stats.Copies == c.Total && c.Total > copies0
                    && profile.Dp == dp0 - salePrice + refunds && album.DebugFindOpen);
                if (staged) { if (pickWas == null) saleCal!.State.Picks.Remove(saleCal.State.Day); else saleCal!.State.Picks[saleCal.State.Day] = pickWas; }
                Report($"the purchase cleared the old status line (\"{album.DebugStatus}\")", !album.DebugStatus.Contains("Sealed till"));
                album.DebugCloseFind();
                album.DebugCloseSet();
                // EDITOR-TOKENS: the Card Trader's row in the Album's Find in packs (the editor's rows b-e and g, mirrored).
                yield return AlbumTraderRows(Report, Shot, Press, Frames);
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
            // Four tabs now (Front, Cards, Sets, Appraisal): four Tabs come back.
            yield return Press(Key.Tab);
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

        /// <summary>
        /// JAK-210: a slab's label prints every row it keeps, whatever the window's size. A slab of each kind the game draws (the
        /// Album's hero, the desk's and the van's detail, the reveal's, the small one) on a canvas of its own, its label laid out
        /// again at each canvas scale from 0.5 to 2 and at the common windows' own, for two grades: no row loses a character
        /// under the text rule's own clip test, and the grade is printed at every one of those windows.
        /// `-albummutant widthonly` (rows fitted by their width alone) must fail it at any window size.
        /// </summary>
        private IEnumerator AlbumSlabLabelCheck(Action<string, bool> report)
        {
            var info = _cardPack!.Get(89631139);
            var go = new GameObject("SlabLabelCheckCanvas", typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1000;
            // (The canvases scale by the smaller of width / 1920 and height / 1080: Ui's canvas, Expand.)
            var windows = new[] { (1152, 648), (1280, 720), (1280, 800), (1366, 768), (1440, 900), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160) }
                .Select(w => (name: $"{w.Item1}x{w.Item2}", scale: Mathf.Min(w.Item1 / 1920f, w.Item2 / 1080f))).ToList();
            var scales = Enumerable.Range(0, 76).Select(i => (name: "", scale: 0.5f + 0.02f * i)).Concat(windows).ToList();
            foreach (var (what, size, scale) in new[] { ("the Album's hero", SlabView.Size.Full, 0.64f), ("the desk's and van's detail", SlabView.Size.Full, 0.62f),
                         ("the reveal", SlabView.Size.Full, 1f), ("the small slab", SlabView.Size.Reveal, 1f) })
            {
                int looks = 0;
                var lost = new List<string>();
                var bare = new List<string>();
                foreach (int grade in new[] { 10, 8 })
                {
                    var copy = new CardCopy { Code = 89631139, Rarity = Rarity.UltraRare, Grade = 7, Slab = grade, Seed = 7, Set = "LOB-EN001", Printed = "2002-03" };
                    canvas.scaleFactor = 1;
                    var slab = SlabView.Create(go.transform, Vector2.zero, size, copy, info, copy.Set, scale: scale);
                    yield return null;
                    foreach (var (window, at) in scales)
                    {
                        canvas.scaleFactor = at;
                        SlabView.SetLabel(slab, copy, info, copy.Set, SlabView.LabelStage.Printed);
                        var texts = slab.Find("Label").GetComponentsInChildren<Text>().Where(t => t.enabled && t.text.Length > 0).ToList();
                        looks++;
                        foreach (var t in texts)
                            if (Clip(t) is string why) lost.Add($"{t.name} \"{t.text}\" at scale {at:0.###}{(window.Length > 0 ? $" ({window})" : "")}, size {t.fontSize}: {why}");
                        if (window.Length > 0 && !texts.Any(t => t.name == "Grade" && t.text.StartsWith(Grades.Word(grade).ToUpperInvariant()))) bare.Add($"{window} grade {grade}");
                    }
                    Destroy(slab.gameObject);
                }
                report($"JAK-210: {what}: every label row is drawn whole at {looks} looks (canvas scales 0.5 to 2, grades 10 and 8): {lost.Count} lost{(lost.Count > 0 ? ": " + string.Join("; ", lost.Take(3)) : "")}; "
                       + $"the grade is printed at {string.Join(", ", windows.Select(w => w.name))} (missing: {(bare.Count > 0 ? string.Join(", ", bare) : "none")})",
                    looks == 2 * scales.Count && lost.Count == 0 && bare.Count == 0);
            }
            Destroy(go);
            yield return null;
        }

        /// <summary>
        /// JAK-110 + JAK-53: a grid tile's name (96 wide) fits any single word at every window size. The collection is a fixed
        /// set, not random cards: "Polymerization" and "Two-Pronged Attack" (each overflowed at some size) and the cards whose
        /// longest word comes closest to the box's edge at the size the tile would draw it (measured at scale 1, so the same
        /// cards at every window size), 25 in all (one grid page, sorted by name). Rows: the text rule on the shot, and each
        /// tile's name under the text rule's own clip test. `-albummutant oldfit` (words measured at scale 1) must fail one
        /// of them at 1440x900; and JAK-114's row (no name smaller than it has to be), which `-albummutant ruledfit` must fail at
        /// 1366x768.
        /// </summary>
        private IEnumerator AlbumLongNamesCheck(string folder, Action<string, bool> report)
        {
            void Report(string what, bool ok) => report("JAK-110: " + what, ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            var album = _album;
            _campaign.Start(CampaignState.Starters[0]);
            var p = _campaign.Profile!;
            p.AlbumOpened = true;
            p.Seen.Add("album-gift");
            p.Seen.Add("album-tip:front");
            var c = p.Collection;
            foreach (var x in c.All.ToList()) c.Remove(x);
            // The fixed set: the two named cards, then the closest calls (a word that fits the box at scale 1 within 4 units of
            // its edge, at the first size from the tile's own down to the floor where it fits), ties by name.
            var font = Typography.Font(Typography.FaceOf(TextRole.Small));
            int top = UiTheme.Size(TextRole.Small);
            const float box = 96;
            float Closest(string name)
            {
                float worst = 0;
                foreach (var word in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    for (int fs = top; fs >= UiTheme.Floor; fs--)
                    {
                        float w = Ui.LineWidth(word, font, fs);
                        if (w <= box) { worst = Math.Max(worst, w); break; }
                    }
                return worst;
            }
            var cards = _cardPack!.All.Where(k => k.Alias == 0 && !string.IsNullOrEmpty(k.Name)).GroupBy(k => k.Name).Select(g => g.OrderBy(k => k.Code).First()).ToList();
            var named = new[] { "Polymerization", "Two-Pronged Attack" }.Select(n => cards.FirstOrDefault(k => k.Name == n)).Where(k => k != null).Select(k => k!).ToList();
            var close = cards.Where(k => !named.Contains(k)).Select(k => (k, w: Closest(k.Name))).Where(x => x.w > box - 4)
                .OrderByDescending(x => x.w).ThenBy(x => x.k.Name, StringComparer.Ordinal).Take(25 - named.Count).Select(x => x.k).ToList();
            var set = named.Concat(close).ToList();
            foreach (var k in set)
                c.Insert(new CardCopy { Code = k.Code, Rarity = Rarity.Common, Grade = 7, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++, Source = CopySource.Pack, Paid = 10, Printed = "2002-03" });
            _campaign.Save();
            Debug.Log($"album check: JAK-110's cards ({set.Count}): {string.Join(", ", set.Select(k => k.Name))}");
            album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            album.DebugClearFilters();
            album.DebugSort(AlbumSort.Name, false);
            if (!album.DebugGrid) album.DebugToggleGrid();
            yield return Frames(3);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "album-grid-long-names.png"));
            yield return TextRule("album-grid-long-names", Report);
            var names = album.DebugTileNameTexts;
            // How the words' widths as drawn (the text's own settings, which the fit and the text rule both measure with since
            // JAK-114) compare with whole pixels at scale 1 (what the rule used to measure): logged, so a size where they part
            // is seen, and a run there proves something.
            {
                var gen = new TextGenerator();
                float most = 0;
                string mostAt = "";
                foreach (var t in names)
                {
                    float ppu = t.pixelsPerUnit;
                    var own = t.GetGenerationSettings(Vector2.zero);
                    own.resizeTextForBestFit = false; own.horizontalOverflow = HorizontalWrapMode.Overflow; own.verticalOverflow = VerticalWrapMode.Overflow; own.richText = false;
                    var rule = own;
                    rule.scaleFactor = 1;
                    rule.fontSize = Mathf.RoundToInt(t.fontSize * ppu);
                    foreach (var word in System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        float a = gen.GetPreferredWidth(word, own) / ppu, b = gen.GetPreferredWidth(word, rule) / ppu;
                        if (Mathf.Abs(a - b) > Mathf.Abs(most)) { most = a - b; mostAt = $"\"{word}\" at {t.fontSize}: {a:0.##} as drawn, {b:0.##} at whole pixels"; }
                    }
                }
                Debug.Log($"album check: JAK-110 measures at {Screen.width}x{Screen.height} ({(names.Count > 0 ? names[0].pixelsPerUnit : 0):0.###} px a unit): the widest gap between the words' widths as drawn and at whole pixels {most:0.##}{(mostAt.Length > 0 ? " (" + mostAt + ")" : "")}");
            }
            var clipped = names.Select(t => (t, why: Clip(t))).Where(x => x.why != null).Select(x => $"\"{x.t.text}\" at {x.t.fontSize}: {x.why}").ToList();
            bool hasNamed = named.Count == 2 && named.All(k => names.Any(t => t.text.StartsWith(k.Name.Substring(0, 6))));
            Report($"{names.Count} grid tiles named with long single words ({set.Count} cards, Polymerization and Two-Pronged Attack among them: {hasNamed}; window {Screen.width}x{Screen.height}, "
                   + $"{(names.Count > 0 ? names[0].pixelsPerUnit : 0):0.###} px a unit): {clipped.Count} names clipped{(clipped.Count > 0 ? ": " + string.Join("; ", clipped.Take(4)) : "")}",
                names.Count == set.Count && set.Count >= 20 && hasNamed && clipped.Count == 0);
            // JAK-114: and no name is smaller than it has to be: one size up, a word or the wrapped lines no longer fit as drawn.
            // (A name cut with "…" is at the floor because it fits at no size.)
            {
                var gen = new TextGenerator();
                bool Fits(Text t, int fs)
                {
                    float ppu = t.pixelsPerUnit;
                    var box = t.rectTransform.rect.size;
                    var s = t.GetGenerationSettings(new Vector2(box.x, 0));
                    s.resizeTextForBestFit = false; s.fontSize = fs; s.horizontalOverflow = HorizontalWrapMode.Wrap; s.verticalOverflow = VerticalWrapMode.Overflow;
                    if (gen.GetPreferredHeight(t.text, s) / ppu > box.y + 1) return false;
                    s = t.GetGenerationSettings(Vector2.zero);
                    s.resizeTextForBestFit = false; s.fontSize = fs; s.horizontalOverflow = HorizontalWrapMode.Overflow; s.verticalOverflow = VerticalWrapMode.Overflow; s.richText = false;
                    return System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "").Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .All(w => gen.GetPreferredWidth(w, s) / ppu <= box.x);
                }
                var shrunk = names.Where(t => t.fontSize < top && !t.text.Contains("…")).ToList();
                var early = shrunk.Where(t => Fits(t, t.fontSize + 1)).Select(t => $"\"{t.text}\" at {t.fontSize}, fits at {t.fontSize + 1}").ToList();
                Report($"JAK-114: no tile name is smaller than it has to be at {Screen.width}x{Screen.height} ({shrunk.Count} of {names.Count} shrunk and not cut): {early.Count} too small{(early.Count > 0 ? ": " + string.Join("; ", early.Take(4)) : "")}",
                    names.Count == set.Count && early.Count == 0);
            }
            album.DebugToggleGrid();
            yield return Frames(2);
            album.Close();
            yield return Frames(2);
        }

        /// <summary>
        /// `-albumcheck`'s JAK-43 rows (docs/dev/ALBUM-NEXT-SPEC-2026-11-29.md, "JAK-43 build interfaces"; ALBUM-NEXT-AUDIO 4.3,
        /// ART 5, DESIGN 4.1-4.2, UI 10): the page-turn sounds (a full variant, never the same twice running, the fast ones
        /// while held, nothing under 0.12 s, backward lower, grid / layout / shelf keep flip); the arrival sweep (Rare and up
        /// only, staggered, none in grid / foils off / reduced motion / held turns, input never waits, keys cleared on close);
        /// the view kept across a reload of the save (sort, order, layout, Every copy, shelf, its sorts; filters and search
        /// empty; Front first); the # tags (chips, the Reading line, #slab = the Slabs chip, #missing CODE, an unknown tag's
        /// hint); a trade that completes a set says so in the panel; the Trader row's hint and its disabled button. Own saves.
        /// </summary>
        private IEnumerator AlbumPolishCheck(string folder, Action<string, bool> report, Keyboard keys)
        {
            void Report(string what, bool ok) => report("JAK-43: " + what, ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", report);
                yield return null;
            }
            var album = _album;
            AlbumScreen.DebugNewSession();
            AlbumScreen.DebugSkipCoverMoment = true;
            AlbumScreen.DebugHoldStamps = true;
            AlbumScreen.DebugHoldSpreads = true;
            FxSettings.ReducedMotionOverride = false;
            CardFoil.Override = CardFoil.Display.On;
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            var printings = _campaign.Printings!;
            profile.AlbumOpened = true;
            profile.AlbumLastSeen = c.All.Select(x => x.Id).DefaultIfEmpty(0).Max();
            profile.Seen.Add("album-tip:front");
            CardCopy Add(uint code, Rarity rarity, int grade, int paid, int slab = 0)
            {
                var copy = new CardCopy { Code = code, Rarity = rarity, Grade = grade, Slab = slab, Floor = slab, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++, Source = CopySource.Pack, Paid = paid, Printed = "2002-03" };
                c.Insert(copy);
                return copy;
            }
            // 240 more cards (13+ spreads): every third a Rare or better, a few slabs and Secret Rares.
            var fill = _cardPack!.All.Where(k => k.Alias == 0 && k.Code < 100000000 && !c.Owns(k.Code)).Select(k => k.Code).Take(240).ToList();
            var looks = new[] { Rarity.Common, Rarity.Common, Rarity.SuperRare, Rarity.Common, Rarity.ShortPrint, Rarity.UltraRare, Rarity.Common, Rarity.Rare, Rarity.SecretRare };
            for (int i = 0; i < fill.Count; i++) Add(fill[i], looks[i % looks.Length], 6 + i % 4, 30, slab: i % 17 == 0 ? 8 : 0);
            _campaign.Save();
            List<(string kind, uint code, int copy, string theme)> Cards() => album.DebugPockets.Where(p => p.kind == "Card").ToList();

            // ---- The page-turn sounds (AUDIO 4.3) ---------------------------------------------------------------------------
            Report($"the output is muted before any sound row (Sounds.OutputMuted {Sounds.OutputMuted})", Sounds.OutputMuted);
            if (!Sounds.OutputMuted) yield break;
            album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            album.DebugSelectIndex(0);
            yield return Frames(2);
            List<SoundLogEntry> Turns() => Sounds.Log.Where(e => e.Played && (e.Name.StartsWith("pageturn") || e.Name == "flip")).ToList();
            string Names(List<SoundLogEntry> l) => string.Join(", ", l.Select(e => $"{e.Name}@{e.Pitch:0.000}"));
            bool Full(string n) => n == "pageturn" || n == "pageturn_2" || n == "pageturn_3";
            bool Fast(string n) => n == "pageturn_fast" || n == "pageturn_fast_2";
            yield return new WaitForSecondsRealtime(0.7f);
            Sounds.ClearLog();
            yield return Press(Key.E);
            yield return new WaitForSecondsRealtime(0.3f);
            var one = Turns();
            Report($"one E: exactly one full page turn, Interface, pitch 0.97-1.03, no flip ({Names(one)}; spread {album.DebugShown + 1})",
                one.Count == 1 && Full(one[0].Name) && one[0].Group == SoundGroup.Interface && one[0].Pitch >= 0.97f && one[0].Pitch <= 1.03f && album.DebugShown == 1);
            yield return new WaitForSecondsRealtime(0.7f);
            Sounds.ClearLog();
            yield return Press(Key.Q);
            yield return new WaitForSecondsRealtime(0.3f);
            var back = Turns();
            Report($"one Q: one full turn, backward pitch 0.912-0.968 ({Names(back)})", back.Count == 1 && Full(back[0].Name) && back[0].Pitch >= 0.912f && back[0].Pitch <= 0.968f);
            // Two presses closer than 0.12 s: the second turns the page but makes no sound.
            yield return new WaitForSecondsRealtime(0.7f);
            Sounds.ClearLog();
            float t0 = Time.unscaledTime;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
            yield return Frames(1);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(1);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
            yield return Frames(1);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            float dt = Time.unscaledTime - t0;
            yield return new WaitForSecondsRealtime(0.3f);
            var quick = Turns();
            Report($"two E presses {dt * 1000:0} ms apart: two turns (spread {album.DebugShown + 1}), one sound ({Names(quick)})",
                dt < 0.12f && quick.Count == 1 && Full(quick[0].Name) && album.DebugShown == 2);
            // Held E for 2 s: a full turn, then the fast ones; never two within 0.12 s; the repeat fade.
            album.DebugSelectIndex(0);
            yield return new WaitForSecondsRealtime(0.7f);
            Sounds.ClearLog();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
            yield return new WaitForSecondsRealtime(2.0f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(3);
            var held = Turns();
            var gapsHeld = held.Zip(held.Skip(1), (a, b) => b.Time - a.Time).ToList();
            var fasts = held.Where(e => Fast(e.Name)).ToList();
            Report($"held E 2 s: {held.Count} sounds, the first full, the rest fast ({Names(held)}); closest {(gapsHeld.Count > 0 ? gapsHeld.Min() * 1000 : 0):0} ms apart; the last fast at {(fasts.Count > 1 ? fasts.Last().Volume / fasts.First().Volume : 0):0.00} x the first",
                held.Count >= 5 && Full(held[0].Name) && held.Skip(1).All(e => Fast(e.Name)) && gapsHeld.All(g => g >= 0.12f) && fasts.Count >= 3 && fasts.Last().Volume <= 0.55f * fasts.First().Volume);
            // Ten turns 0.5 s apart: never the same full variant twice running.
            album.DebugSelectIndex(0);
            yield return new WaitForSecondsRealtime(0.7f);
            Sounds.ClearLog();
            for (int i = 0; i < 10; i++)
            {
                yield return Press(i % 2 == 0 ? Key.E : Key.Q);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            var ten = Turns();
            bool repeats = ten.Zip(ten.Skip(1), (a, b) => a.Name == b.Name).Any(x => x);
            Report($"ten turns 0.5 s apart: {ten.Count} full turns, never the same variant twice running ({string.Join(" ", ten.Select(e => e.Name.Replace("pageturn", "p")))}), all three used",
                ten.Count == 10 && ten.All(e => Full(e.Name)) && !repeats && ten.Select(e => e.Name).Distinct().Count() == 3);
            // Grid pages, the layout toggle and the Sets shelf keep flip.
            yield return new WaitForSecondsRealtime(0.5f);
            Sounds.ClearLog();
            yield return Press(Key.G);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Press(Key.E);
            yield return new WaitForSecondsRealtime(0.3f);
            var grid = Turns();
            yield return Press(Key.G);
            yield return new WaitForSecondsRealtime(0.3f);
            album.DebugShelf(false);
            yield return new WaitForSecondsRealtime(0.3f);
            Sounds.ClearLog();
            yield return Press(Key.T);
            yield return new WaitForSecondsRealtime(0.3f);
            var shelfTurn = Turns();
            Report($"the layout toggle and a grid page keep flip ({Names(grid)}); the shelf's Sets / Themes switch too ({Names(shelfTurn)})",
                grid.Count == 2 && grid.All(e => e.Name == "flip") && shelfTurn.Count == 1 && shelfTurn[0].Name == "flip");
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            album.DebugSelectIndex(0);
            // Reduced motion: the swap is instant and the same full turn plays.
            FxSettings.ReducedMotionOverride = true;
            yield return new WaitForSecondsRealtime(0.7f);
            Sounds.ClearLog();
            yield return Press(Key.E);
            bool instant = !album.DebugTurning && album.DebugShown == 1;
            var reduced = Turns();
            Report($"reduced motion: E swaps at once ({instant}) and a full turn still plays ({Names(reduced)})", instant && reduced.Count == 1 && Full(reduced[0].Name));
            FxSettings.ReducedMotionOverride = false;

            // ---- The arrival sweep (ART 5) ------------------------------------------------------------------------------------
            CardFoil.FixedLight = CardFoil.IdleLight; // the light holds still: only the sweep moves a pixel
            album.DebugSelectIndex(0);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Press(Key.E);
            for (int i = 0; i < 60 && album.DebugTurning; i++) yield return null;
            // Mid-sweep for every pocket: the last starts 255 ms after the arrival, the first ends at 480 ms.
            yield return new WaitForSecondsRealtime(0.33f);
            var sweep = album.DebugLastSweep.ToList();
            var view = album.DebugPockets;
            var onSpread = Enumerable.Range(18, 18).Where(i => i < view.Count && view[i].kind == "Card").ToList();
            Rarity RarityAt(int i) => c.All.First(x => x.Id == view[i].copy).Rarity;
            var rare = onSpread.Where(i => RarityAt(i) >= Rarity.Rare).ToList();
            var plain = onSpread.Where(i => RarityAt(i) < Rarity.Rare).ToList();
            bool stagger = sweep.All(x => { int local = x.index - 18, page = local / 9, slot = local % 9; float want = 0.045f * (slot % 3 + 3 * page) + 0.015f * (slot / 3); return Mathf.Abs(x.delay - want) < 0.001f; });
            Report($"a turn's arrival sweeps the {rare.Count} Rare-or-better pockets only (swept {string.Join(",", sweep.Select(x => x.index))}; not the {plain.Count} Common / Short Print), staggered 45 ms a column and 15 a row (last {(sweep.Count > 0 ? sweep.Max(x => x.delay) * 1000 : 0):0} ms)",
                rare.Count > 0 && plain.Count > 0 && sweep.Select(x => x.index).OrderBy(i => i).SequenceEqual(rare) && stagger && sweep.Max(x => x.delay) <= 0.2551f);
            // Pixels: mid-sweep against settled, inside each card.
            yield return new WaitForEndOfFrame();
            var mid = ScreenCapture.CaptureScreenshotAsTexture();
            var rects = album.DebugPocketRects.ToDictionary(r => r.index, r => r.screen);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "album-sweep.png"));
            yield return new WaitForSecondsRealtime(1.0f);
            yield return new WaitForEndOfFrame();
            var settled = ScreenCapture.CaptureScreenshotAsTexture();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "album-sweep-settled.png"));
            float Diff(Rect r)
            {
                int x0 = Mathf.Clamp((int)r.xMin + 3, 0, mid.width - 1), x1 = Mathf.Clamp((int)r.xMax - 3, 0, mid.width - 1);
                int y0 = Mathf.Clamp((int)r.yMin + 3, 0, mid.height - 1), y1 = Mathf.Clamp((int)r.yMax - 3, 0, mid.height - 1);
                float sum = 0;
                for (int y = y0; y <= y1; y += 2) for (int x = x0; x <= x1; x += 2)
                {
                    var a = mid.GetPixel(x, y); var b = settled.GetPixel(x, y);
                    sum += Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
                }
                return sum;
            }
            var rareDiff = rare.Where(rects.ContainsKey).Select(i => Diff(rects[i])).ToList();
            var plainDiff = plain.Where(rects.ContainsKey).Select(i => Diff(rects[i])).ToList();
            Report($"the screenshots: every Rare-or-better card changes mid-sweep (least {(rareDiff.Count > 0 ? rareDiff.Min() : -1):0.00}) and no Common or Short Print does (most {(plainDiff.Count > 0 ? plainDiff.Max() : -1):0.000})",
                rareDiff.Count == rare.Count && rareDiff.All(d => d > 0.05f) && plainDiff.Count == plain.Count && plainDiff.All(d => d == 0));
            UnityEngine.Object.Destroy(mid);
            UnityEngine.Object.Destroy(settled);
            Report($"the {sweep.Count} sweeps ran out and left no key behind ({CardFoil.AlbumSweeps} live)", sweep.Count > 0 && CardFoil.AlbumSweeps == 0);
            // Input never waits: E during a sweep turns at once.
            yield return Press(Key.Q);
            yield return new WaitForSecondsRealtime(0.25f);
            int live = CardFoil.AlbumSweeps;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
            yield return Frames(1);
            bool turnedNow = album.DebugTurning;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSecondsRealtime(0.4f);
            Report($"E during a sweep ({live} pockets sweeping) turns that frame (turning {turnedNow})", live > 0 && turnedNow);
            // Held turns: no sweep on the spreads flipped through.
            yield return new WaitForSecondsRealtime(1.0f);
            int swept0 = album.DebugSweeps, skipped0 = album.DebugSweepsSkipped;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
            yield return new WaitForSecondsRealtime(0.75f);
            int heldSweeps = album.DebugSweeps - swept0, heldSkips = album.DebugSweepsSkipped - skipped0;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSecondsRealtime(0.5f);
            int afterRelease = album.DebugSweeps - swept0;
            var stoppedOn = album.DebugShown;
            bool onFinal = album.DebugLastSweep.Count > 0 && album.DebugLastSweep.All(x => x.index / 18 == stoppedOn);
            Report($"held E: the spreads turned through get no sweep ({heldSkips} skipped, {heldSweeps} swept while held); the spread you stop on sweeps once E is let go ({afterRelease}, on spread {stoppedOn + 1}: {onFinal})",
                heldSkips >= 2 && heldSweeps == 0 && afterRelease == 1 && onFinal);
            // A single E held a little past its turn (0.3 s): the spread sweeps when it's let go, not never.
            yield return new WaitForSecondsRealtime(1.0f);
            int swept2 = album.DebugSweeps;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Q));
            yield return new WaitForSecondsRealtime(0.27f);
            bool pending = album.DebugSweepPending;
            int whileHeld = album.DebugSweeps - swept2;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"one Q held 0.27 s: no sweep while held ({whileHeld}, waiting {pending}), then the spread sweeps on release ({album.DebugSweeps - swept2})",
                whileHeld == 0 && pending && album.DebugSweeps - swept2 == 1);
            // A redraw mid-sweep (the wishlist star) keeps the sweep running and doesn't start it again.
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Press(Key.E);
            for (int i = 0; i < 60 && album.DebugTurning; i++) yield return null;
            yield return new WaitForSecondsRealtime(0.1f);
            int sweepsMid = album.DebugSweeps, liveMid = CardFoil.AlbumSweeps;
            yield return Press(Key.W);
            yield return Frames(2);
            int liveAfterRedraw = CardFoil.AlbumSweeps;
            yield return Press(Key.W);
            Report($"a redraw mid-sweep (W twice) keeps the {liveMid} running ({liveAfterRedraw} after the first W) and starts none again ({album.DebugSweeps - sweepsMid})",
                liveMid > 0 && liveAfterRedraw == liveMid && album.DebugSweeps == sweepsMid);
            // Grid, foils off, reduced motion: none.
            album.DebugSelectIndex(40);
            yield return Frames(2);
            yield return Press(Key.G);
            yield return Press(Key.Home);
            yield return Frames(2);
            int gridSweeps = CardFoil.AlbumSweeps;
            yield return Press(Key.G);
            yield return new WaitForSecondsRealtime(0.8f);
            CardFoil.Override = CardFoil.Display.Off;
            yield return Press(Key.End);
            yield return Frames(2);
            int offSweeps = CardFoil.AlbumSweeps;
            CardFoil.Override = CardFoil.Display.On;
            FxSettings.ReducedMotionOverride = true;
            yield return Press(Key.Home);
            yield return Frames(2);
            int rmSweeps = CardFoil.AlbumSweeps;
            FxSettings.ReducedMotionOverride = false;
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Press(Key.End);
            yield return Frames(2);
            int onSweeps = CardFoil.AlbumSweeps;
            Report($"no sweep in grid mode ({gridSweeps}), with foils off ({offSweeps}) or under reduced motion ({rmSweeps}); the same jump with them on sweeps ({onSweeps})",
                gridSweeps == 0 && offSweeps == 0 && rmSweeps == 0 && onSweeps > 0);
            yield return Press(Key.Home);
            int liveAtClose = CardFoil.AlbumSweeps;
            album.Close();
            yield return Frames(2);
            Report($"closing the Album mid-sweep ({liveAtClose} live) clears its key range ({CardFoil.AlbumSweeps} left; any key of it in Prizes: {CardFoil.Prizes.Keys.Any(CardFoil.IsAlbumKey)})",
                liveAtClose > 0 && CardFoil.AlbumSweeps == 0 && !CardFoil.Prizes.Keys.Any(CardFoil.IsAlbumKey));
            Report($"Gus's keepsake reveal swept its slab (JAK-41 rows: {album.DebugGusSweeps} reveal sweeps)", album.DebugGusSweeps > 0);
            CardFoil.FixedLight = null;

            // ---- The view kept across a reload (DESIGN 4.1) ------------------------------------------------------------------
            AlbumScreen.DebugNewSession();
            album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            album.DebugSort(AlbumSort.Value, true);
            album.DebugEveryCopy(true);
            yield return Press(Key.G);
            album.DebugFilter("state", "Slabs", true);
            album.DebugSearch("dark");
            album.DebugShelf(true);
            yield return Press(Key.S); // the Themes shelf's sort: Closest to complete
            var kept = album.DebugView;
            album.Close();
            yield return Frames(2);
            var line = File.ReadAllLines(_campaign.SavePath).FirstOrDefault(l => l.StartsWith("albumview ")) ?? "";
            _campaign.DebugReload();
            AlbumScreen.DebugNewSession();
            album.DebugForgetView(); // a relaunch: nothing of the view is left in memory, only the save has it
            profile = _campaign.Profile!;
            c = profile.Collection;
            album.Open();
            yield return Frames(3);
            var tabAfter = album.DebugTab;
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            var after = album.DebugView;
            Report($"the save keeps the view (\"{line}\")", line == "albumview sort=Value desc=1 layout=grid every=1 shelf=themes setsort=release themesort=closest");
            Report($"after a reload and a new session: the first open on Front ({tabAfter}); Cards keeps Value, highest-last, grid, every copy ({after.sort}, {after.desc}, {after.grid}, {after.every}); the shelf Themes by Closest ({after.shelf}, {after.themeSort})",
                tabAfter == AlbumScreen.Tab.Front && after.sort == AlbumSort.Value && after.desc && after.grid && after.every && after.shelf == 1 && after.themeSort == 1 && after.setSort == 0
                && kept.sort == after.sort && kept.grid == after.grid);
            Report($"...and the filters and search are empty (query slabs {album.DebugQuery.SlabsOnly}, search \"{album.DebugSearchText}\", summary \"{album.DebugSummary}\")",
                !album.DebugQuery.SlabsOnly && album.DebugSearchText == "" && album.DebugQuery.Search == "" && Cards().Count == c.Total);
            yield return Shot("view-kept");
            // Back to the defaults: no line is written.
            album.DebugSort(AlbumSort.SetNumber, false);
            album.DebugEveryCopy(false);
            yield return Press(Key.G);
            album.DebugShelf(false);
            album.DebugShelf(true);
            for (int i = 0; i < 3; i++) yield return Press(Key.S);
            album.DebugShelf(false);
            album.Close();
            yield return Frames(2);
            var defaults = File.ReadAllLines(_campaign.SavePath).Any(l => l.StartsWith("albumview"));
            Report($"the view back at v1's defaults writes no albumview line ({!defaults})", !defaults);

            // ---- # search tags (DESIGN 4.2, UI 10) -----------------------------------------------------------------------------
            album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            Report($"the search box's placeholder: \"{album.DebugSearchPlaceholder}\"", album.DebugSearchPlaceholder == "Search: name, code or #tag (dragon, MRD, #slab)");
            album.DebugFilter("state", "Slabs", true);
            int slabChip = Cards().Count;
            album.DebugFilter("state", "Slabs", false);
            album.DebugSearch("#slab");
            yield return Frames(2);
            var slabTag = Cards();
            Report($"#slab finds exactly the Slabs chip's cards ({slabTag.Count} = {slabChip}); its chip \"{string.Join(", ", album.DebugTagChips)}\" (not a filter: \"{album.DebugQuery.SlabsOnly}\"); the line \"{album.DebugSummary}\"",
                slabChip > 0 && slabTag.Count == slabChip && album.DebugTagChips.SequenceEqual(new[] { "#slab ×" }) && album.DebugSummary.Contains("Reading: #slab") && !album.DebugSummary.Contains("Set number"));
            yield return Shot("tags-slab");
            album.DebugSearch("#secret -#slab dark");
            yield return Frames(2);
            var mixed = Cards();
            Report($"\"#secret -#slab dark\": chips {string.Join(", ", album.DebugTagChips)}; \"{album.DebugSummary}\"; {mixed.Count} cards, each a raw Secret Rare named dark",
                album.DebugTagChips.SequenceEqual(new[] { "#secret ×", "-#slab ×" }) && album.DebugSummary.Contains("Reading: #secret · -#slab · name 'dark'")
                && mixed.Count > 0 && mixed.All(p => { var x = c.All.First(y => y.Id == p.copy); return x.Rarity == Rarity.SecretRare && !x.IsSlab && (_cardPack.Get(p.code)?.Name ?? "").IndexOf("dark", StringComparison.OrdinalIgnoreCase) >= 0; }));
            yield return Shot("tags-mixed");
            album.DebugRemoveTagChip(0);
            yield return Frames(2);
            Report($"a chip's × takes its word out of the box (\"{album.DebugSearchText}\"; chips {string.Join(", ", album.DebugTagChips)})",
                album.DebugSearchText == "-#slab dark" && album.DebugTagChips.SequenceEqual(new[] { "-#slab ×" }));
            album.DebugSearch("#slab #SLAB #slab's dark");
            yield return Frames(2);
            var dupChips = album.DebugTagChips;
            album.DebugRemoveTagChip(0);
            yield return Frames(2);
            Report($"\"#slab #SLAB #slab's dark\": one chip ({string.Join(", ", dupChips)}); its × takes every spelling out (\"{album.DebugSearchText}\")",
                dupChips.SequenceEqual(new[] { "#slab ×" }) && album.DebugSearchText == "dark");
            album.DebugSearch("#shiny");
            yield return Frames(2);
            Report($"an unknown tag is ignored ({Cards().Count} of {c.Distinct} cards) and the line says the nearest (\"{album.DebugSummary}\")",
                Cards().Count == c.Distinct && album.DebugSummary.StartsWith("No tag #shiny: did you mean #") && album.DebugTagChips.Count == 0);
            yield return Shot("tags-unknown");
            album.DebugSearch("#missing");
            yield return Frames(2);
            Report($"#missing alone: \"{album.DebugSummary}\"", album.DebugSummary == "Add a set code: #missing MRD");
            var openSets = album.DebugIndex!.Sets.Where(x => !x.Sealed && x.Owned < x.Total).ToList();
            var mrd = openSets.FirstOrDefault(x => x.Set.Info.Code == "MRD") ?? openSets.FirstOrDefault();
            if (mrd == null) Report("an open set with a missing card", false);
            else
            {
                var code = mrd.Set.Info.Code;
                album.DebugSearch($"#missing {code}");
                yield return Frames(2);
                var said = album.DebugSummary;
                album.DebugSearchEnter();
                yield return Frames(3);
                var (owned, total) = _campaign.SetProgress(mrd.Set);
                var ghosts = album.DebugPockets.Count(p => p.kind == "Ghost");
                Report($"#missing {code}: \"{said}\"; Enter opens {album.DebugOpenSet?.Set.Info.Name} on Missing only (filter {album.DebugCheckFilterValue}) with {album.DebugPockets.Count} pockets, all ghosts ({ghosts}) = the shop row's missing {total - owned}",
                    said == $"Enter opens {mrd.Set.Info.Name} on Missing only." && album.DebugTab == AlbumScreen.Tab.Sets && album.DebugOpenSet?.Set.Info.Code == code
                    && album.DebugCheckFilterValue == 1 && album.DebugPockets.Count == total - owned && ghosts == total - owned && album.DebugCursor == 0);
                yield return Shot("tags-missing");
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                yield return Frames(2);
                Report($"back on Cards after the jump ({album.DebugMissingJumps}) the box keeps \"{album.DebugSearchText}\"", album.DebugMissingJumps > 0 && album.DebugSearchText == $"#missing {code}");
            }
            {
                album.DebugShelf(true); // the Themes shelf chosen
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                album.DebugSearch($"#missing {mrd?.Set.Info.Code ?? "MRD"}");
                album.DebugSearchEnter();
                yield return Frames(2);
                album.Close();
                yield return Frames(2);
                var shelfLine = File.ReadAllLines(_campaign.SavePath).FirstOrDefault(l => l.StartsWith("albumview ")) ?? "";
                Report($"a #missing jump leaves the chosen shelf kept (\"{shelfLine}\")", shelfLine.Contains("shelf=themes"));
                album.Open();
                yield return Frames(3);
                album.DebugShelf(false);
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                yield return Frames(2);
            }
            album.DebugSearch("#missing ZZZ");
            yield return Frames(2);
            Report($"#missing with a code no open set has: \"{album.DebugSummary}\"", album.DebugSummary == "No open set has the code ZZZ.");
            album.DebugSearch("");
            album.Close();
            yield return Frames(2);

            // ---- Find in packs, shared: the Trader row's hint and its disabled button; a trade that completes a set ----------
            {
                profile.Tokens = 5;
                var shop = _campaign.Shelves()?.OnSale ?? new List<PackSet>();
                int year = _campaign.ShopYear;
                // A small set on sale, every card but one owned; the last one the Trader will trade for.
                PackSet? target = null;
                uint last = 0;
                foreach (var set in shop.Where(st => st.Pool.Count > 0 && _campaign.SetProgress(st).total > 0).OrderBy(st => st.Pool.Values.SelectMany(x => x).Distinct().Count()))
                {
                    var codes = set.Pool.Values.SelectMany(x => x).Distinct().ToList();
                    var lastCode = codes.FirstOrDefault(k => !c.Owns(k) && CardTrader.Blocked(k, profile, year, printings, _cardPack) == null && CardTrader.Cost(k, printings, _cardPack) <= 5);
                    if (lastCode == 0 || profile.SetsDone.ContainsKey(set.Info.Code)) continue;
                    target = set;
                    last = lastCode;
                    foreach (var pair in set.Pool) foreach (var k in pair.Value.Distinct()) if (k != lastCode && !c.Owns(k)) Add(k, pair.Key, 7, 10);
                    break;
                }
                _campaign.Save();
                album.Open();
                yield return Frames(3);
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                yield return Frames(2);
                if (target == null) Report("a set on sale to finish with one trade", false);
                else
                {
                    album.DebugOpenFind(last);
                    yield return Frames(3);
                    var hintPack = album.DebugFindHint;
                    yield return Press(Key.UpArrow);
                    var hintTrader = album.DebugFindHint;
                    Report($"the panel's hint follows the cursor: on a pack row \"{hintPack}\", on the Trader's row \"{hintTrader}\" (on it {album.DebugFindOnTrader})",
                        hintPack.Contains("Enter buy") && album.DebugFindOnTrader && hintTrader.Contains("Enter or T trade") && !hintTrader.Contains("Enter buy"));
                    yield return Press(Key.T);
                    yield return Frames(2);
                    yield return Press(Key.Enter);
                    yield return Frames(5);
                    var msg = album.DebugFindMessage;
                    var lines = msg.Split('\n');
                    Report($"a trade that completes {target.Info.Name}: the panel's message says it on its second line (\"{System.Text.RegularExpressions.Regex.Replace(msg, "<.*?>", "").Replace("\n", " / ")}\"); the set done {profile.SetsDone.ContainsKey(target.Info.Code)}",
                        lines.Length == 2 && lines[0].StartsWith("Traded ") && lines[1].Length > 0 && profile.SetsDone.ContainsKey(target.Info.Code) && album.DebugFindOpen);
                    yield return Shot("trader-set-complete");
                    yield return Press(Key.Escape);
                }
                // A disabled row: no tooltip over its words.
                profile.Tokens = 1;
                var dear = _cardPack.All.Where(k => k.Alias == 0 && k.Code < 100000000 && !c.Owns(k.Code)).FirstOrDefault(k => CardTrader.Cost(k.Code, printings, _cardPack) >= 2);
                if (dear != null)
                {
                    album.DebugOpenFind(dear.Code);
                    yield return Frames(3);
                    var row = album.DebugTraderRow;
                    Report($"a disabled Trader row carries its reason as its words (\"{row.label}\") and no tooltip over them ({album.DebugTraderTip})", row.shown && !row.on && !album.DebugTraderTip && row.label.StartsWith("Can't trade"));
                    yield return Press(Key.Escape);
                }
                album.Close();
                yield return Frames(2);
                Report($"DebugRevealLog is gone ({typeof(AlbumScreen).GetField("DebugRevealLog") == null})", typeof(AlbumScreen).GetField("DebugRevealLog") == null);
            }
            // ---- The Front tab sweeps on arrival too: the showcase and the hero, the stands; it waits for the closed cover -------
            {
                CardFoil.FixedLight = CardFoil.IdleLight;
                AlbumScreen.DebugNewSession();
                album.Open();
                yield return Frames(1);
                bool openWaits = album.DebugSweepPending && CardFoil.AlbumSweeps == 0;
                for (int i = 0; i < 60 && album.DebugSweepPending; i++) yield return null;
                var show = album.DebugShowcase;
                Rarity? RarityOfId(int id) => id == 0 ? (Rarity?)null : c.All.FirstOrDefault(x => x.Id == id)?.Rarity;
                var wantStops = show.Select((s2, i) => (stop: 1000 + i, r: RarityOfId(s2.copy))).Where(x => x.r >= Rarity.Rare).Select(x => x.stop).OrderBy(x => x).ToList();
                var plainStops = show.Select((s2, i) => (stop: 1000 + i, r: RarityOfId(s2.copy))).Where(x => x.r != null && x.r < Rarity.Rare).Select(x => x.stop).ToList();
                var frontSwept = album.DebugLastSweep.Select(x => x.index).OrderBy(x => x).ToList();
                Report($"the Album's opening waits past its first frames ({openWaits}), then the Front's first spread sweeps its Rare-or-better hero and showcase cards only (swept {string.Join(",", frontSwept)}; want {string.Join(",", wantStops)}; {plainStops.Count} plain)",
                    album.DebugTab == AlbumScreen.Tab.Front && wantStops.Count > 0 && frontSwept.SequenceEqual(wantStops) && openWaits);
                int liveFront = CardFoil.AlbumSweeps;
                yield return new WaitForSecondsRealtime(0.3f);
                int liveFront2 = CardFoil.AlbumSweeps;
                yield return new WaitForEndOfFrame();
                var fMid = ScreenCapture.CaptureScreenshotAsTexture();
                var fRects = album.DebugArrivalRects.ToDictionary(r => r.index, r => r.screen);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "album-sweep-front.png"));
                yield return new WaitForSecondsRealtime(1.0f);
                yield return new WaitForEndOfFrame();
                var fSettled = ScreenCapture.CaptureScreenshotAsTexture();
                float FDiff(Rect r)
                {
                    int x0 = Mathf.Clamp((int)r.xMin + 3, 0, fMid.width - 1), x1 = Mathf.Clamp((int)r.xMax - 3, 0, fMid.width - 1);
                    int y0 = Mathf.Clamp((int)r.yMin + 3, 0, fMid.height - 1), y1 = Mathf.Clamp((int)r.yMax - 3, 0, fMid.height - 1);
                    float sum = 0;
                    for (int y = y0; y <= y1; y += 2) for (int x = x0; x <= x1; x += 2)
                    { var a = fMid.GetPixel(x, y); var b = fSettled.GetPixel(x, y); sum += Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b); }
                    return sum;
                }
                var fRare = wantStops.Where(fRects.ContainsKey).Select(st => FDiff(fRects[st])).ToList();
                var fPlain = plainStops.Where(fRects.ContainsKey).Select(st => FDiff(fRects[st])).ToList();
                Debug.Log($"album check: (front sweep: live {liveFront} then {liveFront2}; rects {string.Join(" ", fRects.Select(kv => $"{kv.Key}@{kv.Value.xMin:0},{kv.Value.yMin:0}"))}; diffs {string.Join(" ", wantStops.Select(st => fRects.ContainsKey(st) ? $"{st}:{FDiff(fRects[st]):0.00}" : $"{st}:none"))})");
                Report($"...and on screen: the swept Front cards change mid-sweep (least {(fRare.Count > 0 ? fRare.Min() : -1):0.00}), the plain ones don't (most {(fPlain.Count > 0 ? fPlain.Max() : -1):0.000})",
                    fRare.Count == wantStops.Count && fRare.All(d => d > 0.05f) && fPlain.All(d => d == 0));
                UnityEngine.Object.Destroy(fMid);
                UnityEngine.Object.Destroy(fSettled);
                album.DebugFrontJump(album.DebugShelfSpread);
                yield return Frames(2);
                var stands = album.DebugStands;
                var standRare = stands.Select((s2, i) => (stop: 2000 + i, r: RarityOfId(s2.copy))).Where(x => x.r >= Rarity.Rare).Select(x => x.stop).OrderBy(x => x).ToList();
                var standSwept = album.DebugLastSweep.Select(x => x.index).Where(x => x >= 2000 && x < 3000).OrderBy(x => x).ToList();
                var standShown = standRare.Where(album.DebugFrontStops.Contains).ToList();
                Report($"the shelf spread sweeps its Rare-or-better slabs (swept {string.Join(",", standSwept)}; want {string.Join(",", standShown)})",
                    standShown.Count > 0 && standSwept.SequenceEqual(standShown));
                album.Close();
                yield return Frames(2);
                // The closed cover: the sweep waits under it and runs once it's open.
                AlbumScreen.DebugNewSession();
                AlbumScreen.DebugSkipCoverMoment = false;
                album.Open();
                yield return Frames(3);
                bool cover = album.DebugCoverShown, waiting = album.DebugSweepPending;
                int sweepsUnder = CardFoil.AlbumSweeps;
                for (int i = 0; i < 120 && album.DebugCoverShown; i++) yield return null;
                yield return Frames(3);
                Report($"under the closed cover ({cover}) the Front's sweep waits ({waiting}, {sweepsUnder} running) and runs once it's open ({CardFoil.AlbumSweeps} running)",
                    cover && waiting && sweepsUnder == 0 && CardFoil.AlbumSweeps > 0);
                AlbumScreen.DebugSkipCoverMoment = true;
                album.Close();
                yield return Frames(2);
                CardFoil.FixedLight = null;
            }
            // ---- Another save in the same run reads its own view (never the last save's) ---------------------------------------
            {
                album.Open();
                yield return Frames(3);
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                album.DebugSort(AlbumSort.Value, true);
                album.Close();
                yield return Frames(2);
                _campaign.Start(CampaignState.Starters[1]);
                _campaign.Profile!.AlbumOpened = true;
                album.Open();
                yield return Frames(3);
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                var fresh = album.DebugView;
                Report($"a new save started in the same run opens with its own (v1) view: {fresh.sort}, highest-last {fresh.desc}, grid {fresh.grid}", fresh.sort == AlbumSort.SetNumber && !fresh.desc && !fresh.grid && !fresh.every);
                album.Close();
                yield return Frames(2);
            }
            CardFoil.Override = null;
            FxSettings.ReducedMotionOverride = null;
        }

        /// <summary>
        /// The Card Trader's row in the Album's Find in packs (docs/dev/EDITOR-TOKENS-SPEC-2026-11-29.md; the owner's decision:
        /// the same row as the deck editor's, no pool, exactly CardTrader.Trade): rows (b)-(e) of -editorcheck's, mirrored, and
        /// (g), a copy at the Grading Desk counted as the Trader counts it. The album is open on its Cards tab.
        /// </summary>
        private IEnumerator AlbumTraderRows(Action<string, bool> Report, Func<string, IEnumerator> Shot, Func<Key[], IEnumerator> Press, Func<int, IEnumerator> Frames)
        {
            var album = _album;
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            var printings = CardFoil.Printings;
            string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");
            if (printings == null || !album.IsOpen) { Report($"(trader) the album is open ({album.IsOpen}) with printings", false); yield break; }
            int shopYear = _campaign.ShopYear;
            int savedTokens = profile.Tokens;
            profile.Tokens = 5;
            string? Blocked(uint code) => CardTrader.Blocked(code, profile, shopYear, printings, _cardPack!);
            int Cost(uint code) => CardTrader.Cost(code, printings, _cardPack!);
            string OwnLine() => album.DebugFindText.Split('\n').FirstOrDefault(l => l.StartsWith("You ")) ?? "";
            var bases = _cardPack!.All.Where(k => k.Alias == 0 && k.Code < 100000000).OrderBy(k => k.Code).ToList();
            var onSale = (_campaign.Shelves()?.OnSale ?? new List<PackSet>()).SelectMany(st => st.Pool.Values.SelectMany(x => x)).Distinct();
            var cardA = onSale.Where(k => c.Owned(k) == 0 && Blocked(k) == null && album.DebugOffers(k).Any(o => o.onSale)).Select(k => _cardPack.Get(k)).FirstOrDefault(k => k != null && k.Alias == 0);
            var cardB = bases.FirstOrDefault(k => k.Code != cardA?.Code && c.Owned(k.Code) == 0 && Blocked(k.Code) == null && Cost(k.Code) >= 2);
            var cardC = bases.FirstOrDefault(k => c.Owned(k.Code) >= Collection.DeckCopies);
            if (cardA == null || cardB == null || cardC == null) { Report($"(trader) cards to trade for (A {cardA?.Name}, B {cardB?.Name}, C {cardC?.Name})", false); profile.Tokens = savedTokens; yield break; }
            Debug.Log($"album check: (trader: A {cardA.Name} costs {Cost(cardA.Code)}, B {cardB.Name} costs {Cost(cardB.Code)}, C {cardC.Name})");
            IEnumerator Open(CardInfo info)
            {
                album.DebugOpenFind(info.Code);
                yield return Frames(3);
            }

            // (b) no Card Token: no row.
            profile.Tokens = 0;
            yield return Open(cardA);
            var none = album.DebugTraderRow;
            yield return Shot("trader-b-none");
            Report($"(trader b) with 0 Card Tokens the Album's panel has no Card Trader row ({none.shown}) and its hint no T ({!album.DebugFindText.Contains("T trade")})",
                album.DebugFindOpen && !none.shown && !album.DebugFindText.Contains("T trade"));
            yield return Press(new[] { Key.Escape });

            // (c) enough tokens: the row, the pad stop, the Trader's question, the trade.
            profile.Tokens = 5;
            int dp0 = profile.Dp, spent0 = profile.TokensSpent, costA = Cost(cardA.Code), builds0 = album.DebugShelvesBuilds;
            var ids0 = new HashSet<int>(c.CopiesOf(cardA.Code).Select(x => x.Id));
            yield return Open(cardA);
            var rowA = album.DebugTraderRow;
            Report($"(trader c) with 5 tokens the row is on: \"{rowA.label}\" beside \"{rowA.side}\"; the own line \"{OwnLine()}\"; the hint names T",
                rowA.shown && rowA.on && rowA.label == $"Trade {costA} Card Token{(costA == 1 ? "" : "s")} for it" && rowA.side.Contains("You have 5.") && rowA.side.Contains("CARD TRADER")
                && OwnLine() == "You don't own it yet." && album.DebugFindText.Contains("T trade"));
            yield return Shot("trader-c-row");
            {
                var pad = InputSystem.AddDevice<Gamepad>("AlbumTraderPad");
                IEnumerator PadPress(GamepadButton button)
                {
                    pad.MakeCurrent();
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                    yield return Frames(3);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return Frames(3);
                }
                int from = album.DebugFindCursor;
                yield return PadPress(GamepadButton.DpadUp);
                bool onRow = album.DebugFindOnTrader, open = album.DebugFindOpen;
                yield return PadPress(GamepadButton.South);
                yield return Frames(2);
                var asked = album.DebugTradeQuestion;
                Report($"(trader c) pad: from the first pack row (cursor {from}) one d-pad Up is the Trader's row ({onRow}; the panel open {open}); A asks (\"{Plain(asked)}\")",
                    from == 0 && onRow && open && asked.Length > 0);
                if (asked.Length > 0) yield return Press(new[] { Key.Escape });
                InputSystem.RemoveDevice(pad);
                yield return Frames(3);
            }
            yield return Press(new[] { Key.DownArrow });
            yield return Press(new[] { Key.UpArrow });
            bool keyRow = album.DebugFindOnTrader;
            yield return Press(new[] { Key.Enter });
            yield return Frames(2);
            var enterAsked = album.DebugTradeQuestion;
            yield return Shot("trader-e-question");
            yield return Press(new[] { Key.Escape });
            yield return Frames(3);
            Report($"(trader e) Up from the first pack row is the row ({keyRow}); Enter asks \"{Plain(enterAsked)}\"; Esc trades nothing (tokens {profile.Tokens}, owned {c.Owned(cardA.Code)}, DP {dp0} -> {profile.Dp}); the panel stays ({album.DebugFindOpen})",
                keyRow && Plain(enterAsked) == $"Trade {(costA == 1 ? "a Card Token" : $"{costA} Card Tokens")} for {cardA.Name}?" && profile.Tokens == 5
                && c.Owned(cardA.Code) == 0 && profile.Dp == dp0 && album.DebugFindOpen && album.DebugTradeQuestion.Length == 0);
            album.DebugTraderClick();
            yield return Frames(2);
            bool clickAsked = album.DebugTradeQuestion.Length > 0;
            yield return Press(new[] { Key.Escape });
            yield return Frames(2);
            Report($"(trader e) the trade button asks the same ({clickAsked}); cancelled, nothing traded (tokens {profile.Tokens}, owned {c.Owned(cardA.Code)})",
                clickAsked && profile.Tokens == 5 && c.Owned(cardA.Code) == 0);
            yield return Press(new[] { Key.T });
            yield return Frames(2);
            var tAsked = album.DebugTradeQuestion;
            yield return Press(new[] { Key.Enter });
            yield return Frames(5);
            var fresh = c.CopiesOf(cardA.Code).Where(x => !ids0.Contains(x.Id)).ToList();
            var commonest = printings.Commonest(cardA.Code, cardA.Alias);
            Report($"(trader c) T asks (\"{Plain(tAsked)}\") and Enter trades, exactly the Trader's: tokens 5 -> {profile.Tokens} (cost {costA}; spent {spent0} -> {profile.TokensSpent}), one copy ({fresh.Count}) at {(fresh.Count > 0 ? fresh[0].Rarity.ToString() : "-")} (commonest {commonest}), from the shop, paid {(fresh.Count > 0 ? fresh[0].Paid : -1)}; DP unchanged ({dp0} -> {profile.Dp})",
                Plain(tAsked).StartsWith("Trade ") && profile.Tokens == 5 - costA && profile.TokensSpent == spent0 + costA && fresh.Count == 1 && fresh[0].Rarity == commonest
                && fresh[0].Source == CopySource.Shop && fresh[0].Paid == 0 && profile.Dp == dp0);
            var rowAfter = album.DebugTraderRow;
            Report($"(trader c) the panel rebuilt in place: \"{OwnLine()}\", the row \"{rowAfter.side}\", the cursor on the row ({album.DebugFindOnTrader}), \"{album.DebugFindMessage}\"; the status \"{album.DebugStatus}\"",
                album.DebugFindOpen && OwnLine() == TraderScreen.OwnLine(1) + "." && rowAfter.side.Contains($"You have {5 - costA}.") && album.DebugFindOnTrader
                && album.DebugFindMessage == $"Traded {(costA == 1 ? "a Card Token" : $"{costA} Card Tokens")} for {cardA.Name}. You now own 1; {5 - costA} token{(5 - costA == 1 ? "" : "s")} left."
                && album.DebugStatus.StartsWith("Traded "));
            Report($"(trader c) the Album's index rebuilt as after a buy ({builds0} -> {album.DebugShelvesBuilds} builds; {album.DebugIndex?.Stats.Copies} copies, the collection's {c.Total}): the new copy is in it",
                album.DebugShelvesBuilds == builds0 + 1 && album.DebugIndex?.Stats.Copies == c.Total);
            yield return Shot("trader-c-traded");
            yield return Press(new[] { Key.Escape });

            // (d) disabled: too few tokens, and at 3 copies, in the Trader's words.
            profile.Tokens = 1;
            int costB = Cost(cardB.Code);
            yield return Open(cardB);
            var rowB = album.DebugTraderRow;
            yield return Shot("trader-d-too-few");
            yield return Press(new[] { Key.T });
            yield return Frames(2);
            Report($"(trader d) 1 token for {cardB.Name} (costs {costB}): the row is off, \"{rowB.label}\"; T asks nothing ({album.DebugTradeQuestion.Length > 0}) and says why (\"{album.DebugFindMessage}\")",
                rowB.shown && !rowB.on && rowB.label == $"Can't trade: it costs {costB} Card Tokens and you have 1" && album.DebugTradeQuestion.Length == 0
                && album.DebugFindMessage == $"Can't trade: it costs {costB} Card Tokens and you have 1." && profile.Tokens == 1);
            yield return Press(new[] { Key.Escape });
            profile.Tokens = 5;
            yield return Open(cardC);
            var rowC = album.DebugTraderRow;
            Report($"(trader d) {cardC.Name} at {c.Owned(cardC.Code)} copies: the row is off, \"{rowC.label}\"", rowC.shown && !rowC.on && rowC.label == "Can't trade: enough for a deck");
            yield return Press(new[] { Key.Escape });

            // (g) a copy at the Grading Desk: the own line counts it, as the Trader does.
            var deskCard = bases.FirstOrDefault(k => c.Owned(k.Code) == 0 && Blocked(k.Code) == null && k.Code != cardB.Code && (k.Type & CardType.Monster) != 0);
            if (deskCard == null) Report("(trader g) a card for the desk row", false);
            else
            {
                c.Add(deskCard.Code, Rarity.Common, 3, CopySource.Shop, 0, "", "");
                c.CopiesOf(deskCard.Code)[0].ReadyAt = profile.DuelsPlayed + 3;
                yield return Open(deskCard);
                var own = OwnLine();
                var rowD = album.DebugTraderRow;
                yield return Shot("trader-g-desk");
                Report($"(trader g) 3 owned, 1 at the desk: \"{own}\" beside \"{rowD.label}\"",
                    own == "You own 3 (1 at the Grading Desk): enough for a deck, so the Trader won't trade more." && !rowD.on && rowD.label == "Can't trade: enough for a deck");
                yield return Press(new[] { Key.Escape });
            }
            profile.Tokens = savedTokens;
            _campaign.Save();
        }

        /// <summary>
        /// `-albumcheck`'s JAK-40 rows (docs/dev/ALBUM-NEXT-UI-2026-11-29.md section 17, the JAK-40 rows): test saves built
        /// here with filler copies. A fresh save opens on Front at a session's first open (B) with 10 faces, all Odile's
        /// picks; place mode from a Cards pocket (A) and back; Esc cancels; Move swaps, Make hero, Take off (a top copy stays
        /// on show, tagged); a slab hero (one live slab); 6 slabs: shelf A 5 stands, shelf B 1 centred, the ledger, Gus's page
        /// and the inside back cover, no blank page, one live glass; plates (5 rows, 4 with no printing; the plate on the base
        /// and in the panel); the display row on Cards; 0 slabs: dust and Odile's empty line, no buy button; 14 slabs: a case
        /// page of 4 wells, labels at the card floor (the house dropped at 720p); a vanished front copy and plated stand copy;
        /// reduced motion; frame times on the shelf and case spreads; no DP moved.
        /// </summary>
        private IEnumerator AlbumFrontCheck(string folder, Action<string, bool> report, Keyboard keys)
        {
            void Report(string what, bool ok) => report("JAK-40: " + what, ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", report);
                yield return null;
            }
            var album = _album;
            bool small = Screen.height <= 760;
            const int Slot = 1000, Stand = 2000;

            // ---- A fresh save: B opens on Front, all Odile's picks ------------------------------------------------------
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            var printings = _campaign.Printings!;
            profile.AlbumOpened = true; // the first-open scene is v1's row
            profile.AlbumLastSeen = c.All.Select(x => x.Id).DefaultIfEmpty(0).Max();
            _campaign.Save();
            CardCopy Add(uint code, Rarity rarity, int grade, int paid, int slab = 0, string set = "")
            {
                // The copy's printed month is its set's (a modern set's slab no longer reads 2002: JAK-43 leftover).
                var prefix = set.Length > 0 ? PrintingIndex.SetPrefix(set) : "";
                var printed = prefix.Length > 0 && printings.Sets.TryGetValue(prefix, out var si) && si.Date.Length >= 7 ? si.Date.Substring(0, 7) : "2002-03";
                var copy = new CardCopy { Code = code, Rarity = rarity, Grade = grade, Slab = slab, Floor = slab, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++, Source = CopySource.Pack, Paid = paid, Set = set, Printed = printed };
                c.Insert(copy);
                return copy;
            }
            string SetOf(uint code) => printings.Of(code, _cardPack!.Get(code)?.Alias ?? 0).Select(pr => pr.SetCode).FirstOrDefault() ?? "";
            string Name(uint code) => _cardPack!.Get(code)?.Name ?? "";
            int dp0 = profile.Dp, spent0 = profile.DpSpent.Values.Sum(), earned0 = profile.DpEarned.Values.Sum();
            AlbumScreen.DebugNewSession();
            _campaignScreen.Open();
            yield return Frames(3);
            yield return Press(Key.B);
            yield return Frames(4);
            var show = album.DebugShowcase;
            Report($"B opens the Album on Front at the session's first open (tab {album.DebugTab}, spread {album.DebugFrontSpread + 1}; pages {string.Join(", ", album.DebugFrontPages)})",
                album.IsOpen && album.DebugTab == AlbumScreen.Tab.Front && album.DebugFrontSpread == 0);
            Report($"a fresh save: hero + 9 pockets, all Odile's picks, ten different cards ({show.Count(x => x.pick)} picks; summary \"{album.DebugSummary}\")",
                show.Count == 10 && show.All(x => x.pick && x.copy != 0) && show.Select(x => c.All.First(y => y.Id == x.copy).Code).Distinct().Count() == 10
                && album.DebugSummary == "The front page · Odile's picks");
            var words = album.DebugFrontText;
            int pickTags = words.Split('\n').Count(l => l == "ODILE'S PICK");
            Report($"10 faces exactly ({album.DebugFrontFaces}), 10 ODILE'S PICK tags ({pickTags}), no slab built ({album.DebugHeroSlabs}); the bookplate: \"This album belongs to you\", \"Cover: Gus's Old Album\"",
                album.DebugFrontFaces == 10 && pickTags == 10 && album.DebugHeroSlabs == 0 && words.Contains("This album belongs to you") && words.Contains("Cover: Gus's Old Album"));
            Report($"the first visit: Gus's front-page tip, then Odile's picks line (\"{album.DebugStatus}\"; queued {string.Join(" / ", album.DebugQueue)})",
                album.DebugStatus.Contains("Up front's for showing off") && album.DebugQueue.Any(q => q.Contains("Until you choose")));
            yield return Shot("front-picks");
            yield return Press(Key.DownArrow);
            yield return Frames(2);
            Report($"…one per action: Odile's picks line next (\"{album.DebugStatus}\")", album.DebugStatus.Contains("Until you choose"));
            Report($"the Front toolbar has the section chips and no search or sort (\"{album.DebugHints}\")",
                album.DebugHints.StartsWith("Arrows move · Q/E turn") && !album.DebugHints.Contains("search"));

            // ---- Place mode from a Cards pocket (A), and back ------------------------------------------------------------
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            var pockets = album.DebugPockets.Where(x => x.kind == "Card").ToList();
            var picked = new HashSet<int>(show.Select(x => x.copy));
            var first = pockets.First(x => !picked.Contains(x.copy));
            album.DebugSelect(first.code);
            int cardsCursor = album.DebugCursor;
            yield return Press(Key.A);
            yield return Frames(2);
            string hint = $"Pick a pocket for {Name(first.code)}. Enter puts it there. Esc goes back.";
            var row = album.DebugDisplayRow;
            Report($"A on a Cards pocket: place mode on Front spread 1 ({album.DebugTab}, {album.DebugFrontSpread + 1}), 10 dashed targets ({album.DebugPlaceTargets}), the cursor on the hero ({album.DebugFrontCursor}), status the place hint (\"{album.DebugStatus}\"), PLACING ({album.DebugPanelCaption}), only Cancel ({string.Join(",", row.buttons)})",
                album.DebugPlacing && album.DebugTab == AlbumScreen.Tab.Front && album.DebugFrontSpread == 0 && album.DebugPlaceTargets == 10 && album.DebugFrontCursor == Slot
                && album.DebugStatus == hint && album.DebugPanelCaption == "PLACING" && row.buttons.SequenceEqual(new[] { "Cancel" }));
            yield return Shot("place");
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report($"Esc cancels: back on Cards at the same pocket ({album.DebugTab}, {album.DebugCursor} of {cardsCursor}), nothing placed",
                !album.DebugPlacing && album.DebugTab == AlbumScreen.Tab.Cards && album.DebugCursor == cardsCursor && profile.Front.All(x => x == null));
            // A click on another tab while placing ends place mode (nothing placed); the placing panel offers only Cancel.
            {
                yield return Press(Key.A);
                yield return Frames(2);
                var placingButtons = album.DebugPanelButtons;
                var setsTab = transform.Find("AlbumCanvas")?.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "TabSets");
                bool foundTab = setsTab != null; // (the click rebuilds the tabs: the button is destroyed after it)
                setsTab?.onClick.Invoke();
                yield return Frames(3);
                Report($"while placing the panel has no Find in packs, wishlist or Related ({string.Join(",", placingButtons)}); a click on the Sets tab ({foundTab}) ends place mode (placing {album.DebugPlacing}, tab {album.DebugTab}, caption {album.DebugPanelCaption}), nothing placed ({string.Join(",", profile.Front.Select(x => x?.CopyId ?? 0))})",
                    foundTab && placingButtons.Contains("Cancel") && !placingButtons.Contains("FindInPacks") && !placingButtons.Contains("Wishlist") && !placingButtons.Contains("Related")
                    && !album.DebugPlacing && album.DebugTab == AlbumScreen.Tab.Sets && album.DebugPanelCaption != "PLACING" && profile.Front.All(x => x == null));
                album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                yield return Frames(2);
                album.DebugSelect(first.code);
                yield return Frames(2);
            }
            yield return Press(Key.A);
            yield return Press(Key.RightArrow);
            int target = album.DebugFrontCursor;
            yield return Press(Key.Enter);
            yield return Frames(2);
            row = album.DebugDisplayRow;
            Report($"Right then Enter puts it in pocket {target - Slot} and returns to Cards ({album.DebugTab}, cursor {album.DebugCursor}): \"{album.DebugStatus}\", the display row says \"{row.state}\"",
                target == Slot + 1 && profile.Front[1]?.CopyId == first.copy && album.DebugTab == AlbumScreen.Tab.Cards && album.DebugCursor == cardsCursor
                && album.DebugStatus == $"{Name(first.code)} is on your front page." && row.state.Contains("On your front page"));
            // Two more: the hero, then pocket 2 (each the first slot that isn't yours).
            var second = pockets.First(x => !picked.Contains(x.copy) && x.copy != first.copy);
            var third = pockets.First(x => !picked.Contains(x.copy) && x.copy != first.copy && x.copy != second.copy);
            foreach (var x in new[] { second, third })
            {
                album.DebugSelect(x.code);
                yield return Press(Key.A);
                yield return Press(Key.Enter);
                yield return Frames(2);
            }
            Report($"two more placed where nothing of yours was: the hero ({profile.Front[0]?.CopyId == second.copy}) and pocket 2 ({profile.Front[2]?.CopyId == third.copy})",
                profile.Front[0]?.CopyId == second.copy && profile.Front[2]?.CopyId == third.copy);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            yield return Frames(3);
            words = album.DebugFrontText;
            pickTags = words.Split('\n').Count(l => l == "ODILE'S PICK");
            Report($"3 placed: \"{album.DebugSummary}\", 7 ODILE'S PICK tags ({pickTags})", album.DebugSummary == "The front page · 3 yours · 7 Odile's picks" && pickTags == 7);
            yield return Shot("front-mixed");
            album.DebugFrontSelect(Slot + 2);
            yield return Frames(2);
            row = album.DebugDisplayRow;
            Report($"a placed pocket's panel: Make hero, Move, Take off ({string.Join(",", row.buttons)}; \"{row.state}\")",
                row.buttons.SequenceEqual(new[] { "MakeHero", "Move", "TakeOff" }) && row.state.Contains("On your front page"));
            yield return Shot("front-actions");
            // Move (M): place mode from pocket 2; Enter on the first slot not yours (3) moves it there (pocket 2 is Odile's again).
            yield return Press(Key.M);
            int moveTo = album.DebugFrontCursor;
            yield return Press(Key.Enter);
            yield return Frames(2);
            Report($"Move then Enter: pocket 2's copy to pocket {moveTo - Slot} (stays on Front: {album.DebugTab}); pocket 2 back to a pick",
                moveTo == Slot + 3 && profile.Front[3]?.CopyId == third.copy && profile.Front[2] == null && album.DebugTab == AlbumScreen.Tab.Front && !album.DebugPlacing
                && album.DebugShowcase[2].pick);
            // A swap: Move pocket 3 onto pocket 1 (yours): they trade places.
            album.DebugFrontSelect(Slot + 3);
            yield return Press(Key.M);
            album.DebugFrontSelect(Slot + 1);
            yield return Press(Key.Enter);
            yield return Frames(2);
            Report($"Move onto a pocket of yours swaps them (1: {profile.Front[1]?.CopyId == third.copy}, 3: {profile.Front[3]?.CopyId == first.copy})",
                profile.Front[1]?.CopyId == third.copy && profile.Front[3]?.CopyId == first.copy);
            // Make hero (H): pocket 3 to the hero; the old hero (yours) to pocket 3.
            album.DebugFrontSelect(Slot + 3);
            yield return Press(Key.H);
            yield return Frames(2);
            Report($"H makes pocket 3 the hero and the old hero takes its pocket (hero {profile.Front[0]?.CopyId == first.copy}, 3: {profile.Front[3]?.CopyId == second.copy}); panel caption {album.DebugPanelCaption}",
                profile.Front[0]?.CopyId == first.copy && profile.Front[3]?.CopyId == second.copy && album.DebugFrontCursor == Slot && album.DebugPanelCaption == "THE HERO");
            // Take off a top copy: it stays on show as Odile's pick.
            var top = album.DebugIndex!.Top(1)[0].Face;
            album.DebugPlace(top, stand: false);
            album.DebugFrontSelect(Slot + 5);
            yield return Press(Key.Enter);
            yield return Frames(2);
            bool topPlaced = profile.Front[5]?.CopyId == top.Id;
            album.DebugFrontSelect(Slot + 5);
            yield return Press(Key.Delete);
            yield return Frames(2);
            Report($"Take off (Delete) on Odile's #1 placed in pocket 5 ({topPlaced}): the slot is hers again and the copy stays on show tagged ({string.Join(",", album.DebugShowcase.Where(x => x.copy == top.Id))}); \"{album.DebugStatus}\"",
                topPlaced && profile.Front[5] == null && album.DebugShowcase.Any(x => x.copy == top.Id && x.pick) && album.DebugStatus == $"{Name(top.Code)} goes back to Odile's picks.");

            // ---- A slab hero: its case, one live slab ------------------------------------------------------------------
            album.Close();
            var spare = _cardPack!.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && !c.Owns(k.Code)).Select(k => k.Code).Take(40).ToList();
            var heroSlab = Add(spare[0], Rarity.UltraRare, 10, 300, slab: 10, set: SetOf(spare[0]));
            _campaign.Save();
            _album.Open();
            yield return Frames(3);
            int slabs0 = album.DebugHeroSlabs;
            album.DebugPlace(heroSlab, stand: false);
            album.DebugFrontSelect(Slot);
            yield return Press(Key.Enter);
            yield return Frames(3);
            var glass = album.DebugGlass;
            Report($"a slab made hero: in its case (built {album.DebugHeroSlabs - slabs0}), one live slab glass on the spread ({glass.live}), 9 faces in the pockets + the slab's ({album.DebugFrontFaces})",
                profile.Front[0]?.CopyId == heroSlab.Id && album.DebugHeroSlabs == slabs0 + 1 && glass.live == 1 && album.DebugFrontFaces == 10);
            yield return Shot("front-slab-hero");
            // Regraded under the same id (an express resubmit): the hero's label shows the new grade on the next open.
            {
                string before = album.DebugHeroLabel;
                album.Close();
                heroSlab.Slab = heroSlab.Floor = 8;
                _campaign.Save();
                _album.Open();
                yield return Frames(3);
                string after = album.DebugHeroLabel;
                Report($"a regraded hero shows its new grade (\"{before}\" -> \"{after}\")", before.Contains("GEM MINT") && after.Contains("NEAR MINT") && !after.Contains("GEM MINT"));
                album.Close();
                heroSlab.Slab = heroSlab.Floor = 10;
                _campaign.Save();
                _album.Open();
                yield return Frames(3);
            }

            // ---- 6 slabs: shelf A 5 stands, shelf B 1 centred, Gus's page and the inside back cover ------------------
            album.Close();
            var slabs = new List<CardCopy> { heroSlab };
            for (int i = 1; i <= 5; i++) slabs.Add(Add(spare[i], i % 2 == 0 ? Rarity.SecretRare : Rarity.Rare, 9 - i % 3, 200, slab: 9 - i % 3, set: i == 1 ? "" : SetOf(spare[i])));
            _campaign.Save();
            _album.Open();
            yield return Frames(3);
            var pages = album.DebugFrontPages;
            Report($"6 slabs: the pages {string.Join(", ", pages)} (no case page; Gus's page then the inside back cover; no blank page)",
                pages.SequenceEqual(new[] { "Bookplate", "Showcase", "ShelfA", "ShelfB", "Gus", "BackCover" }));
            album.DebugFrontJump(album.DebugShelfSpread);
            yield return Frames(3);
            var standWords = album.DebugStandWords;
            var xs = album.DebugStandX;
            glass = album.DebugGlass;
            var panelWords = album.DebugPanelText;
            Report($"the shelf: {standWords.Count} stands drawn, none dust ({standWords.Count(x => x.dust)}); shelf B's one stand centred (x {xs.LastOrDefault().x}); \"{album.DebugSummary}\"",
                standWords.Count == 6 && standWords.All(x => !x.dust) && xs.Count == 6 && Mathf.Approximately(xs[5].x, 175) && album.DebugSummary.StartsWith("The Champion's shelf · 6 slabs on stands"));
            Report($"Odile's ledger in the panel's header (\"{panelWords.Split('\n').FirstOrDefault(l => l.Contains("slabs ·"))}\"), the stand panel ON THIS STAND ({album.DebugPanelCaption})",
                panelWords.Contains("ODILE'S LEDGER") && panelWords.Contains("6 slabs · Best grade: Gem Mint") && panelWords.Contains("The case's worth:") && album.DebugPanelCaption == "ON THIS STAND");
            Report($"shelf glass: {glass.materials} glass materials (<= 2), {glass.live} live (1, on the cursor's slab), no LabelFit on the shelf ({album.DebugLabelFits})",
                glass.materials <= 2 && glass.materials >= 1 && glass.live == 1 && album.DebugLabelFits == 0);
            Report($"first visit with slabs: Odile's case line (\"{album.DebugStatus}\" / queued {string.Join(" / ", album.DebugQueue)})",
                album.DebugStatus.Contains("A slab belongs on a stand") || album.DebugQueue.Any(q => q.Contains("A slab belongs on a stand")));
            yield return Shot("shelf-6");
            // JAK-43 leftovers: the stand labels keep their word space at this size; the hint follows the stop.
            {
                var gaps = album.DebugStandGaps.Where(g => g.text.Trim().Contains(" ")).ToList();
                Report($"JAK-43: the stand labels keep the space between their words on screen ({string.Join("; ", gaps.Select(g => $"\"{g.text}\" {g.gap:0.0} px"))}; at least 1.5 px each)",
                    gaps.Count > 0 && gaps.All(g => g.gap >= 1.5f));
                var hintRows = new List<string>();
                bool hintsOk = true;
                foreach (var stop in album.DebugFrontStops.Where(x => x >= 2000 && x < 3000).ToList())
                {
                    album.DebugFrontSelect(stop);
                    yield return Frames(1);
                    var st = album.DebugStands.ElementAtOrDefault(stop - 2000);
                    bool own = st.copy != 0 && !st.pick;
                    bool offers = album.DebugHints.Contains("M move") || album.DebugHints.Contains("Del take off") || album.DebugHints.Contains("N choose plate");
                    hintRows.Add($"{stop - 2000}:{(own ? "own" : st.pick ? "pick" : "empty")}:{(offers ? "M/Del/N" : "none")}");
                    hintsOk &= own == offers;
                }
                Report($"JAK-43: the shelf's hint offers M / Del / N only on a stand with your own copy ({string.Join(" ", hintRows)})", hintsOk && hintRows.Count > 0);
            }
            row = album.DebugDisplayRow;
            Report($"an Odile's-pick stand's panel: Move, Choose plate ({string.Join(",", row.buttons)})", row.buttons.SequenceEqual(new[] { "Move", "ChoosePlate" }));

            // ---- Plates: Choose plate (N), 5 rows (4 with no printing), the plate on the base and in the panel ------------
            int withSet = album.DebugStands.FindIndex(x => x.copy != 0 && c.All.First(y => y.Id == x.copy).Set.Length > 0 && !AlbumFront.OnFront(profile, x.copy));
            int noSet = album.DebugStands.FindIndex(x => x.copy != 0 && c.All.First(y => y.Id == x.copy).Set.Length == 0);
            album.DebugFrontSelect(Stand + withSet);
            yield return Press(Key.N);
            yield return Frames(2);
            var plateRows = album.DebugPlateRows;
            Report($"N opens Choose plate: {plateRows.Count} rows ({string.Join(" / ", plateRows.Select(r => r.Split('|')[0].Trim()))})",
                album.DebugPlateMenuOpen && plateRows.Count == 5 && plateRows.Last().StartsWith("No plate"));
            yield return Shot("plate-menu");
            yield return Press(Key.Home);
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            yield return Frames(2);
            var plated = c.All.First(y => y.Id == album.DebugStands[withSet].copy);
            var line2 = $"Grade {plated.Slab} · {Grades.Word(plated.Slab)}";
            standWords = album.DebugStandWords;
            panelWords = album.DebugPanelText;
            Report($"Grade chosen: the stand is yours ({profile.Shelf[withSet]?.CopyId == plated.Id}), its base reads \"{standWords.FirstOrDefault(x => x.stand == withSet).words}\", the panel \"Plate: {Name(plated.Code)} · {line2}\"; Odile's brass line; DP unchanged",
                profile.Plates.TryGetValue(plated.Id, out var pl) && pl.Kind == PlateKind.Grade && profile.Shelf[withSet]?.CopyId == plated.Id
                && standWords.Any(x => x.stand == withSet && x.words.Contains(line2)) && panelWords.Contains($"Plate: {Name(plated.Code)} · {line2}")
                && album.DebugStatus.Contains("Brass.") && profile.Dp == dp0);
            yield return Shot("plate");
            row = album.DebugDisplayRow;
            Report($"your stand's panel: Move, Take off, Choose plate ({string.Join(",", row.buttons)}; \"{row.state}\")",
                row.buttons.SequenceEqual(new[] { "Move", "TakeOff", "ChoosePlate" }) && row.state.Contains("On the shelf, with a plate"));
            if (noSet >= 0)
            {
                album.DebugFrontSelect(Stand + noSet);
                yield return Press(Key.N);
                Report($"a copy with no printing: {album.DebugPlateRows.Count} rows (no printing row)", album.DebugPlateRows.Count == 4);
                yield return Press(Key.Escape);
                Report("Esc closes the plate menu, the Album stays", !album.DebugPlateMenuOpen && album.IsOpen);
            }
            else Report("a stand slab with no printing exists", false);
            // The display row on Cards for the plated stand slab.
            album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return Frames(2);
            album.DebugSelect(plated.Code);
            yield return Frames(2);
            row = album.DebugDisplayRow;
            Report($"Cards, the plated stand slab's panel: {string.Join(",", row.buttons)} and \"{row.state}\"",
                row.buttons.SequenceEqual(new[] { "PutFront", "PutStand" }) && row.state == "On the shelf, with a plate");
            yield return Shot("display-row");
            // D on Cards: Put on a stand → the shelf spread, the drawn stands outlined; Esc back.
            yield return Press(Key.D);
            yield return Frames(2);
            Report($"D: stand place mode on the shelf spread ({album.DebugFrontSpread} = {album.DebugShelfSpread}), {album.DebugPlaceTargets} stands outlined (6)",
                album.DebugPlacing && album.DebugFrontSpread == album.DebugShelfSpread && album.DebugPlaceTargets == 6);
            yield return Press(Key.Escape);
            Report("Esc: back to Cards", !album.DebugPlacing && album.DebugTab == AlbumScreen.Tab.Cards);
            // The sale confirms say it once: the desk's Sell tab with that one copy ticked, and the van's "Sell X?".
            {
                album.Close();
                var warning = AlbumFront.ShownWarning(profile, plated.Id) ?? "(none)";
                _gradingDesk.DebugShow(1);
                yield return Frames(2);
                _gradingDesk.DebugTick(plated);
                yield return Frames(2);
                var detail = _gradingDesk.DebugDetailText();
                _gradingDesk.DebugTick(plated);
                _gradingDesk.Close();
                _van.DebugShow(2);
                yield return Frames(2);
                _van.DebugAskSell(plated);
                yield return Frames(2);
                var ask = System.Text.RegularExpressions.Regex.Replace(_van.DebugConfirm, "<.*?>", "");
                _van.Close();
                yield return Frames(3);
                Report($"one shown copy for sale: the desk says \"{warning}\" ({detail.Contains(warning)}), the van's confirm too (\"{ask}\"); nothing sold",
                    warning == "It's on the shelf, with a plate. The plate goes with it." && detail.Contains(warning) && ask.Contains(warning) && c.All.Contains(plated) && profile.Dp == dp0);
                _album.Open();
                yield return Frames(3);
            }

            // ---- Reduced motion: a Front turn at once; with motion, a leaf ----------------------------------------------
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            album.DebugFrontJump(0);
            // A click in the panel during a turn (the wishlist: it redraws the pages) throws nothing and finishes the turn.
            {
                int errors = 0;
                var caught = "";
                void OnLog(string message, string stack, LogType type) { if (type == LogType.Exception) { errors++; caught = message; } }
                Application.logMessageReceived += OnLog;
                FxSettings.ReducedMotionOverride = false;
                album.DebugFrontSelect(Slot);
                yield return Frames(2);
                var beforeTurn = string.Join(",", album.DebugPanelButtons);
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
                bool midTurn = album.DebugTurning;
                var wish = album.DebugPanelButton("Wishlist");
                bool foundWish = wish != null; // (the click redraws the panel: the button is destroyed after it)
                try { wish?.onClick.Invoke(); }
                catch (Exception e) { errors++; caught = e.GetType().Name + ": " + e.Message; }
                yield return new WaitForSecondsRealtime(0.3f);
                Application.logMessageReceived -= OnLog;
                FxSettings.ReducedMotionOverride = null;
                Report($"a wishlist click during a Front turn (turning {midTurn}, button {foundWish}; panel {beforeTurn}) throws nothing ({errors}{(caught.Length > 0 ? ": " + caught : "")}) and the turn ends on spread {album.DebugFrontSpread + 1}",
                    midTurn && foundWish && errors == 0 && !album.DebugTurning && album.DebugFrontSpread == 1);
                album.DebugFrontJump(0);
            }
            FxSettings.ReducedMotionOverride = false;
            yield return Press(Key.E);
            bool leaf = album.DebugTurning;
            yield return new WaitForSecondsRealtime(0.3f);
            int afterLeaf = album.DebugFrontSpread;
            FxSettings.ReducedMotionOverride = true;
            yield return Press(Key.Q);
            Report($"E turns Front with a leaf ({leaf}, on spread {afterLeaf + 1}); reduced motion: Q at once (turning {album.DebugTurning}, spread {album.DebugFrontSpread + 1})",
                leaf && afterLeaf == 1 && !album.DebugTurning && album.DebugFrontSpread == 0);
            FxSettings.ReducedMotionOverride = null;

            // ---- 0 slabs: 5 dust stands, the empty ledger, Odile's line, no buy button ------------------------------------
            album.Close();
            _campaign.Start(CampaignState.Starters[0]);
            profile = _campaign.Profile!;
            c = profile.Collection;
            profile.AlbumOpened = true;
            profile.AlbumLastSeen = c.All.Select(x => x.Id).DefaultIfEmpty(0).Max();
            profile.Seen.Add("album-tip:front");
            _campaign.Save();
            dp0 = profile.Dp;
            spent0 = profile.DpSpent.Values.Sum();
            earned0 = profile.DpEarned.Values.Sum();
            _album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            album.DebugFrontJump(album.DebugShelfSpread);
            yield return Frames(2);
            {
                var panel0 = album.DebugPanelText;
                Report($"JAK-43: 0 slabs: the shelf spread arrives with no stop (cursor {album.DebugFrontCursor}), so the panel says the empty case's words ({panel0.Contains("The stands keep. When something's worth casing")}); the hint offers no M / Del / N (\"{album.DebugHints}\")",
                    album.DebugFrontCursor == -1 && panel0.Contains("The stands keep. When something's worth casing") && !album.DebugHints.Contains("M move") && !album.DebugHints.Contains("N choose plate"));
                yield return Shot("shelf-0-panel");
            }
            for (int i = 0; i < 4 && !album.DebugStatus.Contains("No slabs yet"); i++) yield return Press(Key.UpArrow);
            standWords = album.DebugStandWords;
            panelWords = album.DebugPanelText;
            bool buy = transform.Find("AlbumCanvas")?.GetComponentsInChildren<Button>().Any(b => b.gameObject.activeInHierarchy && b.GetComponentInChildren<Text>()?.text.Contains("Buy") == true) == true;
            Report($"0 slabs: {standWords.Count} dust stands ({standWords.Count(x => x.dust)}), \"No slabs yet.\" and the grading line, Odile's empty-case line (\"{album.DebugStatus}\"), no buy button ({buy}); stops {string.Join(",", album.DebugFrontStops)}",
                standWords.Count == 5 && standWords.All(x => x.dust) && panelWords.Contains("No slabs yet.") && panelWords.Contains("Send a card to the Grading Desk")
                && album.DebugStatus.Contains("No slabs yet. The stands keep.") && !buy && album.DebugFrontStops.All(s => s >= 4000));
            Report($"0 slabs: the pages {string.Join(", ", album.DebugFrontPages)}", album.DebugFrontPages.SequenceEqual(new[] { "Bookplate", "Showcase", "ShelfA", "Gus" }));
            // Odile's empty-case line is once only (Seen album-tip:case-empty): back to the shelf, more actions, no repeat.
            {
                bool again = false;
                album.DebugFrontJump(0);
                yield return Frames(2);
                album.DebugFrontJump(album.DebugShelfSpread);
                for (int i = 0; i < 4; i++)
                {
                    yield return Press(Key.UpArrow);
                    again |= album.DebugStatus.Contains("No slabs yet. The stands keep") || album.DebugQueue.Any(q => q.Contains("No slabs yet. The stands keep"));
                }
                Report($"Odile's empty-case line shows once (Seen {profile.Seen.Contains("album-tip:case-empty")}; again after a jump back: {again})",
                    profile.Seen.Contains("album-tip:case-empty") && !again);
            }
            yield return Shot("shelf-0");

            // ---- 14 slabs: a case page of 4 wells; labels at the card floor -------------------------------------------
            album.Close();
            spare = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && !c.Owns(k.Code)).Select(k => k.Code).Take(40).ToList();
            var many = new List<CardCopy>();
            var finishes = new[] { Rarity.Common, Rarity.Rare, Rarity.SuperRare, Rarity.UltraRare, Rarity.SecretRare };
            for (int i = 0; i < 14; i++) many.Add(Add(spare[i], finishes[i % 5], 4 + i % 7, 150, slab: 4 + i % 7, set: SetOf(spare[i])));
            {
                string DateOf(CardCopy x) => printings.Sets.TryGetValue(PrintingIndex.SetPrefix(x.Set), out var si2) && si2.Date.Length >= 7 ? si2.Date.Substring(0, 7) : "";
                var dated = many.Where(x => x.Set.Length > 0 && DateOf(x).Length > 0).ToList();
                Report($"JAK-43: the check's test slabs carry their set's printed month ({string.Join(", ", dated.Take(4).Select(x => $"{x.Set} {x.Printed}"))}...; {dated.Count(x => x.Printed == DateOf(x))} of {dated.Count})",
                    dated.Count > 0 && dated.All(x => x.Printed == DateOf(x)));
            }
            _campaign.Save();
            _album.Open();
            yield return Frames(3);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            pages = album.DebugFrontPages;
            Report($"14 slabs: the pages {string.Join(", ", pages)} (one case page, no blank page)", pages.SequenceEqual(new[] { "Bookplate", "Showcase", "ShelfA", "ShelfB", "Case", "Gus" }));
            album.DebugFrontJump(album.DebugCaseSpread);
            yield return Frames(3);
            var wells = album.DebugWells;
            var labels = album.DebugSlabLabels;
            var caseIds = album.DebugCase;
            glass = album.DebugGlass;
            Report($"the case page: {wells.Count} wells ({string.Join(" ; ", wells.Select(w => w.lip))}), the 4 slabs not on stands in Odile's order; \"{album.DebugSummary}\"; caption {album.DebugPanelCaption}",
                wells.Count == 4 && wells.All(w => w.lip.Contains("Grade ") && w.lip.EndsWith(" DP")) && caseIds.Count == 4
                && caseIds.Select(id => c.All.First(x => x.Id == id).Slab).SequenceEqual(caseIds.Select(id => c.All.First(x => x.Id == id).Slab).OrderByDescending(g => g))
                && album.DebugSummary == "The slab case · slabs 1-4 of 4" && album.DebugPanelCaption == "IN THE CASE");
            Report($"case labels at {(small ? "720p" : "1080p")}: {labels.Count} texts, the least {labels.Select(l => l.px).DefaultIfEmpty(0).Min():0.0} px on screen (>= 7); \"GAUGE & GILT\" {(labels.Any(l => l.text == "GAUGE & GILT") ? "shown" : "dropped")}{(small ? " (must drop at 720p)" : "")}",
                labels.Count >= 12 && labels.All(l => l.px >= 6.99f) && (!small || !labels.Any(l => l.text == "GAUGE & GILT")));
            Report($"case glass: {glass.materials} materials (<= 2), {glass.live} live; no LabelFit ({album.DebugLabelFits}); the case well's panel: {string.Join(",", album.DebugDisplayRow.buttons)}",
                glass.materials <= 2 && glass.live == 1 && album.DebugLabelFits == 0 && album.DebugDisplayRow.buttons.SequenceEqual(new[] { "PutStand", "PutFront" }));
            yield return Shot(small ? "case-720" : "case");
            // Frame time: the case spread and the shelf spread idle, then turns between them.
            {
                var times = new List<float>();
                IEnumerator Sample(int n) { for (int i = 0; i < n; i++) { yield return null; times.Add(Time.unscaledDeltaTime * 1000); } }
                string Stats(List<float> t) { var o = t.OrderBy(x => x).ToList(); return $"p50 {o[o.Count / 2]:0.0} ms, p95 {o[(int)(o.Count * 0.95f)]:0.0} ms, max {o.Last():0.0} ms over {o.Count} frames"; }
                yield return Sample(120);
                var caseIdle = Stats(times);
                times.Clear();
                album.DebugFrontJump(album.DebugShelfSpread);
                yield return Frames(5);
                yield return Sample(120);
                var shelfIdle = Stats(times);
                times.Clear();
                FxSettings.ReducedMotionOverride = false;
                for (int i = 0; i < 10; i++)
                {
                    yield return Press(i % 2 == 0 ? Key.E : Key.Q);
                    yield return Sample(14);
                }
                FxSettings.ReducedMotionOverride = null;
                var turns = Stats(times);
                Debug.Log($"album check: note frame time {Screen.width}x{Screen.height}: case spread idle {caseIdle}; shelf spread (10 stands) idle {shelfIdle}; 10 turns {turns}");
                Report($"frame times measured (case idle {caseIdle}; shelf idle {shelfIdle}; turns {turns})", true);
            }

            // ---- A vanished front copy and a plated stand copy: the note, then picks fill ----------------------------
            album.DebugFrontJump(0);
            var raw = c.All.First(x => !x.IsSlab && !x.AtDesk && x.Paid >= 0);
            AlbumFront.PlaceFront(profile, 1, raw);
            var onStand = many.OrderByDescending(x => x.Slab).First();
            AlbumFront.PlaceStand(profile, 0, onStand);
            AlbumFront.SetPlate(profile, onStand.Id, PlateKind.Date, DateTime.Today);
            album.Close();
            c.Remove(raw);
            c.Remove(onStand);
            _campaign.Save();
            _album.Open();
            yield return Frames(3);
            var notes = album.DebugPruneNotes;
            Report($"sold before the open: the note names both (\"{album.DebugStatus}\"), \"The plate for {Name(onStand.Code)} went with it.\"; the slots are clear and picks fill them",
                album.DebugStatus.Contains($"{Name(raw.Code)} left your front page.") && album.DebugStatus.Contains($"{Name(onStand.Code)} left the shelf.")
                && notes.Contains($"The plate for {Name(onStand.Code)} went with it.") && profile.Front[1] == null && profile.Shelf[0] == null
                && !profile.Plates.ContainsKey(onStand.Id) && album.DebugShowcase[1].pick && album.DebugStands[0].pick);
            yield return Shot("vanished");
            album.Close();
            _album.Open();
            yield return Frames(3);
            Report($"…opened again: no note (\"{album.DebugStatus}\", {album.DebugPruneNotes.Count} notes)", album.DebugPruneNotes.Count == 0 && !album.DebugStatus.Contains("left your front page"));

            // ---- At 720p every shot above ran the text rule; and no DP moved --------------------------------------------
            Report($"JAK-40 moved no DP and wrote no ledger line ({dp0} -> {profile.Dp}; spent {spent0} -> {profile.DpSpent.Values.Sum()}, earned {earned0} -> {profile.DpEarned.Values.Sum()})",
                profile.Dp == dp0 && profile.DpSpent.Values.Sum() == spent0 && profile.DpEarned.Values.Sum() == earned0);
            album.Close();
            yield return Frames(2);
        }

        /// <summary>
        /// `-albumcheck`'s JAK-41a / JAK-42a rows (docs/dev/ALBUM-NEXT-UI-2026-11-29.md section 17): test saves built here with
        /// filler copies. Every cover in covers.txt parsed and drawn as a drawer thumb (one shot; each board's colour from its
        /// row, premium foil at the corners); the closed cover on a session's first open and mid-swing, none under reduced
        /// motion; stamps a save meets (old-save back-dating) told in the shop's status line and by the Album button's mark,
        /// landing on the bookplate (mid-landing and landed, `stamp` x3 and the chime once, the mark cleared, the pips); the
        /// stamp panel; cover scenes before the Album opens, at most 2 an open; the drawer before and after the Library opens
        /// (premium hidden before); wearing a cover; the buy confirm short and with enough DP, a buy lowering DP exactly once
        /// through album.cover; Gus's page before (progress, ten rows) and after (the scene, the keepsake slab with FROM GUS'S
        /// ALBUM, its panel line, sells for 0); keepsake refusals at the Grading Desk (submit, crack, the ▲ line), the Sell
        /// desk, Moth's van and Orvel's picker; frame times with a premium cover worn; the tiles' paint cost.
        /// </summary>
        private IEnumerator AlbumCoverCheck(string folder, Action<string, bool> report, Keyboard keys)
        {
            void Report(string what, bool ok) => report("JAK-41: " + what, ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", report);
                yield return null;
            }
            IEnumerator ShotNow(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
            }
            string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");
            var album = _album;
            var T = UiTheme.Current;
            // Exceptions logged during these rows (a stale stop, a destroyed cursor parent) are failures of their own.
            int exceptions = 0;
            Application.LogCallback onLog = (msg, st, type) => { if (type == LogType.Exception) exceptions++; };
            Application.logMessageReceived += onLog;
            AlbumMaterials.FixedLight = new Vector3(0.28f, 0.82f, 0.6f);
            AlbumScreen.DebugHoldStamps = false;
            AlbumScreen.DebugSkipCoverMoment = true;
            bool small = Screen.height <= 760;

            // ---- Every cover in covers.txt: parsed, and drawn as a drawer thumb (one shot, the colours read back) -------------
            var covers = _campaign.Covers.All;
            var parsed = covers.Select(cv => (cv, look: CoverLook.Parse(cv.Look, cv.Tier == CoverTier.Premium, cv.Id))).ToList();
            Report($"covers.txt: {covers.Count} covers (1 default, {covers.Count(x => x.Tier == CoverTier.Earned)} earned, {covers.Count(x => x.Tier == CoverTier.Premium)} premium), every look word drawn"
                   + string.Concat(parsed.Where(x => x.look.Unknown.Count > 0).Select(x => $"; {x.cv.Id} unknown: {string.Join(",", x.look.Unknown)}")),
                covers.Count == 14 && covers.Count(x => x.Tier == CoverTier.Default) == 1 && parsed.All(x => x.look.Unknown.Count == 0)); // 14: Gus's Back Room (JAK-54 T4)
            {
                AlbumMaterials.Warm();
                for (int i = 0; i < 30 && AlbumMaterials.DebugPaintMs <= 0; i++) yield return new WaitForSecondsRealtime(0.1f);
                var overlay = Ui.Overlay(transform, "CoverGrid", 40);
                Ui.Image(overlay, T.Base);
                Ui.Text(Ui.Box(overlay, 40, 20, 1840, 40), "Every cover in covers.txt, as the drawer draws it (0.4 scale)", 22, T.Text, TextAnchor.MiddleLeft);
                var holders = new List<(Cover cover, CoverLook look, RectTransform rt)>();
                var thumbElements = new List<(string id, int n)>();
                for (int i = 0; i < parsed.Count; i++)
                {
                    int col = i % 7, row = i / 7;
                    var holder = Ui.Box(overlay, 40 + 266 * col, 80 + 480 * row, 226, 294);
                    CoverView.Build(holder, parsed[i].look, CoverFace.Thumb);
                    Ui.Text(Ui.Box(overlay, 40 + 266 * col, 80 + 480 * row + 330, 226, 26), parsed[i].cv.Name, TextRole.Small, T.Text);
                    Ui.Text(Ui.Box(overlay, 40 + 266 * col, 80 + 480 * row + 358, 226, 22), parsed[i].cv.Tier.ToString().ToLowerInvariant(), TextRole.Caption, T.TextDim);
                    holders.Add((parsed[i].cv, parsed[i].look, holder));
                    thumbElements.Add((parsed[i].cv.Id, CoverView.DebugLastElements));
                }
                for (int i = 0; i < 4; i++) { AlbumMaterials.PushLight(); yield return null; }
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, "album-covers.png"), shot.EncodeToPNG());
                // Each board's middle (above the title, on the fore-edge side) has the row's colour; premium corners shine.
                var corners = new Vector3[4];
                Vector2 At(RectTransform rt, float u, float v)
                {
                    rt.GetWorldCorners(corners); // overlay canvas: world = screen pixels, from the bottom left
                    return new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, u), Mathf.Lerp(corners[1].y, corners[0].y, v));
                }
                Color Mean(Vector2 p, int r)
                {
                    var sum = Color.clear; int n = 0;
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int x = Mathf.Clamp((int)p.x + dx, 0, shot.width - 1), y = Mathf.Clamp((int)p.y + dy, 0, shot.height - 1);
                            sum += shot.GetPixel(x, y); n++;
                        }
                    return sum / n;
                }
                float MaxLuma(Vector2 p, int r)
                {
                    float best = 0;
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            var c = shot.GetPixel(Mathf.Clamp((int)p.x + dx, 0, shot.width - 1), Mathf.Clamp((int)p.y + dy, 0, shot.height - 1));
                            best = Mathf.Max(best, 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
                        }
                    return best;
                }
                float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                var means = new List<(string id, Color mean)>();
                float maxDe = 0;
                var far = new List<string>();
                var dull = new List<string>();
                var stray = new List<string>();
                int rad = Mathf.Max(2, (int)(4 * Screen.height / 1080f));
                foreach (var (cover, look, rt) in holders)
                {
                    // The thumb: the spine is the first 44 of 566 units; the front the rest.
                    float fu(float x) => (44 + x * 522) / 566f;
                    var mean = Mean(At(rt, fu(0.62f), 0.2f), rad);
                    means.Add((cover.Id, mean));
                    var expect = look.Patches.Count > 0 ? look.Patches : new List<Color> { look.BoardHex };
                    float de = expect.Min(e => DeltaE(mean, e));
                    maxDe = Mathf.Max(maxDe, de);
                    if (de > 14) far.Add($"{cover.Id} dE {de:0.0} ({ColorUtility.ToHtmlStringRGB(mean)} vs {ColorUtility.ToHtmlStringRGB(look.BoardHex)})");
                    float corner = MaxLuma(At(rt, fu(0.985f), 0.012f), rad), board = Luma(mean);
                    if (cover.Tier == CoverTier.Premium && corner < board + 0.25f) dull.Add($"{cover.Id} {corner:0.00} vs {board:0.00}");
                    // (A worn cover's corners are rubbed lighter on purpose: Gus's Old Album is exempt.)
                    if (look.Corners == "none" && !look.Worn && corner > board + 0.2f) stray.Add($"{cover.Id} {corner:0.00} vs {board:0.00}");
                }
                Report($"each board's middle is its row's colour (dE <= 14; the art doc's 8 is not met by every row: the largest {maxDe:0.0}){(far.Count > 0 ? ": " + string.Join("; ", far) : "")}", far.Count == 0);
                var twins = new List<string>();
                for (int a = 0; a < means.Count; a++)
                    for (int b = a + 1; b < means.Count; b++)
                        if (DeltaE(means[a].mean, means[b].mean) < 2) twins.Add($"{means[a].id}={means[b].id}");
                Report($"no two boards share a colour{(twins.Count > 0 ? ": " + string.Join(", ", twins) : "")}", twins.Count == 0);
                Report($"every premium cover's corner shines (luma 0.25 over its board){(dull.Count > 0 ? ": " + string.Join("; ", dull) : "")}; covers with no corners have none{(stray.Count > 0 ? ": " + string.Join("; ", stray) : "")}",
                    dull.Count == 0 && stray.Count == 0);
                Destroy(shot);
                // ART 1.7: a closed front + spine within 70 elements (the art doc's 30 per drawer thumb is the same build, scaled).
                var heavy = thumbElements.OrderByDescending(x => x.n).First();
                Report($"each closed cover (front + spine) within 70 elements: the largest {heavy.id} {heavy.n} (the art doc's 30 a drawer thumb is not met: thumbs are the closed cover scaled)",
                    thumbElements.All(x => x.n <= 70));
                yield return TextRule("album-covers", report);
                Destroy(overlay.parent.gameObject);
                yield return null;
                Report($"the tiles: painted on a worker in {AlbumMaterials.DebugPaintMs:0} ms ({AlbumMaterials.DebugPaintEach}; budget 60), {AlbumMaterials.DebugTilesUploaded} uploaded, {AlbumMaterials.DebugUploadMs:0.0} ms on the main thread in all (longest {AlbumMaterials.DebugUploadMaxMs:0.0}; budget 2 a frame)",
                    AlbumMaterials.DebugPaintMs > 0 && AlbumMaterials.DebugUploadMaxMs <= 2);
            }

            // ---- A fresh save: 15 outlined stamps, the default cover, the closed cover at a session's first open -------------
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            var printings = _campaign.Printings!;
            profile.AlbumOpened = true;
            profile.Seen.Add("album-gift");
            profile.AlbumLastSeen = c.All.Select(x => x.Id).DefaultIfEmpty(0).Max();
            _campaign.Save();
            int dp0 = profile.Dp, spent0 = profile.DpSpent.Values.Sum();
            var buyer = profile;
            CardCopy Add(uint code, Rarity rarity, int grade, int paid, int slab = 0)
            {
                var copy = new CardCopy { Code = code, Rarity = rarity, Grade = grade, Slab = slab, Floor = slab, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++, Source = CopySource.Pack, Paid = paid, Printed = "2002-03" };
                c.Insert(copy);
                return copy;
            }
            var filler = _cardPack!.All.Where(k => k.Alias == 0 && !c.Owns(k.Code)).Select(k => k.Code).ToList();
            int fill = 0;
            void AddCards(int n) { for (int i = 0; i < n && fill < filler.Count; i++) Add(filler[fill++], Rarity.Common, 7, 10); }
            AlbumScreen.DebugNewSession();
            AlbumScreen.DebugSkipCoverMoment = false;
            _campaignScreen.Open();
            yield return Frames(3);
            Report($"a fresh save ({c.Distinct} cards): no stamp waits, no mark on the Album button", _campaign.StampsWaiting == 0 && !_campaignScreen.DebugAlbumStampMark);
            yield return Press(Key.B);
            yield return Frames(2);
            bool closed = album.DebugClosedOpen;
            float scale0 = album.DebugClosedFrontScale;
            yield return ShotNow("closed");
            yield return new WaitForSecondsRealtime(0.30f);
            float mid = album.DebugClosedFrontScale;
            bool midOpen = album.DebugClosedOpen;
            yield return ShotNow("swing");
            Report($"a session's first open: the closed cover in the book's box (front scale {scale0:0.00}), then mid-swing ({mid:0.00} at 0.3 s)", closed && scale0 > 0.99f && midOpen && mid < 0.99f);
            yield return new WaitForSecondsRealtime(0.5f);
            Report($"…it swings open by itself (0.55 s; open {album.DebugClosedOpen}), onto Front", !album.DebugClosedOpen && album.DebugTab == AlbumScreen.Tab.Front);
            var cells = album.DebugStampCells;
            var words = album.DebugFrontText;
            Report($"the bookplate: 15 stamp cells, all outlined with counts (\"{string.Join(" ", cells.Take(6).Select(x => x.caption))}\"), \"Cover: Gus's Old Album\", no pips ({album.DebugPips})",
                cells.Count == 15 && cells.All(x => !x.inked) && cells[0].caption == $"{c.Distinct}/100" && words.Contains("Cover: Gus's Old Album") && album.DebugPips == 0);
            Report($"the open book wears Gus's Old Album ({album.DebugWornCover}): frame {album.DebugFrameElements} elements (budget 40 + its top)", album.DebugWornCover == "gus-old" && album.DebugFrameElements <= 40);
            yield return Shot("front-stamps");
            album.DebugFrontSelect(5000 + 1);
            yield return Frames(2);
            var unearned = album.DebugPanelText;
            Report($"an unearned stamp's panel: \"250 cards · {c.Distinct} of 250\"", unearned.Contains($"250 cards · {c.Distinct} of 250"));
            album.Close();
            yield return Frames(2);
            // A second open this session: no closed cover. Reduced motion, a new session: none either.
            _album.Open();
            yield return Frames(2);
            Report($"a later open this session: no closed cover ({album.DebugClosedOpen})", !album.DebugClosedOpen);
            album.Close();
            FxSettings.ReducedMotionOverride = true;
            AlbumScreen.DebugNewSession();
            _album.Open();
            yield return Frames(2);
            Report($"reduced motion: no closed cover at a session's first open ({album.DebugClosedOpen})", !album.DebugClosedOpen && album.DebugTab == AlbumScreen.Tab.Front);
            album.Close();
            FxSettings.ReducedMotionOverride = null;

            // ---- Stamps met (an old save back-dated): told, marked, then landing on the bookplate -------------------------------
            AddCards(260 - c.Distinct);
            var slabbed = Add(filler[fill++], Rarity.Rare, 8, 100, slab: 8);
            string shopLine = _campaign.CheckSets();
            Report($"the shop's status line tells it: \"{shopLine}\"", shopLine.EndsWith("…and 3 new Album stamps.") && profile.Stamps.Count == 3);
            _campaignScreen.Open();
            yield return Frames(3);
            Report($"the Album button carries the stamp mark ({_campaign.StampsWaiting} waiting)", _campaignScreen.DebugAlbumStampMark && _campaign.StampsWaiting == 3);
            yield return Shot("campaign-stamp-mark");
            AlbumScreen.DebugSkipCoverMoment = true;
            Sounds.ClearLog();
            yield return Press(Key.B);
            yield return new WaitForSecondsRealtime(0.1f);
            bool landing = album.DebugLanding;
            string midStatus = album.DebugStatus, midPanel = album.DebugPanelText;
            yield return ShotNow("stamps-landing");
            yield return new WaitForSecondsRealtime(1.4f);
            var landed = album.DebugLanded;
            cells = album.DebugStampCells;
            var stamps = Sounds.Log.Count(e => e.Name == "stamp");
            var chimes = Sounds.Log.Count(e => e.Name == "rare");
            Report($"an open with stamps waiting goes to Front and lands them oldest first ({string.Join(", ", landed)}; mid-landing {landing})",
                landing && album.DebugTab == AlbumScreen.Tab.Front && landed.SequenceEqual(new[] { "cards-100", "cards-250", "slab-1" }));
            Report($"mid-landing, the status and the panel wait for the last stamp (status \"{midStatus}\")", !midStatus.Contains("Your first slab") && !midPanel.Contains("First slab"));
            Report($"landed: the three inked (\"{string.Join(" ", cells.Where(x => x.inked).Select(x => x.id + " " + x.caption))}\"), the last one's line with \"+2 more stamps\" (\"{album.DebugStatus}\")",
                cells.Count(x => x.inked) == 3 && album.DebugStatus.StartsWith("Odile: Your first slab.") && album.DebugStatus.EndsWith("+2 more stamps"));
            Report($"the sounds: `stamp` x{stamps}, the chime once (x{chimes}); the spine's pips: {album.DebugPips}; the cursor on the last stamp ({album.DebugFrontCursor})",
                stamps == 3 && chimes == 1 && album.DebugPips == 3 && album.DebugFrontCursor == 5000 + 10);
            yield return Shot("stamps-landed");
            Report($"the mark clears: {_campaign.StampsWaiting} waiting; the Front tab reads \"{Plain(album.DebugTabLabel(AlbumScreen.Tab.Front))}\"", _campaign.StampsWaiting == 0 && Plain(album.DebugTabLabel(AlbumScreen.Tab.Front)) == "Front");
            var earnedPanel = album.DebugPanelText;
            string today = CampaignState.Today().ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
            Report($"the stamp panel: \"First slab · {today}\", Odile's line", earnedPanel.Contains($"First slab · {today}") && earnedPanel.Contains("Odile: Your first slab."));
            album.DebugFrontSelect(5000 + 0);
            yield return Frames(2);
            Report($"a card stamp's caption is its month (\"{album.DebugStampCells[0].caption}\")", album.DebugStampCells[0].caption == CampaignState.Today().ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture));
            yield return Shot("stamp-panel");
            album.Close();
            yield return Frames(2);
            // Reduced motion: drawn landed at once (and the sounds, once each).
            AddCards(500 - c.Distinct);
            _campaign.CheckStamps();
            FxSettings.ReducedMotionOverride = true;
            Sounds.ClearLog();
            _album.Open();
            yield return Frames(2);
            cells = album.DebugStampCells;
            Report($"reduced motion: the stamp lands drawn at once (landing {album.DebugLanding}; cards-500 inked {cells.FirstOrDefault(x => x.id == "cards-500").inked})",
                !album.DebugLanding && cells.FirstOrDefault(x => x.id == "cards-500").inked);
            yield return Shot("stamps-reduced");
            FxSettings.ReducedMotionOverride = null;
            album.Close();
            yield return new WaitForSecondsRealtime(0.5f);
            Report($"…its sound still plays once (`stamp` x{Sounds.Log.Count(e => e.Name == "stamp")})", Sounds.Log.Count(e => e.Name == "stamp") == 1);

            // ---- The landing's first frame (cells at their start), and a real key during a landing (it ends; its line stays) ---
            AddCards(1000 - c.Distinct);
            _campaign.CheckStamps();
            _album.Open(); // the same frame: the bookplate bound, the landing not drawn yet
            float firstAlpha = album.DebugStampAlpha.FirstOrDefault(x => x.id == "cards-1000").alpha;
            Report($"a landing's first frame: the waiting stamp is drawn at its start (alpha {firstAlpha:0.00}), no flash of ink", album.DebugLanding && firstAlpha < 0.01f);
            yield return new WaitForSecondsRealtime(0.1f);
            bool wasLanding = album.DebugLanding;
            yield return Press(Key.G); // a key with nothing to do on Front: only the finishing shows
            Report($"a key during a landing ends it (running {wasLanding} -> {album.DebugLanding}; cards-1000 inked {album.DebugStampCells.FirstOrDefault(x => x.id == "cards-1000").inked}) and keeps its line (\"{album.DebugStatus}\")",
                wasLanding && !album.DebugLanding && album.DebugStampCells.FirstOrDefault(x => x.id == "cards-1000").inked && album.DebugStatus.StartsWith("Gus: A thousand cards."));
            album.Close();
            yield return Frames(2);
            // A real key during the closed cover: the cover ends, the landings it leads to still play, the line stays.
            Add(filler[fill++], Rarity.UltraRare, 10, 300, slab: 10);
            _campaign.CheckStamps();
            AlbumScreen.DebugNewSession();
            AlbumScreen.DebugSkipCoverMoment = false;
            _album.Open();
            yield return Frames(2);
            bool coverUp = album.DebugClosedOpen;
            yield return Press(Key.G);
            bool landingAfter = album.DebugLanding;
            Report($"a key during the closed cover ends it (up {coverUp} -> {album.DebugClosedOpen}) and the landing after it still plays ({landingAfter})",
                coverUp && !album.DebugClosedOpen && landingAfter);
            yield return new WaitForSecondsRealtime(1.0f);
            Report($"…and lands by itself (running {album.DebugLanding}; gem-1 inked {album.DebugStampCells.FirstOrDefault(x => x.id == "gem-1").inked}), its line then (\"{album.DebugStatus}\")",
                !album.DebugLanding && album.DebugStampCells.FirstOrDefault(x => x.id == "gem-1").inked && album.DebugStatus.StartsWith("Odile: Gem Mint, in your book."));
            album.Close();
            yield return Frames(2);

            // ---- JAK-227: a long frame counted after a moment's clock started doesn't skip the moment --------------------------
            // (Unity counts the open's own long frame in the next frame's time or in the one after: staged here every time.)
            AlbumScreen.DebugNewSession();
            Sounds.ClearLog();
            _album.Open();
            yield return null; // the cover's clock starts
            System.Threading.Thread.Sleep(450);
            yield return null; // counted here...
            float late = Time.unscaledDeltaTime;
            yield return null; // ...or here
            late = Mathf.Max(late, Time.unscaledDeltaTime);
            float stillShut = album.DebugClosedFrontScale;
            int turnsEarly = Sounds.Log.Count(e => e.Name == "pageturn");
            yield return new WaitForSecondsRealtime(1.0f);
            int turnsIn = Sounds.Log.Count(e => e.Name == "pageturn");
            Report($"a {late * 1000:0} ms frame just after the open doesn't skip the closed cover (front scale {stillShut:0.00}, `pageturn` x{turnsEarly}); it then swings open by itself (up {album.DebugClosedOpen}, `pageturn` x{turnsIn})",
                late > 0.4f && stillShut > 0.99f && turnsEarly == 0 && !album.DebugClosedOpen && turnsIn == 1);
            AlbumScreen.DebugSkipCoverMoment = true;
            album.Close();
            yield return Frames(2);
            profile.Stamps["cards-1000"].Landed = false;
            Sounds.ClearLog();
            _album.Open();
            yield return null; // the landing's clock starts
            System.Threading.Thread.Sleep(450);
            yield return null;
            late = Time.unscaledDeltaTime;
            yield return null;
            late = Mathf.Max(late, Time.unscaledDeltaTime);
            bool stillLanding = album.DebugLanding;
            int inkEarly = Sounds.Log.Count(e => e.Name == "stamp");
            yield return new WaitForSecondsRealtime(0.8f);
            int inks = Sounds.Log.Count(e => e.Name == "stamp"), rings = Sounds.Log.Count(e => e.Name == "rare");
            Report($"…nor a stamp's landing (still landing {stillLanding}, `stamp` x{inkEarly} by then); it lands by itself with its sounds once each (running {album.DebugLanding}, `stamp` x{inks}, chime x{rings}, inked {album.DebugStampCells.FirstOrDefault(x => x.id == "cards-1000").inked})",
                late > 0.4f && stillLanding && inkEarly == 0 && !album.DebugLanding && inks == 1 && rings == 1 && album.DebugStampCells.FirstOrDefault(x => x.id == "cards-1000").inked);
            album.Close();
            yield return Frames(2);

            // ---- Cover scenes before the Album opens: at most 2 an open ----------------------------------------------------------
            AddCards(2000 - c.Distinct);
            Add(filler[fill++], Rarity.UltraRare, 10, 300, slab: 10);
            _campaign.CheckStamps();
            _campaignScreen.Open();
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            bool sceneFirst = _storyScreen.IsOpen && !album.IsOpen;
            var lines = new List<string>();
            for (int i = 0; i < 40 && _storyScreen.IsOpen; i++) { lines.Add(_storyScreen.DebugText); _storyScreen.DebugAdvance(); yield return Frames(2); }
            yield return Frames(3);
            var coverScenes = profile.Seen.Where(k => k.StartsWith("album-cover-")).OrderBy(k => k).ToList();
            Report($"cover scenes play before the Album opens ({sceneFirst}), two this open ({string.Join(", ", coverScenes)}), then the Album",
                sceneFirst && coverScenes.Count == 2 && album.IsOpen);
            album.Close();
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            for (int i = 0; i < 40 && _storyScreen.IsOpen; i++) { _storyScreen.DebugAdvance(); yield return Frames(2); }
            yield return Frames(3);
            coverScenes = profile.Seen.Where(k => k.StartsWith("album-cover-")).OrderBy(k => k).ToList();
            Report($"…the third on the next open ({string.Join(", ", coverScenes)})", coverScenes.Count == 3 && album.IsOpen);
            album.Close();
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            Report($"…and no scene after that ({_storyScreen.IsOpen})", !_storyScreen.IsOpen && album.IsOpen);

            // ---- The drawer: before the Library opens (no premium), wear a cover; after it, buy one -------------------------------
            album.DebugFinishMoments();
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            yield return Frames(2);
            yield return Press(Key.C);
            yield return Frames(3);
            var tiles = album.DebugDrawerTiles;
            Report($"C opens the cover drawer: {tiles.Count} tiles before the Library opens, no premium ({string.Join(", ", tiles.Select(t => t.id + (t.status.Length > 0 ? " " + t.status : "")))})",
                album.DebugDrawerOpen && tiles.Count == 8 && !tiles.Any(t => t.status == "For sale") && tiles[0].id == "gus-old" && tiles[0].status == "Wearing" && album.DebugPanelText.Contains("ALWAYS YOURS"));
            Report($"earned covers not yet earned are silhouettes \"Not yet\" ({tiles.Count(t => t.status == "Not yet")}); the drawer {album.DebugDrawerElements} elements",
                tiles.Count(t => t.status == "Not yet") == 4);
            yield return Shot("drawer");
            // A mouse click on another tab closes the drawer (it is the Front tab's).
            var cardsTab = album.GetComponentsInChildren<Button>().FirstOrDefault(b => b != null && b.name == "TabCards");
            bool tabFound = cardsTab != null;
            cardsTab?.onClick.Invoke();
            yield return Frames(2);
            Report($"a click on the Cards tab with the drawer open closes it (drawer {album.DebugDrawerOpen}, tab {album.DebugTab})", tabFound && !album.DebugDrawerOpen && album.DebugTab == AlbumScreen.Tab.Cards);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            yield return Frames(2);
            yield return Press(Key.C);
            yield return Frames(2);
            album.DebugDrawerSelect("green-baize");
            yield return Frames(2);
            AlbumScreen.DebugSkipCoverMoment = false;
            int shown0 = album.DebugClosedShown;
            yield return Press(Key.Enter);
            yield return Frames(2);
            Report($"Enter wears Green Baize: worn {album.DebugWornCover} (saved {profile.CoverWorn}), the drawer closes, the closed cover of the new one shows ({album.DebugClosedShown - shown0}); DP unchanged",
                album.DebugWornCover == "green-baize" && profile.CoverWorn == "green-baize" && !album.DebugDrawerOpen && album.DebugClosedShown == shown0 + 1 && profile.Dp == dp0);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("open-green-baize");
            album.Close();
            AlbumScreen.DebugSkipCoverMoment = true;
            profile.LibraryOpen = true;
            _campaign.Save();
            _album.Open();
            yield return Frames(2);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            album.DebugOpenDrawer();
            yield return Frames(2);
            tiles = album.DebugDrawerTiles;
            Report($"after the Library opens: {tiles.Count} tiles, GUS'S STOCK in price order ({string.Join(", ", tiles.Skip(8).Select(t => t.id))}), each \"For sale\"",
                tiles.Count == 13 && tiles.Skip(8).Select(t => t.id).SequenceEqual(new[] { "zip-folio", "brass-ledger", "tooled-leather", "night-lacquer", "gold-leaf" }) && tiles.Skip(8).All(t => t.status == "For sale"));
            yield return Shot("drawer-library");
            // Short of DP: the confirm says so, Buy disabled, Not now focused; nothing moves.
            album.DebugDrawerSelect("tooled-leather");
            yield return Frames(2);
            yield return Press(Key.Enter);
            yield return Frames(2);
            var confirmText = album.DebugConfirmText;
            Report($"Buy… opens the confirm: \"{confirmText}\"", album.DebugConfirmOpen && confirmText.Contains($"Buy the Tooled Leather cover for 5,500 DP? You have {profile.Dp:N0} DP.") && confirmText.Contains("You need") && !album.DebugConfirmBuyEnabled);
            var shortLook = album.DebugConfirmBuyLook;
            Report($"short of DP, Buy is drawn disabled (fill #{ColorUtility.ToHtmlStringRGB(shortLook.fill)}, words #{ColorUtility.ToHtmlStringRGB(shortLook.words)}; not the primary #{ColorUtility.ToHtmlStringRGB(T.Primary)}) and the hint offers no \"Enter buy\"",
                shortLook.words == T.TextDim && DeltaE(shortLook.fill, T.Primary) > 20 && !confirmText.Contains("Enter buy"));
            yield return Shot("confirm-short");
            yield return Press(Key.Enter); // Not now is focused when short
            yield return Frames(2);
            Report($"Enter on Not now closes it; DP unchanged ({profile.Dp})", !album.DebugConfirmOpen && profile.Dp == dp0 && profile.DpSpent.Values.Sum() == spent0);
            profile.Dp = 9000; // test filler: a champion's bank
            int dpBuy = profile.Dp, spentCover = profile.DpSpent.TryGetValue(Ledger.AlbumCover, out var sc0) ? sc0 : 0;
            yield return Press(Key.Enter);
            yield return Frames(2);
            var okLook = album.DebugConfirmBuyLook;
            Report($"with enough DP: Buy focused and enabled, drawn primary (fill #{ColorUtility.ToHtmlStringRGB(okLook.fill)}) (\"{album.DebugConfirmText}\")",
                album.DebugConfirmOpen && album.DebugConfirmBuyEnabled && album.DebugConfirmText.Contains("Buy · 5,500 DP") && album.DebugConfirmText.Contains("Enter buy") && DeltaE(okLook.fill, T.Primary) < 3);
            yield return Shot("confirm");
            AlbumScreen.DebugSkipCoverMoment = false;
            shown0 = album.DebugClosedShown;
            yield return Press(Key.Enter);
            yield return Frames(2);
            int spentAfter = profile.DpSpent.TryGetValue(Ledger.AlbumCover, out var sc1) ? sc1 : 0;
            Report($"Buy: DP {dpBuy:N0} -> {profile.Dp:N0} (exactly the price, once, at album.cover: {spentCover} -> {spentAfter}), worn {album.DebugWornCover}, the closed cover shows",
                profile.Dp == dpBuy - 5500 && spentAfter - spentCover == 5500 && album.DebugCoversBought == 1 && album.DebugWornCover == "tooled-leather"
                && profile.CoversBought.Contains("tooled-leather") && album.DebugClosedShown == shown0 + 1);
            yield return new WaitForSecondsRealtime(0.15f);
            yield return ShotNow("closed-tooled-leather");
            yield return new WaitForSecondsRealtime(0.7f);
            Report($"…then the status: \"{album.DebugStatus}\"", album.DebugStatus == "Bought the Tooled Leather cover for 5,500 DP. You're wearing it.");
            AlbumScreen.DebugSkipCoverMoment = true;
            yield return Shot("open-tooled-leather");
            int dpAfterBuy = profile.Dp;
            album.DebugOpenDrawer();
            yield return Frames(2);
            album.DebugDrawerSelect("tooled-leather");
            yield return Frames(2);
            Report($"a bought cover reads \"Wearing\" (no Buy again: {album.DebugPanelText.Contains("Buy…")})", !album.DebugPanelText.Contains("Buy…") && album.DebugPanelText.Contains("Wearing"));
            album.DebugDrawerSelect("gus-old");
            yield return Press(Key.Enter);
            yield return Frames(2);
            album.DebugOpenDrawer();
            yield return Frames(2);
            album.DebugDrawerSelect("tooled-leather");
            yield return Press(Key.Enter);
            yield return Frames(2);
            Report($"wearing covers back and forth moves no DP ({dpAfterBuy} -> {profile.Dp}), worn {album.DebugWornCover}", profile.Dp == dpAfterBuy && album.DebugWornCover == "tooled-leather");
            album.DebugFinishMoments();

            // ---- Frame time with a premium cover worn (the art doc's budget: p95 <= 16.6 ms) -------------------------------
            {
                album.DebugSwitchTab(AlbumScreen.Tab.Front);
                yield return Frames(10);
                var times = new List<float>();
                float t0 = Time.realtimeSinceStartup;
                // The light sweeps across the screen as a pointer would (the check's own mouse never moves).
                while (Time.realtimeSinceStartup - t0 < 2f)
                {
                    float k = (Time.realtimeSinceStartup - t0) / 2f;
                    AlbumMaterials.FixedLight = new Vector3(0.1f + 0.8f * k, 0.3f + 0.5f * Mathf.Sin(k * 6.28f) * 0.5f + 0.25f, 1);
                    yield return null;
                    times.Add(Time.unscaledDeltaTime * 1000);
                }
                times.Sort();
                float p50 = times[times.Count / 2], p95 = times[(int)(times.Count * 0.95f)];
                Report($"frame time on Front wearing Tooled Leather, the light moving: p50 {p50:0.0} ms, p95 {p95:0.0} ms over {times.Count} frames (budget p95 16.6)", times.Count >= 10 && p95 <= 16.6f);
                AlbumMaterials.FixedLight = new Vector3(0.28f, 0.82f, 0.6f);
            }
            album.Close();
            yield return Frames(2);

            // ---- Gus's page before: progress, the ten rows, the sealed slip -------------------------------------------------------
            var ten = Keepsakes.GusTen(_campaign.Shop!);
            _album.Open();
            yield return Frames(2);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            album.DebugFrontJump(album.DebugGusSpread);
            yield return Frames(3);
            var gus = album.DebugGusPage;
            var (gd, _) = Keepsakes.GusProgress(profile, ten);
            Report($"Gus's page before: the slip and \"?????\", \"Gus's first ten: {gd} of 10 sets complete\", ten set rows (\"a set for later\" for sealed ones)",
                gus.slip && gus.words.Contains("?????") && gus.words.Contains($"Gus's first ten: {gd} of 10 sets complete") && ten.Count == 10);
            album.DebugFrontSelect(4000);
            yield return Frames(2);
            Report($"its pocket's panel: \"?????\" and the progress line, no actions", album.DebugPanelText.Contains("?????") && album.DebugPanelText.Contains($"Gus's first ten: {gd} of 10 sets complete"));
            yield return Shot("gus-sealed");
            album.Close();
            yield return Frames(2);

            // ---- Gus's ten sets done: the scene, the keepsake slab, FROM GUS'S ALBUM, its panel line, sells for 0 ----------------
            foreach (var set in ten)
                foreach (var code in set.Pool.Values.SelectMany(v => v).Distinct())
                    if (!c.Owns(code)) Add(code, set.Pool.First(kv => kv.Value.Contains(code)).Key, 7, 10);
            var setsLine = _campaign.CheckSets();
            var keep = Keepsakes.Find(profile, Keepsakes.GusAlbum);
            Report($"ten sets done: the keepsake is given ({keep?.Code}, slab {keep?.Slab}, keepsake \"{keep?.Keepsake}\"), the stamp recorded ({profile.Stamps.ContainsKey(AlbumStamps.GusLastPage)}); \"{setsLine.Split("  ·  ").Last()}\"",
                keep != null && keep.Slab == Keepsakes.GusSlab && profile.Stamps.ContainsKey(AlbumStamps.GusLastPage));
            _campaignScreen.Open();
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            bool gusScene = false;
            for (int i = 0; i < 60 && _storyScreen.IsOpen; i++) { if (_storyScreen.DebugText.Contains("thumbprint")) gusScene = true; _storyScreen.DebugAdvance(); yield return Frames(2); }
            yield return Frames(3);
            Report($"the keepsake's scene plays before the Album opens ({gusScene}; seen {profile.Seen.Contains("album-gus-card")})", gusScene && profile.Seen.Contains("album-gus-card") && album.IsOpen);
            // A real key during the landings: they end, the book goes to Gus's page and the reveal starts (it isn't swallowed).
            bool gusLanding = album.DebugLanding;
            yield return Press(Key.G);
            bool revealing = album.DebugRevealing, seenEarly = profile.Seen.Contains("album-reveal:gus-album");
            Report($"a key during Gus's landing: the landings end ({gusLanding} -> {album.DebugLanding}), Gus's page (spread {album.DebugFrontSpread + 1} = {album.DebugGusSpread + 1}), the reveal still plays ({revealing}) and isn't marked seen yet ({seenEarly})",
                gusLanding && !album.DebugLanding && album.DebugFrontSpread == album.DebugGusSpread && revealing && !seenEarly);
            yield return Frames(2);
            int errorsBefore = exceptions;
            yield return Press(Key.DownArrow);
            Report($"Down during the reveal ends it (revealing {album.DebugRevealing}, seen {profile.Seen.Contains("album-reveal:gus-album")}); the cursor on a live stop ({album.DebugCursorLive}, {album.DebugFrontCursor})",
                !album.DebugRevealing && profile.Seen.Contains("album-reveal:gus-album") && album.DebugCursorLive);
            yield return Press(Key.UpArrow);
            yield return Press(Key.RightArrow);
            yield return Press(Key.LeftArrow);
            yield return Frames(3);
            Report($"arrows after the reveal throw nothing ({exceptions - errorsBefore} exceptions); the cursor live ({album.DebugCursorLive})", exceptions == errorsBefore && album.DebugCursorLive);
            album.DebugFrontJump(album.DebugGusSpread);
            yield return Frames(3);
            gus = album.DebugGusPage;
            Report($"the landings end on Gus's page and its reveal (spread {album.DebugFrontSpread + 1} = {album.DebugGusSpread + 1}; reveals {album.DebugReveals}; slip gone {!gus.slip})",
                album.DebugFrontSpread == album.DebugGusSpread && album.DebugReveals == 1 && !gus.slip);
            Report($"after: the slab with FROM GUS'S ALBUM, \"Gus's first ten · {today}\"", gus.words.Contains(Keepsakes.GusLabel) && gus.words.Contains($"Gus's first ten · {today}"));
            album.DebugFrontSelect(4000);
            yield return Frames(2);
            var keepPanel = album.DebugPanelText;
            Report($"the keepsake's panel: \"{Keepsakes.GusPanel}\" and \"Keepsake · sells for 0\"", keepPanel.Contains(Keepsakes.GusPanel) && keepPanel.Contains("Keepsake · sells for 0"));
            yield return Shot("gus-keepsake");
            album.Close();
            yield return Frames(2);
            _album.Open();
            yield return Frames(3);
            Report($"the reveal plays once ({album.DebugReveals} after another open)", album.DebugReveals == 1);
            album.Close();
            yield return Frames(2);

            // ---- Gus's ten finished inside the Album (a Find in packs buy): no reveal before his scene, which plays next open ---
            {
                var keepFirst = keep;
                buyer = profile;
                int revealsBefore = album.DebugReveals;
                _campaign.Start(CampaignState.Starters[0]);
                var p2 = _campaign.Profile!;
                p2.AlbumOpened = true;
                p2.Seen.Add("album-gift");
                _campaign.Save();
                var c2 = p2.Collection;
                foreach (var set in ten)
                    foreach (var code in set.Pool.Values.SelectMany(v => v).Distinct())
                        if (!c2.Owns(code))
                        {
                            var copy = new CardCopy { Code = code, Rarity = set.Pool.First(kv => kv.Value.Contains(code)).Key, Grade = 7, Seed = (uint)(c2.NextId * 7919 + 17), Id = c2.NextId++, Source = CopySource.Pack, Paid = 10, Printed = "2002-03" };
                            c2.Insert(copy);
                        }
                _album.Open();
                yield return Frames(2);
                album.DebugSwitchTab(AlbumScreen.Tab.Front);
                _campaign.CheckSets(); // the shop's own check after the buy: the sets, Gus's card, the stamp
                album.DebugAfterBuy(); // the Album's own path after a Find in packs buy (Rebuild, the tab again)
                yield return new WaitForSecondsRealtime(0.2f);
                album.DebugFinishMoments();
                yield return Frames(3);
                album.DebugFrontJump(album.DebugGusSpread);
                yield return Frames(4);
                var keep2 = Keepsakes.Find(p2, Keepsakes.GusAlbum);
                Report($"Gus's ten done inside the Album: the card is given ({keep2 != null}) but no reveal before his scene (reveals {revealsBefore} -> {album.DebugReveals}, seen {p2.Seen.Contains("album-reveal:gus-album")}, scene {p2.Seen.Contains("album-gus-card")}); the slip stays ({album.DebugGusPage.slip})",
                    keep2 != null && album.DebugReveals == revealsBefore && !p2.Seen.Contains("album-reveal:gus-album") && !p2.Seen.Contains("album-gus-card") && album.DebugGusPage.slip);
                album.Close();
                yield return Frames(2);
                _campaignScreen.Open();
                yield return Frames(2);
                yield return Press(Key.B);
                yield return Frames(3);
                bool scene2 = false;
                for (int i = 0; i < 60 && _storyScreen.IsOpen; i++) { if (_storyScreen.DebugText.Contains("thumbprint")) scene2 = true; _storyScreen.DebugAdvance(); yield return Frames(2); }
                yield return Frames(3);
                album.DebugSwitchTab(AlbumScreen.Tab.Front);
                album.DebugFrontJump(album.DebugGusSpread);
                yield return Frames(3);
                // (Stamps met at this open land first; the reveal follows them.)
                bool revealing2 = album.DebugRevealing;
                for (int i = 0; i < 60 && !revealing2 && album.DebugReveals == revealsBefore; i++) { yield return new WaitForSecondsRealtime(0.05f); revealing2 |= album.DebugRevealing; }
                yield return new WaitForSecondsRealtime(0.9f);
                Report($"…the next open plays his scene ({scene2}), then Gus's page reveals the keepsake ({revealing2}; reveals {album.DebugReveals}, slip gone {!album.DebugGusPage.slip}; open {album.IsOpen}, tab {album.DebugTab}, spread {album.DebugFrontSpread}/{album.DebugGusSpread}, scene seen {album.DebugGusSceneSeen}, landing {album.DebugLanding})",
                    scene2 && revealing2 && album.DebugReveals == revealsBefore + 1 && !album.DebugGusPage.slip && p2.Seen.Contains("album-reveal:gus-album"));
                album.Close();
                yield return Frames(2);
                profile = p2;
                c = c2;
                keep = keep2 ?? keepFirst;
            }

            // ---- A stamp-only duel: a results row, but no story batch and nothing saved for it ------------------------------------
            {
                var c3 = profile.Collection;
                var more = _cardPack!.All.Where(k => k.Alias == 0 && !c3.Owns(k.Code)).Select(k => k.Code).Take(Math.Max(0, 4000 - c3.Distinct)).ToList();
                foreach (var code in more)
                    c3.Insert(new CardCopy { Code = code, Rarity = Rarity.Common, Grade = 7, Seed = (uint)(c3.NextId * 7919 + 17), Id = c3.NextId++, Source = CopySource.Pack, Paid = 10, Printed = "2002-03" });
                var reward = new DuelReward();
                _campaign.AfterDuel(reward, "", null, false, false);
                var row = reward.Grants.FirstOrDefault(g => g.Character == CampaignState.StampRowCharacter)?.Text ?? "";
                ShowResultsSoon(new List<string>(), reward.Grants, _ => { });
                _campaign.Save();
                var saved = File.ReadAllLines(_campaign.SavePath);
                int storyLines = saved.Count(l => l.StartsWith("storyq"));
                Report($"a stamp-only duel: the results row \"{row}\", no story batch and no storyq line in the save ({storyLines})",
                    row.EndsWith("in your Album.") && storyLines == 0);
                yield return new WaitForSecondsRealtime(2.2f);
            }

            // ---- The Album button's mark follows a stamp recorded while the campaign screen is up -----------------------------------
            {
                album.DebugLandAll();
                _campaignScreen.Open();
                yield return Frames(2);
                bool before = _campaignScreen.DebugAlbumStampMark;
                var c4 = profile.Collection;
                var slabCode = _cardPack!.All.Where(k => k.Alias == 0 && !c4.Owns(k.Code)).Select(k => k.Code).First();
                c4.Insert(new CardCopy { Code = slabCode, Rarity = Rarity.Rare, Grade = 8, Slab = 8, Floor = 8, Seed = (uint)(c4.NextId * 7919 + 17), Id = c4.NextId++, Source = CopySource.Pack, Paid = 100, Printed = "2002-03" });
                var met = _campaign.CheckStamps(); // as a Recipe Book or structure deck over the campaign screen would
                yield return Frames(1);
                Report($"the Album button's mark follows a stamp recorded over the campaign screen ({before} -> {_campaignScreen.DebugAlbumStampMark}; met {string.Join(",", met)})",
                    !before && met.Contains("slab-1") && _campaignScreen.DebugAlbumStampMark);
            }

            // ---- Keepsake refusals: the Grading Desk, the Sell desk, Moth's van, Orvel's picker -----------------------------------
            {
                _campaignScreen.Close();
                _gradingDesk.DebugShow(0);
                yield return Frames(2);
                _gradingDesk.DebugSelect(keep!);
                yield return Frames(2);
                var blockedLine = _gradingDesk.DebugBlockedLine;
                // JAK-43 leftover: a keepsake's speed cards, Crack and resubmit and Crack are greyed, its odds hidden.
                var controls = _gradingDesk.DebugDeskControls;
                Report($"JAK-43: the Grading Desk greys a keepsake's controls (Crack and resubmit on {controls.submit}, Crack on {controls.crack}, a speed card clickable {controls.speed}) and hides its odds (shown {controls.odds})",
                    !controls.submit && !controls.crack && !controls.speed && !controls.odds);
                yield return Shot("desk-keepsake-greyed");
                var keepClear = _gradingDesk.DebugSlabClearance;
                // A normal slab beside it: every control on, the odds shown; both slabs whole above the speed cards.
                var normal = new CardCopy { Code = _cardPack!.All.First(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !profile.Collection.Owns(k.Code)).Code,
                    Rarity = Rarity.UltraRare, Grade = 8, Slab = 8, Floor = 8, Seed = 777, Id = profile.Collection.NextId++, Source = CopySource.Pack, Paid = 300, Printed = "2002-03" };
                profile.Collection.Insert(normal);
                _gradingDesk.DebugShow(0);
                yield return Frames(2);
                _gradingDesk.DebugSelect(normal);
                yield return Frames(2);
                var normalControls = _gradingDesk.DebugDeskControls;
                var normalClear = _gradingDesk.DebugSlabClearance;
                Report($"JAK-43: a normal slab at the desk keeps every control on (Crack and resubmit {normalControls.submit}, Crack {normalControls.crack}, a speed card {normalControls.speed}) and its odds ({normalControls.odds})",
                    normalControls.submit && normalControls.crack && normalControls.speed && normalControls.odds);
                Report($"JAK-43: the desk's slab ends above the speed cards, label and all (keepsake {keepClear.slabBottom:0} / normal {normalClear.slabBottom:0} px, the cards at {normalClear.cardsTop:0})",
                    keepClear.slabBottom > 0 && normalClear.slabBottom > 0 && keepClear.slabBottom <= keepClear.cardsTop && normalClear.slabBottom <= normalClear.cardsTop);
                yield return Shot("desk-slab-normal");
                profile.Collection.Remove(normal);
                _gradingDesk.DebugShow(0);
                yield return Frames(2);
                _gradingDesk.DebugSelect(keep!);
                yield return Frames(2);
                int dpDesk = profile.Dp;
                _gradingDesk.DebugSubmit(keep!);
                yield return Frames(2);
                var said = Plain(_gradingDesk.DebugStatus);
                _gradingDesk.DebugCrack(keep!);
                yield return Frames(2);
                Report($"the Grading Desk: the ▲ line \"{blockedLine}\"; submit refused (\"{said}\"); crack refused ({_gradingDesk.DebugCrackRefusals}); the slab stays a 9, at no desk, DP {dpDesk} -> {profile.Dp}",
                    blockedLine.Contains(Keepsakes.DeskGusUi) && said.Contains(Keepsakes.DeskGus) && _gradingDesk.DebugCrackRefusals == 1 && keep!.Slab == 9 && !keep.AtDesk && profile.Dp == dpDesk);
                yield return Shot("desk-keepsake");
                _gradingDesk.DebugShow(1);
                yield return Frames(2);
                var sellWhy = SellDesk.Blocked(profile, keep!, _campaign.NeededByDecks);
                Report($"the Sell desk refuses it: \"{sellWhy}\"", sellWhy == Keepsakes.SellGus);
                _gradingDesk.Close();
                _van.DebugShow(2);
                yield return Frames(2);
                _van.DebugTogglePick(keep!);
                yield return Frames(2);
                Report($"Moth's van refuses it: \"{_van.DebugStatusText}\"", _van.DebugKeepsakeRefusals == 1 && _van.DebugStatusText.Contains("That's from Gus"));
                yield return Shot("van-keepsake");
                _van.Close();
                // A Road keepsake (road:<rank>): the desk's and the van's Road words.
                var road = new CardCopy { Code = _cardPack!.All.First(k => k.Alias == 0 && !profile.Collection.Owns(k.Code)).Code, Rarity = Rarity.SuperRare, Grade = 8, Slab = 8, Floor = 8,
                    Seed = 4242, Id = profile.Collection.NextId++, Source = CopySource.Reward, Paid = 0, Printed = "2002-03", Keepsake = "road:4" };
                profile.Collection.Insert(road);
                _gradingDesk.DebugShow(0);
                yield return Frames(2);
                _gradingDesk.DebugSelect(road);
                yield return Frames(2);
                var roadLine = _gradingDesk.DebugBlockedLine;
                _gradingDesk.DebugSubmit(road);
                yield return Frames(2);
                var roadSaid = Plain(_gradingDesk.DebugStatus);
                int cracks = _gradingDesk.DebugCrackRefusals;
                _gradingDesk.DebugCrack(road);
                yield return Frames(2);
                Report($"the Grading Desk, a Road keepsake: the ▲ line \"{roadLine}\"; submit refused (\"{roadSaid}\"); crack refused ({_gradingDesk.DebugCrackRefusals - cracks}); still an 8 slab",
                    roadLine.Contains("A Road keepsake: it can't be graded or cracked.") && roadSaid.Contains(Keepsakes.DeskRoad) && _gradingDesk.DebugCrackRefusals == cracks + 1 && road.Slab == 8 && !road.AtDesk);
                yield return Shot("desk-keepsake-road");
                _gradingDesk.Close();
                _van.DebugShow(2);
                yield return Frames(2);
                int vanRefused = _van.DebugKeepsakeRefusals;
                _van.DebugTogglePick(road);
                yield return Frames(2);
                Report($"Moth's van, a Road keepsake: \"{_van.DebugStatusText}\"", _van.DebugKeepsakeRefusals == vanRefused + 1 && _van.DebugStatusText == Keepsakes.SellRoad);
                yield return Shot("van-keepsake-road");
                _van.Close();
                var spares = _campaign.OrvelSpares();
                Report($"Orvel's picker never offers it ({spares.Count} offered, the keepsake among them {spares.Contains(keep!)})", !spares.Contains(keep!));
            }

            // ---- DP: only the confirmed buy moved it (on the save that bought) -----------------------------------------------------
            int coverSpent = buyer.DpSpent.TryGetValue(Ledger.AlbumCover, out var cs) ? cs : 0;
            Report($"the Album's only DP: one cover buy at album.cover ({coverSpent:N0})", coverSpent == 5500 && buyer.DpEarned.Keys.All(k => k != Ledger.AlbumCover));

            Report($"no exception in the JAK-41 rows ({exceptions})", exceptions == 0);
            Application.logMessageReceived -= onLog;
            AlbumMaterials.FixedLight = null;
            _campaignScreen.Open();
            yield return Frames(2);
        }

        /// <summary>CIE76 dE between two sRGB colours.</summary>
        private static float DeltaE(Color a, Color b)
        {
            Vector3 Lab(Color c)
            {
                float F(float v) => v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
                float r = F(c.r), g = F(c.g), bl = F(c.b);
                float x = (0.4124f * r + 0.3576f * g + 0.1805f * bl) / 0.95047f, y = 0.2126f * r + 0.7152f * g + 0.0722f * bl, z = (0.0193f * r + 0.1192f * g + 0.9505f * bl) / 1.08883f;
                float f(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3) : 7.787f * t + 16f / 116;
                return new Vector3(116 * f(y) - 16, 500 * (f(x) - f(y)), 200 * (f(y) - f(z)));
            }
            return Vector3.Distance(Lab(a), Lab(b));
        }

        /// <summary>The art doc's rows for the two covers built first (the look check runs before covers.txt is read).</summary>
        private static readonly (string id, string look, bool premium)[] LookRows =
        {
            ("gus-old", "leather #3B2A1F | spine leather #2B2118 | thread #B8862B@0.35 | metal none | corners none | ornament rule | title blind | bands 3 | edges paper | extras worn", false),
            ("tooled-leather", "morocco #12352A | spine morocco #0C261E | metal gold #E6C27A | corners filigree | ornament frame | title label #7A1E1E | bands 5 | edges gilt | endpaper marbled #12352A #7A1E1E #E6C27A | extras ribbon #7A1E1E", true),
        };

        /// <summary>
        /// The covers' look (ART section 8): gus-old and tooled-leather closed at 100% and the open frame of each, with the light
        /// fixed; the tiles' paint and upload times. Eye check: grain visible, no tile repeat, stitches read as stitches.
        /// </summary>
        private IEnumerator AlbumCoverLookShots(string folder, Action<string, bool> report)
        {
            AlbumMaterials.FixedLight = new Vector3(0.28f, 0.82f, 0.6f);
            AlbumMaterials.Warm();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (AlbumMaterials.DebugPaintMs <= 0 && watch.Elapsed.TotalSeconds < 10) yield return null;
            report($"the cover tiles painted on a worker in {AlbumMaterials.DebugPaintMs:0} ms", AlbumMaterials.DebugPaintMs > 0);
            for (int i = 0; i < 20; i++) { AlbumMaterials.Pump(); AlbumMaterials.PushLight(); yield return null; }
            report($"tiles uploaded one a frame: {AlbumMaterials.DebugTilesUploaded}, {AlbumMaterials.DebugUploadMs:0.0} ms in all, the longest {AlbumMaterials.DebugUploadMaxMs:0.0} ms", AlbumMaterials.DebugTilesUploaded > 0);
            var T = UiTheme.Current;
            var overlay = Ui.Overlay(transform, "CoverLook", 40);
            Ui.Image(overlay, T.Base);
            var looks = LookRows.Select(r => CoverLook.Parse(r.look, r.premium, r.id)).ToList();
            report($"the look rows parse with no unknown word ({string.Join("; ", looks.Select(l => l.Id + ": " + string.Join(",", l.Unknown)))})", looks.All(l => l.Unknown.Count == 0));
            float x = 80;
            foreach (var look in looks)
            {
                var holder = Ui.Box(overlay, x, 120, 566, 736);
                CoverView.Build(holder, look, CoverFace.Thumb);
                report($"{look.Id} closed: {CoverView.DebugLastElements} elements (budget 70 a front + spine)", CoverView.DebugLastElements <= 90);
                x += 660;
            }
            var side = Ui.Box(overlay, 1420, 120, 420, 736);
            Ui.Text(side, "gus-old (left), tooled-leather (right): closed, 100%", 20, T.Text);
            for (int i = 0; i < 3; i++) { AlbumMaterials.PushLight(); yield return null; }
            yield return new WaitForSecondsRealtime(0.3f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "album-closed-looks.png"));
            yield return null;
            foreach (Transform t in overlay) Destroy(t.gameObject);
            yield return null;
            foreach (var look in looks)
            {
                var book = Ui.Box(overlay, 36, 244, 1044, 736);
                CoverView.Build(book, look, CoverFace.OpenFrame);
                foreach (var px in new[] { 10f, 532f })
                {
                    var page = Ui.Box(book, px, 10, 502, 702);
                    Ui.Image(page, T.PanelDeep);
                }
                CoverView.BuildOpenTop(book, look);
                var plate = Ui.Box(overlay, 1120, 300, 478, 266);
                CoverView.Build(plate, look, CoverFace.BookplateBorder);
                var parch = Ui.Box(plate, 10, 10, 458, 246);
                Ui.Image(parch, Ui.Hex("#EFE6D2"));
                var end = Ui.Box(overlay, 1120, 600, 250, 350);
                CoverView.Build(end, look, CoverFace.Endpaper);
                for (int i = 0; i < 3; i++) { AlbumMaterials.PushLight(); yield return null; }
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-open-look-{look.Id}.png"));
                yield return null;
                foreach (Transform t in overlay) Destroy(t.gameObject);
                yield return null;
            }
            Destroy(overlay.parent.gameObject);
            AlbumMaterials.FixedLight = null;
        }

        /// <summary>
        /// `-albumcheck`'s JAK-44 rows (docs/dev/ALBUM-NEXT-UI-2026-11-29.md section 17, rows 16-19, and the spec's JAK-44 list):
        /// spreads.txt loaded; the starter rule reads the shipped starter deck, never the player's own; T and pad X cycling
        /// Sets, Themes, Spreads; the Spreads shelf (open spines, one sealed spine naming nothing, "+N more later", Gus's tip);
        /// First Pages finishing on the first visit, its COMPLETE stamp landing once (`stamp`, then `burst`; the landing driven
        /// to a fixed time for the mid shot), saved landed in the save file; First Rivals early (unmet rivals sealed, a met
        /// rival's card named only when allowed); the Lecture's sealed spans naming nothing; a rule pocket; Gus's First Box
        /// finished by a real Card Trader trade and Ryo's Notebook by a real Find in packs buy, neither landing behind the panel
        /// (they land when it closes), a key the frame after the landing starts finishing it with its sounds from then; spread-1
        /// and the firstspread scene once ever; finished stays finished after a sale; spreads-6 and Library Buckram; the grid
        /// on a spread; reduced motion; a landing interrupted by Tab (its queued line kept across tabs) and by closing the Album
        /// (before the contact: unlanded for next time; after: finished, its line kept; no sound after the close). Each assert
        /// fails without its feature.
        /// </summary>
        private IEnumerator AlbumSpreadCheck(string folder, Action<string, bool> report, Keyboard keys)
        {
            static string Ascii(string s)
            {
                var sb = new System.Text.StringBuilder(s.Length);
                foreach (char ch in s) sb.Append(ch == '·' ? '-' : ch == '✓' ? 'v' : ch == '…' ? '.' : ch == '×' ? 'x' : ch < 128 ? ch : '?');
                return sb.ToString();
            }
            void Report(string what, bool ok) => report("JAK-44: " + Ascii(what), ok);
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            // A key, then a second key exactly one frame later (the frame after whatever the first one started).
            IEnumerator KeyThen(Key first, Key second)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(first));
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState(first, second));
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
                yield return TextRule($"album-{name}", report);
                yield return null;
            }
            IEnumerator ShotNow(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"album-{name}.png"));
            }
            var album = _album;
            int exceptions = 0;
            Application.LogCallback onLog = (msg, st, type) => { if (type == LogType.Exception) exceptions++; };
            Application.logMessageReceived += onLog;
            AlbumScreen.DebugHoldSpreads = false;
            AlbumScreen.DebugHoldStamps = true;
            AlbumScreen.DebugSkipCoverMoment = true;
            AlbumScreen.DebugLandAt = null;
            FxSettings.ReducedMotionOverride = false;
            string today = CampaignState.Today().ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
            // The save file as written (not the profile in memory): a spread stamp's landed flag ("" when no line).
            string SavedLanded(string id)
            {
                var line = File.ReadAllLines(_campaign.SavePath).FirstOrDefault(l => l.StartsWith($"albumstamp {id} "));
                return line == null ? "" : line.Split(' ').Last();
            }
            int SoundsAfter(float t, params string[] names) => Sounds.Log.Count(e => e.Time > t && (names.Length == 0 || names.Contains(e.Name)));
            float FirstSound(string name) => Sounds.Log.Where(e => e.Name == name).Select(e => e.Time).DefaultIfEmpty(-1).First();

            var cat = _campaign.Spreads;
            Report($"spreads.txt: {cat.All.Count} spreads, {cat.Problems.Count} problems ({string.Join("; ", cat.Problems.Take(3))}); the Album shows its shelf ({album.DebugSpreadsOn})",
                cat.All.Count == 11 && cat.Problems.Count == 0 && album.DebugSpreadsOn); // JAK-45: the 8 launch spreads and the-road; JAK-60: office-hours and the-shoebox, hidden

            _campaign.Start(CampaignState.Starters[0]);
            var p = _campaign.Profile!;
            p.AlbumOpened = true;
            p.Seen.Add("album-gift");
            p.Seen.Add("album-tip:front");
            _campaign.Save();
            var c = p.Collection;
            int dp0 = p.Dp, spent0 = p.DpSpent.Values.Sum(), earned0 = p.DpEarned.Values.Sum(), packPrice = 0;
            string packSink = "";
            CardCopy Add(uint code, Rarity rarity = Rarity.Common)
            {
                var copy = new CardCopy { Code = code, Rarity = rarity, Grade = 7, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++, Source = CopySource.Pack, Paid = 10, Printed = "2002-03" };
                c.Insert(copy);
                return copy;
            }

            // ---- The starter rule reads the shipped starter deck, never the player's own decks ------------------------------
            var shipped = _library.Load(CampaignState.Starters[0].Deck);
            var shippedCodes = new HashSet<uint>(shipped.Main.Concat(shipped.Extra).Concat(shipped.Side).Select(x => Banlist.BaseCode(x, _cardPack!)));
            uint stranger = _cardPack!.All.Where(k => k.Alias == 0 && !shippedCodes.Contains(k.Code) && (k.Type & CardType.Monster) != 0).Select(k => k.Code).First();
            var own = _library.Load(p.Deck);
            own.Main.Add(stranger);
            _library.Save(own);
            Add(stranger, Rarity.SecretRare);
            _album.Open();
            yield return Frames(3);
            var starter = album.DebugSpreadContext?.StarterCodes ?? new HashSet<uint>();
            Report($"the starter rule's cards are the shipped starter deck's ({starter.Count} = {shippedCodes.Count}); a Secret Rare added to your own deck isn't one ({starter.Contains(stranger)})",
                starter.SetEquals(shippedCodes) && !starter.Contains(stranger));

            // ---- The cover drawer names no sealed spread: Library Buckram's way to it while the Lecture is sealed -------------
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            yield return Frames(2);
            album.DebugOpenDrawer();
            yield return Frames(2);
            album.DebugDrawerSelect("library-buckram");
            yield return Frames(2);
            var buckramPanel = album.DebugPanelText;
            Report($"the drawer's Library Buckram panel names no sealed spread (\"{buckramPanel.Split('\n').FirstOrDefault(l => l.StartsWith("Earned"))}\")",
                buckramPanel.Contains("Earned by finishing a spread for later") && !buckramPanel.Contains("Lecture") && !buckramPanel.Contains("of 8"));
            yield return Press(Key.Escape);
            yield return Frames(2);

            // ---- 16: the Spreads shelf (T from Sets: Themes, then Spreads; Shift+T back; pad X) ---------------------------------
            album.DebugSwitchTab(AlbumScreen.Tab.Sets);
            yield return Frames(2);
            if (album.DebugOpenSet != null) album.DebugCloseSet();
            yield return Press(Key.T);
            int afterOne = album.DebugShelfKind;
            yield return Press(Key.T);
            yield return Frames(2);
            Report($"T cycles the shelves: Sets, Themes ({afterOne}), Spreads ({album.DebugShelfKind})", afterOne == 1 && album.DebugShelfKind == 2);
            var tools = album.DebugToolbarButtons;
            Report($"the Spreads shelf's toolbar: three shelf chips, no search, no sort, no filters ({string.Join(", ", tools)}; search {album.DebugShelfSearchShown})",
                tools.Contains("Sets") && tools.Contains("Themes") && tools.Contains("Spreads") && !tools.Contains("Incomplete only") && !tools.Contains("Started only") && !album.DebugShelfSearchShown);
            Report($"Gus's first-visit line on the Spreads shelf (\"{album.DebugStatus}\")", album.DebugStatus.Contains("Spreads are small pages for small goals"));
            var spines = album.DebugSpreadSpines;
            var openIds = cat.All.Where(s => s.Opens.All(o => o == "always")).Select(s => s.Id).ToList();
            var shut = cat.All.Where(s => !openIds.Contains(s.Id) && s.Id != AlbumRoad.SpreadId && !s.Hidden).ToList(); // JAK-45: a shut Road is absent, not sealed; JAK-60: so is a hidden spread
            var openSpines = spines.Where(s => s.kind == "SpreadSpine").ToList();
            var sealedSpines = spines.Where(s => s.kind == "SealedSpreadSpine").ToList();
            Report($"open spines in file order ({string.Join(" / ", openSpines.Select(s => s.words.Split(" | ").Skip(1).FirstOrDefault()))}), then one sealed spine \"{sealedSpines.FirstOrDefault().words}\"",
                openSpines.Count == openIds.Count && openSpines.Select(s => s.words).Zip(openIds, (w, id) => w.Contains(cat.Get(id)!.Title)).All(x => x)
                && sealedSpines.Count == 1 && sealedSpines[0].words == "A spread for later | SEALED" && spines.Last().kind == "SealedSpreadSpine");
            string shelfWords = string.Join(" ", spines.Select(s => s.words)) + " " + album.DebugSummary + " " + album.DebugStatus + " " + album.DebugHints + " " + album.DebugPanelText;
            var leaked = shut.Concat(cat.All.Where(s => s.Hidden)).Where(s => shelfWords.Contains(s.Title) || shelfWords.Contains(s.Note)).Select(s => s.Id).ToList();
            Report($"sealed spreads name nothing on the shelf (titles or notes found: {leaked.Count})", leaked.Count == 0 && shut.Count > 0);
            Report($"the summary \"{album.DebugSummary}\" counts the sealed as \"+{shut.Count} more later\"", album.DebugSummary == $"Spreads finished: 1 of {openIds.Count} · +{shut.Count} more later");
            var fpSpine = openSpines.FirstOrDefault(s => s.words.Contains("First Pages")).words ?? "";
            Report($"First Pages finished at the open: its spine \"{fpSpine}\" (8 of 8, NEW until its stamp lands)", fpSpine.Contains("Gus") && fpSpine.Contains("8 of 8") && fpSpine.Contains("NEW"));
            yield return Shot("spreads-shelf");
            yield return Press(Key.LeftShift, Key.T);
            int back = album.DebugShelfKind;
            yield return Press(Key.T);
            Report($"Shift+T goes back to Themes ({back}); T again to Spreads ({album.DebugShelfKind})", back == 1 && album.DebugShelfKind == 2);
            {
                var pad = InputSystem.AddDevice<Gamepad>("AlbumSpreadPad");
                IEnumerator PadPress(GamepadButton button)
                {
                    pad.MakeCurrent();
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                    yield return Frames(3);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return Frames(3);
                }
                yield return PadPress(GamepadButton.DpadDown); // the pad drives (highlight mode)
                var kinds = new List<int>();
                for (int i = 0; i < 3; i++) { yield return PadPress(GamepadButton.West); kinds.Add(album.DebugShelfKind); }
                InputSystem.RemoveDevice(pad);
                yield return Frames(3);
                Report($"pad X cycles the shelves too: Spreads -> {string.Join(" -> ", kinds)}", kinds.SequenceEqual(new[] { 0, 1, 2 }));
                yield return Press(Key.Home);
            }

            // ---- 17: First Pages: its stamp lands on the note card once, `stamp` then `burst`; Gus's line; not spread-1 ---------
            Sounds.ClearLog();
            AlbumScreen.DebugLandAt = 0.1f; // the landing held 0.1 s in (before the contact) for the mid-landing look
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Enter));
            for (int i = 0; i < 20 && !album.DebugSpreadLanding; i++) yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(3);
            bool landing = album.DebugSpreadLanding;
            var mid = album.DebugNoteStamp;
            int stampsMid = Sounds.Log.Count(e => e.Name == "stamp");
            yield return ShotNow("spread-first-pages-landing");
            AlbumScreen.DebugLandAt = null;
            yield return new WaitForSecondsRealtime(0.6f);
            var done = album.DebugNoteStamp;
            var log = Sounds.Log.ToList();
            int stampAt = log.FindIndex(e => e.Name == "stamp"), burstAt = log.FindIndex(e => e.Name == "burst");
            float gap = stampAt >= 0 && burstAt >= 0 ? log[burstAt].Time - log[stampAt].Time : -1;
            Report($"Enter opens First Pages ({album.DebugOpenSpreadId}); its stamp lands on the note card: 0.1 s in, scale {mid.scale:0.00} alpha {mid.alpha:0.00} and no `stamp` yet ({stampsMid}); landed: scale {done.scale:0.00} alpha {done.alpha:0.00}",
                album.DebugOpenSpreadId == "first-pages" && landing && mid.shown && Mathf.Abs(mid.scale - 1.12f) < 0.03f && mid.alpha < 0.9f && stampsMid == 0
                && done.shown && Mathf.Abs(done.scale - 1) < 0.01f && done.alpha > 0.99f && !album.DebugSpreadLanding);
            Report($"the sounds: `stamp` x{log.Count(e => e.Name == "stamp")}, then `burst` x{log.Count(e => e.Name == "burst")} {gap:0.00} s later",
                log.Count(e => e.Name == "stamp") == 1 && log.Count(e => e.Name == "burst") == 1 && burstAt > stampAt && gap > 0.03f && gap < 0.12f);
            Report($"saved landed in the save file (albumstamp spread:first-pages ... {SavedLanded("spread:first-pages")}); Gus's line (\"{album.DebugStatus}\"); the note card keeps \"{done.count}\"",
                SavedLanded("spread:first-pages") == "1" && album.DebugStatus.StartsWith("Gus: See that? Your starter deck filled a page already.") && done.count == $"Finished {today}");
            var fpPockets = album.DebugSpreadPockets;
            Report($"8 pockets filled from the starter (faces {album.DebugSpreadFaces}), the cursor on the note card ({album.DebugSpreadCursor}), First Pages doesn't count for spread-1 ({p.Stamps.ContainsKey("spread-1")})",
                fpPockets.Count == 9 && fpPockets.Skip(1).All(x => x.kind == "Card") && album.DebugSpreadFaces == 8 && album.DebugSpreadCursor == 0 && !p.Stamps.ContainsKey("spread-1"));
            var notePanel = album.DebugPanelText;
            Report($"the note card's panel: \"THIS SPREAD\", Gus's note and 8 ticked rows", album.DebugPanelCaption == "THIS SPREAD" && notePanel.Contains("Every collection starts somewhere") && notePanel.Split('\n').Count(l => l.EndsWith(" ✓")) == 8);
            yield return Shot("spread-first-pages");
            yield return Press(Key.DownArrow);
            yield return Frames(3);
            Report($"the next action shows Gus's done line (\"{album.DebugStatus}\")", album.DebugStatus.StartsWith("Gus: First page, full."));
            yield return Press(Key.Escape);
            yield return Frames(2);
            fpSpine = album.DebugSpreadSpines.FirstOrDefault(s => s.words.Contains("First Pages")).words ?? "";
            Report($"Esc: back to the shelf ({album.DebugOpenSpreadId == null}); First Pages' spine has its stamp and date, no NEW (\"{fpSpine}\")",
                album.DebugOpenSpreadId == null && fpSpine.Contains("COMPLETE") && fpSpine.Contains("Finished") && !fpSpine.Contains("NEW"));
            int landings = album.DebugSpreadLandings;
            Sounds.ClearLog();
            album.DebugOpenSpread("first-pages");
            yield return new WaitForSecondsRealtime(0.5f);
            Report($"opened again: it lands once (landings {landings} -> {album.DebugSpreadLandings}, `stamp` x{Sounds.Log.Count(e => e.Name == "stamp")}), drawn landed ({album.DebugNoteStamp.shown})",
                album.DebugSpreadLandings == landings && Sounds.Log.Count(e => e.Name == "stamp") == 0 && album.DebugNoteStamp.shown);
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- 18: First Rivals early: unmet rivals sealed; a met rival's card named only when it may be ---------------------
            // (The first circuit's matches won: its rivals met. A met, unbeaten rival's card is always on sale in this data: the
            // current and next circuits' decks have house packs on the shelves, and earlier rivals are beaten in real play; so
            // the "card still hidden" state needs an edited save. What's asserted: nothing hidden is named, and a named card is
            // one you may see: owned or on sale.)
            for (int m = 0; m < _campaign.Circuits.All[0].Matches.Count; m++) p.MatchWins[Profile.MatchKey(0, m)] = 1;
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugOpenSpread("rivals");
            yield return Frames(3);
            var rivals = cat.Get("rivals")!;
            var rp = album.DebugSpreadPockets.Skip(1).ToList();
            var ctx = album.DebugSpreadContext!;
            var unmet = rp.Where(x => x.kind == "Sealed" && x.words == AlbumSpreads.UnmetWords).ToList();
            var metSig = rp.Where(x => x.kind == "Spread" && x.words.EndsWith("'s signature card")).ToList();
            var hiddenSig = metSig.Where(x => x.code == 0).ToList();
            var namedBad = metSig.Where(x => x.code != 0 && !(c.Owns(x.code) || ctx.OnSale(x.code) || album.DebugIndex!.OnSale(x.code))).ToList();
            Report($"First Rivals early: {unmet.Count} \"A rival you haven't met\" (sealed, nothing named); {metSig.Count} met rivals' pockets read \"{metSig.FirstOrDefault().words}\" on the page, each card named only when owned or on sale ({namedBad.Count} not; {hiddenSig.Count} hidden)",
                unmet.Count > 0 && unmet.All(x => x.code == 0) && metSig.Count > 0 && namedBad.Count == 0 && album.DebugSpreadPageText.Contains(metSig[0].words));
            var secrets = new List<string>();
            foreach (var x in rp.Where(x => x.kind != "Card" && x.code == 0))
            {
                var arg = rivals.Slots[x.slot].Rules.First(r => r.Kind == SpreadRuleKind.Sig).Arg;
                uint sig = _campaign.Unlocks.SignatureOf(arg);
                if (sig != 0 && _cardPack.Get(sig)?.Name is string cardName) secrets.Add(cardName);
                // (Vera curates the page: her name is on its note card whether you've met her or not.)
                if (x.words == AlbumSpreads.UnmetWords && arg != rivals.Curator) secrets.Add(_campaign.CharacterName(arg));
            }
            var seen = new System.Text.StringBuilder(album.DebugSpreadPageText + "\n" + album.DebugSummary + "\n" + album.DebugStatus);
            foreach (var x in rp)
            {
                album.DebugSpreadSelectSlot(x.slot);
                yield return Frames(1);
                seen.Append("\n" + album.DebugPanelText);
            }
            album.DebugSelectIndex(0);
            yield return Frames(1);
            seen.Append("\n" + album.DebugPanelText);
            var found = secrets.Distinct().Where(s => s.Length > 2 && seen.ToString().Contains(s)).ToList();
            Report($"no hidden card or unmet rival is named on the pages, the header or any pocket's panel ({secrets.Distinct().Count()} secrets, found: {string.Join(", ", found)})", secrets.Count > 0 && found.Count == 0);
            int filledRivals = rp.Count(x => x.kind == "Card");
            Report($"sealed and ghost pockets request no face ({album.DebugSpreadFaces} faces for {filledRivals} filled)", album.DebugSpreadFaces == filledRivals);
            if (unmet.Count > 0) album.DebugSpreadSelectSlot(unmet[0].slot);
            yield return Frames(2);
            Report($"an unmet rival's panel: \"A rival you haven't met\", no actions ({string.Join(",", album.DebugPanelButtons)})",
                album.DebugPanelText.Contains("A rival you haven't met") && !album.DebugPanelButtons.Contains("FindInPacks"));
            yield return Shot("spread-unmet");
            if (metSig.Count > 0) album.DebugSpreadSelectSlot(metSig[0].slot);
            yield return Frames(2);
            yield return Shot("spread-sealed");
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- Hollis's Lecture opens (after his scene): a later span's pocket is sealed and names nothing ----------------
            p.Seen.Add("novice");
            album.DebugAfterBuy();
            yield return Frames(2);
            bool lectureOpen = album.DebugOpenSpread("lecture");
            yield return Frames(3);
            var lp = album.DebugSpreadPockets.Skip(1).ToList();
            var lecture = cat.Get("lecture")!;
            var sealedSpans = lp.Where(x => x.kind == "Sealed").Select(x => lecture.Slots[x.slot].Rules.First(r => r.Kind == SpreadRuleKind.Printed).Arg).ToList();
            var lectureWords = new System.Text.StringBuilder(album.DebugSpreadPageText);
            foreach (var x in lp.Where(x => x.kind == "Sealed"))
            {
                album.DebugSpreadSelectSlot(x.slot);
                yield return Frames(1);
                lectureWords.Append("\n" + album.DebugPanelText);
            }
            var spanLeak = sealedSpans.Where(sp => lectureWords.ToString().Contains(sp)).ToList();
            Report($"after Hollis's scene the Lecture opens ({lectureOpen}); its later spans are sealed \"Not in the shop yet\" ({string.Join(" ", sealedSpans)}) and their years show nowhere ({spanLeak.Count})",
                lectureOpen && sealedSpans.Count > 0 && lp.Where(x => x.kind == "Sealed").All(x => x.words == AlbumSpreads.SealedWords && x.code == 0) && spanLeak.Count == 0);
            yield return Shot("spread-lecture-sealed");
            album.DebugCloseSpread();
            yield return Frames(2);
            album.DebugOpenSpread("ryos-notebook");
            yield return Frames(3);
            var ruleOne = album.DebugSpreadPockets.FirstOrDefault(x => x.kind == "Spread");
            if (ruleOne.kind != null)
            {
                album.DebugSpreadSelectSlot(ruleOne.slot);
                yield return Frames(2);
                Report($"an empty rule pocket shows its rule in words (\"{ruleOne.words}\") on the page and in its panel, with whether you own a fit, and no Find in packs",
                    ruleOne.words.Length > 0 && ruleOne.code == 0 && album.DebugSpreadPageText.Contains(ruleOne.words.Split(' ')[0]) && album.DebugPanelText.Contains(ruleOne.words)
                    && (album.DebugPanelText.Contains("Nothing you own fits yet.") || album.DebugPanelText.Contains("What fits is already in another pocket here.")) && !album.DebugPanelButtons.Contains("FindInPacks"));
            }
            else Report("an empty rule pocket on Ryo's Notebook", false);
            yield return Shot("spread-rule");
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- Gus's First Box finished by a real Card Trader trade: it waits for the panel, then lands; a key finishes it ----
            var box = cat.Get("first-box")!;
            var boxCodes = box.Slots.Select(sl => uint.Parse(sl.Rules.First(r => r.Kind == SpreadRuleKind.Card).Arg.Split(',')[0])).ToList();
            var last = boxCodes.Last(x => !c.Owns(x));
            foreach (var code in boxCodes) if (!c.Owns(code) && code != last) Add(code);
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugOpenSpread("first-box");
            yield return Frames(3);
            var bp = album.DebugSpreadPockets.Skip(1).ToList();
            var ghost = bp.FirstOrDefault(x => x.kind == "Spread");
            if (ghost.kind != null) { album.DebugSpreadSelectSlot(ghost.slot); yield return Frames(2); }
            string ghostName = _cardPack.Get(last)?.Name ?? "?";
            Report($"Gus's First Box at 8 of 9: the missing pocket names its card ({ghost.words}) with WHERE TO GET IT and Find in packs",
                bp.Count(x => x.kind == "Card") == 8 && ghost.code == last && ghost.words == ghostName && album.DebugPanelText.Contains("WHERE TO GET IT") && album.DebugPanelButtons.Contains("FindInPacks"));
            int savedTokens = p.Tokens;
            p.Tokens = 5;
            yield return Press(Key.P);
            yield return Frames(2);
            yield return Press(Key.T);
            yield return Frames(2);
            yield return Press(Key.Enter);
            yield return Frames(5);
            var tradeStatus = album.DebugStatus;
            Report($"a real trade (P, T, Enter) gets {ghostName} ({c.Owns(last)}) and finishes the spread (stamp {p.Stamps.ContainsKey("spread:first-box")}), but nothing lands behind the open panel (panel {album.DebugFindOpen}, landing {album.DebugSpreadLanding}, landed {p.Stamps.TryGetValue("spread:first-box", out var tr) && tr.Landed}, stamp drawn {album.DebugNoteStamp.shown}); the Trader's line stays (\"{tradeStatus}\")",
                c.Owns(last) && p.Stamps.ContainsKey("spread:first-box") && album.DebugFindOpen && !album.DebugSpreadLanding && tr != null && !tr.Landed && !album.DebugNoteStamp.shown && tradeStatus.StartsWith("Traded "));
            Sounds.ClearLog();
            int finishedBefore = album.DebugMomentsFinished, landedBefore = album.DebugSpreadLandings;
            yield return KeyThen(Key.Escape, Key.DownArrow); // Esc closes the panel (the stamp lands); Down the very next frame
            var boxStamp = album.DebugNoteStamp;
            float start = album.DebugSpreadLandStart;
            yield return new WaitForSecondsRealtime(0.3f);
            float sAt = FirstSound("stamp"), bAt = FirstSound("burst");
            Report($"Esc closes the panel and the stamp lands then ({landedBefore} -> {album.DebugSpreadLandings}); Down the next frame finishes it, not skipped: landed (scale {boxStamp.scale:0.00}, alpha {boxStamp.alpha:0.00}, saved {SavedLanded("spread:first-box")}), `stamp` at the key ({sAt - start:0.000} s after the start), `burst` {bAt - sAt:0.00} s later",
                !album.DebugFindOpen && album.DebugSpreadLandings == landedBefore + 1 && album.DebugMomentsFinished > finishedBefore && !album.DebugSpreadLanding && boxStamp.shown
                && Mathf.Abs(boxStamp.scale - 1) < 0.01f && boxStamp.alpha > 0.99f && SavedLanded("spread:first-box") == "1"
                && Sounds.Log.Count(e => e.Name == "stamp") == 1 && Sounds.Log.Count(e => e.Name == "burst") == 1 && sAt >= start && sAt - start < 0.12f && bAt - sAt > 0.03f && bAt - sAt < 0.12f);
            Report($"Gus's done line (\"{album.DebugStatus}\"); spread-1 recorded ({p.Stamps.ContainsKey("spread-1")}); its scene is due ({p.Seen.Contains("album-firstspread:first-box")})",
                album.DebugStatus.StartsWith("Gus: That's my first box, near enough.") && p.Stamps.ContainsKey("spread-1") && p.Seen.Contains("album-firstspread:first-box"));
            p.Tokens = savedTokens;
            yield return Shot("spread-traded");
            album.Close();
            yield return Frames(2);

            // ---- The first counted spread's scene plays before the Album opens, once ever ------------------------------------
            AlbumScreen.DebugHoldStamps = false;
            _campaignScreen.Open();
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            bool firstScene = false;
            for (int i = 0; i < 60 && _storyScreen.IsOpen; i++) { if (_storyScreen.DebugText.Contains("My first box, filled from yours")) firstScene = true; _storyScreen.DebugAdvance(); yield return Frames(2); }
            yield return Frames(3);
            Report($"the next open plays Gus's first-spread scene first ({firstScene}; seen {p.Seen.Contains("first-spread-first-box")}), then the Album opens ({album.IsOpen})", firstScene && album.IsOpen && p.Seen.Contains("first-spread-first-box"));
            yield return new WaitForSecondsRealtime(1.2f);
            album.DebugFinishMoments();
            album.Close();
            yield return Frames(2);
            _campaignScreen.Open();
            yield return Frames(2);
            yield return Press(Key.B);
            yield return Frames(3);
            bool again = _storyScreen.IsOpen && _storyScreen.DebugText.Contains("My first box");
            for (int i = 0; i < 60 && _storyScreen.IsOpen; i++) { _storyScreen.DebugAdvance(); yield return Frames(2); }
            yield return Frames(3);
            Report($"...and never again (story at the next open: {again})", !again && album.IsOpen);
            album.DebugFinishMoments();
            AlbumScreen.DebugHoldStamps = true;

            // ---- 19: finished stays finished after a sale ---------------------------------------------------------------
            foreach (var copy in c.CopiesOf(boxCodes[0]).ToList()) c.Remove(copy);
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            var boxSpine = album.DebugSpreadSpines.FirstOrDefault(s => s.words.Contains(box.Title)).words ?? "";
            album.DebugOpenSpread("first-box");
            yield return Frames(3);
            var soldStamp = album.DebugNoteStamp;
            var soldPocket = album.DebugSpreadPockets.FirstOrDefault(x => x.slot == 0);
            string soldName = _cardPack.Get(boxCodes[0])?.Name ?? "?";
            album.DebugSelectIndex(0);
            yield return Frames(2);
            string soldHeader = album.DebugPanelText;
            Report($"a card sold: the stamp stays ({soldStamp.shown}), the note card counts \"{soldStamp.count}\", the header and spine keep \"Finished\"; the pocket shows its empty state (\"{soldPocket.words}\"); the spine \"{boxSpine}\"",
                soldStamp.shown && soldStamp.count == "8 of 9" && soldHeader.Contains("9 pockets · Finished ") && soldPocket.kind == "Spread" && soldPocket.words == soldName
                && boxSpine.Contains("8 of 9") && boxSpine.Contains("COMPLETE") && boxSpine.Contains("Finished ") && p.Stamps.ContainsKey("spread:first-box"));
            album.DebugSpreadSelectSlot(0);
            yield return Frames(2);
            yield return Shot("spread-sold");
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- Ryo's Notebook finished by a real Find in packs buy: a pack of its last set (7 commons) ---------------------
            album.DebugOpenSpread("ryos-notebook");
            yield return Frames(3);
            var ryo = cat.Get("ryos-notebook")!;
            string SetOf(int slot) => ryo.Slots[slot].Rules.First(r => r.Kind == SpreadRuleKind.Set).Arg;
            var sets = album.DebugIndex!.Sets;
            var ryoPockets = album.DebugSpreadPockets.Skip(1).ToList();
            var targetPocket = ryoPockets.FirstOrDefault(x => x.kind == "Spread" && sets.FirstOrDefault(sx => sx.Set.Info.Code == SetOf(x.slot)) is SetChecklist tl && !tl.Sealed);
            if (targetPocket.kind == null) Report("Ryo's Notebook has an empty pocket for a set on sale", false);
            else
            {
                string target = SetOf(targetPocket.slot);
                var targetSet = sets.First(sx => sx.Set.Info.Code == target).Set;
                foreach (var x in ryoPockets.Where(x => x.kind != "Card" && x.slot != targetPocket.slot))
                {
                    var set = sets.FirstOrDefault(sx => sx.Set.Info.Code == SetOf(x.slot))?.Set;
                    var common = set?.Pool.GetValueOrDefault(Rarity.Common)?.FirstOrDefault(k => _cardPack.Get(k)?.Alias == 0 && !c.Owns(k) && !targetSet.Pool.Values.Any(v => v.Contains(k)));
                    if (common is uint cc && cc != 0) Add(cc);
                }
                _campaign.Save();
                album.DebugAfterBuy();
                yield return Frames(2);
                int filled = album.DebugSpreadPockets.Count(x => x.kind == "Card");
                uint findCode = targetSet.Pool.GetValueOrDefault(Rarity.Common)?.FirstOrDefault(k => _cardPack.Get(k)?.Alias == 0 && !c.Owns(k)) ?? 0;
                // JAK-111: the shop charges today's price: Gus's, under packs.pick, on the Pick's packs while the day's Gus's-price
                // packs last; else the set's own, under its sink. Every run buys twice (the check's own save; the game's choice is
                // untouched): this buy with the target set pinned as today's Pick, the second (below) with another set pinned.
                void PinPick(bool on)
                {
                    if (!(_campaign.Calendar is GameCalendar pinCal) || !(_campaign.Shelves() is ShopShelves pinShelves)) return;
                    var other = GusPick.Candidates("any", pinShelves).FirstOrDefault(ps => ps.Info.Code != target);
                    pinCal.State.Picks[pinCal.State.Day] = on ? target : other?.Info.Code ?? "-";
                    pinCal.State.Bought.Remove(GusPick.Thing);
                }
                // The sink as GusPick.Buy books one pack: packs.pick when the set is today's Pick and a Gus's-price pack is left.
                (bool pick, string sink) SinkToday()
                {
                    var sinkCal = _campaign.Calendar;
                    var todayPick = sinkCal != null && _campaign.Shelves() is ShopShelves sinkShelves ? GusPick.Today(sinkCal, sinkShelves) : null;
                    bool onPick = sinkCal != null && !sinkCal.Schedule.IsEmpty && todayPick != null && todayPick.Info.Code == target;
                    return (onPick, onPick && GusPick.LeftToday(sinkCal) > 0 ? Ledger.PickPacks : targetSet.Sink);
                }
                PinPick(true);
                bool isPick = SinkToday().pick;
                Debug.Log($"album check: the Find in packs buy: {target} at {targetSet.Price} on the shelf; today's Pick {(isPick ? target : "another set")} (pinned)");
                album.DebugOpenFind(findCode);
                yield return Frames(3);
                int dpBuy = p.Dp, earnedBuy = p.DpEarned.Values.Sum();
                bool asked = album.DebugFindBuySet(target);
                yield return Frames(3);
                // The quote the shop will charge (Gus's price on the Pick's next pack, else the set's own) and where it lands.
                packPrice = _shop.PriceToday(targetSet);
                packSink = SinkToday().sink;
                if (AlbumMutant == "oldquote") { packPrice = targetSet.Price; packSink = targetSet.Sink; } // JAK-111's rows as they were
                string otherSink = packSink == Ledger.PickPacks ? targetSet.Sink : Ledger.PickPacks;
                int sinkBefore = p.DpSpent.GetValueOrDefault(packSink), otherBefore = p.DpSpent.GetValueOrDefault(otherSink);
                yield return Press(Key.Enter);
                yield return Frames(3);
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Press(Key.Escape);
                yield return Frames(4);
                int refund = p.DpEarned.Values.Sum() - earnedBuy;
                Report($"a real Find in packs buy of a {target} pack ({asked}; 11 of 12 before: {filled}) finishes Ryo's Notebook (stamp {p.Stamps.ContainsKey("spread:ryos-notebook")}); {packSink} grew by today's price ({p.DpSpent.GetValueOrDefault(packSink) - sinkBefore} of {packPrice}{(isPick ? $", Gus's Pick; the shelf price {targetSet.Price}" : "")}), {otherSink} by {p.DpSpent.GetValueOrDefault(otherSink) - otherBefore}; back on the panel ({album.DebugFindOpen}), nothing landed behind it (landing {album.DebugSpreadLanding}, saved \"{SavedLanded("spread:ryos-notebook")}\", drawn {album.DebugNoteStamp.shown})",
                    asked && filled == 11 && p.Stamps.ContainsKey("spread:ryos-notebook") && p.DpSpent.GetValueOrDefault(packSink) - sinkBefore == packPrice && p.DpSpent.GetValueOrDefault(otherSink) == otherBefore && p.Dp == dpBuy - packPrice + refund
                    && album.IsOpen && album.DebugFindOpen && !album.DebugSpreadLanding && SavedLanded("spread:ryos-notebook") == "0" && !album.DebugNoteStamp.shown);
                yield return Shot("spread-buy-waits");
                Sounds.ClearLog();
                yield return Press(Key.Escape);
                yield return new WaitForSecondsRealtime(0.6f);
                Report($"Esc closes the panel and Ryo's stamp lands then (drawn {album.DebugNoteStamp.shown}, saved {SavedLanded("spread:ryos-notebook")}; `stamp` x{Sounds.Log.Count(e => e.Name == "stamp")}, `burst` x{Sounds.Log.Count(e => e.Name == "burst")}); Ryo's line (\"{album.DebugStatus}\")",
                    !album.DebugFindOpen && album.DebugNoteStamp.shown && SavedLanded("spread:ryos-notebook") == "1" && Sounds.Log.Count(e => e.Name == "stamp") == 1 && Sounds.Log.Count(e => e.Name == "burst") == 1
                    && album.DebugStatus.StartsWith("Ryo: All twelve!"));
                yield return Shot("spread-bought");

                // The second buy, with another set pinned as today's Pick: the set's own price under its own sink.
                PinPick(false);
                var (pick2, sink2) = SinkToday();
                album.DebugOpenFind(findCode);
                yield return Frames(3);
                int dpBuy2 = p.Dp, earnedBuy2 = p.DpEarned.Values.Sum();
                bool asked2 = album.DebugFindBuySet(target);
                yield return Frames(3);
                int price2 = _shop.PriceToday(targetSet);
                if (AlbumMutant == "oldquote") { price2 = targetSet.Price; sink2 = targetSet.Sink; }
                string other2 = sink2 == Ledger.PickPacks ? targetSet.Sink : Ledger.PickPacks;
                int sink2Before = p.DpSpent.GetValueOrDefault(sink2), other2Before = p.DpSpent.GetValueOrDefault(other2);
                yield return Press(Key.Enter);
                yield return Frames(3);
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Press(Key.Escape);
                yield return Frames(4);
                int refund2 = p.DpEarned.Values.Sum() - earnedBuy2;
                Report($"a second Find in packs buy of a {target} pack with another set as today's Pick ({asked2}; the Pick: {pick2}): {sink2} grew by today's price ({p.DpSpent.GetValueOrDefault(sink2) - sink2Before} of {price2}), {other2} by {p.DpSpent.GetValueOrDefault(other2) - other2Before}; DP {dpBuy2} -> {p.Dp} (refund {refund2})",
                    asked2 && !pick2 && price2 == targetSet.Price && p.DpSpent.GetValueOrDefault(sink2) - sink2Before == price2 && p.DpSpent.GetValueOrDefault(other2) == other2Before
                    && p.Dp == dpBuy2 - price2 + refund2 && album.DebugFindOpen);
                packPrice += price2;
                yield return Press(Key.Escape);
                yield return new WaitForSecondsRealtime(0.4f);
            }
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- spreads-6 and Library Buckram (Hollis's Lecture pays it) -----------------------------------------------------
            var covers = _campaign.Covers;
            bool buckramBefore = AlbumCovers.Owns(p, covers, "library-buckram");
            string? refusedBefore = AlbumCovers.WearCover(p, covers, "library-buckram");
            foreach (var id in new[] { "foil-case", "dragon-shelf" })
                p.Stamps[AlbumSpreads.StampId(id)] = new StampRecord { Id = AlbumSpreads.StampId(id), Date = CampaignState.Today().ToString("yyyy-MM-dd"), Landed = true };
            // First Rivals: recorded, not landed (the reduced-motion row lands it).
            p.Stamps[AlbumSpreads.StampId("rivals")] = new StampRecord { Id = AlbumSpreads.StampId("rivals"), Date = CampaignState.Today().ToString("yyyy-MM-dd") };
            int countBefore = AlbumSpreads.FinishedCount(p, cat);
            var index = album.DebugIndex!;
            foreach (var slot in lecture.Slots)
            {
                var span = AlbumSpreads.Years(slot.Rules.First(r => r.Kind == SpreadRuleKind.Printed).Arg)!.Value;
                var pick = _cardPack.All.Where(k => k.Alias == 0 && !c.Owns(k.Code)).FirstOrDefault(k => index.FirstPrinting(k.Code) is var fp && fp != null
                    && int.TryParse(fp.Value.year, out var y) && y >= span.from && y <= span.to);
                if (pick != null) Add(pick.Code);
            }
            _campaign.Save();
            album.DebugAfterBuy();
            yield return Frames(2);
            bool buckram = AlbumCovers.Owns(p, covers, "library-buckram"), patchwork = AlbumCovers.Owns(p, covers, "patchwork");
            string? wear = AlbumCovers.WearCover(p, covers, "library-buckram");
            Report($"the Lecture finished (stamp {p.Stamps.ContainsKey("spread:lecture")}); {countBefore} + 1 = {AlbumSpreads.FinishedCount(p, cat)} counted spreads record spreads-6 ({p.Stamps.ContainsKey("spreads-6")}, Patchwork {patchwork})",
                p.Stamps.ContainsKey("spread:lecture") && countBefore == 5 && AlbumSpreads.FinishedCount(p, cat) == 6 && p.Stamps.ContainsKey("spreads-6") && patchwork);
            Report($"Library Buckram: not owned before ({buckramBefore}, wear refused \"{refusedBefore}\"), owned and wearable now ({buckram}, wear {wear ?? "ok"}, worn {AlbumCovers.Worn(p, covers).Id})",
                !buckramBefore && refusedBefore != null && buckram && wear == null && AlbumCovers.Worn(p, covers).Id == "library-buckram");
            AlbumCovers.WearCover(p, covers, covers.Default.Id);
            album.DebugOpenSpread("lecture");
            yield return new WaitForSecondsRealtime(0.6f);
            Report($"the Lecture's stamp landed in Hollis's ink ({album.DebugNoteStamp.shown}, \"{album.DebugNoteStamp.count}\")", album.DebugNoteStamp.shown && album.DebugNoteStamp.count == $"Finished {today}");
            yield return Shot("spread-lecture");
            // The grid on a spread: the note card as an index card tile first, then the pockets; G back to the pages.
            yield return Press(Key.G);
            yield return Frames(2);
            var gridPockets = album.DebugPockets;
            bool grid = album.DebugGrid;
            int gridFaces = album.DebugSpreadFaces;
            yield return Shot("spread-grid");
            yield return Press(Key.G);
            yield return Frames(2);
            Report($"G on a spread: the grid ({grid}) with the note card first ({gridPockets.FirstOrDefault().kind}) and its {gridPockets.Count - 1} pockets, the pages hidden ({gridFaces} faces on them); G again: the pages ({!album.DebugGrid}, {album.DebugSpreadFaces} faces, stamp {album.DebugNoteStamp.shown})",
                grid && gridPockets.Count == 9 && gridPockets[0].kind == "Note" && gridFaces == 0 && !album.DebugGrid && album.DebugSpreadFaces > 0 && album.DebugNoteStamp.shown);
            album.DebugCloseSpread();
            yield return Frames(2);
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            yield return Frames(2);
            album.DebugFrontSelect(5000 + AlbumStamps.All.ToList().FindIndex(s => s.Id == "spreads-6"));
            yield return Frames(2);
            Report($"the bookplate's spreads-6 panel reads its dated line (\"{album.DebugPanelText.Split('\n').FirstOrDefault(l => l.Contains("spreads"))}\")", album.DebugPanelText.Contains($"6 spreads finished · {today}"));

            // ---- Reduced motion: a waiting spread stamp drawn landed at once, the sounds still played --------------------------
            album.DebugSpreadShelf();
            yield return Frames(2);
            var rivalSpine = album.DebugSpreadSpines.FirstOrDefault(s => s.words.Contains(rivals.Title)).words ?? "";
            FxSettings.ReducedMotionOverride = true;
            Sounds.ClearLog();
            album.DebugOpenSpread("rivals");
            var rm = album.DebugNoteStamp;
            bool rmLanding = album.DebugSpreadLanding;
            yield return new WaitForSecondsRealtime(0.3f);
            Report($"reduced motion: First Rivals' waiting stamp (spine NEW: {rivalSpine.Contains("NEW")}) is drawn landed at once (landing {rmLanding}, scale {rm.scale:0.00}, alpha {rm.alpha:0.00}); `stamp` x{Sounds.Log.Count(e => e.Name == "stamp")}, `burst` x{Sounds.Log.Count(e => e.Name == "burst")}",
                rivalSpine.Contains("NEW") && !rmLanding && rm.shown && Mathf.Abs(rm.scale - 1) < 0.01f && rm.alpha > 0.99f && Sounds.Log.Count(e => e.Name == "stamp") == 1 && Sounds.Log.Count(e => e.Name == "burst") == 1);
            yield return Shot("spread-reduced");
            FxSettings.ReducedMotionOverride = false;
            album.DebugCloseSpread();
            yield return Frames(2);

            // ---- A landing interrupted by Tab: finished there, its queued line kept across tabs --------------------------------
            p.Stamps["spread:first-pages"].Landed = false;
            p.Seen.Remove("album-tip:first-pages");
            Sounds.ClearLog();
            album.DebugOpenSpread("first-pages");
            bool tabLanding = album.DebugSpreadLanding;
            float tabStart = album.DebugSpreadLandStart;
            yield return Press(Key.Tab);
            yield return new WaitForSecondsRealtime(0.3f);
            float tabStamp = FirstSound("stamp");
            var tabQueue = string.Join(" | ", album.DebugQueue);
            Report($"Tab during a landing: it finishes (landing {tabLanding} -> {album.DebugSpreadLanding}, saved {SavedLanded("spread:first-pages")}, `stamp` {tabStamp - tabStart:0.000} s after the start, `burst` x{Sounds.Log.Count(e => e.Name == "burst")}), then the tab acts ({album.DebugTab}, \"{album.DebugStatus}\"); Gus's lines wait in the queue (\"{tabQueue}\")",
                tabLanding && !album.DebugSpreadLanding && SavedLanded("spread:first-pages") == "1" && tabStamp >= tabStart && tabStamp - tabStart < 0.15f && Sounds.Log.Count(e => e.Name == "burst") == 1
                && album.DebugTab == AlbumScreen.Tab.Appraisal && tabQueue.Contains("See that?") && tabQueue.Contains("First page, full."));
            yield return Press(Key.Tab);
            yield return Frames(3);
            string onFront = album.DebugStatus;
            yield return Press(Key.Tab);
            yield return Frames(3);
            Report($"...they show one per action on the next tabs (Front: \"{onFront}\"; {album.DebugTab}: \"{album.DebugStatus}\")",
                onFront.StartsWith("Gus: See that?") && album.DebugTab == AlbumScreen.Tab.Cards && album.DebugStatus.StartsWith("Gus: First page, full."));

            // ---- A landing interrupted by closing the Album before its contact: unlanded for next time, no sound after ---------
            p.Stamps["spread:first-box"].Landed = false;
            album.DebugSpreadShelf();
            yield return Frames(2);
            Sounds.ClearLog();
            int undone = album.DebugSpreadLandingsUndone;
            album.DebugOpenSpread("first-box");
            bool closeLanding = album.DebugSpreadLanding;
            float closedAt = Time.unscaledTime;
            album.Close();
            yield return new WaitForSecondsRealtime(0.5f);
            Report($"closing the Album before the contact: the stamp waits again (landing {closeLanding}, undone {undone} -> {album.DebugSpreadLandingsUndone}, saved \"{SavedLanded("spread:first-box")}\"); no sound after the close ({SoundsAfter(closedAt - 0.001f, "stamp", "burst")})",
                closeLanding && album.DebugSpreadLandingsUndone == undone + 1 && SavedLanded("spread:first-box") == "0" && SoundsAfter(closedAt - 0.001f, "stamp", "burst") == 0);
            _album.Open();
            yield return Frames(2);
            album.DebugSpreadShelf();
            yield return Frames(2);
            album.DebugOpenSpread("first-box");
            yield return new WaitForSecondsRealtime(0.6f);
            Report($"...it lands the next time the spread opens (drawn {album.DebugNoteStamp.shown}, saved {SavedLanded("spread:first-box")})", album.DebugNoteStamp.shown && SavedLanded("spread:first-box") == "1");

            // ---- ...and after its contact: finished properly (Gus's tip seen, its line kept for the next open), no sound after --
            p.Stamps["spread:first-pages"].Landed = false;
            p.Seen.Remove("album-tip:first-pages");
            album.DebugCloseSpread();
            yield return Frames(2);
            Sounds.ClearLog();
            AlbumScreen.DebugLandAt = 0.2f; // past the contact (`stamp` heard), before the burst
            album.DebugOpenSpread("first-pages");
            for (int i = 0; i < 20 && Sounds.Log.Count(e => e.Name == "stamp") == 0; i++) yield return null;
            int stampsBeforeClose = Sounds.Log.Count(e => e.Name == "stamp");
            closedAt = Time.unscaledTime;
            album.Close();
            AlbumScreen.DebugLandAt = null;
            yield return new WaitForSecondsRealtime(0.4f);
            bool tipSeen = p.Seen.Contains("album-tip:first-pages");
            Report($"closing after the contact (`stamp` x{stampsBeforeClose}): the landing finishes (saved {SavedLanded("spread:first-pages")}, Gus's tip seen {tipSeen}); no sound after the close ({SoundsAfter(closedAt, "stamp", "burst")})",
                stampsBeforeClose == 1 && SavedLanded("spread:first-pages") == "1" && tipSeen && File.ReadAllText(_campaign.SavePath).Contains("album-tip:first-pages") && SoundsAfter(closedAt, "stamp", "burst") == 0);
            _album.Open();
            yield return Frames(3);
            var carried = album.DebugStatus + " | " + string.Join(" | ", album.DebugQueue);
            Report($"...and the next open shows its lines (\"{carried}\")", carried.Contains("See that? Your starter deck filled a page already.") && carried.Contains("First page, full."));
            // The rows after these expect the Sets shelf (the Album keeps the shelf you were on).
            album.DebugShelf(false);
            yield return Frames(2);
            album.Close();
            yield return Frames(2);

            int spentNow = p.DpSpent.Values.Sum() - spent0, earnedNow = p.DpEarned.Values.Sum() - earned0;
            Report($"DP moved only by the two packs bought ({dp0} -> {p.Dp}: spent {spentNow} = their prices {packPrice}, {earnedNow} sold back); no exceptions ({exceptions})",
                packPrice > 0 && spentNow == packPrice && p.Dp == dp0 - packPrice + earnedNow && exceptions == 0);
            Application.logMessageReceived -= onLog;
            AlbumScreen.DebugLandAt = null;
            FxSettings.ReducedMotionOverride = null;
        }
    }
}
#endif
