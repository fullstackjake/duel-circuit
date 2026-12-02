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
    /// Find in packs over the Album: the deck editor's panel (the shared <see cref="FindPacksPanel"/>, JAK-43), with the
    /// Album's spoiler rule: the packs not on sale yet are one line, "Also in a pack that arrives later." (no set, year or
    /// odds). A buy is the shop's own (<see cref="BuyPack"/>: its confirm, its charge through Profile.Spend, its opening); the
    /// album steps aside while the pack opens and comes back with its index rebuilt and the selection kept. The Card Trader's
    /// row trades exactly as the Trader does (CardTrader.Trade, no pool). The album itself never spends.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private readonly FindPacksPanel _find = new FindPacksPanel();
        private uint _findCode;

        private bool FindOpen => _find.IsOpen;
        /// <summary>"Trade N Card Tokens for X?" (the Trader's KeyConfirm): Enter trades, Esc cancels.</summary>
        private KeyConfirm _tradeConfirm => _find.Confirm;

        private void OpenFindPanel(uint code) => BuildFindPanel(code, -1, false, "", null);

        private void BuildFindPanel(uint code, int cursor, bool onTrader, string message, Color? messageColor)
        {
            DropFindPanel();
            if (_shelves == null) return;
            _findCode = code;
            _find.Build(new FindPacksPanel.Spec
            {
                Parent = _root,
                CardName = NameOf(code),
                Offers = Offers(code),
                Own = Collection.Count(code),
                Owned = Collection.Owned(code),
                Dp = Profile.Dp,
                Price = PackPrice, // today's quote (Gus's price on the Pick)
                LaterLine = LaterLine,
                HoverMoves = false, // (the pack rows move the cursor on a click, not a hover)
                // Any card: no cup's pool here.
                Trader = Profile.Tokens > 0,
                Tokens = Profile.Tokens,
                TraderCost = CardTrader.Cost(code, CardFoil.Printings, _cards),
                TraderBlocked = () => TraderBlocked(code),
                Buy = BuyFromPanel,
                Trade = c => Trade(code, c),
                Close = CloseFindPanel,
                Busy = () => Buying,
            }, cursor, onTrader, message, messageColor);
        }

        /// <summary>The player closes Find in packs (Esc, Close, the scrim): a spread stamp a buy or trade finished lands now.</summary>
        private void CloseFindPanel()
        {
            DropFindPanel();
            LandAfterModal();
        }

        /// <summary>The panel goes (rebuilt after a buy, or the Album opening, closing or leaving for the Front tab).</summary>
        private void DropFindPanel() => _find.Close();

        private void FindKeys(bool up, bool down, bool pageUp, bool pageDown, bool enter, bool close, bool trade) =>
            _find.Keys(up, down, pageUp, pageDown, enter, close, trade);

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
            int price = PackPrice?.Invoke(set) ?? set.Price; // what the shop will charge today
            if (dp < price)
            {
                _find.Message($"Not enough DP: a pack costs {price:N0} DP, you have {dp:N0}. Win campaign duels for more.", T.Bad);
                return;
            }
            uint code = _findCode;
            int before = Collection.Owned(code), cursor = _find.Cursor;
            Buying = true;
            ClearStatus();
            _root.gameObject.SetActive(false);
            BuyPack(set, () =>
            {
                Buying = false;
                _root.gameObject.SetActive(true);
                _root.SetAsLastSibling();
                int after = Collection.Owned(code);
                bool bought = Profile.Dp < dp || after != before;
                if (bought) BoughtHere = true; // a declined question changed nothing: the editor under the Album needn't refresh
                Rebuild();
                ShowTab(_tab);
                var message = !bought ? "" : after > before ? $"You pulled {NameOf(code)}! You own {after} now." : $"No {NameOf(code)} this time. You own {after}.";
                BuildFindPanel(code, cursor, false, message, after > before ? T.Good : T.TextSoft);
                _buyDoneFrame = Time.frameCount;
            });
        }

        /// <summary>Something here changed the collection (a buy or a trade): the deck editor under the Album refreshes on close.</summary>
        public bool BoughtHere { get; private set; }

        // ---- The Card Trader's row (EDITOR-TOKENS: the deck editor's, on the Album) ----------------------------------------

        /// <summary>Why the Trader won't trade for a card now (CardTrader.Blocked: the shop's year, no pool), or null.</summary>
        private string? TraderBlocked(uint code) => CardTrader.Blocked(code, Profile, _state.ShopYear, CardFoil.Printings, _cards);

        /// <summary>
        /// Trade: exactly the Card Trader's (CardTrader.Trade: one copy at the least rare printing the game picks, tokens only), the
        /// token sound, the save and set completion; then the index rebuilt as after a buy, the new copy in its pockets, the
        /// panel back with the cursor on the Trader's row and a set it completed said on its second line.
        /// </summary>
        private void Trade(uint code, int cursor)
        {
            var T = UiTheme.Current;
            if (!IsOpen) return;
            int cost = CardTrader.Cost(code, CardFoil.Printings, _cards);
            if (!CardTrader.Trade(code, Profile, _state.ShopYear, CardFoil.Printings, _cards))
            {
                Sounds.Play("error");
                _find.Message(FindTraderRow.Failed, T.Bad);
                return;
            }
            Sounds.Play("token");
            BoughtHere = true;
            _state.Save();
            var sets = _state.CheckSets(); // a set it completed: Gus frames a card (card unlocks), as at the Trader
            _state.Save();
            var said = FindTraderRow.Said(cost, NameOf(code), Collection.Owned(code), Profile.Tokens);
            Rebuild();
            ShowTab(_tab);
            BuildFindPanel(code, cursor, true, FindPacksPanel.TradeMessage(said, sets), T.Good);
            _statusLine = FindTraderRow.Status(said, sets);
            _status.text = _statusLine;
        }

        /// <summary>The frame the shop handed back (its Esc or B was its Done, not the panel's).</summary>
        private int _buyDoneFrame = -10;

        // ---- For checks ---------------------------------------------------------------------------------------------

        public bool DebugFindOpen => FindOpen;
        public List<string> DebugFindRows => _find.DebugRows;
        public void DebugCloseFind() => CloseFindPanel();
        /// <summary>For checks: Buy on the first row on sale (as its button: the shop's question comes up). False when none.</summary>
        public bool DebugFindBuy()
        {
            var offers = _find.DebugOffers;
            for (int i = 0; i < offers.Count; i++)
                if (offers[i].State == OfferState.OnSale && _find.DebugBuy(i)) return true;
            return false;
        }
        /// <summary>For checks: Buy on the row of that set (by code), as its button. False when it has no such row on sale.</summary>
        public bool DebugFindBuySet(string setCode)
        {
            var offers = _find.DebugOffers;
            for (int i = 0; i < offers.Count; i++)
                if (offers[i].State == OfferState.OnSale && string.Equals(offers[i].Set.Info.Code, setCode, StringComparison.OrdinalIgnoreCase) && _find.DebugBuy(i)) return true;
            return false;
        }
        public PackSet? DebugFindFirstSale => _find.DebugOffers.FirstOrDefault(o => o.State == OfferState.OnSale)?.Set;
        public string DebugFindText => _find.DebugText;
        public string DebugFindHint => _find.DebugHint;
        /// <summary>For checks: Find in packs on a card (as P on its pocket).</summary>
        public void DebugOpenFind(uint code) => OpenFindPanel(code);
        /// <summary>For checks: the Trader's row (shown, its button on, the button's words, the words beside it).</summary>
        public (bool shown, bool on, string label, string side) DebugTraderRow => _find.DebugTrader;
        public bool DebugTraderTip => _find.DebugTraderTip;
        /// <summary>For checks: the Trader's button, as a click on it does.</summary>
        public void DebugTraderClick() => _find.DebugTraderClick();
        /// <summary>For checks: the Trader's question as shown ("" when none is up).</summary>
        public string DebugTradeQuestion => _tradeConfirm.Question;
        /// <summary>For checks: the panel's cursor is on the Trader's row.</summary>
        public bool DebugFindOnTrader => _find.OnTrader;
        public int DebugFindCursor => _find.IsOpen ? _find.Cursor : -1;
        public string DebugFindMessage => _find.DebugMessage;
        /// <summary>For checks: a card's offers as (on sale, set name), from this build's shelves.</summary>
        public List<(bool onSale, string set)> DebugOffers(uint code) => Offers(code).Select(o => (o.State == OfferState.OnSale, o.Set.Info.Name)).ToList();
    }
}
