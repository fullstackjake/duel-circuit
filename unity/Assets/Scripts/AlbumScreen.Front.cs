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
    /// The Album's Front tab (JAK-40; docs/dev/ALBUM-NEXT-UI-2026-11-29.md sections 1-5, ALBUM-NEXT-SPEC "JAK-40 build
    /// interfaces"): a fixed book of pages, two to a spread: the bookplate with the hero on its easel, the 9 showcase
    /// pockets, the Champion's shelf (5 + 5 stands, AlbumScreen.Shelf), the slab case pages (4 a page), Gus's page (sealed
    /// until JAK-42) and the inside back cover when Gus's page lands on a left page. Everything is free: placing, moving,
    /// the hero, stands and plates write the profile through <see cref="AlbumFront"/> and save; no DP moves. Odile's picks
    /// fill what you haven't placed. The pages live in three pooled holders (left, right, spare) that turn on v1's leaf.
    /// Stops are found by position (<see cref="ArrowNav.Step"/>); place mode ("Put on front page", "Put on a stand",
    /// Move) picks a target and returns to where it started.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private enum FrontPage { Bookplate, Showcase, ShelfA, ShelfB, Case, Gus, BackCover }

        // A stop's code: StopSlot + slot (0: the hero), StopStand + stand, StopWell + its place in the case, StopGus; -1 none.
        private const int StopSlot = 1000, StopStand = 2000, StopWell = 3000, StopGus = 4000;

        private readonly List<(FrontPage kind, int arg)> _frontPages = new List<(FrontPage, int)>();
        private IReadOnlyList<ShownCopy> _fShow = Array.Empty<ShownCopy>(), _fStands = Array.Empty<ShownCopy>();
        private IReadOnlyList<CardCopy> _fCase = Array.Empty<CardCopy>();
        private int _fStandsDrawn = AlbumFront.MinStandsDrawn;
        private int _fSpread, _fCursor = -1;
        /// <summary>After a turn or a jump: +1 the cursor on the spread's first stop, -1 its last, 0 kept (or the first).</summary>
        private int _fPendingEdge;
        /// <summary>The Front tab's one pocket: the cursor's (so the panel, W / P / L and Related work as on the other tabs).</summary>
        private readonly View _frontView = new View();
        private readonly List<(int code, RectTransform rt)> _fStops = new List<(int, RectTransform)>();
        private int _picksSaid = -30;

        /// <summary>One page of the Front tab, pooled: its parts are built the first time each is needed, then rebound.</summary>
        private sealed class FrontHolder
        {
            public RectTransform Root = null!;
            public Image Fill = null!;
            public Image[] Gutter = null!;
            public int Page = -1;
            public BookplatePart? Plate;
            public ShowcasePart? Show;
            public ShelfPart? Shelf;
            public CasePart? Case;
            public GusPart? Gus;
            public RectTransform? Back;
            /// <summary>A premium cover's marbled endpaper on the bookplate and back-cover pages (AlbumScreen.Cover).</summary>
            public RawImage? Marble;
        }

        private sealed class BookplatePart
        {
            public RectTransform Root = null!, HeroBox = null!, HeroChips = null!, HeroEmpty = null!;
            public RawImage? HeroFace;
            public RectTransform? HeroSlab;
            /// <summary>What the hero slab was built from (copy, grade, finish...): a regraded or changed copy builds it again.</summary>
            public string HeroSlabKey = "";
            public GameObject Target = null!, Dim = null!;
            public Text Owner = null!, Cover = null!;
            /// <summary>The cover's 10 px border (built again when the worn cover changes), the Cover button, the 15 stamp cells.</summary>
            public RectTransform Border = null!, CoverButton = null!;
            public string BorderCover = "";
            public readonly List<StampCell> Stamps = new List<StampCell>();
        }

        private sealed class ShowcasePart
        {
            public RectTransform Root = null!;
            public readonly List<PocketView> Pockets = new List<PocketView>();
            public readonly List<GameObject> Velvet = new List<GameObject>(), Targets = new List<GameObject>();
        }

        private FrontHolder _fL = null!, _fR = null!, _fSpare = null!;

        private int FrontSpreads => Math.Max(1, (_frontPages.Count + 1) / 2);
        private int SpreadOf(FrontPage kind) { int i = _frontPages.FindIndex(p => p.kind == kind); return i < 0 ? 0 : i / 2; }
        private (FrontPage kind, int arg) PageAt(int i) => i >= 0 && i < _frontPages.Count ? _frontPages[i] : (FrontPage.BackCover, 0);
        private int SlabCount => _state.Profile == null ? 0 : Collection.All.Count(c => c.IsSlab);

        // ---- The model ----------------------------------------------------------------------------------------------------

        /// <summary>Clears dead slots and plates when the index is built (the engine's Prune), saves, and queues its note once.</summary>
        private void PruneFront()
        {
            if (_state.Profile == null) return;
            var notes = AlbumFront.Prune(Profile, _cards, out bool changed);
            DebugPruneNotes = notes.ToList();
            if (changed) _state.Save();
            if (notes.Count == 0) return;
            var line = notes.Count <= 3 ? string.Join(" ", notes)
                : string.Join(" ", notes.Take(3)) + $" …and {notes.Count - 3} more left the front page and shelf.";
            Enqueue("", line);
        }

        /// <summary>The front page, the stands and the case from the profile and the index; the pages in order.</summary>
        private void RefreshFront()
        {
            _frontPages.Clear();
            if (_state.Profile != null && _index != null)
            {
                _fShow = AlbumFront.Showcase(Profile, _index);
                _fStands = AlbumFront.StandsView(Profile, _index);
                _fCase = AlbumFront.Case(Profile, _index);
                _fStandsDrawn = AlbumFront.StandsDrawn(Profile);
            }
            else
            {
                _fShow = _fStands = Array.Empty<ShownCopy>();
                _fCase = Array.Empty<CardCopy>();
                _fStandsDrawn = AlbumFront.MinStandsDrawn;
            }
            _frontPages.Add((FrontPage.Bookplate, 0));
            _frontPages.Add((FrontPage.Showcase, 0));
            _frontPages.Add((FrontPage.ShelfA, 0));
            if (_fStandsDrawn > AlbumFront.MinStandsDrawn) _frontPages.Add((FrontPage.ShelfB, 0));
            for (int k = 0; k * 4 < _fCase.Count; k++) _frontPages.Add((FrontPage.Case, k));
            _frontPages.Add((FrontPage.Gus, 0));
            // Gus's page on a left page: the inside back cover beside it (the cover, not a page: no blank page is drawn).
            if (_frontPages.Count % 2 == 1) _frontPages.Add((FrontPage.BackCover, 0));
            _fSpread = Mathf.Clamp(_fSpread, 0, FrontSpreads - 1);
        }

        private ShownCopy? Shown(int slot) => slot >= 0 && slot < _fShow.Count ? _fShow[slot] : null;
        private ShownCopy? Stand(int stand) => stand >= 0 && stand < _fStands.Count ? _fStands[stand] : null;

        /// <summary>The copy at a stop (null: an empty sleeve, a dust stand, Gus's pocket).</summary>
        private CardCopy? CopyOfStop(int code)
        {
            if (code >= StopGus) return null;
            if (code >= StopWell) return code - StopWell < _fCase.Count ? _fCase[code - StopWell] : null;
            if (code >= StopStand) return Stand(code - StopStand)?.Copy;
            if (code >= StopSlot) return Shown(code - StopSlot)?.Copy;
            return null;
        }

        private bool PickAt(int code) => code >= StopStand && code < StopWell ? Stand(code - StopStand)?.Pick == true
            : code >= StopSlot && code < StopStand && Shown(code - StopSlot)?.Pick == true;

        private Pocket? PocketOf(CardCopy? copy, bool pick = false) => copy == null ? null : new Pocket
        {
            Kind = PocketKind.Card, Copy = copy, Code = copy.Code, Pick = pick,
            Entry = _entryByCode.TryGetValue(copy.Code, out var e) ? e : null,
        };

        // ---- The holders --------------------------------------------------------------------------------------------------

        private void BuildFrontHolders()
        {
            _fL = MakeHolder(_pageL);
            _fR = MakeHolder(_pageR);
            _fSpare = MakeHolder(_pageR);
            foreach (var h in new[] { _fL, _fR, _fSpare }) h.Root.gameObject.SetActive(false);
        }

        private FrontHolder MakeHolder(RectTransform page)
        {
            var T = UiTheme.Current;
            var h = new FrontHolder { Root = Ui.Box(page, 0, 0, 502, 702) };
            h.Root.name = "FrontPage";
            h.Fill = Ui.Image(h.Root, T.PanelDeep);
            h.Fill.raycastTarget = false;
            h.Gutter = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                h.Gutter[i] = Ui.Image(Ui.Box(h.Root, 0, 0, 5, 702), T.Scrim.WithAlpha(0.3f * (1 - i / 4f)));
                h.Gutter[i].raycastTarget = false;
            }
            return h;
        }

        private static void Attach(FrontHolder h, RectTransform parent)
        {
            h.Root.SetParent(parent, false);
            h.Root.anchoredPosition = Vector2.zero;
            h.Root.localScale = Vector3.one;
            h.Root.gameObject.SetActive(true);
        }

        private void HideFrontPages()
        {
            if (_fL == null) return;
            foreach (var h in new[] { _fL, _fR, _fSpare }) if (h != null) h.Root.gameObject.SetActive(false);
            LiveSlab(null);
        }

        /// <summary>Binds page <paramref name="page"/> of the Front tab into a holder on the left or right page.</summary>
        private void BindHolder(FrontHolder h, int page, bool left)
        {
            var T = UiTheme.Current;
            h.Page = page;
            for (int i = 0; i < 4; i++)
                ((RectTransform)h.Gutter[i].transform).anchoredPosition = new Vector2(left ? 502 - 5 * (i + 1) : 5 * i, 0);
            var (kind, arg) = PageAt(page);
            // The hero's slab is kept while this holder stays the bookplate (one SlabView.Create per hero, not per redraw).
            if (h.Plate != null && kind != FrontPage.Bookplate) { h.Plate.Root.gameObject.SetActive(false); DropHeroSlab(h.Plate); }
            if (h.Show != null) h.Show.Root.gameObject.SetActive(false);
            if (h.Shelf != null) h.Shelf.Root.gameObject.SetActive(false);
            if (h.Case != null) h.Case.Root.gameObject.SetActive(false);
            h.Gus?.Root.gameObject.SetActive(false);
            h.Back?.gameObject.SetActive(false);
            EndpaperFill(h, kind == FrontPage.Bookplate || kind == FrontPage.BackCover);
            switch (kind)
            {
                case FrontPage.Bookplate:
                    h.Plate ??= MakeBookplate(h.Root);
                    h.Plate.Root.gameObject.SetActive(true);
                    BindBookplate(h.Plate);
                    break;
                case FrontPage.Showcase:
                    h.Fill.color = T.PanelDeep;
                    h.Show ??= MakeShowcase(h.Root);
                    h.Show.Root.gameObject.SetActive(true);
                    BindShowcase(h.Show);
                    break;
                case FrontPage.ShelfA:
                case FrontPage.ShelfB:
                    h.Fill.color = AlbumLook.Velvet;
                    h.Shelf ??= MakeShelf(h.Root);
                    h.Shelf.Root.gameObject.SetActive(true);
                    BindShelf(h.Shelf, kind == FrontPage.ShelfA ? 0 : AlbumFront.MinStandsDrawn);
                    break;
                case FrontPage.Case:
                    h.Fill.color = T.PanelDeep;
                    h.Case ??= MakeCase(h.Root);
                    h.Case.Root.gameObject.SetActive(true);
                    BindCase(h.Case, arg);
                    break;
                case FrontPage.Gus:
                    h.Fill.color = T.PanelDeep;
                    h.Gus ??= MakeGusPart(h.Root);
                    h.Gus.Root.gameObject.SetActive(true);
                    BindGusPart(h.Gus);
                    break;
                default:
                    h.Back ??= MakeBackCover(h.Root);
                    h.Back.gameObject.SetActive(true);
                    break;
            }
        }

        // ---- Spread 1, left: the bookplate and the hero ------------------------------------------------------------------

        private BookplatePart MakeBookplate(RectTransform parent)
        {
            var T = UiTheme.Current;
            var b = new BookplatePart { Root = Ui.Box(parent, 0, 0, 502, 702) };
            b.Root.name = "Bookplate";
            // The endpaper's vignette toward the edges.
            for (int i = 0; i < 4; i++)
            {
                float a = 0.25f * (1 - i / 4f), d = 8 * i;
                foreach (var (x, y, w, hh) in new[] { (d, 0f, 8f, 702f), (494 - d, 0f, 8f, 702f), (0f, d, 502f, 8f), (0f, 694 - d, 502f, 8f) })
                    Ui.Image(Ui.Box(b.Root, x, y, w, hh), T.Scrim.WithAlpha(a)).raycastTarget = false;
            }
            var pool = Ui.Box(b.Root, 31, -10, 440, 440).gameObject.AddComponent<RawImage>();
            pool.texture = PoolTexture;
            pool.color = AlbumLook.Pool.WithAlpha(0.10f);
            pool.raycastTarget = false;
            // The acrylic easel: back plate, the hero, its ledge and contact shadow.
            var easel = Ui.Box(b.Root, 115, 12, 272, 391);
            Ui.Image(easel, T.Text.WithAlpha(0.06f)).raycastTarget = false;
            Stitch(easel, 272, 391, T.Text.WithAlpha(0.18f), 0);
            Ui.Image(Ui.Box(easel, 1, 1, 270, 2), T.Text.WithAlpha(0.22f)).raycastTarget = false;
            Ui.Image(Ui.Box(easel, 1, 1, 2, 389), T.Text.WithAlpha(0.22f)).raycastTarget = false;
            var shadow = Ui.Image(Ui.Box(b.Root, 111, 400, 280, 26), Color.white);
            shadow.sprite = SlabTextures.RoundRect(6, 10, new Color(0, 0, 0, 0.45f));
            shadow.type = Image.Type.Sliced;
            shadow.raycastTarget = false;
            b.HeroBox = Ui.Box(b.Root, 121, 18, 260, 379);
            b.HeroBox.name = "Hero";
            b.HeroEmpty = Ui.Box(b.HeroBox, 0, 0, 260, 379);
            Ui.Image(b.HeroEmpty, T.Text.WithAlpha(0.04f)).raycastTarget = false;
            Stitch(b.HeroEmpty, 260, 379, T.Text.WithAlpha(0.12f), 0);
            b.HeroChips = Ui.Box(b.HeroBox, 6, 6, 248, 18);
            Ui.Clickable(b.HeroBox, () => ClickFrontStop(StopSlot));
            var ledge = Ui.Box(b.Root, 111, 397, 280, 14);
            Ui.Image(ledge, T.Text.WithAlpha(0.10f)).raycastTarget = false;
            Ui.Image(Ui.Box(ledge, 0, 0, 280, 1), T.Text.WithAlpha(0.32f)).raycastTarget = false;
            Ui.Image(Ui.Box(ledge, 0, 8, 280, 6), T.Scrim.WithAlpha(0.25f)).raycastTarget = false;
            b.Target = Dashed(b.Root, 113, 10, 276, 395, T.Gold.WithAlpha(0.8f), 2).gameObject;
            b.Target.name = "HeroTarget";
            // The bookplate: the worn cover's board as a 10 px frame (AlbumScreen.Cover), parchment inside, the 15 stamps.
            var border = Ui.Box(b.Root, 12, 426, 478, 266);
            b.Border = Ui.Box(border, 0, 0, 478, 266);
            b.Border.name = "Border";
            var parchment = Ui.Box(border, 10, 10, 458, 246);
            Ui.Image(parchment, AlbumLook.Parchment).raycastTarget = false;
            Stitch(parchment, 458, 246, AlbumLook.Rule, 4);
            b.Owner = Line(parchment, 14, 8, 316, 26, "This album belongs to you", TextRole.Body, AlbumLook.Umber, strong: true);
            b.Cover = Line(parchment, 14, 36, 316, 20, "Cover: Gus's Old Album", TextRole.Small, AlbumLook.House);
            MakeStampGrid(b, parchment);
            b.Dim = Ui.Box(b.Root, 12, 426, 478, 266).gameObject;
            Ui.Image((RectTransform)b.Dim.transform, T.Scrim.WithAlpha(0.35f)).raycastTarget = false;
            return b;
        }

        private static string SlabKey(CardCopy c) => $"{c.Id}:{c.Code}:{c.Slab}:{c.Grade}:{c.Floor}:{c.Rarity}:{c.Seed}:{c.Set}:{c.AtDesk}";

        private void DropHeroSlab(BookplatePart b)
        {
            if (b.HeroSlab == null) return;
            b.HeroSlab.SetParent(null, false);
            Destroy(b.HeroSlab.gameObject);
            b.HeroSlab = null;
            b.HeroSlabKey = "";
        }

        private void BindBookplate(BookplatePart b)
        {
            var T = UiTheme.Current;
            var sc = Shown(0);
            var copy = sc?.Copy;
            if (b.HeroFace != null) { Destroy(b.HeroFace.gameObject); b.HeroFace = null; }
            if (copy == null || !copy.IsSlab || b.HeroSlabKey != SlabKey(copy)) DropHeroSlab(b);
            Clear(b.HeroChips);
            b.HeroEmpty.gameObject.SetActive(copy == null);
            if (copy != null)
            {
                var info = Info(copy.Code);
                if (copy.IsSlab)
                {
                    // The one live slab on the spread (SlabView.Create: its own glass, following the pointer).
                    if (b.HeroSlab == null)
                    {
                        // Full at 0.64 fills the 260x379 easel (233x375); the UI doc's Reveal at 1.4 clips its grade row at 720p.
                        b.HeroSlab = SlabView.Create(b.HeroBox, Vector2.zero, SlabView.Size.Full, copy, info, copy.Set, scale: 0.64f, cover: HeroSweepKey);
                        b.HeroSlabKey = SlabKey(copy);
                        DebugHeroSlabs++;
                    }
                    b.HeroSlab.SetAsFirstSibling();
                }
                else
                {
                    var face = Ui.Stretched("HeroFace", b.HeroBox, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    face.raycastTarget = false;
                    face.transform.SetAsFirstSibling();
                    CardFace.Draw(face, copy.Code, info, new Vector2(260, 379));
                    CardFoil.Apply(face, info, copy.Rarity, 1f, copy.Look, HeroSweepKey);
                    // Tilts only while it is the cursor (Card tilt on, Reduced motion off).
                    if (_fCursor == StopSlot && !FxSettings.ReducedMotion) CardFoil.Tilting(face);
                    if (sc!.AtDesk) face.color = new Color(1, 1, 1, 0.55f);
                    b.HeroFace = face;
                }
                var chips = new List<(string, Color, Color)>();
                if (sc!.Pick) chips.Add(("ODILE'S PICK", AlbumLook.OdileInk, T.Text));
                if (copy.Id > Profile.AlbumLastSeen) chips.Add(("NEW", AlbumLook.NewTag, T.Text));
                if (sc.AtDesk) chips.Add(("AT DESK", T.WarnBar, T.Warn));
                Chips(b.HeroChips, chips, 248);
                b.HeroChips.SetAsLastSibling();
            }
            b.Target.SetActive(_placing != null && !_placeStand);
            b.Dim.SetActive(_placing != null);
            b.Dim.transform.SetAsLastSibling();
            BindBorder(b);
            b.Cover.text = $"Cover: {WornName}";
            Ui.OneLine(b.Cover, UiTheme.Floor);
            BindStamps(b);
        }

        /// <summary>A dashed outline (the place mode's targets, a dust stand's case): dashes of 6 with gaps of 4.</summary>
        private static RectTransform Dashed(RectTransform parent, float x, float y, float w, float h, Color color, float thick)
        {
            var box = Ui.Box(parent, x, y, w, h);
            box.name = "Dashed";
            for (float d = 0; d < w; d += 10)
            {
                float len = Mathf.Min(6, w - d);
                Ui.Image(Ui.Box(box, d, 0, len, thick), color).raycastTarget = false;
                Ui.Image(Ui.Box(box, d, h - thick, len, thick), color).raycastTarget = false;
            }
            for (float d = 0; d < h; d += 10)
            {
                float len = Mathf.Min(6, h - d);
                Ui.Image(Ui.Box(box, 0, d, thick, len), color).raycastTarget = false;
                Ui.Image(Ui.Box(box, w - thick, d, thick, len), color).raycastTarget = false;
            }
            return box;
        }

        // ---- Spread 1, right: the showcase -------------------------------------------------------------------------------

        private ShowcasePart MakeShowcase(RectTransform parent)
        {
            var T = UiTheme.Current;
            var part = new ShowcasePart { Root = Ui.Box(parent, 0, 0, 502, 702) };
            part.Root.name = "Showcase";
            for (int i = 0; i < PerPage; i++)
            {
                var v = MakePocket(part.Root);
                Place(v, part.Root, i);
                // The velvet floor inside the sleeve, behind the card (2 px shows round it).
                var velvet = Ui.Box(v.Root, 3, 3, 144, 208);
                Ui.Image(velvet, AlbumLook.Velvet).raycastTarget = false;
                velvet.SetSiblingIndex(0);
                part.Velvet.Add(velvet.gameObject);
                var target = Dashed(v.Root, -4, -4, 158, 234, T.Gold.WithAlpha(0.8f), 2);
                target.name = "PlaceTarget";
                part.Targets.Add(target.gameObject);
                part.Pockets.Add(v);
            }
            return part;
        }

        private void BindShowcase(ShowcasePart part)
        {
            for (int i = 0; i < PerPage; i++)
            {
                int slot = i + 1;
                var sc = Shown(slot);
                var pocket = PocketOf(sc?.Copy, sc?.Pick == true);
                var v = part.Pockets[i];
                BindPocketTo(v, StopSlot + slot, pocket);
                part.Velvet[i].SetActive(pocket != null && !pocket.Copy!.IsSlab);
                part.Targets[i].SetActive(_placing != null && !_placeStand);
                part.Targets[i].transform.SetAsLastSibling();
            }
        }

        // ---- The inside back cover (Gus's page: AlbumScreen.Cover) ------------------------------------------------------

        /// <summary>A rigid pocket's finger notch and mouth line.</summary>
        private static void Notch(RectTransform pocket, float w)
        {
            var notch = Ui.Image(Ui.Box(pocket, w / 2 - 12, 0, 24, 8), Color.white);
            notch.sprite = SlabTextures.RoundBottom(8);
            notch.type = Image.Type.Sliced;
            notch.color = UiTheme.Current.Scrim.WithAlpha(0.35f);
            notch.raycastTarget = false;
            Ui.Image(Ui.Box(pocket, 0, 0, w, 1), UiTheme.Current.Text.WithAlpha(0.25f)).raycastTarget = false;
        }

        private RectTransform MakeBackCover(RectTransform parent)
        {
            var T = UiTheme.Current;
            var root = Ui.Box(parent, 0, 0, 502, 702);
            root.name = "BackCover";
            Stitch(root, 502, 702, T.Brass.WithAlpha(0.25f), 14);
            var mark = Ui.Box(root, 243, 652, 16, 16);
            Ui.Image(mark, T.Brass.WithAlpha(0.4f)).raycastTarget = false;
            mark.localRotation = Quaternion.Euler(0, 0, 45);
            return root;
        }

        // ---- Showing a spread -------------------------------------------------------------------------------------------

        private void ShowFrontBook()
        {
            _book.gameObject.SetActive(true);
            _gridRoot.gameObject.SetActive(false);
            _scrub.gameObject.SetActive(true);
            _empty.gameObject.SetActive(false);
            foreach (var v in _left.Concat(_right).Concat(_spare)) v.Root.gameObject.SetActive(false);
            DrawFrontSpread();
        }

        /// <summary>The spread drawn at once (a tab, a jump, a change): both pages bound, the stops, the cursor, the words.</summary>
        private void DrawFrontSpread()
        {
            // A redraw mid-turn (a wishlist click, a panel button) finishes the turn first: the spare holder is on the leaf.
            FinishTurn();
            if (_tab != Tab.Front || _fL == null) return;
            Attach(_fL, _pageL);
            Attach(_fR, _pageR);
            _fSpare.Root.gameObject.SetActive(false);
            BindHolder(_fL, _fSpread * 2, true);
            BindHolder(_fR, _fSpread * 2 + 1, false);
            AfterSpread();
        }

        private void AfterSpread()
        {
            CollectStops();
            int keep = _fCursor;
            if (_fPendingEdge > 0 || !_fStops.Any(s => s.code == keep)) keep = _fStops.Count > 0 ? _fStops[0].code : -1;
            else if (_fPendingEdge < 0) keep = _fStops.Count > 0 ? _fStops[_fStops.Count - 1].code : -1;
            if (_placing != null && !_fStops.Any(s => s.code == keep)) keep = PlaceStart();
            // 0 slabs: the shelf spread arrives with no stop chosen, so its panel says the empty case's words (not Gus's pocket,
            // the only stop on it); an arrow then reaches Gus's page.
            if (_placing == null && PageAt(_fSpread * 2).kind == FrontPage.ShelfA && SlabCount == 0
                && (_fPendingEdge != 0 || !_fStops.Any(s => s.code == _fCursor))) keep = -1;
            _fPendingEdge = 0;
            bool heroWas = _fCursor == StopSlot;
            _fCursor = keep;
            _frontView.Pockets = PocketOf(CopyOfStop(keep), PickAt(keep)) is Pocket p ? new List<Pocket> { p } : new List<Pocket>();
            _frontView.Cursor = 0;
            if (heroWas != (keep == StopSlot)) RebindHero();
            PlaceFrontCursor();
            UpdateLiveSlab();
            FrontPageWords();
            Summary();
            BuildToolbar();
            Hints();
            PanelChanged();
            FrontSpreadVisited();
            FrontArrive();
        }

        // ---- The arrival sweep on the Front tab (ALBUM-NEXT-ART 5: the hero, the showcase, the stands, the case) ---------------

        /// <summary>The hero's cover key (one bookplate shows at a time).</summary>
        private const uint HeroSweepKey = CardFoil.AlbumKeys | 0xFE00;

        /// <summary>
        /// A Front spread arrived (the Album opening, a turn, a jump, the tab): its Rare-or-better cards sweep, by column across
        /// the spread and row down each page. A turn ended under a held key, or a closed cover, landing or reveal still running,
        /// waits (PendingSweep) and sweeps when it's over.
        /// </summary>
        private void FrontArrive(bool force = false)
        {
            if (_tab != Tab.Front) return;
            if (MomentRunning) { _pendingArrive = () => FrontArrive(force: true); _sweepSig = ""; return; }
            var held = HeldNow();
            if (_frontTurnEnded == Time.frameCount && (held == Held.TurnOn || held == Held.TurnBack)) { TurnArrival(() => FrontArrive(force: true)); return; }
            var items = new List<SweepItem>();
            foreach (var (h, right) in new[] { (_fL, false), (_fR, true) })
            {
                if (h == null || !h.Root.gameObject.activeInHierarchy) continue;
                int side = right ? 3 : 0;
                var (kind, _) = PageAt(h.Page);
                switch (kind)
                {
                    case FrontPage.Bookplate when h.Plate != null:
                    {
                        var copy = Shown(0)?.Copy;
                        RectTransform? art = h.Plate.HeroFace != null ? h.Plate.HeroFace.rectTransform
                            : h.Plate.HeroSlab != null ? h.Plate.HeroSlab.Find("Art") as RectTransform : null;
                        if (art != null) items.Add(new SweepItem(StopSlot, HeroSweepKey, art, copy?.Rarity, side + 1, 1, copy?.Id ?? 0));
                        break;
                    }
                    case FrontPage.Showcase when h.Show != null:
                        for (int i = 0; i < h.Show.Pockets.Count; i++)
                        {
                            var v = h.Show.Pockets[i];
                            var copy = Shown(i + 1)?.Copy;
                            items.Add(new SweepItem(StopSlot + i + 1, v.Key, v.Card.rectTransform, copy != null && v.Card.gameObject.activeSelf ? copy.Rarity : (Rarity?)null, side + i % 3, i / 3, copy?.Id ?? 0));
                        }
                        break;
                    case FrontPage.ShelfA:
                    case FrontPage.ShelfB:
                        if (h.Shelf == null) break;
                        foreach (var v in h.Shelf.Stands)
                        {
                            if (v.Stand < 0 || !v.Root.gameObject.activeInHierarchy) continue;
                            var copy = v.Slab.Copy;
                            var at = v.Root.anchoredPosition;
                            int col = Mathf.Clamp(Mathf.RoundToInt((at.x - 11) / 164f), 0, 2);
                            items.Add(new SweepItem(StopStand + v.Stand, v.Key, v.Slab.ArtRt, copy?.Rarity, side + col, at.y < -200 ? 1 : 0, copy?.Id ?? 0));
                        }
                        break;
                    case FrontPage.Case when h.Case != null:
                        for (int i = 0; i < h.Case.Wells.Length; i++)
                        {
                            var w = h.Case.Wells[i];
                            if (w.Index < 0) continue;
                            var copy = w.Slab.Copy;
                            items.Add(new SweepItem(StopWell + w.Index, w.Key, w.Slab.ArtRt, copy?.Rarity, side + i % 2, i / 2, copy?.Id ?? 0));
                        }
                        break;
                }
            }
            Sweep(items, $"Front:{_fSpread}", force);
        }

        /// <summary>The frame a Front turn ended (its arrival may wait for the held key).</summary>
        private int _frontTurnEnded = -10;

        /// <summary>The stops on the spread: the hero and filled pockets, filled stands and wells, Gus's pocket; in place mode, the targets.</summary>
        private void CollectStops()
        {
            _fStops.Clear();
            foreach (var h in new[] { _fL, _fR })
            {
                var (kind, arg) = PageAt(h.Page);
                switch (kind)
                {
                    case FrontPage.Bookplate:
                        if (_placing != null ? !_placeStand : Shown(0)?.Copy != null) _fStops.Add((StopSlot, h.Plate!.HeroBox));
                        if (_placing != null) break;
                        _fStops.Add((StopCover, h.Plate!.CoverButton));
                        for (int i = 0; i < h.Plate.Stamps.Count; i++) _fStops.Add((StopStamp + i, h.Plate.Stamps[i].Root));
                        break;
                    case FrontPage.Showcase:
                        for (int i = 0; i < PerPage; i++)
                            if (_placing != null ? !_placeStand : Shown(i + 1)?.Copy != null) _fStops.Add((StopSlot + i + 1, h.Show!.Pockets[i].Root));
                        break;
                    case FrontPage.ShelfA:
                    case FrontPage.ShelfB:
                        foreach (var (stand, view) in ShelfStops(h.Shelf!))
                            if (_placing != null ? _placeStand : Stand(stand)?.Copy != null) _fStops.Add((StopStand + stand, view));
                        break;
                    case FrontPage.Case:
                        if (_placing != null) break;
                        for (int i = 0; i < 4; i++)
                            if (arg * 4 + i < _fCase.Count) _fStops.Add((StopWell + arg * 4 + i, h.Case!.Wells[i].Root));
                        break;
                    case FrontPage.Gus:
                        if (_placing != null) break;
                        _fStops.Add((StopGus, h.Gus!.Pocket));
                        for (int i = 0; i < h.Gus.Rows.Count; i++) if (h.Gus.Rows[i].open) _fStops.Add((StopGusRow + i, h.Gus.Rows[i].rt));
                        break;
                }
            }
        }

        private Vector2 StopPoint(RectTransform rt)
        {
            var c = _book.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            return new Vector2(c.x, -c.y);
        }

        private void PlaceFrontCursor()
        {
            var target = _fStops.FirstOrDefault(s => s.code == _fCursor).rt;
            if (target == null || _fTurning) { _cursorFrame.SetParent(_book, false); _cursorFrame.gameObject.SetActive(false); return; }
            _cursorFrame.gameObject.SetActive(true);
            _cursorFrame.SetParent(target, false);
            _cursorFrame.anchorMin = Vector2.zero;
            _cursorFrame.anchorMax = Vector2.one;
            _cursorFrame.offsetMin = new Vector2(-4, -4);
            _cursorFrame.offsetMax = new Vector2(4, 4);
            _cursorFrame.SetAsLastSibling();
        }

        /// <summary>The cursor on a stop (the panel follows; the hero tilts only while it's the cursor; one live glass).</summary>
        private void SetFrontCursor(int code)
        {
            if (!_fStops.Any(s => s.code == code)) return;
            bool heroWas = _fCursor == StopSlot;
            _fCursor = code;
            _frontView.Pockets = PocketOf(CopyOfStop(code), PickAt(code)) is Pocket p ? new List<Pocket> { p } : new List<Pocket>();
            _frontView.Cursor = 0;
            if (heroWas != (code == StopSlot)) RebindHero();
            PlaceFrontCursor();
            UpdateLiveSlab();
            PanelChanged();
            Hints();
        }

        private void RebindHero()
        {
            foreach (var h in new[] { _fL, _fR })
                if (h != null && h.Plate != null && PageAt(h.Page).kind == FrontPage.Bookplate && h.Plate.Root.gameObject.activeInHierarchy) BindBookplate(h.Plate);
        }

        private int FirstStopCode => _fStops.Count > 0 ? _fStops[0].code : -1;

        /// <summary>An arrow on the Front pages: by position; across to the facing page's nearest row; off an outer edge, a turn.</summary>
        private void FrontStep(Vector2Int move)
        {
            if (_fStops.Count == 0) { if (move.x != 0 && _placing == null) FrontTurnBy(move.x, move.x); return; }
            int from = _fStops.FindIndex(s => s.code == _fCursor);
            if (from < 0) { SetFrontCursor(FirstStopCode); return; }
            var points = _fStops.Select(s => StopPoint(s.rt)).ToList();
            int to = ArrowNav.Step(points, from, move, 12);
            if (to < 0 && move.x != 0)
            {
                // Another row on the facing page (the hero beside the showcase): the nearest that way.
                var here = points[from];
                float best = float.MaxValue;
                for (int i = 0; i < points.Count; i++)
                {
                    float dx = (points[i].x - here.x) * move.x;
                    if (i == from || dx <= 0.5f) continue;
                    float score = Mathf.Abs(points[i].y - here.y) * 4 + dx;
                    if (score < best) { best = score; to = i; }
                }
            }
            if (to >= 0) { SetFrontCursor(_fStops[to].code); return; }
            if (move.x != 0 && _placing == null) FrontTurnBy(move.x, move.x);
        }

        // ---- Turning ----------------------------------------------------------------------------------------------------

        private bool _fTurning, _fHalf;
        private float _fTurnStart;
        private int _fTurnDir, _fTurnTo;
        private FrontHolder? _fLeafHolder;

        /// <summary>Q / E, LB / RB, the wheel, the scrubber's arrows: a spread on (a leaf, or at once under reduced motion).</summary>
        private void FrontTurnBy(int delta, int edge = 1)
        {
            if (_placing != null || _plateMenu != null) return;
            int to = _fSpread + delta;
            if (to < 0 || to >= FrontSpreads) return;
            _fPendingEdge = edge;
            if (!FxSettings.ReducedMotion && Math.Abs(delta) == 1) StartFrontTurn(delta);
            else { TurnSound(delta); _fSpread = to; DrawFrontSpread(); }
        }

        /// <summary>Home / End, the section chips, the scrubber: a jump (no leaf, one sound).</summary>
        private void FrontJump(int spread)
        {
            FinishTurn();
            if (_placing != null) return;
            spread = Mathf.Clamp(spread, 0, FrontSpreads - 1);
            if (spread == _fSpread) return;
            TurnSound(spread > _fSpread ? 1 : -1);
            _fSpread = spread;
            _fPendingEdge = 1;
            DrawFrontSpread();
        }

        private void StartFrontTurn(int dir)
        {
            _fTurning = true;
            _fHalf = false;
            _fTurnStart = Time.unscaledTime;
            _fTurnDir = dir;
            _fTurnTo = _fSpread + dir;
            DebugTurnBinds = 0;
            TurnSound(dir);
            LiveSlab(null);
            _leaf.gameObject.SetActive(true);
            _leaf.SetAsLastSibling();
            _cursorFrame.SetParent(_book, false);
            _cursorFrame.gameObject.SetActive(false);
            _fLeafHolder = dir > 0 ? _fR : _fL;
            Leaf(dir > 0 ? 532 : 10, dir > 0 ? 0 : 1);
            Attach(_fLeafHolder, _leaf);
            _leafScrim.transform.SetAsLastSibling();
            var under = _fSpare;
            Attach(under, dir > 0 ? _pageR : _pageL);
            BindHolder(under, _fTurnTo * 2 + (dir > 0 ? 1 : 0), left: dir < 0);
            DebugTurnBinds++;
            if (dir > 0) _fR = under; else _fL = under;
            _fSpare = null!;
            _pageNumL.text = _pageNumR.text = "";
        }

        private void AdvanceFrontTurn()
        {
            float t = (Time.unscaledTime - _fTurnStart) / 0.2f;
            if (t >= 1) { FinishFrontTurn(); return; }
            if (t < 0.5f)
            {
                float k = t / 0.5f;
                _leaf.localScale = new Vector3(1 - k * k, 1, 1);
                _leafScrim.color = UiTheme.Current.Scrim.WithAlpha(0.35f * k);
            }
            else
            {
                if (!_fHalf) FrontHalf();
                float k = (t - 0.5f) / 0.5f;
                _leaf.localScale = new Vector3(1 - (1 - k) * (1 - k), 1, 1);
                _leafScrim.color = UiTheme.Current.Scrim.WithAlpha(0.35f * (1 - k));
            }
        }

        private void FrontHalf()
        {
            _fHalf = true;
            Leaf(_fTurnDir > 0 ? 10 : 532, _fTurnDir > 0 ? 1 : 0);
            BindHolder(_fLeafHolder!, _fTurnTo * 2 + (_fTurnDir > 0 ? 0 : 1), left: _fTurnDir > 0);
            DebugTurnBinds++;
        }

        private void FinishFrontTurn()
        {
            if (!_fHalf) FrontHalf();
            _fTurning = false;
            var page = _fTurnDir > 0 ? _pageL : _pageR;
            var old = _fTurnDir > 0 ? _fL : _fR;
            Attach(_fLeafHolder!, page);
            old.Root.gameObject.SetActive(false);
            if (_fTurnDir > 0) _fL = _fLeafHolder!; else _fR = _fLeafHolder!;
            _fSpare = old;
            _fLeafHolder = null;
            _leaf.gameObject.SetActive(false);
            _leaf.localScale = Vector3.one;
            _fSpread = _fTurnTo;
            _frontTurnEnded = Time.frameCount;
            AfterSpread();
        }

        // ---- Words: the summary, the page numbers, the section chips -----------------------------------------------------

        private string FrontSummary()
        {
            var T = UiTheme.Current;
            string N(int n) => $"<color={T.Tag(T.Text)}>{n:N0}</color>";
            if (_placing != null) return _placeStand ? "The Champion's shelf · pick a stand" : "The front page · pick a pocket";
            var (kind, arg) = PageAt(_fSpread * 2);
            switch (kind)
            {
                case FrontPage.Bookplate:
                {
                    int picks = _fShow.Count(s => s.Pick), yours = _fShow.Count(s => s.Copy != null && !s.Pick);
                    if (yours == 0) return "The front page · Odile's picks";
                    if (picks == 0 && yours == AlbumFront.Slots) return $"The front page · all {N(10)} yours";
                    return $"The front page · {N(yours)} yours · {N(picks)} Odile's picks";
                }
                case FrontPage.ShelfA:
                {
                    var drawn = _fStands.Take(_fStandsDrawn).Where(s => s.Copy != null).ToList();
                    int picks = drawn.Count(s => s.Pick);
                    return $"The Champion's shelf · {N(drawn.Count)} slab{(drawn.Count == 1 ? "" : "s")} on stands" + (picks > 0 ? $" · {N(picks)} Odile's pick{(picks == 1 ? "" : "s")}" : "");
                }
                case FrontPage.Case:
                {
                    int a = arg * 4 + 1;
                    var (rk, rarg) = PageAt(_fSpread * 2 + 1);
                    int b = Math.Min(_fCase.Count, (rk == FrontPage.Case ? rarg : arg) * 4 + 4);
                    return $"The slab case · slabs {N(a)}-{N(b)} of {N(_fCase.Count)}";
                }
                default:
                {
                    if (GusKeepsake != null && Profile.Seen.Contains(GusRevealKey)) return "Gus's page";
                    var (done, _) = Keepsakes.GusProgress(Profile, GusTen);
                    return $"Gus's page · Gus's first ten: {N(done)} of {N(Keepsakes.GusSets)} sets complete";
                }
            }
        }

        /// <summary>Real pages (the inside back cover is the cover, not a page).</summary>
        private int FrontPageCount => _frontPages.Count(p => p.kind != FrontPage.BackCover);

        private void FrontPageWords()
        {
            int p = _fSpread * 2 + 1, all = FrontPageCount;
            bool right = PageAt(_fSpread * 2 + 1).kind != FrontPage.BackCover;
            _pageText.text = right ? $"Pages {p}-{p + 1} of {all}" : $"Page {p} of {all}";
            _pageNumL.text = $"{p}";
            _pageNumR.text = right ? $"{p + 1}" : "";
            _prev.interactable = _fSpread > 0 && _placing == null;
            _next.interactable = _fSpread < FrontSpreads - 1 && _placing == null;
            int spreads = FrontSpreads;
            float w = Mathf.Max(28, 908f / spreads);
            float x = 64 + (spreads <= 1 ? 0 : (908 - w) * _fSpread / (spreads - 1));
            _thumb.anchoredPosition = new Vector2(x, _thumb.anchoredPosition.y);
            _thumb.sizeDelta = new Vector2(w, 14);
        }

        private string FrontBubble(int spread)
        {
            var (kind, _) = PageAt(spread * 2);
            var name = kind switch { FrontPage.Bookplate => "Front page", FrontPage.ShelfA => "Champion's shelf", FrontPage.Case => "Slab case", _ => "Gus's page" };
            return $"Pages {spread * 2 + 1}-{spread * 2 + 2} · {name}";
        }

        private void FrontToolbar(RectTransform d)
        {
            var (kind, _) = PageAt(_fSpread * 2);
            bool cases = _frontPages.Any(p => p.kind == FrontPage.Case);
            Toggle(d, 40, 150, "Front page", kind == FrontPage.Bookplate, () => FrontJump(0));
            Toggle(d, 194, 190, "Champion's shelf", kind == FrontPage.ShelfA, () => FrontJump(SpreadOf(FrontPage.ShelfA)));
            if (cases) Toggle(d, 388, 140, "Slab case", kind == FrontPage.Case, () => FrontJump(SpreadOf(FrontPage.Case)));
            Toggle(d, cases ? 532 : 388, 140, "Gus's page", kind == FrontPage.Gus, () => FrontJump(SpreadOf(FrontPage.Gus)));
        }

        // ---- First visits (UI doc 13.2): queued, one per action ----------------------------------------------------------

        private void FrontVisited()
        {
            if (_placing != null) return;
            if (!Profile.Seen.Contains("album-tip:front"))
                Enqueue("Gus", "Up front's for showing off. Put the ones you'd show a stranger across the counter.", "album-tip:front", Tab.Front);
            if (Profile.Front.All(s => s == null) && _picksSaid != _openedAt && _fShow.Any(s => s.Pick))
            {
                _picksSaid = _openedAt;
                Enqueue("Odile", "Until you choose, I've put up your most valuable copies. Worth and favorite aren't the same column.", null, Tab.Front);
            }
        }

        private void FrontSpreadVisited()
        {
            if (_placing != null) return;
            if (PageAt(_fSpread * 2).kind == FrontPage.Gus || PageAt(_fSpread * 2 + 1).kind == FrontPage.Gus) MaybeReveal();
            bool shelf = PageAt(_fSpread * 2).kind == FrontPage.ShelfA;
            if (!shelf) return;
            if (SlabCount == 0)
            {
                if (!Profile.Seen.Contains("album-tip:case-empty"))
                    Enqueue("Odile", "No slabs yet. The stands keep. When something's worth casing, you'll know.", "album-tip:case-empty", Tab.Front);
            }
            else if (!Profile.Seen.Contains("album-tip:case"))
                Enqueue("Odile", "A slab belongs on a stand, not in a shoebox. These are standing up nicely.", "album-tip:case", Tab.Front);
        }

        // ---- Clicks and actions -----------------------------------------------------------------------------------------

        private void ClickFrontStop(int code)
        {
            FinishTurn();
            if (_plateMenu != null) return;
            if (_placing != null)
            {
                if (_fStops.Any(s => s.code == code)) CommitPlace(code);
                return;
            }
            if (!_fStops.Any(s => s.code == code)) return;
            if (code >= StopGusRow && code == _fCursor && Time.frameCount - _clickFrame > 1) { OpenGusRow(code - StopGusRow); return; }
            if (code == _fCursor && _focus == Focus.Pages && Time.frameCount - _clickFrame > 1) { FocusPanel(true); return; }
            _clickFrame = Time.frameCount;
            ClearStatus();
            if (_focus != Focus.Pages) { _focus = Focus.Pages; _related = null; }
            SetFrontCursor(code);
        }

        /// <summary>Make hero (H): the slot's copy goes to slot 0; a hero that was yours takes this slot, Odile's goes back to her picks.</summary>
        private void MakeHero(int slot)
        {
            var copy = Shown(slot)?.Copy;
            if (copy == null || slot <= 0) return;
            if (Shown(slot)!.Pick) AlbumFront.PlaceFront(Profile, slot, copy);
            AlbumFront.SwapFront(Profile, slot, 0);
            AfterFrontChange($"{NameOf(copy.Code)} is the hero now.", StopSlot);
        }

        /// <summary>Take off (Delete / Backspace): the slot is Odile's again (a top copy may stay on show, tagged).</summary>
        private void TakeOffSlot(int slot)
        {
            var sc = Shown(slot);
            if (sc?.Copy == null || sc.Pick) return;
            AlbumFront.TakeOffFront(Profile, slot);
            AfterFrontChange($"{NameOf(sc.Copy.Code)} goes back to Odile's picks.", StopSlot + slot);
        }

        private void TakeOffStandAt(int stand)
        {
            var sc = Stand(stand);
            if (sc?.Copy == null || sc.Pick) return;
            AlbumFront.TakeOffStand(Profile, stand);
            AfterFrontChange($"{NameOf(sc.Copy.Code)} goes back to Odile's picks.", StopStand + stand);
        }

        /// <summary>A change on the Front tab: saved, the click, the pages again with the cursor on <paramref name="cursor"/>.</summary>
        private void AfterFrontChange(string? status, int cursor)
        {
            FinishTurn();
            _state.Save();
            Sounds.Play("click");
            RefreshFront();
            _fCursor = cursor;
            _focus = Focus.Pages;
            DrawFrontSpread();
            if (_fStops.Any(s => s.code == cursor)) SetFrontCursor(cursor);
            if (status != null) Note(status);
        }

        /// <summary>The display row's buttons on a front-page slot (UI doc 2.6); returns where the state words start.</summary>
        private float SlotButtons(RectTransform row)
        {
            int slot = _fCursor - StopSlot;
            var sc = Shown(slot);
            if (sc?.Copy == null) return 0;
            var copy = sc.Copy;
            float x = 0;
            if (slot > 0) { RowButton(row, x, 130, "Make hero", "MakeHero", () => MakeHero(slot)); x += 138; }
            RowButton(row, x, 100, "Move", "Move", () => BeginPlace(copy, stand: false, from: StopSlot + slot));
            x += 108;
            if (!sc.Pick) { RowButton(row, x, 120, "Take off", "TakeOff", () => TakeOffSlot(slot)); x += 128; }
            return x;
        }

        // ---- Place mode (UI doc 2.5) ------------------------------------------------------------------------------------

        private CardCopy? _placing;
        private bool _placeStand;
        private int _placeFrom = -1;
        private (Tab tab, Focus focus, bool detail, int spread, int cursor)? _placeReturn;

        /// <summary>
        /// "Put on front page" (A), "Put on a stand" (D) or Move: the Front tab's spread 1 (or the shelf), its targets
        /// outlined, the cursor on the first slot that isn't yours. <paramref name="from"/>: Move's source stop (you stay on
        /// Front after); else you go back where you were.
        /// </summary>
        private void BeginPlace(CardCopy copy, bool stand, int from = -1)
        {
            FinishTurn();
            if (_state.Profile == null || copy == null) return;
            if (stand && !copy.IsSlab && !copy.AtDesk) { Note(AlbumFront.RefuseNotSlab); Sounds.Play("error"); return; }
            CloseMenus();
            ClosePlateMenu();
            if (FindOpen) DropFindPanel();
            _placeReturn = from >= 0 ? null : (_tab, _focus, _appraisalDetail, _fSpread, _fCursor);
            _placing = copy;
            _placeStand = stand;
            _placeFrom = from;
            _related = null;
            _focus = Focus.Pages;
            Flip();
            _fSpread = stand ? SpreadOf(FrontPage.ShelfA) : 0;
            _fCursor = -1;
            if (_tab != Tab.Front) ShowTab(Tab.Front); else Redraw();
            SetFrontCursor(PlaceStart());
            PlaceHint();
            Hints();
            DebugPlaceStarts++;
        }

        /// <summary>The first slot (or drawn stand) that isn't yours, hero first; else where the copy sits; else the first.</summary>
        private int PlaceStart()
        {
            if (_placing == null) return FirstStopCode;
            if (!_placeStand)
            {
                for (int i = 0; i < AlbumFront.Slots; i++) if (Profile.Front[i] == null) return StopSlot + i;
                int at = Array.FindIndex(Profile.Front, s => s != null && s.CopyId == _placing.Id);
                return StopSlot + Math.Max(0, at);
            }
            int drawn = _fStandsDrawn;
            for (int i = 0; i < drawn; i++) if (Profile.Shelf[i] == null) return StopStand + i;
            int st = Array.FindIndex(Profile.Shelf, s => s != null && s.CopyId == _placing.Id);
            return StopStand + Math.Max(0, st);
        }

        private void PlaceHint()
        {
            if (_placing == null) return;
            var name = NameOf(_placing.Code);
            var line = _placeStand ? $"Pick a stand for {name}. Enter puts it there. Esc goes back." : $"Pick a pocket for {name}. Enter puts it there. Esc goes back.";
            _statusLine = line;
            _status.text = line;
            _status.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_status, UiTheme.Floor);
        }

        /// <summary>Enter / A / a click on a target: the copy goes there (swapping with its old place), then back where it started.</summary>
        private void CommitPlace(int target)
        {
            var copy = _placing;
            if (copy == null) return;
            string? refusal = null;
            bool firstStand = false;
            if (!_placeStand)
            {
                int to = target - StopSlot, from = _placeFrom - StopSlot;
                if (_placeFrom >= StopSlot && _placeFrom < StopStand && Profile.Front[from] != null) AlbumFront.SwapFront(Profile, from, to);
                else refusal = AlbumFront.PlaceFront(Profile, to, copy);
            }
            else
            {
                int to = target - StopStand, from = _placeFrom - StopStand;
                if (_placeFrom >= StopStand && _placeFrom < StopWell && Profile.Shelf[from] != null) AlbumFront.SwapStand(Profile, from, to);
                else refusal = AlbumFront.PlaceStand(Profile, to, copy);
                firstStand = refusal == null && !Profile.Seen.Contains("album-tip:stand-first");
            }
            if (refusal != null) { Note(refusal); Sounds.Play("error"); return; }
            if (firstStand) Profile.Seen.Add("album-tip:stand-first");
            _state.Save();
            Sounds.Play("click");
            bool stand = _placeStand;
            var back = _placeReturn;
            EndPlace();
            RefreshFront();
            if (back != null) RestorePlace(back.Value);
            else
            {
                _fCursor = target;
                DrawFrontSpread();
                SetFrontCursor(target);
            }
            var name = NameOf(copy.Code);
            if (!stand) Note($"{name} is on your front page.");
            else if (firstStand) SayOdile("Your pick over mine. Good. It's your shelf, not my ledger.");
            else Note($"{name} is on the shelf.");
            DebugPlaced++;
        }

        private void EndPlace()
        {
            if (_placing != null && _panelCaption != null) _panelCaption.text = "IN THIS POCKET";
            _placing = null;
            _placeReturn = null;
            _placeFrom = -1;
            _statusLine = "";
            if (_status != null) _status.text = "";
        }

        /// <summary>Esc / B / Cancel: nothing changes; back where place mode started (Move: the Front tab, at its source).</summary>
        private void CancelPlace(bool restore)
        {
            if (_placing == null) return;
            var back = _placeReturn;
            int from = _placeFrom;
            EndPlace();
            if (!restore || _root == null) return;
            if (back != null) RestorePlace(back.Value);
            else
            {
                _fCursor = from;
                if (from >= StopStand && from < StopWell) _fSpread = SpreadOf(FrontPage.ShelfA);
                DrawFrontSpread();
                SetFrontCursor(from);
            }
            Hints();
        }

        private void RestorePlace((Tab tab, Focus focus, bool detail, int spread, int cursor) r)
        {
            _fSpread = Mathf.Clamp(r.spread, 0, FrontSpreads - 1);
            _fCursor = r.cursor;
            if (_tab != r.tab) ShowTab(r.tab);
            else Redraw();
            _focus = r.focus;
            _appraisalDetail = r.detail;
            if (r.tab == Tab.Front) SetFrontCursor(r.cursor);
            DrawPanel();
            Hints();
        }

        /// <summary>The panel while placing: caption PLACING, the copy's panel, only Cancel in the display row.</summary>
        private void PlacingPanel()
        {
            _panelCaption.text = "PLACING";
            var p = PocketOf(_placing);
            if (p == null) return;
            _panelPocket = p;
            _panelCtx = PanelCtx.Place;
            var keep = _shownCopy;
            _shownCopy = _placing;
            CardPanel(p, 0);
            _shownCopy = keep;
        }

        /// <summary>The Front tab's panel: the slot's, stand's or well's copy; Odile's ledger over shelf and case spreads.</summary>
        private void FrontPanel()
        {
            var T = UiTheme.Current;
            var (left, _) = PageAt(_fSpread * 2);
            bool slabs = left == FrontPage.ShelfA || left == FrontPage.Case;
            float top = 0;
            if (slabs) { LedgerHeader(); top = 96; }
            int code = _fCursor;
            if (code >= StopStamp && code < StopCover) { StampPanel(code - StopStamp); return; }
            if (code >= StopCover && code < StopGusRow) { CoverPanel(WornCover, inDrawer: false); return; }
            if (code >= StopGusRow) { GusPocketPanel(top); return; }
            if (code >= StopGus) { GusPocketPanel(top); return; }
            var copy = CopyOfStop(code);
            if (copy == null)
            {
                if (slabs && SlabCount == 0)
                    Lines(_panel, 20, 340, 740, 48, "No slabs yet. The stands keep. When something's worth casing, you'll know.", TextRole.Small, T.TextSoft, TextAnchor.MiddleCenter);
                else if (code < 0) Ui.Text(Ui.Box(_panel, 0, 340, 780, 30), "Pick a pocket to see every copy.", TextRole.Body, T.TextSoft);
                return;
            }
            _panelCaption.text = code == StopSlot ? "THE HERO" : code >= StopWell ? "IN THE CASE" : code >= StopStand ? "ON THIS STAND" : "IN THIS POCKET";
            _panelCtx = code >= StopWell ? PanelCtx.Well : code >= StopStand ? PanelCtx.Stand : PanelCtx.Slot;
            var p = PocketOf(copy, PickAt(code))!;
            _panelPocket = p;
            CardPanel(p, top);
        }

        /// <summary>A set row on Gus's page: the Sets tab with that set's checklist at its first missing pocket.</summary>
        private void OpenGusRow(int i)
        {
            var g = ShownHolders.Select(h => h.Gus).FirstOrDefault(x => x != null && x.Root.gameObject.activeInHierarchy);
            if (g == null || i < 0 || i >= g.Rows.Count || !g.Rows[i].open) return;
            Sounds.Play("click");
            OpenSetFromShop(g.Rows[i].set);
        }

        private static Texture2D? _poolTexture;

        /// <summary>A soft round pool of light (white, alpha falling off smoothly to the edge), tinted by its RawImage.</summary>
        private static Texture2D PoolTexture
        {
            get
            {
                if (_poolTexture != null) return _poolTexture;
                const int n = 64;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Album light pool" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                        float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
                        a = a * a * (3 - 2 * a);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _poolTexture = t;
            }
        }

        // ---- For checks -------------------------------------------------------------------------------------------------

        public int DebugHeroSlabs { get; private set; }
        /// <summary>For checks: the hero slab's label words on the shown spread ("" with no slab hero).</summary>
        public string DebugHeroLabel => string.Join(" | ", ShownHolders.Where(h => h.Plate?.HeroSlab != null && h.Plate.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Plate!.HeroSlab!.Find("Label").GetComponentsInChildren<Text>()).Where(t => t.isActiveAndEnabled).Select(t => t.text));
        public int DebugPlaceStarts { get; private set; }
        public int DebugPlaced { get; private set; }
        public List<string> DebugPruneNotes { get; private set; } = new List<string>();
        public bool DebugPlacing => _placing != null;
        public int DebugFrontSpread => _fSpread;
        public int DebugFrontCursor => _fCursor;
        public List<int> DebugFrontStops => _fStops.Select(s => s.code).ToList();
        /// <summary>For checks: the Front tab's pages in order ("Bookplate", "Showcase", "ShelfA", "Case", "Gus", "BackCover").</summary>
        public List<string> DebugFrontPages => _frontPages.Select(p => p.kind.ToString()).ToList();
        /// <summary>For checks: the 10 showcase slots (copy id, 0 empty; pick).</summary>
        public List<(int copy, bool pick)> DebugShowcase => _fShow.Select(s => (s.Copy?.Id ?? 0, s.Pick)).ToList();
        public List<(int copy, bool pick)> DebugStands => _fStands.Select(s => (s.Copy?.Id ?? 0, s.Pick)).ToList();
        public List<int> DebugCase => _fCase.Select(c => c.Id).ToList();
        public void DebugFrontJump(int spread) => FrontJump(spread);
        public void DebugFrontSelect(int code) => SetFrontCursor(code);
        public void DebugPlace(CardCopy copy, bool stand) => BeginPlace(copy, stand);
        public void DebugMakeHero(int slot) => MakeHero(slot);
        public void DebugTakeOff(int slot) => TakeOffSlot(slot);
        public int DebugShelfSpread => SpreadOf(FrontPage.ShelfA);
        public int DebugCaseSpread => SpreadOf(FrontPage.Case);
        public int DebugGusSpread => SpreadOf(FrontPage.Gus);

        /// <summary>For checks: the shown spread's front pages (holders on screen, left and right).</summary>
        private IEnumerable<FrontHolder> ShownHolders => _fL == null ? Enumerable.Empty<FrontHolder>() : new[] { _fL, _fR }.Where(h => h.Root.gameObject.activeInHierarchy);

        /// <summary>For checks: card faces drawn on the shown spread (RawImages with a texture, active, in the pages).</summary>
        public int DebugFrontFaces => ShownHolders.Sum(h => h.Root.GetComponentsInChildren<RawImage>()
            .Count(r => r.texture != null && r.isActiveAndEnabled && r.GetComponent<CardFoil>() != null));
        /// <summary>For checks: the shown spread's dashed place-mode targets showing.</summary>
        public int DebugPlaceTargets => ShownHolders.Sum(h => h.Root.GetComponentsInChildren<RectTransform>().Count(r => (r.name == "PlaceTarget" || r.name == "StandTarget" || r.name == "HeroTarget") && r.gameObject.activeInHierarchy));
        /// <summary>For checks: SlabGlass components updating on the spread, and distinct glass materials drawn there.</summary>
        public (int live, int materials) DebugGlass
        {
            get
            {
                var glasses = ShownHolders.SelectMany(h => h.Root.GetComponentsInChildren<SlabGlass>()).Where(g => g.isActiveAndEnabled).ToList();
                var mats = ShownHolders.SelectMany(h => h.Root.GetComponentsInChildren<RawImage>()).Where(r => r.isActiveAndEnabled && r.name == "Glass" && r.material != null)
                    .Select(r => r.material).Distinct().Count();
                return (glasses.Count, mats);
            }
        }
        /// <summary>For checks: the shown spread's words (every text on its pages).</summary>
        public string DebugFrontText => string.Join("\n", ShownHolders.SelectMany(h => h.Root.GetComponentsInChildren<Text>()).Where(t => t.isActiveAndEnabled)
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
    }
}
