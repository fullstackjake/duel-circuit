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
    /// The docked pocket panel (ALBUM-UI section 4, 5.5, 12.5, 12.7): it follows the selection, never the hover. An owned
    /// card: a big face at the shown copy's look, the copy's facts, every version (the cursor's expanded to its copies), Find
    /// in packs, the wishlist and Related cards; a ghost: name, number, rarities, type and where to get it (never its text);
    /// a sealed pocket: nothing but its number; a theme's divider: the theme and its members. Enter (or a click) moves the
    /// keys into it, Esc gives them back.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private enum Focus { Pages, Panel, Related }
        /// <summary>The one line for packs not on sale yet (the Album names no sealed set, year, level or odds).</summary>
        private const string LaterLine = "Also in a pack that arrives later.";
        private Focus _focus = Focus.Pages;
        private readonly List<(RectTransform rt, Action enter, CardCopy? copy)> _panelRows = new List<(RectTransform, Action, CardCopy?)>();
        private int _panelCursor;
        private CardCopy? _shownCopy;
        private int _expanded = -1;
        private RectTransform? _panelMark, _versionsContent, _versionsView;
        private RawImage? _bigFace;
        private bool _panelDirty;
        private float _panelDrawn = -10;
        private Pocket? _panelPocket;
        /// <summary>The Appraisal shows the stats until a pocket is opened (a click or Enter).</summary>
        private bool _appraisalDetail;
        private Dictionary<uint, List<SetChecklist>> _themesOf = new Dictionary<uint, List<SetChecklist>>();

        private void FocusPanel(bool on)
        {
            if (on && (CursorPocket == null || CursorPocket.Kind == PocketKind.Note)) return; // a spread's note card: its panel has nothing to step through
            if (_tab == Tab.Appraisal && on) _appraisalDetail = true;
            _focus = on ? Focus.Panel : Focus.Pages;
            if (!on) { _related = null; _appraisalDetail = false; }
            _panelCursor = 0;
            DrawPanel();
            Hints();
        }

        /// <summary>The selection moved: the panel redraws (a held arrow at most once per 0.08 s).</summary>
        private void PanelChanged()
        {
            _related = null;
            _panelCursor = 0;
            _expanded = -1;
            _shownCopy = null;
            if (Time.unscaledTime - _panelDrawn >= 0.08f) DrawPanel();
            else _panelDirty = true;
        }

        private void DrawPanel()
        {
            var T = UiTheme.Current;
            _panelDirty = false;
            _panelDrawn = Time.unscaledTime;
            Clear(_panel);
            _panelRows.Clear();
            _panelMark = null;
            _bigFace = null;
            _versionsContent = null;
            _panelOutline.enabled = _focus != Focus.Pages;
            var p = CursorPocket;
            _panelPocket = p;
            _panelHint.text = !InputMode.Pointer && _focus == Focus.Pages && p != null ? "Enter to look closer" : "";
            _panelCaption.text = "IN THIS POCKET";
            _panelCtx = PanelCtx.Owned;
            if (DrawerOpen) { _panelHint.text = ""; CoverPanel(_drawerTiles.Count > 0 ? _drawerTiles[Mathf.Clamp(_drawerCursor, 0, _drawerTiles.Count - 1)].cover : null, inDrawer: true); return; }
            if (_placing != null) { _panelHint.text = ""; PlacingPanel(); MarkPanel(scroll: false); return; }
            if (_tab == Tab.Front && _related == null) { FrontPanel(); MarkPanel(scroll: false); return; }
            float top = 0;
            if (_tab == Tab.Sets && _openSet != null) { SetHeader(_openSet); top = 96; }
            else if (_tab == Tab.Sets && _openSpread != null) { SpreadHeader(); top = 96; }
            if (_tab == Tab.Appraisal && !_appraisalDetail) { StatsPanel(); return; }
            if (p == null)
            {
                Ui.Text(Ui.Box(_panel, 0, 340, 780, 30), "Pick a pocket to see every copy.", TextRole.Body, T.TextSoft);
                return;
            }
            if (_related != null) { RelatedView(); return; }
            switch (p.Kind)
            {
                case PocketKind.Card when RoadUnrevealed(p): RoadSealedPanel(p, top); break;
                case PocketKind.Card: CardPanel(p, top); break;
                case PocketKind.Ghost: GhostPanel(p, top); break;
                case PocketKind.Sealed when p.Sp != null: SpreadSealedPanel(p, top); break;
                case PocketKind.Sealed: SealedPanel(p, top); break;
                case PocketKind.Divider: DividerPanel(p); break;
                case PocketKind.Note: NotePanel(); break;
                case PocketKind.Spread: SpreadPocketPanel(p, top); break;
                case PocketKind.Mystery: RoadSealedPanel(p, top); break;
            }
            MarkPanel(scroll: false);
        }

        // ---- An owned card ------------------------------------------------------------------------------------------

        private void CardPanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            uint code = p.Code;
            var info = Info(code);
            var versions = OrderedVersions(code);
            var shown = _shownCopy ?? p.Copy!;
            // The face: the shown copy's look (slab in its case and label).
            var faceBox = Ui.Box(_panel, 20, top + 20, 260, 379);
            if (shown.IsSlab)
            {
                var size = new Vector2(242, 353);
                SlabView.Rim(faceBox, new Vector2(0, 379 / 2f - 176.5f), size);
                _bigFace = Ui.Box(faceBox, 9, 0, 242, 353).gameObject.AddComponent<RawImage>();
                CardFace.Draw(_bigFace, code, info, size);
                CardFoil.Apply(_bigFace, info, shown.Rarity, 1f, shown.Look);
                SlabView.RimGlass(faceBox, new Vector2(0, 379 / 2f - 176.5f), size);
                var well = Ui.Box(_panel, 20, top + 381, 260, 30);
                Ui.Image(well, AlbumLook.Parchment);
                var label = Line(well, 4, 0, 252, 30, SlabView.LabelText(shown, info, shown.Set, SlabView.Size.Compact), TextRole.Caption, AlbumLook.Umber, TextAnchor.MiddleCenter);
                label.supportRichText = false;
            }
            else
            {
                _bigFace = faceBox.gameObject.AddComponent<RawImage>();
                CardFace.Draw(_bigFace, code, info, new Vector2(260, 379));
                CardFoil.Apply(_bigFace, info, shown.Rarity, 1f, shown.Look);
            }
            _bigFace.raycastTarget = false;
            if (!FxSettings.ReducedMotion) CardFoil.Tilting(_bigFace);

            Lines(_panel, 300, top + 20, 460, 56, info?.Name ?? NameOf(code), TextRole.Subhead, T.Text, TextAnchor.UpperLeft, strong: true);
            Line(_panel, 300, top + 80, 460, 22, TypeLine(info), TextRole.Small, T.TextMuted);
            Ui.Image(Ui.Box(_panel, 300, top + 110, 460, 1), T.Divider).raycastTarget = false;
            Line(_panel, 300, top + 120, 460, 20, "THIS COPY", TextRole.Caption, T.Caption);
            Line(_panel, 300, top + 142, 460, 26, CardFoil.ColoredName(shown.Rarity), TextRole.Body, T.Text);
            var printing = CardDetail.PrintingLine(shown);
            Line(_panel, 300, top + 170, 460, 22, printing.Length > 0 ? printing : $"<color={T.TextDimHex}>Printing not recorded</color>", TextRole.Small, Ui.Hex("#A9B4C8"));
            Line(_panel, 300, top + 194, 460, 26, shown.IsSlab
                ? $"<color={Grades.Color(shown.Shown)}>{Grades.Glyph(shown.Slab)} Grade {shown.Slab} · {Grades.Word(shown.Slab)} slab</color>"
                : $"<color={Grades.Color(shown.Shown)}>{Grades.Glyph(shown.Shown)} {Grades.Word(shown.Shown)}</color>", TextRole.Body, T.Text);
            var original = CardDetail.OriginalRow(shown);
            Line(_panel, 300, top + 222, 460, 22, original != null ? "Original text" : "Current text", TextRole.Small, T.TextMuted);
            int worth = Collection.Value(shown), sells = Collection.SellPrice(shown);
            Line(_panel, 300, top + 248, 460, 26, $"Worth <color={T.GoldHex}>{worth:N0} DP</color>"
                + (shown.IsKeepsake ? $"<size={UiTheme.Size(TextRole.Small)}><color={T.Tag(T.TextMuted)}> · {Keepsakes.AppraisalCell}</color></size>"
                    : shown.Paid > 0 ? $"<size={UiTheme.Size(TextRole.Small)}><color={T.Tag(T.TextMuted)}> · sells for {sells:N0} DP</color></size>"
                    : $"<size={UiTheme.Size(TextRole.Small)}><color={T.TextDimHex}> · a gift: can't be sold</color></size>"), TextRole.Body, T.Text);
            // The Where line: a keepsake first, then the desk, then a plate, then the decks it's picked in (ALBUM-NEXT-UI 8.2).
            var plate = AlbumFront.OnShelf(Profile, shown.Id) ? AlbumFront.PlateText(Profile, shown, info?.Name ?? NameOf(code)) : "";
            var where = shown.IsKeepsake ? $"<color={T.Tag(T.LibraryGold)}>{(Keepsakes.IsRoad(shown) ? "A Road keepsake. It can't be sold, staked, traded or graded." : GradingDeskScreen.FriendWords(shown) ? Keepsakes.SecretPanel : Keepsakes.GusPanel)}</color>"
                : shown.AtDesk ? $"<color={T.WarnHex}>At the Grading Desk: {(GradingDesk.IsReady(Profile, shown) ? "ready to collect" : $"back in {Ago(GradingDesk.DuelsLeft(Profile, shown), "duel")}")}</color>"
                : plate.Length > 0 ? $"<color={T.GoldSoftHex}>Plate: {plate}</color>"
                : _pickedIn.TryGetValue(shown.Id, out var decks) && decks.Count > 0 ? $"<color={T.InfoHex}>Picked in {decks[0]}{(decks.Count > 1 ? $" +{decks.Count - 1}" : "")}</color>" : "";
            Line(_panel, 300, top + 276, 460, 22, where, TextRole.Small, T.Text);
            Ui.Image(Ui.Box(_panel, 300, top + 306, 460, 1), T.Divider).raycastTarget = false;
            int own = Collection.Owned(code), desk = Collection.CopiesOf(code).Count(c => c.AtDesk);
            Line(_panel, 300, top + 316, 460, 24, $"You own {own}" + (versions.Count >= 2 ? $" in {versions.Count} versions" : "") + (desk > 0 ? $", {desk} at the Grading Desk" : "") + ".", TextRole.Small, T.TextSoft);
            if (_tab == Tab.Sets && _openSet != null && _openSet.Archetype == 0 && p.Slot != null)
            {
                // Which of its rarities here you hold printed in this set.
                var parts = p.Slot.Rarities.Take(3).Select(r => p.Slot.OwnedRarities.Contains(r) ? $"{CardFoil.ColoredName(r)} <color={T.GoodHex}>✓</color>" : $"<color={T.TextDimHex}>{Rarities.Name(r)}</color>");
                Line(_panel, 300, top + 342, 460, 22, "In this set: " + string.Join(" · ", parts) + (p.Slot.Rarities.Count > 3 ? $" +{p.Slot.Rarities.Count - 3}" : ""), TextRole.Small, T.TextSoft);
            }
            else Line(_panel, 300, top + 342, 460, 22, FirstPrinted(code), TextRole.Small, T.TextFaint);
            // While placing, the panel only shows the copy and Cancel: its theme chips, Find in packs, the wishlist and
            // Related would leave place mode half-open (UI doc 15.1's Esc order).
            if (_panelCtx != PanelCtx.Place) ThemeChips(code, top + 368);

            // The versions list ends at 614, over the display row (ALBUM-NEXT-UI 8.1): 170 tall, 74 under a 96 header.
            float listTop = top + 444, listHeight = 614 - listTop;
            Line(_panel, 20, top + 420, 600, 22, $"VERSIONS  <color={T.TextDimHex}>{versions.Count}</color>", TextRole.Caption, T.Caption);
            var view = Ui.Box(_panel, 20, listTop, 740, listHeight);
            Ui.Image(view, new Color(0, 0, 0, 0.001f));
            view.gameObject.AddComponent<RectMask2D>();
            _versionsView = view;
            var content = Ui.Rect("Versions", view);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            _versionsContent = content;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;
            float y = 0;
            bool texts = versions.Any(v => CardDetail.CarriesOriginal(v.First()));
            uint lastText = uint.MaxValue;
            int cursorVersion = _expanded >= 0 ? _expanded : versions.FindIndex(v => v.Any(c => c.Id == (_shownCopy ?? p.Copy!).Id));
            for (int i = 0; i < versions.Count; i++)
            {
                var v = versions[i];
                var best = v.First();
                var row0 = CardDetail.OriginalRow(best);
                uint text = row0 == null ? 0 : best.Text;
                if (texts && text != lastText)
                {
                    lastText = text;
                    var head = Line(content, 0, y + 4, 740, 26, row0 == null ? "CURRENT TEXT" : "ORIGINAL TEXT", TextRole.Small, T.Gold, strong: true);
                    head.raycastTarget = false;
                    y += 30;
                }
                var row = Ui.Box(content, 0, y, 740, 36);
                row.name = "Version";
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB);
                Line(row, 12, 0, 520, 36, CardDetail.VersionWords(best), TextRole.Small, T.Text);
                Line(row, 536, 0, 60, 36, $"×{v.Count()}", TextRole.Small, T.TextMuted, TextAnchor.MiddleRight);
                Typography.Counter(Line(row, 604, 0, 124, 36, $"{Collection.Value(best):N0} DP", TextRole.Small, T.Gold, TextAnchor.MiddleRight));
                int vi = i;
                int rowIndex = _panelRows.Count;
                Action enter = () => { _expanded = _expanded == vi && v.Count() >= 2 ? -2 - vi : vi; _shownCopy = best; _panelCursor = rowIndex; DrawPanel(); };
                Ui.Clickable(row, () => { _focus = Focus.Panel; enter(); }, style: HoverStyle.Row);
                _panelRows.Add((row, enter, best));
                y += 38;
                bool open = v.Count() >= 2 && (i == cursorVersion && _expanded != -2 - i);
                if (!open) continue;
                int n = 1;
                foreach (var c in v)
                {
                    var cr = Ui.Box(content, 28, y, 712, 32);
                    cr.name = "Copy";
                    Ui.Well(cr, T.Well);
                    var flags = (c.AtDesk ? $"<color={T.WarnHex}> · at the desk</color>" : "")
                        + (_pickedIn.TryGetValue(c.Id, out var pd) && pd.Count > 0 ? $"<color={T.InfoHex}> · picked in {pd[0]}</color>" : "")
                        + (c.Paid == 0 ? $"<color={T.TextDimHex}> · gift</color>" : "")
                        + (c.Id > Profile.AlbumLastSeen ? $"<color={T.GoodHex}> · new</color>" : "");
                    Line(cr, 10, 0, 700, 32, $"Copy {n} · {(c.IsSlab ? $"Grade {c.Slab} slab" : Grades.Word(c.Shown))} · worth {Collection.Value(c):N0} · sells for {Collection.SellPrice(c):N0}{flags}", TextRole.Small, T.TextBody);
                    var copy = c;
                    int ci = _panelRows.Count;
                    Action pick = () => { _shownCopy = copy; _expanded = vi; _panelCursor = ci; DrawPanel(); };
                    Ui.Clickable(cr, () => { _focus = Focus.Panel; pick(); }, style: HoverStyle.Row);
                    _panelRows.Add((cr, pick, c));
                    y += 34;
                    n++;
                }
            }
            content.sizeDelta = new Vector2(740, y);
            DisplayRow(shown);
            if (_panelCtx != PanelCtx.Place) Actions(code, top);
        }

        // ---- The display row (ALBUM-NEXT-UI 8.1): putting a copy on show -------------------------------------------------

        private enum PanelCtx { Owned, Slot, Stand, Well, Place }
        private PanelCtx _panelCtx = PanelCtx.Owned;

        /// <summary>A display-row button (a panel row for the d-pad).</summary>
        private void RowButton(RectTransform row, float x, float w, string label, string name, Action act)
        {
            var b = Ui.BoxButton(row, x, 0, w, 40, label, act, TextRole.Label);
            b.name = name;
            Ui.OneLine(b.GetComponentInChildren<Text>(), UiTheme.Floor);
            _panelRows.Add(((RectTransform)b.transform, act, null));
        }

        /// <summary>The row above the actions: Put on front page / a stand, the front page's and the shelf's own buttons, Cancel.</summary>
        private void DisplayRow(CardCopy shown)
        {
            var T = UiTheme.Current;
            var row = Ui.Box(_panel, 20, 624, 740, 40);
            row.name = "DisplayRow";
            float right = 338;
            switch (_panelCtx)
            {
                case PanelCtx.Place:
                    RowButton(row, 0, 120, "Cancel", "Cancel", () => CancelPlace(restore: true));
                    return;
                case PanelCtx.Slot: right = SlotButtons(row); break;
                case PanelCtx.Stand: right = StandButtons(row); break;
                case PanelCtx.Well:
                    RowButton(row, 0, 150, "Put on a stand", "PutStand", () => BeginPlace(shown, stand: true));
                    RowButton(row, 158, 170, "Put on front page", "PutFront", () => BeginPlace(shown, stand: false));
                    break;
                default:
                    RowButton(row, 0, 170, "Put on front page", "PutFront", () => BeginPlace(shown, stand: false));
                    if (shown.IsSlab) RowButton(row, 178, 150, "Put on a stand", "PutStand", () => BeginPlace(shown, stand: true));
                    break;
            }
            var state = ShownState(shown.Id);
            if (state != null) Line(row, right, 0, 740 - right, 40, state, TextRole.Small, T.Info, TextAnchor.MiddleRight).name = "ShownState";
            else if (_panelCtx == PanelCtx.Owned)
                Line(row, right, 0, 740 - right, 40, shown.IsSlab ? "A front page · D stand" : "A front page", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
        }

        /// <summary>"On your front page", "On the shelf", "On the shelf, with a plate", both; null when not on show.</summary>
        private string? ShownState(int copyId)
        {
            bool front = AlbumFront.OnFront(Profile, copyId), shelf = AlbumFront.OnShelf(Profile, copyId);
            if (front && shelf) return "On your front page and the shelf";
            if (front) return "On your front page";
            if (shelf) return Profile.Plates.ContainsKey(copyId) ? "On the shelf, with a plate" : "On the shelf";
            return null;
        }

        /// <summary>A card's versions: slabs first, then raw best first, the desk-only ones last (KEEP-COPIES 1.4.1), current text first.</summary>
        private List<IGrouping<Collection.VersionKey, CardCopy>> OrderedVersions(uint code) =>
            Collection.Versions(code)
                .OrderBy(v => CardDetail.CarriesOriginal(v.First()) ? 1 : 0)
                .ThenBy(v => v.All(c => c.AtDesk) ? 1 : 0)
                .ThenBy(v => v.First().IsSlab ? 0 : 1)
                .ThenByDescending(v => Collection.Value(v.First()))
                .ToList();

        /// <summary>"First printed: Legend of Blue Eyes White Dragon · 2002" (Part E's FirstPrinting: the printing's own set name).</summary>
        private string FirstPrinted(uint code) => _index?.FirstPrinting(code) is (string name, string year) && name.Length > 0
            ? $"First printed: {name}{(year.Length > 0 ? " · " + year : "")}" : "";

        /// <summary>The card's themes as chips (a click: that theme's filter), at most 2 then "+k" (the filters at ARCHETYPE).</summary>
        private void ThemeChips(uint code, float y)
        {
            var T = UiTheme.Current;
            if (!_themesOf.TryGetValue(code, out var themes) || themes.Count == 0) return;
            float x = 300;
            for (int i = 0; i < themes.Count && i < 3; i++)
            {
                if (i == 2)
                {
                    var more = Ui.BoxButton(_panel, x, y, 48, 28, $"+{themes.Count - 2}", () => OpenFilters(true, false), TextRole.Small);
                    more.name = "ThemeMore";
                    break;
                }
                var c = themes[i];
                float w = Mathf.Min(200, Ui.LineWidth(c.Set.Info.Name, Typography.Font(Face.Body), UiTheme.Size(TextRole.Small)) + 20);
                var b = Ui.BoxButton(_panel, x, y, w, 28, c.Set.Info.Name, () => SetArchetype(c.Archetype), TextRole.Small);
                b.name = "ThemeChip";
                Ui.OneLine(b.GetComponentInChildren<Text>(), UiTheme.Floor);
                x += w + 6;
            }
        }

        /// <summary>Find in packs, the wishlist and Related cards (owned card and ghost panels).</summary>
        private void Actions(uint code, float top, bool related = true)
        {
            var T = UiTheme.Current;
            var row = Ui.Box(_panel, 20, 672, 740, 40);
            var find = Ui.BoxButton(row, 0, 0, 160, 40, "Find in packs", () => OpenFindPanel(code), TextRole.Label);
            find.name = "FindInPacks";
            find.interactable = _shelves != null;
            _panelRows.Add(((RectTransform)find.transform, () => OpenFindPanel(code), null));
            bool wished = Profile.Wishlist.ContainsKey(code);
            int own = Collection.Owned(code);
            var wish = Ui.BoxButton(row, 168, 0, 180, 40, wished ? "★ On wishlist" : (related ? "☆ Wishlist" : "☆ Add to wishlist"), () => ToggleWish(code), TextRole.Label);
            wish.name = "Wishlist";
            if (wished) wish.GetComponentInChildren<Text>().color = T.GoldSoft;
            Ui.OneLine(wish.GetComponentInChildren<Text>(), UiTheme.Floor);
            if (!wished && own >= Collection.DeckCopies)
            {
                wish.interactable = false;
                var tip = wish.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Wishlist";
                tip.Body = "You own 3 or more.";
            }
            _panelRows.Add(((RectTransform)wish.transform, () => ToggleWish(code), null));
            if (related)
            {
                int n = RelatedOf(code).Count;
                var rel = Ui.BoxButton(row, 356, 0, 190, 40, $"Related cards ({n})", () => OpenRelated(code), TextRole.Label);
                rel.name = "Related";
                if (n == 0)
                {
                    rel.interactable = false;
                    var tip = rel.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "Related cards";
                    tip.Body = "No related cards.";
                }
                _panelRows.Add(((RectTransform)rel.transform, () => OpenRelated(code), null));
                Line(row, 554, 0, 186, 40, "P packs · W wish · L related", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            }
        }

        private void ToggleWish(uint code)
        {
            if (Profile.Wishlist.Remove(code)) Note("Off your wishlist.");
            else
            {
                int own = Collection.Owned(code);
                if (own >= Collection.DeckCopies) { Note("You own 3 or more."); return; }
                Profile.Wishlist[code] = Collection.DeckCopies - own;
                Sounds.Play("click");
                Note("Added to your wishlist.");
            }
            _state.Save();
            RedrawShownPockets();
            DrawPanel();
        }

        /// <summary>The pockets on screen again (a star changed): no turn, no new faces.</summary>
        private void RedrawShownPockets()
        {
            if (_tab == Tab.Front) { DrawFrontSpread(); return; }
            if (SpreadPagesShown) { DrawSpreadPages(); return; }
            if (_grid && _tiles != null) foreach (var t in _tiles) BindTile(t, t.Index);
            else foreach (var v in _left.Concat(_right)) BindPocket(v, v.Index);
            PlaceCursor();
        }

        // ---- A ghost, a sealed pocket ---------------------------------------------------------------------------------

        private void GhostDrawing(float x, float y, uint code, string number, bool sealedOne)
        {
            var T = UiTheme.Current;
            var face = Ui.Box(_panel, x, y, 260, 379);
            Ui.Well(face, T.Well).raycastTarget = false;
            if (!sealedOne)
            {
                Stitch(face, 260, 379, T.TextDim.WithAlpha(0.35f), 0);
                Ui.Image(Ui.Box(face, 2, 2, 5, 375), PlainCards.KindColor(Info(code)).WithAlpha(0.7f)).raycastTarget = false;
            }
            Line(face, 20, 20, 220, 34, number, TextRole.Heading, sealedOne ? T.TextDim : T.TextQuiet);
        }

        private void GhostPanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            var slot = p.Slot!;
            var info = Info(p.Code);
            var list = p.List!;
            GhostDrawing(20, top + 20, p.Code, GhostNumber(p), false);
            Lines(_panel, 300, top + 20, 460, 56, info?.Name ?? "", TextRole.Subhead, T.Text, TextAnchor.UpperLeft, strong: true);
            string setName = list.Archetype != 0 ? SetOfLabel(slot.Number) : list.Set.Info.Name;
            string num = list.Archetype != 0 ? (slot.Number.Contains('-') ? slot.Number.Substring(slot.Number.IndexOf('-') + 1) : slot.Number) : slot.Number;
            Line(_panel, 300, top + 80, 460, 22, $"No. {num} in {setName}", TextRole.Small, T.TextMuted);
            Line(_panel, 300, top + 104, 460, 26, string.Join(" · ", slot.Rarities.OrderByDescending(Pricing.Unit).Select(CardFoil.ColoredName)), TextRole.Body, T.Text);
            Line(_panel, 300, top + 132, 460, 22, TypeLine(info), TextRole.Small, T.TextMuted);
            Line(_panel, 300, top + 158, 460, 22, "Missing from your album.", TextRole.Small, T.TextDim);
            float y = top + 414;
            Line(_panel, 20, y, 740, 22, "WHERE TO GET IT", TextRole.Caption, T.Caption);
            y += 24;
            int rows = 0;
            var offers = Offers(p.Code);
            int maxRows = top > 0 ? 6 : 4;
            // Packs on sale by name and odds; any not on sale yet only as one line (no set, year, level or odds: spoilers).
            foreach (var o in offers.Where(o => o.State == OfferState.OnSale))
            {
                if (rows >= maxRows - 2) break;
                var odds = o.Odds.Count > 0 ? o.Odds.OrderByDescending(x => x.PerPack).First().Text : "";
                Line(_panel, 20, y + 32 * rows, 740, 30, $"{o.Set.Info.Name} · {odds}<color={T.GoodHex}> · on sale</color>", TextRole.Small, T.TextBody);
                rows++;
            }
            if (offers.Any(o => o.State != OfferState.OnSale))
            {
                Line(_panel, 20, y + 32 * rows, 740, 30, LaterLine, TextRole.Small, T.TextDim);
                rows++;
            }
            if (_state.Printings != null)
            {
                int cost = CardTrader.Cost(p.Code, _state.Printings, _cards);
                if (cost > 0) Line(_panel, 20, y + 32 * rows, 740, 30, $"Card Trader · {cost} token{(cost == 1 ? "" : "s")}", TextRole.Small, T.TextBody);
            }
            Actions(p.Code, top, related: false);
        }

        /// <summary>"MRD-069" → the set's name, from the printing's prefix.</summary>
        private string SetOfLabel(string label)
        {
            int dash = label.IndexOf('-');
            var prefix = dash > 0 ? label.Substring(0, dash) : label;
            return _state.Printings != null && _state.Printings.Sets.TryGetValue(prefix, out var s) ? s.Name : prefix;
        }

        private void SealedPanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            bool theme = p.List?.Archetype != 0;
            GhostDrawing(20, top + 20, 0, theme ? "?" : p.Slot?.Number ?? "?", true);
            Line(_panel, 300, top + 20, 460, 34, theme ? "Not in the shop yet" : "Sealed", TextRole.Subhead, T.TextMuted);
            string line;
            if (theme) line = "It arrives with a later set.";
            else
            {
                var note = p.List!.SealedNote;
                line = note.StartsWith("ARRIVES AT LEVEL") ? $"No. {p.Slot?.Number} of {p.List.Set.Info.Name}. It opens at level {note.Substring("ARRIVES AT LEVEL ".Length)}."
                    : $"No. {p.Slot?.Number} of {p.List.Set.Info.Name}. It opens with the shop in {p.List.Set.Year}.";
            }
            Lines(_panel, 300, top + 60, 460, 50, line, TextRole.Small, T.TextSoft);
        }

        // ---- A theme's divider --------------------------------------------------------------------------------------

        private void DividerPanel(Pocket p)
        {
            var T = UiTheme.Current;
            Line(_panel, 20, 20, 740, 20, p.NoArchetype ? "NO ARCHETYPE" : "THEME", TextRole.Caption, T.Caption);
            Line(_panel, 20, 44, 740, 34, p.NoArchetype ? "No archetype" : p.Theme, TextRole.Heading, T.Text);
            int sealedN = _themeByName.TryGetValue(p.Theme, out var list) ? list.Slots.Count(s => s.Sealed) : 0;
            Line(_panel, 20, 84, 740, 24, p.NoArchetype ? $"{p.ThemeHere} cards with no archetype"
                : $"You have {p.ThemeOwned} of its {p.ThemeTotal} cards" + (sealedN > 0 ? $"<color={T.TextDimHex}> · {sealedN} not in the shop yet</color>" : ""), TextRole.Small, T.TextSoft);
            if (!p.NoArchetype)
            {
                var bar = Ui.Box(_panel, 20, 114, 360, 8);
                Ui.Well(bar, T.Well).raycastTarget = false;
                float frac = p.ThemeTotal == 0 ? 0 : (float)p.ThemeOwned / p.ThemeTotal;
                Ui.Image(Ui.Box(bar, 0, 0, 360 * frac, 8), frac >= 1 ? T.Good : T.Meter).raycastTarget = false;
                var only = Ui.BoxButton(_panel, 20, 140, 220, 40, "Show only this theme", () => SetArchetype(p.ThemeCode), TextRole.Label);
                only.name = "OnlyTheme";
                _panelRows.Add(((RectTransform)only.transform, () => SetArchetype(p.ThemeCode), null));
                if (list != null)
                {
                    var open = Ui.BoxButton(_panel, 252, 140, 200, 40, "Open its checklist", () => OpenThemeChecklist(p.ThemeCode), TextRole.Label);
                    open.name = "OpenChecklist";
                    _panelRows.Add(((RectTransform)open.transform, () => OpenThemeChecklist(p.ThemeCode), null));
                }
            }
            // The members on these pages, as a table of contents.
            var pockets = CurrentView.Pockets;
            int at = pockets.IndexOf(p);
            var members = new List<Pocket>();
            for (int i = at + 1; i < pockets.Count && pockets[i].Kind != PocketKind.Divider; i++) members.Add(pockets[i]);
            int perColumn = 15;
            for (int i = 0; i < members.Count && i < perColumn * 2; i++)
            {
                var m = members[i];
                float x = 20 + (i / perColumn) * 380, y = 200 + (i % perColumn) * 32;
                Line(_panel, x, y, 360, 30, $"{NameOf(m.Code)} <color={T.Tag(T.TextMuted)}>×{Collection.Owned(m.Code)}</color>", TextRole.Small, T.Text);
            }
            if (members.Count > perColumn * 2) Line(_panel, 20, 200 + perColumn * 32, 740, 24, $"and {members.Count - perColumn * 2} more", TextRole.Small, T.TextDim);
        }

        // ---- Related cards ------------------------------------------------------------------------------------------

        private List<uint>? _related;
        private uint _relatedOf;
        private int _relatedPage, _relatedCursor;
        private readonly List<RectTransform> _relatedTiles = new List<RectTransform>();

        private void OpenRelated(uint code)
        {
            if (_index == null) return;
            var all = RelatedOf(code);
            var owned = all.Where(Collection.Owns).OrderBy(c => _entryByCode.TryGetValue(c, out var e) ? e.SetNumber : "~").ToList();
            var missing = all.Where(c => !Collection.Owns(c) && CardOnSale(c)).ToList();
            var later = all.Where(c => !Collection.Owns(c) && !CardOnSale(c)).ToList();
            _related = owned.Concat(missing).Concat(later).ToList();
            _relatedOf = code;
            _relatedPage = 0;
            _relatedCursor = 0;
            _focus = Focus.Related;
            DrawPanel();
            Hints();
        }

        private void RelatedView()
        {
            var T = UiTheme.Current;
            var list = _related!;
            var back = Ui.BoxButton(_panel, 20, 16, 220, 36, $"< {NameOf(_relatedOf)}", CloseRelated, TextRole.Small);
            back.name = "RelatedBack";
            Ui.OneLine(back.GetComponentInChildren<Text>(), UiTheme.Floor);
            int have = list.Count(Collection.Owns);
            Line(_panel, 252, 16, 508, 36, $"RELATED · {list.Count} · YOU HAVE {have}", TextRole.Caption, T.Caption);
            Line(_panel, 20, 56, 740, 22, "Its theme's cards, cards that name it, and cards it names.", TextRole.Small, T.TextMuted);
            _relatedTiles.Clear();
            int pages = Math.Max(1, (list.Count + 11) / 12);
            _relatedPage = Mathf.Clamp(_relatedPage, 0, pages - 1);
            for (int i = 0; i < 12; i++)
            {
                int at = _relatedPage * 12 + i;
                if (at >= list.Count) break;
                uint code = list[at];
                var tile = Ui.Box(_panel, 20 + 188 * (i % 4), 88 + 196 * (i / 4), 176, 190);
                tile.name = "RelatedTile";
                Ui.Pane(tile, T.Panel); // opaque: the cursor's gold frame shows round it, not through it
                var cardBox = Ui.Box(tile, 36, 0, 104, 152);
                var info = Info(code);
                bool owns = Collection.Owns(code);
                bool onSale = CardOnSale(code);
                if (owns)
                {
                    var face = _entryByCode.TryGetValue(code, out var e) ? e.Face : Collection.CopiesOf(code)[0];
                    var center = new Vector2(0, 0);
                    if (face.IsSlab) SlabView.Rim(cardBox, center, new Vector2(104, 152));
                    var img = Ui.Stretched("Face", cardBox, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    img.raycastTarget = false;
                    CardFace.Draw(img, code, info, new Vector2(104, 152));
                    CardFoil.Apply(img, info, face.Rarity, 0.6f, face.Look);
                    if (face.IsSlab) SlabView.RimGlass(cardBox, center, new Vector2(104, 152));
                    Line(tile, 0, 156, 176, 20, info?.Name ?? "", TextRole.Small, T.Text, TextAnchor.MiddleCenter);
                    Line(tile, 0, 176, 176, 14, $"×{Collection.Owned(code)}", TextRole.Caption, T.TextMuted, TextAnchor.MiddleCenter);
                }
                else if (onSale)
                {
                    Ui.Well(cardBox, T.Well).raycastTarget = false;
                    Stitch(cardBox, 104, 152, T.TextDim.WithAlpha(0.35f), 0);
                    Ui.Image(Ui.Box(cardBox, 1, 1, 3, 150), PlainCards.KindColor(info).WithAlpha(0.7f)).raycastTarget = false;
                    var label = _themeByName.Values.SelectMany(c => c.Slots).FirstOrDefault(s => s.Code == code)?.Number ?? "";
                    Line(cardBox, 8, 8, 92, 30, label.Replace('-', ' '), TextRole.Subhead, T.TextQuiet);
                    Line(tile, 0, 156, 176, 20, info?.Name ?? "", TextRole.Small, T.TextMuted, TextAnchor.MiddleCenter);
                    Line(tile, 0, 176, 176, 14, Profile.Wishlist.ContainsKey(code) ? $"Missing <color={T.GoldHex}>★</color>" : "Missing", TextRole.Caption, T.TextDim, TextAnchor.MiddleCenter);
                }
                else
                {
                    Ui.Well(cardBox, T.Well).raycastTarget = false;
                    Line(cardBox, 0, 56, 104, 40, "?", TextRole.Heading, T.TextDim, TextAnchor.MiddleCenter);
                    Line(tile, 0, 156, 176, 20, "Not in the shop yet", TextRole.Small, T.TextDim, TextAnchor.MiddleCenter);
                    Line(tile, 0, 176, 176, 14, "Sealed", TextRole.Caption, T.TextDim, TextAnchor.MiddleCenter);
                }
                int index = i;
                Ui.Clickable(tile, () => { _relatedCursor = index; RelatedEnter(); }, style: HoverStyle.Tile);
                _relatedTiles.Add(tile);
            }
            var pager = Ui.Box(_panel, 20, 684, 740, 32);
            var prev = Ui.BoxButton(pager, 0, 0, 48, 32, "<", () => RelatedPage(-1), TextRole.Label);
            prev.interactable = _relatedPage > 0;
            var next = Ui.BoxButton(pager, 692, 0, 48, 32, ">", () => RelatedPage(1), TextRole.Label);
            next.interactable = _relatedPage < pages - 1;
            int a = list.Count == 0 ? 0 : _relatedPage * 12 + 1, b = Math.Min(list.Count, _relatedPage * 12 + 12);
            Line(pager, 60, 0, 620, 32, $"{a}-{b} of {list.Count}", TextRole.Small, T.TextSoft, TextAnchor.MiddleCenter);
            _relatedCursor = Mathf.Clamp(_relatedCursor, 0, Math.Max(0, _relatedTiles.Count - 1));
            if (_relatedTiles.Count > 0) ArrowNav.Mark(ref _panelMark, _panel, _relatedTiles[_relatedCursor], 2);
        }

        private void RelatedPage(int delta)
        {
            if (_related == null) return;
            int pages = Math.Max(1, (_related.Count + 11) / 12);
            int to = Mathf.Clamp(_relatedPage + delta, 0, pages - 1);
            if (to == _relatedPage) return;
            _relatedPage = to;
            _relatedCursor = 0;
            DrawPanel();
        }

        private void CloseRelated()
        {
            _related = null;
            _focus = Focus.Panel;
            DrawPanel();
            Hints();
        }

        private uint RelatedCode => _related != null && _relatedPage * 12 + _relatedCursor < _related.Count ? _related[_relatedPage * 12 + _relatedCursor] : 0;

        /// <summary>A related tile's Enter: owned, its pocket (filters cleared if they hide it); missing on sale, Find in packs; sealed, Gus's word.</summary>
        private void RelatedEnter()
        {
            uint code = RelatedCode;
            if (code == 0) return;
            if (Collection.Owns(code))
            {
                if (_tab != Tab.Cards) { _tab = Tab.Cards; }
                int at = _cardsView.Pockets.FindIndex(p => p.Kind == PocketKind.Card && p.Code == code);
                string? note = null;
                if (at < 0)
                {
                    ClearFilterState();
                    _searchField.SetTextWithoutNotify("");
                    RefreshCards(keepCode: false);
                    at = _cardsView.Pockets.FindIndex(p => p.Kind == PocketKind.Card && p.Code == code);
                    note = $"Filters cleared to show {NameOf(code)}.";
                }
                _related = null;
                ShowTab(Tab.Cards);
                if (at >= 0) MoveCursor(at);
                _focus = Focus.Panel;
                DrawPanel();
                if (note != null) Note(note);
                return;
            }
            if (CardOnSale(code)) OpenFindPanel(code);
            else Say("Gus", "That one comes later.");
        }

        // ---- Panel cursor -------------------------------------------------------------------------------------------

        private void MarkPanel(bool scroll)
        {
            if (_focus != Focus.Panel || _panelRows.Count == 0) { if (_panelMark != null) _panelMark.gameObject.SetActive(false); return; }
            _panelCursor = Mathf.Clamp(_panelCursor, 0, _panelRows.Count - 1);
            var row = _panelRows[_panelCursor].rt;
            ArrowNav.Mark(ref _panelMark, (RectTransform)row.parent, row, 2);
            if (!scroll || _versionsContent == null || _versionsView == null || !row.IsChildOf(_versionsContent)) return;
            float top = -row.anchoredPosition.y, bottom = top + row.sizeDelta.y, view = _versionsView.rect.height;
            float y = _versionsContent.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + view) y = bottom - view;
            _versionsContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _versionsContent.sizeDelta.y - view)));
        }

        /// <summary>Up/Down in the panel: the next row; a version or copy row redraws the face at that copy.</summary>
        private void PanelStep(int delta)
        {
            if (_panelRows.Count == 0) return;
            int to = Mathf.Clamp(_panelCursor + delta, 0, _panelRows.Count - 1);
            if (to == _panelCursor) return;
            _panelCursor = to;
            var row = _panelRows[to];
            if (row.copy != null && row.rt.name == "Version")
            {
                // Its copies open under it (the cursor's version is the expanded one).
                var p = CursorPocket;
                if (p?.Kind == PocketKind.Card)
                {
                    var versions = OrderedVersions(p.Code);
                    _expanded = versions.FindIndex(v => v.Any(c => c.Id == row.copy.Id));
                    _shownCopy = row.copy;
                    DrawPanel();
                    _panelCursor = Mathf.Clamp(_panelRows.FindIndex(r => r.rt.name == "Version" && r.copy?.Id == row.copy.Id), 0, _panelRows.Count - 1);
                    MarkPanel(scroll: true);
                    return;
                }
            }
            if (row.copy != null) { _shownCopy = row.copy; int keep = _panelCursor; DrawPanel(); _panelCursor = keep; }
            MarkPanel(scroll: true);
        }

        // ---- For checks ---------------------------------------------------------------------------------------------

        /// <summary>For checks: the panel's words, no markup.</summary>
        public string DebugPanelText => FlushPanel() + string.Join("\n", _panel.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
        /// <summary>For checks: the version rows' words.</summary>
        public List<string> DebugVersionRows => _versionsContent == null ? new List<string>() : _versionsContent.GetComponentsInChildren<RectTransform>()
            .Where(r => r.name == "Version").Select(r => string.Join(" | ", r.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")))).ToList();
        public bool DebugPanelFocus => _focus != Focus.Pages;
        public bool DebugRelatedOpen => _related != null;
        public List<uint> DebugRelated => _related?.ToList() ?? new List<uint>();
        public void DebugOpenRelated() { if (CursorPocket is Pocket p && p.Kind == PocketKind.Card) OpenRelated(p.Code); }
        public void DebugSelect(uint code)
        {
            int at = CurrentView.Pockets.FindIndex(p => p.Code == code && p.Kind != PocketKind.Divider);
            if (at >= 0) MoveCursor(at, animate: false);
            if (_panelDirty) DrawPanel();
        }
        public void DebugSelectIndex(int index) { MoveCursor(index, animate: false); if (_panelDirty) DrawPanel(); }
        public int DebugCursor => CurrentView.Cursor;
        public (string kind, uint code, int copy) DebugCursorPocket => CursorPocket is Pocket p ? (p.Kind.ToString(), p.Code, p.Copy?.Id ?? 0) : ("", 0u, 0);
        public void DebugAppraisalDetail(bool on) { _appraisalDetail = on; DrawPanel(); }
        /// <summary>For checks: the display row's buttons (names) and its right part's words.</summary>
        public (List<string> buttons, string state) DebugDisplayRow
        {
            get
            {
                FlushPanel();
                // The last one: a panel drawn again this frame still holds the old row until the frame ends (Destroy).
                var row = _panel.GetComponentsInChildren<RectTransform>().LastOrDefault(r => r.name == "DisplayRow");
                if (row == null) return (new List<string>(), "");
                var buttons = row.GetComponentsInChildren<Button>().Select(b => b.name).ToList();
                var words = string.Join(" ", row.GetComponentsInChildren<Text>().Where(t => t.GetComponentInParent<Button>() == null).Select(t => t.text));
                return (buttons, System.Text.RegularExpressions.Regex.Replace(words, "<.*?>", ""));
            }
        }
        /// <summary>For checks: the panel's buttons by name (Find in packs is "FindInPacks", the wishlist "Wishlist"...).</summary>
        public List<string> DebugPanelButtons { get { FlushPanel(); return _panel.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy).Select(b => b.name).ToList(); } }
        /// <summary>For checks: the panel's button of that name as drawn now (no redraw), or null.</summary>
        public Button? DebugPanelButton(string name) => _panel.GetComponentsInChildren<Button>(true).LastOrDefault(b => b.name == name);
        /// <summary>For checks: the panel's caption.</summary>
        public string DebugPanelCaption => FlushPanel() + _panelCaption.text;
        /// <summary>For checks: a panel redraw waiting on the 0.08 s throttle is done now (returns "" to prefix a getter).</summary>
        private string FlushPanel() { if (_panelDirty) DrawPanel(); return ""; }
    }
}
