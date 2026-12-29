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
    /// Find in packs, one panel for the deck editor and the Album (JAK-43; EDITOR-BUNDLE-UI section 5, EDITOR-TOKENS-SPEC): a
    /// card's packs on sale with each rarity's odds, the price and a Buy each, then the packs not on sale yet; the Card
    /// Trader's row above the packs while you have a Card Token. The editor lists the later packs greyed; the Album, which
    /// never names a set the shop hasn't reached, shows one spoiler-safe line instead (<see cref="Spec.LaterLine"/>).
    /// The panel owns its look, rows, cursor, keys, message line and the Trader's question; each screen owns what a buy and
    /// a trade do (its <see cref="Spec"/>), and rebuilds the panel after one.
    /// </summary>
    internal sealed class FindPacksPanel
    {
        /// <summary>What a screen hands the panel: the card, its offers and counts, and what Buy, the trade and Close do.</summary>
        public sealed class Spec
        {
            public RectTransform Parent = null!;
            public string CardName = "";
            public IReadOnlyList<PackOffer> Offers = Array.Empty<PackOffer>();
            /// <summary>Copies held now (not at the desk), and owned as the Trader counts (desk copies too).</summary>
            public int Own, Owned;
            public int Dp;
            /// <summary>A pack's price today as the shop quotes it (Gus's Pick); null: the set's own price.</summary>
            public Func<PackSet, int>? Price;
            /// <summary>Non-null: the later packs as this one line (no set, year or odds); null: each as a greyed row.</summary>
            public string? LaterLine;
            /// <summary>Pointing at a row moves the cursor there (the editor's); else only a click does.</summary>
            public bool HoverMoves;
            /// <summary>The Card Trader's row: shown with at least one token; its cost and why it won't trade (null: it will).</summary>
            public bool Trader;
            public int Tokens, TraderCost;
            public Func<string?> TraderBlocked = () => null;
            /// <summary>A buy (the row's offer) and the trade (the cursor row to come back to), each the screen's own.</summary>
            public Action<PackOffer> Buy = _ => { };
            public Action<int> Trade = _ => { };
            /// <summary>The player closes the panel (Esc, Close, the dim): the screen's close.</summary>
            public Action Close = () => { };
            /// <summary>A buy or a trade is running (the shop has the screen): the panel's keys and question wait.</summary>
            public Func<bool> Busy = () => false;
        }

        public const string NoPackLine = "No pack on sale has this card.";
        public const string Hint = "Up/Down choose · Enter buy · Esc close";
        public const string HintTrade = "Up/Down choose · Enter buy · T trade · Esc close";
        public const string HintOnTrader = "Up/Down choose · Enter or T trade · Esc close";

        private Spec _spec = null!;
        private RectTransform? _root, _box, _content, _viewport, _mark;
        private Text? _message, _hint;
        private FindTraderRow? _trader;
        private readonly List<(PackOffer offer, RectTransform row, Button? buy)> _rows = new List<(PackOffer, RectTransform, Button?)>();
        private int _cursor, _builtFrame = -10;
        private bool _onTrader;
        private readonly ArrowNav _nav = new ArrowNav();
        /// <summary>"Trade N Card Tokens for X?" (the Trader's KeyConfirm): Enter trades, Esc cancels.</summary>
        public readonly KeyConfirm Confirm = new KeyConfirm();

        public bool IsOpen => _root != null;
        public int Cursor => _cursor;
        public bool OnTrader => _root != null && _onTrader;
        public bool HasTrader => _trader != null;
        public RectTransform? Root => _root;
        /// <summary>The cursor's frame (ArrowNav.Mark's), null while none: the Album hides it under its menu (JAK-109).</summary>
        public RectTransform? Mark => _mark;
        private Button? _closeButton;

        /// <summary>
        /// Where the Highlight frame starts (C4c, the deck editor's Find in packs): the cursor row's Buy, else the first Buy that
        /// buys, else Close. Null when shut.
        /// </summary>
        public RectTransform? PadStart()
        {
            if (_root == null) return null;
            if (!_onTrader && _cursor >= 0 && _cursor < _rows.Count && _rows[_cursor].buy is Button mine && mine != null && mine.interactable) return (RectTransform)mine.transform;
            foreach (var r in _rows)
                if (r.buy is Button b && b != null && b.interactable) return (RectTransform)b.transform;
            return _closeButton != null ? (RectTransform)_closeButton.transform : null;
        }

        /// <summary>The pack row a thing is on (its index), or -1 (the Trader's row, the header, Close, nothing).</summary>
        public int RowOf(RectTransform? rt)
        {
            if (rt == null) return -1;
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].row != null && rt.IsChildOf(_rows[i].row)) return i;
            return -1;
        }

        // ---- Building ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The panel, sized to its list (width 1000 at x 460, 440 to 960 tall, centred) over the screen. <paramref name="cursor"/>:
        /// the pack row to keep the cursor on (-1: the first on sale); <paramref name="onTrader"/>: the Trader's row instead.
        /// </summary>
        public void Build(Spec spec, int cursor = -1, bool onTrader = false, string message = "", Color? messageColor = null)
        {
            var T = UiTheme.Current;
            Close();
            _spec = spec;
            var onSale = spec.Offers.Where(o => o.State == OfferState.OnSale).ToList();
            var later = spec.Offers.Where(o => o.State != OfferState.OnSale).ToList();
            float RowHeight(PackOffer o) => 48 + 24 * Mathf.Clamp(o.Odds.Count, 1, 3);
            float listHeight = 0;
            if (onSale.Count > 0) listHeight += 36 + onSale.Sum(o => RowHeight(o) + 4);
            else listHeight += 96 + 4;
            if (later.Count > 0) listHeight += spec.LaterLine != null ? 40 : 36 + later.Sum(o => RowHeight(o) + 4);
            bool note = spec.Own >= Collection.DeckCopies;
            float traderTop = note ? 176 : 132;
            float listTop = traderTop + (spec.Trader ? FindTraderRow.Height + 12 : 0);
            float height = Mathf.Clamp(listTop + listHeight + 112, 440, 960);

            var root = Ui.Stretched("FindPacks", spec.Parent, Vector2.zero, Vector2.one);
            _root = root;
            // The scrim (a click on it closes): a child of its own under the panel, not the root, so the panel over its centre
            // covers it and the Highlight frame never rests on it (C4c, E.10.6 trap 5).
            var scrim = Ui.Stretched("Scrim", root, Vector2.zero, Vector2.one);
            Ui.Clickable((RectTransform)Ui.Image(scrim, T.Scrim.WithAlpha(0.75f)).transform, () => spec.Close());
            var panel = Ui.Box(root, 460, (1080 - height) / 2, 1000, height);
            _box = panel;
            Ui.Pane(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            Line(panel, 28, 22, 600, 20, "FIND IN PACKS", TextRole.Caption, T.Caption);
            Line(panel, 28, 42, 640, 40, spec.CardName, TextRole.Heading, T.Text, strong: true);
            Line(panel, 680, 22, 292, 20, "DUEL POINTS", TextRole.Caption, T.Caption, TextAnchor.MiddleRight);
            Typography.Counter(Line(panel, 680, 42, 292, 40, $"{spec.Dp:N0} DP", TextRole.Heading, T.Gold, TextAnchor.MiddleRight));
            // The own line counts as the Card Trader does (desk copies too), so it agrees with its row and a trade's words.
            Line(panel, 28, 92, 944, 26, FindTraderRow.OwnLine(spec.Owned, spec.Owned - spec.Own), TextRole.Body, T.TextSoft).name = "OwnLine";
            if (note)
            {
                var box = Ui.Box(panel, 28, 124, 944, 44);
                Ui.Image(box, T.Inset);
                Line(box, 14, 0, 916, 44, "You keep every new version. A copy identical to 3 you have sells back for up to half the pack's price.", TextRole.Small, T.TextSoft);
            }
            if (spec.Trader)
                _trader = FindTraderRow.Build(panel, traderTop, spec.Tokens, spec.TraderCost, spec.TraderBlocked(), AskTrade, MoveTraderCursor,
                    () => spec.HoverMoves && Time.frameCount - _builtFrame > 2);
            Ui.Image(Ui.Box(panel, 28, listTop - 8, 944, 1), T.Divider).raycastTarget = false;
            var viewport = Ui.Box(panel, 20, listTop, 960, height - listTop - 112);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // an invisible raycast catcher for scrolling
            viewport.gameObject.AddComponent<RectMask2D>();
            _viewport = viewport;
            var content = Ui.Rect("List", viewport);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(960, listHeight);
            _content = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;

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
                    int price = spec.Price?.Invoke(set) ?? set.Price;
                    bool afford = spec.Dp >= price;
                    Typography.Counter(Line(row, 620, 0, 150, h, $"{price:N0} DP", TextRole.Body, afford ? T.Gold : T.Bad, TextAnchor.MiddleRight));
                    var offer = o;
                    buy = Ui.BoxButton(row, 790, (h - 40) / 2, 130, 40, "Buy", () => spec.Buy(offer), TextRole.Label);
                    if (!afford)
                    {
                        buy.interactable = false;
                        buy.GetComponentInChildren<Text>().color = T.Text.WithAlpha(0.4f);
                        var tip = buy.gameObject.AddComponent<TipOnHover>();
                        tip.Title = "Buy";
                        tip.Body = $"Not enough DP: this pack costs {price:N0} DP, you have {spec.Dp:N0}.";
                    }
                }
                else
                    Line(row, 600, 0, 320, h, o.State == OfferState.Locked ? $"<color={T.WarnHex}>Arrives at level {o.OpensAtLevel}</color>" : $"On sale from {o.OnSaleFrom}",
                        TextRole.Small, T.TextDim, TextAnchor.MiddleRight);
                int at = _rows.Count;
                // (A pointer resting where the panel was just built isn't a hover: the cursor keeps its row after a buy.)
                Ui.Clickable(row, () => MoveCursor(at, scroll: false),
                    hover: spec.HoverMoves ? () => { if (Time.frameCount - _builtFrame > 2) MoveCursor(at, scroll: false); } : (Action?)null, style: HoverStyle.Row);
                _rows.Add((o, row, buy));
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
                Ui.Text(Ui.Box(empty, 0, 18, 940, 30), NoPackLine, TextRole.Body, T.TextSoft).raycastTarget = false;
                Ui.Text(Ui.Box(empty, 0, 52, 940, 24), "New packs arrive as you level up. The Card Trader may have it too.", TextRole.Small, T.TextFaint).raycastTarget = false;
                y += 100;
            }
            if (later.Count > 0)
            {
                if (spec.LaterLine != null)
                {
                    // The Album's spoiler rule: no set, year or odds for a pack the shop hasn't reached.
                    Line(content, 14, y + 6, 900, 28, spec.LaterLine, TextRole.Small, T.TextDim).name = "LaterLine";
                    y += 40;
                }
                else
                {
                    Header("NOT ON SALE YET", later.Count);
                    foreach (var o in later) Row(o);
                }
            }
            // Two lines: what happened, and (after a trade that completed a set) Gus's words, never cut behind the panel.
            _message = Ui.Text(Ui.Box(panel, 28, height - 112, 944, 44), message, TextRole.Small, messageColor ?? T.TextSoft, TextAnchor.MiddleCenter);
            _message.supportRichText = true;
            FitMessage();
            _hint = Line(panel, 28, height - 54, 410, 22, spec.Trader ? HintTrade : Hint, TextRole.Caption, T.TextDim);
            _closeButton = Ui.BoxButton(panel, 445, height - 64, 110, 44, "Close", () => spec.Close(), TextRole.Label);
            root.SetAsLastSibling();
            _mark = null;
            _builtFrame = Time.frameCount;
            Canvas.ForceUpdateCanvases();
            if (_rows.Count > 0 && !(onTrader && _trader != null))
            {
                int start = cursor >= 0 && cursor < _rows.Count ? cursor : Math.Max(0, _rows.FindIndex(r => r.offer.State == OfferState.OnSale));
                MoveCursor(start, scroll: true);
            }
            else if (_trader != null)
            {
                if (cursor >= 0 && cursor < _rows.Count) _cursor = cursor;
                MoveTraderCursor(); // no pack has it, or the cursor was on the Trader's row: it's the stop
            }
        }

        /// <summary>The panel goes (closed, or rebuilt).</summary>
        public void Close()
        {
            Confirm.Close();
            _trader = null;
            _onTrader = false;
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
            _root = _box = _content = _viewport = _mark = null;
            _message = _hint = null;
            _closeButton = null;
            _rows.Clear();
        }

        private static Text Line(RectTransform parent, float x, float y, float w, float h, string text, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool strong = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, role, color, anchor);
            t.supportRichText = true;
            t.raycastTarget = false;
            if (strong) Typography.Strong(t);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Ui.OneLine(t, UiTheme.Floor);
            return t;
        }

        // ---- The cursor -------------------------------------------------------------------------------------------------

        /// <summary>The cursor on a pack row: its frame, and its Buy is the red one (what Enter buys).</summary>
        public void MoveCursor(int at, bool scroll)
        {
            if (_content == null || at < 0 || at >= _rows.Count) return;
            var T = UiTheme.Current;
            _cursor = at;
            _onTrader = false;
            _trader?.Paint(false);
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].buy is not Button b || !b.interactable) continue;
                b.targetGraphic.color = i == at ? T.Primary : T.Button;
                b.GetComponentInChildren<Text>().color = i == at ? T.OnPrimary : T.Text;
            }
            var row = _rows[at].row;
            ArrowNav.Mark(ref _mark, _content, row, 2);
            // A greyed row under the cursor: its words a step lighter, so they keep their contrast under the frame.
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].offer.State == OfferState.OnSale) continue;
                foreach (var t in _rows[i].row.GetComponentsInChildren<Text>()) t.color = i == at ? T.TextQuiet : T.TextDim;
            }
            SetHint();
            if (!scroll || _viewport == null) return;
            float top = -row.anchoredPosition.y, bottom = top + row.sizeDelta.y, view = _viewport.rect.height;
            float y = _content.anchoredPosition.y;
            if (top - 36 < y) y = top - 36; // its section's header too, when it's the first
            else if (bottom > y + view) y = bottom - view;
            _content.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _content.sizeDelta.y - view)));
        }

        /// <summary>The cursor on the Trader's row: its frame, and its button is the red one (what Enter presses).</summary>
        public void MoveTraderCursor()
        {
            if (_trader == null || _root == null) return;
            var T = UiTheme.Current;
            _onTrader = true;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].buy is Button b && b.interactable)
                {
                    b.targetGraphic.color = T.Button;
                    b.GetComponentInChildren<Text>().color = T.Text;
                }
                if (_rows[i].offer.State != OfferState.OnSale)
                    foreach (var t in _rows[i].row.GetComponentsInChildren<Text>()) t.color = T.TextDim;
            }
            _trader.Paint(true);
            ArrowNav.Mark(ref _mark, (RectTransform)_trader.Row.parent, _trader.Row, 2);
            SetHint();
        }

        /// <summary>The key hint follows the cursor: on the Trader's row Enter trades (JAK-43 leftover).</summary>
        private void SetHint()
        {
            if (_hint == null) return;
            _hint.text = _onTrader ? HintOnTrader : _trader != null ? HintTrade : Hint;
            _hint.fontSize = UiTheme.Size(TextRole.Caption);
            Ui.OneLine(_hint, UiTheme.Floor);
        }

        // ---- Keys -------------------------------------------------------------------------------------------------------

        /// <summary>The arrows and Enter over the panel (ArrowNav: the keyboard and the d-pad, A while it drives).</summary>
        public ArrowNav.Keys ReadArrows() => _root != null && _box != null ? _nav.Read(_root, _box) : default;

        /// <summary>The panel's keys: Esc or P close, T asks the trade, Up/Down (Page Up/Down by 5) move, Enter buys or trades.</summary>
        public void Keys(bool up, bool down, bool pageUp, bool pageDown, bool enter, bool close, bool trade)
        {
            if (_root == null) return;
            if (close) { _spec.Close(); return; }
            // T: the Card Trader's trade (its question), from anywhere in the panel; Enter on its row does the same.
            if (trade) { AskTrade(); return; }
            if (_onTrader)
            {
                if ((down || pageDown) && _rows.Count > 0) MoveCursor(0, scroll: true);
                else if (enter) AskTrade();
                return;
            }
            if (_rows.Count == 0) return;
            // Up from the first row: the Card Trader's row above the packs (one press, the d-pad too).
            if ((up || pageUp) && _cursor == 0 && _trader != null) { MoveTraderCursor(); return; }
            int to = _cursor + (down ? 1 : 0) - (up ? 1 : 0) + (pageDown ? 5 : 0) - (pageUp ? 5 : 0);
            if (to != _cursor) MoveCursor(Mathf.Clamp(to, 0, _rows.Count - 1), scroll: true);
            if (!enter) return;
            var o = _rows[_cursor].offer;
            if (o.State == OfferState.OnSale) _spec.Buy(o);
            else Message(o.State == OfferState.Locked ? $"Not on sale yet: it arrives at level {o.OpensAtLevel}." : $"Not on sale yet: it goes on sale in {o.OnSaleFrom}.", UiTheme.Current.TextSoft);
        }

        /// <summary>The message line (one or two lines; shrinks to the floor, then cuts).</summary>
        public void Message(string text, Color color)
        {
            if (_message == null) return;
            _message.text = text;
            _message.color = color;
            FitMessage();
        }

        private void FitMessage()
        {
            if (_message == null) return;
            _message.fontSize = UiTheme.Size(TextRole.Small);
            _message.resizeTextForBestFit = true;
            _message.resizeTextMinSize = UiTheme.Floor;
            _message.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            _message.horizontalOverflow = HorizontalWrapMode.Wrap;
            _message.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>
        /// The Trader's question, in its words (a card it won't trade for says why on the message line instead; no tokens: the
        /// row isn't there, and T says so). Trade runs the screen's trade with the pack row the cursor came from.
        /// </summary>
        public void AskTrade()
        {
            var T = UiTheme.Current;
            if (_root == null || _spec.Busy()) return;
            if (!_spec.Trader || _trader == null) { Message(FindTraderRow.NoTokens, T.TextSoft); return; }
            if (!_onTrader) MoveTraderCursor();
            var blocked = _spec.TraderBlocked();
            if (blocked != null) { Message(FindTraderRow.Refused(blocked), T.Bad); return; }
            int cursor = _cursor;
            var spec = _spec;
            Confirm.Open(_root, FindTraderRow.Question(spec.TraderCost, spec.CardName), "Trade", () => spec.Trade(cursor));
        }

        /// <summary>After a trade: what was traded, and on a second line the set it completed (CheckSets' words).</summary>
        public static string TradeMessage(string said, string sets) =>
            sets.Length > 0 ? $"{said}\n<color={UiTheme.Current.GoldSoftHex}>{sets}</color>" : said;

        // ---- For checks ---------------------------------------------------------------------------------------------------

        private static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");
        private static Vector2 OnScreen(Transform t)
        {
            var rt = (RectTransform)t;
            return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
        }

        /// <summary>Each row's words without markup (name line, odds lines, price or why it's greyed), top to bottom.</summary>
        public List<string> DebugRows => _rows.Select(r => string.Join(" | ", r.row.GetComponentsInChildren<Text>().Select(t => Plain(t.text)).Where(t => t.Length > 0))).ToList();
        /// <summary>Every text in the panel without markup ("" when shut).</summary>
        public string DebugText => _root == null ? "" : string.Join("\n", _root.GetComponentsInChildren<Text>().Select(t => Plain(t.text)));
        public string DebugMessage => _message?.text ?? "";
        public string DebugHint => _hint?.text ?? "";
        public List<PackOffer> DebugOffers => _rows.Select(r => r.offer).ToList();
        public (bool shown, bool on, string label, string side) DebugTrader => _trader != null ? _trader.Debug : (false, false, "", "");
        public void DebugTraderClick() { if (_trader != null && _trader.Button.interactable) _trader.Button.onClick.Invoke(); }
        public Vector2? DebugTraderOnScreen => _trader != null ? OnScreen(_trader.Button.transform) : (Vector2?)null;
        public bool DebugTraderTip => _trader != null && _trader.Button.GetComponent<TipOnHover>() != null;
        public Vector2? DebugRowOnScreen(int row) => row >= 0 && row < _rows.Count ? OnScreen(_rows[row].row) : (Vector2?)null;
        public Vector2? DebugBuyOnScreen(int row) => row >= 0 && row < _rows.Count && _rows[row].buy is Button b ? OnScreen(b.transform) : (Vector2?)null;
        /// <summary>Buy on a row, as its button (only an enabled one); false when it has none.</summary>
        public bool DebugBuy(int row)
        {
            if (row < 0 || row >= _rows.Count || _rows[row].buy is not Button b || !b.interactable) return false;
            _spec.Buy(_rows[row].offer);
            return true;
        }
        public int DebugRowCount => _rows.Count;
    }

    /// <summary>
    /// The Card Trader's row in a Find in packs panel (the deck editor's and the Album's: one look, one set of words): "CARD
    /// TRADER", the trade button centred (primary while the cursor's on its row), "You have N." The panel owns the cursor,
    /// the keys and the question; the screen owns the trade (CardTrader.Trade: the least rare printing, the game's pick).
    /// </summary>
    internal sealed class FindTraderRow
    {
        public const float Height = 64;
        public RectTransform Row = null!;
        public Button Button = null!;

        public const string NoTokens = "You have no Card Tokens. You earn them as you level up.";
        public const string Failed = "The Card Trader couldn't trade for it.";
        public static string Tokens(int cost) => cost == 1 ? "a Card Token" : $"{cost} Card Tokens";
        public static string Label(int cost, string? blocked) =>
            blocked == null ? $"Trade {cost} Card Token{(cost == 1 ? "" : "s")} for it" : $"Can't trade: {TraderScreen.Reworded(blocked)}";
        /// <summary>The Trader's question (TraderScreen.AskToTrade's words).</summary>
        public static string Question(int cost, string name) => $"Trade {Tokens(cost)} for <b>{name}</b>?";
        public static string Refused(string blocked) => $"Can't trade: {TraderScreen.Reworded(blocked)}.";
        public static string Said(int cost, string name, int owned, int left) =>
            $"Traded {Tokens(cost)} for {name}. You now own {owned}; {left} token{(left == 1 ? "" : "s")} left.";
        /// <summary>The status line after a trade: what was traded, and a set it completed (CheckSets' words).</summary>
        public static string Status(string said, string sets)
        {
            var T = UiTheme.Current;
            return sets.Length > 0 ? $"<color={T.GoodHex}>{said}</color>  <color={T.GoldSoftHex}>{sets}</color>" : $"<color={T.GoodHex}>{said}</color>";
        }

        /// <summary>
        /// A panel's own line, counted as the Trader counts (copies at the Grading Desk too: TraderScreen.OwnLine), so it agrees
        /// with the row's reason and a trade's "You now own N"; none owned: "You don't own it yet."
        /// </summary>
        public static string OwnLine(int owned, int desk) =>
            owned == 0 ? $"<color={UiTheme.Current.BadHex}>You don't own it yet.</color>" : TraderScreen.OwnLine(owned, desk) + ".";

        public static FindTraderRow Build(RectTransform panel, float top, int tokens, int cost, string? blocked, Action ask, Action point, Func<bool> hoverOk)
        {
            var T = UiTheme.Current;
            var row = Ui.Box(panel, 28, top, 944, Height);
            row.name = "TraderRow";
            Ui.Image(row, T.Inset);
            // Centred in the row, over the pack rows' centres.
            var button = Ui.BoxButton(row, 192, 10, 560, 44, Label(cost, blocked), ask, TextRole.Label);
            button.name = "TraderButton";
            var text = button.GetComponentInChildren<Text>();
            text.resizeTextForBestFit = true; // a long reason shrinks to the floor, never past the button
            text.resizeTextMinSize = UiTheme.Floor;
            text.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            if (blocked != null)
            {
                // The reason is the button's own words; no tooltip repeats it over them and "You have N." (JAK-43 leftover).
                button.interactable = false;
                text.color = T.Text.WithAlpha(0.4f);
            }
            Ui.Text(Ui.Box(row, 16, 0, 168, Height), "CARD TRADER", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft).raycastTarget = false;
            Ui.Text(Ui.Box(row, 768, 0, 160, Height), $"You have {tokens}.", TextRole.Body, T.TextSoft, TextAnchor.MiddleRight).raycastTarget = false;
            // A click on the row's empty parts puts the cursor there (as on a pack row).
            Ui.Clickable(row, point, hover: () => { if (hoverOk()) point(); }, style: HoverStyle.Row);
            return new FindTraderRow { Row = row, Button = button };
        }

        /// <summary>The button primary (what Enter presses) or plain; a disabled one stays as it is.</summary>
        public void Paint(bool lit)
        {
            if (Button == null || !Button.interactable) return;
            var T = UiTheme.Current;
            Button.targetGraphic.color = lit ? T.Primary : T.Button;
            Button.GetComponentInChildren<Text>().color = lit ? T.OnPrimary : T.Text;
        }

        /// <summary>For checks: shown, the button on, its words, the words beside it.</summary>
        public (bool shown, bool on, string label, string side) Debug
        {
            get
            {
                if (Row == null || Button == null) return (false, false, "", "");
                var side = string.Join(" ", Row.GetComponentsInChildren<Text>().Select(t => t.text).Where(t => !t.StartsWith("Trade ") && !t.StartsWith("Can't trade")));
                return (Row.gameObject.activeInHierarchy, Button.interactable, Button.GetComponentInChildren<Text>().text, side);
            }
        }
    }
}
