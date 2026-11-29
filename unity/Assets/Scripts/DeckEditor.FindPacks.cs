using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Find in packs (docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md, JAK-37; EDITOR-BUNDLE-UI-2026-11-28.md section 5), campaign
    /// only: for a card, owned or not, the packs the shop has on sale with it, each rarity it comes at and the odds for that
    /// card, the price and a Buy button; then the packs not on sale yet, greyed. Buying hands the pack to the shop
    /// (<see cref="BuyPackFromEditor"/>: its confirm, its charge, its opening over the editor); Done comes back here with the
    /// collection grown. From the left column's button, the reading view's, or P.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>Campaign only: the packs that contain a base card (null in free play: no Find in packs).</summary>
        public Func<uint, IReadOnlyList<PackOffer>>? PacksWithCard;
        /// <summary>Campaign only: buy one pack and show its opening over the editor; the callback runs after Done (the
        /// collection has changed, so the editor refreshes ownership and its open panel).</summary>
        public Action<PackSet, Action>? BuyPackFromEditor;
        /// <summary>Campaign only: your DP (the panel's balance and which Buy buttons are on).</summary>
        public Func<int>? DuelPoints;

        /// <summary>Find in packs is offered: a campaign opening with the shop's packs to look in.</summary>
        private bool FindOffered => OwnedCards != null && PacksWithCard != null && (IsOwnCollection?.Invoke(OwnedCards) ?? true);

        /// <summary>Campaign: whether a collection is the profile's own (Find in packs is off for a borrowed one: a loaner's, a partner edit's).</summary>
        public Func<Collection, bool>? IsOwnCollection;

        /// <summary>A pack bought here is on the shop's canvas (its confirm or opening): the editor's keys wait.</summary>
        private bool _buying;
        /// <summary>The frame the shop handed back (the Esc or B that was its Done must not also close the panel).</summary>
        private int _buyDoneFrame = -10;
        private bool BuyingLately => _buying || Time.frameCount - _buyDoneFrame <= 1;

        private RectTransform? _findPanel, _findContent, _findViewport, _findMark, _findBox;
        /// <summary>
        /// The panel's arrows, Enter and the controller's d-pad and A (ArrowNav): while it's in front the d-pad drives its own
        /// cursor (rows, the Card Trader's row) and never jumps the pad's pointer, so it can't land on the dim around it.
        /// </summary>
        private readonly ArrowNav _findNav = new ArrowNav();
        private CardInfo? _findCard;
        private Text? _findMessage;
        private readonly List<(PackOffer offer, RectTransform row, Button? buy)> _findRows = new List<(PackOffer, RectTransform, Button?)>();
        private int _findCursor, _findBuiltFrame = -10;

        private void BuildFindButton()
        {
            // Row 3 (KEEP-COPIES-UI 1.2): Find in packs 136 wide, then Copies (DeckEditor.Copies), then the Ban Pass pair.
            _findButton = Button(20, 640, 136, 34, "Find in packs", () =>
            {
                if (_selected != null) OpenFindPacks(_selected);
            });
            var tip = _findButton.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Find in packs";
            tip.Body = "The packs on sale with this card, and your odds of pulling it. (P)";
        }

        /// <summary>Shown in the campaign only (one layout for both modes: the row is empty in free play).</summary>
        private void ShowFindButton()
        {
            if (_findButton != null) _findButton.gameObject.SetActive(FindOffered);
        }

        /// <summary>P: the panel for the reading view's card, else the selected one; with none, the status says to pick one.</summary>
        private void KeyFindPacks()
        {
            var card = _reading != null ? _readingInfo : _selected;
            if (card == null) { SetStatus("Pick a card first, then press P."); return; }
            OpenFindPacks(card);
        }

        private void OpenFindPacks(CardInfo info) => BuildFindPanel(info, -1, "", null);

        /// <summary>The panel rebuilt for its card, the cursor where it was (on the Card Trader row, or a pack row), with a message.</summary>
        private void RebuildFindPanel(CardInfo info, int cursor, bool onTrader, string message, Color? messageColor)
        {
            BuildFindPanel(info, cursor, message, messageColor);
            if (onTrader && _traderRow != null) MoveTraderCursor();
        }

        /// <summary>
        /// The panel, sized to its list (width 1000 at x 460, 440 to 960 tall, centred), over the editor and the reading view.
        /// <paramref name="cursor"/>: the row to keep the cursor on (-1: the first on-sale row, else the first).
        /// </summary>
        private void BuildFindPanel(CardInfo info, int cursor, string message, Color? messageColor)
        {
            var T = UiTheme.Current;
            CloseFindPanel();
            if (!FindOffered) return;
            _findCard = info;
            var key = Banlist.BaseCode(info.Code, _cards);
            var offers = PacksWithCard!(key) ?? new List<PackOffer>();
            int own = OwnedCards?.Count(key) ?? 0;
            // The own line counts as the Card Trader does (desk copies too), so it agrees with its row and a trade's words.
            int owned = OwnedCards?.Owned(key) ?? 0;
            int dp = DuelPoints?.Invoke() ?? 0;
            var onSale = offers.Where(o => o.State == OfferState.OnSale).ToList();
            var later = offers.Where(o => o.State != OfferState.OnSale).ToList();
            float RowHeight(PackOffer o) => 48 + 24 * Mathf.Clamp(o.Odds.Count, 1, 3);
            float listHeight = 0;
            if (onSale.Count > 0) listHeight += 36 + onSale.Sum(o => RowHeight(o) + 4);
            else listHeight += 96 + 4;
            if (later.Count > 0) listHeight += 36 + later.Sum(o => RowHeight(o) + 4);
            bool note = own >= Collection.DeckCopies;
            // The Card Trader row (DeckEditor.FindTrader), above the packs, while you have a Card Token.
            bool trader = TraderOffered;
            float traderTop = note ? 176 : 132;
            float listTop = traderTop + (trader ? TraderRowHeight + 12 : 0);
            float height = Mathf.Clamp(listTop + listHeight + 104, 440, 960);

            var root = Ui.Stretched("FindPacks", _root, Vector2.zero, Vector2.one);
            _findPanel = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.75f)).transform, CloseFindPanel);
            var panel = Box(root, 460, (1080 - height) / 2, 1000, height);
            _findBox = panel;
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            Ui.Text(Box(panel, 28, 22, 600, 20), "FIND IN PACKS", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            var name = Ui.Text(Box(panel, 28, 42, 640, 40), info.Name, TextRole.Heading, T.Text, TextAnchor.MiddleLeft);
            Typography.Strong(name);
            Ui.OneLine(name, 16);
            Ui.Text(Box(panel, 680, 22, 292, 20), "DUEL POINTS", TextRole.Caption, T.Caption, TextAnchor.MiddleRight);
            Typography.Counter(Ui.Text(Box(panel, 680, 42, 292, 40), $"{dp:N0} DP", TextRole.Heading, T.Gold, TextAnchor.MiddleRight));
            var ownLine = Ui.Text(Box(panel, 28, 92, 944, 26), FindTraderRow.OwnLine(owned, owned - own), TextRole.Body, T.TextSoft, TextAnchor.MiddleLeft);
            ownLine.name = "OwnLine";
            ownLine.supportRichText = true;
            if (note)
            {
                var box = Box(panel, 28, 124, 944, 44);
                Ui.Image(box, T.Inset);
                Ui.Text(Box(box, 14, 0, 916, 44), "You keep every new version. A copy identical to 3 you have sells back for up to half the pack's price.",
                    TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            }
            if (trader) BuildTraderRow(panel, traderTop, key);
            Ui.Image(Box(panel, 28, listTop - 8, 944, 1), T.Divider).raycastTarget = false;
            var viewport = Box(panel, 20, listTop, 960, height - listTop - 104);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // theme: kept, an invisible raycast catcher for scrolling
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
                var text = Ui.Text(Box(Box(content, 10, y, 940, 32), 4, 6, 900, 26), $"{words}  <size=14><color={T.TextDimHex}>{n}</color></size>", TextRole.Small, T.Gold, TextAnchor.MiddleLeft);
                Typography.Strong(text);
                text.supportRichText = true;
                text.raycastTarget = false;
                y += 36;
            }
            void Row(PackOffer o)
            {
                float h = RowHeight(o);
                bool sale = o.State == OfferState.OnSale;
                var row = Box(content, 10, y, 940, h);
                row.name = sale ? "OfferRow" : "GreyRow";
                Ui.Image(row, index % 2 == 0 ? T.RowA : T.RowB);
                var set = o.Set;
                string tag = o.IsHouse ? "House Pack" : o.IsImport ? $"<color={T.ImportHex}>OCG import</color>" : $"{set.Info.Code} · {set.Year}";
                var tagColor = sale ? T.Tag(T.TextMuted) : T.TextDimHex;
                var title = Ui.Text(Box(row, 16, 8, 590, 28), $"{set.Info.Name}  <size=16><color={tagColor}>{tag}</color></size>", TextRole.Body, sale ? T.Text : T.TextDim, TextAnchor.MiddleLeft);
                title.supportRichText = true;
                Ui.OneLine(title, 16);
                title.raycastTarget = false;
                for (int i = 0; i < o.Odds.Count && i < 3; i++)
                {
                    var odds = o.Odds[i];
                    var line = Ui.Text(Box(row, 16, 38 + 24 * i, 590, 22), sale ? $"{CardFoil.ColoredName(odds.Rarity)} · {odds.Text}" : $"{Rarities.Name(odds.Rarity)} · {odds.Text}",
                        TextRole.Small, sale ? T.TextBody : T.TextDim, TextAnchor.MiddleLeft);
                    line.supportRichText = true;
                    line.raycastTarget = false;
                }
                Button? buy = null;
                if (sale)
                {
                    bool afford = dp >= set.Price;
                    Typography.Counter(Ui.Text(Box(row, 620, 0, 150, h), $"{set.Price:N0} DP", TextRole.Body, afford ? T.Gold : T.Bad, TextAnchor.MiddleRight)).raycastTarget = false;
                    var offer = o;
                    buy = Button(790, (h - 40) / 2, 130, 40, "Buy", () => BuyFromPanel(offer), row);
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
                {
                    var right = Ui.Text(Box(row, 600, 0, 320, h), o.State == OfferState.Locked ? $"<color={T.WarnHex}>Arrives at level {o.OpensAtLevel}</color>" : $"On sale from {o.OnSaleFrom}",
                        TextRole.Small, T.TextDim, TextAnchor.MiddleRight);
                    right.supportRichText = true;
                    right.raycastTarget = false;
                }
                int at = _findRows.Count;
                // (A pointer resting where the panel was just built isn't a hover: the cursor keeps its row after a buy.)
                Ui.Clickable(row, () => MoveFindCursor(at, scroll: false), hover: () => { if (Time.frameCount - _findBuiltFrame > 2) MoveFindCursor(at, scroll: false); }, style: HoverStyle.Row);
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
                var empty = Box(content, 10, y, 940, 96);
                Ui.Text(Box(empty, 0, 18, 940, 30), "No pack on sale has this card.", TextRole.Body, T.TextSoft).raycastTarget = false;
                Ui.Text(Box(empty, 0, 52, 940, 24), "New packs arrive as you level up. The Card Trader may have it too.", TextRole.Small, T.TextFaint).raycastTarget = false;
                y += 100;
            }
            if (later.Count > 0)
            {
                Header("NOT ON SALE YET", later.Count);
                foreach (var o in later) Row(o);
            }
            _findMessage = Ui.Text(Box(panel, 28, height - 96, 944, 24), message, TextRole.Small, messageColor ?? T.TextSoft);
            Ui.OneLine(_findMessage, 16);
            Ui.Text(Box(panel, 28, height - 54, 400, 22), trader ? "Up/Down choose · Enter buy · T trade · Esc close" : "Up/Down choose · Enter buy · Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft);
            Button(445, height - 64, 110, 44, "Close", CloseFindPanel, panel);
            root.SetAsLastSibling();
            _findMark = null;
            _findBuiltFrame = Time.frameCount;
            Canvas.ForceUpdateCanvases();
            if (_findRows.Count > 0)
            {
                int start = cursor >= 0 && cursor < _findRows.Count ? cursor : Math.Max(0, _findRows.FindIndex(r => r.offer.State == OfferState.OnSale));
                MoveFindCursor(start, scroll: true);
            }
            else if (_traderRow != null) MoveTraderCursor(); // no pack has it: the Trader's row is the only stop
        }

        private void CloseFindPanel()
        {
            _tradeConfirm.Close();
            _trader = null;
            _traderRow = null;
            _traderButton = null;
            _findOnTrader = false;
            if (_findPanel != null) Destroy(_findPanel.gameObject);
            _findPanel = null;
            _findContent = null;
            _findViewport = null;
            _findBox = null;
            _findMark = null;
            _findMessage = null;
            _findRows.Clear();
        }

        /// <summary>The cursor on a row: its frame, and its Buy is the red one (what Enter buys).</summary>
        private void MoveFindCursor(int at, bool scroll)
        {
            if (_findContent == null || at < 0 || at >= _findRows.Count) return;
            var T = UiTheme.Current;
            _findCursor = at;
            _findOnTrader = false;
            PaintTraderButton();
            for (int i = 0; i < _findRows.Count; i++)
            {
                if (_findRows[i].buy is not Button b || !b.interactable) continue;
                b.targetGraphic.color = i == at ? T.Primary : T.Button;
                b.GetComponentInChildren<Text>().color = i == at ? T.OnAccent : T.Text;
            }
            var row = _findRows[at].row;
            ArrowNav.Mark(ref _findMark, _findContent, row, 2);
            // A greyed row under the cursor: its words a step lighter, so they keep their contrast under the frame.
            for (int i = 0; i < _findRows.Count; i++)
            {
                if (_findRows[i].offer.State == OfferState.OnSale) continue;
                foreach (var t in _findRows[i].row.GetComponentsInChildren<Text>()) t.color = i == at ? T.TextQuiet : T.TextDim;
            }
            if (!scroll || _findViewport == null) return;
            float top = -row.anchoredPosition.y, bottom = top + row.sizeDelta.y, view = _findViewport.rect.height;
            float y = _findContent.anchoredPosition.y;
            if (top - 36 < y) y = top - 36; // its section's header too, when it's the first
            else if (bottom > y + view) y = bottom - view;
            _findContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _findContent.sizeDelta.y - view)));
        }

        /// <summary>The panel's keys: Up, Down and Enter from ArrowNav (the keyboard and the d-pad, A while it drives), the rest as read.</summary>
        private NavKeys FindNav(NavKeys k)
        {
            if (_findPanel == null || _findBox == null) return k;
            var arrows = _findNav.Read(_findPanel, _findBox);
            k.Up = arrows.Move.y < 0;
            k.Down = arrows.Move.y > 0;
            k.Enter = arrows.Enter;
            return k;
        }

        private void FindPanelKeys(NavKeys k)
        {
            if (k.Esc || k.P) { CloseFindPanel(); return; }
            // T: the Card Trader's trade (its question), from anywhere in the panel; Enter on its row does the same.
            if (k.T) { AskTrade(); return; }
            if (_findOnTrader)
            {
                if ((k.Down || k.PageDown) && _findRows.Count > 0) MoveFindCursor(0, scroll: true);
                else if (k.Enter) AskTrade();
                return;
            }
            if (_findRows.Count == 0) return;
            // Up from the first row: the Card Trader's row above the packs.
            if ((k.Up || k.PageUp) && _findCursor == 0 && _traderRow != null) { MoveTraderCursor(); return; }
            int to = _findCursor + (k.Down ? 1 : 0) - (k.Up ? 1 : 0) + (k.PageDown ? 5 : 0) - (k.PageUp ? 5 : 0);
            if (to != _findCursor) MoveFindCursor(Mathf.Clamp(to, 0, _findRows.Count - 1), scroll: true);
            if (!k.Enter) return;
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
            Ui.OneLine(_findMessage, 16);
        }

        /// <summary>
        /// Buy: short of DP, the message line says so (no confirm); else the shop takes over (its confirm, the charge, the
        /// opening over the editor). When it's done the editor's ownership and the panel refresh, the cursor on the same row,
        /// and the message compares the card's copies before and after.
        /// </summary>
        private void BuyFromPanel(PackOffer offer)
        {
            var T = UiTheme.Current;
            if (_findCard == null || BuyPackFromEditor == null || _buying) return;
            int dp = DuelPoints?.Invoke() ?? 0;
            var set = offer.Set;
            if (dp < set.Price)
            {
                FindMessage($"Not enough DP: a pack costs {set.Price:N0} DP, you have {dp:N0}. Win campaign duels for more.", T.Bad);
                return;
            }
            var card = _findCard;
            var key = Banlist.BaseCode(card.Code, _cards);
            int before = OwnedCards?.Owned(key) ?? 0, cursor = _findCursor;
            _buying = true;
            BuyPackFromEditor(set, () =>
            {
                _buying = false;
                if (!IsOpen) return;
                int after = OwnedCards?.Owned(key) ?? 0;
                bool bought = (DuelPoints?.Invoke() ?? 0) < dp || after != before;
                // The collection grew: the grids, the detail, the results' counts and the reading view under the panel.
                _recipes = null;
                RunSearch();
                RefreshDeck();
                if (_reading != null && _readingInfo != null) ShowReading(_readingInfo, keepTab: true);
                var message = !bought ? "" : after > before ? $"You pulled {card.Name}! You own {after} now." : $"No {card.Name} this time. You own {after}.";
                BuildFindPanel(card, cursor, message, after > before ? T.Good : T.TextSoft);
                _buyDoneFrame = Time.frameCount; // the shop's Done, Esc or B isn't also the panel's (DeckEditor.Keys)
            });
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: Find in packs on the selected card (as the left column's button; false when it isn't offered or no card is picked).</summary>
        public bool DebugOpenFindPacks()
        {
            if (!FindOffered || _selected == null) return false;
            OpenFindPacks(_selected);
            return _findPanel != null;
        }
        public bool DebugFindPacksOpen => _findPanel != null;
        /// <summary>For checks: each row's words without markup (name line, odds lines, price or why it's greyed), top to bottom.</summary>
        public List<string> DebugFindPacksRows => _findRows.Select(r => string.Join(" | ", r.row.GetComponentsInChildren<Text>()
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0))).ToList();
        /// <summary>For checks: the panel's own line and message line ("" when shut).</summary>
        public string DebugFindPacksText => _findPanel == null ? "" : string.Join("\n", _findPanel.GetComponentsInChildren<Text>()
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
        public string DebugFindPacksMessage => _findMessage?.text ?? "";
        /// <summary>For checks: the sets of the panel's rows, top to bottom.</summary>
        public List<PackOffer> DebugFindPacksOffers => _findRows.Select(r => r.offer).ToList();
        /// <summary>For checks: the centre on screen of a row's Buy button (null when it has none).</summary>
        public Vector2? DebugFindBuyOnScreen(int row) => row >= 0 && row < _findRows.Count && _findRows[row].buy is Button b ? OnScreen(b.transform) : (Vector2?)null;
        /// <summary>For checks: the left column's Find in packs button is showing, and where it is.</summary>
        public (bool shown, bool on, Vector2 at) DebugFindButton => _findButton == null ? (false, false, Vector2.zero)
            : (_findButton.gameObject.activeInHierarchy, _findButton.interactable, OnScreen(_findButton.transform));
        /// <summary>For checks: a row's Buy, as a click on it does (the shop's confirm comes up).</summary>
        public void DebugFindPacksBuy(int row) { if (row >= 0 && row < _findRows.Count && _findRows[row].buy is Button b && b.interactable) BuyFromPanel(_findRows[row].offer); }
        /// <summary>For checks: the pack row under the panel's keyboard cursor (-1 when shut; see DebugFindOnTrader for the Trader's row).</summary>
        public int DebugFindCursor => _findPanel == null ? -1 : _findCursor;
        /// <summary>For checks: the block under the card on the left (copies, ownership, legality), without markup.</summary>
        public string DebugDetailText => System.Text.RegularExpressions.Regex.Replace(_detail.text, "<.*?>", "");
        /// <summary>For checks: a pack bought here is on the shop's canvas.</summary>
        public bool DebugBuying => _buying;
        /// <summary>For checks: the reading view's buttons' labels (active ones).</summary>
        public List<string> DebugReadingButtons => _reading == null ? new List<string>()
            : _reading.GetComponentsInChildren<Button>().Select(b => b.GetComponentInChildren<Text>()?.text ?? "").ToList();
    }
}
