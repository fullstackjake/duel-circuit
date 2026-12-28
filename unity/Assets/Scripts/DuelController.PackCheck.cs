using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-shopcheck`'s pack reveal steps (REWARDS-UI-2026-11-30 section 5.3, rows P1-P13; JAK-34 part P), at normal speed
    /// (the shop's DebugSkipMoments off for them): the wrapper and its odds, the deal, Reveal all's order and pacing, the
    /// rarity pills, the spotlight, the sweeps in the pack's key range, a fast-forward, the tags' pop, the buttons at each
    /// stage, a Recipe Book pack over the book, a Prize Pack's slab with its prized moment, Reduced motion, the info panel's
    /// odds, and every rarity's pill (the longest name included). Shots "shop-pack-*.png".
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// `-packmutant &lt;name&gt;` (JAK-195, check-side), on the P3 pack (seven plain cards, then a Super Rare and an
        /// Ultra Rare): `slowreveal` stops Reveal all once two plain cards have turned (a third plain one still to come) and
        /// starts it again 0.4 s later, normal frames between: a reveal that really pauses, which P3 must fail; `slowgap` is
        /// the same with 0.25 s (one plain gap paced at about 0.25 s by a timer, not CPU or a block). `stallshot`
        /// sleeps the main thread 0.3 s once three plain cards have turned (a plain one still to come), marked as the check's
        /// own: P3 excuses it and says so. `stallreveal` spends 300 ms of the main thread's own CPU at the same point,
        /// unmarked (as if the reveal's code stalled computing): P3 must fail, quiet or loaded. `shotstall` spends the same
        /// 300 ms in the frame of the check's own mid shot (taken between plain cards): only the shot's timed work may be
        /// excused, so P3 must fail. `throw`: the
        /// pack rows' coroutine throws after P1; the guard's progress FAIL ends the run. "" without one.
        /// </summary>
        private static string PackMutant
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-packmutant");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
            }
        }

        /// <summary>
        /// The pack rows, under the guard (DuelController.CheckWaits.cs): no frame for -checkstall seconds (90), no new row
        /// for -checkprogress seconds (120) or the rows still running after -packlimit seconds (600) ends the run, exit code 1.
        /// </summary>
        private IEnumerator PackCheck(Action<string, bool> report, Func<string, IEnumerator> shot, Func<string, IEnumerator>? press)
        {
            // (Stopped only when the rows end normally: rows that threw leave the guard on, and its progress limit ends the run.)
            CheckStep = "the pack rows starting";
            StartCheckGuard("shop check", 120f, CheckSeconds("-packlimit", 600f), "the counts are the pack rows' (the shop check's rows before them are above)");
            if (PackMutant.Length > 0) Debug.Log($"shop check: note -packmutant {PackMutant}");
            yield return PackCheckRows(report, shot, press);
            StopCheckGuard();
        }

        private IEnumerator PackCheckRows(Action<string, bool> report, Func<string, IEnumerator> shot, Func<string, IEnumerator>? press)
        {
            var profile = _campaign.Profile!;
            var catalog = _campaign.Shop;
            void Report(string what, bool ok)
            {
                report("pack reveal: " + what, ok);
                CheckRow(what, ok);
            }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            // Some of these may run out by design (a retry follows): a note in the log, not a FAIL; the rows after judge.
            IEnumerator Until(Func<bool> done, float most) => CheckUntil("the pack's moment", done, most, null, failOnLimit: false, notePrefix: "shop check");
            string Names(IEnumerable<Rarity> rs) => string.Join(", ", rs.Select(r => Rarities.Name(r)));
            if (catalog == null) { Report("the shop has its sets", false); yield break; }

            bool skipBefore = _shop.DebugSkipMoments;
            var motionBefore = FxSettings.ReducedMotionOverride;
            var foilBefore = CardFoil.Override;
            _shop.DebugSkipMoments = false;
            FxSettings.ReducedMotionOverride = false;
            CardFoil.Override = CardFoil.Display.On; // the sweeps need foils on
            if (_shop.IsOpen) _shop.Close();
            _campaignScreen.Close();
            DebugAtLeastDp(profile, 200_000);
            _campaign.Save();
            _shop.Open(visit: false);
            yield return new WaitForSecondsRealtime(0.4f);

            // Seeds: a pack whose best card is an Ultra Rare hit, with a card you don't own (NEW) and a Rare or two (P1-P9,
            // P12); a pack whose best is a Secret Rare or better (a prize chime: P7).
            var onSale = (_campaign.Shelves()?.OnSale ?? new List<PackSet>()).Where(s => !SelectionPacks.IsHousePack(s) && !ImportShelf.IsImport(s))
                .OrderBy(s => s.Info.Code == "DB1" ? 0 : 1).ToList();
            (PackSet set, int seed)? Find(Func<PackSet, List<Pull>, bool> want)
            {
                foreach (var set in onSale)
                    for (int s = 1; s <= 1500; s++)
                        if (want(set, PackCatalog.Open(set, new System.Random(s)))) return (set, s);
                return null;
            }
            var ultra = Find((set, p) => p.Count == PackCatalog.PackSize && p[p.Count - 1].Rarity == Rarity.UltraRare && PackOdds.IsHit(set, Rarity.UltraRare)
                && p.Count(x => x.Rarity == Rarity.UltraRare) == 1 && p.Count(x => x.Rarity >= Rarity.Rare) >= 2 && p.Any(x => !PackOdds.IsHit(set, x.Rarity))
                && p.Any(x => !profile.Collection.Owns(x.Code)));
            var secret = Find((set, p) => p.Count == PackCatalog.PackSize && PackOdds.IsHit(set, p[p.Count - 1].Rarity) && PackSounds.ChimeFor(p[p.Count - 1].Rarity) != null
                && p.Count(x => PackSounds.ChimeFor(x.Rarity) != null) == 1);
            Debug.Log($"shop check: (pack reveal seeds: ultra {ultra?.set.Info.Code} {ultra?.seed}, secret {secret?.set.Info.Code} {secret?.seed})");
            if (ultra == null) Report("a set on sale has a seeded pack with an Ultra Rare hit last", false);
            else
            {
                var (set, seed) = ultra.Value;
                int sweeps0 = _shop.DebugPackSweeps;
                // The Album's stamps forgotten, so this pack's CheckSets meets them again: a status clause ("...and a new Album
                // stamp.") that must not show before the cards are face up.
                profile.Stamps.Clear();
                _campaign.Save();
                bool bought = _shop.DebugBuySeeded(set.Info.Code, seed);
                yield return new WaitForSecondsRealtime(0.2f);
                var subtitleWrapper = _shop.DebugSubtitle;
                var held = _shop.DebugHeldUnlocks;
                // P1: the wrapper, 0.2 s in: the set's name and code, and its odds lines.
                var wrapText = _shop.DebugWrapperText;
                var wrapOdds = _shop.DebugOddsLines(set, all: false);
                Report($"P1 a bought pack, 0.2 s in, shows its wrapper ({_shop.DebugWrapperShown}) with the set's name, code and odds lines ({string.Join("; ", wrapOdds)})",
                    bought && _shop.DebugWrapperShown && wrapText.Contains(set.Info.Name) && wrapText.Contains(set.Info.Code) && wrapOdds.Count > 0 && wrapOdds.All(wrapText.Contains));
                // P13: the info panel before a turn: the pack's odds.
                if (PackMutant == "throw") throw new InvalidOperationException("-packmutant throw: the pack rows' coroutine stops here");
                var infoOdds = _shop.DebugOddsLines(set, all: true);
                var info = _shop.DebugCardInfo;
                Report($"P13 the info panel before a turn lists the pack's odds (\"{info.Split('\n').FirstOrDefault()}\", {infoOdds.Count} lines)",
                    info.StartsWith($"In a pack of {set.Info.Name}:") && infoOdds.Count > 0 && infoOdds.All(info.Contains));
                var price = $"Another · {set.Price} DP";
                var buttonsWrapper = _shop.DebugOpeningButtons();
                yield return shot("pack-wrapper");
                yield return Until(() => !_shop.DebugDealing, 3);
                // P2: after the deal, 9 backs, a glow on each hit and none on the rest.
                var backs = _shop.DebugBacks;
                var glows = _shop.DebugGlows;
                var hits = _shop.DebugHits;
                Report($"P2 after the deal: {backs.Count(b => b)} backs of {backs.Count}, glows on the hits only ({string.Join(" ", glows.Select(g => g < 0 ? "-" : g.ToString("0.00")))}), the wrapper gone ({!_shop.DebugWrapperShown})",
                    backs.Count == PackCatalog.PackSize && backs.All(b => b) && hits.Count == glows.Count && Enumerable.Range(0, hits.Count).All(i => hits[i] == glows[i] >= 0)
                    && hits.Any(h => h) && !_shop.DebugWrapperShown);
                var buttonsClosed = _shop.DebugOpeningButtons();
                yield return shot("pack-closed");

                // P3, P5, P8: Reveal all at normal speed, watched frame by frame (every frame's time and length logged, so
                // a gap that one stalled frame of the whole app made can be told from the reveal's own pacing).
                var frameLog = new FrameLog();
                StartCoroutine(frameLog.Record());
                bool slowReveal = PackMutant == "slowreveal" || PackMutant == "slowgap", slowDone = false, blockDone = false;
                var revealToken = typeof(ShopScreen).GetField("_revealToken", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var revealingAll = typeof(ShopScreen).GetField("_revealingAll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (slowReveal && (revealToken?.FieldType != typeof(int) || revealingAll?.FieldType != typeof(bool)))
                {
                    Report($"-packmutant slowreveal: ShopScreen's _revealToken (int) and _revealingAll (bool) are not there "
                           + $"({revealToken?.FieldType.Name ?? "missing"}, {revealingAll?.FieldType.Name ?? "missing"}): the mutant cannot run", false);
                    slowReveal = false;
                }
                int PlainTurned() => _shop.DebugTurnOrder.Count(i => !hits[i]);
                // (One frame of recording first: the log's first frame began before it, so it has no start stamp; every frame
                // a turn comes in from here on has one.)
                yield return null;
                _shop.DebugStartRevealAll();
                float started = Time.unscaledTime, spotAlpha = -1, spotScale = -1, popMax = 0;
                (string text, string color) bigName = ("", "");
                bool midShot = false, spotShot = false, lastSeen = false;
                List<string> buttonsLast = new List<string>();
                string summaryLast = "", subtitleLast = "";
                bool turningLast = false;
                while (_shop.DebugMomentRunning && Time.unscaledTime - started < 12)
                {
                    if (slowReveal && !slowDone && PlainTurned() >= 2 && hits.Count(h => !h) > PlainTurned() && revealToken != null && revealingAll != null)
                    {
                        // -packmutant slowreveal: Reveal all stopped (its token moved on) and started again after 0.4 s, between
                        // two plain cards (never in the beat before the first hit).
                        slowDone = true;
                        revealToken.SetValue(_shop, (int)(revealToken.GetValue(_shop) ?? 0) + 1);
                        revealingAll.SetValue(_shop, false);
                        yield return new WaitForSecondsRealtime(PackMutant == "slowgap" ? 0.25f : 0.4f);
                        _shop.DebugStartRevealAll();
                        continue;
                    }
                    if (!lastSeen && _shop.DebugTurnOrder.Count == PackCatalog.PackSize)
                    {
                        // The frame the last card's turn started (it's still turning): what shows.
                        lastSeen = true;
                        buttonsLast = _shop.DebugOpeningButtons();
                        summaryLast = _shop.DebugSummary;
                        subtitleLast = _shop.DebugSubtitle;
                        turningLast = _shop.DebugMomentRunning;
                    }
                    popMax = Mathf.Max(popMax, _shop.DebugPopScales.DefaultIfEmpty(0).Max());
                    int spot = _shop.DebugSpotlight;
                    bool shotStall = PackMutant == "shotstall";
                    if (!midShot && (shotStall ? PlainTurned() >= 3 && hits.Count(h => !h) > PlainTurned() : Time.unscaledTime - started > 0.3f))
                    {
                        midShot = true;
                        if (shotStall)
                        {
                            // -packmutant shotstall: the reveal stalls 300 ms of main-thread CPU in the frame of the check's own mid
                            // shot (between two plain cards), unmarked: only the shot's own timed work may be excused.
                            double cpu0 = ThreadCpuMs();
                            var spin = System.Diagnostics.Stopwatch.StartNew();
                            while (double.IsNaN(cpu0) ? spin.ElapsedMilliseconds < 300 : ThreadCpuMs() - cpu0 < 300) { }
                        }
                        yield return frameLog.Timed("screenshot (pack-reveal-mid)", shot("pack-reveal-mid"), capture: true);
                        continue;
                    }
                    if (!blockDone && (PackMutant == "stallshot" || PackMutant == "stallreveal") && PlainTurned() >= 3 && hits.Count(h => !h) > PlainTurned())
                    {
                        // Between two plain cards: a 0.3 s sleep marked as the check's own (stallshot), or 300 ms of the main
                        // thread's own CPU, unmarked (stallreveal: as if the reveal's code stalled computing).
                        blockDone = true;
                        if (PackMutant == "stallshot") frameLog.Block("block (-packmutant stallshot)", () => System.Threading.Thread.Sleep(300));
                        else
                        {
                            double cpu0 = ThreadCpuMs();
                            var spin = System.Diagnostics.Stopwatch.StartNew();
                            while (double.IsNaN(cpu0) ? spin.ElapsedMilliseconds < 300 : ThreadCpuMs() - cpu0 < 300) { }
                        }
                    }
                    if (spot >= 0 && !spotShot)
                    {
                        // The hold: 0.2 s lift, then 0.5 s held.
                        yield return new WaitForSecondsRealtime(0.35f);
                        var alphas = _shop.DebugAlphas;
                        spotAlpha = alphas.Where((a, i) => i != spot).DefaultIfEmpty(1).Max();
                        spotScale = _shop.DebugScales[spot];
                        bigName = _shop.DebugBigName;
                        spotShot = true;
                        yield return frameLog.Timed("screenshot (pack-spotlight)", shot("pack-spotlight"), capture: true);
                        continue;
                    }
                    yield return null;
                }
                frameLog.Stop = true;
                if (_shop.DebugMomentRunning)
                    Report($"wait: Reveal all still running {Time.unscaledTime - started:0.0} s after it started (the limit 12 s)", false);
                var rarities = _shop.DebugRarities;
                var order = _shop.DebugTurnOrder;
                var inOrder = order.Select(i => rarities[i]).ToList();
                // The pacing: the cards below a hit 0.08 s apart, then a 0.4 s beat before the first hit.
                var times = _shop.DebugTurnTimes;
                var hitAt = order.Select(i => hits[i]).ToList();
                int firstHit = hitAt.IndexOf(true);
                var plainGaps = Enumerable.Range(1, Math.Max(0, (firstHit < 0 ? times.Count : firstHit) - 1)).Select(i => times[i] - times[i - 1]).ToList();
                float beatGap = firstHit > 0 ? times[firstHit] - times[firstHit - 1] : 0;
                var (pacedOk, pacedNote) = times.Count > 1 ? JudgeGaps(times, plainGaps, 0.15f, 0.08f, frameLog) : (false, "");
                Report($"P3 Reveal all turns the cards in pack order ({string.Join(",", order)}), rarities never going down ({Names(inOrder)}), the rarest last; "
                       + $"below a hit {string.Join("/", plainGaps.Select(g => g.ToString("0.00")))} s apart, then {beatGap:0.00} s to the first hit{pacedNote}",
                    order.SequenceEqual(Enumerable.Range(0, rarities.Count)) && inOrder.Zip(inOrder.Skip(1), (a, b) => a <= b).All(x => x) && inOrder.Last() == rarities.Max()
                    && times.Count == order.Count && plainGaps.Count > 0 && pacedOk && beatGap >= 0.45f);
                int ultraAt = rarities.IndexOf(Rarity.UltraRare);
                Report($"P5 an Ultra Rare turning: the other cards dimmed to {spotAlpha:0.00}, it lifted to {1 + spotScale:0.00}, the big name \"{bigName.text}\" in {bigName.color}",
                    spotShot && Mathf.Abs(spotAlpha - 0.6f) < 0.03f && spotScale > 0.15f && bigName.text == "ULTRA RARE"
                    && bigName.color == CardFoil.RarityHex(Rarity.UltraRare).ToUpperInvariant() && ultraAt >= 0);
                // P4: each Rare-or-better's pill reads its rarity's name in its colour; Commons have none.
                var pills = _shop.DebugPills;
                var badPills = Enumerable.Range(0, rarities.Count).Where(i => rarities[i] >= Rarity.Rare
                    ? pills[i].text != Rarities.Name(rarities[i]) || pills[i].fill != CardFoil.RarityHex(rarities[i]).ToUpperInvariant()
                    : pills[i].text.Length > 0).ToList();
                yield return shot("pack-revealed");
                Report($"P4 all turned: a pill on each Rare or better ({string.Join("; ", pills.Where(p => p.text.Length > 0).Select(p => $"{p.text} {p.fill}"))}), none on the rest; wrong: {badPills.Count}",
                    badPills.Count == 0 && pills.Count(p => p.text.Length > 0) == rarities.Count(r => r >= Rarity.Rare) && _shop.DebugFaces.All(f => f));
                // P6 (first half): a sweep for each Rare or better turned.
                int rares = rarities.Count(r => r >= Rarity.Rare);
                Report($"P6 one pack-range sweep per Rare or better turned ({_shop.DebugPackSweeps - sweeps0} for {rares})", _shop.DebugPackSweeps - sweeps0 == rares && rares > 0);
                // Each one on its card: the face carries the slot's pack key, and the run is consumed (gone once played out).
                var covers = _shop.DebugCovers;
                yield return new WaitForSecondsRealtime(0.6f);
                int left = CardFoil.PackSweeps;
                Report($"P6 each Rare or better's face carries its pack key ({string.Join(" ", Enumerable.Range(0, rarities.Count).Where(i => rarities[i] >= Rarity.Rare).Select(i => covers[i]))}), and the runs are consumed ({left} left 0.6 s after the reveal)",
                    Enumerable.Range(0, rarities.Count).Where(i => rarities[i] >= Rarity.Rare).All(i => covers[i]) && left == 0);
                // P8: the tags: NEW and NEW VERSION as the pulls are marked, popping as the faces show.
                var badges = _shop.DebugBadges;
                var pack = _shop.DebugPack;
                var isNew = _shop.DebugNew;
                int news = badges.Count(b => b == "NEW"), versions = badges.Count(b => b == "NEW VERSION");
                Report($"P8 tags: {news} NEW for {isNew.Count(n => n)} new pulls, {versions} NEW VERSION for {pack.Count(p => p.newVersion)} new versions; they popped (scale up to {popMax:0.00}) and settled ({string.Join(" ", _shop.DebugPopScales.Where(s => s > 0).Select(s => s.ToString("0.00")))})",
                    news == isNew.Count(n => n) && versions == pack.Count(p => p.newVersion) && news + versions > 0 && popMax > 1.1f
                    && _shop.DebugPopScales.Where(s => s > 0).All(s => Mathf.Abs(s - 1) < 0.001f));
                // P9: the buttons at each stage, as before: Reveal all, Another, Back to shop; Reveal all gone once all are up.
                var buttonsEnd = _shop.DebugOpeningButtons();
                Report($"P9 the opening's buttons: wrapper [{string.Join(", ", buttonsWrapper)}], dealt [{string.Join(", ", buttonsClosed)}], all up [{string.Join(", ", buttonsEnd)}]",
                    buttonsWrapper.SequenceEqual(new[] { "Reveal all", price, "Back to shop" }) && buttonsClosed.SequenceEqual(buttonsWrapper)
                    && buttonsEnd.SequenceEqual(new[] { price, "Back to shop" }));
                // Fix round: the last card starting its turn takes the prompt and Reveal all away at once.
                Report($"as the last card starts turning (still turning {turningLast}), Reveal all goes ([{string.Join(", ", buttonsLast)}]) and so does the prompt (\"{summaryLast}\")",
                    lastSeen && turningLast && !buttonsLast.Contains("Reveal all") && !summaryLast.Contains("Click a card"));
                // Fix round: the set-completion line (the stamp clause) is held until the pack is face up.
                Report($"the pack's set-completion line \"{held}\" is held: under the wrapper \"{subtitleWrapper}\", as the last card turns \"{subtitleLast}\", face up \"{_shop.DebugSubtitle}\"",
                    held.Length > 0 && subtitleWrapper.Length == 0 && subtitleLast.Length == 0 && _shop.DebugSubtitle == held);
                // The summary counted the set up (the count's end is the line the shop always wrote).
                Report($"the summary reads \"{_shop.DebugSummary}\"", _shop.DebugSummary.Contains("best pull: Ultra Rare"));

                // P6 (second half): sweeps still running are dropped by Next pack, and by Back to shop.
                int leftNext = -1, leftBack = -1, liveNext = 0, liveBack = 0;
                for (int tries = 0; tries < 6 && leftNext < 0; tries++)
                {
                    _shop.DebugNextPack(); // Another (bought at its price)
                    yield return Until(() => !_shop.DebugDealing, 3);
                    _shop.DebugStartRevealAll();
                    yield return Until(() => CardFoil.PackSweeps > 0, 3);
                    liveNext = CardFoil.PackSweeps;
                    if (liveNext == 0) continue;
                    _shop.DebugNextPack();
                    leftNext = CardFoil.PackSweeps;
                }
                for (int tries = 0; tries < 6 && leftBack < 0; tries++)
                {
                    if (tries > 0) _shop.DebugNextPack();
                    yield return Until(() => !_shop.DebugDealing, 3);
                    _shop.DebugStartRevealAll();
                    yield return Until(() => CardFoil.PackSweeps > 0, 3);
                    liveBack = CardFoil.PackSweeps;
                    if (liveBack == 0) continue;
                    _shop.DebugBackToShop();
                    leftBack = CardFoil.PackSweeps;
                }
                Report($"P6 sweeps left after Next pack: {leftNext} (of {liveNext} running), after Back to shop: {leftBack} (of {liveBack})",
                    leftNext == 0 && leftBack == 0 && liveNext > 0 && liveBack > 0);
                yield return Frames(2);
            }

            // P7: Reveal all (R), then R at once: every face drawn the next frame, and one chime, the best card's.
            if (press == null) Report("P7 the check has a keyboard", false);
            else if (secret == null) Report("P7 a set on sale has a seeded pack with a Secret Rare or better last", false);
            else
            {
                var (set, seed) = secret.Value;
                _shop.DebugBuySeeded(set.Info.Code, seed);
                yield return Until(() => !_shop.DebugDealing, 3);
                yield return Frames(2);
                int ff = _shop.DebugFastForwards;
                yield return press("R");
                bool running = _shop.DebugRevealingAll;
                yield return press("R");
                var faces = _shop.DebugFaces;
                var backs = _shop.DebugBacks;
                yield return new WaitForSecondsRealtime(0.9f);
                // What played after the fast-forward's frame (that frame's own due sounds play before it acts).
                float ffAt = _shop.DebugFastForwardAt;
                var heard = Sounds.Log.Where(e => e.Time > ffAt).Select(e => e.Name).ToList();
                var best = _shop.DebugRarities.Max();
                var chimes = heard.Where(n => n.StartsWith("prize_") && n != "prize_ping" && n != "prize_glint").ToList();
                Report($"P7 R started Reveal all ({running}), R again fast-forwarded it ({_shop.DebugFastForwards - ff}): {faces.Count(f => f)} of {faces.Count} faces drawn, no backs, no spotlight ({_shop.DebugSpotlight}); heard after: {string.Join(", ", heard)}",
                    running && _shop.DebugFastForwards == ff + 1 && faces.All(f => f) && backs.All(b => !b) && _shop.DebugSpotlight == -1
                    && chimes.Count == 1 && chimes[0] == PackSounds.ChimeFor(best) && heard.Count(n => n == "flip") == 1 && !_shop.DebugRevealingAll);
                yield return shot("pack-fast-forward");
                _shop.DebugBackToShop();
                yield return Frames(2);
            }

            // Fix round: the hits' pacing (Super Rare 0.35 s, Ultra Rare and up their whole spotlight), and a fast-forward 0.6 s
            // into the last card's spotlight (a Secret Rare): its chime plays once over the whole reveal.
            if (press != null)
            {
                var pool5 = (onSale.FirstOrDefault(s => s.Info.Code == "DB1") ?? onSale.FirstOrDefault())?.Pool.Values.SelectMany(c => c).Distinct()
                    .Where(c => _cardPack!.Get(c) != null).Take(5).ToList() ?? new List<uint>();
                var five = new[] { Rarity.Common, Rarity.Common, Rarity.SuperRare, Rarity.UltraRare, Rarity.SecretRare };
                if (pool5.Count < 5) Report("five cards for the pacing showcase", false);
                else
                {
                    var pulls5 = five.Select((r, i) => (pool5[i], r)).ToList();
                    _shop.DebugShowcase("Pacing", pulls5);
                    yield return Until(() => !_shop.DebugDealing, 3);
                    // (Frame by frame, as Reveal all above: the two upper bounds go through JudgeGaps, so a stall that load or
                    // the check made is told from the reveal's own; the lower bounds can't be hurt by a slow frame.)
                    var frameLog5 = new FrameLog();
                    StartCoroutine(frameLog5.Record());
                    yield return null; // (as above: the reveal starts in a frame stamped at its start)
                    _shop.DebugStartRevealAll();
                    yield return Until(() => !_shop.DebugMomentRunning, 12);
                    frameLog5.Stop = true;
                    yield return null;
                    var t = _shop.DebugTurnTimes;
                    var gaps = Enumerable.Range(1, Math.Max(0, t.Count - 1)).Select(i => t[i] - t[i - 1]).ToList();
                    bool upperOk = false;
                    string upperNote = "";
                    if (gaps.Count == 4)
                    {
                        var (okC, noteC) = JudgeGaps(new[] { t[0], t[1] }, new[] { gaps[0] }, 0.15f, 0.08f, frameLog5);
                        var (okS, noteS) = JudgeGaps(new[] { t[2], t[3] }, new[] { gaps[2] }, 0.6f, 0.35f, frameLog5);
                        upperOk = okC && okS;
                        upperNote = (okC && gaps[0] < 0.15f ? "" : noteC.Replace("gap 1", "the commons' gap")) + (okS && gaps[2] < 0.6f ? "" : noteS.Replace("gap 1", "the Super Rare's gap"));
                    }
                    Report($"P3 the hits' pacing: {string.Join(" / ", gaps.Select(g => g.ToString("0.00")))} s (commons 0.08, the beat, a Super Rare 0.35, an Ultra Rare its whole spotlight){upperNote}",
                        gaps.Count == 4 && upperOk && gaps[1] >= 0.45f && gaps[2] >= 0.33f && gaps[3] >= 1.4f);
                    _shop.DebugBackToShop();
                    yield return Frames(2);

                    _shop.DebugShowcase("Pacing", pulls5);
                    yield return Until(() => !_shop.DebugDealing, 3);
                    float from = Time.unscaledTime;
                    _shop.DebugStartRevealAll();
                    yield return Until(() => _shop.DebugSpotlight == 4, 8);
                    bool inSpot = _shop.DebugSpotlight == 4;
                    yield return new WaitForSecondsRealtime(0.6f);
                    int ff0 = _shop.DebugFastForwards;
                    yield return press("R");
                    yield return new WaitForSecondsRealtime(1.0f);
                    var chimes = Sounds.Log.Where(e => e.Time >= from && e.Name == "prize_secret").Count();
                    var bursts = Sounds.Log.Where(e => e.Time >= from && e.Name == "burst").Count();
                    Report($"a fast-forward 0.6 s into the Secret Rare's spotlight (in it {inSpot}, fast-forwards {_shop.DebugFastForwards - ff0}): {chimes} chime and {bursts} bursts over the whole reveal (the Ultra's and the Secret's)",
                        inSpot && _shop.DebugFastForwards == ff0 + 1 && chimes == 1 && bursts == 2);
                    _shop.DebugBackToShop();
                    yield return Frames(2);
                }
            }

            // Every rarity's pill, the longest name ("Quarter Century Secret Rare") included: each fits its card's pill.
            {
                var codes = (onSale.FirstOrDefault(s => s.Info.Code == "DB1") ?? onSale.FirstOrDefault())?.Pool.Values.SelectMany(c => c).Distinct()
                    .Where(c => _cardPack!.Get(c) != null).Take(9).ToList() ?? new List<uint>();
                var kinds = new[] { Rarity.Common, Rarity.Rare, Rarity.SuperRare, Rarity.StarfoilRare, Rarity.UltraRare, Rarity.SecretRare, Rarity.PrismaticSecretRare, Rarity.QuarterCenturySecretRare, Rarity.StarlightRare };
                if (codes.Count < kinds.Length) Report("a set with nine cards for the pills", false);
                else
                {
                    _shop.DebugShowcase("Every rarity", kinds.Select((r, i) => (codes[i], r)).ToList());
                    yield return Until(() => !_shop.DebugDealing, 3);
                    _shop.DebugStartRevealAll();
                    yield return new WaitForSecondsRealtime(0.3f);
                    _shop.DebugStartRevealAll(); // again: fast-forward
                    yield return new WaitForSecondsRealtime(0.6f);
                    var pills = _shop.DebugPills;
                    var fit = _shop.DebugPillsFit;
                    yield return shot("pack-pills");
                    Report($"every rarity's pill fits its card ({string.Join("; ", pills.Where(p => p.text.Length > 0).Select(p => p.text))}), the Common none",
                        fit.All(f => f) && pills[0].text.Length == 0 && pills.Skip(1).Select(p => p.text).SequenceEqual(kinds.Skip(1).Select(r => Rarities.Name(r))));
                    _shop.DebugBackToShop();
                    yield return Frames(2);
                }
            }

            // P10: a Recipe Book pack opens on the pack screen over the book. Fix round: a recipe pack with a hit in it, the
            // book opened from the shop (Done puts the shop back with its canvas order), Done by its button and by Esc, no
            // Another once the pack completes the recipe (and no pack sold for a complete recipe), the kept/sold rule.
            {
                var circuits = _campaign.Circuits;
                var printings = _campaign.Printings;
                Recipe? hitRecipe = null;
                uint hitCode = 0;
                Dictionary<uint, int>? hitWants = null;
                if (printings != null)
                    foreach (var r in RecipeBook.All(circuits))
                    {
                        if (r.Former || !_library.Contains(r.Deck) || r.Deck == circuits.All[0].Matches[0].Deck) continue;
                        var wants = AutoDeck.Wants(_library.Load(r.Deck), _campaign.ListFor(r.Circuit) ?? Banlist.None, _cardPack!);
                        var code = wants.Keys.FirstOrDefault(c => profile.Collection.Count(c) < wants[c]
                            && RecipeShop.InEra(c, profile, _campaign.ShopYear, printings, _cardPack!) && printings.Commonest(c, _cardPack!.Get(c)?.Alias ?? 0) >= Rarity.SuperRare);
                        if (code == 0) continue;
                        hitRecipe = r;
                        hitCode = code;
                        hitWants = wants.ToDictionary(w => w.Key, w => w.Value);
                        break;
                    }
                if (hitRecipe == null || hitWants == null || printings == null) Report("P10 a recipe with a card printed at Super Rare or better", false);
                else
                {
                    // Every card of it owned but one copy of that card: the pack's missing card, first in it.
                    foreach (var (code, n) in hitWants)
                    {
                        int want = code == hitCode ? n - 1 : n;
                        int add = want - profile.Collection.Count(code);
                        if (add > 0) profile.Collection.Add(code, printings.Commonest(code, _cardPack!.Get(code)?.Alias ?? 0), add);
                    }
                    bool unlockedBefore = profile.Unlocks.Contains(RecipeBook.FormerKey(hitRecipe));
                    profile.Unlocks.Add(RecipeBook.FormerKey(hitRecipe));
                    DebugAtLeastDp(profile, 200_000);
                    _campaign.Save();
                    // The book from the shop's header (the shop open under it).
                    if (_shop.IsOpen) _shop.Close();
                    _campaignScreen.Close();
                    _shop.Open(visit: false);
                    yield return Frames(2);
                    int order0 = _shop.DebugCanvasOrder;
                    _shop.DebugRecipeBook();
                    yield return new WaitForSecondsRealtime(0.3f);
                    bool picked = _recipeBook.DebugSelectKey(hitRecipe.Key);
                    int dp = profile.Dp, packs = profile.PacksOpened;
                    _recipeBook.DebugSeed(11);
                    int cost = _recipeBook.DebugRecipePack();
                    yield return Until(() => !_shop.DebugDealing, 3);
                    var shown = _shop.DebugPack;
                    var rs = _shop.DebugRarities;
                    var hitsShown = _shop.DebugHits;
                    bool over = _shop.DebugOverRecipe && _recipeBook.IsOpen && _recipeBook.DebugPackOpen && _shop.DebugOpeningInFront;
                    int orderOver = _shop.DebugCanvasOrder;
                    _shop.DebugStartRevealAll();
                    yield return Until(() => !_shop.DebugMomentRunning, 12);
                    yield return shot("recipe-pack-open");
                    var buttonsEnd = _shop.DebugOpeningButtons();
                    Report($"P10 a Recipe Book pack ({hitRecipe.Deck}, picked {picked}, {cost} DP) from the shop's book opens over the book ({over}; canvas {order0} -> {orderOver}): {shown.Count} cards in rarity order ({Names(rs)}), "
                           + $"a hit among them ({hitsShown.Count(h => h)}: {_cardPack!.Get(hitCode)?.Name} {(shown.Any(p => p.code == hitCode) ? "pulled" : "missing")}), its glow and pill; face up the buttons [{string.Join(", ", buttonsEnd)}]",
                        picked && cost > 0 && dp - profile.Dp == cost && profile.PacksOpened == packs + 1 && over && orderOver > 15 && shown.Count == PackCatalog.PackSize
                        && rs.Zip(rs.Skip(1), (x, y) => x <= y).All(x => x) && hitsShown.Any(h => h) && shown.Any(p => p.code == hitCode)
                        && _shop.DebugGlows.Where((g, i) => hitsShown[i]).All(g => g > 0) && _shop.DebugPills.Where((p, i) => rs[i] >= Rarity.Rare).All(p => p.text.Length > 0));
                    // The pack completed the recipe: no Another, and Another (were it pressed) buys nothing.
                    int dpDone = profile.Dp, packsDone = profile.PacksOpened;
                    _shop.DebugNextPack();
                    yield return Frames(2);
                    Report($"the pack completed the recipe: no Another ([{string.Join(", ", buttonsEnd)}]), nothing more bought ({dpDone} -> {profile.Dp} DP, packs {packsDone} -> {profile.PacksOpened})",
                        !buttonsEnd.Any(b => b.StartsWith("Another")) && buttonsEnd.SequenceEqual(new[] { "Done" }) && profile.Dp == dpDone && profile.PacksOpened == packsDone);
                    // Done by its button: the book again, the shop under it as it was, its canvas back in its place.
                    _shop.DebugDone();
                    yield return Frames(3);
                    var status = StripTags(_recipeBook.DebugStatus);
                    Report($"Done (its button) goes back to the book (open {_recipeBook.IsOpen}, pack {_recipeBook.DebugPackOpen}), the shop under it with its list ({_shop.IsOpen}, {_shop.DebugShopListShown}), the canvas back at {_shop.DebugCanvasOrder} (was {order0}); the book's status \"{status}\"",
                        _recipeBook.IsOpen && !_recipeBook.DebugPackOpen && !_shop.DebugOpeningShown && _shop.IsOpen && _shop.DebugShopListShown && _shop.DebugCanvasOrder == order0
                        && status.StartsWith("Recipe pack ("));
                    // A complete recipe sells no pack at all.
                    int dpComplete = profile.Dp, packsComplete = profile.PacksOpened;
                    int costComplete = _recipeBook.DebugRecipePack();
                    yield return Frames(2);
                    Report($"a complete recipe's pack isn't sold ({costComplete} DP, packs {packsComplete} -> {profile.PacksOpened}, an opening {_shop.DebugOpeningShown})",
                        costComplete == 0 && profile.Dp == dpComplete && profile.PacksOpened == packsComplete && !_shop.DebugOpeningShown && !_recipeBook.DebugPackOpen);
                    _recipeBook.Close();
                    yield return Frames(2);
                    if (!unlockedBefore) profile.Unlocks.Remove(RecipeBook.FormerKey(hitRecipe));
                }
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();

                // Done by Esc, the book opened from the campaign: a recipe that still wants cards after one more pack (JAK-216: a
                // pack deals the missing copies first, so one wanting PackSize or fewer is completed by it and sells no Another).
                // The first match's when it wants that many, else the first in the book that does.
                var firstDeck = circuits.All[0].Matches[0].Deck;
                int Wanted(Recipe r) => printings == null || !_library.Contains(r.Deck) ? 0
                    : RecipeShop.Missing(_library.Load(r.Deck), profile, _campaign.ListFor(r.Circuit) ?? Banlist.None, _campaign.ShopYear, printings, _cardPack!).Values.Sum();
                var recipe2 = RecipeBook.All(circuits).Where(r => !r.Former).OrderBy(r => r.Deck == firstDeck ? 0 : 1).FirstOrDefault(r => Wanted(r) > PackCatalog.PackSize)
                    ?? RecipeBook.All(circuits)[0]; // (none does: the two rows below fail, with the copies missing in the first)
                var key = RecipeBook.FormerKey(recipe2);
                bool had = profile.Unlocks.Contains(key);
                if (!had) profile.Unlocks.Add(key);
                _campaign.Save();
                _recipeBook.Open();
                yield return new WaitForSecondsRealtime(0.3f);
                bool picked2 = _recipeBook.DebugSelectKey(recipe2.Key);
                int wanted2 = Wanted(recipe2);
                int cost2 = _recipeBook.DebugRecipePack();
                yield return Until(() => !_shop.DebugDealing, 3);
                bool opened2 = _shop.DebugOverRecipe;
                var buttons2 = _shop.DebugOpeningButtons();
                if (press != null) yield return press("Escape");
                yield return Frames(3);
                Report($"P10 a recipe pack from the campaign's book ({recipe2.Deck}, picked {picked2}, {cost2} DP, copies missing {wanted2} -> {Wanted(recipe2)}; buttons [{string.Join(", ", buttons2)}]): Esc is Done, back to the book (open {_recipeBook.IsOpen}, the opening {_shop.DebugOpeningShown}, shop {_shop.IsOpen}), its status \"{StripTags(_recipeBook.DebugStatus)}\"",
                    press != null && picked2 && cost2 > 0 && opened2 && buttons2.Count == 3 && buttons2[1].StartsWith("Another · ") && buttons2[2] == "Done"
                    && _recipeBook.IsOpen && !_recipeBook.DebugPackOpen && !_shop.DebugOpeningShown && !_shop.IsOpen && StripTags(_recipeBook.DebugStatus).StartsWith("Recipe pack ("));
                // The book closing with its pack open closes the pack screen too.
                _recipeBook.DebugRecipePack();
                yield return Frames(3);
                bool openedAgain = _shop.DebugOpeningShown;
                _recipeBook.Close();
                yield return Frames(3);
                Report($"the book closing with its pack open ({openedAgain}) closes the pack screen too ({!_shop.DebugOpeningShown}; the book open {_recipeBook.IsOpen})", openedAgain && !_shop.DebugOpeningShown && !_recipeBook.IsOpen && !_recipeBook.DebugPackOpen);
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();
                if (!had) profile.Unlocks.Remove(key);
                _campaign.Save();
                // The kept/sold rule a recipe pack's pulls are shown by: the first n pulls of a card whose count grew by n were kept.
                var kept = RecipeBookScreen.KeptPulls(new List<uint> { 1, 1, 2, 3, 3 }, new Dictionary<uint, int> { [1] = 1, [2] = 0, [3] = 2 });
                Report($"a recipe pack's kept and sold pulls by how much each card's count grew ({string.Join(" ", kept)})", kept.SequenceEqual(new[] { true, false, false, true, true }));
                yield return Frames(2);
            }

            // P11: a Prize Pack with a sealed Gem Mint Secret Rare: the slab last, its turn the full prized moment with prize_ping.
            {
                var pool = (onSale.FirstOrDefault()?.Pool.Values.SelectMany(c => c).Distinct().Where(c => _cardPack!.Get(c) != null).Take(5).ToList()) ?? new List<uint>();
                if (pool.Count < 5) Report("P11 five cards for a Prize Pack", false);
                else
                {
                    var pulls = new List<PrizePull>();
                    for (int i = 0; i < 4; i++) pulls.Add(new PrizePull { Slot = i + 1, Code = pool[i], Rarity = i == 3 ? Rarity.SuperRare : Rarity.Common, Kept = true });
                    pulls.Add(new PrizePull { Slot = 5, Code = pool[4], Rarity = Rarity.SecretRare, Slab = 10, Kept = true });
                    int full = _shop.DebugPackFull;
                    float from = Time.unscaledTime;
                    bool done = false;
                    profile.Stamps.Clear(); // met again by the prizes' CheckSets: their line, held till the pack is face up
                    _campaign.Save();
                    _shop.OpenPrizes("Pack Check · Prize Pack", new[] { PrizePacks.RevealOrder(pulls) }, () => done = true, 0x5Fu);
                    yield return Until(() => !_shop.DebugDealing, 3);
                    var prizeBefore = _shop.DebugSubtitle;
                    _shop.DebugStartRevealAll();
                    yield return Until(() => _shop.DebugSpotlight >= 0, 8);
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return shot("prize-pack-slab");
                    yield return Until(() => !_shop.DebugMomentRunning, 8);
                    yield return new WaitForSecondsRealtime(0.4f);
                    var order = _shop.DebugTurnOrder;
                    int slabAt = _shop.DebugSlabAt;
                    var heard = Sounds.Log.Where(e => e.Time >= from).Select(e => e.Name).ToList();
                    Report($"P11 a Prize Pack's Gem Mint Secret slab is last (at {slabAt} of {order.Count}, turned last: {order.LastOrDefault()}), and its turn ran the full prized moment ({_shop.DebugPackFull - full}) with prize_ping ({heard.Count(n => n == "prize_ping")})",
                        slabAt == pulls.Count - 1 && order.LastOrDefault() == slabAt && _shop.DebugPackFull == full + 1 && heard.Contains("prize_ping") && heard.Contains("prize_secret"));
                    var prizeAfter = _shop.DebugSubtitle;
                    Report($"a Prize Pack's set-completion line waits for the pack face up (dealt \"{prizeBefore}\", face up \"{prizeAfter}\")",
                        prizeBefore.StartsWith("Prize Pack 1 of 1 · slab:") && !prizeBefore.Contains("  ·  ") && prizeAfter.StartsWith(prizeBefore + "  ·  ") && prizeAfter.Length > prizeBefore.Length + 5);
                    _shop.DebugFinishPrizes();
                    if (!done) Report("P11 Done finishes the Prize Pack", false);
                    yield return Frames(2);
                }
            }

            // P12: Reduced motion: no wrapper, the slots never scale through a turn, no sweeps; the pills drawn.
            if (ultra != null)
            {
                var (set, seed) = ultra.Value;
                FxSettings.ReducedMotionOverride = true;
                _shop.Open(visit: false);
                yield return Frames(2);
                int sweeps0 = _shop.DebugPackSweeps;
                _shop.DebugBuySeeded(set.Info.Code, seed);
                yield return null;
                bool wrapper = _shop.DebugWrapperShown || _shop.DebugDealing;
                _shop.DebugStartRevealAll();
                float most = 0, dim = 0;
                for (float end = Time.unscaledTime + 12; _shop.DebugMomentRunning && Time.unscaledTime < end;)
                {
                    most = Mathf.Max(most, _shop.DebugScales.Max());
                    dim = Mathf.Max(dim, 1 - _shop.DebugAlphas.Min());
                    yield return null;
                }
                var rs = _shop.DebugRarities;
                var pills = _shop.DebugPills;
                yield return shot("pack-reduced");
                Report($"P12 Reduced motion: no wrapper ({wrapper}), the slots' scale stays 1 (off by {most:0.000}, dimmed {dim:0.00}), no sweeps ({_shop.DebugPackSweeps - sweeps0}), the pills drawn ({pills.Count(p => p.text.Length > 0)} for {rs.Count(r => r >= Rarity.Rare)}), the big name \"{_shop.DebugBigName.text}\"",
                    !wrapper && most < 0.001f && dim < 0.001f && _shop.DebugPackSweeps == sweeps0 && pills.Count(p => p.text.Length > 0) == rs.Count(r => r >= Rarity.Rare)
                    && _shop.DebugBigName.text == "ULTRA RARE" && _shop.DebugFaces.All(f => f));
                FxSettings.ReducedMotionOverride = motionBefore;
                _shop.DebugBackToShop();
                yield return Frames(2);
            }

            // Fix round: leaving mid-reveal leaves nothing behind (no sounds due, no 0xA1C runs, no moment running): Esc over
            // the editor (Find in packs), the pad's B over the Album (its Find in packs), and the shop closing.
            if (ultra != null && press != null)
            {
                var (set, seed) = ultra.Value;
                // Over the editor.
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();
                _editor.Open(profile.Deck, EditorCollection(profile.Deck));
                yield return new WaitForSecondsRealtime(0.4f);
                bool doneE = false;
                _shop.DebugSeedNext(seed);
                _shop.BuyAndOpenOver(set, () => doneE = true);
                yield return Frames(3);
                yield return press("Enter");
                yield return Until(() => !_shop.DebugDealing, 3);
                _shop.DebugStartRevealAll();
                yield return Until(() => CardFoil.PackSweeps > 0 && _shop.DebugDue > 0, 6);
                int dueE = _shop.DebugDue, runsE = CardFoil.PackSweeps;
                yield return press("Escape");
                yield return Frames(3);
                Report($"Esc mid-reveal over the editor (with {dueE} sounds due, {runsE} sweeps running) is Done: nothing left ({_shop.DebugDue} due, {CardFoil.PackSweeps} runs, moments {_shop.DebugMomentRunning}), back to the editor ({doneE}, over {_shop.DebugOverEditor})",
                    dueE > 0 && runsE > 0 && _shop.DebugDue == 0 && CardFoil.PackSweeps == 0 && !_shop.DebugMomentRunning && doneE && !_shop.DebugOverEditor);
                _editor.Close();
                yield return Frames(2);
                _campaignScreen.Close();

                // Over the Album: its Find in packs on a card of the set, Buy, Enter, then the pad's B mid-reveal.
                var code = set.Pool.Values.SelectMany(c => c).FirstOrDefault(c => _cardPack!.Get(c) != null);
                // (Straight to the Album on the set, as the shop's Open in Album does: no first-open scene, no closed cover.)
                bool coverBefore = AlbumScreen.DebugSkipCoverMoment;
                AlbumScreen.DebugSkipCoverMoment = true;
                _album.Open(set);
                yield return new WaitForSecondsRealtime(0.6f);
                _album.DebugOpenFind(code);
                yield return Frames(2);
                Debug.Log($"shop check: (pack reveal over the Album: open {_album.IsOpen}, its Find in packs {_album.DebugFindOpen}: {string.Join(" | ", _album.DebugFindRows)})");
                _shop.DebugSeedNext(seed);
                bool asked = _album.DebugFindBuySet(set.Info.Code);
                yield return Frames(3);
                yield return press("Enter");
                yield return Until(() => !_shop.DebugDealing, 3);
                bool openedA = _shop.DebugOpeningShown && _shop.DebugOverEditor;
                _shop.DebugStartRevealAll();
                yield return Until(() => CardFoil.PackSweeps > 0 && _shop.DebugDue > 0, 6);
                int dueA = _shop.DebugDue, runsA = CardFoil.PackSweeps;
#if ENABLE_INPUT_SYSTEM
                var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("CheckPackPad");
                pad.MakeCurrent();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East));
                yield return Frames(3);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState());
                yield return Frames(3);
                UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
#endif
                yield return Frames(2);
                Report($"the pad's B mid-reveal over the Album (asked {asked}, opened {openedA}; {dueA} sounds due, {runsA} sweeps running) is Done: nothing left ({_shop.DebugDue} due, {CardFoil.PackSweeps} runs, moments {_shop.DebugMomentRunning}), the Album back ({_album.IsOpen})",
                    asked && openedA && dueA > 0 && runsA > 0 && _shop.DebugDue == 0 && CardFoil.PackSweeps == 0 && !_shop.DebugMomentRunning && !_shop.DebugOverEditor && _album.IsOpen);
                _album.Close();
                AlbumScreen.DebugSkipCoverMoment = coverBefore;
                yield return Frames(3);
                if (_shop.IsOpen) _shop.Close();
                _campaignScreen.Close();

                // The shop closing mid-reveal.
                _shop.Open(visit: false);
                yield return Frames(2);
                _shop.DebugBuySeeded(set.Info.Code, seed);
                yield return Until(() => !_shop.DebugDealing, 3);
                _shop.DebugStartRevealAll();
                yield return Until(() => CardFoil.PackSweeps > 0 && _shop.DebugDue > 0, 6);
                int dueC = _shop.DebugDue, runsC = CardFoil.PackSweeps;
                _shop.Close();
                yield return Frames(3);
                Report($"the shop closing mid-reveal ({dueC} sounds due, {runsC} sweeps running) leaves nothing ({_shop.DebugDue} due, {CardFoil.PackSweeps} runs, moments {_shop.DebugMomentRunning})",
                    dueC > 0 && runsC > 0 && _shop.DebugDue == 0 && CardFoil.PackSweeps == 0 && !_shop.DebugMomentRunning);
                _campaignScreen.Close();
                _shop.DebugSeedNext(Environment.TickCount);
            }
            // Fix round: only a real check skips the moments by default; a person's launch (-p0/-p1, -editor, -autoclick) has them.
            {
                bool p = ShopScreen.SkipsMoments(new[] { "Duel Circuit", "-p0", "vera", "-p1", "hollis" });
                bool e = ShopScreen.SkipsMoments(new[] { "Duel Circuit", "-editor" });
                bool a = ShopScreen.SkipsMoments(new[] { "Duel Circuit", "-autoclick" });
                bool c = ShopScreen.SkipsMoments(new[] { "Duel Circuit", "-shopcheck", "/tmp/x" });
                Report($"the moments are skipped by default for -shopcheck ({c}) and not for -p0/-p1 ({p}), -editor ({e}) or -autoclick ({a})", c && !p && !e && !a);
            }

            _shop.DebugSkipMoments = skipBefore;
            FxSettings.ReducedMotionOverride = motionBefore;
            CardFoil.Override = foilBefore;
            if (_shop.IsOpen) _shop.Close();
            _campaignScreen.Close();
            _campaign.Save();
            yield return Frames(2);
        }
    }
}
