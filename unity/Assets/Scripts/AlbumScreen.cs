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
    /// The Album (JAK-39; docs/dev/ALBUM-SPEC-2026-11-29.md, ALBUM-UI-2026-11-29.md): Gus's old album, the player's cards
    /// on pages. Three tabs: <b>Cards</b> (one pocket per card, or per copy, two facing 3x3 pages or a 5x5 grid, sorts,
    /// filters, search, a docked pocket panel), <b>Sets</b> (a shelf of set spines and theme spines, each opening its
    /// checklist with ghost and sealed pockets) and <b>Appraisal</b> (Odile's top 36 and the stats). It reads the campaign
    /// profile through an <see cref="AlbumIndex"/> built once per open (and again after a Find in packs buy); it never
    /// spends, earns or moves a card. Over the campaign (12) and the shop (14) at 15, like the desk and the Recipe Book.
    /// The parts: the frame and state here; the book and pockets (AlbumScreen.Book), the Cards tab's query and menus
    /// (AlbumScreen.Cards), the docked panel (AlbumScreen.Panel), the Sets tab (AlbumScreen.Sets), the Appraisal
    /// (AlbumScreen.Appraisal), keys and the pad (AlbumScreen.Keys), the Highlight style and the Album menu (AlbumScreen.Pad),
    /// Find in packs (AlbumScreen.FindPacks).
    /// </summary>
    public sealed partial class AlbumScreen : MonoBehaviour
    {
        public enum Tab { Front, Cards, Sets, Appraisal }

        /// <summary>The album's fixed colours (UI doc 2.1): leather and stitching don't follow the theme.</summary>
        private static class AlbumLook
        {
            public static readonly Color Cover = Ui.Hex("#3B2A1F"), Spine = Ui.Hex("#2B2118"), Cloth = Ui.Hex("#2C3340"), NewTag = Ui.Hex("#E8433F"),
                Parchment = Ui.Hex("#EFE6D2"), Umber = Ui.Hex("#2B2118"), Odile = Ui.Hex("#C9A04A");
            // The next round's (ALBUM-NEXT-UI section 0): Odile's ink, the shelf's wood, the house brown, the endpaper.
            public static readonly Color OdileInk = Ui.Hex("#5B4A9E"), Wood = Ui.Hex("#5A3A22"), House = Ui.Hex("#6B5226"), Rule = Ui.Hex("#A8823A"),
                Pool = Ui.Hex("#FFE9C4"), Engraved = Ui.Hex("#2B2118");
            /// <summary>The worn cover's deep hex darkened to 0.55 (the default cover, Gus's Old Album, until covers land).</summary>
            public static readonly Color Endpaper = Color.Lerp(Color.black, Ui.Hex("#3B2A1F"), 0.55f), Velvet = Ui.Hex("#3B2A1F");
            public static readonly Color[] Spines = { Ui.Hex("#4A2323"), Ui.Hex("#23392C"), Ui.Hex("#22304A"), Ui.Hex("#3A2A1E") };
        }

        private CampaignState _state = null!;
        private ICardDataProvider _cards = null!;
        private RectTransform _root = null!, _toolbar = null!, _tabs = null!, _zone = null!, _panel = null!, _probe = null!;
        private Text _summaryHead = null!, _summary = null!, _pageText = null!, _panelCaption = null!, _panelHint = null!, _status = null!, _hints = null!;
        private RectTransform _newChip = null!;
        private Text _newChipText = null!;
        private AlbumIndex? _index;
        private Dictionary<int, List<string>> _pickedIn = new Dictionary<int, List<string>>();
        private Tab _tab = Tab.Cards;
        private bool _grid;
        /// <summary>The album's index needs building again (opened, or the collection changed under it).</summary>
        private bool _stale = true;
        private string _statusLine = "";

        /// <summary>Builds the index: the profile's copies, values and flags (CampaignState.BuildAlbum with the editor's archetypes), and the shelves it used.</summary>
        public Func<(AlbumIndex? index, Dictionary<int, List<string>> pickedIn, ShopShelves? shelves)>? BuildIndex;
        /// <summary>The archetype names (the editor's), for the theme words and the archetype box.</summary>
        public Archetypes Archetypes = Archetypes.Empty;
        /// <summary>Buy one pack through the shop (its confirm, its charge, its opening); the callback runs after Done.</summary>
        public Action<PackSet, Action>? BuyPack;
        /// <summary>A pack's price today as the shop quotes it (Gus's Pick, docs/dev/CALENDAR-SPEC-2026-12-01.md 5.1); unset, the set's own price.</summary>
        public Func<PackSet, int>? PackPrice;

        public event Action? Closed;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        /// <summary>Hidden while a pack bought from Find in packs opens on the shop's canvas (it comes back after Done).</summary>
        public bool Buying { get; private set; }

        private Profile Profile => _state.Profile!;
        private Collection Collection => Profile.Collection;

        public void Init(CampaignState state, ICardDataProvider cards)
        {
            _state = state;
            _cards = cards;
            // The covers' tiles start painting on a worker now (one uploads a frame once the Album shows).
            StartupLog.Mark("album: up to the cover warm-up"); // JAK-108
            AlbumMaterials.Warm();
            StartupLog.Mark("album: cover warm-up started"); // JAK-108
            Build();
            _root.gameObject.SetActive(false);
            PadInit(); // the Highlight style names the Album itself (AlbumScreen.Pad, C4c)
        }

        // ---- Open and close -----------------------------------------------------------------------------------

        /// <summary>
        /// Opens the Album: on the tab, sort, layout and page of the last visit (this session), with no filters and an empty
        /// search (the design: nothing hides an owned copy by default). <paramref name="set"/>: the Sets tab with that set's
        /// checklist open at its first missing pocket (the shop's links).
        /// </summary>
        public void Open(PackSet? set = null) => Open(set, 0);

        /// <summary>
        /// Open in Album from the deck editor (ALBUM-NEXT-UI 11): over the editor on the Cards tab, search and filters cleared,
        /// the sort kept, the cursor on that card's pocket (in Every copy, its first copy), no closed cover and no Front-first;
        /// Back reads "Back to deck". Esc at the top, B or Back to deck close it (DuelController puts the editor back).
        /// </summary>
        public void OpenFromEditor(uint code) => Open(null, code);

        /// <summary>
        /// The Album on a card's pocket (the Cards tab, the cursor on it), opened the usual way: Back reads "Back" and closes it
        /// (an unlock card's "See it in the Album", REWARDS-UI 2.4). Nothing of the editor's.
        /// </summary>
        public void OpenOnCard(uint code) => Open(null, code, fromEditor: false);

        /// <summary>Opened from the deck editor (its Back reads "Back to deck").</summary>
        public bool FromEditor { get; private set; }

        private void Open(PackSet? set, uint editorCode, bool fromEditor = true)
        {
            if (_state.Profile == null) return;
            Fresh();
            FromEditor = editorCode != 0 && fromEditor;
            BoughtHere = false;
            _backButton.GetComponentInChildren<Text>().text = FromEditor ? "Back to deck" : "Back";
            bool link = set != null || editorCode != 0;
            var profile = Profile;
            bool first = !profile.AlbumOpened;
            // First open: nothing reads New (an old save has no last-seen id, and every copy would be new).
            if (first)
            {
                profile.AlbumLastSeen = MaxId();
                profile.AlbumOpened = true;
                _state.Save();
            }
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Buying = false;
            CloseMenus();
            DropFindPanel();
            // The view kept across sessions (a save's first open in this run reads its albumview line); filters and search are empty.
            LoadView();
            _query = new AlbumQuery { Sort = _query.Sort, Descending = _query.Descending, EveryCopy = _query.EveryCopy };
            ClearFilterState();
            _searchField.SetTextWithoutNotify("");
            _shelfSearch.SetTextWithoutNotify("");
            _shelfText = "";
            _openedAt = Time.frameCount;
            _sweepSig = ""; // the Album opening is an arrival
            _queue.Clear();
            EnqueueCarried();
            CancelPlace(restore: false);
            ClosePlateMenu();
            CloseConfirm();
            CloseDrawer(redraw: false);
            Rebuild();
            ApplyCover();
            _statusLine = "";
            // The first open of each app session opens on Front (a shop link skips it, and the next open still does it); so
            // does an open with a stamp waiting to land (UI 13.1). The closed cover shows on the session's first open.
            bool sessionFirst = !link && !_sessionOpened;
            if (!link) _sessionOpened = true;
            bool stampsWait = !link && !DebugHoldStamps && AlbumStamps.Waiting(profile).Count > 0;
            if (sessionFirst || stampsWait) { _tab = Tab.Front; _fSpread = 0; _fCursor = -1; }
            if (sessionFirst) _coverDue = true;
            if (first || _firstOpenTip)
            {
                _firstOpenTip = false;
                if (!FromEditor) _tab = Tab.Front;
                _fSpread = 0;
                _fCursor = -1;
                _cardsView.Cursor = 0;
                Enqueue("Gus", Pad ? "LB and RB turn the pages. Take your time." : "Q and E turn the pages. Take your time.");
            }
            if (set != null) OpenSetFromShop(set);
            else if (editorCode != 0) ShowCardPocket(editorCode);
            else ShowTab(_tab);
            // The opening order (UI 13.1): the closed cover if due, then the stamps land, then Gus's reveal, then the queue.
            if (!link && _tab == Tab.Front)
            {
                if (_coverDue && !FxSettings.ReducedMotion && !DebugSkipCoverMoment) StartClosedCover();
                else StartLandings();
            }
            _coverDue = false;
            // The opening's arrival sweep waits two frames (the open's own heavy frames would eat it), and on Front for the closed
            // cover and the landings too (PendingSweep).
            _sweepSig = "";
            CardFoil.ClearAlbumSweeps(GusSweepKey);
            _pendingArrive = _tab == Tab.Front ? () => FrontArrive(force: true)
                : SpreadPagesShown ? () => Arrive(_spLeftViews.Select(x => (x, false)).Concat(_spRightViews.Select(x => (x, true))), force: true)
                : !OnShelf && !_grid ? () => Arrive(BookViews(), force: true) : (Action?)null;
            ShowNextQueued();
        }

        /// <summary>The Cards tab with the cursor on a card's first pocket (pages, focus on them).</summary>
        private void ShowCardPocket(uint code)
        {
            _focus = Focus.Pages;
            _related = null;
            _tab = Tab.Cards;
            int at = _cardsView.Pockets.FindIndex(p => p.Kind == PocketKind.Card && p.Code == code);
            if (at >= 0) _cardsView.Cursor = at;
            ShowTab(Tab.Cards);
        }

        /// <summary>Whether the Album has opened (not from a link) in this app session: the first such open goes to Front.</summary>
        private static bool _sessionOpened;

        /// <summary>For the first-open scene: the next <see cref="Open"/> starts on Cards, page 1, with Gus's tip.</summary>
        private bool _firstOpenTip;
        private int _openedAt = -10;

        public void Close()
        {
            CloseMoments();
            CloseConfirm();
            CloseDrawer(redraw: false);
            CloseMenus();
            DropFindPanel();
            ClosePlateMenu();
            CancelPlace(restore: false);
            LiveSlab(null);
            CardFoil.ClearAlbumSweeps(); // no key of the Album's range outlives it
            _pendingArrive = null;
            _padField = null;
            if (_state.Profile != null)
            {
                // What's here now is no longer new next time; how you were looking is kept (the albumview line).
                Profile.AlbumLastSeen = Math.Max(Profile.AlbumLastSeen, MaxId());
                SaveView();
                _state.Save();
            }
            _root.gameObject.SetActive(false);
#if ENABLE_INPUT_SYSTEM
            ControllerSupport.Legend = null;
#endif
            Closed?.Invoke();
        }

        // ---- Per-build caches: the shelves (one per build), each card's offers and related cards once, Odile's line ----

        private ShopShelves? _shelves;
        private readonly Dictionary<uint, IReadOnlyList<PackOffer>> _offers = new Dictionary<uint, IReadOnlyList<PackOffer>>();
        private readonly Dictionary<uint, IReadOnlyList<uint>> _relatedCache = new Dictionary<uint, IReadOnlyList<uint>>();
        private string? _odile;
        /// <summary>For checks: shelves taken (one per index build), offers and related lists worked out (one per card per build).</summary>
        public int DebugShelvesBuilds { get; private set; }
        public int DebugOffersComputed { get; private set; }
        public int DebugRelatedComputed { get; private set; }

        /// <summary>The packs with a card (PackFinder over this build's shelves), worked out once per card per build.</summary>
        private IReadOnlyList<PackOffer> Offers(uint code)
        {
            if (_offers.TryGetValue(code, out var known)) return known;
            DebugOffersComputed++;
            IReadOnlyList<PackOffer> offers = _shelves != null && _state.Shop is PackCatalog catalog ? PackFinder.WithCard(_shelves, catalog, _state.ShopYear, code) : new List<PackOffer>();
            return _offers[code] = offers;
        }

        /// <summary>A card's related cards (the index's), once per card per build.</summary>
        private IReadOnlyList<uint> RelatedOf(uint code)
        {
            if (_relatedCache.TryGetValue(code, out var known)) return known;
            DebugRelatedComputed++;
            return _relatedCache[code] = _index?.Related(code) ?? (IReadOnlyList<uint>)Array.Empty<uint>();
        }

        /// <summary>Whether a card the player lacks can be had in the shop's era (Part E's AlbumIndex.OnSale).</summary>
        private bool CardOnSale(uint code) => _index != null && _index.OnSale(code);

        private int MaxId() => _state.Profile == null ? 0 : Collection.All.Select(c => c.Id).DefaultIfEmpty(0).Max();

        /// <summary>The index again (opened, a buy came back): every view's pockets rebuilt, each keeping its selected card.</summary>
        private void Rebuild()
        {
            var built = BuildIndex?.Invoke() ?? (null, new Dictionary<int, List<string>>(), null);
            _index = built.index;
            _pickedIn = built.pickedIn ?? new Dictionary<int, List<string>>();
            _shelves = built.shelves;
            if (_shelves != null) DebugShelvesBuilds++;
            _offers.Clear();
            _relatedCache.Clear();
            _odile = null;
            _themeByName = _index?.ThemeChecklists.GroupBy(t => t.Set.Info.Name).ToDictionary(g => g.Key, g => g.First()) ?? new Dictionary<string, SetChecklist>();
            _themesOf = new Dictionary<uint, List<SetChecklist>>();
            foreach (var t in _index?.ThemeChecklists ?? Array.Empty<SetChecklist>())
                foreach (var slot in t.Slots)
                    if (slot.Code != 0)
                    {
                        if (!_themesOf.TryGetValue(slot.Code, out var mine)) _themesOf[slot.Code] = mine = new List<SetChecklist>();
                        mine.Add(t);
                    }
            _whereCache.Clear();
            _stale = false;
            // Master sets need the index: their stamp is checked here (on open, and after a Find in packs buy).
            // With the unlocks, a recorded gus-last-page also gives Gus's card in the same call (an old save: stamp, card, scene).
            // With the spreads (JAK-44): AlbumSpreads.Check first (newly open spreads marked open, finished ones stamped), then
            // spread-1 / spreads-6. The older -albumcheck rows hold the spreads as they hold the stamps.
            _spCtx = _index != null && _state.Profile != null ? _state.SpreadContextFor(_index) : null;
            if (_state.Profile != null && _state.Shop != null)
            {
                int stampsBefore = Profile.Stamps.Count, seenBefore = Profile.Seen.Count;
                _state.CheckAlbumStamps(_index, DebugHoldSpreads ? null : _spCtx);
                if (Profile.Stamps.Count != stampsBefore || Profile.Seen.Count != seenBefore) _state.SaveProgress();
            }
            PruneFront();
            RefreshCards(keepCode: true);
            if (_openSet != null)
            {
                var again = _openSet.Archetype != 0 ? _index?.ThemeChecklists.FirstOrDefault(t => t.Archetype == _openSet.Archetype)
                    : _index?.Sets.FirstOrDefault(s => s.Set.Info.Code == _openSet.Set.Info.Code);
                if (again != null) SetChecklistView(again, keepCursor: true);
                else _openSet = null;
            }
            RefreshSpreads();
            BuildAppraisalView();
            RefreshFront();
        }

        // ---- The frame --------------------------------------------------------------------------------------------

        private readonly PaletteRebuild _palette = new PaletteRebuild();

        /// <summary>Before an opening: built again when the player picked another palette since (<see cref="PaletteRebuild"/>).</summary>
        private void Fresh()
        {
            if (IsOpen || !_palette.Stale()) return;
            PaletteRebuild.Forget(this, _root);
            Build();
        }

        private void Build()
        {
            var T = UiTheme.Current;
            _root = Ui.Overlay(transform, "Album", 15);
            Ui.Image(_root, T.Base);
            _probe = Ui.Box(_root, 900, 1006, 8, 4); // over the root fill: whether the album is the screen in front
            Ui.TopBar(Ui.Box(_root, 0, 0, 1920, 90), T.Deep);
            Typography.Strong(Ui.Text(Ui.Box(_root, 40, 0, 260, 90), "THE ALBUM", TextRole.Title, T.Sign, TextAnchor.MiddleLeft));
            _summaryHead = Ui.Text(Ui.Box(_root, 300, 0, 1380, 90), "", TextRole.Label, T.GoldSoft, TextAnchor.MiddleLeft);
            _summaryHead.supportRichText = true;
            _backButton = Ui.BoxButton(_root, 1720, 22, 160, 46, "Back", Close, TextRole.Label);
            _backButton.name = "Back";

            _tabs = Ui.Box(_root, 40, 104, 848, 48);
            _newChip = Ui.Box(_root, 1640, 108, 240, 40);
            Ui.Image(_newChip, AlbumLook.NewTag);
            _newChipText = Ui.Text(_newChip, "", TextRole.Label, T.Text);
            Ui.Clickable(_newChip, ToggleNewFilter);
            _toolbar = Ui.Box(_root, 0, 164, 1920, 44);

            _summary = Ui.Text(Ui.Box(_root, 40, 214, 730, 28), "", TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            _summary.supportRichText = true;
            _pageText = Ui.Text(Ui.Box(_root, 776, 214, 300, 28), "", TextRole.Small, T.TextSoft, TextAnchor.MiddleRight);
            _panelCaption = Ui.Text(Ui.Box(_root, 1100, 214, 400, 28), "IN THIS POCKET", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            _panelHint = Ui.Text(Ui.Box(_root, 1500, 214, 380, 28), "", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);

            _zone = Ui.Box(_root, 40, 248, 1840, 762);
            BuildBook();
            _shelfRoot = Ui.Box(_zone, 0, 0, 1840, 762);
            _shelfRoot.gameObject.SetActive(false);
            _panel = Ui.Box(_root, 1100, 248, 780, 728);
            Ui.Pane(_panel, T.Panel);
            _panelOutline = _panel.gameObject.AddComponent<Outline>();
            _panelOutline.effectColor = T.Focus;
            _panelOutline.effectDistance = new Vector2(1, -1);
            _panelOutline.enabled = false;
            Ui.Clickable(_panel, () => { if (!OnShelf) FocusPanel(true); });

            _status = Ui.Text(Ui.Box(_root, 40, 1012, 1840, 32), "", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            _status.supportRichText = true;
            _hints = Ui.Text(Ui.Box(_root, 40, 1048, 1840, 24), "", TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft);
            BuildToolbarFields();
        }

        private Outline _panelOutline = null!;
        private Button _backButton = null!;
        /// <summary>For checks: the header's Back button's words ("Back", or "Back to deck" over the editor).</summary>
        public string DebugBackLabel => _backButton.GetComponentInChildren<Text>().text;
        /// <summary>For checks: the header's Back (or Back to deck), as a click on it does.</summary>
        public void DebugBack() => _backButton.onClick.Invoke();
        /// <summary>For checks: the closed cover is showing (its moment).</summary>
        public bool DebugCoverShown => _closed != null;

        private void Header()
        {
            var T = UiTheme.Current;
            var s = _index?.Stats;
            int cards = s?.Cards ?? Collection.Distinct, copies = s?.Copies ?? Collection.Total;
            int onSale = _index?.Sets.Count(x => !x.Sealed) ?? 0;
            int done = _index?.Stats.SetsComplete ?? 0; // Owned == Total now (a set once stamped can lose a card)
            _summaryHead.text = $"{cards:N0} cards · {copies:N0} copies · {done} of {onSale} sets complete";
            Ui.OneLine(_summaryHead, UiTheme.Floor);
        }

        /// <summary>The tab buttons, the New chip and everything the tab shows.</summary>
        private void ShowTab(Tab tab)
        {
            var T = UiTheme.Current;
            // Place mode lives on the Front tab: any other tab (a click on its button, a theme chip, Related) ends it unplaced.
            if (tab != Tab.Front && _placing != null) EndPlace();
            if (_tab != tab) { CloseMenus(); ClosePlateMenu(); CloseConfirm(); CloseDrawer(redraw: false); _focus = Focus.Pages; _related = null; DropQueued(Tab.Front); _sweepSig = ""; _pendingArrive = null; }
            _tab = tab;
            Header();
            int waiting = BuildTabs();
            int news = NewCards();
            _newChip.gameObject.SetActive(tab == Tab.Cards && news > 0);
            _newChipText.text = $"{news} new since last time";
            Ui.OneLine(_newChipText, UiTheme.Floor);
            var outline = _newChip.GetComponent<Outline>() ?? _newChip.gameObject.AddComponent<Outline>();
            outline.effectColor = T.Gold;
            outline.effectDistance = new Vector2(2, -2);
            outline.enabled = _fState.Contains("New");
            // First visits (once per save): Gus on the Sets tab, Odile on the Appraisal.
            if (tab == Tab.Sets && Profile.Seen.Add("album-tip:sets"))
                Say("Gus", "Pencil marks are the ones you're missing. The shelf ends where my shop does.");
            if (tab == Tab.Appraisal && _appraisalVisit != _openedAt)
            {
                _appraisalVisit = _openedAt;
                SayOdile(OdileLine());
            }
            Redraw();
            if (tab == Tab.Front) FrontVisited();
            // Stamps met while the Album was open land the next time Front shows.
            if (tab == Tab.Front && waiting > 0 && !MomentRunning && IsOpen && Time.frameCount != _openedAt) StartLandings();
        }

        private int _appraisalVisit = -20;

        /// <summary>The four tab buttons: Front with the stamps waiting to land, Sets with fresh set stamps; returns the waiting count.</summary>
        private int BuildTabs()
        {
            var T = UiTheme.Current;
            for (int i = _tabs.childCount - 1; i >= 0; i--) Destroy(_tabs.GetChild(i).gameObject);
            int fresh = FreshStamps().Count + FreshSpreadStamps;
            int waiting = _state.Profile == null || DebugHoldStamps ? 0 : AlbumStamps.Waiting(Profile).Count;
            var names = new[] { waiting > 0 ? $"Front <color={T.GoodHex}>({waiting})</color>" : "Front", "Cards", fresh > 0 ? $"Sets <color={T.GoodHex}>({fresh})</color>" : "Sets", "Appraisal" };
            for (int i = 0; i < 4; i++)
            {
                var t = (Tab)i;
                var b = Ui.BoxButton(_tabs, i * 208, 0, 200, 48, names[i], () => { Sounds.Play("click"); SwitchTab(t); }, TextRole.Label);
                b.name = "Tab" + t;
                Ui.OneLine(b.GetComponentInChildren<Text>(), UiTheme.Floor);
                b.targetGraphic.color = t == _tab ? T.TabOn : T.Button;
                b.GetComponentInChildren<Text>().supportRichText = true;
                if (t == _tab) Ui.Image(Ui.Box(_tabs, i * 208, 45, 200, 3), T.Gold).raycastTarget = false;
            }
            return waiting;
        }

        private void SwitchTab(Tab tab)
        {
            FinishTurn();
            ClearStatus();
            ShowTab(tab);
        }

        /// <summary>Everything under the tabs, for the tab and its level (a set open or the shelf).</summary>
        private void Redraw()
        {
            BuildToolbar();
            if (DrawerOpen)
            {
                // The cover drawer stands in the book's place (the Sets shelf's way) until it closes.
                HideBook();
                _panel.gameObject.SetActive(true);
                DrawPanel();
                Hints();
                _status.text = _statusLine;
                return;
            }
            bool shelf = OnShelf;
            _panel.gameObject.SetActive(!shelf);
            _panelCaption.gameObject.SetActive(!shelf);
            _panelHint.gameObject.SetActive(!shelf);
            _shelfRoot.gameObject.SetActive(shelf);
            if (shelf)
            {
                HideBook();
                DrawShelf();
            }
            else
            {
                ShowBook();
                DrawPanel();
            }
            Hints();
            _status.text = _statusLine;
        }

        // ---- Words --------------------------------------------------------------------------------------------------

        /// <summary>The status line's message goes with the next action (UI doc 1.7); the action may then say its own.</summary>
        private void ClearStatus()
        {
            // An input that just finished a moment (the closed cover, the landings, the reveal) keeps the line that moment set.
            if (FinishedByInput) return;
            _statusLine = "";
            if (_status != null) _status.text = "";
            if (_placing != null) PlaceHint();
        }

        // ---- The status queue (UI doc 1.5): several once-only lines from one open show one per action, in order --------

        private readonly List<(string who, string line, string? seen, Tab? tab)> _queue = new List<(string, string, string?, Tab?)>();

        /// <summary>A line for the status queue: <paramref name="who"/> "" for a plain note; <paramref name="seen"/>, a once-only
        /// key set when it shows; <paramref name="tab"/>, a line that belongs to a tab (dropped when you leave it first).</summary>
        private void Enqueue(string who, string line, string? seen = null, Tab? tab = null)
        {
            if (_queue.Any(q => q.line == line)) return;
            _queue.Add((who, line, seen, tab));
        }

        private void DropQueued(Tab tab) => _queue.RemoveAll(q => q.tab == tab);

        /// <summary>The next queued line, when the status line is free (each frame: so one shows per action).</summary>
        private void ShowNextQueued()
        {
            if (_queue.Count == 0 || _statusLine.Length > 0 || _placing != null || _closed != null || _landing.Count > 0 || _spLandFor != null || _spQueueHeld == Time.frameCount) return;
            var (who, line, seen, tab) = _queue[0];
            _queue.RemoveAt(0);
            if (tab != null && tab != _tab) { ShowNextQueued(); return; }
            if (seen != null) Profile.Seen.Add(seen);
            if (who.Length == 0) Note(line);
            else if (who == "Odile") SayOdile(line);
            else Say(who, line);
        }

        private void Say(string who, string line)
        {
            var T = UiTheme.Current;
            _statusLine = $"<color={T.GoldSoftHex}>{who}:</color> {line}";
            _status.text = _statusLine;
            Ui.OneLine(_status, UiTheme.Floor);
        }

        private void SayOdile(string line)
        {
            _statusLine = $"<color=#C9A04A>Odile:</color> {line}";
            _status.text = _statusLine;
            Ui.OneLine(_status, UiTheme.Floor);
        }

        private void Note(string line)
        {
            _statusLine = line;
            _status.text = line;
            Ui.OneLine(_status, UiTheme.Floor);
        }

        /// <summary>A single-line text at a role, cut with "…" (never under the floor) when it doesn't fit.</summary>
        private static Text Line(RectTransform parent, float x, float y, float w, float h, string text, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool strong = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, role, color, anchor);
            t.supportRichText = true;
            if (strong) Typography.Strong(t);
            // A one-line box may be a few pixels shorter than the line's leading (the pocket lip): it overflows, never drops the line.
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Ui.OneLine(t, UiTheme.Floor);
            return t;
        }

        /// <summary>
        /// A wrapped text in its box: the largest size from its own down to the floor at which it fits the box's height, else cut
        /// with "…" at the floor (a name on a ghost pocket: the whole name is in the panel).
        /// </summary>
        private static Text Lines(RectTransform parent, float x, float y, float w, float h, string text, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft, bool strong = false)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, role, color, anchor);
            t.supportRichText = true;
            if (strong) Typography.Strong(t);
            FitLines(t);
            return t;
        }

        private static readonly TextGenerator FitGen = new TextGenerator();

        /// <summary>For checks (`-albummutant oldfit`): a tile name's words measured at scale 1, as first built (JAK-110).</summary>
        internal static bool DebugOldFit;
        /// <summary>For checks (`-albummutant ruledfit`): a word must also fit as the text rule measured it before JAK-191 (JAK-114).</summary>
        internal static bool DebugRuledFit;

        /// <summary>See <see cref="Lines"/>: shrinks to the floor, then cuts.</summary>
        private static void FitLines(Text t)
        {
            var size = t.rectTransform.rect.size;
            if (size.x <= 0 || string.IsNullOrEmpty(t.text)) return;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var settings = t.GetGenerationSettings(new Vector2(size.x, 0));
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            float ppu = t.pixelsPerUnit > 0 ? t.pixelsPerUnit : 1;
            float Height(string s, int fs) { settings.fontSize = fs; return FitGen.GetPreferredHeight(s, settings) / ppu; }
            var words = System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "").Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            // A word's width as the screen draws it (JAK-110): with the text's own generation settings (scaleFactor = its
            // pixelsPerUnit, as Text.OnPopulateMesh lays it out and as Height above measures), divided back to units. At scale 1
            // the glyphs' whole-pixel advances are lost: a word measuring 96 there draws 98-102 at 0.667 px a unit
            // ("Two-Pronged" at 1280x800) or about 2 ("Polymerization" at 3456x2168).
            var one = t.GetGenerationSettings(Vector2.zero);
            one.resizeTextForBestFit = false;
            one.horizontalOverflow = HorizontalWrapMode.Overflow;
            one.verticalOverflow = VerticalWrapMode.Overflow;
            one.richText = false;
            // (The text rule, DuelController.TextRule.cs's Clip, measures the same way since JAK-191.)
            float Drawn(string w, int fs)
            {
                one.fontSize = fs;
                float drawn = FitGen.GetPreferredWidth(w, one) / ppu;
                if (!DebugRuledFit) return drawn;
                var ruled = one;
                ruled.scaleFactor = 1;
                ruled.fontSize = Mathf.RoundToInt(fs * ppu);
                return Mathf.Max(drawn, FitGen.GetPreferredWidth(w, ruled) / ppu);
            }
            float Widest(int fs) => words.Length == 0 ? 0 : words.Max(w => DebugOldFit ? Ui.LineWidth(w, t.font, fs) : Drawn(w, fs));
            for (int fs = t.fontSize; fs >= UiTheme.Floor; fs--)
                if (Height(t.text, fs) <= size.y + 1 && Widest(fs) <= size.x) { t.fontSize = fs; return; }
            t.fontSize = UiTheme.Floor;
            if (Widest(UiTheme.Floor) > size.x)
            {
                // A word wider than the box at the floor ("Polymerization" in a grid tile): one line, cut with "…".
                Ui.OneLine(t, UiTheme.Floor);
                return;
            }
            var full = t.text;
            int n = full.Length;
            // (The "…" joins the last word kept: that word must still fit the box.)
            float WidestIn(string cut) => System.Text.RegularExpressions.Regex.Replace(cut, "<.*?>", "").Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => DebugOldFit ? Ui.LineWidth(w, t.font, UiTheme.Floor) : Drawn(w, UiTheme.Floor)).DefaultIfEmpty(0).Max();
            while (n > 1 && (Height(Ui.Cut(full, n, t.supportRichText), UiTheme.Floor) > size.y + 1 || WidestIn(Ui.Cut(full, n, t.supportRichText)) > size.x)) n--;
            t.text = Ui.Cut(full, n, t.supportRichText);
        }

        /// <summary>Wrapped text that fits its box (shrinks to the floor, then grows the box down: never truncated).</summary>
        private static Text Wrap(RectTransform parent, float x, float y, float w, float h, string text, TextRole role, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, role, color, anchor);
            t.supportRichText = true;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = UiTheme.Floor;
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private CardInfo? Info(uint code) => _cards.Get(code);
        private string NameOf(uint code) => Info(code)?.Name ?? $"#{code}";

        /// <summary>Distinct cards with a copy newer than the album's last visit (the New chip, the header button).</summary>
        public int NewCards()
        {
            if (_state.Profile == null) return 0;
            int seen = Profile.AlbumOpened ? Profile.AlbumLastSeen : int.MaxValue;
            return Collection.All.Where(c => c.Id > seen).Select(c => c.Code).Distinct().Count();
        }

        /// <summary>Complete sets (Profile.SetsDone, the shop's own reward) whose stamp the album hasn't landed yet.</summary>
        private List<string> FreshStamps() => _index == null ? new List<string>()
            : _index.Sets.Where(s => Profile.SetsDone.ContainsKey(s.Set.Info.Code) && !Profile.Seen.Contains(StampKey(s.Set.Info.Code))).Select(s => s.Set.Info.Code).ToList();

        private static string StampKey(string code) => "album-stamp:" + code;

        /// <summary>The type line: "Spellcaster / Effect · Level 7 · 2500 / 2100", "Quick-Play Spell".</summary>
        private static string TypeLine(CardInfo? info)
        {
            if (info == null) return "";
            uint t = info.Type;
            if ((t & CardType.Monster) == 0)
            {
                bool spell = (t & CardType.Spell) != 0;
                string kind = (t & 0x10000) != 0 ? "Quick-Play " : (t & 0x20000) != 0 ? "Continuous " : (t & 0x80000) != 0 ? "Field "
                    : (t & 0x40000) != 0 ? "Equip " : (t & 0x100000) != 0 ? "Counter " : (t & 0x80) != 0 ? "Ritual " : "";
                return $"{kind}{(spell ? "Spell" : "Trap")}";
            }
            var race = Ygo.Engine.Interactive.DuelText.Races.FirstOrDefault(r => (info.Race & r.bit) != 0).name ?? "";
            var kinds = new List<string>();
            foreach (var (bit, name) in new (uint, string)[] { (0x40, "Fusion"), (0x80, "Ritual"), (0x2000, "Synchro"), (0x800000, "Xyz"), (0x1000000, "Pendulum"),
                         (0x4000000, "Link"), (0x1000, "Tuner") })
                if ((t & bit) != 0) kinds.Add(name);
            kinds.Add((t & 0x20) != 0 ? "Effect" : "Normal");
            bool link = (t & 0x4000000) != 0;
            var stars = link ? $"Link {info.Level & 0xff}" : (t & 0x800000) != 0 ? $"Rank {info.Level & 0xff}" : $"Level {info.Level & 0xff}";
            string Stat(int v) => v < 0 ? "?" : v.ToString();
            return $"{(race.Length > 0 ? race + " / " : "")}{string.Join(" ", kinds)} · {stars} · {Stat(info.Attack)}{(link ? "" : " / " + Stat(info.Defense))}";
        }

        private static string Ago(int n, string one) => n == 1 ? $"1 {one}" : $"{n} {one}s";

        // ---- For checks ---------------------------------------------------------------------------------------------

        public Tab DebugTab => _tab;
        public bool DebugGrid => _grid;
        public AlbumIndex? DebugIndex => _index;
        public string DebugStatus => System.Text.RegularExpressions.Regex.Replace(_status.text, "<.*?>", "");
        public string DebugSummary => System.Text.RegularExpressions.Regex.Replace(_summary.text, "<.*?>", "");
        public string DebugPageText => _pageText.text;
        public string DebugHeader => System.Text.RegularExpressions.Regex.Replace(_summaryHead.text, "<.*?>", "");
        public string DebugHints => _hints.text;
        public string DebugTabLabel(Tab t) => System.Text.RegularExpressions.Regex.Replace(
            _tabs.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Tab" + t)?.GetComponentInChildren<Text>()?.text ?? "", "<.*?>", "");
        public void DebugSwitchTab(Tab t) => SwitchTab(t);
        /// <summary>For checks: the next open is the session's first again (it opens on Front).</summary>
        public static void DebugNewSession() => _sessionOpened = false;
        /// <summary>For checks: the status lines still queued.</summary>
        public List<string> DebugQueue => _queue.Select(q => q.line).ToList();
        public void DebugFirstOpenTip() => _firstOpenTip = true;
        /// <summary>For checks: the New chip's words ("" when hidden).</summary>
        public string DebugNewChip => _newChip.gameObject.activeSelf ? _newChipText.text : "";
    }
}
