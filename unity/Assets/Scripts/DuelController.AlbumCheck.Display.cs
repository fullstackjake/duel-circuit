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
            _album.Close();
            yield return null;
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

    }
}
#endif
