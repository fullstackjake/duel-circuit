#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Debug = UnityEngine.Debug;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-albumcheck`'s rows that used to depend on how fast the display takes frames (docs/dev/ALBUM-CHECK-ROWS-SPEC-2026-12-30.md):
    /// what a worn cover costs to draw (JAK-205), the arrival sweep's mid-sweep pictures (JAK-206) and the Front's sweep under
    /// the closed cover (JAK-207). The full check runs them in their old places; `-displayrowsonly` runs only them, on a save of
    /// their own. `-albumfps &lt;n&gt;` paces the whole check at n frames a second (vSync off), whatever the monitor does.
    /// `-albummutant oldwaits` puts the first build's waits back: at 60 frames a second the cost row fails, at 240 the closed cover's.
    /// </summary>
    public sealed partial class DuelController
    {
        private static bool AlbumOldWaits => AlbumMutant == "oldwaits";

        /// <summary>`-albumfps &lt;n&gt;`: the check's own frame pace; and a note of the pace frames really come at.</summary>
        private IEnumerator AlbumPace()
        {
            int fps = (int)CheckSeconds("-albumfps", 0);
            if (fps > 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = fps;
            }
            var ms = new List<float>();
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < 1) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000); }
            ms.Sort();
            Debug.Log($"album check: note a frame every {ms[ms.Count / 2]:0.0} ms ({(fps > 0 ? $"-albumfps {fps}" : "the display's pace")}; vSync {QualitySettings.vSyncCount}, "
                      + $"limit {Application.targetFrameRate}, monitor {Screen.currentResolution.refreshRateRatio.value:0} Hz)");
        }

        /// <summary>
        /// Waits until <paramref name="done"/>, at most <paramref name="seconds"/> by a clock that counts at most
        /// <see cref="AlbumScreen.LongestMomentStep"/> a frame, as the Album's moments do: never shorter than real time, and long
        /// enough for a moment on a machine whose frames are long. <paramref name="came"/> gets whether it came, and the real seconds.
        /// </summary>
        private static IEnumerator AlbumUntil(Func<bool> done, float seconds, Action<bool, double>? came = null)
        {
            var watch = Stopwatch.StartNew();
            float counted = 0;
            bool ok;
            while (!(ok = done()) && counted < seconds)
            {
                yield return null;
                counted += Mathf.Min(Time.unscaledDeltaTime, AlbumScreen.LongestMomentStep);
            }
            came?.Invoke(ok, watch.Elapsed.TotalSeconds);
        }

        /// <summary>`-displayrowsonly`: the JAK-205, JAK-206 and JAK-207 rows alone, on their own save.</summary>
        private IEnumerator AlbumDisplayRows(string folder, Action<string, bool> report, Keyboard keys)
        {
            FxSettings.ReducedMotionOverride = false;
            CardFoil.Override = CardFoil.Display.On;
            var profile = AlbumPolishSave();
            profile.CoversBought.Add("tooled-leather");
            profile.CoverWorn = "tooled-leather";
            _campaign.Save();
            _album.Open();
            yield return AlbumCoverCostRow((what, ok) => report("JAK-41: " + what, ok));
            _album.DebugSwitchTab(AlbumScreen.Tab.Cards);
            yield return null;
            yield return AlbumMidSweepRows(folder, (what, ok) => report("JAK-43: " + what, ok), keys);
            _album.Close();
            yield return null;
            yield return AlbumFrontSweepRows(folder, (what, ok) => report("JAK-43: " + what, ok));
            yield return AlbumUnderCoverRow((what, ok) => report("JAK-43: " + what, ok));
            CardFoil.FixedLight = null;
        }

        /// <summary>The JAK-43 rows' save: a starter and 240 more cards (13+ spreads), every third a Rare or better, a few slabs and Secret Rares.</summary>
        private Profile AlbumPolishSave()
        {
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            profile.AlbumOpened = true;
            profile.AlbumLastSeen = c.All.Select(x => x.Id).DefaultIfEmpty(0).Max();
            profile.Seen.Add("album-tip:front");
            var fill = _cardPack!.All.Where(k => k.Alias == 0 && k.Code < 100000000 && !c.Owns(k.Code)).Select(k => k.Code).Take(240).ToList();
            var looks = new[] { Rarity.Common, Rarity.Common, Rarity.SuperRare, Rarity.Common, Rarity.ShortPrint, Rarity.UltraRare, Rarity.Common, Rarity.Rare, Rarity.SecretRare };
            for (int i = 0; i < fill.Count; i++)
            {
                int slab = i % 17 == 0 ? 8 : 0;
                c.Insert(new CardCopy
                {
                    Code = fill[i], Rarity = looks[i % looks.Length], Grade = 6 + i % 4, Slab = slab, Floor = slab, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++,
                    Source = CopySource.Pack, Paid = 30, Printed = "2002-03",
                });
            }
            _campaign.Save();
            return profile;
        }

        // ---- JAK-205: what a worn cover costs to draw -------------------------------------------------------------------

        /// <summary>The art doc's budget for the Front wearing a premium cover, the light moving: 95% of the time in frames this short.</summary>
        private const float CoverBudgetMs = 16.6f;

        /// <summary>
        /// The frames' cost on Front wearing a premium cover, the light moving. The frames are let go as fast as the machine
        /// draws them (vSync off, no limit), so the time between two is the work in them, processor and graphics, not the
        /// display's pace (about 16.7 ms on a Mac with its monitor off: over the budget whatever the cover costs). Judged by
        /// time, not by frames: 95% of the two seconds must go to frames within the budget, so a hitch counts for as long as it
        /// lasts however many quick frames lie between. Another program can take the cores for a moment, a slow cover is slow
        /// every time: over the budget, the same two seconds are measured again, at most twice.
        /// `-albummutant slowcover` (the cover drawn 600 times over) and `-albummutant jerkycover` (40 ms lost four times a
        /// second) must fail it.
        /// </summary>
        private IEnumerator AlbumCoverCostRow(Action<string, bool> report)
        {
            var album = _album;
            album.DebugSwitchTab(AlbumScreen.Tab.Front);
            for (int i = 0; i < 10; i++) yield return null;
            var light = AlbumMaterials.FixedLight;
            bool jerky = AlbumMutant == "jerkycover";
            if (AlbumMutant == "slowcover") album.DebugCoverCopies(600);
            var ms = new List<float>();
            IEnumerator Sample()
            {
                ms.Clear();
                var watch = Stopwatch.StartNew();
                double last = 0, jerked = 0;
                // The light sweeps across the screen as a pointer would (the check's own mouse never moves).
                while (last < 2)
                {
                    float k = (float)last / 2;
                    AlbumMaterials.FixedLight = new Vector3(0.1f + 0.8f * k, 0.3f + 0.5f * Mathf.Sin(k * 6.28f) * 0.5f + 0.25f, 1);
                    if (jerky && last - jerked >= 0.25) { System.Threading.Thread.Sleep(40); jerked = last; }
                    yield return null;
                    double now = watch.Elapsed.TotalSeconds;
                    ms.Add((float)((now - last) * 1000));
                    last = now;
                }
                ms.Sort();
            }
            float At(float share) => ms[Mathf.Min(ms.Count - 1, (int)(ms.Count * share))];
            // The frame length that a share of the time is spent at or under.
            float ByTime(float share)
            {
                float sum = 0, all = ms.Sum();
                foreach (var m in ms) if ((sum += m) >= share * all) return m;
                return ms[ms.Count - 1];
            }
            if (AlbumOldWaits)
            {
                yield return Sample();
                report($"frame time on Front wearing Tooled Leather, the light moving: p50 {At(0.5f):0.0} ms, p95 {At(0.95f):0.0} ms over {ms.Count} frames (budget p95 16.6)", ms.Count >= 10 && At(0.95f) <= CoverBudgetMs);
                AlbumMaterials.FixedLight = light;
                yield break;
            }
            int vSync = QualitySettings.vSyncCount, limit = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (int i = 0; i < 10; i++) yield return null;
            var tries = new List<string>();
            bool ok = false;
            for (int t = 0; t < 3 && !ok; t++)
            {
                yield return Sample();
                float worst = ByTime(0.95f);
                ok = ms.Count >= 10 && worst <= CoverBudgetMs;
                tries.Add($"95% of the time in frames of at most {worst:0.00} ms (half the frames {At(0.5f):0.00}, 95% of them {At(0.95f):0.00}, the longest {ms[ms.Count - 1]:0.0}; {ms.Count} frames)");
            }
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = limit;
            if (AlbumMutant == "slowcover") album.DebugCoverCopies(0);
            AlbumMaterials.FixedLight = light;
            report($"what a frame costs on Front wearing {album.DebugWornCover}, the light moving, frames not held to the display's pace: {string.Join("; again: ", tries)} (budget {CoverBudgetMs:0.0})",
                ok && album.DebugWornCover == "tooled-leather");
        }

        // ---- JAK-206: the mid-sweep pictures ----------------------------------------------------------------------------

        /// <summary>
        /// The share of its own 0.48 s every sweep is held at for a picture: its band is then just past the middle of its card.
        /// (At one moment for all, a card's place on the spread decides: the bands set off up to 255 ms apart. On the Cards
        /// spread at 1280x720 the weakest card's change is 21 at 280 ms from the arrival, 19 at 300, 3 at 320, 0.8 at 330, where
        /// these rows first took it, 0.15 at 340 and 0.01 at 360: one late frame lost it.)
        /// </summary>
        private const float MidSweep = 0.45f;
        /// <summary>The least a swept card must change (the sum of its sampled pixels' colour differences; the weakest reads 118 at 1280x720).</summary>
        private const float LeastSweepChange = 10f;

        /// <summary>
        /// The Album's running sweeps, each held at <see cref="MidSweep"/> of itself for a picture: its own clock is slowed a
        /// thousand times from there, so late frames don't move it. <see cref="LetGo"/> gives it back its speed from there.
        /// Made in the frame the sweeps start, it first looks at them as the Album made them (<see cref="Problem"/>).
        /// </summary>
        private sealed class SweepHold
        {
            private const float Slow = 1000, OwnLength = 0.48f;
            private readonly List<(CardFoil.PrizeRun run, float duration)> _runs = new List<(CardFoil.PrizeRun, float)>();
            public readonly int Count;
            /// <summary>What is wrong with the sweeps as they started ("" when nothing): how many, when they start, how long they take.</summary>
            public readonly string Problem = "";
            public SweepHold(AlbumScreen album, int want)
            {
                float now = Time.unscaledTime;
                var runs = CardFoil.Prizes.Where(kv => CardFoil.IsAlbumKey(kv.Key)).Select(kv => kv.Value).OrderBy(r => r.Start).ToList();
                var delays = album.DebugLastSweep.Select(x => x.delay).OrderBy(x => x).ToList();
                Count = runs.Count;
                if (want == 0 || Count != want || delays.Count != want) Problem = $"; {Count} sweeps run and {delays.Count} were started, for {want} cards";
                else if (runs.Where((r, i) => Mathf.Abs(r.Start - now - delays[i]) > 0.002f).Any())
                    Problem = $"; they set off {string.Join(",", runs.Select(r => $"{(r.Start - now) * 1000:0}"))} ms from now, not {string.Join(",", delays.Select(d => $"{d * 1000:0}"))}";
                else if (runs.Any(r => Mathf.Abs(r.Duration - OwnLength) > 0.001f)) Problem = $"; they take {runs.Min(r => r.Duration):0.00} to {runs.Max(r => r.Duration):0.00} s, not {OwnLength:0.00}";
                foreach (var run in runs)
                {
                    _runs.Add((run, run.Duration));
                    run.Duration *= Slow;
                    run.Start = now - MidSweep * run.Duration;
                }
            }
            /// <summary>The share of itself each held sweep is at now: the least and the most.</summary>
            public (float least, float most) Now()
            {
                if (_runs.Count == 0) return (-1, -1);
                var at = _runs.Select(r => (Time.unscaledTime - r.run.Start) / r.run.Duration).ToList();
                return (at.Min(), at.Max());
            }
            public void LetGo()
            {
                float now = Time.unscaledTime;
                foreach (var (run, duration) in _runs)
                {
                    run.Start = now - (now - run.Start) / Slow;
                    run.Duration = duration;
                }
                _runs.Clear();
            }
        }

        /// <summary>When the running arrival sweep began (Time.unscaledTime); -1 with none.</summary>
        private static float SweepArrival(AlbumScreen album)
        {
            var starts = CardFoil.Prizes.Where(kv => CardFoil.IsAlbumKey(kv.Key)).Select(kv => kv.Value.Start).ToList();
            return starts.Count > 0 && album.DebugLastSweep.Count > 0 ? starts.Min() - album.DebugLastSweep.Min(x => x.delay) : -1;
        }

        /// <summary>How much the picture changed inside a card (every other pixel, 3 px in from its edges).</summary>
        private static float PictureChange(Texture2D a, Texture2D b, Rect r)
        {
            int x0 = Mathf.Clamp((int)r.xMin + 3, 0, a.width - 1), x1 = Mathf.Clamp((int)r.xMax - 3, 0, a.width - 1);
            int y0 = Mathf.Clamp((int)r.yMin + 3, 0, a.height - 1), y1 = Mathf.Clamp((int)r.yMax - 3, 0, a.height - 1);
            float sum = 0;
            for (int y = y0; y <= y1; y += 2) for (int x = x0; x <= x1; x += 2)
            {
                var p = a.GetPixel(x, y); var q = b.GetPixel(x, y);
                sum += Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b);
            }
            return sum;
        }

        /// <summary>
        /// The two pictures of the sweep just started (call it in the frame it did): one held at <see cref="MidSweep"/>, one
        /// after it ran out. <paramref name="done"/> gets them, the words for how the first was taken, and whether every sweep
        /// started as it should and was held there. With `oldwaits`: the first after <paramref name="oldWait"/> of real time.
        /// </summary>
        private IEnumerator SweepPictures(string folder, string shot, string settledShot, int want, float oldWait, Action<Texture2D, Texture2D, string, bool> done)
        {
            var album = _album;
            float arrival = SweepArrival(album);
            var hold = AlbumOldWaits ? null : new SweepHold(album, want);
            if (hold == null) yield return new WaitForSecondsRealtime(oldWait);
            else for (int i = 0; i < 2; i++) yield return null; // the cards draw the held moment
            yield return new WaitForEndOfFrame();
            var mid = ScreenCapture.CaptureScreenshotAsTexture();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot));
            string words;
            bool held = true;
            if (hold == null) words = $"taken {(arrival < 0 ? -1 : (Time.unscaledTime - arrival) * 1000):0} ms into the sweep, after a wait in real time";
            else
            {
                var (least, most) = hold.Now();
                held = hold.Problem.Length == 0 && least > MidSweep - 0.001f && most < MidSweep + 0.01f;
                words = $"{hold.Count} of {want} sweeps held {least * 100:0.0}% through{hold.Problem}";
            }
            yield return null; // (the file's picture is taken at this frame's end)
            hold?.LetGo();
            yield return new WaitForSecondsRealtime(1.0f);
            yield return new WaitForEndOfFrame();
            var settled = ScreenCapture.CaptureScreenshotAsTexture();
            if (settledShot.Length > 0) ScreenCapture.CaptureScreenshot(Path.Combine(folder, settledShot));
            done(mid, settled, words, held);
        }

        /// <summary>A turn to the second spread sweeps its Rare-or-better pockets only, staggered, seen on screen, and runs out.</summary>
        private IEnumerator AlbumMidSweepRows(string folder, Action<string, bool> report, Keyboard keys)
        {
            var album = _album;
            var c = _campaign.Profile!.Collection;
            CardFoil.FixedLight = CardFoil.IdleLight; // the light holds still: only the sweep moves a pixel
            album.DebugSelectIndex(0);
            yield return new WaitForSecondsRealtime(1.0f);
            // One E, down for a single frame (long frames would turn a held key into a second turn); seen in the frame the sweep starts.
            int before = album.DebugSweeps;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.E));
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return AlbumUntil(() => album.DebugSweeps != before, 2);
            var sweep = album.DebugLastSweep.ToList();
            var view = album.DebugPockets;
            var onSpread = Enumerable.Range(18, 18).Where(i => i < view.Count && view[i].kind == "Card").ToList();
            Rarity RarityAt(int i) => c.All.First(x => x.Id == view[i].copy).Rarity;
            var rare = onSpread.Where(i => RarityAt(i) >= Rarity.Rare).ToList();
            var plain = onSpread.Where(i => RarityAt(i) < Rarity.Rare).ToList();
            bool stagger = sweep.All(x => { int local = x.index - 18, page = local / 9, slot = local % 9; float want = 0.045f * (slot % 3 + 3 * page) + 0.015f * (slot / 3); return Mathf.Abs(x.delay - want) < 0.001f; });
            Texture2D mid = null!, settled = null!;
            string taken = "";
            bool held = false;
            yield return SweepPictures(folder, "album-sweep.png", "album-sweep-settled.png", rare.Count, 0.33f, (a, b, words, ok) => { mid = a; settled = b; taken = words; held = ok; });
            report($"a turn's arrival sweeps the {rare.Count} Rare-or-better pockets only (swept {string.Join(",", sweep.Select(x => x.index))}; not the {plain.Count} Common / Short Print), staggered 45 ms a column and 15 a row (last {(sweep.Count > 0 ? sweep.Max(x => x.delay) * 1000 : 0):0} ms)",
                rare.Count > 0 && plain.Count > 0 && sweep.Select(x => x.index).OrderBy(i => i).SequenceEqual(rare) && stagger && sweep.Max(x => x.delay) <= 0.2551f);
            // Pixels: mid-sweep against settled, inside each card.
            var rects = album.DebugPocketRects.ToDictionary(r => r.index, r => r.screen);
            var rareDiff = rare.Where(rects.ContainsKey).Select(i => PictureChange(mid, settled, rects[i])).ToList();
            var plainDiff = plain.Where(rects.ContainsKey).Select(i => PictureChange(mid, settled, rects[i])).ToList();
            float least = AlbumOldWaits ? 0.05f : LeastSweepChange;
            report($"the screenshots ({taken}): every Rare-or-better card changes mid-sweep (least {(rareDiff.Count > 0 ? rareDiff.Min() : -1):0.00}, wants {least:0.00}) and no Common or Short Print does (most {(plainDiff.Count > 0 ? plainDiff.Max() : -1):0.000})",
                held && rareDiff.Count == rare.Count && rareDiff.All(d => d > least) && plainDiff.Count == plain.Count && plainDiff.All(d => d == 0));
            Destroy(mid);
            Destroy(settled);
            report($"the {sweep.Count} sweeps ran out and left no key behind ({CardFoil.AlbumSweeps} live)", sweep.Count > 0 && CardFoil.AlbumSweeps == 0);
        }

        /// <summary>The Front's first spread sweeps its Rare-or-better hero and showcase cards on arrival, seen on screen; then the shelf spread its slabs.</summary>
        private IEnumerator AlbumFrontSweepRows(string folder, Action<string, bool> report)
        {
            var album = _album;
            var c = _campaign.Profile!.Collection;
            CardFoil.FixedLight = CardFoil.IdleLight;
            AlbumScreen.DebugNewSession();
            album.Open();
            yield return null;
            bool openWaits = album.DebugSweepPending && CardFoil.AlbumSweeps == 0;
            yield return AlbumUntil(() => !album.DebugSweepPending, 2);
            var show = album.DebugShowcase;
            Rarity? RarityOfId(int id) => id == 0 ? (Rarity?)null : c.All.FirstOrDefault(x => x.Id == id)?.Rarity;
            var wantStops = show.Select((s2, i) => (stop: 1000 + i, r: RarityOfId(s2.copy))).Where(x => x.r >= Rarity.Rare).Select(x => x.stop).OrderBy(x => x).ToList();
            var plainStops = show.Select((s2, i) => (stop: 1000 + i, r: RarityOfId(s2.copy))).Where(x => x.r != null && x.r < Rarity.Rare).Select(x => x.stop).ToList();
            var frontSwept = album.DebugLastSweep.Select(x => x.index).OrderBy(x => x).ToList();
            var fRects = new Dictionary<int, Rect>();
            Texture2D mid = null!, settled = null!;
            string taken = "";
            bool held = false;
            foreach (var r in album.DebugArrivalRects) fRects[r.index] = r.screen;
            yield return SweepPictures(folder, "album-sweep-front.png", "", wantStops.Count, 0.3f, (a, b, words, ok) => { mid = a; settled = b; taken = words; held = ok; });
            report($"the Album's opening waits past its first frames ({openWaits}), then the Front's first spread sweeps its Rare-or-better hero and showcase cards only (swept {string.Join(",", frontSwept)}; want {string.Join(",", wantStops)}; {plainStops.Count} plain)",
                album.DebugTab == AlbumScreen.Tab.Front && wantStops.Count > 0 && frontSwept.SequenceEqual(wantStops) && openWaits);
            var fRare = wantStops.Where(fRects.ContainsKey).Select(st => PictureChange(mid, settled, fRects[st])).ToList();
            var fPlain = plainStops.Where(fRects.ContainsKey).Select(st => PictureChange(mid, settled, fRects[st])).ToList();
            float least = AlbumOldWaits ? 0.05f : LeastSweepChange;
            report($"...and on screen ({taken}): the swept Front cards change mid-sweep (least {(fRare.Count > 0 ? fRare.Min() : -1):0.00}, wants {least:0.00}), the plain ones don't (most {(fPlain.Count > 0 ? fPlain.Max() : -1):0.000})",
                held && fRare.Count == wantStops.Count && fRare.All(d => d > least) && fPlain.All(d => d == 0));
            Destroy(mid);
            Destroy(settled);
            album.DebugFrontJump(album.DebugShelfSpread);
            for (int i = 0; i < 2; i++) yield return null;
            var stands = album.DebugStands;
            var standRare = stands.Select((s2, i) => (stop: 2000 + i, r: RarityOfId(s2.copy))).Where(x => x.r >= Rarity.Rare).Select(x => x.stop).OrderBy(x => x).ToList();
            var standSwept = album.DebugLastSweep.Select(x => x.index).Where(x => x >= 2000 && x < 3000).OrderBy(x => x).ToList();
            var standShown = standRare.Where(album.DebugFrontStops.Contains).ToList();
            report($"the shelf spread sweeps its Rare-or-better slabs (swept {string.Join(",", standSwept)}; want {string.Join(",", standShown)})",
                standShown.Count > 0 && standSwept.SequenceEqual(standShown));
            album.Close();
            for (int i = 0; i < 2; i++) yield return null;
        }

        // ---- JAK-207: the sweep under the closed cover ------------------------------------------------------------------

        /// <summary>
        /// Under the closed cover the Front's sweep waits, and it runs once the cover has swung open. The cover gets 2 s of its
        /// own clock (it takes 0.55; <see cref="AlbumUntil"/>), however many frames that is. `-albummutant sweepunder` (the
        /// sweep doesn't wait), `stuckcover` (the cover never opens) and `noarrival` (no arrival sweep) must fail it.
        /// </summary>
        private IEnumerator AlbumUnderCoverRow(Action<string, bool> report)
        {
            var album = _album;
            AlbumScreen.DebugNewSession();
            AlbumScreen.DebugSkipCoverMoment = false;
            album.Open();
            for (int i = 0; i < 3; i++) yield return null;
            bool cover = album.DebugCoverShown, waiting = album.DebugSweepPending, opened = false;
            int under = CardFoil.AlbumSweeps, running;
            string words;
            if (AlbumOldWaits)
            {
                for (int i = 0; i < 120 && album.DebugCoverShown; i++) yield return null;
                opened = !album.DebugCoverShown;
                for (int i = 0; i < 3; i++) yield return null;
                running = CardFoil.AlbumSweeps;
                words = opened ? "it's open" : "it's open: STILL SHUT after 120 frames";
            }
            else
            {
                double took = 0;
                yield return AlbumUntil(() =>
                {
                    if (!album.DebugCoverShown) return true;
                    under = Math.Max(under, CardFoil.AlbumSweeps); // (all the while it's shut)
                    return false;
                }, 2, (ok, s) => { opened = ok; took = s; });
                if (opened) yield return AlbumUntil(() => !album.DebugSweepPending, 1);
                running = CardFoil.AlbumSweeps;
                // Still running three frames on, unless those were long enough for a sweep to end (0.48 s).
                float from = Time.unscaledTime;
                for (int i = 0; i < 3; i++) yield return null;
                if (Time.unscaledTime - from < 0.45f) running = CardFoil.AlbumSweeps;
                words = opened ? $"it's open, {took:0.00} s on" : $"it's open: THE COVER NEVER OPENED in 2 s of its own clock ({took:0.0} s)";
            }
            report($"under the closed cover ({cover}) the Front's sweep waits ({waiting}, {under} running) and runs once {words} ({running} running)",
                cover && waiting && under == 0 && opened && running > 0);
            AlbumScreen.DebugSkipCoverMoment = true;
            album.Close();
            for (int i = 0; i < 2; i++) yield return null;
        }
    }
}
#endif
