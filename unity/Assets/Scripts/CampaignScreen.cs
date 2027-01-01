using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The campaign: pick a starter deck (first time), then the circuit map, a scrolling climb through the difficulty
    /// bands. Only the first circuit is open at the start; clearing every match in one opens the next. The right side shows the chosen circuit's matches, and the
    /// campaign deck you take into them (built from cards you own). The card shop lives here too.
    /// </summary>
    public sealed partial class CampaignScreen : MonoBehaviour, IPadScreen
    {
        private CampaignState _state = null!;
        private DeckLibrary _library = null!;
        private ICardDataProvider _cards = null!;
        private RectTransform _root = null!, _main = null!, _starters = null!, _circuitList = null!, _detail = null!;
        private ScrollRect _scroll = null!;
        private Text _dp = null!, _status = null!;
        private int _selected;
        private Profile? _mapProfile; // the profile at the last Open(): a different one (new game, other save) starts the map on Current
        private int _mapCurrent = -1; // Circuits.Current at the last Open(): when it moves (a circuit cleared, New Game+), the map follows
        private List<string> _decks = new List<string>();

        /// <summary>Play a circuit match: (circuit, match). The screen has closed itself.</summary>
        public event Action<int, int>? Duel;
        public event Action? ShopClicked, MenuClicked, RecipesClicked, LessonsClicked, GuestsClicked;
        /// <summary>The Trader button or T (JAK-9, REWARDS-UI 4): the shop's Card Trader; its Back comes back here.</summary>
        public event Action? TraderClicked;
        /// <summary>The wallet line, a button now (CAREER-SPEC 9.4, tooltip "Your scorebook"): Gus's Scorebook.</summary>
        public event Action? ScorebookClicked;
        private RectTransform _walletButton = null!;
        private TipOnHover _walletTip = null!;
        /// <summary>
        /// Unlock cards a results screen's Rematch or Card Shop left waiting (CampaignState.PendingUnlocks): this open shows
        /// them first (the screen stays shut), then opens again with the same message (REWARDS-UI 2.1, U4).
        /// </summary>
        public event Action<List<UnlockCard>, string?>? UnlocksWaiting;
        private Text _traderLabel = null!;
        private GameObject _traderButton = null!;
        private Text _lessonsLabel = null!;
        private Text _recipesLabel = null!;
        private GameObject _recipesButton = null!;
        /// <summary>The Album (JAK-39): its header button and label ("Album (12)": cards new since its last visit).</summary>
        private Text _albumLabel = null!;
        private GameObject _albumButton = null!;
        /// <summary>The Album button or B: open the Album.</summary>
        public event Action? AlbumClicked;
        /// <summary>Distinct cards with a copy newer than the Album's last visit (its button's count).</summary>
        public Func<int>? AlbumNew;
        /// <summary>Album stamps recorded and not landed yet (JAK-41): the Album button carries an ink pip while any wait.</summary>
        public Func<int>? AlbumStampWaiting;
        private GameObject _albumMark = null!;
        /// <summary>Edit a campaign deck (null: a new one) in collection mode.</summary>
        public event Action<string?>? EditDeck;
        /// <summary>Edit deck under a partner's deck: your edit of it (saved first), and the circuit whose list it answers to.</summary>
        public event Action<string, int>? EditPartnerDeck;
        /// <summary>Scout: the scouting report on a match's decks (who plays each, and the deck), to prepare a deck for it.</summary>
        public event Action<List<(string who, string deck)>>? ScoutClicked;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        public void Init(CampaignState state, DeckLibrary library, ICardDataProvider cards)
        {
            _state = state;
            _state.StampsChecked += _ => RefreshStampMark();
            _library = library;
            _cards = cards;
            Build();
            _root.gameObject.SetActive(false);
            PadInit(); // Kit's bus names itself to the controller's Highlight style (CampaignScreen.Pad)
        }

        /// <summary>-themecheck only: draws the screen in this theme whatever tab is shown (null: the tab's theme).</summary>
        public UiTheme? ThemeOverride;

        /// <summary>Raised as the screen opens, before anything on it (DuelController drops a results screen still waiting).</summary>
        public event Action? Opened;

        public void Open(string? message = null)
        {
            _openFrame = Time.frameCount; // (the map drawn in this frame waits for SlotOnOpen's look: AddSlotLayers)
            Opened?.Invoke();
            if (_state.Profile != null && _state.PendingUnlocks.Count > 0 && UnlocksWaiting != null)
            {
                var waiting = _state.PendingUnlocks.ToList();
                _state.PendingUnlocks.Clear();
                Close();
                UnlocksWaiting(waiting, message);
                return;
            }
            // The Back Alley shown: its theme, the whole screen rebuilt in it (UI-THEME rule 9).
            if (_state.Profile is not Profile p0 || !p0.AlleyOpen || !_state.AlleyReady) _alleyView = false;
            // The wall (No Limits): checked each time the Back Alley tab is shown, this open included; the one time it opens, its
            // scene plays with the tab's (AlleyOnOpen) and the map draws the table open.
            // Asked on every open, so a closing scene seen on main street still counts as that night's.
            if (_state.OpenWall(show: _alleyView)) { _wallJustOpened = true; _state.Save(); }
            // Main street everywhere else (the starter picker after "Start over" from the alley tab too).
            UiTheme.Place = ThemeOverride?.IsAlley ?? _alleyView ? Place.BackAlley : Place.MainStreet;
            if (_builtTheme != UiTheme.Current) Rebuild();
            var T = UiTheme.Current;
            _root.gameObject.SetActive(true);
            _library.Refresh();
            var profile = _state.Profile;
            // Moth sells what's past its time on the rail (any duel counts): the notice shows below (AlleyOnOpen).
            if (profile != null) _state.TickAlleyRail();
            _starters.gameObject.SetActive(profile == null);
            _recipesButton.SetActive(profile != null);
            _albumButton.SetActive(profile != null);
            _lockerButton.SetActive(profile != null);
            _traderButton.SetActive(profile != null);
            // Gus's board is up once he's introduced it (the Beginner Circuit's clear and its scene, or New Game+).
            _bountiesButton.SetActive(profile != null && _state.Unlocks.Bounties.All.Count > 0 && _state.Unlocks.BountiesOpen(profile));
            if (profile != null)
            {
                int posters = Posters.New(_state.Circuits, profile).Count;
                _lockerLabel.text = posters > 0 ? $"Locker <color={T.GoodHex}>({posters})</color>" : "Locker";
                int fresh = RecipeBook.New(_state.Circuits, profile);
                _recipesLabel.text = fresh > 0 ? $"Recipe Book <color={T.GoodHex}>({fresh})</color>" : "Recipe Book";
                int albumNew = AlbumNew?.Invoke() ?? 0;
                _albumLabel.text = albumNew > 0 ? $"Album <color={T.GoodHex}>({albumNew})</color>" : "Album";
                _albumMark.SetActive((AlbumStampWaiting?.Invoke() ?? 0) > 0);
                // Lessons not passed yet, counted like the Recipe Book's new recipes (the persona walkthrough: players missed them).
                int lessonsLeft = ChainLessons.All.Count(l => !profile.Seen.Contains(l.SeenKey));
                _lessonsLabel.text = lessonsLeft > 0 ? $"Lessons <color={T.GoodHex}>({lessonsLeft})</color>" : "Lessons";
                BountiesLabel(profile);
                TraderLabel(profile);
            }
            _main.gameObject.SetActive(profile != null);
            PackNav();
            _walletButton.gameObject.SetActive(profile != null);
            // (How many secrets are found, never out of how many; nothing before the first.)
            _walletTip.Title = _state.SecretsFoundCount is int found && found > 0 ? $"Your scorebook · {found} found" : "Your scorebook";
            if (profile == null)
            {
                ShowDayStrip(null); // no save: no day chip (the week at Gus's)
                _wallet.Clear();
                _dp.text = "";
                _status.text = "Pick the deck you start with. Its cards become your collection; open packs in the Card Shop to grow it.";
                return;
            }
            _decks = _library.CampaignNames.Where(d => _state.PartnerEditOf(d).Length == 0).ToList(); // a partner's edit is theirs to bring
            if (!_decks.Contains(profile.Deck) && _decks.Count > 0) profile.Deck = _decks[0];
            // The < > steps go in the deck Picker's order as it stands now (the current deck, recently used, A-Z), kept while
            // they step: ordered afresh at each step, the current deck would come first again and two decks would swap forever.
            _decks = DeckOrder(_decks);
            // The map stays on the circuit you were looking at (JAK-85); it moves to Current for a new profile, a new Current, or a circuit that is gone or locked.
            int current = _state.Circuits.Current(profile);
            if (!ReferenceEquals(profile, _mapProfile) || current != _mapCurrent || _selected < 0 || _selected >= _state.Circuits.All.Count
                || !_state.Circuits.IsUnlocked(_selected, profile)) _selected = current;
            _mapProfile = profile;
            _mapCurrent = current;
            // A cup picked before New Game+ may be locked again: the panel follows the map's lock.
            if (_selectedCup >= 0 && (_selectedCup >= _state.Circuits.TagCups.Count || !_state.Circuits.IsTagCupOpen(_selectedCup, profile))) _selectedCup = -1;
            // The Library stays where you left it (a duel, a story, the shop), and is gone after Start over.
            if (!profile.LibraryOpen || _state.Library.Cups.Count == 0) _libraryView = false;
            // (Cups.Count is the "Every Era" final's plaque.)
            if (_selectedLibrary > _state.Library.Cups.Count && !(_selectedLibrary == UnlistedShelf && profile.UnlistedPages.Count > 0)
                && !(_selectedLibrary == LadderShelf && LadderOnShelf(profile))) _selectedLibrary = -1;
            if (_libraryView && _selectedLibrary < 0) _selectedLibrary = FirstCupToPlay();
            _districts.SetActive(profile.LibraryOpen && _state.Library.Cups.Count > 0 || AlleyShown(profile));
            _status.text = message ?? (_alleyView ? AlleyStatus : _libraryView ? LibraryHelp : CircuitsHelp);
            // Once, after loading a save from when Ban Pass slots were sold.
            if (message == null && profile.PassRefund > 0)
            {
                _status.text = $"<color={T.GoodHex}>Ban Passes are earned now, not bought:</color> your bought slots came back as {profile.PassRefund:N0} DP. "
                               + $"You earn up to {BanPasses.Max} by clearing bands.";
                profile.PassRefund = 0;
            }
            else if (message == null && !_alleyView && Posters.New(_state.Circuits, profile).FirstOrDefault() is Poster pinned)
                _status.text = $"<color={T.GoodHex}>New poster:</color> <b>{pinned.Title}</b> is in your Locker. Hang it on your plate for your next duel.";
            // Card unlocks held for you: an old save's catch-up (once), and gifts or bounties that can be paid now.
            var unlockNews = string.Join("  ·  ", new[] { _state.CatchUpNote, _state.PayOwed() }.Where(n => n.Length > 0));
            RefreshStampMark(); // PayOwed may have recorded a stamp
            _state.CatchUpNote = "";
            if (unlockNews.Length > 0)
            {
                _status.text = $"<color={T.GoldSoftHex}>{unlockNews}</color>" + (message != null ? "  ·  " + message : "");
                BountiesLabel(profile);
                int newPosters = Posters.New(_state.Circuits, profile).Count;
                _lockerLabel.text = newPosters > 0 ? $"Locker <color={T.GoodHex}>({newPosters})</color>" : "Locker";
            }
            Refresh();
            ScrollToSelected();
            AlleyOnOpen(message);
            RoadOnOpen(); // the Road's invite, once it opens (CampaignScreen.Road)
            CapsuleOnOpen(); // Gus's back room's unlock scene, once it opens (CampaignScreen.Capsule)
            // The Champion's Circuit (JAK-31): its scene the first time the screen opens in a champion lap, when nothing else
            // closed the screen to play (the story skips a scene already seen, so this plays once per save).
            if (IsOpen && Circuits.IsChampionLap(profile)) StoryEvents?.Invoke(new[] { ChampionsEvent });
            // The week at Gus's: a day that turned since the screen last showed one plays its turn here (CALENDAR-SPEC 3.7).
            if (IsOpen) CalendarOnOpen();
        }

        /// <summary>The story trigger raised as the campaign screen opens in a champion lap (story.txt "champions").</summary>
        public const string ChampionsEvent = "champions";

        private const string CircuitsHelp = "Clear every match in a circuit to open the next. Wins pay DP; spend it on packs in the Card Shop.";

        /// <summary>Shows the current circuit in the list (the Library's shelf from the top).</summary>
        private void ScrollToSelected()
        {
            Canvas.ForceUpdateCanvases();
            // The Unlisted binder sits at the shelf's end, under the cups.
            if (UnlistedShown) { _scroll.verticalNormalizedPosition = 0; return; }
            if (_libraryView || _alleyView) { _scroll.verticalNormalizedPosition = 1; return; }
            var max = Mathf.Max(1, _circuitList.rect.height - _scroll.viewport.rect.height);
            var top = _selected < _rowTops.Count ? _rowTops[_selected] : 0;
            _scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((top - _scroll.viewport.rect.height / 2) / max);
        }

        public void Close()
        {
            _root.gameObject.SetActive(false);
            DismissDayNote(); // the note lasts until dismissed or the next action (leaving the screen is one)
        }

        /// <summary>The header's buttons left of Menu, in order; hidden ones (before a campaign starts) leave no gap.</summary>
        private RectTransform[] _nav = Array.Empty<RectTransform>();

        /// <summary>Packs the visible header buttons toward Menu, right to left.</summary>
        private void PackNav()
        {
            float right = MenuX - 14;
            for (int i = _nav.Length - 1; i >= 0; i--)
            {
                var rt = _nav[i];
                if (!rt.gameObject.activeSelf) continue;
                rt.anchoredPosition = new Vector2(right - rt.sizeDelta.x, rt.anchoredPosition.y);
                right -= rt.sizeDelta.x + 14;
            }
            // The wallet line ends where the buttons begin (it shrinks to fit rather than running under them).
            var dp = _dp.rectTransform;
            dp.sizeDelta = new Vector2(right - dp.anchoredPosition.x, dp.sizeDelta.y);
            if (_walletButton != null) _walletButton.sizeDelta = dp.sizeDelta;
            FitWallet();
        }

        /// <summary>
        /// For automated checks: the wallet with long values (level 99, NG+12, 9,999,999 DP, a held stake) at its narrowest,
        /// every header button shown. Its base font size, its widest line as drawn (the text's own measure, &lt;size&gt; runs
        /// included) and the room it has: its box, which ends 14 px before the first header button. Open() puts the real one back.
        /// </summary>
        public (int size, float widest, float room) DebugLongWallet()
        {
            var T = UiTheme.Current;
            var dp = _dp.rectTransform;
            dp.sizeDelta = new Vector2(MenuX - 14 - _nav.Sum(n => n.sizeDelta.x + 14) - dp.anchoredPosition.x, dp.sizeDelta.y);
            _wallet = new List<(string, int, string?)[]>
            {
                // (The tokens are on the Trader button now: REWARDS-UI 4, owner decision 8.)
                new (string, int, string?)[] { ("9,999,999 DP", 26, null), (" (12,500 held)", 18, T.TextDimHex) },
                new (string, int, string?)[] { ("Level 99 · NG+12", 20, T.GoodHex), ("   44/44 circuits cleared", 16, T.TextDimHex) },
                new (string, int, string?)[] { ("99,999 cards (12,345 different) · 9,999 packs opened", 16, T.TextDimHex) },
            };
            FitWallet();
            _dp.GetComponent<TabularDigits>()?.PrepareNow();
            _dp.SetVerticesDirty();
            Canvas.ForceUpdateCanvases();
            // As drawn (tabular digits included): the ink's width from the text's mesh.
            return (_dp.fontSize, _dp.GetComponent<TabularDigits>() is TabularDigits drawn ? drawn.DebugWidth : _dp.preferredWidth, dp.sizeDelta.x);
        }

        /// <summary>The wallet block's lines, each a run of (text, size, color or null for the block's gold).</summary>
        private List<(string text, int size, string? color)[]> _wallet = new List<(string, int, string?)[]>();

        /// <summary>
        /// Writes the wallet block at the largest scale (up to its design sizes) at which every line fits its width and the
        /// header's height: Unity's best fit can't shrink the &lt;size&gt; runs, so long values or a full row of buttons
        /// used to wrap it ("4 / tokens" at 1280x720). Lines never wrap; they shrink.
        /// </summary>
        private void FitWallet()
        {
            if (_wallet.Count == 0) return;
            var settings = _dp.GetGenerationSettings(Vector2.zero);
            settings.richText = false;
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            var generator = new TextGenerator();
            float Width((string text, int size, string? color) run)
            {
                settings.fontSize = run.size;
                // As drawn: the wallet has tabular digits (TabularDigits), each as wide as the widest digit.
                return generator.GetPreferredWidth(TabularDigits.AsDrawn(run.text, _dp.font), settings) / _dp.pixelsPerUnit;
            }
            float widest = _wallet.Max(line => line.Sum(Width));
            float tall = _wallet.Sum(line => line.Max(r => r.size)) * 1.2f;
            float room = _dp.rectTransform.sizeDelta.x * 0.97f;
            float scale = Mathf.Min(1f, room / Mathf.Max(1f, widest), (_dp.rectTransform.sizeDelta.y - 4) / tall);
            // Never under the type scale's floor: a line that can't fit there runs past the box (the check would say so).
            int Size(int size) => Mathf.Max(UiTheme.Floor, Mathf.FloorToInt(size * scale));
            int baseSize = Size(UiTheme.Size(TextRole.Heading));
            _dp.fontSize = baseSize;
            _dp.text = string.Join("\n", _wallet.Select(line => string.Concat(line.Where(r => r.text.Length > 0).Select(r =>
                r.color == null && Size(r.size) == baseSize ? r.text
                : r.color == null ? $"<size={Size(r.size)}>{r.text}</size>"
                : $"<color={r.color}><size={Size(r.size)}>{r.text}</size></color>"))));
        }

        // ---- Layout ----------------------------------------------------------------------------------

        private void Build()
        {
            var T = UiTheme.Current;
            _builtTheme = T;
            _root = Ui.Overlay(transform, "Campaign", 12);
            Ui.Image(_root, T.Base);
            _headerBar = Ui.Box(_root, 0, 0, 1920, 90); // (the header's zone's area: CampaignScreen.Pad)
            Ui.TopBar(_headerBar, T.Deep);
            Typography.Strong(Ui.Text(Ui.Box(_root, 40, 0, 400, 90), "CAMPAIGN", TextRole.Title, T.Sign, TextAnchor.MiddleLeft));
            _dp = Ui.Text(Ui.Box(_root, 280, 0, 484, 90), "", TextRole.Heading, T.Gold, TextAnchor.MiddleLeft);
            _dp.supportRichText = true;
            Typography.Counter(_dp);
            // FitWallet sizes it: it never wraps (a wrapped line broke as "Level 43 · NG+1  4 / tokens").
            _dp.horizontalOverflow = HorizontalWrapMode.Overflow;
            _dp.verticalOverflow = VerticalWrapMode.Overflow;
            // The wallet line opens Gus's Scorebook: a clear button over its box, the bar's hover, first in the arrows' order.
            _walletButton = Ui.Box(_root, 280, 0, 484, 90);
            _walletButton.name = "WalletButton";
            Ui.Clickable(_walletButton, () => { if (_state.Profile != null) ScorebookClicked?.Invoke(); }, style: HoverStyle.Button);
            Ui.Focusable(_walletButton);
            _walletTip = _walletButton.gameObject.AddComponent<TipOnHover>();
            _walletTip.Title = "Your scorebook";
            _walletTip.Body = "Gus's record of every duel you've played.";
            var guests = Ui.BoxButton(_root, 772, 22, 100, 46, "Guests", () => { if (_state.Profile != null) GuestsClicked?.Invoke(); }, TextRole.Label);
            var lessons = Ui.BoxButton(_root, 916, 22, 124, 46, "Lessons", () => { if (_state.Profile != null) LessonsClicked?.Invoke(); }, TextRole.Label);
            _lessonsLabel = lessons.GetComponentInChildren<Text>();
            _lessonsLabel.supportRichText = true;
            // Gus's bounty board (the header packs the buttons, so its place is only its order).
            var bounties = Ui.BoxButton(_root, 916, 22, 176, 46, "Bounties", ShowBounties, TextRole.Label);
            _bountiesLabel = bounties.GetComponentInChildren<Text>();
            _bountiesLabel.supportRichText = true;
            _bountiesButton = bounties.gameObject;
            var recipes = Ui.BoxButton(_root, 1090, 22, 152, 46, "Recipe Book", () => { if (_state.Profile != null) RecipesClicked?.Invoke(); }, TextRole.Label);
            _recipesLabel = recipes.GetComponentInChildren<Text>();
            _recipesLabel.supportRichText = true;
            _recipesButton = recipes.gameObject;
            // The Album, between the Recipe Book and the Locker (owner decision 16: New game moved into the Menu to make room).
            var album = Ui.BoxButton(_root, 1150, 22, 120, 46, "Album", () => { if (_state.Profile != null) AlbumClicked?.Invoke(); }, TextRole.Label);
            album.name = "AlbumButton";
            _albumLabel = album.GetComponentInChildren<Text>();
            _albumLabel.supportRichText = true;
            _albumButton = album.gameObject;
            // The stamp mark (ALBUM-NEXT-UI 12, C2): a 12 px ink pip in Gus red at the button's top right, tooltip "A stamp waits".
            var mark = Ui.Rect("StampMark", album.transform);
            mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(1, 1);
            mark.sizeDelta = new Vector2(12, 12);
            mark.anchoredPosition = new Vector2(-4, -4);
            var pip = Ui.Image(mark, Ui.Hex("#D9433F").WithAlpha(0.9f));
            pip.sprite = AlbumMaterials.Disc;
            pip.raycastTarget = false;
            album.gameObject.AddComponent<StampMarkTip>().Shown = () => _albumMark != null && _albumMark.activeSelf;
            _albumMark = mark.gameObject;
            _albumMark.SetActive(false);
            var locker = Ui.BoxButton(_root, 1150, 22, 112, 46, "Locker", ShowLocker, TextRole.Label);
            _lockerLabel = locker.GetComponentInChildren<Text>();
            _lockerLabel.supportRichText = true;
            _lockerButton = locker.gameObject;
            var shop = Ui.BoxButton(_root, 1290, 22, 132, 46, "Card Shop", () => { if (_state.Profile != null) ShopClicked?.Invoke(); }, TextRole.Label);
            // The Card Trader, after the Card Shop (JAK-9, REWARDS-UI 4): "Trader (n)" with n tokens to spend; T opens it too.
            var trader = Ui.BoxButton(_root, 1290, 22, 124, 46, "Trader", () => { if (_state.Profile != null) TraderClicked?.Invoke(); }, TextRole.Label);
            trader.name = "TraderButton";
            _traderLabel = trader.GetComponentInChildren<Text>();
            _traderLabel.supportRichText = true;
            _traderButton = trader.gameObject;
            trader.gameObject.AddComponent<TraderTip>();
            // New game lives in the Menu's Campaign item now (owner decision 16): OpenNewGame shows its confirm here.
            _nav = new[] { guests, lessons, bounties, recipes, album, locker, shop, trader }.Select(b => (RectTransform)b.transform).ToArray();
            _menuButton = (RectTransform)Ui.BoxButton(_root, MenuX, 22, 120, 46, "Menu", () => { Close(); MenuClicked?.Invoke(); }, TextRole.Label).transform;
            // The status line (short of the day strip's chip and Close up while they show: ShowDayStrip).
            _status = Ui.Text(Ui.Box(_root, 40, 1018, 1840, 50), "", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            _status.supportRichText = true;
            BuildDayStrip();

            _main = Ui.Stretched("Main", _root, Vector2.zero, Vector2.one);
            _mapTitle = Ui.Text(Ui.Box(_main, 40, 104, 800, 30), CircuitsTitle, TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            _mapTitle.supportRichText = true;
            BuildDistricts();

            // A scrolling list: more circuits than fit on screen.
            var viewport = Ui.Box(_main, 40, 138, 800, 868);
            Ui.Image(viewport, T.Scrim.WithAlpha(0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _circuitList = Ui.Rect("Circuits", viewport);
            _circuitList.anchorMin = new Vector2(0, 1);
            _circuitList.anchorMax = new Vector2(1, 1);
            _circuitList.pivot = new Vector2(0.5f, 1);
            _circuitList.sizeDelta = Vector2.zero;
            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _circuitList;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40;
            // The painted map keeps its own navy: on black, a line round it makes it read as a picture in a frame.
            if (T.PanelEdge.a > 0)
            {
                var frame = Ui.Box(_main, 39, 137, 802, 870).gameObject.AddComponent<FrameGraphic>();
                frame.name = "MapFrame";
                frame.color = T.PanelEdge;
                frame.raycastTarget = false;
            }

            _detail = Ui.Box(_main, 880, 104, 1000, 902);
            Ui.Pane(_detail, T.Panel);
            PadZones(); // the controller's Highlight style (CampaignScreen.Pad)

            BuildStarters();
        }

        private void BuildStarters()
        {
            var T = UiTheme.Current;
            _starters = Ui.Stretched("Starters", _root, Vector2.zero, Vector2.one);
            Typography.Strong(Ui.Text(Ui.Box(_starters, 0, 130, 1920, 60), "Choose your starter deck", TextRole.Title, T.Text));
            Ui.Text(Ui.Box(_starters, 0, 192, 1920, 34), "You can build new decks from your collection at any time.", TextRole.Body, T.TextMuted);
            BuildOptions();
            var starters = CampaignState.Starters;
            // The tiles share the width: three at 540 wide, four at 420.
            const float gap = 30;
            float width = Math.Min(540, (1920 - 150 - gap * (starters.Length - 1)) / starters.Length);
            float left = (1920 - starters.Length * width - (starters.Length - 1) * gap) / 2;
            float card = width >= 540 ? 150 : 128, spread = width >= 540 ? 170 : 128;
            for (int i = 0; i < starters.Length; i++)
            {
                var starter = starters[i];
                var x = left + i * (width + gap);
                var tile = Ui.Box(_starters, x, 260, width, 700);
                Ui.Image(tile, T.RowB);
                for (int c = 0; c < starter.Showcase.Length; c++)
                {
                    var info = _cards.Get(starter.Showcase[c]);
                    var shown = new FieldCard
                    {
                        Code = starter.Showcase[c], Type = info?.Type ?? 0, Level = info?.Level ?? 0, Attack = info?.Attack ?? 0,
                        Defense = info?.Defense ?? 0, Position = 0x1,
                    };
                    var view = CardView.Create(tile, new Vector2(-spread + c * spread, 150), new Vector2(card, card * 1.46f), shown, info, 0, true, null, offField: true);
                    view.transform.localRotation = Quaternion.Euler(0, 0, (c - 1) * -6);
                }
                if (starter.Badge.Length > 0)
                {
                    var ribbon = Ui.Box(tile, 0, 0, width, 40);
                    Ui.Image(ribbon, T.Highlight);
                    Typography.Strong(Ui.Text(ribbon, starter.Badge.ToUpperInvariant(), TextRole.Body, T.OnAccent));
                }
                if (starter.Tag.Length > 0)
                    Typography.Italic(Ui.Text(Ui.Box(tile, 20, 356, width - 40, 34), starter.Tag, TextRole.Small, T.TextQuiet));
                Typography.Strong(Ui.Text(Ui.Box(tile, 20, 400, width - 40, 50), starter.Title, TextRole.Title, T.Text));
                Ui.Text(Ui.Box(tile, 30, 460, width - 60, 130), starter.Blurb, TextRole.Body, T.TextSoft, TextAnchor.UpperCenter);
                var pick = starter;
                Ui.BoxButton(tile, (width - 360) / 2, 600, 360, 64, "Start with this deck", () => StartWith(pick), TextRole.Label);
            }
        }

        private void StartWith(StarterDeck pick)
        {
            _state.Start(pick, _eraLimited);
            Open($"Welcome to the circuit! Your {pick.Title} deck is ready, and you have {Profile.StartingDp:N0} DP for packs.");
            CampaignStarted?.Invoke();
        }

        /// <summary>For automated play: the starter tile's "Start with this deck", with the era option as it stands.</summary>
        public void DebugStartWith(StarterDeck pick) => StartWith(pick);

        /// <summary>For automated play: a match's Duel button. Null when the duel starts, else what the screen said.</summary>
        public string? DebugTryDuel(int circuit, int match)
        {
            _status.text = "";
            TryDuel(circuit, match);
            return IsOpen ? _status.text : null;
        }

        // ---- The Champion's Circuit (JAK-31): its caption, and what -championscheck reads ----------------------------

        /// <summary>The gold caption under a circuit's name in a champion lap.</summary>
        private const string ChampionsCaption = "Champion's Circuit: every duelist brings a stronger deck.";

        /// <summary>For checks: a circuit or Tag Cup row as last drawn (tags out of the pay line).</summary>
        public sealed class DebugRow
        {
            public string Title = "", DeckLine = "", Quote = "", Pay = "", Deck = "";
            public int Stars;
        }

        /// <summary>For checks: the rows of the circuit (or Tag Cup) shown last, top first.</summary>
        public List<DebugRow> DebugRows { get; } = new List<DebugRow>();
        /// <summary>For checks: the circuit panel's caption ("" outside a champion lap), prize line and ban list line as drawn last.</summary>
        public string DebugCaption { get; private set; } = "";
        public string DebugPrizeLine { get; private set; } = "";
        public string DebugBanLine { get; private set; } = "";
        /// <summary>For checks: the Tag Cup panel's bond line and partner deck as drawn last.</summary>
        public string DebugBondLine { get; private set; } = "";
        public string DebugPartnerDeck { get; private set; } = "";
        /// <summary>For checks: whether the Tag Cup panel offered "Edit deck" for the partner's deck, as drawn last.</summary>
        public bool DebugPartnerEditable { get; private set; }
        private readonly List<List<(string, string)>> _rowScouts = new List<List<(string, string)>>();

        /// <summary>For checks: the Scout button of row <paramref name="row"/> of the panel shown.</summary>
        public void DebugScout(int row)
        {
            if (row >= 0 && row < _rowScouts.Count) ScoutClicked?.Invoke(_rowScouts[row]);
        }

        // ---- New game: start over, or New Game+ ------------------------------------------------------------

        private RectTransform? _newGame;
        private RectTransform? _locker;
        // The Locker's tab (the one last opened; Posters when a save hasn't it) and its note line (what a click just did).
        private const int LockerPosters = 0, LockerMats = 1, LockerTitles = 2, LockerBacks = 3;
        private int _lockerTab;
        private Text? _lockerNote;
        private Text _lockerLabel = null!;
        private GameObject _lockerButton = null!;
        private string? _armed; // the choice clicked once, waiting for the confirming second click

        private const string StartOverHelp =
            "<b>Start over.</b> A brand-new campaign: pick a starter deck again, with a fresh collection, 1,000 DP, level 1 and no "
            + "tokens. Your current save is kept as a backup file in mods/save, and your campaign decks stay in mods/decks.";
        private const string NewGamePlusHelp =
            "<b>New Game+.</b> The circuits start over from the first one (and the shop's era with them), but you keep everything "
            + "you've earned: every card, your decks, DP, level and Card Tokens. Each cycle is counted (NG+1, NG+2...).";
        /// <summary>Without the champion mark: today's help and how New Game+ becomes the Champion's Circuit (JAK-31).</summary>
        private const string NewGamePlusGateHelp = " Clear the Tier 0 Gauntlet first to make it the Champion's Circuit.";
        /// <summary>With the champion mark (the Gauntlet cleared once in this save): the Champion's Circuit (JAK-31).</summary>
        private const string ChampionsCircuitHelp =
            "<b>The Champion's Circuit.</b> The circuits start over, and every duelist brings one of the strongest decks in the game. "
            + "You keep every card, deck, DP, level and token. Prizes you've won don't pay again; first wins pay a champion's bonus.";

        /// <summary>New Game+'s help on the New game confirm: the Champion's Circuit once the save holds the champion mark.</summary>
        private string NewGamePlusHelpText() =>
            _state.Profile?.Unlocks.Contains(Circuits.ChampionKey) == true ? ChampionsCircuitHelp : NewGamePlusHelp + NewGamePlusGateHelp;

        /// <summary>
        /// For checks: a choice of the open New game confirm highlighted (its own hover action, as the pointer or the keyboard's
        /// focus runs it), and the help text the confirm shows then; null when the confirm or the choice isn't there.
        /// </summary>
        public string? DebugHighlightNewGame(string label)
        {
            if (_newGame == null || _newGameHelp == null || !_newGameHovers.TryGetValue(label, out var hover)) return null;
            hover();
            return _newGameHelp.text;
        }

        private Text? _newGameHelp;
        private readonly Dictionary<string, Action> _newGameHovers = new Dictionary<string, Action>();

        /// <summary>The Menu's New game: this screen's New game confirm (New Game+ or Start over), unchanged.</summary>
        public void OpenNewGame() => ShowNewGame();

        /// <summary>For checks: the New game confirm is up.</summary>
        public bool DebugNewGameOpen => _newGame != null;

        /// <summary>For checks: closes the New game confirm (as Cancel).</summary>
        public void DebugCancelNewGame() => CloseNewGame();

        /// <summary>For checks: the New game confirm's help text as shown now ("" when it isn't up).</summary>
        public string DebugNewGameHelp => _newGame != null && _newGameHelp != null ? _newGameHelp.text : "";

        /// <summary>For checks: the Album button's label and whether it shows.</summary>
        public (bool shown, string label) DebugAlbumButton => (_albumButton.activeInHierarchy, _albumLabel.text);

        /// <summary>The Album button's stamp mark from the save now (a stamp recorded on a screen over this one, or by PayOwed).</summary>
        private void RefreshStampMark()
        {
            if (_albumMark != null) _albumMark.SetActive(_state.Profile != null && (AlbumStampWaiting?.Invoke() ?? 0) > 0);
        }
        /// <summary>For checks: whether the Album button shows its stamp mark.</summary>
        public bool DebugAlbumStampMark => _albumMark != null && _albumMark.activeInHierarchy;

        /// <summary>The Album button's tooltip while its stamp mark shows: "A stamp waits" (LINES 2.3, bar.stamp-mark).</summary>
        private sealed class StampMarkTip : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            public Func<bool>? Shown;

            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e)
            {
                if (Shown?.Invoke() == true) TermTooltip.Show(this, "Album", "A stamp waits", e.position, e.enterEventCamera);
            }

            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => TermTooltip.Hide();
            private void OnDisable() => TermTooltip.Hide();
        }

        /// <summary>For checks: the header buttons' labels, left to right as packed.</summary>
        public List<string> DebugNavLabels => _nav.Where(n => n.gameObject.activeSelf).OrderBy(n => n.anchoredPosition.x).Select(n => n.GetComponentInChildren<Text>().text).ToList();

        // B opens the Album and T the Card Trader from the campaign screen (no other letter keys are used here), each when
        // nothing covers its button and no text field has the keyboard.
        private void Update()
        {
            CalendarUpdate(); // the day note's dismissal and the Road's cost lines (the week at Gus's, below)
            if (RoadKeys()) return; // Kit's bus's screen is up (CampaignScreen.Road)
            if (CapsuleKeys()) return; // Gus's back room's screen is up (CampaignScreen.Capsule)
            if (!IsOpen || _state.Profile == null || _newGame != null || _locker != null || ArrowNav.TypingSomewhere()) return;
            if (Picker.AnyOpen) return; // the deck Picker takes every key ("b" and "t" go to its search)
#if ENABLE_INPUT_SYSTEM
            bool b = false, t = false;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled)
                {
                    b |= k.bKey.wasPressedThisFrame;
                    t |= k.tKey.wasPressedThisFrame;
                }
#else
            bool b = Input.GetKeyDown(KeyCode.B), t = Input.GetKeyDown(KeyCode.T);
#endif
            if (b && _albumButton != null && _albumButton.activeInHierarchy && ArrowNav.InFront(_root, (RectTransform)_albumButton.transform)) AlbumClicked?.Invoke();
            else if (t && _traderButton != null && _traderButton.activeInHierarchy && ArrowNav.InFront(_root, (RectTransform)_traderButton.transform)) TraderClicked?.Invoke();
        }

        /// <summary>Where the header's Menu button starts (the row of buttons packs toward it).</summary>
        private const float MenuX = 1760;

        /// <summary>"Trader" with no tokens, "Trader (n)" with n to spend (the bar's count style).</summary>
        private void TraderLabel(Profile profile)
        {
            if (_traderLabel == null) return;
            var T = UiTheme.Current;
            _traderLabel.text = profile.Tokens > 0 ? $"Trader <color={T.GoodHex}>({profile.Tokens})</color>" : "Trader";
        }

        /// <summary>For checks: the Trader button's label (rich text) and whether it shows.</summary>
        public (bool shown, string label) DebugTraderButton => (_traderButton.activeInHierarchy, _traderLabel.text);

        /// <summary>For checks: the wallet's first line as drawn (tags out).</summary>
        public string DebugWalletFirstLine => System.Text.RegularExpressions.Regex.Replace(_dp.text.Split('\n')[0], "<.*?>", "");

        /// <summary>For checks: the wallet's line <paramref name="n"/> as drawn (tags out; "" past the last).</summary>
        public string DebugWalletLine(int n) =>
            _dp.text.Split('\n') is var lines && n < lines.Length ? System.Text.RegularExpressions.Regex.Replace(lines[n], "<.*?>", "") : "";

        /// <summary>
        /// For checks (REWARDS-UI 4, B1): each header button with the widest label it can show ("Lessons (3)", "Trader (12)"...),
        /// its width and that label's width as drawn. Open() puts the real labels back.
        /// </summary>
        public List<(string label, float width, float text)> DebugNavFit()
        {
            var widest = new Dictionary<string, string>
            {
                ["Guests"] = "Guests", ["Lessons"] = "Lessons (3)", ["Bounties"] = "Bounties (2 open)", ["Recipe Book"] = "Recipe Book (2)",
                ["Album"] = "Album (12)", ["Locker"] = "Locker (1)", ["Card Shop"] = "Card Shop", ["Trader"] = "Trader (12)",
            };
            var fits = new List<(string, float, float)>();
            foreach (var rt in _nav)
            {
                var text = rt.GetComponentInChildren<Text>();
                var plain = System.Text.RegularExpressions.Regex.Replace(text.text, "<.*?>", "");
                var key = widest.Keys.FirstOrDefault(k => plain.StartsWith(k)) ?? plain;
                var label = widest.TryGetValue(key, out var w) ? w : plain;
                fits.Add((label, rt.sizeDelta.x, Ui.LineWidth(label, text.font, text.fontSize)));
            }
            return fits;
        }

        /// <summary>The Trader button's tooltip (REWARDS-UI 4).</summary>
        private sealed class TraderTip : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => TermTooltip.Show(this, "Card Trader", "trade Card Tokens for any card", e.position, e.enterEventCamera);
            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => TermTooltip.Hide();
            private void OnDisable() => TermTooltip.Hide();
        }

        private void ShowNewGame()
        {
            var T = UiTheme.Current;
            if (_state.Profile == null) return;
            _armed = null;
            if (_newGame != null) Destroy(_newGame.gameObject);
            _newGame = Ui.Stretched("NewGame", _root, Vector2.zero, Vector2.one);
            Ui.Image(_newGame, T.Scrim.WithAlpha(0.75f));
            var panel = Ui.Box(_newGame, 560, 300, 800, 480);
            Ui.Pane(panel, T.Panel);
            Typography.Strong(Ui.Text(Ui.Box(panel, 0, 20, 800, 50), "New game", TextRole.Title, T.Text));
            var help = Ui.Text(Ui.Box(panel, 40, 300, 720, 110), "Highlight an option to see what it does.", TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            help.supportRichText = true;
            _newGameHelp = help;
            _newGameHovers.Clear();
            GameObject? first = null;
            _newGameFirst = null;
            void Choice(float y, string label, string text, Action act)
            {
                var rt = Ui.Box(panel, 100, y, 600, 70);
                Ui.Image(rt, T.Button);
                var t = Ui.Text(rt, label, TextRole.Heading, T.Text);
                Action showHelp = () => help.text = text;
                _newGameHovers[label] = showHelp;
                // Its help shows on hover and on the keyboard's focus too (Ui.Focusable: arrows reach it, Enter clicks it).
                Ui.Clickable(rt, () =>
                {
                    if (_armed != label) { _armed = label; t.text = $"{label}: click again to confirm"; help.text = text; return; }
                    CloseNewGame(back: false);
                    act();
                }, hover: showHelp, style: HoverStyle.Button);
                Ui.Focusable(rt);
                // Opened from the keyboard: the focus starts on the first choice, so its help shows without a mouse.
                if (first == null) { first = rt.gameObject; _newGameFirst = rt; }
            }
            Choice(90, "New Game+", NewGamePlusHelpText(), () =>
            {
                _state.NewGamePlus();
                Open($"New Game+ {_state.Profile!.Cycle}: the circuits start over, and you keep your cards, DP, level and tokens.");
                NewGamePlusStarted?.Invoke();
            });
            Choice(180, "Start over", StartOverHelp, () =>
            {
                _state.StartOver();
                Open();
            });
            Ui.BoxButton(panel, 300, 420, 200, 44, "Cancel", () => CloseNewGame(), TextRole.Label);
            if (!InputMode.Pointer && first != null) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(first);
            // The Highlight style (C4c): the panel is a zone of the hub's; the frame goes to New Game+ (opened from the menu, the
            // hub's remembered item would win otherwise).
            PadZones();
            PadFocusSoon(_newGameFirst);
        }

        /// <summary>The New game confirm closed (Cancel, B, a choice made); the frame back on the Menu button that led to it.</summary>
        private void CloseNewGame(bool back = true)
        {
            if (_newGame != null) Destroy(_newGame.gameObject);
            _newGame = null;
            PadZones();
            if (back) PadReturn(_menuButton);
        }

        // ---- The Locker: the poster on your plate -----------------------------------------------------------------

        /// <summary>
        /// The Locker: the emblem and every poster, earned ones to pick and locked ones with how to earn them. Opening it
        /// marks the posters you've earned as seen (the header's count).
        /// </summary>
        private void ShowLocker()
        {
            if (_state.Profile == null) return;
            // The Highlight style (C4c): a redraw on the same tab keeps where its grid was scrolled, a fresh open shows what's on
            // your plate; both only while the pad drives (the mouse's Locker is as it was).
            bool redraw = _locker != null;
            var tab0 = _lockerDrawnTab;
            float keep = redraw && PadDriving && DebugPadMutant != "m:keepscroll" ? LockerScroll() : -1;
            ShowLockerBody();
            PadLockerScroll(redraw && tab0 == _lockerDrawnTab ? keep : -1, fresh: !redraw);
            PadZones();
        }

        private void ShowLockerBody()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile;
            if (profile == null) return;
            if (_locker != null) Destroy(_locker.gameObject);
            _lockerChosen = null;
            _locker = Ui.Stretched("Locker", _root, Vector2.zero, Vector2.one);
            Ui.Image(_locker, T.Scrim.WithAlpha(0.88f));
            var panel = Ui.Box(_locker, 300, 130, 1320, 820);
            Ui.Pane(panel, T.Panel);
            Typography.Strong(Ui.Text(Ui.Box(panel, 40, 18, 600, 50), "Locker", TextRole.Title, T.Text, TextAnchor.MiddleLeft));
            // Tabs once there's more than the posters: the poster on your plate, the mat on your side (the Library open), your title (one
            // owned, from Gus's Scorebook: CAREER-SPEC 9.5), your cards' back and your mat's tint
            // (one owned: the Road's, or a secret's, which nothing names before).
            var tabs = new List<(string label, int tab)> { ("Posters", LockerPosters) };
            if (profile.LibraryOpen) tabs.Add(("Mats", LockerMats));
            if (_state.Career.TitlesOwned(profile).Count > 0) tabs.Add(("Titles", LockerTitles));
            if (LockerBackItems(profile).Count > 0 || LockerTintItems(profile).Count > 0 || CampaignState.SecretsMutant("backtab")) tabs.Add(("Backs", LockerBacks));
            if (!tabs.Any(t => t.tab == _lockerTab)) _lockerTab = LockerPosters;
            _lockerDrawnTab = _lockerTab;
            bool titles = _lockerTab == LockerTitles, mats = _lockerTab == LockerMats, backs = _lockerTab == LockerBacks;
            _lockerNote = Ui.Text(Ui.Box(panel, 40, 66, 1240, 30), titles
                    ? "A title from Gus's Scorebook, by your name on your plate in a one-on-one duel."
                    : backs ? LockerTintItems(profile).Count > 0 ? "Card backs for your deck, and tints for your half of the mat." : "A card back for your deck."
                    : mats
                    ? $"The mat on your half of the duel board; your opponent brings their own. A cleared Library cup sells its era's mat: {Cosmetics.MatPrice:N0} DP."
                    : "Your plate shows this in a duel, where your opponent has a portrait. Clearing a band pins a new poster.", TextRole.Small,
                T.TextSoft, TextAnchor.MiddleLeft);
            _lockerNote.supportRichText = true;
            Ui.BoxButton(panel, 1140, 24, 140, 44, "Close", CloseLocker, TextRole.Label);
            DebugLockerTabs.Clear();
            DebugLockerTabs.AddRange(tabs.Select(t => t.label));
            if (tabs.Count > 1)
                for (int i = 0; i < tabs.Count; i++)
                {
                    var (label, tab) = tabs[i];
                    Ui.BoxButton(panel, 1110 - tabs.Count * 170 - (tabs.Count - 1) * 10 + i * 180, 24, 170, 44, label, () => { _lockerTab = tab; ShowLocker(); }, TextRole.Label)
                        .targetGraphic.color = tab == _lockerTab ? T.TabOn : T.Button;
                }
            _lockerTitleRows.Clear();
            if (titles)
            {
                TitleGrid(panel, profile);
                return;
            }
            _lockerBackRows.Clear();
            _lockerTintRows.Clear();
            if (backs)
            {
                BackGrid(panel, profile);
                return;
            }
            if (mats)
            {
                MatGrid(panel, profile);
                return;
            }

            var current = Posters.Current(_state.Circuits, profile);
            var options = new List<Poster?> { null };
            // The posters (No Limits' only once the wall has opened: Posters.Shown), then a poster for each shop set you've completed.
            // (A check may stage the posters shown instead: DebugLockerPosters.)
            if (DebugLockerPosters != null) options = DebugLockerPosters.Select(p => (Poster?)p).ToList();
            else options.AddRange(Posters.AllFor(profile).Where(p => Posters.Shown(p, profile)));
            _lockerIds.Clear();
            _lockerIds.AddRange(options.Select(o => o?.Id ?? Posters.Emblem));
            // Two rows fit the panel (the emblem and nine posters); more scroll.
            RectTransform grid = panel;
            float ox = 40, oy = 110;
            if (options.Count > 10)
            {
                var viewport = Ui.Box(panel, 30, 100, 1270, 712);
                Ui.Image(viewport, T.Scrim.WithAlpha(0.001f));
                viewport.gameObject.AddComponent<RectMask2D>();
                grid = Ui.Rect("Posters", viewport);
                grid.anchorMin = new Vector2(0, 1);
                grid.anchorMax = new Vector2(1, 1);
                grid.pivot = new Vector2(0.5f, 1);
                grid.sizeDelta = new Vector2(0, 20 + (options.Count + 4) / 5 * 352);
                var scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.content = grid;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 40;
                ox = 10;
                oy = 10;
            }
            // JAK-194: the titles shown together, so a long one cut in the middle never reads like another's.
            // (One list each, made once per build: MiddleCut keeps its results per list.)
            var lockerTitles = options.Where(o => o != null).Select(o => o!.Title).ToList();
            var lockerBands = PosterView.BandTitles(options.Where(o => o != null).Select(o => o!));
            var lockedNames = DebugLockNameLine ? lockerTitles.Select(t => $"{t} (locked)").ToList() : lockerTitles;
            DebugLockerTiles.Clear();
            for (int i = 0; i < options.Count; i++)
            {
                var poster = options[i];
                bool unlocked = poster == null || Posters.IsUnlocked(poster, _state.Circuits, profile);
                bool chosen = poster == current || (poster != null && current != null && poster.Id == current.Id);
                bool fresh = poster != null && unlocked && poster != Posters.All[0] && !profile.Seen.Contains(Posters.SeenKey(poster));
                // Five to a row.
                float tx = ox + (i % 5) * 250, ty = oy + (i / 5) * 352;
                if (chosen) Ui.Image(Ui.Box(grid, tx - 4, ty - 4, 244, 344), T.Highlight).raycastTarget = false;
                var tile = Ui.Box(grid, tx, ty, 236, 336);
                Ui.Image(tile, chosen ? T.GoldWash : T.Inset);
                if (chosen) _lockerChosen = tile; // (the Highlight style's start: what's on your plate)
                // JAK-191: the poster a little smaller (0.6, was 0.68) with its tagline under it on the tile at the floor, not on the
                // paper, where it drew at 9 at 1080; the title band keeps the floor as drawn (PosterView's scale).
                bool oldTile = DebugOldLockerTile;
                float posterScale = oldTile ? 0.68f : LockerPosterScale;
                var art = Ui.Placed("Art", tile, new Vector2(0, oldTile ? 30 : 60), new Vector2(240, 320));
                art.localScale = Vector3.one * posterScale;
                if (poster == null) EmblemTile(art);
                else if (oldTile) PosterView.Create(art, poster, Vector2.zero);
                else PosterView.Create(art, poster, Vector2.zero, tagline: false, scale: posterScale, siblings: lockerBands);
                if (!unlocked) art.gameObject.AddComponent<CanvasGroup>().alpha = 0.22f;
                string name = poster == null ? "The emblem" : poster.Title;
                // JAK-194: a locked poster says so on its status line (the dimmed poster shows it too), not in its name line.
                bool lockName = DebugLockNameLine;
                string line = chosen ? $"<color={T.GoldHex}>On your plate</color>"
                    : !unlocked ? $"<color={T.TextDimHex}>{(lockName ? "" : "Locked: ")}{poster!.Unlock}</color>"
                    : fresh ? $"<color={T.GoodHex}>New · click to hang it</color>"
                    : $"<color={T.TextDimHex}>Click to hang it</color>";
                var label = Ui.Text(oldTile ? Ui.Box(tile, 8, 262, 220, 30) : Ui.Box(tile, 8, 210, 220, 30), unlocked || !lockName ? name : $"{name} (locked)", TextRole.Body, T.Text);
                label.gameObject.name = "PosterName";
                Typography.Strong(label);
                // A long name shrinks to the floor, then is cut in the middle (JAK-194), told apart from the names beside it.
                if (!oldTile) MiddleCut.OneLine(label, UiTheme.Floor, lockedNames);
                if (!oldTile && poster != null && poster.Tagline.Length > 0)
                {
                    // Two lines at most: the longest tagline in the data takes two at 220 (the check pages through every poster).
                    var tag = Ui.Text(Ui.Box(tile, 8, 240, 220, 44), poster.Tagline, TextRole.Caption, T.TextSoft);
                    tag.gameObject.name = "Tagline";
                    Typography.Italic(tag);
                }
                var status = Ui.Text(oldTile ? Ui.Box(tile, 8, 292, 220, 36) : Ui.Box(tile, 8, 288, 220, 40), line, TextRole.Caption, T.Text);
                status.supportRichText = true;
                status.gameObject.name = "PosterStatus";
                DebugLockerTiles.Add((poster?.Id ?? Posters.Emblem, name, !unlocked, label, status,
                    art.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "Title" && t.transform.parent != null && t.transform.parent.name == "Poster")));
                if (unlocked)
                {
                    var id = poster?.Id ?? Posters.Emblem;
                    Ui.Clickable(tile, () => PickPoster(id), style: HoverStyle.Tile);
                }
            }
            bool marked = false;
            foreach (var p in Posters.Unlocked(_state.Circuits, profile)) marked |= profile.Seen.Add(Posters.SeenKey(p));
            if (marked) _state.Save();
            _lockerLabel.text = "Locker";
        }

        /// <summary>The emblem as the plate draws it: the card back's sparkle in a gold ring, on a soft glow.</summary>
        private static void EmblemTile(RectTransform at)
        {
            void Layer(Texture texture, float size, Color color)
            {
                var image = Ui.Placed("Emblem", at, Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<RawImage>();
                image.texture = texture;
                image.color = color;
                image.raycastTarget = false;
            }
            // theme: kept, the plate's emblem art (as the duel board draws it)
            Layer(BoardFx.Textures.Glow, 300, new Color(1f, 0.79f, 0.25f, 0.18f));
            Layer(BoardFx.Textures.Ring, 200, Ui.Hex("#C8901E"));
            Layer(CardView.Sparkle, 112, Ui.Hex("#FFC940"));
        }

        private void PickPoster(string id)
        {
            var profile = _state.Profile!;
            profile.Poster = id;
            _state.Save();
            ShowLocker();
            var poster = Posters.Find(id, profile);
            _status.text = poster == null ? "Your plate shows the emblem." : $"Your plate shows <b>{poster.Title}</b> in your next duel.";
        }

        /// <summary>
        /// The Locker's Mats tab: the free space mat and the Library's 12 era mats, each a preview of your side. Yours to
        /// pick, a cleared cup's to buy, the rest locked with the cup that sells them.
        /// </summary>
        private void MatGrid(RectTransform panel, Profile profile)
        {
            var T = UiTheme.Current;
            var library = _state.Library;
            for (int i = 0; i <= library.Cups.Count; i++)
            {
                int cup = i - 1;
                var id = cup < 0 ? "" : Cosmetics.MatId(library.Cups[cup]);
                bool owned = cup < 0 || profile.Mats.Contains(id), chosen = profile.Mat == id || (cup < 0 && !profile.Mats.Contains(profile.Mat));
                bool forSale = !owned && library.IsCleared(cup, profile);
                float tx = 40 + (i % 5) * 250, ty = 110 + (i / 5) * 232;
                if (chosen) Ui.Image(Ui.Box(panel, tx - 4, ty - 4, 244, 228), T.Highlight).raycastTarget = false;
                var tile = Ui.Box(panel, tx, ty, 236, 220);
                Ui.Image(tile, chosen ? T.GoldWash : T.Inset);
                if (chosen) _lockerChosen = tile;
                var preview = Ui.Box(tile, 8, 8, 220, 104);
                var image = preview.gameObject.AddComponent<RawImage>();
                image.texture = MatPreview(id);
                image.raycastTarget = false;
                // Locked mats are tinted, not faded, so you can still see what you're working toward.
                if (!owned) image.color = forSale ? new Color(0.85f, 0.85f, 0.85f, 1) : new Color(0.55f, 0.55f, 0.6f, 1);
                if (!owned && !forSale)
                {
                    var chip = Ui.Box(preview, 6, 6, 64, 20);
                    Ui.Image(chip, T.Scrim.WithAlpha(0.6f)).raycastTarget = false;
                    var locked = Ui.Text(chip, "LOCKED", TextRole.Caption, Ui.Hex("#C9CED6")); // theme: kept, no role matches #C9CED6 (LOCKED on a mat preview)
                    Typography.Strong(locked);
                    locked.raycastTarget = false;
                }
                var c = cup < 0 ? null : library.Cups[cup];
                var label = Ui.Text(Ui.Box(tile, 8, 118, 220, 50), c == null ? "Space\n<size=14>Default · free</size>" : $"{c.Era}\n<size=14>{c.Name}</size>", TextRole.Body, T.Text);
                Typography.Strong(label);
                label.supportRichText = true;
                string line = chosen ? $"<color={T.GoldHex}>On your side</color>"
                    : owned ? $"<color={T.GoodHex}>Owned</color> · click to use"
                    : forSale ? $"<color={(profile.Dp >= Cosmetics.MatPrice ? T.GoldHex : T.BadHex)}>{Cosmetics.MatPrice:N0} DP</color> · click to buy"
                    : $"<color={T.TextDimHex}>Clear the {c!.Name}</color>";
                Ui.Text(Ui.Box(tile, 8, 168, 220, 46), line, TextRole.Caption, T.Text).supportRichText = true;
                int pick = cup;
                if (owned || forSale) Ui.Clickable(tile, () => { var note = MatClicked(pick); ShowLocker(); if (_lockerNote != null) _lockerNote.text = note; }, style: HoverStyle.Tile);
            }
        }

        /// <summary>An era mat's tile or the cup panel's Era mat button: buys a cleared cup's mat, or puts an owned one on (cup -1: the space mat). What happened, for the screen.</summary>
        private string MatClicked(int cup)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            var library = _state.Library;
            if (cup < 0) { Cosmetics.PickMat(profile, ""); _state.Save(); return "Your side shows the <b>space mat</b> in your next duel."; }
            var c = library.Cups[cup];
            var id = Cosmetics.MatId(c);
            if (profile.Mats.Contains(id))
            {
                Cosmetics.PickMat(profile, id);
                _state.Save();
                return $"Your side shows the <b>{c.Era} mat</b> in your next duel. Switch mats in the Locker.";
            }
            var why = Cosmetics.MatBlocked(profile, library, cup);
            if (why != null || !Cosmetics.BuyMat(profile, library, cup)) { Sounds.Play("error"); return $"<color={T.BadHex}>Can't buy the {c.Era} mat: {why}.</color>"; }
            Sounds.Play("token");
            _state.Save();
            Refresh();
            return $"<color={T.GoodHex}>Bought the {c.Era} mat for {Cosmetics.MatPrice:N0} DP.</color> It's on your side from your next duel; switch mats in the Locker.";
        }

        private static readonly Dictionary<string, Texture2D?> MatPictures = new Dictionary<string, Texture2D?>();

        /// <summary>A mat's look for a preview: its picture, else its painted signature; "" (or one not painted yet) the space mat.</summary>
        public static Texture MatPreview(string id)
        {
            // A picture is loaded once (the Locker redraws on every click).
            if (id.Length > 0 && !MatPictures.TryGetValue(id, out var picture)) MatPictures[id] = picture = Playmat.LoadCustom(id);
            if (id.Length > 0 && MatPictures[id] is Texture2D loaded) return loaded;
            return id.Length > 0 && Playmat.Signatures.TryGetValue(id, out var era)
                ? Playmat.Painted(era.Theme, 0, era.Motif) : Playmat.Painted(Playmat.SpaceYou, 0, "space");
        }

        // ---- The Locker's Backs tab (JAK-60) ------------------------------------------------------------------------------

        /// <summary>The Backs tab's tiles as last drawn (name, worn), "None" first; for checks.</summary>
        private readonly List<(string text, bool worn)> _lockerBackRows = new List<(string, bool)>();

        /// <summary>The card backs you own, in road.txt's order. Only those: a count or a locked tile would tell of a secret one.</summary>
        private List<Souvenir> LockerBackItems(Profile profile)
        {
            var state = profile.Road;
            if (CampaignState.SecretsMutant("backleak") && state.Souvenirs.Count > 0)
            {
                // (The catalogue leaves out a secret's back you don't own, so the leak is a stand that owns them all.)
                state = new RoadState();
                state.Souvenirs.UnionWith(_state.Career.All.SelectMany(d => d.Pays).SelectMany(g => g).Where(r => r.Kind == "back").Select(r => r.Id));
            }
            return Souvenirs.Catalogue(_state.Road, state).Where(s => s.Kind == "back" && s.Owned).ToList();
        }

        /// <summary>The tab's tint tiles as last drawn (name, worn), "None" first; none without a tint. For checks.</summary>
        private readonly List<(string text, bool worn)> _lockerTintRows = new List<(string, bool)>();

        /// <summary>The mat tints you own, in road.txt's order; only those, as with the backs.</summary>
        private List<Souvenir> LockerTintItems(Profile profile) => CampaignState.SecretsMutant("tinttab") ? new List<Souvenir>()
            : Souvenirs.Catalogue(_state.Road, profile.Road).Where(s => s.Kind == "tint" && s.Owned).ToList();

        /// <summary>
        /// The Backs tab: "None" (the game's own back) first, then every back you own; a click wears it in your duels. Under them, once
        /// you own a tint, the same for your half of the mat: a "None" of its own, then the tints.
        /// </summary>
        private void BackGrid(RectTransform panel, Profile profile)
        {
            var T = UiTheme.Current;
            var items = new List<Souvenir?> { null };
            items.AddRange(LockerBackItems(profile));
            string Worn(string slot, List<Souvenir?> of) => profile.Road.Equipped.TryGetValue(slot, out var on) && of.Any(s => s?.Id == on) ? on : "";
            var tints = new List<Souvenir?>();
            if (LockerTintItems(profile) is { Count: > 0 } owned)
            {
                tints.Add(null);
                tints.AddRange(owned);
            }
            int backLines = (items.Count + 4) / 5, tintLines = (tints.Count + 4) / 5;
            var viewport = Ui.Box(panel, 30, 104, 1270, 700);
            Ui.Image(viewport, T.Scrim.WithAlpha(0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var grid = Ui.Rect("Backs", viewport);
            grid.anchorMin = new Vector2(0, 1);
            grid.anchorMax = new Vector2(1, 1);
            grid.pivot = new Vector2(0.5f, 1);
            grid.sizeDelta = new Vector2(0, 16 + (backLines + tintLines) * 292);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = grid;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            BackTiles(grid, 0, "back", items, Worn("back", items), _lockerBackRows);
            BackTiles(grid, backLines, "tint", tints, Worn("tint", tints), _lockerTintRows);
        }

        /// <summary>One slot's tiles, five a line from <paramref name="line"/> on ("back" or "tint"; null: "None"); a click wears that one.</summary>
        private void BackTiles(RectTransform grid, int line, string slot, List<Souvenir?> items, string worn, List<(string text, bool worn)> rows)
        {
            var T = UiTheme.Current;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                bool chosen = (item?.Id ?? "") == worn;
                float tx = 10 + (i % 5) * 250, ty = 8 + (line + i / 5) * 292;
                if (chosen) Ui.Image(Ui.Box(grid, tx - 4, ty - 4, 244, 284), T.Highlight).raycastTarget = false;
                var tile = Ui.Box(grid, tx, ty, 236, 276);
                tile.name = slot == "back" ? "BackTile" : "TintTile";
                Ui.Image(tile, chosen ? T.GoldWash : T.Inset);
                if (chosen && slot == "back") _lockerChosen = tile;
                // (A back is 200 x 290: 131 x 190 here.)
                if (item != null) RoadArt.Thumb(tile, 8, 14, 220, 190, item, _state.Road, dim: false);
                else if (slot == "back") CardView.DrawBack(Ui.Box(tile, 52.5f, 14, 131, 190)).raycastTarget = false;
                else
                {
                    // The mat a tint's own tile shows under its wash.
                    var mat = Ui.Box(tile, 8, 14, 220, 190).gameObject.AddComponent<RawImage>();
                    mat.texture = MatPreview("");
                    mat.raycastTarget = false;
                }
                var name = Ui.Text(Ui.Box(tile, 8, 210, 220, 30), item?.Name ?? "None", TextRole.Body, T.Text);
                Typography.Strong(name);
                Ui.OneLine(name, UiTheme.Floor);
                if (chosen) Ui.Text(Ui.Box(tile, 8, 242, 220, 26), "Worn", TextRole.Caption, T.Gold);
                rows.Add((name.text, chosen));
                var id = item?.Id;
                Ui.Clickable(tile, () => WearSouvenir(slot, id), style: HoverStyle.Tile);
            }
        }

        /// <summary>A Backs tile clicked: your cards wear that back, or your half of the mat that tint, from your next duel (null: the game's own), saved.</summary>
        private void WearSouvenir(string slot, string? id)
        {
            if (!Souvenirs.Equip(_state.Profile!.Road, _state.Road, slot, id)) return;
            _state.Save();
            ShowLocker();
        }

        /// <summary>For checks: the Locker's tabs as last drawn (one alone draws no tab bar).</summary>
        internal readonly List<string> DebugLockerTabs = new List<string>();
        /// <summary>For checks: the tab drawn (0 Posters, 1 Mats, 2 Titles, 3 Backs).</summary>
        internal int DebugLockerTab => _lockerDrawnTab;

        /// <summary>For checks: the Locker's Backs tab asked for; the tiles it drew (name, worn), none when the tab isn't there.</summary>
        public List<(string text, bool worn)> DebugLockerBacks()
        {
            _lockerTab = LockerBacks;
            ShowLocker();
            return _lockerDrawnTab == LockerBacks ? _lockerBackRows.ToList() : new List<(string, bool)>();
        }

        /// <summary>For checks: the Backs tile with this name, as a click on it does.</summary>
        public void DebugWearBack(string name) => WearSouvenir("back", LockerBackItems(_state.Profile!).FirstOrDefault(s => s.Name == name)?.Id);

        /// <summary>For checks: the tab's tint tiles as last drawn (name, worn); none without a tint.</summary>
        public List<(string text, bool worn)> DebugLockerTints() => _lockerTintRows.ToList();

        /// <summary>For checks: the tint tile with this name, as a click on it does.</summary>
        public void DebugWearTint(string name) => WearSouvenir("tint", LockerTintItems(_state.Profile!).FirstOrDefault(s => s.Name == name)?.Id);
        /// <summary>For checks: the Locker's line as shown.</summary>
        internal string DebugLockerNote => _lockerNote != null ? _lockerNote.text : "";

        // ---- The Locker's Titles tab (Gus's Scorebook, CAREER-SPEC 9.5) -------------------------------------------------

        /// <summary>The Titles tab's cells as last drawn (text, owned), "None" first; for checks.</summary>
        private readonly List<(string text, bool owned)> _lockerTitleRows = new List<(string, bool)>();

        /// <summary>
        /// The Titles tab: "None" first, then the titles you own (click to wear one), then the locked ones with how to earn them
        /// ("Trapsmith III"), two columns of 420 x 56 scrolling; a preview of your plate (your poster or the emblem, "You", the
        /// title) at the right.
        /// </summary>
        private void TitleGrid(RectTransform panel, Profile profile)
        {
            var T = UiTheme.Current;
            var career = _state.Career;
            var owned = career.TitlesOwned(profile).Select(t => t.Id).ToHashSet();
            var worn = career.TitleText(profile) != null ? profile.Career.Title : "";
            var cells = new List<(string id, string text, bool owned)> { ("", "None", true) };
            cells.AddRange(career.Titles.Where(t => owned.Contains(t.Id)).Select(t => (t.Id, t.Text, true)));
            // (A title only a secret gives isn't named before it's yours.)
            var listed = CampaignState.SecretsMutant("title") ? career.Titles : career.TitlesListed(profile);
            cells.AddRange(listed.Where(t => !owned.Contains(t.Id)).Select(t => (t.Id, t.Text, false)));
            var viewport = Ui.Box(panel, 30, 104, 880, 700);
            Ui.Image(viewport, T.Scrim.WithAlpha(0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var grid = Ui.Rect("Titles", viewport);
            grid.anchorMin = new Vector2(0, 1);
            grid.anchorMax = new Vector2(1, 1);
            grid.pivot = new Vector2(0.5f, 1);
            grid.sizeDelta = new Vector2(0, 16 + (cells.Count + 1) / 2 * 64);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = grid;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            for (int i = 0; i < cells.Count; i++)
            {
                var (id, text, has) = cells[i];
                bool chosen = id == worn;
                float tx = 10 + (i % 2) * 430, ty = 8 + (i / 2) * 64;
                if (chosen) Ui.Image(Ui.Box(grid, tx - 3, ty - 3, 426, 62), T.Highlight).raycastTarget = false;
                var cell = Ui.Box(grid, tx, ty, 420, 56);
                Ui.Image(cell, chosen ? T.GoldWash : T.Inset);
                if (chosen && has) _lockerChosen = cell;
                var label = Ui.Text(Ui.Box(cell, 16, 0, has ? 388 : 220, 56), text, TextRole.Subhead, has ? T.Text : T.TextFaint, TextAnchor.MiddleLeft);
                Typography.Strong(label);
                Ui.OneLine(label, UiTheme.Size(TextRole.Small));
                if (!has)
                {
                    var hint = Ui.Text(Ui.Box(cell, 236, 0, 168, 56), _state.TitleHint(id), TextRole.Small, T.TextFaint, TextAnchor.MiddleRight);
                    Ui.OneLine(hint, UiTheme.Floor);
                }
                else if (chosen)
                {
                    var on = Ui.Text(Ui.Box(cell, 236, 0, 168, 56), "On your plate", TextRole.Caption, T.Gold, TextAnchor.MiddleRight);
                    on.raycastTarget = false;
                }
                _lockerTitleRows.Add((has ? text : $"{text} | {_state.TitleHint(id)}", has));
                if (has)
                {
                    var pick = id;
                    Ui.Clickable(cell, () => WearTitle(pick), style: HoverStyle.Tile);
                }
            }
            // The plate as it'll look: your poster (or the emblem), "You", the title under it.
            var preview = Ui.Box(panel, 940, 110, 340, 560);
            Ui.Pane(preview, T.PanelDeep).raycastTarget = false;
            var art = Ui.Placed("Art", preview, new Vector2(0, 90), new Vector2(240, 320));
            art.localScale = Vector3.one * 0.8f;
            // (JAK-191: the scale passed, so the title keeps the floor as drawn and a long one is cut with "…".)
            // (JAK-194: told apart from the Locker's other titles, as its tile is.)
            if ((DebugPreviewPoster ?? Posters.Current(_state.Circuits, profile)) is Poster poster)
                PosterView.Create(art, poster, Vector2.zero, tagline: false, scale: 0.8f, siblings: PosterView.BandTitles(Posters.AllFor(profile).Where(p => Posters.Shown(p, profile))));
            else EmblemTile(art);
            var you = Ui.Text(Ui.Box(preview, 20, 400, 300, 44), "You", TextRole.Heading, T.Text, TextAnchor.MiddleCenter);
            Typography.Strong(you);
            var worn2 = career.TitleText(profile) ?? "";
            var line = Ui.Text(Ui.Box(preview, 60, 446, 220, 26), worn2, TextRole.Caption, T.Gold, TextAnchor.MiddleCenter);
            Typography.Strong(line);
            Ui.OneLine(line, UiTheme.Floor);
            DebugLockerPreview = worn2;
        }

        /// <summary>A Titles cell clicked: that title worn ("" takes it off), saved; the note says what your plate reads now.</summary>
        private void WearTitle(string id)
        {
            var profile = _state.Profile!;
            if (!_state.Career.WearTitle(profile, id.Length == 0 ? null : id)) return;
            _state.Save();
            ShowLocker();
            var text = _state.Career.TitleText(profile);
            if (_lockerNote != null)
                _lockerNote.text = text == null ? "Your plate shows no title from your next duel." : $"Your plate reads <b>{text}</b> from your next duel.";
        }

        /// <summary>For checks: the Locker's Titles tab (false: back to Posters); the cells it drew (text, owned).</summary>
        public List<(string text, bool owned)> DebugLockerTitles(bool on)
        {
            _lockerTab = on ? LockerTitles : LockerPosters;
            ShowLocker();
            return _lockerTitleRows.ToList();
        }

        /// <summary>For checks: a Titles cell clicked ("" for None); the note line after it (tags out).</summary>
        public string DebugWearTitle(string id)
        {
            WearTitle(id);
            return _lockerNote == null ? "" : System.Text.RegularExpressions.Regex.Replace(_lockerNote.text, "<.*?>", "");
        }

        /// <summary>For checks: the Titles tab's preview line as last drawn, and whether the wallet's Scorebook button shows.</summary>
        public string DebugLockerPreview { get; private set; } = "";
        /// <summary>For checks: the wallet's tooltip title.</summary>
        public string DebugWalletTip => _walletTip != null ? _walletTip.Title : "";
        public bool DebugWalletButton => _walletButton != null && _walletButton.gameObject.activeInHierarchy;
        /// <summary>For checks: the wallet line's Scorebook button, as a click would.</summary>
        public void DebugClickWallet() { if (_state.Profile != null) ScorebookClicked?.Invoke(); }

        private void CloseLocker()
        {
            if (_locker != null) Destroy(_locker.gameObject);
            _locker = null;
            _lockerChosen = null;
            PadZones();
            PadReturn(_lockerButton != null ? (RectTransform)_lockerButton.transform : null);
        }

        /// <summary>For automated checks: opens the Locker; returns how many posters it shows earned.</summary>
        public int DebugOpenLocker()
        {
            ShowLocker();
            return Posters.Unlocked(_state.Circuits, _state.Profile!).Count;
        }

        /// <summary>The scale of a poster on a Locker tile (JAK-191; its tagline sits on the tile, under it).</summary>
        internal const float LockerPosterScale = 0.6f;

        /// <summary>For checks (JAK-191 mutant "oldtile"): the Locker's tiles as before, the tagline on the paper at 0.68.</summary>
        public static bool DebugOldLockerTile;

        /// <summary>For checks (JAK-194 mutant "lockname"): "(locked)" back at the end of a locked tile's name line, and not on its status line.</summary>
        public static bool DebugLockNameLine;

        /// <summary>For checks: the Posters tab's tiles as last drawn: the poster's id and whole title, whether it is locked, its
        /// name line, status line and poster title band (null for the emblem).</summary>
        internal readonly List<(string id, string whole, bool locked, Text name, Text status, Text? title)> DebugLockerTiles =
            new List<(string, string, bool, Text, Text, Text?)>();

        /// <summary>For checks: the posters the Locker's Posters tab shows instead of the save's (null: the save's).</summary>
        public static List<Poster>? DebugLockerPosters;

        /// <summary>For checks: the poster the Titles tab's plate preview shows instead of the one on your plate (null: yours).</summary>
        public static Poster? DebugPreviewPoster;

        /// <summary>For automated checks: the Locker on its Mats tab (false: its Posters tab).</summary>
        public void DebugLockerMats(bool on)
        {
            _lockerTab = on ? LockerMats : LockerPosters;
            ShowLocker();
        }

        /// <summary>For automated checks: the Locker's tile for a cup's era mat (-1 the space mat), as clicked; what the Locker said.</summary>
        public string DebugMatTile(int cup)
        {
            var note = MatClicked(cup);
            ShowLocker();
            return note;
        }

        /// <summary>For automated checks: hangs a poster (or "emblem") as a click on its tile would, if it's earned.</summary>
        public bool DebugPickPoster(string id)
        {
            var poster = Posters.Find(id, _state.Profile!);
            if (poster != null && !Posters.IsUnlocked(poster, _state.Circuits, _state.Profile!)) return false;
            PickPoster(id);
            return true;
        }

        public void DebugCloseLocker() => CloseLocker();

        /// <summary>For automated checks: whether the Locker (as last opened) shows a poster (by id).</summary>
        public bool DebugLockerShows(string id) => _locker != null && _lockerIds.Contains(id);

        /// <summary>The ids the Locker shows, emblem first (for checks).</summary>
        private readonly List<string> _lockerIds = new List<string>();

        // ---- Gus's bounty board ------------------------------------------------------------------------------

        private Text _bountiesLabel = null!;
        private GameObject _bountiesButton = null!;
        private RectTransform? _bounties;

        /// <summary>"Bounties (2 open)": the header button, counting the open bounties on the band's board.</summary>
        private void BountiesLabel(Profile profile)
        {
            var T = UiTheme.Current;
            int open = _state.Unlocks.OpenBounties(profile);
            _bountiesLabel.text = open > 0 ? $"Bounties <color={T.GoodHex}>({open} open)</color>" : "Bounties";
        }

        /// <summary>
        /// Gus's bounty board: the band's three bounties, each open or claimed, and what the next one pays (a card your
        /// Recipe needs, or a Card Token before you've set one).
        /// </summary>
        private void ShowBounties()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile;
            // Not before Gus puts the board up (BountyBoard.IsOpen): there's no board to show yet.
            if (profile == null || !_state.Unlocks.BountiesOpen(profile)) return;
            CloseBounties(back: false);
            _bounties = Ui.Stretched("Bounties", _root, Vector2.zero, Vector2.one);
            Ui.Image(_bounties, T.Scrim.WithAlpha(0.88f));
            var panel = Ui.Box(_bounties, 360, 210, 1200, 640);
            Ui.Pane(panel, T.Panel);
            Typography.Strong(Ui.Text(Ui.Box(panel, 40, 18, 900, 50), "Gus's bounty board", TextRole.Title, T.Text, TextAnchor.MiddleLeft));
            Ui.BoxButton(panel, 1040, 24, 120, 44, "Close", () => CloseBounties(), TextRole.Label);
            var band = _state.Unlocks.BoardBand(profile);
            var rows = _state.Unlocks.Board(profile);
            Ui.Text(Ui.Box(panel, 40, 66, 1120, 30), rows.Count == 0
                    ? "No bounties are posted for this band."
                    : $"The {band} band's bounties. Win a circuit duel in this band the way one asks, and it's yours: each pays once.",
                TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            var pays = _state.Unlocks.BountyPays(profile);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var row = Ui.Box(panel, 40, 116 + i * 130, 1120, 116);
                Ui.Image(row, r.Claimed ? T.RowWon : i % 2 == 0 ? T.RowA : T.RowB);
                Ui.Image(Ui.Box(row, 0, 0, 6, 116), r.Claimed ? T.GoodStripe : T.Brass);
                Typography.Strong(Ui.Text(Ui.Box(row, 28, 12, 880, 44), r.Bounty.Text, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft));
                Ui.Text(Ui.Box(row, 28, 60, 880, 40), r.Claimed ? "Claimed: Gus paid this one." : pays, TextRole.Small, r.Claimed ? T.TextFaint : T.GoldSoft, TextAnchor.MiddleLeft);
                var state = Ui.Text(Ui.Box(row, 920, 0, 180, 116), r.Claimed ? "CLAIMED" : "OPEN", TextRole.Subhead, r.Claimed ? T.Good : T.Gold);
                Typography.Strong(state);
            }
            Ui.Text(Ui.Box(panel, 40, 520, 1120, 90),
                "Bounties count in one-on-one circuit duels you win, not in Tag Cups, guests or the Library. A bounty pays a card your Recipe still needs "
                + "(Recipe in the deck editor, or Wishlist in the Recipe Book); with none set, the first pays a Card Token and the rest wait for one.",
                TextRole.Small, T.TextQuiet, TextAnchor.UpperLeft);
            PadZones();
        }

        /// <summary>The board closed; <paramref name="back"/>: the Highlight frame back on the header's Bounties button.</summary>
        private void CloseBounties(bool back = true)
        {
            bool was = _bounties != null;
            if (_bounties != null) Destroy(_bounties.gameObject);
            _bounties = null;
            if (!was) return;
            PadZones();
            if (back) PadReturn(_bountiesButton != null ? (RectTransform)_bountiesButton.transform : null);
        }

        /// <summary>Gus's bounty board over this screen (the Scorebook's "Gus's board" button); false when it isn't up yet.</summary>
        public bool OpenBounties()
        {
            if (_state.Profile is not Profile p || !_state.Unlocks.BountiesOpen(p)) return false;
            if (!IsOpen) Open();
            ShowBounties();
            return _bounties != null;
        }

        /// <summary>For automated checks: opens the bounty board from its button; the rows it shows.</summary>
        public int DebugOpenBounties()
        {
            if (_state.Profile == null) return 0;
            ShowBounties();
            return _state.Unlocks.Board(_state.Profile).Count;
        }

        public bool DebugBountiesOpen => _bounties != null;
        /// <summary>For automated checks: whether the Bounties button shows.</summary>
        public bool DebugBountiesButton => _bountiesButton.activeSelf;
        public void DebugCloseBounties() => CloseBounties();

        // ---- Bond 3: one trade -------------------------------------------------------------------------------

        private RectTransform? _trade;
        private Text? _tradeNote;
        private string? _tradeArmed;
        private float _tradeArmedAt;
        private Ygo.Engine.AI.Personality? _tradeWith;
        private uint _tradeTake;

        private int TokenCost(uint code) => CardTrader.Cost(code, _state.Printings, _cards);

        /// <summary>A vertical list that scrolls inside <paramref name="parent"/>: its content, <paramref name="height"/> tall.</summary>
        private static RectTransform ScrollList(RectTransform parent, float x, float y, float w, float h, float height)
        {
            var viewport = Ui.Box(parent, x, y, w, h);
            Ui.Well(viewport, UiTheme.Current.Well);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect("Rows", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, height);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            return content;
        }

        /// <summary>
        /// The bond 3 trade with a partner: on the left the cards they'd give (from their decks), on the right your spare
        /// copies worth at least as many Card Tokens as the one picked. Trade arms; a second click trades.
        /// </summary>
        private void ShowTrade(Ygo.Engine.AI.Personality partner, uint take = 0, string? note = null)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile;
            if (profile == null) return;
            if (_trade != null) Destroy(_trade.gameObject);
            _tradeWith = partner;
            _trade = Ui.Stretched("BondTrade", _root, Vector2.zero, Vector2.one);
            Ui.Image(_trade, T.Scrim.WithAlpha(0.88f));
            var panel = Ui.Box(_trade, 300, 130, 1320, 820);
            Ui.Pane(panel, T.Panel);
            Typography.Strong(Ui.Text(Ui.Box(panel, 40, 18, 1000, 50), $"A trade with {partner.Name}", TextRole.Title, T.Text, TextAnchor.MiddleLeft));
            Ui.BoxButton(panel, 1160, 24, 120, 44, "Close", CloseTrade, TextRole.Label);
            Ui.Text(Ui.Box(panel, 40, 66, 1240, 30),
                $"Bond {TagPartners.DeckBond}: one trade. Pick a card from {partner.Name}'s decks, then give a spare copy worth at least as many Card Tokens.",
                TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            var offers = _state.Unlocks.TradeOffers(profile, partner.Id);
            if (!offers.Contains(take)) take = offers.FirstOrDefault();
            _tradeTake = take;

            Ui.Text(Ui.Box(panel, 40, 106, 600, 30), $"{partner.Name.ToUpperInvariant()} GIVES", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(panel, 680, 106, 600, 30), "YOU GIVE", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            const float rowH = 44;
            var left = ScrollList(panel, 40, 140, 600, 560, Math.Max(1, offers.Count) * rowH);
            if (offers.Count == 0)
                Ui.Text(Ui.Box(left, 16, 0, 570, rowH), "Nothing to trade: you have three of every card they'd give.", TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft);
            for (int i = 0; i < offers.Count; i++)
            {
                uint code = offers[i];
                bool picked = code == take;
                var row = Ui.Box(left, 0, i * rowH, 600, rowH - 4);
                Ui.Image(row, picked ? T.RowSelected : i % 2 == 0 ? T.RowA : T.RowB);
                int cost = TokenCost(code);
                Ui.Text(Ui.Box(row, 16, 0, 420, rowH - 4), _cards.Get(code)?.Name ?? code.ToString(), TextRole.Small, T.Text, TextAnchor.MiddleLeft);
                Ui.Text(Ui.Box(row, 440, 0, 144, rowH - 4), $"{cost} token{(cost == 1 ? "" : "s")} · own {profile.Collection.Count(code)}", TextRole.Caption, T.TextQuiet, TextAnchor.MiddleRight);
                Ui.Clickable(row, () => { _tradeArmed = null; ShowTrade(partner, code); }, style: HoverStyle.Row);
            }

            var gives = take == 0 ? new List<CardCopy>() : _state.Unlocks.TradeGives(profile, take, _state.NeededByDecks);
            var right = ScrollList(panel, 680, 140, 600, 560, Math.Max(1, gives.Count) * rowH);
            if (take != 0 && gives.Count == 0)
                Ui.Text(Ui.Box(right, 16, 0, 570, rowH * 2), $"No spare copy worth {TokenCost(take)} Card Token{(TokenCost(take) == 1 ? "" : "s")} or more: your saved decks need the ones you have.",
                    TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft);
            for (int i = 0; i < gives.Count; i++)
            {
                var copy = gives[i];
                var row = Ui.Box(right, 0, i * rowH, 600, rowH - 4);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB);
                var look = $"{Ygo.Engine.Data.Rarities.Name(copy.Rarity)} · {Grades.Describe(copy)}";
                var label = Ui.Text(Ui.Box(row, 16, 0, 440, rowH - 4), $"{_cards.Get(copy.Code)?.Name ?? copy.Code.ToString()}  <color={T.TextDimHex}>{look}</color>", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
                label.supportRichText = true;
                var key = $"{take}:{copy.Id}";
                bool armed = _tradeArmed == key && Time.unscaledTime - _tradeArmedAt < 5;
                var b = Ui.BoxButton(row, 470, 4, 120, rowH - 12, armed ? "Confirm" : "Trade", () => TradeClicked(partner, take, copy, key), TextRole.Label);
                if (armed) b.targetGraphic.color = T.Primary;
            }
            _tradeNote = Ui.Text(Ui.Box(panel, 40, 712, 1240, 90), note ?? (take == 0 ? "" : $"You'd get {_cards.Get(take)?.Name} as a Raw Near Mint copy at its commonest printing."),
                TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            _tradeNote.supportRichText = true;
            PadZones(); // (every redraw: the panel is a new one)
        }

        private void TradeClicked(Ygo.Engine.AI.Personality partner, uint take, CardCopy give, string key)
        {
            var T = UiTheme.Current;
            if (!(_tradeArmed == key && Time.unscaledTime - _tradeArmedAt < 5))
            {
                _tradeArmed = key;
                _tradeArmedAt = Time.unscaledTime;
                ShowTrade(partner, take, $"Give your {_cards.Get(give.Code)?.Name} for {_cards.Get(take)?.Name}? Click Confirm to trade.");
                return;
            }
            _tradeArmed = null;
            var grants = _state.BondTrade(partner.Id, take, give, out var refused);
            if (grants == null)
            {
                Sounds.Play("error");
                ShowTrade(partner, take, $"<color={T.BadHex}>No trade: {refused}.</color>");
                return;
            }
            Sounds.Play("token");
            CloseTrade();
            _status.text = $"<color={T.GoldSoftHex}>{CampaignState.GrantsLine(grants)}</color>";
            if (_selectedCup >= 0) ShowTagCup(_selectedCup);
        }

        private void CloseTrade()
        {
            if (_trade != null) Destroy(_trade.gameObject);
            _trade = null;
            _tradeNote = null;
            _tradeArmed = null;
            PadZones(); // (the frame goes back to the Trade button it covered: PadFocus's cover)
        }

        /// <summary>For checks: a bond trade with <paramref name="partner"/> shown, <paramref name="take"/> picked (as its button and a row would).</summary>
        public void DebugShowTrade(Ygo.Engine.AI.Personality partner, uint take) => ShowTrade(partner, take);

        /// <summary>For automated checks: the Trade button for the partner shown; whether it opened, the offers, and the spares for the first.</summary>
        public (bool opened, int offers, int gives) DebugOpenTrade()
        {
            var profile = _state.Profile;
            var partners = _state.TagPartnerChoices();
            if (profile == null || partners.Count == 0) return (false, 0, 0);
            var partner = partners[Mathf.Clamp(_partnerIndex, 0, partners.Count - 1)];
            if (TagPartners.IsShopRegular(partner) || !_state.Unlocks.CanTrade(profile, partner.Id)) return (false, 0, 0);
            ShowTrade(partner);
            int gives = _tradeTake == 0 ? 0 : _state.Unlocks.TradeGives(profile, _tradeTake, _state.NeededByDecks).Count;
            return (_trade != null, _state.Unlocks.TradeOffers(profile, partner.Id).Count, gives);
        }

        public void DebugCloseTrade() => CloseTrade();

        /// <summary>For automated checks: the Tag Cup shown on the right (-1: a circuit), to put back after a check.</summary>
        public int DebugSelectedCup { get => _selectedCup; set => _selectedCup = value; }

        /// <summary>
        /// For automated play: in the open trade dialog, the first card they give for your first spare, Trade then Confirm.
        /// What the screen said: the trade's line, or why not.
        /// </summary>
        public string DebugTakeTrade()
        {
            var profile = _state.Profile;
            if (profile == null || _trade == null || _tradeWith == null) return "no trade dialog";
            var partner = _tradeWith;
            if (_tradeTake == 0) { CloseTrade(); return "nothing they give that you have fewer than three of"; }
            var give = _state.Unlocks.TradeGives(profile, _tradeTake, _state.NeededByDecks).FirstOrDefault();
            if (give == null) { CloseTrade(); return $"no spare worth {TokenCost(_tradeTake)} tokens for {_cards.Get(_tradeTake)?.Name}"; }
            var key = $"{_tradeTake}:{give.Id}";
            TradeClicked(partner, _tradeTake, give, key);
            TradeClicked(partner, _tradeTake, give, key);
            if (_trade != null) { var said = _tradeNote?.text ?? ""; CloseTrade(); return said; }
            return _status.text;
        }

        /// <summary>For automated checks: runs New Game+ as the dialog would.</summary>
        public void DebugNewGamePlus() { _state.NewGamePlus(); Open(); }

        /// <summary>For automated play: New game, then New Game+ clicked twice (it confirms), story and all.</summary>
        public void DebugChooseNewGamePlus()
        {
            _state.NewGamePlus();
            Open($"New Game+ {_state.Profile!.Cycle}: the circuits start over, and you keep your cards, DP, level and tokens.");
            NewGamePlusStarted?.Invoke();
        }

        // ---- Campaign options (chosen before starting) --------------------------------------------------

        private bool _eraLimited;
        private readonly Image[] _ruleFills = new Image[2];
        private readonly Text[] _ruleLabels = new Text[2];

        private const string SameEitherWay = " The champions you face play the same either way.";
        private const string ShopWayHelp =
            "<b>The shop's way.</b> Build any deck from what you own: nobody checks a ban list, and Card Tokens trade for any "
            + "card of any era at the Card Trader. Recommended for a first run." + SameEitherWay;
        private const string EraLimitedHelp =
            "<b>The history way: Historic Rules (era-limited cards).</b> Your team plays by each circuit's real ban list (Ban "
            + "Passes let a few cards past it), tokens only buy cards released by the Card Shop's current era, and a circuit "
            + "only allows cards released by its format: from the Underdog Open on, nothing printed after 2011. The classic "
            + "starters come in their 2011 editions; Mekk-Knight Invoked Evolved, a 2025 deck, can only play the Beginner band "
            + "under it. Build from packs as you go." + SameEitherWay;

        // Two choices side by side, the picked one lit (the persona walkthrough: a single toggle hid what "off" meant).
        private void BuildOptions()
        {
            var T = UiTheme.Current;
            var labels = new[] { "The shop's way", "The history way: Historic Rules" };
            for (int i = 0; i < 2; i++)
            {
                bool history = i == 1;
                var box = Ui.Box(_starters, 560 + i * 404, 972, 396, 42);
                _ruleFills[i] = Ui.Image(box, T.Button);
                _ruleLabels[i] = Ui.Text(box, labels[i], TextRole.Body, T.Text);
                _ruleLabels[i].supportRichText = true;
                // Its help shows on hover and on the keyboard's focus too (Ui.Focusable); the picked one (TabOn) doesn't light up.
                Ui.Clickable(box, () => { _eraLimited = history; ShowOptions(); _status.text = history ? EraLimitedHelp : ShopWayHelp; },
                    hover: () => _status.text = history ? EraLimitedHelp : ShopWayHelp, style: HoverStyle.Button);
                Ui.Focusable(box);
            }
            ShowOptions();
        }

        private void ShowOptions()
        {
            var T = UiTheme.Current;
            for (int i = 0; i < 2; i++)
            {
                bool picked = (i == 1) == _eraLimited;
                _ruleFills[i].color = picked ? T.TabOn : T.ButtonOff;
                _ruleLabels[i].color = picked ? T.Gold : T.TextDim;
                Typography.Weight(_ruleLabels[i], picked);
            }
        }

        /// <summary>For automated checks: the option's explanation, as hovering shows it.</summary>
        public string DebugHoverEraOption()
        {
            _status.text = EraLimitedHelp;
            return _status.text;
        }

        // ---- Circuits --------------------------------------------------------------------------------

        private void Refresh()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            var circuits = _state.Circuits;
            // Three lines, never wrapped: the wallet (DP, a held stake), level and circuits, the collection.
            var held = profile.AnteLive is { Held: > 0 } live ? $" ({live.Held:N0} held)" : "";
            _wallet = new List<(string, int, string?)[]>
            {
                // (The tokens show on the Trader button: REWARDS-UI 4, owner decision 8.)
                new (string, int, string?)[] { ($"{profile.Dp:N0} DP", 26, null), (held, 18, T.TextDimHex) },
                new (string, int, string?)[] { ($"Level {profile.Level}{(Circuits.IsChampionLap(profile) ? $" · Champion's Circuit {profile.Cycle}" : profile.Cycle > 0 ? $" · NG+{profile.Cycle}" : "")}", 20, T.GoodHex),
                    ($"   {circuits.ClearedCount(profile)}/{circuits.All.Count} circuits cleared", 16, T.TextDimHex) },
                new (string, int, string?)[] { ($"{profile.Collection.Total:N0} cards ({profile.Collection.Distinct:N0} different) · {profile.PacksOpened:N0} pack{(profile.PacksOpened == 1 ? "" : "s")} opened", 16, T.TextDimHex) },
            };
            FitWallet();
            TraderLabel(profile);

            for (int i = _circuitList.childCount - 1; i >= 0; i--) Destroy(_circuitList.GetChild(i).gameObject);
            ShowDistricts(profile);
            float y = _alleyView ? BuildAlleyMap(profile) : _libraryView ? BuildShelf(profile) : BuildMap(profile, circuits);
            _circuitList.sizeDelta = new Vector2(0, y);
            ShowSelected();
            ShowDayStrip(profile); // the day chip and Close up as they stand
        }

        private readonly List<float> _rowTops = new List<float>();

        // ---- The map ---------------------------------------------------------------------------------

        private const float MapWidth = 800, NodeStep = 150, RegionPad = 160, Node = 96;

        /// <summary>Each difficulty band's region: its colors and a painted motif, like the duel mats.</summary>
        private static readonly Dictionary<string, (string deep, string mid, string accent, string motif)> Regions = new Dictionary<string, (string, string, string, string)>
        {
            ["Beginner"] = ("#1B1710", "#4A3B22", "#C9A15A", "sparkles"),
            ["Novice"] = ("#0B1A14", "#1F5A3C", "#7BE0A8", "runes"),
            ["Intermediate"] = ("#081726", "#14466E", "#5FC8FF", "waves"),
            ["Advanced"] = ("#1E0A08", "#6B1E12", "#FF8A3D", "flames"),
            ["Expert"] = ("#110A1C", "#3E1E66", "#B98CFF", "mist"),
            ["Master"] = ("#1C1A12", "#5E5326", "#FFE38A", "sigil"),
            ["Gauntlet"] = ("#080608", "#2A0F14", "#FF4040", "void"),
        };

        /// <summary>
        /// The campaign as a map you climb: the bands are regions from Beginner at the bottom to the Gauntlet at the top,
        /// each circuit a node on a winding path with its boss's face, a lock until it opens and a crown once cleared;
        /// Tag Cups branch off the circuit that opens them. Returns the map's height.
        /// </summary>
        private float BuildMap(Profile profile, Circuits circuits)
        {
            var T = UiTheme.Current;
            int n = circuits.All.Count;
            // Bands in order, and the height of each region.
            var bands = new List<(string band, int first, int count)>();
            for (int i = 0; i < n; i++)
            {
                var band = circuits.All[i].Band;
                if (bands.Count == 0 || bands[bands.Count - 1].band != band) bands.Add((band, i, 1));
                else { var last = bands[bands.Count - 1]; bands[bands.Count - 1] = (last.band, last.first, last.count + 1); }
            }
            float height = bands.Sum(b => b.count * NodeStep + RegionPad) + 40;
            var centers = new Vector2[n];
            var labels = new List<Action>();
            // Regions, bottom to top (y measured from the top of the map).
            DebugSlotPictures.Clear();
            float bottom = height;
            foreach (var (band, first, count) in bands)
            {
                float regionH = count * NodeStep + RegionPad;
                float top = bottom - regionH;
                var look = Regions.TryGetValue(band, out var r) ? r : ("#0E1320", "#22324F", "#7FA6E0", "runes");
                var theme = new Playmat.Theme(look.Item1, look.Item2, look.Item3);
                var region = Ui.Box(_circuitList, 0, top, MapWidth, regionH);
                var paint = region.gameObject.AddComponent<RawImage>();
                // A picture of the region (map/<band>.png, see docs/dev/MAP.md) or the painted mat for its colors.
                // A picture of its own for this part of the day (map/<band>-<slot>.jpg) wins: it shows as painted, with no
                // wash or shade over it. Without one, the band's plain picture under the slot's wash and shade.
                string? slotId = _state.SlotLookNow() != null && !DebugPlainMapPictures ? _state.Calendar?.Slot?.Id : null;
                var slotPicture = string.IsNullOrEmpty(slotId) ? null : MapArt(band + "-" + slotId);
                if (slotPicture != null) DebugSlotPictures.Add(band.ToLowerInvariant() + "-" + slotId);
                var picture = slotPicture ?? MapArt(band);
                paint.texture = picture ?? Playmat.Painted(theme, 1, look.Item4);
                // Fill the region without stretching: crop the picture's sides or top and bottom.
                float aspect = MapWidth / regionH, texAspect = (float)paint.texture.width / paint.texture.height;
                paint.uvRect = aspect < texAspect ? new Rect(0.5f - aspect / texAspect / 2, 0, aspect / texAspect, 1)
                    : new Rect(0, 0.5f - texAspect / aspect / 2, 1, texAspect / aspect);
                bool bandOpen = circuits.IsUnlocked(first, profile);
                paint.color = bandOpen ? Color.white : new Color(0.45f, 0.45f, 0.5f);
                if (slotPicture == null) AddSlotLayers(region, MapWidth, regionH); // the part of the day's wash and shade, over the tint and any mod map
                else NoteSlotOnRedraw(); // (its own picture needs no layers; the slot still counts as shown)
                var edge = Ui.Box(region, 0, 0, MapWidth, 3);
                Ui.Image(edge, new Color(theme.Accent.r, theme.Accent.g, theme.Accent.b, 0.5f));
                var era = circuits.All[first].Era;
                // The band's name where you enter it, at the bottom of its region, on a dark strip (drawn after the path).
                float stripY = top + regionH - 48;
                // The shop's rule for this band (its era on arrival, a year a level up to the next band's era); for the
                // band you're in, today's year and the level that opens the rest, worded as the shop's own header.
                int bandNext = circuits.All.Select(c => c.Era).Where(e => e > era).DefaultIfEmpty(era).Min();
                int shopNow = circuits.ShopYear(profile);
                string shopRule = !bandOpen || circuits.BandEra(profile) != era ? (era < bandNext ? $"Shop: sets up to {era} on arrival, a year a level to {bandNext}" : $"Shop: sets up to {era}")
                    : shopNow < bandNext ? $"Shop now: sets up to {shopNow}, to {bandNext} at level {profile.Level + bandNext - shopNow}"
                    : bandNext > era ? $"Shop now: sets up to {shopNow}; newer ones with the next band" : $"Shop now: sets up to {shopNow}";
                // theme: kept, no role matches #C8CEDA (the band strip's shop rule)
                string bandText = band.ToUpperInvariant() + (era > 0 && band != "Gauntlet" ? $"   <size=14><color=#C8CEDA>{shopRule}</color></size>" : "");
                var bandColor = bandOpen ? theme.Accent : T.Text.WithAlpha(0.4f);
                labels.Add(() =>
                {
                    Ui.Image(Ui.Box(_circuitList, 0, stripY, MapWidth, 42), T.Glass.WithAlpha(0.92f)).raycastTarget = false;
                    var title = Ui.Text(Ui.Box(_circuitList, 20, stripY + 4, 760, 34), bandText, TextRole.Subhead, bandColor, TextAnchor.MiddleLeft);
                    Typography.Strong(title);
                    title.supportRichText = true;
                    title.raycastTarget = false;
                });
                for (int k = 0; k < count; k++)
                {
                    int i = first + k;
                    // A winding path: nodes swing left and right as they climb.
                    float x = MapWidth / 2 + 230 * Mathf.Sin(i * 1.25f + 0.4f);
                    float yc = bottom - 140 - k * NodeStep; // clear of the band's name at the bottom
                    centers[i] = new Vector2(x, yc);
                }
                bottom = top;
            }

            // The path between circuits: gold where you've been, grey ahead.
            for (int i = 0; i + 1 < n; i++)
                Segment(centers[i], centers[i + 1], circuits.IsUnlocked(i + 1, profile) ? T.Highlight : T.Text.WithAlpha(0.18f), 6);

            // Tag Cups: a smaller node branching off the circuit that opens them.
            _rowTops.Clear();
            // A hidden cup shows once its secret is found.
            var cups = CampaignState.SecretsMutant("cupleak") ? Enumerable.Range(0, circuits.TagCups.Count).ToList() : circuits.ListedTagCups(profile);
            foreach (int t in cups)
            {
                var cup = circuits.TagCups[t];
                if (cup.After < 0 || cup.After >= n) continue;
                var from = centers[cup.After];
                // Level with its circuit, on the open side (away from the path's swing); a second cup of that circuit on the other.
                bool second = cups.Any(o => o < t && circuits.TagCups[o].After == cup.After) && !CampaignState.SecretsMutant("cupside");
                var at = new Vector2(from.x > MapWidth / 2 != second ? from.x - 210 : from.x + 210, from.y + 6);
                bool cupOpen = circuits.IsTagCupOpen(t, profile), cupCleared = circuits.IsTagCupCleared(t, profile);
                Segment(from, at, cupOpen ? T.GoldSoft : T.Text.WithAlpha(0.15f), 3);
                int cupIndex = t;
                var lead = cup.Matches.Count > 0 ? cup.Matches[cup.Matches.Count - 1].lead.Character.Id : "";
                MapNode(at, 70, lead, cupOpen, cupCleared, t == _selectedCup, false, "TAG", cup.Name,
                    !cupOpen ? "" : $"{Enumerable.Range(0, cup.Matches.Count).Count(m => profile.MatchWins.ContainsKey(Circuits.TagKey(t, m)))} / {cup.Matches.Count}",
                    T.GoldSoft, cupOpen ? () => { _selectedCup = cupIndex; Refresh(); } : null);
            }

            // Band names, drawn over the path lines.
            foreach (var label in labels) label();
            int current = circuits.Current(profile);
            for (int i = 0; i < n; i++)
            {
                var circuit = circuits.All[i];
                bool open = circuits.IsUnlocked(i, profile), cleared = circuits.IsCleared(i, profile);
                int won = Enumerable.Range(0, circuit.Matches.Count).Count(m => profile.HasWon(i, m));
                var boss = circuit.Matches.Count > 0 ? circuit.Matches[circuit.Matches.Count - 1].Character.Id : "";
                int index = i;
                MapNode(centers[i], Node, boss, open, cleared, i == _selected && _selectedCup < 0, i == current && !cleared, (i + 1).ToString(), circuit.Name,
                    !open ? "LOCKED" : cleared ? "CLEARED" : $"{won} / {circuit.Matches.Count}", T.Highlight,
                    open ? () => { _selected = index; _selectedCup = -1; Refresh(); } : null);
                _rowTops.Add(centers[i].y);
            }
            return height;
        }

        private static readonly Dictionary<string, Texture2D?> MapArtCache = new Dictionary<string, Texture2D?>();

        /// <summary>A region's picture: map/&lt;band&gt;.png or .jpg in mods (yours first), StreamingAssets or the repo's art.
        /// Also asked as &lt;band&gt;-&lt;slot&gt; for a part of the day's own picture (docs/dev/MAP.md).</summary>
        private Texture2D? MapArt(string band)
        {
            var key = band.ToLowerInvariant();
            if (MapArtCache.TryGetValue(key, out var cached)) return cached;
            Texture2D? found = null;
            foreach (var folder in new[]
                     {
                         System.IO.Path.Combine(_state.ModsRoot, "map"),
                         System.IO.Path.Combine(Application.streamingAssetsPath, "map"),
                         System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "art", "map")),
                     })
                foreach (var ext in new[] { ".png", ".jpg" })
                {
                    var path = System.IO.Path.Combine(folder, key + ext);
                    if (found != null || !System.IO.File.Exists(path)) continue;
                    var tex = new Texture2D(2, 2) { wrapMode = TextureWrapMode.Clamp };
                    if (tex.LoadImage(System.IO.File.ReadAllBytes(path))) found = tex;
                }
            return MapArtCache[key] = found;
        }

        /// <summary>A straight line between two points on the map.</summary>
        private void Segment(Vector2 a, Vector2 b, Color color, float width)
        {
            var mid = (a + b) / 2;
            var rt = Ui.Box(_circuitList, mid.x, mid.y, Vector2.Distance(a, b), width);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(mid.x, -mid.y);
            var d = b - a;
            rt.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Ui.Image(rt, color).raycastTarget = false;
        }

        /// <summary>
        /// One place on the map: a round window with the boss's face (dimmed and locked until it opens), a crown once
        /// cleared, a pulsing ring on the next one to play, and its name and progress underneath.
        /// </summary>
        private void MapNode(Vector2 at, float size, string face, bool open, bool cleared, bool selected, bool next, string number,
            string name, string progress, Color accent, Action? onClick)
        {
            var T = UiTheme.Current;
            var node = Ui.Box(_circuitList, 0, 0, size, size);
            node.pivot = new Vector2(0.5f, 0.5f);
            node.anchoredPosition = new Vector2(at.x, -at.y);
            if (next)
            {
                var halo = Ui.Placed("Halo", node, Vector2.zero, new Vector2(size * 2.4f, size * 2.4f)).gameObject.AddComponent<RawImage>();
                halo.texture = BoardFx.Textures.Glow;
                halo.color = new Color(accent.r, accent.g, accent.b, 0.7f);
                halo.raycastTarget = false;
                halo.gameObject.AddComponent<MapPulse>();
            }
            var rim = Ui.Placed("Rim", node, Vector2.zero, new Vector2(size + 8, size + 8)).gameObject.AddComponent<RawImage>();
            rim.texture = Icons.Round;
            rim.color = selected ? Color.white : cleared ? accent : open ? Ui.Hex("#6FB6FF") : new Color(0.3f, 0.32f, 0.38f);
            // The face, cut to a circle.
            var window = Ui.Placed("Window", node, Vector2.zero, new Vector2(size, size));
            var mask = window.gameObject.AddComponent<RawImage>();
            mask.texture = Icons.Round;
            mask.color = Ui.Hex("#1A2033");
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            if (face.Length > 0 && Portraits.PlaceHead(window, face) && window.GetChild(window.childCount - 1).GetComponent<RawImage>() is RawImage portrait)
            {
                portrait.color = open ? Color.white : new Color(0.25f, 0.25f, 0.3f);
                portrait.raycastTarget = false;
            }
            if (!open) Badge(node, "lock", new Vector2(0, 0), size * 0.42f, new Color(0.75f, 0.78f, 0.85f));
            if (cleared) Badge(node, "crown", new Vector2(0, size / 2 + 6), size * 0.42f, accent);
            // The circuit's number on a small tab.
            var tab = Ui.Placed("Number", node, new Vector2(-size / 2 + 6, size / 2 - 6), new Vector2(number.Length > 2 ? 44 : 30, 26));
            Ui.Image(tab, open ? accent : new Color(0.3f, 0.32f, 0.38f)).raycastTarget = false;
            var num = Ui.Text(tab, number, TextRole.Small, Ui.Hex("#121620"));
            Typography.Strong(num);
            // A dark tag behind the name and progress, so they read on any map picture.
            float tagWidth = Mathf.Min(330, name.Length * (size > 80 ? 9.5f : 8f) + 24);
            var backing = Ui.Placed("NameTag", node, new Vector2(0, -size / 2 - (progress.Length > 0 ? 25 : 16)), new Vector2(tagWidth, progress.Length > 0 ? 44 : 26));
            Ui.Image(backing, T.Glass.WithAlpha(0.72f)).raycastTarget = false;
            var label = Ui.Text(Ui.Placed("Name", node, new Vector2(0, -size / 2 - 16), new Vector2(320, 24)), name, size > 80 ? TextRole.Body : TextRole.Caption,
                open ? T.Text : T.Text.WithAlpha(0.6f));
            Typography.Strong(label);
            label.raycastTarget = false;
            label.gameObject.AddComponent<Outline>().effectColor = T.Scrim.WithAlpha(0.8f);
            if (progress.Length > 0)
            {
                var p = Ui.Text(Ui.Placed("Progress", node, new Vector2(0, -size / 2 - 36), new Vector2(200, 20)), progress, TextRole.Small,
                    cleared ? accent : T.TextSoft.WithAlpha(open ? 1 : 0.75f));
                p.raycastTarget = false;
            }
            if (onClick != null) Ui.Clickable(window, () => { Sounds.Play("click"); onClick(); });
            // Hover: the ring brightens and the name strip lightens, drawn at 1.06 (the hit area stays the window); a locked
            // node only brightens its ring.
            var hover = UiHover.Add(window, HoverStyle.Node, fill: rim, visual: node);
            hover.Strip = backing.GetComponent<Graphic>();
            hover.Moves = open;
        }

        private static void Badge(RectTransform node, string icon, Vector2 at, float size, Color color)
        {
            var img = Ui.Placed(icon, node, at, new Vector2(size, size)).gameObject.AddComponent<RawImage>();
            img.texture = Icons.For(icon);
            img.color = color;
            img.raycastTarget = false;
            img.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
        }

        /// <summary>The next circuit's halo breathes.</summary>
        private sealed class MapPulse : MonoBehaviour
        {
            private RawImage? _image;
            private void Start() => _image = GetComponent<RawImage>();
            private void Update()
            {
                if (_image == null) return;
                var c = _image.color;
                c.a = 0.6f + 0.35f * Mathf.Sin(Time.unscaledTime * 3);
                _image.color = c;
                transform.localScale = Vector3.one * (1 + 0.06f * Mathf.Sin(Time.unscaledTime * 3));
            }
        }

        private void ShowCircuit(int index)
        {
            var T = UiTheme.Current;
            for (int i = _detail.childCount - 1; i >= 0; i--) Destroy(_detail.GetChild(i).gameObject);
            var profile = _state.Profile!;
            var circuits = _state.Circuits;
            if (circuits.All.Count == 0) return;
            var circuit = circuits.All[index];
            bool cleared = circuits.IsCleared(index, profile);

            // A champion lap (JAK-31) adds a gold caption under the name; the lines under it move up to make room.
            bool championLap = Circuits.IsChampionLap(profile);
            bool prizeDue = circuits.PrizeDue(profile, index);
            float lift = championLap ? 4 : 0;
            Typography.Strong(Ui.Text(Ui.Box(_detail, 30, 20, 940, championLap ? 40 : 46), circuit.Name, TextRole.Title, T.Text, TextAnchor.MiddleLeft));
            DebugCaption = championLap ? ChampionsCaption : "";
            if (championLap)
                Ui.Text(Ui.Box(_detail, 30, 58, 940, 24), ChampionsCaption, TextRole.Caption, T.Gold, TextAnchor.MiddleLeft);
            // One line (JAK-79: a 144-character blurb wrapped and lost its end at 1920x1080): shrunk to the floor, then cut.
            Ui.OneLine(Ui.Text(Ui.Box(_detail, 30, championLap ? 80 : 66, 940, championLap ? 22 : 28), circuit.Blurb, championLap ? TextRole.Caption : TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft), UiTheme.Floor);
            var opens = index + 1 < circuits.All.Count ? $" and {circuits.All[index + 1].Name} opens." : ".";
            // The prize pays once per save: a circuit whose prize was paid on an earlier lap says so, in grey.
            var prizeLine = cleared ? $"<color={T.GoldHex}>Cleared.</color> A rematch pays {Circuits.RepeatWinDp} DP."
                : prizeDue ? $"Clear all {circuit.Matches.Count} matches: <color={T.GoldHex}>+{circuit.Prize:N0} DP prize</color>" + opens
                : $"Clear all {circuit.Matches.Count} matches{opens} <color={T.TextDimHex}>Prize: {circuit.Prize:N0} DP (paid on your first lap)</color>";
            var prize = Ui.Text(Ui.Box(_detail, 30, 96 + lift + (championLap ? 2 : 0), 940, championLap ? 22 : 28), prizeLine, TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            prize.supportRichText = true;
            DebugPrizeLine = System.Text.RegularExpressions.Regex.Replace(prizeLine, "<.*?>", "");
            DebugBanLine = "";
            if (_state.ListFor(index) is Banlist list)
            {
                DebugBanLine = $"Ban list: {list.Name}. Your deck must be legal under it.";
                Ui.Text(Ui.Box(_detail, 30, championLap ? 122 : 118, 940, championLap ? 20 : 24), DebugBanLine, TextRole.Caption,
                    T.Warn, TextAnchor.MiddleLeft);
            }
            DebugRows.Clear();
            _rowScouts.Clear();

            // One primary: the first match not won yet gets the red Duel.
            int nextUp = -1;
            for (int k = 0; k < circuit.Matches.Count && nextUp < 0; k++) if (!profile.HasWon(index, k)) nextUp = k;
            for (int m = 0; m < circuit.Matches.Count; m++)
            {
                // The match as this save plays it: in a champion lap its champion deck and full strength (Circuits.Opponent).
                var match = circuits.Opponent(profile, index, m);
                var c = match.Character;
                bool won = profile.HasWon(index, m);
                var row = Ui.Box(_detail, 30, 142 + m * 128, 940, 116);
                Ui.Image(row, won ? T.RowWon : T.RowA);
                // Their portrait on the left of the row (text starts after it).
                float tx = Portraits.Place(Ui.Box(row, 6, 4, 110, 108), c.Id) ? 124 : 20;
                // The last match is the circuit's final: billed by name, with its own line before the deciding duel.
                bool final = Circuits.IsFinal(circuit, m);
                var title = final ? $"Final: {c.DisplayName}" : $"Match {m + 1}: {c.DisplayName}";
                Typography.Strong(Ui.Text(Ui.Box(row, tx, 10, 600 - tx + 20, 34), title, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft));
                var deckLine = $"Deck: {_state.DeckTitle(match.Deck)} · {c.StyleSummary}";
                Ui.Text(Ui.Box(row, tx, 44, 600 - tx + 20, 26), deckLine, TextRole.Caption, T.TextFaint, TextAnchor.MiddleLeft);
                var championLine = circuits.ChampionLine(profile, index, m);
                var intro = championLine.Length > 0 ? championLine
                    : final && circuit.FinalLine.Length > 0 ? circuit.FinalLine : c.IntroFor(circuit.Matches.Take(m).Any(earlier => earlier.Character.Id == c.Id));
                if (intro.Length > 0)
                    Typography.Italic(Ui.Text(Ui.Box(row, tx, 72, 600 - tx + 20, 36), $"“{intro}”", TextRole.Caption, T.Intro, TextAnchor.UpperLeft));
                // Same numbers as the results screen: the first win carries the bonus (the champion's bonus once the circuit's
                // prize was paid on an earlier lap), a rematch pays RepeatWinDp. Above them, the deck's strength.
                var stars = StrengthText.Stars(DeckStrength.StarsFor(_state.Ratings, match.Deck), T);
                var pay = won ? $"Won ×{profile.MatchWins[Profile.MatchKey(index, m)]}\nRematch: +{circuits.DuelDp(index, repeat: true)} DP"
                    : prizeDue ? $"First win: +{circuits.FirstWinDp(profile, index)} DP"
                    : $"First win: +{circuits.FirstWinDp(profile, index)} DP ({(championLap ? "champion's bonus" : "prize already paid")})";
                var reward = (stars.Length > 0 ? stars + "\n" : "") + pay;
                var r = Ui.Text(Ui.Box(row, 610, 0, 160, 116), reward, TextRole.Small, won ? T.Good : T.Gold);
                r.supportRichText = true;
                int circuitIndex = index, matchIndex = m;
                Ui.BoxButton(row, 780, 10, 140, 54, "Duel", () => TryDuel(circuitIndex, matchIndex), TextRole.Label).targetGraphic.color = m == nextUp ? T.Primary : T.Button;
                var scouted = new List<(string, string)> { (c.Name, match.Deck) };
                _rowScouts.Add(scouted);
                Ui.BoxButton(row, 780, 70, 140, 38, "Scout", () => ScoutClicked?.Invoke(scouted), TextRole.Label).targetGraphic.color = T.Button;
                DebugRows.Add(new DebugRow
                {
                    Title = title, DeckLine = deckLine, Quote = intro, Pay = pay.Replace("\n", " "),
                    Stars = DeckStrength.StarsFor(_state.Ratings, match.Deck), Deck = match.Deck,
                });
            }

            DrawYourDeck(142 + circuit.Matches.Count * 128 + 20, index);
        }

        /// <summary>Your campaign deck: pick, edit, new, and whether it can duel here (deck rules, the ban list of
        /// <paramref name="rulesCircuit"/>, cards you own).</summary>
        private void DrawYourDeck(float top, int rulesCircuit) =>
            DrawYourDeck(top, DeckProblems(rulesCircuit), d => DeckProblemsOf(d, _state.Rules(rulesCircuit)));

        /// <summary>For checks: the last YOUR DECK panel's verdict ("Ready to duel.", or its first problems).</summary>
        public string YourDeckLine { get; private set; } = "";

        /// <summary>
        /// The same with the deck's problems found (under a Library cup's rules); <paramref name="problemsOf"/>: any deck's
        /// problems under the same rules (the deck Picker's rows), by default the Alley's at an Alley table, else the current circuit's.
        /// </summary>
        private void DrawYourDeck(float top, List<DeckProblem> problems, Func<string, List<DeckProblem>>? problemsOf = null)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            _deckProblemsOf = problemsOf ?? (_alleyView
                ? (Func<string, List<DeckProblem>>)(d => _library.Contains(d) ? _state.AlleyProblems(_library.Load(d), _selectedAlley) : NoDeckProblem())
                : d => DeckProblemsOf(d, _state.Rules(_state.CurrentCircuit)));
            Ui.Text(Ui.Box(_detail, 30, top, 400, 26), "YOUR DECK", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            Ui.BoxButton(_detail, 30, top + 32, 44, 44, "<", () => CycleDeck(-1), TextRole.Label);
            // The deck's select box between the arrows (PICKERS spec B.1): a click opens the deck Picker.
            _deckBox = Picker.SelectBox(_detail, 80, top + 32, 380, 44, "", OpenDeckPicker, "Choose a deck");
            if (_deckBox.Find("Label")?.GetComponentInChildren<Text>() is Text label)
            {
                label.resizeTextForBestFit = false;
                label.fontSize = UiTheme.Size(TextRole.Subhead);
                Ui.OneLine(Ui.Plain(label, profile.Deck.Length > 0 ? CampaignState.SlugTitle(profile.Deck) : "(no deck)"), UiTheme.Floor);
            }
            _deckNext = (RectTransform)Ui.BoxButton(_detail, 466, top + 32, 44, 44, ">", () => CycleDeck(+1), TextRole.Label).transform;
            Ui.BoxButton(_detail, 540, top + 32, 200, 44, "Edit deck", () => EditDeck?.Invoke(profile.Deck), TextRole.Label);
            Ui.BoxButton(_detail, 760, top + 32, 200, 44, "New deck", () => EditDeck?.Invoke(null), TextRole.Label);
            YourDeckLine = problems.Count == 0 ? "Ready to duel." : string.Join("  ·  ", problems.Take(3).Select(p => p.Message));
            var status = Ui.Text(Ui.Box(_detail, 30, top + 86, 940, 90),
                problems.Count == 0
                    ? $"<color={T.GoodHex}>Ready to duel.</color> Every card in it is one you own."
                    : $"<color={T.BadHex}>Not ready ({problems.Count} problem{(problems.Count == 1 ? "" : "s")}):</color> "
                      + string.Join("  ·  ", problems.Take(3).Select(p => p.Message)) + (problems.Count > 3 ? "  ..." : ""),
                TextRole.Small, T.Text, TextAnchor.UpperLeft);
            status.supportRichText = true;
        }

        /// <summary>For automated play: ‹ › under YOUR DECK until it's <paramref name="deck"/>; the deck shown after.</summary>
        public string DebugPickDeck(string deck)
        {
            Open();
            for (int n = 0; n < _decks.Count && _state.Profile!.Deck != deck; n++) CycleDeck(1);
            return _state.Profile!.Deck;
        }

        private void CycleDeck(int delta)
        {
            var profile = _state.Profile!;
            if (_decks.Count == 0) return;
            var i = Math.Max(0, _decks.IndexOf(profile.Deck));
            profile.Deck = _decks[(i + delta + _decks.Count) % _decks.Count];
            _state.Save();
            ShowSelected();
        }

        // ---- The deck Picker (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md B.4, A3) ---------------------------------------

        /// <summary>The YOUR DECK select box last drawn (for checks), and the rules its Picker judges the decks by.</summary>
        private RectTransform? _deckBox, _deckNext;
        private Func<string, List<DeckProblem>> _deckProblemsOf = _ => new List<DeckProblem>();

        /// <summary>Your decks in the Picker's order: the current deck, then the recently used ones, then A-Z by title.</summary>
        private List<string> DeckOrder(IEnumerable<string> decks)
        {
            var profile = _state.Profile!;
            return RecipeBook.DeckOrder(decks, profile.Deck, profile.DeckUsed, CampaignState.SlugTitle);
        }

        private static List<DeckProblem> NoDeckProblem() => new List<DeckProblem> { new DeckProblem { Message = "Build a deck first (New deck)." } };

        private List<DeckProblem> DeckProblemsOf(string deck, FormatRules rules) =>
            _library.Contains(deck) ? _state.Problems(_library.Load(deck), rules) : NoDeckProblem();

        /// <summary>
        /// CHOOSE YOUR DECK: one group, YOUR DECKS (in the arrows' order: <see cref="_decks"/>), each row with its strength and whether it can duel under the rules this page
        /// shows ("Ready", "{n} problems"; worked out for every deck as it opens: your decks only, a few dozen at most).
        /// </summary>
        private void OpenDeckPicker()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile;
            if (profile == null || _detail == null) return;
            var problemsOf = _deckProblemsOf;
            // The rows in the order the < > arrows step (the current deck ticked wherever it sits): ordered afresh only as the
            // page opens and after a pick here, so the arrows and the list always agree.
            var items = _decks.Select(d =>
            {
                var problems = problemsOf(d);
                var stars = StrengthText.Stars(DeckStrength.StarsFor(_state.Ratings, d), T);
                bool ready = problems.Count == 0;
                return new PickerItem
                {
                    Id = d, Title = CampaignState.SlugTitle(d), Second = "your deck", Group = "YOUR DECKS", SearchWords = d,
                    Right = (stars.Length > 0 ? stars + "  " : "") + (ready ? "Ready" : $"{problems.Count} problem{(problems.Count == 1 ? "" : "s")}"),
                    Tone = ready ? PickerTone.Good : PickerTone.Warn,
                    Preview = () => DeckPreview(d, problems),
                };
            }).ToList();
            var spec = new PickerSpec
            {
                Id = "campaign.deck", Title = "CHOOSE YOUR DECK", CurrentId = profile.Deck, Items = items, Noun = "decks",
                Empty = "You have no decks yet.", EmptyAction = ("New deck", () => EditDeck?.Invoke(null)),
            };
            Picker.Open(_detail, spec, PickDeck);
        }

        /// <summary>A deck picked in the Picker: it's your deck now (saved), as a step of the arrows does; the arrows go on from it.</summary>
        private void PickDeck(string deck)
        {
            var profile = _state.Profile;
            if (profile == null || !_decks.Contains(deck)) return;
            profile.Deck = deck;
            _state.Save();
            _decks = DeckOrder(_decks);
            ShowSelected();
        }

        /// <summary>The Picker's preview of one of your decks: its sizes, strength, the verdict and the first three problems.</summary>
        private string DeckPreview(string deck, List<DeckProblem> problems)
        {
            var T = UiTheme.Current;
            var lines = new List<string>();
            if (_library.Contains(deck))
            {
                var d = _library.Load(deck);
                lines.Add($"Your deck · {d.Main.Count} / {d.Extra.Count} / {d.Side.Count}");
            }
            else lines.Add("Your deck");
            var stars = StrengthText.Stars(DeckStrength.StarsFor(_state.Ratings, deck), T);
            if (stars.Length > 0) lines.Add("Strength " + stars);
            lines.Add(problems.Count == 0
                ? $"<color={T.GoodHex}>Ready to duel.</color> Every card in it is one you own."
                : $"<color={T.BadHex}>Not ready ({problems.Count} problem{(problems.Count == 1 ? "" : "s")}):</color>\n"
                  + string.Join("\n", problems.Take(3).Select(p => "•  " + p.Message)) + (problems.Count > 3 ? "\n  ..." : ""));
            return string.Join("\n", lines);
        }

        /// <summary>For checks: opens the YOUR DECK Picker, as a click on its box does.</summary>
        public void DebugOpenDeckPicker() => OpenDeckPicker();

        /// <summary>For checks: the centre on screen of the YOUR DECK select box (null when not drawn).</summary>
        public Vector2? DebugDeckBoxOnScreen => _deckBox != null && _deckBox.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, _deckBox.TransformPoint(_deckBox.rect.center)) : (Vector2?)null;

        /// <summary>For checks: the centre on screen of the &gt; beside YOUR DECK (null when not drawn).</summary>
        public Vector2? DebugDeckNextOnScreen => _deckNext != null && _deckNext.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, _deckNext.TransformPoint(_deckNext.rect.center)) : (Vector2?)null;

        /// <summary>For checks: a click on the &lt; (-1) or &gt; (+1) beside YOUR DECK.</summary>
        public void DebugStepDeck(int delta) => CycleDeck(delta);

        /// <summary>For checks: the order the &lt; &gt; arrows step in.</summary>
        public List<string> DebugDeckSteps => _decks.ToList();

        private void ShowSelected()
        {
            if (_alleyView) ShowAlleyTable(_selectedAlley);
            else if (_libraryView && _selectedLibrary == UnlistedShelf) ShowUnlisted();
            else if (_libraryView && _selectedLibrary == LadderShelf) ShowLadder();
            else if (_libraryView) ShowCup(_selectedLibrary);
            else if (_selectedCup >= 0) ShowTagCup(_selectedCup);
            else ShowCircuit(_selected);
        }

        // ---- Tag Cups --------------------------------------------------------------------------------

        private int _selectedCup = -1, _partnerIndex;
        /// <summary>A new campaign has just started (after the starter deck), and New Game+ began: story moments.</summary>
        public event Action? CampaignStarted, NewGamePlusStarted;

        /// <summary>A tag match: the cup, the match, and your partner's character id.</summary>
        public event Action<int, int, string>? TagDuel;

        private void ShowTagCup(int index)
        {
            var T = UiTheme.Current;
            for (int i = _detail.childCount - 1; i >= 0; i--) Destroy(_detail.GetChild(i).gameObject);
            var profile = _state.Profile!;
            var circuits = _state.Circuits;
            var cup = circuits.TagCups[index];
            bool cleared = circuits.IsTagCupCleared(index, profile);
            bool prizeDue = circuits.TagPrizeDue(profile, index);
            Typography.Strong(Ui.Text(Ui.Box(_detail, 30, 20, _state.Calendar != null ? 610 : 940, 46), cup.Name, TextRole.Title, T.GoldSoft, TextAnchor.MiddleLeft));
            Ui.Text(Ui.Box(_detail, 30, 66, 940, 28), cup.Blurb, TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            // The week at Gus's: what the cup takes of today (its event while a match is unwon, else a single duel's 1).
            DayCostLine(_detail, 650, 20, 320, 46, _state.TagEventFor(index, Math.Max(0, Enumerable.Range(0, cup.Matches.Count).FirstOrDefault(k => !profile.MatchWins.ContainsKey(Circuits.TagKey(index, k))))));
            // The prize pays once per save (JAK-31): a cup whose prize was paid on an earlier lap says so, in grey.
            var prizeLine = cleared ? $"<color={T.GoldHex}>Cleared.</color> A rematch pays {Circuits.RepeatWinDp} DP."
                : prizeDue ? $"You and a partner against two. Clear all {cup.Matches.Count}: <color={T.GoldHex}>+{cup.Prize:N0} DP prize</color>"
                : $"You and a partner against two. Clear all {cup.Matches.Count}. <color={T.TextDimHex}>Prize: {cup.Prize:N0} DP (paid on your first lap)</color>";
            var prize = Ui.Text(Ui.Box(_detail, 30, 94, 940, 28), prizeLine, TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            prize.supportRichText = true;
            DebugPrizeLine = System.Text.RegularExpressions.Regex.Replace(prizeLine, "<.*?>", "");
            DebugCaption = "";
            DebugBondLine = DebugPartnerDeck = "";
            DebugRows.Clear();
            DebugOffDayRows.Clear();
            _rowScouts.Clear();

            // Your partner (‹ › to pick; remembered): anyone you've beaten, or Kit with one of your decks. The deck they
            // bring is a choice too once the bond allows it.
            var partners = _state.TagPartnerChoices();
            Ui.Text(Ui.Box(_detail, 30, 128, 200, 44), "YOUR PARTNER", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            if (partners.Count == 0)
                Ui.Text(Ui.Box(_detail, 230, 128, 740, 44), "Beat a duelist in the circuits first: they can partner you here.", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            else
            {
                int remembered = partners.FindIndex(p => p.Id == profile.TagPartner);
                _partnerIndex = remembered >= 0 ? remembered : Mathf.Clamp(_partnerIndex, 0, partners.Count - 1);
                var partner = partners[_partnerIndex];
                Portraits.Place(Ui.Box(_detail, 900, 100, 70, 80), partner.Id);
                // The partner's select box (PICKERS spec A4): it opens CHOOSE A PARTNER; the arrows went.
                _partnerBox = Picker.SelectBox(_detail, 230, 128, 660, 44, "", () => OpenPartnerPicker(index), "Choose a partner");
                _partnerBox.name = "PartnerBox";
                if (_partnerBox.Find("Label")?.GetComponentInChildren<Text>() is Text partnerLabel)
                {
                    partnerLabel.resizeTextForBestFit = false;
                    partnerLabel.fontSize = UiTheme.Size(TextRole.Body);
                    partnerLabel.text = $"<b>{partner.DisplayName}</b>  <color={T.TextDimHex}>({_partnerIndex + 1} of {partners.Count})</color>";
                    Ui.OneLine(partnerLabel, UiTheme.Floor);
                }

                var decks = _state.PartnerDeckChoices(partner);
                var deck = _state.PartnerDeck(partner);
                Ui.Text(Ui.Box(_detail, 30, 176, 200, 40), "THEIR DECK", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
                if (decks.Count > 1)
                {
                    void PickDeck(int delta)
                    {
                        int at = Math.Max(0, decks.IndexOf(deck));
                        profile.PartnerDecks[partner.Id] = decks[(at + delta + decks.Count) % decks.Count];
                        _state.Save();
                        ShowTagCup(index);
                    }
                    var prev = Ui.BoxButton(_detail, 230, 176, 40, 40, "<", () => PickDeck(-1), TextRole.Label);
                    Ui.Plain(Ui.Text(Ui.Box(_detail, 274, 176, 300, 40), "", TextRole.Body, T.Text), _state.DeckTitle(deck));
                    var next = Ui.BoxButton(_detail, 578, 176, 40, 40, ">", () => PickDeck(1), TextRole.Label);
                    PartnerStepper((RectTransform)prev.transform, (RectTransform)next.transform, PickDeck);
                }
                else Ui.Plain(Ui.Text(Ui.Box(_detail, 230, 176, 388, 40), "", TextRole.Body, T.Text, TextAnchor.MiddleLeft), deck.Length > 0 ? _state.DeckTitle(deck) : "(no deck)");
                // Bond 3's one trade, while it's on offer: a Trade button beside the bond.
                bool trade = !TagPartners.IsShopRegular(partner) && _state.Unlocks.CanTrade(profile, partner.Id);
                DebugBondLine = BondText(TagPartners.Bond(partner, profile));
                DebugPartnerDeck = deck;
                Ui.Text(Ui.Box(_detail, 630, 170, trade ? 230 : 340, 52), DebugBondLine, TextRole.Caption, T.TextQuiet, TextAnchor.MiddleLeft);
                if (trade) Ui.BoxButton(_detail, 866, 178, 104, 36, "Trade", () => ShowTrade(partner), TextRole.Label);
                // Their own deck is their exhibition deck: it plays as built under any list. Your edit of it answers to the
                // list like your decks do, using your cards plus theirs.
                DebugPartnerEditable = false;
                // A gated No Limits build (a champion lap's upgrade) plays as built: no Edit (spec 2.6, no nl- editor deck).
                if (!TagPartners.IsShopRegular(partner) && _state.IsNoLimitsBuild(deck))
                    Ui.Text(Ui.Box(_detail, 30, 222, 560, 36), $"<color={T.GoodHex}>Their No Limits build</color> plays as built.",
                        TextRole.Small, T.Text, TextAnchor.MiddleLeft).supportRichText = true;
                else if (!TagPartners.IsShopRegular(partner) && deck.Length > 0)
                {
                    DebugPartnerEditable = true;
                    bool edited = _state.PartnerEditOf(deck) == partner.Id;
                    Ui.Text(Ui.Box(_detail, 30, 222, 560, 36), edited
                        ? $"<color={T.WarnHex}>Your edit:</color> follows the ban list, like your decks."
                        : $"<color={T.GoodHex}>Their own deck:</color> plays as built, whatever the list.", TextRole.Small, T.Text, TextAnchor.MiddleLeft).supportRichText = true;
                    int after = cup.After;
                    Ui.BoxButton(_detail, 600, 222, 170, 36, "Edit deck", () =>
                    {
                        var name = _state.EditPartnerDeck(partner);
                        if (name == null) { _status.text = $"<color={T.BadHex}>{partner.Name}'s deck can't be edited.</color>"; return; }
                        EditPartnerDeck?.Invoke(name, after);
                    }, TextRole.Label);
                    if (edited)
                        Ui.BoxButton(_detail, 780, 222, 190, 36, "Their own deck", () => { _state.UsePartnersOwnDeck(partner); ShowTagCup(index); }, TextRole.Label);
                }
                // Kit's own deck from the Road (JAK-28) is Kit's exhibition deck too: no Edit (Kit's decks are never edited).
                else if (TagPartners.IsShopRegular(partner) && deck == TagPartners.KitOwnDeck)
                    Ui.Text(Ui.Box(_detail, 30, 222, 560, 36), $"<color={T.GoodHex}>Their own deck:</color> plays as built, whatever the list.",
                        TextRole.Small, T.Text, TextAnchor.MiddleLeft).supportRichText = true;
            }

            // One primary: the first match not won yet gets the red Duel.
            int nextUp = -1;
            for (int k = 0; k < cup.Matches.Count && nextUp < 0; k++) if (!profile.MatchWins.ContainsKey(Circuits.TagKey(index, k))) nextUp = k;
            for (int m = 0; m < cup.Matches.Count; m++)
            {
                // The pair as this save plays them: in a champion lap their champion decks (Circuits.TagOpponents).
                var (lead, second) = circuits.TagOpponents(profile, index, m);
                bool won = profile.MatchWins.ContainsKey(Circuits.TagKey(index, m));
                var row = Ui.Box(_detail, 30, 270 + m * 120, 940, 108);
                Ui.Image(row, won ? T.RowWon : T.RowA);
                // Card Shop Tag Night's unwon matches start on Fridays only (CALENDAR-SPEC 3.6): the row dims, the countdown in
                // the Duel button's place. A won match's rematch stays live on any day.
                var offDay = _state.TagStartBlocked(index, m);
                bool faces = Portraits.Place(Ui.Box(row, 4, 4, 92, 100), lead.Character.Id) | Portraits.Place(Ui.Box(row, 70, 4, 92, 100), second.Character.Id);
                float tx = faces ? 170 : 20;
                var title = $"Match {m + 1}: {lead.Character.Name} & {second.Character.Name}";
                Typography.Strong(Ui.Text(Ui.Box(row, tx, 10, 620 - tx, 34), title, TextRole.Subhead, offDay != null ? T.TextDim : T.Text, TextAnchor.MiddleLeft));
                var deckLine = $"Decks: {_state.DeckTitle(lead.Deck)} + {_state.DeckTitle(second.Deck)}";
                Ui.Text(Ui.Box(row, tx, 44, 620 - tx, 26), deckLine, TextRole.Caption, T.TextFaint, TextAnchor.MiddleLeft);
                if (lead.Character.Intro.Length > 0)
                    Typography.Italic(Ui.Text(Ui.Box(row, tx, 70, 620 - tx, 30), $"“{lead.Character.Intro}”", TextRole.Caption, T.Intro, TextAnchor.UpperLeft));
                // The pair's strength (their decks' mean), then the pay: a rematch pays RepeatWinDp, a first win the champion's
                // bonus once the cup's prize was paid on an earlier lap.
                var stars = StrengthText.Stars(DeckStrength.StarsFor(_state.Ratings, new[] { lead.Deck, second.Deck }), T);
                var pay = won ? $"Won ×{profile.MatchWins[Circuits.TagKey(index, m)]}\nRematch: +{circuits.DuelDp(cup.After, repeat: true)} DP"
                    : prizeDue ? $"First win: +{circuits.TagFirstWinDp(profile, index)} DP"
                    : $"First win: +{circuits.TagFirstWinDp(profile, index)} DP ({(Circuits.IsChampionLap(profile) ? "champion's bonus" : "prize already paid")})";
                var reward = (stars.Length > 0 ? stars + "\n" : "") + pay;
                Ui.Text(Ui.Box(row, 610, 0, 160, 108), reward, TextRole.Small, won ? T.Good : T.Gold).supportRichText = true;
                int cupIndex = index, matchIndex = m;
                if (offDay != null)
                {
                    var wait = Ui.Text(Ui.Box(row, 700, 8, 220, 52), offDay, TextRole.Small, T.TextDim, TextAnchor.MiddleRight);
                    var waitTip = wait.gameObject.AddComponent<TipOnHover>();
                    waitTip.Title = offDay;
                    waitTip.Body = "Close up after a duel to move the day on.";
                    // (Ui.Text draws no raycast target: the tip never showed. Now it does, and the Highlight frame may rest there, C4c.)
                    wait.raycastTarget = true;
                    PadStop(wait);
                    DebugOffDayRows.Add($"{m}:{offDay}");
                }
                else Ui.BoxButton(row, 780, 8, 140, 52, "Duel", () => TryTagDuel(cupIndex, matchIndex), TextRole.Label).targetGraphic.color = m == nextUp ? T.Primary : T.Button;
                var scoutedPair = new List<(string, string)> { (lead.Character.Name, lead.Deck), (second.Character.Name, second.Deck) };
                _rowScouts.Add(scoutedPair);
                DebugRows.Add(new DebugRow
                {
                    Title = title, DeckLine = deckLine, Quote = lead.Character.Intro, Pay = pay.Replace("\n", " "),
                    Stars = DeckStrength.StarsFor(_state.Ratings, new[] { lead.Deck, second.Deck }), Deck = lead.Deck + "+" + second.Deck,
                });
                Ui.BoxButton(row, 780, 64, 140, 38, "Scout", () => ScoutClicked?.Invoke(scoutedPair), TextRole.Label).targetGraphic.color = T.Button;
            }
            DrawYourDeck(270 + cup.Matches.Count * 120 + 14, cup.After);
        }

        private void TryTagDuel(int cup, int match)
        {
            var T = UiTheme.Current;
            // The weekday gate (CALENDAR-SPEC 3.6): an unwon Card Shop Tag Night match waits for Friday.
            if (_state.TagStartBlocked(cup, match) is string offDay)
            {
                _status.text = $"<color={T.BadHex}>{_state.Circuits.TagCups[cup].Name} plays on {offDay}.</color> Close up after a duel to move the day on.";
                return;
            }
            var partners = _state.TagPartnerChoices();
            if (partners.Count == 0) { _status.text = $"<color={T.BadHex}>You need a partner:</color> beat a duelist in the circuits first."; return; }
            var picked = partners[Mathf.Clamp(_partnerIndex, 0, partners.Count - 1)];
            if (_state.PartnerDeck(picked).Length == 0) { _status.text = $"<color={T.BadHex}>{picked.Name} has no deck to bring:</color> build a campaign deck for them first."; return; }
            // Nobody partners you against themselves.
            var (lead, second) = _state.Circuits.TagCups[cup].Matches[match];
            if (picked.Id == lead.Character.Id || picked.Id == second.Character.Id)
            {
                _status.text = $"<color={T.BadHex}>{picked.Name} is on the other team in this match:</color> pick another partner.";
                return;
            }
            var problems = DeckProblems(_state.Circuits.TagCups[cup].After);
            if (problems.Count > 0)
            {
                _status.text = $"<color={T.BadHex}>Your deck isn't ready:</color> {problems[0].Message} Use Edit deck to fix it.";
                return;
            }
            // A deck of yours lent to your partner answers to the list as yours does (era-limited play).
            var lent = _state.PartnerDeck(picked);
            if (_state.ListFor(_state.Circuits.TagCups[cup].After) != null && _library.IsCampaign(lent)
                && _state.Problems(_library.Load(lent), _state.Circuits.TagCups[cup].After) is { Count: > 0 } lentProblems)
            {
                _status.text = $"<color={T.BadHex}>{picked.Name}'s deck ({_state.DeckTitle(lent)}) isn't ready:</color> {lentProblems[0].Message} Edit that deck to fix it.";
                return;
            }
            Close();
            TagDuel?.Invoke(cup, match, partners[Mathf.Clamp(_partnerIndex, 0, partners.Count - 1)].Id);
        }

        // ---- The Format Library -----------------------------------------------------------------------

        /// <summary>The Library's shelf on the left (instead of the map), and the cup shown on the right.</summary>
        private bool _libraryView;
        private int _selectedLibrary = -1;
        private GameObject _districts = null!;
        private Button _circuitsTab = null!, _libraryTab = null!;
        private Text _mapTitle = null!;

        /// <summary>Play a Library cup match: (cup, match). The screen has closed itself.</summary>
        public event Action<int, int>? CupDuel;
        /// <summary>A Library cup's Card Trader button: the trader under that cup's pool.</summary>
        public event Action<int>? CupTrader;
        /// <summary>An "Every Era" round's Duel button (the round's index).</summary>
        public event Action<int>? RoundDuel;
        /// <summary>Story events the screen raises (the Library shown, a cup's panel opened); scenes already seen don't play.</summary>
        public event Action<string[]>? StoryEvents;

        /// <summary>The Library cup shown on the right, or -1 (the editor follows its rules then).</summary>
        public int LibraryCup => _libraryView ? _selectedLibrary : -1;

        private const string CircuitsTitle = "THE CIRCUIT MAP  ·  climb from the local shop to the Gauntlet";
        /// <summary>Remembers the Library was shown (its tab's "new" mark).</summary>
        private const string LibrarySeen = "district:library";
        private const string LibraryHelp =
            "Each cup plays by its year's list and card pool, whatever your campaign's rules. Win one with a deck you built, no loaner and no Ban Passes, for its stamp.";

        /// <summary>The "Circuits | Library" switch over the map (the header has no room left); shown once the Library opens.</summary>
        private void BuildDistricts()
        {
            var box = Ui.Box(_main, 600, 100, 240, 36);
            _districts = box.gameObject;
            _circuitsTab = Ui.BoxButton(box, 0, 0, 104, 36, "Circuits", () => ShowDistrict(false), TextRole.Label);
            _libraryTab = Ui.BoxButton(box, 110, 0, 130, 36, "Library", () => ShowDistrict(true), TextRole.Label);
            _libraryTab.GetComponentInChildren<Text>().supportRichText = true;
            _alleyTab = Ui.BoxButton(box, 250, 0, 140, 36, "Back Alley", () => ShowDistrictView(District.Alley), TextRole.Label);
            _alleyTab.GetComponentInChildren<Text>().supportRichText = true;
            _alleyTab.gameObject.SetActive(false);
            BuildRoadTab(box); // Kit's bus, once the Road opens (CampaignScreen.Road)
            BuildCapsuleTab(box); // Gus's back room, once the capsule opens (CampaignScreen.Capsule)
            _districts.SetActive(false);
        }

        /// <summary>The switch lit for the district shown, and the map's title line.</summary>
        private void ShowDistricts(Profile profile)
        {
            var T = UiTheme.Current;
            LayOutDistricts(profile);
            LayOutRoadTab(profile); // Kit's bus's tab: nothing while the Road is shut (CampaignScreen.Road)
            LayOutCapsuleTab(profile); // the back room's tab, after it: nothing while the capsule is shut (CampaignScreen.Capsule)
            foreach (var (tab, on) in new[] { (_circuitsTab, !_libraryView && !_alleyView), (_libraryTab, _libraryView), (_alleyTab, _alleyView) })
            {
                tab.targetGraphic.color = on ? T.TabOn : T.ButtonOff;
                var label = tab.GetComponentInChildren<Text>();
                label.color = on ? T.Gold : T.TextDim;
                Typography.Weight(label, on);
            }
            _libraryTab.GetComponentInChildren<Text>().text = profile.Seen.Contains(LibrarySeen) ? "Library" : $"Library <color={T.GoodHex}>(new)</color>";
            var library = _state.Library;
            int stamps = library.StampCount(profile);
            _mapTitle.text = _alleyView ? AlleyTitle(profile) : _libraryView
                ? $"THE FORMAT LIBRARY  ·  {library.ClearedCount(profile)}/{library.Cups.Count} cups cleared · {stamps} stamp{(stamps == 1 ? "" : "s")}"
                : CircuitsTitle;
            FitRoadTitle(profile); // the title's room with Kit's bus's tab (CampaignScreen.Road)
            FitCapsuleTitle(profile); // and with the back room's (CampaignScreen.Capsule)
        }

        private void ShowDistrict(bool library) => ShowDistrictView(library ? District.Library : District.Circuits);

        /// <summary>Circuits or the Library (main street), after the alley's district has been left.</summary>
        private void ShowMainStreetDistrict(bool library)
        {
            var profile = _state.Profile;
            if (profile == null || (library && (!profile.LibraryOpen || _state.Library.Cups.Count == 0)) || library == _libraryView) return;
            _libraryView = library;
            if (library && _selectedLibrary < 0) _selectedLibrary = FirstCupToPlay();
            if (library && profile.Seen.Add(LibrarySeen)) _state.Save();
            _status.text = library ? LibraryHelp : CircuitsHelp;
            Refresh();
            ScrollToSelected();
            // The Library's scene the first time, then the cup it opens on.
            // (Scenes show once: a save that cleared every cup before the final existed meets Ilse here.)
            if (library) StoryEvents?.Invoke(new[] { "library" }
                .Concat(_state.Library.FinalOpen(_state.Profile!) ? new[] { "final" } : new string[0])
                .Concat(_selectedLibrary < _state.Library.Cups.Count ? new[] { "open:" + _state.Library.Cups[_selectedLibrary].Name }
                    : _state.Library.FinalOpen(_state.Profile!) ? new[] { "open:" + _state.Library.Final.Name } : new string[0]).ToArray());
        }

        /// <summary>The first cup not cleared yet, in shelf order (the first one when all are).</summary>
        private int FirstCupToPlay()
        {
            // Once the final is open, it's what's next until it's won.
            if (_state.Library.FinalOpen(_state.Profile!) && !_state.Library.FinalCleared(_state.Profile!)) return _state.Library.Cups.Count;
            var order = ShelfOrder();
            var open = order.Where(c => !_state.Library.IsCleared(c, _state.Profile!)).ToList();
            return open.Count > 0 ? open[0] : order.FirstOrDefault();
        }

        /// <summary>The cups by year, oldest first.</summary>
        private List<int> ShelfOrder() =>
            Enumerable.Range(0, _state.Library.Cups.Count).OrderBy(c => _state.Library.Cups[c].Era).ThenBy(c => c).ToList();

        /// <summary>A cup's boss: its last match that isn't the Champion's table.</summary>
        private static CircuitMatch? Boss(Circuit cup) => cup.Matches.LastOrDefault(m => !m.Champion) ?? cup.Matches.LastOrDefault();

        // Sized so the final's plaque and four rows of binders fit the shelf without scrolling.
        private const float BinderWidth = 220, BinderHeight = 160, ShelfStep = 186, PlaqueStep = 116;

        /// <summary>
        /// The Library as a bookcase: one binder per cup, shelved by year three to a shelf, each with its year, its boss, how
        /// many matches you've won, ✓ once cleared and ★ once stamped. Returns the shelf's height.
        /// </summary>
        private float BuildShelf(Profile profile)
        {
            var T = UiTheme.Current;
            var library = _state.Library;
            var order = ShelfOrder();
            // The Unlisted binder after the cups, once it has a page (CampaignScreen.Alley).
            bool unlisted = profile.UnlistedPages.Count > 0;
            int rows = (order.Count + (unlisted ? 1 : 0) + 2) / 3;
            // The Champion's Ladder's plaque under the final's, once the final is won (CampaignScreen.Ladder): the binders move down.
            float shelfTop = ShelfTop(profile);
            float height = Math.Max(_scroll.viewport.rect.height, shelfTop - 12 + rows * ShelfStep + 24);
            Ui.Image(Ui.Box(_circuitList, 0, 0, MapWidth, height), Ui.Hex("#1A140E")).raycastTarget = false;
            for (int r = 0; r < rows; r++)
            {
                // The plank under each shelf.
                float plank = shelfTop + r * ShelfStep + BinderHeight + 2;
                Ui.Image(Ui.Box(_circuitList, 14, plank, MapWidth - 28, 14), Ui.Hex("#5A3F22")).raycastTarget = false;
                Ui.Image(Ui.Box(_circuitList, 14, plank + 14, MapWidth - 28, 4), Ui.Hex("#2E2011")).raycastTarget = false;
            }
            FinalPlaque(profile);
            LadderPlaque(profile);
            for (int k = 0; k < order.Count; k++)
            {
                int index = order[k];
                var cup = library.Cups[index];
                float x = 30 + (k % 3) * 250, y = shelfTop + (k / 3) * ShelfStep;
                bool cleared = library.IsCleared(index, profile), stamped = library.HasStamp(index, profile), selected = index == _selectedLibrary;
                // Each year its own cover color, around the wheel from 2004.
                var cover = Color.HSVToRGB(Mathf.Repeat((cup.Era - 2004) * 0.083f, 1), 0.45f, 0.42f);
                var accent = Color.HSVToRGB(Mathf.Repeat((cup.Era - 2004) * 0.083f, 1), 0.5f, 0.95f);
                // theme: kept, the white selection frame (no frame role is white)
                if (selected) Ui.Image(Ui.Box(_circuitList, x - 4, y - 4, BinderWidth + 8, BinderHeight + 8), Color.white).raycastTarget = false;
                var binder = Ui.Box(_circuitList, x, y, BinderWidth, BinderHeight);
                Ui.Image(binder, cover);
                Ui.Image(Ui.Box(binder, 0, 0, 14, BinderHeight), accent).raycastTarget = false;
                var year = Ui.Text(Ui.Box(binder, 24, 6, 120, 44), cup.Era.ToString(), TextRole.Title, accent, TextAnchor.MiddleLeft);
                Typography.Strong(year);
                year.raycastTarget = false;
                // The marks to earn, dim until earned.
                var tick = Ui.Text(Ui.Box(binder, 148, 8, 32, 36), "✓", TextRole.Heading, cleared ? T.Good : T.Text.WithAlpha(0.18f));
                tick.raycastTarget = false;
                var star = Ui.Text(Ui.Box(binder, 182, 8, 32, 36), "★", TextRole.Heading, stamped ? T.Gold : T.Text.WithAlpha(0.18f));
                star.raycastTarget = false;
                var name = Ui.Text(Ui.Box(binder, 24, 50, 190, 46), cup.Name, TextRole.Small, T.Text, TextAnchor.UpperLeft);
                Typography.Strong(name);
                name.raycastTarget = false;
                if (Boss(cup) is CircuitMatch boss) Portraits.Place(Ui.Box(binder, 142, 84, 72, 72), boss.Character.Id);
                int needed = cup.Matches.Count(m => !m.Champion);
                int won = Enumerable.Range(0, cup.Matches.Count).Count(m => !cup.Matches[m].Champion && library.HasWon(profile, index, m));
                // An engraved binder carries a plate with the deck that won there: gold once stamped, silver before.
                if (Cosmetics.Engraving(profile, library, index) is string plate)
                {
                    // A metal plate: a darker 2px rim, a light top edge, the deck's name stamped in.
                    var rim = Ui.Box(binder, 18, 116, 124, 40);
                    Ui.Image(rim, stamped ? Ui.Hex("#8A6A1E") : Ui.Hex("#7E8691")).raycastTarget = false;
                    var plateBox = Ui.Box(rim, 2, 2, 120, 36);
                    Ui.Image(plateBox, stamped ? Ui.Hex("#D9B24C") : Ui.Hex("#B9C0CB")).raycastTarget = false;
                    Ui.Image(Ui.Box(plateBox, 0, 0, 120, 2), stamped ? Ui.Hex("#F3DC8C") : Ui.Hex("#E6EAF0")).raycastTarget = false;
                    var engraved = Ui.Text(Ui.Box(plateBox, 4, 2, 112, 32), plate, TextRole.Caption, stamped ? Ui.Hex("#20180A") : Ui.Hex("#1E232B"));
                    Typography.Strong(engraved);
                    engraved.horizontalOverflow = HorizontalWrapMode.Wrap;
                    engraved.resizeTextForBestFit = true;
                    engraved.resizeTextMinSize = UiTheme.Floor;
                    engraved.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                    engraved.raycastTarget = false;
                }
                else
                {
                    var progress = Ui.Text(Ui.Box(binder, 24, 124, 120, 28), cleared ? "CLEARED" : $"{won} / {needed} won", TextRole.Small,
                        cleared ? T.Good : T.TextBody, TextAnchor.MiddleLeft);
                    progress.raycastTarget = false;
                }
                Ui.Clickable(binder, () => BinderClicked(index), style: HoverStyle.Tile);
            }
            if (unlisted) UnlistedBinder(profile, 30 + (order.Count % 3) * 250, shelfTop + (order.Count / 3) * ShelfStep);
            return height;
        }

        /// <summary>A binder on the shelf, clicked: its cup on the right, and its scene the first time.</summary>
        private void BinderClicked(int index)
        {
            var cup = _state.Library.Cups[index];
            Sounds.Play("click");
            _selectedLibrary = index;
            _status.text = $"<b>{cup.Name}</b>: your deck answers to {cup.Banlist} and cards out by {PoolMonth(cup.Pool)}, whatever your campaign's rules.";
            Refresh();
            StoryEvents?.Invoke(new[] { "open:" + cup.Name });
        }

        /// <summary>A pool's last month in words ("2005-09" is "September 2005").</summary>
        public static string PoolMonth(string pool) =>
            DateTime.TryParseExact(pool, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var month)
                ? month.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) : pool;

        /// <summary>A cup's panel: its format, its matches (the Champion's table optional), its rewards and your deck under its rules.</summary>
        private void ShowCup(int index)
        {
            var T = UiTheme.Current;
            for (int i = _detail.childCount - 1; i >= 0; i--) Destroy(_detail.GetChild(i).gameObject);
            var profile = _state.Profile!;
            var library = _state.Library;
            if (index == library.Cups.Count && library.Rounds.Count > 0) { ShowFinal(); return; }
            if (index < 0 || index >= library.Cups.Count) return;
            var cup = library.Cups[index];
            var rules = _state.CupRules(index);
            bool cleared = library.IsCleared(index, profile), stamped = library.HasStamp(index, profile);
            bool champion = cup.Matches.Any(m => m.Champion);

            var cupTitle = Ui.Text(Ui.Box(_detail, 30, 20, 300, 46), cup.Name, TextRole.Title, T.LibraryGold, TextAnchor.MiddleLeft);
            Typography.Strong(cupTitle);
            cupTitle.resizeTextForBestFit = true;
            cupTitle.resizeTextMinSize = 16;
            cupTitle.resizeTextMaxSize = UiTheme.Size(TextRole.Title);
            // The cup's Locals (BRACKETS-SPEC): its 8-player bracket once cleared, gold while yours runs here.
            int traderCup = index;
            var (localsLabel, localsOpen, localsRunning) = LocalsButtonState(index);
            var localsButton = Ui.BoxButton(_detail, 336, 20, 144, 44, localsLabel, () => LocalsButtonClicked(traderCup), TextRole.Label);
            localsButton.interactable = localsOpen;
            var localsText = localsButton.GetComponentInChildren<Text>();
            localsText.resizeTextForBestFit = true;
            localsText.resizeTextMinSize = UiTheme.Floor;
            localsText.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            if (localsRunning)
            {
                localsText.color = T.Gold;
                Typography.Strong(localsText);
            }
            // The cup's shop: its era mat and its binder's engraving once cleared, and the Library Trader (tokens for cards
            // out by the cup's pool month).
            var matId = Cosmetics.MatId(cup);
            bool matOn = profile.Mat == matId && profile.Mats.Contains(matId);
            string matLabel = !cleared ? "Clear to unlock" : matOn ? "Era mat ✓" : profile.Mats.Contains(matId) ? "Use era mat" : $"Era mat · {Cosmetics.MatPrice:N0} DP";
            var matButton = Ui.BoxButton(_detail, 486, 20, 150, 44, matLabel, () => { _status.text = MatClicked(traderCup); Refresh(); }, TextRole.Label);
            matButton.interactable = cleared && !matOn;
            DoneOrAction(matButton, matOn);
            var deckTitle = profile.Deck.Length > 0 ? _state.DeckTitle(profile.Deck) : "";
            var engraving = Cosmetics.Engraving(profile, library, index);
            bool engravedHere = engraving != null && engraving == deckTitle;
            // Only a deck of yours that won here can be engraved: say so before the click, not after.
            bool canEngraveThis = Cosmetics.EngraveDecks(profile, library, index).Contains(profile.Deck);
            string engraveLabel = !cleared ? "Clear to unlock" : engravedHere ? "Engraved ✓"
                : !canEngraveThis ? "Win here to engrave"
                : engraving != null ? $"Re-engrave · {Cosmetics.EngravePrice:N0} DP" : $"Engrave · {Cosmetics.EngravePrice:N0} DP";
            var engraveButton = Ui.BoxButton(_detail, 642, 20, 170, 44, engraveLabel, () => { _status.text = EngraveClicked(traderCup); Refresh(); }, TextRole.Label);
            engraveButton.interactable = cleared && !engravedHere;
            DoneOrAction(engraveButton, engravedHere);
            Ui.BoxButton(_detail, 818, 20, 142, 44, $"Card Trader ({profile.Tokens})", () => CupTrader?.Invoke(traderCup), TextRole.Label).targetGraphic.color = T.Button;
            var listLine = Ui.Text(Ui.Box(_detail, 30, 66, _state.Calendar != null ? 610 : 940, 28), $"{cup.Banlist} list · cards out by {PoolMonth(cup.Pool)}"
                + (rules.List == null ? $"  <color={T.BadHex}>(that list isn't installed: no list applies)</color>" : ""), TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            listLine.supportRichText = true;
            if (_state.Calendar != null) Ui.OneLine(listLine, UiTheme.Floor);
            // The week at Gus's: the cup's time (its event until first cleared; then each match is a single duel).
            int cupNext = Enumerable.Range(0, cup.Matches.Count).Where(k => !library.HasWon(profile, index, k)).DefaultIfEmpty(0).First();
            DayCostLine(_detail, 650, 66, 320, 28, _state.CupEventFor(index, cupNext));
            Ui.Text(Ui.Box(_detail, 30, 94, 940, 26),
                cleared ? $"<color={T.GoodHex}>✓ Cleared.</color> Replay any match: +{Library.RepeatWinDp} DP a win."
                    : $"Win every match{(champion ? " (the Champion's table is optional)" : "")}: <color={T.GoldHex}>+{cup.Prize:N0} DP prize and +{Library.ClearTokens} Card Tokens</color>",
                TextRole.Small, T.Text, TextAnchor.MiddleLeft).supportRichText = true;
            Ui.Text(Ui.Box(_detail, 30, 120, 940, 24),
                stamped ? $"<color={T.GoldHex}>★ Format Master stamp earned.</color>"
                    : $"★ Format Master stamp: win every match{(champion ? ", the Champion's table too," : "")} with a deck you built, no loaner, no Ban Passes: +{Library.StampTokens} Card Token.",
                TextRole.Caption, T.Warn, TextAnchor.MiddleLeft).supportRichText = true;

            // One primary: the first match not won yet gets the red Duel (the Champion's table once the rest are won).
            int nextUp = -1;
            for (int k = 0; k < cup.Matches.Count && nextUp < 0; k++) if (!cup.Matches[k].Champion && !library.HasWon(profile, index, k)) nextUp = k;
            for (int k = 0; k < cup.Matches.Count && nextUp < 0; k++) if (!library.HasWon(profile, index, k)) nextUp = k;
            // Five matches (a Champion's table) take shorter rows to leave room for your deck.
            float step = Math.Min(128, 560f / Math.Max(1, cup.Matches.Count)), rowHeight = step - 12;
            for (int m = 0; m < cup.Matches.Count; m++)
            {
                var match = cup.Matches[m];
                var c = match.Character;
                var key = library.Key(index, m);
                bool won = library.HasWon(profile, index, m);
                var row = Ui.Box(_detail, 30, 150 + m * step, 940, rowHeight);
                Ui.Image(row, won ? T.RowWon : match.Champion ? T.RowChampion : T.RowA);
                float tx = Portraits.Place(Ui.Box(row, 6, 4, 110, rowHeight - 8), c.Id) ? 124 : 20;
                // The panel's header says the table is optional; a long name and title shrink to fit rather than cut off.
                var title = match.Champion ? $"<color={T.VioletHex}>Champion's table:</color> {c.DisplayName}" : $"Match {m + 1}: {c.DisplayName}";
                var head = Ui.Text(Ui.Box(row, tx, 8, 600 - tx + 20, 34), title, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(head);
                head.supportRichText = true;
                head.resizeTextForBestFit = true;
                head.resizeTextMinSize = 15;
                head.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
                Ui.Text(Ui.Box(row, tx, 42, 600 - tx + 20, 26), $"Deck: {_state.DeckTitle(match.Deck)} · {c.StyleSummary}", TextRole.Caption, T.TextFaint, TextAnchor.MiddleLeft);
                var intro = c.IntroFor(cup.Matches.Take(m).Any(earlier => earlier.Character.Id == c.Id));
                if (intro.Length > 0 && rowHeight >= 104)
                    Typography.Italic(Ui.Text(Ui.Box(row, tx, 70, 600 - tx + 20, rowHeight - 74), $"“{intro}”", TextRole.Caption, T.Intro, TextAnchor.UpperLeft));
                // Same numbers as the results screen; ★ marks a win that counts toward the stamp.
                var reward = won ? $"Won ×{profile.LibraryWins[key]}{(profile.LibraryBuilt.Contains(key) ? $" <color={T.GoldHex}>★</color>" : "")}\nRematch: +{Library.RepeatWinDp} DP"
                                 : $"First win: +{Library.WinDp + Circuits.FirstWinBonus} DP";
                Ui.Text(Ui.Box(row, 610, 0, 160, rowHeight), reward, TextRole.Small, won ? T.Good : T.Gold).supportRichText = true;
                int cupIndex = index, matchIndex = m;
                Ui.BoxButton(row, 780, 8, 140, rowHeight / 2 - 4, "Duel", () => TryCupDuel(cupIndex, matchIndex), TextRole.Label).targetGraphic.color = m == nextUp ? T.Primary : T.Button;
                var scouted = new List<(string, string)> { (c.Name, match.Deck) };
                Ui.BoxButton(row, 780, rowHeight / 2 + 8, 140, rowHeight / 2 - 14, "Scout", () => ScoutClicked?.Invoke(scouted), TextRole.Label).targetGraphic.color = T.Button;
            }

            DrawYourDeck(150 + cup.Matches.Count * step + 14, DeckProblems(rules), d => DeckProblemsOf(d, rules));
        }

        /// <summary>
        /// A cup match's Duel: your deck has to be legal under the cup's rules, unless there's a loaner to borrow (the versus
        /// screen offers one then, and won't start with a deck of yours that isn't legal).
        /// </summary>
        private void TryCupDuel(int cup, int match)
        {
            var T = UiTheme.Current;
            var problems = DeckProblems(_state.CupRules(cup));
            if (problems.Count > 0 && _state.LoanerDecks().Count == 0)
            {
                _status.text = $"<color={T.BadHex}>Your deck isn't ready for this cup:</color> {problems[0].Message} Use Edit deck to fix it.";
                return;
            }
            Close();
            CupDuel?.Invoke(cup, match);
        }

        // ---- Library Locals (brackets) ---------------------------------------------------------------------------------

        /// <summary>
        /// A cup's Locals button: the entry dialog (or, while this cup's bracket runs, the bracket screen). The screen stays
        /// open under the dialog.
        /// </summary>
        public event Action<int>? LocalsClicked;

        /// <summary>
        /// The Locals button's label, whether it can be pressed, and whether this cup's bracket runs: "Clear to unlock",
        /// "Locals · 1,000" (pressed short of DP it says why), "Locals: Semi-final ▶" while yours runs here, or why not
        /// ("Goat Cup Locals running").
        /// </summary>
        private (string label, bool open, bool running) LocalsButtonState(int cup)
        {
            var profile = _state.Profile!;
            var library = _state.Library;
            if (Brackets.RunningAt(profile, library, cup))
            {
                var b = profile.Bracket!;
                return (b.Done ? "Locals: results ▶" : $"Locals: {b.RoundName(b.CurrentRound())} ▶", true, true);
            }
            var blocked = Brackets.EnterBlocked(profile, library, cup);
            bool shortOfDp = blocked != null && profile.Bracket == null && library.IsCleared(cup, profile)
                             && library.Cups[cup].Locals.Count == Brackets.LocalsPerCup && profile.Dp < Brackets.LocalsEntry;
            return blocked == null || shortOfDp ? ($"Locals · {Brackets.LocalsEntry:N0}", true, false) : (blocked!, false, false);
        }

        private void LocalsButtonClicked(int cup)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            var blocked = Brackets.EnterBlocked(profile, _state.Library, cup);
            if (!Brackets.RunningAt(profile, _state.Library, cup) && blocked != null)
            {
                Sounds.Play("error");
                _status.text = $"<color={T.BadHex}>{blocked}</color> Locals: 8 players, single elimination; you're seed 1 as the cup's champion.";
                return;
            }
            LocalsClicked?.Invoke(cup);
        }

        /// <summary>For automated checks: a cup's Locals button label.</summary>
        public string DebugLocalsLabel(int cup) => LocalsButtonState(cup).label;

        /// <summary>For automated checks: a cup's Locals button, as clicked.</summary>
        public void DebugLocals(int cup) => LocalsButtonClicked(cup);

        /// <summary>For automated checks: opens the campaign on the Library, showing a cup.</summary>
        public void DebugShowLibrary(int cup)
        {
            Open();
            if (_state.Profile?.LibraryOpen != true) return;
            _libraryView = true;
            _selectedLibrary = cup;
            Refresh();
        }

        /// <summary>For automated play: the "Circuits | Library" switch, as clicked (the Library's scenes the first time).</summary>
        public void DebugShowDistrict(bool library)
        {
            Open();
            ShowDistrict(library);
        }

        /// <summary>For automated play: a cup's binder on the shelf, as clicked (its scene the first time).</summary>
        public void DebugClickBinder(int cup)
        {
            if (cup >= 0 && cup < _state.Library.Cups.Count) BinderClicked(cup);
        }

        /// <summary>For automated play: a cleared cup's Era mat button, as clicked; the status line after.</summary>
        public string DebugCupMat(int cup)
        {
            var note = MatClicked(cup);
            _status.text = note;
            Refresh();
            return note;
        }

        /// <summary>A cup panel button that's done (green with its ✓, not clickable) or an action (the panel's plain button).</summary>
        private static void DoneOrAction(Button button, bool done)
        {
            var T = UiTheme.Current;
            button.targetGraphic.color = done ? T.ButtonDone : T.Button;
            if (done) button.GetComponentInChildren<Text>().color = T.Good;
        }

        /// <summary>
        /// A cleared cup's Engrave button: engraves its binder with your deck (the one shown under the cup), if it has won a
        /// match there; again with another deck at the full price. What happened, for the status line.
        /// </summary>
        private string EngraveClicked(int cup)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            var library = _state.Library;
            var title = profile.Deck.Length > 0 ? _state.DeckTitle(profile.Deck) : "";
            var why = Cosmetics.EngraveBlocked(profile, library, cup, profile.Deck, title);
            if (why != null || !Cosmetics.Engrave(profile, library, cup, profile.Deck, title))
            {
                Sounds.Play("error");
                return $"<color={T.BadHex}>Can't engrave the {library.Cups[cup].Name} binder: {why}.</color>";
            }
            Sounds.Play("token");
            _state.Save();
            Refresh();
            bool gold = library.HasStamp(cup, profile);
            return $"<color={T.GoodHex}>Engraved the {library.Cups[cup].Name} binder with {title} for {Cosmetics.EngravePrice:N0} DP.</color> "
                   + (gold ? "A gold plate: the cup is stamped." : "A silver plate; it turns gold with the cup's Format Master stamp.");
        }

        /// <summary>For automated checks: a cleared cup's Engrave button, as clicked; the status line after.</summary>
        public string DebugEngrave(int cup) => EngraveClicked(cup);

        // ---- The "Every Era" final ---------------------------------------------------------------------------------------

        /// <summary>
        /// The final's plaque over the shelf: locked with the cups still to clear, then its rounds as six pips, then won.
        /// Clicking it shows the final's panel.
        /// </summary>
        private void FinalPlaque(Profile profile)
        {
            var T = UiTheme.Current;
            var library = _state.Library;
            if (library.Rounds.Count == 0) return;
            bool open = library.FinalOpen(profile), won = library.FinalCleared(profile), selected = _selectedLibrary == library.Cups.Count;
            const float x = 30, y = 12, w = 720, h = 104;
            // theme: kept, the white selection frame (no frame role is white)
            if (selected) Ui.Image(Ui.Box(_circuitList, x - 4, y - 4, w + 8, h + 8), Color.white).raycastTarget = false;
            // A gold frame (dull while locked) around the plaque: the shelf's centerpiece.
            var frame = Ui.Box(_circuitList, x, y, w, h);
            Ui.Image(frame, open ? Ui.Hex("#D9B24C") : Ui.Hex("#5A5040"));
            var plaque = Ui.Box(frame, 2, 2, w - 4, h - 4);
            Ui.Image(plaque, open ? Ui.Hex("#3A2E14") : Ui.Hex("#2A2620"));
            var title = Ui.Text(Ui.Box(plaque, 20, 6, 320, 50), library.Final.Name.ToUpperInvariant(), TextRole.Title, open ? T.GoldSoft : new Color(0.7f, 0.66f, 0.58f), TextAnchor.MiddleLeft);
            Typography.Strong(title);
            title.raycastTarget = false;
            if (!open)
            {
                var locked = Ui.Text(Ui.Box(plaque, 250, 18, 90, 24), "LOCKED", TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft);
                Typography.Strong(locked);
                locked.raycastTarget = false;
            }
            int cleared = library.ClearedCount(profile), roundsWon = Enumerable.Range(0, library.Rounds.Count).Count(r => library.FinalWon(profile, r));
            var line = !open ? $"The final · clear every cup to open it ({cleared} of {library.Cups.Count})"
                : won ? $"<color={T.GoodHex}>✓ Won.</color> Every era, on its own terms"
                : $"The final · six eras, decks you built · {roundsWon} of {library.Rounds.Count} rounds won";
            // theme: kept, the plaque's warm line (Library material, no role)
            var sub = Ui.Text(Ui.Box(plaque, 20, 60, 580, 30), line, TextRole.Small, new Color(0.88f, 0.86f, 0.8f), TextAnchor.MiddleLeft);
            sub.supportRichText = true;
            sub.raycastTarget = false;
            // One pip per round, labelled with its year: won (gold), next (gold outline), to come (dim).
            int next = library.FinalNext(profile);
            for (int r = 0; r < library.Rounds.Count; r++)
            {
                bool roundWon = library.FinalWon(profile, r), isNext = open && r == next;
                var pip = Ui.Box(plaque, 360 + r * 40, 16, 34, 32);
                Ui.Image(pip, roundWon || isNext ? Ui.Hex(roundWon ? "#D9B24C" : "#FFC940") : Ui.Hex("#3A3428")).raycastTarget = false;
                if (isNext) Ui.Image(Ui.Box(pip, 2, 2, 30, 28), Ui.Hex("#3A2E14")).raycastTarget = false;
                var era = library.Cups[library.Rounds[r].Cup].Era;
                var year = Ui.Text(pip, era >= 1000 ? "'" + (era % 100).ToString("00") : "?", TextRole.Caption,
                    roundWon ? Ui.Hex("#20180A") : isNext ? Ui.Hex("#FFC940") : new Color(1, 1, 1, open ? 0.6f : 0.35f));
                Typography.Strong(year);
                year.raycastTarget = false;
            }
            Portraits.Place(Ui.Box(plaque, w - 112, 0, 100, 100), "ilse");
            Ui.Clickable(plaque, () =>
            {
                Sounds.Play("click");
                _selectedLibrary = library.Cups.Count;
                Refresh();
                if (open) StoryEvents?.Invoke(new[] { "open:" + library.Final.Name });
            }, style: HoverStyle.Tile);
        }

        /// <summary>
        /// The final's panel: its rules, its prize, and its six rounds in order (won, next with the red Duel, or waiting for
        /// the one before), each a cup's boss under that cup's list and pool; your deck checked against the next round.
        /// </summary>
        private void ShowFinal()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            var library = _state.Library;
            bool open = library.FinalOpen(profile), won = library.FinalCleared(profile);
            int next = library.FinalNext(profile);
            Typography.Strong(Ui.Text(Ui.Box(_detail, 30, 14, 700, 54), library.Final.Name, TextRole.Title, T.GoldSoft, TextAnchor.MiddleLeft));
            Portraits.Place(Ui.Box(_detail, 820, 4, 140, 140), "ilse");
            Ui.Text(Ui.Box(_detail, 30, 66, 940, 28), "Duchess Ilse's final: six eras in order, each under its own list and card pool.", TextRole.Small,
                T.TextMuted, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(_detail, 30, 94, 940, 26),
                won ? $"<color={T.GoodHex}>✓ Won.</color> Replay any round: +{Library.RepeatWinDp} DP a win."
                    : !open ? $"<color={T.TextDimHex}>Opens when every cup is cleared ({library.ClearedCount(profile)} of {library.Cups.Count}).</color>"
                    : $"Win all six: <color={T.GoldHex}>+{library.Final.Prize:N0} DP prize and +{Library.FinalTokens} Card Tokens</color>",
                TextRole.Small, T.Text, TextAnchor.MiddleLeft).supportRichText = true;
            // The week at Gus's: an Every Era run takes the whole day until the final is won (then each round is a single duel).
            if (open) DayCostLine(_detail, 350, 94, 460, 26, _state.RoundEventFor(Math.Max(0, next))); // ends at 810: Ilse's portrait starts at 820
            Ui.Text(Ui.Box(_detail, 30, 120, 940, 24), "Your own decks only: no loaners, no Ban Passes. A lost round is played again; won rounds stay won.",
                TextRole.Caption, T.Warn, TextAnchor.MiddleLeft).supportRichText = true;
            const float step = 96, rowHeight = 86;
            for (int r = 0; r < library.Rounds.Count; r++)
            {
                var round = library.Rounds[r];
                var c = round.Match.Character;
                var cup = library.Cups[round.Cup];
                bool roundWon = library.FinalWon(profile, r), playable = library.CanPlayRound(profile, r);
                var row = Ui.Box(_detail, 30, 150 + r * step, 940, rowHeight);
                Ui.Image(row, roundWon ? T.RowWon : playable ? T.RowPlayable : T.RowB);
                float tx = Portraits.Place(Ui.Box(row, 6, 4, 78, rowHeight - 8), c.Id) ? 96 : 20;
                var head = Ui.Text(Ui.Box(row, tx, 6, 600 - tx + 20, 32), $"Round {r + 1} · {cup.Era}: {c.DisplayName}", TextRole.Label, T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(head);
                head.resizeTextForBestFit = true;
                head.resizeTextMinSize = 14;
                head.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
                var about = Ui.Text(Ui.Box(row, tx, 40, 600 - tx + 20, 24), $"{_state.DeckTitle(round.Match.Deck)} · {cup.Banlist} list · cards out by {PoolMonth(cup.Pool)}", TextRole.Caption,
                    T.TextFaint, TextAnchor.MiddleLeft);
                about.resizeTextForBestFit = true;
                about.resizeTextMinSize = UiTheme.Floor;
                about.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                var key = library.FinalKey(r);
                // While the final is locked, the rows are its lineup only: no states, no Duel buttons.
                int roundIndex = r;
                if (open)
                {
                    var state = roundWon ? $"Won ×{profile.LibraryWins[key]}" : playable ? "Next" : $"Win round {r} first";
                    Ui.Text(Ui.Box(row, 610, 0, 160, rowHeight), state, TextRole.Small, roundWon ? T.Good : playable ? T.Gold : T.TextDim).supportRichText = true;
                    var duel = Ui.BoxButton(row, 780, 6, 140, rowHeight / 2 - 4, "Duel", () => { Close(); RoundDuel?.Invoke(roundIndex); }, TextRole.Label);
                    duel.targetGraphic.color = r == next && playable ? T.Primary : T.Button;
                    duel.interactable = playable;
                    if (!playable) duel.GetComponentInChildren<Text>().color = T.Text.WithAlpha(0.35f);
                }
                var scouted = new List<(string, string)> { (c.Name, round.Match.Deck) };
                Ui.BoxButton(row, 780, rowHeight / 2 + 6, 140, rowHeight / 2 - 10, "Scout", () => ScoutClicked?.Invoke(scouted), TextRole.Label).targetGraphic.color = T.Button;
            }
            // Your deck against the next round (the first, once it's won), by the round's versus check: a deck you built
            // (no loaner, custom or not), legal there with no Ban Passes.
            int against = next >= 0 ? next : 0;
            DrawYourDeck(150 + library.Rounds.Count * step + 8, _state.RoundProblems(profile.Deck, against), d => _state.RoundProblems(d, against));
        }

        /// <summary>Shows the Library on a cup (or the final, at Cups.Count) the next time the screen opens.</summary>
        public void SelectLibrary(int index)
        {
            _libraryView = true;
            _selectedLibrary = index;
        }

        /// <summary>For automated checks: the final's plaque, as clicked (its panel, and its story when open).</summary>
        public void DebugClickFinalPlaque()
        {
            var library = _state.Library;
            _libraryView = true;
            _selectedLibrary = library.Cups.Count;
            Refresh();
            if (library.FinalOpen(_state.Profile!)) StoryEvents?.Invoke(new[] { "open:" + library.Final.Name });
        }

        /// <summary>For automated checks: an "Every Era" round's Duel button, as clicked (if it can be played).</summary>
        public void DebugRoundDuel(int round)
        {
            if (!_state.Library.CanPlayRound(_state.Profile!, round)) return;
            Close();
            RoundDuel?.Invoke(round);
        }

        /// <summary>For automated checks: a Library cup's Card Trader button, as clicked.</summary>
        public void DebugCupTrader(int cup) => CupTrader?.Invoke(cup);

        /// <summary>For automated play: a Library cup match's Duel button. Null when the duel starts, else what the screen said.</summary>
        public string? DebugTryCupDuel(int cup, int match)
        {
            _status.text = "";
            TryCupDuel(cup, match);
            return IsOpen ? _status.text : null;
        }

        /// <summary>For automated checks: scrolls the map (1 = top, 0 = bottom).</summary>
        public void DebugScrollMap(float position) => _scroll.verticalNormalizedPosition = position;

        /// <summary>For automated checks: shows a Tag Cup.</summary>
        public void DebugShowTagCup(int cup)
        {
            Open();
            _selectedCup = cup;
            Refresh();
        }

        /// <summary>For automated play: a Tag Cup match's Duel button. Null when the duel starts, else what the screen said.</summary>
        public string? DebugTryTagDuel(int cup, int match)
        {
            _status.text = "";
            TryTagDuel(cup, match);
            return IsOpen ? _status.text : null;
        }

        // ---- The partner Picker (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md B.4, A4) ---------------------------------

        private RectTransform? _partnerBox;

        /// <summary>
        /// CHOOSE A PARTNER: one group, AVAILABLE (A-Z), each with the deck they'd bring and their bond; a pick is your partner
        /// (saved) and the cup redraws, as a step of the arrows did. Their deck stays a stepper under it.
        /// </summary>
        private void OpenPartnerPicker(int cup)
        {
            var profile = _state.Profile;
            if (profile == null || _detail == null) return;
            var partners = _state.TagPartnerChoices();
            if (partners.Count == 0) return;
            // The partner the cup shows (the remembered one, else the one the page fell back on: a save that never chose has none).
            int remembered = partners.FindIndex(p => p.Id == profile.TagPartner);
            var shown = partners[remembered >= 0 ? remembered : Mathf.Clamp(_partnerIndex, 0, partners.Count - 1)];
            var items = partners.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id, StringComparer.Ordinal).Select(p =>
            {
                var deck = _state.PartnerDeck(p);
                var bond = BondText(TagPartners.Bond(p, profile));
                var partner = p;
                return new PickerItem
                {
                    Id = p.Id, Title = p.Name, Second = deck.Length > 0 ? _state.DeckTitle(deck) : "(no deck)", Group = "AVAILABLE", SearchWords = p.Title,
                    Right = TagPartners.IsShopRegular(p) ? "your pick" : bond.Split(new[] { " · " }, StringSplitOptions.None)[0], Tone = PickerTone.Muted,
                    Preview = () => PartnerPreview(partner, deck, bond),
                };
            }).ToList();
            var spec = new PickerSpec
            {
                Id = "tag.partner", Title = "CHOOSE A PARTNER", CurrentId = shown.Id, Items = items, Noun = "partners",
                Empty = "Beat a duelist in the circuits first: they can partner you here.",
            };
            Picker.Open(_detail, spec, id =>
            {
                int at = partners.FindIndex(p => p.Id == id);
                if (at < 0 || _state.Profile is not Profile now) return;
                _partnerIndex = at;
                now.TagPartner = id;
                _state.Save();
                ShowTagCup(cup);
            });
        }

        /// <summary>The partner Picker's preview: who they are, how they play, the deck they'd bring and the bond.</summary>
        private string PartnerPreview(Ygo.Engine.AI.Personality p, string deck, string bond)
        {
            var lines = new List<string>();
            if (p.Title.Length > 0) lines.Add(p.Title);
            lines.Add("Plays: " + p.StyleSummary + ".");
            lines.Add("Their deck: " + (deck.Length > 0 ? _state.DeckTitle(deck) : "none yet"));
            lines.Add("");
            lines.Add(bond.Length > 0 ? char.ToUpperInvariant(bond[0]) + bond.Substring(1) + "." : "");
            return string.Join("\n", lines).TrimEnd();
        }

        /// <summary>For checks: the centre on screen of the Tag Cup's partner box (null when not drawn), and opening it as a click does.</summary>
        public Vector2? DebugPartnerBoxOnScreen => _partnerBox != null && _partnerBox.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, _partnerBox.TransformPoint(_partnerBox.rect.center)) : (Vector2?)null;
        public void DebugOpenPartnerPicker() { if (_selectedCup >= 0) OpenPartnerPicker(_selectedCup); }

        /// <summary>
        /// For automated play: on the shown Tag Cup, ‹ › until <paramref name="partnerId"/> is the partner, then ‹ › under
        /// THEIR DECK until it's <paramref name="deck"/> (when given and offered). The partner and deck shown after.
        /// </summary>
        public (string partner, string deck) DebugPickPartner(string partnerId, string? deck = null)
        {
            var partners = _state.TagPartnerChoices();
            int at = partners.FindIndex(p => p.Id == partnerId);
            if (at >= 0 && _state.Profile != null)
            {
                _partnerIndex = at;
                _state.Profile.TagPartner = partnerId;
                if (deck != null && _state.PartnerDeckChoices(partners[at]).Contains(deck)) _state.Profile.PartnerDecks[partnerId] = deck;
                _state.Save();
                if (_selectedCup >= 0) ShowTagCup(_selectedCup);
            }
            var shown = partners.ElementAtOrDefault(Mathf.Clamp(_partnerIndex, 0, Math.Max(0, partners.Count - 1)));
            return (shown?.Id ?? "", shown == null ? "" : _state.PartnerDeck(shown));
        }

        /// <summary>For automated play: the status line at the bottom.</summary>
        public string StatusText => _status.text;

        /// <summary>For automated play: the Edit deck button (the editor opens with the shown circuit's ban list).</summary>
        public void DebugEditDeck() => EditDeck?.Invoke(_state.Profile!.Deck);

        /// <summary>The circuit shown on the right (for a Tag Cup, the circuit whose rules it follows).</summary>
        public int Selected => _selectedCup >= 0 ? _state.Circuits.TagCups[_selectedCup].After : _selected;

        /// <summary>For automated checks: opens the campaign showing a circuit, even a locked one.</summary>
        public void DebugShowCircuit(int index)
        {
            Open();
            _selected = index;
            _selectedCup = -1; // as clicking the circuit on the map does
            ShowCircuit(index);
        }

        private List<DeckProblem> DeckProblems(int circuit) => DeckProblems(_state.Rules(circuit));

        private List<DeckProblem> DeckProblems(FormatRules rules) => DeckProblemsOf(_state.Profile!.Deck, rules);

        private void TryDuel(int circuit, int match)
        {
            var T = UiTheme.Current;
            var problems = DeckProblems(circuit);
            if (problems.Count > 0)
            {
                _status.text = $"<color={T.BadHex}>Your deck isn't ready:</color> {problems[0].Message} Use Edit deck to fix it.";
                return;
            }
            Close();
            Duel?.Invoke(circuit, match);
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>The partner bond line in plainer words: "beaten 1x · 2 more wins: pick their deck" reads
        /// "beaten once · 2 more wins to pick their deck".</summary>
        private static string BondText(string bond)
        {
            bond = System.Text.RegularExpressions.Regex.Replace(bond, @"^beaten (\d+)x",
                m => m.Groups[1].Value == "1" ? "beaten once" : $"beaten {m.Groups[1].Value} times");
            return bond.Replace(": pick their deck", " to pick their deck");
        }

        // ---- The week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md 3.5-3.7, section 10; part D) -----------------------
        //
        // The day strip sits in the status row at the bottom, right end (the bar keeps the wallet's 314 px, and there's no
        // notice slot under it): the chip at (1486, 1020, 260x46), Close up at (1760, 1020, 120x46) under Menu's column, and the
        // status line shortened to 40..1472. The turn's note gets a box of its own over the status line (40, 1014, 1432x58),
        // in front of the hover help, until its OK, the next click or key on the campaign screen, or the screen closing. Shown in
        // every view of the screen (circuits, Library, Back Alley) while the calendar runs; nothing of it while it's off.

        private const float DayStripX = 1486, DayStripY = 1020;
        /// <summary>Overtime's button (DAYTIME-SPEC 13.1, Stage D2): 220x46 between the chip and Close up; the chip moves left by this while it shows.</summary>
        private const float OvertimeWidth = 220, OvertimeShift = OvertimeWidth + 14;
        /// <summary>The Weekend Cup's button (WEEKEND-CUP-UI 1.1): 180x46, 14 left of the chip; the status line and the note end 14 short of it.</summary>
        private const float CupWidth = 180;
        private CalendarChip? _dayChip;
        /// <summary>The day strip's layer (the chip, Overtime, Close up, the Weekend Cup's button, the note): a Highlight zone of its own.</summary>
        private RectTransform? _dayStrip;
        private Button? _cup;
        private RectTransform? _cupUnderline, _cupBadge;
        private Text? _cupBadgeText;
        private TipOnHover? _cupTip;
        /// <summary>The strip's Weekend Cup button: opens the cup's screen (it never confirms; WEEKEND-CUP-UI 1.1).</summary>
        public event Action? WeekendCupClicked;
        /// <summary>For checks: the cup button shown, its label, its box (canvas space), the underline and badge shown, its tooltip, a screen point on it.</summary>
        public bool DebugCupShown => _cup != null && _cup.gameObject.activeSelf;
        public string DebugCupLabel => _cup != null ? _cup.GetComponentInChildren<Text>().text : "";
        public Rect DebugCupRect => _cup != null && _cup.gameObject.activeSelf ? CanvasRect((RectTransform)_cup.transform) : default;
        public Text? DebugCupText => _cup != null ? _cup.GetComponentInChildren<Text>() : null;
        public bool DebugCupUnderline => _cupUnderline != null && _cupUnderline.gameObject.activeSelf && DebugCupShown;
        public string DebugCupBadge => _cupBadge != null && _cupBadge.gameObject.activeSelf && DebugCupShown && _cupBadgeText != null ? _cupBadgeText.text : "";
        public string DebugCupTip => _cupTip == null ? "" : $"{_cupTip.Title} | {_cupTip.Body}";
        public Vector2? DebugCupOnScreen => _cup != null && _cup.gameObject.activeInHierarchy ? OnScreen((RectTransform)_cup.transform, 0.5f) : null;
        /// <summary>For checks: Close up's box (canvas space) and the status line's box as laid out now.</summary>
        public Rect DebugStatusRect => CanvasRect(_status.rectTransform);
        private Button? _closeUp, _overtime;
        private RectTransform? _dayNote, _dayNoteTextBox, _dayNoteOk;
        private Text? _dayNoteText;
        private bool _closeUpArmed, _overtimeArmed;
        private int _noteShownAt = -1, _closeUpDisarmedAt = -1, _overtimeDisarmedAt = -1, _roadCostCheck;
        /// <summary>The chip's x as laid out now (DayStripX, or DayStripX - OvertimeShift while Overtime shows).</summary>
        private float _dayChipX = DayStripX;
        /// <summary>The strip's leftmost element's x (the Weekend Cup's button while it shows, else the chip).</summary>
        private float _dayStripLeft = DayStripX;

        /// <summary>For checks: the day note as last shown (tags out), and whether it shows now.</summary>
        public string DebugDayNote { get; private set; } = "";
        public bool DebugDayNoteShown => _dayNote != null && _dayNote.gameObject.activeSelf;
        /// <summary>For checks: the chip (null while the calendar is off), Close up, and the question Close up last asked.</summary>
        public CalendarChip? DebugDayChip => _dayChip != null && _dayChip.gameObject.activeSelf ? _dayChip : null;
        public bool DebugCloseUpShown => _closeUp != null && _closeUp.gameObject.activeSelf;
        public string DebugCloseUpPrompt { get; private set; } = "";
        /// <summary>For checks: the gated Tag Cup rows last drawn ("match:countdown"), the last cost line drawn on a panel.</summary>
        public List<string> DebugOffDayRows { get; } = new List<string>();
        public string DebugDayCost { get; private set; } = "";
        /// <summary>For checks: the cost line on the Road's screen as last drawn, and how many turns the screen has played.</summary>
        public string DebugRoadCost { get; private set; } = "";
        public int DebugTurnsShown { get; private set; }

        /// <summary>For checks: Close up's button as clicked.</summary>
        public void DebugCloseUp() => CloseUpClicked();

        /// <summary>For checks: Overtime's button shown, its label now, the question it last asked; the button as clicked; its box.</summary>
        public bool DebugOvertimeShown => _overtime != null && _overtime.gameObject.activeSelf;
        public string DebugOvertimeLabel => _overtime != null ? _overtime.GetComponentInChildren<Text>().text : "";
        public string DebugOvertimePrompt { get; private set; } = "";
        public void DebugOvertime() => OvertimeClicked();
        public Rect DebugOvertimeRect => _overtime != null && _overtime.gameObject.activeSelf ? CanvasRect((RectTransform)_overtime.transform) : default;
        public Text? DebugOvertimeText => _overtime != null ? _overtime.GetComponentInChildren<Text>() : null;
        /// <summary>For checks that click for real: screen points (pixels, bottom-left origin) of Overtime, Close up and the note's empty left part.</summary>
        public Vector2? DebugOvertimeOnScreen => _overtime != null && _overtime.gameObject.activeInHierarchy ? OnScreen((RectTransform)_overtime.transform, 0.5f) : null;
        public Vector2? DebugCloseUpOnScreen => _closeUp != null && _closeUp.gameObject.activeInHierarchy ? OnScreen((RectTransform)_closeUp.transform, 0.5f) : null;
        public Vector2? DebugNoteOnScreen => _dayNote != null ? OnScreen(_dayNote, 0.02f) : null;

        /// <summary>A mouse's left button went down this frame over <paramref name="button"/> (shown and active).</summary>
        private static bool PressedOn(Button? button)
        {
            if (button == null || !button.gameObject.activeInHierarchy) return false;
            var rt = (RectTransform)button.transform;
            var canvas = rt.GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device.enabled && device is UnityEngine.InputSystem.Mouse m && m.leftButton.wasPressedThisFrame
                    && RectTransformUtility.RectangleContainsScreenPoint(rt, m.position.ReadValue(), cam))
                    return true;
            return false;
#else
            return Input.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, cam);
#endif
        }

        private static Vector2 OnScreen(RectTransform rt, float fx)
        {
            var r = rt.rect;
            var canvas = rt.GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(new Vector2(r.xMin + r.width * fx, r.center.y)));
        }

        /// <summary>For checks: the boxes of the status line, the chip, Close up and the note (canvas space, 1920x1080).</summary>
        public (Rect status, Rect chip, Rect closeUp, Rect note) DebugDayStripRects =>
            (CanvasRect(_status.rectTransform), _dayChip != null ? CanvasRect(_dayChip.Box) : default, _closeUp != null ? CanvasRect((RectTransform)_closeUp.transform) : default,
             _dayNote != null ? CanvasRect(_dayNote) : default);

        private static Rect CanvasRect(RectTransform rt) => new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y, rt.sizeDelta.x, rt.sizeDelta.y);

        /// <summary>Build's: the chip, Close up and the note box (hidden until a save with a running calendar shows).</summary>
        private void BuildDayStrip()
        {
            _dayChip = null;
            _closeUp = null;
            _overtime = null;
            _cup = null;
            _cupUnderline = null;
            _cupBadge = null;
            _cupBadgeText = null;
            _cupTip = null;
            _dayNote = null;
            _dayNoteTextBox = null;
            _dayNoteOk = null;
            _dayNoteText = null;
            _closeUpArmed = false;
            _overtimeArmed = false;
            _dayChipX = DayStripX;
            _dayStrip = null;
            if (_state.Schedule.IsEmpty) return;
            var T = UiTheme.Current;
            // The strip's things in a layer of their own over the whole screen (the same rect as the root, so every place is as
            // it was): the controller's Highlight style makes it a zone, so the header's d-pad moves never jump down to it (C4c).
            _dayStrip = Ui.Stretched("DayStrip", _root, Vector2.zero, Vector2.one);
            _dayChip = CalendarChip.Create(_dayStrip, DayStripX, DayStripY);
            _dayChip.gameObject.SetActive(false);
            _closeUp = Ui.BoxButton(_dayStrip, DayStripX + CalendarChip.Width + 14, DayStripY, 120, 46, "Close up", CloseUpClicked, TextRole.Label);
            _closeUp.name = "CloseUpButton";
            _closeUp.targetGraphic.color = T.Button;
            var label = _closeUp.GetComponentInChildren<Text>();
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = UiTheme.Floor;
            label.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            var tip = _closeUp.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Close up";
            tip.Body = "End the day now: tomorrow comes. Pays nothing.";
            _closeUp.gameObject.SetActive(false);
            // Overtime (Stage D2): 14 after the moved chip, 14 short of Close up; shown only while buyable.
            _overtime = Ui.BoxButton(_dayStrip, DayStripX - OvertimeShift + CalendarChip.Width + 14, DayStripY, OvertimeWidth, 46, "Overtime", OvertimeClicked, TextRole.Label);
            _overtime.name = "OvertimeButton";
            _overtime.targetGraphic.color = T.Button;
            var otLabel = _overtime.GetComponentInChildren<Text>();
            otLabel.resizeTextForBestFit = true;
            otLabel.resizeTextMinSize = Mathf.Max(UiTheme.Floor, UiTheme.Size(TextRole.Small));
            otLabel.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            var otTip = _overtime.gameObject.AddComponent<TipOnHover>();
            otTip.Title = "Overtime";
            otTip.Body = "One more time today, once a day, in the Late part. It buys time, not prizes. Nothing refunds it.";
            _overtime.gameObject.SetActive(false);
            // The Weekend Cup (WEEKEND-CUP-UI 1.1): 14 left of the chip, shown while CupShownToday(); a gold underline while a duel
            // of yours waits today, a NEW DAY-style badge while packs are owed. It only opens the cup's screen: no confirm.
            _cup = Ui.BoxButton(_dayStrip, DayStripX - 14 - CupWidth, DayStripY, CupWidth, 46, "Weekend Cup", () => WeekendCupClicked?.Invoke(), TextRole.Label);
            _cup.name = "WeekendCupButton";
            _cup.targetGraphic.color = T.Button;
            var cupLabel = _cup.GetComponentInChildren<Text>();
            cupLabel.resizeTextForBestFit = false;
            _cupUnderline = Ui.Box(_cup.transform, 0, 43, CupWidth, 3);
            Ui.Image(_cupUnderline, T.Highlight).raycastTarget = false;
            _cupBadge = Ui.Box(_cup.transform, 106, -14, 74, 22);
            Ui.Image(_cupBadge, T.Deep).raycastTarget = false;
            _cupBadgeText = Ui.Text(_cupBadge, "", TextRole.Caption, T.Gold);
            Typography.Strong(_cupBadgeText);
            _cupBadgeText.raycastTarget = false;
            _cupTip = _cup.gameObject.AddComponent<TipOnHover>();
            _cupTip.Title = "Weekend Cup";
            _cup.gameObject.SetActive(false);
            float width = DayStripX - 14 - 40;
            // (The note stays on the root, not in the strip's layer: shown, it goes on top of everything on the hub, a panel's scrim
            // included, as it always did; its own Highlight zone keeps the header's moves from jumping down to it.)
            _dayNote = Ui.Box(_root, 40, 1014, width, 58);
            _dayNote.name = "DayNote";
            Ui.Pane(_dayNote, T.Panel);
            Ui.Image(Ui.Box(_dayNote, 0, 0, 4, 58), T.Gold).raycastTarget = false;
            _dayNoteTextBox = Ui.Box(_dayNote, 16, 2, width - 16 - 74, 54);
            _dayNoteText = Ui.Text(_dayNoteTextBox, "", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            _dayNoteText.supportRichText = true;
            _dayNoteText.resizeTextForBestFit = true;
            _dayNoteText.resizeTextMinSize = UiTheme.Floor;
            _dayNoteText.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            _dayNoteText.raycastTarget = false;
            var ok = Ui.BoxButton(_dayNote, width - 66, 11, 56, 36, "OK", DismissDayNote, TextRole.Label);
            ok.targetGraphic.color = T.Button;
            _dayNoteOk = (RectTransform)ok.transform;
            _dayNote.gameObject.SetActive(false);
        }

        /// <summary>
        /// The strip's x positions: the chip at DayStripX, or 234 further left while Overtime shows (13.1); the status line and the
        /// note end 14 short of the chip either way. Close up never moves.
        /// </summary>
        private void LayDayStrip(bool overtime, bool cup = false)
        {
            if (_dayChip == null) return;
            _dayChipX = overtime ? DayStripX - OvertimeShift : DayStripX;
            _dayChip.Box.anchoredPosition = new Vector2(_dayChipX, _dayChip.Box.anchoredPosition.y);
            // The Weekend Cup's button 14 left of the chip; the strip's leftmost element is the one the text ends 14 short of.
            float cupX = _dayChipX - 14 - CupWidth;
            if (_cup != null) ((RectTransform)_cup.transform).anchoredPosition = new Vector2(cupX, -DayStripY);
            _dayStripLeft = cup ? cupX : _dayChipX;
            float width = _dayStripLeft - 14 - 40;
            if (_dayNote != null) _dayNote.sizeDelta = new Vector2(width, _dayNote.sizeDelta.y);
            if (_dayNoteTextBox != null) _dayNoteTextBox.sizeDelta = new Vector2(width - 16 - 74, _dayNoteTextBox.sizeDelta.y);
            if (_dayNoteOk != null) _dayNoteOk.anchoredPosition = new Vector2(width - 66, _dayNoteOk.anchoredPosition.y);
        }

        /// <summary>The chip and Close up as the day stands (none without a save or a running calendar).</summary>
        private void ShowDayStrip(Profile? profile)
        {
            if (_dayChip == null || _closeUp == null) return;
            var c = profile == null ? null : _state.Calendar;
            _dayChip.gameObject.SetActive(c != null);
            PadStop(_dayChip.Box); // (its tooltip's stop for the Highlight frame: CalendarChip.Create adds it; a check's mutant takes it off)
            // The status line gives the strip its room only while the strip shows (the starter screen's long help keeps 1840).
            // Overtime (Stage D2) shows only while it can be bought now; the chip makes room for it.
            string? otBlocked = c != null ? _state.OvertimeBlocked() : "The calendar is off";
            bool canOt = c != null && _overtime != null && otBlocked == null;
            if (_overtime != null) _overtime.gameObject.SetActive(canOt);
            if (!canOt) _overtimeArmed = false;
            // The Weekend Cup's button (WEEKEND-CUP-UI 1.2): its label, underline, badge and tooltip as the day stands.
            var cupLook = c != null ? WeekendScreen.Strip(_state) : default;
            bool cupShown = c != null && _cup != null && cupLook.Shown;
            if (_cup != null)
            {
                _cup.gameObject.SetActive(cupShown);
                if (cupShown)
                {
                    var cupLabel = _cup.GetComponentInChildren<Text>();
                    cupLabel.fontSize = UiTheme.Size(TextRole.Label);
                    cupLabel.text = cupLook.Label;
                    Ui.OneLine(cupLabel, Mathf.Max(UiTheme.Floor, UiTheme.Size(TextRole.Small)));
                    _cupUnderline!.gameObject.SetActive(cupLook.Underline);
                    _cupBadge!.gameObject.SetActive(cupLook.Packs > 0);
                    _cupBadgeText!.text = cupLook.Packs > 99 ? "99+ PACKS" : cupLook.Packs == 1 ? "1 PACK" : $"{cupLook.Packs} PACKS";
                    _cupTip!.Body = cupLook.Tip;
                }
            }
            LayDayStrip(canOt, cupShown);
            _status.rectTransform.sizeDelta = new Vector2(c != null ? _dayStripLeft - 14 - 40 : 1840, _status.rectTransform.sizeDelta.y);
            // (Best fit 14-16 once the strip can take room from it: WEEKEND-CUP-UI 9.)
            _status.resizeTextForBestFit = c != null;
            _status.resizeTextMinSize = UiTheme.Floor;
            _status.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            if (c == null)
            {
                _closeUp.gameObject.SetActive(false);
                DismissDayNote();
                return;
            }
            if (canOt) _overtime!.GetComponentInChildren<Text>().text = _overtimeArmed ? "Sure?" : $"Overtime · {_state.OvertimePrice().ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} DP";
            var day = c.Today;
            var body = new List<string>();
            if (day.Line.Length > 0) body.Add(day.Line);
            var holding = c.Holding ? c.HoldingName : null;
            var slot = c.Slot;
            if (c.FirstDay) body.Add($"The first day runs through the {(_state.Schedule.FirstDayUntil.Length > 0 ? _state.Schedule.FirstDayUntil : "Beginner Circuit")}");
            else body.Add(slot != null ? $"{slot.Name} · {c.TimeLeft} of {c.DayTime} time left today" : $"{c.TimeLeft} of {c.DayTime} time left today");
            // The days of this week already won (All Week Long's clue, for everyone); how many are missing is never said. A day keeps its tick on its line.
            var wonDays = profile!.Career.WonDays(CampaignState.SecretsMutant("wonstale") ? profile.Career.ChallengeWeek : c.Week);
            if (wonDays.Count > 0 && !CampaignState.SecretsMutant("wondays")) body.Add($"Won this week: {string.Join(" · ", wonDays.Select(d => GameCalendar.DayName(d).Substring(0, 3) + "\u00A0✓"))}");
            if (wonDays.Count == 7 && CampaignState.SecretsMutant("tiplong")) body.AddRange(Enumerable.Repeat("Won this week", 60));
            if (holding != null) body.Add($"{holding} is on: the day waits until it's done");
            // Stage D2 (13.1, 5.2): Late's Last call, and why Overtime isn't offered while it's Overtime's part of the day.
            if (_state.LastCallShown() is LastCallOffer lastCall && !lastCall.Bought) body.Add("Late: Gus's last call is on");
            if (otBlocked != null && (otBlocked.StartsWith("Overtime waits until ", StringComparison.Ordinal)
                                      || otBlocked.StartsWith("Overtime is ", StringComparison.Ordinal) && otBlocked.EndsWith(" DP", StringComparison.Ordinal)))
                body.Add(otBlocked);
            // The short Friday (owner decision 7): a weekday-only event on today and not started yet.
            foreach (var e in _state.Schedule.Events.Where(e => e.Days.Count > 0 && e.Days.Contains(c.Weekday) && !e.Target.EndsWith(":*", StringComparison.Ordinal)))
            {
                int cup = _state.Circuits.TagCups.ToList().FindIndex(t => CalendarEvents.TagCup(t) == e.Target);
                bool leak = cup >= 0 && _state.Circuits.TagCups[cup].Hidden && CampaignState.SecretsMutant("cupleak");
                if (c.State.Events.ContainsKey(e.Target) || !leak && !CalendarEvents.InProgress(profile!, _state.Circuits, _state.Library, e.Target)) continue;
                if (cup >= 0 && !leak && !_state.Circuits.IsTagCupOpen(cup, profile!)) continue;
                // (A hidden cup's day isn't named after it, and it isn't only "tonight".)
                body.Add(cup >= 0 && _state.Circuits.TagCups[cup].Hidden ? $"{_state.Circuits.TagCups[cup].Name} is on all day: start it before your time runs out"
                    : $"{c.Today.Name} is tonight: start {c.EventName(e.Target)} before your time runs out");
            }
            // The Weekend Cup (WEEKEND-CUP-UI 1.2, 8.2): Friday's "Tomorrow: ...", a too-early Saturday's "opens after you clear ...".
            if (WeekendScreen.ChipLine(_state) is string cupLine) body.Add(cupLine);
            // The parts of the day (DAYTIME-SPEC 4.5, 4.6, 13.1): the four parts, who's in now.
            if (slot != null)
            {
                body.Add($"{string.Join(" · ", _state.Daytime.Slots.Select(s => s.Name))}. Each counted duel moves the day on.");
                var inNow = _state.InNow().Select(id => _state.DayCastName(id)).ToList();
                if (inNow.Count > 0) body.Add($"In now: {string.Join(", ", inNow)}");
            }
            // Stage 2, last: today's daily and where it stands ("Today: Trap Day · ... · met, pays after one more duel"; read only).
            if (_state.DailyTipLine() is string daily) body.Add(daily);
            var look = _state.SlotLookNow();
            _dayChip.Set(GameCalendar.ShortName(c.Weekday), day.Name, c.TimeLeft, holding != null && c.TimeLeft == 0,
                $"{GameCalendar.DayName(c.Weekday)}, {day.Name}", string.Join("\n", body),
                _state.SlotLine(), c.DayTime, look != null ? Hex(look.Pip) : (Color?)null);
            bool canClose = c.CloseUpBlocked() == null;
            _closeUp.gameObject.SetActive(canClose);
            if (!canClose) _closeUpArmed = false;
            _closeUp.GetComponentInChildren<Text>().text = _closeUpArmed ? "Sure?" : "Close up";
        }

        /// <summary>
        /// Open's last step: a day that turned since the screen last showed one (or an old save's first look) plays its turn:
        /// the chip's flip, ring and NEW DAY tag, the note, one dayturn line from Gus, then the day marked seen and saved (3.7).
        /// </summary>
        private void CalendarOnOpen()
        {
            var c = _state.Calendar;
            ShowDayStrip(_state.Profile);
            bool turned = c != null && _dayChip != null && c.DaysSinceSeen > 0;
            SlotOnOpen(c, turned);
            // The cup's news without a turn (a round's result, the cut): once, in gold, as the turn's note (WEEKEND-CUP-UI 7.1). On a
            // turn SinceLastNote() already ends with it.
            if (!turned && c != null && _dayChip != null && _state.TakeCupNews() is string cupNews && cupNews.Length > 0)
                ShowDayNote($"<color={UiTheme.Current.GoldHex}>{cupNews}</color>");
            if (!turned || c == null || _dayChip == null) return;
            var note = _state.SinceLastNote();
            var gus = _state.DayTurnLine();
            var T = UiTheme.Current;
            ShowDayNote($"<color={T.GoldHex}>{note}</color>" + (gus != null ? $"\n<color={T.TextSoftHex}>{gus}</color>" : ""));
            _dayChip.PlayTurn();
            DebugTurnsShown++;
            _state.MarkDaySeen();
        }

        private void ShowDayNote(string text)
        {
            if (_dayNote == null || _dayNoteText == null) return;
            _dayNoteText.text = text;
            DebugDayNote = System.Text.RegularExpressions.Regex.Replace(text, "<.*?>", "");
            _dayNote.gameObject.SetActive(true);
            // (-padcheck's mutant m:notelayer: the note inside the strip's layer, under the panels, as the first C4c build had it.)
            var noteLayer = DebugPadMutant == "m:notelayer" && _dayStrip != null ? _dayStrip : _root;
            if (_dayNote.parent != noteLayer) _dayNote.SetParent(noteLayer, false);
            _dayNote.SetAsLastSibling();
            _status.enabled = false; // the note has the row until it goes
            _noteShownAt = Time.frameCount;
        }

        /// <summary>The note goes (its OK, the next action, the screen closing); the status line is back.</summary>
        private void DismissDayNote()
        {
            if (_dayNote != null && _dayNote.gameObject.activeSelf) _dayNote.gameObject.SetActive(false);
            if (_status != null) _status.enabled = true;
            if (_closeUpArmed)
            {
                _closeUpArmed = false;
                _closeUpDisarmedAt = Time.frameCount;
                if (_closeUp != null) _closeUp.GetComponentInChildren<Text>().text = "Close up";
            }
            if (_overtimeArmed)
            {
                _overtimeArmed = false;
                _overtimeDisarmedAt = Time.frameCount;
                if (_overtime != null) _overtime.GetComponentInChildren<Text>().text = $"Overtime · {_state.OvertimePrice().ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} DP";
            }
            _dayChip?.HideTag();
        }

        /// <summary>
        /// Overtime (DAYTIME-SPEC 5.2, 13.1): the first click asks in the note ("One more time today for 1,500 DP? It buys time,
        /// not prizes."), the second buys (CampaignState.BuyOvertime: the engine spends, the state saves). Then the strip shows
        /// 5 pips and "Late · overtime", and one "overtime" line from Gus in the note when there is one.
        /// </summary>
        private void OvertimeClicked()
        {
            if (_state.Calendar == null || _state.Profile == null || _overtime == null) return;
            if (_state.OvertimeBlocked() is string why) { _status.text = why; ShowDayStrip(_state.Profile); return; }
            bool armed = _overtimeArmed || _overtimeDisarmedAt == Time.frameCount;
            var price = _state.OvertimePrice().ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            if (!armed)
            {
                if (_closeUpArmed) DismissDayNote(); // (one question at a time)
                DebugOvertimePrompt = $"One more time today for {price} DP? It buys time, not prizes.";
                ShowDayNote($"<color={UiTheme.Current.WarnHex}>{DebugOvertimePrompt}</color> Click Sure? to buy.");
                _overtimeArmed = true;
                _overtime.GetComponentInChildren<Text>().text = "Sure?";
                return;
            }
            _overtimeArmed = false;
            DismissDayNote();
            if (!_state.BuyOvertime()) { _status.text = _state.OvertimeBlocked() ?? "Overtime couldn't be bought."; ShowDayStrip(_state.Profile); return; }
            Refresh();
            ShowDayStrip(_state.Profile);
            if (_state.OvertimeLine() is string line) ShowDayNote($"<color={UiTheme.Current.TextSoftHex}>{line}</color>");
        }

        /// <summary>
        /// Close up (3.5): asks once per save ("Close up for the day? ..."), and every time while an event holds the day (its
        /// warning); the question shows in the note, and a second click closes. Then the day turns, saved, and the screen
        /// shows the new day at once.
        /// </summary>
        private void CloseUpClicked()
        {
            var c = _state.Calendar;
            if (c == null || _state.Profile is not Profile profile) return;
            if (c.CloseUpBlocked() is string why) { _status.text = why; return; }
            bool armed = _closeUpArmed || _closeUpDisarmedAt == Time.frameCount;
            var prompt = c.CloseUpPrompt();
            // Stage 2 (7.4): what Close up forfeits is always asked, even after the one-time question was seen.
            var forfeit = _state.CloseUpForfeit();
            if (forfeit != null) prompt = prompt == null ? $"Close up for the day? {forfeit}" : $"{prompt} {forfeit}";
            if (prompt != null && !armed)
            {
                if (_overtimeArmed) DismissDayNote(); // (one question at a time)
                DebugCloseUpPrompt = prompt;
                profile.Seen.Add(GameCalendar.CloseUpSeenKey);
                // (With a forfeit the note is long: the button reading "Sure?" says the rest.)
                ShowDayNote($"<color={UiTheme.Current.WarnHex}>{prompt}</color>" + (forfeit == null ? " Click Sure? to close up." : ""));
                _closeUpArmed = true;
                _closeUp!.GetComponentInChildren<Text>().text = "Sure?";
                return;
            }
            if (prompt == null) DebugCloseUpPrompt = "";
            _closeUpArmed = false;
            DismissDayNote();
            if (!_state.CloseUp()) return;
            _openFrame = Time.frameCount; // (the new day's look fades in, as on an Open)
            Refresh();
            CalendarOnOpen();
        }

        // ---- The parts of the day on the map (docs/dev/DAYTIME-SPEC-2026-12-02.md 4.5, 4.6; Stage D1) ---------------------
        //
        // Each band picture gets two full-size overlays on top (a wash: white at the slot's wash colour and alpha; a shade: black
        // at the slot's shade), over the locked tint and any mod map. The screen keeps the slot it last showed (memory only):
        // a different one crossfades both layers over 0.6 s (none on the first show after launch), Gus's intro line plays once a
        // save (Seen daytime:intro), else one slotturn line.

        private const float SlotFade = 0.6f;
        private readonly List<(Image wash, Image shade)> _slotLayers = new List<(Image, Image)>();
        private Color _mapWash = new Color(1, 1, 1, 0);
        private float _mapShade;
        private string? _slotShown;
        private Coroutine? _slotFadeRun;

        /// <summary>For checks: the map's wash (colour with alpha) and shade as drawn now, a fade running, fades played, the slot last shown.</summary>
        public (Color wash, float shade) DebugMapLook => (_mapWash, _mapShade);
        public bool DebugSlotFading => _slotFadeRun != null;
        public int DebugSlotFades { get; private set; }
        public string? DebugSlotShown => _slotShown;
        /// <summary>For checks: the band pictures' overlay layers alive now.</summary>
        public int DebugSlotLayers => _slotLayers.Count(l => l.wash != null && l.shade != null);
        /// <summary>For checks: the slot lines shown on this screen (intro and slotturn), oldest first.</summary>
        public List<string> DebugSlotLines { get; } = new List<string>();
        /// <summary>For checks: forget the slot last shown (as after a launch: the next show draws at once).</summary>
        public void DebugForgetSlot() { _slotShown = null; }
        /// <summary>For checks: a redraw that isn't an Open (as a map node's click), and the first band picture's layers' look.</summary>
        public void DebugRefresh() => Refresh();
        public (Color wash, float shade)? DebugLayerLook
        {
            get
            {
                _slotLayers.RemoveAll(l => l.wash == null || l.shade == null);
                return _slotLayers.Count == 0 ? null : (_slotLayers[_slotLayers.Count - 1].wash.color, _slotLayers[_slotLayers.Count - 1].shade.color.a);
            }
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

        /// <summary>The look the map should show now: the slot's wash and shade; none while slots are off.</summary>
        private (Color wash, float shade) SlotLookTarget()
        {
            if (_state.SlotLookNow() is not SlotLook look) return (new Color(1, 1, 1, 0), 0);
            var wash = Hex(look.Wash);
            wash.a = Mathf.Clamp01(look.WashAlpha);
            return (wash, Mathf.Clamp01(look.Shade));
        }

        /// <summary>The frame Open last ran in: a map built then waits for SlotOnOpen (its fade from the look shown before).</summary>
        private int _openFrame = -1;

        /// <summary>
        /// BuildMap's: the wash and the shade over one band picture. Built by an Open, they take the look drawn now (SlotOnOpen
        /// then fades or sets it); built by any other redraw (a click, a panel's Refresh), the current slot's look, which then
        /// counts as shown (a later Open neither fades to it nor says its line again). A fade running is left to finish.
        /// </summary>
        private void AddSlotLayers(RectTransform region, float w, float h)
        {
            NoteSlotOnRedraw();
            var wash = Ui.Image(Ui.Box(region, 0, 0, w, h), _mapWash);
            wash.name = "SlotWash";
            var shade = Ui.Image(Ui.Box(region, 0, 0, w, h), new Color(0, 0, 0, _mapShade));
            shade.name = "SlotShade";
            wash.raycastTarget = shade.raycastTarget = false;
            _slotLayers.Add((wash, shade));
        }

        /// <summary>A redraw that isn't an Open shows the current slot at once (the look, or a band's own picture for it): it
        /// then counts as shown, so a later Open neither fades to it nor says its line again.</summary>
        private void NoteSlotOnRedraw()
        {
            _slotLayers.RemoveAll(l => l.wash == null || l.shade == null);
            if (Time.frameCount != _openFrame && _slotFadeRun == null && IsOpen && _state.Profile != null)
            {
                var id = _state.Calendar?.Slot?.Id ?? "";
                var (tw, ts) = SlotLookTarget();
                if (_slotShown != id || _mapWash != tw || !Mathf.Approximately(_mapShade, ts)) DrawSlotLook(tw, ts);
                _slotShown = id;
            }
        }

        /// <summary>For checks: draw every band with its plain picture under the wash (the path a band without slot pictures
        /// takes), and the bands the last map drew with a picture of their own for the part of the day (JAK-70).</summary>
        public bool DebugPlainMapPictures;
        public List<string> DebugSlotPictures { get; } = new List<string>();

        private void DrawSlotLook(Color wash, float shade)
        {
            _mapWash = wash;
            _mapShade = shade;
            _slotLayers.RemoveAll(l => l.wash == null || l.shade == null);
            foreach (var (w, s) in _slotLayers)
            {
                w.color = wash;
                s.color = new Color(0, 0, 0, shade);
            }
        }

        /// <summary>
        /// CalendarOnOpen's: the map's look for the slot now (a crossfade when it differs from the one last shown, none on the
        /// first show after launch), and Gus's intro or one slotturn line in the note (not on a day's turn: that has its own).
        /// </summary>
        private void SlotOnOpen(GameCalendar? c, bool turned)
        {
            var slot = c?.Slot;
            var id = slot?.Id ?? "";
            var (wash, shade) = SlotLookTarget();
            bool changed = _slotShown != null && _slotShown != id;
            if (_slotFadeRun != null) { StopCoroutine(_slotFadeRun); _slotFadeRun = null; }
            if (changed && !FxSettings.ReducedMotion && isActiveAndEnabled) _slotFadeRun = StartCoroutine(FadeSlot(_mapWash, _mapShade, wash, shade));
            else DrawSlotLook(wash, shade);
            if (changed) DebugSlotFades++;
            _slotShown = id;
            if (slot == null || c == null || _state.Profile is not Profile profile || turned) return;
            string? line = null;
            // The intro (4.6): the first slot past the first one shown on a day after the first, once a save.
            if (slot.From > 0 && c.Day >= 1 && !profile.Seen.Contains(Ygo.Engine.Campaign.Daytime.IntroSeen))
            {
                profile.Seen.Add(Ygo.Engine.Campaign.Daytime.IntroSeen);
                line = $"{_state.DayCastName("old-gus")}: “{slot.Name} already. {IntroRest}”";
            }
            else if (changed)
            {
                var picked = _state.Voice.Pick(ShopVoice.SlotTurnHook, profile, _state.Circuits, new Dictionary<string, string>());
                // The afternoon pool opens with the intro's own words: heard once already, so take the next.
                if (picked != null && picked.Text.EndsWith(IntroRest, StringComparison.Ordinal))
                    picked = _state.Voice.Pick(ShopVoice.SlotTurnHook, profile, _state.Circuits, new Dictionary<string, string>());
                if (picked != null && picked.Text.Length > 0)
                    line = picked.IsLabel ? picked.Text : $"{_state.DayCastName(picked.Speaker)}: “{picked.Text}”";
            }
            if (line == null) return;
            _state.Save();
            DebugSlotLines.Add(line);
            ShowDayNote($"<color={UiTheme.Current.TextSoftHex}>{line}</color>");
        }

        private const string IntroRest = "Each pip's a part of the day, and some folks keep hours.";

        private System.Collections.IEnumerator FadeSlot(Color fromWash, float fromShade, Color toWash, float toShade)
        {
            // A layer at alpha 0 keeps its colour out of the blend: fade the colour from the other end's.
            if (fromWash.a <= 0) fromWash = new Color(toWash.r, toWash.g, toWash.b, 0);
            if (toWash.a <= 0) toWash = new Color(fromWash.r, fromWash.g, fromWash.b, 0);
            float start = Time.unscaledTime;
            for (float t = 0; t < SlotFade; t = Time.unscaledTime - start)
            {
                float k = Mathf.SmoothStep(0, 1, t / SlotFade);
                DrawSlotLook(Color.Lerp(fromWash, toWash, k), Mathf.Lerp(fromShade, toShade, k));
                yield return null;
            }
            DrawSlotLook(toWash, toShade);
            _slotFadeRun = null;
        }

        /// <summary>A cost line on a panel (3.6): Small, right-aligned, T.TextMuted (T.Warn when it's more than what's left).</summary>
        private void DayCostLine(RectTransform parent, float x, float y, float w, float h, string? eventId)
        {
            if (_state.Calendar == null) return;
            var text = _state.CostText(eventId);
            if (text.Length == 0) return;
            var T = UiTheme.Current;
            var line = Ui.Text(Ui.Box(parent, x, y, w, h), text, TextRole.Small, _state.CostOverflows(eventId) ? T.Warn : T.TextMuted, TextAnchor.MiddleRight);
            line.raycastTarget = false;
            Ui.OneLine(line, UiTheme.Floor);
            DebugDayCost = text;
        }

        /// <summary>
        /// Update's: the note goes at the next click or key (not while the chip's turn plays: that input skips it), and the
        /// Road's offer and versus get their cost line (the run takes the whole day; drawn here so the Road's screens stay as built).
        /// </summary>
        private void CalendarUpdate()
        {
            // A press on the armed button (Overtime's or Close up's "Sure?") keeps the question: its click lands on the release,
            // a later frame, and must find it still armed. Any other press, key or pad button dismisses and disarms.
            // (Not keys typed into an open Picker: they're its search.)
            if (_dayNote != null && _dayNote.gameObject.activeSelf && IsOpen && Time.frameCount > _noteShownAt + 1 && !Picker.AnyOpen
                && !(_dayChip != null && _dayChip.Playing) && CalendarChip.AnyInput()
                && !(_overtimeArmed && PressedOn(_overtime)) && !(_closeUpArmed && PressedOn(_closeUp)))
                DismissDayNote();
            if (_state.Calendar == null || !RoadShown || ++_roadCostCheck % 5 != 0) return;
            bool offer = RoadButtons.Keys.Any(k => k.StartsWith("rent:", StringComparison.Ordinal)), duel = RoadButtons.ContainsKey("duel");
            if (!offer && !duel) return;
            for (int i = 0; i < _roadBody.childCount; i++)
                if (_roadBody.GetChild(i).name == "DayCost") return;
            var text = _state.CostText(CalendarEvents.Road);
            if (text.Length == 0) return;
            var T = UiTheme.Current;
            var box = offer ? Ui.Box(_roadBody, 1020, 800, 420, 56) : Ui.Box(_roadBody, 560, 230 + 656, 800, 30);
            box.name = "DayCost";
            var line = Ui.Text(box, text, TextRole.Small, _state.CostOverflows(CalendarEvents.Road) ? T.Warn : T.TextMuted, offer ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
            line.raycastTarget = false;
            Ui.OneLine(line, UiTheme.Floor);
            DebugRoadCost = text;
        }
    }
}
