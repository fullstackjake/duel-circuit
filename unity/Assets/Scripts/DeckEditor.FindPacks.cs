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
    /// card, the price and a Buy button; then the packs not on sale yet, greyed. The panel is the shared
    /// <see cref="FindPacksPanel"/> (the Album's too, JAK-43); this side says what a buy does: it hands the pack to the shop
    /// (<see cref="BuyPackFromEditor"/>: its confirm, its charge, its opening over the editor), and Done comes back here with
    /// the collection grown. From the left column's button, the reading view's, or P.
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
        /// <summary>Campaign: a pack's price today as the shop quotes it (Gus's Pick, docs/dev/CALENDAR-SPEC-2026-12-01.md 5.1);
        /// unset, the set's own price.</summary>
        public Func<PackSet, int>? PackPrice;

        /// <summary>Find in packs is offered: a campaign opening with the shop's packs to look in.</summary>
        private bool FindOffered => !InCapsule && OwnedCards != null && PacksWithCard != null && (IsOwnCollection?.Invoke(OwnedCards) ?? true);

        /// <summary>Campaign: whether a collection is the profile's own (Find in packs is off for a borrowed one: a loaner's, a partner edit's).</summary>
        public Func<Collection, bool>? IsOwnCollection;

        /// <summary>A pack bought here is on the shop's canvas (its confirm or opening): the editor's keys wait.</summary>
        private bool _buying;
        /// <summary>The frame the shop handed back (the Esc or B that was its Done must not also close the panel).</summary>
        private int _buyDoneFrame = -10;
        private bool BuyingLately => _buying || Time.frameCount - _buyDoneFrame <= 1;

        private readonly FindPacksPanel _find = new FindPacksPanel();
        /// <summary>The panel's root while it's open (null when shut).</summary>
        private RectTransform? _findPanel => _find.Root;
        private CardInfo? _findCard;

        private void BuildFindButton()
        {
            // Row 3 (KEEP-COPIES-UI 1.2; EDITOR-REDESIGN-SPEC 4.3): Find in packs 136 wide at y 824, then Copies
            // (DeckEditor.Copies), then the Ban Pass pair. Pad key p:find.
            _findButton = Named(Button(20, 824, 136, 36, "Find in packs", () =>
            {
                if (_selected != null) OpenFindPacks(_selected);
            }), "find");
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

        private void OpenFindPacks(CardInfo info)
        {
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
            BuildFindPanel(info, -1, false, "", null);
#if ENABLE_INPUT_SYSTEM
            // The Highlight frame (C4c, editor.find) starts on the cursor row's Buy (else the first Buy, else Close) on every open;
            // a rebuild after a buy or a trade keeps the frame where it was (the screen's memory, by label and place).
            if (_find.PadStart() is RectTransform start) PadFocus.FocusOn(start);
#endif
        }

        /// <summary>The panel for <paramref name="info"/> (rebuilt in place after a buy or a trade, the cursor where it was).</summary>
        private void BuildFindPanel(CardInfo info, int cursor, bool onTrader, string message, Color? messageColor)
        {
            CloseFindPanel();
            if (!FindOffered) return;
            _findCard = info;
            var key = Banlist.BaseCode(info.Code, _cards);
            var card = info;
            _find.Build(new FindPacksPanel.Spec
            {
                Parent = _root,
                CardName = info.Name,
                Offers = PacksWithCard!(key) ?? new List<PackOffer>(),
                Own = OwnedCards?.Count(key) ?? 0,
                Owned = OwnedCards?.Owned(key) ?? 0,
                Dp = DuelPoints?.Invoke() ?? 0,
                Price = PackPrice,
                LaterLine = null,
                HoverMoves = true,
                // The Card Trader's row (DeckEditor.FindTrader), above the packs, while you have a Card Token.
                Trader = TraderOffered,
                Tokens = CardTokens?.Invoke() ?? 0,
                TraderCost = TraderOffered ? TokenCost!(key) : 0,
                TraderBlocked = () => TokenBlocked!(key, TraderPool),
                Buy = BuyFromPanel,
                Trade = c => Trade(card, c),
                Close = CloseFindPanel,
                Busy = () => _buying,
            }, cursor, onTrader, message, messageColor);
#if ENABLE_INPUT_SYSTEM
            // The frame's start on the panel (a Frame screen over its own buttons, found under its root; DeckEditor.PadScreenNow).
            if (_find.Root is RectTransform findRoot)
                PadFocus.Zones(findRoot, new PadZone { Id = "find", Area = findRoot, StartAt = _find.PadStart });
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private bool _findMarkHidden;

        /// <summary>
        /// One highlight (JAK-109): while the Highlight frame drives Find in packs (editor.find) the panel's own row frame is hidden
        /// (the cursor row's Buy stays red); the mouse or the Cursor style shows it again.
        /// </summary>
        private void LateUpdate()
        {
            var mark = _find.Mark;
            bool hide = mark != null && _find.Root != null && PadFocus.Driving && PadFocus.FrontRoot == _find.Root && AlbumScreen.DebugPadMutant != "a:twomarks";
            if (hide)
            {
                if (mark!.localScale != Vector3.zero) mark.localScale = Vector3.zero;
                _findMarkHidden = true;
            }
            else if (_findMarkHidden)
            {
                if (mark != null) mark.localScale = Vector3.one;
                _findMarkHidden = false;
            }
        }
#endif

        private void CloseFindPanel()
        {
#if ENABLE_INPUT_SYSTEM
            if (_find.Root is RectTransform findRoot) PadFocus.Clear(findRoot);
#endif
            _find.Close();
        }

        /// <summary>The panel's keys: Up, Down and Enter from ArrowNav (the keyboard and the d-pad, A while it drives), the rest as read.</summary>
        private NavKeys FindNav(NavKeys k)
        {
            if (!_find.IsOpen) return k;
            var arrows = _find.ReadArrows();
            k.Up = arrows.Move.y < 0;
            k.Down = arrows.Move.y > 0;
            k.Enter = arrows.Enter;
            return k;
        }

        private void FindPanelKeys(NavKeys k) => _find.Keys(k.Up, k.Down, k.PageUp, k.PageDown, k.Enter, k.Esc || k.P, k.T);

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
            int price = PackPrice?.Invoke(set) ?? set.Price; // today's quote (Gus's price on the Pick)
            if (dp < price)
            {
                _find.Message($"Not enough DP: a pack costs {price:N0} DP, you have {dp:N0}. Win campaign duels for more.", T.Bad);
                return;
            }
            var card = _findCard;
            var key = Banlist.BaseCode(card.Code, _cards);
            int before = OwnedCards?.Owned(key) ?? 0, cursor = _find.Cursor;
            _buying = true;
            BuyPackFromEditor(set, () =>
            {
                _buying = false;
                if (!IsOpen) return;
                int after = OwnedCards?.Owned(key) ?? 0;
                bool bought = (DuelPoints?.Invoke() ?? 0) < dp || after != before;
                // The collection grew: the grids, the detail, the results' counts and the reading view under the panel.
                AfterCollectionChanged();
                var message = !bought ? "" : after > before ? $"You pulled {card.Name}! You own {after} now." : $"No {card.Name} this time. You own {after}.";
                BuildFindPanel(card, cursor, false, message, after > before ? T.Good : T.TextSoft);
                _buyDoneFrame = Time.frameCount; // the shop's Done, Esc or B isn't also the panel's (DeckEditor.Keys)
            });
        }

        /// <summary>The collection changed under the editor (a buy, a trade, the Album's Find in packs): its lists, counts and reading view.</summary>
        private void AfterCollectionChanged()
        {
            _recipes = null;
            RunSearch();
            RefreshDeck();
            if (_reading != null && _readingInfo != null) ShowReading(_readingInfo, keepTab: true);
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: Find in packs on the selected card (as the left column's button; false when it isn't offered or no card is picked).</summary>
        public bool DebugOpenFindPacks()
        {
            if (!FindOffered || _selected == null) return false;
            OpenFindPacks(_selected);
            return _find.IsOpen;
        }
        public bool DebugFindPacksOpen => _find.IsOpen;
        /// <summary>For checks: each row's words without markup (name line, odds lines, price or why it's greyed), top to bottom.</summary>
        public List<string> DebugFindPacksRows => _find.DebugRows;
        /// <summary>For checks: the panel's own line and message line ("" when shut).</summary>
        public string DebugFindPacksText => _find.DebugText;
        public string DebugFindPacksMessage => _find.DebugMessage;
        /// <summary>For checks: the panel's key hint (it follows the cursor).</summary>
        public string DebugFindPacksHint => _find.DebugHint;
        /// <summary>For checks: the sets of the panel's rows, top to bottom.</summary>
        public List<PackOffer> DebugFindPacksOffers => _find.DebugOffers;
        /// <summary>For checks: the centre on screen of a row's Buy button (null when it has none).</summary>
        public Vector2? DebugFindBuyOnScreen(int row) => _find.DebugBuyOnScreen(row);
        /// <summary>For checks: the left column's Find in packs button is showing, and where it is.</summary>
        public (bool shown, bool on, Vector2 at) DebugFindButton => _findButton == null ? (false, false, Vector2.zero)
            : (_findButton.gameObject.activeInHierarchy, _findButton.interactable, OnScreen(_findButton.transform));
        /// <summary>For checks: a row's Buy, as a click on it does (the shop's confirm comes up).</summary>
        public void DebugFindPacksBuy(int row) => _find.DebugBuy(row);
        /// <summary>For checks: the pack row under the panel's keyboard cursor (-1 when shut; see DebugFindOnTrader for the Trader's row).</summary>
        public int DebugFindCursor => _find.IsOpen ? _find.Cursor : -1;
        /// <summary>For checks (C4c): the panel's root, where the frame starts, and the pack row a thing is on (-1: none).</summary>
        internal RectTransform? DebugFindRoot => _find.Root;
        internal bool DebugFindMarkShown => _find.Mark != null && _find.Mark.gameObject.activeInHierarchy && _find.Mark.lossyScale.x > 0.001f;
        internal RectTransform? DebugFindStart => _find.PadStart();
        internal int DebugFindRowOf(RectTransform? rt) => _find.RowOf(rt);
        /// <summary>For checks: the block under the card on the left (copies, ownership, legality), without markup.</summary>
        public string DebugDetailText => System.Text.RegularExpressions.Regex.Replace(_detail.text, "<.*?>", "");
        /// <summary>For checks: a pack bought here is on the shop's canvas.</summary>
        public bool DebugBuying => _buying;
        /// <summary>For checks: the reading view's buttons' labels (active ones).</summary>
        public List<string> DebugReadingButtons => _reading == null ? new List<string>()
            : _reading.GetComponentsInChildren<Button>().Select(b => b.GetComponentInChildren<Text>()?.text ?? "").ToList();
    }
}
