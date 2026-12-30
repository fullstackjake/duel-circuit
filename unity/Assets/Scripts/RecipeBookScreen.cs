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
    /// The Recipe Book (Tag Force's deck recipes): every duelist's deck in campaign order, grouped by map region. Beating
    /// a duelist while they play a deck unlocks it. An unlocked recipe shows the full list, its story (when it was
    /// played, how it worked, why it mattered), how much of it you own, the cards you're missing and where to get them,
    /// and builds a deck of yours from it. Locked recipes say who to beat, and where.
    /// </summary>
    public sealed partial class RecipeBookScreen : MonoBehaviour
    {
        private const float Row = 82;

        private CampaignState _state = null!;
        private DeckLibrary _library = null!;
        private ICardDataProvider _cards = null!;
        private RectTransform _root = null!, _list = null!, _detail = null!;
        private ScrollRect _scroll = null!;
        private Text _header = null!, _status = null!;
        private List<Recipe> _recipes = new List<Recipe>();
        private int _selected;
        private bool _scrollToSelected;
        private float _rowTop;

        public event Action? Closed;
        /// <summary>Build was pressed: a new campaign deck of this name was saved; open it in the editor.</summary>
        public event Action<string>? EditDeck;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        /// <summary>Watch a Replay Lesson of a recipe (the controller prepares it and calls back with progress).</summary>
        public event Action<Recipe>? WatchLesson;

        /// <summary>Shows a line in the status bar (lesson progress).</summary>
        public void SetStatus(string text) => _status.text = text;

        public void Init(CampaignState state, DeckLibrary library, ICardDataProvider cards)
        {
            _state = state;
            _library = library;
            _cards = cards;
            Build();
            _root.gameObject.SetActive(false);
        }

        private Profile Profile => _state.Profile!;
        private Circuits Circuits => _state.Circuits;

        private void Build()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "recipes"); // this screen stays navy in every palette for now (JAK-214)
            // Over the shop (14), like the shop's other screens (the Trader, the Grading Desk, the Structure Decks): at the
            // shop's own 14 the shop drew over it, so the shop's Recipe Book button opened it out of sight.
            _root = Ui.Overlay(transform, "RecipeBook", 15);
            Ui.Image(_root, Ui.Hex("#121620"));
            Ui.Image(Ui.Box(_root, 0, 0, 1920, 90), Ui.Hex("#0D1017"));
            Typography.Strong(Ui.Text(Ui.Box(_root, 40, 0, 400, 90), "RECIPE BOOK", TextRole.Title, Ui.Hex("#FFC940"), TextAnchor.MiddleLeft));
            _header = Ui.Text(Ui.Box(_root, 380, 0, 1140, 90), "", TextRole.Label, Ui.Hex("#FFD86B"), TextAnchor.MiddleLeft);
            _header.supportRichText = true;
            // Import .ydk sits in the header, left of Back (PICKERS spec D): importing never needs the list scrolled.
            _import = Ui.BoxButton(_root, 1540, 22, 160, 46, "Import .ydk", PickYdk, TextRole.Label);
            Ui.BoxButton(_root, 1720, 22, 160, 46, "Back", Close, TextRole.Label);
            BuildOrderSwitch();

            var viewport = Ui.Box(_root, 40, 162, 640, 838);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _list = Ui.Rect("Recipes", viewport);
            _list.anchorMin = new Vector2(0, 1);
            _list.anchorMax = new Vector2(1, 1);
            _list.pivot = new Vector2(0.5f, 1);
            _list.sizeDelta = Vector2.zero;
            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _list;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40;

            _detail = Ui.Box(_root, 700, 110, 1180, 890);
            Ui.Image(_detail, Ui.Hex("#1A1F2B"));
            _status = Ui.Text(Ui.Box(_root, 40, 1012, 1840, 50), "", TextRole.Small, new Color(0.8f, 0.83f, 0.9f), TextAnchor.MiddleLeft);
            _status.supportRichText = true;
        }

        public void Open()
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _library.Refresh();
            _mine = null; // a built-in recipe first, as before (your own are a click away at the top)
            _deleteArmed = null;
            // A pairing from before a deck swap is listed only once it's yours (RecipeBook.FormerKey, kept by Circuits.Migrate).
            // Recipes unlocked by a path that didn't stamp them (the engine stamps at load and at a circuit win; a Tag Cup win
            // doesn't) get their order numbers now, kept with the next save.
            RecipeBook.Stamp(Circuits, Profile);
            _order = SavedOrder;
            // The groups are worked out as the book opens: a NEW row stays in NEW while you browse (rows never jump under
            // the cursor), and moves at the next open.
            Regroup();
            // On the first unlocked recipe not opened yet (in Newest: the first NEW row, at the top), else the first row. Newest
            // shows the list from its top; the other orders scroll to that row.
            int fresh = _recipes.FindIndex(r => Unlocked(r) && !Profile.Seen.Contains(RecipeBook.SeenKey(r)));
            _selected = Math.Max(0, fresh);
            _scrollToSelected = _order != RecipeOrder.Newest && fresh >= 0;
            _scrollToTop = !_scrollToSelected;
            _status.text = "Beat a duelist while they play a deck to unlock it here. Build turns a recipe into a deck of yours, from the cards you own.";
            Refresh();
        }

        public void Close()
        {
            ClosePack();
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        /// <summary>Steps aside without <see cref="Closed"/> (a lesson plays; <see cref="Open"/> brings it back).</summary>
        public void Hide()
        {
            ClosePack();
            _root.gameObject.SetActive(false);
        }

        /// <summary>Opens on a recipe (by <see cref="Recipe.Key"/>): back from its lesson, the same page (else as <see cref="Open"/>).</summary>
        public void Reopen(string key)
        {
            Open();
            int at = _recipes.FindIndex(r => r.Key == key);
            if (at < 0) return;
            _selected = at;
            _scrollToSelected = true;
            Refresh();
        }

        /// <summary>A lesson is being prepared over the book: its keys wait (Esc is the lesson's cancel).</summary>
        public Func<bool>? Busy;

        /// <summary>For checks: the recipe selected (its key; "" when none).</summary>
        public string DebugSelectedKey => _recipes.Count == 0 ? "" : _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)].Key;

        /// <summary>For checks: Watch on a recipe (by deck), as its button does (false when it isn't unlocked).</summary>
        public bool DebugWatch(string deck)
        {
            if (!DebugSelect(deck)) return false;
            WatchLesson?.Invoke(_recipes[_selected]);
            return true;
        }

        private bool Unlocked(Recipe r) => RecipeBook.IsUnlocked(r, Circuits, Profile);

        private Deck? Load(Recipe r)
        {
            if (!_library.Contains(r.Deck)) return null;
            var deck = _library.Load(r.Deck);
            deck.Name = r.Deck;
            return deck;
        }

        private static string Title(Recipe r, Deck? deck)
        {
            var title = deck?.Note("title") ?? "";
            if (title.Length > 0) return title;
            return string.Join(" ", r.Deck.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w.Substring(1)));
        }

        /// <summary>The ban list a recipe answers to: its circuit's; a gift, from no circuit, the current one's.</summary>
        private Banlist List(Recipe r) => _state.ListFor(r.Gift ? _state.CurrentCircuit : r.Circuit) ?? Banlist.None;

        /// <summary>A recipe pack's price: by the band you first meet the deck in; a gift's by <see cref="RecipeBook.GiftBand"/>.</summary>
        private int PackPrice(Recipe r) => r.Gift && !CampaignState.SecretsMutant("giftprice") ? RecipeShop.PackPriceFor(r.Deck, Circuits)
            : r.Circuit >= 0 && r.Circuit < Circuits.All.Count ? RecipeShop.PackPrice(Circuits.All[r.Circuit].Band) : RecipeShop.BasePackPrice;

        /// <summary>Owned copies over wanted copies of a recipe's Main and Extra Deck cards (within its ban list).</summary>
        private (int owned, int wanted) Ownership(Recipe r, Deck deck)
        {
            int owned = 0, wanted = 0;
            foreach (var w in AutoDeck.Wants(deck, List(r), _cards))
            {
                wanted += w.Value;
                owned += Math.Min(w.Value, Profile.Collection.Count(w.Key));
            }
            return (owned, wanted);
        }

        // ---- The order (PICKERS spec D: Newest, Strongest, Circuit) ------------------------------------------------------

        private RecipeOrder _order = RecipeOrder.Newest;
        /// <summary>The groups as the book opened: a heading ("" in Circuit order: band headings) and its rows in <see cref="_recipes"/>.</summary>
        private readonly List<(string name, int start, int count)> _groups = new List<(string, int, int)>();
        private bool _scrollToTop;
        private Button _import = null!;
        private readonly List<(RecipeOrder order, Image fill, Text label)> _orderSegments = new List<(RecipeOrder, Image, Text)>();

        private const string OrderPref = "recipebook.order";
        private static readonly (RecipeOrder order, string name)[] Orders = { (RecipeOrder.Newest, "Newest"), (RecipeOrder.Strongest, "Strongest"), (RecipeOrder.Circuit, "Circuit") };

        /// <summary>The order last chosen (PlayerPrefs "recipebook.order"), Newest by default (owner decision 3).</summary>
        private static RecipeOrder SavedOrder
        {
            get
            {
                int at = PlayerPrefs.GetInt(OrderPref, 0);
                return at >= 0 && at < Orders.Length ? Orders[at].order : RecipeOrder.Newest;
            }
        }

        /// <summary>The segmented switch over the list (x40 y110 w640 h44): a click picks an order; O or F2, the pad's View, step it.</summary>
        private void BuildOrderSwitch()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "recipe-order"); // this screen stays navy in every palette for now (JAK-214)
            var T = UiTheme.Current;
            var bar = Ui.Box(_root, 40, 110, 640, 44);
            bar.name = "RecipeOrder";
            Ui.Image(bar, T.Well);
            float w = 640f / Orders.Length;
            for (int i = 0; i < Orders.Length; i++)
            {
                var (order, name) = Orders[i];
                var seg = Ui.Box(bar, i * w + 2, 2, w - 4, 40);
                var fill = Ui.Image(seg, T.Button);
                Ui.Clickable(seg, () => SetOrder(order), style: HoverStyle.Button);
                var label = Ui.Text(seg, name, TextRole.Label, T.Text);
                label.font = Typography.Font(Face.Condensed);
                _orderSegments.Add((order, fill, label));
            }
        }

        /// <summary>Steps the order (O, F2, the pad's View): Newest, Strongest, Circuit, round.</summary>
        public void CycleOrder(int delta)
        {
            if (!CanReorder) return;
            int at = Array.FindIndex(Orders, o => o.order == _order);
            SetOrder(Orders[(at + delta + Orders.Length * 4) % Orders.Length].order);
        }

        /// <summary>
        /// The book is in front and takes the order keys (O, F2, the pad's View): not under its buy question, a recipe pack opening,
        /// a lesson being prepared, a text field being typed in, or a screen opened over it.
        /// </summary>
        private bool CanReorder => IsOpen && !_confirm.IsOpen && !_packOpen && Busy?.Invoke() != true && !ArrowNav.TypingSomewhere()
                                   && ArrowNav.InFront(_root, _detail);

        /// <summary>Another order: kept (PlayerPrefs), the groups worked out again, the same recipe selected and in view.</summary>
        private void SetOrder(RecipeOrder order)
        {
            if (!IsOpen) return;
            var keep = _recipes.Count > 0 && _mine == null ? _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)].Key : null;
            _order = order;
            PlayerPrefs.SetInt(OrderPref, Array.FindIndex(Orders, o => o.order == order));
            PlayerPrefs.Save();
            Regroup();
            int at = keep == null ? -1 : _recipes.FindIndex(r => r.Key == keep);
            _selected = Math.Max(0, at);
            _scrollToSelected = at >= 0;
            _scrollToTop = at < 0;
            Refresh();
        }

        /// <summary>The rows in this order's groups (RecipeBook.Ordered; strength: the deck's Elo, none when unrated).</summary>
        private void Regroup()
        {
            _groups.Clear();
            _recipes = new List<Recipe>();
            foreach (var g in RecipeBook.Ordered(Circuits, Profile, _order, r => _state.Ratings.TryGetValue(r.Deck, out var elo) ? (int?)Mathf.RoundToInt((float)elo) : null))
            {
                _groups.Add((g.Name == "GIFTS" && CampaignState.SecretsMutant("giftgroup") ? "UNLOCKED" : g.Name, _recipes.Count, g.Rows.Count));
                _recipes.AddRange(g.Rows);
            }
        }

        // ---- The list ----------------------------------------------------------------------------------

        private void Refresh()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "recipe-list"); // this screen stays navy in every palette for now (JAK-214)
            var unlocked = _recipes.Count(Unlocked);
            int fresh = _recipes.Count(r => Unlocked(r) && !Profile.Seen.Contains(RecipeBook.SeenKey(r)));
            var mine = _state.MyRecipes.Names;
            if (_mine != null && !mine.Contains(_mine)) _mine = null;
            _header.text = $"{unlocked} of {_recipes.Count} recipes unlocked" + (mine.Count > 0 ? $"   ·   {mine.Count} of your own" : "")
                           + (fresh > 0 ? $"   <color=#7BD88F>{fresh} new</color>" : "");
            var T = UiTheme.Current;
            foreach (var (order, fill, label) in _orderSegments)
            {
                bool on = order == _order;
                fill.color = on ? T.TabOn : T.Button;
                Typography.Weight(label, on);
                label.color = on ? T.Text : T.TextSoft;
            }

            for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);
            float y = 0;
            // MY RECIPES: first in Circuit order (as before); below the unlocked recipes in Newest and Strongest.
            bool mineDrawn = false;
            if (_order == RecipeOrder.Circuit) { y = DrawMine(mine, y); mineDrawn = true; }
            foreach (var (name, start, count) in _groups)
            {
                if (!mineDrawn && name == "LOCKED") { y = DrawMine(mine, y); mineDrawn = true; }
                if (name.Length > 0)
                {
                    var heading = Ui.Text(Ui.Box(_list, 6, y + 8, 620, 28), $"{name}  <color=#8A93A6>{count}</color>", TextRole.Small, Ui.Hex("#FFC940"), TextAnchor.MiddleLeft);
                    heading.supportRichText = true;
                    Typography.Strong(heading);
                    y += 40;
                }
                string band = "";
                for (int i = start; i < start + count; i++)
                {
                    var r = _recipes[i];
                    // Circuit order keeps today's band headings (its group "" holds circuit recipes only: a gift's Circuit is -1).
                    if (name.Length == 0 && Circuits.All[r.Circuit].Band != band)
                    {
                        band = Circuits.All[r.Circuit].Band;
                        var heading = Ui.Text(Ui.Box(_list, 6, y + 8, 620, 28), band.ToUpperInvariant(), TextRole.Small, Ui.Hex("#FFC940"), TextAnchor.MiddleLeft);
                        Typography.Strong(heading);
                        y += 40;
                    }
                    if (i == _selected) _rowTop = y;
                    DrawRow(i, r, y);
                    y += Row;
                }
            }
            if (!mineDrawn) y = DrawMine(mine, y);
            _list.sizeDelta = new Vector2(0, y);
            ShowDetail();
            if (_scrollToTop)
            {
                _scrollToTop = false;
                Canvas.ForceUpdateCanvases();
                _scroll.verticalNormalizedPosition = 1;
            }
            if (_scrollToSelected)
            {
                _scrollToSelected = false;
                Canvas.ForceUpdateCanvases();
                var max = Mathf.Max(1, y - _scroll.viewport.rect.height);
                _scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((_rowTop - _scroll.viewport.rect.height / 2) / max);
            }
        }

        private void DrawRow(int index, Recipe r, float y)
        {
            bool open = Unlocked(r);
            bool fresh = open && !Profile.Seen.Contains(RecipeBook.SeenKey(r));
            var row = Ui.Box(_list, 0, y, 630, Row - 6);
            Ui.Image(row, index == _selected ? Ui.Hex("#2E3A55") : open ? Ui.Hex("#1E2535") : Ui.Hex("#161A22"));
            // Their face in a round window (dark until unlocked).
            var face = Ui.Box(row, 8, 6, 64, 64);
            Ui.Image(face, Ui.Hex("#232A3A")).raycastTarget = false;
            face.gameObject.AddComponent<RectMask2D>();
            if (Portraits.PlaceHead(face, r.Owner.Id) && face.GetChild(face.childCount - 1).GetComponent<RawImage>() is RawImage portrait)
                portrait.color = open ? Color.white : new Color(0.18f, 0.18f, 0.22f);
            var deck = open ? Load(r) : null;
            var name = Ui.Text(Ui.Box(row, 84, 8, 380, 30), open ? Title(r, deck) : "???", TextRole.Label, open ? Color.white : new Color(1, 1, 1, 0.45f), TextAnchor.MiddleLeft);
            Typography.Strong(name);
            // An open recipe's owner line ends with the deck's strength (none when it isn't rated).
            var stars = open ? StrengthText.Stars(DeckStrength.StarsFor(_state.Ratings, r.Deck), UiTheme.Current) : "";
            Ui.OneLine(Ui.Text(Ui.Box(row, 84, 40, 400, 26), open ? $"{r.Owner.Name}{(r.Boss ? "  ·  <color=#FFC940>boss</color>" : "")}{(stars.Length > 0 ? "  ·  " + stars : "")}" : $"Beat {r.Owner.Name} in {r.Where}",
                TextRole.Caption, new Color(0.72f, 0.76f, 0.84f, open ? 1 : 0.6f), TextAnchor.MiddleLeft)).supportRichText = true;
            if (open && deck != null)
            {
                var (owned, wanted) = Ownership(r, deck);
                float frac = wanted == 0 ? 0 : (float)owned / wanted;
                var back = Ui.Box(row, 490, 30, 120, 12);
                Ui.Image(back, new Color(0, 0, 0, 0.5f)).raycastTarget = false;
                Ui.Image(Ui.Box(back, 0, 0, 120 * frac, 12), frac >= 1 ? Ui.Hex("#7BD88F") : Ui.Hex("#5FA8E8")).raycastTarget = false;
                Ui.Text(Ui.Box(row, 490, 44, 120, 22), $"own {Mathf.RoundToInt(frac * 100)}%", TextRole.Caption, new Color(0.8f, 0.84f, 0.92f));
            }
            else if (!open)
            {
                var lockIcon = Ui.Box(row, 560, 22, 32, 32).gameObject.AddComponent<RawImage>();
                lockIcon.texture = Icons.For("lock");
                lockIcon.color = new Color(0.6f, 0.63f, 0.7f);
                lockIcon.raycastTarget = false;
            }
            if (fresh)
            {
                var tag = Ui.Box(row, 490, 6, 50, 20);
                Ui.Image(tag, Ui.Hex("#2F8F4A")).raycastTarget = false;
                Typography.Strong(Ui.Text(tag, "NEW", TextRole.Caption, Color.white));
            }
            Ui.Clickable(row, () => { _selected = index; _mine = null; Refresh(); }, hover: () => _keys.Point(index), style: HoverStyle.Row);
            ArrowNav.MarkRow(row, index);
        }

        /// <summary>The list scrolled so a point <paramref name="top"/> layout px down it sits near the viewport's top.</summary>
        private void ScrollTo(float top)
        {
            Canvas.ForceUpdateCanvases();
            var max = Mathf.Max(1, _list.sizeDelta.y - _scroll.viewport.rect.height);
            _scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(top / max);
        }

        // ---- The keyboard ------------------------------------------------------------------------------

        // Up/down (or the d-pad) move the highlight through the recipes, as a click on a row would (ArrowNav); left/right turn
        // the page (a list's height of rows); the list scrolls to it. Enter on an unlocked recipe you don't own all of asks
        // "Buy a recipe pack of X for N DP?" (KeyConfirm: a second Enter buys as the pack button does, Escape cancels).
        // Build, "Buy what's missing" and the rest stay clicks.
        private readonly ArrowNav _keys = new ArrowNav();
        private readonly KeyConfirm _confirm = new KeyConfirm();

        /// <summary>For checks: the keyboard's buy question as shown ("" when none is up).</summary>
        public string DebugConfirm => _confirm.Question;

        private void Update()
        {
            if (!IsOpen) { _confirm.Close(); return; }
            if (Busy?.Invoke() == true) return;
            if (_packOpen) { _confirm.Close(); return; } // a recipe pack opening over the book: its keys are the pack screen's
            ArrowNav.DropButtonFocus(_root); // a clicked Build or pack button mustn't take Enter
            if (_confirm.Update()) return;
            // O or F2: the next order (not while a name is typed in, or while something covers the book).
            if (OrderKey() && CanReorder) { CycleOrder(+1); return; }
            var k = _keys.Read(_root, _detail);
            if (k.Move != Vector2Int.zero && _recipes.Count == 0) ArrowNav.ReportEdge(); // nothing to step: the pad's frame may go out
            if (!k.Any || _recipes.Count == 0) return;
            int to = -1;
            int from = k.Move != Vector2Int.zero ? _keys.From(_selected, _recipes.Count) : _selected; // on from the row the mouse last pointed at
            if (k.Move.y != 0) to = ArrowNav.NextRow(_recipes.Count, from, k.Move.y, _ => true);
            else if (k.Move.x != 0)
            {
                // A page: as many rows as the list shows, to the first or last recipe at the ends.
                int page = Mathf.Max(1, Mathf.FloorToInt(_scroll.viewport.rect.height / Row));
                int next = Mathf.Clamp(from + k.Move.x * page, 0, _recipes.Count - 1);
                if (next != _selected) to = next;
                else ArrowNav.ReportEdge(); // the first or last page already
            }
            if (to >= 0)
            {
                _mine = null;
                _selected = to;
                _scrollToSelected = true;
                Refresh();
                return;
            }
            if (k.Enter && _mine == null) AskToBuyPack(); // your own recipes sell nothing
        }

        private static bool OrderKey()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && (k.oKey.wasPressedThisFrame || k.f2Key.wasPressedThisFrame)) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.O) || Input.GetKeyDown(KeyCode.F2);
