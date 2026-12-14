using System;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Card Trader in Find in packs (docs/dev/EDITOR-TOKENS-SPEC-2026-11-29.md section 2): while you have a Card Token, a
    /// row above the packs trades tokens for one copy of the card, with the Card Trader's own rules and words (the shared
    /// <see cref="FindPacksPanel"/> and <see cref="FindTraderRow"/> draw it and ask). Trade spends the tokens (no DP), and the
    /// panel and the editor's lists refresh with the new copy. Under a Library cup's format the cup's pool applies, as at the
    /// Library's Trader. The campaign side (CardTrader, the save, set completion) is behind the delegates, wired in DuelController.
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

        /// <summary>The Trader's question over the panel (DeckEditor.Keys: Enter trades, Esc cancels, nothing else).</summary>
        private KeyConfirm _tradeConfirm => _find.Confirm;

        /// <summary>The row is offered: Find in packs wired to the Trader and at least one Card Token.</summary>
        private bool TraderOffered => TokenBlocked != null && TradeToken != null && TokenCost != null && (CardTokens?.Invoke() ?? 0) > 0;

        /// <summary>The pool the Trader trades under: a Library cup's when the editor opened under its format, else any card.</summary>
        private string TraderPool => _format is { Forced: true } f ? f.Pool : "";

        /// <summary>Trade: the tokens spent on one copy (the campaign's side), then the panel, the lists and the status line.</summary>
        private void Trade(CardInfo card, int cursor)
        {
            var T = UiTheme.Current;
            if (TradeToken == null || TokenCost == null || !IsOpen || InCapsule) return; // (no Trader in a capsule: DeckEditor.Capsule)
            var key = Banlist.BaseCode(card.Code, _cards);
            int cost = TokenCost(key);
            var sets = TradeToken(key, TraderPool);
            if (sets == null)
            {
                Sounds.Play("error");
                _find.Message(FindTraderRow.Failed, T.Bad);
                return;
            }
            Sounds.Play("token");
            int owned = OwnedCards?.Owned(key) ?? 0, left = CardTokens?.Invoke() ?? 0;
            var said = FindTraderRow.Said(cost, card.Name, owned, left);
            SetStatus(FindTraderRow.Status(said, sets));
            // The collection grew: the grids, the detail, the results' counts and the reading view under the panel (as a buy).
            AfterCollectionChanged();
            // A set it completed is said in the panel too, on its second line (the status line is behind the panel).
            BuildFindPanel(card, cursor, onTrader: true, FindPacksPanel.TradeMessage(said, sets), T.Good);
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: the Trader's row (shown, its button on, the button's words, the words beside it), as drawn.</summary>
        public (bool shown, bool on, string label, string side) DebugTraderRow => _find.DebugTrader;
        /// <summary>For checks: the Trader's button, as a click on it does (its question comes up when it's on).</summary>
        public void DebugTraderClick() => _find.DebugTraderClick();
        /// <summary>For checks: the Trader's question as shown ("" when none is up).</summary>
        public string DebugTradeQuestion => _tradeConfirm.Question;
        /// <summary>For checks: the panel's keyboard cursor is on the Trader's row.</summary>
        public bool DebugFindOnTrader => _find.OnTrader;
        /// <summary>For checks: the centre on screen of the Trader's button (null when there's no row).</summary>
        public Vector2? DebugTraderOnScreen => _find.DebugTraderOnScreen;
        /// <summary>For checks: the disabled Trader button carries a tooltip (it must not: its words are the reason).</summary>
        public bool DebugTraderTip => _find.DebugTraderTip;
        /// <summary>For checks: the centre on screen of a pack row (null when there's none).</summary>
        public Vector2? DebugFindRowOnScreen(int row) => _find.DebugRowOnScreen(row);
        /// <summary>For checks: the pool the Trader trades under here ("" for any card).</summary>
        public string DebugTraderPool => TraderPool;
    }
}
