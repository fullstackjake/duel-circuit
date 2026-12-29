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
    /// Which copies a deck plays (docs/dev/KEEP-COPIES-SPEC-2026-11-28.md, JAK-38; KEEP-COPIES-UI-2026-11-28.md section 1):
    /// the reading view's "Your copies" tab, one row per version with a − / + count, opened by the left column's Copies
    /// button, C, or the tab itself. Picks belong to a card, in pick order, and live in the deck's "#pins" note
    /// (<see cref="CopyPins"/>): + adds the best copy of that version not picked yet (not at the desk), − takes off the last
    /// one picked. <see cref="Collection.Assign(Deck, ICardDataProvider)"/> places them in the slots their text fits, so a
    /// pick is a deck edit (the Save dot, Undo) and survives a sort. A pick is a preference: a copy at the desk or gone
    /// plays nothing and its slot falls back best-first (the amber line and note rows say so). Campaign only, on your own
    /// collection (hidden on a loaner and a borrowed collection: pins are your seat's only).
    /// </summary>
    public sealed partial class DeckEditor
    {
        private Button? _copiesButton;
        /// <summary>The reading view is on its Your copies tab (campaign, your own collection).</summary>
        private bool _copiesTab;
        private RectTransform? _readingText, _copiesView, _copiesViewport, _copiesContent, _copiesMark;
        private Text? _copiesBottom, _copiesCount, _readingHint;
        private Button? _clearPicks;
        private readonly List<(RectTransform tab, Image fill, RectTransform bar)> _readingTabs = new List<(RectTransform, Image, RectTransform)>();
        /// <summary>The bottom line's message (it replaces the footer until the next change); "" for none.</summary>
        private string _copiesMessage = "";
        private Color _copiesMessageColor;
        private readonly List<CopyRow> _copyRows = new List<CopyRow>();
        private int _copiesCursor = -1, _copiesBuiltFrame = -10;
        /// <summary>The copy each Main + Extra slot plays now (Assign with the deck's pins), from the last RefreshDeck; null outside the picker.</summary>
        private List<CardCopy?>? _assigned;
        /// <summary>The deck tiles' pick chips from the last RefreshDeck: Main + Extra slot index → ✓ (plays its pick) or ! (a pick that isn't playing).</summary>
        private readonly Dictionary<int, bool> _pickChips = new Dictionary<int, bool>();

        /// <summary>One row of the Your copies list a cursor can stop on: a version (its copies, best first), or the gone-picks note.</summary>
        private sealed class CopyRow
        {
            public RectTransform Rt = null!;
            /// <summary>A note row with Clear (GoneNote): the gone picks', or, with UnfitNote, the picks that fit no slot's text.</summary>
            public bool GoneNote, UnfitNote, Desk, Fits = true, Original;
            public List<CardCopy> Copies = new List<CardCopy>();
            public string Words = "";
        }

        /// <summary>The picker is offered: the campaign, your own collection, a deck of yours (not a loaner).</summary>
        private bool PicksOffered => !InCapsule && OwnedCards != null && _deck.Note("loaner").Length == 0 && (IsOwnCollection?.Invoke(OwnedCards) ?? true);

        // ---- The left column's button ---------------------------------------------------------------------------------

        private void BuildCopiesButton()
        {
            // On the left column's third button row (EDITOR-REDESIGN-SPEC 4.3); named so its pad key is p:copies (6.2).
            _copiesButton = Button(162, 824, 96, 36, "Copies", () => { if (_selected != null) OpenCopies(_selected); });
            _copiesButton.name = "#copies";
            var tip = _copiesButton.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Your copies";
            tip.Body = "Your copies of this card, and which ones play in this deck. (C)";
        }

        /// <summary>Shown in the campaign on your own collection (hidden in free play, on a loaner, on a borrowed collection).</summary>
        private void ShowCopiesButton()
        {
            if (_copiesButton != null && _copiesButton.gameObject.activeSelf != PicksOffered) _copiesButton.gameObject.SetActive(PicksOffered);
        }

        /// <summary>The reading view on its Your copies tab for a card.</summary>
        private void OpenCopies(CardInfo info)
        {
            if (!PicksOffered) { ShowReading(info); return; }
            _copiesTab = true;
            _copiesCursor = -1;
            _copiesMessage = "";
            ShowReading(info, keepTab: true);
        }

        /// <summary>C (no text field, no overlay): the reading view on Your copies for the selected card.</summary>
        private void KeyCopies()
        {
            if (_selected == null) { SetStatus("Pick a card first, then press C."); return; }
            OpenCopies(_selected);
        }

        // ---- Picks: the deck's #pins note -------------------------------------------------------------------------------

        /// <summary>A card's picked copy ids, in pick order.</summary>
        private static List<int> PicksIn(Deck deck, uint key) =>
            CopyPins.Read(deck).Where(p => p.Key.code == key).OrderBy(p => p.Key.k).Select(p => p.Value).ToList();

        /// <summary>Rewrites one card's picks (k = 0, 1, 2... in this order), the other cards' as they were.</summary>
        private static void SetPicks(Deck deck, uint key, IReadOnlyList<int> ids)
        {
            var pins = CopyPins.Read(deck);
            foreach (var k in pins.Keys.Where(k => k.code == key).ToList()) pins.Remove(k);
            for (int i = 0; i < ids.Count; i++) pins[(key, i)] = ids[i];
            CopyPins.Write(deck, pins);
        }

        /// <summary>A card's slots in Main + Extra (N: the most copies it can pick; Side slots take none).</summary>
        private int SlotsFor(Deck deck, uint key) => deck.Main.Count(c => Key(c) == key) + deck.Extra.Count(c => Key(c) == key);

        /// <summary>What a pick is now: playing, at the desk (away), gone from the collection, or not placed (it fits no free slot).</summary>
        private enum PickState { Playing, Away, Gone, Unplaced }

        private List<(int id, PickState state)> PickStates(uint key)
        {
            var list = new List<(int, PickState)>();
            if (OwnedCards == null) return list;
            var copies = OwnedCards.CopiesOf(key);
            var playing = PlayingIds(key);
            foreach (var id in PicksIn(_deck, key))
            {
                var copy = copies.FirstOrDefault(c => c.Id == id);
                list.Add((id, copy == null ? PickState.Gone : copy.AtDesk ? PickState.Away : playing.Contains(id) ? PickState.Playing : PickState.Unplaced));
            }
            return list;
        }

        /// <summary>The ids of the copies a card's slots play now (from the last Assign).</summary>
        private HashSet<int> PlayingIds(uint key)
        {
            var ids = new HashSet<int>();
            if (_assigned == null) return ids;
            var codes = _deck.Main.Concat(_deck.Extra).ToList();
            for (int i = 0; i < codes.Count && i < _assigned.Count; i++)
                if (_assigned[i] is CardCopy c && Key(codes[i]) == key) ids.Add(c.Id);
            return ids;
        }

        /// <summary>
        /// Assign with the pins and the tiles' chips, for RefreshDeck (once a redraw, never per frame): ✓ on a slot that plays a
        /// picked copy; ! on the slot a pick that isn't playing names (its k-th slot of that card, else the card's first slot
        /// without a chip).
        /// </summary>
        private void AssignForPicks()
        {
            _pickChips.Clear();
            _assigned = PicksOffered ? OwnedCards!.Assign(_deck, _cards) : null;
            if (_assigned == null) return;
            var pins = CopyPins.Read(_deck);
            if (pins.Count == 0) return;
            var codes = _deck.Main.Concat(_deck.Extra).ToList();
            foreach (var card in pins.GroupBy(p => p.Key.code))
            {
                var slots = Enumerable.Range(0, codes.Count).Where(i => Key(codes[i]) == card.Key).ToList();
                var ids = card.OrderBy(p => p.Key.k).Select(p => p.Value).ToList();
                foreach (var i in slots)
                    if (i < _assigned.Count && _assigned[i] is CardCopy c && ids.Contains(c.Id)) _pickChips[i] = true;
                var copies = OwnedCards!.CopiesOf(card.Key);
                for (int k = 0; k < ids.Count && k < slots.Count; k++)
                {
                    var copy = copies.FirstOrDefault(c => c.Id == ids[k]);
                    // Playing (✓ above); a pick away, gone, or here but fitting no slot's text (Unplaced) gets the amber !.
                    if (copy != null && !copy.AtDesk && _assigned.Any(a => a != null && a.Id == copy.Id)) continue;
                    int at = !_pickChips.ContainsKey(slots[k]) ? slots[k] : slots.Where(s => !_pickChips.ContainsKey(s)).DefaultIfEmpty(-1).First();
                    if (at >= 0) _pickChips[at] = false;
                }
            }
        }

        /// <summary>The slot chip on a deck tile: 2 left of the kind letter in the top-right corner, its size (the limit / problem badge keeps the top left, 4.7).</summary>
        private void PickChip(Transform tile, int slot)
        {
            if (!_pickChips.TryGetValue(slot, out var playing)) return;
            var T = UiTheme.Current;
            var rt = Ui.Rect(playing ? "PickChip" : "PickWarn", tile);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            float kind = KindWidth(tile);
            rt.anchoredPosition = new Vector2(-2 - kind - 2, -2);
            rt.sizeDelta = new Vector2(kind, kind + 2);
            Ui.Image(rt, playing ? T.Info : T.Warn).raycastTarget = false;
            var text = Ui.Text(rt, playing ? "✓" : "!", TextRole.Caption, T.OnAccent);
            Typography.Strong(text);
            text.raycastTarget = false;
        }

        /// <summary>
        /// After a deck change (Change): a card with more picks than slots keeps the picks the remaining slots can take, by
        /// Assign's placement (an original slot first takes a copy of its text, a GOAT slot any original), current slots taking
        /// current copies before originals, so a removed original slot drops the original picked for it, not the current pick;
        /// then away, gone or unplaced picks fill what room is left, oldest first. The rest drop (the latest among ties).
        /// A pick that merely fits no slot's text stays: it shows the amber ! and line, and the tab's Clear takes it off.
        /// Returns what the status says, or null.
        /// </summary>
        private string? TrimPicks(Deck deck)
        {
            if (!PicksOffered) return null;
            var pins = CopyPins.Read(deck);
            if (pins.Count == 0) return null;
            var said = new List<string>();
            foreach (var card in pins.GroupBy(p => p.Key.code).ToList())
            {
                var ids = card.OrderBy(p => p.Key.k).Select(p => p.Value).ToList();
                int n = SlotsFor(deck, card.Key);
                if (ids.Count <= n) continue;
                var keep = KeepPicks(deck, card.Key, ids, n);
                int k = ids.Count - keep.Count;
                SetPicks(deck, card.Key, keep);
                said.Add(n == 0 ? $"{CardName(card.Key)}: picks cleared (it's out of the deck)." : $"{CardName(card.Key)}: {k} pick{(k == 1 ? "" : "s")} dropped: the deck has {n} now.");
            }
            return said.Count > 0 ? string.Join(" ", said) : null;
        }

        /// <summary>The picks a card keeps in <paramref name="n"/> slots (see <see cref="TrimPicks"/>), in their pick order.</summary>
        private List<int> KeepPicks(Deck deck, uint key, List<int> ids, int n)
        {
            var codes = deck.Main.Concat(deck.Extra).Where(c => Key(c) == key).ToList();
            var asked = codes.Select(AskedText).ToList();
            var goat = codes.Select((c, i) => asked[i] != 0 && _cards.Get(c) is CardInfo info && CardVersions.KindOf(info) == CardVersions.TextKind.Goat).ToList();
            var copies = OwnedCards!.CopiesOf(key);
            var picks = ids.Select(id => copies.FirstOrDefault(c => c.Id == id && !c.AtDesk)).ToList();
            var text = picks.Select(c => c == null ? 0u : OwnedCards.KeyOf(c).Text).ToList();
            var taken = new bool[codes.Count];
            var placed = new bool[ids.Count];
            void Place(Func<int, int, bool> fits)
            {
                for (int j = 0; j < ids.Count; j++)
                {
                    if (picks[j] == null || placed[j]) continue;
                    for (int i = 0; i < codes.Count; i++)
                        if (!taken[i] && fits(i, j)) { taken[i] = placed[j] = true; break; }
                }
            }
            Place((i, j) => asked[i] != 0 && !goat[i] && text[j] == asked[i]);
            Place((i, j) => goat[i] && text[j] != 0);
            Place((i, j) => asked[i] == 0 && text[j] == 0);
            Place((i, j) => asked[i] == 0);
            int room = n - placed.Count(x => x);
            for (int j = 0; j < ids.Count && room > 0; j++)
                if (!placed[j]) { placed[j] = true; room--; }
            return ids.Where((_, j) => placed[j]).ToList();
        }

        private string CardName(uint key) => _cards.Get(key)?.Name ?? key.ToString();

        /// <summary>A pick change: a deck edit (Change: the Save dot, Undo), the tab redrawn on its row.</summary>
        private void ChangePicks(uint key, List<int> ids, string what)
        {
            Change(d => SetPicks(d, key, ids), $"Picks: {CardName(key)}", what);
            _copiesMessage = "";
            if (_reading != null && _readingInfo != null) BuildCopiesView(_readingInfo, keepScroll: true);
        }

        // ---- The detail block's and the reading view's words -----------------------------------------------------------

        /// <summary>The amber warning when a pick of this card isn't playing (away at the desk, gone, or fitting no slot's text), else "".</summary>
        private string PickWarning(uint key)
        {
            if (!PicksOffered) return "";
            var states = PickStates(key);
            int a = states.Count(s => s.state == PickState.Away), g = states.Count(s => s.state == PickState.Gone), u = states.Count(s => s.state == PickState.Unplaced);
            if (a == 0 && g == 0 && u == 0) return "";
            if (u > 0 && a == 0 && g == 0)
            {
                // One line of the detail block, like the others here: two lines lost their end at 1440x900, where the line above
                // wraps (JAK-219). The Copies tab's note row says what it doesn't fit.
                string what = Mutant("left:longpick") ? " this deck's text" : "";
                return u == 1 ? $"Picked copy doesn't fit{what}: playing your best." : $"{u} picked copies don't fit{what}: playing your best.";
            }
            if (u > 0)
                return string.Join(", ", new[] { a > 0 ? $"{a} picked away" : "", g > 0 ? $"{g} gone" : "", $"{u} don't fit" }.Where(x => x.Length > 0)) + ": playing your next best.";
            if (a > 0 && g > 0) return $"{a} picked away, {g} gone: playing your next best.";
            if (a == 1) return "Picked copy away: playing your next best.";
            if (g == 1) return "Picked copy gone: playing your next best.";
            return a > 0 ? $"{a} picked copies away: playing your next best." : $"{g} picked copies gone: playing your next best.";
        }

        /// <summary>The number of picks a card has in this deck (0 outside the picker).</summary>
        private int PickCount(uint key) => PicksOffered ? PicksIn(_deck, key).Count : 0;

        /// <summary>The reading view's facts, first line (KEEP-COPIES-UI 1.3), for the picker; the per-copy lines are on the tab.</summary>
        private string CopiesFactsLine(uint key)
        {
            var T = UiTheme.Current;
            var where = WhereToGet?.Invoke(key) ?? "in the Card Shop";
            int owned = OwnedCards!.Owned(key);
            if (owned == 0) return $"<color={T.BadHex}>You don't own it.</color> Get it {where}.";
            // (p: the picks that play here; one away, gone or fitting no slot is the warning line's.)
            int v = OwnedCards.Versions(key).Count, desk = OwnedCards.CopiesOf(key).Count(c => c.AtDesk), n = SlotsFor(_deck, key),
                p = PickStates(key).Count(s => s.state == PickState.Playing);
            var line = $"You own <b>{owned}</b>" + (v >= 2 ? $" in {v} versions" : "") + (desk > 0 ? $", {desk} at the Grading Desk" : "") + "."
                       + (OwnedCards.Count(key) < 3 ? $" More {where}." : "")
                       + (n > 0 ? $" This deck plays {n}" + (p > 0 ? $", {p} of them picked" : "") + "." : "");
            var warn = PickWarning(key);
            return warn.Length > 0 ? $"{line}\n<color={T.WarnHex}>{warn}</color>" : line;
        }

        // ---- The reading view's tabs ---------------------------------------------------------------------------------

        /// <summary>The tab bar over the text (campaign picker only): Card text, Your copies {owned}.</summary>
        private void BuildReadingTabs(RectTransform panel, CardInfo info)
        {
            var T = UiTheme.Current;
            _readingTabs.Clear();
            var bar = Box(panel, 420, 118, 800, 38);
            int owned = OwnedCards!.Owned(Key(info.Code));
            var labels = new[] { ("Card text", 0f, 150f), ($"Your copies  {owned}", 156f, 200f) };
            for (int i = 0; i < labels.Length; i++)
            {
                var (words, x, w) = labels[i];
                bool copies = i == 1;
                var tab = Box(bar, x, 0, w, 38);
                tab.name = copies ? "TabCopies" : "TabText";
                var fill = Ui.Image(tab, T.Button);
                Ui.Text(tab, words, TextRole.Label, T.Text).raycastTarget = false;
                var gold = Box(tab, 0, 35, w, 3);
                Ui.Image(gold, T.Gold).raycastTarget = false;
                Ui.Clickable(tab, () => SwitchReadingTab(copies), style: HoverStyle.Button);
                _readingTabs.Add((tab, fill, gold));
            }
            _readingHint = Ui.Text(Box(panel, 30, 748, 600, 24), "", TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft);
            _readingHint.raycastTarget = false;
        }

        /// <summary>Which tab shows: its fill and gold bar, the text view or the copies view, the key hint.</summary>
        private void ShowReadingTab()
        {
            var T = UiTheme.Current;
            for (int i = 0; i < _readingTabs.Count; i++)
            {
                bool on = (i == 1) == _copiesTab;
                _readingTabs[i].fill.color = on ? T.TabOn : T.Button;
                _readingTabs[i].bar.gameObject.SetActive(on);
            }
            if (_readingText != null) _readingText.gameObject.SetActive(!_copiesTab);
            if (_copiesView != null) _copiesView.gameObject.SetActive(_copiesTab);
            if (_readingHint != null)
                _readingHint.text = _copiesTab ? "Up/Down choose · Left/Right fewer/more · C card text · Esc close" : "C your copies · Esc close";
        }

        private void SwitchReadingTab(bool copies)
        {
            if (_reading == null || _readingInfo == null || !PicksOffered) return;
            _copiesTab = copies;
            if (copies && _copiesView == null) BuildCopiesView(_readingInfo, keepScroll: false);
            ShowReadingTab();
        }

        // ---- The Your copies tab -------------------------------------------------------------------------------------

        /// <summary>
        /// The copies view (in the reading panel, the text view's box): the caption and count, the list (note rows, then a group
        /// per text, then the desk's), the bottom line and Clear picks. Rebuilt after every pick.
        /// </summary>
        private void BuildCopiesView(CardInfo info, bool keepScroll)
        {
            var T = UiTheme.Current;
            if (_reading == null || OwnedCards == null) return;
            var panel = (RectTransform)_reading.Find("Panel");
            float scrollY = keepScroll && _copiesContent != null ? _copiesContent.anchoredPosition.y : 0;
            if (_copiesView != null) Destroy(_copiesView.gameObject);
            _copyRows.Clear();
            _copiesMark = null;
            var key = Key(info.Code);
            int n = SlotsFor(_deck, key);
            var picks = PicksIn(_deck, key);
            int p = picks.Count;
            var states = PickStates(key);
            var view = Box(panel, 420, 162, 800, 428);
            view.name = "CopiesView";
            _copiesView = view;
            var caption = Ui.Text(Box(view, 0, 0, 520, 30), "", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            // (The deck's name as stored, plain: a name never goes into a rich-text line.)
            caption.text = "PICK WHICH COPIES PLAY  " + (_deck.Name ?? "");
            caption.supportRichText = false;
            Ui.OneLine(caption);
            _copiesCount = Ui.Text(Box(view, 520, 0, 280, 30), n == 0 ? "not in this deck" : $"{p} of {n} picked", TextRole.Small,
                n == 0 ? T.TextDim : p >= n ? T.Gold : T.TextSoft, TextAnchor.MiddleRight);
            // (The list, the bottom line and Clear picks end at 562 in the panel, clear of the facts box under them at 570.)
            var viewport = Box(view, 0, 34, 800, 324);
            viewport.name = "CopiesViewport";
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // theme: kept, an invisible raycast catcher for scrolling
            viewport.gameObject.AddComponent<RectMask2D>();
            _copiesViewport = viewport;
            var content = Ui.Rect("List", viewport);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            _copiesContent = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;

            float y = 0;
            int index = 0;
            var copies = OwnedCards.CopiesOf(key);
            // 1. The note rows: picks at the desk, picks gone.
            int away = states.Count(s => s.state == PickState.Away), gone = states.Count(s => s.state == PickState.Gone);
            if (away > 0)
            {
                NoteRow(content, ref y, away == 1 ? "1 picked copy is at the Grading Desk. Its slot plays your next best until it's back."
                    : $"{away} picked copies are at the Grading Desk. Their slots play your next best until they're back.", clear: false, key);
            }
            if (gone > 0)
            {
                NoteRow(content, ref y, gone == 1 ? "1 picked copy is gone (sold or staked). Its slot plays your next best."
                    : $"{gone} picked copies are gone (sold or staked). Their slots play your next best.", clear: true, key);
            }
            int unfit = states.Count(s => s.state == PickState.Unplaced);
            if (unfit > 0)
            {
                NoteRow(content, ref y, unfit == 1 ? "1 picked copy doesn't fit this deck's text. Its slot plays your best."
                    : $"{unfit} picked copies don't fit this deck's text. Their slots play your best.", clear: true, key, unfitNote: true);
            }
            if (copies.Count == 0)
            {
                Ui.Text(Box(content, 0, 120, 800, 30), "You don't own a copy yet.", TextRole.Body, T.TextSoft).raycastTarget = false;
                Ui.Text(Box(content, 0, 156, 800, 24), $"Get it {WhereToGet?.Invoke(key) ?? "in the Card Shop"}.", TextRole.Small, T.TextFaint).raycastTarget = false;
                y = Math.Max(y, 190);
            }
            // 2-3. A group per text (when the card has a collectible original), slabs first, then Raw versions best first.
            var rows = _versions.TextRows;
            bool texts = rows.Timeline(key).Any(r => r.Collectible);
            var here = copies.Where(c => !c.AtDesk).ToList();
            var groups = new List<(string header, List<CardCopy> copies, bool original)>();
            if (!texts) groups.Add(("", here, false));
            else
            {
                var current = here.Where(c => !CardDetail.CarriesOriginal(c, rows)).ToList();
                if (current.Count > 0) groups.Add(("CURRENT TEXT", current, false));
                foreach (var g in here.Where(c => CardDetail.CarriesOriginal(c, rows)).GroupBy(c => CardDetail.OriginalRow(c, rows)!.Code))
                {
                    var until = rows.Row(g.Key) is TextRow row && row.Until.Length >= 7 ? $" · until {CardTexts.ShortMonth(row.Until)}" : "";
                    groups.Add(($"ORIGINAL TEXT{until}", g.ToList(), true));
                }
            }
            foreach (var (header, list, original) in groups)
            {
                if (list.Count == 0) continue;
                if (header.Length > 0) Header(content, ref y, header, list.Count);
                foreach (var version in Versions(list))
                    VersionRow(content, ref y, ref index, key, version, desk: false, original: original || version.Any(c => CardDetail.CarriesOriginal(c, rows)), n, p, picks);
            }
            // 4. The desk's copies.
            var desk = copies.Where(c => c.AtDesk).ToList();
            if (desk.Count > 0)
            {
                Header(content, ref y, "AT THE GRADING DESK", desk.Count);
                foreach (var version in Versions(desk))
                    VersionRow(content, ref y, ref index, key, version, desk: true, original: version.Any(c => CardDetail.CarriesOriginal(c, rows)), n, p, picks);
            }
            content.sizeDelta = new Vector2(800, y);
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(scrollY, 0, Mathf.Max(0, y - 324)));

            // The bottom line: the message, else the footer; Clear picks when there are picks.
            _copiesBottom = Ui.Text(Box(view, 0, 364, 660, 36), "", TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            ShowCopiesBottom(key, n);
            _clearPicks = Button(680, 366, 120, 32, "Clear picks", () =>
            {
                ChangePicks(key, new List<int>(), $"Picks cleared: {CardName(key)}");
                CopiesMessage("Picks cleared. Every slot plays your best copies.", UiTheme.Current.TextSoft);
            }, view);
            _clearPicks.gameObject.SetActive(p > 0);
            _copiesBuiltFrame = Time.frameCount;
            // The cursor: on the row it was on (by its words), else the first pickable row.
            int start = _copyRows.FindIndex(r => !r.GoneNote && !r.Desk && r.Fits);
            if (_copiesCursor >= 0 && _copiesCursor < _copyRows.Count) start = _copiesCursor;
            else if (start < 0) start = _copyRows.Count > 0 ? 0 : -1;
            _copiesCursor = start;
            if (start >= 0) MoveCopiesCursor(start, scroll: !keepScroll);
            ShowReadingTab();
        }

        /// <summary>A group's versions: each slab a row of its own (best first), then the Raw versions by their best copy.</summary>
        private List<List<CardCopy>> Versions(List<CardCopy> copies)
        {
            var slabs = copies.Where(c => c.IsSlab).Select(c => new List<CardCopy> { c });
            var raw = copies.Where(c => !c.IsSlab).GroupBy(OwnedCards!.KeyOf).Select(g => g.ToList());
            return slabs.Concat(raw).ToList();
        }

        private void Header(RectTransform content, ref float y, string words, int count)
        {
            var T = UiTheme.Current;
            var row = Box(content, 0, y, 800, 30);
            row.name = "Header";
            var text = Ui.Text(Box(row, 8, 4, 784, 26), $"{words}  <size=18><color={T.TextDimHex}>{count}</color></size>", TextRole.Small, T.Gold, TextAnchor.LowerLeft);
            Typography.Strong(text);
            text.supportRichText = true;
            text.raycastTarget = false;
            y += 32;
        }

        private void NoteRow(RectTransform content, ref float y, string words, bool clear, uint key, bool unfitNote = false)
        {
            var T = UiTheme.Current;
            var row = Box(content, 0, y, 800, 44);
            row.name = unfitNote ? "UnfitNote" : clear ? "GoneNote" : "AwayNote";
            Ui.Image(row, T.WarnBar);
            Ui.Text(Box(row, 16, 0, 660, 44), words, TextRole.Small, T.Text, TextAnchor.MiddleLeft).raycastTarget = false;
            if (clear)
            {
                Button(690, 6, 96, 32, "Clear", () => ClearNoted(key, unfitNote), row);
                int at = _copyRows.Count;
                _copyRows.Add(new CopyRow { Rt = row, GoneNote = true, UnfitNote = unfitNote, Words = words });
                Ui.Clickable(row, null, hover: () => HoverCopies(at));
            }
            y += 50;
        }

        private void VersionRow(RectTransform content, ref float y, ref int index, uint key, List<CardCopy> version, bool desk, bool original, int n, int p, List<int> picks)
        {
            var T = UiTheme.Current;
            int picked = version.Count(c => picks.Contains(c.Id));
            var playing = PlayingIds(key);
            int plays = version.Count(c => playing.Contains(c.Id));
            bool fits = desk || n == 0 || FitsAlone(key, version);
            var row = Box(content, 0, y, 800, 44);
            row.name = desk ? "DeskRow" : "VersionRow";
            Ui.Image(row, picked > 0 && !desk ? T.RowSelected : index % 2 == 0 ? T.RowA : T.RowB);
            if (picked > 0) Ui.Image(Box(row, 0, 0, 3, 44), T.Gold).raycastTarget = false;
            var words = CardDetail.VersionWords(version[0]);
            var name = Ui.Text(Box(row, 16, 0, 452, 44), words, TextRole.Body, desk || !fits ? T.TextDim : T.Text, TextAnchor.MiddleLeft);
            name.supportRichText = true;
            name.raycastTarget = false;
            if (desk || !fits) name.text = System.Text.RegularExpressions.Regex.Replace(words, "<.*?>", ""); // greyed whole
            Ui.OneLine(name, 16);
            Ui.Text(Box(row, 472, 0, 56, 44), $"×{version.Count}", TextRole.Small, T.TextMuted, TextAnchor.MiddleRight).raycastTarget = false;
            string playsWords = desk ? (picked > 0 ? $"{picked} picked" : "at the desk") : !fits ? "not for this deck" : n == 0 || plays == 0 ? "" : $"plays {plays}";
            var playsColor = desk ? (picked > 0 ? T.Warn : T.TextDim) : !fits ? T.TextDim : T.Good;
            var playsText = Ui.Text(Box(row, 536, 0, 92, 44), playsWords, TextRole.Small, playsColor, TextAnchor.MiddleRight);
            playsText.raycastTarget = false;
            if (!fits) { playsText.horizontalOverflow = HorizontalWrapMode.Overflow; playsText.rectTransform.sizeDelta = new Vector2(240, 44); playsText.rectTransform.anchoredPosition = new Vector2(784 - 240, 0); }
            bool controls = n > 0 && fits && !desk;
            bool minusShown = controls || (desk && picked > 0);
            if (minusShown)
            {
                var minus = Button(636, 6, 36, 32, "−", () => Fewer(key, version), row);
                SetOn(minus, picked > 0);
            }
            if (controls)
            {
                var count = Ui.Text(Box(row, 676, 6, 68, 32), picked.ToString(), TextRole.Body, picked > 0 ? T.Gold : T.TextDim);
                Typography.Counter(count);
                if (picked > 0) Typography.Strong(count);
                count.raycastTarget = false;
                var plus = Button(748, 6, 36, 32, "+", () => More(key, version, keyboard: false), row);
                SetOn(plus, picked < version.Count && p < n && CanAdd(key, version));
            }
            var tip = row.gameObject.AddComponent<TipOnHover>();
            tip.Title = System.Text.RegularExpressions.Regex.Replace(words, "<.*?>", "");
            tip.Body = !fits ? NoFit(key, original) : $"{version.Count} cop{(version.Count == 1 ? "y" : "ies")} of this version. {picked} picked. {plays} play in this deck.";
            int at = _copyRows.Count;
            _copyRows.Add(new CopyRow { Rt = row, Desk = desk, Fits = fits, Copies = version, Original = original, Words = tip.Title });
            Ui.Clickable(row, () => MoveCopiesCursor(at, scroll: false), hover: () => HoverCopies(at), style: HoverStyle.Row);
            y += 46;
            index++;
        }

        private static void SetOn(Button b, bool on)
        {
            b.interactable = on;
            b.GetComponentInChildren<Text>().color = on ? UiTheme.Current.Text : UiTheme.Current.Text.WithAlpha(0.4f);
        }

        /// <summary>"This deck's Sangan play the original text: pick an original copy." (or the current text, for an original row).</summary>
        private string NoFit(uint key, bool original) => original
            ? $"This deck's {CardName(key)} play the current text: pick a current copy."
            : $"This deck's {CardName(key)} play the original text: pick an original copy.";

        /// <summary>The best copy of a version not picked yet and not at the desk (what + adds), or null.</summary>
        private CardCopy? NextPick(uint key, List<CardCopy> version)
        {
            var picks = PicksIn(_deck, key);
            return version.FirstOrDefault(c => !c.AtDesk && !picks.Contains(c.Id));
        }

        /// <summary>Whether a copy, picked after the card's picks (or alone), would play: Assign on a copy of the deck with it pinned.</summary>
        private bool WouldPlay(uint key, CardCopy copy, bool alone)
        {
            var trial = _deck.Clone();
            var ids = alone ? new List<int>() : PicksIn(_deck, key);
            ids.Add(copy.Id);
            SetPicks(trial, key, ids);
            return OwnedCards!.Assign(trial, _cards).Any(c => c != null && c.Id == copy.Id);
        }

        /// <summary>A version's copies fit some slot of the card (its best copy picked alone would play).</summary>
        private bool FitsAlone(uint key, List<CardCopy> version) => version.FirstOrDefault(c => !c.AtDesk) is CardCopy best && WouldPlay(key, best, alone: true);

        /// <summary>+ would place the next copy of this version (a free slot its text fits).</summary>
        private bool CanAdd(uint key, List<CardCopy> version) => NextPick(key, version) is CardCopy next && WouldPlay(key, next, alone: false);

        /// <summary>+: the best not-yet-picked copy of the version joins the card's picks, last.</summary>
        private void More(uint key, List<CardCopy> version, bool keyboard)
        {
            var T = UiTheme.Current;
            int n = SlotsFor(_deck, key);
            var picks = PicksIn(_deck, key);
            if (n == 0) return;
            if (picks.Count >= n) { CopiesMessage($"All {n} slots are picked: take one off first.", T.Bad); Sound("error", 0.5f); return; }
            if (!FitsAlone(key, version))
            {
                CopiesMessage(NoFit(key, version.Any(c => CardDetail.CarriesOriginal(c, _versions.TextRows))), T.Bad);
                Sound("error", 0.5f);
                return;
            }
            if (NextPick(key, version) is not CardCopy next || !WouldPlay(key, next, alone: false)) { Sound("error", 0.5f); return; }
            picks.Add(next.Id);
            ChangePicks(key, picks, $"Picked {CardName(key)}");
        }

        /// <summary>−: the last-picked copy of this version comes off the card's picks.</summary>
        private void Fewer(uint key, List<CardCopy> version)
        {
            var picks = PicksIn(_deck, key);
            int at = picks.FindLastIndex(id => version.Any(c => c.Id == id));
            if (at < 0) return;
            picks.RemoveAt(at);
            ChangePicks(key, picks, $"Unpicked {CardName(key)}");
        }

        /// <summary>Backspace / Delete: the version's picks to 0.</summary>
        private void NoneOf(uint key, List<CardCopy> version)
        {
            var picks = PicksIn(_deck, key);
            int before = picks.Count;
            picks.RemoveAll(id => version.Any(c => c.Id == id));
            if (picks.Count != before) ChangePicks(key, picks, $"Unpicked {CardName(key)}");
        }

        private void ClearNoted(uint key, bool unfit)
        {
            if (unfit) ClearUnfit(key);
            else ClearGone(key);
        }

        /// <summary>The unfit note's Clear: the picks that are yours and here but fit no slot's text come off (a deck edit).</summary>
        private void ClearUnfit(uint key)
        {
            var unfit = PickStates(key).Where(s => s.state == PickState.Unplaced).Select(s => s.id).ToList();
            if (unfit.Count == 0) return;
            var picks = PicksIn(_deck, key).Where(id => !unfit.Contains(id)).ToList();
            ChangePicks(key, picks, $"Cleared picks that don't fit: {CardName(key)}");
            CopiesMessage($"Cleared {unfit.Count} pick{(unfit.Count == 1 ? "" : "s")} that didn't fit.", UiTheme.Current.TextSoft);
        }

        /// <summary>The gone note's Clear: the picks whose copy is no longer yours come off (a deck edit).</summary>
        private void ClearGone(uint key)
        {
            var gone = PickStates(key).Where(s => s.state == PickState.Gone).Select(s => s.id).ToList();
            if (gone.Count == 0) return;
            var picks = PicksIn(_deck, key).Where(id => !gone.Contains(id)).ToList();
            ChangePicks(key, picks, $"Cleared gone picks: {CardName(key)}");
            CopiesMessage($"Cleared {gone.Count} gone pick{(gone.Count == 1 ? "" : "s")}.", UiTheme.Current.TextSoft);
        }

        private void CopiesMessage(string words, Color color)
        {
            _copiesMessage = words;
            _copiesMessageColor = color;
            if (_readingInfo != null) ShowCopiesBottom(Key(_readingInfo.Code), SlotsFor(_deck, Key(_readingInfo.Code)));
        }

        private void ShowCopiesBottom(uint key, int n)
        {
            if (_copiesBottom == null) return;
            var T = UiTheme.Current;
            bool side = _deck.Side.Any(c => Key(c) == key);
            if (_copiesMessage.Length > 0) { _copiesBottom.text = _copiesMessage; _copiesBottom.color = _copiesMessageColor; }
            else if (n == 0)
            {
                _copiesBottom.text = side ? "Side Deck cards play your best copies." : "Add it to your Main or Extra Deck to pick which copies play.";
                _copiesBottom.color = T.TextSoft;
            }
            else { _copiesBottom.text = "Unpicked slots play your best copies."; _copiesBottom.color = T.TextMuted; }
            _copiesBottom.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_copiesBottom);
        }

        /// <summary>The pointer over a row moves the cursor there (not on the frames right after a rebuild under a resting pointer).</summary>
        private void HoverCopies(int at)
        {
            if (Time.frameCount - _copiesBuiltFrame > 2) MoveCopiesCursor(at, scroll: false);
        }

        private void MoveCopiesCursor(int at, bool scroll)
        {
            if (_copiesContent == null || at < 0 || at >= _copyRows.Count) return;
            _copiesCursor = at;
            var row = _copyRows[at].Rt;
            ArrowNav.Mark(ref _copiesMark, _copiesContent, row, 2);
            if (!scroll || _copiesViewport == null) return;
            float top = -row.anchoredPosition.y, bottom = top + row.sizeDelta.y, view = _copiesViewport.rect.height;
            float y = _copiesContent.anchoredPosition.y;
            if (top - 32 < y) y = top - 32; // its group's header too, when it's the first
            else if (bottom > y + view) y = bottom - view;
            _copiesContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _copiesContent.sizeDelta.y - view)));
        }

        /// <summary>
        /// The reading view's keys (campaign picker): C switches the tab; on Your copies the arrows choose a row (Up/Down, Page
        /// Up/Down by 7, Home/End) and change its count (Left/Right), Enter adds (or, at the row's most, back to 0; on the gone
        /// note: Clear), Backspace/Delete set the row to 0. Esc stays BackOne's (it closes the view).
        /// </summary>
        private bool ReadingKeys(NavKeys k)
        {
            if (_reading == null || _readingInfo == null || !PicksOffered) return false;
            if (k.C) { SwitchReadingTab(!_copiesTab); return true; }
            if (!_copiesTab || _copyRows.Count == 0) return k.Up || k.Down || k.Left || k.Right || k.Enter || k.Back;
            var key = Key(_readingInfo.Code);
            int to = _copiesCursor;
            if (k.Down) to++;
            if (k.Up) to--;
            if (k.PageDown) to += 7;
            if (k.PageUp) to -= 7;
            if (k.Home) to = 0;
            if (k.End) to = _copyRows.Count - 1;
            if (to != _copiesCursor) { MoveCopiesCursor(Mathf.Clamp(to, 0, _copyRows.Count - 1), scroll: true); return true; }
            if (_copiesCursor < 0 || _copiesCursor >= _copyRows.Count) return false;
            var row = _copyRows[_copiesCursor];
            if (row.GoneNote) { if (k.Enter) { ClearNoted(key, row.UnfitNote); return true; } return k.Left || k.Right || k.Back; }
            if (k.Left) { Fewer(key, row.Copies); return true; }
            if (k.Right) { if (!row.Desk) More(key, row.Copies, keyboard: true); return true; }
            if (k.Back) { NoneOf(key, row.Copies); return true; }
            if (k.Enter)
            {
                if (row.Desk) { NoneOf(key, row.Copies); return true; }
                var picks = PicksIn(_deck, key);
                int picked = row.Copies.Count(c => picks.Contains(c.Id));
                int n = SlotsFor(_deck, key);
                // At the row's most (or every slot picked and this row among them): back to 0, so a ×1 row toggles like a tick.
                if (picked > 0 && (picked >= row.Copies.Count(c => !c.AtDesk) || picks.Count >= n)) NoneOf(key, row.Copies);
                else More(key, row.Copies, keyboard: true);
                return true;
            }
            return false;
        }

        // ---- For checks -----------------------------------------------------------------------------------------------

        /// <summary>For checks: the Copies button as the left column shows it (shown, on, its centre on screen).</summary>
        public (bool shown, bool on, Vector2 at) DebugCopiesButton => _copiesButton == null ? (false, false, Vector2.zero)
            : (_copiesButton.gameObject.activeInHierarchy, _copiesButton.interactable, OnScreen(_copiesButton.transform));
        /// <summary>For checks: the reading view is on its Your copies tab.</summary>
        public bool DebugCopiesTab => _reading != null && _copiesTab && _copiesView != null && _copiesView.gameObject.activeSelf;
        /// <summary>For checks: the cursor's rows (version rows and the gone note), top to bottom: each row's texts without markup, joined by " | " ("! " before a note).</summary>
        public List<string> DebugCopiesRows() => _copyRows.Select(r => (r.GoneNote ? "! " : "") + string.Join(" | ",
            r.Rt.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0))).ToList();
        /// <summary>For checks: every line of the list as drawn, headers ("# ") and the away note ("! ") included.</summary>
        public List<string> DebugCopiesLines()
        {
            var list = new List<string>();
            if (_copiesContent == null) return list;
            foreach (RectTransform child in _copiesContent)
            {
                if (child.name == "KeyHighlight") continue;
                var texts = child.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0);
                list.Add((child.name == "Header" ? "# " : child.name.EndsWith("Note") ? "! " : "") + string.Join(" | ", texts));
            }
            return list;
        }
        /// <summary>For checks: the tab's count and bottom line as shown.</summary>
        public (string count, string bottom) DebugCopiesWords => (_copiesCount?.text ?? "", _copiesBottom?.text ?? "");
        /// <summary>For checks: the row under the cursor (-1 none).</summary>
        public int DebugCopiesCursor => _reading == null ? -1 : _copiesCursor;
        /// <summary>For checks: a row's + (or −) as a click on it does (false when it's not there or off).</summary>
        public bool DebugCopiesPress(int row, bool plus)
        {
            if (row < 0 || row >= _copyRows.Count) return false;
            var b = _copyRows[row].Rt.GetComponentsInChildren<Button>().FirstOrDefault(x => x.GetComponentInChildren<Text>()?.text == (plus ? "+" : "−"));
            if (b == null || !b.interactable) return false;
            b.onClick.Invoke();
            return true;
        }
        /// <summary>For checks: the centre on screen of a row's + or − button (null when it's not there).</summary>
        public Vector2? DebugCopiesButtonOnScreen(int row, bool plus)
        {
            if (row < 0 || row >= _copyRows.Count) return null;
            var b = _copyRows[row].Rt.GetComponentsInChildren<Button>().FirstOrDefault(x => x.GetComponentInChildren<Text>()?.text == (plus ? "+" : "−"));
            return b == null ? (Vector2?)null : OnScreen(b.transform);
        }
        /// <summary>For checks: a card's picked copy ids in this deck, in pick order.</summary>
        public List<int> DebugPicks(uint code) => PicksIn(_deck, Key(code));
        /// <summary>For checks: the copies the deck's Main + Extra slots play now (from the last redraw).</summary>
        public List<CardCopy?> DebugAssigned => _assigned?.ToList() ?? new List<CardCopy?>();
        /// <summary>For checks: the pick chips on the deck tiles now (slot index → "✓" or "!"), read from the drawn tiles.</summary>
        public Dictionary<int, string> DebugPickChips()
        {
            var chips = new Dictionary<int, string>();
            foreach (var d in _deckViews)
            {
                if (d.view == null || d.section == DeckSection.Side) continue;
                int slot = d.section == DeckSection.Main ? d.index : _deck.Main.Count + d.index;
                if (d.view.transform.Find("PickChip") != null) chips[slot] = "✓";
                else if (d.view.transform.Find("PickWarn") != null) chips[slot] = "!";
            }
            return chips;
        }
        /// <summary>For checks: whether the reading view's facts box overlaps the Your copies tab's bottom line or Clear picks (world rects; false when either isn't shown).</summary>
        public bool DebugFactsOverlap()
        {
            var facts = _reading?.Find("Panel/Facts") as RectTransform;
            if (facts == null || _copiesView == null || !_copiesView.gameObject.activeInHierarchy) return false;
            var corners = new Vector3[4];
            Rect Of(RectTransform rt) { rt.GetWorldCorners(corners); return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y); }
            var f = Of(facts);
            bool Hits(RectTransform? rt) => rt != null && rt.gameObject.activeInHierarchy && Of(rt).Overlaps(f);
            return Hits(_copiesBottom?.rectTransform) || Hits(_clearPicks != null ? (RectTransform)_clearPicks.transform : null) || Hits(_copiesViewport);
        }

        /// <summary>For checks: the reading view's facts box and key hint as shown, without markup.</summary>
        public (string facts, string hint) DebugReadingFacts => _reading == null ? ("", "")
            : (System.Text.RegularExpressions.Regex.Replace(_reading.Find("Panel/Facts")?.GetComponent<Text>()?.text ?? "", "<.*?>", ""), _readingHint?.text ?? "");
        /// <summary>For checks: Remove one on a card (its last copy in the deck), as the left column's button does.</summary>
        public void DebugRemoveCard(uint code) => RemoveOne(code);
        /// <summary>For checks: the tab's Clear picks, as its click does.</summary>
        public void DebugClearPicks() { if (_clearPicks != null && _clearPicks.gameObject.activeSelf) _clearPicks.onClick.Invoke(); }

        /// <summary>For checks: opens the reading view on Your copies for the selected card (as the Copies button does).</summary>
        public bool DebugOpenCopies()
        {
            if (_selected == null || _copiesButton == null || !_copiesButton.gameObject.activeInHierarchy) return false;
            OpenCopies(_selected);
            return DebugCopiesTab;
        }
    }
}
