using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Gus's Weekend Cup (docs/dev/WEEKEND-CUP-UI-2026-12-02.md; DAYTIME-SPEC 13.3): a full screen in the bracket screen's frame
    /// (sort 13) with three tabs. Enter: the open rooms, the room's eight seats (the same draw the entry makes), your own decks,
    /// what every place pays (all below the entry), the entry and cost lines, and Enter (one click spends, as the bracket entry
    /// dialogs). Rounds: Saturday's standings and tables, or Sunday's top four as a tree. Board: your last 12 weeks. Collect
    /// opens the prize packs owed at the counter with the shop's pack-opening view. The screen only reads the cup and calls
    /// CampaignState's cup members: it never spends, pays or records a duel itself.
    /// </summary>
    public sealed class WeekendScreen : MonoBehaviour, IPadSource, IPadScreen
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string N(int n) => n.ToString("N0", Inv);

        private CampaignState _state = null!;
        private DeckLibrary _library = null!;
        private ShopScreen? _shop;
        private RectTransform _root = null!, _view = null!;
        private int _tab, _pickedTab = -1;
        private bool _tree, _treePicked;
        private string _room = "", _deck = "", _message = "", _gus = "", _gusFor = "";
        private int _gusTab = -1;
        private readonly List<(string what, RectTransform box)> _boxes = new List<(string, RectTransform)>();
        private Button? _enter, _collect, _duel;
        private Text? _reason, _cost;
        private bool _collectPrimary;

        /// <summary>Duel: your match now (D3 starts it: <c>StartCupDuel</c>); Back: the campaign screen; Scout: a seat's report.</summary>
        public event Action? DuelClicked, BackClicked;
        public event Action<BracketEntrant>? ScoutClicked;
        /// <summary>Enter went through (fee paid and saved by CampaignState.EnterCup): the screen already shows the rounds.</summary>
        public event Action? Entered;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        public void Init(CampaignState state, DeckLibrary library, ShopScreen? shop)
        {
            _state = state;
            _library = library;
            _shop = shop;
            _root = Ui.Overlay(transform, "Weekend", 13);
            _view = Ui.Stretched("View", _root, Vector2.zero, Vector2.one);
            _root.gameObject.SetActive(false);
            // The deck editor asks whether a deck is the cup's locked one (WEEKEND-CUP-UI 8.1).
            DeckEditor.CupLocked = deck => _state.CupDeckLocked(deck);
#if ENABLE_INPUT_SYSTEM
            // The controller's Highlight style (C4c, E.10.4): the screen names itself, one zone over its view (the view stays, its
            // children are remade on every Refresh), its start the big button, else the tab shown.
            PadFocus.AddSource(this);
            PadFocus.Register(this);
            PadFocus.Zones(_root, new PadZone { Id = "weekend", Area = _view, StartAt = PadStart });
#endif
        }

        /// <summary>Opens on the table's tab (2.1); <paramref name="message"/> takes the situation (or Gus's) line once.</summary>
        public void Open(string message = "")
        {
            if (_state.Cup == null || _state.Profile == null) { Close(); BackClicked?.Invoke(); return; }
            _root.gameObject.SetActive(true);
            _message = message;
            _pickedTab = -1;
            _treePicked = false;
            _gusTab = -1;
            _room = "";
            _deck = "";
            _leftLine = _state.TakeCupLeftLine() ?? "";
            Refresh();
        }

        /// <summary>"Your round 2 duel was left: it counts as a loss." (once, after a relaunch settled it): kept for this open.</summary>
        private string _leftLine = "";
        /// <summary>The frame the shop's opening over this screen closed (its Esc isn't this screen's Back too).</summary>
        private int _overDoneFrame = -10;

        private void Update()
        {
            // Esc and the pad's back: Back (not while the shop's opening is over the screen: it takes them for its Done).
            if (!IsOpen || _shop != null && _shop.DebugOverEditor || Time.frameCount - _overDoneFrame <= 1) return;
#if ENABLE_INPUT_SYSTEM
            bool back = false;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.escapeKey.wasPressedThisFrame) back = true;
            if (back) BackClicked?.Invoke();
#else
            if (Input.GetKeyDown(KeyCode.Escape)) BackClicked?.Invoke();
