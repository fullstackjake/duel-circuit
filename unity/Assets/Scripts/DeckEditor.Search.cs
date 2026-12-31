using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using Ygo.Engine.Interactive;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The editor's search column (EDITOR-REDESIGN-SPEC 5.2, part 2-0): the search box, chips, pickers, the active filter row,
    /// the results grid and its pages, and the help under it.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private static readonly Vector2 ResultCard = new Vector2(88, 128);
        private static readonly string[] ChipIcons = { "hand", "search", "activate", "special", "summon", "removal", "removal", "negate", "flip", "removal" };
        private static readonly string[] ChipColors = { "#3F8FB0", "#4F8A5A", "#3F7FB0", "#7B5FC0", "#5F7FC0", "#B04A3F", "#A0506A", "#8A6A2F", "#6A7F9A", "#B0603F" };
        /// <summary>The pickers' pad ids (s:pick-kind...; EDITOR-REDESIGN-SPEC 6.2), in _picks' order.</summary>
        private static readonly string[] PickIds = { "kind", "attribute", "type", "level", "sort" };
        private ScrollRect _activeScroll = null!;
        private GameObject _activeLeft = null!, _activeRight = null!;
        /// <summary>The role chips' labels and icons (an icon is null where the label needs the chip's whole width).</summary>
        private readonly List<Text> _chipLabels = new List<Text>();
        private readonly List<RawImage?> _chipIcons = new List<RawImage?>();
        /// <summary>The keys line in the hint strip (EDITOR-REDESIGN-SPEC 4.5, 4.12).</summary>
        private Text? _keysLine;
        /// <summary>The Text size the help and the keys line were last fitted at (-1: not yet).</summary>
        private float _hintsScale = -1;

        /// <summary>The three help lines (EDITOR-REDESIGN-SPEC 4.5), the same in free play and the campaign.</summary>
        private const string HelpLines = "Click a card to see it. Click it again to add it.\n"
                                         + "In your deck, click it again to take it out. Drag works too.\n"
                                         + "Right-click: Side Deck. Shift+click: at once.";

        /// <summary>The keys line (Cmd on a Mac, Ctrl elsewhere).</summary>
        private static string KeysLine
        {
            get
            {
                var cmd = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "Cmd" : "Ctrl";
                return $"Enter add · Del remove · {cmd}+S save · {cmd}+Z undo · {cmd}+F or / search · Esc back";
            }
        }

        /// <summary>What DebugHelp returns (DeckEditor.Keys): the help lines as shown, a newline, then the keys line as shown.</summary>
        internal string HelpWithKeys => (_help != null ? _help.text : "") + "\n" + (_keysLine != null ? _keysLine.text : "");

        private void BuildSearch()
        {
            var T = UiTheme.Current;
            _searchField = Ui.Input(Box(_root, 1410, 10, 406, 40), "search: name, text, lv8, atk>2000, @archetype...", EditorType.Size(TextRole.Body),
                v => { _query = v; RunSearch(); });
            if (!PaletteMutant.Is("typed")) _searchField.SetTextWithoutNotify(_query); // (built again: the list is still filtered by it)
            _searchField.onSubmit.AddListener(_ => SearchEntered());
            // Where the box's plain words look: Name + text, Name, Text (click: the next, right-click: the previous).
            var mode = Box(_root, 1820, 10, 90, 40);
            mode.name = "#mode"; // its pad key, s:mode (DeckEditor.Pad)
            Ui.Image(mode, T.Inset);
            // Two lines at the floor in the button's 40: the condensed face, lines a little closer, never clipped.
            _modeLabel = Ui.Text(mode, "", TextRole.Label, T.Text);
            _modeLabel.fontSize = EditorType.Floor;
            _modeLabel.lineSpacing = 0.85f;
            _modeLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _modeLabel.supportRichText = true;
            Ui.Clickable(mode, () => CycleMode(+1), () => CycleMode(-1), style: HoverStyle.Button);
            _searchLayout.Add(("search box", (RectTransform)_searchField.transform));
            _searchLayout.Add(("mode switch", mode));
            var modeTip = mode.gameObject.AddComponent<TipOnHover>();
            modeTip.Title = "Where words look";
            modeTip.Body = "Name + text: a card's name or its text. Name: the name only. Text: the card text only (both effects of a Pendulum monster).\n\n"
                           + "Typed prefixes ignore it: name:word or $word, text:word, pend:word (the Pendulum Effect).";
            // The role chips (EDITOR-REDESIGN-SPEC 4.11): 97x36, two rows at 56 and 96; neutral when off, their colour when on.
            float chipH = Mutant("targets:chip26") ? 26 : 36;
            var chipFace = Typography.Font(Typography.FaceOf(TextRole.Label));
            for (int i = 0; i < ChipLabels.Length; i++)
            {
                int chip = i;
                var rt = Box(_root, 1410 + (i % 5) * 101, 56 + (i / 5) * 40, 97, chipH);
                rt.name = "#chip-" + ChipTokens[i]; // its pad key, s:chip-<token>
                _chipImages.Add(Ui.Image(rt, ChipColor(i, false)));
                // A label that doesn't fit its 71 at the floor gives up the icon and takes the chip's 89; it never goes under 18.
                bool withIcon = Ui.LineWidth(ChipLabels[i], chipFace, EditorType.Floor) <= 71;
                RawImage? icon = null;
                if (withIcon)
                {
                    icon = Box(rt, 4, (chipH - 18) / 2, 18, 18).gameObject.AddComponent<RawImage>();
                    icon.texture = Icons.For(ChipIcons[i]);
                    icon.color = T.TextSoft;
                    icon.raycastTarget = false;
                }
                var label = Ui.Text(withIcon ? Box(rt, 24, 0, 71, chipH) : Box(rt, 4, 0, 89, chipH), ChipLabels[i], TextRole.Label, T.TextSoft,
                    withIcon ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = EditorType.Floor;
                label.resizeTextMaxSize = EditorType.Size(TextRole.Label);
                label.raycastTarget = false;
                _chipLabels.Add(label);
                _chipIcons.Add(icon);
                Ui.Clickable(rt, () => ToggleChip(chip));
                _searchLayout.Add(($"chip {ChipLabels[i]}", rt));
            }
            var pickers = new[] { KindOptions.Length, AttributeOptions.Length, TypeOptions.Length, LevelOptions.Length, SortOptions.Length };
            for (int i = 0; i < pickers.Length; i++)
            {
                int picker = i, count = pickers[i];
                // Five 85x36 pickers, each ending in "▼"; the More button takes the row's right 60 px.
                var rt = Box(_root, 1410 + i * 88, 136, 85, 36);
                rt.name = "#pick-" + PickIds[i]; // its pad key, s:pick-<id>
                Ui.Image(rt, T.Inset);
                // The label first: the checks and the pad read a button's first Text as its label.
                _pickLabels[i] = Ui.Text(Box(rt, 0, 0, 67, 36), "", TextRole.Label, T.Text);
                _pickLabels[i].fontSize = EditorType.Size(TextRole.Label);
                var arrow = Ui.Text(Box(rt, 67, 0, 18, 36), "▼", EditorType.Floor, T.TextSoft); // (Noto Sans Symbols 2 draws it)
                arrow.name = "Arrow";
                arrow.horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Clickable(rt, () => { _picks[picker] = (_picks[picker] + 1) % count; RunSearch(); },
                    () => { _picks[picker] = (_picks[picker] - 1 + count) % count; RunSearch(); });
                _searchLayout.Add(($"picker {i + 1}", rt));
            }
            BuildMoreButton(1850, 136, 60, 36);
            _resultCount = Label(1410, 176, 90, 36, "", 18);
            // "13,925 cards" at the floor, condensed so the real count fits before the active row (ShowResults cuts past it).
            _resultCount.font = Typography.Font(Face.Condensed);
            _resultCount.fontSize = EditorType.Floor;
            _searchLayout.Add(("More button", _moreFill.rectTransform));
            _searchLayout.Add(("count", _resultCount.rectTransform));
            // The active filters: a window onto a row that scrolls sideways (the wheel, a drag, or the ‹ › ends) when it runs long.
            _activeRow = Box(_root, 1500, 176, 300, 36);
            Ui.Image(_activeRow, new Color(0, 0, 0, 0)); // takes the wheel between the chips
            _activeRow.gameObject.AddComponent<RectMask2D>();
            _activeContent = Box(_activeRow, 0, 0, 300, 36);
            _activeScroll = _activeRow.gameObject.AddComponent<ScrollRect>();
            _activeScroll.viewport = _activeRow;
            _activeScroll.content = _activeContent;
            _activeScroll.horizontal = true;
            _activeScroll.vertical = false;
            _activeScroll.movementType = ScrollRect.MovementType.Clamped;
            _activeScroll.inertia = false;
            _activeScroll.scrollSensitivity = 24;
            _activeScroll.onValueChanged.AddListener(_ => ShowActiveEnds());
            _activeLeft = ActiveEnd(0, "‹", -1, "#activeleft").gameObject;
            _activeRight = ActiveEnd(264, "›", +1, "#activeright").gameObject;
            // The scope: click for the next, right-click for the previous (as the pickers do).
            var owned = Box(_root, 1806, 176, 104, 36);
            owned.name = "#scope"; // its pad key, s:scope
            Ui.Image(owned, T.Button);
            _ownedLabel = Ui.Text(owned, "", TextRole.Label, T.Text);
            _ownedLabel.fontSize = EditorType.Size(TextRole.Label);
            Ui.Clickable(owned, () => CycleScope(+1), () => CycleScope(-1), style: HoverStyle.Button);
            _ownedToggle = owned.gameObject;
            _resultsLayer = Box(_root, 1410, 216, 500, 5 * 150);
            _searchLayout.Add(("active row", _activeRow));
            _searchLayout.Add(("scope", owned));
            _searchLayout.Add(("results grid", _resultsLayer));
            // An empty Seen in duels / Recently viewed says how it fills.
            _emptyNote = Label(1430, 292, 460, 80, "", 18, TextAnchor.UpperCenter);
            _emptyNote.fontSize = EditorType.Floor;
            _emptyNote.color = T.TextSoft;
            _emptyNote.raycastTarget = false;
            BuildNoMatch(); // "No cards match." with what's on and Clear all (DeckEditor.Filters)
            var prev = Button(1410, 970, 100, 36, "< Prev", () => { _page--; ShowResults(); });
            prev.name = "#prev"; // its pad key, s:prev
            _pageLabel = Label(1514, 970, 292, 36, "", 18, TextAnchor.MiddleCenter);
            _pageLabel.fontSize = EditorType.Floor;
            var next = Button(1810, 970, 100, 36, "Next >", () => { _page++; ShowResults(); });
            next.name = "#next"; // its pad key, s:next
            _searchLayout.Add(("Prev", (RectTransform)prev.transform));
            _searchLayout.Add(("page", _pageLabel.rectTransform));
            _searchLayout.Add(("Next", (RectTransform)next.transform));
            // The help (EDITOR-REDESIGN-SPEC 4.5): three lines at full contrast; the keys line sits in the hint strip under the
            // middle column (4.12). Both are reading text: Text size scales them, and they fit back to 18 in their boxes.
            var help = Ui.Text(Box(_root, 1410, 1010, 500, 66), HelpLines, TextRole.Body, Mutant("help:dim") ? T.Caption.WithAlpha(0.55f) : T.TextSoft,
                TextAnchor.UpperLeft);
            help.name = "Help";
            _help = help;
            _searchLayout.Add(("help", help.rectTransform));
            _keysLine = Ui.Text(Box(_root, 410, 1046, 980, 30), KeysLine, TextRole.Small, T.TextSoft, TextAnchor.MiddleCenter);
            _keysLine.name = "KeysLine";
            FitHints();
            BuildMorePanel(); // over the grid, so it's built after it (DeckEditor.Filters)
        }

        /// <summary>One end of the active filter row (36x36): shown when the row runs on that way; a click scrolls it.</summary>
        private RectTransform ActiveEnd(float x, string glyph, int way, string id)
        {
            var T = UiTheme.Current;
            var rt = Box(_activeRow, x, 0, 36, 36);
            rt.name = id; // its pad key, s:activeleft / s:activeright
            Ui.Image(rt, T.Panel.WithAlpha(0.92f));
            Ui.Text(rt, glyph, EditorType.Size(TextRole.Label), T.Text).raycastTarget = false;
            Ui.Clickable(rt, () =>
            {
                float room = Mathf.Max(0, _activeContent.rect.width - _activeRow.rect.width);
                if (room <= 0) return;
                _activeScroll.horizontalNormalizedPosition = Mathf.Clamp01(_activeScroll.horizontalNormalizedPosition + way * 150 / room);
            });
            return rt;
        }

        /// <summary>The ‹ › ends show only where the active row has more to scroll to.</summary>
        private void ShowActiveEnds()
        {
            if (_activeLeft == null || _activeRight == null) return; // (while the row is being built)
            float room = _activeContent.sizeDelta.x - 300;
            float x = -_activeContent.anchoredPosition.x;
            _activeLeft.SetActive(room > 0.5f && x > 0.5f);
            _activeRight.SetActive(room > 0.5f && x < room - 0.5f);
            _activeLeft.transform.SetAsLastSibling();
            _activeRight.transform.SetAsLastSibling();
        }

        /// <summary>
        /// The search column's controls after the filters change (from ShowMoreButton, the end of ShowActiveFilters): the role chips
        /// off or on, the pickers' and the scope's labels on one line in their boxes, and the active row's chips 36 tall.
        /// </summary>
        private void ShowSearchControls()
        {
            var T = UiTheme.Current;
            for (int i = 0; i < _chipImages.Count && i < _chipLabels.Count; i++)
            {
                bool on = _chips.Contains(i);
                _chipImages[i].color = ChipColor(i, on);
                _chipLabels[i].color = on ? Color.white : T.TextSoft;
                if (_chipIcons[i] is RawImage icon) icon.color = on ? Color.white : T.TextSoft;
            }
            // Fixed labels (they don't scale): 20, down to 18, then cut with "…" and the whole label on hover. The Sort picker
            // shows its value alone ("Best match ▼"); the plain "Sort" stays until one is picked.
            for (int i = 0; i < _pickLabels.Length; i++)
                if (_pickLabels[i] is Text label)
                {
                    var full = WholeLabel(label);
                    if (i == 4 && full.StartsWith("Sort: ", StringComparison.Ordinal)) full = full.Substring(6);
                    FitLabelWithTip(label, full, PickTitles[i]);
                }
            if (_ownedLabel != null) FitLabelWithTip(_ownedLabel, WholeLabel(_ownedLabel), "Where it looks");
            // The active row's chips (made in ShowActiveFilters) to the row's 36: a target the pointer and the pad can take.
            if (_activeContent != null)
            {
                foreach (Transform child in _activeContent)
                {
                    if (!(child is RectTransform rt) || rt.sizeDelta.y >= 36) continue;
                    float old = rt.sizeDelta.y;
                    rt.sizeDelta = new Vector2(rt.sizeDelta.x, 36);
                    // Top-left placed parts (the duel picker's label, divider and ▾) grow with it or move to its middle.
                    foreach (Transform part in rt)
                        if (part is RectTransform p && p.anchorMin == p.anchorMax)
                        {
                            if (Mathf.Abs(p.sizeDelta.y - old) < 0.5f) p.sizeDelta = new Vector2(p.sizeDelta.x, 36);
                            else p.anchoredPosition -= new Vector2(0, (36 - old) / 2);
                        }
                }
                if (_activeContent.sizeDelta.y < 36) _activeContent.sizeDelta = new Vector2(_activeContent.sizeDelta.x, 36);
            }
        }

        /// <summary>The pickers' tooltip titles, in _picks' order.</summary>
        private static readonly string[] PickTitles = { "Kind", "Attribute", "Type", "Level", "Sort" };
        /// <summary>Each fitted label's whole text and what it showed after the fit (a label not set again since keeps its whole text).</summary>
        private readonly Dictionary<Text, (string full, string shown)> _wholeLabels = new Dictionary<Text, (string, string)>();

        /// <summary>The label's whole text: what was last set on it, or, while it still shows its own fit, the text before the cut.</summary>
        private string WholeLabel(Text t) =>
            _wholeLabels.TryGetValue(t, out var w) && w.shown == t.text ? w.full : t.text;

        /// <summary>
        /// A fixed label on one line (20, down to 18, then "…"); cut, the button it sits on says the whole label on hover; whole,
        /// no tooltip.
        /// </summary>
        private void FitLabelWithTip(Text t, string full, string title)
        {
            FitOneLine(t, full, EditorType.Size(TextRole.Label));
            _wholeLabels[t] = (full, t.text);
            bool cut = t.text != full;
            var on = t.transform.parent != null ? t.transform.parent.gameObject : t.gameObject; // the clickable box
            var tip = on.GetComponent<TipOnHover>();
            if (cut && tip == null) tip = on.AddComponent<TipOnHover>();
            if (tip == null) return;
            tip.Title = title;
            tip.Body = full;
            tip.enabled = cut;
        }

        /// <summary>One line in the text's box: <paramref name="max"/>, down to the floor, then cut with "…" (Ui.OneLine).</summary>
        private static void FitOneLine(Text t, string full, int max)
        {
            t.resizeTextForBestFit = false;
            t.fontSize = OneLineMax(t, max);
            t.text = full;
            Ui.OneLine(t, EditorType.Floor);
        }

        /// <summary>
        /// The largest size from <paramref name="max"/> down to the floor at which one line fits the text's box by height (a line
        /// taller than a Truncate box isn't drawn at all); the floor when none does, the line then drawn past the box, not lost.
        /// </summary>
        private static int OneLineMax(Text t, int max)
        {
            float room = t.rectTransform.rect.height;
            if (room <= 0) return max;
            var settings = t.GetGenerationSettings(new Vector2(float.MaxValue, 0));
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var gen = t.cachedTextGeneratorForLayout;
            for (int size = Mathf.Max(max, EditorType.Floor); size > EditorType.Floor; size--)
            {
                settings.fontSize = size;
                if (gen.GetPreferredHeight("Ag", settings) / t.pixelsPerUnit <= room + 0.5f) return size;
            }
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return EditorType.Floor;
        }

        /// <summary>
        /// A block of lines in its box: <paramref name="max"/>, down to the floor while it doesn't fit, then cut with "…" at the
        /// floor. True when it was cut.
        /// </summary>
        private static bool FitBlock(Text t, string full, int max)
        {
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow; // measured here: what's shown always fits
            var box = t.rectTransform.rect.size;
            var settings = t.GetGenerationSettings(new Vector2(box.x, 0));
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var gen = t.cachedTextGeneratorForLayout;
            float Height(string s, int size) { settings.fontSize = size; return gen.GetPreferredHeight(s, settings) / t.pixelsPerUnit; }
            for (int size = Mathf.Max(max, EditorType.Floor); size >= EditorType.Floor; size--)
                if (Height(full, size) <= box.y + 1f) { t.fontSize = size; t.text = full; return false; }
            t.fontSize = EditorType.Floor;
            int n = full.Length;
            while (n > 1 && Height(full.Substring(0, n).TrimEnd() + "…", EditorType.Floor) > box.y + 1f) n--;
            t.text = full.Substring(0, n).TrimEnd() + "…";
            return true;
        }

        /// <summary>The help and the keys line at the Text size now: reading size, fitted back to 18, cut with "…" and a tooltip.</summary>
        private void FitHints()
        {
            _hintsScale = FxSettings.TextScale;
            if (_help != null)
            {
                var helpLines = InCapsule ? CapsuleHelpLines : HelpLines; // (a capsule has no Side Deck: DeckEditor.Capsule)
                bool cut = FitBlock(_help, helpLines, EditorType.Reading(18));
                HintTip(_help, cut, "Mouse", helpLines);
            }
            if (_keysLine != null)
            {
                FitOneLine(_keysLine, KeysLine, EditorType.Reading(18));
                HintTip(_keysLine, _keysLine.text != KeysLine, "Keys", KeysLine);
            }
        }

        /// <summary>A cut hint says itself whole on hover.</summary>
        private static void HintTip(Text t, bool cut, string title, string body)
        {
            var tip = t.GetComponent<TipOnHover>();
            if (cut && tip == null) tip = t.gameObject.AddComponent<TipOnHover>();
            if (tip != null)
            {
                tip.Title = title;
                tip.Body = body;
                tip.enabled = cut;
            }
            t.raycastTarget = cut;
        }

        private void ShowResults()
        {
            var T = UiTheme.Current;
            for (int i = _resultsLayer.childCount - 1; i >= 0; i--) Destroy(_resultsLayer.GetChild(i).gameObject);
            _resultViews.Clear();
            int pages = Math.Max(1, (_results.Count + ResultsPerPage - 1) / ResultsPerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            // The real count, and past 2,000 that only the first 2,000 are on the pages.
            FitOneLine(_resultCount, CardsWord(_found), EditorType.Floor);
            _pageLabel.text = $"{_page + 1} / {pages}" + (_found > MaxShown ? $" · first {MaxShown.ToString("N0", CultureInfo.InvariantCulture)}" : "");
            var limits = _banlists[_banIndex];
            ResultUnders.Clear();
            for (int slot = 0; slot < ResultsPerPage; slot++)
            {
                int i = _page * ResultsPerPage + slot;
                if (i >= _results.Count) break;
                var info = _results[i];
                var shown = Resolve(info);
                // A grid of cards: 5 across, the cell's top-left from the panel's top-left.
                float cx = (slot % ResultColumns) * 100 + 50 - 250, cy = 375 - (slot / ResultColumns) * 150 - ResultCard.y / 2 - 2;
                int copies = CopiesInDeck(info.Code);
                int allowed = limits.Allowed(info.Code, _cards);
                var card = new FieldCard
                {
                    Code = shown.Code, Type = shown.Type, Level = shown.Level, Rank = shown.Level, Attack = shown.Attack,
                    Defense = shown.Defense, LinkRating = shown.Level, Position = Ygo.Engine.Position.FaceUpAttack, IsPublic = true,
                };
                // Your copies past the first: a plate behind the card for each, so a stack reads as "more than one".
                var ownedCopies = OwnedCards?.CopiesOf(Banlist.BaseCode(info.Code, _cards));
                for (int extra = Math.Min(2, (ownedCopies?.Count ?? 0) - 1); extra >= 1; extra--)
                {
                    var plate = Ui.Placed("Copy", _resultsLayer, new Vector2(cx + 4 * extra, cy - 2 * extra), ResultCard);
                    Ui.Image(plate, Ui.Hex("#4A5468")).raycastTarget = false; // theme: kept, copy plates are part of the card stack
                    Ui.Image(Ui.Placed("Fill", plate, Vector2.zero, ResultCard - new Vector2(2, 2)), Ui.Hex("#2A3142")).raycastTarget = false;
                }
                // Your best copy in a slab: the case's rim around the card.
                if (ownedCopies is { Count: > 0 } && ownedCopies[0].IsSlab)
                {
                    var rim = Ui.Placed("SlabRimHolder", _resultsLayer, new Vector2(cx, cy), ResultCard);
                    SlabView.Rim(rim, Vector2.zero, ResultCard);
                }
                // Click to focus, the focused one again to add, right-click to the Side Deck (DeckEditor.Focus); pointing only lifts it.
                var view = CardView.Create(_resultsLayer, new Vector2(cx, cy), ResultCard, card, shown, 0, true, null, offField: true, highlight: false, fit: CardFit.Badged);
                view.EditorMode(button => ClickResult(info, i, button));
                _resultViews.Add((Banlist.BaseCode(info.Code, _cards), view, Math.Max(0, Math.Min(2, (ownedCopies?.Count ?? 0) - 1)), new Vector2(cx, cy)));
                if (ownedCopies is { Count: > 0 } && ownedCopies[0].IsSlab) SlabView.RimGlass(_resultsLayer, new Vector2(cx, cy), ResultCard, view);
                if (allowed < 3) Badge(view.transform, allowed == 0 ? "X" : allowed.ToString(), allowed == 0 ? Ui.Hex("#D9433F") : Ui.Hex("#E3A21A"));
                KindLetter(view.transform, info.Code); // M / S / T / E in the top-right corner (DeckEditor.Deck; EDITOR-REDESIGN-SPEC 4.7)
                int ownCount = OwnedCards?.Count(Banlist.BaseCode(info.Code, _cards)) ?? 3;
                // (No stars in a capsule: favorites are off there, and yours say nothing about the pile. JAK-123.)
                if ((!InCapsule || CapsuleMutant("ed:star")) && _favorites.Contains(Banlist.BaseCode(info.Code, _cards)))
                {
                    // 22x22, 2 px left of the kind letter's 18x20 chip (which sits 2 px in from the top-right corner).
                    var star = Ui.Placed("Favorite", view.transform, new Vector2(ResultCard.x / 2 - 2 - 18 - 2 - 11, ResultCard.y / 2 - 2 - 11), new Vector2(22, 22)).gameObject.AddComponent<RawImage>();
                    star.texture = Icons.For("star");
                    star.color = Ui.Hex("#FFD24A"); // theme: kept, a badge on the card
                    star.raycastTarget = false;
                }
                // Not yours yet (there to discover): the face is shaded, the outline stays as bright as an owned card's.
                if (ownCount == 0 && view.transform.Find("Face") is Transform face)
                    Ui.Image(Ui.Stretched("Unowned", face, Vector2.zero, Vector2.one), new Color(0, 0, 0, 0.6f)).raycastTarget = false;
                if (copies > 0)
                {
                    var tag = Ui.Placed("InDeck", view.transform, new Vector2(ResultCard.x / 2 - 14, -ResultCard.y / 2 + 38), new Vector2(26, 22)); // above the stat strip
                    Ui.Image(tag, Ui.Hex("#13203A")).raycastTarget = false; // theme: kept, a badge on the card
                    var inDeck = Typography.Strong(Ui.Text(tag, $"x{copies}", TextRole.Caption, Ui.Hex("#FFFFFF"))); // theme: kept, a badge on the card
                    inDeck.fontSize = EditorType.Floor;
                    inDeck.horizontalOverflow = HorizontalWrapMode.Overflow;
                }
                // Under the card: how many you own (campaign; the grade is the left panel's, EDITOR-REDESIGN-SPEC 4.8), or its kind.
                var under = OwnedCards != null && allowed > 0
                    ? (ownCount == 0 ? $"<color={T.BadHex}>not owned</color>"
                        : $"<color={T.InfoSoftHex}>{(InCapsule ? "pile" : "own")} {ownCount}</color>" + (Mutant("caption:grade") && ownedCopies is { Count: > 0 } c0
                            ? $" · <color={Grades.Color(c0[0].Shown)}>{Grades.Glyph(c0[0].Shown)} {(c0[0].IsSlab ? Grades.Label(c0[0].Slab) : Grades.Word(c0[0].Shown))}</color>" : ""))
                    : allowed == 0 ? (limits.Whitelist ? $"<color={T.BadStrongHex}>not legal</color>" : $"<color={T.BadStrongHex}>Forbidden</color>") : shown.Name;
                // Seen in duels: who played it (the latest duel it was seen in, or the duel picked).
                if (_scope == ScopeSeen && (SeenDuel ?? _seenLog.LastSeenIn(Banlist.BaseCode(info.Code, _cards))) is SeenLog.Duel seenIn)
                    under = $"<color={T.InfoSoftHex}>vs {seenIn.Opponent}</color>";
                // (A plain face carries the card's name, so it isn't repeated under it; a picture doesn't, so its name stays under
                // the tile. What you own, a list's verdict, who played it, always stay.)
                bool underLine = under != shown.Name || !view.PlainFace;
                ResultUnders.Add((shown.Name, view.PlainFace, underLine ? under : null));
                if (underLine)
                {
                    // Reading text: 18 at Normal, scaled by Text size, back down to 18 in the tile's 98, then "…".
                    var line = Ui.Text(Ui.Placed("Under", _resultsLayer, new Vector2(cx, cy - ResultCard.y / 2 - 11), new Vector2(98, 22)), under, TextRole.Caption,
                        T.TextMuted);
                    line.supportRichText = true;
                    line.raycastTarget = false;
                    line.fontSize = OneLineMax(line, EditorType.Reading(18)); // the grid's pitch fixes the box: 18 at every Text size
                    Ui.OneLine(line, EditorType.Floor);
                }
                var drag = view.gameObject.AddComponent<DragSource>();
                drag.Began = p => { FocusResult(info, viewed: false); BeginDrag(info.Code, p); }; // a drag focuses the dragged card (not "viewed")
                drag.Moved = p => MoveDrag(p, fromDeck: false);
                drag.Dropped = p => DropResult(info, EndDrag(p));
            }
            ShowRing(); // the focused card's ring, if it's on this page (or in the deck)
        }

        /// <summary>For the checks: each result tile on the page, whether its face is plain, and the line under it (null: none).</summary>
        internal readonly List<(string name, bool plain, string? under)> ResultUnders = new List<(string, bool, string?)>();

        private static Color ChipColor(int chip, bool on)
        {
            var c = Ui.Hex(ChipColors[chip]);
            return on ? c : UiTheme.Current.Inset; // off: neutral (EDITOR-REDESIGN-SPEC 4.11); ShowSearchControls sets the label's colour
        }

        /// <summary>For checks: whether the help, its keys line and the pad's hint line show.</summary>
        public (bool help, bool keysLine, bool padLegend) DebugHints =>
            (_help != null && _help.gameObject.activeInHierarchy, _keysLine != null && _keysLine.gameObject.activeInHierarchy, PadLast);

        /// <summary>The pad was the last input (ControllerSupport shows its hint line, and hides it after the mouse).</summary>
        private static bool PadLast => ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive;

        /// <summary>
        /// For checks (EDITOR-REDESIGN-SPEC 7.2, S2-13): every clickable of the base screen, in canvas units from the layout's
        /// top-left: active, enabled Buttons, fields and other Selectables that take input, and click handlers (Clickable, card
        /// tiles). Panels that are closed are inactive, so their insides are left out.
        /// </summary>
        public List<(string what, Rect rect)> DebugTargets()
        {
            var targets = new List<(string what, Rect rect)>();
            if (_root == null) return targets;
            var seen = new HashSet<RectTransform>();
            foreach (var mb in _root.GetComponentsInChildren<MonoBehaviour>(false))
            {
                if (mb == null || !mb.isActiveAndEnabled) continue;
                if (mb is Selectable selectable) { if (!selectable.IsInteractable()) continue; }
                else if (!(mb is IPointerClickHandler)) continue;
                if (!(mb.transform is RectTransform rt) || !seen.Add(rt)) continue;
                if (rt.rect.width <= 0 || rt.rect.height <= 0) continue;
                targets.Add((TargetName(rt), LayoutRect(rt)));
            }
            return targets;
        }

        /// <summary>A target's name for a report: its pad id, a field's hint, a card tile, else its first words.</summary>
        private static string TargetName(RectTransform rt)
        {
            if (rt.name.Length > 1 && rt.name[0] == '#') return rt.name;
            if (rt.TryGetComponent<InputField>(out var field)) return "field:" + (field.placeholder is Text hint ? hint.text : rt.name);
            if (rt.TryGetComponent<CardView>(out _)) return "card " + rt.name;
            var words = rt.GetComponentInChildren<Text>()?.text;
            if (string.IsNullOrWhiteSpace(words)) return rt.name;
            words = System.Text.RegularExpressions.Regex.Replace(words!, "<.*?>", "").Replace("\n", " ").Trim();
            return words.Length > 40 ? words.Substring(0, 40) + "…" : words;
        }

        /// <summary>
        /// Hints for the last input only (EDITOR-REDESIGN-SPEC 4.12): the help lines and the keys line show after the mouse or
        /// the keyboard, the controller's line (ControllerSupport's own) after the pad. Run once a frame from Update: two bool
        /// compares, and a refit only when Text size changed.
        /// </summary>
        private void UpdateHints()
        {
            if (_help == null || _keysLine == null) return;
            if (!Mathf.Approximately(_hintsScale, FxSettings.TextScale)) FitHints();
            bool show = !PadLast || Mutant("hints:both");
            if (_help.gameObject.activeSelf != show) _help.gameObject.SetActive(show);
            if (_keysLine.gameObject.activeSelf != show) _keysLine.gameObject.SetActive(show);
        }
    }
}
