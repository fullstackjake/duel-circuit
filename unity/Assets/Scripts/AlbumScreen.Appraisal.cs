using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Appraisal tab (ALBUM-UI section 6): Odile's top 36 copies by worth on two spreads (slabs in their cases, ranks on
    /// the pockets), and the stats panel beside them: her estimate, what it would sell for, the counts, the rarest pull,
    /// the newest arrival, the rarities owned as bars, and the three sets closest to complete.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private void BuildAppraisalView()
        {
            var view = _appraisalView;
            // A new build starts on rank 1 (the copy that was #1 may have slipped); the cursor is kept only within a build.
            view.Pockets = new List<Pocket>();
            view.Cursor = 0;
            _appraisalDetail = false;
            if (_index == null) return;
            var top = _index.Top(36);
            for (int i = 0; i < top.Count; i++)
                view.Pockets.Add(new Pocket { Kind = PocketKind.Card, Entry = top[i], Copy = top[i].Face, Code = top[i].Code, Rank = i + 1 });
        }

        /// <summary>Odile's line (6.1): what the state of your collection calls for (worked out once per index build).</summary>
        private string OdileLine() => _odile ??= ComputeOdile();

        /// <summary>For checks: how many times Odile's line was worked out.</summary>
        public int DebugOdileComputed { get; private set; }

        private string ComputeOdile()
        {
            DebugOdileComputed++;
            if (_index == null) return "";
            var top = _index.Top(36);
            if (top.Count == 0) return "Bring me something worth looking at.";
            if (_index.Top(int.MaxValue).Count(e => e.Value >= 100) < 5) return "Bring me more than bulk and I'll have more to say.";
            var raw = Collection.All.Where(c => !c.IsSlab && c.Shown >= 9).OrderByDescending(Collection.Value).FirstOrDefault();
            if (raw != null && Collection.Value(raw) >= 1000) return $"That raw {NameOf(raw.Code)} would slab well. Just saying.";
            return $"Your best piece is {NameOf(top[0].Code)}. I'd keep it out of the sun.";
        }

        private void StatsPanel()
        {
            var T = UiTheme.Current;
            if (_index == null) return;
            var s = _index.Stats;
            var odile = Wrap(_panel, 20, 16, 740, 60, $"<color=#C9A04A>Odile:</color> <color={T.Tag(T.TextBody)}>{OdileLine()}</color>", TextRole.Body, T.Text);
            FitLines(odile);
            Line(_panel, 20, 88, 360, 20, "ODILE'S ESTIMATE", TextRole.Caption, T.Caption);
            Typography.Counter(Line(_panel, 20, 110, 360, 36, $"{s.Worth:N0} DP", TextRole.Heading, T.Gold));
            Line(_panel, 20, 148, 360, 22, $"sells for about {s.SellsFor:N0} DP", TextRole.Small, T.TextMuted);
            var all = Collection.All.ToList();
            int slabs = all.Count(c => c.IsSlab), gem = all.Count(c => c.Slab == 10), desk = all.Count(c => c.AtDesk);
            int onSale = _index.Sets.Count(x => !x.Sealed), done = s.SetsComplete;
            var rows = new List<(string label, string value)>
            {
                ("Cards", $"{s.Cards:N0}"), ("Versions", $"{s.Versions:N0}"), ("Copies", $"{s.Copies:N0}"),
                ("Slabs", gem > 0 ? $"{slabs} ({gem} Gem Mint)" : $"{slabs}"), ("At the desk", $"{desk}"), ("Sets complete", $"{done} of {onSale}"),
                ("Oldest printing", OldestPrinting(all)),
            };
            for (int i = 0; i < rows.Count; i++)
            {
                Line(_panel, 400, 88 + 26 * i, 180, 24, rows[i].label, TextRole.Small, T.TextMuted);
                Typography.Counter(Line(_panel, 580, 88 + 26 * i, 180, 24, rows[i].value, TextRole.Small, T.Text, TextAnchor.MiddleRight));
            }
            Line(_panel, 20, 180, 360, 20, "RAREST PULL", TextRole.Caption, T.Caption);
            Line(_panel, 20, 200, 360, 26, s.Rarest == null ? "-" : $"{CardFoil.ColoredName(s.Rarest.Rarity)} {NameOf(s.Rarest.Code)}", TextRole.Small, T.Text);
            Line(_panel, 20, 232, 360, 20, "NEWEST ARRIVAL", TextRole.Caption, T.Caption);
            Line(_panel, 20, 252, 360, 26, s.Newest == null ? "-" : $"{NameOf(s.Newest.Code)} · {(s.Newest.IsSlab ? $"Grade {s.Newest.Slab} slab" : Grades.Word(s.Newest.Shown))}", TextRole.Small, T.Text);

            Line(_panel, 20, 300, 740, 20, "RARITIES YOU OWN", TextRole.Caption, T.Caption);
            var byRarity = all.GroupBy(c => c.Rarity).OrderByDescending(g => Pricing.Unit(g.Key)).ThenByDescending(g => (int)g.Key).ToList();
            int max = byRarity.Count == 0 ? 1 : byRarity.Max(g => g.Count());
            // At most 8 rows: 8 bars, or 7 and the "and N more" line (the rows end above CLOSEST TO COMPLETE at 546).
            int bars = byRarity.Count > 8 ? 7 : byRarity.Count;
            for (int i = 0; i < bars; i++)
            {
                var g = byRarity[i];
                float y = 324 + 26 * i;
                Line(_panel, 20, y, 200, 24, CardFoil.ColoredName(g.Key), TextRole.Small, T.Text);
                var track = Ui.Box(_panel, 230, y + 7, 430, 10);
                Ui.Image(track, T.Well).raycastTarget = false;
                Ui.Image(Ui.Box(track, 0, 0, 430f * g.Count() / max, 10), CardFace.RarityColor(g.Key).WithAlpha(0.8f)).raycastTarget = false;
                Typography.Counter(Line(_panel, 670, y, 90, 24, $"{g.Count():N0}", TextRole.Small, T.Text, TextAnchor.MiddleRight));
            }
            if (byRarity.Count > bars)
            {
                int more = byRarity.Count - bars;
                Line(_panel, 20, 324 + 26 * bars, 740, 22, $"and {more} more {(more == 1 ? "rarity" : "rarities")}", TextRole.Small, T.TextDim).name = "MoreRarities";
            }

            Line(_panel, 20, 546, 740, 20, "CLOSEST TO COMPLETE", TextRole.Caption, T.Caption);
            var closest = _index.Sets.Where(x => !x.Sealed && x.Owned < x.Total && x.Owned > 0).OrderBy(x => x.Total - x.Owned).ThenBy(x => x.Set.Info.Date).Take(3).ToList();
            if (closest.Count == 0) Line(_panel, 20, 570, 740, 32, "Nothing started yet.", TextRole.Small, T.TextSoft);
            for (int i = 0; i < closest.Count; i++)
            {
                var c = closest[i];
                var row = Ui.Box(_panel, 20, 570 + 34 * i, 740, 32);
                row.name = "Closest";
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB);
                Line(row, 12, 0, 716, 32, $"{c.Set.Info.Name}: {c.Total - c.Owned} to go  <color={T.TextDimHex}>{c.Owned} of {c.Total}</color>", TextRole.Small, T.Text);
                Ui.Clickable(row, () => { _themesShelf = false; OpenChecklist(c); }, style: HoverStyle.Row);
                _panelRows.Add((row, () => { _themesShelf = false; OpenChecklist(c); }, null));
            }
            var foot = Wrap(_panel, 20, 682, 740, 36, "Worth is Odile's estimate at today's prices. What a buyer pays is the 'sells for' price.", TextRole.Caption, T.TextDim);
            FitLines(foot);
            MarkPanel(scroll: false);
        }

        /// <summary>For checks: pairs of the panel's texts whose boxes overlap (none may).</summary>
        public List<string> DebugPanelOverlaps
        {
            get
            {
                var corners = new Vector3[4];
                Rect Of(RectTransform rt) { rt.GetWorldCorners(corners); return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y); }
                var texts = _panel.GetComponentsInChildren<Text>().Where(t => t.text.Length > 0 && t.isActiveAndEnabled).ToList();
                var found = new List<string>();
                float px = Screen.height / 1080f;
                for (int i = 0; i < texts.Count; i++)
                    for (int j = i + 1; j < texts.Count; j++)
                    {
                        if (texts[i].transform.IsChildOf(texts[j].transform) || texts[j].transform.IsChildOf(texts[i].transform)) continue;
                        var a = Of(texts[i].rectTransform);
                        var b = Of(texts[j].rectTransform);
                        float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                        if (w > 2 * px && h > 2 * px) found.Add($"\"{texts[i].text}\" / \"{texts[j].text}\"");
                    }
                return found;
            }
        }

        private string OldestPrinting(List<CardCopy> all)
        {
            var printings = _state.Printings;
            if (printings == null) return "-";
            var oldest = all.Where(c => c.Set.Length > 0).Select(c => PrintingIndex.SetPrefix(c.Set)).Distinct()
                .Select(p => printings.Sets.TryGetValue(p, out var si) ? (prefix: p, date: si.Date) : (prefix: p, date: ""))
                .Where(x => x.date.Length >= 4).OrderBy(x => x.date).FirstOrDefault();
            return oldest.prefix == null ? "-" : $"{oldest.prefix} {oldest.date.Substring(0, 4)}";
        }
    }
}
