using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The ban list menu (docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md, JAK-35; layout and words in EDITOR-BUNDLE-UI-2026-11-28.md
    /// section 1): the "Ban list: …" label is a select box; a click or L opens a scrolling list of every list, grouped and
    /// newest first (No limits, this event's list, the latest lists, classic formats, TCG history). The box sits on the context
    /// row under the bar (EDITOR-REDESIGN-SPEC-2026-12-11.md 3.2); the &lt; &gt; arrows that stepped through the menu's order
    /// are gone (owner decision 1): <see cref="CycleBanlist"/> stays for the checks. A list picked by hand in free play is a change to save (the Save dot) when it differs from the
    /// list the deck opened under; programmatic picks (an opening's list, a deck's own note) never are.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The list the deck in the editor opened (or was last saved) under: a hand pick of another one is a change (free play).</summary>
        private string _openedList = "";

        /// <summary>A row of the menu: a group header (<see cref="List"/> -1) or a list (its index in <see cref="_banlists"/>).</summary>
        private readonly struct BanRow
        {
            public readonly string Header;
            public readonly int List;
            public readonly string Second;
            public BanRow(string header, int list, string second) { Header = header; List = list; Second = second; }
            public bool IsList => List >= 0;
        }

        private RectTransform? _banMenu, _banMenuContent, _banMenuViewport, _banMenuMark;
        private ScrollRect? _banMenuScroll;
        private readonly List<(BanRow row, RectTransform rt)> _banMenuRows = new List<(BanRow, RectTransform)>();
        /// <summary>The keyboard cursor: an index into <see cref="_banMenuRows"/> (always a list row).</summary>
        private int _banCursor, _banMenuFrame = -10;
        private Text _banGlyph = null!;
        private Outline _banOutline = null!;

        // ---- The order ------------------------------------------------------------------------------------------------------

        private static readonly Regex HistoryName = new Regex(@"^TCG [A-Za-z]+ \d{4}$");
        private static readonly Regex GoatWord = new Regex(@"(?<![A-Za-z0-9])goat(?![A-Za-z0-9])", RegexOptions.IgnoreCase);

        private static bool HasWord(string name, string word) => Regex.IsMatch(name, @"(?<![A-Za-z0-9])" + word + "(?![A-Za-z0-9])", RegexOptions.IgnoreCase);

        /// <summary>"Oct 2026" for "2026-10" (the menu's narrow second column).</summary>
        private static string ShortMonth(string date)
        {
            var full = DeckRules.MonthYear(date);
            var parts = full.Split(' ');
            return parts.Length == 2 && parts[0].Length > 3 ? $"{parts[0].Substring(0, 3)} {parts[1]}" : full;
        }

        /// <summary>
        /// The current list's twin (EDITOR-REDESIGN-SPEC 4.13): a TCG HISTORY list still in play (no format end) with the same
        /// month as a LATEST LISTS TCG list is that list under its history name ("TCG October 2026" and "2026.10 TCG"). The menu
        /// shows one of each pair: the LATEST one, unless the history twin is the list in use (then that one). The hidden row's
        /// list stays in <see cref="_banlists"/> (risk 10): a deck's "#banlist TCG October 2026" note still loads. (ban:twins, a
        /// check's mutant: both rows.)
        /// </summary>
        private HashSet<int> HiddenTwins()
        {
            var hidden = new HashSet<int>();
            if (Mutant("ban:twins")) return hidden;
            bool Classic(int i) => GoatWord.IsMatch(_banlists[i].Name);
            bool History(int i) => HistoryName.IsMatch(_banlists[i].Name);
            for (int h = 0; h < _banlists.Count; h++)
            {
                if (!History(h) || _banlists[h].Date.Length == 0 || _formatOnly.Contains(_banlists[h].Name)) continue;
                if (DeckRules.FormatEnd(_banlists[h], _banlists).Length > 0) continue;
                for (int l = 0; l < _banlists.Count; l++)
                {
                    if (l == h || Classic(l) || History(l) || _formatOnly.Contains(_banlists[l].Name) || !HasWord(_banlists[l].Name, "TCG")) continue;
                    if (_banlists[l].Date != _banlists[h].Date) continue;
                    hidden.Add(_banIndex == h ? l : h);
                    break;
                }
            }
            return hidden;
        }

        /// <summary>The menu's rows, top to bottom (EDITOR-BUNDLE-UI 1.2's table): headers and lists, each list once (a twin once, 4.13).</summary>
        private List<BanRow> BanMenuRows()
        {
            var rows = new List<BanRow>();
            var placed = HiddenTwins(); // (placed already: never listed)
            int none = _banlists.FindIndex(b => b.Name == Banlist.None.Name);
            if (none < 0) none = 0;
            rows.Add(new BanRow("", none, "size and copies only"));
            placed.Add(none);
            void Group(string header, IEnumerable<int> lists, System.Func<int, string> second)
            {
                var these = lists.Where(i => !placed.Contains(i)).ToList();
                if (these.Count == 0) return;
                rows.Add(new BanRow(header, -1, ""));
                foreach (var i in these) { rows.Add(new BanRow("", i, second(i))); placed.Add(i); }
            }
            var all = Enumerable.Range(0, _banlists.Count).ToList();
            Group("THIS EVENT", all.Where(i => _formatOnly.Contains(_banlists[i].Name)),
                i => _format?.List?.Name == _banlists[i].Name && _format.Pool.Length > 0 ? $"cards out by {_format.Pool}" : "");
            bool Classic(int i) => GoatWord.IsMatch(_banlists[i].Name);
            bool History(int i) => HistoryName.IsMatch(_banlists[i].Name);
            Group("LATEST LISTS", all.Where(i => !Classic(i) && !History(i)), i =>
            {
                var name = _banlists[i].Name;
                if (HasWord(name, "TCG")) return "in play now";
                if (HasWord(name, "OCG")) return "Japan and Asia";
                if (HasWord(name, "Traditional")) return "no bans, only limits";
                if (HasWord(name, "Worlds")) return "World Championship";
                var date = _banlists[i].Date;
                return date.Length > 0 ? ShortMonth(date) : "";
            });
            Group("CLASSIC FORMATS", all.Where(Classic), i =>
            {
                var date = _banlists[i].Date;
                return date.Length >= 4 ? $"fan format, {date.Substring(0, 4)}" : "fan format";
            });
            Group("TCG HISTORY", all.Where(History).OrderByDescending(i => _banlists[i].Date, System.StringComparer.Ordinal)
                .ThenBy(i => _banlists[i].Name, System.StringComparer.Ordinal), i =>
            {
                var end = DeckRules.FormatEnd(_banlists[i], _banlists);
                return end.Length == 0 ? "in play now" : $"until {ShortMonth(end)}";
            });
            return rows;
        }

        /// <summary>The lists in the menu's order (the arrows step through it).</summary>
        private List<int> MenuOrder() => BanMenuRows().Where(r => r.IsList).Select(r => r.List).ToList();

        /// <summary>The arrows: the next row down (&gt;) or up (&lt;) in the menu's order, wrapping at the ends.</summary>
        private void CycleBanlist(int delta)
        {
            var order = MenuOrder();
            if (order.Count == 0) return;
            int at = order.IndexOf(_banIndex);
            int next = at < 0 ? (delta > 0 ? 0 : order.Count - 1) : ((at + delta) % order.Count + order.Count) % order.Count;
            SetBanlist(order[next]);
        }

        /// <summary>
        /// A list picked by hand (the arrows, the menu, the checks): the label, the problems, the search's Limit filter and the
        /// text note follow it. In free play it is a change to save when it differs from the list the deck opened under (no
        /// false clean: picking that one back leaves the dot as it was).
        /// </summary>
        private void SetBanlist(int index)
        {
            if (InCapsule) return; // a capsule deck: No limits only (DeckEditor.Capsule)
            if (index < 0 || index >= _banlists.Count) return;
            _recipes = null;
            _banIndex = index;
            _listPickedByHand = true;
            _handList = _banlists[_banIndex].Name;
            _deckListPicked = true;
            if (FreePlay && _banlists[_banIndex].Name != _openedList) MarkDirty();
            RefreshDeck();
            // The Limit filter (or a typed limit: / legal) reads the picked list: the results follow it.
            if (BanFilterOn) RunSearch();
            else if (MoreOpen) ShowMorePanel(); // the LIMIT caption names the list
            // The text note reads the picked list.
            if (_selected != null && _versions.PlayerTexts(_versions.Canonical(_selected.Code)).Count > 1) ShowDetail(_selected);
        }

        // ---- The select box -------------------------------------------------------------------------------------------------

        /// <summary>The box on the context row (a Well fill, the label, ▼; 1110,100,280x36): a click opens the menu. Returns the label.</summary>
        private Text BuildBanSelect()
        {
            var T = UiTheme.Current;
            var box = Box(_root, 1110, 100, 280, 36);
            box.name = Mutant("bar:placekeys") ? "BanSelect" : "#banlist"; // its pad key, t:banlist (DeckEditor.Pad)
            Ui.Image(box, T.Well);
            Ui.Clickable(box, () => { if (_banMenu == null) OpenBanMenu(); else CloseBanMenu(); }, style: HoverStyle.Button);
            _banOutline = box.gameObject.AddComponent<Outline>();
            _banOutline.effectColor = T.Focus;
            _banOutline.effectDistance = new Vector2(1, -1);
            _banOutline.enabled = false;
            var label = Ui.Text(Box(box, 10, 0, 238, 36), "", UiTheme.RoleFor(15), T.TextBody, TextAnchor.MiddleLeft);
            _banGlyph = Ui.Text(Box(box, 250, 0, 24, 36), "▼", TextRole.Caption, T.TextSoft);
            EditorType.Lift(_banGlyph);
            _banGlyph.raycastTarget = false;
            return label;
        }

        // ---- The menu -------------------------------------------------------------------------------------------------------

        private void OpenBanMenu()
        {
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
            var T = UiTheme.Current;
            CloseBanMenu();
            var root = Ui.Stretched("BanMenu", _root, Vector2.zero, Vector2.one);
            _banMenu = root;
            _banMenuFrame = Time.frameCount;
            // An invisible click catcher: a click outside closes the menu, no change (a dropdown, no dim).
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.001f)).transform, CloseBanMenu);
            var rows = BanMenuRows();
            float listHeight = 0;
            bool firstHeader = true;
            foreach (var r in rows)
            {
                if (r.IsList) listHeight += 40;
                else { listHeight += 34 + (firstHeader ? 8 : 0); firstHeader = false; }
            }
            float height = Mathf.Min(44 + listHeight + 8, 900);
            // Under the box on the context row, right edges together (1390).
            var panel = Box(root, 950, 140, 440, Mathf.Min(height, 1080 - 140 - 20));
            height = panel.sizeDelta.y;
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            int lists = rows.Count(r => r.IsList);
            var caption = Ui.Text(Box(panel, 16, 10, 200, 24), $"BAN LISTS  <color={T.TextDimHex}>{lists}</color>", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            caption.supportRichText = true;
            EditorType.Lift(caption);
            EditorType.Lift(Ui.Text(Box(panel, 216, 10, 208, 24), "Enter pick · Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight));
            var viewport = Box(panel, 8, 40, 424, height - 48);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // theme: kept, an invisible raycast catcher for scrolling
            viewport.gameObject.AddComponent<RectMask2D>();
            _banMenuViewport = viewport;
            var content = Ui.Rect("List", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(424, listHeight);
            _banMenuContent = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;
            _banMenuScroll = scroll;
            _banMenuRows.Clear();
            float y = 0;
            firstHeader = true;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (!r.IsList)
                {
                    if (firstHeader) { y += 8; firstHeader = false; }
                    int n = rows.Skip(i + 1).TakeWhile(x => x.IsList).Count();
                    var header = Box(content, 0, y, 424, 32);
                    // A group header in TextSoft, bold (4.6: no gold on this screen but the pad's diamond and DP).
                    var text = Ui.Text(Box(header, 12, 6, 400, 24), $"{r.Header}  <size=18><color={T.TextDimHex}>{n}</color></size>", TextRole.Small, T.TextSoft, TextAnchor.LowerLeft);
                    EditorType.Lift(text);
                    Typography.Strong(text);
                    text.supportRichText = true;
                    text.raycastTarget = false;
                    _banMenuRows.Add((r, header));
                    y += 34;
                    continue;
                }
                bool current = r.List == _banIndex;
                var row = Box(content, 0, y, 424, 38);
                row.name = "BanRow";
                Ui.Image(row, current ? T.RowSelected : T.RowB);
                var mark = Ui.Text(Box(row, 10, 0, 20, 38), current ? "✓" : "", TextRole.Small, T.Good);
                mark.raycastTarget = false;
                EditorType.Lift(mark);
                var full = _banlists[r.List].Name;
                var name = Ui.Text(Box(row, 34, 0, 216, 38), full, TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                Ui.OneLine(name, EditorType.Floor);
                name.raycastTarget = false;
                if (name.text != full)
                {
                    name.raycastTarget = true;
                    var tip = name.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "Ban list";
                    tip.Body = full;
                }
                var second = Ui.Text(Box(row, 254, 0, 160, 38), r.Second, TextRole.Small, T.TextMuted, TextAnchor.MiddleRight);
                EditorType.Lift(second);
                Ui.OneLine(second, EditorType.Floor);
                second.raycastTarget = false;
                int at = _banMenuRows.Count, list = r.List;
                // (A pointer resting where the menu opened isn't a hover: the cursor starts on the current list.)
                Ui.Clickable(row, () => PickFromBanMenu(list), hover: () => { if (Time.frameCount - _banMenuFrame > 2) MoveBanCursor(at, scroll: false); }, style: HoverStyle.Row);
                _banMenuRows.Add((r, row));
                y += 40;
            }
            _banGlyph.text = "▲";
            _banOutline.enabled = true;
            // The current row in the middle of the viewport (as near as the ends allow); the cursor on it.
            int start = _banMenuRows.FindIndex(x => x.row.IsList && x.row.List == _banIndex);
            if (start < 0) start = _banMenuRows.FindIndex(x => x.row.IsList);
            _banMenuMark = null;
            Canvas.ForceUpdateCanvases();
            if (start >= 0)
            {
                var rt = _banMenuRows[start].rt;
                float top = -rt.anchoredPosition.y, view = viewport.rect.height;
                content.anchoredPosition = new Vector2(0, Mathf.Clamp(top + rt.sizeDelta.y / 2 - view / 2, 0, Mathf.Max(0, listHeight - view)));
                MoveBanCursor(start, scroll: false);
            }
            root.SetAsLastSibling();
        }

        private void CloseBanMenu()
        {
            // Off at once (Destroy waits for the frame's end): the pad's panel stack sees it gone this frame, so a pick that shuts
            // it leaves no stale opener (stage 1's "Found, not fixed"; as CloseFilesMenu and the dialogs).
            if (_banMenu != null) { _banMenu.gameObject.SetActive(false); Destroy(_banMenu.gameObject); }
            _banMenu = null;
            _banMenuContent = null;
            _banMenuViewport = null;
            _banMenuScroll = null;
            _banMenuMark = null;
            _banMenuRows.Clear();
            if (_banGlyph != null) _banGlyph.text = "▼";
            if (_banOutline != null) _banOutline.enabled = false;
        }

        /// <summary>The cursor on a list row (headers are never the cursor); <paramref name="scroll"/>: the list follows it.</summary>
        private void MoveBanCursor(int at, bool scroll)
        {
            if (_banMenuContent == null || at < 0 || at >= _banMenuRows.Count || !_banMenuRows[at].row.IsList) return;
            _banCursor = at;
            var rt = _banMenuRows[at].rt;
            ArrowNav.Mark(ref _banMenuMark, _banMenuContent, rt, 2);
            if (!scroll || _banMenuViewport == null) return;
            float top = -rt.anchoredPosition.y, bottom = top + rt.sizeDelta.y, view = _banMenuViewport.rect.height;
            float y = _banMenuContent.anchoredPosition.y;
            // The header above the first list of a group shows with it.
            if (at > 0 && !_banMenuRows[at - 1].row.IsList) top = -_banMenuRows[at - 1].rt.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + view) y = bottom - view;
            _banMenuContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _banMenuContent.sizeDelta.y - view)));
        }

        /// <summary>The cursor <paramref name="steps"/> list rows on (headers skipped), stopping at the ends.</summary>
        private void StepBanCursor(int steps)
        {
            var lists = Enumerable.Range(0, _banMenuRows.Count).Where(i => _banMenuRows[i].row.IsList).ToList();
            if (lists.Count == 0) return;
            int at = lists.IndexOf(_banCursor);
            if (at < 0) at = 0;
            MoveBanCursor(lists[Mathf.Clamp(at + steps, 0, lists.Count - 1)], scroll: true);
        }

        /// <summary>A list picked in the menu: it closes; the label, the status and (free play) the dot follow. The current list just closes.</summary>
        private void PickFromBanMenu(int list)
        {
            CloseBanMenu();
            if (list == _banIndex) return;
            SetBanlist(list);
            SetStatus($"Ban list: {_banlists[_banIndex].Name}.");
        }

        /// <summary>The menu's keys (it takes them all while open): Up / Down, Page Up / Down (10), Home / End, Enter, Esc and L.</summary>
        private void BanMenuKeys(NavKeys k)
        {
            if (k.Esc || k.L) { CloseBanMenu(); return; }
            if (k.Enter) { if (_banCursor >= 0 && _banCursor < _banMenuRows.Count) PickFromBanMenu(_banMenuRows[_banCursor].row.List); return; }
            if (k.Up) StepBanCursor(-1);
            if (k.Down) StepBanCursor(+1);
            if (k.PageUp) StepBanCursor(-10);
            if (k.PageDown) StepBanCursor(+10);
            if (k.Home) StepBanCursor(-100000);
            if (k.End) StepBanCursor(+100000);
        }

        // ---- The keys the bundle's overlays read ----------------------------------------------------------------------------

        private struct NavKeys
        {
            public bool Up, Down, PageUp, PageDown, Home, End, Enter, Esc, L, P, F2;
            /// <summary>The recipe menu (DeckEditor.RecipeMenu).</summary>
            public bool R;
            /// <summary>The copy picker's keys (DeckEditor.Copies): Left/Right fewer/more, Backspace/Delete none, C the tab or the picker.</summary>
            public bool Left, Right, Back, C;
            /// <summary>Find in packs: T trades a Card Token for the card (DeckEditor.FindTrader).</summary>
            public bool T;
            /// <summary>Open in Album (DeckEditor.Album).</summary>
            public bool A;
        }

        private static NavKeys ReadNav()
        {
#if ENABLE_INPUT_SYSTEM
            return new NavKeys
            {
                Up = Down(UnityEngine.InputSystem.Key.UpArrow), Down = Down(UnityEngine.InputSystem.Key.DownArrow),
                PageUp = Down(UnityEngine.InputSystem.Key.PageUp), PageDown = Down(UnityEngine.InputSystem.Key.PageDown),
                Home = Down(UnityEngine.InputSystem.Key.Home), End = Down(UnityEngine.InputSystem.Key.End),
                Enter = Down(UnityEngine.InputSystem.Key.Enter) || Down(UnityEngine.InputSystem.Key.NumpadEnter),
                Esc = Down(UnityEngine.InputSystem.Key.Escape), L = Down(UnityEngine.InputSystem.Key.L), P = Down(UnityEngine.InputSystem.Key.P),
                F2 = Down(UnityEngine.InputSystem.Key.F2),
                Left = Down(UnityEngine.InputSystem.Key.LeftArrow), Right = Down(UnityEngine.InputSystem.Key.RightArrow),
                Back = Down(UnityEngine.InputSystem.Key.Backspace) || Down(UnityEngine.InputSystem.Key.Delete), C = Down(UnityEngine.InputSystem.Key.C),
                T = Down(UnityEngine.InputSystem.Key.T), R = Down(UnityEngine.InputSystem.Key.R), A = Down(UnityEngine.InputSystem.Key.A),
            };
#else
            return new NavKeys
            {
                Up = Input.GetKeyDown(KeyCode.UpArrow), Down = Input.GetKeyDown(KeyCode.DownArrow),
                PageUp = Input.GetKeyDown(KeyCode.PageUp), PageDown = Input.GetKeyDown(KeyCode.PageDown),
                Home = Input.GetKeyDown(KeyCode.Home), End = Input.GetKeyDown(KeyCode.End),
                Enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter),
                Esc = Input.GetKeyDown(KeyCode.Escape), L = Input.GetKeyDown(KeyCode.L), P = Input.GetKeyDown(KeyCode.P),
                F2 = Input.GetKeyDown(KeyCode.F2),
                Left = Input.GetKeyDown(KeyCode.LeftArrow), Right = Input.GetKeyDown(KeyCode.RightArrow),
                Back = Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete), C = Input.GetKeyDown(KeyCode.C),
                T = Input.GetKeyDown(KeyCode.T), R = Input.GetKeyDown(KeyCode.R), A = Input.GetKeyDown(KeyCode.A),
            };