#endif
        }

        // ---- For checks: the order ----

        /// <summary>For checks: the order shown, the groups ("NAME: key, key"), the group a recipe is in ("" in Circuit order, null when not listed).</summary>
        public RecipeOrder DebugOrder => _order;
        public List<string> DebugGroups => _groups.Select(g => $"{g.name}: {string.Join(", ", _recipes.Skip(g.start).Take(g.count).Select(r => r.Key))}").ToList();
        public string? DebugGroupOf(string key)
        {
            int at = _recipes.FindIndex(r => r.Key == key);
            if (at < 0) return null;
            foreach (var g in _groups) if (at >= g.start && at < g.start + g.count) return g.name;
            return null;
        }
        /// <summary>For checks: the list's scroll (1 at the top), where MY RECIPES' heading is (layout px from the list's top), the Import button.</summary>
        public float DebugScrollTop => _scroll.verticalNormalizedPosition;
        /// <summary>For checks: asks to buy the selected recipe's pack as Enter does (its question up; false when none is offered).</summary>
        public bool DebugAskPack() { AskToBuyPack(); return _confirm.IsOpen; }
        public void DebugCloseConfirm() => _confirm.Close();
        public float DebugMineTop => _mineTop;
        public RectTransform DebugImportButton => (RectTransform)_import.transform;
        /// <summary>For checks: picks an order as a click on its segment does.</summary>
        public void DebugSetOrder(RecipeOrder order) => SetOrder(order);

        /// <summary>Enter on a recipe: its recipe pack asked first (KeyConfirm), then bought as the pack button buys it.</summary>
        private void AskToBuyPack()
        {
            var r = _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)];
            if (!Unlocked(r) || _state.Printings == null || Load(r) is not Deck deck) return;
            var (owned, wanted) = Ownership(r, deck);
            if (wanted == 0 || owned >= wanted) return; // the detail offers no pack then
            int price = PackPrice(r);
            if (Profile.Dp < price) { BuyRecipePack(r, deck); return; } // its own line says why
            _confirm.Open(_root, $"Buy a recipe pack of <b>{Title(r, deck)}</b> for {price:N0} DP?", "Buy", () => BuyRecipePack(r, deck));
        }

        /// <summary>For checks: the index of the recipe selected.</summary>
        public int DebugSelectedIndex => _selected;

        /// <summary>For checks: the recipe selected (its deck).</summary>
        public string DebugSelectedDeck => _recipes.Count == 0 ? "" : _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)].Deck;

        // ---- One recipe --------------------------------------------------------------------------------

        private void ShowDetail()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "recipe-detail"); // this screen stays navy in every palette for now (JAK-214)
            for (int i = _detail.childCount - 1; i >= 0; i--) Destroy(_detail.GetChild(i).gameObject);
            if (_mine != null) { ShowMine(_mine); return; }
            if (_recipes.Count == 0) return;
            var r = _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)];
            bool open = Unlocked(r);
            var figure = Ui.Box(_detail, 16, 16, 230, 330);
            if (Portraits.Place(figure, r.Owner.Id) && figure.GetChild(figure.childCount - 1).GetComponent<RawImage>() is RawImage body && !open)
                body.color = new Color(0.12f, 0.12f, 0.16f);

            if (!open)
            {
                Typography.Strong(Ui.Text(Ui.Box(_detail, 270, 30, 880, 50), "Locked recipe", TextRole.Title, Color.white, TextAnchor.MiddleLeft));
                var how = Ui.Text(Ui.Box(_detail, 270, 90, 880, 120),
                    $"Beat <b>{r.Owner.DisplayName}</b> in <b>{r.Where}</b> ({Circuits.All[r.Circuit].Band}) to unlock the deck they play there.\n\n"
                    + (Circuits.IsUnlocked(r.Circuit, Profile) ? "That circuit is open now." : $"That circuit opens later on the map."),
                    TextRole.Body, new Color(0.82f, 0.85f, 0.92f), TextAnchor.UpperLeft);
                how.supportRichText = true;
                return;
            }

            if (Profile.Seen.Add(RecipeBook.SeenKey(r))) _state.Save();
            var deck = Load(r);
            if (deck == null)
            {
                Ui.Text(Ui.Box(_detail, 270, 30, 880, 50), $"{r.Deck} (deck file missing)", TextRole.Subhead, Color.white, TextAnchor.MiddleLeft);
                return;
            }
            var list = List(r);
            var title = Ui.Text(Ui.Box(_detail, 270, 18, 890, 46), Title(r, deck), TextRole.Title, Color.white, TextAnchor.MiddleLeft);
            Typography.Strong(title);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 18;
            title.resizeTextMaxSize = UiTheme.Size(TextRole.Title);
            var era = deck.Note("era");
            var by = Ui.Text(Ui.Box(_detail, 270, 64, 890, 26),
                // The strength first, then whose deck and where (a long line takes two, below).
                (DeckStrength.StarsFor(_state.Ratings, r.Deck) is int strength && strength > 0 ? "Strength " + StrengthText.Stars(strength, UiTheme.Current) + "  ·  " : "")
                + $"{r.Owner.DisplayName}'s deck  ·  {r.Where}" + (era.Length > 0 ? $"  ·  <color=#FFC940>{era}{(deck.Note("tier").Length > 0 ? $", {deck.Note("tier")}" : "")}</color>" : ""),
                TextRole.Small, new Color(0.75f, 0.78f, 0.86f), TextAnchor.MiddleLeft);
            by.supportRichText = true;
            // A line too long for its box (a former recipe's "where", a long circuit name) takes two, broken at a separator at its
            // size; the ban line and the story move down by that line (the story keeps its bottom, as it fits itself).
            float grow = BreakAtSeparator(by, 890) ? 20 : 0;
            if (grow > 0) by.rectTransform.sizeDelta = new Vector2(890, 26 + grow);
            // As a loaner today: what the current circuit's ban list does to it.
            var now = _state.ListFor(_state.CurrentCircuit);
            var changes = now == null || now.Name == list.Name ? new List<string>() : _state.LoanerChanges(r.Deck, _state.CurrentCircuit).Where(c => c.StartsWith("Removed")).ToList();
            var banLine = Ui.Text(Ui.Box(_detail, 270, 90 + grow, 890, 24), (list != Banlist.None ? $"Ban list: {list.Name}"
                    : _state.Profile?.EraLimited == true ? "Plays with no ban list (house rules)." : "Lent as built: ban lists only apply in era-limited play.")
                + (now == null || now.Name == list.Name ? "" : changes.Count == 0 ? $"   ·   As a loaner under {now.Name}: unchanged"
                    : $"   ·   As a loaner under {now.Name}: <color=#FF8A8A>{string.Join(", ", changes.Take(2).Select(c => c.Replace("Removed ", "−")))}{(changes.Count > 2 ? $" (+{changes.Count - 2})" : "")}</color>"),
                TextRole.Caption, Ui.Hex("#E3A21A"), TextAnchor.MiddleLeft);
            banLine.supportRichText = true;
            banLine.resizeTextForBestFit = true;
            banLine.resizeTextMinSize = UiTheme.Floor;
            banLine.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);

            // Its story, from the deck's notes.
            var about = deck.Note("about");
            var why = deck.Note("why");
            var story = about.Length > 0 || why.Length > 0
                ? (about.Length > 0 ? $"<b>How it worked:</b> {about}\n" : "") + (why.Length > 0 ? $"<b>Why it mattered:</b> {why}" : "")
                : $"<i>\"{r.Owner.Intro}\"</i>\n{DeckRules.Breakdown(deck.Main, _cards)}";
            var storyText = Ui.Text(Ui.Box(_detail, 270, 120 + grow, 600, 140 - grow), story, TextRole.Small, new Color(0.86f, 0.88f, 0.93f), TextAnchor.UpperLeft);
            storyText.supportRichText = true;
            storyText.resizeTextForBestFit = true;
            storyText.resizeTextMinSize = UiTheme.Floor;
            storyText.resizeTextMaxSize = UiTheme.Size(TextRole.Small);

            // How much of it you own.
            var (owned, wanted) = Ownership(r, deck);
            float frac = wanted == 0 ? 0 : (float)owned / wanted;
            Ui.Text(Ui.Box(_detail, 270, 268, 300, 24), "YOU OWN", TextRole.Caption, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft);
            var bar = Ui.Box(_detail, 270, 294, 600, 18);
            Ui.Image(bar, new Color(0, 0, 0, 0.5f));
            Ui.Image(Ui.Box(bar, 0, 0, 600 * frac, 18), frac >= 1 ? Ui.Hex("#7BD88F") : Ui.Hex("#5FA8E8")).raycastTarget = false;
            Ui.Text(Ui.Box(_detail, 884, 288, 270, 30), $"{owned} of {wanted} cards ({Mathf.RoundToInt(frac * 100)}%)", TextRole.Small, Color.white, TextAnchor.MiddleLeft);
            // Recipe packs: 9 of its cards (the missing ones first), or every missing card bought outright.
            if (_state.Printings != null && frac < 1)
            {
                var printings = _state.Printings;
                int year = _state.ShopYear;
                int packPrice = PackPrice(r);
                int complete = RecipeShop.CompletePrice(deck, Profile, list, year, printings, _cards, packPrice);
                var packRecipe = r;
                Ui.BoxButton(_detail, 270, 318, 280, 30, $"Recipe pack · {packPrice:N0} DP", () => BuyRecipePack(packRecipe, deck), TextRole.Label);
                if (complete > 0)
                    Ui.BoxButton(_detail, 560, 318, 310, 30, $"Buy what's missing · {complete:N0} DP", () => CompleteRecipe(packRecipe, deck), TextRole.Label);
            }
            // A Replay Lesson: the deck played by its owner, opened at its key turn.
            var lessonRecipe = r;
            Ui.BoxButton(_detail, 884, 186, 270, 36, "Customize as loaner", () => CustomizeLoaner(lessonRecipe, deck), TextRole.Label);
            Ui.BoxButton(_detail, 884, 228, 270, 36, $"▶ Watch {r.Owner.Name.Split(' ')[0]} play it", () => WatchLesson?.Invoke(lessonRecipe), TextRole.Label);

            // The list: each card once with its count; ones you're short of are dimmed with what you have.
            Ui.Text(Ui.Box(_detail, 16, 354, 600, 24), $"MAIN DECK {deck.Main.Count}   ·   EXTRA DECK {deck.Extra.Count}", TextRole.Caption, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft);
            var wants = AutoDeck.Wants(deck, list, _cards);
            var groups = deck.Main.Select(c => (c, extra: false)).Concat(deck.Extra.Select(c => (c, extra: true)))
                .GroupBy(x => Banlist.BaseCode(x.c, _cards)).Select(g => (code: g.First().c, key: g.Key, count: g.Count(), extra: g.First().extra)).ToList();
            var size = new Vector2(54, 79);
            int perRow = 19;
            for (int i = 0; i < groups.Count && i < perRow * 4; i++)
            {
                var (code, key, count, extra) = groups[i];
                var info = _cards.Get(code);
                float x = 16 + (i % perRow) * 60 + size.x / 2, y = 384 + (i / perRow) * 100 + size.y / 2;
                var card = info == null ? new FieldCard { Code = code } : new FieldCard
                {
                    Code = code, Type = info.Type, Level = info.Level, Attack = info.Attack, Defense = info.Defense, Position = 0x1, IsPublic = true,
                };
                var view = CardView.Create(_detail, new Vector2(x - 590, 445 - y), size, card, info, 0, true, null, offField: true);
                int have = Math.Min(count, Profile.Collection.Count(key));
                if (have < count) view.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;
                var label = Ui.Text(Ui.Placed("Count", _detail, new Vector2(x - 590, 445 - y - size.y / 2 - 10), new Vector2(60, 18)),
                    have < count ? $"<color=#FF8A8A>{have}/{count}</color>" : $"x{count}", TextRole.Caption, Color.white);
                label.supportRichText = true;
            }

            // What you're missing, and where to get it.
            var missing = wants.Where(w => Profile.Collection.Count(w.Key) < w.Value).ToList();
            // Five lines fit: four and "…and N more" when there are more than five.
            int listed = missing.Count > 5 ? 4 : missing.Count;
            var where = missing.Take(listed).Select(w =>
                $"<color=#FFFFFF>{_cards.Get(w.Key)?.Name ?? w.Key.ToString()}</color> x{w.Value - Profile.Collection.Count(w.Key)}: {WhereToGet(w.Key)}");
            var missingText = Ui.Text(Ui.Box(_detail, 16, 790, 820, 92), "", TextRole.Caption, new Color(0.84f, 0.87f, 0.93f), TextAnchor.UpperLeft);
            missingText.supportRichText = true;
            FitMissing(missingText, missing.Count, where.ToList());

            var recipe = r;
            Ui.BoxButton(_detail, 850, 792, 310, 42, "Build this deck", () => BuildDeck(recipe, deck), TextRole.Label).targetGraphic.color = Ui.Hex("#B8432F");
            if (missing.Count > 0) Ui.BoxButton(_detail, 850, 840, 310, 42, "Add missing to wishlist", () => Wish(recipe, deck), TextRole.Label);
        }

        private string WhereToGet(uint baseCode) => _state.WhereToGet(baseCode);

        /// <summary>
        /// The missing cards under a recipe: the header, then as many of <paramref name="lines"/> as fit the box (wrapped
        /// lines counted) and "…and N more" for the rest; or the all-owned line.
        /// </summary>
        private static void FitMissing(Text t, int total, List<string> lines)
        {
            if (total == 0) { t.text = "<color=#7BD88F>You own every card in this recipe.</color>"; return; }
            string head = $"<color=#FF8A8A>Missing {total} card{(total == 1 ? "" : "s")}:</color>";
            float room = t.rectTransform.rect.height;
            for (int k = lines.Count; k >= 0; k--)
            {
                t.text = head + (k > 0 ? "\n" + string.Join("\n", lines.Take(k)) : "") + (total > k ? $"\n…and {total - k} more" : "");
                if (k == 0 || t.preferredHeight <= room + 0.5f) return;
            }
        }

        /// <summary>
        /// A custom loaner: the recipe (adjusted for the current ban list) saved as a deck you can edit with its own cards
        /// plus yours. It's still a loaner (half DP, no Ban Passes).
        /// </summary>
        private void CustomizeLoaner(Recipe r, Deck deck)
        {
            var name = _state.CustomizeLoaner(r.Deck, Title(r, deck));
            _status.text = $"Saved <b>{name}</b>. "
                + (_state.Profile?.EraLimited == true ? "Swap out what the ban list took using its own cards and yours" : "Change it using its own cards and yours")
                + "; pick it on the versus screen (half DP, like any loaner).";
            _root.gameObject.SetActive(false);
            EditDeck?.Invoke(name);
        }

        /// <summary>
        /// A recipe pack: 9 of the recipe's cards, the ones you're missing first. It opens on the pack screen over the book
        /// (owner decision 7, REWARDS-UI 3.4): the wrapper, the reveal, "Another · {price} DP" and Done back to the book, whose
        /// status line says what the last pack gave, as before. With no pack screen it's only that line.
        /// </summary>
        private void BuyRecipePack(Recipe r, Deck deck)
        {
            int packPrice = PackPrice(r);
            if (Profile.Dp < packPrice)
            {
                _status.text = $"<color=#FF8A8A>Not enough DP:</color> a recipe pack for this deck costs {packPrice:N0} DP, you have {Profile.Dp:N0}.";
                return;
            }
            var screen = PackScreen;
            if (screen == null)
            {
                OpenOne(r, deck, packPrice);
                Sounds.Play("rare", 0.6f);
                Refresh();
                return;
            }
            _packOpen = true;
            screen.OpenRecipePack(Title(r, deck), packPrice, () => OpenOne(r, deck, packPrice), () =>
            {
                _packOpen = false;
                if (IsOpen) Refresh();
            }, () => Wanting(r, deck));
        }

        /// <summary>
        /// Buys and opens one recipe pack (RecipeShop.OpenPack: Profile.Spend, its refund), saves, sets the status line and
        /// checks the sets; the pulls as the pack screen shows them (a 4th identical copy, which the shop sold, not kept), or
        /// null when DP are short.
        /// </summary>
        private List<(Pull pull, bool isNew, Added added)>? OpenOne(Recipe r, Deck deck, int packPrice)
        {
            // A complete recipe sells no pack (the detail offers none then): nothing bought, as with DP short.
            if (Profile.Dp < packPrice || !Wanting(r, deck)) return null;
            // Each of the recipe's cards' copies before the pack: a pull is kept while the count grew by that much (counted
            // before CheckSets, whose set rewards could add copies of the same cards).
            var before = AutoDeck.Wants(deck, List(r), _cards).Keys.ToDictionary(c => c, c => Profile.Collection.Count(c));
            var pulls = RecipeShop.OpenPack(deck, Profile, List(r), _state.ShopYear, _state.Printings!, _cards, _rng, packPrice);
            var grew = pulls.Select(p => p.pull.Code).Distinct()
                .ToDictionary(c => c, c => Profile.Collection.Count(c) - (before.TryGetValue(c, out var n) ? n : 0));
            _state.Save();
            var names = pulls.Select(p => (_cards.Get(p.pull.Code)?.Name ?? "?") + (p.isNew ? " <color=#7BD88F>NEW</color>" : ""));
            _status.text = $"<b>Recipe pack ({Title(r, deck)}):</b> {string.Join(", ", names)}.  {Profile.Dp:N0} DP left.";
            if (_state.CheckSets() is { Length: > 0 } sets) _status.text += $"  <color={UiTheme.Current.GoldSoftHex}>{sets}</color>";
            var kept = KeptPulls(pulls.Select(p => p.pull.Code).ToList(), grew);
            return pulls.Select((p, i) => (p.pull, p.isNew, new Added(kept[i], null, 0))).ToList();
        }

        /// <summary>
        /// Which pulls were kept, in order, from how much each card's count grew: the first that many pulls of a card were kept,
        /// the rest were 4th identical copies the shop sold.
        /// </summary>
        public static List<bool> KeptPulls(IReadOnlyList<uint> codes, IReadOnlyDictionary<uint, int> grew)
        {
            var left = grew.ToDictionary(g => g.Key, g => g.Value);
            var kept = new List<bool>();
            foreach (var code in codes)
            {
                bool k = left.TryGetValue(code, out var n) && n > 0;
                if (k) left[code] = n - 1;
                kept.Add(k);
            }
            return kept;
        }

        /// <summary>The recipe still wants cards you don't own (what the detail's pack button and Enter go by).</summary>
        private bool Wanting(Recipe r, Deck deck)
        {
            var (owned, wanted) = Ownership(r, deck);
            return wanted > 0 && owned < wanted;
        }

        /// <summary>A recipe pack is open on the pack screen over the book.</summary>
        private bool _packOpen;

        /// <summary>The pack screen (the shop's opening), on the same host as the book.</summary>
        private ShopScreen? PackScreen => _packScreen != null ? _packScreen : _packScreen = GetComponent<ShopScreen>();
        private ShopScreen? _packScreen;

        /// <summary>The book closing (or stepping aside) closes a recipe pack open over it, as its Done would.</summary>
        private void ClosePack()
        {
            if (!_packOpen) return;
            PackScreen?.CloseOver();
            _packOpen = false;
        }

        /// <summary>For checks: a recipe pack is open on the pack screen over the book.</summary>
        public bool DebugPackOpen => _packOpen;

        /// <summary>Buys every card the recipe still needs, at a price by rarity.</summary>
        private void CompleteRecipe(Recipe r, Deck deck)
        {
            int price = RecipeShop.CompletePrice(deck, Profile, List(r), _state.ShopYear, _state.Printings!, _cards, PackPrice(r));
            if (Profile.Dp < price)
            {
                _status.text = $"<color=#FF8A8A>Not enough DP:</color> the missing cards cost {price:N0} DP, you have {Profile.Dp:N0}. Recipe packs are the cheaper way.";
                return;
            }
            int added = RecipeShop.Complete(deck, Profile, List(r), _state.ShopYear, _state.Printings!, _cards, PackPrice(r));
            _state.Save();
            _status.text = $"Bought {added} card{(added == 1 ? "" : "s")} for {Title(r, deck)} ({price:N0} DP). Build this deck to play it as your own.";
            if (_state.CheckSets() is { Length: > 0 } sets) _status.text += $"  <color={UiTheme.Current.GoldSoftHex}>{sets}</color>";
            Sounds.Play("level_up", 0.6f);
            Refresh();
        }

        private System.Random _rng = new System.Random();

        /// <summary>For checks: the next recipe packs' rng, seeded.</summary>
        public void DebugSeed(int seed) => _rng = new System.Random(seed);

        /// <summary>For checks: "Buy what's missing" on the selected recipe (its DP added first); false when it has nothing to buy.</summary>
        public bool DebugComplete()
        {
            var r = _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)];
            var deck = Load(r);
            if (deck == null || _state.Printings == null) return false;
            int price = RecipeShop.CompletePrice(deck, Profile, List(r), _state.ShopYear, _state.Printings, _cards, PackPrice(r));
            if (price <= 0) return false;
            Profile.Earn(Ledger.Debug, price);
            CompleteRecipe(r, deck);
            return true;
        }

        /// <summary>For checks: buys a recipe pack for the selected recipe; returns the DP it cost (0 if it couldn't).</summary>
        public int DebugRecipePack()
        {
            var r = _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)];
            var deck = Load(r);
            if (deck == null || _state.Printings == null) return 0;
            int before = Profile.Dp;
            BuyRecipePack(r, deck);
            return before - Profile.Dp;
        }

        /// <summary>For checks: the outright price of the selected recipe's missing cards.</summary>
        public int DebugCompletePrice()
        {
            var r = _recipes[Mathf.Clamp(_selected, 0, _recipes.Count - 1)];
            var deck = Load(r);
            return deck == null || _state.Printings == null ? 0 : RecipeShop.CompletePrice(deck, Profile, List(r), _state.ShopYear, _state.Printings, _cards, PackPrice(r));
        }

        private void Wish(Recipe r, Deck deck)
        {
            Profile.Wishlist.Clear();
            foreach (var w in AutoDeck.Wants(deck, List(r), _cards)) Profile.Wishlist[w.Key] = w.Value;
            Profile.WishlistFor = r.Deck;
            _state.Save();
            _status.text = $"<color=#7BD88F>Wishlist set to {Title(r, deck)}.</color> The Card Shop ranks its packs by these cards, and the Card Trader lists them first.";
            // Bounties claimed before there was a Recipe are paid from it now (card unlocks).
            if (_state.PayOwed() is { Length: > 0 } paid) _status.text += $"  <color={UiTheme.Current.GoldSoftHex}>{paid}</color>";
        }

        private void BuildDeck(Recipe r, Deck recipe)
        {
            var result = AutoDeck.FromRecipe(recipe, Profile.Collection, List(r), _cards);
            var deck = result.Deck;
            // (Named as the library saves it: a title like "Ryzeal / Mitsurugi Ryzeal" loses its slash.)
            var file = DeckLibrary.SafeName(Title(r, recipe));
            var name = $"{file} (recipe)";
            for (int n = 2; _library.Contains(name); n++) name = $"{file} (recipe {n})";
            deck.Name = name;
            deck.Campaign = true;
            deck.Notes["recipe"] = r.Deck; // it plays by its recipe's playbook
            _library.Save(deck);
            Profile.Deck = name;
            _state.Save();
            _status.text = $"Built <b>{name}</b> from your cards ({result.Changes.Count - 1} changes for cards you're missing). It's now your campaign deck.";
            _root.gameObject.SetActive(false);
            EditDeck?.Invoke(name);
        }

        /// <summary>For automated checks: selects a recipe by deck name and returns whether it's unlocked.</summary>
        public bool DebugSelect(string deck)
        {
            // The deck's first recipe in circuit order (whose deck it is when several duelists play it), whatever the order shown.
            var first = RecipeBook.All(Circuits).Concat(RecipeBook.Gifts(Circuits, Profile)).FirstOrDefault(r => r.Deck == deck && (!r.Former || Unlocked(r)));
            _selected = Math.Max(0, first == null ? -1 : _recipes.FindIndex(r => r.Key == first.Key));
            _scrollToSelected = true;
            Refresh();
            return Unlocked(_recipes[_selected]);
        }

        private const string Separator = "  ·  ";

        /// <summary>The text's width on one line, as drawn at the current size (layout px).</summary>
        private static float LineWidth(Text t, string text)
        {
            var settings = t.GetGenerationSettings(new Vector2(100000, 0));
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            return new TextGenerator().GetPreferredWidth(text, settings) / t.pixelsPerUnit;
        }

        /// <summary>
        /// When <paramref name="t"/> is wider than <paramref name="width"/>, breaks it into two lines at the last separator whose first
        /// part fits (never mid-word). True when it broke the line.
        /// </summary>
        private static bool BreakAtSeparator(Text t, float width)
        {
            var text = t.text;
            if (LineWidth(t, text) <= width) return false;
            for (int at = text.LastIndexOf(Separator, StringComparison.Ordinal); at > 0; at = text.LastIndexOf(Separator, at - 1, StringComparison.Ordinal))
                if (LineWidth(t, text.Substring(0, at)) <= width)
                {
                    t.text = text.Substring(0, at) + "\n" + text.Substring(at + Separator.Length);
                    return true;
                }
            return false;
        }

        /// <summary>For automated checks: the recipes listed, in order.</summary>
        public IReadOnlyList<Recipe> DebugRecipes => _recipes;

        /// <summary>For automated checks: selects a listed recipe by its key (owner|deck); false when it isn't listed.</summary>
        public bool DebugSelectKey(string key)
        {
            int at = _recipes.FindIndex(r => r.Key == key);
            if (at < 0) return false;
            _selected = at;
            _scrollToSelected = true;
            Refresh();
            return true;
        }

        /// <summary>For automated checks: presses Build on the selected recipe.</summary>
        public void DebugBuild()
        {
            var r = _recipes[_selected];
            if (Load(r) is Deck deck) BuildDeck(r, deck);
        }

        public int DebugCount(out int unlocked)
        {
            unlocked = _recipes.Count(Unlocked);
            return _recipes.Count;
        }
    }
}