#endif
        }

        public void Close()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        // ---- Reading the cup ----------------------------------------------------------------------------------------------

        private WeekendCup? Cup => _state.Cup;
        private WeekendBlock? Block => _state.Cup?.Block;

        /// <summary>The entry on the save (this week's, or one unfinished), prepared by the cup; null when none.</summary>
        private WeekendEntry? Entry => _state.CupEntry;

        private int Weekday => _state.Calendar?.Weekday ?? 0;
        private int WeekNow => _state.CupWeek;

        /// <summary>A seat's name: "You", else the cast's name (the id when nobody knows it).</summary>
        private string NameOf(BracketEntrant e) => _state.CupName(e);

        private string NameOfId(string id) =>
            id == BracketEntrant.YouId || id == "you" ? "you" : _state.CharacterName(id);

        private string DeckOf(BracketEntrant e) => e.Deck.Length > 0 ? _state.DeckTitle(e.Deck) : "your deck";

        /// <summary>"Tink (Gadgets)", the bracket's form.</summary>
        private string Who(BracketEntrant e) => $"{NameOf(e)} ({DeckOf(e)})";

        private static string Packs(int n) => n == 1 ? "1 Tournament Pack" : $"{n} Tournament Packs";

        /// <summary>Your record now ("1-0").</summary>
        private static string Record(WeekendEntry e)
        {
            int you = Array.FindIndex(e.Seats, s => s.You);
            return $"{e.Rounds.WinsOf(you)}-{e.Rounds.LossesOf(you)}";
        }

        private static int YouSeat(WeekendEntry e) => Array.FindIndex(e.Seats, s => s.You);

        private static bool InCut(WeekendEntry e) => e.Cut != null && e.Cut.YourSlot >= 0;

        /// <summary>Your placement as a pay index once known (0-2 in the cut, else your record's place); -1 while undecided.</summary>
        private static int PlacementOf(WeekendBlock b, WeekendEntry e)
        {
            if (!e.Rounds.Done || e.Cut == null) return -1;
            if (e.Cut.YourSlot >= 0) return e.Cut.Placement();
            int wins = e.Rounds.WinsOf(YouSeat(e));
            return Math.Max(3, 3 + (b.TopBelowCut - wins));
        }

        private bool AllPlayed(WeekendEntry e)
        {
            int you = YouSeat(e);
            var mine = e.Rounds.Tables.Where(t => t.Has(you)).ToList();
            return mine.Count == e.Rounds.Rounds && mine.All(t => t.Played);
        }

        private bool Swept(WeekendEntry e)
        {
            int you = YouSeat(e);
            var mine = e.Rounds.Tables.Where(t => t.Has(you)).ToList();
            return mine.Count == e.Rounds.Rounds && mine.All(t => t.Winner == you && t.Played);
        }

        private WeekendDivision? DivisionOf(WeekendEntry? e) => e == null ? null : Block?.Division(e.Division);

        /// <summary>A cut slot's seed (its place in the cut: 1v4, 2v3).</summary>
        private static int CutSeed(Bracket b, int slot) => slot >= 0 && slot < b.Size ? Brackets.OrderFor(b.Size)[slot] : 0;

        // ---- The strip's button and the chip's lines (WEEKEND-CUP-UI section 1) ------------------------------------------

        /// <summary>The strip's cup button as the day stands: shown, its label, the gold underline, packs owed, its tooltip.</summary>
        public readonly struct StripLook
        {
            public readonly bool Shown, Underline;
            public readonly string Label, Tip;
            public readonly int Packs;
            public StripLook(bool shown, string label, bool underline, int packs, string tip) { Shown = shown; Label = label; Underline = underline; Packs = packs; Tip = tip; }
        }

        public static StripLook Strip(CampaignState state)
        {
            var cup = state.Cup;
            var profile = state.Profile;
            var cal = state.Calendar;
            if (cup == null || profile == null || cal == null || !state.CupShownToday()) return new StripLook(false, "", false, 0, "");
            var b = cup.Block;
            int owed = state.CupOwed;
            var e = state.CupEntry;
            var next = state.CupNext();
            var d = e == null ? null : b.Division(e.Division);
            string NameOf(BracketEntrant x) => state.CupName(x);
            string Who(BracketEntrant x) => $"{NameOf(x)} ({(x.Deck.Length > 0 ? state.DeckTitle(x.Deck) : "your deck")})";
            string label = "Weekend Cup", tip;
            bool thisWeek = e != null && e.Week == profile.Calendar.WeekOf(profile.Calendar.Day);
            int weekday = cal.Weekday;
            if (next is { } n && !n.cut && e != null)
            {
                label = $"Weekend Cup · {Record(e)}";
                tip = $"Round {n.match + 1} of {b.Rounds} · your table: {Who(n.opponent)}.";
            }
            else if (next is { } c && c.cut && e?.Cut != null)
            {
                int m = c.match - WeekendCup.CutMatchBase;
                if (m == e.Cut.Final)
                {
                    bool youA = e.Cut.Pair(m).a == e.Cut.YourSlot;
                    int y = youA ? e.CutGamesA[m] : e.CutGamesB[m], t = youA ? e.CutGamesB[m] : e.CutGamesA[m];
                    label = "Weekend Cup · Final";
                    tip = $"Your final, game {y + t + 1} (best of {(b.FinalBestOf == 3 ? "three" : b.FinalBestOf.ToString(Inv))}, {y}-{t}): {Who(c.opponent)}.";
                }
                else
                {
                    label = "Weekend Cup · Semi";
                    tip = $"Your semi-final: {Who(c.opponent)}, best of {(b.SemisBestOf == 1 ? "one" : b.SemisBestOf.ToString(Inv))}.";
                }
            }
            else if (thisWeek && e != null && weekday == b.RoundsDay && e.Rounds.Done)
            {
                label = $"Weekend Cup · {Record(e)}";
                int place = PlacementOf(b, e);
                tip = InCut(e) ? $"{Record(e)}: into Sunday's top four." : $"{Record(e)}: {state.CupPlaceText(place)}. The top four plays Sunday.";
            }
            else if (thisWeek && e != null && weekday == b.CutDay && e.Rounds.Done && d != null)
            {
                int place = PlacementOf(b, e);
                tip = InCut(e) ? $"This week: {state.CupPlaceText(Math.Max(0, place))} in the {d.Name}." : $"The top four plays today. You finished {state.CupPlaceText(place)} on Saturday.";
            }
            else if (weekday == b.RoundsDay) tip = $"{GameCalendar.DayName(b.RoundsDay)}: three rounds, best of one. Win 2 of 3 and you're in Sunday's top four. Pick a room and one of your decks.";
            else if (weekday == b.CutDay) tip = $"The Weekend Cup runs on {GameCalendar.DayName(b.RoundsDay)}s, the top four on {GameCalendar.DayName(b.CutDay)}s.";
            else tip = "";
            if (owed > 0) tip = (tip.Length > 0 ? tip + "\n" : "") + $"{Packs(owed)} at the counter: open them on the cup's screen.";
            return new StripLook(true, label, next != null, owed, tip);
        }

        /// <summary>
        /// The chip's tooltip line about the cup (1.2, 8.2), or null: Friday, the cup open: "Tomorrow: the Weekend Cup at Gus's.";
        /// Saturday, the cup not open yet (not the first day): "Gus's Weekend Cup opens after you clear the Rookie Cup."
        /// </summary>
        public static string? ChipLine(CampaignState state)
        {
            var cup = state.Cup;
            var profile = state.Profile;
            var cal = state.Calendar;
            if (cup == null || profile == null || cal == null || cal.FirstDay) return null;
            var b = cup.Block;
            int friday = ((b.RoundsDay - 1) % 7 + 7) % 7;
            if (cal.Weekday == friday && state.CupOpen) return "Tomorrow: the Weekend Cup at Gus's.";
            if (cal.Weekday == b.RoundsDay && !state.CupOpen) return $"Gus's Weekend Cup opens after you clear the {b.Opens}.";
            return null;
        }

        // ---- The frame (section 2) ----------------------------------------------------------------------------------------

        private enum Tab { Enter = 0, Rounds = 1, Board = 2 }

        /// <summary>The tab a fresh open starts on (2.1).</summary>
        private int StartTab(WeekendEntry? e)
        {
            if (e != null) return (int)Tab.Rounds;
            if (Block is WeekendBlock b && Weekday == b.RoundsDay) return (int)Tab.Enter;
            if (Block is WeekendBlock c && Weekday == c.CutDay) return BoardRows().Count > 0 ? (int)Tab.Board : (int)Tab.Enter;
            return (int)Tab.Board;
        }

        private void Refresh()
        {
            var T = UiTheme.Current;
            for (int i = _view.childCount - 1; i >= 0; i--) Destroy(_view.GetChild(i).gameObject);
            _boxes.Clear();
            _enter = _collect = _duel = null;
            _reason = _cost = null;
            _collectPrimary = false;
            var profile = _state.Profile;
            var cup = Cup;
            if (profile == null || cup == null) return;
            var b = cup.Block;
            var e = Entry;
            _tab = _pickedTab >= 0 ? _pickedTab : StartTab(e);
            if (_tab == (int)Tab.Rounds && e == null) _tab = (int)Tab.Enter;

            Ui.Image(Ui.Stretched("Background", _view, Vector2.zero, Vector2.one), T.Base);
            Ui.Image(Ui.Box(_view, 0, 0, 1920, 90), T.Deep);
            var title = Ui.Text(Box("title", _view, 40, 0, 900, 90), $"WEEKEND CUP · {GameCalendar.DayName(Weekday).ToUpperInvariant()}", TextRole.Title, T.Sign, TextAnchor.MiddleLeft);
            Typography.Strong(title);
            T.Title(title);
            var sub = Ui.Text(Box("sub", _view, 900, 0, 980, 90), $"{Stage(b, e)}  ·  <color={T.GoldHex}>{N(profile.Dp)} DP</color>", TextRole.Body, T.TextMuted, TextAnchor.MiddleRight);
            sub.supportRichText = true;
            Ui.OneLine(sub, UiTheme.Floor);

            // The tabs (the Album's look): the picked one on, a gold bar under it; Rounds off until you've entered.
            string[] names = { "Enter", "Rounds", "Board" };
            for (int i = 0; i < 3; i++)
            {
                int tab = i;
                bool off = i == (int)Tab.Rounds && e == null;
                var button = Ui.BoxButton(_view, 60 + i * 208, 104, 200, 48, names[i], () => PickTab(tab), TextRole.Label);
                button.name = "Tab" + names[i];
                _tabButtons[i] = button;
                button.targetGraphic.color = off ? T.ButtonOff : i == _tab ? T.TabOn : T.Button;
                button.interactable = !off;
                if (off)
                {
                    button.GetComponentInChildren<Text>().color = T.TextDim;
                    var tip = button.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "Rounds";
                    tip.Body = "The rounds show here once you've entered.";
                }
                if (i == _tab) Ui.Image(Ui.Box(_view, 60 + i * 208, 149, 200, 3), T.Gold).raycastTarget = false;
            }

            switch ((Tab)_tab)
            {
                case Tab.Enter: EnterTab(b, e); break;
                case Tab.Rounds: RoundsTab(b, e!); break;
                default: BoardTab(b, e); break;
            }

            Ui.BoxButton(_view, 60, 966, 180, 56, "Back", () => BackClicked?.Invoke(), TextRole.Label).targetGraphic.color = T.Button;
            CollectButton();
            _message = "";
        }

        private void PickTab(int tab)
        {
            if (_tab == tab) return;
            _pickedTab = tab;
            Refresh();
        }

        /// <summary>The sub line's stage (2.2).</summary>
        private string Stage(WeekendBlock b, WeekendEntry? e)
        {
            var d = DivisionOf(e);
            if (e == null || d == null)
                return Weekday == b.RoundsDay ? $"{GameCalendar.DayName(b.RoundsDay)}: three rounds  ·  {GameCalendar.DayName(b.CutDay)}: the top four" : $"{GameCalendar.DayName(b.RoundsDay)}s at Gus's";
            return $"{d.Name}  ·  {StageWords(b, e)}";
        }

        /// <summary>"Round 2 of 3", "2-1, into the top four", "1-2, 5th-7th", "Semi-finals", "Final, best of 3", "Finished: 2nd".</summary>
        private string StageWords(WeekendBlock b, WeekendEntry e)
        {
            if (!e.Rounds.Done) return $"Round {e.Rounds.CurrentRound + 1} of {e.Rounds.Rounds}";
            var cut = e.Cut;
            if (cut == null) return Record(e);
            if (cut.YourSlot < 0) return $"{Record(e)}, {_state.CupPlaceText(PlacementOf(b, e))}";
            int m = cut.YourMatch();
            if (m >= 0 && Weekday != b.CutDay) return $"{Record(e)}, into the top four";
            if (m >= 0) return m == cut.Final ? $"Final, best of {b.FinalBestOf}" : "Semi-finals";
            int place = cut.Placement();
            if (place >= 0) return $"Finished: {_state.CupPlaceText(place)}";
            return $"{Record(e)}, into the top four";
        }

        /// <summary>A box remembered for the layout check (what, the rect).</summary>
        private RectTransform Box(string what, RectTransform parent, float x, float y, float w, float h)
        {
            var box = Ui.Box(parent, x, y, w, h);
            _boxes.Add((what, box));
            return box;
        }

        /// <summary>Gus's line for a tab's hook (picked once per screen open and tab): "Old Gus: “...”" in two colours, one line.</summary>
        private void GusLine(string hook, float y, float h)
        {
            var T = UiTheme.Current;
            if (_gusTab != _tab || _gusFor != hook)
            {
                _gusTab = _tab;
                _gusFor = hook;
                var picked = _state.CupLineParts(hook);
                _gus = picked is not { } g ? ""
                    : g.speaker.Length == 0 ? g.text : $"<color={T.GoldSoftHex}>{g.speaker}</color>  <color={T.Tag(T.Quote)}>“{g.text}”</color>";
            }
            // A one-off message (Collect's "Collected 3 Tournament Packs.") takes the slot for this draw.
            if (_message.Length > 0 && _tab != (int)Tab.Rounds)
            {
                var note = Ui.Text(Box("message", _view, 60, y, 1800, h), _message, TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
                note.name = "Message";
                Ui.OneLine(note, UiTheme.Floor);
                return;
            }
            if (_gus.Length == 0) return;
            var line = Ui.Text(Box("gus", _view, 60, y, 1800, h), _gus, TextRole.Small, T.Quote, TextAnchor.MiddleLeft);
            line.supportRichText = true;
            Ui.OneLine(line, UiTheme.Floor);
        }

        // ---- Enter (section 3) --------------------------------------------------------------------------------------------

        /// <summary>Your own saved decks (no built-ins, loaners or rentals), legal ones first, your campaign deck first among them.</summary>
        private List<(string deck, string? problem)> DeckChoices(WeekendDivision d)
        {
            var profile = _state.Profile!;
            var list = _state.CupDecks().Select(x => (deck: x, problem: _state.CupDeckProblem(d, x))).ToList();
            return list.OrderBy(x => x.problem == null ? 0 : 1).ThenBy(x => x.problem == null && x.deck == profile.Deck ? 0 : 1)
                .ThenBy(x => _state.DeckTitle(x.deck), StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void EnterTab(WeekendBlock b, WeekendEntry? e)
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            bool entered = e != null;
            var rooms = entered ? (DivisionOf(e) is WeekendDivision mine ? new List<WeekendDivision> { mine } : new List<WeekendDivision>()) : _state.CupDivisions().ToList();
            if (!entered && rooms.All(r => r.Id != _room))
            {
                var latest = _state.CupBoard(12).Select(x => x.division).FirstOrDefault(id => rooms.Any(r => r.Id == id));
                _room = latest ?? rooms.FirstOrDefault()?.Id ?? "";
            }
            if (entered) _room = e!.Division;
            var d = rooms.FirstOrDefault(r => r.Id == _room);

            // 3.1 Rooms.
            Ui.Text(Box("rooms caption", _view, 60, 170, 540, 26), "ROOMS", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            for (int i = 0; i < rooms.Count && i < 8; i++)
            {
                var r = rooms[i];
                bool picked = r.Id == _room;
                var row = Box($"room {r.Id}", _view, 60, 200 + i * 80, 540, 72);
                row.name = "Room " + r.Id;
                Ui.Image(row, picked ? T.RowSelected : i % 2 == 0 ? T.RowA : T.RowB);
                if (picked) Ui.Image(Ui.Box(row, 0, 0, 4, 72), T.Highlight).raycastTarget = false;
                var name = Ui.Text(Box("room name", row, 20, 8, 330, 30), r.Name, TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(name);
                OneLineTip(name, r.Name);
                var fee = Ui.Text(Box("room fee", row, 360, 8, 160, 30), $"{N(r.Entry)} DP", TextRole.Body, T.Gold, TextAnchor.MiddleRight);
                Typography.Strong(fee);
                var set = _state.CupPrizeSet(r);
                var line = $"{(set != null ? set.Info.Name : $"Tournament Pack of {r.Era.ToString(Inv)}")} · pays {(r.Packs.Length > 0 ? r.Packs[0] : 0)} packs to the winner";
                OneLineTip(Ui.Text(Box("room line", row, 20, 40, 500, 24), line, TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft), line);
                if (!entered)
                {
                    var id = r.Id;
                    Ui.Clickable(row, () => { if (_room == id) return; Sounds.Play("click"); _room = id; _deck = ""; Refresh(); }, style: HoverStyle.Row);
                }
            }
            if (d == null) { EnterButton(b, null, ""); return; }

            // 3.3 Your deck (picked first: the seats show it).
            var decks = entered ? new List<(string deck, string? problem)> { (e!.Deck, null) } : DeckChoices(d);
            if (!entered && (decks.All(x => x.deck != _deck) || _state.CupDeckProblem(d, _deck) != null))
                _deck = decks.FirstOrDefault(x => x.problem == null).deck ?? "";
            if (entered) _deck = e!.Deck;
            Ui.Text(Box("deck caption", _view, 1300, 170, 560, 26), "YOUR DECK", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            string emptyReason = "";
            if (!entered && decks.Count == 0) emptyReason = "No deck of your own yet";
            else if (!entered && decks.All(x => x.problem != null)) emptyReason = "No legal deck for this room";
            if (emptyReason.Length > 0)
            {
                var well = Box("deck empty", _view, 1300, 200, 560, 76);
                Ui.Image(well, T.Well);
                var words = decks.Count == 0 ? "The Weekend Cup takes your own saved decks only. Build one in the deck editor."
                    : $"None of your decks is legal in the {d.Name}. Fix one in the deck editor, or pick another room.";
                var text = Ui.Text(Ui.Box(well, 16, 0, 528, 76), words, TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = UiTheme.Floor;
                text.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            }
            else DeckList(decks, entered);

            // 3.2 The room's seats: you first, then the seven by seed (the draw the entry makes, or the saved room).
            var seats = entered ? e!.Seats.ToList() : new List<BracketEntrant> { new BracketEntrant { Character = BracketEntrant.YouId, You = true, Deck = _deck, Seed = 1 } }
                .Concat(_state.CupRoom(d)).ToList();
            Ui.Text(Box("seats caption", _view, 640, 170, 620, 26), $"THE ROOM · {b.Seats} SEATS", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            for (int i = 0; i < seats.Count && i < 8; i++)
            {
                var s = seats[i];
                var row = Box($"seat {i}", _view, 640, 200 + i * 50, 620, 46);
                Ui.Image(row, s.You ? T.RowSelected : i % 2 == 0 ? T.RowA : T.RowB);
                Face(row, s, 4, 3, 40);
                Typography.Strong(Ui.Text(Ui.Box(row, 52, 0, 44, 46), $"#{(s.Seed > 0 ? s.Seed : i + 1)}", TextRole.Body, T.Gold, TextAnchor.MiddleLeft));
                var name = Ui.Text(Box("seat name", row, 98, 0, 200, 46), NameOf(s), TextRole.Body, s.You ? T.Gold : T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(name);
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = UiTheme.Floor;
                name.resizeTextMaxSize = UiTheme.Size(TextRole.Body);
                var deckTitle = s.You ? (_deck.Length > 0 ? _state.DeckTitle(_deck) : "—") : _state.DeckTitle(s.Deck);
                OneLineTip(Ui.Text(Box("seat deck", row, 300, 0, 200, 46), deckTitle, TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft), deckTitle);
                bool fresh = !s.You && _state.CupNewFace(d, s);
                var elo = s.Elo > 0 ? $"Elo {s.Elo.ToString("N0", Inv)}" : "unrated";
                if (fresh)
                {
                    var tag = Box("new face", row, 528, 12, 84, 22);
                    tag.name = "NewFace";
                    Ui.Image(tag, T.Inset);
                    Typography.Strong(Ui.Text(tag, "new face", TextRole.Caption, T.InfoSoft));
                    var tip = tag.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "New face";
                    tip.Body = $"A deck you haven't beaten in this room yet. {elo}.";
                    PadStop(tag); // (its own item inside the seat's row: the Highlight frame may rest there, C4c)
                }
                else Ui.Text(Box("seat elo", row, 506, 0, 106, 46), s.You ? "" : elo, TextRole.Small, T.TextQuiet, TextAnchor.MiddleRight);
                if (!s.You)
                {
                    var them = s;
                    Ui.Clickable(row, () => ScoutClicked?.Invoke(them), style: HoverStyle.Row);
                }
            }
            var note = Ui.Text(Box("seats note", _view, 640, 606, 620, 52),
                "Drawn from decks you've beaten in this room; a new face is one you haven't beaten yet. The others bring their decks as built.",
                TextRole.Small, T.TextQuiet, TextAnchor.UpperLeft);
            note.resizeTextForBestFit = true;
            note.resizeTextMinSize = UiTheme.Floor;
            note.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            OneLineTip(Ui.Text(Box("seats note 2", _view, 640, 662, 620, 26), "Round 1 is drawn when you enter; later rounds pair players on the same record.",
                TextRole.Small, T.TextQuiet, TextAnchor.MiddleLeft), "");

            // 3.4 What it pays: totals per place, every one below the entry; then the finish bonus (JAK-156) for playing all
            // three rounds out (the room's finish list, 0-3 to 3-0). Rows 34 high every 36, so the finish row fits above the rules.
            Ui.Text(Box("pay caption", _view, 1300, 412, 560, 26), $"WHAT IT PAYS · ENTRY {N(d.Entry)} DP", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            int places = Math.Min(d.Pay.Length, d.Packs.Length);
            float payY = 440;
            for (int p = 0; p < places && p < 5; p++, payY += 36)
            {
                var row = Box($"pay {p}", _view, 1300, payY, 560, 34);
                Ui.Image(row, p == 0 ? T.GoldWash : p % 2 == 0 ? T.RowA : T.RowB);
                Ui.Text(Box("pay place", row, 14, 0, 180, 34), p == 0 ? "♛ Champion" : _state.CupPlaceText(p), TextRole.Body, p == 0 ? T.Gold : T.Text, TextAnchor.MiddleLeft);
                Ui.Text(Box("pay dp", row, 190, 0, 120, 34), d.Pay[p] > 0 ? $"+{N(d.Pay[p])} DP" : "no DP", TextRole.Body, d.Pay[p] > 0 ? T.Gold : T.TextDim, TextAnchor.MiddleRight);
                Ui.Text(Box("pay packs", row, 320, 0, 226, 34), d.Packs[p] > 0 ? Packs(d.Packs[p]) : "", TextRole.Body, T.Text, TextAnchor.MiddleRight);
            }
            bool finish = d.Finish.Length > 0;
            if (finish)
            {
                var row = Box("pay finish", _view, 1300, payY, 560, 34);
                row.name = "FinishRow";
                Ui.Image(row, T.Inset);
                Ui.Image(Ui.Box(row, 0, 0, 4, 34), T.Highlight).raycastTarget = false;
                var head = Ui.Text(Box("finish head", row, 14, 0, 250, 34), "Play all three rounds", TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                Ui.OneLine(head, UiTheme.Floor);
                var back = Ui.Text(Box("finish dp", row, 270, 0, 276, 34), $"+{N(d.Finish[0])} to +{N(d.Finish[d.Finish.Length - 1])} DP back", TextRole.Body, T.Gold, TextAnchor.MiddleRight);
                Ui.OneLine(back, UiTheme.Floor);
                payY += 36;
            }
            float y = payY + 4;
            if (b.SweepPack > 0)
            {
                Ui.Text(Box("sweep", _view, 1300, y, 560, 22), $"Win all three {GameCalendar.DayName(b.RoundsDay)} rounds: +{Packs(b.SweepPack)}", TextRole.Caption, T.GoldSoft, TextAnchor.MiddleLeft);
                y += 24;
            }
            if (b.FirstTitleTokens > 0 && !profile.Seen.Contains(WeekendCup.TokenSeen(d.Id)))
            {
                Ui.Text(Box("first title", _view, 1300, y, 560, 22), $"Your first title here: +{b.FirstTitleTokens} Card Token{(b.FirstTitleTokens > 1 ? "s" : "")}", TextRole.Caption, T.GoldSoft, TextAnchor.MiddleLeft);
                y += 24;
            }
            y += 2;
            var rule = Ui.Text(Box("pay rule", _view, 1300, y, 560, 44),
                finish ? "5th-8th get their pack only when all three rounds were played. A place alone pays less DP than the entry; a conceded or left round loses the finish bonus."
                    : "5th-8th get their pack only when all three rounds were played. Every place pays less DP than the entry: the packs are the prize.",
                TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            rule.resizeTextForBestFit = true;
            rule.resizeTextMinSize = UiTheme.Floor;
            rule.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            y += 44;
            OneLineTip(Ui.Text(Box("sell rule", _view, 1300, y, 560, 22), "Prize cards sell for nothing: they're for your binder and your decks.", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft), "");
            y += 26;

            // 3.5 Entry and cost lines.
            // With a finish bonus the entry comes back to a Saturday played out (JAK-156); your DP is in the header line.
            var entryLine = Ui.Text(Box("entry line", _view, 1300, y, 560, 30), finish
                    ? $"Entry: <color={T.GoldHex}>{N(d.Entry)} DP</color> · the finish bonus pays it back"
                    : $"Entry: <color={T.GoldHex}>{N(d.Entry)} DP</color> (not refunded) · you have {N(profile.Dp)} DP",
                TextRole.Body, T.Text, TextAnchor.MiddleLeft);
            entryLine.supportRichText = true;
            Ui.OneLine(entryLine, UiTheme.Floor);
            y += 32;
            if (!entered)
            {
                var costText = _state.CupCostText();
                _cost = Ui.Text(Box("cost line", _view, 1300, y, 560, 26), costText, TextRole.Small, _state.CupCostOverflows() ? T.Warn : T.TextMuted, TextAnchor.MiddleLeft);
                _cost.name = "CostLine";
                Ui.OneLine(_cost, UiTheme.Floor);
            }

            GusLine(ShopVoice.WeekendEnterHook, 868, 40);
            EnterButton(b, d, emptyReason);
        }

        /// <summary>3.3's list: a row a deck, the picked one marked; one that isn't legal dimmed, not clickable, why in its tooltip.</summary>
        private void DeckList(List<(string deck, string? problem)> decks, bool entered)
        {
            var T = UiTheme.Current;
            var viewport = Box("deck list", _view, 1300, 200, 560, 196);
            viewport.gameObject.AddComponent<RectMask2D>();
            float height = Math.Max(196, decks.Count * 40);
            var content = Ui.Box(viewport, 0, 0, 560, height);
            if (decks.Count > 5)
            {
                Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // something to catch the wheel
                var scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.content = content;
                scroll.viewport = viewport;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 30;
            }
            for (int i = 0; i < decks.Count; i++)
            {
                var (deck, problem) = decks[i];
                bool picked = deck == _deck;
                var row = Ui.Box(content, 0, i * 40, 560, 36);
                row.name = "Deck " + deck;
                Ui.Image(row, picked ? T.RowSelected : i % 2 == 0 ? T.RowA : T.RowB);
                if (picked) Ui.Image(Ui.Box(row, 0, 0, 4, 36), T.Highlight).raycastTarget = false;
                var title = _state.DeckTitle(deck);
                var t = Ui.Plain(Ui.Text(Ui.Box(row, 14, 0, 330, 36), "", TextRole.Body, problem == null ? T.Text : T.TextDim, TextAnchor.MiddleLeft), title);
                OneLineTip(t, title);
                var state = entered ? "locked until you're out" : problem == null ? "legal here" : "not legal here";
                Ui.Text(Ui.Box(row, 350, 0, 196, 36), state, TextRole.Small, entered ? T.TextQuiet : problem == null ? T.Good : T.BadStrong, TextAnchor.MiddleRight);
                if (problem != null)
                {
                    row.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
                    var tip = row.gameObject.AddComponent<TipOnHover>();
                    tip.Title = title;
                    tip.Body = $"Not legal here: {problem}";
                }
                else if (!entered)
                {
                    var name = deck;
                    Ui.Clickable(row, () => { if (_deck == name) return; Sounds.Play("click"); _deck = name; Refresh(); }, style: HoverStyle.Row);
                }
            }
        }

        /// <summary>3.6: Enter in the primary slot (off with the reason line saying why); entered: hidden, "One entry a week".</summary>
        private void EnterButton(WeekendBlock b, WeekendDivision? d, string emptyReason)
        {
            var T = UiTheme.Current;
            var e = Entry;
            _reason = Ui.Text(Box("reason", _view, 460, 912, 1000, 34), "", TextRole.Body, T.Bad, TextAnchor.MiddleCenter);
            _reason.name = "ReasonLine";
            if (e != null)
            {
                _reason.text = "One entry a week";
                _reason.color = T.TextDim;
                return;
            }
            if (d == null)
            {
                _reason.text = _state.CupEnterBlocked(b.Divisions.FirstOrDefault() ?? new WeekendDivision(), "") ?? "No room is open yet.";
                Ui.OneLine(_reason, UiTheme.Floor);
                return;
            }
            // CupEnterBlocked's words and order (the day before the deck); the empty states' own reason only as a fallback.
            var why = _state.CupEnterBlocked(d, _deck) ?? (emptyReason.Length > 0 ? emptyReason : null);
            _enter = Ui.BoxButton(_view, 760, 950, 400, 76, $"Enter · {N(d.Entry)} DP", () => EnterClicked(d), TextRole.Heading);
            _enter.name = "EnterButton";
            _enter.targetGraphic.color = T.Primary;
            _enter.interactable = why == null;
            _boxes.Add(("enter", (RectTransform)_enter.transform));
            if (why != null) { _reason.text = why; Ui.OneLine(_reason, UiTheme.Floor); }
        }

        private void EnterClicked(WeekendDivision d)
        {
            var T = UiTheme.Current;
            if (_state.CupEnterBlocked(d, _deck) is string why || _state.EnterCup(d, _deck) == null)
            {
                Sounds.Play("error");
                if (_reason != null) { _reason.text = _state.CupEnterBlocked(d, _deck) ?? "You can't enter now."; _reason.color = T.Bad; Ui.OneLine(_reason, UiTheme.Floor); }
                return;
            }
            Sounds.Play("token");
            _pickedTab = (int)Tab.Rounds;
            _message = $"You're in the {d.Name}. " + (Entry is WeekendEntry e && _state.CupNext() is { } n
                ? $"Round 1 of {e.Rounds.Rounds} · your table: {Who(n.opponent)}." : "");
            Refresh();
            Entered?.Invoke();
        }

        // ---- Rounds (section 4) -------------------------------------------------------------------------------------------

        private void RoundsTab(WeekendBlock b, WeekendEntry e)
        {
            var T = UiTheme.Current;
            bool cutExists = e.Rounds.Done && e.Cut != null;
            // Standings until round 3 is decided; the top four from then on (Sunday's default); the switch flips it for this open.
            if (!_treePicked) _tree = cutExists;
            if (!cutExists) _tree = false;
            if (cutExists)
            {
                var sw = Ui.BoxButton(_view, 1620, 104, 240, 48, _tree ? "Saturday's standings" : "The top four", () => { _treePicked = true; _tree = !_tree; Refresh(); }, TextRole.Label);
                sw.name = "ViewSwitch";
                sw.targetGraphic.color = T.Button;
            }
            if (_tree) Tree(b, e);
            else { Standings(b, e); Tables(b, e); }

            // 4.4 / 4.6: the situation line, Gus's cut line, the buttons.
            var situation = _message.Length > 0 ? _message : Situation(b, e);
            if (_leftLine.Length > 0) situation = $"<color={T.WarnHex}>{_leftLine}</color> {situation}";
            var line = Ui.Text(Box("situation", _view, 60, 868, 1800, 56), situation, TextRole.Label, T.TextSoft, TextAnchor.MiddleLeft);
            line.name = "Situation";
            line.supportRichText = true;
            line.resizeTextForBestFit = true;
            line.resizeTextMinSize = UiTheme.Floor;
            line.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            bool cutLine = cutExists && e.Cut!.YourSlot >= 0 && (e.Cut.YourMatch() == 0 || e.Cut.YourMatch() == 1 || Weekday == b.RoundsDay && e.Cut.YourMatch() >= 0);
            if (cutLine) GusLine(ShopVoice.WeekendCutHook, 812, 36);
            var next = _state.CupNext();
            if (next is { } n)
            {
                string label;
                if (!n.cut) label = $"Duel: Round {n.match + 1}";
                else
                {
                    int m = n.match - WeekendCup.CutMatchBase;
                    label = m == e.Cut!.Final ? $"Duel: Final, game {e.CutGamesA[m] + e.CutGamesB[m] + 1}" : "Duel: Semi-final";
                }
                _duel = Ui.BoxButton(_view, 760, 950, 400, 76, label, () => DuelClicked?.Invoke(), TextRole.Heading);
                _duel.name = "DuelButton";
                _duel.targetGraphic.color = T.Primary;
                var scout = n.opponent;
                Ui.BoxButton(_view, 1180, 960, 200, 56, "Scout", () => ScoutClicked?.Invoke(scout), TextRole.Label).targetGraphic.color = T.Button;
            }
        }

        /// <summary>The standings after the decided rounds before <paramref name="rounds"/> (a copy of the saved tables, nothing written).</summary>
        private static IReadOnlyList<SwissStanding> StandingsAfter(WeekendEntry e, int rounds)
        {
            var copy = new Swiss(e.Rounds.Seats, e.Rounds.Rounds, e.Rounds.Seed) { YouSeat = e.Rounds.YouSeat };
            foreach (var t in e.Rounds.Tables.Where(t => t.Round < rounds))
                copy.ReadLine(new[] { t.Round, t.Table, t.A, t.B, t.Winner, t.Played ? 1 : 0 }.Select(x => x.ToString(Inv)).ToArray());
            return copy.Standings();
        }

        /// <summary>Rounds whose every table is decided.</summary>
        private static int RoundsDecided(WeekendEntry e) =>
            Enumerable.Range(0, e.Rounds.Rounds).Count(r => e.Rounds.TablesIn(r).Any() && e.Rounds.TablesIn(r).All(t => t.Decided));

        private void Standings(WeekendBlock b, WeekendEntry e)
        {
            var T = UiTheme.Current;
            int decided = RoundsDecided(e);
            bool done = e.Rounds.Done;
            Ui.Text(Box("standings caption", _view, 60, 170, 900, 26), decided == 0 ? "STANDINGS · BEFORE ROUND 1" : done ? "STANDINGS · FINAL" : $"STANDINGS · AFTER ROUND {decided}",
                TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            var heads = Box("heads", _view, 60, 198, 900, 24);
            Ui.Text(Ui.Box(heads, 8, 0, 40, 24), "#", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(heads, 106, 0, 300, 24), "DUELIST", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(heads, 416, 0, 264, 24), "DECK", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(heads, 690, 0, 90, 24), "RECORD", TextRole.Caption, T.Caption);
            var opp = Ui.Box(heads, 790, 0, 96, 24);
            Ui.Image(opp, new Color(0, 0, 0, 0)).raycastTarget = true; // (the tooltip's target; the text goes on a child)
            Ui.Text(opp, "OPP. WINS", TextRole.Caption, T.Caption, TextAnchor.MiddleRight);
            var oppTip = opp.gameObject.AddComponent<TipOnHover>();
            oppTip.Title = "Opp. wins";
            oppTip.Body = "How the players you met have done: the share of their rounds they won, each counted at no less than 33%. It orders players on the same record; still level, a coin decides. Two rows can show the same whole percent.";
            PadStop(opp);

            // Before round 1 in seed order; then rank order, ▲▼ against the round before.
            var order = decided == 0 ? Enumerable.Range(0, e.Seats.Length).Select(s => (seat: s, standing: (SwissStanding?)null)).ToList()
                : _state.CupStandings().Select(x => (seat: x.Seat, standing: (SwissStanding?)x)).ToList();
            var before = decided >= 2 ? StandingsAfter(e, decided - 1).ToDictionary(x => x.Seat, x => x.Rank)
                : decided == 1 ? Enumerable.Range(0, e.Seats.Length).ToDictionary(s => s, s => s + 1) : new Dictionary<int, int>();
            for (int i = 0; i < order.Count && i < 16; i++)
            {
                var (seat, st) = order[i];
                var s = e.Seats[seat];
                float y = 226 + i * 52 + (done && i >= b.CutSize ? 24 : 0);
                var row = Box($"standing {i}", _view, 60, y, 900, 48);
                Ui.Image(row, s.You ? T.RowSelected : i % 2 == 0 ? T.RowA : T.RowB);
                Typography.Strong(Ui.Text(Ui.Box(row, 8, 0, 26, 48), (i + 1).ToString(Inv), TextRole.Body, s.You ? T.Gold : T.TextMuted, TextAnchor.MiddleRight));
                if (before.TryGetValue(seat, out var was) && was != i + 1)
                    Ui.Text(Ui.Box(row, 36, 2, 18, 44), was > i + 1 ? "▲" : "▼", TextRole.Caption, was > i + 1 ? T.Good : T.TextDim);
                Face(row, s, 58, 4, 40);
                var name = Ui.Text(Box("standing name", row, 106, 0, 300, 48), NameOf(s), TextRole.Body, s.You ? T.Gold : T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(name);
                OneLineTip(name, NameOf(s));
                var deck = DeckOf(s);
                OneLineTip(Ui.Text(Box("standing deck", row, 416, 0, 264, 48), deck, TextRole.Small, T.TextFaint, TextAnchor.MiddleLeft), deck);
                var rec = Ui.Text(Ui.Box(row, 690, 0, 90, 48), $"{e.Rounds.WinsOf(seat)}-{e.Rounds.LossesOf(seat)}", TextRole.Body, s.You ? T.Gold : T.Text);
                Typography.Strong(rec);
                Ui.Text(Ui.Box(row, 790, 0, 96, 48), st == null ? "—" : $"{Math.Round(st.Omw * 100).ToString("0", Inv)}%", TextRole.Small, T.TextQuiet, TextAnchor.MiddleRight);
                if (!s.You)
                {
                    var them = s;
                    Ui.Clickable(row, () => ScoutClicked?.Invoke(them), style: HoverStyle.Row);
                }
            }
            if (done)
            {
                float lineY = 226 + b.CutSize * 52 + 11; // in the 24 px gap (445 for a cut of four)
                Ui.Image(Box("cut line", _view, 60, lineY, 780, 2), T.Highlight).raycastTarget = false;
                var label = Ui.Text(Box("cut label", _view, 846, lineY - 9, 114, 20), $"TOP {(b.CutSize == 4 ? "FOUR" : b.CutSize.ToString(Inv))} ▲", TextRole.Caption, T.GoldSoft, TextAnchor.MiddleRight);
                Typography.Strong(label);
            }
            var rule = Ui.Text(Box("standings rule", _view, 60, 676, 900, 52),
                "Each round pairs players on the same record, and no one meets the same player twice. Win 2 of 3 and you're in Sunday's top four; the order only sets the seeds.",
                TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            rule.resizeTextForBestFit = true;
            rule.resizeTextMinSize = UiTheme.Floor;
            rule.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            if (done) ThisWeekLine(e, 60, 732, 900, 26);
            else FinishLine(e, 60, 732, 900, 26);
        }

        /// <summary>"This week: entry 300 DP · paid 100 DP · finish bonus +2,050 DP · 2 Tournament Packs" (from round 3 on).</summary>
        private void ThisWeekLine(WeekendEntry e, float x, float y, float w, float h)
        {
            var T = UiTheme.Current;
            if (DivisionOf(e) is not WeekendDivision d) return;
            var line = Ui.Text(Box("this week", _view, x, y, w, h), ThisWeekText(e, d), TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            line.name = "ThisWeek";
            line.supportRichText = true;
            Ui.OneLine(line, UiTheme.Floor);
        }

        /// <summary>
        /// The This week line's words: the entry, the placement DP paid (<see cref="WeekendEntry.PaidDp"/>), the finish bonus paid
        /// (<see cref="WeekendEntry.PaidFinish"/>, JAK-156) or "no finish bonus" once it's lost, the packs.
        /// </summary>
        private string ThisWeekText(WeekendEntry e, WeekendDivision d)
        {
            var T = UiTheme.Current;
            var finish = e.PaidFinish > 0 ? $" · finish bonus <color={T.GoldHex}>+{N(e.PaidFinish)} DP</color>"
                : d.Finish.Length > 0 && e.Rounds.Done && Cup?.FinishAlive(e) != true ? " · no finish bonus" : "";
            return $"This week: entry {N(d.Entry)} DP · paid <color={T.GoldHex}>{N(e.PaidDp)} DP</color>{finish}" + (e.PaidPacks > 0 ? $" · {Packs(e.PaidPacks)}" : "");
        }

        /// <summary>
        /// Saturday's finish-bonus line under the standings while the rounds run (JAK-156, spec 6): "Finish bonus at 1-1: +1,350 DP
        /// so far" while every decided round of yours was played (<see cref="WeekendCup.FinishAlive"/>), else the lost line in the
        /// warning colour. Nothing for a room with no finish list.
        /// </summary>
        private void FinishLine(WeekendEntry e, float x, float y, float w, float h)
        {
            var T = UiTheme.Current;
            if (DivisionOf(e) is not WeekendDivision d || d.Finish.Length == 0) return;
            int you = YouSeat(e), wins = e.Rounds.WinsOf(you);
            bool alive = Cup?.FinishAlive(e) == true;
            var text = alive ? $"Finish bonus at {wins}-{e.Rounds.LossesOf(you)}: <color={T.GoldHex}>+{N(WeekendCup.FinishFor(d, wins))} DP</color> so far"
                : "Finish bonus lost: a round wasn't played out";
            var line = Ui.Text(Box("finish line", _view, x, y, w, h), text, TextRole.Small, alive ? T.TextSoft : T.Warn, TextAnchor.MiddleLeft);
            line.name = "FinishLine";
            line.supportRichText = true;
            Ui.OneLine(line, UiTheme.Floor);
        }

        /// <summary>The finish bonus's part of a Saturday situation line once round 3 is decided (the engine summary's words), or "".</summary>
        private string FinishPart(WeekendEntry e, WeekendDivision d)
        {
            if (d.Finish.Length == 0 || !e.Rounds.Done) return "";
            if (e.PaidFinish > 0) return $" Finish bonus +{N(e.PaidFinish)} DP (all three rounds played).";
            return Cup?.FinishAlive(e) == true ? "" : " No finish bonus: a round wasn't played out.";
        }

        private void Tables(WeekendBlock b, WeekendEntry e)
        {
            var T = UiTheme.Current;
            int you = YouSeat(e);
            int current = e.Rounds.Done ? -1 : e.Rounds.CurrentRound;
            float[] ys = { 170, 356, 542, 728 };
            for (int r = 0; r < e.Rounds.Rounds && r < 3; r++)
            {
                var block = Box($"round {r + 1}", _view, 1000, ys[r], 860, 172);
                Ui.Text(Ui.Box(block, 0, 0, 860, 26), r == current ? $"ROUND {r + 1} · NOW" : $"ROUND {r + 1}", TextRole.Small, r == current ? T.GoldSoft : T.Caption, TextAnchor.MiddleLeft);
                var tables = e.Rounds.TablesIn(r).OrderBy(t => t.Table).ToList();
                if (tables.Count == 0)
                {
                    Ui.Text(Ui.Box(block, 0, 28, 860, 32), $"Paired when round {r} is done.", TextRole.Small, T.TextQuiet, TextAnchor.MiddleLeft);
                    continue;
                }
                for (int k = 0; k < tables.Count && k < 4; k++)
                {
                    var t = tables[k];
                    bool mine = t.Has(you);
                    var row = Box($"table {r}.{k}", block, 0, 28 + k * 36, 860, 32);
                    bool waits = mine && !t.Decided && _state.CupNext() != null;
                    if (waits)
                    {
                        Ui.Image(row, T.Primary);
                        row = Ui.Box(row, 2, 2, 856, 28);
                    }
                    Ui.Image(row, mine ? T.RowSelected : k % 2 == 0 ? T.RowA : T.RowB);
                    float inset = waits ? -2 : 0;
                    Ui.Text(Ui.Box(row, 10 + inset, 0, 64, 32 + 2 * inset), $"Table {t.Table + 1}", TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft);
                    Side(row, e, t, t.A, 80 + inset, inset);
                    Ui.Text(Ui.Box(row, 414 + inset, 0, 32, 32 + 2 * inset), "v", TextRole.Caption, T.TextDim);
                    Side(row, e, t, t.B, 450 + inset, inset);
                    bool replay = mine && !t.Decided && e.Attempt > 0 && e.LiveMatch < 0;
                    Ui.Text(Ui.Box(row, 784 + inset, 0, 66, 32 + 2 * inset), t.Decided ? "" : replay ? "replay" : "—", TextRole.Caption, replay ? T.Warn : T.TextDim, TextAnchor.MiddleRight);
                }
            }
        }

        private void Side(RectTransform row, WeekendEntry e, SwissTable t, int seat, float x, float inset)
        {
            var T = UiTheme.Current;
            var s = e.Seats[seat];
            bool won = t.Decided && t.Winner == seat, lost = t.Decided && !won;
            var text = (won ? "● " : "") + (s.You ? $"You · {DeckOf(s)}" : $"{NameOf(s)} · {DeckOf(s)}");
            var color = s.You ? T.Gold : won ? T.Text : lost ? T.TextDim : T.TextFaint;
            var side = Ui.Plain(Ui.Text(Box("table side", row, x, 0, 330, 32 + 2 * inset), "", TextRole.Small, color, TextAnchor.MiddleLeft), text);
            if (won) Typography.Strong(side);
            OneLineTip(side, text);
        }

        /// <summary>The situation line (4.4 Saturday, 4.6 Sunday).</summary>
        private string Situation(WeekendBlock b, WeekendEntry e)
        {
            var T = UiTheme.Current;
            var d = DivisionOf(e);
            if (d == null) return "";
            var next = _state.CupNext();
            int you = YouSeat(e);
            if (!e.Rounds.Done)
            {
                int r = e.Rounds.CurrentRound;
                var table = e.Rounds.TableOf(r, you);
                if (table == null) return "";
                var them = e.Seats[table.Other(you)];
                int w = e.Rounds.WinsOf(you), l = e.Rounds.LossesOf(you);
                string head = $"Round {r + 1} of {e.Rounds.Rounds} · your table";
                if (e.Attempt > 0 && e.LiveMatch < 0 && !table.Decided) return $"{head} drew, so it's played again: {Who(them)}.";
                if (r < e.Rounds.Rounds - 1) return $"{head}: {Who(them)}. Win 2 of 3 and you're in Sunday's top four.";
                if (w >= 2) return $"{head}: {Who(them)}. You're in Sunday's top four either way: this round sets your seed.";
                if (w == 1) return $"{head}: {Who(them)}. Win this one and you're in Sunday's top four.";
                return $"{head}: {Who(them)}. This round decides {_state.CupPlaceText(3)} or {_state.CupPlaceText(4)}.";
            }
            var cut = e.Cut;
            if (cut == null) return "";
            string rec = Record(e);
            if (cut.YourSlot < 0)
            {
                int place = PlacementOf(b, e);
                if (Weekday != b.RoundsDay) return $"The top four, for the board. You finished {_state.CupPlaceText(place)} on Saturday.";
                var dp = (e.PaidDp > 0 ? $" +{N(e.PaidDp)} DP." : "") + FinishPart(e, d);
                return e.PaidPacks > 0 ? $"{rec}: {_state.CupPlaceText(place)}.{dp} {Packs(e.PaidPacks)} at the counter. The top four plays Sunday."
                    : $"{rec}: {_state.CupPlaceText(place)}.{dp} The 5th-8th pack needs all three rounds played. The top four plays Sunday.";
            }
            int m = cut.YourMatch();
            if (next is { } n && n.cut)
            {
                int cm = n.match - WeekendCup.CutMatchBase;
                var them = n.opponent;
                int seed = CutSeed(cut, Array.IndexOf(cut.Slots, them));
                if (cm == cut.Final)
                {
                    bool youA = cut.Pair(cm).a == cut.YourSlot;
                    int y = youA ? e.CutGamesA[cm] : e.CutGamesB[cm], t = youA ? e.CutGamesB[cm] : e.CutGamesA[cm];
                    return $"Your final, game {y + t + 1} (best of {(b.FinalBestOf == 3 ? "three" : b.FinalBestOf.ToString(Inv))}, {y}-{t}): #{seed} {Who(them)}.";
                }
                return $"Your semi-final: #{seed} {Who(them)}, best of {(b.SemisBestOf == 1 ? "one" : b.SemisBestOf.ToString(Inv))}.";
            }
            if (m >= 0)
            {
                // In the cut, Saturday: the round-3 result (pay as you go).
                int seed = cut.YourSlot >= 0 ? CutSeed(cut, cut.YourSlot) : 0;
                var sweep = Swept(e) && b.SweepPack > 0 ? ", one for winning every round" : "";
                return $"{rec}: into Sunday's top four as seed {seed}. +{N(e.PaidDp)} DP. {Packs(e.PaidPacks)} at the counter{sweep}.{FinishPart(e, d)}";
            }
            int placeCut = cut.Placement();
            var champ = cut.Champion >= 0 ? cut.Slots[cut.Champion] : null;
            int fg = cut.Final;
            string FinalScore(bool yoursFirst)
            {
                bool youA = cut.Pair(fg).a == cut.YourSlot;
                int a = e.CutGamesA[fg], c = e.CutGamesB[fg];
                int y = youA ? a : c, t = youA ? c : a;
                return yoursFirst ? $"{y}-{t}" : $"{Math.Max(y, t)}-{Math.Min(y, t)}";
            }
            if (placeCut == 0)
            {
                int more = d.Pay[0] - d.Pay[2], morePacks = d.Packs[0] - d.Packs[2];
                var board = _state.CupBoard(int.MaxValue);
                bool first = board.Count(x => x.division == d.Id && x.placement == 0) == 1 && board.Any(x => x.division == d.Id && x.placement == 0 && x.week == e.Week);
                return $"<color={T.GoldHex}>You won the {d.Name}!</color> ({FinalScore(true)} in the final) +{N(more)} DP more and {morePacks} more Tournament Pack{(morePacks == 1 ? "" : "s")} at the counter."
                       + (first && b.FirstTitleTokens > 0 ? $" And your first title here: +{b.FirstTitleTokens} Card Token{(b.FirstTitleTokens > 1 ? "s" : "")}." : "");
            }
            if (placeCut == 1 && champ != null)
            {
                int more = d.Pay[1] - d.Pay[2], morePacks = d.Packs[1] - d.Packs[2];
                return $"{NameOf(champ)} won the {d.Name}, {FinalScore(false)} in the final. You finished 2nd: +{N(more)} DP more, {morePacks} more Tournament Pack{(morePacks == 1 ? "" : "s")} at the counter.";
            }
            if (placeCut == 2)
            {
                int semi = Enumerable.Range(0, 2).FirstOrDefault(x => cut.IsYours(x));
                var winner = cut.Winners[semi] >= 0 ? cut.Slots[cut.Winners[semi]] : null;
                return winner != null ? $"{NameOf(winner)} beat you in the semi-final. You finished {_state.CupPlaceText(2)}, paid on Saturday." : $"You finished {_state.CupPlaceText(2)}, paid on Saturday.";
            }
            return $"{rec}, into the top four.";
        }

        // ---- The top four's tree (4.5) ------------------------------------------------------------------------------------

        private sealed class FourLayout
        {
            public float W = 300, H = 96, PlaqueY = 540, CaptionY = 196, Well = 80, TextX = 96, NameY = 6, NameH = 24, DeckY = 30, DeckH = 20, EloY = 50, EloH = 18, ChipY = 70, ChipH = 20;
            public float[] Columns = { 160, 810, 1460 }, SemiY = { 236, 352 }, FinalY = { 240, 400 };
            public int NameSize = 18, DeckSize = 14, EloSize = 14, ChipSize = 14;
            public float TextW => W - TextX - 8;
        }

        private static readonly FourLayout Four = new FourLayout();

        private void Tree(WeekendBlock b, WeekendEntry e)
        {
            var T = UiTheme.Current;
            var cut = e.Cut!;
            var L = Four;
            Ui.Text(Box("caption semi 1", _view, L.Columns[0], L.CaptionY, L.W, 30), "SEMI-FINAL", TextRole.Small, T.Caption);
            Ui.Text(Box("caption final", _view, L.Columns[1], L.CaptionY, L.W, 30), $"FINAL · BEST OF {b.FinalBestOf}", TextRole.Small, T.GoldSoft);
            Ui.Text(Box("caption semi 2", _view, L.Columns[2], L.CaptionY, L.W, 30), "SEMI-FINAL", TextRole.Small, T.Caption);
            // Connectors first: each semi slot's elbow to its final slot; lit gold along a winner's path.
            var dim = T.Text.WithAlpha(0.18f);
            for (int lit = 0; lit < 2; lit++)
                for (int semi = 0; semi < 2; semi++)
                {
                    float x0 = semi == 0 ? L.Columns[0] + L.W : L.Columns[2];
                    float x1 = semi == 0 ? L.Columns[1] : L.Columns[1] + L.W;
                    float elbow = (x0 + x1) / 2, target = L.FinalY[semi] + L.H / 2;
                    var (pa, pb) = cut.Pair(semi);
                    for (int k = 0; k < 2; k++)
                    {
                        int slot = k == 0 ? pa : pb;
                        bool through = slot >= 0 && cut.Winners[semi] == slot;
                        if (through != (lit == 1)) continue;
                        var color = through ? T.Highlight : dim;
                        float y = L.SemiY[k] + L.H / 2;
                        HLine(x0, elbow, y, color);
                        VLine(elbow, y, target, color);
                        if (through || cut.Winners[semi] < 0) HLine(elbow, x1, target, color);
                    }
                }
            for (int semi = 0; semi < 2; semi++)
            {
                var (pa, pb) = cut.Pair(semi);
                for (int k = 0; k < 2; k++) Slot(b, e, L.Columns[semi == 0 ? 0 : 2], L.SemiY[k], k == 0 ? pa : pb, semi, "");
            }
            var (fa, fb) = cut.Pair(cut.Final);
            Slot(b, e, L.Columns[1], L.FinalY[0], fa, cut.Final, "Winner of semi-final 1");
            Slot(b, e, L.Columns[1], L.FinalY[1], fb, cut.Final, "Winner of semi-final 2");
            if (b.FinalBestOf > 1)
            {
                int need = b.FinalBestOf / 2 + 1;
                for (int k = 0; k < 2; k++)
                {
                    int won = k == 0 ? e.CutGamesA[cut.Final] : e.CutGamesB[cut.Final];
                    var pips = string.Join(" ", Enumerable.Range(0, need).Select(g => g < won ? $"<color={T.GoldHex}>●</color>" : $"<color={T.TextDimHex}>○</color>"));
                    var text = Ui.Text(Box($"pips {k}", _view, L.Columns[1], L.FinalY[k] + L.H + 2, L.W, 22), pips, TextRole.Body, T.TextDim);
                    text.name = k == 0 ? "PipsA" : "PipsB";
                    text.supportRichText = true;
                }
            }
            var vs = Ui.Text(Box("vs", _view, L.Columns[1], 360, L.W, 40), "VS", TextRole.Heading, T.TextDim);
            Typography.Strong(vs);
            Plaque(b, e, L);
            Ladder(b, e);
        }

        private void HLine(float x1, float x2, float y, Color color) =>
            Ui.Image(Ui.Box(_view, Math.Min(x1, x2), y - 1.5f, Math.Abs(x2 - x1), 3), color).raycastTarget = false;

        private void VLine(float x, float y1, float y2, Color color) =>
            Ui.Image(Ui.Box(_view, x - 1.5f, Math.Min(y1, y2) - 1.5f, 3, Math.Abs(y2 - y1) + 3), color).raycastTarget = false;

        private void Slot(WeekendBlock b, WeekendEntry e, float x, float y, int slot, int match, string undecided)
        {
            var T = UiTheme.Current;
            var L = Four;
            var cut = e.Cut!;
            var box = Box($"slot {slot} at match {match}", _view, x, y, L.W, L.H);
            if (slot < 0)
            {
                Ui.Image(box, T.Well);
                Ui.Text(Ui.Box(box, 12, 0, L.W - 24, L.H - 24), undecided, TextRole.Small, T.TextQuiet);
                SlotChip(box, "—", T.Inset, T.TextDim);
                return;
            }
            var s = cut.Slots[slot];
            int winner = cut.Winners[match];
            bool won = winner == slot, lost = winner >= 0 && !won;
            bool live = match == cut.YourMatch() && s.You;
            if (match == cut.YourMatch() && !s.You && cut.IsYours(match)) live = true;
            Ui.Image(box, live ? T.Primary : won ? T.Highlight : T.Inset);
            var fill = Ui.Box(box, 3, 3, L.W - 6, L.H - 6);
            Ui.Image(fill, s.You ? T.RowSelected : won && match == cut.Final ? T.GoldWash : T.RowA);
            if (lost) box.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            Face(box, s, 8, 8, L.Well);
            var name = Ui.Text(Ui.Box(box, L.TextX, L.NameY, L.TextW, L.NameH), NameOf(s), L.NameSize, s.You ? T.Gold : T.Text, TextAnchor.MiddleLeft);
            name.font = Typography.Font(Typography.FaceOf(TextRole.Body));
            Typography.Strong(name);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = UiTheme.Floor;
            name.resizeTextMaxSize = L.NameSize;
            var deck = DeckOf(s);
            OneLineTip(Ui.Text(Ui.Box(box, L.TextX, L.DeckY, L.TextW, L.DeckH), deck, L.DeckSize, T.TextFaint, TextAnchor.MiddleLeft), deck);
            int seat = Array.IndexOf(e.Seats, s);
            var third = seat >= 0 ? $"#{CutSeed(cut, slot)} · {e.Rounds.WinsOf(seat)}-{e.Rounds.LossesOf(seat)}" : $"#{CutSeed(cut, slot)}";
            Ui.Text(Ui.Box(box, L.TextX, L.EloY, L.TextW, L.EloH), third, L.EloSize, T.TextQuiet, TextAnchor.MiddleLeft);
            if (live) SlotChip(box, "▶ YOUR MATCH", T.Primary, T.Text);
            else if (won) SlotChip(box, match == cut.Final ? "♛ CHAMPION" : "♛ WON", T.Highlight, T.OnAccent);
            else if (lost) SlotChip(box, "OUT", T.Inset, T.TextDim);
            else SlotChip(box, "—", T.Inset, T.TextDim);
            if (!s.You)
            {
                var them = s;
                Ui.Clickable(fill, () => ScoutClicked?.Invoke(them), style: HoverStyle.Row);
            }
        }

        private static void SlotChip(RectTransform box, string text, Color fill, Color ink)
        {
            var L = Four;
            var chip = Ui.Box(box, L.TextX, L.ChipY, L.TextW, L.ChipH);
            Ui.Image(chip, fill).raycastTarget = false;
            Typography.Strong(Ui.Text(chip, text, L.ChipSize, ink));
        }

        private void Plaque(WeekendBlock b, WeekendEntry e, FourLayout L)
        {
            var T = UiTheme.Current;
            var cut = e.Cut!;
            var d = DivisionOf(e);
            var plaque = Box("plaque", _view, L.Columns[1], L.PlaqueY, L.W, L.H);
            int champ = cut.Champion;
            Ui.Image(plaque, champ >= 0 ? T.Highlight : T.Inset);
            Ui.Image(Ui.Box(plaque, 2, 2, L.W - 4, L.H - 4), champ >= 0 ? T.GoldWash : T.Panel);
            Typography.Strong(Ui.Text(Ui.Box(plaque, 0, 8, L.W, 24), "♛ CHAMPION", UiTheme.Mapped(L.ChipSize + 3), champ >= 0 ? T.Gold : T.Caption));
            var who = champ >= 0 ? (cut.Slots[champ].You ? "You!" : NameOf(cut.Slots[champ]))
                : d != null ? $"+{N(d.Pay[0])} DP · {Packs(d.Packs[0])}" : "";
            var t = Ui.Text(Ui.Box(plaque, 8, 36, L.W - 16, L.H - 42), who, UiTheme.Mapped(champ >= 0 ? L.NameSize + 6 : L.NameSize - 1), champ >= 0 ? T.Text : T.Gold);
            Typography.Strong(t);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = UiTheme.Floor;
            t.resizeTextMaxSize = t.fontSize;
        }

        /// <summary>The pay ladder under the plaque (totals), yours "▶" in gold; then the This week line.</summary>
        private void Ladder(WeekendBlock b, WeekendEntry e)
        {
            var T = UiTheme.Current;
            var d = DivisionOf(e);
            if (d == null) return;
            int mine = PlacementOf(b, e);
            if (e.Cut?.YourSlot >= 0 && e.Cut.Placement() < 0) mine = -1;
            var rows = new List<string>();
            var profile = _state.Profile!;
            for (int p = 0; p < d.Pay.Length && p < d.Packs.Length; p++)
            {
                var head = p == 0 ? "Champion" : _state.CupPlaceText(p);
                var parts = new List<string>();
                if (d.Pay[p] > 0) parts.Add($"+{N(d.Pay[p])} DP");
                if (d.Packs[p] > 0) parts.Add(Packs(d.Packs[p]));
                if (p == 0 && b.FirstTitleTokens > 0 && !profile.Seen.Contains(WeekendCup.TokenSeen(d.Id))) parts.Add(b.FirstTitleTokens == 1 ? "a Card Token" : $"{b.FirstTitleTokens} Card Tokens");
                var row = $"{head}: {string.Join(" · ", parts)}" + (p >= 3 && d.Packs[p] > 0 ? " (all three rounds played)" : "");
                rows.Add(p == mine ? $"<color={T.GoldHex}>▶ {row}</color>" : row);
            }
            // Then the This week line (4.2), inside the ladder's box.
            rows.Add(ThisWeekText(e, d));
            var ladder = Ui.Text(Box("ladder", _view, 720, 650, 480, 140), string.Join("\n", rows), TextRole.Small, T.TextMuted, TextAnchor.UpperCenter);
            ladder.name = "Ladder";
            ladder.supportRichText = true;
            ladder.resizeTextForBestFit = true;
            ladder.resizeTextMinSize = UiTheme.Floor;
            ladder.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
        }

        // ---- The Board (section 6) ----------------------------------------------------------------------------------------

        private List<(int week, string division, string text, bool now)> BoardRows()
        {
            var rows = new List<(int, string, string, bool)>();
            var profile = _state.Profile;
            var b = Block;
            if (profile == null || b == null) return rows;
            var T = UiTheme.Current;
            int week = WeekNow;
            foreach (var x in _state.CupBoard(12))
            {
                var room = b.Division(x.division)?.Name ?? x.division;
                var place = _state.CupPlaceText(x.placement);
                if (x.placement == 0) place = $"<color={T.GoldHex}>{place}</color>";
                var champ = x.champion == BracketEntrant.YouId ? $"<color={T.GoldHex}>you</color>" : NameOfId(x.champion);
                rows.Add((x.week, x.division, $"Week {x.week + 1} · {room} · {place} · won by {champ}", x.week == week));
            }
            // The current week from entry until it's settled.
            if (Entry is WeekendEntry e && !rows.Any(r => r.Item1 == e.Week && r.Item2 == e.Division))
            {
                var room = b.Division(e.Division)?.Name ?? e.Division;
                var stage = !e.Rounds.Done ? "in the rounds" : InCut(e) && e.Cut!.Placement() < 0 ? "in the top four" : StageWords(b, e).ToLowerInvariant();
                rows.Insert(0, (e.Week, e.Division, $"Week {e.Week + 1} · {room} · {stage}", e.Week == week));
            }
            return rows.Take(12).ToList();
        }

        private void BoardTab(WeekendBlock b, WeekendEntry? e)
        {
            var T = UiTheme.Current;
            Ui.Text(Box("board caption", _view, 60, 170, 1000, 26), "GUS'S BOARD · YOUR LAST 12 WEEKS", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            var rows = BoardRows();
            if (rows.Count == 0)
                Ui.Text(Box("board empty", _view, 60, 200, 1000, 48), "Nothing on the board yet. The weeks you enter show here.", TextRole.Body, T.TextSoft, TextAnchor.MiddleLeft).name = "BoardEmpty";
            for (int i = 0; i < rows.Count; i++)
            {
                var row = Box($"board {i}", _view, 60, 200 + i * 52, 1000, 48);
                row.name = rows[i].now ? "BoardRowNow" : "BoardRow";
                Ui.Image(row, rows[i].now ? T.RowSelected : i % 2 == 0 ? T.RowA : T.RowB);
                var text = Ui.Text(Ui.Box(row, 20, 0, 960, 48), rows[i].text, TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                text.supportRichText = true;
                OneLineTip(text, System.Text.RegularExpressions.Regex.Replace(rows[i].text, "<.*?>", ""));
            }
            GusLine(ShopVoice.WeekendBoardHook, 868, 40);
        }

        // ---- Collect (section 5) ------------------------------------------------------------------------------------------

        private void CollectButton()
        {
            var T = UiTheme.Current;
            var profile = _state.Profile!;
            int owed = _state.CupOwed;
            if (owed == 0) return;
            var label = $"Collect {Packs(owed)}";
            bool other = _enter != null || _duel != null;
            _collectPrimary = !other;
            _collect = other
                ? Ui.BoxButton(_view, 1400, 960, 460, 56, label, CollectClicked, TextRole.Label)
                : Ui.BoxButton(_view, 760, 950, 400, 76, label, CollectClicked, TextRole.Heading);
            _collect.name = "CollectButton";
            _collect.targetGraphic.color = other ? T.Button : T.Primary;
            _boxes.Add(("collect", (RectTransform)_collect.transform));
            bool openable = _state.CupCollectable > 0 && _shop != null;
            if (!openable)
            {
                _collect.interactable = false;
                var tip = _collect.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Collect";
                tip.Body = "These packs can't be opened in this build. They stay at the counter.";
            }
        }

        /// <summary>Opens every owed pack (CampaignState.CollectCupPacks: opened and saved), then shows them with the shop's opening view.</summary>
        private void CollectClicked()
        {
            if (_state.Profile == null || _shop == null || _state.CupCollectable == 0) return;
            var opened = _state.CollectCupPacks();
            var sets = _state.LastCollectedSets;
            if (opened == null || opened.Count == 0) { Sounds.Play("error"); Refresh(); return; }
            var packs = new List<(PackSet set, List<(Pull pull, bool isNew, Added added)> pulls)>();
            for (int i = 0; i < opened.Count && i < sets.Count; i++) packs.Add((sets[i], opened[i]));
            int n = packs.Count;
            DebugCollectedPacks = n;
            _shop.OpenCounterPacks("Weekend Cup prize", packs, () =>
            {
                _overDoneFrame = Time.frameCount;
                if (!IsOpen) return;
                _message = $"Collected {Packs(n)}.";
                Refresh();
            });
        }

        // ---- Shared pieces ------------------------------------------------------------------------------------------------

        /// <summary>A portrait well: the face, else the initial (you: the placeholder fill).</summary>
        private void Face(RectTransform parent, BracketEntrant s, float x, float y, float size)
        {
            var T = UiTheme.Current;
            var well = Ui.Box(parent, x, y, size, size);
            Ui.Image(well, s.You ? T.Placeholder : T.Well);
            well.gameObject.AddComponent<RectMask2D>();
            if (s.You || !Portraits.PlaceHead(well, s.Character))
            {
                var name = NameOf(s);
                var initial = Ui.Text(Ui.Box(well, 0, 0, size, size), s.You ? (size >= 60 ? "YOU" : "Y") : name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "?",
                    size >= 60 ? 22 : UiTheme.Size(TextRole.Label), T.TextMuted);
                Typography.Strong(initial);
            }
        }

        /// <summary>One line at the role's size down to the floor, then "…"; a cut text's whole string in its tooltip.</summary>
        private static void OneLineTip(Text t, string whole)
        {
            var before = t.text;
            Ui.OneLine(t, UiTheme.Floor);
            if (t.text == before) return;
            if (t.GetComponent<TipOnHover>() == null)
            {
                t.raycastTarget = true;
                var tip = t.gameObject.AddComponent<TipOnHover>();
                tip.Body = whole.Length > 0 ? whole : before;
                PadStop(t);
            }
        }

        // ---- Controller ---------------------------------------------------------------------------------------------------

        /// <summary>The pad's Back in the Cursor style (DuelController.ControllerBack): Back, as Esc. (The mutant m:cursorback: nothing.)</summary>
        public void ControllerBack()
        {
            // (Not while the shop's opening is over the screen: it takes the back for its Done, as Esc in Update.)
            if (!IsOpen || DebugPadMutant == "m:cursorback" || _shop != null && _shop.DebugOverEditor || Time.frameCount - _overDoneFrame <= 1) return;
            BackClicked?.Invoke();
        }

        /// <summary>
        /// For checks (`-padmutant m:weekend` / `m:weekendback` / `m:stops`, -padcheck's Campaign rows): one of this screen's pad
        /// behaviours off ("" none). Set and cleared by those rows only.
        /// </summary>
        internal static string DebugPadMutant = "";

        /// <summary>The tab buttons as last drawn (Enter, Rounds, Board): the Highlight style's start when no big button shows.</summary>
        private readonly Button?[] _tabButtons = new Button?[3];

        /// <summary>A tooltip's box nothing clicks: a stop for the Highlight frame (C4c, E.10.5; the mutant m:stops leaves it off).</summary>
        private static void PadStop(Component at)
        {
            if (DebugPadMutant != "m:stops" && at.GetComponent<PadHoverStop>() == null) at.gameObject.AddComponent<PadHoverStop>();
        }

        /// <summary>The start: Enter, Duel or Collect when it shows in the big slot and can act, else the tab shown.</summary>
        private RectTransform? PadStart()
        {
            if (_enter != null && _enter.interactable) return (RectTransform)_enter.transform;
            if (_duel != null && _duel.interactable) return (RectTransform)_duel.transform;
            if (_collect != null && _collectPrimary && _collect.interactable) return (RectTransform)_collect.transform;
            var tab = _tab >= 0 && _tab < _tabButtons.Length ? _tabButtons[_tab] : null;
            return tab != null ? (RectTransform)tab.transform : null;
        }

        /// <summary>
        /// The Highlight style's screen (C4c): "weekend", the frame over the view while it's open and in front (not under the shop's
        /// pack opening, a scout report or a Picker). No allocation.
        /// </summary>
        public PadScreen? PadScreenNow()
        {
#if ENABLE_INPUT_SYSTEM
            if (DebugPadMutant == "m:weekend" || _root == null || !_root.gameObject.activeInHierarchy || !PadFocus.InFront(_root)) return null;
            return new PadScreen(PadId, PadKind.Frame, _root);
#else
            return null;
#endif
        }

        private const string PadId = "weekend";

        RectTransform IPadScreen.Owner => _root;

        bool IPadScreen.PadMove(Vector2Int dir, bool repeat) => false;

        /// <summary>B: Back (Esc's; the pad's half of Update's comment); always B's, never the duel's prompt. LB / RB: the tabs (Rounds skipped until you've entered).</summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            if (Picker.AnyOpen || !IsOpen) return false; // (the keyboard counts) the Picker reads its own buttons
            if (action == PadAction.Back)
            {
                if (DebugPadMutant == "m:weekendback" || KeyConfirm.AnyOpen) return false;
                // The shop's opening over the screen takes it for its Done (as Esc), and the frame it closed on.
                if (_shop != null && _shop.DebugOverEditor || Time.frameCount - _overDoneFrame <= 1) return true;
                BackClicked?.Invoke();
                return true;
            }
            if (KeyConfirm.AnyOpen) return false; // (a question over the screen reads its own buttons)
            // Y and View do nothing here: taken, so they never reach the duel's Skip, phase picker or terms (C4c; m:unused: as before).
            if (action == PadAction.Extra || action == PadAction.Terms) return DebugPadMutant != "m:unused";
            if (action != PadAction.PagePrev && action != PadAction.PageNext) return false;
            int step = action == PadAction.PageNext ? 1 : -1;
            for (int to = _tab + step; to >= 0 && to <= (int)Tab.Board; to += step)
            {
                if (to == (int)Tab.Rounds && Entry == null) continue; // (off until you've entered)
                PickTab(to);
                break;
            }
            return true; // (LB / RB are the tabs here: always taken, past the ends too)
        }

        string? IPadScreen.PadLegend => ControllerBindings.Cached("weekend", () =>
            $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
            + $"{ControllerBindings.Label(PadAction.PagePrev)} / {ControllerBindings.Label(PadAction.PageNext)}  tabs  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");

        /// <summary>For checks: the screen's root (its rows are found under it).</summary>
        public RectTransform DebugRoot => _root;

        // ---- For checks ---------------------------------------------------------------------------------------------------

        /// <summary>The tab shown (0 Enter, 1 Rounds, 2 Board) and whether the Rounds tab shows the tree.</summary>
        public int DebugTab => _tab;
        public bool DebugTree => _tree;
        /// <summary>Every text on the screen (markup kept).</summary>
        public string DebugText => string.Join("\n", _view.GetComponentsInChildren<Text>().Select(t => t.text));
        public string DebugPlainText => System.Text.RegularExpressions.Regex.Replace(DebugText, "<.*?>", "");
        public string DebugRoom => _room;
        public string DebugDeck => _deck;
        public void DebugPickTab(int tab) => PickTab(tab);
        public void DebugPickRoom(string id) { _room = id; _deck = ""; Refresh(); }
        public void DebugPickDeck(string deck) { _deck = deck; Refresh(); }
        public void DebugShowTree(bool tree) { _treePicked = true; _tree = tree; Refresh(); }
        public void DebugRefresh() => Refresh();
        /// <summary>Enter: shown, on, its label; the reason line and its colour; the cost line and its colour.</summary>
        public (bool shown, bool on, string label) DebugEnter => _enter == null ? (false, false, "") : (true, _enter.interactable, _enter.GetComponentInChildren<Text>().text);
        public (string text, Color color) DebugReason => _reason == null ? ("", Color.clear) : (_reason.text, _reason.color);
        public (string text, Color color) DebugCost => _cost == null ? ("", Color.clear) : (_cost.text, _cost.color);
        public (bool shown, bool primary, bool on, string label) DebugCollect =>
            _collect == null ? (false, false, false, "") : (true, _collectPrimary, _collect.interactable, _collect.GetComponentInChildren<Text>().text);
        public string DebugDuelLabel => _duel == null ? "" : _duel.GetComponentInChildren<Text>().text;
        public int DebugCollectedPacks { get; private set; }
        public void DebugCollectClick() { if (_collect != null && _collect.interactable) _collect.onClick.Invoke(); }
        /// <summary>Screen points (pixels, bottom-left origin) of Enter and Collect, for real clicks.</summary>
        public Vector2? DebugEnterOnScreen => _enter != null && _enter.gameObject.activeInHierarchy ? OnScreen((RectTransform)_enter.transform) : null;
        public Vector2? DebugCollectOnScreen => _collect != null && _collect.gameObject.activeInHierarchy ? OnScreen((RectTransform)_collect.transform) : null;

        private static Vector2 OnScreen(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>()?.rootCanvas;
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }

        /// <summary>
        /// The layout's problems: a remembered box that leaves its parent's rect or the 1920x1080 canvas; a text below the floor
        /// (best fit as used); a text that doesn't fit its box (wrapped past its height, or one line past its width).
        /// </summary>
        public List<string> DebugProblems()
        {
            var problems = new List<string>();
            Canvas.ForceUpdateCanvases();
            foreach (var (what, box) in _boxes)
            {
                if (box == null || !box.gameObject.activeInHierarchy) continue;
                var parent = box.parent as RectTransform;
                if (parent == null) continue;
                var r = new Rect(box.anchoredPosition.x, -box.anchoredPosition.y, box.sizeDelta.x, box.sizeDelta.y);
                var pr = parent == _view ? new Rect(0, 0, 1920, 1080) : new Rect(0, 0, parent.rect.width, parent.rect.height);
                if (r.xMin < pr.xMin - 0.5f || r.yMin < pr.yMin - 0.5f || r.xMax > pr.xMax + 0.5f || r.yMax > pr.yMax + 0.5f)
                    problems.Add($"{what} {r} leaves its parent {pr}");
            }
            foreach (var t in _view.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(t.text)) continue;
                float scale = t.canvas != null ? t.canvas.scaleFactor : 1f;
                float size = t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, scale) : t.fontSize;
                if (size > 0 && size < UiTheme.Floor - 0.5f) problems.Add($"\"{t.text}\" at {size:0.0}");
                if (!t.resizeTextForBestFit)
                {
                    var rect = t.rectTransform.rect;
                    if (t.preferredHeight > rect.height + 2 && rect.height > 0) problems.Add($"\"{t.text}\" needs {t.preferredHeight:0} > {rect.height:0} high");
                }
            }
            return problems;
        }
    }
}
