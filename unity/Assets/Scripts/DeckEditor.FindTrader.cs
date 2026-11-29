using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Card Trader in Find in packs (docs/dev/EDITOR-TOKENS-SPEC-2026-11-29.md section 2): while you have a Card Token, a
    /// row above the packs trades tokens for one copy of the card, with the Card Trader's own rules and words. Enough tokens
    /// and allowed: a primary "Trade 2 Card Tokens for it"; else the same row disabled with the Trader's reason. Its button,
    /// T, or Enter on its row asks the Trader's question; Trade spends the tokens (no DP), and the panel and the editor's
    /// lists refresh with the new copy. Under a Library cup's format the cup's pool applies, as at the Library's Trader.
    /// The campaign side (CardTrader, the save, set completion) is behind the delegates, wired in DuelController.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>Campaign only: your Card Tokens (the row shows with at least one).</summary>
        public Func<int>? CardTokens;
        /// <summary>Campaign only: why the Trader won't trade for a base card under a pool ("" for any card), or null when it
        /// will (CardTrader.Blocked's words).</summary>
        public Func<uint, string, string?>? TokenBlocked;
        /// <summary>Campaign only: the Card Tokens one copy of a base card costs (CardTrader.Cost).</summary>
        public Func<uint, int>? TokenCost;
        /// <summary>
        /// Campaign only: trades for one copy of a base card under a pool (CardTrader.Trade), saves and works out set
        /// completion (CampaignState.CheckSets). Returns the set-completion words ("" for none), or null when it was refused.
        /// </summary>
        public Func<uint, string, string?>? TradeToken;

        private const float TraderRowHeight = FindTraderRow.Height;
        private FindTraderRow? _trader;
        private RectTransform? _traderRow;
        private Button? _traderButton;
        /// <summary>The panel's keyboard cursor is on the Card Trader's row (else on <see cref="_findCursor"/>'s pack row).</summary>
        private bool _findOnTrader;
        /// <summary>"Trade N Card Tokens for X?" (the Trader's KeyConfirm): Enter trades, Esc cancels.</summary>
        private readonly KeyConfirm _tradeConfirm = new KeyConfirm();

        /// <summary>The row is offered: Find in packs wired to the Trader and at least one Card Token.</summary>
        private bool TraderOffered => TokenBlocked != null && TradeToken != null && TokenCost != null && (CardTokens?.Invoke() ?? 0) > 0;

        /// <summary>The pool the Trader trades under: a Library cup's when the editor opened under its format, else any card.</summary>
        private string TraderPool => _format is { Forced: true } f ? f.Pool : "";

        /// <summary>The row at <paramref name="top"/> in the panel: the trade button (or why not) and your tokens.</summary>
        private void BuildTraderRow(RectTransform panel, float top, uint key)
        {
            _trader = FindTraderRow.Build(panel, top, CardTokens?.Invoke() ?? 0, TokenCost!(key), TokenBlocked!(key, TraderPool), AskTrade,
                MoveTraderCursor, () => Time.frameCount - _findBuiltFrame > 2);
            _traderRow = _trader.Row;
            _traderButton = _trader.Button;
            PaintTraderButton();
        }

        /// <summary>The cursor on the Trader's row: its frame, and its button is the red one (what Enter presses).</summary>
        private void MoveTraderCursor()
        {
            if (_traderRow == null || _findPanel == null) return;
            var T = UiTheme.Current;
            _findOnTrader = true;
            for (int i = 0; i < _findRows.Count; i++)
            {
                if (_findRows[i].buy is not Button b || !b.interactable) continue;
                b.targetGraphic.color = T.Button;
                b.GetComponentInChildren<Text>().color = T.Text;
            }
            for (int i = 0; i < _findRows.Count; i++)
            {
                if (_findRows[i].offer.State == OfferState.OnSale) continue;
                foreach (var t in _findRows[i].row.GetComponentsInChildren<Text>()) t.color = T.TextDim;
            }
            PaintTraderButton();
            ArrowNav.Mark(ref _findMark, (RectTransform)_traderRow.parent, _traderRow, 2);
        }

        /// <summary>The trade button primary while it's on and the cursor is on its row (or no pack row can take it).</summary>
        private void PaintTraderButton()
        {
            _trader?.Paint(_findOnTrader || _findRows.Count == 0);
        }

        /// <summary>
        /// The trade asked first, in the Card Trader's words (its KeyConfirm); a card it won't trade for says why on the
        /// message line instead. No tokens: the row isn't there, and T says so.
        /// </summary>
        private void AskTrade()
        {
            var T = UiTheme.Current;
            if (_findCard == null || _findPanel == null || _buying) return;
            if (!TraderOffered) { FindMessage(FindTraderRow.NoTokens, T.TextSoft); return; }
            if (_traderRow != null && !_findOnTrader) MoveTraderCursor();
            var card = _findCard;
            var key = Banlist.BaseCode(card.Code, _cards);
            var blocked = TokenBlocked!(key, TraderPool);
            if (blocked != null) { FindMessage(FindTraderRow.Refused(blocked), T.Bad); return; }
            int cost = TokenCost!(key), cursor = _findCursor;
            // The pack row the cursor came from is kept as asked: the question's closing can hand the pointer's hover to a row
            // under it before the trade runs, and the cursor goes back on the Trader's row after.
            _tradeConfirm.Open(_findPanel, FindTraderRow.Question(cost, card.Name), "Trade", () => Trade(card, cursor));
        }

        /// <summary>Trade: the tokens spent on one copy (the campaign's side), then the panel, the lists and the status line.</summary>
        private void Trade(CardInfo card, int cursor)
        {
            var T = UiTheme.Current;
            if (TradeToken == null || TokenCost == null || !IsOpen) return;
            var key = Banlist.BaseCode(card.Code, _cards);
            int cost = TokenCost(key);
            var sets = TradeToken(key, TraderPool);
            if (sets == null)
            {
                Sounds.Play("error");
                FindMessage(FindTraderRow.Failed, T.Bad);
                return;
            }
            Sounds.Play("token");
            int owned = OwnedCards?.Owned(key) ?? 0, left = CardTokens?.Invoke() ?? 0;
            var said = FindTraderRow.Said(cost, card.Name, owned, left);
            SetStatus(FindTraderRow.Status(said, sets));
            // The collection grew: the grids, the detail, the results' counts and the reading view under the panel (as a buy).
            _recipes = null;
            RunSearch();
            RefreshDeck();
            if (_reading != null && _readingInfo != null) ShowReading(_readingInfo, keepTab: true);
            RebuildFindPanel(card, cursor, onTrader: true, said, T.Good);
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: the Trader's row (shown, its button on, the button's words, the words beside it), as drawn.</summary>
        public (bool shown, bool on, string label, string side) DebugTraderRow => _trader != null && _traderRow != null ? _trader.Debug : (false, false, "", "");
        /// <summary>For checks: the Trader's button, as a click on it does (its question comes up when it's on).</summary>
        public void DebugTraderClick() { if (_traderButton != null && _traderButton.interactable) _traderButton.onClick.Invoke(); }
        /// <summary>For checks: the Trader's question as shown ("" when none is up).</summary>
        public string DebugTradeQuestion => _tradeConfirm.Question;
        /// <summary>For checks: the panel's keyboard cursor is on the Trader's row.</summary>
        public bool DebugFindOnTrader => _findPanel != null && _findOnTrader;
        /// <summary>For checks: the centre on screen of the Trader's button (null when there's no row).</summary>
        public Vector2? DebugTraderOnScreen => _traderButton != null ? OnScreen(_traderButton.transform) : (Vector2?)null;
        /// <summary>For checks: the centre on screen of a pack row (null when there's none).</summary>
        public Vector2? DebugFindRowOnScreen(int row) => row >= 0 && row < _findRows.Count ? OnScreen(_findRows[row].row) : (Vector2?)null;
        /// <summary>For checks: the pool the Trader trades under here ("" for any card).</summary>
        public string DebugTraderPool => TraderPool;
    }

    /// <summary>
    /// The Card Trader's row in a Find in packs panel (the deck editor's and the Album's: one look, one set of words): "CARD
    /// TRADER", the trade button centred (primary while the cursor's on its row), "You have N." The screen owns the cursor,
    /// the keys, the question and the trade (CardTrader.Trade: the least rare printing, the game's pick, no choice).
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
                button.interactable = false;
                text.color = T.Text.WithAlpha(0.4f);
                var tip = button.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Card Trader";
                tip.Body = Refused(blocked);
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
            Button.GetComponentInChildren<Text>().color = lit ? T.OnAccent : T.Text;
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
