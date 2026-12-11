using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Cards tab (ALBUM-UI 1.3-1.6, 12.5-12.6): the query (sort, order, Every copy, search, filters) over the index, the
    /// sort menu, the filters panel (rarity, card type, archetype, state, set: values in a group OR, groups AND), the
    /// active chips, the Theme sort's divider pockets, and the toolbars of every tab.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private AlbumQuery _query = new AlbumQuery();
        private string _searchText = "";
        private string? _pendingSearch;
        private float _searchAt;
        private InputField _searchField = null!, _shelfSearch = null!;
        private string _shelfText = "";
        private RectTransform _toolbarDyn = null!;
        private readonly HashSet<Rarity> _fRarity = new HashSet<Rarity>();
        private readonly List<string> _fType = new List<string>(), _fState = new List<string>(), _fSets = new List<string>();
        private Dictionary<string, SetChecklist> _themeByName = new Dictionary<string, SetChecklist>();
        private Dictionary<uint, AlbumEntry> _entryByCode = new Dictionary<uint, AlbumEntry>();
        private int FilterCount => _fRarity.Count + _fType.Count + _fState.Count + _fSets.Count + (_query.Archetype != null ? 1 : 0);
        private bool AnyFilter => FilterCount > 0 || _searchText.Length > 0;

        private static readonly (AlbumSort sort, string name, string note, string first, string reversed)[] SortWords =
        {
            (AlbumSort.SetNumber, "Set number", "the shop's order", "Oldest first", "Newest first"),
            (AlbumSort.Name, "Name", "A to Z", "A to Z", "Z to A"),
            (AlbumSort.Rarity, "Rarity", "by price, rarest first", "Rarest first", "Commonest first"),
            (AlbumSort.Condition, "Condition", "best copy first", "Best first", "Worst first"),
            (AlbumSort.Value, "Value", "Odile's worth", "Highest first", "Lowest first"),
            (AlbumSort.Newest, "Newest", "latest arrivals", "Newest first", "Oldest first"),
            (AlbumSort.Theme, "Theme", "by archetype", "A to Z", "Z to A"),
        };
        private static readonly string[] TypeWords = { "Normal", "Effect", "Ritual", "Fusion", "Synchro", "Xyz", "Link", "Spell", "Trap" };
        private static readonly string[] StateWords = { "Slabs", "Spares", "Picked", "At desk", "Original text", "New", "Wishlist" };

        private string SortName => SortWords.First(s => s.sort == _query.Sort).name;
        private string OrderWords => SortWords.First(s => s.sort == _query.Sort) is var w && _query.Descending ? w.reversed : w.first;
        /// <summary>The order in a sentence: "oldest first", but "A to Z" keeps its capitals (the spec's "Theme, A to Z").</summary>
        private string OrderLower => OrderWords.Contains(" to ") ? OrderWords : OrderWords.ToLowerInvariant();

        private void ClearFilterState()
        {
            _fRarity.Clear();
            _fType.Clear();
            _fState.Clear();
            _fSets.Clear();
            _query.Archetype = null;
            _searchText = "";
            _parse = new AlbumSearchParse();
            _pendingSearch = null;
        }

        private void ClearFilters()
        {
            ClearFilterState();
            _searchField.SetTextWithoutNotify("");
            CloseMenus();
            RefreshCards(keepCode: true);
            Redraw();
        }

        // ---- The query ----------------------------------------------------------------------------------------------

        private AlbumQuery BaseQuery()
        {
            var q = new AlbumQuery
            {
                Sort = _query.Sort, Descending = _query.Descending, EveryCopy = _query.EveryCopy, Search = _searchText, Archetype = _query.Archetype,
                Rarities = _fRarity.Count > 0 ? new HashSet<Rarity>(_fRarity) : null,
            };
            if (_fState.Count == 1) SetState(q, _fState[0]);
            return q;
        }

        private static void SetState(AlbumQuery q, string state)
        {
            switch (state)
            {
                case "Slabs": q.SlabsOnly = true; break;
                case "Spares": q.SparesOnly = true; break;
                case "Picked": q.PickedOnly = true; break;
                case "At desk": q.AtDeskOnly = true; break;
                case "Original text": q.OriginalOnly = true; break;
                case "New": q.NewOnly = true; break;
                case "Wishlist": q.WantedOnly = true; break;
            }
        }

        /// <summary>
        /// The pockets the filters leave from <paramref name="entries"/> (the engine's, sorted): card types and sets (values
        /// OR'd) by the card, and with two or more state values each one's own query OR'd, the face then the first passing
        /// copy (so Slabs + New shows a slab, or a new copy, never a copy that is neither).
        /// </summary>
        private List<AlbumEntry> PostFilter(IEnumerable<AlbumEntry> entries, Dictionary<object, AlbumEntry>? states)
        {
            var result = new List<AlbumEntry>();
            foreach (var e in entries)
            {
                if (_fType.Count > 0 && !_fType.Any(t => IsType(Info(e.Code), t))) continue;
                if (_fSets.Count > 0 && !_fSets.Any(s => HasSet(e.Code, s))) continue;
                if (states != null)
                {
                    if (!states.TryGetValue(_query.EveryCopy ? e.Face.Id : (object)e.Code, out var face)) continue;
                    result.Add(face);
                    continue;
                }
                result.Add(e);
            }
            return result;
        }

        /// <summary>Two or more state values: each one's pockets (by card, or by copy), the first query's face kept.</summary>
        private Dictionary<object, AlbumEntry>? StateUnion()
        {
            if (_fState.Count < 2 || _index == null) return null;
            var union = new Dictionary<object, AlbumEntry>();
            foreach (var s in _fState)
            {
                var q = BaseQuery();
                if (q.Sort == AlbumSort.Theme) q.Sort = AlbumSort.SetNumber;
                SetState(q, s);
                foreach (var e in _index.Pockets(q))
                {
                    object key = _query.EveryCopy ? e.Face.Id : (object)e.Code;
                    if (!union.ContainsKey(key)) union[key] = e;
                }
            }
            return union;
        }

        private readonly Dictionary<(uint, string), bool> _hasSet = new Dictionary<(uint, string), bool>();

        private bool HasSet(uint code, string prefix)
        {
            if (_hasSet.TryGetValue((code, prefix), out var known)) return known;
            bool has = Collection.CopiesOf(code).Any(c => c.Set.Length > 0 && string.Equals(PrintingIndex.SetPrefix(c.Set), prefix, StringComparison.OrdinalIgnoreCase));
            if (!has && _state.Printings != null)
                has = _state.Printings.Of(code, Info(code)?.Alias ?? 0).Any(p => string.Equals(PrintingIndex.SetPrefix(p.SetCode), prefix, StringComparison.OrdinalIgnoreCase));
            return _hasSet[(code, prefix)] = has;
        }

        /// <summary>The card-type chips' words (the engine's own rule for each).</summary>
        private static bool IsType(CardInfo? info, string type)
        {
            if (info == null) return false;
            uint t = info.Type;
            bool monster = (t & CardType.Monster) != 0, extra = (t & CardType.ExtraDeckTypes) != 0;
            switch (type)
            {
                case "Normal": return monster && (t & CardType.Normal) != 0 && !extra;
                case "Effect": return monster && (t & CardType.Effect) != 0 && !extra && (t & CardType.Ritual) == 0;
                case "Ritual": return monster && (t & CardType.Ritual) != 0;
                case "Fusion": return monster && (t & CardType.Fusion) != 0;
                case "Synchro": return monster && (t & CardType.Synchro) != 0;
                case "Xyz": return monster && (t & CardType.Xyz) != 0;
                case "Link": return monster && (t & CardType.Link) != 0;
                case "Spell": return (t & CardType.Spell) != 0;
                case "Trap": return (t & CardType.Trap) != 0;
                default: return false;
            }
        }

        /// <summary>
        /// The Cards tab's pockets for the query. <paramref name="keepCode"/>: the selected card stays selected (its first
        /// pocket; in copy mode its first copy), so a sort, a filter or the Every-copy switch never loses your place.
        /// </summary>
        private void RefreshCards(bool keepCode)
        {
            var view = _cardsView;
            var keep = keepCode ? CursorOf(view) : null;
            view.Pockets = new List<Pocket>();
            _hasSet.Clear();
            if (_index == null) { view.Cursor = 0; return; }
            _entryByCode = _index.Pockets(new AlbumQuery()).GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.First());
            var states = StateUnion();
            var q = BaseQuery();
            if (q.Sort == AlbumSort.Theme)
            {
                foreach (var (theme, pockets) in _index.Themes(q))
                {
                    var shown = PostFilter(pockets, states);
                    if (shown.Count == 0) continue;
                    bool none = theme == AlbumIndex.NoArchetype;
                    _themeByName.TryGetValue(theme, out var list);
                    view.Pockets.Add(new Pocket
                    {
                        Kind = PocketKind.Divider, Theme = theme, NoArchetype = none, ThemeCode = list?.Archetype ?? 0,
                        ThemeOwned = list?.Owned ?? shown.Select(e => e.Code).Distinct().Count(), ThemeTotal = list?.Total ?? shown.Count,
                        ThemeHere = shown.Count, Filtered = AnyFilter,
                    });
                    foreach (var e in shown) view.Pockets.Add(new Pocket { Kind = PocketKind.Card, Entry = e, Copy = e.Face, Code = e.Code });
                }
            }
            else
                foreach (var e in PostFilter(_index.Pockets(q), states))
                    view.Pockets.Add(new Pocket { Kind = PocketKind.Card, Entry = e, Copy = e.Face, Code = e.Code });
            view.Cursor = 0;
            if (keep != null)
            {
                int at = -1;
                if (keep.Value.copyId != 0) at = view.Pockets.FindIndex(p => p.Kind == PocketKind.Card && p.Copy!.Id == keep.Value.copyId);
                if (at < 0 && keep.Value.code != 0) at = view.Pockets.FindIndex(p => p.Kind == PocketKind.Card && p.Code == keep.Value.code);
                if (at < 0 && keep.Value.theme.Length > 0) at = view.Pockets.FindIndex(p => p.Kind == PocketKind.Divider && p.Theme == keep.Value.theme);
                if (at >= 0) view.Cursor = at;
            }
        }

        private (uint code, int copyId, string theme)? CursorOf(View view)
        {
            if (view.Cursor < 0 || view.Cursor >= view.Pockets.Count) return null;
            var p = view.Pockets[view.Cursor];
            return (p.Code, _query.EveryCopy && p.Copy != null ? p.Copy.Id : 0, p.Kind == PocketKind.Divider ? p.Theme : "");
        }

        /// <summary>The query changed: the pockets again, the selected card kept, the book redrawn at once.</summary>
        private void Requery(string? status = null)
        {
            FinishTurn();
            RefreshCards(keepCode: true);
            if (status != null) Note(status);
            Redraw();
        }

        private void SetSort(AlbumSort sort)
        {
            CloseMenus();
            if (_query.Sort != sort) _query.Descending = false;
            _query.Sort = sort;
            Requery($"Sorted by {SortName}, {OrderLower}.");
        }

        private void NextSort(int delta)
        {
            int at = Array.FindIndex(SortWords, s => s.sort == _query.Sort);
            SetSort(SortWords[(at + delta + SortWords.Length) % SortWords.Length].sort);
        }

        private void Reverse()
        {
            _query.Descending = !_query.Descending;
            Requery($"Sorted by {SortName}, {OrderLower}.");
        }

        private void ToggleEveryCopy()
        {
            var keep = CursorPocket;
            _query.EveryCopy = !_query.EveryCopy;
            FinishTurn();
            uint code = keep?.Code ?? 0;
            RefreshCards(keepCode: false);
            int at = _cardsView.Pockets.FindIndex(p => p.Kind == PocketKind.Card && p.Code == code);
            if (at >= 0) _cardsView.Cursor = at;
            Note(_query.EveryCopy ? $"Every copy: {_cardsView.Pockets.Count(p => p.Kind == PocketKind.Card):N0} pockets." : "One pocket per card.");
            Redraw();
        }

        private void ToggleLayout(bool? grid = null)
        {
            FinishTurn();
            _grid = grid ?? !_grid;
            Flip();
            Redraw();
        }

        private void ToggleNewFilter()
        {
            if (_fState.Contains("New")) _fState.Remove("New"); else _fState.Add("New");
            Requery();
            ShowTab(_tab);
        }

        private void SetArchetype(ushort? code)
        {
            _query.Archetype = code;
            if (_tab != Tab.Cards) { _tab = Tab.Cards; }
            Requery();
            ShowTab(Tab.Cards);
        }

        // ---- Summary line -------------------------------------------------------------------------------------------

        private void Summary()
        {
            var T = UiTheme.Current;
            string N(int n) => $"<color={T.Tag(T.Text)}>{n:N0}</color>";
            var view = CurrentView;
            string text = "";
            if (_tab == Tab.Front) text = FrontSummary();
            else if (_tab == Tab.Cards)
            {
                var cards = view.Pockets.Where(p => p.Kind == PocketKind.Card).ToList();
                int distinct = cards.Select(p => p.Code).Distinct().Count();
                var order = $"{SortName}, {OrderLower}";
                var tagged = _query.EveryCopy ? TagSummary(cards.Count, _index?.Stats.Copies ?? 0, "copies") : TagSummary(distinct, _index?.Stats.Cards ?? 0, "cards");
                if (tagged != null) text = tagged;
                else if (_query.EveryCopy) text = $"Showing {N(cards.Count)} of {N(_index?.Stats.Copies ?? 0)} copies · {order}";
                else if (_query.Sort == AlbumSort.Theme && distinct != cards.Count) text = $"Showing {N(distinct)} cards in {N(cards.Count)} pockets · {order}";
                else text = $"Showing {N(distinct)} of {N(_index?.Stats.Cards ?? 0)} cards · {order}";
                if (_searchText.Length > 0 && tagged == null) text += $" · \"{_searchText}\"";
                if (_query.Sort == AlbumSort.Theme && tagged == null)
                {
                    int per = _grid ? PerGrid : PerSpread;
                    var here = view.Pockets.Skip(Math.Max(0, _shown) * per).Take(per).Select(p => p.Kind == PocketKind.Divider ? p.Theme : ThemeOf(p)).Where(s => s.Length > 0).Distinct().ToList();
                    if (here.Count > 0) text += $" · on these pages: {string.Join(", ", here.Take(2))}{(here.Count > 2 ? $" +{here.Count - 2}" : "")}";
                }
            }
            else if (_tab == Tab.Appraisal)
            {
                int per = _grid ? PerGrid : PerSpread;
                int a = Math.Max(0, _shown) * per + 1, b = Math.Min(view.Pockets.Count, a + per - 1);
                text = view.Pockets.Count == 0 ? "No copies to rank yet." : $"Ranks {a}-{b} of {view.Pockets.Count}";
            }
            else if (_openSet != null) text = ChecklistSummary(_openSet);
            else if (_openSpread != null) text = SpreadSummary();
            _summary.text = text;
            _summary.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_summary, UiTheme.Floor);
        }

        // ---- Toolbars -----------------------------------------------------------------------------------------------

        private void BuildToolbarFields()
        {
            _toolbarDyn = Ui.Stretched("Tools", _toolbar, Vector2.zero, Vector2.one);
            _searchField = Ui.Input(Ui.Box(_toolbar, 40, 0, 400, 44), "Search: name, code or #tag (dragon, MRD, #slab)", UiTheme.Size(TextRole.Small), v =>
            {
                _pendingSearch = v;
                _searchAt = Time.unscaledTime;
            });
            _searchField.onEndEdit.AddListener(v =>
            {
                // Esc leaves the box with the text kept (InputField would put the old text back).
                if (v != (_pendingSearch ?? _searchText)) _searchField.SetTextWithoutNotify(_pendingSearch ?? _searchText);
                ApplySearch();
                if (EnterHeld())
                {
                    EventSystem.current?.SetSelectedGameObject(null);
                    // "#missing MRD": Enter opens that set's checklist on Missing only (the box keeps its words for the Cards tab).
                    if (_parse.MissingSet.Length > 0) { OpenMissing(_parse.MissingSet); return; }
                    MoveCursor(0, animate: false);
                }
            });
            _shelfSearch = Ui.Input(Ui.Box(_toolbar, 410, 0, 360, 44), "Search sets: name, code or year", UiTheme.Size(TextRole.Small), v =>
            {
                _shelfText = v.Trim();
                _shelfPage = 0;
                _shelfCursor = 0;
                DrawShelf();
            });
            _shelfSearch.onEndEdit.AddListener(v => { if (v.Trim() != _shelfText) _shelfSearch.SetTextWithoutNotify(_shelfText); });
        }

        private void ApplySearch()
        {
            if (_pendingSearch == null) return;
            var text = _pendingSearch.Trim();
            _pendingSearch = null;
            if (text == _searchText) return;
            _searchText = text;
            _parse = AlbumSearch.Parse(text);
            Requery();
        }

        // ---- Search tags (JAK-43; ALBUM-NEXT-DESIGN 4.2, UI 10): the engine reads the box (AlbumSearch.Parse) and AlbumIndex
        // applies the tags itself; here the chips, the reading or hint line, and Enter on "#missing CODE" ---------------------

        private AlbumSearchParse _parse = new AlbumSearchParse();

        /// <summary>The set "#missing CODE" names, if it's one the shelf shows (on sale, or sealed with a card owned).</summary>
        private SetChecklist? MissingSetList(string code) => _index?.Sets.FirstOrDefault(x => string.Equals(x.Set.Info.Code, code, StringComparison.OrdinalIgnoreCase) && (!x.Sealed || x.Owned > 0));

        /// <summary>Enter on "#missing MRD": the Sets tab, that set's checklist, Missing only, at its first missing pocket.</summary>
        private void OpenMissing(string code)
        {
            var list = MissingSetList(code);
            if (list == null) { Note($"No open set has the code {code}."); return; }
            _themesShelf = false;
            _spreadsShelf = false;
            _openSpread = null;
            OpenChecklist(list);
            SetCheckFilter(1);
            MoveCursor(0, animate: false);
            DebugMissingJumps++;
        }

        /// <summary>For checks: Enter on "#missing CODE" opened a checklist.</summary>
        public int DebugMissingJumps { get; private set; }

        /// <summary>The box without a tag (a chip's ×): every word typed as that tag ("#Pharaoh's", "-#slab", a repeat) goes;
        /// the engine's parse of each word says which tag it is.</summary>
        private static string WithoutTag(string box, AlbumTag tag)
        {
            var words = box.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            words.RemoveAll(w =>
            {
                if (string.Equals(w, tag.Typed, StringComparison.OrdinalIgnoreCase)) return true;
                if (!w.TrimStart('-').StartsWith("#")) return false;
                var t = AlbumSearch.Parse(w).Tags.FirstOrDefault();
                return t != null && t.Kind == tag.Kind && t.Not == tag.Not && t.Word == tag.Word;
            });
            return string.Join(" ", words);
        }

        private void RemoveTag(AlbumTag tag)
        {
            var text = WithoutTag(_searchText, tag);
            _searchField.SetTextWithoutNotify(text);
            _pendingSearch = text;
            ApplySearch();
        }

        /// <summary>The recognised tags as chips ("#slab ×", "-#slab ×"), before the filter chips.</summary>
        private IEnumerable<AlbumTag> TagChips => _parse.MissingSet.Length > 0 ? Enumerable.Empty<AlbumTag>()
            : _parse.Tags.Where(t => t.Kind != AlbumTagKind.Unknown && t.Kind != AlbumTagKind.Missing).GroupBy(t => (t.Kind, t.Word, t.Not)).Select(g => g.First());

        /// <summary>The summary line while the box has a tag: how the box was read (no sort words: the toolbar shows the sort), or the hint.</summary>
        private string? TagSummary(int shown, int of, string unit)
        {
            var T = UiTheme.Current;
            if (_parse.Hint.Length > 0) return $"<color={T.WarnHex}>{_parse.Hint}</color>";
            if (_parse.MissingSet.Length > 0)
            {
                var list = MissingSetList(_parse.MissingSet);
                return list != null ? $"<color={T.TextSoftHex}>Enter opens {list.Set.Info.Name} on Missing only.</color>"
                    : $"<color={T.WarnHex}>No open set has the code {_parse.MissingSet}.</color>";
            }
            if (_parse.Reading.Length == 0) return null;
            var reading = System.Text.RegularExpressions.Regex.Replace(_parse.Reading, @"-?#[\w-]+", m => $"<color={T.InfoHex}>{m.Value}</color>");
            return $"Showing <color={T.Tag(T.Text)}>{shown:N0}</color> of <color={T.Tag(T.Text)}>{of:N0}</color> {unit} · {reading}";
        }

        // ---- The view kept across sessions (ALBUM-NEXT-DESIGN 4.1): sort, order, layout, Every copy, the shelf and its sorts --

        /// <summary>The shelf you chose (T, the shelf's toggles): a link that opens a checklist (#missing, the shop's) doesn't change it.</summary>
        private int _savedShelf;

        /// <summary>The profile whose saved view was read in (a new or reloaded save reads its own once).</summary>
        private Profile? _viewOf;

        private void LoadView()
        {
            if (_state.Profile == null || ReferenceEquals(_viewOf, Profile)) return;
            _viewOf = Profile;
            var v = Profile.AlbumView ?? new AlbumView();
            _savedShelf = AlbumView.IndexOf(AlbumView.Shelves, v.Shelf);
            _query.Sort = v.Sort;
            _query.Descending = v.Descending;
            _query.EveryCopy = v.EveryCopy;
            _grid = v.Grid;
            int shelf = AlbumView.IndexOf(AlbumView.Shelves, v.Shelf);
            _themesShelf = shelf == 1;
            _spreadsShelf = shelf == 2;
            _setSort = Mathf.Clamp(AlbumView.IndexOf(AlbumView.SetSorts, v.SetSort), 0, SetSorts.Length - 1);
            _themeSort = Mathf.Clamp(AlbumView.IndexOf(AlbumView.ThemeSorts, v.ThemeSort), 0, ThemeSorts.Length - 1);
        }

        private void SaveView()
        {
            if (_state.Profile == null) return;
            Profile.AlbumView = new AlbumView
            {
                Sort = _query.Sort, Descending = _query.Descending, Grid = _grid, EveryCopy = _query.EveryCopy,
                Shelf = AlbumView.Shelves[Mathf.Clamp(_savedShelf, 0, AlbumView.Shelves.Length - 1)], SetSort = AlbumView.SetSorts[Mathf.Clamp(_setSort, 0, AlbumView.SetSorts.Length - 1)],
                ThemeSort = AlbumView.ThemeSorts[Mathf.Clamp(_themeSort, 0, AlbumView.ThemeSorts.Length - 1)],
            };
            _viewOf = Profile;
        }

        private static Button Toggle(RectTransform parent, float x, float w, string label, bool on, Action act, float y = 0, float h = 44)
        {
            var T = UiTheme.Current;
            var b = Ui.BoxButton(parent, x, y, w, h, label, act, TextRole.Label);
            b.name = label;
            b.targetGraphic.color = on ? T.TabOn : T.Button;
            if (on) Ui.Image(Ui.Box(parent, x, y + h - 3, w, 3), T.Gold).raycastTarget = false;
            Ui.OneLine(b.GetComponentInChildren<Text>(), UiTheme.Floor);
            return b;
        }

        private void BuildToolbar()
        {
            var T = UiTheme.Current;
            Clear(_toolbarDyn);
            bool cards = _tab == Tab.Cards, shelf = OnShelf, setOpen = _tab == Tab.Sets && _openSet != null, spreadOpen = _tab == Tab.Sets && _openSpread != null;
            _searchField.gameObject.SetActive(cards);
            _shelfSearch.gameObject.SetActive(shelf && !_spreadsShelf);
            var d = _toolbarDyn;
            if (cards)
            {
                var select = Ui.Box(d, 452, 0, 250, 44);
                Ui.Image(select, T.Well);
                select.name = "SortSelect";
                Line(select, 10, 0, 210, 44, $"Sort: {SortName}", TextRole.Small, T.TextBody);
                Line(select, 224, 0, 22, 44, _sortMenu != null ? "▲" : "▼", TextRole.Caption, T.TextSoft);
                Ui.Clickable(select, () => { if (_sortMenu != null) CloseMenus(); else OpenSortMenu(); }, style: HoverStyle.Button);
                var order = Ui.BoxButton(d, 708, 0, 150, 44, OrderWords, Reverse, TextRole.Label);
                order.name = "Order";
                var filters = Ui.BoxButton(d, 870, 0, 150, 44, FilterCount > 0 ? $"Filters ({FilterCount})" : "Filters", () => { if (_filters != null) CloseMenus(); else OpenFilters(); }, TextRole.Label);
                filters.name = "Filters";
                if (FilterCount > 0) filters.targetGraphic.color = T.Chip;
                ActiveChips(d);
                Toggle(d, 1424, 200, "Every copy", _query.EveryCopy, ToggleEveryCopy);
                Toggle(d, 1640, 118, "Pages", !_grid, () => ToggleLayout(false));
                Toggle(d, 1762, 118, "Grid", _grid, () => ToggleLayout(true));
            }
            else if (shelf)
            {
                // Sets · Themes · Spreads (UI 9.1): the Spreads shelf has one fixed order and no search or filters.
                Toggle(d, 40, 110, "Sets", ShelfKind == 0, () => SwitchShelfTo(0));
                Toggle(d, 154, 120, "Themes", ShelfKind == 1, () => SwitchShelfTo(1));
                if (SpreadsOn) Toggle(d, 278, 120, "Spreads", ShelfKind == 2, () => SwitchShelfTo(2));
                if (_spreadsShelf) return;
                ((Text)_shelfSearch.placeholder).text = _themesShelf ? "Search themes" : "Search sets: name, code or year";
                var select = Ui.Box(d, 782, 0, 250, 44);
                Ui.Image(select, T.Well);
                Line(select, 10, 0, 210, 44, $"Sort: {ShelfSortName}", TextRole.Small, T.TextBody);
                Line(select, 224, 0, 22, 44, "▼", TextRole.Caption, T.TextSoft);
                Ui.Clickable(select, () => NextShelfSort(1), style: HoverStyle.Button);
                Toggle(d, 1044, 170, "Incomplete only", ShelfIncomplete, () => { ShelfIncomplete = !ShelfIncomplete; _shelfPage = 0; _shelfCursor = 0; Redraw(); });
                Toggle(d, 1222, 150, "Started only", ShelfStarted, () => { ShelfStarted = !ShelfStarted; _shelfPage = 0; _shelfCursor = 0; Redraw(); });
            }
            else if (spreadOpen)
            {
                Ui.BoxButton(d, 40, 0, 140, 44, "< All spreads", CloseSpread, TextRole.Label).name = "AllSpreads";
                Toggle(d, 192, 110, "All", _checkFilter == 0, () => SetCheckFilter(0));
                Toggle(d, 306, 140, "Missing only", _checkFilter == 1, () => SetCheckFilter(1));
                Toggle(d, 450, 140, "Owned only", _checkFilter == 2, () => SetCheckFilter(2));
                Toggle(d, 1640, 118, "Pages", !_grid, () => ToggleLayout(false));
                Toggle(d, 1762, 118, "Grid", _grid, () => ToggleLayout(true));
            }
            else if (_tab == Tab.Front) FrontToolbar(d);
            else if (setOpen)
            {
                Ui.BoxButton(d, 40, 0, 140, 44, _openSet!.Archetype != 0 ? "< All themes" : "< All sets", CloseSet, TextRole.Label).name = "AllSets";
                Toggle(d, 192, 110, "All", _checkFilter == 0, () => SetCheckFilter(0));
                Toggle(d, 306, 140, "Missing only", _checkFilter == 1, () => SetCheckFilter(1));
                Toggle(d, 450, 140, "Owned only", _checkFilter == 2, () => SetCheckFilter(2));
                Toggle(d, 1640, 118, "Pages", !_grid, () => ToggleLayout(false));
                Toggle(d, 1762, 118, "Grid", _grid, () => ToggleLayout(true));
            }
            else
            {
                Line(d, 40, 0, 900, 44, "ODILE'S TOP 36 · BY WORTH", TextRole.Caption, T.Caption);
                Toggle(d, 1640, 118, "Pages", !_grid, () => ToggleLayout(false));
                Toggle(d, 1762, 118, "Grid", _grid, () => ToggleLayout(true));
            }
        }

        /// <summary>The active filters as chips ("{value} ×"), at most 3 then "+k" (which opens the panel); a click removes one.</summary>
        private void ActiveChips(RectTransform d)
        {
            var T = UiTheme.Current;
            var chips = new List<(string label, Action remove)>();
            int tagChips = 0;
            foreach (var t in TagChips.ToList()) { var tag = t; chips.Add(($"{(t.Not ? "-" : "")}#{t.Word} ×", () => RemoveTag(tag))); tagChips++; }
            if (_query.Archetype is ushort a) chips.Add(($"Theme: {Archetypes.Name(a)} ×", () => { _query.Archetype = null; Requery(); }));
            foreach (var r in _fRarity.OrderByDescending(Pricing.Unit).ToList()) chips.Add(($"{Rarities.Name(r)} ×", () => { _fRarity.Remove(r); Requery(); }));
            foreach (var t in _fType.ToList()) chips.Add(($"{t} ×", () => { _fType.Remove(t); Requery(); }));
            foreach (var s in _fState.ToList()) chips.Add(($"{s} ×", () => { _fState.Remove(s); Requery(); ShowTab(_tab); }));
            foreach (var s in _fSets.ToList()) chips.Add(($"{s} ×", () => { _fSets.Remove(s); Requery(); }));
            float x = 1032, end = 1412;
            for (int i = 0; i < chips.Count; i++)
            {
                if (i == 3) { var more = Ui.BoxButton(d, x, 4, 48, 36, $"+{chips.Count - 3}", OpenFilters, TextRole.Small); more.targetGraphic.color = T.Chip; break; }
                float w = Mathf.Min(end - x - (i < chips.Count - 1 ? 54 : 0), Ui.LineWidth(chips[i].label, Typography.Font(Face.Body), UiTheme.Size(TextRole.Small)) + 20);
                if (w < 60) break;
                var b = Ui.BoxButton(d, x, 4, w, 36, chips[i].label, chips[i].remove, TextRole.Small);
                b.name = i < tagChips ? "TagChip" : "Chip";
                b.targetGraphic.color = i < tagChips ? T.Well : T.Chip;
                if (i < tagChips)
                {
                    // A tag's chip: the well's fill, a 1 px Info edge, Info words (UI 10.1).
                    var edge = b.gameObject.AddComponent<Outline>();
                    edge.effectColor = T.Info;
                    edge.effectDistance = new Vector2(1, -1);
                    b.GetComponentInChildren<Text>().color = T.Info;
                }
                Ui.OneLine(b.GetComponentInChildren<Text>(), UiTheme.Floor);
                x += w + 6;
            }
        }

        // ---- The sort menu ------------------------------------------------------------------------------------------

        private RectTransform? _sortMenu, _filters, _catcher;
        private int _menuCursor;
        private readonly List<(RectTransform rt, Action act)> _menuStops = new List<(RectTransform, Action)>();

        private void CloseMenus()
        {
            if (_sortMenu != null) Destroy(_sortMenu.gameObject);
            if (_filters != null) Destroy(_filters.gameObject);
            if (_catcher != null) Destroy(_catcher.gameObject);
            _sortMenu = _filters = _catcher = null;
            _menuStops.Clear();
            _menuMark = null;
        }

        private bool MenuOpen => _sortMenu != null || _filters != null;

        private void Catcher()
        {
            _catcher = Ui.Stretched("Catcher", _root, Vector2.zero, Vector2.one);
            Ui.Clickable(_catcher, () => { CloseMenus(); BuildToolbar(); });
            ((Graphic)_catcher.GetComponent<Image>()).color = new Color(0, 0, 0, 0.001f);
        }

        private void OpenSortMenu()
        {
            var T = UiTheme.Current;
            CloseMenus();
            Catcher();
            _sortMenu = Ui.Box(_root, 452, 212, 360, 44 + SortWords.Length * 44 + 8);
            Ui.Image(_sortMenu, T.PanelDeep);
            _sortMenu.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            Line(_sortMenu, 16, 10, 200, 22, "SORT BY", TextRole.Caption, T.Caption);
            Line(_sortMenu, 216, 10, 128, 22, "Enter pick · Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            for (int i = 0; i < SortWords.Length; i++)
            {
                var w = SortWords[i];
                var row = Ui.Box(_sortMenu, 8, 40 + 44 * i, 344, 40);
                bool current = w.sort == _query.Sort;
                Ui.Image(row, current ? T.RowSelected : T.RowA);
                if (current) Ui.Image(Ui.Box(row, 0, 0, 3, 40), T.Gold).raycastTarget = false;
                Line(row, 12, 0, 150, 40, w.name, TextRole.Body, T.Text);
                Line(row, 170, 0, 166, 40, w.note, TextRole.Small, T.TextDim);
                var sort = w.sort;
                Ui.Clickable(row, () => SetSort(sort), style: HoverStyle.Row);
                _menuStops.Add((row, () => SetSort(sort)));
                if (current) _menuCursor = i;
            }
            MarkMenu();
            BuildToolbar();
        }

        private RectTransform? _menuMark;

        private void MarkMenu()
        {
            if (_menuStops.Count == 0) return;
            _menuCursor = Mathf.Clamp(_menuCursor, 0, _menuStops.Count - 1);
            ArrowNav.Mark(ref _menuMark, _menuStops[_menuCursor].rt.parent as RectTransform ?? _root, _menuStops[_menuCursor].rt, 2);
        }

        // ---- The filters panel --------------------------------------------------------------------------------------

        private InputField? _archetypeBox, _setBox;
        private string _archetypeText = "", _setText = "";
        /// <summary>The pad's View panel: the filters with the sort beside them and owned archetypes as chips (a pad can't type).</summary>
        private bool _viewPanel;

        private void OpenFilters() => OpenFilters(false, false);

        private void OpenFilters(bool focusArchetype, bool viewPanel)
        {
            var T = UiTheme.Current;
            int cursor = _filters != null ? _menuCursor : 0;
            bool reopen = _filters != null;
            if (_sortMenu != null || _filters != null) { var keep = _menuCursor; CloseMenus(); _menuCursor = keep; }
            _viewPanel = viewPanel;
            Catcher();
            float left = viewPanel ? 470 : 870;
            _filters = Ui.Box(_root, left, 212, viewPanel ? 1000 : 600, 760);
            Ui.Image(_filters, T.PanelDeep);
            _filters.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            var f = _filters;
            Line(f, 16, 10, 300, 22, viewPanel ? "SORT AND FILTERS" : "FILTERS", TextRole.Caption, T.Caption);
            Line(f, 316, 10, (viewPanel ? 668 : 268), 22, "Enter toggle · Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            float y = 40, col = 16, width = 568;
            if (viewPanel)
            {
                // The sort, as rows on the left (D-pad between the two sides).
                Line(f, 16, y, 300, 24, "SORT BY", TextRole.Caption, T.Caption);
                for (int i = 0; i < SortWords.Length; i++)
                {
                    var w = SortWords[i];
                    var row = Ui.Box(f, 16, y + 26 + 40 * i, 360, 36);
                    Ui.Image(row, w.sort == _query.Sort ? T.RowSelected : T.RowA);
                    Line(row, 12, 0, 340, 36, w.name + (w.sort == _query.Sort ? $"  <color={T.TextDimHex}>· {OrderLower}</color>" : ""), TextRole.Small, T.Text);
                    var sort = w.sort;
                    Action act = () => { if (_query.Sort == sort) _query.Descending = !_query.Descending; else { _query.Sort = sort; _query.Descending = false; } Requery(); OpenFilters(false, true); };
                    Ui.Clickable(row, act, style: HoverStyle.Row);
                    _menuStops.Add((row, act));
                }
                col = 400;
                width = 584;
            }
            float x = col;
            void Header(string words) { if (x != col) { x = col; y += 38; } Line(f, col, y, 300, 24, words, TextRole.Caption, T.Caption); y += 26; }
            void Chip(string label, bool on, Action act)
            {
                float w = Ui.LineWidth(System.Text.RegularExpressions.Regex.Replace(label, "<.*?>", ""), Typography.Font(Face.Body), UiTheme.Size(TextRole.Small)) + 24;
                if (x + w > col + width) { x = col; y += 38; }
                var b = Ui.BoxButton(f, x, y, w, 32, label, () => { act(); Requery(); OpenFilters(false, _viewPanel); }, TextRole.Small);
                b.targetGraphic.color = on ? T.Chip : T.Button;
                b.GetComponentInChildren<Text>().supportRichText = true;
                if (on) Ui.Image(Ui.Box(f, x, y + 29, w, 3), T.Gold).raycastTarget = false;
                _menuStops.Add(((RectTransform)b.transform, () => { act(); Requery(); OpenFilters(false, _viewPanel); }));
                x += w + 6;
            }
            // RARITY: the rarities you own, rarest first, with how many copies.
            Header("RARITY");
            var owned = Collection.All.GroupBy(c => c.Rarity).OrderByDescending(g => Pricing.Unit(g.Key)).ThenByDescending(g => (int)g.Key).ToList();
            foreach (var g in owned)
            {
                var r = g.Key;
                Chip($"{CardFoil.ColoredName(r)} {g.Count()}", _fRarity.Contains(r), () => { if (!_fRarity.Remove(r)) _fRarity.Add(r); });
            }
            y += 38; x = col;
            Header("CARD TYPE");
            foreach (var t in TypeWords) { var tt = t; Chip(t, _fType.Contains(t), () => { if (!_fType.Remove(tt)) _fType.Add(tt); }); }
            y += 38; x = col;
            Header("ARCHETYPE");
            if (viewPanel)
            {
                // Pads: the archetypes you own, owned count first (up to 12).
                var mine = (_index?.ThemeChecklists ?? Array.Empty<SetChecklist>()).Where(c => c.Owned > 0).OrderByDescending(c => c.Owned).ThenBy(c => c.Set.Info.Name).Take(12).ToList();
                foreach (var c in mine) { var code = c.Archetype; Chip(c.Set.Info.Name, _query.Archetype == code, () => _query.Archetype = _query.Archetype == code ? null : code); }
                if (mine.Count == 0) { Line(f, col, y, width, 32, "You own no archetype's cards yet.", TextRole.Small, T.TextSoft); }
                y += 38; x = col;
            }
            else
            {
                _archetypeBox = Ui.Input(Ui.Box(f, col, y, 300, 36), "two letters or more…", UiTheme.Size(TextRole.Small), v => { _archetypeText = v; ArchetypeSuggestions(); });
                _archetypeBox.SetTextWithoutNotify(_archetypeText);
                _archetypeBox.onEndEdit.AddListener(v =>
                {
                    if (v != _archetypeText) _archetypeBox.SetTextWithoutNotify(_archetypeText);
                    // (An Enter that was the on-screen keyboard's Done has picked already: one pick a Done, AlbumScreen.Pad.)
                    if (EnterHeld() && !PadDoneNow && _archetypeHits.Count > 0) { PickArchetype(_archetypeHits[0]); }
                });
                // The on-screen keyboard's Done (AlbumScreen.Pad): as Enter, the first theme it suggests.
                var themeBox = _archetypeBox;
                themeBox.onSubmit.AddListener(_ =>
                {
                    if (!PadFieldDone(themeBox)) return;
                    // One match: it is the theme. Several: the cursor on the first suggestion, the d-pad picks among them.
                    if (_archetypeHits.Count == 1) PickArchetype(_archetypeHits[0]);
                    else PadToSuggestions(_archetypeList);
                });
                if (PadFieldStops) _menuStops.Add(((RectTransform)themeBox.transform, () => PadOpenField(themeBox)));
                Line(f, col + 310, y, 258, 36, "One theme at a time.", TextRole.Small, T.TextSoft);
                _archetypeList = Ui.Box(f, col, y + 38, 300, 28 * 8);
                y += 38 + 28 * Math.Min(8, Math.Max(1, ArchetypeHits().Count)) + 8;
                ArchetypeSuggestions();
            }
            Header("STATE");
            foreach (var s in StateWords) { var ss = s; Chip(s, _fState.Contains(s), () => { if (!_fState.Remove(ss)) _fState.Add(ss); }); }
            y += 38; x = col;
            Header("SET");
            _setBox = Ui.Input(Ui.Box(f, col, y, 400, 36), "Set name or code", UiTheme.Size(TextRole.Small), v => { _setText = v; SetSuggestions(); });
            _setBox.SetTextWithoutNotify(_setText);
            _setBox.onEndEdit.AddListener(v => { if (v != _setText) _setBox.SetTextWithoutNotify(_setText); });
            // The on-screen keyboard's Done (AlbumScreen.Pad): the first set it suggests, as a click on that row does.
            var setBox = _setBox;
            setBox.onSubmit.AddListener(_ =>
            {
                if (!PadFieldDone(setBox)) return;
                var hits = SetHits();
                if (hits.Count == 1) AddSetFilter(hits[0].Set.Info.Code);
                else PadToSuggestions(_setList);
            });
            if (PadFieldStops) _menuStops.Add(((RectTransform)setBox.transform, () => PadOpenField(setBox)));
            _setList = Ui.Box(f, col, y + 38, 400, 32 * 5);
            _filtersSetTop = y + 38;
            float h = Mathf.Min(760, y + 38 + 8 + 56);
            _filters.sizeDelta = new Vector2(_filters.sizeDelta.x, h);
            var clear = Ui.BoxButton(f, 16, h - 48, 130, 36, "Clear all", () => { ClearFilterState(); _searchField.SetTextWithoutNotify(""); Requery(); OpenFilters(false, _viewPanel); }, TextRole.Label);
            var done = Ui.BoxButton(f, (viewPanel ? 1000 : 600) - 146, h - 48, 130, 36, "Done", () => { CloseMenus(); BuildToolbar(); }, TextRole.Label);
            _filtersFooter = new[] { (RectTransform)clear.transform, (RectTransform)done.transform };
            SetSuggestions(); // sizes the panel to the suggestion rows it shows (none until you type)
            done.targetGraphic.color = T.Primary;
            _menuStops.Add(((RectTransform)clear.transform, () => { ClearFilterState(); _searchField.SetTextWithoutNotify(""); Requery(); OpenFilters(false, _viewPanel); }));
            _menuStops.Add(((RectTransform)done.transform, () => { CloseMenus(); BuildToolbar(); }));
            _menuCursor = reopen ? cursor : 0;
            MarkMenu();
            BuildToolbar();
            if (focusArchetype && _archetypeBox != null)
            {
                EventSystem.current?.SetSelectedGameObject(_archetypeBox.gameObject);
                _archetypeBox.ActivateInputField();
            }
        }

        private RectTransform? _archetypeList, _setList;
        private RectTransform[] _filtersFooter = Array.Empty<RectTransform>();
        private float _filtersSetTop;

        /// <summary>The filters panel ends under the set suggestions shown (no empty band above its footer).</summary>
        private void ResizeFilters(int rows)
        {
            if (_filters == null) return;
            float h = Mathf.Min(760, _filtersSetTop + 32 * rows + 8 + 56);
            _filters.sizeDelta = new Vector2(_filters.sizeDelta.x, h);
            foreach (var b in _filtersFooter) if (b != null) b.anchoredPosition = new Vector2(b.anchoredPosition.x, -(h - 48));
        }

        /// <summary>For checks: the gap between the set box's bottom and the footer's top (the panel's empty band).</summary>
        public float DebugFiltersGap => _filters == null || _filtersFooter.Length == 0 ? -1 : (-_filtersFooter[0].anchoredPosition.y) - (_filtersSetTop - 2);
        private List<SetChecklist> _archetypeHits = new List<SetChecklist>();

        /// <summary>Archetypes listed on the Themes shelf (one on sale or owned), matching two letters or more: owned first.</summary>
        private List<SetChecklist> ArchetypeHits() => ArchetypeHitsFor(_archetypeText);

        private List<SetChecklist> ArchetypeHitsFor(string typed)
        {
            var text = typed.Trim();
            if (text.Length < 2 || _index == null) return new List<SetChecklist>();
            return _index.ThemeChecklists.Where(c => c.Set.Info.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderByDescending(c => c.Owned).ThenBy(c => c.Set.Info.Name, StringComparer.OrdinalIgnoreCase).Take(8).ToList();
        }

        private void ArchetypeSuggestions()
        {
            if (_archetypeList == null) return;
            var T = UiTheme.Current;
            Clear(_archetypeList);
            _archetypeHits = ArchetypeHits();
            var stops = new List<(RectTransform rt, Action act)>();
            if (_archetypeText.Trim().Length >= 2 && _archetypeHits.Count == 0)
                Line(_archetypeList, 0, 0, 300, 28, "No archetype with 2+ cards is called that.", TextRole.Small, T.TextSoft);
            for (int i = 0; i < _archetypeHits.Count; i++)
            {
                var c = _archetypeHits[i];
                var row = Ui.Box(_archetypeList, 0, 28 * i, 300, 28);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB);
                Line(row, 8, 0, 284, 28, $"{c.Set.Info.Name}  <color={T.TextDimHex}>· {c.Owned} of {c.Total}</color>", TextRole.Caption, T.Text);
                Ui.Clickable(row, () => PickArchetype(c), style: HoverStyle.Row);
                stops.Add((row, () => PickArchetype(c)));
            }
            PadSuggestStops(_archetypeList, stops);
        }

        private void PickArchetype(SetChecklist c)
        {
            DebugArchetypePicks++;
            _archetypeText = "";
            _query.Archetype = c.Archetype;
            CloseMenus();
            Requery($"Theme: {c.Set.Info.Name}.");
        }

        private void SetSuggestions()
        {
            if (_setList == null || _index == null) return;
            var T = UiTheme.Current;
            Clear(_setList);
            var text = _setText.Trim();
            var stops = new List<(RectTransform rt, Action act)>();
            if (text.Length == 0) { PadSuggestStops(_setList, stops); ResizeFilters(0); return; }
            var hits = SetHits();
            for (int i = 0; i < hits.Count; i++)
            {
                var s = hits[i];
                var row = Ui.Box(_setList, 0, 32 * i, 400, 32);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB);
                Line(row, 8, 0, 384, 32, $"{s.Set.Info.Code} · {s.Set.Info.Name} · {s.Set.Year}", TextRole.Small, T.Text);
                var code = s.Set.Info.Code;
                Ui.Clickable(row, () => AddSetFilter(code), style: HoverStyle.Row);
                stops.Add((row, () => AddSetFilter(code)));
            }
            PadSuggestStops(_setList, stops);
            ResizeFilters(hits.Count);
        }

        /// <summary>The sets the set box suggests for its text (up to 5; none for an empty box).</summary>
        private List<SetChecklist> SetHits()
        {
            var text = _setText.Trim();
            if (text.Length == 0 || _index == null) return new List<SetChecklist>();
            return _index.Sets.Where(s => !s.Sealed || s.Owned > 0)
                .Where(s => s.Set.Info.Code.StartsWith(text, StringComparison.OrdinalIgnoreCase) || s.Set.Info.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || s.Set.Year == text)
                .Take(5).ToList();
        }

        /// <summary>A suggested set chosen: it joins the set filters, the box empties, the panel redraws.</summary>
        private void AddSetFilter(string code)
        {
            if (!_fSets.Contains(code)) _fSets.Add(code);
            _setText = "";
            Requery();
            OpenFilters(false, _viewPanel);
        }

        // ---- For checks ---------------------------------------------------------------------------------------------

        public AlbumQuery DebugQuery => _query;
        /// <summary>For checks: the Cards view's pockets as (kind, code, copy id, theme).</summary>
        public List<(string kind, uint code, int copy, string theme)> DebugPockets =>
            CurrentView.Pockets.Select(p => (p.Kind.ToString(), p.Code, p.Copy?.Id ?? 0, p.Theme)).ToList();
        public void DebugSort(AlbumSort sort, bool descending) { _query.Sort = sort; _query.Descending = descending; Requery(); }
        public void DebugEveryCopy(bool on) { if (_query.EveryCopy != on) ToggleEveryCopy(); }
        public void DebugFilter(string group, string value, bool on)
        {
            switch (group)
            {
                case "rarity": var r = (Rarity)Enum.Parse(typeof(Rarity), value); if (on) _fRarity.Add(r); else _fRarity.Remove(r); break;
                case "type": if (on) { if (!_fType.Contains(value)) _fType.Add(value); } else _fType.Remove(value); break;
                case "state": if (on) { if (!_fState.Contains(value)) _fState.Add(value); } else _fState.Remove(value); break;
                case "set": if (on) { if (!_fSets.Contains(value)) _fSets.Add(value); } else _fSets.Remove(value); break;
            }
            Requery();
        }
        public void DebugArchetype(ushort? code) { _query.Archetype = code; Requery(); }
        public void DebugClearFilters() => ClearFilters();
        public void DebugSearch(string text) { _searchField.text = text; _pendingSearch = text; ApplySearch(); }
        /// <summary>For checks: the tag chips on the toolbar, as shown ("#slab ×"), left to right.</summary>
        public List<string> DebugTagChips => _toolbarDyn.GetComponentsInChildren<Button>().Where(b => b.name == "TagChip").Select(b => b.GetComponentInChildren<Text>().text).ToList();
        /// <summary>For checks: a tag chip's ×, as a click on it does.</summary>
        public void DebugRemoveTagChip(int i) { var b = _toolbarDyn.GetComponentsInChildren<Button>().Where(x => x.name == "TagChip").ElementAtOrDefault(i); b?.onClick.Invoke(); }
        public string DebugSearchText => _searchField.text;
        public string DebugSearchPlaceholder => ((Text)_searchField.placeholder).text;
        /// <summary>For checks: Enter in the search box, as typing's Enter does (#missing CODE jumps).</summary>
        public void DebugSearchEnter() { ApplySearch(); if (_parse.MissingSet.Length > 0) OpenMissing(_parse.MissingSet); else MoveCursor(0, animate: false); }
        public AlbumSearchParse DebugParse => _parse;
        /// <summary>For checks: as a relaunch leaves it: v1's view in memory, nothing read from a save yet.</summary>
        public void DebugForgetView()
        {
            _query = new AlbumQuery();
            _grid = false;
            _themesShelf = _spreadsShelf = false;
            _setSort = _themeSort = 0;
            _savedShelf = 0;
            _viewOf = null;
        }
        /// <summary>For checks: the remembered view as the Album holds it now (sort, order, grid, every copy, shelf, set sort, theme sort).</summary>
        public (AlbumSort sort, bool desc, bool grid, bool every, int shelf, int setSort, int themeSort) DebugView => (_query.Sort, _query.Descending, _grid, _query.EveryCopy, ShelfKind, _setSort, _themeSort);
        public bool DebugMenuOpen => MenuOpen;
        public string DebugFiltersText => _filters == null ? "" : string.Join("\n", _filters.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
        public void DebugTypeArchetype(string text) { if (_archetypeBox != null) _archetypeBox.text = text; }
        public List<string> DebugArchetypeHits => _archetypeHits.Select(c => c.Set.Info.Name).ToList();
    }
}
