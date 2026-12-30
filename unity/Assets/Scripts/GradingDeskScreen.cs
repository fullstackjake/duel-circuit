using System;
using System.Collections;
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
    /// Gauge &amp; Gilt's Grading Desk, reached from the Card Shop (Odile Varga, "the Loupe", speaks every result):
    /// <list type="bullet">
    /// <item>Grade: send a Raw copy (or crack a slab and resubmit) for a fee by its value; the odds are shown; standard
    /// is back in 3 duels, express now at twice the fee. Copies at the desk wait in a list until you collect them, and
    /// each comes back with a reveal: the number first, then the label.</item>
    /// <item>Sell: pick copies; each pays a quarter of its value, never more than half of what you paid.</item>
    /// <item>Used: 24 copies of real printings at their value, new every 5 duels, and special orders.</item>
    /// </list>
    /// Purchases and sales arm on the first click and go through on the second, as elsewhere.
    /// </summary>
    public sealed class GradingDeskScreen : MonoBehaviour
    {
        private enum Tab { Grade, Sell, Used }
        private const int PerPage = 10;

        private CampaignState _state = null!;
        private ICardDataProvider _cards = null!;
        private RectTransform _root = null!, _list = null!, _detail = null!, _tabs = null!;
        private Text _dp = null!, _status = null!, _pageLabel = null!;
        private GameObject _searchBox = null!, _prev = null!, _next = null!;
        private Tab _tab = Tab.Grade;
        private int _page;
        private string _search = "";
        private CardCopy? _selected;
        private Listing? _listing;
        private bool _express;
        private readonly HashSet<CardCopy> _picks = new HashSet<CardCopy>();
        private string? _armed;
        private float _armedAt;
        private RectTransform? _overlay;
        private readonly Queue<CardCopy> _reveals = new Queue<CardCopy>();
        /// <summary>The notebook's word on each queued reveal's try (Odile's line at the label).</summary>
        private readonly Dictionary<CardCopy, TryNote> _revealNotes = new Dictionary<CardCopy, TryNote>();
        /// <summary>Sell spares' confirm (SellSpares.cs) and the Sell tab's "Spares only" chip (KEEP-COPIES-UI 3-4).</summary>
        private readonly SparesConfirm _sparesConfirm = new SparesConfirm();
        private bool _sparesOnly;
        private RectTransform _chips = null!;
        /// <summary>What Sell spares would sell, what decks need and who picks what: taken on each redraw of a copy list, never per frame.</summary>
        private (List<CardCopy> spares, Func<uint, int> needed, Dictionary<int, List<string>> pickedIn) _now =
            (new List<CardCopy>(), _ => 0, new Dictionary<int, List<string>>());
        private HashSet<CardCopy> _spareSet = new HashSet<CardCopy>();
        /// <summary>The spares (<see cref="_now"/>) need taking again: the screen opened, the tab changed, a sale or a tick.</summary>
        private bool _nowStale = true;

        public event Action? Closed;
        private Profile Profile => _state.Profile!;
        private Collection Collection => Profile.Collection;

        public void Init(CampaignState state, ICardDataProvider cards)
        {
            _state = state;
            _cards = cards;
            Build();
            _root.gameObject.SetActive(false);
        }

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        public void Open()
        {
            if (_state.Profile == null) return;
            _root.gameObject.SetActive(true);
            _picks.Clear();
            _nowStale = true;
            Say(GradingDesk.Ready(Profile) > 0
                ? $"{GradingDesk.Ready(Profile)} of yours {(GradingDesk.Ready(Profile) == 1 ? "is" : "are")} back from the case room. Collect {(GradingDesk.Ready(Profile) == 1 ? "it" : "them")} below."
                : "Bring me something worth looking at. I grade what's in front of me, not what you hope it is.");
            Show(_tab);
        }

        public void Close()
        {
            _sparesConfirm.Close();
            if (_overlay != null) Destroy(_overlay.gameObject);
            _overlay = null;
            _root.gameObject.SetActive(false);
            _state.Save();
            Closed?.Invoke();
        }

        private void Say(string line) => _status.text = $"<color=#C9A04A>Odile:</color> <color=#CCD3E0>{line}</color>";

        // ---- Layout -----------------------------------------------------------------------------------

        private void Build()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "grading"); // this screen stays navy in every palette for now (JAK-214)
            _root = Ui.Overlay(transform, "GradingDesk", 15);
            Ui.Image(_root, Ui.Hex("#141821"));
            Ui.Image(Ui.Box(_root, 0, 0, 1920, 90), Ui.Hex("#0D1017"));
            Typography.Strong(Ui.Text(Ui.Box(_root, 40, 0, 680, 90), "GAUGE & GILT · GRADING DESK", TextRole.Title, Ui.Hex("#EFE6D2"), TextAnchor.MiddleLeft));
            _dp = Ui.Text(Ui.Box(_root, 760, 0, 400, 90), "", TextRole.Heading, Ui.Hex("#FFC940"), TextAnchor.MiddleLeft);
            Ui.BoxButton(_root, 1720, 22, 160, 46, "Back", Close, TextRole.Label);
            _tabs = Ui.Box(_root, 40, 104, 900, 48);
            _searchBox = Ui.Input(Ui.Box(_root, 40, 168, 820, 44), "Search your copies by name", UiTheme.Size(TextRole.Small), v => { _search = v; _page = 0; Show(_tab); }).gameObject;
            _chips = Ui.Box(_root, 610, 168, 250, 44); // the Sell tab's All copies / Spares only (the search box is 560 wide there)
            _list = Ui.Box(_root, 40, 222, 820, PerPage * 70);
            _prev = Ui.BoxButton(_root, 40, 940, 140, 40, "< Prev", () => { _page--; Show(_tab); }, TextRole.Label).gameObject;
            _pageLabel = Ui.Text(Ui.Box(_root, 190, 940, 480, 40), "", TextRole.Small, Color.white);
            _next = Ui.BoxButton(_root, 720, 940, 140, 40, "Next >", () => { _page++; Show(_tab); }, TextRole.Label).gameObject;
            _detail = Ui.Box(_root, 900, 168, 980, 822);
            Ui.Image(_detail, Ui.Hex("#1A1F2B"));
            _status = Ui.Text(Ui.Box(_root, 40, 1010, 1840, 50), "", TextRole.Small, Color.white, TextAnchor.MiddleLeft);
            _status.supportRichText = true;
        }

        private void Clear(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--) Destroy(rt.GetChild(i).gameObject);
        }

        private void Show(Tab tab)
        {
            using var navy = UiTheme.Hold(Palette.Classic, "grading-tab"); // this screen stays navy in every palette for now (JAK-214)
            // A different tab (or page) drops anything armed; a redraw of the same screen keeps it, so the second click confirms.
            if (_tab != tab) { _page = 0; _selected = null; _focus = null; _listing = null; _picks.Clear(); _armed = null; _nowStale = true; }
            _tab = tab;
            _dp.text = $"{Profile.Dp:N0} DP";
            Clear(_tabs);
            int ready = GradingDesk.Ready(Profile);
            var names = new[] { ready > 0 ? $"Grade <color=#7BD88F>({ready})</color>" : "Grade", "Sell", "Used" };
            for (int i = 0; i < 3; i++)
            {
                var t = (Tab)i;
                var button = Ui.BoxButton(_tabs, i * 208, 0, 200, 48, names[i], () => Show(t), TextRole.Label);
                button.targetGraphic.color = t == tab ? Ui.Hex("#2E3A55") : Ui.Hex("#1E2535");
                button.GetComponentInChildren<Text>().supportRichText = true;
                if (t == tab) Ui.Image(Ui.Box(_tabs, i * 208, 45, 200, 3), Ui.Hex("#C9A04A")).raycastTarget = false;
            }
            Clear(_list);
            Clear(_detail);
            Clear(_chips);
            _searchBox.SetActive(tab != Tab.Used);
            ((RectTransform)_searchBox.transform).sizeDelta = new Vector2(tab == Tab.Sell ? 560 : 820, 44);
            _prev.SetActive(tab != Tab.Used);
            _next.SetActive(tab != Tab.Used);
            if (tab == Tab.Used) { ShowMarket(); return; }
            // The spares, what decks need and the picks (SparesNow loads every saved deck): taken when the Sell tab opens and after
            // a sale, a Sell spares or a tick; an arrow, a page or a search keystroke reuses them.
            if (tab == Tab.Sell)
            {
                if (_nowStale)
                {
                    _now = _state.SparesNow();
                    _spareSet = new HashSet<CardCopy>(_now.spares);
                    _nowStale = false;
                }
                Chips(_chips, _sparesOnly, on => { _sparesOnly = on; _page = 0; Show(_tab); });
            }
            ShowCopies(tab);
        }

        /// <summary>The Sell tab's two chips, All copies and Spares only (F switches): the one on has the tab look.</summary>
        internal static void Chips(RectTransform group, bool sparesOnly, Action<bool> pick)
        {
            var T = UiTheme.Current;
            foreach (var (words, x, spares) in new[] { ("All copies", 0f, false), ("Spares only", 128f, true) })
            {
                bool on = spares == sparesOnly;
                var chip = Ui.BoxButton(group, x, 0, 122, 44, words, () => pick(spares), TextRole.Label);
                chip.name = spares ? "ChipSpares" : "ChipAll";
                chip.targetGraphic.color = on ? T.TabOn : T.Button;
                chip.GetComponentInChildren<Text>().color = T.Text;
                if (on) Ui.Image(Ui.Box(group, x, 41, 122, 3), T.Gold).raycastTarget = false;
            }
        }

        // ---- Copy lists (Grade and Sell) -----------------------------------------------------------------

        private List<CardCopy> CopiesFor(Tab tab)
        {
            var copies = tab == Tab.Sell && _sparesOnly ? _now.spares.Where(c => !c.AtDesk) : Collection.All.Where(c => !c.AtDesk);
            if (_search.Length > 0)
                copies = copies.Where(c => (_cards.Get(c.Code)?.Name ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0);
            return Grouped(copies, Collection, _cards);
        }

        /// <summary>
        /// A long copy list grouped by card (KEEP-COPIES-UI 4.1): the cards by their best copy's value (most first), then name;
        /// inside a card, its copies by value, then id. The valuable copies stay on top and a card's copies sit together.
        /// </summary>
        internal static List<CardCopy> Grouped(IEnumerable<CardCopy> copies, Collection collection, ICardDataProvider cards) =>
            copies.GroupBy(c => c.Code)
                .Select(g => (g, best: g.Max(collection.Value), name: cards.Get(g.Key)?.Name ?? ""))
                .OrderByDescending(x => x.best).ThenBy(x => x.name, StringComparer.Ordinal).ThenBy(x => x.g.Key)
                .SelectMany(x => x.g.OrderByDescending(collection.Value).ThenBy(c => c.Id)).ToList();

        /// <summary>"3 copies of 2 cards · page 1 of 1" (Spares only: "spares").</summary>
        internal static string PageLabel(List<CardCopy> copies, bool spares, int page, int pages) =>
            $"{copies.Count} {(spares ? "spares" : "copies")} of {copies.Select(c => c.Code).Distinct().Count()} cards · page {page + 1} of {pages}";

        private void ShowCopies(Tab tab)
        {
            var T = UiTheme.Current;
            var copies = CopiesFor(tab);
            int pages = Math.Max(1, (copies.Count + PerPage - 1) / PerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            bool spares = tab == Tab.Sell && _sparesOnly;
            _pageLabel.text = PageLabel(copies, spares, _page, pages);
            for (int i = 0; i < PerPage && _page * PerPage + i < copies.Count; i++)
            {
                int at = _page * PerPage + i;
                CopyRow(copies[at], i * 70, tab, at, first: i == 0 || copies[at - 1].Code != copies[at].Code, topOfPage: i == 0,
                    cardCopies: copies.Count(c => c.Code == copies[at].Code));
            }
            if (spares && copies.Count == 0) EmptySpares(_list);
            if (tab == Tab.Grade) GradeDetail();
            else SellDetail();
        }

        /// <summary>An empty Spares only list says why.</summary>
        internal static void EmptySpares(RectTransform list)
        {
            var T = UiTheme.Current;
            Ui.Text(Ui.Box(list, 0, 260, 820, 30), "No spares to sell.", TextRole.Body, T.TextSoft).raycastTarget = false;
            Ui.Text(Ui.Box(list, 0, 296, 820, 24), "Every copy is in a playset, a deck, a pick, or is the best of its version.", TextRole.Small, T.TextFaint).raycastTarget = false;
        }

        /// <summary>
        /// A row's name in a list grouped by card (KEEP-COPIES-UI 4.2): the card's first row on the page with its count, the
        /// later ones muted, a line over each card's first row but the page's first.
        /// </summary>
        internal static void GroupName(RectTransform row, float x, string name, bool first, bool topOfPage, int cardCopies, Color text)
        {
            var T = UiTheme.Current;
            var label = Ui.Text(Ui.Box(row, x, 4, 500, 26), first && cardCopies > 1 ? $"{name}  <size=16><color={T.Tag(T.TextMuted)}>{cardCopies} copies</color></size>" : name,
                TextRole.Body, first ? text : T.TextMuted, TextAnchor.MiddleLeft);
            label.supportRichText = true;
            label.raycastTarget = false;
            if (first && !topOfPage) Ui.Image(Ui.Box(row, 0, -4, 820, 1), T.Divider).raycastTarget = false;
        }

        /// <summary>The second line's Sell-tab tag: " · spare" for a copy Sell spares would sell, " · picked in Deck (+1)" for a picked one.</summary>
        internal static string SellTag(CardCopy copy, HashSet<CardCopy> spares, Dictionary<int, List<string>> pickedIn)
        {
            var T = UiTheme.Current;
            if (spares.Contains(copy)) return $" · <color={T.GoodHex}>spare</color>";
            if (pickedIn.TryGetValue(copy.Id, out var decks) && decks.Count > 0)
                return $" · <color={T.WarnHex}>picked in {decks[0]}</color>" + (decks.Count > 1 ? $" +{decks.Count - 1}" : "");
            return "";
        }

        private void CopyRow(CardCopy copy, float y, Tab tab, int index, bool first, bool topOfPage, int cardCopies)
        {
            var info = _cards.Get(copy.Code);
            var row = Ui.Box(_list, 0, y, 820, 64);
            bool picked = tab == Tab.Grade ? _selected == copy : _picks.Contains(copy);
            Ui.Image(row, picked ? Ui.Hex("#2E3A55") : Ui.Hex("#1E2535"));
            if (picked) Ui.Image(Ui.Box(row, 0, 0, 2, 64), Ui.Hex("#C9A04A")).raycastTarget = false;
            // The Sell tab's ticks are its picks, so the keyboard's highlight is a frame of its own.
            if (tab == Tab.Sell && _keys.Used && copy == _focus) Frame(row, 820, 64);
            float x = 8;
            if (tab == Tab.Sell)
            {
                var box = Ui.Box(row, 8, 18, 28, 28);
                Ui.Image(box, Ui.Hex("#0E1220"));
                Ui.Text(box, picked ? "✓" : "", TextRole.Label, Ui.Hex("#FFC940"));
                x = 44;
            }
            Thumb(row, new Vector2(x + 20 - 410, 0), new Vector2(40, 58), copy, info);
            GroupName(row, x + 52, info?.Name ?? copy.Code.ToString(), first, topOfPage, cardCopies, Color.white);
            var line = Ui.Text(Ui.Box(row, x + 52, 32, 520, 26),
                $"{CardFoil.ColoredName(copy.Rarity)} · <color={Grades.Color(copy.Shown)}>{Grades.Glyph(copy.Shown)} {Grades.Describe(copy)}</color> · {CardDetail.PrintingTag(copy)}"
                + (tab == Tab.Sell ? SellTag(copy, _spareSet, _now.pickedIn) : ""), TextRole.Caption, Color.white, TextAnchor.MiddleLeft);
            line.supportRichText = true;
            line.raycastTarget = false;
            Ui.OneLine(line);
            string right;
            if (tab == Tab.Sell)
            {
                var blocked = SellDesk.Blocked(Profile, copy, _now.needed);
                right = blocked == null ? $"Pays {Collection.SellPrice(copy):N0} DP\n<size=14><color=#8A8F9A>{SellReason(copy)}</color></size>"
                    : $"<size=14><color=#8A8F9A>{blocked}</color></size>";
            }
            else right = $"{Collection.Value(copy):N0} DP";
            var value = Ui.Text(Ui.Box(row, 600, 0, 208, 64), right, TextRole.Body, Ui.Hex("#FFC940"), TextAnchor.MiddleRight);
            value.supportRichText = true;
            value.raycastTarget = false;
            Ui.Clickable(row, () =>
            {
                if (tab == Tab.Grade) _selected = copy;
                else TogglePick(copy);
                Show(_tab);
            }, hover: () => _keys.Point(index), style: HoverStyle.Row);
            ArrowNav.MarkRow(row, index);
        }

        /// <summary>A Sell row's tick (a click, or Enter): on or off, if the desk would buy it; a picked copy can be ticked, and Odile says what that does.</summary>
        private void TogglePick(CardCopy copy)
        {
            if (SellDesk.Blocked(Profile, copy, _now.needed) != null) return;
            _nowStale = true;
            if (_picks.Remove(copy)) return;
            _picks.Add(copy);
            if (_now.pickedIn.TryGetValue(copy.Id, out var decks) && decks.Count > 0)
                Say($"That one's picked in {decks[0]}. Sell it and the deck plays your next best.");
        }

        private string SellReason(CardCopy copy)
        {
            int quarter = Collection.Value(copy) / 4, half = copy.Paid / 2;
            return quarter <= half ? $"25% of {Collection.Value(copy):N0}" : $"capped: half of the {copy.Paid:N0} you paid";
        }

        /// <summary>A copy's card as it looks (rarity, wear), with a slab's rim.</summary>
        private void Thumb(RectTransform parent, Vector2 center, Vector2 size, CardCopy copy, CardInfo? info)
        {
            if (copy.IsSlab) SlabView.Rim(parent, center, size);
            var card = new FieldCard { Code = copy.Code, Type = info?.Type ?? 0, Level = info?.Level ?? 0, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0, Position = 0x1, IsPublic = true };
            var view = CardView.Create(parent, center, size, card, info, 0, true, null, offField: true);
            foreach (var art in view.GetComponentsInChildren<RawImage>()) CardFoil.Apply(art, info, copy.Rarity, 0.6f, copy.Look);
            foreach (var g in view.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            if (copy.IsSlab) SlabView.RimGlass(parent, center, size, view);
        }

        // ---- Grade --------------------------------------------------------------------------------------

        private void GradeDetail()
        {
            var copy = _selected;
            if (copy != null && (copy.AtDesk || !Collection.CopiesOf(copy.Code).Contains(copy))) copy = _selected = null;
            if (copy == null)
                Ui.Text(Ui.Box(_detail, 30, 20, 920, 60), "Pick a copy on the left. A Raw copy goes into a sealed slab with its exact grade; a slab can be cracked and tried again.",
                    TextRole.Body, new Color(0.8f, 0.83f, 0.9f), TextAnchor.UpperLeft);
            else
            {
                var info = _cards.Get(copy.Code);
                // The slab's top at the panel's 20 and its right edge clear of the facts at 300 (its label clear of the speed cards at 400:
                // JAK-43 review).
                if (copy.IsSlab) SlabView.Create(_detail, new Vector2(-490 + 30 + 140, 411 - 20 - 182), SlabView.Size.Full, copy, info, SetCode(copy), scale: 0.62f).name = "DeskSlab";
                else Thumb(_detail, new Vector2(-490 + 30 + 120, 411 - 20 - 175), new Vector2(240, 350), copy, info);
                var facts = Ui.Text(Ui.Box(_detail, 300, 20, 650, 160),
                    $"<b><size=26>{info?.Name}</size></b>\n{CardFoil.ColoredName(copy.Rarity)}\n<color={Grades.Color(copy.Shown)}>{Grades.Glyph(copy.Shown)} {Grades.Describe(copy)}</color>\n"
                    + $"Worth now <color=#FFC940>{Collection.Value(copy):N0} DP</color>", TextRole.Body, Color.white, TextAnchor.UpperLeft);
                facts.supportRichText = true;

                // A keepsake never goes to Gauge & Gilt (JAK-42): no odds, and its speed cards and buttons are greyed (JAK-43).
                bool keepsake = copy.IsKeepsake;
                // What comes back: the odds (a Raw copy's never show its number).
                if (!keepsake)
                {
                    Ui.Text(Ui.Box(_detail, 300, 190, 600, 20), "WHAT COMES BACK", TextRole.Caption, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft).name = "Odds";
                    var (parts, caption) = OddsFor(copy);
                    float bx = 300;
                    for (int i = 0; i < parts.Length; i++)
                    {
                        var (pct, label, color) = parts[i];
                        float w = 600 * pct / 100f;
                        var seg = Ui.Box(_detail, bx, 214, w - 2, 28);
                        seg.name = "OddsBar";
                        Ui.Image(seg, Ui.Hex(color)).raycastTarget = false;
                        var l = Ui.Text(Ui.Box(_detail, bx, 246, Math.Max(w, 120), 20), label, TextRole.Caption, Color.white, TextAnchor.MiddleLeft);
                        l.horizontalOverflow = HorizontalWrapMode.Overflow;
                        l.name = "OddsLabel";
                        bx += w;
                    }
                    if (caption.Length > 0)
                        Ui.Text(Ui.Box(_detail, 300, 268, 650, 20), caption, TextRole.Caption, new Color(0.8f, 0.83f, 0.9f), TextAnchor.MiddleLeft).name = "OddsCaption";
                    Notebook(copy);
                }

                // Standard or express.
                for (int i = 0; i < 2; i++)
                {
                    bool express = i == 1;
                    int fee = GradingDesk.FeeFor(Collection, copy, express);
                    var card = Ui.Box(_detail, 30 + i * 320, 400, 300, 96);
                    card.name = express ? "Express" : "Standard";
                    bool lit = _express == express && !keepsake;
                    Ui.Image(card, lit ? Ui.Hex("#C9A04A") : Ui.Hex("#1E2535"));
                    var inner = Ui.Box(card, 2, 2, 296, 92);
                    Ui.Image(inner, lit ? Ui.Hex("#2A2418") : Ui.Hex("#1E2535"));
                    // A first submission is away 3 duels, a regrade (a copy that has been in a slab) 1 (JAK-160). A keepsake's greyed
                    // cards stay as they were (it never goes to the desk).
                    int duels = keepsake ? GradingDesk.Turnaround : GradingDesk.TurnaroundFor(copy);
                    var t = Ui.Text(inner, $"<b>{(express ? "Express" : "Standard")}</b> · {fee:N0} DP\n<size=14>{(express ? "back now" : $"back after {duels} duel{(duels == 1 ? "" : "s")}")}</size>", TextRole.Body, keepsake ? new Color(1, 1, 1, 0.4f) : Color.white);
                    t.supportRichText = true;
                    if (!keepsake) Ui.Clickable(card, () => { _express = express; Show(_tab); }, style: HoverStyle.Tile);
                }
                Ui.Text(Ui.Box(_detail, 30, 500, 920, 20), "Fee by value: under 300 → 100 · under 900 → 300 · 900 and up → 1,000", TextRole.Caption, new Color(0.6f, 0.65f, 0.75f), TextAnchor.MiddleLeft);

                var blocked = DeskBlocked(copy);
                int cost = GradingDesk.FeeFor(Collection, copy, _express);
                var decks = _state.DecksUsing(copy.Code);
                if (blocked == null && decks.Count > 0 && !_express)
                {
                    var warn = Ui.Text(Ui.Box(_detail, 30, 526, 920, 22),
                        $"<color=#E3A21A>▲ {CampaignState.SlugTitle(decks[0])}{(decks.Count > 1 ? $" and {decks.Count - 1} more" : "")} plays another copy while this one's away.</color>", TextRole.Caption, Color.white, TextAnchor.MiddleLeft);
                    warn.supportRichText = true;
                }
                if (blocked != null)
                {
                    // A keepsake (JAK-42): the desk's plain words on the ▲ line; Odile's own line when it's chosen.
                    var line = copy.IsKeepsake ? KeepsakeDeskLine(copy) : blocked;
                    var why = Ui.Text(Ui.Box(_detail, 30, 526, 920, 22), $"<color=#FF8A8A>▲ {line}</color>", TextRole.Caption, Color.white, TextAnchor.MiddleLeft);
                    why.supportRichText = true;
                    why.name = "Blocked";
                }
                var key = $"grade:{copy.Id}:{_express}";
                bool armed = _armed == key && Time.unscaledTime - _armedAt < 5;
                var submit = Ui.BoxButton(_detail, 30, 556, 440, 70,
                    armed ? $"Confirm · {cost:N0} DP" : copy.IsSlab ? $"Crack and resubmit · {cost:N0} DP" : $"Send to Gauge & Gilt · {cost:N0} DP",
                    () => Submit(copy, key), TextRole.Subhead);
                submit.name = "Submit";
                submit.targetGraphic.color = blocked != null ? Ui.Hex("#2A3448") : armed ? Ui.Hex("#FFC940") : Ui.Hex("#B8432F");
                if (armed) submit.GetComponentInChildren<Text>().color = Ui.Hex("#161B27");
                if (keepsake) { submit.interactable = false; submit.GetComponentInChildren<Text>().color = new Color(1, 1, 1, 0.4f); }
                if (copy.IsSlab)
                {
                    var crackKey = $"crack:{copy.Id}";
                    bool crackArmed = _armed == crackKey && Time.unscaledTime - _armedAt < 5;
                    var crack = Ui.BoxButton(_detail, 490, 556, 300, 70, crackArmed ? "Crack: it becomes Raw again" : "Crack · free", () => Crack(copy, crackKey), TextRole.Label);
                    crack.name = "Crack";
                    if (keepsake) { crack.interactable = false; crack.GetComponentInChildren<Text>().color = new Color(1, 1, 1, 0.4f); }
                }
            }
            AtTheDesk();
        }

        /// <summary>
        /// WHAT COMES BACK for a copy that isn't a keepsake (RARITY-HUNT-SPEC 4): the bar's segments (per cent, label, colour)
        /// and its caption. A Raw copy's never show its number; a gem try (a slab 9, or Raw cracked out of one) shows the gem
        /// roll's "1 in N" (at least 8% wide), or "10: sure" when the notebook's next try is the sure one.
        /// </summary>
        private (( float pct, string label, string color)[] parts, string caption) OddsFor(CardCopy copy)
        {
            const string Grey = "#5A6478", Gold = "#C9A04A", Green = "#7BD88F";
            if (GradingDesk.GemTry(copy))
            {
                var (oneIn, sureBy) = GradingDesk.GemOdds(copy);
                if (GradingDesk.SureNext(Profile, copy))
                    return (new[] { (100f, "10: sure", Green) }, $"Odile's notebook: try {GradingDesk.NextGemTry(Profile, copy)} is the sure one.");
                float gem = Math.Max(8f, 100f / oneIn);
                return (new[] { (100 - gem, "stays 9", Gold), (gem, $"10: 1 in {oneIn}", Green) },
                    $"Gem roll, tier {GradingDesk.Tier(copy)}: 1 in {oneIn} a try on top of the card's own chance. Never lower than 9.");
            }
            // A slab 10 (or a cracked 10: it always comes back 10).
            if (copy.Slab >= 10 || copy.Floor >= 10) return (new[] { (100f, "stays 10", Gold) }, "");
            if (copy.IsSlab)
                return (new[] { ((float)(100 - GradingDesk.OddsHigher), $"stays {copy.Slab}: {100 - GradingDesk.OddsHigher}%", Gold), ((float)GradingDesk.OddsHigher, $"{copy.Slab + 1}: {GradingDesk.OddsHigher}%", Green) },
                    $"never lower than {copy.Slab}");
            return (new[] { ((float)GradingDesk.OddsLower, $"one lower {GradingDesk.OddsLower}%", Grey), ((float)GradingDesk.OddsSame, $"its true grade {GradingDesk.OddsSame}%", Gold), ((float)GradingDesk.OddsHigher, $"one higher {GradingDesk.OddsHigher}%", Green) },
                copy.Floor > 0 ? $"never lower than {copy.Floor}" : "");
        }

        /// <summary>
        /// ODILE'S NOTEBOOK (RARITY-HUNT-SPEC 4), between the odds and the speed cards: this printing's next try for a 9 (until
        /// the copy has slabbed a 9) and its next gem try, a thin bar under the line that applies. Its words come from the
        /// notebook's counts and the copy's slab history only, never its true grade.
        /// </summary>
        private void Notebook(CardCopy copy)
        {
            var T = UiTheme.Current;
            var block = Ui.Box(_detail, 300, 294, 650, 100);
            block.name = "Notebook";
            DebugNotebookFill = -1; // (every path: a 10 draws no bar)
            Ui.Text(Ui.Box(block, 0, 0, 650, 20), $"ODILE'S NOTEBOOK · {Rarities.Name(copy.Rarity)}", TextRole.Caption, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft).name = "NotebookTitle";
            float y = 24;
            if (copy.Slab >= 10 || copy.Floor >= 10)
            {
                Ui.Text(Ui.Box(block, 0, y, 650, 20), "Gem Mint. Nothing left to chase on this copy.", TextRole.Caption, T.TextMuted, TextAnchor.MiddleLeft).name = "NotebookLine";
                return;
            }
            bool gemTry = GradingDesk.GemTry(copy);
            void Line(string words, bool bar, int next, int sureBy)
            {
                Ui.Text(Ui.Box(block, 0, y, 650, 20), words, TextRole.Caption, T.TextMuted, TextAnchor.MiddleLeft).name = "NotebookLine";
                y += 22;
                if (bar)
                {
                    var track = Ui.Box(block, 0, y, 600, 4);
                    track.name = "NotebookBar";
                    Ui.Image(track, Ui.Hex("#3A4256")).raycastTarget = false;
                    float filled = Mathf.Clamp01((next - 1) / (float)sureBy);
                    if (filled > 0) Ui.Image(Ui.Box(track, 0, 0, 600 * filled, 4), T.Gold).raycastTarget = false;
                    DebugNotebookFill = filled;
                }
                y += bar ? 12 : 4;
            }
            if (Math.Max(copy.Floor, copy.Slab) < 9)
            {
                int next = GradingDesk.NextNineTry(Profile, copy);
                Line($"To a 9: try {next} of {GradingDesk.NineSureBy} next · 1 in {GradingDesk.NineOneIn} a try for a Near Mint 8 · try {GradingDesk.NineSureBy} is sure",
                    !gemTry, next, GradingDesk.NineSureBy);
            }
            var (oneIn, sure) = GradingDesk.GemOdds(copy);
            int gem = GradingDesk.NextGemTry(Profile, copy);
            Line($"To a 10: tier {GradingDesk.Tier(copy)} · try {gem} of {sure} next · 1 in {oneIn} a try once it has slabbed a 9 · try {sure} is sure", gemTry, gem, sure);
        }

        /// <summary>For checks: the notebook bar's fill (0-1) as last drawn; -1 when no bar was drawn.</summary>
        public float DebugNotebookFill { get; private set; } = -1;

        private string SetCode(CardCopy copy)
        {
            // The copy's own printing when it's recorded (card versions, phase 2), else its card's first at that rarity.
            if (copy.Set.Length > 0) return copy.Set;
            var printings = _state.Printings;
            if (printings == null) return "";
            var match = printings.Of(copy.Code, _cards.Get(copy.Code)?.Alias ?? 0).FirstOrDefault(p => p.Rarity == copy.Rarity);
            return match.SetCode ?? "";
        }

        /// <summary>Copies at the desk: duels left (pips), or ready to collect.</summary>
        private void AtTheDesk()
        {
            var away = GradingDesk.AtDesk(Profile).OrderBy(c => c.ReadyAt).ToList();
            Ui.Text(Ui.Box(_detail, 30, 650, 920, 20), away.Count == 0 ? "AT THE DESK · nothing yet" : "AT THE DESK", TextRole.Caption, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft);
            for (int i = 0; i < away.Count && i < 2; i++)
            {
                var copy = away[i];
                var row = Ui.Box(_detail, 30, 676 + i * 62, 920, 56);
                row.name = $"Desk:{copy.Id}";
                Ui.Image(row, Ui.Hex("#1E2535"));
                var info = _cards.Get(copy.Code);
                Thumb(row, new Vector2(-460 + 24, 0), new Vector2(34, 50), copy, info);
                int left = GradingDesk.DuelsLeft(Profile, copy);
                bool ready = GradingDesk.IsReady(Profile, copy);
                Ui.Text(Ui.Box(row, 52, 0, 520, 56), $"{info?.Name}\n<size=14>{(ready ? "Ready" : $"Standard · back in {left} duel{(left == 1 ? "" : "s")}")}</size>", TextRole.Small, Color.white, TextAnchor.MiddleLeft).supportRichText = true;
                // A pip a duel of its turnaround (3 a first submission, 1 a regrade; an old save's longer wait shows whole).
                int pips = Math.Max(GradingDesk.TurnaroundFor(copy), left);
                for (int p = 0; p < pips; p++)
                {
                    var pip = Ui.Image(Ui.Box(row, 600 + p * 20, 21, 14, 14), p < pips - left ? Ui.Hex("#C9A04A") : Ui.Hex("#3A4256"));
                    pip.raycastTarget = false;
                    pip.name = p < pips - left ? "PipDone" : "Pip";
                }
                if (ready) Ui.BoxButton(row, 770, 8, 140, 40, "Collect", () => Collect(copy), TextRole.Label).targetGraphic.color = Ui.Hex("#B8432F");
            }
            if (away.Count > 2) Ui.Text(Ui.Box(_detail, 30, 800, 920, 20), $"…and {away.Count - 2} more", TextRole.Caption, new Color(0.6f, 0.65f, 0.75f), TextAnchor.MiddleLeft);
        }

        private bool Arm(string key)
        {
            if (_armed == key && Time.unscaledTime - _armedAt < 5) { _armed = null; return true; }
            _armed = key;
            _armedAt = Time.unscaledTime;
            Show(_tab);
            return false;
        }

        /// <summary>
        /// A Gem Mint 10 (a slab 10, or Raw cracked out of one) always comes back 10: its Submit is greyed with this line, so no
        /// fee goes on a regrade that can't change it (fix round of JAK-160). Cracking it stays free.
        /// </summary>
        internal const string GemMintLine = "Gem Mint: it always comes back 10. Nothing left to chase.";

        /// <summary>Why the selected copy can't go in: the desk's own refusal, else a Gem Mint 10's line (null: it can).</summary>
        private string? DeskBlocked(CardCopy copy) =>
            GradingDesk.Blocked(Profile, copy, _express, _state.NeededByDecks) ?? (copy.Slab >= 10 || copy.Floor >= 10 ? GemMintLine : null);

        private void Submit(CardCopy copy, string key)
        {
            var blocked = DeskBlocked(copy);
            if (blocked != null) { Say(blocked); Sounds.Play("error"); return; }
            if (!Arm(key)) return;
            var info = _cards.Get(copy.Code);
            var note = _express ? NoteBefore(copy) : default;
            int slab = GradingDesk.Submit(Profile, copy, _express, _state.NeededByDecks);
            _state.Save();
            Sounds.Play("click");
            if (slab > 0)
            {
                Say($"Express. Let's see your {info?.Name}.");
                Reveal(copy, note);
            }
            else
            {
                int left = GradingDesk.DuelsLeft(Profile, copy);
                Say($"Your {info?.Name} goes in the case room. Come back in {left} duel{(left == 1 ? "" : "s")}.");
                _selected = null;
                Show(_tab);
            }
        }

        /// <summary>The ▲ line for a keepsake (LINES 5.3 desk.keepsake-ui; a Road keepsake's own words, UI doc 16 flag 4).</summary>
        internal static string KeepsakeDeskLine(CardCopy copy) =>
            Keepsakes.IsRoad(copy) ? "A Road keepsake: it can't be graded or cracked." : FriendWords(copy) ? Keepsakes.DeskSecretUi : Keepsakes.DeskGusUi;

        /// <summary>A secret's keepsake, which the desk, the van and the Album's panel call a friend's, never Gus's (JAK-60; -secretsmutant gusword: off).</summary>
        internal static bool FriendWords(CardCopy copy) => Keepsakes.IsSecret(copy) && CampaignState.DebugSecretsMutant != "gusword";

        private void Crack(CardCopy copy, string key)
        {
            // A keepsake's slab stays sealed (Odile's line), refused before the arming click.
            if (GradingDesk.CrackBlocked(copy) is string refused) { Say(refused); Sounds.Play("error"); DebugCrackRefusals++; return; }
            if (!Arm(key)) return;
            GradingDesk.Crack(Profile, copy);
            _state.Save();
            Sounds.Play("damage", 0.5f);
            Say($"Cracked. It's Raw again; a resubmission can't come back under {copy.Floor}.");
            Show(_tab);
        }

        private void Collect(CardCopy copy)
        {
            var note = GradingDesk.IsReady(Profile, copy) ? NoteBefore(copy) : default;
            if (GradingDesk.Collect(Profile, copy) <= 0) return;
            _state.Save();
            Reveal(copy, note);
        }

        /// <summary>
        /// What Odile's notebook said of a try, taken just before it is graded (an express submit, a standard collect): a gem
        /// try or not, the notebook's sure one or not (<see cref="GradingDesk.SureNext"/>), and the gem try's number and sure-by.
        /// Only the reveal's words use it, after the slab shows its number.
        /// </summary>
        private struct TryNote { public bool Taken, Gem, Sure; public int Try, SureBy; }

        private TryNote NoteBefore(CardCopy copy) => new TryNote
        {
            Taken = true, Gem = GradingDesk.GemTry(copy), Sure = GradingDesk.SureNext(Profile, copy),
            Try = GradingDesk.NextGemTry(Profile, copy), SureBy = GradingDesk.GemOdds(copy).sureBy,
        };

        /// <summary>Odile's word at a reveal (RARITY-HUNT-SPEC 4): the notebook's sure tries and a gem try that missed have their own.</summary>
        private static string RevealLine(CardCopy copy, TryNote note)
        {
            if (note.Taken && note.Gem && note.Sure && copy.Slab >= 10) return "Gem Mint. My notebook said this one was due.";
            if (note.Taken && !note.Gem && note.Sure && copy.Slab == 9) return "Mint. My notebook said it was time.";
            if (note.Taken && note.Gem && copy.Slab == 9) return $"Still a 9. Try {note.Try} of {note.SureBy} in my notebook.";
            return copy.Slab >= 10 ? "Gem Mint. I don't say that often." : copy.Slab >= 9 ? "Mint. A clean card." : copy.Slab >= 7 ? "Near Mint. Honest wear." : "It is what it is. The slab keeps it that way.";
        }

        /// <summary>Gem Finish's hint, Odile's word for a 10 while that secret is unfound (JAK-60).</summary>
        internal const string GemHint = "A ten that only sits in the binder never sees a table.";

        /// <summary>What Odile says at a reveal: <see cref="RevealLine"/>, or <see cref="GemHint"/> for a 10 her notebook hadn't called.</summary>
        private string RevealWords(CardCopy copy, TryNote note)
        {
            bool due = note.Taken && note.Gem && note.Sure;
            bool hint = copy.Slab >= 10 && !due && !CampaignState.SecretsMutant("odileline")
                        && _state.Career.Find("gem-finish") is AccDef { Hidden: true } d && !Secrets.Found(Profile, d.Id);
            return hint ? GemHint : RevealLine(copy, note);
        }

        /// <summary>For checks: crack clicks refused (a keepsake).</summary>
        public int DebugCrackRefusals { get; private set; }
        /// <summary>For checks: the status line's words.</summary>
        /// <summary>For checks: the slab's lowest point and the speed cards' highest, in the panel's px from its top (a slab
        /// that ends above the cards shows its whole label); (-1, -1) with no slab shown.</summary>
        public (float slabBottom, float cardsTop) DebugSlabClearance
        {
            get
            {
                var slab = _detail.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "DeskSlab");
                var card = _detail.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Standard");
                if (slab == null || card == null) return (-1, -1);
                float Top(Vector3 world) => -(_detail.InverseTransformPoint(world).y - _detail.rect.yMax); // px below the top
                float bottom = slab.GetComponentsInChildren<RectTransform>().Where(r => r.gameObject.activeInHierarchy && r.name != "Shadow").Max(r =>
                {
                    var c = new Vector3[4];
                    r.GetWorldCorners(c);
                    return Top(c[0]);
                });
                var cc = new Vector3[4];
                card.GetWorldCorners(cc);
                return (bottom, Top(cc[1]));
            }
        }
        /// <summary>For checks: the detail's controls (the Submit and Crack buttons on, the odds shown, a speed card clickable).</summary>
        public (bool submit, bool crack, bool odds, bool speed) DebugDeskControls
        {
            get
            {
                var buttons = _detail.GetComponentsInChildren<Button>();
                bool On(string name) => buttons.Any(b => b.name == name && b.interactable);
                bool odds = _detail.GetComponentsInChildren<Text>().Any(t => t.name == "Odds" || t.transform.parent?.name == "Odds") || _detail.GetComponentsInChildren<RectTransform>().Any(r => r.name == "Odds");
                bool speed = _detail.GetComponentsInChildren<RectTransform>().Any(r => (r.name == "Standard" || r.name == "Express") && r.GetComponent<Clickable>() != null);
                return (On("Submit"), On("Crack"), odds, speed);
            }
        }
        public string DebugStatusText => System.Text.RegularExpressions.Regex.Replace(_status.text, "<.*?>", "");
        /// <summary>For checks: the Grade tab's ▲ line for the selected copy ("" when none).</summary>
        public string DebugBlockedLine => _detail.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "Blocked" || t.transform.parent.name == "Blocked")?.text is string b
            ? System.Text.RegularExpressions.Regex.Replace(b, "<.*?>", "") : "";
        /// <summary>For checks: select a copy on the Grade tab, submit it, crack it (the buttons' paths).</summary>
        public void DebugSelect(CardCopy copy) { _selected = copy; Show(_tab); }
        public void DebugSubmit(CardCopy copy) => Submit(copy, $"grade:{copy.Id}:{_express}");
        public void DebugCrack(CardCopy copy) => Crack(copy, $"crack:{copy.Id}");
        /// <summary>For checks: picks Standard or Express (a click on its speed card).</summary>
        public void DebugExpress(bool express) { _express = express; Show(_tab); }
        /// <summary>For checks: the at-the-desk row's Collect button.</summary>
        public void DebugCollect(CardCopy copy) => Collect(copy);

        private static string NoTags(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");
        private IEnumerable<Text> NamedTexts(string name) => _detail.GetComponentsInChildren<Text>().Where(t => t.name == name || t.transform.parent?.name == name);

        /// <summary>For checks: ODILE'S NOTEBOOK's lines, title first, joined by "\n" ("" when the block isn't shown).</summary>
        public string DebugNotebookText =>
            _detail.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Notebook") is RectTransform block
                ? string.Join("\n", block.GetComponentsInChildren<Text>().Select(t => NoTags(t.text))) : "";
        /// <summary>For checks: the notebook bars drawn.</summary>
        public int DebugNotebookBars => _detail.GetComponentsInChildren<RectTransform>().Count(r => r.name == "NotebookBar");
        /// <summary>For checks: WHAT COMES BACK's segment labels (left to right) and its caption ("" when none).</summary>
        public (List<string> labels, string caption) DebugOdds =>
            (NamedTexts("OddsLabel").Select(t => NoTags(t.text)).ToList(), NamedTexts("OddsCaption").Select(t => NoTags(t.text)).FirstOrDefault() ?? "");
        /// <summary>For checks: the odds bar segments' widths (px of the bar's 600), left to right.</summary>
        public List<float> DebugOddsWidths =>
            _detail.GetComponentsInChildren<RectTransform>().Where(r => r.name == "OddsBar").Select(r => r.rect.width + 2).ToList();
        /// <summary>For checks: the speed cards' words (Standard, Express), one line each (no markup, the line break as " / ").</summary>
        public (string standard, string express) DebugSpeedCards
        {
            get
            {
                string Of(string name) => _detail.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == name)?.GetComponentInChildren<Text>() is Text t ? NoTags(t.text).Replace("\n", " / ") : "";
                return (Of("Standard"), Of("Express"));
            }
        }
        /// <summary>For checks: the fee caption under the speed cards.</summary>
        public string DebugFeeCaption => _detail.GetComponentsInChildren<Text>().Select(t => t.text).FirstOrDefault(t => t.StartsWith("Fee by value")) ?? "";
        /// <summary>For checks: a copy's row at the desk: its pips, the gold ones, and its words ("" pips -1 when it has no row).</summary>
        public (int pips, int done, string words) DebugDeskRow(CardCopy copy)
        {
            var row = _detail.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == $"Desk:{copy.Id}");
            if (row == null) return (-1, 0, "");
            var rts = row.GetComponentsInChildren<RectTransform>();
            int done = rts.Count(r => r.name == "PipDone");
            return (done + rts.Count(r => r.name == "Pip"), done, string.Join(" | ", row.GetComponentsInChildren<Text>().Select(t => NoTags(t.text).Replace("\n", " / ")).Where(t => t.Length > 0)));
        }

        /// <summary>A slab came back (collected, or express): the Album's stamps it meets (a first slab, a Gem Mint), told after Odile's word.</summary>
        private string _stampNote = "";

        // ---- The reveal: a slab comes back, number first -------------------------------------------------

        private void Reveal(CardCopy copy, TryNote note = default)
        {
            int stamps = _state.CheckStamps().Count;
            if (stamps > 0) _stampNote = CampaignState.StampClause(stamps);
            _revealNotes[copy] = note;
            _reveals.Enqueue(copy);
            if (_overlay == null) StartCoroutine(PlayReveals());
        }

        private IEnumerator PlayReveals()
        {
            while (_reveals.Count > 0)
            {
                var copy = _reveals.Dequeue();
                var note = _revealNotes.TryGetValue(copy, out var n) ? n : default;
                _revealNotes.Remove(copy);
                var info = _cards.Get(copy.Code);
                _overlay = Ui.Stretched("Reveal", _root, Vector2.zero, Vector2.one);
                Ui.Image(_overlay, new Color(0, 0, 0, 0.78f));
                bool skip = false;
                _revealDone = false;
                Ui.Clickable(_overlay, () => skip = true);
                var slab = SlabView.Create(_overlay, new Vector2(0, 40), SlabView.Size.Full, copy, info, SetCode(copy), sealedLabel: true);
                slab.gameObject.AddComponent<CanvasGroup>().alpha = 0;
                Sounds.Play("flip", 0.8f);
                // The slab's own moment (fade, light sweep, the number stamping, the label printing: see SlabReveal); the
                // desk adds the sounds, the number's echo above it, then the worth, the desk's word and the button on.
                var overlay = _overlay;
                yield return SlabReveal.Play(slab, copy, info, SetCode(copy), () => skip, beat =>
                {
                    if (beat == SlabReveal.Beat.Number)
                    {
                        PackSounds.SlabNumber(copy.Rarity, copy.Slab);
                        var echo = Ui.Text(Ui.Placed("Echo", overlay, new Vector2(0, 380), new Vector2(300, 140)), copy.Slab.ToString(), TextRole.Display, Ui.Hex("#F3E3B5"));
                        Typography.Strong(echo);
                        StartCoroutine(Fade(echo, 0.5f));
                        return;
                    }
                    Sounds.Play("level_up", 0.5f);
                    var worth = Ui.Text(Ui.Placed("Worth", overlay, new Vector2(0, -300), new Vector2(900, 30)),
                        $"Worth now <color=#FFC940>{Collection.Value(copy):N0} DP</color>", TextRole.Body, Color.white);
                    worth.supportRichText = true;
                    Say(RevealWords(copy, note));
                    if (_stampNote.Length > 0) { _status.text += $"  <color={UiTheme.Current.GoldSoftHex}>{_stampNote}</color>"; _stampNote = ""; }
                    using var navy = UiTheme.Hold(Palette.Classic, "grading-reveal");
                    Ui.BoxButton(overlay, 760, 960, 400, 60, _reveals.Count > 0 ? $"Next slab ({_reveals.Count} left)" : "To collection", () => _revealDone = true, TextRole.Label).targetGraphic.color = Ui.Hex("#B8432F");
                });
                while (!_revealDone && _overlay != null) yield return null;
                if (_overlay == null) yield break;
                Destroy(_overlay.gameObject);
                _overlay = null;
            }
            Show(_tab);
        }

        /// <summary>Fades a text out over <paramref name="seconds"/>, then removes it (the stamped number's echo).</summary>
        private static IEnumerator Fade(Text text, float seconds)
        {
            for (float t = 0; t < seconds && text != null; t += Time.unscaledDeltaTime)
            {
                text.color = new Color(text.color.r, text.color.g, text.color.b, 1 - t / seconds);
                yield return null;
            }
            if (text != null) Destroy(text.gameObject);
        }

        // ---- Sell ---------------------------------------------------------------------------------------

        private void SellDetail()
        {
            var picks = _picks.Where(c => Collection.CopiesOf(c.Code).Contains(c)).ToList();
            Ui.Text(Ui.Box(_detail, 30, 20, 920, 24), picks.Count == 0 ? "SELLING NOTHING YET · tick copies on the left" : $"SELLING {picks.Count} COP{(picks.Count == 1 ? "Y" : "IES")}",
                TextRole.Caption, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft);
            // Past 12 ticked: 11 lines and "and N more copies · DP" (KEEP-COPIES-UI 4.5).
            int lines = picks.Count > 12 ? 11 : picks.Count;
            for (int i = 0; i < lines; i++)
                Ui.Text(Ui.Box(_detail, 30, 52 + i * 30, 920, 28), $"{_cards.Get(picks[i].Code)?.Name} · {CardFoil.ColoredName(picks[i].Rarity)} · pays <color=#FFC940>{Collection.SellPrice(picks[i]):N0} DP</color>",
                    TextRole.Small, Color.white, TextAnchor.MiddleLeft).supportRichText = true;
            if (picks.Count > 12)
            {
                int more = picks.Count - 11, moreDp = picks.Skip(11).Sum(Collection.SellPrice);
                Ui.Text(Ui.Box(_detail, 30, 52 + 11 * 30, 920, 28), $"and {more} more cop{(more == 1 ? "y" : "ies")} · {moreDp:N0} DP", TextRole.Small, UiTheme.Current.TextMuted, TextAnchor.MiddleLeft);
            }
            int total = picks.Sum(Collection.SellPrice);
            // One copy on the Album's front page or shelf: the sale says so once (it still goes ahead; ALBUM-NEXT-DESIGN 1.5).
            if (picks.Count == 1 && AlbumFront.ShownWarning(Profile, picks[0].Id) is string shownLine)
            {
                var warn = Ui.Text(Ui.Box(_detail, 30, 476, 920, 30), shownLine, TextRole.Small, UiTheme.Current.Warn, TextAnchor.MiddleLeft);
                warn.name = "ShownWarning";
            }
            // Sell spares, beside the ticked sale (its own confirm lists what sells).
            SparesConfirm.Button(_detail, 500, 720, _now.spares, Collection, OpenSpares);
            Ui.Text(Ui.Box(_detail, 30, 520, 920, 40), $"You get {total:N0} DP", TextRole.Heading, Ui.Hex("#FFC940"), TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(_detail, 30, 562, 920, 24), $"DP after: {Profile.Dp + total:N0}", TextRole.Small, new Color(0.8f, 0.83f, 0.9f), TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(_detail, 30, 600, 920, 40), "The desk pays 25% of a copy's value, never more than half of what you paid for it. Gifts (your starter, the trader, rewards) aren't for sale; "
                + "neither is a copy one of your decks needs.", TextRole.Caption, new Color(0.54f, 0.56f, 0.6f), TextAnchor.UpperLeft);
            if (picks.Count == 0) return;
            var key = "sell:" + string.Join(",", picks.Select(c => c.Id).OrderBy(x => x));
            bool armed = _armed == key && Time.unscaledTime - _armedAt < 5;
            var sell = Ui.BoxButton(_detail, 30, 720, 440, 70, armed ? $"Confirm: sell {picks.Count}" : $"Sell {picks.Count} cop{(picks.Count == 1 ? "y" : "ies")} · +{total:N0} DP", () => Sell(picks, key), TextRole.Subhead);
            sell.targetGraphic.color = armed ? Ui.Hex("#FFC940") : Ui.Hex("#B8432F");
            if (armed) sell.GetComponentInChildren<Text>().color = Ui.Hex("#161B27");
        }

        private void Sell(List<CardCopy> picks, string key)
        {
            if (!Arm(key)) return;
            int got = picks.Sum(c => SellDesk.Sell(Profile, c, _state.NeededByDecksNow()));
            _nowStale = true;
            _picks.Clear();
            _state.Save();
            Sounds.Play("dp", 0.7f);
            Say($"{got:N0} DP. I'll find them good homes.");
            Show(_tab);
        }

        /// <summary>Sell spares' button (or S): the confirm with the whole list; at none, Odile says so.</summary>
        private void OpenSpares()
        {
            if (_tab != Tab.Sell) return;
            if (_now.spares.Count == 0) { Say("No spares to sell."); Sounds.Play("error"); return; }
            var spares = _now.spares.ToList();
            int shown = spares.Sum(Collection.SellPrice);
            _sparesConfirm.Open(_root, spares, Collection, _cards, Profile.Dp, () => SellSpares(spares, shown));
        }

        /// <summary>The confirm's Sell: SellDesk.SellSpares (ledger "sell"), saved, the ticks of sold copies dropped, Odile's line.</summary>
        private void SellSpares(List<CardCopy> spares, int shown)
        {
            int got = SellDesk.SellSpares(Profile, spares, _state.NeededByDecksNow());
            _nowStale = true;
            int sold = spares.Count(c => !Collection.CopiesOf(c.Code).Contains(c));
            _picks.RemoveWhere(c => !Collection.CopiesOf(c.Code).Contains(c));
            _state.Save();
            Sounds.Play("dp", 0.7f);
            LastSpares = (sold, got, shown);
            Say($"{sold} spare{(sold == 1 ? "" : "s")}, {got:N0} DP. Every deck still has its cards."
                + (got < shown ? $" ({spares.Count - sold} weren't for sale after all.)" : ""));
            Show(_tab);
        }

        /// <summary>For checks: the last Sell spares (copies sold, DP paid, DP the confirm showed).</summary>
        public (int sold, int got, int shown) LastSpares { get; private set; }

        // ---- Used market --------------------------------------------------------------------------------

        private void ShowMarket()
        {
            _pageLabel.text = "";
            var listings = _state.MarketListings();
            int refresh = UsedMarket.DuelsToRefresh(Profile);
            var countdown = Ui.Text(Ui.Box(_tabs, 640, 0, 260, 48), $"New listings in {refresh} duel{(refresh == 1 ? "" : "s")}", TextRole.Small, Color.white, TextAnchor.MiddleLeft);
            countdown.horizontalOverflow = HorizontalWrapMode.Overflow;
            // The grid takes the list's place and more: 6 across, 4 down.
            for (int i = 0; i < listings.Count; i++)
            {
                var l = listings[i];
                var info = _cards.Get(l.Copy.Code);
                var tile = Ui.Box(_list, (i % 6) * 136, (i / 6) * 176 - 54, 130, 170);
                Ui.Image(tile, _listing?.Slot == l.Slot ? Ui.Hex("#2E3A55") : Ui.Hex("#1E2535"));
                var cardAt = new Vector2(0, 30);
                Thumb(tile, cardAt, new Vector2(70, 102), l.Copy, info);
                // A listing printing an original text (spec 4.2): "ORIGINAL TEXT · 2004" over the card, above its stats.
                CardDetail.OriginalBand(tile, l.Copy, 6, 68, 118);
                if (l.Wanted)
                {
                    var star = Ui.Placed("Wanted", tile, cardAt + new Vector2(30, 46), new Vector2(20, 20)).gameObject.AddComponent<RawImage>();
                    star.texture = Icons.For("star");
                    star.color = Ui.Hex("#FFD24A");
                    star.raycastTarget = false;
                }
                var chip = Ui.Text(Ui.Box(tile, 4, 104, 122, 18),
                    l.Copy.IsSlab ? $"<color=#2B2118>{Grades.Glyph(l.Copy.Slab)} {Grades.Label(l.Copy.Slab)}</color>" : $"<color={Grades.Color(l.Copy.Shown)}>{Grades.Glyph(l.Copy.Shown)} {Grades.Word(l.Copy.Shown)}</color>", TextRole.Caption, Color.white);
                chip.supportRichText = true;
                if (l.Copy.IsSlab) Ui.Image(Ui.Box(tile, 24, 104, 82, 18), Ui.Hex("#EFE6D2")).transform.SetSiblingIndex(chip.transform.GetSiblingIndex());
                // One line at the floor, cut with "…" (two don't fit over the price at 14; the tile shows the card).
                var nameText = Ui.Text(Ui.Box(tile, 4, 123, 122, 26), info?.Name ?? "", TextRole.Caption, Color.white);
                nameText.gameObject.name = "ListingName";
                if (!DebugNoNameCut) Ui.OneLine(nameText);
                Typography.Strong(Ui.Text(Ui.Box(tile, 4, 150, 122, 18), l.Sold ? "SOLD" : $"{l.Price:N0} DP", TextRole.Caption, l.Sold ? Ui.Hex("#8A8F9A") : Ui.Hex("#FFC940")));
                if (l.Sold) tile.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;
                var pick = l;
                int at = i;
                Ui.Clickable(tile, () => { _listing = pick; Show(_tab); }, hover: () => _keys.Point(at), style: HoverStyle.Tile);
                ArrowNav.MarkRow(tile, at);
            }
            MarketDetail(listings);
        }

        private void MarketDetail(List<Listing> listings)
        {
            var l = _listing == null ? null : listings.FirstOrDefault(x => x.Slot == _listing.Slot);
            Ui.BoxButton(_detail, 30, 740, 300, 46, "Special order…", SpecialOrder, TextRole.Label);
            if (l == null)
            {
                Ui.Text(Ui.Box(_detail, 30, 20, 920, 80), "Second-hand copies of real printings at their value: more of them worn than a pack's, some in slabs. "
                    + "Stars mark cards on your wishlist.", TextRole.Body, new Color(0.8f, 0.83f, 0.9f), TextAnchor.UpperLeft);
                return;
            }
            var info = _cards.Get(l.Copy.Code);
            if (l.Copy.IsSlab) SlabView.Create(_detail, new Vector2(-490 + 30 + 180, 411 - 20 - 293), SlabView.Size.Full, l.Copy, info, SetCode(l.Copy), scale: 0.62f);
            else Thumb(_detail, new Vector2(-490 + 30 + 120, 411 - 20 - 175), new Vector2(240, 350), l.Copy, info);
            var facts = Ui.Text(Ui.Box(_detail, 300, 20, 650, 200),
                $"<b><size=26>{info?.Name}</size></b>\n{(CardDetail.PrintingLine(l.Copy) is { Length: > 0 } printed ? printed : SetCode(l.Copy))} · {CardFoil.ColoredName(l.Copy.Rarity)}\n"
                + $"<color={Grades.Color(l.Copy.Shown)}>{Grades.Glyph(l.Copy.Shown)} {Grades.Describe(l.Copy)}</color>\nPrice = value <color=#FFC940>{l.Price:N0} DP</color>",
                TextRole.Body, Color.white, TextAnchor.UpperLeft);
            facts.supportRichText = true;
            var blocked = UsedMarket.Blocked(Profile, l);
            if (blocked != null) { Ui.Text(Ui.Box(_detail, 300, 230, 650, 24), $"<color=#FF8A8A>▲ {blocked}</color>", TextRole.Caption, Color.white, TextAnchor.MiddleLeft).supportRichText = true; return; }
            var key = $"buy:{l.Slot}:{UsedMarket.Epoch(Profile)}";
            bool armed = _armed == key && Time.unscaledTime - _armedAt < 5;
            var buy = Ui.BoxButton(_detail, 30, 640, 440, 70, armed ? $"Confirm · {l.Price:N0} DP" : $"Buy · {l.Price:N0} DP", () =>
            {
                if (!Arm(key)) return;
                BuyListing(l);
            }, TextRole.Subhead);
            buy.targetGraphic.color = armed ? Ui.Hex("#FFC940") : Ui.Hex("#B8432F");
            if (armed) buy.GetComponentInChildren<Text>().color = Ui.Hex("#161B27");
        }

        /// <summary>Buys a used listing (the Buy button's second click, or a confirmed Enter): UsedMarket.Buy, saved, Gus's word.</summary>
        private void BuyListing(Listing l)
        {
            int sold = UsedMarket.Buy(Profile, l);
            _state.Save();
            Sounds.Play("dp", 0.7f);
            // (A 4th identical copy is refused before it's bought, so nothing of yours goes to the bin: JAK-38.)
            Say(sold > 0 ? $"Yours. A copy identical to three of yours went back for {sold:N0} DP." : "Yours. Look after it.");
            // A set it completed: Gus frames a card (card unlocks).
            if (_state.CheckSets() is { Length: > 0 } sets) _status.text += $"  <color={UiTheme.Current.GoldSoftHex}>{sets}</color>";
            Show(_tab);
        }

        /// <summary>Special order: search a card, pick a printing (not its commonest), pay its basis plus half.</summary>
        private void SpecialOrder()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "special-order"); // this screen stays navy in every palette for now (JAK-214)
            if (_state.Printings == null) return;
            if (_overlay != null) Destroy(_overlay.gameObject);
            _overlay = Ui.Stretched("Order", _root, Vector2.zero, Vector2.one);
            Ui.Image(_overlay, new Color(0, 0, 0, 0.75f));
            var panel = Ui.Box(_overlay, 510, 230, 900, 620);
            Ui.Image(panel, Ui.Hex("#1A1F2B"));
            Typography.Strong(Ui.Text(Ui.Box(panel, 30, 16, 840, 40), "Special order", TextRole.Heading, Color.white, TextAnchor.MiddleLeft));
            Ui.Text(Ui.Box(panel, 30, 56, 840, 24), "Any printing but a card's commonest, Raw Near Mint, at its value plus half. It's here as soon as you pay.", TextRole.Caption, new Color(0.8f, 0.83f, 0.9f), TextAnchor.MiddleLeft);
            var results = Ui.Box(panel, 30, 140, 840, 400);
            void Find(string text)
            {
                using var navy2 = UiTheme.Hold(Palette.Classic, "special-order-search"); // (each keystroke builds rows again)
                Clear(results);
                if (text.Length < 2) return;
                var matches = _state.MarketPool.Select(c => _cards.Get(c)).OfType<CardInfo>()
                    .Where(c => c.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 && UsedMarket.Orderable(c.Code, _state.Printings!, _cards).Count > 0)
                    .OrderBy(c => c.Name).Take(6).ToList();
                for (int i = 0; i < matches.Count; i++)
                {
                    var info = matches[i];
                    Ui.Text(Ui.Box(results, 0, i * 66, 300, 60), info.Name, TextRole.Small, Color.white, TextAnchor.MiddleLeft);
                    var options = UsedMarket.Orderable(info.Code, _state.Printings!, _cards).Take(4).ToList();
                    for (int k = 0; k < options.Count; k++)
                    {
                        var rarity = options[k];
                        int price = UsedMarket.OrderPrice(info.Code, rarity, _state.Printings!, _cards);
                        var key = $"order:{info.Code}:{rarity}";
                        bool armed = _armed == key && Time.unscaledTime - _armedAt < 5;
                        var b = Ui.BoxButton(results, 310 + k * 134, i * 66 + 3, 128, 60, armed ? "Confirm" : $"{Rarities.Name(rarity)}\n{price:N0} DP", () =>
                        {
                            if (!(_armed == key && Time.unscaledTime - _armedAt < 5)) { _armed = key; _armedAt = Time.unscaledTime; Find(text); return; }
                            _armed = null;
                            var why = UsedMarket.OrderBlocked(Profile, info.Code, rarity, _state.ShopYear, _state.Printings!, _cards);
                            var copy = why == null ? UsedMarket.Order(Profile, info.Code, rarity, _state.ShopYear, _state.Printings!, _cards) : null;
                            _state.Save();
                            Say(copy != null ? $"One {Rarities.Name(rarity)} {info.Name}, ordered and here." : $"I can't place that order: {why ?? "not enough DP."}");
                            if (copy != null && _state.CheckSets() is { Length: > 0 } sets) _status.text += $"  <color={UiTheme.Current.GoldSoftHex}>{sets}</color>";
                            Destroy(_overlay!.gameObject);
                            _overlay = null;
                            Show(_tab);
                        }, TextRole.Label);
                        // (Three lines at the floor fit 60: "Quarter Century Secret Rare" takes two, the price one.)
                        var words = b.GetComponentInChildren<Text>();
                        words.resizeTextForBestFit = true;
                        words.resizeTextMinSize = UiTheme.Floor;
                        words.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
                    }
                }
            }
            Ui.Input(Ui.Box(panel, 30, 90, 840, 40), "Search a card the campaign's duelists play", UiTheme.Size(TextRole.Small), Find);
            Ui.BoxButton(panel, 720, 560, 150, 44, "Close", () => { Destroy(_overlay!.gameObject); _overlay = null; }, TextRole.Label);
        }

        // ---- The keyboard ------------------------------------------------------------------------------

        // Arrows move the highlight, Enter clicks it (ArrowNav): Grade's copies (up/down across pages, left/right the page)
        // select as a click does; Sell's move a frame and Enter ticks or unticks the copy; the used market's grid goes along
        // its rows and between them. Enter on a listing asks "Buy X for N DP?" (KeyConfirm: a second Enter buys as the Buy
        // button does, Escape cancels); grading and selling stay their buttons with their Confirm.
        private readonly ArrowNav _keys = new ArrowNav();
        private readonly KeyConfirm _confirm = new KeyConfirm();

        /// <summary>For checks: the keyboard's buy question as shown ("" when none is up).</summary>
        public string DebugConfirm => _confirm.Question;
        /// <summary>The Sell tab's highlighted copy (its ticks are the picks).</summary>
        private CardCopy? _focus;

        private void Update()
        {
            if (!IsOpen) { _confirm.Close(); return; }
            ArrowNav.DropButtonFocus(_root); // a clicked Confirm mustn't take Enter
            if (_overlay != null) { _confirm.Close(); _sparesConfirm.Close(); return; } // a slab reveal or a special order is up
            if (_sparesConfirm.Update()) return; // Sell spares' list: Enter sells, Esc cancels, the arrows scroll it
            if (_confirm.Update()) return;
            if (_tab != Tab.Used && !ArrowNav.TypingSomewhere() && ArrowNav.InFront(_root, _list) && ListKeys()) return;
            var k = _keys.Read(_root, _list);
            if (!k.Any) return;
            if (_tab == Tab.Used) { MarketKeys(k); return; }
            var copies = CopiesFor(_tab);
            if (copies.Count == 0) return;
            var current = _tab == Tab.Grade ? _selected : _focus;
            int at = current == null ? -1 : copies.IndexOf(current);
            if (k.Move != Vector2Int.zero) at = _keys.From(at, copies.Count); // on from the row the mouse last pointed at
            int to = ArrowNav.ListStep(copies.Count, PerPage, _page, at, k.Move, _ => true);
            if (to >= 0)
            {
                _page = to / PerPage;
                if (_tab == Tab.Grade) _selected = copies[to];
                else _focus = copies[to];
                at = to;
            }
            if (k.Enter && at >= 0 && at / PerPage == _page && _tab == Tab.Sell)
            {
                // As a click on the row: tick it (if the desk would buy it), or untick it.
                TogglePick(copies[at]);
            }
            Show(_tab);
        }

        /// <summary>
        /// The copy lists' own keys beside the arrows (KEEP-COPIES-UI 4.3-4.4): Page Up / Down a page, Home / End the first and
        /// last copy, and on the Sell tab F (the chip) and S (Sell spares). True when one was pressed.
        /// </summary>
        private bool ListKeys()
        {
            if (_tab == Tab.Sell && ScreenKeys.Down(ScreenKey.S)) { OpenSpares(); return true; }
            if (_tab == Tab.Sell && ScreenKeys.Down(ScreenKey.F)) { _sparesOnly = !_sparesOnly; _page = 0; Show(_tab); return true; }
            bool pageDown = ScreenKeys.Down(ScreenKey.PageDown), pageUp = ScreenKeys.Down(ScreenKey.PageUp), home = ScreenKeys.Down(ScreenKey.Home), end = ScreenKeys.Down(ScreenKey.End);
            if (!pageDown && !pageUp && !home && !end) return false;
            var copies = CopiesFor(_tab);
            if (copies.Count == 0) return true;
            var current = _tab == Tab.Grade ? _selected : _focus;
            int at = current == null ? -1 : copies.IndexOf(current);
            int to = home ? 0 : end ? copies.Count - 1 : Mathf.Clamp((at < 0 ? _page * PerPage : at) + (pageDown ? PerPage : -PerPage), 0, copies.Count - 1);
            _keys.Used = true;
            _page = to / PerPage;
            if (_tab == Tab.Grade) _selected = copies[to];
            else _focus = copies[to];
            Show(_tab);
            return true;
        }

        private void MarketKeys(ArrowNav.Keys k)
        {
            var listings = _state.MarketListings();
            if (listings.Count == 0) return;
            int at = _listing == null ? -1 : listings.FindIndex(l => l.Slot == _listing.Slot);
            if (k.Move != Vector2Int.zero) at = _keys.From(at, listings.Count); // on from the tile the mouse last pointed at
            bool had = at >= 0;
            if (at < 0) at = 0; // the first press lands on the first tile
            else if (k.Move != Vector2Int.zero)
            {
                // The tiles' layout (y down): 6 across, a row every 176.
                var points = listings.Select((_, i) => new Vector2((i % 6) * 136, (i / 6) * 176)).ToList();
                int next = ArrowNav.Step(points, at, k.Move, 40);
                if (next >= 0) at = next;
            }
            _listing = listings[at];
            Show(_tab);
            // Enter on the highlighted listing: the purchase asked first (a blocked one shows why in its detail).
            var l = listings[at];
            if (k.Enter && had && k.Move == Vector2Int.zero && UsedMarket.Blocked(Profile, l) == null)
                _confirm.Open(_root, $"Buy <b>{_cards.Get(l.Copy.Code)?.Name}</b> ({Grades.Describe(l.Copy)}) for {l.Price:N0} DP?", "Buy", () => BuyListing(l));
        }

        /// <summary>
        /// The white double frame (FocusMark, JAK-97) inside a row: the keyboard's highlight where the fill already means
        /// something else.
        /// </summary>
        private static void Frame(RectTransform row, float w, float h)
        {
            var gold = Ui.Hex("#FFC940");
            var frame = Ui.Box(row, 0, 0, w, h);
            frame.name = "KeyHighlight";
            frame.gameObject.AddComponent<KeyFrame>(); // hidden while the mouse is in use
            if (!FocusMark.DebugOldLook) { FocusMark.Build(frame); return; }
            foreach (var (x, y, bw, bh) in new[] { (0f, 0f, w, 2f), (0f, h - 2, w, 2f), (0f, 0f, 2f, h), (w - 2, 0f, 2f, h) })
                Ui.Image(Ui.Box(frame, x, y, bw, bh), gold).raycastTarget = false;
        }

        /// <summary>For checks: the copy the Grade tab has selected, the Sell tab's highlighted one, the listing selected (slot, -1 none), and the Sell tab's picks.</summary>
        public (CardCopy? selected, CardCopy? focus, int listing, int picks) DebugKeys => (_selected, _focus, _listing?.Slot ?? -1, _picks.Count);

        /// <summary>For checks: the row frame built on <paramref name="row"/> as a Sell row gets it (820 x 64), returned.</summary>
        internal static RectTransform? DebugFrame(RectTransform row)
        {
            Frame(row, 820, 64);
            return row.Find("KeyHighlight") as RectTransform;
        }

        /// <summary>For checks: the tab shown (0 Grade, 1 Sell, 2 Used).</summary>
        public int DebugTab => (int)_tab;

        // ---- For checks ---------------------------------------------------------------------------------

        public void DebugShow(int tab) { Open(); Show((Tab)tab); }

        /// <summary>For checks: grades the most valuable Raw copy (express, armed and confirmed); returns its slab grade, or 0.</summary>
        public int DebugGradeBest()
        {
            var copy = Collection.All.Where(c => !c.IsSlab && !c.AtDesk && GradingDesk.Blocked(Profile, c, true, _state.NeededByDecks) == null)
                .OrderByDescending(Collection.Value).FirstOrDefault();
            if (copy == null) return 0;
            _selected = copy;
            _express = true;
            Show(Tab.Grade);
            var key = $"grade:{copy.Id}:{_express}";
            Submit(copy, key);
            Submit(copy, key);
            return copy.Slab;
        }

        public bool DebugRevealing => _overlay != null;
        private bool _revealDone;

        /// <summary>For checks: "To collection" on the reveal.</summary>
        public void DebugFinishReveal() => _revealDone = true;

        /// <summary>For checks: the ORIGINAL TEXT bands drawn on the used market's listings.</summary>
        public int DebugOriginalBands => _list.GetComponentsInChildren<RectTransform>().Count(r => r.name == "Original");

        /// <summary>For checks: selects the first listing you can buy.</summary>
        public void DebugPickListing()
        {
            _listing = _state.MarketListings().FirstOrDefault(l => UsedMarket.Blocked(Profile, l) == null);
            Show(Tab.Used);
        }

        /// <summary>
        /// For checks (JAK-191 mutant "nocut"): the listings' names are not cut to one line, so a long name wraps inside its
        /// box and loses characters; the campaign check's staged longest name must then fail the text rule.
        /// </summary>
        public static bool DebugNoNameCut;

        /// <summary>For checks: the name line on the listing in <paramref name="slot"/>'s tile (null: none drawn).</summary>
        public Text? DebugListingName(int slot)
        {
            var listings = _state.MarketListings();
            int at = listings.FindIndex(l => l.Slot == slot);
            var names = _list.GetComponentsInChildren<Text>().Where(t => t.gameObject.name == "ListingName").ToList();
            return at >= 0 && at < names.Count ? names[at] : null;
        }

        /// <summary>For checks: selects a listing by its slot.</summary>
        public void DebugPickListing(int slot)
        {
            _listing = _state.MarketListings().FirstOrDefault(l => l.Slot == slot);
            Show(Tab.Used);
        }

        /// <summary>For checks: the detail panel's text (no markup).</summary>
        public string DebugDetailText() =>
            string.Join("\n", _detail.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));

        /// <summary>For checks: ticks the first copy the desk would buy.</summary>
        public int DebugPickSale()
        {
            var copy = Collection.All.FirstOrDefault(c => SellDesk.Blocked(Profile, c, _state.NeededByDecks) == null);
            if (copy != null) _picks.Add(copy);
            Show(Tab.Sell);
            return copy == null ? 0 : Collection.SellPrice(copy);
        }
        public string DebugStatus => _status.text;

        /// <summary>For checks: the Sell tab's spares now, the chip, and the spares button's label.</summary>
        public (List<CardCopy> spares, bool sparesOnly, string button) DebugSpares =>
            (_now.spares.ToList(), _sparesOnly, _detail.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "SellSpares")?.GetComponentInChildren<Text>()?.text ?? "");
        /// <summary>For checks: the Sell spares confirm (open it as the button does, its text, its Sell).</summary>
        public void DebugOpenSpares() => OpenSpares();
        public string DebugSparesQuestion => _sparesConfirm.Question;
        public string DebugSparesText => _sparesConfirm.Text;
        public void DebugConfirmSpares() => _sparesConfirm.DebugConfirm();
        /// <summary>For checks: a Sell row's tick, as a click on it does.</summary>
        public void DebugTick(CardCopy copy) { TogglePick(copy); Show(_tab); }
        /// <summary>For checks: types into the search box (its text set, as typing does: the list redraws).</summary>
        /// <summary>For checks: a slab's reveal (it stops at its button); the special order window, with a search typed.</summary>
        internal void DebugReveal(CardCopy copy) => Reveal(copy);
        /// <summary>For checks: the same, as a gem try the notebook called sure.</summary>
        internal void DebugRevealDue(CardCopy copy) => Reveal(copy, new TryNote { Taken = true, Gem = true, Sure = true });
        /// <summary>For checks: the status line itself, to measure.</summary>
        internal Text DebugStatusLine => _status;
        internal bool DebugRevealButton => _overlay != null && _overlay.GetComponentInChildren<Button>() != null;
        internal void DebugSpecialOrder(string text) { SpecialOrder(); if (_overlay != null) _overlay.GetComponentInChildren<InputField>().text = text; }
        public void DebugSearch(string text) => _searchBox.GetComponent<InputField>().text = text;
        /// <summary>For checks: the chip (as F does).</summary>
        public void DebugSparesOnly(bool on) { _sparesOnly = on; _page = 0; Show(Tab.Sell); }
        /// <summary>For checks: the list's rows as drawn (each row's texts, no markup, joined by " | ") and the page label.</summary>
        public (List<string> rows, string page) DebugList => (_list.GetComponentsInChildren<Clickable>().Select(c => string.Join(" | ",
            c.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0))).ToList(), _pageLabel.text);
        /// <summary>For checks: the copies the tab lists (all pages), in order.</summary>
        public List<CardCopy> DebugCopies => CopiesFor(_tab);
    }
}
