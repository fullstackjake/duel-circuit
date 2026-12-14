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
    /// Gus's wall in the back room (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.3, stage U3; the capsule spec's sections 1 and 4):
    /// the keepsakes a capsule leaves. Every 5-0 pins its list here (one pin a box and tape, the newest unless that tape's list is
    /// framed: a framed list hangs for good, CapsulePlay.Finish), shown read-only in the existing card view in the cards' plain
    /// look (never your own copies' foil): ink only, the cards went back in the box. A card's A / click opens its details,
    /// read-only. A frame (<see cref="CapsulePlay.BuyFrame"/>, the capsule.frame sink) hangs a box's best list, one a box, again
    /// only for a higher tape; its trim shows the tape. The wall also says where the "Gus's Back Room" Album cover is sold. The
    /// way in is the header's "The wall" and the end card's "See the wall"; with more boxes than fit it pages. Nothing here pays:
    /// the frame's DP is the engine's Spend; a pin's cards never reach your binder.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        /// <summary>The pin whose list shows (null: the wall itself).</summary>
        private (string box, int level)? _capWallPin;
        /// <summary>The view the wall was opened from: B goes back there.</summary>
        private CapView _capWallFrom = CapView.Boxes;
        /// <summary>Where a finished capsule's end card goes after its Continue (null: the shelf; the wall after "See the wall").</summary>
        private CapView? _capAfterEnd;
        /// <summary>The wall's item that opened the list showing (a pin or the frame's plaque): B on the list goes back to it.</summary>
        private string? _capWallOpener;
        /// <summary>The wall's page (more boxes than fit on one).</summary>
        private int _capWallPage;
        /// <summary>A pinned card's details over the list (null: none open).</summary>
        private RectTransform? _capReader;
        /// <summary>The card whose details show: the frame goes back to it when they close.</summary>
        private RectTransform? _capReaderFrom;

        /// <summary>For checks: the cards the pin view drew, one entry a copy (Main, then Extra), as drawn.</summary>
        public List<uint> DebugCapsulePinCodes { get; } = new List<uint>();

        /// <summary>For checks: a capsule button (or select box) by its key, as last drawn (null: not on screen).</summary>
        public RectTransform? DebugCapsuleButton(string key) => _capFocusables.TryGetValue(key, out var rt) && rt != null ? rt : null;

        /// <summary>For checks: the header's "The wall" button.</summary>
        public RectTransform? DebugCapsuleWallButton => _capWallButton != null ? (RectTransform)_capWallButton.transform : null;

        /// <summary>For checks: the header's "The Log" button.</summary>
        public RectTransform? DebugCapsuleLogButton => _capLogButton != null ? (RectTransform)_capLogButton.transform : null;

        /// <summary>For checks: the pinned card's details (null: closed).</summary>
        public RectTransform? DebugCapsuleReader => _capReader;

        /// <summary>For checks: the wall's row panels as drawn (one a box on this page) and the page words ("" with one page).</summary>
        public List<RectTransform> DebugCapsuleWallRows { get; } = new List<RectTransform>();

        private Button? _capWallButton, _capLogButton;

        /// <summary>The Album cover the capsule opens (covers.txt's row with the capsule-level need).</summary>
        private const string CapCoverId = "gus-back-room";

        /// <summary>Rows a wall page shows when it pages (seven fit without the page bar).</summary>
        private const int CapWallRowsPaged = 6, CapWallRowsFit = 7;

        private static string PinKey(string box, int level) => $"pin:{box}:{level}";

        /// <summary>The header's "The wall": the board of pins and frames, B back to where it opened from.</summary>
        private void OpenCapWall()
        {
            if (_capResult != null) return; // (a result waits for its Continue: the header can't move where it lands)
            if (_capView != CapView.Wall) _capWallFrom = _capView; // (the boxes, the shelf or the Log; a sitting's table draws over Boxes)
            _capConfirm = null;
            _capArmed = null;
            _capWallPin = null;
            _capView = CapView.Wall;
            DrawCapsule();
        }

        /// <summary>CapsuleBack's step on the wall: details closed, a list back to the wall (the frame on what opened it), the wall back to where it opened from.</summary>
        private void CapWallBack()
        {
            if (CapCloseReader()) return;
            if (_capWallPin is { } pin)
            {
                _capWallPin = null;
                _capFocusKey = _capWallOpener ?? PinKey(pin.box, pin.level);
                DrawCapsule();
                return;
            }
            _capView = _capWallFrom;
            DrawCapsule();
        }

        /// <summary>Leaving for the hub from the wall: the next visit starts on the boxes, as the back room does.</summary>
        private void CapWallLeft()
        {
            CapCloseReader();
            if (_capView == CapView.Wall) _capView = CapView.Boxes;
            _capWallPin = null;
            _capWallOpener = null;
            _capWallPage = 0;
        }

        /// <summary>A frame's trim by tape: wood, copper, silver, gold, lacquer red (the level shows in the words too).</summary>
        private static (Color color, string name) CapTrim(int level)
        {
            switch (Mathf.Clamp(level, 0, 4))
            {
                case 0: return (new Color32(0x9C, 0x7A, 0x54, 0xFF), "wood");
                case 1: return (new Color32(0xB8, 0x73, 0x33, 0xFF), "copper");
                case 2: return (new Color32(0xBC, 0xC3, 0xCC, 0xFF), "silver");
                case 3: return (new Color32(0xD4, 0xAF, 0x37, 0xFF), "gold");
                default: return (new Color32(0xB0, 0x3A, 0x3A, 0xFF), "red lacquer");
            }
        }

        /// <summary>The wall's rows: each box on the shelf, then any box with a pin or frame that the data no longer has (named by its id).</summary>
        private List<(string id, CapsuleBox? box)> CapWallBoxes()
        {
            var s = CapProfile.Capsule;
            var rows = CapData.Boxes.Where(b => (b.Ships && b.Vault.Playable) || s.Pins.Any(x => x.Box == b.Id) || s.Frames.ContainsKey(b.Id))
                .Select(b => (b.Id, (CapsuleBox?)b)).ToList();
            foreach (var id in s.Pins.Select(x => x.Box).Concat(s.Frames.Keys).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                if (CapData.Box(id) == null) rows.Add((id, null));
            return rows;
        }

        private static string WallName(string id, CapsuleBox? b) => b != null ? BoxName(b) : $"Box {id}";

        // ---- The wall ---------------------------------------------------------------------------------------------------------

        private void DrawCapWall()
        {
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            var s = p.Capsule;
            DebugCapsulePinCodes.Clear();
            DebugCapsuleWallRows.Clear();
            CapCloseReader();
            if (_capWallPin is { } at)
            {
                var shown = s.Pins.FirstOrDefault(x => x.Box == at.box && x.Level == at.level);
                if (shown != null) { DrawCapPin(shown); return; }
                _capWallPin = null;
            }
            CapsulePanel = "wall";
            CapText(_capBody, 40, 10, 1400, 46, "GUS'S WALL", TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 58, 1840, 30,
                $"Every 5-0 pins its list here, one pin a box and tape. A frame hangs a box's best list for good: {data.Rules.Frame:N0} DP, once a box, again only for a higher tape.",
                TextRole.Small, T.TextSoft);
            var boxes = CapWallBoxes();
            bool paged = boxes.Count > CapWallRowsFit;
            int per = paged ? CapWallRowsPaged : CapWallRowsFit, pages = Math.Max(1, (boxes.Count + per - 1) / per);
            // The page holding the opener's row (back from a list), else the page kept.
            if (_capFocusKey != null && boxes.FindIndex(x => _capFocusKey.EndsWith(":" + x.id) || _capFocusKey.Contains(":" + x.id + ":")) is int keyRow && keyRow >= 0)
                _capWallPage = keyRow / per;
            _capWallPage = Mathf.Clamp(_capWallPage, 0, pages - 1);
            const float top = 104, pitch = 96, h = 88;
            bool shortOfDp = false;
            var onPage = boxes.Skip(_capWallPage * per).Take(per).ToList();
            for (int i = 0; i < onPage.Count; i++)
            {
                var (id, b) = onPage[i];
                var row = Ui.Box(_capBody, 40, top + i * pitch, 1840, h);
                DebugCapsuleWallRows.Add(row);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB);
                bool onShelf = b != null && b.Ships && b.Vault.Playable;
                CapText(row, 20, onShelf ? 0 : 6, 360, onShelf ? h : 46, WallName(id, b), TextRole.Subhead, T.Text, strong: true);
                if (!onShelf) CapText(row, 20, 50, 360, 32, "Not on the shelf now", TextRole.Small, T.TextMuted);
                // The pins, one a tape: each opens its list.
                var pins = s.Pins.Where(x => x.Box == id).OrderBy(x => x.Level).ToList();
                const float bh = 56, by = (h - bh) / 2;
                if (pins.Count == 0) CapText(row, 400, 0, 990, h, "No 5-0 yet: finish a capsule of this box five and oh and Gus pins your list here.", TextRole.Small, T.TextMuted);
                for (int k = 0; k < pins.Count; k++)
                {
                    var pin = pins[k];
                    string box = pin.Box;
                    int level = pin.Level;
                    CapButton(row, 400 + k * 150, by, 140, bh, $"Tape {level} pin", PinKey(box, level), () => OpenCapPin(box, level, PinKey(box, level)), role: TextRole.Label);
                }
                // The frame: the plaque (its trim shows the tape, A shows the framed list), and the button to frame or re-frame.
                bool framed = s.Frames.TryGetValue(id, out var fl);
                int? frameable = CapsulePlay.Frameable(p, id);
                if (framed)
                {
                    var (trim, trimName) = CapTrim(fl);
                    var plaque = Ui.Box(row, 1160, by, 230, bh);
                    Ui.Image(plaque, trim).raycastTarget = false;
                    string box = id;
                    int level = fl;
                    bool hangs = pins.Any(x => x.Level == fl);
                    var shownBtn = CapButton(plaque, 5, 5, 220, bh - 10, $"Framed: Tape {fl}", "framed:" + box,
                        () => { if (hangs) OpenCapPin(box, level, "framed:" + box); }, role: TextRole.Label);
                    shownBtn.targetGraphic.color = T.Panel;
                    CapsuleRows.Add($"trim {id} | tape {fl} | {trimName}");
                }
                if (frameable is int lvl)
                {
                    string box = id;
                    bool armed = _capArmed == "frame:" + box;
                    bool afford = p.Dp >= data.Rules.Frame;
                    shortOfDp |= !afford;
                    string label = armed ? $"Sure? Click again: {data.Rules.Frame:N0} DP" : framed ? $"Re-frame for Tape {lvl}: {data.Rules.Frame:N0} DP" : $"Frame Tape {lvl}: {data.Rules.Frame:N0} DP";
                    CapButton(row, 1410, by, 410, bh, label, "frame:" + box, () => FrameClicked(box), primary: true, enabled: afford, role: TextRole.Label);
                }
                else if (!framed && pins.Count > 0)
                    CapText(row, 1410, 0, 410, h, "", TextRole.Small, T.TextMuted);
                CapsuleRows.Add($"wallbox {id} | pins {(pins.Count == 0 ? "-" : string.Join(",", pins.Select(x => x.Level)))} | frame {(framed ? fl.ToString() : "-")} | frameable {(frameable is int f ? f.ToString() : "-")}{(onShelf ? "" : " | off the shelf")}");
            }
            if (boxes.Count == 0) CapText(_capBody, 40, top, 1840, 40, "No box is on the shelf yet, so the wall is bare.", TextRole.Body, T.TextMuted);
            // More boxes than fit: a page bar under the rows.
            if (paged)
            {
                float py = top + CapWallRowsPaged * pitch;
                if (_capWallPage > 0) CapButton(_capBody, 40, py, 300, 56, "Earlier boxes", "wall:prev", () => { _capWallPage--; DrawCapsule(); }, role: TextRole.Label);
                CapText(_capBody, 360, py, 400, 56, $"Page {_capWallPage + 1} of {pages}", TextRole.Body, T.TextSoft, TextAnchor.MiddleCenter);
                if (_capWallPage < pages - 1) CapButton(_capBody, 780, py, 300, 56, "More boxes", "wall:next", () => { _capWallPage++; DrawCapsule(); }, role: TextRole.Label);
                CapsuleRows.Add($"wallpage | {_capWallPage + 1} of {pages} | rows {onPage.Count}");
            }
            // The cover the capsule opens, and where it's sold.
            if (_state.Covers.Get(CapCoverId) is Cover cover)
            {
                bool owned = p.CoversBought.Contains(cover.Id);
                bool listed = AlbumCovers.Listed(p, _state.Covers).Any(c => c.Id == cover.Id);
                string words = owned ? $"The \"{cover.Name}\" Album cover is yours. Wear it from the Album's cover drawer."
                    : listed ? $"The \"{cover.Name}\" Album cover is in the Album's cover drawer: {cover.Price:N0} DP."
                    : $"The \"{cover.Name}\" Album cover goes in the Album's cover drawer once Tape {cover.NeedsCapsuleLevel} is open ({cover.Price:N0} DP).";
                CapText(_capBody, 40, 800, 1380, 64, words, TextRole.Body, owned || listed ? T.Gold : T.TextSoft);
                CapsuleRows.Add($"cover | {(owned ? "owned" : listed ? "listed" : "not yet")} | {words}");
            }
            string backTo = _capWallFrom == CapView.Log ? "Back to the Log" : s.Active != null ? "Back to the table" : _capWallFrom == CapView.Shelf ? "Back to the shelf" : "Back to the boxes";
            CapButton(_capBody, 1460, 800, 420, 64, backTo, "wall:back", CapWallBack, role: TextRole.Subhead);
            if (_capArmed is string armedKey && armedKey.StartsWith("frame:", StringComparison.Ordinal))
                _capStatus.text = GusSays(CapLine("r6", armedKey.Substring(6), fallback: "That one needs a frame. Hold still while I find the nail."));
            else if (shortOfDp) _capStatus.text = $"A frame costs {data.Rules.Frame:N0} DP; you have {p.Dp:N0}.";
        }

        /// <summary>A pin's list shown; B on it goes back to <paramref name="opener"/> (the pin, or the plaque that opened it).</summary>
        private void OpenCapPin(string box, int level, string opener)
        {
            _capWallPin = (box, level);
            _capWallOpener = opener;
            DrawCapsule();
        }

        /// <summary>
        /// "Frame Tape n", asked twice like every spend here: the first click arms it (the frame stays on it), the second buys through
        /// <see cref="CapsulePlay.BuyFrame"/> (its Spend at capsule.frame) and saves. On the wall the frame then sits on the new
        /// plaque; on a list, on "Back to the wall" (and back there, on the plaque).
        /// </summary>
        private void FrameClicked(string box)
        {
            var key = "frame:" + box;
            var p = CapProfile;
            var data = CapData;
            if (_capArmed != key && CampaignState.DebugCapsuleMutant != "wall:noarm")
            {
                _capArmed = key;
                _capArming = true;
                _capFocusKey = key;
                try { DrawCapsule(); } finally { _capArming = false; }
                return;
            }
            _capArmed = null;
            int before = p.Dp;
            int? level = CapsulePlay.Frameable(p, box);
            if (level == null || !CapsulePlay.BuyFrame(p, data, box))
            {
                DrawCapsule();
                _capStatus.text = $"<color={UiTheme.Current.BadHex}>{(level == null ? "Nothing on this box's wall to frame now." : $"A frame costs {data.Rules.Frame:N0} DP; you have {p.Dp:N0}.")}</color>";
                return;
            }
            _state.Save();
            if (_capWallPin != null) { _capFocusKey = "wall:back"; _capWallOpener = "framed:" + box; }
            else _capFocusKey = "framed:" + box;
            DrawCapsule();
            var b = data.Box(box);
            _capStatus.text = GusSays(CapLine("r6b", box, fallback: $"Framed and hung: the {(b != null ? b.Years : box)} box's Tape {level} list, in {CapTrim(level.Value).name}. {before - p.Dp:N0} DP."));
        }

        // ---- A pin's list ------------------------------------------------------------------------------------------------------

        private void DrawCapPin(CapsulePin pin)
        {
            CapsulePanel = "pin";
            var T = UiTheme.Current;
            var p = CapProfile;
            var data = CapData;
            var b = data.Box(pin.Box);
            bool framed = p.Capsule.Frames.TryGetValue(pin.Box, out var fl) && fl == pin.Level;
            CapText(_capBody, 40, 10, 1400, 46, $"{WallName(pin.Box, b).ToUpperInvariant()} · TAPE {pin.Level} · 5-0", TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 58, 1840, 30,
                $"Your list from capsule {pin.Counter}: {pin.List.Main.Count} in the Main Deck, {pin.List.Extra.Count} in the Extra Deck. Ink only: the cards went back in the box. Choose a card to read it.",
                TextRole.Small, T.TextSoft);
            // The list's frame when it hangs: the trim, the tape in words.
            float gx = 40, gy = 100, gw = 1840, gh = 690;
            if (framed)
            {
                var (trim, trimName) = CapTrim(fl);
                Ui.Image(Ui.Box(_capBody, gx - 8, gy - 8, gw + 16, gh + 16), trim).raycastTarget = false;
                Ui.Image(Ui.Box(_capBody, gx, gy, gw, gh), T.Inset).raycastTarget = false;
                CapsuleRows.Add($"pintrim | tape {fl} | {trimName}");
            }
            else Ui.Image(Ui.Box(_capBody, gx, gy, gw, gh), T.Inset).raycastTarget = false;
            // Main, then Extra: one card a kind, its count under it (the drawn list is exactly the saved one).
            var main = Grouped(pin.List.Main);
            var extra = Grouped(pin.List.Extra);
            if (CampaignState.DebugCapsuleMutant == "wall:list" && main.Count > 0) main.RemoveAt(main.Count - 1); // (the mutant: a kind left out of the list)
            const float caption = 34, gap = 8, under = 24, margin = 16;
            float cw = 150, ch = 0;
            int cols = 1;
            for (; cw >= 64; cw -= 2)
            {
                ch = cw * 257f / 176f;
                cols = Mathf.Max(1, Mathf.FloorToInt((gw - 2 * margin + gap) / (cw + gap)));
                int rows = (main.Count + cols - 1) / cols + (extra.Count + cols - 1) / cols;
                float need = caption * (extra.Count > 0 ? 2 : 1) + rows * (ch + under + gap) + margin;
                if (need <= gh) break;
            }
            var grid = Ui.Box(_capBody, gx, gy, gw, gh);
            float y = margin / 2;
            void Section(string title, List<(uint code, int n)> cards, string part)
            {
                CapText(grid, margin, y, gw - 2 * margin, caption - 4, title, TextRole.Small, T.Caption, strong: true);
                y += caption;
                for (int i = 0; i < cards.Count; i++)
                {
                    var (code, n) = cards[i];
                    float x = margin + (i % cols) * (cw + gap), top = y + (i / cols) * (ch + under + gap);
                    var info = _cards.Get(code);
                    var shown = new FieldCard { Code = code, Type = info?.Type ?? 0, Level = info?.Level ?? 0, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0, Position = 0x1 };
                    // (Not offField: an off-field card wears your own best copy's foil; a pinned list's cards aren't yours, so they show plain.)
                    CardView? view = null;
                    view = CardView.Create(grid, new Vector2(x + cw / 2 - gw / 2, gh / 2 - (top + ch / 2)), new Vector2(cw, ch), shown, info, 0, true, null,
                        onClick: info == null ? null : () => CapOpenReader(info, view));
                    if (n > 1) CapText(grid, x, top + ch, cw, under, $"x{n}", TextRole.Caption, T.TextSoft, TextAnchor.MiddleCenter);
                    for (int c = 0; c < n; c++) DebugCapsulePinCodes.Add(code);
                    CapsuleRows.Add($"pincard {part} {code} x{n}");
                }
                y += (cards.Count + cols - 1) / cols * (ch + under + gap);
            }
            Section($"MAIN DECK · {pin.List.Main.Count}", main, "main");
            if (extra.Count > 0) Section($"EXTRA DECK · {pin.List.Extra.Count}", extra, "extra");
            CapsuleRows.Add($"pin | {pin.Box} | tape {pin.Level} | capsule {pin.Counter} | main {pin.List.Main.Count} | extra {pin.List.Extra.Count} | framed {(framed ? "yes" : "no")} | card {cw:0}");
            // Under the list: back to the wall; framing it from here when it's the one a frame would hang.
            if (framed)
            {
                var (_, trimName) = CapTrim(fl);
                CapText(_capBody, 40, 800, 900, 64, $"Framed in {trimName}: Tape {fl}. It hangs for good.", TextRole.Body, T.Gold);
            }
            else if (CapsulePlay.Frameable(p, pin.Box) == pin.Level)
            {
                string box = pin.Box;
                bool armed = _capArmed == "frame:" + box;
                bool afford = p.Dp >= data.Rules.Frame;
                CapButton(_capBody, 40, 800, 620, 64, armed ? $"Sure? Click again: {data.Rules.Frame:N0} DP" : $"Frame this list: {data.Rules.Frame:N0} DP", "frame:" + box,
                    () => FrameClicked(box), primary: true, enabled: afford, role: TextRole.Subhead);
                if (armed) _capStatus.text = GusSays(CapLine("r6", box, fallback: "That one needs a frame. Hold still while I find the nail."));
                else if (!afford) _capStatus.text = $"A frame costs {data.Rules.Frame:N0} DP; you have {p.Dp:N0}.";
            }
            CapButton(_capBody, 1460, 800, 420, 64, "Back to the wall", "wall:back", CapWallBack, role: TextRole.Subhead);
        }

        /// <summary>A list's cards, one entry a kind with its count, in the list's order.</summary>
        private static List<(uint code, int n)> Grouped(List<uint> list)
        {
            var order = new List<uint>();
            var counts = new Dictionary<uint, int>();
            foreach (var c in list)
            {
                if (!counts.ContainsKey(c)) { counts[c] = 0; order.Add(c); }
                counts[c]++;
            }
            return order.Select(c => (c, counts[c])).ToList();
        }

        // ---- A pinned card's details (read only) -------------------------------------------------------------------------------

        /// <summary>
        /// A pinned card read: the card detail over the dimmed list, reading only (no add, favourite, find or trade: nothing here
        /// writes). Closed by its Close, a click on the dim, B or Escape (CapsuleBack); the frame goes back to the card.
        /// </summary>
        private void CapOpenReader(CardInfo info, CardView? from)
        {
            if (_capRoot == null) return;
            CapCloseReader();
            _capReaderFrom = from != null ? (RectTransform)from.transform : null;
            var root = Ui.Stretched("CapsuleReader", _capRoot, Vector2.zero, Vector2.one);
            _capReader = root;
            var dim = Ui.Image(root, new Color(0, 0, 0, 0.82f));
            Ui.Clickable((RectTransform)dim.transform, () => CapCloseReader());
            var panel = Ui.Placed("Panel", root, new Vector2(0, -20), new Vector2(1560, 820));
            Ui.Image(panel, new Color(0, 0, 0, 0.001f)); // (a click on the panel's empty parts doesn't close it)
            var inner = Ui.Stretched("Detail", panel, Vector2.zero, Vector2.one);
            var detail = new CardDetail(inner, reading: true);
            detail.Show(info);
            Canvas.ForceUpdateCanvases();
            detail.Layout();
            var close = Ui.BoxButton(root, 1660, 30, 220, 56, "Close", () => CapCloseReader(), TextRole.Label);
            root.SetAsLastSibling();
            CapsuleRows.Add($"reader | {info.Code}");
            PadFocusSoon((RectTransform)close.transform);
        }

        /// <summary>The card details closed (true when they were open): the frame back on the card read.</summary>
        private bool CapCloseReader()
        {
            if (_capReader == null) return false;
            var gone = _capReader;
            _capReader = null;
            gone.gameObject.SetActive(false);
            Destroy(gone.gameObject);
            CapsuleRows.RemoveAll(r => r.StartsWith("reader |", StringComparison.Ordinal));
            var back = _capReaderFrom;
            _capReaderFrom = null;
            if (back != null && back.gameObject.activeInHierarchy) PadFocusSoon(back);
            return true;
        }

        // ---- The end card's keepsake lines -------------------------------------------------------------------------------------

        /// <summary>The end card's frame line, under the arc lines: a fresh pin and what a frame would cost, the framed list kept up, or the frame that hangs.</summary>
        private void CapEndWallLines(CapsuleDuelResult r, string box, List<string> lines)
        {
            if (!r.Over || !r.Pinned) return;
            var p = CapProfile;
            if (r.KeptFramed)
                lines.Add($"Your framed Tape {p.Capsule.Frames.GetValueOrDefault(box)} list stays up on Gus's wall. This 5-0 counts on the Log.");
            else if (CapsulePlay.Frameable(p, box) is int level)
                lines.Add($"Your list is on Gus's wall. A frame hangs it for good: {CapData.Rules.Frame:N0} DP for Tape {level}, once a box.");
            else if (p.Capsule.Frames.TryGetValue(box, out var fl))
                lines.Add($"Your list is on Gus's wall, beside your Tape {fl} frame.");
        }

        /// <summary>The end card's "See the wall": its Continue (the scenes first), then the wall instead of the shelf.</summary>
        private void CapEndWallButton(RectTransform panel)
        {
            CapButton(panel, 620, 720, 400, 76, "See the wall", "towall", () => { _capAfterEnd = CapView.Wall; CapResultContinue(); }, role: TextRole.Heading);
        }

        /// <summary>The header's The wall and The Log while a result shows: off (a result waits for its Continue), else on.</summary>
        private void CapHeaderFor(bool result)
        {
            foreach (var b in new[] { _capWallButton, _capLogButton })
            {
                if (b == null) continue;
                b.interactable = !result;
                if (b.GetComponentInChildren<Text>() is Text t) t.color = result ? UiTheme.Current.Text.WithAlpha(0.35f) : UiTheme.Current.Text;
            }
            if (result) { CapsuleButtons.Remove("wall"); CapsuleButtons.Remove("log"); }
        }
    }
}
