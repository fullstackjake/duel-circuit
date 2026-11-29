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
    /// Find in packs over the Album (the deck editor's panel, DeckEditor.FindPacks, in the same look and words): the packs on
    /// sale with a card and the odds for it, a Buy each, then the packs not on sale yet, greyed. A buy is the shop's own
    /// (<see cref="BuyPack"/>: its confirm, its charge through Profile.Spend, its opening); the album steps aside while the
    /// pack opens and comes back with its index rebuilt and the selection kept. The album itself never spends.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private RectTransform? _findPanel, _findContent, _findViewport, _findMark;
        private uint _findCode;
        private Text? _findMessage;
        private readonly List<(PackOffer offer, RectTransform row, Button? buy)> _findRows = new List<(PackOffer, RectTransform, Button?)>();
        private int _findCursor;

        private bool FindOpen => _findPanel != null;

        private void OpenFindPanel(uint code) => BuildFindPanel(code, -1, "", null);

        private void BuildFindPanel(uint code, int cursor, string message, Color? messageColor)
        {
            var T = UiTheme.Current;
            CloseFindPanel();
            if (_shelves == null) return;
            _findCode = code;
            var offers = Offers(code);
            int own = Collection.Count(code);
            int dp = Profile.Dp;
            var onSale = offers.Where(o => o.State == OfferState.OnSale).ToList();
            var later = offers.Where(o => o.State != OfferState.OnSale).ToList();
            float RowHeight(PackOffer o) => 48 + 24 * Mathf.Clamp(o.Odds.Count, 1, 3);
            float listHeight = 0;
            if (onSale.Count > 0) listHeight += 36 + onSale.Sum(o => RowHeight(o) + 4);
            else listHeight += 96 + 4;
            if (later.Count > 0) listHeight += 40; // one line for them: no set, year or odds (spoilers)
            bool note = own >= Collection.DeckCopies;
            float listTop = note ? 176 : 132;
            float height = Mathf.Clamp(listTop + listHeight + 104, 440, 960);

            var root = Ui.Stretched("FindPacks", _root, Vector2.zero, Vector2.one);
            _findPanel = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.75f)).transform, CloseFindPanel);
            var panel = Ui.Box(root, 460, (1080 - height) / 2, 1000, height);
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            Line(panel, 28, 22, 600, 20, "FIND IN PACKS", TextRole.Caption, T.Caption);
            var name = Line(panel, 28, 42, 640, 40, NameOf(code), TextRole.Heading, T.Text, strong: true);
            Line(panel, 680, 22, 292, 20, "DUEL POINTS", TextRole.Caption, T.Caption, TextAnchor.MiddleRight);
            Typography.Counter(Line(panel, 680, 42, 292, 40, $"{dp:N0} DP", TextRole.Heading, T.Gold, TextAnchor.MiddleRight));
            Line(panel, 28, 92, 944, 26, own == 0 ? $"<color={T.BadHex}>You don't own it yet.</color>" : $"You own <b>{own}</b>.", TextRole.Body, T.TextSoft);
            if (note)
            {
                var box = Ui.Box(panel, 28, 124, 944, 44);
                Ui.Image(box, T.Inset);
                Line(box, 14, 0, 916, 44, "You keep every new version. A copy identical to 3 you have sells back for up to half the pack's price.", TextRole.Small, T.TextSoft);
            }
            Ui.Image(Ui.Box(panel, 28, listTop - 8, 944, 1), T.Divider).raycastTarget = false;
            var viewport = Ui.Box(panel, 20, listTop, 960, height - listTop - 104);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _findViewport = viewport;
            var content = Ui.Rect("List", viewport);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(960, listHeight);
            _findContent = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;

            _findRows.Clear();
            float y = 0;
            int index = 0;
            void Header(string words, int n)
            {
                Line(content, 14, y + 6, 900, 26, $"{words}  <size=14><color={T.TextDimHex}>{n}</color></size>", TextRole.Small, T.Gold, strong: true);
                y += 36;
            }
            void Row(PackOffer o)
            {
                float h = RowHeight(o);
                bool sale = o.State == OfferState.OnSale;
                var row = Ui.Box(content, 10, y, 940, h);
                row.name = sale ? "OfferRow" : "GreyRow";
                Ui.Image(row, index % 2 == 0 ? T.RowA : T.RowB);
                var set = o.Set;
                string tag = o.IsHouse ? "House Pack" : o.IsImport ? $"<color={T.ImportHex}>OCG import</color>" : $"{set.Info.Code} · {set.Year}";
                var tagColor = sale ? T.Tag(T.TextMuted) : T.TextDimHex;
                Line(row, 16, 8, 590, 28, $"{set.Info.Name}  <size=16><color={tagColor}>{tag}</color></size>", TextRole.Body, sale ? T.Text : T.TextDim);
                for (int i = 0; i < o.Odds.Count && i < 3; i++)
                {
                    var odds = o.Odds[i];
                    Line(row, 16, 38 + 24 * i, 590, 22, sale ? $"{CardFoil.ColoredName(odds.Rarity)} · {odds.Text}" : $"{Rarities.Name(odds.Rarity)} · {odds.Text}", TextRole.Small, sale ? T.TextBody : T.TextDim);
                }
                Button? buy = null;
                if (sale)
                {
                    bool afford = dp >= set.Price;
                    Typography.Counter(Line(row, 620, 0, 150, h, $"{set.Price:N0} DP", TextRole.Body, afford ? T.Gold : T.Bad, TextAnchor.MiddleRight));
                    var offer = o;
                    buy = Ui.BoxButton(row, 790, (h - 40) / 2, 130, 40, "Buy", () => BuyFromPanel(offer), TextRole.Label);
                    if (!afford)
                    {
                        buy.interactable = false;
                        buy.GetComponentInChildren<Text>().color = T.Text.WithAlpha(0.4f);
                        var tip = buy.gameObject.AddComponent<TipOnHover>();
                        tip.Title = "Buy";
                        tip.Body = $"Not enough DP: this pack costs {set.Price:N0} DP, you have {dp:N0}.";
                    }
                }
                else
                    Line(row, 600, 0, 320, h, o.State == OfferState.Locked ? $"<color={T.WarnHex}>Arrives at level {o.OpensAtLevel}</color>" : $"On sale from {o.OnSaleFrom}",
                        TextRole.Small, T.TextDim, TextAnchor.MiddleRight);
                int at = _findRows.Count;
                Ui.Clickable(row, () => MoveFindCursor(at, scroll: false), style: HoverStyle.Row);
                _findRows.Add((o, row, buy));
                y += h + 4;
                index++;
            }
            if (onSale.Count > 0)
            {
                Header("ON SALE NOW", onSale.Count);
                foreach (var o in onSale) Row(o);
            }
            else
            {
                var empty = Ui.Box(content, 10, y, 940, 96);
                Ui.Text(Ui.Box(empty, 0, 18, 940, 30), "No pack on sale has this card.", TextRole.Body, T.TextSoft);
                Ui.Text(Ui.Box(empty, 0, 52, 940, 24), "New packs arrive as you level up. The Card Trader may have it too.", TextRole.Small, T.TextFaint);
                y += 100;
            }
            if (later.Count > 0)
            {
                var line = Line(content, 14, y + 6, 900, 28, LaterLine, TextRole.Small, T.TextDim);
                line.name = "LaterLine";
                y += 40;
            }
            _findMessage = Line(panel, 28, height - 96, 944, 24, message, TextRole.Small, messageColor ?? T.TextSoft);
            Line(panel, 28, height - 54, 380, 22, "Up/Down choose · Enter buy · Esc close", TextRole.Caption, T.TextDim);
            Ui.BoxButton(panel, 445, height - 64, 110, 44, "Close", CloseFindPanel, TextRole.Label);
            root.SetAsLastSibling();
            _findMark = null;
            Canvas.ForceUpdateCanvases();
            if (_findRows.Count > 0)
            {
                int start = cursor >= 0 && cursor < _findRows.Count ? cursor : Math.Max(0, _findRows.FindIndex(r => r.offer.State == OfferState.OnSale));
                MoveFindCursor(start, scroll: true);
            }
        }

        private void CloseFindPanel()
        {
            if (_findPanel != null) Destroy(_findPanel.gameObject);
            _findPanel = _findContent = _findViewport = _findMark = null;
            _findMessage = null;
            _findRows.Clear();
        }

        private void MoveFindCursor(int at, bool scroll)
        {
            if (_findContent == null || at < 0 || at >= _findRows.Count) return;
            var T = UiTheme.Current;
            _findCursor = at;
            for (int i = 0; i < _findRows.Count; i++)
            {
                if (_findRows[i].buy is not Button b || !b.interactable) continue;
                b.targetGraphic.color = i == at ? T.Primary : T.Button;
                b.GetComponentInChildren<Text>().color = i == at ? T.OnAccent : T.Text;
            }
            var row = _findRows[at].row;
            ArrowNav.Mark(ref _findMark, _findContent, row, 2);
            if (!scroll || _findViewport == null) return;
            float top = -row.anchoredPosition.y, bottom = top + row.sizeDelta.y, view = _findViewport.rect.height;
            float y = _findContent.anchoredPosition.y;
            if (top - 36 < y) y = top - 36;
            else if (bottom > y + view) y = bottom - view;
            _findContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _findContent.sizeDelta.y - view)));
        }

        private void FindKeys(bool up, bool down, bool pageUp, bool pageDown, bool enter, bool close)
        {
            if (close) { CloseFindPanel(); return; }
            if (_findRows.Count == 0) return;
            int to = _findCursor + (down ? 1 : 0) - (up ? 1 : 0) + (pageDown ? 5 : 0) - (pageUp ? 5 : 0);
            if (to != _findCursor) MoveFindCursor(Mathf.Clamp(to, 0, _findRows.Count - 1), scroll: true);
            if (!enter) return;
            var o = _findRows[_findCursor].offer;
            if (o.State == OfferState.OnSale) BuyFromPanel(o);
            else FindMessage(o.State == OfferState.Locked ? $"Not on sale yet: it arrives at level {o.OpensAtLevel}." : $"Not on sale yet: it goes on sale in {o.OnSaleFrom}.", UiTheme.Current.TextSoft);
        }

        private void FindMessage(string text, Color color)
        {
            if (_findMessage == null) return;
            _findMessage.text = text;
            _findMessage.color = color;
            _findMessage.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_findMessage, UiTheme.Floor);
        }

        /// <summary>
        /// Buy: short of DP, the message says so; else the album steps aside and the shop takes over (its confirm, its charge,
        /// its opening). After its Done the album shows again, its index rebuilt (the collection grew), the panel back up.
        /// </summary>
        private void BuyFromPanel(PackOffer offer)
        {
            var T = UiTheme.Current;
            if (BuyPack == null || Buying) return;
            int dp = Profile.Dp;
            var set = offer.Set;
            if (dp < set.Price)
            {
                FindMessage($"Not enough DP: a pack costs {set.Price:N0} DP, you have {dp:N0}. Win campaign duels for more.", T.Bad);
                return;
            }
            uint code = _findCode;
            int before = Collection.Count(code), cursor = _findCursor;
            Buying = true;
            ClearStatus();
            _root.gameObject.SetActive(false);
            BuyPack(set, () =>
            {
                Buying = false;
                _root.gameObject.SetActive(true);
                _root.SetAsLastSibling();
                int after = Collection.Count(code);
                bool bought = Profile.Dp < dp || after != before;
                Rebuild();
                ShowTab(_tab);
                var message = !bought ? "" : after > before ? $"You pulled {NameOf(code)}! You own {after} now." : $"No {NameOf(code)} this time. You own {after}.";
                BuildFindPanel(code, cursor, message, after > before ? T.Good : T.TextSoft);
                _buyDoneFrame = Time.frameCount;
            });
        }

        /// <summary>The frame the shop handed back (its Esc or B was its Done, not the panel's).</summary>
        private int _buyDoneFrame = -10;

        // ---- For checks ---------------------------------------------------------------------------------------------

        public bool DebugFindOpen => FindOpen;
        public List<string> DebugFindRows => _findRows.Select(r => string.Join(" | ", r.row.GetComponentsInChildren<Text>()
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0))).ToList();
        public void DebugCloseFind() => CloseFindPanel();
        /// <summary>For checks: Buy on the first row on sale (as its button: the shop's question comes up). False when none.</summary>
        public bool DebugFindBuy()
        {
            var row = _findRows.FirstOrDefault(r => r.offer.State == OfferState.OnSale && r.buy != null && r.buy.interactable);
            if (row.row == null) return false;
            BuyFromPanel(row.offer);
            return true;
        }
        public PackSet? DebugFindFirstSale => _findRows.FirstOrDefault(r => r.offer.State == OfferState.OnSale).offer?.Set;
        public string DebugFindText => _findPanel == null ? "" : string.Join("\n", _findPanel.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
        /// <summary>For checks: a card's offers as (on sale, set name), from this build's shelves.</summary>
        public List<(bool onSale, string set)> DebugOffers(uint code) => Offers(code).Select(o => (o.State == OfferState.OnSale, o.Set.Info.Name)).ToList();
    }
}