#endif
        }

        /// <summary>A modal overlay of this bundle (or the leave question) is up: the controller's page, More and favorite keys wait.</summary>
        private bool Modal => _leaveDialog != null || _question != null || _nameDialog != null || _labelDialog != null || _nameMenu != null || _filesMenu != null
            || _banMenu != null || Picker.AnyOpen || _findPanel != null || _buying;

        /// <summary>The bundle's overlays and Save's bar, shut (Open and Close; a question left open last time).</summary>
        private void CloseBundleOverlays()
        {
            CloseBanMenu();
            CloseEditorPickers(); // the recipe, bot, bot deck and Seen in duels Pickers (never another screen's)
            CloseNameMenu();
            CloseNameDialog();
            CloseLabelDialog(); // (EDITOR-REDESIGN-SPEC 6.1: the label dialog, the Import / Export menu, the Delete / Clear question)
            CloseFilesMenu();
            CloseQuestion();
            _beforeBuild = null; // a Save as left open by "Build as a new deck": the deck it would put back goes with the editor
            _leaveFor = null;
            CloseFindPanel();
            CloseSavePrompt();
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: opens the ban list menu as a click on the label does.</summary>
        public void DebugOpenBanMenu() { if (_banMenu == null) OpenBanMenu(); }
        public bool DebugBanMenuOpen => _banMenu != null;
        /// <summary>For checks: picks a list in the open menu by its name, as a click on its row does (false when it isn't there).</summary>
        public bool DebugPickBanMenu(string name)
        {
            var row = _banMenuRows.FirstOrDefault(r => r.row.IsList && _banlists[r.row.List].Name == name);
            if (row.rt == null) return false;
            PickFromBanMenu(row.row.List);
            return true;
        }
        /// <summary>For checks: the menu's rows as shown, top to bottom ("# HEADER" for a header, "✓ name · second" for the current list).</summary>
        public List<string> DebugBanMenuRows() => _banMenuRows.Select(r => r.row.IsList
            ? $"{(r.row.List == _banIndex ? "✓ " : "")}{_banlists[r.row.List].Name} · {r.row.Second}" : $"# {r.row.Header}").ToList();
        /// <summary>For checks: the list under the menu's keyboard cursor ("" when shut).</summary>
        public string DebugBanCursor => _banMenu != null && _banCursor >= 0 && _banCursor < _banMenuRows.Count && _banMenuRows[_banCursor].row.IsList ? _banlists[_banMenuRows[_banCursor].row.List].Name : "";
        /// <summary>For checks: the centre on screen of the ban list label's select box.</summary>
        public Vector2 DebugBanSelectOnScreen => OnScreen(_banLabel.transform.parent);
        /// <summary>For checks: the centre on screen of the open menu's row for a list (null when not in view or shut).</summary>
        public Vector2? DebugBanRowOnScreen(string name)
        {
            var row = _banMenuRows.FirstOrDefault(r => r.row.IsList && _banlists[r.row.List].Name == name);
            return row.rt == null ? (Vector2?)null : OnScreen(row.rt);
        }
        /// <summary>For checks: the lists in the menu's order (what the arrows step through).</summary>
        public List<string> DebugMenuOrder() => MenuOrder().Select(i => _banlists[i].Name).ToList();
        /// <summary>For checks: the select box's label as shown, without markup.</summary>
        public string DebugBanLabel => Regex.Replace(_banLabel.text, "<.*?>", "");
        /// <summary>For checks: the select box's ▼ / ▲ and its tooltip.</summary>
        public (string glyph, string tip) DebugBanSelect => (_banGlyph.text, _banLabel.GetComponent<TipOnHover>()?.Body ?? "");
        /// <summary>For checks: steps through the menu's order (the arrows did; they're gone, the stepping stays for the checks).</summary>
        public void DebugCycleBanlist(int delta) => CycleBanlist(delta);
    }
}
