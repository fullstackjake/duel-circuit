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
    /// The Album's book (ALBUM-UI sections 2-3, 9): two facing 3x3 pages of pockets drawn in code, turned in 0.2 s by a leaf
    /// that carries the turning page's 9 pockets (a pool of 27 pocket objects: 18 shown, 9 spare; a turn rebinds 9 at its
    /// start and 9 at its half, never destroys one), or a 5x5 grid of tiles (25, its own pool). Input never waits on a
    /// turn: any key or click during one finishes it first. Reduced motion, Home/End, the scrubber and the grid: instant.
    /// A pocket draws its face copy's look (CardFace.Draw, then CardFoil.Apply with the copy's own look: never the best
    /// copy's), a slab in its case (SlabView.Rim/RimGlass), ghosts and sealed pockets as text only (no face, no picture).
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private enum PocketKind { Card, Ghost, Sealed, Divider, Note, Spread, Mystery }

        /// <summary>One place in a view: a card (its face copy), a checklist's ghost or sealed pocket, or a theme's divider.</summary>
        private sealed class Pocket
        {
            public PocketKind Kind;
            public AlbumEntry? Entry;
            public CardCopy? Copy;
            public uint Code;
            public ChecklistSlot? Slot;
            public SetChecklist? List;
            public string Theme = "";
            public ushort ThemeCode;
            public int ThemeOwned, ThemeTotal, ThemeHere;
            public bool Filtered, NoArchetype, Framed;
            public int Rank;
            /// <summary>Odile's pick on the front page or a stand (display only: not placed).</summary>
            public bool Pick;
            /// <summary>A checklist's owned pocket: its rarities held printed in this set / all its rarities here.</summary>
            public int RaritiesHave, RaritiesAll;
            /// <summary>A themed spread's pocket (JAK-44, AlbumScreen.Spreads): its slot, copy and words.</summary>
            public SpreadPocket? Sp;
        }

        /// <summary>A list of pockets with its own cursor (the Cards tab, the open checklist, the Appraisal).</summary>
        private sealed class View
        {
            public List<Pocket> Pockets = new List<Pocket>();
            public int Cursor;
        }

        private readonly View _cardsView = new View(), _setView = new View(), _appraisalView = new View();
        private View CurrentView => _tab == Tab.Cards ? _cardsView : _tab == Tab.Appraisal ? _appraisalView : _tab == Tab.Front ? _frontView : _openSpread != null ? _spreadView : _setView;
        private Pocket? CursorPocket => CurrentView.Cursor >= 0 && CurrentView.Cursor < CurrentView.Pockets.Count ? CurrentView.Pockets[CurrentView.Cursor] : null;

        private const int PerPage = 9, PerSpread = 18, PerGrid = 25;
        private static readonly Vector2 SleeveSize = new Vector2(150, 226), CardSize = new Vector2(140, 204), GridCard = new Vector2(84, 122);
        /// <summary>The card's centre in its sleeve (from the sleeve's centre): the card at 5,5 140x204 in 150x226.</summary>
        private static readonly Vector2 CardCenter = new Vector2(0, 6);

        private sealed class PocketView
        {
            public RectTransform Root = null!, Back = null!, Front = null!, Ghost = null!, Divider = null!, Frame = null!, Chips = null!;
            public Image Sleeve = null!, Rule = null!, KindEdge = null!;
            public GameObject Edges = null!, Outline = null!;
            public RawImage Card = null!;
            public CanvasGroup CardGroup = null!;
            public Text LipLeft = null!, LipRight = null!, Star = null!, GNumber = null!, GName = null!, GRarity = null!, GWhere = null!,
                DCaption = null!, DName = null!, DCount = null!, DHere = null!;
            public int Index = -1;
            public bool Slab;
            /// <summary>Its card's cover key for the arrival sweep (CardFoil.AlbumKeys | n, fixed for the object's life).</summary>
            public uint Key;
            /// <summary>The copy drawn in it (-1: none), so a redraw of the same copy keeps its sweep.</summary>
            public int BoundId = -1;
            /// <summary>The Road's locked slip (JAK-45, AlbumScreen.Road), built the first time a Road pocket binds here.</summary>
            public RoadSlip? Road;
        }

        private sealed class GridTile
        {
            public RectTransform Root = null!, Back = null!, Front = null!, Chips = null!, Divider = null!;
            public Image Fill = null!;
            public RawImage Card = null!;
            public CanvasGroup CardGroup = null!;
            public Text Name = null!, Rarity = null!, Cond = null!, Key = null!, Star = null!, DCaption = null!, DName = null!, DCount = null!;
            public int Index = -1;
        }

        private RectTransform _book = null!, _pageL = null!, _pageR = null!, _leaf = null!, _gridRoot = null!, _scrub = null!, _track = null!, _thumb = null!,
            _bubble = null!, _empty = null!, _cursorFrame = null!;
        private Image _leafScrim = null!;
        private Text _pageNumL = null!, _pageNumR = null!, _bubbleText = null!, _emptyText = null!;
        private Button _prev = null!, _next = null!, _emptyButton = null!, _emptyButton2 = null!;
        private readonly List<PocketView> _pool = new List<PocketView>();
        private List<PocketView> _left = new List<PocketView>(), _right = new List<PocketView>(), _spare = new List<PocketView>();
        private GridTile[]? _tiles;
        /// <summary>The spread (pages) or page (grid) drawn now; -1: none yet.</summary>
        private int _shown = -1;
        private bool _shownGrid;
        private View? _shownView;

        // The turn in progress (pages mode, one spread either way).
        private bool _turning, _turnHalf;
        private float _turnStart;
        private int _turnDir, _turnTo;
        private List<PocketView> _leafTiles = new List<PocketView>();
        private float _lastFlip = -10;

        /// <summary>For checks: how many pocket objects the pages have built (27), and how many binds the last turn did.</summary>
        public int DebugPoolSize => _pool.Count;
        public int DebugTurnBinds { get; private set; }
        public bool DebugTurning => _turning || _fTurning;
        public float DebugLeafScale => _leaf.gameObject.activeSelf ? _leaf.localScale.x : -1;

        private void BuildBook()
        {
            var T = UiTheme.Current;
            // The book grows 4 px each side (ALBUM-NEXT-UI 1.2): the pages stay where they were, the rim is 10 px.
            // The worn cover is drawn round the pages (JAK-41, AlbumScreen.Cover: CoverView.Build(..., OpenFrame)): its frame and
            // spine under them, its corners, page edges, ribbon and foot mark over them (under the leaf), the stamp pips on the spine.
            _book = Ui.Box(_zone, -4, -4, 1044, 736);
            Ui.Image(_book, AlbumLook.Cover);
            BuildCoverBack();
            _pageL = Page(10, true);
            _pageR = Page(532, false);
            BuildCoverTop();
            _pageNumL = Line(_book, 18, 714, 200, 18, "", TextRole.Caption, T.TextQuiet);
            _pageNumR = Line(_book, 826, 714, 200, 18, "", TextRole.Caption, T.TextQuiet, TextAnchor.MiddleRight);
            _leaf = Ui.Box(_book, 532, 10, 502, 702);
            Ui.Pane(_leaf, T.PanelDeep);
            _leafScrim = Ui.Image(Ui.Stretched("Shade", _leaf, Vector2.zero, Vector2.one), T.Scrim.WithAlpha(0));
            _leafScrim.raycastTarget = false;
            _leaf.gameObject.SetActive(false);
            for (int i = 0; i < 27; i++) _pool.Add(MakePocket(_pageR));
            _left = _pool.Take(9).ToList();
            _right = _pool.Skip(9).Take(9).ToList();
            _spare = _pool.Skip(18).ToList();
            for (int i = 0; i < 9; i++) { Place(_left[i], _pageL, i); Place(_right[i], _pageR, i); Place(_spare[i], _pageR, i); _spare[i].Root.gameObject.SetActive(false); }
            // Wheel over the book turns it.
            _book.gameObject.AddComponent<WheelTurns>().Turn = d => { FinishTurn(); bool road = RoadRevealing; FinishRoadReveal(byInput: true); if (FinishMoments() || road) return; TurnBy(d); };

            _gridRoot = Ui.Box(_zone, 0, 0, 1036, 728);
            _gridRoot.gameObject.AddComponent<WheelTurns>().Turn = d => TurnBy(d);
            BuildFrontHolders();
            _gridRoot.gameObject.SetActive(false);

            _scrub = Ui.Box(_zone, 0, 734, 1036, 28);
            _prev = Ui.BoxButton(_scrub, 0, 0, 56, 28, "<", () => { FinishTurn(); TurnBy(-1); }, TextRole.Label);
            _next = Ui.BoxButton(_scrub, 980, 0, 56, 28, ">", () => { FinishTurn(); TurnBy(1); }, TextRole.Label);
            _track = Ui.Box(_scrub, 64, 11, 908, 6);
            Ui.Well(_track, T.Well);
            var drag = _track.gameObject.AddComponent<TrackClick>();
            drag.Clicked = pos => ScrubTo(pos, jump: true);
            _thumb = Ui.Box(_scrub, 64, 7, 28, 14);
            Ui.Image(_thumb, T.TabOn);
            UiHover.Add(_thumb, HoverStyle.Button);
            var source = _thumb.gameObject.AddComponent<DragSource>();
            source.Began = pos => ScrubTo(pos, jump: false);
            source.Moved = pos => ScrubTo(pos, jump: false);
            source.Dropped = pos => { ScrubTo(pos, jump: true); _bubble.gameObject.SetActive(false); };
            _bubble = Ui.Box(_zone, 0, 702, 220, 30);
            Ui.Pane(_bubble, T.PanelDeep).raycastTarget = false;
            var edge = _bubble.gameObject.AddComponent<Outline>();
            edge.effectColor = T.Focus;
            _bubbleText = Line(_bubble, 6, 0, 208, 30, "", TextRole.Small, T.Text, TextAnchor.MiddleCenter);
            _bubble.gameObject.SetActive(false);

            _empty = Ui.Box(_zone, 0, 300, 1036, 100);
            _emptyText = Ui.Text(Ui.Box(_empty, 0, 12, 1036, 30), "", TextRole.Body, T.TextSoft);
            _emptyText.supportRichText = true;
            _emptyButton = Ui.BoxButton(_empty, 448, 52, 140, 40, "Clear filters", () => EmptyAction(0), TextRole.Label);
            _emptyButton2 = Ui.BoxButton(_empty, 598, 52, 200, 40, "Open its checklist", () => EmptyAction(1), TextRole.Label);
            _empty.gameObject.SetActive(false);

            _cursorFrame = CursorFrame(_book);
            _cursorFrame.gameObject.SetActive(false);
        }

        /// <summary>
        /// The keyboard's cursor frame (made once, moved onto a pocket or a stop): the white double frame (FocusMark, JAK-97)
        /// wholly outside the pocket. Its holder is placed 4 px out from the pocket (PlaceCursor, and the spreads' and the front
        /// page's placing); the bands sit on a "Mark" child grown <see cref="CursorMarkOut"/> px more, so all 10 px of them are
        /// outside: a pocket's caption ("x4 · 2 versions", the rarity mark) runs to its bottom edge and its chips start 6 px
        /// from its top. Static, so -padcheck can build one on its own panel.
        /// </summary>
        internal static RectTransform CursorFrame(Transform parent)
        {
            var frame = Ui.Rect("KeyHighlight", parent);
            frame.gameObject.AddComponent<KeyFrame>();
            if (!FocusMark.DebugOldLook)
            {
                float o = DebugOldCursorOffsets ? 0 : CursorMarkOut;
                var mark = Ui.Stretched("Mark", frame, Vector2.zero, Vector2.one);
                mark.offsetMin = new Vector2(-o, -o);
                mark.offsetMax = new Vector2(o, o);
                FocusMark.Build(mark);
            }
            else foreach (var (ax, ay, bx, by, w, h) in new[] { (0f, 1f, 1f, 1f, 0f, 2f), (0f, 0f, 1f, 0f, 0f, 2f), (0f, 0f, 0f, 1f, 2f, 0f), (1f, 0f, 1f, 1f, 2f, 0f) })
            {
                // (A mutant: the old four gold bars.)
                var bar = Ui.Stretched("Edge", frame, new Vector2(ax, ay), new Vector2(bx, by));
                bar.sizeDelta = new Vector2(w, h);
                bar.pivot = new Vector2(ax == bx ? ax : 0.5f, ay == by ? ay : 0.5f);
                Ui.Image(bar, UiTheme.Current.Gold).raycastTarget = false;
            }
            return frame;
        }

        /// <summary>How much further out than its holder the cursor frame's bands sit: 4 + 6 = the frame's 10 px.</summary>
        private const float CursorMarkOut = FocusMark.Total - 4, GridMarkOut = 2;
        /// <summary>For checks (`-albummutant oldcursor`): the bands on the holder itself, 6 of their 10 px over the pocket (as first built).</summary>
        internal static bool DebugOldCursorOffsets;

        private RectTransform Page(float x, bool left)
        {
            var T = UiTheme.Current;
            var page = Ui.Box(_book, x, 10, 502, 702);
            Ui.Pane(page, T.PanelDeep);
            // The gutter: shade on the spine side.
            for (int i = 0; i < 4; i++)
                Ui.Image(Ui.Box(page, left ? 502 - 5 * (i + 1) : 5 * i, 0, 5, 702), T.Scrim.WithAlpha(0.3f * (1 - i / 4f))).raycastTarget = false;
            return page;
        }

        private static void Stitch(RectTransform rt, float w, float h, Color c, float inset)
        {
            foreach (var (x, y, bw, bh) in new[] { (inset, inset, w - 2 * inset, 1f), (inset, h - inset - 1, w - 2 * inset, 1f), (inset, inset, 1f, h - 2 * inset), (w - inset - 1, inset, 1f, h - 2 * inset) })
                Ui.Image(Ui.Box(rt, x, y, bw, bh), c).raycastTarget = false;
        }

        private static Vector2 PocketAt(int i) => new Vector2(14 + 162 * (i % 3), 8 + 232 * (i / 3));

        private static void Place(PocketView v, RectTransform page, int slot)
        {
            v.Root.SetParent(page, false);
            var at = PocketAt(slot);
            v.Root.anchoredPosition = new Vector2(at.x, -at.y);
        }

        private PocketView MakePocket(RectTransform parent)
        {
            var T = UiTheme.Current;
            var v = new PocketView { Key = CardFoil.AlbumKeys | (uint)_pocketKeys++ };
            v.Root = Ui.Box(parent, 0, 0, SleeveSize.x, SleeveSize.y);
            v.Root.name = "Pocket";
            v.Sleeve = Ui.Image(v.Root, T.Text.WithAlpha(0.04f));
            var edges = Ui.Stretched("Edges", v.Root, Vector2.zero, Vector2.one);
            Stitch(edges, SleeveSize.x, SleeveSize.y, T.Text.WithAlpha(0.12f), 0);
            Ui.Image(Ui.Box(edges, 0, 0, SleeveSize.x, 1), T.Text.WithAlpha(0.25f)).raycastTarget = false; // the mouth
            v.Edges = edges.gameObject;
            v.Back = Ui.Stretched("Back", v.Root, Vector2.zero, Vector2.one);
            v.Card = Ui.Box(v.Root, 5, 5, CardSize.x, CardSize.y).gameObject.AddComponent<RawImage>();
            v.Card.raycastTarget = false;
            v.CardGroup = v.Card.gameObject.AddComponent<CanvasGroup>();
            v.CardGroup.blocksRaycasts = false;
            v.Front = Ui.Stretched("Front", v.Root, Vector2.zero, Vector2.one);
            // The ghost's pencil drawing.
            v.Ghost = Ui.Stretched("Ghost", v.Root, Vector2.zero, Vector2.one);
            var outline = Ui.Box(v.Ghost, 5, 5, 140, 204);
            Stitch(outline, 140, 204, T.TextDim.WithAlpha(0.35f), 0);
            v.Outline = outline.gameObject;
            v.KindEdge = Ui.Image(Ui.Box(v.Ghost, 6, 6, 3, 202), Color.white);
            v.KindEdge.raycastTarget = false;
            v.GNumber = Ui.Text(Ui.Box(v.Ghost, 14, 12, 124, 30), "", TextRole.Heading, T.TextQuiet, TextAnchor.MiddleLeft);
            v.GNumber.verticalOverflow = VerticalWrapMode.Overflow;
            v.GName = Ui.Text(Ui.Box(v.Ghost, 14, 46, 124, 60), "", TextRole.Small, T.TextMuted, TextAnchor.UpperLeft);
            v.GRarity = Ui.Text(Ui.Box(v.Ghost, 14, 110, 124, 18), "", TextRole.Caption, T.Text, TextAnchor.MiddleLeft);
            v.GRarity.verticalOverflow = VerticalWrapMode.Overflow;
            v.GWhere = Ui.Text(Ui.Box(v.Ghost, 14, 152, 124, 54), "", TextRole.Caption, T.TextFaint, TextAnchor.UpperLeft);
            foreach (var t in new[] { v.GNumber, v.GName, v.GRarity, v.GWhere }) t.supportRichText = true;
            // The theme's divider: an index card.
            v.Divider = Ui.Stretched("Divider", v.Root, Vector2.zero, Vector2.one);
            var stock = Ui.Box(v.Divider, 5, 5, 140, 221);
            Ui.Image(stock, T.Quote).raycastTarget = false;
            Stitch(stock, 140, 221, T.Brass.WithAlpha(0.6f), 0);
            Ui.Image(Ui.Box(stock, 0, 0, 56, 16), T.Brass).raycastTarget = false;
            v.DCaption = Ui.Text(Ui.Box(v.Divider, 14, 26, 124, 18), "", TextRole.Caption, T.OnAccent.WithAlpha(0.7f), TextAnchor.MiddleLeft);
            Typography.Strong(v.DCaption);
            v.DCaption.verticalOverflow = VerticalWrapMode.Overflow;
            v.DName = Ui.Text(Ui.Box(v.Divider, 14, 48, 124, 84), "", TextRole.Subhead, T.OnAccent, TextAnchor.UpperLeft);
            Typography.Strong(v.DName);
            v.DCount = Ui.Text(Ui.Box(v.Divider, 14, 140, 124, 22), "", TextRole.Small, T.OnAccent, TextAnchor.MiddleLeft);
            v.DHere = Ui.Text(Ui.Box(v.Divider, 14, 166, 124, 20), "", TextRole.Caption, T.OnAccent.WithAlpha(0.7f), TextAnchor.MiddleLeft);
            v.DHere.verticalOverflow = VerticalWrapMode.Overflow;
            v.Frame = Ui.Box(v.Root, 3, 3, 144, 220);
            Stitch(v.Frame, 144, 220, T.LibraryGold, 0);
            Stitch(v.Frame, 144, 220, T.LibraryGold, 1);
            v.Rule = Ui.Image(Ui.Box(v.Root, 5, 209, 140, 2), Color.white);
            v.Rule.raycastTarget = false;
            v.LipLeft = Ui.Text(Ui.Box(v.Root, 5, 210, 20, 16), "", TextRole.Caption, T.Text, TextAnchor.MiddleLeft);
            v.LipRight = Ui.Text(Ui.Box(v.Root, 27, 210, 118, 16), "", TextRole.Caption, T.TextMuted, TextAnchor.MiddleRight);
            foreach (var t in new[] { v.LipLeft, v.LipRight }) { t.supportRichText = true; t.verticalOverflow = VerticalWrapMode.Overflow; }
            v.Chips = Ui.Box(v.Root, 6, 6, 138, 18);
            v.Star = Ui.Text(Ui.Box(v.Root, 126, 6, 18, 18), "", TextRole.Caption, T.Gold);
            v.Star.verticalOverflow = VerticalWrapMode.Overflow;
            var pv = v;
            Ui.Clickable(v.Root, () => ClickPocket(pv.Index));
            UiHover.Add(v.Root, HoverStyle.Tile, fill: v.Sleeve);
            return v;
        }

        // ---- Binding ------------------------------------------------------------------------------------------------

        private static void Clear(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--) Destroy(rt.GetChild(i).gameObject);
        }

        private void BindPocket(PocketView v, int index)
        {
            var list = CurrentView.Pockets;
            BindPocketTo(v, index, index >= 0 && index < list.Count ? list[index] : null);
        }

        /// <summary>Draws pocket <paramref name="p"/> (null: a bare sleeve) in a pocket object, which reports <paramref name="index"/> when clicked.</summary>
        private void BindPocketTo(PocketView v, int index, Pocket? p)
        {
            DebugTurnBinds++;
            var T = UiTheme.Current;
            v.Index = index;
            // Another card in this pocket drops its sweep (a turn mid-sweep simply ends it); the same copy redrawn (a star, a
            // panel) keeps it running.
            int bound = p != null && p.Kind == PocketKind.Card && p.Copy != null ? p.Copy.Id : -1;
            if (bound != v.BoundId) CardFoil.Prizes.Remove(v.Key);
            v.BoundId = bound;
            if (v.Slab) { Clear(v.Back); Clear(v.Front); v.Slab = false; }
            v.Card.gameObject.SetActive(false);
            v.Ghost.gameObject.SetActive(false);
            v.Divider.gameObject.SetActive(false);
            v.Frame.gameObject.SetActive(false);
            v.Rule.enabled = false;
            v.LipLeft.text = v.LipRight.text = v.Star.text = "";
            Clear(v.Chips);
            v.Sleeve.color = T.Text.WithAlpha(0.04f);
            v.Edges.SetActive(true);
            v.CardGroup.alpha = 1;
            HideRoadSlip(v);
            if (p == null) return; // a bare sleeve past the last pocket
            switch (p.Kind)
            {
                case PocketKind.Card:
                {
                    var copy = p.Copy!;
                    var info = Info(copy.Code);
                    if (copy.IsSlab)
                    {
                        // A slab stands in its case: no sleeve drawn round it.
                        v.Slab = true;
                        v.Sleeve.color = T.Text.WithAlpha(0.001f);
                        v.Edges.SetActive(false);
                        SlabView.Rim(v.Back, CardCenter, CardSize);
                    }
                    v.Card.gameObject.SetActive(true);
                    CardFace.Draw(v.Card, copy.Code, info, CardSize);
                    CardFoil.Apply(v.Card, info, copy.Rarity, 0.6f, copy.Look, v.Key);
                    if (copy.IsSlab) SlabView.RimGlass(v.Front, CardCenter, CardSize);
                    if (copy.Rarity != Rarity.Common && copy.Rarity != Rarity.ShortPrint)
                    {
                        v.Rule.enabled = true;
                        v.Rule.color = CardFace.RarityColor(copy.Rarity);
                    }
                    if (p.Framed)
                    {
                        v.Frame.gameObject.SetActive(true);
                        v.LipLeft.rectTransform.sizeDelta = new Vector2(120, 16);
                        v.LipLeft.text = $"<color={T.Tag(T.LibraryGold)}>Framed by Gus</color>";
                    }
                    else
                    {
                        v.LipLeft.rectTransform.sizeDelta = new Vector2(20, 16);
                        v.LipLeft.text = $"<color={Grades.Color(copy.Shown)}>{Grades.Glyph(copy.Shown)}</color>";
                        v.LipRight.text = LipKey(p);
                        Ui.OneLine(v.LipRight, UiTheme.Floor);
                    }
                    Chips(v.Chips, ChipsOf(p), 138);
                    if (p.Entry?.Wanted == true || Profile.Wishlist.ContainsKey(copy.Code)) v.Star.text = "★";
                    if (p.Entry != null && p.Entry.AllDesk) v.CardGroup.alpha = 0.55f;
                    if (p.Sp != null && p.Sp.RoadRank >= 0) BindRoadCard(v, p);
                    break;
                }
                case PocketKind.Ghost:
                {
                    var info = Info(p.Code);
                    v.Sleeve.color = T.Well;
                    v.Ghost.gameObject.SetActive(true);
                    v.Outline.SetActive(true);
                    v.KindEdge.enabled = true;
                    v.KindEdge.color = PlainCards.KindColor(info).WithAlpha(0.7f);
                    v.GNumber.color = T.TextQuiet;
                    v.GNumber.text = GhostNumber(p);
                    Ui.OneLine(v.GNumber, UiTheme.Floor);
                    v.GName.color = T.TextMuted;
                    v.GName.rectTransform.sizeDelta = new Vector2(124, 60);
                    v.GName.text = info?.Name ?? "";
                    v.GName.fontSize = UiTheme.Size(TextRole.Small);
                    FitLines(v.GName);
                    v.GRarity.rectTransform.sizeDelta = new Vector2(124, 18);
                    v.GRarity.color = T.Text;
                    v.GRarity.text = GhostRarity(p.Slot!, 124);
                    v.GWhere.text = GhostWhere(p.Code);
                    v.GWhere.fontSize = UiTheme.Size(TextRole.Caption);
                    FitLines(v.GWhere);
                    v.LipLeft.rectTransform.sizeDelta = new Vector2(80, 16);
                    v.LipLeft.text = $"<color={T.TextDimHex}>Missing</color>";
                    v.LipRight.text = Profile.Wishlist.ContainsKey(p.Code) ? $"<color={T.GoldHex}>★</color>" : $"<color={T.TextDimHex}>☆</color>";
                    break;
                }
                case PocketKind.Spread:
                    BindSpreadPocket(v, p);
                    break;
                case PocketKind.Sealed when p.Sp != null:
                    BindSealedSpreadPocket(v, p);
                    break;
                case PocketKind.Mystery:
                    BindMystery(v, p);
                    break;
                case PocketKind.Sealed:
                {
                    v.Sleeve.color = T.Well;
                    v.Ghost.gameObject.SetActive(true);
                    v.Outline.SetActive(false);
                    v.KindEdge.enabled = false;
                    v.GNumber.color = T.TextDim;
                    // A shop set's sealed pocket keeps its number; a theme's says "?" (its place in the theme says enough).
                    v.GNumber.text = p.List?.Archetype != 0 ? "?" : p.Slot?.Number ?? "?";
                    v.GName.color = T.TextDim;
                    v.GName.rectTransform.sizeDelta = new Vector2(124, 60);
                    v.GName.text = p.List?.Archetype != 0 ? "Not in the shop yet" : "Sealed";
                    v.GName.fontSize = UiTheme.Size(TextRole.Small);
                    FitLines(v.GName);
                    v.GRarity.text = v.GWhere.text = "";
                    v.LipLeft.rectTransform.sizeDelta = new Vector2(80, 16);
                    v.LipLeft.text = $"<color={T.TextDimHex}>Sealed</color>";
                    break;
                }
                case PocketKind.Divider:
                {
                    v.Sleeve.color = T.Text.WithAlpha(0.04f);
                    v.Divider.gameObject.SetActive(true);
                    v.DCaption.text = p.NoArchetype ? "NO ARCHETYPE" : "THEME";
                    v.DName.text = p.NoArchetype ? "No archetype" : p.Theme;
                    v.DName.fontSize = UiTheme.Size(TextRole.Subhead);
                    FitLines(v.DName);
                    v.DCount.text = p.NoArchetype ? $"{p.ThemeHere} cards" : $"{p.ThemeOwned} of {p.ThemeTotal} cards";
                    Ui.OneLine(v.DCount, UiTheme.Floor);
                    // "On these pages" only when the whole theme is on this spread (a long one runs on: its count says enough).
                    int spreadEnd = (index / PerSpread + 1) * PerSpread;
                    bool fits = index + p.ThemeHere < spreadEnd;
                    v.DHere.text = p.Filtered ? $"{p.ThemeHere} shown" : fits ? $"{p.ThemeHere} on these pages" : "";
                    Ui.OneLine(v.DHere, UiTheme.Floor);
                    break;
                }
            }
        }

        /// <summary>Chips left to right (NEW, PICKED, AT DESK, a rank), at most 2 then "+".</summary>
        private static void Chips(RectTransform holder, List<(string text, Color fill, Color ink)> chips, float room)
        {
            float x = 0;
            int shown = 0;
            for (int i = 0; i < chips.Count; i++)
            {
                if (shown == 2 && chips.Count > 2)
                {
                    var plus = Ui.Box(holder, x, 0, 18, 18);
                    Ui.Image(plus, UiTheme.Current.TabOn).raycastTarget = false;
                    var pt = Ui.Text(plus, "+", TextRole.Caption, UiTheme.Current.Text);
                    pt.verticalOverflow = VerticalWrapMode.Overflow;
                    break;
                }
                var (text, fill, ink) = chips[i];
                float w = Mathf.Ceil(Ui.LineWidth(text, Typography.Font(Face.Strong), UiTheme.Size(TextRole.Caption))) + 12;
                if (x + w > room) break;
                var box = Ui.Box(holder, x, 0, w, 18);
                Ui.Image(box, fill).raycastTarget = false;
                var t = Ui.Text(box, text, TextRole.Caption, ink);
                Typography.Strong(t);
                t.verticalOverflow = VerticalWrapMode.Overflow;
                x += w + 4;
                shown++;
            }
        }

        private List<(string text, Color fill, Color ink)> ChipsOf(Pocket p)
        {
            var T = UiTheme.Current;
            var chips = new List<(string, Color, Color)>();
            if (p.Rank > 0) chips.Add(($"#{p.Rank}", p.Rank <= 3 ? T.Gold : T.TabOn, p.Rank <= 3 ? T.OnAccent : T.Text));
            if (p.Pick) chips.Add(("ODILE'S PICK", AlbumLook.OdileInk, T.Text));
            var e = p.Entry;
            if (e == null) return chips;
            if (p.Rank == 0 && e.IsNew) chips.Add(("NEW", AlbumLook.NewTag, T.Text));
            if (p.Rank == 0 && e.AnyPicked) chips.Add(("PICKED", T.Info, T.OnAccent));
            if (e.AllDesk) chips.Add(("AT DESK", T.WarnBar, T.Warn));
            return chips;
        }

        /// <summary>The lip's right side: the active sort's key (UI doc 2.2 / 2.3; checklists and the Appraisal their own).</summary>
        private string LipKey(Pocket p)
        {
            var T = UiTheme.Current;
            var e = p.Entry;
            var copy = p.Copy!;
            if (p.Rank > 0) return $"<color={T.GoldHex}>{(e?.Value ?? 0):N0} DP</color>";
            if (_tab == Tab.Sets)
            {
                int n = Collection.Owned(copy.Code);
                return $"×{n}" + (p.RaritiesAll > 1 ? $" · {p.RaritiesHave}/{p.RaritiesAll} rarities" : "");
            }
            if (e == null) return "";
            if (_tab == Tab.Front) return e.Copies <= 1 ? "" : e.Versions > 1 ? $"×{e.Copies} · {e.Versions} versions" : $"×{e.Copies}";
            string Condition() => copy.IsSlab ? $"Grade {copy.Slab} slab" : Grades.Word(copy.Shown);
            if (_query.EveryCopy)
                return _query.Sort == AlbumSort.Value ? $"<color={T.GoldHex}>{e.Value:N0} DP</color>" : $"<color={Grades.Color(copy.Shown)}>{Condition()}</color>";
            switch (_query.Sort)
            {
                case AlbumSort.Value: return $"<color={T.GoldHex}>{e.Value:N0} DP</color>";
                case AlbumSort.Rarity: return $"<color=#{ColorUtility.ToHtmlStringRGB(CardFace.RarityColor(copy.Rarity))}>{CardFace.RarityShort(copy.Rarity)}</color>";
                case AlbumSort.Condition: return $"<color={Grades.Color(copy.Shown)}>{Condition()}</color>";
                default:
                    if (e.Copies <= 1) return "";
                    return e.Versions > 1 ? $"×{e.Copies} · {e.Versions} versions" : $"×{e.Copies}";
            }
        }

        private string GhostNumber(Pocket p)
        {
            var slot = p.Slot!;
            if (p.List?.Archetype != 0)
            {
                var label = slot.Number; // "MRD-069": the earliest printing
                int dash = label.IndexOf('-');
                return dash > 0 ? label.Substring(0, dash) + " " + label.Substring(dash + 1) : label;
            }
            return slot.Number;
        }

        /// <summary>The rarity (in this set): its name if it fits, else its short form; several: the rarest + " +k".</summary>
        private static string GhostRarity(ChecklistSlot slot, float room)
        {
            if (slot.Rarities.Count == 0) return "";
            var rarest = slot.Rarities.OrderByDescending(Pricing.Unit).ThenByDescending(r => (int)r).First();
            var more = slot.Rarities.Count > 1 ? $" +{slot.Rarities.Count - 1}" : "";
            var color = "#" + ColorUtility.ToHtmlStringRGB(CardFace.RarityColor(rarest));
            var name = Rarities.Name(rarest) + more;
            bool fits = Ui.LineWidth(name, Typography.Font(Face.Body), UiTheme.Size(TextRole.Caption)) <= room;
            return $"<color={color}>{(fits ? Rarities.Name(rarest) : CardFace.RarityShort(rarest))}</color>{more}";
        }

        private readonly Dictionary<uint, string> _whereCache = new Dictionary<uint, string>();

        /// <summary>A ghost's best path, two lines: "Metal Raiders\n1 in 7 packs", "Card Trader\n2 tokens", "On sale from 2008".</summary>
        private string GhostWhere(uint code)
        {
            if (_whereCache.TryGetValue(code, out var known)) return known;
            var offers = Offers(code);
            var sale = offers.Where(o => o.State == OfferState.OnSale).OrderByDescending(o => BestOdds(o)).FirstOrDefault();
            string words;
            // Only packs on sale are named (a sealed set's name, year or level is a spoiler): else the Card Trader.
            if (sale != null) words = $"{(_openSet != null && sale.Set.Info.Code == _openSet.Set.Info.Code ? "This set" : sale.Set.Info.Name)}\n{(sale.Odds.Count > 0 ? sale.Odds.OrderByDescending(x => x.PerPack).First().Text : "")}";
            else
            {
                int cost = _state.Printings != null ? CardTrader.Cost(code, _state.Printings, _cards) : 0;
                words = cost > 0 ? $"Card Trader\n{cost} token{(cost == 1 ? "" : "s")}" : "Arrives later";
            }
            return _whereCache[code] = words;
        }

        /// <summary>An offer's best odds: the most copies a pack gives of the card at any of its rarities.</summary>
        private static double BestOdds(PackOffer o) => o.Odds.Count == 0 ? 0 : o.Odds.Max(x => x.PerPack);

        // ---- Grid tiles -------------------------------------------------------------------------------------------

        private void BuildGrid()
        {
            if (_tiles != null) return;
            var T = UiTheme.Current;
            _tiles = new GridTile[PerGrid];
            for (int i = 0; i < PerGrid; i++)
            {
                var g = new GridTile();
                g.Root = Ui.Box(_gridRoot, 209 * (i % 5), 147 * (i / 5), 200, 140);
                g.Root.name = "Tile";
                g.Fill = Ui.Image(g.Root, T.Inset);
                g.Back = Ui.Stretched("Back", g.Root, Vector2.zero, Vector2.one);
                g.Card = Ui.Box(g.Root, 6, 9, GridCard.x, GridCard.y).gameObject.AddComponent<RawImage>();
                g.Card.raycastTarget = false;
                g.CardGroup = g.Card.gameObject.AddComponent<CanvasGroup>();
                g.CardGroup.blocksRaycasts = false;
                g.Front = Ui.Stretched("Front", g.Root, Vector2.zero, Vector2.one);
                g.Name = Ui.Text(Ui.Box(g.Root, 98, 8, 96, 42), "", TextRole.Small, T.Text, TextAnchor.UpperLeft);
                g.Rarity = Ui.Text(Ui.Box(g.Root, 98, 54, 96, 18), "", TextRole.Caption, T.Text, TextAnchor.MiddleLeft);
                g.Cond = Ui.Text(Ui.Box(g.Root, 98, 74, 96, 18), "", TextRole.Caption, T.Text, TextAnchor.MiddleLeft);
                g.Key = Ui.Text(Ui.Box(g.Root, 98, 94, 96, 18), "", TextRole.Caption, T.TextMuted, TextAnchor.MiddleLeft);
                g.Chips = Ui.Box(g.Root, 98, 114, 96, 18);
                g.Star = Ui.Text(Ui.Box(g.Root, 178, 8, 18, 18), "", TextRole.Caption, T.Gold);
                foreach (var t in new[] { g.Name, g.Rarity, g.Cond, g.Key, g.Star }) { t.supportRichText = true; t.verticalOverflow = VerticalWrapMode.Overflow; }
                g.Divider = Ui.Stretched("Divider", g.Root, Vector2.zero, Vector2.one);
                Ui.Image(g.Divider, T.Quote).raycastTarget = false;
                Stitch(g.Divider, 200, 140, T.Brass.WithAlpha(0.6f), 0);
                g.DCaption = Ui.Text(Ui.Box(g.Divider, 12, 6, 176, 18), "", TextRole.Caption, T.OnAccent.WithAlpha(0.7f), TextAnchor.MiddleLeft);
                Typography.Strong(g.DCaption);
                g.DName = Ui.Text(Ui.Box(g.Divider, 12, 26, 176, 60), "", TextRole.Subhead, T.OnAccent, TextAnchor.UpperLeft);
                Typography.Strong(g.DName);
                g.DCount = Ui.Text(Ui.Box(g.Divider, 12, 92, 176, 22), "", TextRole.Small, T.OnAccent, TextAnchor.MiddleLeft);
                g.Divider.gameObject.SetActive(false);
                var tile = g;
                Ui.Clickable(g.Root, () => ClickPocket(tile.Index));
                UiHover.Add(g.Root, HoverStyle.Row, fill: g.Fill);
                _tiles[i] = g;
            }
        }

        /// <summary>For checks (JAK-110): the shown grid tiles' name texts.</summary>
        internal List<Text> DebugTileNameTexts => (_tiles ?? Array.Empty<GridTile>()).Where(t => t.Root.gameObject.activeInHierarchy).Select(t => t.Name).ToList();

        private void BindTile(GridTile g, int index)
        {
            var T = UiTheme.Current;
            g.Index = index;
            var list = CurrentView.Pockets;
            var p = index >= 0 && index < list.Count ? list[index] : null;
            g.Root.gameObject.SetActive(p != null);
            if (p == null) return;
            Clear(g.Back);
            Clear(g.Front);
            Clear(g.Chips);
            g.Card.gameObject.SetActive(false);
            g.Divider.gameObject.SetActive(false);
            g.Fill.color = T.Inset;
            g.Name.text = g.Rarity.text = g.Cond.text = g.Key.text = g.Star.text = "";
            g.CardGroup.alpha = 1;
            switch (p.Kind)
            {
                case PocketKind.Card when RoadUnrevealed(p):
                    BindRoadSealedTile(g, p);
                    break;
                case PocketKind.Card:
                {
                    var copy = p.Copy!;
                    var info = Info(copy.Code);
                    var center = new Vector2(6 + 42 - 100, 70 - (9 + 61));
                    if (copy.IsSlab) SlabView.Rim(g.Back, center, GridCard);
                    g.Card.gameObject.SetActive(true);
                    CardFace.Draw(g.Card, copy.Code, info, GridCard);
                    CardFoil.Apply(g.Card, info, copy.Rarity, 0.6f, copy.Look);
                    if (copy.IsSlab) SlabView.RimGlass(g.Front, center, GridCard);
                    g.Name.text = info?.Name ?? "";
                    g.Name.fontSize = UiTheme.Size(TextRole.Small);
                    FitLines(g.Name);
                    g.Rarity.text = $"<color=#{ColorUtility.ToHtmlStringRGB(CardFace.RarityColor(copy.Rarity))}>{CardFace.RarityShort(copy.Rarity)}</color>";
                    g.Cond.text = _query.EveryCopy && _tab == Tab.Cards ? CardDetail.PrintingTag(copy)
                        : $"<color={Grades.Color(copy.Shown)}>{Grades.Glyph(copy.Shown)} {(copy.IsSlab ? $"Grade {copy.Slab}" : Grades.Word(copy.Shown))}</color>";
                    Ui.OneLine(g.Cond, UiTheme.Floor);
                    g.Key.text = p.Rank > 0 ? $"#{p.Rank} · <color={T.GoldHex}>{(p.Entry?.Value ?? 0):N0} DP</color>" : p.Framed ? $"<color={T.Tag(T.LibraryGold)}>Framed by Gus</color>" : LipKey(p);
                    Ui.OneLine(g.Key, UiTheme.Floor);
                    Chips(g.Chips, ChipsOf(p).Where(c => p.Rank == 0 || !c.text.StartsWith("#")).ToList(), 96);
                    if (Profile.Wishlist.ContainsKey(copy.Code)) g.Star.text = "★";
                    if (p.Entry != null && p.Entry.AllDesk) g.CardGroup.alpha = 0.55f;
                    break;
                }
                case PocketKind.Ghost:
                    g.Fill.color = T.Well;
                    g.Name.text = Info(p.Code)?.Name ?? "";
                    g.Name.color = T.TextMuted;
                    FitLines(g.Name);
                    g.Rarity.text = $"<color={T.TextQuiet.ToHex()}>{GhostNumber(p)}</color>";
                    g.Cond.text = GhostRarity(p.Slot!, 96);
                    g.Key.text = $"<color={T.TextDimHex}>Missing</color>";
                    g.Star.text = Profile.Wishlist.ContainsKey(p.Code) ? "★" : "";
                    break;
                case PocketKind.Note:
                case PocketKind.Spread:
                case PocketKind.Sealed when p.Sp != null:
                case PocketKind.Mystery:
                    BindSpreadTile(g, p);
                    break;
                case PocketKind.Sealed:
                    g.Fill.color = T.Well;
                    g.Name.text = $"<color={T.TextDimHex}>{(p.List?.Archetype != 0 ? "Not in the shop yet" : "Sealed")}</color>";
                    FitLines(g.Name);
                    g.Rarity.text = $"<color={T.TextDimHex}>{(p.List?.Archetype != 0 ? "?" : p.Slot?.Number ?? "?")}</color>";
                    g.Key.text = $"<color={T.TextDimHex}>Sealed</color>";
                    break;
                case PocketKind.Divider:
                    g.Divider.gameObject.SetActive(true);
                    g.DCaption.text = p.NoArchetype ? "NO ARCHETYPE" : "THEME";
                    g.DName.text = p.NoArchetype ? "No archetype" : p.Theme;
                    g.DName.fontSize = UiTheme.Size(TextRole.Subhead);
                    FitLines(g.DName);
                    g.DCount.text = p.NoArchetype ? $"{p.ThemeHere} cards" : $"{p.ThemeOwned} of {p.ThemeTotal} cards";
                    Ui.OneLine(g.DCount, UiTheme.Floor);
                    break;
            }
            if (p.Kind != PocketKind.Divider && p.Kind != PocketKind.Note && p.Kind != PocketKind.Spread) g.Name.color = p.Kind == PocketKind.Card ? T.Text : g.Name.color;
        }

        // ---- Showing, turning ---------------------------------------------------------------------------------

        private int Count => CurrentView.Pockets.Count;
        private int Spreads => Math.Max(1, (Count + PerSpread - 1) / PerSpread);
        private int GridPages => Math.Max(1, (Count + PerGrid - 1) / PerGrid);
        private int PageOf(int index) => _grid ? index / PerGrid : index / PerSpread;
        private int Pages => _tab == Tab.Front ? FrontSpreads : _grid ? GridPages : Spreads;

        private void HideBook()
        {
            FinishTurn();
            CardFoil.ClearAlbumSweeps(GusSweepKey); // hidden pockets never update, so their sweeps end here
            _book.gameObject.SetActive(false);
            _gridRoot.gameObject.SetActive(false);
            _scrub.gameObject.SetActive(false);
            _empty.gameObject.SetActive(false);
            _bubble.gameObject.SetActive(false);
            _shown = -1;
            HideSpreadPages();
        }

        /// <summary>The book (or grid) at the cursor's spread, drawn at once (a tab, a sort, a filter: no turn).</summary>
        private void ShowBook()
        {
            FinishTurn();
            if (_tab == Tab.Front) { HideSpreadPages(); ShowFrontBook(); return; }
            HideFrontPages();
            if (SpreadPagesShown) { DrawSpreadPages(); return; }
            HideSpreadPages();
            var view = CurrentView;
            view.Cursor = Mathf.Clamp(view.Cursor, 0, Math.Max(0, view.Pockets.Count - 1));
            _book.gameObject.SetActive(!_grid);
            _gridRoot.gameObject.SetActive(_grid);
            _scrub.gameObject.SetActive(true);
            if (_grid) BuildGrid();
            DrawSpread(PageOf(view.Cursor));
            EmptyState();
        }

        /// <summary>Binds every shown pocket for page / spread <paramref name="page"/> (18 or 25 in one frame).</summary>
        private void DrawSpread(int page)
        {
            if (SpreadPagesShown) { DrawSpreadPages(); return; }
            _shown = page;
            _shownGrid = _grid;
            _shownView = CurrentView;
            if (_grid) CardFoil.ClearAlbumSweeps(GusSweepKey); // the pages' sweeps end with them (a grid never sweeps)
            if (_grid)
                for (int i = 0; i < PerGrid; i++) BindTile(_tiles![i], page * PerGrid + i);
            else
                for (int i = 0; i < PerPage; i++)
                {
                    _left[i].Root.gameObject.SetActive(true);
                    _right[i].Root.gameObject.SetActive(true);
                    BindPocket(_left[i], page * PerSpread + i);
                    BindPocket(_right[i], page * PerSpread + PerPage + i);
                }
            PageWords();
            PlaceCursor();
            Summary();
            if (!_grid) Arrive(BookViews());
        }

        private void PageWords()
        {
            if (_tab == Tab.Front) { FrontPageWords(); return; }
            int n = Count;
            int pagesAll = Math.Max(1, (n + PerPage - 1) / PerPage);
            if (n == 0) _pageText.text = "Page 1 of 1";
            else if (_grid) _pageText.text = $"Page {_shown + 1} of {GridPages}";
            else if (_shown * PerSpread + PerPage >= n && n > 0 && _shown == Spreads - 1) _pageText.text = $"Page {pagesAll} of {pagesAll}";
            else _pageText.text = $"Pages {_shown * 2 + 1}-{_shown * 2 + 2} of {pagesAll}";
            _pageNumL.text = $"{_shown * 2 + 1}";
            _pageNumR.text = _shown * PerSpread + PerPage < n ? $"{_shown * 2 + 2}" : "";
            _prev.interactable = _shown > 0;
            _next.interactable = _shown < Pages - 1;
            int spreads = Pages;
            float w = Mathf.Max(28, 908f / spreads);
            float x = 64 + (spreads <= 1 ? 0 : (908 - w) * _shown / (spreads - 1));
            _thumb.anchoredPosition = new Vector2(x, _thumb.anchoredPosition.y);
            _thumb.sizeDelta = new Vector2(w, 14);
        }

        /// <summary>The gold frame round the cursor's pocket (hidden while the mouse drives, as everywhere).</summary>
        private void PlaceCursor()
        {
            if (_tab == Tab.Front) { PlaceFrontCursor(); return; }
            if (SpreadPagesShown) { PlaceSpreadCursor(); return; }
            int at = CurrentView.Cursor;
            RectTransform? target = null;
            if (_grid && _tiles != null) target = _tiles.FirstOrDefault(t => t.Index == at && t.Root.gameObject.activeSelf)?.Root;
            else if (!_grid) target = _left.Concat(_right).FirstOrDefault(v => v.Index == at && v.Root.gameObject.activeInHierarchy)?.Root;
            if (target == null || at >= Count) { _cursorFrame.gameObject.SetActive(false); return; }
            _cursorFrame.gameObject.SetActive(true);
            // On the page (or the grid), over the pocket and after every pocket: the frame reaches into the gutters, and a
            // neighbour drawn later would cover it there.
            _cursorFrame.SetParent(target.parent, false);
            _cursorFrame.anchorMin = target.anchorMin;
            _cursorFrame.anchorMax = target.anchorMax;
            _cursorFrame.pivot = target.pivot;
            _cursorFrame.localRotation = Quaternion.identity;
            _cursorFrame.localScale = Vector3.one;
            _cursorFrame.anchoredPosition = target.anchoredPosition + new Vector2(4 * (2 * target.pivot.x - 1), 4 * (2 * target.pivot.y - 1));
            _cursorFrame.sizeDelta = target.sizeDelta + new Vector2(8, 8);
            _cursorFrame.SetAsLastSibling();
            if (_cursorFrame.Find("Mark") is RectTransform mark)
            {
                // Pockets: all 10 px outside (their caption runs to the bottom edge, their chips start 6 px in). Grid tiles: 6 px
                // outside and 4 over the tile's margin (a tile keeps 4 px clear at its right, 6 to 8 elsewhere), so the grid's
                // outer tiles keep the frame within 6 px of the grid. (A mutant may be set after the frame was built.)
                float o = DebugOldCursorOffsets ? 0 : _grid ? GridMarkOut : CursorMarkOut;
                mark.offsetMin = new Vector2(-o, -o);
                mark.offsetMax = new Vector2(o, o);
                FocusMark.Resnap(mark);
            }
            _cursorTarget = target;
        }

        private RectTransform? _cursorTarget;

        /// <summary>
        /// For checks: the cursor frame now (screen pixels): its bands' outer and inner rects, the rects of what the pocket (or
        /// tile) under it shows that a band must not cover (caption, rarity mark, chips, star, card, a tile's words), and the
        /// book's rect it must stay inside. Null when no cursor shows.
        /// </summary>
        public (Rect outer, Rect inner, List<(string name, Rect rect)> contents, Rect book, string target)? DebugCursorGeometry
        {
            get
            {
                var mark = _cursorFrame != null && _cursorFrame.gameObject.activeInHierarchy ? (_cursorFrame.Find("Mark") as RectTransform ?? _cursorFrame) : null;
                if (mark == null || _cursorTarget == null) return null;
                var outer = ScreenRectOf(mark);
                float px = FocusMark.Total * mark.lossyScale.x;
                var inner = Rect.MinMaxRect(outer.xMin + px, outer.yMin + px, outer.xMax - px, outer.yMax - px);
                var contents = new List<(string, Rect)>();
                var pocket = _left.Concat(_right).FirstOrDefault(v => v.Root == _cursorTarget);
                var tile = _tiles?.FirstOrDefault(t => t.Root == _cursorTarget);
                void Add(string name, Component? c) { if (c != null && c.gameObject.activeInHierarchy) contents.Add((name, ScreenRectOf((RectTransform)c.transform))); }
                if (pocket != null)
                {
                    if (pocket.LipLeft.text.Length > 0) Add("rarity mark", pocket.LipLeft);
                    if (pocket.LipRight.text.Length > 0) Add("caption", pocket.LipRight);
                    if (pocket.Star.text.Length > 0) Add("star", pocket.Star);
                    Add("chips", pocket.Chips);
                    Add("card", pocket.Card);
                }
                else if (tile != null)
                {
                    foreach (var (name, t) in new[] { ("name", tile.Name), ("rarity", tile.Rarity), ("condition", tile.Cond), ("key", tile.Key), ("star", tile.Star) })
                        if (t.text.Length > 0) Add(name, t);
                    Add("chips", tile.Chips);
                    Add("card", tile.Card);
                }
                // The area it must stay in: the book for its pages (its rim included); for the grid, the grid grown by the 6 px
                // the frame may reach past an outer tile (the margin round the zone is empty there).
                Rect area;
                if (tile == null) area = ScreenRectOf(_book);
                else
                {
                    var g = ScreenRectOf(_gridRoot);
                    float m = (GridMarkOut + 4) * _gridRoot.lossyScale.x;
                    area = Rect.MinMaxRect(g.xMin - m, g.yMin - m, g.xMax + m, g.yMax + m);
                }
                return (outer, inner, contents, area, _cursorTarget.name);
            }
        }

        private static Rect ScreenRectOf(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(null, c[0]), b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private void Flip()
        {
            if (Time.unscaledTime - _lastFlip < 0.12f) return;
            _lastFlip = Time.unscaledTime;
            Sounds.Play("flip", 0.6f, 0.85f, ui: true);
        }

        // ---- The page turn's sound (ALBUM-NEXT-AUDIO 2.4): the book's spreads; grid pages, the layout toggle and the Sets
        // shelf keep Flip's light switch sound --------------------------------------------------------------------------

        private static readonly string[] TurnNames = { "pageturn", "pageturn_2", "pageturn_3" };
        private static readonly string[] FastNames = { "pageturn_fast", "pageturn_fast_2" };
        private readonly System.Random _turnRng = new System.Random(0xA1B0); // its own generator, never UnityEngine.Random
        private float _lastTurnSound = -10;
        private int _turnVariant = -1, _fastVariant;

        /// <summary>A spread turning in pages mode (animated or not): a full turn when the last was 0.45 s ago or more, a short
        /// one while flipping through, nothing when faster than about 8 a second. Backward turns play a little lower.</summary>
        private void TurnSound(int dir)
        {
            float now = Time.unscaledTime, gap = now - _lastTurnSound;
            if (gap < 0.12f) return;
            _lastTurnSound = now;
            float pitch = dir < 0 ? 0.94f : 1f;
            if (gap >= 0.45f)
            {
                _turnVariant = (_turnVariant + 1 + _turnRng.Next(2)) % 3; // never the same variant twice running
                Sounds.Play(TurnNames[_turnVariant], 1f, pitch, ui: true);
            }
            else
            {
                _fastVariant ^= 1;
                Sounds.Play(FastNames[_fastVariant], 1f, pitch, ui: true);
            }
        }

        /// <summary>
        /// Moves the cursor to <paramref name="to"/> (clamped to the pockets); another spread turns to it: animated by one
        /// spread in pages mode (unless reduced motion), else at once. The panel follows.
        /// </summary>
        private void MoveCursor(int to, bool animate = true)
        {
            FinishTurn();
            var view = CurrentView;
            if (view.Pockets.Count == 0) return;
            to = Mathf.Clamp(to, 0, view.Pockets.Count - 1);
            int from = PageOf(view.Cursor), page = PageOf(to);
            view.Cursor = to;
            if (page != _shown || _shownGrid != _grid || _shownView != view)
            {
                if (animate && !_grid && !FxSettings.ReducedMotion && Math.Abs(page - _shown) == 1 && _shownView == view && _shownGrid == _grid)
                    StartTurn(page > _shown ? 1 : -1);
                else
                {
                    if (_grid) Flip(); else TurnSound(page >= _shown ? 1 : -1);
                    DrawSpread(page);
                }
            }
            else PlaceCursor();
            PanelChanged();
        }

        /// <summary>Q/E, LB/RB, PageUp/Down, the wheel, the arrows: a spread (or grid page) on, the cursor at its place on it.</summary>
        private void TurnBy(int delta)
        {
            if (_tab == Tab.Front) { FrontTurnBy(delta); return; }
            var view = CurrentView;
            if (view.Pockets.Count == 0) return;
            int per = _grid ? PerGrid : PerSpread;
            int page = PageOf(view.Cursor) + delta;
            if (page < 0 || page >= Pages) return;
            int slot = view.Cursor % per;
            int to = Math.Min(page * per + slot, view.Pockets.Count - 1);
            MoveCursor(to);
        }

        private void StartTurn(int dir)
        {
            _turning = true;
            _turnHalf = false;
            _turnStart = Time.unscaledTime;
            _turnDir = dir;
            _turnTo = _shown + dir;
            DebugTurnBinds = 0;
            TurnSound(dir);
            var T = UiTheme.Current;
            _leaf.gameObject.SetActive(true);
            _leaf.SetAsLastSibling();
            _cursorFrame.SetParent(_book, false);
            _cursorFrame.gameObject.SetActive(false);
            // Forward: the right page lifts (pivot at the spine, its left edge); backward: the left page.
            _leafTiles = dir > 0 ? _right : _left;
            Leaf(dir > 0 ? 532 : 10, dir > 0 ? 0 : 1);
            foreach (var t in _leafTiles) { var at = t.Root.anchoredPosition; t.Root.SetParent(_leaf, false); t.Root.anchoredPosition = at; }
            _leafScrim.transform.SetAsLastSibling();
            // Under it, the next spread's page on that side is already in place.
            var under = _spare;
            for (int i = 0; i < PerPage; i++)
            {
                Place(under[i], dir > 0 ? _pageR : _pageL, i);
                under[i].Root.gameObject.SetActive(true);
                BindPocket(under[i], _turnTo * PerSpread + (dir > 0 ? PerPage : 0) + i);
            }
            if (dir > 0) _right = under; else _left = under;
            _spare = new List<PocketView>();
            _pageNumL.text = _pageNumR.text = "";
        }

        /// <summary>The leaf over a page: its left edge at <paramref name="x"/> with the pivot at <paramref name="pivotX"/> (the spine).</summary>
        private void Leaf(float x, float pivotX)
        {
            _leaf.pivot = new Vector2(pivotX, 1);
            _leaf.anchoredPosition = new Vector2(x + 502 * pivotX, -10);
            _leaf.localScale = Vector3.one;
        }

        private void AdvanceTurn()
        {
            if (_fTurning) { AdvanceFrontTurn(); return; }
            if (!_turning) return;
            float t = (Time.unscaledTime - _turnStart) / 0.2f;
            if (t >= 1) { FinishTurn(); return; }
            if (t < 0.5f)
            {
                float k = t / 0.5f;
                _leaf.localScale = new Vector3(1 - k * k, 1, 1);
                _leafScrim.color = UiTheme.Current.Scrim.WithAlpha(0.35f * k);
            }
            else
            {
                if (!_turnHalf) Half();
                float k = (t - 0.5f) / 0.5f;
                _leaf.localScale = new Vector3(1 - (1 - k) * (1 - k), 1, 1);
                _leafScrim.color = UiTheme.Current.Scrim.WithAlpha(0.35f * (1 - k));
            }
        }

        /// <summary>The turn's half: the leaf over the other page, its tiles rebound to the new spread's page on that side.</summary>
        private void Half()
        {
            _turnHalf = true;
            Leaf(_turnDir > 0 ? 10 : 532, _turnDir > 0 ? 1 : 0);
            for (int i = 0; i < PerPage; i++) BindPocket(_leafTiles[i], _turnTo * PerSpread + (_turnDir > 0 ? 0 : PerPage) + i);
        }

        /// <summary>Ends a turn now (its end state drawn this frame): any input during a turn calls this first.</summary>
        private void FinishTurn()
        {
            if (_fTurning) { FinishFrontTurn(); return; }
            if (!_turning) return;
            if (!_turnHalf) Half();
            _turning = false;
            var page = _turnDir > 0 ? _pageL : _pageR;
            var old = _turnDir > 0 ? _left : _right;
            for (int i = 0; i < PerPage; i++) Place(_leafTiles[i], page, i);
            foreach (var o in old) o.Root.gameObject.SetActive(false);
            if (_turnDir > 0) _left = _leafTiles; else _right = _leafTiles;
            _spare = old;
            _leaf.gameObject.SetActive(false);
            _leaf.localScale = Vector3.one;
            _shown = _turnTo;
            PageWords();
            PlaceCursor();
            Summary();
            // While the turn key is held (the repeat is coming) the spread is only passed through: no sweep, so flipping never
            // strobes; the spread you stop on sweeps once the key is let go (PendingSweep).
            TurnArrival(() => Arrive(BookViews(), force: true));
        }

        // ---- The arrival sweep (ALBUM-NEXT-ART 5): a band of light over each Rare-or-better pocket, staggered by column ----

        private int _pocketKeys;
        /// <summary>What the last sweep (or skipped sweep) showed: the same pockets redrawn (a wishlist star, a panel) don't sweep again.</summary>
        private string _sweepSig = "";
        /// <summary>An arrival waiting for the turn key to be let go (or for the closed cover, the landings or a reveal to end).</summary>
        private Action? _pendingArrive;
        /// <summary>For `-albummutant noarrival` (JAK-206, JAK-207): an arrival sweeps nothing. For `sweepunder`: the closed cover doesn't hold it.</summary>
        internal static bool DebugNoArrivalSweep, DebugSweepUnderCover;
        /// <summary>For `-albummutant latesweep` (JAK-206): seconds an arrival's sweeps set off late.</summary>
        internal static float DebugSweepLate;
        /// <summary>A moment an arrival waits for is running (the closed cover, the landings, a reveal).</summary>
        private bool SweepMustWait => MomentRunning && !DebugSweepUnderCover;
        /// <summary>For checks: arrivals that swept, and turns whose spread got none (held or fast).</summary>
        public int DebugSweeps { get; private set; }
        public int DebugSweepsSkipped { get; private set; }
        /// <summary>For checks: the sweeps started by the last arrival (pocket index or Front stop, rarity, start delay after it).</summary>
        public List<(int index, Rarity rarity, float delay)> DebugLastSweep { get; } = new List<(int, Rarity, float)>();
        /// <summary>For checks: an arrival is waiting (a held key, a moment).</summary>
        public bool DebugSweepPending => _pendingArrive != null;
        private readonly List<(int index, RectTransform art)> _arrived = new List<(int, RectTransform)>();
        /// <summary>For checks: the last arrival's card pictures (pocket index or Front stop, its screen rect), swept or not.</summary>
        public List<(int index, Rect screen)> DebugArrivalRects => _arrived.Where(a => a.art != null && a.art.gameObject.activeInHierarchy).Select(a => (a.index, ScreenRect(a.art))).ToList();
        /// <summary>For checks: the pocket objects on screen (index in the view, its cover key, its card's screen rect).</summary>
        public List<(int index, uint key, Rect screen)> DebugPocketRects => _left.Concat(_right).Concat(_spLeftViews).Concat(_spRightViews)
            .Where(v => v.Root.gameObject.activeInHierarchy && v.Card.gameObject.activeSelf).Select(v => (v.Index, v.Key, ScreenRect(v.Card.rectTransform))).ToList();

        private static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var a = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            var b = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        private IEnumerable<(PocketView v, bool right)> BookViews() => _left.Select(v => (v, false)).Concat(_right.Select(v => (v, true)));

        /// <summary>A turn ended: its spread arrives now, or once the held turn key is let go.</summary>
        private void TurnArrival(Action arrive)
        {
            var held = HeldNow();
            if (held != Held.TurnOn && held != Held.TurnBack) { _pendingArrive = null; arrive(); return; }
            _pendingArrive = arrive;
            _sweepSig = "";
            CardFoil.ClearAlbumSweeps(GusSweepKey); // the spread left behind stops sweeping as it's passed
            DebugSweepsSkipped++;
        }

        /// <summary>Each frame: a waiting arrival goes once nothing holds it (no turn, no held turn key, no moment).</summary>
        private void PendingSweep()
        {
            if (_pendingArrive == null || _turning || _fTurning || SweepMustWait || Time.frameCount - _openedAt <= 2) return;
            var held = HeldNow();
            if (held == Held.TurnOn || held == Held.TurnBack) return;
            var arrive = _pendingArrive;
            _pendingArrive = null;
            arrive();
        }

        /// <summary>One card picture that may sweep: its index (or stop), cover key, picture, rarity (null: no card), column and row.</summary>
        private readonly struct SweepItem
        {
            public readonly int Index; public readonly uint Key; public readonly RectTransform Art; public readonly Rarity? Rarity; public readonly int Col, Row; public readonly int CopyId;
            public SweepItem(int index, uint key, RectTransform art, Rarity? rarity, int col, int row, int copyId)
            {
                Index = index; Key = key; Art = art; Rarity = rarity; Col = col; Row = row; CopyId = copyId;
            }
        }

        /// <summary>
        /// The arrival: when what's shown differs from the last arrival (or <paramref name="force"/>), every Rare-or-better
        /// picture gets a sweep, 45 ms a column (left page 0-2, right 3-5) and 15 ms a row after the first. None in grid mode,
        /// with foils off or under reduced motion. Nothing waits on it (CardFoil.Update drives it in the shader).
        /// </summary>
        private void Sweep(List<SweepItem> items, string place, bool force)
        {
            var sig = place + "|" + string.Join(",", items.Select(i => $"{i.Index}:{i.CopyId}"));
            if (!force && sig == _sweepSig) return;
            _sweepSig = sig;
            _pendingArrive = null;
            DebugLastSweep.Clear();
            _arrived.Clear();
            foreach (var it in items) if (it.Rarity != null) _arrived.Add((it.Index, it.Art));
            CardFoil.ClearAlbumSweeps(GusSweepKey); // a new arrival starts its own; the last one's stop
            if ((_grid && _tab != Tab.Front) || CardFoil.Mode == CardFoil.Display.Off || FxSettings.ReducedMotion) return;
            if (DebugNoArrivalSweep) return;
            float now = Time.unscaledTime;
            bool any = false;
            foreach (var it in items)
            {
                if (it.Rarity is not Rarity r || r < Rarity.Rare) continue;
                float delay = 0.045f * it.Col + 0.015f * it.Row;
                var color = CardFoil.PrizeColor(r);
                color.a = CardFoil.SweepStrength(r);
                CardFoil.Prizes[it.Key] = new CardFoil.PrizeRun { Start = now + DebugSweepLate + delay, Duration = 0.48f, Kind = CardFoil.PrizeKind.Sweep, Color = color };
                DebugLastSweep.Add((it.Index, r, delay));
                any = true;
            }
            if (any) DebugSweeps++;
        }

        /// <summary>A book spread arrived (a turn ended, a jump, a tab, the Album opening, a filter or sort with other pockets).</summary>
        private void Arrive(IEnumerable<(PocketView v, bool right)> views, bool force = false)
        {
            var items = new List<SweepItem>();
            foreach (var (v, right) in views)
            {
                if (!v.Root.gameObject.activeInHierarchy) continue;
                var pocket = v.Index >= 0 && v.Index < CurrentView.Pockets.Count ? CurrentView.Pockets[v.Index] : null;
                bool card = pocket != null && pocket.Kind == PocketKind.Card && pocket.Copy != null && v.Card.gameObject.activeSelf && !RoadPending(pocket);
                var at = v.Root.anchoredPosition;
                int col = Mathf.Clamp(Mathf.RoundToInt((at.x - 14) / 162f), 0, 2) + (right ? 3 : 0);
                int row = Mathf.Clamp(Mathf.RoundToInt((-at.y - 8) / 232f), 0, 2);
                items.Add(new SweepItem(v.Index, v.Key, v.Card.rectTransform, card ? pocket!.Copy!.Rarity : (Rarity?)null, col, row, pocket?.Copy?.Id ?? 0));
            }
            Sweep(items, $"{_tab}:{(CurrentView == _spreadView ? "spread" : "book")}", force);
        }

        // ---- The scrubber -------------------------------------------------------------------------------------------

        private void ScrubTo(Vector2 screen, bool jump)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_track, screen, null, out var local)) return;
            int pages = Pages;
            int page = pages <= 1 ? 0 : Mathf.Clamp(Mathf.RoundToInt(local.x / 908f * (pages - 1)), 0, pages - 1);
            if (jump)
            {
                _bubble.gameObject.SetActive(false);
                FinishTurn();
                if (_tab == Tab.Front) { if (page != _fSpread) FrontJump(page); return; }
                int per = _grid ? PerGrid : PerSpread;
                if (page != _shown) MoveCursor(page * per, animate: false);
                return;
            }
            _bubble.gameObject.SetActive(true);
            _bubble.SetAsLastSibling();
            float x = 64 + (pages <= 1 ? 0 : 908f * page / (pages - 1));
            _bubble.anchoredPosition = new Vector2(Mathf.Clamp(x - 110, 0, 1036 - 220), _bubble.anchoredPosition.y);
            _bubbleText.text = BubbleWords(page);
            _bubbleText.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_bubbleText, UiTheme.Floor);
        }

        private string BubbleWords(int page)
        {
            if (_tab == Tab.Front) return FrontBubble(page);
            int per = _grid ? PerGrid : PerSpread;
            var pockets = CurrentView.Pockets.Skip(page * per).Take(per).ToList();
            string where = _grid ? $"Page {page + 1}" : $"Pages {page * 2 + 1}-{page * 2 + 2}";
            var first = pockets.FirstOrDefault();
            if (first == null) return where;
            if (_tab == Tab.Cards && _query.Sort == AlbumSort.Theme)
            {
                var divider = pockets.FirstOrDefault(p => p.Kind == PocketKind.Divider) ?? first;
                return $"{where} · {(divider.Kind == PocketKind.Divider ? (divider.NoArchetype ? "No archetype" : divider.Theme) : ThemeOf(divider))}";
            }
            if (first.Kind != PocketKind.Card) return $"{where} · {first.Slot?.Number ?? ""}";
            var key = _tab == Tab.Cards && _query.Sort == AlbumSort.Name ? Cut12(NameOf(first.Copy!.Code))
                : _tab == Tab.Cards && _query.Sort == AlbumSort.SetNumber ? SetKeyWords(first)
                : System.Text.RegularExpressions.Regex.Replace(LipKey(first), "<.*?>", "");
            return key.Length > 0 ? $"{where} · {key}" : where;
        }

        private static string Cut12(string s) => s.Length > 12 ? s.Substring(0, 12) + "…" : s;

        /// <summary>"PGD 2003": a pocket's set number key as the scrubber shows it.</summary>
        private string SetKeyWords(Pocket p)
        {
            var label = p.Entry?.SetNumber ?? "";
            int dash = label.IndexOf('-');
            var prefix = dash > 0 ? label.Substring(0, dash) : label;
            var year = _state.Printings != null && _state.Printings.Sets.TryGetValue(prefix, out var si) && si.Date.Length >= 4 ? si.Date.Substring(0, 4) : "";
            return $"{prefix} {year}".Trim();
        }

        private string ThemeOf(Pocket p)
        {
            var list = CurrentView.Pockets;
            for (int i = list.IndexOf(p); i >= 0; i--)
                if (list[i].Kind == PocketKind.Divider) return list[i].NoArchetype ? "No archetype" : list[i].Theme;
            return "";
        }

        /// <summary>Prefetch: in idle frames, the next spread's faces (2 a frame), so a turn doesn't wait on a decode.</summary>
        private int _prefetchAt = -1, _prefetchPage = -1;

        private void Prefetch()
        {
            if (_turning || _grid || _shown < 0 || _tab == Tab.Front || _book == null || !_book.gameObject.activeInHierarchy) return;
            int next = _shown + 1;
            if (_prefetchPage != next) { _prefetchPage = next; _prefetchAt = next * PerSpread; }
            var list = CurrentView.Pockets;
            for (int n = 0; n < 2 && _prefetchAt < Math.Min(list.Count, (next + 1) * PerSpread); _prefetchAt++)
            {
                var p = list[_prefetchAt];
                if (p.Kind != PocketKind.Card || p.Copy == null) continue;
                CardFace.Picture(p.Copy.Code, Info(p.Copy.Code), CardSize);
                n++;
            }
        }

        // ---- Empty states -------------------------------------------------------------------------------------------

        private int _emptyKind;

        /// <summary>For checks: the empty state (shown, its words, whether its button shows).</summary>
        public (bool shown, string text, bool button) DebugEmpty => (_empty.gameObject.activeSelf, _emptyText.text, _emptyButton.gameObject.activeSelf);
        /// <summary>For checks: the dividers drawn on the spread (name, its "here" line).</summary>
        public List<(string name, string here)> DebugDividers => _left.Concat(_right).Where(v => v.Root.gameObject.activeInHierarchy && v.Divider.gameObject.activeSelf)
            .Select(v => (v.DName.text, v.DHere.text)).ToList();

        private void EmptyState()
        {
            var T = UiTheme.Current;
            bool empty = Count == 0;
            _empty.gameObject.SetActive(empty);
            if (!empty) return;
            _emptyButton2.gameObject.SetActive(false);
            _emptyButton.gameObject.SetActive(true);
            var label = _emptyButton.GetComponentInChildren<Text>();
            _emptyText.color = T.TextSoft;
            if (_tab == Tab.Sets && _openSet != null)
            {
                if (_checkFilter == 2) { _emptyText.text = "Nothing from this set yet."; label.text = "Show all"; _emptyKind = 2; }
                else { _emptyText.text = "Every card is here."; _emptyText.color = T.Good; _emptyButton.gameObject.SetActive(false); }
                return;
            }
            if (_tab == Tab.Cards && _query.Archetype is ushort arch && FilterCount == 1 && _searchText.Length == 0)
            {
                _emptyText.text = $"You have none of {Archetypes.Name(arch)} yet.";
                label.text = "Clear filters";
                _emptyButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(598, -52);
                _emptyButton2.gameObject.SetActive(true);
                ((RectTransform)_emptyButton2.transform).anchoredPosition = new Vector2(388, -52);
                _emptyKind = 0;
                return;
            }
            _emptyButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(448, -52);
            if (_tab == Tab.Appraisal || (_tab == Tab.Cards && !AnyFilter))
            {
                // Nothing to filter: an empty collection says so, with no Clear filters.
                _emptyText.text = _tab == Tab.Appraisal ? "Nothing to appraise yet. Bring Odile some cards." : "No cards yet. Packs are in the Card Shop.";
                _emptyButton.gameObject.SetActive(false);
                return;
            }
            _emptyText.text = "No cards match.";
            label.text = "Clear filters";
            _emptyKind = 0;
        }

        private void EmptyAction(int button)
        {
            if (button == 1 && _query.Archetype is ushort arch) { OpenThemeChecklist(arch); return; }
            if (_emptyKind == 2) { _checkFilter = 0; SetChecklistView(_openSet!, keepCursor: false); Redraw(); return; }
            ClearFilters();
        }

        /// <summary>A click on a pocket: selects it (the panel shows it); a click on the selected one gives the panel focus.</summary>
        private void ClickPocket(int index)
        {
            FinishTurn();
            if (_tab == Tab.Front) { ClickFrontStop(index); return; }
            if (index < 0 || index >= Count) return;
            if (index == CurrentView.Cursor && _focus == Focus.Pages && Time.frameCount - _clickFrame > 1) { FocusPanel(true); return; }
            _clickFrame = Time.frameCount;
            ClearStatus();
            if (_focus != Focus.Pages) FocusPanel(false);
            if (_tab == Tab.Appraisal) _appraisalDetail = true; // a click on a pocket swaps the stats for its panel
            MoveCursor(index);
            if (_tab == Tab.Appraisal) DrawPanel();
        }

        private int _clickFrame = -10;

        /// <summary>The mouse wheel over the book or the grid: a turn per notch.</summary>
        private sealed class WheelTurns : MonoBehaviour, UnityEngine.EventSystems.IScrollHandler
        {
            public Action<int>? Turn;
            public void OnScroll(UnityEngine.EventSystems.PointerEventData e)
            {
                if (Mathf.Abs(e.scrollDelta.y) < 0.01f) return;
                Turn?.Invoke(e.scrollDelta.y < 0 ? 1 : -1);
            }
        }

        /// <summary>A click on the scrubber's track: the spread under it.</summary>
        private sealed class TrackClick : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
        {
            public Action<Vector2>? Clicked;
            public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => Clicked?.Invoke(e.position);
        }
    }

    internal static class AlbumColorExt
    {
        public static string ToHex(this Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}
