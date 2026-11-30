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
    /// The Sets tab (ALBUM-UI section 5, 12.8): two shelves of spines, the shop's sets (leather; sealed ones last, contents
    /// hidden) and the themes (cloth; only themes with a card on sale or owned are named). A spine opens its checklist in the
    /// book: owned pockets (this set's printing on show when you have it, Gus's framed card framed), ghosts for missing cards
    /// (number, name, rarity, where to get it: never card text) and sealed pockets (nothing but a number). A set the shop
    /// completed (<see cref="Profile.SetsDone"/>) gets Gus's COMPLETE stamp, landing once with <c>burst</c>.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private RectTransform _shelfRoot = null!;
        private bool _themesShelf;
        private int _shelfPage, _shelfCursor, _setSort, _themeSort;
        private bool _setsIncomplete, _setsStarted, _themesIncomplete, _themesStarted = true;
        private SetChecklist? _openSet;
        /// <summary>A set open: 0 all pockets, 1 missing only, 2 owned only.</summary>
        private int _checkFilter;
        private readonly List<(RectTransform rt, SetChecklist list)> _spines = new List<(RectTransform, SetChecklist)>();
        private RectTransform? _shelfMark;
        private Text? _shelfPageText;

        private static readonly string[] SetSorts = { "Release", "Closest to complete", "Most complete", "Name" };
        private static readonly string[] ThemeSorts = { "Name", "Closest to complete", "Most complete", "Size" };
        private string ShelfSortName => _themesShelf ? ThemeSorts[_themeSort] : SetSorts[_setSort];
        private bool ShelfIncomplete { get => _themesShelf ? _themesIncomplete : _setsIncomplete; set { if (_themesShelf) _themesIncomplete = value; else _setsIncomplete = value; } }
        private bool ShelfStarted { get => _themesShelf ? _themesStarted : _setsStarted; set { if (_themesShelf) _themesStarted = value; else _setsStarted = value; } }

        private void NextShelfSort(int delta)
        {
            if (_themesShelf) _themeSort = (_themeSort + delta + ThemeSorts.Length) % ThemeSorts.Length;
            else _setSort = (_setSort + delta + SetSorts.Length) % SetSorts.Length;
            _shelfPage = 0;
            _shelfCursor = 0;
            Note($"Sorted by {ShelfSortName.ToLowerInvariant()}.");
            Redraw();
        }

        private void SwitchShelf(bool themes) => SwitchShelfTo(themes ? 1 : 0);

        /// <summary>The shelf's spines in order: filtered by the search and the chips, sorted, sealed sets always last.</summary>
        private List<SetChecklist> ShelfList()
        {
            if (_index == null) return new List<SetChecklist>();
            var text = _shelfText;
            bool Match(SetChecklist c) => text.Length == 0 || c.Set.Info.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
                || (!_themesShelf && (c.Set.Info.Code.StartsWith(text, StringComparison.OrdinalIgnoreCase) || c.Set.Year == text));
            var lists = (_themesShelf ? _index.ThemeChecklists : _index.Sets).Where(Match)
                .Where(c => !ShelfIncomplete || c.Owned < c.Total).Where(c => !ShelfStarted || c.Owned > 0).ToList();
            float Pct(SetChecklist c) => c.Total == 0 ? 0 : (float)c.Owned / c.Total;
            IEnumerable<SetChecklist> open = lists.Where(c => !c.Sealed), shut = lists.Where(c => c.Sealed);
            int sort = _themesShelf ? _themeSort : _setSort;
            if (_themesShelf)
                open = sort switch
                {
                    1 => open.OrderBy(c => c.Owned >= c.Total ? 1 : 0).ThenBy(c => c.Total - c.Owned).ThenBy(c => c.Set.Info.Name),
                    2 => open.OrderByDescending(Pct).ThenBy(c => c.Set.Info.Name),
                    3 => open.OrderByDescending(c => c.Total).ThenBy(c => c.Set.Info.Name),
                    _ => open,
                };
            else
                open = sort switch
                {
                    1 => open.OrderBy(c => c.Owned >= c.Total ? 1 : 0).ThenBy(c => c.Total - c.Owned).ThenBy(c => c.Set.Info.Date),
                    2 => open.OrderByDescending(Pct).ThenBy(c => c.Set.Info.Date),
                    3 => open.OrderBy(c => c.Set.Info.Name, StringComparer.OrdinalIgnoreCase),
                    _ => open,
                };
            return open.Concat(shut).ToList();
        }

        private void DrawShelf()
        {
            var T = UiTheme.Current;
            Clear(_shelfRoot);
            _spines.Clear();
            _shelfMark = null;
            // The third shelf (JAK-44): the themed spreads (AlbumScreen.Spreads).
            if (_spreadsShelf && SpreadsOn) { DrawSpreadShelf(); return; }
            _spreadsShelf = false;
            var list = ShelfList();
            int pages = Math.Max(1, (list.Count + 21) / 22);
            _shelfPage = Mathf.Clamp(_shelfPage, 0, pages - 1);
            _shelfCursor = Mathf.Clamp(_shelfCursor, 0, Math.Max(0, list.Count - 1));
            if (list.Count > 0 && _shelfCursor / 22 != _shelfPage) _shelfCursor = _shelfPage * 22;
            if (list.Count == 0)
            {
                bool incomplete = ShelfIncomplete && _shelfText.Length == 0;
                Ui.Text(Ui.Box(_shelfRoot, 0, 300, 1840, 30), incomplete ? (_themesShelf ? "Every theme listed is complete." : "Every set on sale is complete.") : (_themesShelf ? "No themes match." : "No sets match."),
                    TextRole.Body, incomplete ? T.Good : T.TextSoft);
                if (!incomplete) Ui.BoxButton(_shelfRoot, 850, 340, 140, 40, "Clear search", () => { _shelfText = ""; _shelfSearch.SetTextWithoutNotify(""); DrawShelf(); }, TextRole.Label);
            }
            for (int i = 0; i < 22; i++)
            {
                int at = _shelfPage * 22 + i;
                if (at >= list.Count) break;
                var c = list[at];
                var spine = Ui.Box(_shelfRoot, i < 11 ? 0 : 940, (i % 11) * 66, 900, 60);
                spine.name = c.Sealed ? "SealedSpine" : c.Archetype != 0 ? "ThemeSpine" : "Spine";
                if (c.Archetype != 0) ThemeSpine(spine, c);
                else if (c.Sealed) SealedSpine(spine, c);
                else SetSpine(spine, c);
                int index = at;
                Ui.Clickable(spine, () => { _shelfCursor = index; OpenSpine(c); }, style: HoverStyle.Tile);
                _spines.Add((spine, c));
            }
            var row = Ui.Box(_shelfRoot, 0, 734, 1840, 28);
            var prev = Ui.BoxButton(row, 0, 0, 56, 28, "<", () => ShelfTurn(-1), TextRole.Label);
            prev.interactable = _shelfPage > 0;
            var next = Ui.BoxButton(row, 1784, 0, 56, 28, ">", () => ShelfTurn(1), TextRole.Label);
            next.interactable = _shelfPage < pages - 1;
            _pageText.text = $"Shelf {_shelfPage + 1} of {pages}";
            // The summary: sets complete, or themes.
            if (_themesShelf)
            {
                var all = _index?.ThemeChecklists ?? Array.Empty<SetChecklist>();
                int hidden = HiddenThemes();
                _summary.text = $"Themes complete: {all.Count(t => t.Complete)} of {all.Count}" + (hidden > 0 ? $" · {hidden} more arrive with later sets" : "");
            }
            else
            {
                var sets = _index?.Sets ?? Array.Empty<SetChecklist>();
                _summary.text = $"Sets complete: {_index?.Stats.SetsComplete ?? 0} of {sets.Count(s => !s.Sealed)} on sale · {sets.Count(s => s.Sealed)} sealed";
            }
            Ui.OneLine(_summary, UiTheme.Floor);
            MarkShelf();
        }

        /// <summary>Archetypes (2+ cards) the Themes shelf doesn't name yet: nothing of them on sale, none owned (Part E's count).</summary>
        private int HiddenThemes() => _index?.HiddenThemeCount ?? 0;

        private void ShelfTurn(int delta)
        {
            var list = ShelfList();
            int pages = Math.Max(1, (list.Count + 21) / 22);
            int to = Mathf.Clamp(_shelfPage + delta, 0, pages - 1);
            if (to == _shelfPage) return;
            int slot = _shelfCursor % 22;
            _shelfPage = to;
            _shelfCursor = Math.Min(to * 22 + slot, list.Count - 1);
            Flip();
            DrawShelf();
        }

        private void MarkShelf()
        {
            int i = _shelfCursor - _shelfPage * 22;
            if (i < 0 || i >= _spines.Count) { if (_shelfMark != null) _shelfMark.gameObject.SetActive(false); return; }
            ArrowNav.Mark(ref _shelfMark, _shelfRoot, _spines[i].rt, 2);
        }

        private Color SpineColor(SetChecklist c)
        {
            int year = int.TryParse(c.Set.Year, out var y) ? y : 2002;
            return AlbumLook.Spines[Math.Abs((year - 2002) / 2) % AlbumLook.Spines.Length];
        }

        private void SetSpine(RectTransform spine, SetChecklist c)
        {
            var T = UiTheme.Current;
            Ui.Image(spine, SpineColor(c));
            Ui.Image(Ui.Box(spine, 0, 0, 900, 1), T.Text.WithAlpha(0.08f)).raycastTarget = false;
            Ui.Image(Ui.Box(spine, 0, 0, 4, 60), T.Brass.WithAlpha(0.5f)).raycastTarget = false;
            Ui.Image(Ui.Box(spine, 896, 0, 4, 60), T.Brass.WithAlpha(0.5f)).raycastTarget = false;
            var plaque = Ui.Box(spine, 14, 10, 96, 40);
            Ui.Image(plaque, T.Well).raycastTarget = false;
            Stitch(plaque, 96, 40, T.LibraryGold, 0);
            var code = Line(plaque, 2, 0, 92, 40, c.Set.Info.Code, TextRole.Subhead, T.LibraryGold, TextAnchor.MiddleCenter, strong: true);
            code.font = Typography.Font(Face.Condensed);
            Typography.Strong(code);
            Line(spine, 124, 6, 460, 28, $"{c.Set.Info.Name}<size={UiTheme.Size(TextRole.Small)}><color={T.Tag(T.TextMuted)}>  {c.Set.Year}</color></size>", TextRole.Body, T.Text);
            bool everyDone = c.EveryRarityTotal > 0 && c.EveryRarityOwned >= c.EveryRarityTotal;
            if (everyDone)
            {
                var chip = Ui.Box(spine, 124, 36, 104, 20);
                Ui.Image(chip, T.GoldWash).raycastTarget = false;
                Typography.Strong(Line(chip, 0, 0, 104, 20, "EVERY RARITY", TextRole.Caption, T.GoldSoft, TextAnchor.MiddleCenter));
            }
            else Line(spine, 124, 34, 460, 22, $"Every rarity {c.EveryRarityOwned} of {c.EveryRarityTotal}", TextRole.Caption, T.TextMuted);
            // The count is always CardUnlocks.Progress (the shop row's); only the stamp reads SetsDone (a set once completed keeps it).
            bool done = Profile.SetsDone.ContainsKey(c.Set.Info.Code), full = c.Total > 0 && c.Owned >= c.Total;
            Typography.Counter(Line(spine, 596, 6, 200, 24, full ? $"<color={T.GoodHex}>{c.Owned} of {c.Total} ✓</color>" : $"{c.Owned} of {c.Total}", TextRole.Small, T.Text, TextAnchor.MiddleRight));
            Bar(spine, 596, 38, 200, c.Total == 0 ? 0 : (float)c.Owned / c.Total);
            if (done)
            {
                if (Profile.Seen.Contains(StampKey(c.Set.Info.Code))) Stamp(spine, 808, 8, 84, 44, false);
                else
                {
                    var fresh = Ui.Box(spine, 825, 19, 50, 22);
                    fresh.name = "Fresh";
                    Ui.Image(fresh, AlbumLook.NewTag).raycastTarget = false;
                    Typography.Strong(Line(fresh, 0, 0, 50, 22, "NEW", TextRole.Caption, T.Text, TextAnchor.MiddleCenter));
                }
            }
        }

        private void SealedSpine(RectTransform spine, SetChecklist c)
        {
            var T = UiTheme.Current;
            Ui.Image(spine, T.Locked);
            var plaque = Ui.Box(spine, 14, 10, 96, 40);
            Ui.Image(plaque, T.Well).raycastTarget = false;
            Stitch(plaque, 96, 40, T.TextDim, 0);
            var code = Line(plaque, 2, 0, 92, 40, c.Set.Info.Code, TextRole.Subhead, T.TextMuted, TextAnchor.MiddleCenter, strong: true);
            code.font = Typography.Font(Face.Condensed);
            Typography.Strong(code);
            Line(spine, 124, 6, 460, 28, $"{c.Set.Info.Name}  {c.Set.Year}", TextRole.Body, T.TextMuted);
            Line(spine, 124, 34, 460, 22, c.Owned > 0 ? $"You have {c.Owned} from it · the rest is sealed" : $"{c.Total} cards · contents sealed", TextRole.Caption, T.TextQuiet);
            var band = Ui.Box(spine, 596, 0, 200, 60);
            band.name = "SealBand";
            Ui.Image(band, T.Quote.WithAlpha(0.85f)).raycastTarget = false;
            Typography.Strong(Line(band, 4, 0, 192, 60, c.SealedNote, TextRole.Caption, T.OnAccent, TextAnchor.MiddleCenter));
        }

        private void ThemeSpine(RectTransform spine, SetChecklist c)
        {
            var T = UiTheme.Current;
            Ui.Image(spine, AlbumLook.Cloth);
            Ui.Image(Ui.Box(spine, 0, 0, 900, 1), T.Text.WithAlpha(0.08f)).raycastTarget = false;
            Ui.Image(Ui.Box(spine, 6, 0, 2, 60), T.Brass.WithAlpha(0.4f)).raycastTarget = false;
            Ui.Image(Ui.Box(spine, 892, 0, 2, 60), T.Brass.WithAlpha(0.4f)).raycastTarget = false;
            var label = Ui.Box(spine, 14, 10, 96, 40);
            Ui.Image(label, T.Quote).raycastTarget = false;
            Line(label, 2, 0, 92, 40, $"{c.Total}", TextRole.Subhead, T.OnAccent, TextAnchor.MiddleCenter, strong: true);
            Line(spine, 124, 6, 460, 28, c.Set.Info.Name, TextRole.Body, T.Text);
            int sealedN = c.Slots.Count(s => s.Sealed);
            Line(spine, 124, 34, 460, 22, $"{c.Total} cards · you have {c.Owned}" + (sealedN > 0 ? $" · {sealedN} not in the shop yet" : ""), TextRole.Caption, T.TextMuted);
            Typography.Counter(Line(spine, 596, 6, 200, 24, c.Complete ? $"<color={T.GoodHex}>{c.Total} of {c.Total} ✓</color>" : $"{c.Owned} of {c.Total}", TextRole.Small, T.Text, TextAnchor.MiddleRight));
            Bar(spine, 596, 38, 200, c.Total == 0 ? 0 : (float)c.Owned / c.Total);
            if (c.Complete) Stamp(spine, 808, 8, 84, 44, false);
        }

        private static void Bar(RectTransform parent, float x, float y, float w, float frac)
        {
            var T = UiTheme.Current;
            var bar = Ui.Box(parent, x, y, w, 8);
            Ui.Image(bar, T.Well).raycastTarget = false;
            Ui.Image(Ui.Box(bar, 0, 0, w * Mathf.Clamp01(frac), 8), frac >= 1 ? T.Good : T.Meter).raycastTarget = false;
        }

        /// <summary>Gus's ink stamp: a 2 px outline and COMPLETE, red at 0.85, turned -8°.</summary>
        private static RectTransform Stamp(RectTransform parent, float x, float y, float w, float h, bool big)
        {
            var T = UiTheme.Current;
            var holder = Ui.Box(parent, x, y, w, h);
            var stamp = Ui.Rect("Stamp", holder);
            stamp.anchorMin = stamp.anchorMax = stamp.pivot = new Vector2(0.5f, 0.5f);
            stamp.sizeDelta = new Vector2(w, h);
            stamp.localRotation = Quaternion.Euler(0, 0, 8);
            var ink = T.BadStrong.WithAlpha(0.85f);
            Stitch(stamp, w, h, ink, 0);
            Stitch(stamp, w, h, ink, 1);
            var t = Ui.Text(Ui.Stretched("Ink", stamp, Vector2.zero, Vector2.one), "COMPLETE", big ? TextRole.Label : TextRole.Caption, ink);
            Typography.Strong(t);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return stamp;
        }

        // ---- A set open -----------------------------------------------------------------------------------------------

        private void OpenSpine(SetChecklist c)
        {
            ClearStatus();
            if (c.Sealed && c.Owned == 0)
            {
                var note = c.SealedNote;
                Say("Gus", note.StartsWith("ARRIVES AT LEVEL") ? $"Sealed till you reach level {note.Substring("ARRIVES AT LEVEL ".Length)}." : $"Sealed till the shop gets to {c.Set.Year}. No peeking.");
                return;
            }
            OpenChecklist(c);
        }

        private void OpenChecklist(SetChecklist c)
        {
            FinishTurn();
            ClearStatus();
            _tab = Tab.Sets;
            _focus = Focus.Pages;
            _related = null;
            _openSpread = null;
            _spreadsShelf = false;
            _openSet = c;
            _checkFilter = 0;
            SetChecklistView(c, keepCursor: false);
            // A completed set's stamp lands the first time it opens here.
            if (c.Archetype == 0 && Profile.SetsDone.TryGetValue(c.Set.Info.Code, out var framed) && Profile.Seen.Add(StampKey(c.Set.Info.Code)))
            {
                _stampFor = c.Set.Info.Code;
                _stampStart = Time.unscaledTime;
                _stampBurst = false;
                DebugStampLandings++;
                _state.Save();
                Say("Gus", $"That's the whole set. I framed {NameOf(framed)} for you.");
            }
            ShowTab(Tab.Sets);
        }

        private void CloseSet()
        {
            FinishTurn();
            _openSet = null;
            _focus = Focus.Pages;
            _related = null;
            ShowTab(Tab.Sets);
        }

        private void SetCheckFilter(int filter)
        {
            if (_openSpread != null)
            {
                _checkFilter = filter;
                SpreadView(keepCursor: true);
                Redraw();
                return;
            }
            if (_openSet == null) return;
            var keep = CursorPocket?.Code ?? 0;
            _checkFilter = filter;
            SetChecklistView(_openSet, keepCursor: false);
            int at = _setView.Pockets.FindIndex(p => p.Code == keep && keep != 0);
            if (at >= 0) _setView.Cursor = at;
            Redraw();
        }

        /// <summary>A checklist's pockets, in its order (set number; a theme's by first printing), by the All / Missing / Owned chips.</summary>
        private void SetChecklistView(SetChecklist c, bool keepCursor)
        {
            var keep = keepCursor ? CursorPocketOf(_setView)?.Code ?? 0 : 0;
            _openSet = c;
            var pockets = new List<Pocket>();
            string prefix = c.Set.Info.Code;
            uint framed = c.Archetype == 0 && Profile.SetsDone.TryGetValue(prefix, out var f) ? f : 0;
            foreach (var slot in c.Slots)
            {
                if (_checkFilter == 1 && slot.Owned) continue;
                if (_checkFilter == 2 && !slot.Owned) continue;
                var p = new Pocket { Slot = slot, List = c, Code = slot.Code };
                if (slot.Owned)
                {
                    p.Kind = PocketKind.Card;
                    _entryByCode.TryGetValue(slot.Code, out var e);
                    p.Entry = e;
                    // This set's printing on show when you have one (the most valuable of them), else the best copy.
                    var mine = Collection.CopiesOf(slot.Code);
                    p.Copy = c.Archetype == 0
                        ? mine.Where(x => x.Set.Length > 0 && string.Equals(PrintingIndex.SetPrefix(x.Set), prefix, StringComparison.OrdinalIgnoreCase)).OrderByDescending(Collection.Value).FirstOrDefault() ?? e?.Face ?? mine[0]
                        : e?.Face ?? mine[0];
                    p.Framed = framed != 0 && framed == slot.Code;
                    p.RaritiesHave = slot.OwnedRarities.Count;
                    p.RaritiesAll = c.Archetype == 0 ? slot.Rarities.Count : 0;
                }
                else p.Kind = slot.Sealed ? PocketKind.Sealed : PocketKind.Ghost;
                pockets.Add(p);
            }
            _setView.Pockets = pockets;
            int at = keep != 0 ? pockets.FindIndex(p => p.Code == keep) : -1;
            // Opening a set lands on its first missing pocket (first pocket when none is missing).
            if (at < 0) at = Math.Max(0, pockets.FindIndex(p => p.Kind == PocketKind.Ghost));
            _setView.Cursor = at;
        }

        private static Pocket? CursorPocketOf(View v) => v.Cursor >= 0 && v.Cursor < v.Pockets.Count ? v.Pockets[v.Cursor] : null;

        private string ChecklistSummary(SetChecklist c)
        {
            var T = UiTheme.Current;
            if (c.Archetype != 0)
            {
                int sealedN = c.Slots.Count(s => s.Sealed);
                return $"{c.Set.Info.Name} · {c.Owned} of {c.Total}" + (sealedN > 0 ? $" · {sealedN} not in the shop yet" : "") + (c.Owned < c.Total ? $" · {c.Total - c.Owned} to go" : "");
            }
            return $"{c.Set.Info.Name} · {c.Set.Year} · {c.Owned} of {c.Total} · Every rarity {c.EveryRarityOwned} of {c.EveryRarityTotal}" + (c.Owned < c.Total ? $" · {c.Total - c.Owned} to go" : "");
        }

        /// <summary>The checklist's header at the top of the panel (5.3): name, meta, Every rarity, the count, the bar, the stamp.</summary>
        private void SetHeader(SetChecklist c)
        {
            var T = UiTheme.Current;
            var head = Ui.Box(_panel, 0, 0, 780, 96);
            Ui.Image(head, T.PanelDeep).raycastTarget = false;
            Line(head, 20, 10, 520, 34, c.Set.Info.Name, TextRole.Heading, T.Text);
            if (c.Archetype != 0)
            {
                // The theme's first printing year: the earliest of its visible cards' first printings (Part E's FirstPrinting).
                var first = c.Slots.Where(sl => !sl.Sealed && sl.Code != 0).Select(sl => _index?.FirstPrinting(sl.Code)?.year ?? "").Where(y => y.Length > 0).DefaultIfEmpty("").Min();
                Line(head, 20, 46, 520, 22, $"Theme · {c.Total} cards" + (first.Length > 0 ? $" · first printed {first}" : ""), TextRole.Small, T.TextMuted);
            }
            else
            {
                Line(head, 20, 46, 520, 22, $"{c.Set.Info.Code} · {c.Set.Year} · {c.Total} cards", TextRole.Small, T.TextMuted);
                bool everyDone = c.EveryRarityTotal > 0 && c.EveryRarityOwned >= c.EveryRarityTotal;
                var every = Line(head, 20, 70, 520, 20, everyDone ? "EVERY RARITY" : $"Every rarity {c.EveryRarityOwned} of {c.EveryRarityTotal}", TextRole.Caption, everyDone ? T.GoldSoft : T.TextMuted);
                every.raycastTarget = true;
                var tip = every.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Every rarity";
                tip.Body = "Every rarity counts copies printed in this set. A copy with no recorded printing counts for the set, not for this.";
            }
            bool done = c.Archetype == 0 ? Profile.SetsDone.ContainsKey(c.Set.Info.Code) : c.Complete;
            Typography.Counter(Line(head, 540, 10, 220, 30, $"{c.Owned} of {c.Total}", TextRole.Subhead, c.Total > 0 && c.Owned >= c.Total ? T.Good : T.Text, TextAnchor.MiddleRight));
            Bar(head, 540, 46, 220, c.Total == 0 ? 0 : (float)c.Owned / c.Total);
            if (done)
            {
                var stamp = Stamp(head, 560, 56, 200, 36, true);
                stamp.name = "HeaderStamp";
                if (_stampFor == c.Set.Info.Code && c.Archetype == 0) { _stampAnim = stamp; AnimateStamp(); }
            }
        }

        // ---- The stamp landing ----------------------------------------------------------------------------------------

        private string? _stampFor;
        private float _stampStart;
        private bool _stampBurst;
        private RectTransform? _stampAnim;
        /// <summary>For checks: how many stamp landings played (each set's once).</summary>
        public int DebugStampLandings { get; private set; }

        /// <summary>Scale 1.6 → 1 and alpha 0 → 0.85 over 0.18 s, then a 2 px shake for 0.08 s; burst at landing. Reduced motion: landed.</summary>
        private void AnimateStamp()
        {
            if (_stampAnim == null || _stampFor == null) return;
            float t = FxSettings.ReducedMotion ? 1 : (Time.unscaledTime - _stampStart);
            var group = _stampAnim.GetComponent<CanvasGroup>() ?? _stampAnim.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            if (t < 0.18f)
            {
                float k = 1 - (1 - t / 0.18f) * (1 - t / 0.18f);
                _stampAnim.localScale = Vector3.one * Mathf.Lerp(1.6f, 1, k);
                group.alpha = k;
                return;
            }
            if (!_stampBurst) { _stampBurst = true; Sounds.Play("burst"); }
            _stampAnim.localScale = Vector3.one;
            group.alpha = 1;
            if (t < 0.26f) _stampAnim.anchoredPosition = new Vector2(Mathf.Sin(t * 400) * 2, 0);
            else
            {
                _stampAnim.anchoredPosition = Vector2.zero;
                _stampFor = null;
                _stampAnim = null;
            }
        }

        // ---- Entry points -------------------------------------------------------------------------------------------

        /// <summary>The shop's links: the Sets tab with that set's checklist open at its first missing pocket.</summary>
        private void OpenSetFromShop(PackSet set)
        {
            var c = _index?.Sets.FirstOrDefault(s => s.Set.Info.Code == set.Info.Code);
            _themesShelf = false;
            _spreadsShelf = false;
            _openSpread = null;
            _openSet = null;
            if (c == null || (c.Sealed && c.Owned == 0))
            {
                // A sealed set you own nothing from stays shut (the shelf's rule), with Gus's sealed note.
                _tab = Tab.Sets;
                ShowTab(Tab.Sets);
                if (c != null) OpenSpine(c);
                return;
            }
            OpenChecklist(c);
        }

        private void OpenThemeChecklist(ushort archetype)
        {
            var c = _index?.ThemeChecklists.FirstOrDefault(t => t.Archetype == archetype);
            if (c == null) return;
            CloseMenus();
            _themesShelf = true;
            OpenChecklist(c);
        }

        // ---- For checks ---------------------------------------------------------------------------------------------

        public SetChecklist? DebugOpenSet => _openSet;
        public void DebugOpenChecklist(SetChecklist c) => OpenChecklist(c);
        public void DebugOpenSpine(SetChecklist c) => OpenSpine(c);
        public void DebugCloseSet() => CloseSet();
        public void DebugShelf(bool themes) { if (_tab != Tab.Sets) ShowTab(Tab.Sets); if (_openSet != null) CloseSet(); if (_openSpread != null) CloseSpread(); SwitchShelf(themes); }
        public void DebugCheckFilter(int filter) => SetCheckFilter(filter);
        public int DebugCheckFilterValue => _checkFilter;
        /// <summary>For checks: each spine shown, its words (no markup) and kind.</summary>
        public List<(string kind, string words)> DebugSpines => _spines.Select(s => (s.rt.name, string.Join(" | ", s.rt.GetComponentsInChildren<Text>()
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0)))).ToList();
        public List<SetChecklist> DebugShelfList => ShelfList();
        public void DebugShelfFilters(bool incomplete, bool started) { ShelfIncomplete = incomplete; ShelfStarted = started; Redraw(); }
        public bool DebugHeaderStamp => _panel.GetComponentsInChildren<RectTransform>().Any(r => r.name == "HeaderStamp");
    }
}
