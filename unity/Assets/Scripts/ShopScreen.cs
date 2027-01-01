using System;
using System.Collections;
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
    /// The card shop, Gus's Cards (SHOP-REWORK-SPEC-2026-11-01): one list in sections (<see cref="ShopShelves"/>): the
    /// featured shelf for your current circuit (the sets its opponents play from, and soon rows that open with levels),
    /// New arrivals, Gus's house packs of the decks you're about to face, the OCG imports (from the Expert band on, not
    /// in era-limited play) and the back shelves (every other set on sale, collapsed). A set's detail says why it's
    /// there (your wishlist, who plays its cards, your decks), its set progress and its odds; featured sets sell boxes
    /// of 24. Opening a pack lays out its cards face down; click them (or Reveal all) to flip them. Hits glow before they
    /// turn over and burst when they do, and every kept card says why it matters. Gus and Kit speak in the status bar
    /// and under a big pull (<see cref="ShopVoice"/>).
    /// </summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        private const int PerPage = 11;

        private CampaignState _state = null!;
        private ICardDataProvider _cards = null!;
        private RectTransform _root = null!, _list = null!, _detail = null!, _opening = null!, _packCards = null!;
        private Text _plate = null!, _dp = null!, _meta = null!, _pageLabel = null!, _status = null!, _openingTitle = null!, _openingSummary = null!;
        /// <summary>Under the set's name: a set this pack completed (Gus frames a card and a poster), a Prize Pack's slab odds; empty otherwise.</summary>
        private Text _openingUnlocks = null!;
        /// <summary>Under the summary: Gus or Kit on the pack's best pull, the box, a Prize Pack's slab.</summary>
        private Text _openingVoice = null!;
        /// <summary>Copies the last pack's set completion paid (beside the pack's own cards).</summary>
        private int _unlockCopies;
        private Button _openAnother = null!;
        private GameObject _revealAll = null!;
        private System.Random _rng = new System.Random();
        private readonly List<PackCard> _pack = new List<PackCard>();

        // This visit's list: the shelves, the rows shown (headers included), the pick, the back shelves open or not.
        private ShopShelves? _shelves;
        private TagContext? _tags;
        private List<ShelfRow> _rows = new List<ShelfRow>();
        private readonly Dictionary<PackSet, ShelfRow> _rowOf = new Dictionary<PackSet, ShelfRow>();
        // The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md 5 and 10), worked out at each Restock: today's Pick (lifted
        // into TODAY AT GUS'S; whether it came off the featured shelf, so it keeps its box), and the counter product today
        // (the Tournament Pack's set, never on OnSale). All null with the calendar off.
        private PackSet? _pick;
        private bool _pickFeatured;
        private PackSet? _productSet;
        private CalendarProduct? _product;
        private PackSet? _selected;
        /// <summary>The back shelves' row is selected (its line in the detail panel).</summary>
        private bool _backSelected;
        private bool _backOpen;
        private int _page;
        private string _filter = "";
        // Wishlist order: sets ranked by how many of your wishlist cards a pack gives (cached per opening of the shop).
        private bool _byWishlist;
        private Text _wishLabel = null!;
        private InputField _search = null!;
        private Dictionary<PackSet, double> _wishValue = new Dictionary<PackSet, double>();
        // A row's second line and a set's "Why this set", worked out once a visit.
        private readonly Dictionary<PackSet, string> _rowLine = new Dictionary<PackSet, string>();
        private readonly Dictionary<PackSet, List<string>> _why = new Dictionary<PackSet, List<string>>();
        // Gus's lines this visit: the status bar's, the featured shelf's, the odds block's, the back shelves'.
        private string _footer = "";
        private VoiceLine? _shelfLine, _oddsLine, _backLine;
        private bool _oddsPicked, _backPicked;
        /// <summary>This visit's previous pack had a pull line (the spacing rule).</summary>
        private bool _lastPackHadLine;

        public event Action? Closed;
        /// <summary>
        /// The Album on a set's checklist (JAK-39, owner decision 14): the detail's "Open in Album" button, or a click on the
        /// "41/144" of a set row.
        /// </summary>
        public event Action<PackSet>? AlbumClicked;
        /// <summary>The Card Trader button (spend Card Tokens on any card), the Structure Decks and the Recipe Book.</summary>
        public event Action? TraderClicked, StructureClicked, RecipeClicked;
        private Text _traderLabel = null!;

        /// <summary>
        /// After the Structure Decks, the Card Trader or the Recipe Book (a recipe pack bought there): the stock worked out
        /// again (set progress, tags, house packs), then the list and the detail shown, with the DP and token counts.
        /// </summary>
        public void RefreshHeader()
        {
            if (!IsOpen || _state.Profile == null) return;
            Restock();
            _rows = RowsNow();
            if (_backSelected) ShowBack();
            else if (_selected != null) Select(_selected);
            else ShowList();
        }
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        /// <summary>
        /// What the opening screen shows: a bought pack, a box's best pulls, a bracket's Prize Packs, a Recipe Book pack (over
        /// the book), or a check's showcase of given pulls.
        /// </summary>
        private enum Showing { Pack, Box, Prize, Recipe, Showcase, LastCall, Counter }
        private Showing _showing;

        private sealed class PackCard
        {
            public Pull Pull;
            public bool New, Revealed;
            /// <summary>Glows, bursts and plays the rare sounds (<see cref="PackOdds.IsHit"/>).</summary>
            public bool Hit;
            /// <summary>A box's promised card (shown last).</summary>
            public bool Topper;
            /// <summary>A Prize Pack's sealed slab: its grade (0 for every other card).</summary>
            public int Slab;
            /// <summary>Kept (a new version of a card you own, <see cref="Added.NewVersion"/>, or not), or a 4th identical copy turned into DP.</summary>
            public Added Added;
            /// <summary>Why the card matters: your wishlist, who plays it, your decks.</summary>
            public PackCardTags? Tags;
            public RectTransform Slot = null!, Back = null!, Face = null!;
            public RawImage? Glow;
            /// <summary>Shows the face-up card in the side panel (set as it turns over).</summary>
            public Action? Read;
            /// <summary>Where the card lies once dealt (its slot's place in the grid), and its fade (the deal, the spotlight's dim).</summary>
            public Vector2 Home;
            public CanvasGroup Group = null!;
            /// <summary>Its turn is a moment still running (started on <see cref="TurnFrame"/>); its face is drawn; its sounds are queued.</summary>
            public bool Turning, FaceShown, SoundsQueued;
            public int TurnFrame;
            public Coroutine? Routine;
            /// <summary>The NEW or NEW VERSION tag, which pops as the face shows.</summary>
            public RectTransform? Pop;
        }

        public void Init(CampaignState state, ICardDataProvider cards)
        {
            _state = state;
            _cards = cards;
            Build();
            _root.gameObject.SetActive(false);
        }

        /// <summary>Gauge &amp; Gilt's Grading Desk (grading, the Sell desk, the used market).</summary>
        public event Action? GradingClicked;
        private Text _deskLabel = null!;

        /// <summary>
        /// Opens the shop. <paramref name="visit"/>: a visit from the campaign (not coming back from the Grading Desk or a
        /// check): it counts for New arrivals (<see cref="Arrivals.Visit"/>), Gus's footer line plays, and the default pick
        /// is selected. Either way the stock is worked out again.
        /// </summary>
        public void Open(bool visit = true)
        {
            Fresh();
            var T = UiTheme.Current;
            _byWishlist = false;
            var profile = _state.Profile;
            int ready = profile == null ? 0 : GradingDesk.Ready(profile);
            _deskLabel.text = ready > 0 ? $"Grading Desk <color={T.GoodHex}>({ready})</color>" : "Grading Desk";
            _root.gameObject.SetActive(true);
            if (_opening.gameObject.activeSelf) { StopAllCoroutines(); EndMoments(); } // a pack left open: its moments end with it
            _lcPacks.Clear(); // Last call's packs not shown yet were opened at the buy: they're in the collection already
            _opening.gameObject.SetActive(false);
            if (_state.Shop == null || _state.Shop.Sets.Count == 0 || profile == null)
            {
                _status.text = "The shop needs the card-set data (StreamingAssets/printings.bin). See the README to generate it.";
                return;
            }
            var arrived = new List<int>();
            if (visit)
            {
                arrived = Arrivals.Visit(profile, _state.ShopYear);
                _shelfLine = null;
                _oddsPicked = _backPicked = false;
                _lastPackHadLine = false;
                _backOpen = false;
                _selected = null;
            }
            Restock();
            _plate.text = _state.Voice.Pick("header", profile, _state.Circuits, NoFill)?.Text ?? "CARD SHOP";
            _plate.fontSize = _plateSize;
            // With the weekday, the plate keeps a gap before the DP counter beside it (its box narrowed; "GUS'S CARDS" alone is the same).
            _plate.rectTransform.sizeDelta = new Vector2(Calendar != null ? 280 : 300, _plate.rectTransform.sizeDelta.y);
            if (Calendar is GameCalendar today)
            {
                // "GUS'S CARDS · FRIDAY", on one line in the plate (smaller for the longer days).
                _plate.text += " · " + GameCalendar.DayName(today.Weekday).ToUpperInvariant();
                // The part of the day (docs/dev/DAYTIME-SPEC-2026-12-02.md 4.5): "GUS'S CARDS · FRIDAY · LATE" while slots are on;
                // the longest ("WEDNESDAY · AFTERNOON") may shrink below Label, never below the floor.
                var slot = today.Slot;
                if (slot != null) _plate.text += " · " + slot.Name.ToUpperInvariant();
                Ui.OneLine(_plate, slot != null ? UiTheme.Floor : UiTheme.Size(TextRole.Label));
            }
            if (visit)
            {
                // Gus's line for the visit (an arrival takes it), and the featured shelf's (call after Visit: see ShopVoice.Footer).
                _footer = Say(_state.Voice.Footer(profile, _state.Circuits, arrived));
                var circuit = _shelves!.Shelf == FeaturedShelves.PostGame ? "" : _shelves.Shelf;
                _shelfLine = _state.Voice.Pick("shelf:" + _shelves.Shelf, profile, _state.Circuits, new Dictionary<string, string> { ["circuit"] = circuit });
                _state.Save();
                _status.text = _footer.Length > 0 ? _footer : StandingHelp;
            }
            Filter(_filter);
            if (_shelves!.OnSale.Count == 0) { _status.text = "No sets are open yet."; return; }
            var pick = _selected != null && (_shelves.OnSale.Contains(_selected) || _rowOf.ContainsKey(_selected)) ? _selected : _shelves.DefaultPick ?? _shelves.OnSale[0];
            Select(pick, page: true);
        }

        /// <summary>A visit (as <see cref="Open"/>) on the New arrivals shelf's first set (an unlock card's "Visit the shop").</summary>
        public void OpenOnNewArrivals()
        {
            Open();
            if (_shelves?.NewArrivals.FirstOrDefault(r => r.Set != null)?.Set is PackSet fresh && IsOpen) Select(fresh, page: true);
        }

        /// <summary>For checks: the set selected sits on the New arrivals shelf.</summary>
        public bool DebugOnNewArrivals => _selected != null && _shelves != null && _shelves.NewArrivals.Any(r => r.Set == _selected);

        public void Close()
        {
            StopMoments();
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        /// <summary>The shop going away with a pack open: its moments, due sounds and sweeps end (the opening stays as it is).</summary>
        private void StopMoments()
        {
            if (_opening == null || !_opening.gameObject.activeSelf) return;
            StopAllCoroutines();
            EndMoments();
        }

        /// <summary>
        /// Steps aside without <see cref="Closed"/>: the editor or a lesson opened from the Recipe Book over the shop (the
        /// shop's canvas is above the editor's). <see cref="Open"/> with visit: false brings it back.
        /// </summary>
        public void Hide()
        {
            StopMoments();
            if (_root != null) _root.gameObject.SetActive(false);
        }

        /// <summary>The standing help: shown when no line of Gus's has the status bar, and in the detail panel.</summary>
        private const string StandingHelp = "Pick a set on the left. Packs go straight into your collection; build with them in Campaign > Edit deck.";

        private static readonly IReadOnlyDictionary<string, string> NoFill = new Dictionary<string, string>();

        /// <summary>A shop line as it shows: the speaker's short name, then the line in quotes; a label ("-") as plain text.</summary>
        private string Say(VoiceLine? line)
        {
            if (line == null) return "";
            var T = UiTheme.Current;
            if (line.IsLabel) return line.Text;
            return $"<color={T.GoldSoftHex}>{_state.SpeakerName(line.Speaker)}</color>  {T.Paint($"\"{line.Text}\"", T.Quote)}";
        }

        // ---- Shop ------------------------------------------------------------------------------------

        private readonly PaletteRebuild _palette = new PaletteRebuild();

        /// <summary>Before an opening: built again when the player picked another palette since (<see cref="PaletteRebuild"/>).</summary>
        private void Fresh()
        {
            if (IsOpen || !_palette.Stale()) return;
            StopAllCoroutines(); // (a moment left running on the old opening)
            PaletteRebuild.Forget(this, _root);
            Build();
            _root.gameObject.SetActive(false);
        }

        private void Build()
        {
            var T = UiTheme.Current;
            _root = Ui.Overlay(transform, "Shop", 14);
            Ui.Image(_root, T.Base);
            Ui.TopBar(Ui.Box(_root, 0, 0, 1920, 90), T.Deep);
            _plate = Ui.Text(Ui.Box(_root, 40, 0, 300, 90), "CARD SHOP", TextRole.Title, T.Sign, TextAnchor.MiddleLeft);
            Typography.Strong(_plate);
            _plateSize = _plate.fontSize;
            _dp = Typography.Counter(Ui.Text(Ui.Box(_root, 340, 10, 490, 40), "", TextRole.Heading, T.Gold, TextAnchor.MiddleLeft));
            _meta = Ui.Text(Ui.Box(_root, 340, 50, 490, 30), "", TextRole.Small, T.TextDim, TextAnchor.MiddleLeft);
            _meta.resizeTextForBestFit = true;
            _meta.resizeTextMinSize = UiTheme.Floor;
            _meta.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            Ui.BoxButton(_root, 840, 22, 180, 46, "Recipe Book", () => RecipeClicked?.Invoke(), TextRole.Label);
            var desk = Ui.BoxButton(_root, 1032, 22, 200, 46, "Grading Desk", () => GradingClicked?.Invoke(), TextRole.Label);
            _deskLabel = desk.GetComponentInChildren<Text>();
            _deskLabel.supportRichText = true;
            Ui.BoxButton(_root, 1244, 22, 210, 46, "Structure Decks", () => StructureClicked?.Invoke(), TextRole.Label);
            var trader = Ui.BoxButton(_root, 1466, 22, 260, 46, "", () => TraderClicked?.Invoke(), TextRole.Label);
            _traderLabel = trader.GetComponentInChildren<Text>();
            Ui.BoxButton(_root, 1740, 22, 140, 46, "Back", Close, TextRole.Label);

            _search = Ui.Input(Ui.Box(_root, 40, 110, 630, 44), "Search sets: name or code (e.g. \"legend\", \"RA01\", \"2005\")", UiTheme.Size(TextRole.Small), v => Filter(v));
            if (!PaletteMutant.Is("typed")) _search.SetTextWithoutNotify(_filter); // (built again: the list is still filtered by it)
            var wish = Ui.BoxButton(_root, 680, 110, 180, 44, "", ToggleWishlist, TextRole.Label);
            _wishLabel = wish.GetComponentInChildren<Text>();
            _list = Ui.Box(_root, 40, 166, 820, PerPage * 70);
            Ui.BoxButton(_root, 40, 950, 140, 40, "< Prev", () => { _page--; ShowList(); }, TextRole.Label);
            _pageLabel = Ui.Text(Ui.Box(_root, 190, 950, 520, 40), "", TextRole.Small, T.Text);
            Ui.BoxButton(_root, 720, 950, 140, 40, "Next >", () => { _page++; ShowList(); }, TextRole.Label);

            _detail = Ui.Box(_root, 900, 110, 980, 880);
            Ui.Pane(_detail, T.Panel);
            _status = Ui.Text(Ui.Box(_root, 40, 1010, 1840, 50), "", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            _status.supportRichText = true;

            BuildOpening();
        }

        /// <summary>Works the visit's list out again: the shelves, the tags, and the rows' lines (after anything that changes them).</summary>
        private void Restock()
        {
            _shelves = _state.Shelves();
            _tags = _state.Tags();
            _rowOf.Clear();
            _rowLine.Clear();
            _why.Clear();
            _pick = _productSet = null;
            _product = null;
            _pickFeatured = false;
            _lcOffer = null;
            _lcShop = null;
            _lcTeaser = false;
            if (_shelves == null) return;
            LiftToday();
            LastCallToday();
            foreach (var r in _shelves.Today.Concat(_shelves.Featured).Concat(_shelves.NewArrivals).Concat(_shelves.House).Concat(_shelves.Imports).Concat(_shelves.Back))
                if (r.Set != null && !_rowOf.ContainsKey(r.Set)) _rowOf[r.Set] = r;
        }

        // ---- The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md 5 and 10) ------------------------------------------

        private int _plateSize;
        private GameCalendar? Calendar => _state.Calendar;

        /// <summary>
        /// TODAY AT GUS'S for this visit: the day's Pick lifted out of its section (it shows once), with the day's reason; the
        /// counter product's set on its days (the Tournament Pack), else the eve's teaser line. Nothing with the calendar off.
        /// </summary>
        private void LiftToday()
        {
            if (_shelves == null || !(Calendar is GameCalendar cal)) return;
            _pick = GusPick.Today(cal, _shelves);
            _pickFeatured = _pick != null && _shelves.Featured.Any(r => ReferenceEquals(r.Set, _pick) && !r.Locked);
            if (cal.Schedule.ProductToday(cal.Weekday) is CalendarProduct product && product.Kind == "tournament"
                && _state.Tournament?.For(_state.ShopYear) is PackSet sold)
            {
                _product = product;
                _productSet = sold;
            }
            var circuit = _shelves.Shelf == FeaturedShelves.PostGame ? "champion" : _shelves.Shelf;
            var reason = _pick == null ? "" : GusPick.Reason(cal.Today, _pick, circuit);
            var teaser = _productSet == null && cal.Schedule.ProductToday((cal.Weekday + 1) % 7) is CalendarProduct next
                ? $"Tomorrow: {next.Name}s at the counter." : "";
            _shelves.LiftToday(_pick, reason, _productSet, _productSet == null ? teaser : "");
        }

        /// <summary>Today's Pick (by code: the editor's Find in packs passes its own shelves' copy).</summary>
        private bool IsPick(PackSet set) => _pick != null && set.Info.Code == _pick.Info.Code;

        /// <summary>A pack or a box of today's Pick was bought, and saved: the campaign hears of it (JAK-60), and shows what it found when its screen opens.</summary>
        private void PickBought(PackSet set)
        {
            if (Calendar?.Running == true && IsPick(set)) _state.RaiseSecret("pickbought");
        }

        /// <summary>Gus's hint for Fresh Off the Counter, on the Tournament Pack's page (docs/dev/SECRETS-R4-WORDS-2026-12-30.md 5).</summary>
        public const string FreshNote = "Gus: Most folks take these home. A few can't wait, and sit down with a card still warm.";

        /// <summary>
        /// Whether the counter's pack page says <see cref="FreshNote"/>: the secret is still to be found, and the Weekend Cup is open to
        /// this save (before that it can't be acted on). None left today doesn't matter: the packs may be in your hands.
        /// </summary>
        private bool FreshNoteDue()
        {
            if (CampaignState.SecretsMutant("freshnote") || _state.Profile == null || _state.Career.Find("counter-fresh") is not AccDef { Hidden: true } d) return false;
            return CampaignState.SecretsMutant("freshgate") || !Secrets.Found(_state.Profile, d.Id) && _state.CupOpen;
        }

        /// <summary>The counter product's set today (the Tournament Pack).</summary>
        private bool IsProduct(PackSet set) => _productSet != null && ReferenceEquals(set, _productSet);

        /// <summary>The counter product's packs still for sale today (0 when there's none).</summary>
        private int ProductLeft() =>
            Calendar is GameCalendar cal && _product != null && _state.Tournament is TournamentShelf shelf ? shelf.Left(cal, _product) : 0;

        /// <summary>
        /// The prices of the next <paramref name="n"/> packs of a set today (5.1's quote): Gus's price on the Pick's first
        /// packs of the day, the set's own price otherwise (and always with the calendar off). Every buy path reads this,
        /// never <see cref="PackSet.Price"/> alone.
        /// </summary>
        private IReadOnlyList<int> Quote(PackSet set, int n) =>
            IsProduct(set) ? Enumerable.Repeat(set.Price, Math.Max(0, n)).ToList() : GusPick.Quote(Calendar, set, _pick, n);

        /// <summary>How many of these prices are Gus's (below the set's own).</summary>
        private static int AtGusPrice(PackSet set, IReadOnlyList<int> prices) => prices.Count(p => p < set.Price);

        /// <summary>
        /// Pays for packs at <paramref name="prices"/> (today's quote): the counter product through its shelf (its limit a
        /// day), any other set through <see cref="GusPick.Buy"/> (Gus's-price packs under packs.pick, the rest under the
        /// set's sink; with the calendar off, exactly the old <c>Spend(set.Sink, cost)</c>). False: nothing was paid.
        /// </summary>
        private bool Charge(PackSet set, IReadOnlyList<int> prices)
        {
            var profile = _state.Profile!;
            if (IsProduct(set))
            {
                if (!(Calendar is GameCalendar cal) || !(_state.Tournament is TournamentShelf shelf) || _product == null) return false;
                if (shelf.Left(cal, _product) < prices.Count || profile.Dp < prices.Sum()) return false;
                foreach (var _ in prices)
                    if (!shelf.Buy(profile, cal, _product, set)) return false;
                return true;
            }
            return GusPick.Buy(profile, Calendar, set, _pick, prices);
        }

        /// <summary>
        /// A pack's price today as the shop would charge it (the editor's Find in packs asks before it hands the pack over):
        /// Gus's price on the Pick's next pack, else the set's own. Works out the Pick on fresh shelves (no side effects).
        /// </summary>
        public int PriceToday(PackSet set)
        {
            var calendar = Calendar;
            if (calendar == null) return set.Price;
            var shelves = _state.Shelves();
            var pick = shelves == null ? null : GusPick.Today(calendar, shelves);
            return GusPick.Quote(calendar, set, pick, 1)[0];
        }

        /// <summary>The product sold out today: "No Tournament Packs left today: Gus sells 5 a Saturday."</summary>
        private string SoldOutLine() => _product == null ? "None left today."
            : $"No {_product.Name}s left today: Gus sells {_product.Limit} a {GameCalendar.DayName(Calendar?.Weekday ?? 0)}.";

        /// <summary>The opening's "Another" for a set: its next quote.</summary>
        private string AnotherLabel(PackSet set) => $"Another · {Quote(set, 1)[0]} DP";

        // ---- Last call (docs/dev/DAYTIME-SPEC-2026-12-02.md 5.1, 13.2) --------------------------------------------------
        // Today's deal is the engine's (LastCall) through CampaignState (LastCallShown, LastCallQuote, LastCallBlocked,
        // BuyLastCall): this screen draws it as the first row of TODAY AT GUS'S in Late, the section's footer before Late,
        // asks once, buys through _state.BuyLastCall and shows what the engine already opened or added. It never opens a
        // pack itself, never stacks with the Pick (the Pick's row stays beneath) and never names a bag's sets before the buy.

        /// <summary>Measures a revealed card's tag line (JAK-79).</summary>
        private static readonly TextGenerator TagGen = new TextGenerator();

        private LastCallOffer? _lcOffer;
        private LastCallShop? _lcShop;
        private bool _lcTeaser;
        /// <summary>This visit's Last call rows (Note rows this screen owns; the engine's shelves never hold them).</summary>
        private readonly ShelfRow _lcRow = new ShelfRow { Section = ShelfSection.Today, Kind = ShelfRowKind.Note };
        private readonly ShelfRow _lcTeaserRow = new ShelfRow { Section = ShelfSection.Today, Kind = ShelfRowKind.Note, Header = TeaserLine };
        /// <summary>The section's footer before Late.</summary>
        public const string TeaserLine = "Gus does a last call before closing.";
        /// <summary>Gus's line beside the deal, picked once per deal (day, kind, payload).</summary>
        private VoiceLine? _lcLine;
        private string _lcLineKey = "";

        /// <summary>The row as drawn (for checks): its texts, its button and its tooltip; null while it isn't on the page.</summary>
        private sealed class LastCallView
        {
            public RectTransform Row = null!, Chip = null!;
            public Text Title = null!, Price = null!, Line = null!;
            public Text? Was;
            public Button Button = null!;
            public TipOnHover? RowTip, ButtonTip;
        }
        private LastCallView? _lcView;
        private Text? _lcTeaserText;

        /// <summary>Today's deal while it's shown (Late, Day &gt;= 1), else the teaser before Late (worked out at each Restock).</summary>
        private void LastCallToday()
        {
            _lcOffer = _state.LastCallShown();
            _lcShop = _lcOffer != null ? _state.LastCallShop() : null;
            if (_lcShop == null) _lcOffer = null;
            _lcTeaser = _lcOffer == null && _state.LastCallTeaser();
            if (_lcOffer == null || _state.Profile is not Profile profile) return;
            var key = $"{_lcOffer.Day}|{_lcOffer.Kind}|{_lcOffer.Payload}";
            if (key == _lcLineKey) return;
            _lcLineKey = key;
            _lcLine = _state.Voice.Pick(LastCall.Hook(_lcOffer.Kind), profile, _state.Circuits, NoFill);
            _state.Save();
        }

        /// <summary>The rows with Last call's: the deal first under TODAY AT GUS'S (the header added when the section had none), or the footer last in it. Not while searching.</summary>
        private List<ShelfRow> WithLastCall(List<ShelfRow> rows)
        {
            if ((_lcOffer == null && !_lcTeaser) || _filter.Length > 0) return rows;
            int head = rows.FindIndex(r => r.Kind == ShelfRowKind.Header && r.Section == ShelfSection.Today);
            if (head < 0)
            {
                rows.Insert(0, new ShelfRow { Section = ShelfSection.Today, Kind = ShelfRowKind.Header, Header = ShopShelves.TodayHeader });
                head = 0;
            }
            if (_lcOffer != null) rows.Insert(head + 1, _lcRow);
            else
            {
                int end = head + 1;
                while (end < rows.Count && rows[end].Section == ShelfSection.Today && rows[end].Kind != ShelfRowKind.Header) end++;
                rows.Insert(end, _lcTeaserRow);
            }
            return rows;
        }

        /// <summary>The price the row shows and the buy pays: today's quote (the saved price when it can't be quoted now).</summary>
        /// <summary>
        /// The price the row shows and the buy pays: the deal's saved price, always. It never changes today; when today's quote
        /// differs (or is gone) the engine blocks the deal for the day and the button says so in its tooltip.
        /// </summary>
        private int LastCallPrice() => _lcOffer?.Price ?? 0;

        /// <summary>
        /// The shop's own price for the deal (struck over Gus's when higher): One short the copy and its service fee, a Box end
        /// its packs at the set's price, a bag its packs at the bracket's price, a binder page its copies' values; 0 for the
        /// Last Tournament Pack (the counter's own price) and anything that can't be read.
        /// </summary>
        private int LastCallRegular(LastCallOffer offer, LastCallShop shop)
        {
            try
            {
                switch (offer.Kind)
                {
                    case LastCall.OneShort:
                    {
                        if (!uint.TryParse(offer.Payload, out var code)) return 0;
                        var (copy, fee) = LastCall.OneShortParts(code, shop);
                        return copy + fee;
                    }
                    case LastCall.BoxEnd:
                    {
                        var set = shop.Shelves.OnSale.FirstOrDefault(s => s.Info.Code == offer.Payload);
                        return set == null ? 0 : set.Price * Math.Max(1, Calendar?.Daytime.LastCallPacks ?? 3);
                    }
                    case LastCall.Bag:
                    {
                        var sets = offer.Payload.Split(',').Select(c => shop.Shelves.OnSale.FirstOrDefault(s => s.Info.Code == c)).ToList();
                        return sets.Count == 0 || sets.Any(s => s == null) ? 0 : sets.Count * sets.Max(s => s!.Price);
                    }
                    case LastCall.Binder:
                    {
                        var page = LastCall.ParseBinder(offer.Payload, shop.Cards);
                        return page == null ? 0 : page.Value.copies.Sum(c => Pricing.Basis(c.rarity, shop.Printings.Commonest(c.code, shop.Cards.Get(c.code)?.Alias ?? 0)));
                    }
                    default:
                        return 0;
                }
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// The row's title (13.2): the engine's <see cref="LastCall.Title"/> with its count, "Box end · &lt;set&gt; · 3 packs",
        /// "Unmarked bag · 3 packs", "Binder page · 6 cards from 2005"; "One short · &lt;card&gt;" and "Last Tournament Pack · &lt;set&gt;" as they are.
        /// </summary>
        private string LastCallTitle(LastCallOffer offer, LastCallShop shop)
        {
            var title = LastCall.Title(offer, shop);
            switch (offer.Kind)
            {
                case LastCall.BoxEnd:
                {
                    int n = Calendar?.Daytime.LastCallPacks ?? 3;
                    return $"{title} · {n} pack{(n == 1 ? "" : "s")}";
                }
                case LastCall.Bag:
                {
                    int n = offer.Payload.Split(',').Length;
                    return $"{title} · {n} pack{(n == 1 ? "" : "s")}";
                }
                case LastCall.Binder:
                {
                    var page = LastCall.ParseBinder(offer.Payload, shop.Cards);
                    if (page == null) return title;
                    var (year, copies) = page.Value;
                    return $"Binder page · {copies.Count} card{(copies.Count == 1 ? "" : "s")} from {year}";
                }
                default:
                    return title;
            }
        }

        /// <summary>The row's tooltip: One short's deck and counts, the bag's sealed note, else what the deal is.</summary>
        private (string title, string body) LastCallTip(LastCallOffer offer, LastCallShop shop)
        {
            var profile = _state.Profile!;
            switch (offer.Kind)
            {
                case LastCall.OneShort:
                {
                    if (!uint.TryParse(offer.Payload, out var code)) return ("One short", "A copy one of your decks is short of.");
                    int owned = profile.Collection.Owned(code);
                    // The saved deck that wants the most copies of it (at most 3) beyond what you own.
                    var best = shop.SavedDecks.Where(d => d != null && !Loaners.IsLoanerDeck(d))
                        .Select(d => (deck: d, n: Math.Min(Collection.DeckCopies, d.Main.Concat(d.Extra).Concat(d.Side).Count(c => Banlist.BaseCode(c, shop.Cards) == code))))
                        .Where(x => x.n > owned).OrderByDescending(x => x.n).ThenBy(x => x.deck.Name, StringComparer.Ordinal).FirstOrDefault();
                    var name = best.deck != null ? _state.DeckTitle(best.deck.Name) : "";
                    return ("One short", best.deck != null ? $"Your deck {name} needs {best.n}; you have {owned}." : $"One of your decks needs another copy; you have {owned}.");
                }
                case LastCall.Bag:
                    return ("Unmarked bag", "Sealed. You'll see the sets when you open them.");
                case LastCall.BoxEnd:
                    return ("Box end", "The last packs of a box, opened when you buy them.");
                case LastCall.Binder:
                    return ("Binder page", "Raw Near Mint copies from one year, straight into your collection.");
                case LastCall.LastTp:
                    return ("Last Tournament Pack", "One more Tournament Pack past the counter's five.");
                default:
                    return ("Last call", "");
            }
        }

        /// <summary>
        /// The Last call row (13.2): the LAST CALL chip (84x22, Warn), the title, Gus's price with the shop's own struck when
        /// lower, Gus's line (Small, dim, cut at 560) and the button: "Buy · 640 DP", "Bought" (off) once bought, off with the
        /// reason as its tooltip while it can't be bought.
        /// </summary>
        private void DrawLastCall(RectTransform rt, int slot)
        {
            var T = UiTheme.Current;
            if (_lcOffer == null || _lcShop == null) return;
            var offer = _lcOffer;
            var view = new LastCallView { Row = rt };
            Ui.Image(rt, slot % 2 == 0 ? T.RowA : T.RowB);
            var (tipTitle, tipBody) = LastCallTip(offer, _lcShop);
            view.RowTip = rt.gameObject.AddComponent<TipOnHover>();
            view.RowTip.Title = tipTitle;
            view.RowTip.Body = tipBody;

            view.Chip = Ui.Box(rt, 14, 9, 84, 22);
            Ui.Image(view.Chip, T.Warn).raycastTarget = false;
            Ui.OneLine(Typography.Strong(Ui.Text(view.Chip, "LAST CALL", TextRole.Caption, T.Deep)), UiTheme.Floor);

            // Left of the price column: the title on the first line, Gus's line on the second (cut at 560).
            view.Title = Ui.OneLine(Ui.Plain(Ui.Text(Ui.Box(rt, 106, 6, 466, 28), "", TextRole.Body, T.Text, TextAnchor.MiddleLeft), LastCallTitle(offer, _lcShop)), UiTheme.Floor);
            var said = Say(_lcLine);
            view.Line = Ui.Text(Ui.Box(rt, 14, 34, 560, 26), said, TextRole.Small, T.TextDim, TextAnchor.MiddleLeft);
            view.Line.supportRichText = true;
            Ui.OneLine(view.Line, UiTheme.Floor);

            int price = LastCallPrice(), regular = LastCallRegular(offer, _lcShop);
            if (regular > price)
            {
                // "640 DP", and under it the shop's own "850" struck through.
                view.Price = Ui.OneLine(Typography.Counter(Ui.Text(Ui.Box(rt, 580, 2, 92, 34), $"{price:N0} DP", TextRole.Body, offer.Bought ? T.TextDim : T.Gold, TextAnchor.MiddleRight)), UiTheme.Floor);
                view.Was = Ui.OneLine(Ui.Text(Ui.Box(rt, 580, 36, 92, 24), $"{regular:N0}", TextRole.Small, T.TextDim, TextAnchor.MiddleRight), UiTheme.Floor);
                float w = Mathf.Min(Ui.LineWidth(view.Was.text, view.Was.font, view.Was.fontSize), 92);
                Ui.Image(Ui.Box(rt, 672 - w - 2, 48, w + 4, 2), T.TextDim).raycastTarget = false;
            }
            else view.Price = Ui.OneLine(Typography.Counter(Ui.Text(Ui.Box(rt, 580, 0, 92, 64), $"{price:N0} DP", TextRole.Body, offer.Bought ? T.TextDim : T.Gold, TextAnchor.MiddleRight)), UiTheme.Floor);

            var blocked = offer.Bought ? "Bought today" : _state.LastCallBlocked();
            view.Button = Ui.BoxButton(rt, 680, 10, 130, 44, offer.Bought ? "Bought" : $"Buy · {price:N0} DP", AskLastCall, TextRole.Label);
            Ui.OneLine(view.Button.GetComponentInChildren<Text>(), UiTheme.Floor);
            if (blocked != null)
            {
                view.Button.interactable = false;
                view.Button.targetGraphic.color = T.Button;
                view.Button.GetComponentInChildren<Text>().color = T.TextDim;
                if (!offer.Bought)
                {
                    view.ButtonTip = view.Button.gameObject.AddComponent<TipOnHover>();
                    view.ButtonTip.Title = "Last call";
                    view.ButtonTip.Body = blocked;
                }
            }
            else view.Button.targetGraphic.color = T.Primary;
            _lcView = view;
        }

        /// <summary>The row's button: one question, as the shop's other buys ask; refused with the reason when it can't be bought.</summary>
        private void AskLastCall()
        {
            var T = UiTheme.Current;
            Restock();
            _rows = RowsNow();
            if (_lcOffer == null || _lcShop == null) { ShowList(); _status.text = "Gus's last call is gone for today."; return; }
            if ((_lcOffer.Bought ? "Bought today" : _state.LastCallBlocked()) is string why)
            {
                ShowList();
                _status.text = $"<color={T.BadHex}>Nothing bought:</color> {why}.";
                return;
            }
            int price = LastCallPrice();
            var title = LastCallTitle(_lcOffer, _lcShop);
            ShowList();
            _confirmYes = () => BuyLastCall(price, title);
            _confirm.Open(_root, $"Buy Gus's last call, <b>{title}</b>, for {price:N0} DP?", "Buy", _confirmYes);
        }

        /// <summary>Last call's packs bought and not shown yet (the engine opened them all at the buy), and the deal's name.</summary>
        private readonly Queue<(PackSet set, List<(Pull pull, bool isNew, Added added)> pulls)> _lcPacks = new Queue<(PackSet, List<(Pull, bool, Added)>)>();
        private string _lcTitle = "";
        private int _lcCount, _lcNumber;
        /// <summary>The last purchase (for checks).</summary>
        private LastCallPurchase? _lcBought;

        /// <summary>Buys at the price shown (refused on a stale one), then shows what came: the packs one by one, or the copies.</summary>
        private void BuyLastCall(int price, string title)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            // The copies the deal gives (One short's card, a binder page's), and whether you owned each card before (its NEW tag).
            var items = new List<(uint code, Rarity rarity)>();
            if (_lcOffer?.Kind == LastCall.OneShort && _lcShop != null && uint.TryParse(_lcOffer.Payload, out var one))
                items.Add((one, _lcShop.Printings.Commonest(one, _lcShop.Cards.Get(one)?.Alias ?? 0)));
            if (_lcOffer?.Kind == LastCall.Binder && _lcShop != null && LastCall.ParseBinder(_lcOffer.Payload, _lcShop.Cards) is { } page) items.AddRange(page.copies);
            var ownedBefore = items.Select(i => i.code).Distinct().ToDictionary(c => c, c => profile.Collection.Owns(c));
            var bought = _state.BuyLastCall(price);
            _lcBought = bought;
            if (bought == null)
            {
                Restock();
                _rows = RowsNow();
                ShowList();
                _status.text = $"<color={T.BadHex}>Nothing bought:</color> {_state.LastCallBlocked() ?? "the price changed. Try again"}.";
                return;
            }
            int copiesBefore = profile.Collection.Total;
            var unlocks = _state.CheckSets();
            _unlockCopies = profile.Collection.Total - copiesBefore;
            _state.Save();
            Restock();
            _rows = RowsNow();
            ShowList();
            _status.text = $"Bought Gus's last call: {title} for {price:N0} DP."
                           + (bought.Refund > 0 ? $" Identical extra copies sold for {bought.Refund:N0} DP." : "");
            _lcTitle = title;
            _lcPacks.Clear();
            _lcNumber = 0;
            if (bought.Packs.Count > 0)
            {
                for (int k = 0; k < bought.Packs.Count && k < bought.Sets.Count; k++) _lcPacks.Enqueue((bought.Sets[k], bought.Packs[k]));
                _lcCount = _lcPacks.Count;
                LastCallPack();
            }
            else if (items.Count > 0)
            {
                LastCallCopies(bought, items, ownedBefore);
            }
            if (unlocks.Length > 0) _heldUnlocks = unlocks;
        }

        /// <summary>The next of Last call's packs on the opening screen: its set named only now (a bag's are sealed till then).</summary>
        private void LastCallPack()
        {
            if (_lcPacks.Count == 0) return;
            var (set, pulls) = _lcPacks.Dequeue();
            _lcNumber++;
            _showing = Showing.LastCall;
            _openSet = null;
            _packsLeft = 0;
            ShopButtons();
            ClearOpening();
            _refund = 0;
            _tags ??= _state.Tags();
            foreach (var (pull, isNew, added) in pulls)
                _pack.Add(new PackCard { Pull = pull, New = isNew, Added = added, Hit = PackOdds.IsHit(set, pull.Rarity), Tags = TagsOf(pull.Code) });
            _openingTitle.text = set.Info.Name;
            _openingUnlocks.text = $"Gus's last call · {_lcTitle} · pack {_lcNumber} of {_lcCount}";
            _openingSummary.text = "Click a card to flip it.";
            _cardInfo.text = OddsInfo(set);
            _revealAll.SetActive(true);
            bool more = _lcPacks.Count > 0;
            _openAnother.gameObject.SetActive(more);
            if (more) _openAnother.GetComponentInChildren<Text>().text = $"Next pack ({_lcPacks.Count} left)";
            ArrangeButtons();
            DealPack(WrapperOf(set));
        }

        /// <summary>One short's copy or a binder page's on the opening screen (the existing card view; they're yours already).</summary>
        private void LastCallCopies(LastCallPurchase bought, List<(uint code, Rarity rarity)> items, Dictionary<uint, bool> ownedBefore)
        {
            _showing = Showing.LastCall;
            _openSet = null;
            _packsLeft = 0;
            ShopButtons();
            ClearOpening();
            _refund = bought.Refund;
            _tags ??= _state.Tags();
            // Each copy of the deal: kept (one of bought.Copies), or a 4th identical copy sold on arrival (its share of the refund).
            var kept = bought.Copies.ToList();
            var cards = new List<(uint code, Rarity rarity, CardCopy? copy)>();
            foreach (var (code, rarity) in items)
            {
                var copy = kept.FirstOrDefault(c => c.Code == code && c.Rarity == rarity) ?? kept.FirstOrDefault(c => c.Code == code);
                if (copy != null) kept.Remove(copy);
                cards.Add((code, copy?.Rarity ?? rarity, copy));
            }
            int sold = cards.Count(c => c.copy == null), soldAt = 0;
            foreach (var (code, rarity, copy) in cards.OrderBy(c => c.rarity).ThenBy(c => c.code))
            {
                int dp = 0;
                if (copy == null) dp = bought.Refund / Math.Max(1, sold) + (soldAt++ == 0 ? bought.Refund % Math.Max(1, sold) : 0);
                _pack.Add(new PackCard
                {
                    Pull = new Pull(code, rarity), New = copy != null && ownedBefore.TryGetValue(code, out var had) && !had,
                    Added = copy != null ? new Added(true, null, 0, copy) : new Added(false, null, dp), Hit = rarity >= Rarity.SuperRare, Tags = TagsOf(code),
                });
            }
            _openingTitle.text = $"Gus's last call · {_lcTitle}";
            _openingUnlocks.text = "";
            _openingSummary.text = "Click a card to flip it.";
            _cardInfo.text = $"<b><size=22>Gus's last call:</size></b>\n{_pack.Count} Raw Near Mint cop{(_pack.Count == 1 ? "y" : "ies")}, in your collection already"
                             + (sold > 0 ? $" ({sold} identical extra cop{(sold == 1 ? "y" : "ies")} sold for {bought.Refund:N0} DP)." : ".");
            _revealAll.SetActive(true);
            _openAnother.gameObject.SetActive(false);
            ArrangeButtons();
            DealPack(Colored(new WrapperLook
            {
                Name = _lcTitle, Code = "LAST CALL", Count = $"{_pack.Count} card{(_pack.Count == 1 ? "" : "s")}", OddsTitle = "FROM GUS'S COUNTER",
                Odds = new List<string> { "Raw, Near Mint." },
            }, _lcTitle));
        }

        /// <summary>For checks: the Last call row as drawn (null while it isn't on the page).</summary>
        public (string title, string price, string was, string line, string button, bool enabled, string rowTip, string buttonTip)? DebugLastCallRow =>
            _lcView == null ? null : (StripTags(_lcView.Title.text), StripTags(_lcView.Price.text), _lcView.Was == null ? "" : StripTags(_lcView.Was.text), StripTags(_lcView.Line.text),
                StripTags(_lcView.Button.GetComponentInChildren<Text>().text), _lcView.Button.interactable, _lcView.RowTip?.Body ?? "", _lcView.ButtonTip?.Body ?? "");
        /// <summary>For checks: every text in the Last call row (no markup), "" while it isn't on the page.</summary>
        public string DebugLastCallRowText => _lcView == null ? "" : string.Join("\n", _lcView.Row.GetComponentsInChildren<Text>().Select(t => StripTags(t.text)));
        /// <summary>For checks: the row's rectangles on the 1920x1080 frame (row, chip, title, price, line, button), screen space.</summary>
        public List<(string what, Rect rect)> DebugLastCallRects()
        {
            var list = new List<(string, Rect)>();
            if (_lcView == null) return list;
            Rect R(RectTransform t)
            {
                var c = new Vector3[4];
                t.GetWorldCorners(c);
                return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            }
            list.Add(("row", R(_lcView.Row)));
            list.Add(("chip", R(_lcView.Chip)));
            list.Add(("title", R(_lcView.Title.rectTransform)));
            list.Add(("price", R(_lcView.Price.rectTransform)));
            list.Add(("line", R(_lcView.Line.rectTransform)));
            list.Add(("button", R((RectTransform)_lcView.Button.transform)));
            return list;
        }
        /// <summary>For checks: the row's index in the rows shown (-1: none), and the footer's (-1: none).</summary>
        public int DebugLastCallIndex => _rows.IndexOf(_lcRow);
        public int DebugLastCallTeaserIndex => _rows.IndexOf(_lcTeaserRow);
        /// <summary>For checks: the footer as drawn ("" while it isn't on the page).</summary>
        public string DebugLastCallTeaser => _lcTeaserText == null ? "" : StripTags(_lcTeaserText.text);
        /// <summary>For checks: the row's button, as a click (the question, or the refusal line).</summary>
        public void DebugLastCallPress() => AskLastCall();
        /// <summary>For checks: the last purchase (null when refused), the packs still to show, and the one shown (its number).</summary>
        public LastCallPurchase? DebugLastCallBought => _lcBought;
        public int DebugLastCallPacksLeft => _lcPacks.Count;
        public int DebugLastCallPackNumber => _showing == Showing.LastCall ? _lcNumber : 0;

        /// <summary>For checks: today's Pick on the shelves, the product's set, its packs left, and the quote for n packs.</summary>
        public PackSet? DebugPick => _pick;
        public PackSet? DebugProduct => _productSet;
        public int DebugProductLeft => ProductLeft();
        public IReadOnlyList<int> DebugQuote(PackSet set, int n) => Quote(set, n);
        /// <summary>For checks: the detail's button labels (no markup), and the plate's text fits its box on one line.</summary>
        public List<string> DebugDetailButtons() => _detail.GetComponentsInChildren<Button>().Select(b => StripTags(b.GetComponentInChildren<Text>()?.text ?? "")).ToList();
        public bool DebugPlateFits
        {
            get
            {
                // Measured as Ui.OneLine fits it (the plate's own font, style and scale), and clear of the DP counter beside it.
                var settings = _plate.GetGenerationSettings(Vector2.zero);
                settings.resizeTextForBestFit = false;
                settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                float width = _plate.cachedTextGeneratorForLayout.GetPreferredWidth(_plate.text, settings) / _plate.pixelsPerUnit;
                return width <= _plate.rectTransform.rect.width + 1 && _plate.fontSize >= UiTheme.Floor && !_plate.text.EndsWith("…");
            }
        }
        /// <summary>For checks: the shop's root (texts under it are measured for overflow).</summary>
        public RectTransform DebugRoot => _root;
        /// <summary>For checks: refreshes the stock (as after a buy) and shows the list again, the selection kept.</summary>
        public void DebugRestock() { Restock(); _rows = RowsNow(); if (_selected != null) Select(_selected, page: true); else ShowList(); }

        /// <summary>
        /// Sets you can buy, each once, in the list's order: the featured shelf's live sets (released by the shop's year:
        /// your band's era plus a year a level), New arrivals, Gus's house packs (the current and the next circuit's decks
        /// you haven't beaten), the OCG imports, and the back shelves.
        /// </summary>
        private IReadOnlyList<PackSet> Available() => _shelves?.OnSale ?? (IReadOnlyList<PackSet>)Array.Empty<PackSet>();

        /// <summary>For automated checks: the names of the sets on sale now (the stock worked out again), in the shop's order.</summary>
        public List<string> DebugAvailable() => (_state.Shelves()?.OnSale ?? Available()).Select(set => set.Info.Name).ToList();

        /// <summary>For automated checks: shows a set's details by name (true if it's on sale, or a soon row).</summary>
        public bool DebugSelect(string name)
        {
            var set = Available().Concat(_rowOf.Keys).FirstOrDefault(x => x.Info.Name == name);
            if (set == null) return false;
            Select(set, page: true);
            return true;
        }

        /// <summary>For automated checks: opens the shop in wishlist order; returns how many sets have wishlist cards.</summary>
        public int DebugWishlist()
        {
            Open(visit: false);
            ToggleWishlist();
            return _byWishlist ? _rows.Count : 0;
        }

        private void ToggleWishlist()
        {
            var wanted = _state.Profile?.Wanted() ?? new HashSet<uint>();
            if (!_byWishlist && wanted.Count == 0)
            {
                _status.text = "Your wishlist is empty. In the campaign's deck editor, Recipe puts the cards a deck is missing on it.";
                return;
            }
            _byWishlist = !_byWishlist;
            if (_byWishlist)
            {
                _wishValue = Available().ToDictionary(s => s, s => PackCatalog.Expected(s, wanted, 120));
                _status.text = $"Sets ranked by your wishlist for {_state.DeckTitle(_state.Profile!.WishlistFor)} ({wanted.Count} cards you still need).";
            }
            Filter(_filter);
        }

        /// <summary>The rows shown: the shelves in sections (a search opens the back shelves), or in wishlist order one flat ranked list.</summary>
        private List<ShelfRow> RowsNow()
        {
            if (_shelves == null) return new List<ShelfRow>();
            if (!_byWishlist) return WithLastCall(_shelves.Rows(_backOpen, _filter));
            return Available().Where(s => _wishValue.TryGetValue(s, out var v) && v > 0).OrderByDescending(s => _wishValue[s])
                .Where(s => _filter.Length == 0 || s.Info.Name.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) >= 0
                            || s.Info.Code.Equals(_filter, StringComparison.OrdinalIgnoreCase) || s.Year.StartsWith(_filter))
                .Select(s => _rowOf.TryGetValue(s, out var r) ? r : new ShelfRow { Set = s }).ToList();
        }

        private void Filter(string text)
        {
            _filter = text.Trim();
            _wishLabel.text = _byWishlist ? "All sets" : "Wishlist order";
            _rows = RowsNow();
            _page = 0;
            ShowList();
        }

        /// <summary>The back shelves opened or closed (its row stays selected, with Gus's line in the detail panel).</summary>
        private void ToggleBack(bool? open = null)
        {
            _backOpen = open ?? !_backOpen;
            _rows = RowsNow();
            ShowBack();
        }

        private void ShowList()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            _traderLabel.text = $"Card Trader · {profile.Tokens} token{(profile.Tokens == 1 ? "" : "s")}";
            // Sets are open up to your band's era plus a year per level since, up to the next band's era; the rest
            // wait for later circuits. The header and the page line below say the same rule with the same numbers.
            int year = _state.Circuits.ShopYear(profile), next = _state.Circuits.NextEra(profile);
            int topLevel = profile.Level + next - year; // the level that opens the next band's era
            var era = year < next ? $"Sets up to {year}, to {next} at level {topLevel}" : $"Sets up to {year}";
            _dp.text = $"{profile.Dp:N0} DP";
            _meta.text = $"{era} · {profile.Collection.Total} cards · {profile.PacksOpened} pack{(profile.PacksOpened == 1 ? "" : "s")}";
            for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);
            _lcView = null;
            _lcTeaserText = null;
            int pages =Math.Max(1, (_rows.Count + PerPage - 1) / PerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            var all = _state.Shop?.Sets ?? (IReadOnlyList<PackSet>)Array.Empty<PackSet>();
            int onSale = all.Count(s => int.TryParse(s.Year, out var y) && y <= year);
            var locked = all.Count - onSale;
            // Of the locked sets, the ones up to the next band's era open with levels; the rest with later circuits.
            int byLevel = year >= next ? 0 : all.Count(s => int.TryParse(s.Year, out var y) && y > year && y <= next);
            int byCircuit = locked - byLevel;
            var waiting = new List<string>();
            if (byLevel > 0) waiting.Add($"{byLevel} more by level {topLevel}");
            if (byCircuit > 0) waiting.Add($"{byCircuit} with later circuits");
            int shown = _byWishlist || _filter.Length > 0 ? _rows.Count(r => r.Kind == ShelfRowKind.Set && !r.Locked) : Available().Count;
            _pageLabel.text = $"{_page + 1} / {pages}   ({shown} sets" + (waiting.Count > 0 ? "; " + string.Join(", ", waiting) + ")" : ")");
            for (int row = 0; row < PerPage; row++)
            {
                int i = _page * PerPage + row;
                if (i >= _rows.Count) break;
                DrawRow(_rows[i], row);
            }
        }

        private void DrawRow(ShelfRow r, int slot)
        {
            var T = UiTheme.Current;
            var rt = Ui.Box(_list, 0, slot * 70, 820, 64);
            switch (r.Kind)
            {
                case ShelfRowKind.Header:
                {
                    // "GUS'S HOUSE PACKS · the decks you'll face": the name in gold, the rest quieter.
                    var parts = r.Header.Split(new[] { " · " }, 2, StringSplitOptions.None);
                    var text = parts[0] + (parts.Length > 1 ? $"  <color={T.TextDimHex}>{parts[1]}</color>" : "");
                    bool line = r.Section == ShelfSection.Featured && _shelfLine != null && !_byWishlist;
                    var head = Ui.Text(Ui.Box(rt, 14, line ? 2 : 0, 790, line ? 26 : 64), text, TextRole.Body, T.Gold, line ? TextAnchor.MiddleLeft : TextAnchor.LowerLeft);
                    Typography.Strong(head);
                    if (line)
                    {
                        // The shelf's line, under its header: why Gus put these sets up front.
                        var said = Ui.Text(Ui.Box(rt, 14, 29, 790, 35), Say(_shelfLine), TextRole.Caption, T.TextSoft, TextAnchor.UpperLeft);
                        said.resizeTextForBestFit = true;
                        said.resizeTextMinSize = UiTheme.Floor;
                        said.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                    }
                    Ui.Image(Ui.Box(rt, 0, 66, 820, 1), T.Divider);
                    break;
                }
                case ShelfRowKind.YearHeader:
                    Typography.Strong(Ui.Text(Ui.Box(rt, 14, 0, 790, 62), r.Header, TextRole.Small, T.Caption, TextAnchor.LowerLeft));
                    break;
                case ShelfRowKind.BackToggle:
                {
                    Ui.Image(rt, _backSelected ? T.RowSelected : slot % 2 == 0 ? T.RowA : T.RowB);
                    Typography.Strong(Ui.Text(Ui.Box(rt, 14, 6, 790, 28), r.Header, TextRole.Body, T.Text, TextAnchor.MiddleLeft));
                    // A search keeps them open (it looks through every set), so the row says so instead of offering to close.
                    Ui.Text(Ui.Box(rt, 14, 34, 790, 26), _filter.Length > 0 ? "Every other set on sale, newest year first · open while you search"
                        : _backOpen ? "Every other set on sale, newest year first · click to close"
                        : "Every other set on sale, by year · click to open", TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft);
                    Ui.Clickable(rt, () => ToggleBack(), hover: () => _keys.Point(_page * PerPage + slot), style: HoverStyle.Row);
                    ArrowNav.MarkRow(rt, _page * PerPage + slot);
                    break;
                }
                case ShelfRowKind.More:
                    Typography.Italic(Ui.Text(Ui.Box(rt, 14, 0, 790, 64), r.Header, TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft));
                    Ui.Clickable(rt, () => ToggleBack(true), style: HoverStyle.Row);
                    break;
                case ShelfRowKind.Note when ReferenceEquals(r, _lcRow):
                    DrawLastCall(rt, slot);
                    break;
                case ShelfRowKind.Note when ReferenceEquals(r, _lcTeaserRow):
                    // Before Late: the section's footer (13.2), Small and dim.
                    _lcTeaserText = Ui.OneLine(Ui.Text(Ui.Box(rt, 14, 0, 790, 64), r.Header, TextRole.Small, T.TextDim, TextAnchor.MiddleLeft), UiTheme.Floor);
                    break;
                case ShelfRowKind.Note:
                    // TODAY AT GUS'S's line with no set: the eve's teaser ("Tomorrow: Tournament Packs at the counter.").
                    Ui.OneLine(Ui.Text(Ui.Box(rt, 14, 0, 790, 64), r.Header, TextRole.Small, T.TextDim, TextAnchor.MiddleLeft), UiTheme.Floor);
                    break;
                default:
                    DrawSet(rt, r, slot);
                    break;
            }
        }

        private void DrawSet(RectTransform rt, ShelfRow r, int slot)
        {
            var T = UiTheme.Current;
            var set = r.Set!;
            bool real = IsReal(set);
            Ui.Image(rt, set == _selected && !_backSelected ? T.RowSelected : slot % 2 == 0 ? T.RowA : T.RowB);
            // Chips after the name: NEW (the pack-reveal tag's color) and RARITY SET.
            var chips = new List<(string text, Color fill, Color ink, float width)>();
            if (r.New) chips.Add(("NEW", Ui.Hex("#E8433F"), T.Text, 50));
            if (real && PackCatalog.IsRaritySet(set)) chips.Add(("RARITY SET", T.GoldWash, T.GoldSoft, 104));
            // A soon row is greyed out, its chips too.
            if (r.Locked) chips = chips.Select(c => (c.text, T.ButtonOff, T.TextDim, c.width)).ToList();
            // TODAY AT GUS'S: the Pick's row (its "15% OFF" chip while Gus's price lasts, the day's reason, the price struck)
            // and the counter product's ("Tournament Pack · <set>", packs left today, no box).
            bool pickRow = r.Section == ShelfSection.Today && IsPick(set), productRow = r.Section == ShelfSection.Today && IsProduct(set);
            int now = pickRow ? Quote(set, 1)[0] : set.Price;
            bool cheap = pickRow && now < set.Price;
            if (cheap)
            {
                var off = $"{Calendar!.Schedule.PickOff}% OFF";
                chips.Insert(0, (off, T.Good, T.Deep, 54));
            }
            float room = 640 - chips.Sum(c => c.width + 8);
            if (productRow) room = Mathf.Min(room, 600);
            var title = productRow ? $"{_product!.Name} · {set.Info.Name}" : set.Info.Name;
            var name = Ui.Text(Ui.Box(rt, 14, 6, room, 28), title, TextRole.Body, r.Locked ? T.TextDim : T.Text, TextAnchor.MiddleLeft);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = UiTheme.Floor;
            name.resizeTextMaxSize = UiTheme.Size(TextRole.Body);
            if (productRow) Ui.OneLine(name, UiTheme.Floor);
            float x = 14 + Mathf.Min(productRow ? Ui.LineWidth(name.text, name.font, name.fontSize) : name.preferredWidth, room) + 10;
            foreach (var chip in chips)
            {
                var box = Ui.Box(rt, x, 9, chip.width, 22);
                Ui.Image(box, chip.fill).raycastTarget = false;
                var label = Typography.Strong(Ui.Text(box, chip.text, TextRole.Caption, chip.ink));
                if (cheap && chip.fill == T.Good) Ui.OneLine(label, UiTheme.Floor);
                x += chip.width + 8;
            }
            var wishText = _byWishlist && _wishValue.TryGetValue(set, out var perPack) ? $" · <color={T.GoldSoftHex}>≈ {perPack:0.0} wishlist cards per pack</color>" : "";
            if (pickRow && r.Why.Length > 0)
            {
                // The day's reason (Small, dim, cut at 560).
                var why = Ui.Text(Ui.Box(rt, 14, 34, 560, 26), r.Why, TextRole.Small, T.TextDim, TextAnchor.MiddleLeft);
                Ui.OneLine(why, UiTheme.Floor);
            }
            else if (productRow)
            {
                int left = ProductLeft();
                var line = (left > 0 ? $"<color={T.GoldSoftHex}>{left} left today</color>" : $"<color={T.WarnHex}>None left today</color>") + $" · {set.Info.Code} · {set.Year}";
                var second = Ui.Text(Ui.Box(rt, 14, 34, 640, 26), line, TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft);
                second.supportRichText = true;
                Ui.OneLine(second, UiTheme.Floor);
            }
            else
            {
                var second = Ui.Text(Ui.Box(rt, 14, 34, 640, 26), RowLine(r) + wishText, TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft);
                second.supportRichText = true;
                if (real && !r.Locked && AlbumClicked != null) CountLink(rt, second, set, slot);
            }
            if (cheap)
            {
                // "130 DP", and under it the set's own "150" struck through.
                Typography.Counter(Ui.Text(Ui.Box(rt, 660, 2, 150, 34), $"{now:N0} DP", TextRole.Body, T.Gold, TextAnchor.MiddleRight));
                var was = Ui.Text(Ui.Box(rt, 660, 36, 150, 24), $"{set.Price:N0}", TextRole.Small, T.TextDim, TextAnchor.MiddleRight);
                float w = Ui.LineWidth(was.text, was.font, was.fontSize);
                Ui.Image(Ui.Box(rt, 810 - w - 2, 48, w + 4, 2), T.TextDim).raycastTarget = false;
            }
            else Typography.Counter(Ui.Text(Ui.Box(rt, 660, 0, 150, 64), $"{set.Price:N0} DP", TextRole.Body, r.Locked ? T.TextDim : T.Gold, TextAnchor.MiddleRight));
            Ui.Clickable(rt, () => Select(set), hover: () => _keys.Point(_page * PerPage + slot), style: HoverStyle.Row);
            ArrowNav.MarkRow(rt, _page * PerPage + slot);
        }

        /// <summary>
        /// The row's "41/144" as a link to the set's checklist in the Album (ALBUM-UI 12.4): an invisible hit zone over the count
        /// (measured with the line's own font and size), an underline on hover, the count drawn lighter; a click selects the row
        /// as a row click does, then opens the Album. Only where the row shows a count (a set you own a card of).
        /// </summary>
        private void CountLink(RectTransform row, Text line, PackSet set, int slot)
        {
            var T = UiTheme.Current;
            var (owned, total) = _state.SetProgress(set);
            if (owned <= 0 || total <= 0) return;
            string prefix = $"{set.Info.Code} · {set.Year} · ", count = owned >= total ? $"{owned}/{total} ✓" : $"{owned}/{total}";
            float before = Ui.LineWidth(prefix, line.font, line.fontSize), width = Ui.LineWidth(count, line.font, line.fontSize);
            var zone = Ui.Box(row, 14 + before - 4, 34, width + 8, 26);
            zone.name = "CountLink";
            var underline = Ui.Image(Ui.Box(row, 14 + before, 56, width, 1), T.TextSoft);
            underline.raycastTarget = false;
            underline.enabled = false;
            Ui.Clickable(zone, () => { Select(set); AlbumClicked?.Invoke(set); }, hover: () => _keys.Point(_page * PerPage + slot));
            var link = zone.gameObject.AddComponent<LinkHover>();
            link.Underline = underline;
            var tip = zone.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Open in Album";
            tip.Body = owned >= total ? $"See {set.Info.Name}'s checklist: complete." : $"See {set.Info.Name}'s checklist: {total - owned} missing.";
        }

        /// <summary>The count link's underline: shown while the pointer is on it, gold while pressed.</summary>
        private sealed class LinkHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler,
            UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
        {
            public Image? Underline;
            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { if (Underline != null) { Underline.enabled = true; Underline.color = UiTheme.Current.TextSoft; } }
            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { if (Underline != null) Underline.enabled = false; }
            public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { if (Underline != null) Underline.color = UiTheme.Current.Gold; }
            public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { if (Underline != null) Underline.color = UiTheme.Current.TextSoft; }
        }

        /// <summary>A real booster set (not a house pack or an OCG import): it has a year, set progress, a box when featured.</summary>
        private static bool IsReal(PackSet set) => !SelectionPacks.IsHousePack(set) && !ImportShelf.IsImport(set);

        /// <summary>
        /// A row's second line: "DB1 · 2004 · 41/250 · 3 wanted · Tink plays 2" (each part only above 0), "Arrives at level
        /// 14" on a soon row, "House Pack · 41 cards · you have 12", "OCG import · 30 cards · you have 2".
        /// </summary>
        private string RowLine(ShelfRow r)
        {
            var set = r.Set!;
            if (_rowLine.TryGetValue(set, out var cached)) return cached;
            var T = UiTheme.Current;
            var parts = new List<string>();
            if (SelectionPacks.IsHousePack(set)) parts.AddRange(new[] { "House Pack", $"{set.CardCount} cards", $"you have {_state.OwnedFromSet(set)}" });
            else if (ImportShelf.IsImport(set)) parts.AddRange(new[] { $"<color={T.ImportHex}>OCG import</color>", $"{set.CardCount} cards", $"you have {_state.OwnedFromSet(set)}" });
            else
            {
                parts.Add($"{set.Info.Code} · {set.Year}");
                if (r.Locked) parts.Add($"<color={T.WarnHex}>Arrives at level {r.OpensAtLevel}</color>");
                var (owned, total) = _state.SetProgress(set);
                if (owned > 0) parts.Add(owned >= total ? $"<color={T.GoodHex}>{owned}/{total} ✓</color>" : $"{owned}/{total}");
            }
            if (_tags != null)
            {
                var (wanted, played, first) = PackTags.Count(set, _tags);
                if (wanted > 0) parts.Add($"<color={T.GoldSoftHex}>{wanted} wanted</color>");
                if (played > 0 && first.Length > 0 && !SelectionPacks.IsHousePack(set)) parts.Add($"<color={T.InfoHex}>{first} plays {played}</color>");
            }
            return _rowLine[set] = string.Join(" · ", parts);
        }

        /// <summary>Selects a set: its row lit, its detail shown; <paramref name="page"/>: turn to its page.</summary>
        private void Select(PackSet set, bool page = false)
        {
            _selected = set;
            _backSelected = false;
            if (page)
            {
                int at = _rows.FindIndex(r => r.Set == set);
                if (at >= 0) _page = at / PerPage;
            }
            ShowList();
            ShowSet(set, _rowOf.TryGetValue(set, out var row) ? row : new ShelfRow { Set = set });
        }

        /// <summary>The back shelves' row selected: Gus's line about them in the detail panel.</summary>
        private void ShowBack()
        {
            var T = UiTheme.Current;
            _backSelected = true;
            ShowList();
            ClearDetail();
            Typography.Strong(Ui.Text(Ui.Box(_detail, 30, 24, 920, 44), "Back shelves", TextRole.Heading, T.Text, TextAnchor.MiddleLeft));
            int n = _shelves?.Back.Count ?? 0;
            var years = _shelves?.Back.Select(r => r.Set!.Year).Where(y => y.Length > 0).ToList() ?? new List<string>();
            Ui.Text(Ui.Box(_detail, 30, 70, 920, 28), years.Count > 0 ? $"{n} sets from {years.Min()} to {years.Max()}, newest year first · sets with commons first in each year" : $"{n} sets",
                TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            if (!_backPicked && _state.Profile != null)
            {
                _backPicked = true;
                _backLine = _state.Voice.Pick("back-shelves", _state.Profile, _state.Circuits, NoFill);
                _state.Save();
            }
            float y = 120;
            if (_backLine != null) y = Line(y, Say(_backLine), 17, T.TextSoft) + 12;
            y = Line(y, "Everything on sale that isn't on the featured shelf or in New arrivals: nothing leaves the shop, it moves to the back. "
                        + "Search finds any set by name, code or year.", 16, T.TextFaint) + 12;
            Line(y, (_filter.Length > 0 ? "They stay open while you search." : _backOpen ? "Click the row again to close the back shelves." : "Click the row again to open them.")
                    + " " + StandingHelp, 16, T.TextFaint);
        }

        private void ClearDetail()
        {
            for (int i = _detail.childCount - 1; i >= 0; i--) Destroy(_detail.GetChild(i).gameObject);
        }

        /// <summary>A wrapped line of the detail panel at <paramref name="y"/>; returns the y under it.</summary>
        private float Line(float y, string text, int size, Color color, float x = 30, float width = 920)
        {
            var t = Ui.Text(Ui.Box(_detail, x, y, width, 400), text, UiTheme.Mapped(size), color, TextAnchor.UpperLeft);
            t.supportRichText = true;
            float h = Mathf.Ceil(t.preferredHeight) + 2;
            ((RectTransform)t.transform).sizeDelta = new Vector2(width, h);
            return y + h;
        }

        private void ShowSet(PackSet set, ShelfRow row)
        {
            var T = UiTheme.Current;
            ClearDetail();
            // The counter product (a Tournament Pack's set) isn't one of the shop's sets: no set completion, no Album, no box.
            bool product = IsProduct(set), pick = IsPick(set) && !product;
            bool house = SelectionPacks.IsHousePack(set), import = ImportShelf.IsImport(set), real = !house && !import && !product;
            // The Pick keeps its box when it came off the featured shelf (boxes at the set's own price, 5.1).
            bool rarity = real && PackCatalog.IsRaritySet(set), featured = (row.Section == ShelfSection.Featured || pick && _pickFeatured) && real;

            var heading = Typography.Strong(Ui.Text(Ui.Box(_detail, 30, 20, 920, 42), product ? $"{_product!.Name} · {set.Info.Name}" : set.Info.Name,
                TextRole.Heading, row.Locked ? T.TextMuted : T.Text, TextAnchor.MiddleLeft));
            if (product) Ui.OneLine(heading, UiTheme.Size(TextRole.Body));
            var about = house ? _state.HouseAbout(set) : "";
            var sub = house ? $"{(about.Length > 0 ? about + " · " : "")}{set.CardCount} cards · {PackCatalog.PackSize} cards per pack"
                : import ? $"OCG import · cards printed in Japan and Asia that the TCG never released · {set.CardCount} cards · {PackCatalog.PackSize} cards per pack"
                : $"{set.Info.Code} · released {set.Info.Date} · {set.CardCount} cards · {PackCatalog.PackSize} cards per pack";
            float y = Line(64, sub, 16, T.TextMuted);
            if (rarity)
            {
                // Fewer than CommonFloor commons: none at all, or a stray few drawn with the base.
                int commons = set.Pool.Where(p => p.Key == Rarity.Common || p.Key == Rarity.ShortPrint).SelectMany(p => p.Value).Distinct().Count();
                var few = commons == 0 ? "no commons" : $"almost no commons ({commons} Common{(commons == 1 ? "" : "s")}, drawn with the {Plural(PackCatalog.BaseRarity(set))})";
                y = Line(y, $"<color={T.GoldSoftHex}>A rarity set: {few}. Each pack is 7 {Plural(PackCatalog.BaseRarity(set))} and 2 foil slots.</color>", 15, T.GoldSoft);
            }
            if (row.Locked)
                y = Line(y, $"<color={T.WarnHex}>Arrives at level {row.OpensAtLevel}.</color> Look now: it goes on sale when the shop reaches {set.Year}.", 16, T.TextSoft);

            // A few of the set's best cards, as a preview.
            var best = set.Pool.OrderByDescending(p => p.Key).SelectMany(p => p.Value.Select(c => (code: c, rarity: p.Key)))
                .GroupBy(p => p.code).Select(g => g.First()).Take(5).ToList();
            var size = new Vector2(124, 180);
            float top = y + 8;
            for (int i = 0; i < best.Count; i++)
                Face(_detail, new Vector2(-292 + i * 146, 440 - (top + size.y / 2)), size, best[i].code, best[i].rarity, 0.9f);
            y = top + size.y + 12;

            // Why this set: the shelf's line, Gus's picks, your wishlist, who plays its cards, your decks; then set progress.
            var why = new List<string>();
            if (pick && Calendar is GameCalendar cal)
            {
                int left = GusPick.LeftToday(cal);
                var reason = _rowOf.TryGetValue(set, out var today) && today.Section == ShelfSection.Today && today.Why.Length > 0 ? today.Why + " · " : "";
                why.Add($"<color={T.GoodHex}>Gus's Pick:</color> {reason}" + (left > 0
                    ? $"{cal.Schedule.PickOff}% off · {left} left at Gus's price" : "Gus's price is done for today"));
            }
            if (product && _product != null)
                why.Add($"<color={T.GoldSoftHex}>At the counter today only:</color> {_product.Limit} a customer · {ProductLeft()} left today");
            if (product && FreshNoteDue()) why.Add($"<color={T.TextDimHex}>{FreshNote}</color>");
            if (featured && _shelfLine != null) why.Add(Say(_shelfLine));
            if (featured && row.Section == ShelfSection.Featured && row.Why.Length > 0) why.Add($"<color={T.TextSoftHex}>Up front for: {row.Why}</color>");
            why.AddRange(WhyLines(set));
            if (why.Count > 0)
            {
                y = Line(y, "WHY THIS SET", 13, T.Caption);
                foreach (var w in why) y = Line(y, w, 15, T.TextBody);
            }
            if (real)
            {
                var (owned, total) = _state.SetProgress(set);
                var framed = _state.Unlocks.FramedCard(set.Info.Code, _state.Profile);
                var framedName = framed == 0 ? "a card" : _cards.Get(framed)?.Name ?? "a card";
                // The line narrows for "Open in Album" at its right (the keyboard and pad path to the set's checklist).
                float lineY = y;
                y = Line(y, owned >= total && total > 0
                    ? $"<color={T.GoodHex}>{owned}/{total} ✓ Set complete: Gus framed {framedName}.</color>"
                    : $"You have {owned} of its {total} cards. Finish it and Gus frames {framedName}.", 16, T.Text, 30, AlbumClicked != null ? 730 : 920);
                if (AlbumClicked != null)
                {
                    var album = Ui.BoxButton(_detail, 980 - 20 - 180, lineY - 4, 180, 32, "Open in Album", () => AlbumClicked?.Invoke(set), TextRole.Label);
                    album.name = "OpenInAlbum";
                    y = Mathf.Max(y, lineY + 30);
                }
            }
            else y = Line(y, $"You have {_state.OwnedFromSet(set)} of its {set.CardCount} cards.", 16, T.Text);

            // The odds, worked out from how packs open (no guessing), and what a box gives.
            y += 8;
            if (!_oddsPicked && _state.Profile != null)
            {
                _oddsPicked = true;
                _oddsLine = _state.Voice.Pick("odds", _state.Profile, _state.Circuits, NoFill);
                _state.Save();
            }
            var caption = Ui.Text(Ui.Box(_detail, 30, y, 920, 20), "ODDS PER PACK" + (_oddsLine != null ? "   " + Say(_oddsLine) : ""), TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            caption.supportRichText = true;
            y += 24;
            var odds = OddsRows(set);
            for (int i = 0; i < odds.Count; i++)
                Line(y + (i / 2) * 22, odds[i], 15, T.Text, 30 + (i % 2) * 465, 455);
            y += ((odds.Count + 1) / 2) * 22 + 4;
            bool box = featured && !row.Locked;
            if (box) y = Line(y, BoxLine(set), 15, T.TextSoft);
            Line(y, Condition(), 14, T.TextFaint);

            // The buttons say today's quote (5.1): Gus's price on the Pick's first packs of the day; "Buy 5" across the day's
            // last Gus's-price pack says how many are at his price.
            var one = Quote(set, 1);
            var five5 = Quote(set, 5);
            int atGus = AtGusPrice(set, five5);
            var fiveLabel = $"Buy 5 packs · {five5.Sum():N0} DP" + (atGus > 0 && atGus < five5.Count ? $" ({atGus} at Gus's price)" : "");
            var buy = Ui.BoxButton(_detail, 30, 704, 440, 64, $"Buy a pack · {one[0]:N0} DP", () => Buy(set, 1), TextRole.Subhead);
            var buttons = new List<Button> { buy };
            buy.targetGraphic.color = T.Primary;
            if (product)
            {
                // The counter product: one at a time, its limit a day, no box.
                int left = ProductLeft();
                Ui.OneLine(Ui.Text(Ui.Box(_detail, 500, 704, 440, 64), left > 0 ? $"{left} left today" : SoldOutLine(),
                    TextRole.Body, left > 0 ? T.GoldSoft : T.Warn, TextAnchor.MiddleLeft), UiTheme.Floor);
            }
            else buttons.Add(Ui.BoxButton(_detail, 500, 704, 440, 64, fiveLabel, () => Buy(set, 5), TextRole.Subhead));
            if (Calendar != null)
                foreach (var b in buttons) Ui.OneLine(b.GetComponentInChildren<Text>(), UiTheme.Size(TextRole.Small));
            if (row.Locked || product && ProductLeft() <= 0)
                foreach (var b in buttons)
                {
                    b.interactable = false;
                    // The plain fill: the disabled tint (UiTheme.Disabled) takes it to the design's ButtonOff (not ButtonOff darkened again).
                    b.targetGraphic.color = T.Button;
                    b.GetComponentInChildren<Text>().color = T.TextDim;
                }
            // Under the Pick's buttons: how long Gus's price lasts today. The box row and the caption move down for it.
            float boxY = 778, boxH = 56, noteY = 840, noteH = 36;
            if (pick && Calendar is GameCalendar day)
            {
                int left = GusPick.LeftToday(day);
                Ui.OneLine(Ui.Text(Ui.Box(_detail, 30, 772, 920, 24), left > 0 ? $"Gus's price on {left} more pack{(left == 1 ? "" : "s")} today" : "Gus's price is done for today",
                    TextRole.Small, left > 0 ? T.Good : T.TextMuted, TextAnchor.MiddleLeft), UiTheme.Floor);
                boxY = 800; boxH = 46; noteY = 848; noteH = 32;
            }
            if (box)
            {
                int price = ShopPrices.Box(set);
                Ui.BoxButton(_detail, 30, boxY, 440, boxH, $"Buy a box · {ShopPrices.BoxPacks} packs · {price:N0} DP", () => BuyBox(set), TextRole.Label);
                var promise = ShopPrices.BoxTop(set);
                Ui.Text(Ui.Box(_detail, 500, boxY, 440, boxH), promise is Rarity t ? $"At least one {CardFoil.ColoredName(t)} in every box ({ShopPrices.BoxDiscount * 100:0}% off {ShopPrices.BoxPacks} packs)"
                    : $"{ShopPrices.BoxDiscount * 100:0}% off {ShopPrices.BoxPacks} packs", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft).supportRichText = true;
            }
            Ui.Text(Ui.Box(_detail, 30, noteY, 920, noteH),
                "The best card is always last. You keep every version of a card (rarity, printing, text, condition); only a 4th identical copy turns into DP.",
                TextRole.Caption, T.TextFaint, TextAnchor.MiddleLeft);
        }

        private static string Plural(Rarity r) => Rarities.Name(r) + "s";

        /// <summary>
        /// "Why this set", from the tags (SHOP-REWORK-SPEC section 2): "Wanted for Tearlaments (3): Havnis, Merrli, Scheiren",
        /// "Tink plays: Cyber Dragon", "In your Warriors deck (2): Marauding Captain, Command Knight". Up to 5 cards a line.
        /// </summary>
        private List<string> WhyLines(PackSet set)
        {
            if (_why.TryGetValue(set, out var cached)) return cached;
            var T = UiTheme.Current;
            var lines = new List<string>();
            if (_tags != null)
            {
                var tagged = set.Pool.Values.SelectMany(c => c).Distinct().OrderBy(c => c).Select(c => (code: c, tags: PackTags.For(c, _tags))).ToList();
                string Names(IEnumerable<uint> codes)
                {
                    var list = codes.ToList();
                    var names = list.Take(5).Select(c => _cards.Get(c)?.Name ?? c.ToString());
                    // "(+7 more)" never breaks inside its parentheses (a no-break space).
                    return string.Join(", ", names) + (list.Count > 5 ? $" (+{list.Count - 5}\u00A0more)" : "");
                }
                var wanted = tagged.Where(t => t.tags.Wanted).Select(t => t.code).ToList();
                if (wanted.Count > 0)
                    lines.Add($"<color={T.GoldSoftHex}>Wanted for {(tagged[0].tags.WantedFor.Length > 0 ? tagged[0].tags.WantedFor : "your deck")} ({wanted.Count}):</color> {Names(wanted)}");
                // Who plays its cards, the first opponent you'll meet first.
                if (!SelectionPacks.IsHousePack(set))
                {
                    var first = PackTags.Count(set, _tags).firstPlayer;
                    var players = tagged.Where(t => t.tags.PlayedBy.Count > 0).SelectMany(t => t.tags.PlayedBy.Select(p => (player: p, t.code)))
                        .GroupBy(p => p.player).OrderBy(g => g.Key == first ? 0 : 1).ThenByDescending(g => g.Count()).ToList();
                    if (players.Count > 0)
                    {
                        var line = $"<color={T.InfoHex}>{players[0].Key} plays:</color> {Names(players[0].Select(p => p.code))}";
                        // "· Tink plays some too", "· Tink and Old Gus play some too", "· Tink, Old Gus, Ryo and more play some too".
                        var others = players.Skip(1).Take(3).Select(g => g.Key).ToList();
                        if (players.Count > 4) others.Add("more");
                        if (others.Count > 0)
                            line += $" <color={T.TextDimHex}>· {CampaignState.JoinNames(others)} play{(others.Count == 1 ? "s" : "")} some too</color>";
                        lines.Add(line);
                    }
                }
                var decks = tagged.Where(t => t.tags.InDeck.Length > 0).GroupBy(t => t.tags.InDeck).ToList();
                if (decks.Count > 0)
                {
                    var mine = decks.First();
                    lines.Add($"<color={T.InfoSoftHex}>In your {mine.Key} deck ({mine.Count()}):</color> {Names(mine.Select(t => t.code))}"
                              + (decks.Count > 1 ? $" <color={T.TextDimHex}>· and {decks.Skip(1).Sum(d => d.Count())} in your other decks</color>" : ""));
                }
            }
            return _why[set] = lines;
        }

        /// <summary>The odds rows: each rarity above Common (above the base in a rarity set), rarest last: "Ultra Rare · 15 cards · 1 in 3.0 packs".</summary>
        private static List<string> OddsRows(PackSet set)
        {
            bool rarity = IsReal(set) && PackCatalog.IsRaritySet(set);
            var floor = rarity ? PackCatalog.BaseRarity(set) : Rarity.Common;
            return PackOdds.For(set).Where(o => o.Rarity > floor && o.AtLeastOne > 0)
                .Select(o => $"{CardFoil.ColoredName(o.Rarity)} · {o.Cards} card{(o.Cards == 1 ? "" : "s")} · {PackOdds.Text(o)}").ToList();
        }

        /// <summary>"A box of 24: about 8 Ultra Rares and 3 Secret Rares, and always at least one Secret Rare."</summary>
        private static string BoxLine(PackSet set)
        {
            var top = ShopPrices.BoxTop(set);
            bool rarity = PackCatalog.IsRaritySet(set);
            var floor = rarity ? PackCatalog.BaseRarity(set) : Rarity.SuperRare;
            var counts = PackOdds.For(set).Where(o => o.Rarity > floor && ShopVoice.Tier(o.Rarity) != null)
                .Select(o => (o.Rarity, n: (int)Math.Round(PackOdds.PerBox(o)))).Where(c => c.n >= 1).Take(3)
                .Select(c => $"{c.n} {(c.n == 1 ? Rarities.Name(c.Rarity) : Plural(c.Rarity))}").ToList();
            var about = counts.Count > 0 ? "about " + CampaignState.JoinNames(counts) : "";
            var always = top is Rarity t ? $"always at least one {Rarities.Name(t)}" : "";
            var tail = about.Length > 0 && always.Length > 0 ? $"{about}, and {always}" : about + always;
            return $"A box of {ShopPrices.BoxPacks}: {(tail.Length > 0 ? tail : "the set's packs at a discount")}.";
        }

        /// <summary>"Condition: Mint 45% · Near Mint 45% · Excellent 9% · Played 1% (Super Rare and up: 40 / 48 / 10 / 2)".</summary>
        private static string Condition()
        {
            string Pct(double share) => $"{Math.Round(share * 100):0}";
            var pack = Grades.ConditionOdds(CopySource.Pack).Select(w => $"{w.word} {Pct(w.share)}%");
            var foil = Grades.ConditionOdds(CopySource.Foil).Select(w => Pct(w.share));
            return $"Condition when pulled: {string.Join(" · ", pack)} (Super Rare and up: {string.Join(" / ", foil)})";
        }

        /// <summary>A card face at a rarity, centered at a point in <paramref name="parent"/>.</summary>
        private RectTransform Face(RectTransform parent, Vector2 center, Vector2 size, uint code, Rarity rarity, float strength, CopyLook look = default, uint cover = 0)
        {
            var info = _cards.Get(code);
            var card = new FieldCard
            {
                Code = code, Type = info?.Type ?? 0, Level = info?.Level ?? 0, Attack = info?.Attack ?? 0,
                Defense = info?.Defense ?? 0, Position = 0x1, IsPublic = true,
            };
            var view = CardView.Create(parent, center, size, card, info, 0, true, null, offField: true);
            foreach (var art in view.GetComponentsInChildren<RawImage>()) CardFoil.Apply(art, info, rarity, strength, look, cover);
            foreach (var g in view.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            return (RectTransform)view.transform;
        }

        // ---- Buying and opening ----------------------------------------------------------------------

        private int _packsLeft;
        /// <summary>The set's progress before this pack (for the summary's "Set 42/60 (+1)").</summary>
        private (int owned, int total) _progressBefore;
        private PackSet? _openSet;

        private void Buy(PackSet set, int packs)
        {
            var T = UiTheme.Current;
            if (_rowOf.TryGetValue(set, out var row) && row.Locked) return;
            if (IsProduct(set) && ProductLeft() < packs)
            {
                _status.text = $"<color={T.BadHex}>{SoldOutLine()}</color>";
                return;
            }
            // Today's quote: each pack at its own price (Gus's price on the Pick's first packs of the day).
            var prices = Quote(set, packs);
            var cost = prices.Sum();
            if (_state.Profile!.Dp < cost)
            {
                _status.text = $"<color={T.BadHex}>Not enough DP:</color> {packs} pack{(packs == 1 ? "" : "s")} cost {cost} DP, you have {_state.Profile!.Dp}. Win campaign duels for more.";
                return;
            }
            if (!Charge(set, prices))
            {
                _status.text = $"<color={T.BadHex}>Nothing bought:</color> the price changed. Try again.";
                return;
            }
            _state.Save();
            if (!CampaignState.SecretsMutant("pickevent")) PickBought(set);
            int atGus = AtGusPrice(set, prices);
            _status.text = $"Bought {(packs == 1 ? "a pack" : $"{packs} packs")} of {set.Info.Name} for {cost:N0} DP"
                           + (atGus == 0 ? "." : atGus == packs ? " at Gus's price." : $" ({atGus} at Gus's price).");
            _prices.Clear();
            foreach (var p in prices) _prices.Enqueue(p);
            _packsLeft = packs;
            OpenPack(set);
        }

        /// <summary>The prices of the packs bought and not opened yet, in order (each opens at its own: OpenPack's price).</summary>
        private readonly Queue<int> _prices = new Queue<int>();

        /// <summary>The next bought pack's price (the set's own when the queue is empty, as before the calendar).</summary>
        private int NextPrice(PackSet set) => _prices.Count > 0 ? _prices.Dequeue() : set.Price;

        private void BuildOpening()
        {
            var T = UiTheme.Current;
            _opening = Ui.Stretched("Opening", _root, Vector2.zero, Vector2.one);
            Ui.Image(_opening, T.Glass);
            var glow = Ui.Placed("Glow", _opening, new Vector2(0, 40), new Vector2(1800, 900));
            var g = glow.gameObject.AddComponent<RawImage>();
            g.texture = BoardFx.Textures.Glow;
            g.color = new Color(0.35f, 0.45f, 0.9f, 0.18f); // theme: kept, the reveal glow is pack-opening art, not a shell surface
            g.raycastTarget = false;
            _openingTitle = Ui.Text(Ui.Box(_opening, 0, 40, 1660, 50), "", TextRole.Title, T.Gold);
            Typography.Strong(_openingTitle);
            _openingUnlocks = Ui.Text(Ui.Box(_opening, 0, 92, 1660, 30), "", TextRole.Body, T.GoldSoft);
            _openingUnlocks.supportRichText = true;
            // The cards are laid out on the same 1920x1080 frame as the title, summary and buttons (top-left anchored), so
            // their captions keep their room above the summary at any aspect ratio.
            _packCards = Ui.Box(_opening, 0, 0, 1920, 1080);
            // An Ultra Rare or better's name, big above the pack, from its spotlight until the next card turns (10 px above the
            // design's 128, clear of the top row's condition chips).
            _bigName = Ui.Text(Ui.Box(_opening, 0, 118, 1660, 44), "", TextRole.Title, T.Gold);
            Typography.Strong(_bigName);
            // What a revealed card does: hover it.
            var infoBox = Ui.Box(_opening, 1470, 150, 420, 700);
            Ui.Pane(infoBox, T.GlassSoft.WithAlpha(0.92f));
            var infoView = Ui.Stretched("View", infoBox, Vector2.zero, Vector2.one);
            infoView.offsetMin = new Vector2(16, 16);
            infoView.offsetMax = new Vector2(-16, -16);
            infoView.gameObject.AddComponent<RectMask2D>();
            var infoContent = Ui.Rect("Text", infoView);
            infoContent.anchorMin = new Vector2(0, 1);
            infoContent.anchorMax = new Vector2(1, 1);
            infoContent.pivot = new Vector2(0.5f, 1);
            infoContent.sizeDelta = Vector2.zero;
            _cardInfo = Ui.Text(infoContent, "Hover a revealed card to read it.", TextRole.Body, T.TextBright, TextAnchor.UpperLeft);
            _cardInfo.supportRichText = true;
            _cardInfo.verticalOverflow = VerticalWrapMode.Overflow;
            infoContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var infoScroll = infoView.gameObject.AddComponent<ScrollRect>();
            infoScroll.viewport = infoView;
            infoScroll.content = infoContent;
            infoScroll.horizontal = false;
            infoScroll.movementType = ScrollRect.MovementType.Clamped;
            infoScroll.scrollSensitivity = 30;
            _openingSummary = Ui.Text(Ui.Box(_opening, 0, 910, 1660, 34), "", TextRole.Label, T.Text); // clear of the card captions
            _openingSummary.supportRichText = true;
            _openingVoice = Ui.Text(Ui.Box(_opening, 0, 944, 1660, 32), "", TextRole.Body, T.TextSoft);
            _openingVoice.supportRichText = true;
            _revealAll = Ui.BoxButton(_opening, 430, 984, 240, 56, "Reveal all", StartRevealAll, TextRole.Label).gameObject;
            _openAnother = Ui.BoxButton(_opening, 710, 984, 240, 56, "Next pack", () =>
            {
                // Prize Packs: the next one won; a Recipe Book pack: another bought there; the shop's: the next one bought (or another).
                if (_prizing) { if (_prizeQueue.Count > 0) OpenPrize(_prizeTitle, _prizeQueue.Dequeue()); }
                else if (_showing == Showing.Recipe) RecipeAnother();
                else if (_showing == Showing.LastCall) { if (_lcPacks.Count > 0) LastCallPack(); }
                else if (_showing == Showing.Counter) { if (_counterPacks.Count > 0) CounterPack(); }
                else if (_openSet != null) OpenPack(_openSet);
            }, TextRole.Label);
            _openAnother.targetGraphic.color = T.Primary; // the opening screen's one primary
            _openingBack = Ui.BoxButton(_opening, 990, 984, 240, 56, "Back to shop", () =>
            {
                if (_prizing) { FinishPrizes(); return; }
                if (_over) { FinishOver(); return; }
                BackToShop();
            }, TextRole.Label);
            _opening.gameObject.SetActive(false);
        }

        /// <summary>The opening screen's buttons that are showing, side by side and centered under the cards.</summary>
        private void ArrangeButtons()
        {
            const float width = 240, gap = 40, center = 830;
            var shown = new[] { _revealAll, _openAnother.gameObject, _openingBack.gameObject }.Where(b => b.activeSelf).ToList();
            float x = center - (shown.Count * width + (shown.Count - 1) * gap) / 2;
            foreach (var b in shown)
            {
                ((RectTransform)b.transform).anchoredPosition = new Vector2(x, -984);
                x += width + gap;
            }
        }

        /// <summary>
        /// The opening screen's Back to shop. Packs bought together are paid for up front, so any not opened yet go
        /// straight into the collection (a 4th copy turns into DP as in any pack), with a line saying what they gave.
        /// </summary>
        private void BackToShop()
        {
            var T = UiTheme.Current;
            string opened = "";
            if (_showing == Showing.Pack && _packsLeft > 0 && _openSet != null && _state.Profile is Profile profile)
            {
                int packs = _packsLeft, cards = 0, news = 0, sold = 0, refund = 0, versions = 0;
                var (before, _) = _state.SetProgress(_openSet);
                for (; _packsLeft > 0; _packsLeft--)
                {
                    var pulls = profile.OpenPack(_openSet, _rng, NextPrice(_openSet), out var r);
                    refund += r;
                    cards += pulls.Count;
                    news += pulls.Count(x => x.isNew);
                    sold += pulls.Count(x => !x.added.Kept);
                    versions += pulls.Count(x => !x.isNew && x.added.NewVersion);
                }
                _state.Save();
                var unlocks = _state.CheckSets();
                var (owned, total) = _state.SetProgress(_openSet);
                opened = $"Opened the other {packs} pack{(packs == 1 ? "" : "s")} of {_openSet.Info.Name} into your collection: {cards} cards, {news} new"
                         + (versions > 0 ? $", {versions} new version{(versions == 1 ? "" : "s")}" : "")
                         + (sold > 0 ? $", {sold} identical extra cop{(sold == 1 ? "y" : "ies")} sold for {refund} DP" : "")
                         + (IsReal(_openSet) && total > 0 && owned > before ? $" · Set {owned}/{total} (+{owned - before})" : "") + ".";
                if (unlocks.Length > 0) opened += $" <color={T.GoldSoftHex}>{unlocks}</color>";
            }
            if (_showing == Showing.LastCall && _lcPacks.Count > 0)
            {
                // Last call's packs were opened at the buy (the engine's): the ones not shown are already in the collection.
                int packs = _lcPacks.Count;
                _lcPacks.Clear();
                opened = $"The other {packs} pack{(packs == 1 ? "" : "s")} of Gus's last call went straight into your collection.";
            }
            StopAllCoroutines();
            EndMoments();
            var held = TakeHeldUnlocks();
            if (held.Length > 0) opened += (opened.Length > 0 ? " " : "") + $"<color={T.GoldSoftHex}>{held}</color>";
            _opening.gameObject.SetActive(false);
            // The collection grew: the rows' set progress and tags again.
            Restock();
            _rows = RowsNow();
            if (_selected != null) Select(_selected);
            if (opened.Length > 0) _status.text = opened;
        }

        private void OpenPack(PackSet set)
        {
            var T = UiTheme.Current;
            bool another = _packsLeft <= 0;
            if (another)
            {
                // "Next pack" after the bought ones: buy another, at today's quote.
                if (IsProduct(set) && ProductLeft() <= 0) { _openingSummary.text = $"<color={T.BadHex}>{SoldOutLine()}</color>"; return; }
                var next = Quote(set, 1);
                if (_state.Profile!.Dp < next[0]) { _openingSummary.text = $"<color={T.BadHex}>Not enough DP for another pack ({next[0]} DP).</color>"; return; }
                if (!Charge(set, next)) { _openingSummary.text = $"<color={T.BadHex}>Nothing bought: the price changed.</color>"; return; }
                _prices.Clear();
                _prices.Enqueue(next[0]);
                _packsLeft = 1;
            }
            _packsLeft--;
            int price = NextPrice(set);
            _openSet = set;
            _showing = Showing.Pack;
            ShopButtons();
            ClearOpening();
            _progressBefore = _state.SetProgress(set);
            _tags ??= _state.Tags();

            // Yours as soon as the pack is open; a 4th copy of a card turns into DP instead (at most half the price).
            foreach (var (pull, isNew, added) in _state.Profile!.OpenPack(set, _rng, price, out _refund))
                _pack.Add(new PackCard { Pull = pull, New = isNew, Added = added, Hit = PackOdds.IsHit(set, pull.Rarity), Tags = TagsOf(pull.Code) });
            _state.Save();
            if (another && !CampaignState.SecretsMutant("pickevent")) PickBought(set);
            // A set completed by this pack: its framed card and poster (card unlocks; saved when it pays).
            int copiesBefore = _state.Profile!.Collection.Total;
            // Held until the last card is face up (Summarize): "Gus frames..." or a new stamp would give the pull away.
            _heldUnlocks = _state.CheckSets();
            _openingUnlocks.text = "";
            _unlockCopies = _state.Profile!.Collection.Total - copiesBefore;

            _openingTitle.text = $"{set.Info.Name}";
            _openingSummary.text = "Click a card to flip it.";
            _openingVoice.text = "";
            _cardInfo.text = OddsInfo(set); // the odds until the first card turns
            _revealAll.SetActive(true);
            _openAnother.GetComponentInChildren<Text>().text = _packsLeft > 0 ? $"Next pack ({_packsLeft} left)" : AnotherLabel(set);
            // The counter product's last pack of the day: no "Another".
            if (_packsLeft <= 0 && IsProduct(set) && ProductLeft() <= 0) _openAnother.gameObject.SetActive(false);
            ArrangeButtons();
            DealPack(WrapperOf(set));
        }

        private PackCardTags? TagsOf(uint code)
        {
            if (_tags == null) return null;
            var tags = PackTags.For(Banlist.BaseCode(code, _cards), _tags);
            if (DebugPlayers != null) tags.PlayedBy = DebugPlayers.ToList();
            return tags;
        }

        /// <summary>For checks (JAK-225): who plays every card pulled from now on, whatever the campaign's decks; null: the decks' own.</summary>
        internal static IReadOnlyList<string>? DebugPlayers;
        /// <summary>For checks (`-shopmutant tagcut`): a tag line too long for its card loses its end, as before JAK-47.</summary>
        internal static bool DebugTagCut;

        // ---- Booster boxes -------------------------------------------------------------------------------

        private BoxResult? _box;

        /// <summary>
        /// A box of a featured set (<see cref="BoosterBox"/>): 24 packs at once, at least one of the set's guaranteed rarity.
        /// The opening screen shows the box's summary, then its 10 best pulls face down, the promised card last.
        /// </summary>
        private void BuyBox(PackSet set)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            int price = ShopPrices.Box(set);
            if (profile.Dp < price)
            {
                _status.text = $"<color={T.BadHex}>Not enough DP:</color> a box costs {price:N0} DP, you have {profile.Dp:N0}. Win campaign duels for more.";
                return;
            }
            _progressBefore = _state.SetProgress(set);
            _tags ??= _state.Tags();
            var box = BoosterBox.Open(profile, set, price, _rng);
            if (!box.Opened) { _status.text = $"<color={T.BadHex}>The box couldn't be opened.</color>"; return; }
            _box = box;
            _state.Save();
            if (!CampaignState.SecretsMutant("pickbox")) PickBought(set);
            int copiesBefore = profile.Collection.Total;
            var unlocks = _state.CheckSets();
            _unlockCopies = profile.Collection.Total - copiesBefore;
            _status.text = unlocks.Length > 0 ? $"<color={T.GoldSoftHex}>{unlocks}</color>" : $"Bought a box of {set.Info.Name} for {price:N0} DP.";

            _openSet = set;
            _showing = Showing.Box;
            _packsLeft = 0;
            ClearOpening();
            _refund = box.Refund;
            // The 10 best pulls, least rare first, and the box's promise last.
            int topper = box.Pulls.FindIndex(p => p.pull.Code == box.Topper.Code && p.pull.Rarity == box.Topper.Rarity);
            var best = box.Pulls.Select((p, i) => (p, i)).Where(x => x.i != topper)
                .OrderByDescending(x => x.p.pull.Rarity).ThenByDescending(x => x.p.isNew).Take(9).OrderBy(x => x.p.pull.Rarity).Select(x => x.p).ToList();
            if (topper >= 0) best.Add(box.Pulls[topper]);
            foreach (var (pull, isNew, added) in best)
                _pack.Add(new PackCard { Pull = pull, New = isNew, Added = added, Hit = PackOdds.IsHit(set, pull.Rarity), Tags = TagsOf(pull.Code) });
            if (topper >= 0) _pack[_pack.Count - 1].Topper = true;

            // Every pull is one of: kept (some of them a new version of a card you own), or a 4th identical copy sold, so the
            // kept and the sold add up to the box's cards (nothing you own is pushed out: Added.Replaced is always null).
            int news = box.Pulls.Count(p => p.isNew), kept = box.Pulls.Count(p => p.added.Kept);
            int versions = box.Pulls.Count(p => !p.isNew && p.added.NewVersion);
            var sold = box.Pulls.Where(p => !p.added.Kept).ToList();
            var progress = _state.SetProgress(set);
            _openingTitle.text = $"{set.Info.Name} · Booster Box";
            _openingUnlocks.text = unlocks;
            _openingSummary.text = $"{box.Pulls.Count} cards · {news} new"
                                   + (versions > 0 ? $" · {versions} new version{(versions == 1 ? "" : "s")}" : "")
                                   + $" · {kept} copies kept"
                                   + (sold.Count > 0 ? $" · {sold.Count} identical extra cop{(sold.Count == 1 ? "y" : "ies")} sold for {box.Refund} DP"
                                                     + (box.Refund < sold.Sum(p => p.added.Dp) ? " (at most half the box's price)" : "") : "")
                                   + SetLine(set, progress)
                                   + $" · You have <color={T.GoldHex}>{profile.Dp:N0} DP</color>";
            _openingVoice.text = Say(_state.Voice.Pick("box", profile, _state.Circuits, NoFill));
            _state.Save();
            _cardInfo.text = OddsInfo(set);
            _revealAll.SetActive(true);
            _openAnother.gameObject.SetActive(false);
            ArrangeButtons();
            DealPack(); // no wrapper: the box's summary is up from the start
        }

        /// <summary>" · Set 42/60 (+1)" for a real set (empty otherwise).</summary>
        private string SetLine(PackSet set, (int owned, int total) now)
        {
            if (!IsReal(set) || now.total == 0) return "";
            int gained = now.owned - _progressBefore.owned;
            return $" · Set {now.owned}/{now.total}" + (gained > 0 ? $" <color={UiTheme.Current.GoodHex}>(+{gained})</color>" : "");
        }

        /// <summary>The opening screen emptied for the next pack.</summary>
        private void ClearOpening()
        {
            StopAllCoroutines();
            EndMoments();
            if (TakeHeldUnlocks() is { Length: > 0 } held) _status.text = $"<color={UiTheme.Current.GoldSoftHex}>{held}</color>";
            _opening.gameObject.SetActive(true);
            _opening.SetAsLastSibling();
            for (int i = _packCards.childCount - 1; i >= 0; i--) Destroy(_packCards.GetChild(i).gameObject);
            _pack.Clear();
            _cursor = -1;
            _cardMark = null; // went with the cards
            _summarized = false;
            _openingVoice.text = "";
            _cardInfo.text = "Hover a revealed card to read it.";
        }

        /// <summary>
        /// Lays <see cref="_pack"/> out face down and deals it in: out of its drawn wrapper (<paramref name="wrap"/>: a pack),
        /// or growing in place (a box). Reduced motion (and checks) put the cards straight in their slots.
        /// </summary>
        private void DealPack(WrapperLook? wrap = null)
        {
            // Two rows: 5 then the rest, the best cards at the end; left of center, clear of the card info box on the right.
            // A pack of five (a Prize Pack) is one row, a little lower. Under each card: its rarity, name and why it matters.
            var size = _pack.Count <= 5 ? new Vector2(184, 268) : new Vector2(172, 250);
            for (int i = 0; i < _pack.Count; i++)
            {
                var card = _pack[i];
                int row = i < 5 ? 0 : 1, col = i < 5 ? i : i - 5, inRow = row == 0 ? Math.Min(5, _pack.Count) : _pack.Count - 5;
                var center = new Vector2((col - (inRow - 1) / 2f) * 220 - 130, row == 0 ? (_pack.Count <= 5 ? 60 : 226) : -152);
                card.Home = center;
                card.Slot = Ui.Placed("Slot", _packCards, center, size);
                card.Group = card.Slot.gameObject.AddComponent<CanvasGroup>();
                if (card.Hit)
                {
                    // Hits glow through the back before they're turned.
                    var glow = Ui.Placed("Glow", card.Slot, Vector2.zero, size * 1.9f).gameObject.AddComponent<RawImage>();
                    glow.texture = BoardFx.Textures.Glow;
                    glow.color = WithAlpha(RarityGlow(card.Pull.Rarity), 0.35f);
                    glow.raycastTarget = false;
                    card.Glow = glow;
                }
                card.Back = Ui.Stretched("Back", card.Slot, Vector2.zero, Vector2.one);
                // The player's card back picture, or the drawn one (navy, gold border and star) the duel uses too.
                CardView.DrawBack(card.Back);
                var flip = card;
                Ui.Clickable(card.Back, () => StartTurn(flip), hover: () => PointCard(flip));
            }
            if (Still)
            {
                PackSounds.Opened(); // the tear is heard, with nothing to watch
                return;
            }
            foreach (var card in _pack)
            {
                card.Slot.localScale = Vector3.one * 0.6f;
                if (wrap == null) continue;
                // Inside the pack until it tears: unseen, and not to be clicked through it.
                card.Slot.anchoredPosition = Mouth;
                card.Group.alpha = 0;
                card.Group.blocksRaycasts = false;
            }
            if (wrap != null) BuildWrapper(wrap);
            _dealing = true;
            _torn = false;
            _dealFrame = Time.frameCount;
            _dealRoutine = StartCoroutine(Deal(wrap != null));
        }

        // ---- The reveal's moments (REWARDS-UI-2026-11-30 section 3) --------------------------------------------------------
        //
        // The wrapper and the deal, each card's turn (with its spotlight at Ultra Rare and up), Reveal all and the set count
        // are moments: they only decorate, every button is live from the first frame, and any input (a key, a click, a pad
        // button) finishes the ones running, drawn at their end, before it acts (the Album's rule; a moment that started this
        // frame plays on). Reduced motion draws every end state at once (the pills, the halos and the big name still show);
        // checks do the same unless a step turns DebugSkipMoments off.

        /// <summary>For checks: every moment drawn at its end at once (on in check runs; the pack reveal's own steps turn it off).</summary>
        public bool DebugSkipMoments { get; set; } = SkipsMoments(Environment.GetCommandLineArgs());

        /// <summary>
        /// Whether a launch skips the moments by default: an automated `-*check` only (not -p0/-p1, -editor or -autoclick,
        /// which a person watches).
        /// </summary>
        public static bool SkipsMoments(IEnumerable<string> args) => args.Any(a => a.Length > 6 && a.StartsWith("-") && a.EndsWith("check", StringComparison.Ordinal));
        private bool Still => FxSettings.ReducedMotion || DebugSkipMoments;

        /// <summary>The pack's mouth (the wrapper's top edge, in the cards' frame), where the cards come out.</summary>
        private static readonly Vector2 Mouth = new Vector2(-130, 196);
        /// <summary>The opening shown: each pack moves it on, so a Reveal all from an earlier pack stops.</summary>
        private int _gen;
        private RectTransform? _wrapper, _wrapperTop;
        private bool _dealing, _torn;
        private int _dealFrame;
        private Coroutine? _dealRoutine;
        private bool _revealingAll;
        private int _revealAllFrame, _revealToken;
        /// <summary>The card in the spotlight (lifted, the rest dimmed), null when none.</summary>
        private PackCard? _spot;
        private Text _bigName = null!;
        /// <summary>The turns' sounds, due at (unscaled) times: a fast-forward drops them and plays the best card's once.</summary>
        private readonly List<(float at, string name, float volume, PackCard? card)> _due = new List<(float, string, float, PackCard?)>();
        /// <summary>The cards in the order they turned (indexes in <see cref="_pack"/>).</summary>
        private readonly List<int> _turnOrder = new List<int>();
        private readonly List<float> _turnTimes = new List<float>();
        private bool _counting;
        private int _countFrame;
        private string _countFinal = "";
        private Coroutine? _countRoutine;

        /// <summary>For checks: sweeps and prized moments started on turned cards, fast-forwards, moments an input finished.</summary>
        public int DebugPackSweeps { get; private set; }
        public int DebugPackFull { get; private set; }
        public int DebugFastForwards { get; private set; }
        public int DebugMomentsFinished { get; private set; }

        private bool MomentRunning => _dealing || _revealingAll || _counting || _pack.Any(c => c.Turning);

        /// <summary>The opening emptied: nothing runs on, nothing waits to sound, no sweep is left on a card that's gone.</summary>
        private void EndMoments()
        {
            _gen++;
            _dealing = _revealingAll = _counting = false;
            _dealRoutine = _countRoutine = null;
            foreach (var card in _pack) { card.Turning = false; card.Routine = null; } // (their coroutines were stopped)
            _spot = null;
            _wrapper = _wrapperTop = null; // (it goes with the cards)
            _due.Clear();
            _turnOrder.Clear();
            _turnTimes.Clear();
            if (_bigName != null) _bigName.text = "";
            CardFoil.ClearPackSweeps();
        }

        /// <summary>An input this frame (any key, mouse button or pad button) finishes the moments running, drawn at their end.</summary>
        private void FinishMoments()
        {
            int frame = Time.frameCount;
            if (_dealing && _dealFrame < frame) { FinishDeal(); DebugMomentsFinished++; }
            if (_revealingAll && _revealAllFrame < frame) FastForward();
            foreach (var card in _pack.Where(c => c.Turning && c.TurnFrame < frame).ToList()) FinishTurn(card, sound: true);
            if (_counting && _countFrame < frame) FinishCount();
        }

        private static bool AnyInputThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!device.enabled) continue;
                if (device is UnityEngine.InputSystem.Keyboard k && EnterKey.AnyDown(k)) return true;
                if (device is UnityEngine.InputSystem.Mouse m && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
                if (device is UnityEngine.InputSystem.Gamepad g)
                    foreach (var c in g.allControls)
                        if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame && !b.synthetic) return true;
            }
            return false;
