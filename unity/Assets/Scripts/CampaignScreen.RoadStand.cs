using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Kit's bus's bus and stand tabs (CampaignScreen.Road has the run): the bus (its five stages, paid in DP through
    /// <see cref="RoadPlay.PayBus"/>, then that stage's scene), Mabel's stand (souvenirs for Miles only: backs, tints, frames and
    /// pins, bought through <see cref="Souvenirs.Buy"/> and worn through <see cref="Souvenirs.Equip"/>). The Pilot's Log is in
    /// CampaignScreen.RoadLog.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        // ---- The bus ------------------------------------------------------------------------------------------------------------

        private void DrawBus()
        {
            RoadPanel = "bus";
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            int stage = p.Road.BusStage;
            var picture = Ui.Box(_roadBody, 40, 10, 960, 540).gameObject.AddComponent<RawImage>();
            picture.texture = StoryBackdrops.Get(StoryPlaces.Bus, stage);
            picture.raycastTarget = false;
            RoadText(_roadBody, 40, 560, 960, 36, stage == 0 ? "Kit's retired route 9 bus. The destination sign is dark."
                : stage >= Road.MaxBusStage ? "Kit's bus, restored. Every house champion squeezed in for the photo." : $"Kit's bus: stage {stage} of {Road.MaxBusStage}.",
                TextRole.Body, T.TextSoft);
            RoadText(_roadBody, 1040, 10, 840, 44, "FIX UP THE BUS", TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 1040, 54, 840, 28, "Paid once, a stage at a time, in DP. Each stage changes the bus and the road.", TextRole.Caption, T.TextMuted);
            for (int i = 0; i < road.BusStages.Count; i++)
            {
                var b = road.BusStages[i];
                bool done = b.Stage <= stage, next = b.Stage == stage + 1;
                var row = Ui.Box(_roadBody, 1040, 96 + i * 104, 840, 96);
                Ui.Image(row, done ? T.RowWon : next ? T.RowPlayable : T.RowA);
                RoadText(row, 16, 6, 520, 34, $"Stage {b.Stage} · {b.Dp:N0} DP", TextRole.Subhead, done ? T.Good : next ? T.Highlight : T.TextDim, strong: true);
                RoadText(row, 16, 44, 560, 44, b.Adds, TextRole.Small, done ? T.TextSoft : T.Text, TextAnchor.UpperLeft);
                if (done) RoadText(row, 600, 0, 224, 96, "Done", TextRole.Body, T.Good, TextAnchor.MiddleCenter);
                else if (next)
                {
                    var key = "pay:" + b.Stage;
                    bool armed = _roadArmed == key;
                    RoadButton(row, 600, 18, 224, 60, armed ? "Sure? Pay it" : $"Pay {b.Dp:N0} DP", key, () => PayBusClicked(key, b.Stage), primary: armed, enabled: p.Dp >= b.Dp);
                }
                else RoadText(row, 600, 0, 224, 96, "Later", TextRole.Small, T.TextDim, TextAnchor.MiddleCenter);
                RoadRows.Add($"bus {b.Stage} | {b.Dp} | {b.Adds} | {(done ? "done" : next ? "next" : "later")}");
            }
            _roadStatus.text = $"Kit: It runs. ...Mostly.";
        }

        private void PayBusClicked(string key, int stage)
        {
            if (_roadArmed != key) { _roadArmed = key; DrawRoad(); return; }
            _roadArmed = null;
            var p = RoadProfile;
            int dp = p.Dp;
            if (!RoadPlay.PayBus(p, RoadData)) { DrawRoad(); _roadStatus.text = $"<color={UiTheme.Current.BadHex}>Not enough DP for that stage yet.</color>"; return; }
            _state.Save();
            // The stage's scene ("bus:<n>"), then back to the bus.
            HideRoad();
            RoadStory?.Invoke(new[] { Road.BusPrefix + p.Road.BusStage }, new Dictionary<string, string>(),
                () => { _roadTab = RoadTab.Bus; OpenRoad($"Stage {p.Road.BusStage} paid: {dp - p.Dp:N0} DP."); });
        }

        // ---- Mabel's stand ------------------------------------------------------------------------------------------------------

        private string _standKind = "back";

        private static readonly (string kind, string label)[] StandKinds = { ("back", "Card backs"), ("tint", "Mat tints"), ("frame", "Poster frames"), ("pin", "Deck pins") };

        private void DrawStand()
        {
            RoadPanel = "stand";
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            var s = p.Road;
            var all = Souvenirs.Catalogue(road, s);
            RoadText(_roadBody, 40, 10, 900, 44, "MABEL'S SOUVENIR STAND", TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, 54, 900, 28, "Miles only. Duel Points are the shop's business, not hers. No refunds.", TextRole.Caption, T.TextMuted);
            float x = 980;
            foreach (var (kind, label) in StandKinds)
            {
                var k = kind;
                int owned = all.Count(i => i.Kind == kind && i.Owned), total = all.Count(i => i.Kind == kind);
                var b = RoadButton(_roadBody, x, 16, 220, 50, $"{label} ({owned}/{total})", "kind:" + kind, () => { _standKind = k; _roadArmed = null; DrawRoad(); });
                b.targetGraphic.color = kind == _standKind ? T.TabOn : T.ButtonOff;
                x += 226;
            }
            // What's worn now.
            string Worn(string slot) => s.Equipped.TryGetValue(slot, out var id) ? all.FirstOrDefault(i => i.Id == id)?.Name ?? "none" : "none";
            RoadText(_roadBody, 40, 86, 1840, 28, $"Wearing: back {Worn("back")} · tint {Worn("tint")} · frame {Worn("frame")}", TextRole.Small, T.TextSoft);
            var items = all.Where(i => i.Kind == _standKind).ToList();
            // A scrolling grid: six to a row.
            var viewport = Ui.Box(_roadBody, 40, 124, 1840, 786);
            Ui.Image(viewport, T.Scrim.WithAlpha(0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect("Items", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            const float tw = 296, th = 380, gap = 12;
            int perRow = 6, rows = (items.Count + perRow - 1) / perRow;
            content.sizeDelta = new Vector2(0, Math.Max(786, rows * (th + gap)));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var tile = Ui.Box(content, (i % perRow) * (tw + gap), (i / perRow) * (th + gap), tw, th);
                bool worn = s.Equipped.TryGetValue(item.Kind, out var on) && on == item.Id;
                Ui.Image(tile, worn ? T.GoldWash : item.Owned ? T.RowWon : T.Inset);
                RoadArt.Thumb(tile, 18, 14, tw - 36, 190, item, road, !item.Open && !item.Owned);
                RoadText(tile, 14, 210, tw - 28, 34, item.Name, TextRole.Body, item.Open || item.Owned ? T.Text : T.TextDim, TextAnchor.MiddleCenter, strong: true);
                string state = worn ? "Wearing it" : item.Owned ? (item.Kind == "pin" ? (item.GoldRim ? "Yours · gold rim" : "Yours") : "Yours")
                    : !item.Open ? item.LockReason : $"{item.Price:N0} Miles";
                RoadText(tile, 14, 246, tw - 28, 30, state, TextRole.Small, worn ? T.Gold : item.Owned ? T.Good : !item.Open ? T.TextDim : T.GoldSoft, TextAnchor.MiddleCenter);
                if (!item.Owned)
                {
                    var key = "buy:" + item.Id;
                    bool armed = _roadArmed == key;
                    RoadButton(tile, 24, 300, tw - 48, 56, armed ? "Sure? Buy it" : "Buy", key, () => BuyClicked(key, item.Id, item.Price), primary: armed,
                        enabled: item.Open && s.Miles >= item.Price);
                }
                else if (item.Kind != "pin")
                {
                    var slot = item.Kind;
                    var id = item.Id;
                    if (worn) RoadButton(tile, 24, 300, tw - 48, 56, "Take it off", "unequip:" + slot, () => EquipClicked(slot, null));
                    else RoadButton(tile, 24, 300, tw - 48, 56, "Wear it", "equip:" + id, () => EquipClicked(slot, id), primary: true);
                }
                RoadRows.Add($"item {item.Id} | {item.Kind} | {item.Name} | {item.Price} | {(item.Owned ? "owned" : item.Open ? "open" : "locked: " + item.LockReason)}{(worn ? " | worn" : "")}");
            }
            if (_roadStatus.text.Length == 0) _roadStatus.text = $"<color={T.GoldSoftHex}>Mabel:</color> “{MabelLine()}”";
        }

        /// <summary>One of Mabel's stand lines (road.txt "stand"), a new one each visit.</summary>
        private string MabelLine()
        {
            var lines = RoadData.Lines("stand");
            if (lines.Count == 0) return "Miles only, dear.";
            var line = lines[(_mabelTurn++ + RoadProfile.Road.RunNumber) % lines.Count];
            var colon = line.IndexOf(':');
            return colon > 0 ? line.Substring(colon + 1).Trim() : line;
        }

        private int _mabelTurn;

        private void BuyClicked(string key, string id, int price)
        {
            if (_roadArmed != key) { _roadArmed = key; DrawRoad(); return; }
            _roadArmed = null;
            var s = RoadProfile.Road;
            bool ok = Souvenirs.Buy(s, RoadData, id);
            if (ok) _state.Save();
            DrawRoad();
            _roadStatus.text = ok ? $"Bought for {price:N0} Miles. <color={UiTheme.Current.GoldSoftHex}>Mabel:</color> “A souvenir is a promise to remember.”"
                : $"<color={UiTheme.Current.BadHex}>Not enough Miles for that one yet.</color>";
        }

        private void EquipClicked(string slot, string? id)
        {
            if (Souvenirs.Equip(RoadProfile.Road, RoadData, slot, id)) _state.Save();
            DrawRoad();
            _roadStatus.text = id == null ? "Taken off." : slot == "back" ? "Your own cards wear it in your duels now."
                : slot == "tint" ? "Your half of the mat wears it in your duels now." : "Your posters hang in it now.";
        }

        /// <summary>For checks: Mabel's stand on a kind (back, tint, frame, pin).</summary>
        public void DebugStandKind(string kind) { _standKind = kind; _roadTab = RoadTab.Stand; DrawRoad(); }
    }
}
