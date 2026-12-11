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
        private ScrollRect _activeScroll = null!;
        private GameObject _activeLeft = null!, _activeRight = null!;

        private void BuildSearch()
        {
            var T = UiTheme.Current;
            _searchField = Ui.Input(Box(_root, 1410, 10, 406, 40), "search: name, text, lv8, atk>2000, @archetype...", UiTheme.Size(TextRole.Small),
                v => { _query = v; RunSearch(); });
            _searchField.onSubmit.AddListener(_ => SearchEntered());
            // Where the box's plain words look: Name + text, Name, Text (click: the next, right-click: the previous).
            var mode = Box(_root, 1820, 10, 90, 40);
            Ui.Image(mode, T.Inset);
            _modeLabel = Ui.Text(mode, "", TextRole.Caption, T.Text);
            _modeLabel.supportRichText = true;
            Ui.Clickable(mode, () => CycleMode(+1), () => CycleMode(-1), style: HoverStyle.Button);
            _searchLayout.Add(("search box", (RectTransform)_searchField.transform));
            _searchLayout.Add(("mode switch", mode));
            var modeTip = mode.gameObject.AddComponent<TipOnHover>();
            modeTip.Title = "Where words look";
            modeTip.Body = "Name + text: a card's name or its text. Name: the name only. Text: the card text only (both effects of a Pendulum monster).\n\n"
                           + "Typed prefixes ignore it: name:word or $word, text:word, pend:word (the Pendulum Effect).";
            for (int i = 0; i < ChipLabels.Length; i++)
            {
                int chip = i;
                var rt = Box(_root, 1410 + (i % 5) * 101, 56 + (i / 5) * 30, 97, 26);
                _chipImages.Add(Ui.Image(rt, ChipColor(i, false)));
                var icon = Box(rt, 4, 3, 20, 20).gameObject.AddComponent<RawImage>();
                icon.texture = Icons.For(ChipIcons[i]);
                icon.raycastTarget = false;
                // Chips at Label (Barlow Condensed), shrinking to the floor in their box (the rects as before).
                var label = Ui.Text(Box(rt, 26, 0, 69, 26), ChipLabels[i], TextRole.Label, T.Text, TextAnchor.MiddleLeft);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = UiTheme.Floor;
                label.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
                label.raycastTarget = false;
                Ui.Clickable(rt, () => ToggleChip(chip));
                _searchLayout.Add(($"chip {ChipLabels[i]}", rt));
            }
            var pickers = new[] { KindOptions.Length, AttributeOptions.Length, TypeOptions.Length, LevelOptions.Length, SortOptions.Length };
            for (int i = 0; i < pickers.Length; i++)
            {
                int picker = i, count = pickers[i];
                // Five 85 px pickers; the More button takes the row's right 60 px.
                var rt = Box(_root, 1410 + i * 88, 118, 85, 28);
                Ui.Image(rt, T.Inset);
                _pickLabels[i] = Ui.Text(rt, "", TextRole.Label, T.Text);
                _pickLabels[i].resizeTextForBestFit = true;
                _pickLabels[i].resizeTextMinSize = UiTheme.Floor;
                _pickLabels[i].resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                Ui.Clickable(rt, () => { _picks[picker] = (_picks[picker] + 1) % count; RunSearch(); },
                    () => { _picks[picker] = (_picks[picker] - 1 + count) % count; RunSearch(); });
                _searchLayout.Add(($"picker {i + 1}", rt));
            }
            BuildMoreButton(1850, 118, 60, 28);
            _resultCount = Label(1410, 152, 90, 26, "", 13);
            // "13,925 cards": the real count shrinks to fit rather than run under the active row.
            _resultCount.resizeTextForBestFit = true;
            _resultCount.resizeTextMinSize = UiTheme.Floor;
            _resultCount.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            _searchLayout.Add(("More button", _moreFill.rectTransform));
            _searchLayout.Add(("count", _resultCount.rectTransform));
            // The active filters: a window onto a row that scrolls sideways (the wheel, a drag, or the ‹ › ends) when it runs long.
            _activeRow = Box(_root, 1500, 152, 300, 26);
            Ui.Image(_activeRow, new Color(0, 0, 0, 0)); // takes the wheel between the chips
            _activeRow.gameObject.AddComponent<RectMask2D>();
            _activeContent = Box(_activeRow, 0, 0, 300, 26);
            _activeScroll = _activeRow.gameObject.AddComponent<ScrollRect>();
            _activeScroll.viewport = _activeRow;
            _activeScroll.content = _activeContent;
            _activeScroll.horizontal = true;
            _activeScroll.vertical = false;
            _activeScroll.movementType = ScrollRect.MovementType.Clamped;
            _activeScroll.inertia = false;
            _activeScroll.scrollSensitivity = 24;
            _activeScroll.onValueChanged.AddListener(_ => ShowActiveEnds());
            _activeLeft = ActiveEnd(0, "‹", -1).gameObject;
            _activeRight = ActiveEnd(286, "›", +1).gameObject;
            // The scope: click for the next, right-click for the previous (as the pickers do).
            var owned = Box(_root, 1806, 152, 104, 26);
            Ui.Image(owned, T.Button);
            _ownedLabel = Ui.Text(owned, "", TextRole.Caption, T.Text);
            _ownedLabel.resizeTextForBestFit = true;
            _ownedLabel.resizeTextMinSize = UiTheme.Floor;
            _ownedLabel.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            Ui.Clickable(owned, () => CycleScope(+1), () => CycleScope(-1), style: HoverStyle.Button);
            _ownedToggle = owned.gameObject;
            _resultsLayer = Box(_root, 1410, 184, 500, 5 * 150);
            _searchLayout.Add(("active row", _activeRow));
            _searchLayout.Add(("scope", owned));
            _searchLayout.Add(("results grid", _resultsLayer));
            // An empty Seen in duels / Recently viewed says how it fills.
            _emptyNote = Label(1430, 260, 460, 80, "", 15, TextAnchor.UpperCenter);
            _emptyNote.color = T.TextSoft;
            _emptyNote.raycastTarget = false;
            BuildNoMatch(); // "No cards match." with what's on and Clear all (DeckEditor.Filters)
            var prev = Button(1410, 940, 100, 32, "< Prev", () => { _page--; ShowResults(); });
            _pageLabel = Label(1514, 940, 292, 32, "", 14, TextAnchor.MiddleCenter);
            var next = Button(1810, 940, 100, 32, "Next >", () => { _page++; ShowResults(); });
            _searchLayout.Add(("Prev", (RectTransform)prev.transform));
            _searchLayout.Add(("page", _pageLabel.rectTransform));
            _searchLayout.Add(("Next", (RectTransform)next.transform));
            var cmd = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "Cmd" : "Ctrl";
            // Three lines at Caption (four at 13 before the type scale): the keys line shortened.
            var help = Label(1410, 980, 500, 90, "Click a card to see it, again to add it (or, in your deck, to take it out).\n"
                + "Shift+click: at once. Right-click: Side Deck. Drag cards anywhere.\n"
                + $"Enter add · Del remove · {cmd}+S save · {cmd}+Z undo · {cmd}+F or / search · Esc back",
                14, TextAnchor.UpperLeft);
            help.color = T.Caption.WithAlpha(0.55f);
            _help = help;
            _searchLayout.Add(("help", help.rectTransform));
            BuildMorePanel(); // over the grid, so it's built after it (DeckEditor.Filters)
        }

        /// <summary>One end of the active filter row: shown when the row runs on that way; a click scrolls it.</summary>
        private RectTransform ActiveEnd(float x, string glyph, int way)
        {
            var T = UiTheme.Current;
            var rt = Box(_activeRow, x, 0, 14, 26);
            Ui.Image(rt, T.Panel.WithAlpha(0.92f));
            Ui.Text(rt, glyph, TextRole.Small, T.Text).raycastTarget = false;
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

        private void ShowResults()
        {
            var T = UiTheme.Current;
            for (int i = _resultsLayer.childCount - 1; i >= 0; i--) Destroy(_resultsLayer.GetChild(i).gameObject);
            _resultViews.Clear();
            int pages = Math.Max(1, (_results.Count + ResultsPerPage - 1) / ResultsPerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            // The real count, and past 2,000 that only the first 2,000 are on the pages.
            _resultCount.text = CardsWord(_found);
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
                var view = CardView.Create(_resultsLayer, new Vector2(cx, cy), ResultCard, card, shown, 0, true, null, offField: true, highlight: copies > 0, fit: CardFit.Badged);
                view.EditorMode(button => ClickResult(info, i, button));
                _resultViews.Add((Banlist.BaseCode(info.Code, _cards), view, Math.Max(0, Math.Min(2, (ownedCopies?.Count ?? 0) - 1)), new Vector2(cx, cy)));
                if (ownedCopies is { Count: > 0 } && ownedCopies[0].IsSlab) SlabView.RimGlass(_resultsLayer, new Vector2(cx, cy), ResultCard, view);
                if (allowed < 3) Badge(view.transform, allowed == 0 ? "X" : allowed.ToString(), allowed == 0 ? Ui.Hex("#D9433F") : Ui.Hex("#E3A21A"));
                int ownCount = OwnedCards?.Count(Banlist.BaseCode(info.Code, _cards)) ?? 3;
                if (_favorites.Contains(Banlist.BaseCode(info.Code, _cards)))
                {
                    var star = Ui.Placed("Favorite", view.transform, new Vector2(ResultCard.x / 2 - 12, ResultCard.y / 2 - 12), new Vector2(22, 22)).gameObject.AddComponent<RawImage>();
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
                    Typography.Strong(Ui.Text(tag, $"x{copies}", TextRole.Caption, CardView.Actionable));
                }
                // Under the card: how many you own (campaign), or its kind.
                var under = OwnedCards != null && allowed > 0
                    ? (ownCount == 0 ? $"<color={T.BadHex}>not owned</color>"
                        : $"<color={T.InfoSoftHex}>own {ownCount}</color>" + (ownedCopies is { Count: > 0 } c0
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
                    var line = Ui.Text(Ui.Placed("Under", _resultsLayer, new Vector2(cx, cy - ResultCard.y / 2 - 10), new Vector2(98, 18)), under, TextRole.Caption,
                        T.TextMuted);
                    line.supportRichText = true;
                    line.raycastTarget = false;
                    Ui.OneLine(line); // "own 2 · ◆ Near Mint" ends in "…" past the tile's width (the detail has the copy whole)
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
            return on ? c : Color.Lerp(UiTheme.Current.ButtonOff, c, 0.35f);
        }

        /// <summary>For checks: whether the help, its keys line and the pad legend show.</summary>
        // stage 2 stub (part 2C fills it): today's help and keys line always show; no pad legend in the column
        public (bool help, bool keysLine, bool padLegend) DebugHints => (true, true, false);

        /// <summary>For checks: every clickable of the base screen, in canvas units.</summary>
        // stage 2 stub (part 2C fills it)
        public List<(string what, Rect rect)> DebugTargets() => new List<(string what, Rect rect)>();

        /// <summary>
        /// Hints for the last input only (EDITOR-REDESIGN-SPEC 4.12): the help lines and the keys line show after the mouse or
        /// the keyboard, the controller's line after the pad. Run once a frame from Update.
        /// </summary>
        // stage 2 stub (part 2C fills it)
        private void UpdateHints() { }
    }
}