#else
            return Input.anyKeyDown;
#endif
        }

        /// <summary>R (or the pad's Y, its Extra action) on the opening: Reveal all.</summary>
        private static bool RevealKey()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.rKey.wasPressedThisFrame) return true;
            return UnityEngine.InputSystem.Gamepad.current != null && ControllerSupport.WasPressed(PadAction.Extra);
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        // The wrapper: a drawn pack in the set's colour (one of 8, picked by its code), its name, code and card count on the
        // front, and the odds printed under them ("The odds are on the wrapper"). A Contraband Pack is in the alley's colours.
        private sealed class WrapperLook
        {
            public string Name = "", Code = "", Count = "", OddsTitle = "ODDS PER PACK";
            public List<string> Odds = new List<string>();
            public Color Fill, Edge, Ink, Soft;
        }

        private static readonly string[] Hues = { "#9E2B3A", "#24599A", "#23744A", "#6E3A8E", "#A85E1E", "#17717A", "#8C2D68", "#4F6322" };

        /// <summary>A pack's colour: one of <see cref="Hues"/>, the same every time for the same code (FNV-1a, not the runtime's hash).</summary>
        private static WrapperLook Colored(WrapperLook w, string key, bool alley = false)
        {
            if (alley)
            {
                var a = UiTheme.BackAlley;
                w.Fill = a.Panel; w.Edge = a.Deep; w.Ink = a.TextBright; w.Soft = a.Brass;
                return w;
            }
            uint h = 2166136261;
            foreach (var ch in key) h = (h ^ ch) * 16777619;
            var fill = Ui.Hex(Hues[h % (uint)Hues.Length]);
            w.Fill = fill;
            w.Edge = Color.Lerp(fill, Color.black, 0.45f);
            w.Ink = Ui.Hex("#F6F2E8");
            w.Soft = Ui.Hex("#FFE3A0");
            return w;
        }

        private WrapperLook WrapperOf(PackSet set) => Colored(new WrapperLook
        {
            Name = set.Info.Name, Code = set.Info.Code, Count = $"{_pack.Count} cards", Odds = OddsLines(set, all: false),
        }, set.Info.Code);

        /// <summary>A pack's odds, one line a rarity ("Ultra Rare · 1 in 3.0 packs"), rarest last; above the base only unless <paramref name="all"/>.</summary>
        private static List<string> OddsLines(PackSet set, bool all)
        {
            bool rarity = IsReal(set) && PackCatalog.IsRaritySet(set);
            var floor = rarity ? PackCatalog.BaseRarity(set) : Rarity.Common;
            return PackOdds.For(set).Where(o => o.AtLeastOne > 0 && (all || o.Rarity > floor))
                .Select(o => $"{CardFoil.ColoredName(o.Rarity)} · {PackOdds.Text(o)}").ToList();
        }

        /// <summary>The info panel before a card turns: "In a pack of {set}:" and its odds, one line a rarity.</summary>
        private static string OddsInfo(PackSet set) =>
            $"<b><size=22>In a pack of {set.Info.Name}:</size></b>\n" + string.Join("\n", OddsLines(set, all: true));

        /// <summary>The drawn pack, 300 x 480 at layout 680, 300 (centred over the cards' columns), under the cards.</summary>
        private void BuildWrapper(WrapperLook w)
        {
            var root = Ui.Placed("Wrapper", _packCards, new Vector2(-130, 0), new Vector2(300, 480));
            root.SetAsFirstSibling(); // the cards slide out over it
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var body = Ui.Stretched("Body", root, Vector2.zero, Vector2.one);
            Ui.Image(body, w.Edge).raycastTarget = false;
            var face = Ui.Box(body, 8, 8, 284, 434);
            Ui.Image(face, w.Fill).raycastTarget = false;
            var sheen = Ui.Placed("Sheen", face, new Vector2(-60, 90), new Vector2(360, 300)).gameObject.AddComponent<RawImage>();
            sheen.texture = BoardFx.Textures.Glow;
            sheen.color = new Color(1, 1, 1, 0.14f); // theme: kept, the pack's own print
            sheen.raycastTarget = false;
            // The bottom crimp: ridges across a dark band.
            Crimp(Ui.Box(body, 0, 446, 300, 34), w.Edge);
            var name = Ui.Text(Ui.Box(body, 20, 90, 260, 66), w.Name, TextRole.Heading, w.Ink);
            Typography.Strong(name);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = UiTheme.Size(TextRole.Body);
            name.resizeTextMaxSize = UiTheme.Size(TextRole.Heading);
            Ui.OneLine(Ui.Text(Ui.Box(body, 20, 158, 260, 28), w.Code, TextRole.Label, w.Soft), UiTheme.Floor);
            Ui.Text(Ui.Box(body, 20, 186, 260, 24), w.Count, TextRole.Small, w.Ink.WithAlpha(0.85f));
            var odds = Ui.Box(body, 18, 220, 264, Mathf.Clamp(44 + 17 * w.Odds.Count, 64, 218)); // as tall as its lines
            Ui.Image(odds, new Color(0, 0, 0, 0.5f)).raycastTarget = false; // theme: kept, the pack's own print
            Typography.Strong(Ui.Text(Ui.Box(odds, 12, 8, 240, 20), w.OddsTitle, TextRole.Caption, w.Soft, TextAnchor.MiddleLeft));
            var lines = Ui.Text(Ui.Box(odds, 12, 32, 240, 180), string.Join("\n", w.Odds), TextRole.Caption, w.Ink, TextAnchor.UpperLeft);
            lines.supportRichText = true;
            // The top strip, torn off along its dashed line.
            var top = Ui.Placed("Top", root, new Vector2(0, 240 - 37), new Vector2(300, 74));
            Crimp(top, w.Edge);
            for (int i = 0; i < 15; i++)
                Ui.Image(Ui.Box(top, 6 + i * 20, 70, 10, 3), w.Soft.WithAlpha(0.8f)).raycastTarget = false;
            _wrapper = root;
            _wrapperTop = top;
        }

        /// <summary>A crimped band: its colour with darker ridges across it.</summary>
        private static void Crimp(RectTransform band, Color color)
        {
            Ui.Image(band, color).raycastTarget = false;
            var ridge = Color.Lerp(color, Color.black, 0.35f);
            float w = band.sizeDelta.x;
            for (float x = 4; x < w - 4; x += 12)
                Ui.Image(Ui.Box(band, x, 6, 5, band.sizeDelta.y - 14), ridge).raycastTarget = false;
        }

        /// <summary>
        /// The wrapper holds 0.35 s, its top strip tears off up and to the right (0.25 s, `pack_tear`), and the cards slide out
        /// to their slots (0.3 s each, 0.04 s apart, a `draw` tick each) as the pack fades. A box's cards grow in place.
        /// </summary>
        private IEnumerator Deal(bool wrapped)
        {
            if (wrapped)
            {
                for (float end = Time.unscaledTime + 0.35f; Time.unscaledTime < end;) yield return null;
                PackSounds.Opened();
                _torn = true;
                if (_wrapperTop is RectTransform top)
                {
                    var from = top.anchoredPosition;
                    var group = top.gameObject.AddComponent<CanvasGroup>();
                    yield return Tween(0.25f, t =>
                    {
                        float e = t * t;
                        top.anchoredPosition = from + new Vector2(170, 120) * e;
                        top.localRotation = Quaternion.Euler(0, 0, -28 * e);
                        group.alpha = 1 - t;
                    });
                }
            }
            else
            {
                PackSounds.Opened();
                _torn = true;
            }
            int n = _pack.Count;
            float each = wrapped ? 0.04f : 0.05f, length = wrapped ? 0.3f : 0.22f, t0 = Time.unscaledTime, all = each * Math.Max(0, n - 1) + length;
            var dealt = new bool[n];
            var body = _wrapper != null ? _wrapper.GetComponent<CanvasGroup>() : null;
            for (bool done = false; !done;)
            {
                float t = Time.unscaledTime - t0;
                done = t >= all;
                for (int i = 0; i < n; i++)
                {
                    var card = _pack[i];
                    if (t < each * i) continue;
                    if (!dealt[i])
                    {
                        dealt[i] = true;
                        PackSounds.Dealt(i);
                        card.Group.alpha = 1;
                        card.Group.blocksRaycasts = true;
                    }
                    float k = Mathf.Clamp01((t - each * i) / length);
                    if (wrapped)
                    {
                        float e = 1 - Mathf.Pow(1 - k, 3);
                        card.Slot.anchoredPosition = Vector2.Lerp(Mouth, card.Home, e);
                        card.Slot.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, e);
                    }
                    else card.Slot.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, EaseOutBack(k));
                }
                if (body != null) body.alpha = 1 - Mathf.Clamp01(t / all);
                if (!done) yield return null;
            }
            FinishDeal(inside: true);
        }

        /// <summary>The wrapper and the deal at their end: the pack gone (its tear heard), every card face down in its slot.</summary>
        private void FinishDeal(bool inside = false)
        {
            if (!_dealing) return;
            if (!inside && _dealRoutine != null) StopCoroutine(_dealRoutine);
            _dealRoutine = null;
            _dealing = false;
            if (!_torn) PackSounds.Opened();
            _torn = true;
            if (_wrapper != null) Destroy(_wrapper.gameObject);
            _wrapper = _wrapperTop = null;
            foreach (var card in _pack)
            {
                card.Slot.anchoredPosition = card.Home;
                card.Slot.localScale = Vector3.one;
                card.Group.alpha = 1;
                card.Group.blocksRaycasts = true;
            }
        }

        /// <summary>Reveal all: its button, R or the pad's Y; while it runs, a fast-forward.</summary>
        private void StartRevealAll()
        {
            if (_revealingAll) { FastForward(); return; }
            if (_pack.Count == 0 || _pack.All(c => c.Revealed)) return;
            StartCoroutine(RevealAll());
        }

        /// <summary>
        /// Turns the face-down cards in pack order (the rarest last), paced by rarity: below a hit 0.08 s apart, then a 0.4 s
        /// beat, then each hit on its own (a Super Rare 0.35 s, an Ultra Rare or better its whole spotlight). Any input while
        /// it runs fast-forwards it (<see cref="FastForward"/>). Checks run it 0.06 s a card.
        /// </summary>
        private IEnumerator RevealAll()
        {
            if (_revealingAll || _pack.Count == 0 || _pack.All(c => c.Revealed)) yield break;
            if (_dealing) FinishDeal();
            int token = ++_revealToken, gen = _gen;
            _revealingAll = true;
            _revealAllFrame = Time.frameCount;
            bool quick = DebugSkipMoments, plain = false, beat = false;
            foreach (var card in _pack.ToList())
            {
                if (token != _revealToken || gen != _gen) yield break;
                if (card.Revealed) continue;
                if (card.Hit && plain && !beat && !quick)
                {
                    beat = true;
                    for (float end = Time.unscaledTime + 0.4f; Time.unscaledTime < end;)
                    {
                        yield return null;
                        if (token != _revealToken || gen != _gen) yield break;
                    }
                }
                StartTurn(card);
                plain |= !card.Hit;
                bool big = IsBig(card) && !quick;
                float gap = quick ? 0.06f : !card.Hit ? 0.08f : big ? 0.9f : 0.35f;
                for (float end = Time.unscaledTime + gap; Time.unscaledTime < end || (big && card.Turning);)
                {
                    yield return null;
                    if (token != _revealToken || gen != _gen) yield break;
                }
            }
            if (token == _revealToken && gen == _gen) _revealingAll = false;
        }

        /// <summary>
        /// Reveal all finished at once: every face drawn, every glow settled, no spotlight; only the best card's sounds play,
        /// once: the other cards' sounds still due are dropped, and the best card's play from where they are if its turn had
        /// started them (none twice), else from the start. The last card's big name stays when it's an Ultra Rare or better.
        /// </summary>
        private void FastForward()
        {
            _revealToken++;
            _revealingAll = false;
            var finishing = new List<PackCard>();
            for (int i = 0; i < _pack.Count; i++)
            {
                var card = _pack[i];
                if (!card.Revealed)
                {
                    card.Revealed = card.Turning = true;
                    card.TurnFrame = Time.frameCount;
                    _turnOrder.Add(i);
                    _turnTimes.Add(Time.unscaledTime);
                }
                if (card.Turning) finishing.Add(card);
            }
            if (finishing.Count == 0) { _due.Clear(); return; }
            DebugFastForwards++;
            DebugFastForwardAt = Time.unscaledTime;
            var best = finishing.OrderByDescending(c => c.Pull.Rarity).ThenByDescending(c => c.Hit).First();
            bool started = best.SoundsQueued;
            _due.RemoveAll(d => d.card != best);
            FaceUpAll();
            foreach (var card in finishing)
            {
                card.SoundsQueued = true;
                FinishTurn(card, sound: false);
            }
            if (!started) QueueSounds(best);
        }

        /// <summary>The last card is turning: the prompt and Reveal all go at once (the summary comes when its turn ends).</summary>
        private void FaceUpAll()
        {
            _revealAll.SetActive(false);
            ArrangeButtons();
            if (_showing != Showing.Box) _openingSummary.text = ""; // a box's summary was up from the start
        }

        private static bool IsBig(PackCard c) => c.Hit && c.Pull.Rarity >= Rarity.UltraRare;
        /// <summary>A hit's glow left on once it's face up: 0.25, an Ultra Rare or better's 0.35.</summary>
        private static float Halo(PackCard c) => IsBig(c) ? 0.35f : 0.25f;
        private PackCard? LastTurned => _turnOrder.Count > 0 ? _pack[_turnOrder[_turnOrder.Count - 1]] : null;

        /// <summary>A card's turn starts (a click, Enter, Reveal all): the deal ends first, and an earlier card's big name goes.</summary>
        private void StartTurn(PackCard card)
        {
            if (card.Revealed) return;
            if (_dealing) FinishDeal();
            if (_spot != null) FinishTurn(_spot, sound: true); // (its spotlight ends: the next card is turning)
            _bigName.text = "";
            card.Revealed = card.Turning = true;
            card.TurnFrame = Time.frameCount;
            _turnOrder.Add(_pack.IndexOf(card));
            _turnTimes.Add(Time.unscaledTime);
            if (_pack.All(c => c.Revealed)) FaceUpAll();
            var routine = StartCoroutine(Turn(card));
            if (card.Turning) card.Routine = routine; // (a still turn has ended already)
        }

        /// <summary>
        /// One card's turn: an Ultra Rare or better's glow swells and it wobbles; it squashes, its face shows (the sweep, the
        /// pill, the tags popping), and it unsquashes; then its spotlight (Ultra and up) or its glow's flare (Super Rare), and
        /// the glow settles to a halo. Still (Reduced motion, checks): the face swaps in, with no motion.
        /// </summary>
        private IEnumerator Turn(PackCard card)
        {
            bool still = Still, big = IsBig(card);
            if (big && card.Glow != null && !still)
            {
                // Anticipation: the glow swells before a rare card turns.
                var glow = card.Glow;
                yield return Tween(0.35f, t =>
                {
                    glow.rectTransform.localScale = Vector3.one * (1 + 0.25f * t);
                    glow.color = WithAlpha(RarityGlow(card.Pull.Rarity), 0.35f + 0.5f * t);
                    card.Slot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 40) * 2.5f * t);
                });
                card.Slot.localRotation = Quaternion.identity;
            }
            // Turn over: squash the back to nothing, swap in the face, and unsquash. The turn's sounds, all of them (PackSounds).
            QueueTurnSounds(card);
            if (!still) yield return Tween(0.12f, t => card.Slot.localScale = new Vector3(1 - t, 1 + 0.05f * t, 1));
            ShowFace(card, moments: !still);
            if (!still)
            {
                var pop = card.Pop;
                yield return Tween(0.15f, t =>
                {
                    float k = Mathf.Clamp01(t * 1.08f);
                    card.Slot.localScale = new Vector3(k, 1.05f - 0.05f * k, 1);
                    if (pop != null) pop.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t);
                });
            }
            if (big)
            {
                BigName(card);
                if (!still) yield return Spotlight(card);
            }
            else if (card.Hit && card.Glow != null && !still)
            {
                var glow = card.Glow;
                var color = RarityGlow(card.Pull.Rarity);
                yield return Tween(0.35f, t =>
                {
                    glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1.3f, t);
                    glow.color = WithAlpha(color, Mathf.Lerp(0.95f, Halo(card), t));
                    card.Slot.localScale = Vector3.one * (1 + 0.04f * Mathf.Sin(t * Mathf.PI));
                });
            }
            EndTurn(card);
        }

        /// <summary>
        /// The spotlight (0.9 s): the card lifts to 1.18 (0.2 s) above the others, which dim to 60 %; it holds 0.5 s while its
        /// glow flares; all settles back (0.2 s). Its big name stays until the next card turns.
        /// </summary>
        private IEnumerator Spotlight(PackCard card)
        {
            _spot = card;
            // Above its neighbours, its keyboard frame (the white double frame, JAK-97) still just above it, as ArrowNav.Mark puts it.
            card.Slot.SetAsLastSibling();
            if (_cardMark != null && _cardMark.gameObject.activeSelf && _cursor == _pack.IndexOf(card))
                _cardMark.SetAsLastSibling();
            var glow = card.Glow;
            var color = RarityGlow(card.Pull.Rarity);
            yield return Tween(0.9f, t =>
            {
                float s = t * 0.9f;
                float lift = s < 0.2f ? Mathf.SmoothStep(0, 1, s / 0.2f) : s < 0.7f ? 1 : 1 - Mathf.SmoothStep(0, 1, (s - 0.7f) / 0.2f);
                card.Slot.localScale = Vector3.one * (1 + 0.18f * lift);
                foreach (var other in _pack) if (other != card) other.Group.alpha = 1 - 0.4f * lift;
                if (glow != null)
                {
                    float g = Mathf.Clamp01(s / 0.6f);
                    glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1.7f, g);
                    glow.color = WithAlpha(color, Mathf.Lerp(0.95f, Halo(card), g));
                }
            });
            EndSpotlight();
        }

        private void EndSpotlight()
        {
            if (_spot == null) return;
            foreach (var other in _pack) other.Group.alpha = 1;
            _spot.Slot.localScale = Vector3.one;
            _spot = null;
        }

        /// <summary>An Ultra Rare or better's name, big above the pack in its colour ("ULTRA RARE").</summary>
        private void BigName(PackCard card)
        {
            _bigName.text = Rarities.Name(card.Pull.Rarity).ToUpperInvariant();
            _bigName.color = Ui.Hex(CardFoil.RarityHex(card.Pull.Rarity));
        }

        /// <summary>A turn at its end: upright, full size, its tag still, its glow a halo; the pack summed up once all are.</summary>
        private void EndTurn(PackCard card)
        {
            card.Slot.localRotation = Quaternion.identity;
            card.Slot.localScale = Vector3.one;
            if (card.Pop != null) card.Pop.localScale = Vector3.one;
            if (card.Glow != null)
            {
                card.Glow.rectTransform.localScale = Vector3.one * (IsBig(card) ? 1.7f : 1.3f);
                card.Glow.color = WithAlpha(RarityGlow(card.Pull.Rarity), Halo(card));
            }
            card.Turning = false;
            card.Routine = null;
            if (!_summarized && _pack.All(c => c.Revealed && !c.Turning)) { _summarized = true; Summarize(); }
        }

        /// <summary>A turn finished by an input: drawn at its end (no sweep); its sounds play if they hadn't started (<paramref name="sound"/>).</summary>
        private void FinishTurn(PackCard card, bool sound)
        {
            if (!card.Turning) return;
            if (card.Routine != null) StopCoroutine(card.Routine);
            card.Routine = null;
            if (sound) QueueTurnSounds(card);
            if (!card.FaceShown) ShowFace(card, moments: false);
            if (_spot == card) EndSpotlight();
            if (IsBig(card) && card == LastTurned) BigName(card);
            DebugMomentsFinished++;
            EndTurn(card);
        }

        private void QueueTurnSounds(PackCard card)
        {
            if (card.SoundsQueued) return;
            card.SoundsQueued = true;
            QueueSounds(card);
        }

        /// <summary>A card's reveal sounds (<see cref="PackSounds.RevealSounds"/>), each at its delay from now.</summary>
        private void QueueSounds(PackCard card)
        {
            float now = Time.unscaledTime;
            foreach (var (name, delay, volume) in PackSounds.RevealSounds(card.Pull.Rarity, card.Hit)) _due.Add((now + delay, name, volume, card));
        }

        private void PumpSounds()
        {
            if (_due.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < _due.Count; i++)
            {
                if (_due[i].at > now) continue;
                var (_, name, volume, _) = _due[i];
                _due.RemoveAt(i--);
                Sounds.Play(name, volume);
            }
        }

        /// <summary>
        /// The card's face in place of its back: the copy you got (its rarity and condition; a Prize Pack's slab in its case),
        /// its pill, name and tags, the side panel reading it. <paramref name="moments"/>: its glint and its arrival (a Rare or
        /// better's sweep, or a prized copy's full moment), which a still or finished turn doesn't get.
        /// </summary>
        private void ShowFace(PackCard card, bool moments)
        {
            card.FaceShown = true;
            card.Back.gameObject.SetActive(false);
            // The copy you got: its rarity and its condition (a sold 4th copy shows plain).
            // A Prize Pack's slab shows as one, in its case, whatever copy the collection kept.
            var look = card.Added.Copy?.Look ?? default;
            if (card.Slab > 0) look = new CopyLook(card.Pull.Rarity, card.Slab, card.Added.Copy?.Seed ?? 0, card.Slab);
            uint key = CardFoil.PackKeys | (uint)Math.Max(0, _pack.IndexOf(card));
            var face = Face(card.Slot, Vector2.zero, card.Slot.sizeDelta, card.Pull.Code, card.Pull.Rarity, 1f, look, key);
            if (card.Slab > 0)
            {
                SlabView.Rim(card.Slot, Vector2.zero, card.Slot.sizeDelta);
                SlabView.RimGlass(card.Slot, Vector2.zero, card.Slot.sizeDelta, face);
            }
            card.Face = face;
            var info = _cards.Get(card.Pull.Code);
            Label(card, info);
            var pulled = card.Pull;
            var grade = card.Slab > 0 ? card.Slab : card.Added.Copy?.Shown ?? 0;
            bool slab = card.Slab > 0;
            var tags = card.Added.Kept ? card.Tags : null;
            // A pull printing an original text reads as that text in the side panel (its texts.txt entry), as it plays.
            var read = card.Added.Copy is CardCopy own && CardDetail.OriginalRow(own) is TextRow row ? _cards.Get(row.Code) ?? info : info;
            // A new version of a card you own, or a 4th identical copy sold: a line under the condition (KEEP-COPIES-UI 5 #6).
            var T0 = UiTheme.Current;
            var keepLine = card.New ? "" : card.Added.Kept && card.Added.NewVersion ? $"<color={T0.GoodHex}>A new version of a card you own: yours to keep.</color>"
                : !card.Added.Kept ? $"<color={T0.Tag(T0.TextMuted)}>A 4th identical copy: {(card.Added.Dp > 0 ? $"sold for {card.Added.Dp} DP" : "not kept")}.</color>" : "";
            card.Read = () => ShowCardInfo(read, pulled.Rarity, grade, slab, tags, keepLine);
            Ui.Clickable(card.Slot, null, hover: () => ReadCard(card));
            ReadCard(card);
            if (moments)
            {
                var foil = face.GetComponentInChildren<CardFoil>();
                if (foil != null) foil.Glint();
                Arrive(card, look, key);
            }
            Spoken(card);
        }

        /// <summary>
        /// A Rare or better arriving face up: the Album's sweep (<see cref="CardFoil.PrizeKind.Sweep"/>) at its rarity's
        /// strength, or, for a copy whose look earns one (<see cref="CardFoil.PrizeOf"/>: a sealed Gem Mint Secret), the full
        /// prized moment with `prize_ping`. Keys in the pack's range, cleared with the pack. None with foils off.
        /// </summary>
        private void Arrive(PackCard card, CopyLook look, uint key)
        {
            var r = card.Pull.Rarity;
            if (CardFoil.Mode == CardFoil.Display.Off || r < Rarity.Rare) return;
            float now = Time.unscaledTime;
            if (CardFoil.PrizeOf(look) == CardFoil.PrizeKind.Full)
            {
                CardFoil.Prizes[key] = new CardFoil.PrizeRun { Start = now, Duration = 1.1f, Kind = CardFoil.PrizeKind.Full, Color = CardFoil.PrizeColor(r) };
                _due.Add((now + 0.69f, "prize_ping", 0.85f, card));
                DebugPackFull++;
                return;
            }
            var color = CardFoil.PrizeColor(r);
            color.a = CardFoil.SweepStrength(r);
            CardFoil.Prizes[key] = new CardFoil.PrizeRun { Start = now, Duration = 0.48f, Kind = CardFoil.PrizeKind.Sweep, Color = color };
            DebugPackSweeps++;
        }

        /// <summary>A line as a card turns over: the box's promise (box-best), a Prize Pack's slab or Secret Rare (prize-pull, once a bracket).</summary>
        private void Spoken(PackCard card)
        {
            var profile = _state.Profile;
            if (profile == null) return;
            VoiceLine? line = null;
            if (_showing == Showing.Box && card.Topper) line = _state.Voice.Pick("box-best", profile, _state.Circuits, NoFill);
            else if (_showing == Showing.Prize && !_prizeContraband && (card.Slab > 0 || card.Pull.Rarity >= Rarity.SecretRare)) line = _state.Voice.PrizePull(profile, _state.Circuits, _prizeSeed);
            if (line == null) return;
            _openingVoice.text = Say(line);
            _state.Save();
        }

        private void Label(PackCard card, CardInfo? info)
        {
            var T = UiTheme.Current;
            // A Rare or better's rarity in a pill of its colour under the card (dark letters, Label down to 16 to fit: "Quarter
            // Century Secret Rare" fits a 172 card's 188 pill); a Common's name only.
            if (card.Pull.Rarity >= Rarity.Rare)
            {
                var pill = Ui.Placed("Pill", card.Slot, new Vector2(0, -card.Slot.sizeDelta.y / 2 - 16), new Vector2(card.Slot.sizeDelta.x + 16, 26));
                Ui.Image(pill, Ui.Hex(CardFoil.RarityHex(card.Pull.Rarity))).raycastTarget = false;
                var word = Ui.Text(pill, Rarities.Name(card.Pull.Rarity), TextRole.Label, Ui.Hex("#101418")); // theme: kept, dark on the rarity's light hue
                Ui.OneLine(word, 16);
            }
            // Long names wrap to two lines within the card's width instead of running into the next card. The box is as tall
            // as the name's lines, so the tag line under it sits right below the name, one line or two.
            float bottom = card.Slot.sizeDelta.y / 2, nameTop = bottom + 30, nameWidth = card.Slot.sizeDelta.x + 16;
            var name = Ui.Text(Ui.Placed("Name", card.Slot, new Vector2(0, -nameTop - 18), new Vector2(nameWidth, 36)),
                info?.Name ?? card.Pull.Code.ToString(), TextRole.Caption, T.TextBody, TextAnchor.UpperCenter);
            float nameHeight = Mathf.Clamp(Mathf.Ceil(name.preferredHeight), 18, 36);
            ((RectTransform)name.transform).sizeDelta = new Vector2(nameWidth, nameHeight);
            ((RectTransform)name.transform).anchoredPosition = new Vector2(0, -nameTop - nameHeight / 2);
            // Why it matters, one line under the name (a kept copy only): your wishlist, who plays it, your deck.
            if (card.Added.Kept && card.Tags is PackCardTags tags && PackTags.Line(tags) is { Length: > 0 } why)
            {
                var color = tags.Wanted ? T.GoldSoft : tags.PlayedBy.Count > 0 ? T.Info : T.InfoSoft;
                var line = Ui.Text(Ui.Placed("Why", card.Slot, new Vector2(0, -nameTop - nameHeight - 10), new Vector2(card.Slot.sizeDelta.x + 30, 18)),
                    why, TextRole.Caption, color);
                Typography.Strong(line);
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = UiTheme.Floor;
                line.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                Ui.OneLine(line);
                // JAK-79: "Captain Brask and 1 more play this" at 1920x1080 cut its end ("... play…"): who plays it is the
                // part that gives way, so a line that needs a cut cuts the first name and keeps "and 1 more play this".
                if (!tags.Wanted && tags.PlayedBy.Count > 0 && line.text != why && !DebugTagCut)
                {
                    string first = tags.PlayedBy[0], rest = why.Substring(first.Length);
                    float room = ((RectTransform)line.transform).rect.width;
                    var settings = line.GetGenerationSettings(Vector2.zero);
                    settings.resizeTextForBestFit = false;
                    settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                    settings.fontSize = line.fontSize;
                    float Width(string text) => TagGen.GetPreferredWidth(text, settings) / line.pixelsPerUnit;
                    int n = first.Length;
                    while (n > 1 && Width(Ui.Cut(first, n, false) + rest) > room) n--;
                    line.text = Ui.Cut(first, n, false) + rest;
                    if (Width(line.text) > room) { line.text = why; Ui.OneLine(line, UiTheme.Floor); }
                }
            }
            string? tag = null;
            var badge = Ui.Hex("#E8433F");
            if (card.New) tag = "NEW";
            // A 4th identical copy turned into DP; one that pays nothing (a Prize or Contraband Pack's) is just not kept.
            else if (!card.Added.Kept) { tag = card.Added.Dp > 0 ? $"+{card.Added.Dp} DP" : "4TH COPY"; badge = Ui.Hex("#B8860B"); }
            // A kept copy of a card you owned, in a version you held none of (KEEP-COPIES-UI 5 #5: the old UPGRADE green).
            else if (card.Added.NewVersion) { tag = "NEW VERSION"; badge = Ui.Hex("#2E8B57"); }
            // The copy's condition, top left (glyph and word, never color alone); every pull is Raw until it's graded.
            if (card.Added.Copy is CardCopy copy)
            {
                var band = Ui.Hex(Grades.Color(copy.Shown));
                // Above the card's top edge, clear of the name a card with no art prints there.
                var chip = Ui.Placed("Condition", card.Slot, new Vector2(-card.Slot.sizeDelta.x / 2 + 48 - 8, card.Slot.sizeDelta.y / 2 + 15), new Vector2(96, 24));
                Ui.Image(chip, band).raycastTarget = false;
                var inner = Ui.Placed("Fill", chip, Vector2.zero, new Vector2(94, 22));
                Ui.Image(inner, T.GlassSoft.WithAlpha(0.92f)).raycastTarget = false;
                var word = Ui.Text(inner, $"{Grades.Glyph(copy.Shown)} {Grades.Word(copy.Shown)}", TextRole.Caption, band);
                Typography.Strong(word);
                word.resizeTextForBestFit = true;
                word.resizeTextMinSize = UiTheme.Floor;
                word.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            }
            // A pull printing an original text (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 4.2: old sets' printings): a gold band
            // over the card's text box, "ORIGINAL TEXT · 2002", clear of the stats line at its foot (the lines under the card
            // stay as they were).
            if (card.Added.Copy is CardCopy printed && CardDetail.CarriesOriginal(printed))
            {
                var year = printed.Printed.Length >= 4 ? $" · {printed.Printed.Substring(0, 4)}" : "";
                var band = Ui.Placed("Original", card.Slot, new Vector2(0, -card.Slot.sizeDelta.y / 2 + 52), new Vector2(card.Slot.sizeDelta.x - 6, 22));
                Ui.Image(band, T.GlassSoft.WithAlpha(0.9f)).raycastTarget = false;
                var words = Ui.Text(band, $"ORIGINAL TEXT{year}", TextRole.Caption, T.GoldSoft);
                Typography.Strong(words);
                words.resizeTextForBestFit = true;
                words.resizeTextMinSize = UiTheme.Floor;
                words.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                words.raycastTarget = false;
            }
            if (tag != null)
            {
                var width = tag.Length > 4 ? 96 : 54;
                var box = Ui.Placed("Tag", card.Slot, new Vector2(card.Slot.sizeDelta.x / 2 - width / 2f + 8, card.Slot.sizeDelta.y / 2 + 15), new Vector2(width, 24));
                Ui.Image(box, badge).raycastTarget = false;
                Typography.Strong(Ui.Text(box, tag, TextRole.Caption, T.Text));
                if (card.New || card.Added.NewVersion) card.Pop = box; // NEW and NEW VERSION pop as the face shows
                if (card.Pop != null && !Still) box.localScale = Vector3.one * 1.3f;
            }
        }

        private int _refund;
        private Text _cardInfo = null!;
        /// <summary>The pack shown has been summed up (and its pull line picked: once a pack).</summary>
        private bool _summarized;

        /// <summary>Shows what a card does in the pack-opening info panel, and every tag of a kept copy.</summary>
        private void ShowCardInfo(CardInfo? info, Rarity rarity, int grade = 0, bool slab = false, PackCardTags? tags = null, string keepLine = "")
        {
            if (info == null) return;
            var T = UiTheme.Current;
            var kind = (info.Type & CardType.Monster) != 0
                ? ((info.Type & CardType.Link) != 0 ? $"Link Monster · ATK {CardDetail.Stat(info.Attack)}"
                    : $"Monster · Level/Rank {info.Level & 0xff} · ATK {CardDetail.Stat(info.Attack)} / DEF {CardDetail.Stat(info.Defense)}")
                : (info.Type & CardType.Spell) != 0 ? "Spell" : "Trap";
            // A slab reads as its label ("Sealed slab · 10 Gem Mint"); a Raw copy as its condition.
            var condition = grade <= 0 ? ""
                : slab ? $"\n<color={Grades.Color(grade)}>{Grades.Glyph(grade)} Sealed slab · {Grades.Label(grade)}: {Grades.Flavor(grade, raw: false)}</color>"
                : $"\n<color={Grades.Color(grade)}>{Grades.Glyph(grade)} {Grades.Condition(grade)}</color>";
            var why = new List<string>();
            if (tags != null)
            {
                if (tags.Wanted) why.Add($"<color={T.GoldSoftHex}>Wanted{(tags.WantedFor.Length > 0 ? $" for {tags.WantedFor}" : "")}</color>");
                if (tags.PlayedBy.Count > 0) why.Add($"<color={T.InfoHex}>{CampaignState.JoinNames(tags.PlayedBy)} play{(tags.PlayedBy.Count == 1 ? "s" : "")} this</color>");
                if (tags.InDeck.Length > 0) why.Add($"<color={T.InfoSoftHex}>In {tags.InDeck}</color>");
            }
            _cardInfo.text = $"<b><size=22>{info.Name}</size></b>\n{CardFoil.ColoredName(rarity)}{condition}" + (keepLine.Length > 0 ? "\n" + keepLine : "") + (why.Count > 0 ? "\n" + string.Join("\n", why) : "") + $"\n{kind}\n\n{info.Text}";
        }

        private void Summarize()
        {
            var T = UiTheme.Current;
            // Nothing left to reveal.
            _revealAll.SetActive(false);
            ArrangeButtons();
            ShowHeldUnlocks();
            if (_showing == Showing.Prize)
            {
                // The pack face up: what it gave (its lines came as it turned).
                var slab = _pack.FirstOrDefault(c => c.Slab > 0);
                int fresh = _pack.Count(c => c.New);
                _openingSummary.text = $"{_pack.Count} cards · {fresh} new"
                                       + (slab != null ? $" · sealed slab: {CardFoil.ColoredName(slab.Pull.Rarity)} {_cards.Get(slab.Pull.Code)?.Name}, Grade {slab.Slab}" : "")
                                       + " · prize cards are for your binder and your decks";
                return;
            }
            var best = _pack.OrderByDescending(c => c.Pull.Rarity).First();
            var news = _pack.Count(c => c.New);
            if (_showing == Showing.Recipe || _showing == Showing.Showcase || _showing == Showing.LastCall)
            {
                int extra = _pack.Count(c => !c.Added.Kept);
                _openingSummary.text = $"{_pack.Count} card{(_pack.Count == 1 ? "" : "s")} · {news} new · best pull: {CardFoil.ColoredName(best.Pull.Rarity)} {_cards.Get(best.Pull.Code)?.Name}"
                                       + (extra > 0 ? $" · {extra} identical extra cop{(extra == 1 ? "y" : "ies")} sold" + (_showing == Showing.LastCall && _refund > 0 ? $" for {_refund:N0} DP" : "") : "")
                                       + $" · You have <color={T.GoldHex}>{_state.Profile!.Dp:N0} DP</color>";
                return;
            }
            if (_showing != Showing.Pack || _openSet == null) return; // a box's summary was up from the start
            var set = _openSet;
            var sold = _pack.Where(c => c.Added.Dp > 0).ToList();
            int versions = _pack.Count(c => !c.New && c.Added.NewVersion);
            int dp = _state.Profile!.Dp;
            string Line((int owned, int total) progress) =>
                $"{_pack.Count} cards · {news} new · best pull: {CardFoil.ColoredName(best.Pull.Rarity)} {_cards.Get(best.Pull.Code)?.Name}"
                + (versions > 0 ? $" · {versions} new version{(versions == 1 ? "" : "s")}" : "")
                + (sold.Count > 0 ? $" · {sold.Count} identical extra cop{(sold.Count == 1 ? "y" : "ies")} sold for {_refund} DP"
                                  + (_refund < sold.Sum(c => c.Added.Dp) ? " (at most half the pack's price)" : "") : "")
                + SetLine(set, progress)
                + $" · You have <color={T.GoldHex}>{dp:N0} DP</color>";
            var now = _state.SetProgress(set);
            _openingSummary.text = Line(now);
            // The set's progress counts up from the old count to the new (0.4 s, a soft tick each).
            if (!Still && IsReal(set) && now.total > 0 && now.owned > _progressBefore.owned)
            {
                _openingSummary.text = Line((_progressBefore.owned, now.total));
                _countFinal = Line(now);
                _counting = true;
                _countFrame = Time.frameCount;
                _countRoutine = StartCoroutine(CountSet(owned => Line((owned, now.total)), _progressBefore.owned, now.owned));
            }
            // At most one line a pack, by the pull rules: a big pull, an opponent's key card, a recipe card, a deck card.
            var moment = new PackMoment
            {
                Set = set, Best = best.Pull.Rarity, BestCode = best.Pull.Code,
                HousePack = SelectionPacks.IsHousePack(set), PreviousHadLine = _lastPackHadLine,
            };
            foreach (var c in _pack.Where(c => c.Added.Kept && c.Tags != null))
            {
                var tags = c.Tags!;
                if (tags.Key && moment.OpponentKey == 0) { moment.OpponentKey = c.Pull.Code; moment.OpponentId = tags.KeyOf; }
                if (tags.Wanted && moment.RecipeCard == 0) moment.RecipeCard = c.Pull.Code;
                if ((c.New || c.Added.NewVersion) && tags.InDeck.Length > 0 && moment.DeckCard == 0) moment.DeckCard = c.Pull.Code;
            }
            var line = _state.Voice.Pull(moment, _state.Profile!, _state.Circuits);
            _lastPackHadLine = line != null;
            _openingVoice.text = Say(line);
            _state.Save();
        }

        /// <summary>A pack's set-completion line (held while its cards were face down), or a Prize Pack's on the first one.</summary>
        private string _heldUnlocks = "";

        /// <summary>The held line shown now: under the title (after a Prize Pack's slab odds) and in the status bar.</summary>
        private void ShowHeldUnlocks()
        {
            var held = _heldUnlocks;
            _heldUnlocks = "";
            if (_showing == Showing.Prize)
            {
                if (_prizeNumber == 1 && _prizeUnlocks.Length > 0 && !_openingUnlocks.text.Contains(_prizeUnlocks)) _openingUnlocks.text += "  ·  " + _prizeUnlocks;
                return;
            }
            if (held.Length == 0) return;
            _openingUnlocks.text = held;
            _status.text = $"<color={UiTheme.Current.GoldSoftHex}>{held}</color>";
        }

        /// <summary>A held line never shown (the pack left before its last card turned): the status bar has it.</summary>
        private string TakeHeldUnlocks()
        {
            var held = _heldUnlocks;
            _heldUnlocks = "";
            return held;
        }

        /// <summary>The summary's set count, from <paramref name="from"/> up to <paramref name="to"/> over 0.4 s, `lp_tick` (0.2) a step.</summary>
        private IEnumerator CountSet(Func<int, string> line, int from, int to)
        {
            float step = 0.4f / Math.Max(1, to - from);
            for (int k = from + 1; k <= to; k++)
            {
                for (float end = Time.unscaledTime + step; Time.unscaledTime < end;) yield return null;
                _openingSummary.text = line(k);
                Sounds.Play("lp_tick", 0.2f);
            }
            _counting = false;
            _countRoutine = null;
        }

        private void FinishCount()
        {
            if (!_counting) return;
            if (_countRoutine != null) StopCoroutine(_countRoutine);
            _countRoutine = null;
            _counting = false;
            _openingSummary.text = _countFinal;
            DebugMomentsFinished++;
        }

        private static Color RarityGlow(Rarity r) => r switch
        {
            >= Rarity.QuarterCenturySecretRare => new Color(1f, 0.55f, 0.95f),
            >= Rarity.SecretRare => new Color(0.9f, 0.5f, 1f),
            >= Rarity.UltraRare => new Color(1f, 0.82f, 0.3f),
            _ => new Color(0.5f, 0.8f, 1f),
        };

        private static IEnumerator Tween(float duration, Action<float> step)
        {
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                step(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step(1);
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        private static float EaseOutBack(float t)
        {
            const float c = 1.70158f;
            return 1 + (c + 1) * Mathf.Pow(t - 1, 3) + c * Mathf.Pow(t - 1, 2);
        }

        // ---- Prize Packs (Brackets) --------------------------------------------------------------------

        /// <summary>Prize Packs being revealed (the opening screen's buttons then lead through them, then <see cref="_prizeDone"/>).</summary>
        private bool _prizing;
        private readonly Queue<List<PrizePull>> _prizeQueue = new Queue<List<PrizePull>>();
        private string _prizeTitle = "", _prizeUnlocks = "";
        private int _prizeCount, _prizeNumber;
        /// <summary>The finished bracket's seed: Hollis's prize-pull line plays once per bracket.</summary>
        private uint _prizeSeed;
        /// <summary>The prizes are an alley bracket's Contraband Packs (Moth's word on them, not Hollis's; their own slab odds).</summary>
        private bool _prizeContraband;
        /// <summary>The alley packs' name on the reveal ("Contraband Pack"; the Invitational's "No Limits Pack").</summary>
        private string _prizePackName = "Contraband Pack";
        private Action? _prizeDone;
        private Button _openingBack = null!;

        /// <summary>
        /// Reveals a finished bracket's Prize Packs (<see cref="Brackets.Finish"/> already put their cards in your collection)
        /// on the pack-opening screen, one after another ("Next pack (n left)"), then <paramref name="done"/>. Set completion
        /// is checked first: the prizes may have finished one. <paramref name="bracketSeed"/>: the bracket's (for Hollis's line).
        /// <paramref name="contraband"/>: an alley bracket's Contraband Packs (<see cref="ContrabandPacks"/>): named so, with
        /// their slab odds, and Moth's line (van:pack) over the first in place of Hollis's. <paramref name="packName"/>: what
        /// they're called on the reveal (the Invitational's No Limits Packs: the same pack over another pool); "" for "Contraband Pack".
        /// </summary>
        public void OpenPrizes(string title, IReadOnlyList<List<PrizePull>> packs, Action done, uint bracketSeed = 0, bool contraband = false, string packName = "")
        {
            _prizeContraband = contraband;
            _prizePackName = packName.Length > 0 ? packName : "Contraband Pack";
            _prizeQueue.Clear();
            foreach (var pack in packs) _prizeQueue.Enqueue(pack);
            _prizeTitle = title;
            _prizeCount = packs.Count;
            _prizeNumber = 0;
            _prizeDone = done;
            _prizeSeed = bracketSeed;
            _prizing = true;
            // This bracket's tags (the shop's may be from an earlier visit, before this cup's wins and wishlist).
            _tags = _state.Tags();
            if (_prizeQueue.Count == 0) { FinishPrizes(); return; }
            int copiesBefore = _state.Profile?.Collection.Total ?? 0;
            _prizeUnlocks = _state.CheckSets();
            OpenPrize(title, _prizeQueue.Dequeue());
            _unlockCopies = (_state.Profile?.Collection.Total ?? 0) - copiesBefore;
        }

        /// <summary>
        /// One Prize Pack on the pack-opening screen: its five pulls face down, least rare first and the sealed slab last
        /// (<see cref="PrizePacks.RevealOrder"/>). Its cards are already yours; Done (or Next pack) moves on. The subtitle
        /// gives the slab's odds ("Prize Pack 1 of 2 · slab: Grade 9 75%, Grade 10 25%").
        /// </summary>
        public void OpenPrize(string title, List<PrizePull> pulls)
        {
            Fresh();
            var T = UiTheme.Current;
            _prizing = true;
            _showing = Showing.Prize;
            _root.gameObject.SetActive(true);
            ClearOpening();
            _refund = 0;
            _unlockCopies = 0;
            _tags ??= _state.Tags();
            foreach (var pull in pulls)
                _pack.Add(new PackCard
                {
                    Pull = new Pull(pull.Code, pull.Rarity), New = pull.IsNew, Added = new Added(pull.Kept, pull.Replaced, 0, pull.Copy, pull.NewVersion), Slab = pull.Slab,
                    Hit = pull.Rarity >= Rarity.SuperRare || pull.Slab > 0, Tags = TagsOf(pull.Code),
                });
            _prizeNumber++;
            _openingTitle.text = title;
            int ten = _prizeContraband ? (int)Math.Round((1 - AlleyEconomy.PackSlabNine) * 100) : PrizePacks.SlabTenPercent;
            var slab = $"slab: Grade 9 {100 - ten}%, Grade 10 {ten}%";
            // (The prizes' set-completion line joins it once the first pack is face up: ShowHeldUnlocks.)
            _openingUnlocks.text = $"{(_prizeContraband ? _prizePackName : "Prize Pack")} {_prizeNumber} of {_prizeCount} · {slab}";
            // Moth sealed them: his word on the first one (Contraband Packs are only ever bracket prizes).
            if (_prizeContraband && _prizeNumber == 1 && _state.Profile is Profile owner
                && _state.VanVoice.Pick("van:pack", owner, _state.Circuits, NoFill) is VoiceLine moth)
            {
                _openingVoice.text = moth.IsLabel ? moth.Text : $"<color={T.GoldSoftHex}>{_state.CastName(moth.Speaker)}</color>  {T.Paint($"\"{moth.Text}\"", T.Quote)}";
                _state.Save();
            }
            _openingSummary.text = "Click a card to flip it. The last one is a sealed slab.";
            var packName = _prizeContraband ? _prizePackName : "Prize Pack";
            _cardInfo.text = $"<b><size=22>In a {packName}:</size></b>\n{_pack.Count} cards from the field's decks, the sealed slab last.\nThe {slab}.";
            _revealAll.SetActive(true);
            bool more = _prizeQueue.Count > 0;
            _openAnother.gameObject.SetActive(more);
            if (more) _openAnother.GetComponentInChildren<Text>().text = $"Next pack ({_prizeQueue.Count} left)";
            _openingBack.GetComponentInChildren<Text>().text = "Done";
            // One primary: the next pack while there is one, then Done.
            _openingBack.targetGraphic.color = more ? T.Button : T.Primary;
            ArrangeButtons();
            // Its wrapper: "Prize Pack 1 of 2" (a Contraband Pack in the alley's colours), the slab's odds printed on it.
            DealPack(Colored(new WrapperLook
            {
                Name = $"{packName} {_prizeNumber} of {_prizeCount}", Code = title, Count = $"{_pack.Count} cards", OddsTitle = "THE SEALED SLAB",
                Odds = new List<string> { $"Grade 9 · {100 - ten}%", $"Grade 10 · {ten}%" },
            }, title, alley: _prizeContraband));
        }

        /// <summary>The prizes are revealed (or skipped: they're yours either way): the shop closes without its Closed, then what's next.</summary>
        private void FinishPrizes()
        {
            _prizing = false;
            _prizeQueue.Clear();
            StopAllCoroutines();
            EndMoments();
            ShopButtons();
            _opening.gameObject.SetActive(false);
            _root.gameObject.SetActive(false);
            var done = _prizeDone;
            _prizeDone = null;
            done?.Invoke();
        }

        /// <summary>The opening screen's buttons as the shop has them (after Prize Packs or a box changed them).</summary>
        private void ShopButtons()
        {
            if (_prizing) return;
            _openAnother.gameObject.SetActive(true);
            _openingBack.GetComponentInChildren<Text>().text = _over ? "Done" : "Back to shop";
            _openingBack.targetGraphic.color = UiTheme.Current.Button;
            ArrangeButtons();
        }

        /// <summary>For checks: whether Prize Packs are showing, the cards of the one shown, how many are face up, and packs left.</summary>
        public (bool open, int cards, int revealed, int left) DebugPrize() =>
            (_prizing && _opening.gameObject.activeSelf, _pack.Count, _pack.Count(c => c.Revealed), _prizeQueue.Count);

        /// <summary>For checks: the prize shown's line under its title ("Contraband Pack 1 of 2 · slab: ...") and the voice line under the cards.</summary>
        public string DebugPrizeLine => $"{_openingUnlocks.text}\n{_openingVoice.text}";

        /// <summary>For checks: Reveal all on the Prize Pack shown.</summary>
        public IEnumerator DebugRevealPrize() => RevealAll();

        /// <summary>For checks: the Prize Packs' Done.</summary>
        public void DebugFinishPrizes() { if (_prizing) FinishPrizes(); }

        /// <summary>For automated play: the Prize Packs' "Next pack" (false when none is left).</summary>
        public bool DebugNextPrize()
        {
            if (!_prizing || _prizeQueue.Count == 0) return false;
            OpenPrize(_prizeTitle, _prizeQueue.Dequeue());
            return true;
        }

        // ---- A pack bought from the deck editor (Find in packs) -----------------------------------------------------------

        /// <summary>The opening shows over the deck editor (<see cref="BuyAndOpenOver"/>): the shop's own list stays hidden.</summary>
        private bool _over;
        private Action? _overDone;
        /// <summary>The shop's parts that were showing before the opening came over the editor (put back after it).</summary>
        private readonly List<GameObject> _overHidden = new List<GameObject>();

        /// <summary>
        /// Confirms, charges through the same path as Buy (Profile.Spend with set.Sink), and shows the opening only (no shop
        /// list behind it; doesn't count a shop visit). "Another" buys one more the same way; Done (and Esc) closes it,
        /// saves, runs CheckSets, and calls done. Refuses with a status line when DP are short or the set is locked (then
        /// done runs at once: the editor's Find in packs panel says why before it asks).
        /// <paramref name="screenBehind"/>: the screen that asks stays drawn under the shop's canvas (the deck editor, sort
        /// 10), so the question shows over it and the shop's background fill goes. False for a screen that has to step aside
        /// (the Album, drawn above the shop): the fill stays, or the question's see-through dim would show whatever is under
        /// both canvases, the duel board (EDITOR-TOKENS-SPEC 1).
        /// </summary>
        public void BuyAndOpenOver(PackSet set, Action done, bool screenBehind = true)
        {
            var profile = _state.Profile;
            if (profile == null || _over || _prizing) { done(); return; }
            Fresh();
            Restock(); // the shelves as they are now (a set's locked row, the tags): no visit counted
            bool onSale = _shelves?.OnSale.Contains(set) == true && !(_rowOf.TryGetValue(set, out var row) && row.Locked);
            int price = Quote(set, 1)[0]; // today's quote (Gus's price on the Pick)
            if (!onSale || profile.Dp < price)
            {
                var T = UiTheme.Current;
                _status.text = !onSale ? $"<color={T.BadHex}>{set.Info.Name} isn't on sale yet.</color>"
                    : $"<color={T.BadHex}>Not enough DP:</color> a pack costs {price} DP, you have {profile.Dp}. Win campaign duels for more.";
                done();
                return;
            }
            _over = true;
            _overDone = done;
            // The shop's canvas (over the editor's) with only the opening on it: the list, the header and the base hidden.
            _overHidden.Clear();
            bool wasOpen = _root.gameObject.activeSelf;
            if (!wasOpen) _root.gameObject.SetActive(true);
            foreach (Transform child in _root)
                if (child != _opening && child.gameObject.activeSelf) { _overHidden.Add(child.gameObject); child.gameObject.SetActive(false); }
            if (screenBehind && _root.GetComponent<Image>() is Image fill) fill.enabled = false;
            _overWasOpen = wasOpen;
            _opening.gameObject.SetActive(false);
            _confirmYes = () => Buy(set, 1);
            _confirm.Open(_root, $"Buy a pack of <b>{set.Info.Name}</b> for {price:N0} DP?", "Buy", _confirmYes);
        }

        private bool _overWasOpen;

        /// <summary>Esc or the controller's back on the opening over the editor: Done.</summary>
        private bool OverBack()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.escapeKey.wasPressedThisFrame) return true;
            return UnityEngine.InputSystem.Gamepad.current != null && ControllerSupport.WasPressed(PadAction.Back);
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        /// <summary>Done over the editor: the opening goes, the shop's canvas is as it was, the save and set completion, then back.</summary>
        private void FinishOver()
        {
            if (!_over) return;
            _over = false;
            _confirm.Close();
            StopAllCoroutines();
            EndMoments();
            _opening.gameObject.SetActive(false);
            if (_raised is Canvas raised) raised.sortingOrder = _raisedFrom;
            _raised = null;
            _recipeBuy = null;
            _recipeMore = null;
            foreach (var go in _overHidden) if (go != null) go.SetActive(true);
            _overHidden.Clear();
            if (_root.GetComponent<Image>() is Image fill) fill.enabled = true;
            ShopButtons();
            // The collection grew: the shop's rows (set progress, tags) and its header worked out again for when it shows.
            Restock();
            _rows = RowsNow();
            if (_overWasOpen && _state.Profile != null)
            {
                if (_backSelected) ShowBack();
                else if (_selected != null) Select(_selected);
                else ShowList();
            }
            if (!_overWasOpen) _root.gameObject.SetActive(false);
            _state.Save();
            _state.CheckSets();
            _state.Save();
            var done = _overDone;
            _overDone = null;
            done?.Invoke();
        }

        /// <summary>For checks: the header's line under the DP ("Sets up to 2005 · 333 cards · 34 packs").</summary>
        public string DebugMeta => _meta.text;
        /// <summary>For checks: the opening's "Another" (one more pack, bought the same way).</summary>
        public void DebugAnother() { if (_openAnother.gameObject.activeInHierarchy) _openAnother.onClick.Invoke(); }
        /// <summary>For checks: the opening (or its question) is over the editor.</summary>
        public bool DebugOverEditor => _over;
        /// <summary>For checks: Done on the opening over the editor.</summary>
        public void DebugFinishOver() => FinishOver();
        /// <summary>For checks: the opening screen's buttons' labels (active ones).</summary>
        public List<string> DebugOpeningButtons() => new[] { _revealAll, _openAnother.gameObject, _openingBack.gameObject }
            .Where(b => b.activeInHierarchy).Select(b => b.GetComponentInChildren<Text>().text).ToList();
        /// <summary>For checks: the shop's own list or header is showing (it must not be over the editor).</summary>
        public bool DebugShopListShown => _list.gameObject.activeInHierarchy;

        // ---- A Recipe Book pack (owner decision 7: they open on the pack screen) ------------------------------------------

        /// <summary>The shop's canvas raised over another screen's (the Recipe Book's), and the order it had.</summary>
        private Canvas? _raised;
        private int _raisedFrom;
        private Func<List<(Pull pull, bool isNew, Added added)>?>? _recipeBuy;
        /// <summary>Whether the recipe still wants cards (Another only then).</summary>
        private Func<bool>? _recipeMore;
        private string _recipeTitle = "";
        private int _recipePrice;

        /// <summary>Above the Recipe Book's canvas (15) while one of its packs opens.</summary>
        private const int OverRecipeOrder = 16;

        /// <summary>
        /// A Recipe Book pack on the opening screen, over the book (the shop's canvas raised above it; the shop's own list
        /// hidden): <paramref name="buy"/> buys and opens one (the book's own path: its price, its status line) and returns
        /// its pulls, or null when it can't. The first is bought at once; "Another · {price} DP" buys the next the same way;
        /// Done (Esc, the pad's back) closes the opening and calls <paramref name="done"/>. The cards show in rarity order.
        /// </summary>
        public void OpenRecipePack(string title, int price, Func<List<(Pull pull, bool isNew, Added added)>?> buy, Action done, Func<bool>? more = null)
        {
            if (_state.Profile == null || _over || _prizing) { done(); return; }
            Fresh();
            var pulls = buy();
            if (pulls == null || pulls.Count == 0) { done(); return; }
            _over = true;
            _overDone = done;
            _recipeBuy = buy;
            _recipeMore = more;
            _recipeTitle = title;
            _recipePrice = price;
            _overHidden.Clear();
            bool wasOpen = _root.gameObject.activeSelf;
            if (!wasOpen) _root.gameObject.SetActive(true);
            foreach (Transform child in _root)
                if (child != _opening && child.gameObject.activeSelf) { _overHidden.Add(child.gameObject); child.gameObject.SetActive(false); }
            // The book stays drawn under the opening's glass: the shop's own background goes.
            if (_root.GetComponent<Image>() is Image fill) fill.enabled = false;
            _overWasOpen = wasOpen;
            _raised = _root.GetComponentInParent<Canvas>()?.rootCanvas;
            if (_raised != null)
            {
                _raisedFrom = _raised.sortingOrder;
                _raised.sortingOrder = Math.Max(_raisedFrom, OverRecipeOrder);
            }
            ShowRecipe(pulls);
        }

        private void ShowRecipe(List<(Pull pull, bool isNew, Added added)> pulls)
        {
            var T = UiTheme.Current;
            _showing = Showing.Recipe;
            _openSet = null;
            _packsLeft = 0;
            ShopButtons();
            ClearOpening();
            _refund = 0;
            _unlockCopies = 0;
            _tags ??= _state.Tags();
            // In rarity order, the rarest last (a recipe pack's own order is its missing cards first).
            foreach (var (pull, isNew, added) in pulls.OrderBy(p => p.pull.Rarity))
                _pack.Add(new PackCard { Pull = pull, New = isNew, Added = added, Hit = pull.Rarity >= Rarity.SuperRare, Tags = TagsOf(pull.Code) });
            _openingTitle.text = $"Recipe pack · {_recipeTitle}";
            _openingUnlocks.text = "";
            _openingSummary.text = "Click a card to flip it.";
            _cardInfo.text = $"<b><size=22>A recipe pack of {_recipeTitle}:</size></b>\n{_pack.Count} of its cards, the ones you're missing first.";
            _revealAll.SetActive(true);
            _openAnother.GetComponentInChildren<Text>().text = $"Another · {_recipePrice:N0} DP";
            // A recipe this pack completed sells no more packs (the book offers none then either).
            _openAnother.gameObject.SetActive(_recipeMore?.Invoke() ?? true);
            ArrangeButtons();
            DealPack(Colored(new WrapperLook
            {
                Name = _recipeTitle, Code = "RECIPE PACK", Count = $"{_pack.Count} cards", OddsTitle = "WHAT'S INSIDE",
                Odds = new List<string> { "The deck's cards you're missing,", "first; then any of its cards." },
            }, _recipeTitle));
        }

        /// <summary>The opening's Another on a Recipe Book pack: one more, bought through the book's path.</summary>
        private void RecipeAnother()
        {
            if (_recipeMore?.Invoke() == false)
            {
                _openAnother.gameObject.SetActive(false);
                ArrangeButtons();
                return;
            }
            var pulls = _recipeBuy?.Invoke();
            if (pulls == null || pulls.Count == 0)
            {
                _openingSummary.text = $"<color={UiTheme.Current.BadHex}>Not enough DP for another recipe pack ({_recipePrice:N0} DP).</color>";
                return;
            }
            ShowRecipe(pulls);
        }

        // ---- Prize packs held at the counter (the Weekend Cup's Collect: WEEKEND-CUP-UI 5.2) -------------------------------------

        private readonly Queue<(PackSet set, List<(Pull pull, bool isNew, Added added)> pulls)> _counterPacks = new Queue<(PackSet, List<(Pull, bool, Added)>)>();
        private string _counterTitle = "";
        private int _counterCount, _counterNumber;

        /// <summary>
        /// Packs already opened into your collection (the Weekend Cup's Collect) shown one at a time on the opening screen over the
        /// screen that asked (the shop's canvas is above it; the shop's own list hidden, its background off), as Last call's queue:
        /// "Next pack (n left)", then Done (primary on the last; Esc and the pad's back too), which calls <paramref name="done"/>.
        /// Each shows its set's name, "<paramref name="subtitle"/> · pack 1 of 3", its odds and the prize cards' sell rule.
        /// </summary>
        public void OpenCounterPacks(string subtitle, IReadOnlyList<(PackSet set, List<(Pull pull, bool isNew, Added added)> pulls)> packs, Action done)
        {
            if (_state.Profile == null || _over || _prizing || packs == null || packs.Count == 0) { done(); return; }
            Fresh();
            _over = true;
            _overDone = done;
            _counterPacks.Clear();
            foreach (var pack in packs) _counterPacks.Enqueue(pack);
            _counterTitle = subtitle;
            _counterCount = packs.Count;
            _counterNumber = 0;
            _overHidden.Clear();
            bool wasOpen = _root.gameObject.activeSelf;
            if (!wasOpen) _root.gameObject.SetActive(true);
            foreach (Transform child in _root)
                if (child != _opening && child.gameObject.activeSelf) { _overHidden.Add(child.gameObject); child.gameObject.SetActive(false); }
            // The screen that asked stays drawn under the opening's glass: the shop's own background goes.
            if (_root.GetComponent<Image>() is Image fill) fill.enabled = false;
            _overWasOpen = wasOpen;
            _tags = _state.Tags();
            CounterPack();
        }

        private void CounterPack()
        {
            if (_counterPacks.Count == 0) return;
            var T = UiTheme.Current;
            var (set, pulls) = _counterPacks.Dequeue();
            _counterNumber++;
            _showing = Showing.Counter;
            _openSet = null;
            _packsLeft = 0;
            ShopButtons();
            ClearOpening();
            _refund = 0;
            _unlockCopies = 0;
            _tags ??= _state.Tags();
            foreach (var (pull, isNew, added) in pulls)
                _pack.Add(new PackCard { Pull = pull, New = isNew, Added = added, Hit = PackOdds.IsHit(set, pull.Rarity), Tags = TagsOf(pull.Code) });
            _openingTitle.text = set.Info.Name;
            _openingUnlocks.text = $"{_counterTitle} · pack {_counterNumber} of {_counterCount}";
            _openingSummary.text = "Click a card to flip it.";
            _cardInfo.text = OddsInfo(set) + "\n\nPrize cards sell for nothing: they're for your binder and your decks.";
            _revealAll.SetActive(true);
            bool more = _counterPacks.Count > 0;
            _openAnother.gameObject.SetActive(more);
            if (more) _openAnother.GetComponentInChildren<Text>().text = $"Next pack ({_counterPacks.Count} left)";
            // One primary: the next pack while there is one, then Done.
            _openingBack.targetGraphic.color = more ? T.Button : T.Primary;
            ArrangeButtons();
            DealPack(WrapperOf(set));
        }

        /// <summary>The opening over another screen (Find in packs, a Recipe Book pack) closed as its Done does; nothing when none is up.</summary>
        public void CloseOver() => FinishOver();

        // ---- For checks: the pack reveal (REWARDS-UI section 5.3, rows P1-P13) ------------------------------------------

        /// <summary>For checks: a showcase of given pulls on the opening screen (as kept copies, the collection untouched), wrapper and all.</summary>
        public void DebugShowcase(string title, IReadOnlyList<(uint code, Rarity rarity)> pulls)
        {
            Fresh();
            _root.gameObject.SetActive(true);
            _showing = Showing.Showcase;
            _openSet = null;
            _packsLeft = 0;
            ShopButtons();
            ClearOpening();
            _refund = 0;
            _unlockCopies = 0;
            foreach (var (code, rarity) in pulls)
                _pack.Add(new PackCard { Pull = new Pull(code, rarity), New = false, Added = new Added(true, null, 0), Hit = rarity >= Rarity.SuperRare });
            _openingTitle.text = title;
            _openingUnlocks.text = "";
            _openingSummary.text = "Click a card to flip it.";
            _revealAll.SetActive(true);
            _openAnother.gameObject.SetActive(false);
            ArrangeButtons();
            DealPack(Colored(new WrapperLook { Name = title, Code = "CHECK", Count = $"{_pack.Count} cards" }, title));
        }

        /// <summary>For checks: the opening is a Recipe Book pack over the book.</summary>
        public bool DebugOverRecipe => _over && _showing == Showing.Recipe;
        /// <summary>For checks: the wrapper is up, and its words (no markup).</summary>
        public bool DebugWrapperShown => _wrapper != null && _wrapper.gameObject.activeInHierarchy;
        public string DebugWrapperText => _wrapper == null ? "" : string.Join("\n", _wrapper.GetComponentsInChildren<Text>().Select(t => StripTags(t.text)));
        /// <summary>For checks: the wrapper or the deal is running; Reveal all is running; a card is in the spotlight (its index, -1: none).</summary>
        public bool DebugDealing => _dealing;
        public bool DebugRevealingAll => _revealingAll;
        public int DebugSpotlight => _spot == null ? -1 : _pack.IndexOf(_spot);
        /// <summary>For checks: the cards' rarities in pack order, and the order they turned in (indexes).</summary>
        public List<Rarity> DebugRarities => _pack.Select(c => c.Pull.Rarity).ToList();
        public List<int> DebugTurnOrder => _turnOrder.ToList();
        /// <summary>For checks: when each turn started (unscaled time), in turn order.</summary>
        public List<float> DebugTurnTimes => _turnTimes.ToList();
        public List<bool> DebugHits => _pack.Select(c => c.Hit).ToList();
        /// <summary>For checks: each card's back showing, its glow showing (and the glow's alpha), its fade, its scale, its face drawn.</summary>
        public List<bool> DebugBacks => _pack.Select(c => c.Back != null && c.Back.gameObject.activeSelf).ToList();
        public List<float> DebugGlows => _pack.Select(c => c.Glow != null && c.Glow.gameObject.activeInHierarchy ? c.Glow.color.a : -1f).ToList();
        public List<float> DebugAlphas => _pack.Select(c => c.Group != null ? c.Group.alpha : 1f).ToList();
        public List<float> DebugScales => _pack.Select(c => Mathf.Max(Mathf.Abs(c.Slot.localScale.x - 1), Mathf.Abs(c.Slot.localScale.y - 1))).ToList();
        public List<bool> DebugFaces => _pack.Select(c => c.FaceShown && c.Face != null && c.Face.gameObject.activeInHierarchy).ToList();
        /// <summary>For checks: each card's pill (its words and its fill as #RRGGBB; "" where there's none).</summary>
        public List<(string text, string fill)> DebugPills => _pack.Select(c =>
        {
            if (c.Slot == null || !(c.Slot.Find("Pill") is Transform pill)) return ("", "");
            var text = pill.GetComponentInChildren<Text>()?.text ?? "";
            var fill = pill.GetComponent<Image>() is Image image ? "#" + ColorUtility.ToHtmlStringRGB(image.color) : "";
            return (text, fill);
        }).ToList();
        /// <summary>For checks: whether the pill's words fit its width at the size they're drawn.</summary>
        public List<bool> DebugPillsFit => _pack.Select(c =>
        {
            if (c.Slot == null || !(c.Slot.Find("Pill") is RectTransform pill) || !(pill.GetComponentInChildren<Text>() is Text t)) return true;
            return Ui.LineWidth(t.text, t.font, t.fontSize) <= pill.rect.width && t.fontSize >= 16;
        }).ToList();
        /// <summary>For checks: each card's NEW / NEW VERSION tag's scale (0 where there's none).</summary>
        public List<float> DebugPopScales => _pack.Select(c => c.Pop != null ? c.Pop.localScale.x : 0f).ToList();
        public List<bool> DebugNew => _pack.Select(c => c.New).ToList();
        /// <summary>For checks: the big rarity name above the pack (its words and colour as #RRGGBB).</summary>
        public (string text, string color) DebugBigName => (_bigName.text, "#" + ColorUtility.ToHtmlStringRGB(_bigName.color));
        /// <summary>For checks: the moments running (any input would finish them); the slab's index on a Prize Pack (-1: none).</summary>
        public bool DebugMomentRunning => MomentRunning;
        public int DebugSlabAt => _pack.FindIndex(c => c.Slab > 0);
        /// <summary>For checks: the odds lines a pack prints (on its wrapper: above its base; in the info panel: every rarity), no markup.</summary>
        public List<string> DebugOddsLines(PackSet set, bool all) => OddsLines(set, all).Select(StripTags).ToList();
        /// <summary>For checks: Reveal all as its button does (on the shop's own clock), and the info panel's text with its markup.</summary>
        public void DebugStartRevealAll() => StartRevealAll();
        /// <summary>For checks: the opening's Next pack / Another, as a click.</summary>
        public void DebugNextPack() { if (_openAnother.gameObject.activeInHierarchy) _openAnother.onClick.Invoke(); }
        /// <summary>For checks: turns one card (by index) as a click on it does.</summary>
        public void DebugTurn(int i) { if (i >= 0 && i < _pack.Count) StartTurn(_pack[i]); }
        /// <summary>For checks: the opening is what the pointer would hit (nothing over it).</summary>
        public bool DebugOpeningInFront => ArrowNav.InFront(_opening, _opening);
        /// <summary>For checks: the reveal's sounds still due; the line under the title (no markup); a held set-completion line.</summary>
        public int DebugDue => _due.Count;
        public string DebugSubtitle => StripTags(_openingUnlocks.text);
        public string DebugHeldUnlocks => StripTags(_heldUnlocks);
        /// <summary>For checks: the shop canvas's sort order (raised over the Recipe Book while its pack opens).</summary>
        public int DebugCanvasOrder => _root.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? -1;
        /// <summary>For checks: the opening's Back to shop / Done, as a click.</summary>
        public void DebugDone() { if (_openingBack.gameObject.activeInHierarchy) _openingBack.onClick.Invoke(); }
        /// <summary>For checks: each card's face drawn with its pack cover key (its sweep can find it).</summary>
        public List<bool> DebugCovers => _pack.Select((c, i) => c.Face != null && c.Face.GetComponentsInChildren<CardFoil>().Any(f => f.Cover == (CardFoil.PackKeys | (uint)i))).ToList();
        /// <summary>For checks: when the last fast-forward happened (unscaled time).</summary>
        public float DebugFastForwardAt { get; private set; } = -1;

        /// <summary>For checks: the next packs' rng, seeded (Find in packs buys through the shop's own path).</summary>
        public void DebugSeedNext(int seed) => _rng = new System.Random(seed);

        /// <summary>For checks: buys one pack of a set on sale by code (its price added first) with a seeded rng; returns at once, the wrapper up.</summary>
        public bool DebugBuySeeded(string code, int seed)
        {
            var set = Available().FirstOrDefault(s => s.Info.Code == code);
            if (set == null) return false;
            Select(set, page: true);
            _rng = new System.Random(seed);
            _state.Profile!.Earn(Ledger.Debug, Quote(set, 1)[0]);
            Buy(set, 1);
            _rng = new System.Random();
            return _opening.gameObject.activeSelf;
        }

        // ---- The keyboard ------------------------------------------------------------------------------

        // The arrows (or the d-pad) move the highlight and Enter (or Space) acts on it (ArrowNav): the shelves' rows (up/down,
        // across pages; left/right turn the page), or a pack's cards on the opening screen (along a row and between the rows).
        // Enter on a set asks "Buy a pack of X for N DP?" (KeyConfirm: a second Enter buys through Buy, Escape cancels; one
        // press never buys); on the back shelves' row it opens or closes them; on the opening screen it turns a card over.
        // Buy 5, a box and "Another" stay clicks.
        private readonly ArrowNav _keys = new ArrowNav();
        private readonly KeyConfirm _confirm = new KeyConfirm();
        /// <summary>The pack card the keyboard has highlighted (-1: none yet this pack), and its gold frame.</summary>
        private int _cursor = -1;
        private RectTransform? _cardMark;

        private void Update()
        {
            PumpSounds();
            if (!IsOpen) { _confirm.Close(); return; }
            // A clicked button keeps the UI's selection, and Enter would press it again (another pack bought).
            ArrowNav.DropButtonFocus(_root);
            if (_opening.gameObject.activeSelf) _confirm.Close();
            if (_confirm.Update()) return; // "Buy a pack?" is up: Enter buys, Escape cancels
            if (_over)
            {
                // Over the editor: the question cancelled (nothing bought) or Done / Esc / B on the opening hands back to it.
                if (!_opening.gameObject.activeSelf || OverBack()) { FinishOver(); return; }
                OpeningInput();
                return;
            }
            if (_opening.gameObject.activeSelf) OpeningInput();
            else if (_shelves != null)
            {
                var k = _keys.Read(_root, _list, except: _opening);
                if (k.Any) ShelfKeys(k);
            }
        }

        /// <summary>Whether the opening was in front last frame (a key that closed what was over it isn't the opening's).</summary>
        private int _openingFront = -10;

        /// <summary>
        /// The opening's input: a moment running finishes first on any input (drawn at its end), then the input acts: the
        /// arrows and Enter (<see cref="PackKeys"/>), R or the pad's Y (Reveal all; again while it runs: fast-forward).
        /// </summary>
        private void OpeningInput()
        {
            var k = _keys.Read(_opening, _opening);
            int frame = Time.frameCount;
            bool front = ArrowNav.InFront(_opening, _opening) && !ArrowNav.TypingSomewhere();
            bool live = front && _openingFront == frame - 1;
            _openingFront = front ? frame : -10;
            if (front && MomentRunning && AnyInputThisFrame()) FinishMoments();
            if (k.Any) PackKeys(k);
            if (live && RevealKey()) StartRevealAll();
        }

        /// <summary>A row the arrows stop on: a set (a soon row too: a click shows it) and the back shelves' row.</summary>
        private bool CanHighlight(int i) => _rows[i].Kind == ShelfRowKind.Set || _rows[i].Kind == ShelfRowKind.BackToggle;

        /// <summary>The highlighted row's index in the list (-1: none shown).</summary>
        private int HighlightedRow() => _backSelected ? _rows.FindIndex(r => r.Kind == ShelfRowKind.BackToggle)
            : _selected == null ? -1 : _rows.FindIndex(r => r.Kind == ShelfRowKind.Set && r.Set == _selected);

        private void ShelfKeys(ArrowNav.Keys k)
        {
            int at = HighlightedRow();
            // An arrow goes on from the row the mouse last pointed at (ArrowNav.Point); Enter stays on the selected set.
            if (k.Move != Vector2Int.zero) at = _keys.From(at, _rows.Count);
            int to = ArrowNav.ListStep(_rows.Count, PerPage, _page, at, k.Move, CanHighlight);
            if (to >= 0)
            {
                // The highlight moves as a click would put it: the set selected (its detail shown), or the back shelves' row.
                if (_rows[to].Kind == ShelfRowKind.BackToggle) { _page = to / PerPage; ShowBack(); }
                else Select(_rows[to].Set!, page: true);
                at = to;
            }
            if (!k.Enter || at < 0 || at / PerPage != _page) return;
            if (_rows[at].Kind == ShelfRowKind.BackToggle) ToggleBack();
            else if (_rows[at].Locked) Select(_rows[at].Set!);
            else AskToBuy(_rows[at].Set!);
        }

        /// <summary>
        /// Enter on a set: "Buy a pack of X for N DP?" (KeyConfirm), the second Enter buying as the "Buy a pack" button does.
        /// Short of DP, Buy's own line says so at once (nothing to confirm).
        /// </summary>
        private void AskToBuy(PackSet set)
        {
            if (_selected != set) Select(set);
            int price = Quote(set, 1)[0]; // today's quote (Gus's price on the Pick)
            if (_state.Profile!.Dp < price || IsProduct(set) && ProductLeft() <= 0) { Buy(set, 1); return; }
            _confirmYes = () => Buy(set, 1);
            _confirm.Open(_root, $"Buy a pack of <b>{set.Info.Name}</b> for {price:N0} DP?", "Buy", _confirmYes);
        }

        /// <summary>For checks: the keyboard's buy question as shown ("" when none is up).</summary>
        public string DebugConfirm => _confirm.Question;

        /// <summary>The buy question's yes (for checks: <see cref="DebugConfirmYes"/>).</summary>
        private Action? _confirmYes;

        /// <summary>For checks: the buy question answered yes (as its Buy button), when one is up.</summary>
        public void DebugConfirmYes()
        {
            if (!_confirm.IsOpen || _confirmYes == null) return;
            var yes = _confirmYes;
            _confirm.Close();
            yes();
        }

        /// <summary>For checks: Enter on a set in the shelves (the buy question, or Buy's own refusal line).</summary>
        public void DebugAsk(PackSet set) => AskToBuy(set);

        /// <summary>For checks: the detail's "Buy a pack" (1) or "Buy 5 packs" (5), as a click (no DP added).</summary>
        public void DebugPress(PackSet set, int packs) => Buy(set, packs);

        /// <summary>
        /// For checks: the list's texts (this page) wider on one line than their box at the size they're drawn, or wrapped
        /// onto a second line ("nothing wraps in a row"): each as "text (width > box)".
        /// </summary>
        public List<string> DebugListOverflow()
        {
            Canvas.ForceUpdateCanvases();
            var over = new List<string>();
            foreach (var t in _list.GetComponentsInChildren<Text>())
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                var gen = t.cachedTextGenerator;
                int size = t.resizeTextForBestFit && gen.fontSizeUsedForBestFit > 0 ? Mathf.RoundToInt(gen.fontSizeUsedForBestFit / t.pixelsPerUnit) : t.fontSize;
                float width = Ui.LineWidth(t.text, t.font, size), box = t.rectTransform.rect.width;
                if (width > box + 1 || gen.lineCount > 1) over.Add($"{StripTags(t.text)} ({width:0} > {box:0}, {gen.lineCount} lines)");
            }
            return over;
        }

        /// <summary>The pack's cards laid out (y down), for moving between them.</summary>
        private List<Vector2> PackPoints() => _pack.Select(c => new Vector2(c.Home.x, -c.Home.y)).ToList();

        private void PackKeys(ArrowNav.Keys k)
        {
            if (_pack.Count == 0) return;
            if (k.Move != Vector2Int.zero)
            {
                // The first press shows the highlight where the side panel is (the first card when it reads none).
                if (_cursor < 0 || _cursor >= _pack.Count) Highlight(Math.Max(0, _pack.FindIndex(c => c.Revealed && _shownCard == c)));
                else if (ArrowNav.Step(PackPoints(), _cursor, k.Move, 40) is int next && next >= 0) Highlight(next);
            }
            if (!k.Enter) return;
            // Enter with nothing highlighted takes the next card face down.
            if (_cursor < 0 || _cursor >= _pack.Count) Highlight(Math.Max(0, _pack.FindIndex(c => !c.Revealed)));
            var card = _pack[_cursor];
            if (!card.Revealed) StartTurn(card);
        }

        /// <summary>The card the side panel reads (the last turned over or hovered).</summary>
        private PackCard? _shownCard;

        /// <summary>The keyboard's highlight on a pack card: its frame, and the side panel reads it (or says it's face down).</summary>
        private void Highlight(int i)
        {
            _cursor = i;
            var card = _pack[i];
            ArrowNav.Mark(ref _cardMark, _packCards, card.Slot, 10);
            if (card.Revealed && card.Read != null) { _shownCard = card; card.Read(); }
            else
            {
                _shownCard = null;
                _cardInfo.text = $"<b><size=22>Card {i + 1} of {_pack.Count}</size></b>\nFace down. Enter (or a click) turns it over.";
            }
        }

        /// <summary>A face-up card in the side panel (turned over, or hovered); the keyboard's highlight goes with a hover.</summary>
        private void ReadCard(PackCard card)
        {
            _shownCard = card;
            card.Read?.Invoke();
            int i = _pack.IndexOf(card);
            if (i >= 0 && (_keys.Used || InputMode.Pointer))
            {
                _cursor = i;
                ArrowNav.Mark(ref _cardMark, _packCards, card.Slot, 10);
            }
        }

        /// <summary>
        /// The mouse over a face-down pack card: the keyboard's highlight moves to it, its frame hidden while the mouse is in
        /// use (KeyFrame), so the arrows go on from there. Ignored while the keys drive (a card dealt under a resting mouse).
        /// </summary>
        private void PointCard(PackCard card)
        {
            int i = _pack.IndexOf(card);
            if (i < 0 || !InputMode.Pointer) return;
            _cursor = i;
            ArrowNav.Mark(ref _cardMark, _packCards, card.Slot, 10);
        }

        // ---- Automated checks ------------------------------------------------------------------------

        /// <summary>For checks: the back shelves' row is the highlighted one.</summary>
        public bool DebugBackSelected => _backSelected;

        /// <summary>For checks: whether the opening screen (a pack, a box, Prize Packs) is up.</summary>
        public bool DebugOpeningShown => _opening.gameObject.activeSelf;

        /// <summary>For checks: the page of the shelves shown.</summary>
        public int DebugPage => _page;

        /// <summary>For checks: the opening screen's highlighted card (-1: none), whether its frame shows, and which cards are face up.</summary>
        public (int cursor, bool framed, List<bool> revealed) DebugHighlight =>
            (_cursor, _cardMark != null && _cardMark.gameObject.activeInHierarchy, _pack.Select(c => c.Revealed).ToList());

        /// <summary>For checks: a pack card's name, as the side panel reads it (an original text's name for such a copy).</summary>
        public string DebugPackName(int i)
        {
            var c = _pack[i];
            var read = c.Added.Copy is CardCopy own && CardDetail.OriginalRow(own) is TextRow row ? _cards.Get(row.Code) : null;
            return (read ?? _cards.Get(c.Pull.Code))?.Name ?? "";
        }

        /// <summary>For checks: the search box.</summary>
        internal InputField DebugSearchField => _search;

        /// <summary>For checks: puts the keyboard in the search field (or takes it out).</summary>
        public void DebugTypeInSearch(bool on)
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (on)
            {
                events?.SetSelectedGameObject(_search.gameObject);
                _search.ActivateInputField();
            }
            else
            {
                _search.DeactivateInputField();
                if (events != null && events.currentSelectedGameObject == _search.gameObject) events.SetSelectedGameObject(null);
            }
        }

        /// <summary>For checks: whether the search field has the keyboard.</summary>
        public bool DebugTyping => _search.isFocused;

        /// <summary>For checks: gives the UI's selection to the detail's "Buy a pack" button, as a click leaves it; false if it isn't there.</summary>
        public bool DebugFocusBuy()
        {
            var buy = _detail.GetComponentsInChildren<Button>().FirstOrDefault(b => b.GetComponentInChildren<Text>().text.StartsWith("Buy a pack"));
            if (buy == null || UnityEngine.EventSystems.EventSystem.current == null) return false;
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(buy.gameObject);
            return true;
        }

        /// <summary>Boxes bought by <see cref="DebugShop"/> (the QA stand-in buys one a run).</summary>
        public int DebugBoxes { get; private set; }

        /// <summary>
        /// For automated play: a visit as a player makes it, with real DP. The default pick (the first featured set with
        /// commons), or with <paramref name="selection"/> (decks you're rebuilding) one of their house packs if any is on
        /// sale; up to <paramref name="packs"/> packs (Buy a pack, then "Another"), never going under <paramref name="keepDp"/>,
        /// each revealed. With <paramref name="box"/>, a box of a featured pick too when DP allows (a box and the keep-DP).
        /// Logs each pack, and checks the DP and the collection against what the pack says it did (problems go to <paramref name="issue"/>).
        /// </summary>
        public IEnumerator DebugShop(int packs, int keepDp, Action<string> log, Action<string> issue, Func<string, IEnumerator> shot,
            IReadOnlyList<string>? selection = null, bool box = false)
        {
            Open(visit: !IsOpen);
            var profile = _state.Profile!;
            if (_shelves == null) { log("shop: no stock"); yield break; }
            log($"shop: visit {profile.ShopVisits}, shelf {_shelves.Shelf}: {StripTags(_status.text)}");
            var set = selection?.Select(deck => Available().FirstOrDefault(s => s.Info.Code == "SP-" + deck)).Where(s => s != null)
                .OrderByDescending(s => s!.CardCount).FirstOrDefault();
            set ??= _shelves.DefaultPick;
            if (set == null) { log("shop: nothing on sale"); yield break; }
            var row = _rowOf.TryGetValue(set, out var r) ? r : null;
            var where = SelectionPacks.IsHousePack(set) ? "a house pack" : row?.Section == ShelfSection.Featured ? $"the featured shelf ({_shelves.FeaturedHeader})"
                : row?.Section == ShelfSection.NewArrivals ? "New arrivals" : "the back shelves";
            Select(set, page: true);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return shot("shop");
            log($"shop: {set.Info.Name} ({set.Info.Code}, {set.Info.Date}, {set.CardCount} cards) at {set.Price} DP from {where}; {profile.Dp} DP, {profile.Collection.Total} cards");
            if (profile.Wanted().Count > 0)
            {
                var wanted = profile.Wanted();
                var top = Available().OrderByDescending(s => PackCatalog.Expected(s, wanted, 60)).FirstOrDefault();
                if (top != null) log($"shop: the wishlist's best set would be {top.Info.Name} ({profile.Wanted().Count} cards wanted for {profile.WishlistFor})");
            }
            for (int p = 0; p < packs && profile.Dp - Quote(set, 1)[0] >= keepDp; p++)
            {
                int dp = profile.Dp, total = profile.Collection.Total, paid = Quote(set, 1)[0];
                if (p == 0) Buy(set, 1); else OpenPack(set); // "Buy a pack", then the opening screen's "Another"
                if (_pack.Count == 0) { issue($"bought a pack of {set.Info.Name} but it opened empty"); break; }
                yield return new WaitForSecondsRealtime(0.5f);
                yield return RevealAll();
                yield return new WaitForSecondsRealtime(1.2f);
                if (p == 0) yield return shot("pack");
                int kept = _pack.Count(c => c.Added.Kept) + _unlockCopies;
                if (profile.Dp != dp - paid + _refund) issue($"pack DP: had {dp}, paid {paid}, refund {_refund}, now {profile.Dp}");
                if (profile.Collection.Total != total + kept) issue($"pack cards: had {total}, {kept} new copies kept, now {profile.Collection.Total}");
                if (!_pack.All(c => c.Revealed)) issue("Reveal all left cards face down");
                var best = _pack.OrderByDescending(c => c.Pull.Rarity).First();
                log($"shop: pack {p + 1}: {string.Join(", ", _pack.Select(c => $"{_cards.Get(c.Pull.Code)?.Name ?? c.Pull.Code.ToString()} ({c.Pull.Rarity}{(c.New ? ", new" : "")}{(!c.Added.Kept ? ", sold" : "")})"))}"
                    + $"; best {_cards.Get(best.Pull.Code)?.Name}; {StripTags(_openingSummary.text)}" + (_openingVoice.text.Length > 0 ? $"; said: {StripTags(_openingVoice.text)}" : ""));
            }
            if (profile.Dp - Quote(set, 1)[0] < keepDp) log($"shop: stopped at {profile.Dp} DP (keeping {keepDp})");
            // A box once, of a featured set, when DP covers it and the keep-DP.
            var boxSet = (row?.Section == ShelfSection.Featured || IsPick(set) && _pickFeatured) && row?.Locked != true && IsReal(set) ? set : null;
            if (box && boxSet != null && profile.Dp >= ShopPrices.Box(boxSet) + keepDp)
            {
                int price = ShopPrices.Box(boxSet), dp = profile.Dp, total = profile.Collection.Total, opened = profile.PacksOpened;
                BuyBox(boxSet);
                var result = _box;
                if (result == null || !result.Opened) issue($"a box of {boxSet.Info.Name} ({price} DP, {dp} DP on hand) didn't open");
                else
                {
                    DebugBoxes++;
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return RevealAll();
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return shot("box");
                    int kept = result.Pulls.Count(x => x.added.Kept) + _unlockCopies;
                    var topRarity = ShopPrices.BoxTop(boxSet);
                    if (profile.Dp != dp - price + result.Refund) issue($"box DP: had {dp}, paid {price}, refund {result.Refund}, now {profile.Dp}");
                    if (profile.Collection.Total != total + kept) issue($"box cards: had {total}, {kept} new copies kept, now {profile.Collection.Total}");
                    if (result.Pulls.Count != ShopPrices.BoxPacks * PackCatalog.PackSize) issue($"a box gave {result.Pulls.Count} cards");
                    if (profile.PacksOpened != opened + ShopPrices.BoxPacks) issue($"a box counted {profile.PacksOpened - opened} packs opened");
                    if (topRarity is Rarity t && result.Topper.Rarity != t) issue($"the box's promise was {t}, its topper {result.Topper.Rarity}");
                    log($"shop: a box of {boxSet.Info.Name} for {price:N0} DP: topper {_cards.Get(result.Topper.Code)?.Name} ({result.Topper.Rarity}{(result.Upgraded ? ", upgraded" : "")}); "
                        + $"{StripTags(_openingSummary.text)}" + (_openingVoice.text.Length > 0 ? $"; said: {StripTags(_openingVoice.text)}" : ""));
                }
            }
            _opening.gameObject.SetActive(false);
            Restock();
            _rows = RowsNow();
            Select(set);
            var saved = Profile.Load(_state.SavePath);
            if (saved == null || saved.Dp != profile.Dp || saved.Collection.Total != profile.Collection.Total)
                issue($"after the shop the save has {saved?.Dp} DP / {saved?.Collection.Total} cards, the game {profile.Dp} / {profile.Collection.Total}");
        }

        private static string StripTags(string text) => System.Text.RegularExpressions.Regex.Replace(text ?? "", "<.*?>", "");

        /// <summary>For checks: buys one pack of the set on sale with this name (its price added first); the cards pulled.</summary>
        public List<uint> DebugBuyPack(string name)
        {
            var set = Available().FirstOrDefault(x => x.Info.Name == name);
            if (set == null) return new List<uint>();
            Select(set, page: true);
            _state.Profile!.Earn(Ledger.Debug, Quote(set, 1)[0]);
            Buy(set, 1);
            return _pack.Select(c => c.Pull.Code).ToList();
        }

        /// <summary>For screenshots: opens a pack of a set on sale (free; 0 is the default pick's shelf's first) and reveals it.</summary>
        public IEnumerator DebugOpenPack(int setIndex, Action<string> shot)
        {
            Open(visit: false);
            var sets = Available();
            var set = setIndex == 0 && _shelves?.DefaultPick != null ? _shelves.DefaultPick : sets[Mathf.Clamp(setIndex, 0, sets.Count - 1)];
            Select(set, page: true);
            yield return new WaitForSecondsRealtime(0.6f);
            shot("shop");
            yield return null; // the screenshot is taken at the end of the frame
            _state.Profile!.Earn(Ledger.Debug, Quote(set, 1)[0]);
            Buy(set, 1);
            yield return new WaitForSecondsRealtime(0.8f);
            shot("pack-closed");
            yield return null;
            yield return RevealAll();
            yield return new WaitForSecondsRealtime(1.5f);
            shot("pack-revealed");
            yield return null;
        }

        /// <summary>For checks: the last pack's kept pulls, and how many show their condition chip.</summary>
        public (int kept, int chips) DebugConditions() =>
            (_pack.Count(c => c.Added.Copy != null), _pack.Count(c => c.Added.Copy != null && c.Slot.Find("Condition") != null));

        // For -shopcheck (DuelController.Shop).

        /// <summary>The header plate, the status bar, the set selected, this visit's shelves, and the rows shown.</summary>
        public string DebugPlate => _plate.text;
        public string DebugStatus => StripTags(_status.text);
        public PackSet? DebugSelected => _backSelected ? null : _selected;
        public ShopShelves? DebugShelves => _shelves;
        public IReadOnlyList<ShelfRow> DebugRows => _rows;

        /// <summary>Opens or closes the back shelves.</summary>
        public void DebugBack(bool open) => ToggleBack(open);

        /// <summary>Selects a set by code (on sale, a soon row, or one on the back shelves, which then open); false if it isn't in the shop.</summary>
        public bool DebugSelectCode(string code)
        {
            var row = _rowOf.Values.FirstOrDefault(r => r.Set?.Info.Code == code);
            if (row == null) return false;
            if (row.Section == ShelfSection.BackCatalog && !_backOpen) { _backOpen = true; _rows = RowsNow(); }
            Select(row.Set!, page: true);
            return true;
        }

        /// <summary>For checks: the detail's Open in Album button (null when none), and a set row's count link (its centre on screen).</summary>
        public Button? DebugOpenInAlbum => _detail.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "OpenInAlbum");
        public Vector2? DebugCountLink(PackSet set)
        {
            foreach (var c in _list.GetComponentsInChildren<RectTransform>().Where(r => r.name == "CountLink"))
            {
                var tip = c.GetComponent<TipOnHover>();
                if (tip != null && tip.Body.Contains(set.Info.Name + "'s"))
                    return RectTransformUtility.WorldToScreenPoint(null, c.TransformPoint(c.rect.center));
            }
            return null;
        }
        /// <summary>For checks: a set row's second line (no markup) as drawn.</summary>
        public string DebugRowLine(PackSet set) => StripTags(_rowOf.TryGetValue(set, out var row) ? RowLine(row) : "");
        /// <summary>For checks: selects a set (its detail shown, its row's page).</summary>
        public void DebugSelectSet(PackSet set) => Select(set, page: true);

        /// <summary>Every text in the detail panel, the list (this page) and the opening screen, tags stripped.</summary>
        public string DebugDetailText() => string.Join("\n", _detail.GetComponentsInChildren<Text>().Select(t => StripTags(t.text)));
        public string DebugListText() => string.Join("\n", _list.GetComponentsInChildren<Text>().Select(t => StripTags(t.text)));
        public string DebugOpeningText() => string.Join("\n", _opening.GetComponentsInChildren<Text>().Select(t => StripTags(t.text)));

        /// <summary>The odds rows shown for a set (rarity names first).</summary>
        public List<string> DebugOddsRows(PackSet set) => OddsRows(set).Select(StripTags).ToList();

        /// <summary>The last pack's (or box's) tag lines under the names, its summary and its line.</summary>
        public List<string> DebugTagLines() => _pack.Where(c => c.Slot != null).Select(c => c.Slot.Find("Why")?.GetComponentInChildren<Text>()?.text ?? "").Where(t => t.Length > 0).ToList();
        /// <summary>For checks: the tag lines as drawn, each with its width and the room it has (canvas units).</summary>
        public List<(string text, float width, float room)> DebugTagWidths() => _pack.Where(c => c.Slot != null).Select(c => c.Slot.Find("Why")?.GetComponentInChildren<Text>())
            .OfType<Text>().Select(t => (t.text, t.preferredWidth, t.rectTransform.rect.width)).ToList();
        public string DebugSummary => StripTags(_openingSummary.text);
        public string DebugVoice => StripTags(_openingVoice.text);
        public BoxResult? DebugBox => _box;
        public int DebugRefund => _refund;
        public int DebugUnlockCopies => _unlockCopies;
        /// <summary>For checks: the reveal's side panel text (no markup).</summary>
        public string DebugCardInfo => System.Text.RegularExpressions.Regex.Replace(_cardInfo.text, "<.*?>", "");

        /// <summary>For checks: the reveal's ORIGINAL TEXT tags (the face-up cards' bands), and the kept copies with an original text.</summary>
        public (int tags, int originals) DebugOriginalTags =>
            (_pack.Count(c => c.Slot != null && c.Slot.Find("Original") != null), _pack.Count(c => c.Added.Copy is CardCopy k && CardDetail.CarriesOriginal(k)));

        /// <summary>For checks: the pack shown, each card's code, whether it was kept, and whether it's a new version of a card you owned (its NEW VERSION badge).</summary>
        public IReadOnlyList<(uint code, bool kept, bool newVersion)> DebugPack => _pack.Select(c => (c.Pull.Code, c.Added.Kept, !c.New && c.Added.Kept && c.Added.NewVersion)).ToList();
        /// <summary>For checks: the badges on the pack's face-up cards, in order ("" where none).</summary>
        public List<string> DebugBadges => _pack.Select(c => c.Slot != null && c.Slot.Find("Tag") is Transform t && t.GetComponentInChildren<Text>() is Text x ? x.text : "").ToList();

        /// <summary>Buys (its price added first) and reveals one pack of a set with a seeded rng, or a box of it.</summary>
        public IEnumerator DebugSeeded(string code, int seed, bool box)
        {
            var set = Available().FirstOrDefault(s => s.Info.Code == code);
            if (set == null) yield break;
            Select(set, page: true);
            _rng = new System.Random(seed);
            if (box) BuyBox(set);
            else
            {
                _state.Profile!.Earn(Ledger.Debug, Quote(set, 1)[0]);
                Buy(set, 1);
            }
            _rng = new System.Random();
            yield return new WaitForSecondsRealtime(0.8f);
        }

        /// <summary>Reveal all on what's shown, then a moment for the last glow.</summary>
        public IEnumerator DebugRevealAll()
        {
            yield return RevealAll();
            yield return new WaitForSecondsRealtime(1.4f);
        }

        /// <summary>The header's Recipe Book button.</summary>
        public void DebugRecipeBook() => RecipeClicked?.Invoke();

        /// <summary>The opening screen's Back to shop.</summary>
        public void DebugBackToShop()
        {
            if (!_opening.gameObject.activeSelf || _prizing) return;
            BackToShop();
        }

        /// <summary>For checks: buys <paramref name="packs"/> packs of a set on sale by code (their price added first), as "Buy 5 packs" does.</summary>
        public bool DebugBuyPacks(string code, int packs)
        {
            var set = Available().FirstOrDefault(s => s.Info.Code == code);
            if (set == null) return false;
            Select(set, page: true);
            _state.Profile!.Earn(Ledger.Debug, Quote(set, packs).Sum());
            Buy(set, packs);
            return _opening.gameObject.activeSelf;
        }

        /// <summary>For checks: packs bought and not opened yet.</summary>
        public int DebugPacksLeft => _packsLeft;

        /// <summary>
        /// For checks, on the opening screen's frame (y up): the widest gap between a card's name and its tag line, and the
        /// least room under any card's captions to what's below them (a lower card's chips, else the summary's top).
        /// </summary>
        public (float nameToTag, float room) DebugCaptions()
        {
            float gap = 0, room = float.MaxValue;
            var slots = _pack.Where(c => c.Slot != null).ToList();
            foreach (var c in slots)
            {
                float slotY = c.Slot.anchoredPosition.y;
                if (!(c.Slot.Find("Name") is RectTransform name)) continue;
                float bottom = slotY + name.anchoredPosition.y - name.sizeDelta.y / 2;
                if (c.Slot.Find("Why") is RectTransform why)
                {
                    gap = Mathf.Max(gap, bottom - (slotY + why.anchoredPosition.y + why.sizeDelta.y / 2));
                    bottom = slotY + why.anchoredPosition.y - why.sizeDelta.y / 2;
                }
                float next = slots.Where(o => o.Slot.anchoredPosition.y < slotY - 1).Select(o => o.Slot.anchoredPosition.y + o.Slot.sizeDelta.y / 2 + 27)
                    .DefaultIfEmpty(540f - 910f).Max();
                room = Mathf.Min(room, bottom - next);
            }
            return (gap, room);
        }

        /// <summary>For checks: the opening screen's buttons showing (labels), and how far their group's middle is from the cards' middle.</summary>
        public (List<string> shown, float offCenter) DebugButtons()
        {
            var shown = new[] { _revealAll, _openAnother.gameObject, _openingBack.gameObject }.Where(b => b.activeSelf).ToList();
            if (shown.Count == 0) return (new List<string>(), 0);
            float left = shown.Min(b => ((RectTransform)b.transform).anchoredPosition.x), right = shown.Max(b => ((RectTransform)b.transform).anchoredPosition.x + 240);
            return (shown.Select(b => b.GetComponentInChildren<Text>().text).ToList(), Mathf.Abs((left + right) / 2 - 830));
        }
    }
}
