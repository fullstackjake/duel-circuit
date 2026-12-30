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
    /// The Album's themed spreads (JAK-44; docs/dev/ALBUM-NEXT-UI-2026-11-29.md 9.1-9.5, ALBUM-NEXT-ART 4.3, ALBUM-NEXT-SPEC
    /// "JAK-44 build interfaces"): the third shelf on the Sets tab (T / pad X cycles Sets, Themes, Spreads), its card-stock
    /// spines (title, curator, "n of m"; one sealed spine naming nothing, "+N more later"), and a spread's two pages: the
    /// curator's note card first on the left page, then the slots, filled by <see cref="AlbumSpreads.Match"/> (the best copy
    /// shown; a filled pocket opens the normal panel), empty pockets with the rule in words (a single-card slot also says
    /// where to get it), sealed pockets naming nothing. A finished spread's COMPLETE stamp lands on its note card once
    /// (`stamp`, then `burst` 0.06 s later; reduced motion: drawn landed, the sounds still play) and the page keeps
    /// "Finished {date}". Spreads fill by themselves: nothing here is placed by hand, nothing moves DP or a card.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        /// <summary>For checks: the older rows' saves finish spreads (First Pages on any starter): their checks wait for the JAK-44 rows.</summary>
        public static bool DebugHoldSpreads;

        private SpreadCatalog SpreadCat => _state.Spreads;
        /// <summary>The Spreads shelf shows only with a good spreads.txt (UI 13.2: a missing or bad file hides its chip).</summary>
        private bool SpreadsOn => SpreadCat.All.Count > 0 && SpreadCat.Problems.Count == 0;

        private bool _spreadsShelf;
        private Spread? _openSpread;
        private SpreadContext? _spCtx;
        private readonly Dictionary<string, SpreadPage> _spPages = new Dictionary<string, SpreadPage>();
        private readonly View _spreadView = new View();
        private int _spShelfCursor;
        private readonly List<(RectTransform rt, Spread spread)> _spSpines = new List<(RectTransform, Spread)>();
        private readonly List<(string kind, RectTransform rt)> _spAllSpines = new List<(string, RectTransform)>();

        /// <summary>The Sets tab is on a shelf (no set, theme or spread open).</summary>
        private bool OnShelf => _tab == Tab.Sets && _openSet == null && _openSpread == null;
        /// <summary>A spread's two pages are on show (pages mode; the grid draws its pockets as tiles).</summary>
        private bool SpreadPagesShown => _tab == Tab.Sets && _openSpread != null && !_grid;

        private static string SpreadStampId(string spreadId) => "spread:" + spreadId;

        // ---- The model ------------------------------------------------------------------------------------------------

        /// <summary>Every open spread matched again (an index build: open, a Find in packs buy, a trade); the open spread's pockets.</summary>
        private void RefreshSpreads()
        {
            _spPages.Clear();
            if (_state.Profile == null || _index == null || _spCtx == null || !SpreadsOn)
            {
                if (_openSpread != null) _openSpread = null;
                return;
            }
            foreach (var s in SpreadCat.All)
                if (AlbumSpreads.IsOpen(Profile, s, _spCtx)) _spPages[s.Id] = AlbumSpreads.Match(Profile, s, _index, _spCtx);
            if (_openSpread != null)
            {
                var again = SpreadCat.Get(_openSpread.Id);
                if (again != null && _spPages.ContainsKey(again.Id)) { _openSpread = again; SpreadView(keepCursor: true); }
                else _openSpread = null;
            }
        }

        private List<Spread> OpenSpreads => SpreadCat.All.Where(s => _spPages.ContainsKey(s.Id)).ToList();
        /// <summary>The spreads the shelf says come later: a shut Road (JAK-45, R1) and a shut hidden one (a secret's, JAK-60) are absent instead.</summary>
        private int SealedSpreadCount => SpreadCat.All.Count(s => !_spPages.ContainsKey(s.Id) && !IsRoadSpread(s) && (!s.Hidden || CampaignState.SecretsMutant("spread")));
        private SpreadPage? PageOfSpread(Spread? s) => s != null && _spPages.TryGetValue(s.Id, out var p) ? p : null;

        /// <summary>Spread stamps recorded and not landed yet (the Sets tab's count and the spines' NEW chips).</summary>
        private int FreshSpreadStamps => _state.Profile == null || DebugHoldSpreads || !SpreadsOn ? 0
            : AlbumSpreads.Waiting(Profile).Count(r => _spPages.ContainsKey(r.Id.StartsWith("spread:") ? r.Id.Substring(7) : r.Id));

        private bool StampWaits(Spread s) => _state.Profile != null && Profile.Stamps.TryGetValue(SpreadStampId(s.Id), out var r) && !r.Landed;
        private bool StampLanded(Spread s) => _state.Profile != null && Profile.Stamps.TryGetValue(SpreadStampId(s.Id), out var r) && r.Landed;

        /// <summary>A curator's short name (the plaque, the note card, the status line): Gus, Ryo, Vera, Hollis, Odile, Kit.</summary>
        private string CuratorName(string id) => id switch
        {
            "old-gus" => "Gus", "rookie-ryo" => "Ryo", "vera" => "Vera", "hollis" => "Hollis", "odile" => "Odile", "kit" => "Kit",
            _ => _state.CharacterName(id),
        };

        /// <summary>A curator's ink (ART 4.1: Gus red, Odile violet, Hollis green-black, Kit blue-black; Ryo amber, Vera wine).</summary>
        private static Color CuratorInk(string id) => id switch
        {
            "odile" => AlbumLook.OdileInk, "hollis" => HollisInk, "kit" => KitInk, "rookie-ryo" => Ui.Hex("#7A4E16"), "vera" => Ui.Hex("#7A2848"),
            _ => GusInk,
        };

        private string FinishedWords(SpreadPage page) => page.FinishedDate.Length == 0 ? "" : $"Finished {LongDate(page.FinishedDate)}";

        // ---- The shelf ------------------------------------------------------------------------------------------------

        /// <summary>0 Sets, 1 Themes, 2 Spreads.</summary>
        private int ShelfKind => _spreadsShelf ? 2 : _themesShelf ? 1 : 0;

        /// <summary>T / Shift+T / pad X: Sets, Themes, Spreads (two shelves when there are no spreads).</summary>
        private void CycleShelf(int delta)
        {
            int kinds = SpreadsOn ? 3 : 2;
            SwitchShelfTo(((ShelfKind + delta) % kinds + kinds) % kinds);
        }

        private void SwitchShelfTo(int kind)
        {
            if (kind == 2 && !SpreadsOn) kind = 0;
            if (kind == ShelfKind) return;
            ClearStatus();
            _themesShelf = kind == 1;
            _spreadsShelf = kind == 2;
            _savedShelf = kind; // the shelf you chose is the one kept
            _shelfPage = 0;
            _shelfCursor = 0;
            _shelfText = "";
            _shelfSearch.SetTextWithoutNotify("");
            Flip();
            Redraw();
            if (kind == 2 && Profile.Seen.Add("album-tip:spreads"))
                Say("Gus", "Spreads are small pages for small goals. They fill themselves from what you've got.");
        }

        private void DrawSpreadShelf()
        {
            var T = UiTheme.Current;
            _spSpines.Clear();
            _spAllSpines.Clear();
            var open = OpenSpreads;
            int sealedN = SealedSpreadCount;
            _spShelfCursor = Mathf.Clamp(_spShelfCursor, 0, Math.Max(0, open.Count - 1));
            int at = 0;
            foreach (var s in open)
            {
                int i = at++;
                var spine = Ui.Box(_shelfRoot, i < 11 ? 0 : 940, (i % 11) * 66, 900, 60);
                spine.name = IsRoadSpread(s) ? "RoadSpine" : "SpreadSpine";
                if (IsRoadSpread(s)) RoadSpine(spine, s, _spPages[s.Id]);
                else SpreadSpine(spine, s, _spPages[s.Id]);
                var spread = s;
                Ui.Clickable(spine, () => { _spShelfCursor = i; OpenSpread(spread); }, style: HoverStyle.Tile);
                _spSpines.Add((spine, s));
                _spAllSpines.Add((spine.name, spine));
            }
            if (sealedN > 0 && at < 22)
            {
                // One sealed spine, whatever the number sealed: it names nothing and is not a stop.
                var spine = Ui.Box(_shelfRoot, at < 11 ? 0 : 940, (at % 11) * 66, 900, 60);
                spine.name = "SealedSpreadSpine";
                SealedSpreadSpine(spine);
                _spAllSpines.Add(("SealedSpreadSpine", spine));
            }
            var row = Ui.Box(_shelfRoot, 0, 734, 1840, 28);
            Ui.BoxButton(row, 0, 0, 56, 28, "<", () => { }, TextRole.Label).interactable = false;
            Ui.BoxButton(row, 1784, 0, 56, 28, ">", () => { }, TextRole.Label).interactable = false;
            _pageText.text = "Shelf 1 of 1";
            int done = open.Count(s => _spPages[s.Id].FinishedDate.Length > 0);
            _summary.text = $"Spreads finished: {done} of {open.Count}" + (sealedN > 0 ? $" · +{sealedN} more later" : "");
            Ui.OneLine(_summary, UiTheme.Floor);
            MarkSpreadShelf();
        }

        private void MarkSpreadShelf()
        {
            if (_spShelfCursor < 0 || _spShelfCursor >= _spSpines.Count) { if (_shelfMark != null) _shelfMark.gameObject.SetActive(false); return; }
            ArrowNav.Mark(ref _shelfMark, _shelfRoot, _spSpines[_spShelfCursor].rt, 2);
        }

        /// <summary>A spread's spine: a card-stock folder (never a set's leather or a theme's cloth), the curator's plaque, the count.</summary>
        private void SpreadSpine(RectTransform spine, Spread s, SpreadPage page)
        {
            var T = UiTheme.Current;
            var ink = CuratorInk(s.Curator);
            Ui.Image(spine, T.Quote.WithAlpha(0.92f));
            Stitch(spine, 900, 60, T.Brass.WithAlpha(0.6f), 0);
            Ui.Image(Ui.Box(spine, 0, 0, 120, 3), ink).raycastTarget = false;
            var plaque = Ui.Box(spine, 14, 10, 96, 40);
            Ui.Image(plaque, ink).raycastTarget = false;
            Line(plaque, 2, 0, 92, 40, CuratorName(s.Curator), TextRole.Caption, T.Text, TextAnchor.MiddleCenter, strong: true);
            Line(spine, 124, 6, 460, 28, s.Title, TextRole.Body, T.OnAccent);
            int n = page.Pockets.Count;
            var finished = FinishedWords(page);
            Line(spine, 124, 34, 460, 22, $"{CuratorName(s.Curator)} · {n} pockets" + (finished.Length > 0 ? $" · {finished}" : ""), TextRole.Caption, T.OnAccent.WithAlpha(0.75f));
            bool full = n > 0 && page.Filled >= n;
            // On card stock the theme's Good green is too pale to read: a deeper green (the ✓ form of UI 9.2).
            Typography.Counter(Line(spine, 596, 6, 200, 24, full ? $"<color=#2E6B30>{n} of {n} ✓</color>" : $"{page.Filled} of {n}", TextRole.Small, T.OnAccent, TextAnchor.MiddleRight));
            var bar = Ui.Box(spine, 596, 38, 200, 8);
            Ui.Image(bar, new Color(0, 0, 0, 0.125f)).raycastTarget = false;
            float frac = n == 0 ? 0 : (float)page.Filled / n;
            Ui.Image(Ui.Box(bar, 0, 0, 200 * Mathf.Clamp01(frac), 8), frac >= 1 ? T.Good : T.Meter).raycastTarget = false;
            if (finished.Length == 0) return;
            if (StampLanded(s) && _spLandFor != s.Id) InkStamp(spine, 808, 8, 84, 44, "COMPLETE", "", ink, false, s.Id, out _, out _).name = "SpineStamp";
            else
            {
                var fresh = Ui.Box(spine, 825, 19, 50, 22);
                fresh.name = "Fresh";
                Ui.Image(fresh, AlbumLook.NewTag).raycastTarget = false;
                Typography.Strong(Line(fresh, 0, 0, 50, 22, "NEW", TextRole.Caption, T.Text, TextAnchor.MiddleCenter));
            }
        }

        private void SealedSpreadSpine(RectTransform spine)
        {
            var T = UiTheme.Current;
            Ui.Image(spine, T.Locked);
            var plaque = Ui.Box(spine, 14, 10, 96, 40);
            Ui.Well(plaque, T.Well).raycastTarget = false;
            Stitch(plaque, 96, 40, T.TextDim, 0);
            Line(spine, 124, 6, 460, 28, "A spread for later", TextRole.Body, T.TextMuted);
            var band = Ui.Box(spine, 596, 0, 200, 60);
            band.name = "SealBand";
            Ui.Image(band, T.Quote.WithAlpha(0.85f)).raycastTarget = false;
            Typography.Strong(Line(band, 4, 0, 192, 60, "SEALED", TextRole.Caption, T.OnAccent, TextAnchor.MiddleCenter));
        }

        private void SpreadShelfKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var open = OpenSpreads;
            var move = arrows.Move;
            if (open.Count == 0) return;
            if (k.Home) { _spShelfCursor = 0; MarkSpreadShelf(); return; }
            if (k.End) { _spShelfCursor = open.Count - 1; MarkSpreadShelf(); return; }
            if (arrows.Enter) { if (_spShelfCursor < open.Count) OpenSpread(open[_spShelfCursor]); return; }
            if (move == Vector2Int.zero) return;
            int bay = _spShelfCursor / 11, row = _spShelfCursor % 11, to;
            if (move.y != 0) to = row + move.y < 0 || row + move.y > 10 ? -1 : _spShelfCursor + move.y;
            else to = bay + move.x is 0 or 1 ? _spShelfCursor + 11 * move.x : -1;
            if (to < 0 || to >= open.Count) return;
            _spShelfCursor = to;
            MarkSpreadShelf();
        }

        // ---- A spread open --------------------------------------------------------------------------------------------

        private void OpenSpread(Spread s)
        {
            if (!_spPages.ContainsKey(s.Id)) return;
            FinishTurn();
            ClearStatus();
            CloseMenus();
            _tab = Tab.Sets;
            _focus = Focus.Pages;
            _related = null;
            _openSet = null;
            _themesShelf = false;
            _spreadsShelf = true;
            _openSpread = s;
            _checkFilter = 0;
            SpreadView(keepCursor: false);
            Flip();
            ShowTab(Tab.Sets);
        }

        private void CloseSpread()
        {
            FinishTurn();
            if (_spLandFor != null) FinishSpreadLanding();
            _openSpread = null;
            _focus = Focus.Pages;
            _related = null;
            HideSpreadPages();
            ShowTab(Tab.Sets);
        }

        /// <summary>The open spread's pockets: the note card first, then its slots in page order (by the All / Missing / Owned chips).</summary>
        private void SpreadView(bool keepCursor)
        {
            var s = _openSpread;
            var page = PageOfSpread(s);
            if (s == null || page == null) { _spreadView.Pockets = new List<Pocket>(); return; }
            var keepPocket = keepCursor ? CursorPocketOf(_spreadView) : null;
            int keepSlot = keepPocket?.Kind == PocketKind.Note ? -1 : keepPocket?.Sp?.Slot ?? -2;
            var pockets = new List<Pocket> { new Pocket { Kind = PocketKind.Note } };
            foreach (var sp in page.Pockets)
            {
                if (_checkFilter == 1 && sp.Copy != null) continue;
                if (_checkFilter == 2 && sp.Copy == null) continue;
                pockets.Add(PocketOfSpread(sp));
            }
            _spreadView.Pockets = pockets;
            int at = keepSlot == -1 ? 0 : keepSlot >= 0 ? pockets.FindIndex(p => p.Sp?.Slot == keepSlot) : -1;
            // A spread opens on its note card when its stamp waits (the curator stamps it), else on its first empty pocket.
            if (at < 0) at = StampWaits(s) ? 0 : Math.Max(0, pockets.FindIndex(p => p.Kind == PocketKind.Spread));
            _spreadView.Cursor = at;
        }

        private Pocket PocketOfSpread(SpreadPocket sp)
        {
            if (sp.Copy != null)
                return new Pocket
                {
                    Kind = PocketKind.Card, Copy = sp.Copy, Code = sp.Copy.Code, Sp = sp,
                    Entry = _entryByCode.TryGetValue(sp.Copy.Code, out var e) ? e : null,
                };
            if (sp.RoadRank >= 0 && sp.Sealed) return new Pocket { Kind = PocketKind.Mystery, Sp = sp };
            if (sp.Sealed) return new Pocket { Kind = PocketKind.Sealed, Sp = sp };
            return new Pocket { Kind = PocketKind.Spread, Code = sp.NamedCode, Sp = sp };
        }

        /// <summary>A pocket's words: the rule (or the sealed line) as the engine wrote them, else the slot's rule.</summary>
        private string PocketWords(SpreadPocket sp)
        {
            if (sp.Text.Length > 0) return sp.Text;
            var s = _openSpread;
            return s != null && sp.Slot >= 0 && sp.Slot < s.Slots.Count ? s.Slots[sp.Slot].Text : "";
        }

        private string SpreadSummary()
        {
            var s = _openSpread!;
            var page = PageOfSpread(s);
            if (page == null) return s.Title;
            int n = page.Pockets.Count;
            var finished = FinishedWords(page);
            return $"{s.Title} · {CuratorName(s.Curator)} · {page.Filled} of {n}" + (finished.Length > 0 ? $" · {finished}" : page.Filled < n ? $" · {n - page.Filled} to go" : "");
        }

        // ---- The two pages --------------------------------------------------------------------------------------------

        private RectTransform? _spL, _spR, _spNote, _spNoteBody;
        private readonly List<PocketView> _spLeftViews = new List<PocketView>(), _spRightViews = new List<PocketView>();

        private void EnsureSpreadParts()
        {
            if (_spL != null) return;
            _spL = Ui.Box(_pageL, 0, 0, 502, 702);
            _spL.name = "SpreadLeft";
            _spR = Ui.Box(_pageR, 0, 0, 502, 702);
            _spR.name = "SpreadRight";
            _spNote = Ui.Box(_spL, 14, 8, 474, 226);
            _spNote.name = "NoteCard";
            Ui.Image(_spNote, new Color(0, 0, 0, 0.001f));
            Ui.Clickable(_spNote, () => ClickPocket(0));
            UiHover.Add(_spNote, HoverStyle.Tile);
            _spNoteBody = Ui.Stretched("Body", _spNote, Vector2.zero, Vector2.one);
            for (int i = 0; i < 6; i++) { var v = MakePocket(_spL); v.Root.name = "SpreadPocket"; _spLeftViews.Add(v); }
            for (int i = 0; i < 9; i++) { var v = MakePocket(_spR); v.Root.name = "SpreadPocket"; _spRightViews.Add(v); }
            _spL.gameObject.SetActive(false);
            _spR.gameObject.SetActive(false);
        }

        private void HideSpreadPages()
        {
            if (_spL == null) return;
            DropRoadReveal(); // leaving the pages ends a reveal silently (it was saved at its start)
            HideRoadRoute();
            if (_cursorFrame != null && (_cursorFrame.IsChildOf(_spL) || _cursorFrame.IsChildOf(_spR!))) { _cursorFrame.SetParent(_book, false); _cursorFrame.gameObject.SetActive(false); }
            _spL.gameObject.SetActive(false);
            _spR!.gameObject.SetActive(false);
        }

        /// <summary>UI 9.3: left = min(6, floor(n / 2)) slots in rows 1-2 under the note card, the rest on the right in rows 0-2; a partial row centred.</summary>
        private static List<(bool left, Vector2 at)> SpreadSlotPlaces(int n)
        {
            var list = new List<(bool, Vector2)>();
            int left = Math.Min(6, n / 2), right = Math.Min(9, n - left);
            void Fill(bool isLeft, int count, int firstRow)
            {
                for (int i = 0; i < count; i++)
                {
                    int r = i / 3, c = i % 3, inRow = Math.Min(3, count - r * 3);
                    list.Add((isLeft, new Vector2(14 + 162 * (c + (3 - inRow) / 2f), 8 + 232 * (firstRow + r))));
                }
            }
            Fill(true, left, 1);
            Fill(false, right, 0);
            return list;
        }

        /// <summary>The spread drawn at once: the note card, the pockets at their places, the cursor, the words (and a waiting stamp lands).</summary>
        private void DrawSpreadPages()
        {
            EnsureSpreadParts();
            var T = UiTheme.Current;
            _cursorFrame.SetParent(_book, false);
            foreach (var v in _left.Concat(_right).Concat(_spare)) v.Root.gameObject.SetActive(false);
            HideFrontPages();
            _book.gameObject.SetActive(true);
            _gridRoot.gameObject.SetActive(false);
            _scrub.gameObject.SetActive(false);
            _empty.gameObject.SetActive(false);
            _spL!.gameObject.SetActive(true);
            _spR!.gameObject.SetActive(true);
            var view = _spreadView;
            view.Cursor = Mathf.Clamp(view.Cursor, 0, Math.Max(0, view.Pockets.Count - 1));
            BindNoteCard();
            int n = Math.Max(0, view.Pockets.Count - 1);
            var places = SpreadSlotPlaces(n);
            foreach (var v in _spLeftViews.Concat(_spRightViews)) { v.Root.gameObject.SetActive(false); v.Index = -1; }
            int li = 0, ri = 0;
            for (int i = 0; i < places.Count; i++)
            {
                var (left, at) = places[i];
                var v = left ? _spLeftViews[li++] : _spRightViews[ri++];
                v.Root.gameObject.SetActive(true);
                v.Root.anchoredPosition = new Vector2(at.x, -at.y);
                BindPocketTo(v, i + 1, view.Pockets[i + 1]);
            }
            BindRoadRoute();
            Arrive(_spLeftViews.Select(x => (x, false)).Concat(_spRightViews.Select(x => (x, true))));
            _shown = 0;
            _shownGrid = false;
            _shownView = view;
            _pageText.text = "Pages 1-2 of 2";
            _pageNumL.text = "1";
            _pageNumR.text = "2";
            PlaceCursor();
            Summary();
            MaybeLandSpread();
        }

        /// <summary>The curator's note card (UI 9.3): parchment, the curator's tab, the title, the note, the count and the stamp spot.</summary>
        private void BindNoteCard()
        {
            var T = UiTheme.Current;
            var s = _openSpread;
            var page = PageOfSpread(s);
            Clear(_spNoteBody!);
            if (s == null || page == null) return;
            var body = _spNoteBody!;
            var ink = CuratorInk(s.Curator);
            Ui.Image(Ui.Stretched("Stock", body, Vector2.zero, Vector2.one), T.Quote).raycastTarget = false;
            Stitch(body, 474, 226, T.Brass.WithAlpha(0.6f), 0);
            Ui.Image(Ui.Box(body, 0, 0, 76, 18), ink).raycastTarget = false;
            Typography.Strong(Line(body, 16, 12, 300, 18, CuratorName(s.Curator).ToUpperInvariant(), TextRole.Caption, T.OnAccent.WithAlpha(0.7f)));
            Line(body, 16, 32, 442, 34, s.Title, TextRole.Heading, T.OnAccent);
            Lines(body, 16, 70, 442, 72, s.Note, TextRole.Body, T.OnAccent);
            int n = page.Pockets.Count;
            var finished = FinishedWords(page);
            // UI 9.3 / 9.5 P4: "Finished {date}" while every pocket is full; after a sale, "{filled} of {slots}" again (the stamp
            // says it was finished; the date stays in the header and on the spine).
            var count = finished.Length > 0 && page.Filled >= n ? finished : $"{page.Filled} of {n}";
            Line(body, 16, 180, 220, 26, count, TextRole.Small, T.OnAccent).name = "NoteCount";
            var bar = Ui.Box(body, 16, 208, 200, 6);
            Ui.Image(bar, new Color(0, 0, 0, 0.125f)).raycastTarget = false;
            Ui.Image(Ui.Box(bar, 0, 0, n == 0 ? 0 : 200f * Mathf.Clamp01((float)page.Filled / n), 6), T.Meter).raycastTarget = false;
            // The COMPLETE stamp: landed, or landing now (drawn where the landing is); a stamp still waiting draws nothing yet.
            bool landing = _spLandFor == s.Id;
            if (finished.Length > 0 && (StampLanded(s) || landing))
            {
                var stamp = InkStamp(body, 250, 140, 200, 72, "COMPLETE", s.Title, ink, true, s.Id, out var pool, out var group);
                stamp.name = "NoteStamp";
                if (landing)
                {
                    _spLandStamp = (RectTransform)stamp.Find("Stamp");
                    _spLandRest = _spLandStamp.anchoredPosition;
                    _spLandPool = pool;
                    _spLandGroup = group;
                    PoseSpreadStamp(_spLandT0 < 0 ? 0 : Time.unscaledTime - _spLandT0);
                }
            }
        }

        /// <summary>An ink stamp (ART 4.1): the double border sprite and its pooling copy in the ink material, the words, turned by its id.</summary>
        private static RectTransform InkStamp(RectTransform parent, float x, float y, float w, float h, string words, string sub, Color ink, bool large, string seedId,
            out Image pool, out CanvasGroup group)
        {
            var holder = Ui.Box(parent, x, y, w, h);
            holder.name = "InkStamp";
            int seed = 17;
            foreach (char ch in seedId) seed = seed * 31 + ch;
            var rng = new System.Random(seed);
            var stamp = Ui.Placed("Stamp", holder, new Vector2(-2 + 4 * (float)rng.NextDouble(), -2 + 4 * (float)rng.NextDouble()), new Vector2(w, h));
            stamp.localRotation = Quaternion.Euler(0, 0, -9 + 6 * (float)rng.NextDouble());
            group = stamp.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            pool = Ui.Image(Ui.Placed("Pool", stamp, Vector2.zero, new Vector2(w + 2, h + 2)), ink.WithAlpha(0.25f));
            pool.sprite = AlbumMaterials.StampBorder;
            pool.type = Image.Type.Sliced;
            pool.material = AlbumMaterials.Ink(large);
            pool.raycastTarget = false;
            var border = Ui.Image(Ui.Stretched("Border", stamp, Vector2.zero, Vector2.one), ink.WithAlpha(0.85f));
            border.sprite = AlbumMaterials.StampBorder;
            border.type = Image.Type.Sliced;
            border.material = AlbumMaterials.Ink(large);
            border.raycastTarget = false;
            Text Words(float ty, float th, string text, TextRole role)
            {
                var t = Ui.Text(Ui.Box(stamp, 6, ty, w - 12, th), text, role, ink.WithAlpha(0.85f));
                t.font = Typography.Font(Face.CondensedBold);
                t.material = AlbumMaterials.Ink(large);
                t.raycastTarget = false;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                Ui.OneLine(t, UiTheme.Floor);
                return t;
            }
            if (sub.Length == 0) Words(0, h, words, large ? TextRole.Label : TextRole.Caption);
            else
            {
                Words(6, 34, words, TextRole.Label);
                Words(40, 24, sub.ToUpperInvariant(), TextRole.Caption);
            }
            return holder;
        }

        /// <summary>The gold frame on the cursor's pocket or the note card.</summary>
        private void PlaceSpreadCursor()
        {
            int at = _spreadView.Cursor;
            RectTransform? target = at == 0 ? _spNote : _spLeftViews.Concat(_spRightViews).FirstOrDefault(v => v.Index == at && v.Root.gameObject.activeInHierarchy)?.Root;
            if (target == null) { _cursorFrame.SetParent(_book, false); _cursorFrame.gameObject.SetActive(false); return; }
            _cursorFrame.gameObject.SetActive(true);
            _cursorFrame.SetParent(target, false);
            _cursorFrame.anchorMin = Vector2.zero;
            _cursorFrame.anchorMax = Vector2.one;
            _cursorFrame.offsetMin = new Vector2(-4, -4);
            _cursorFrame.offsetMax = new Vector2(4, 4);
            _cursorFrame.SetAsLastSibling();
        }

        /// <summary>An arrow on a spread's pages: by position (the note card is a stop), across the spine to the facing page's nearest row.</summary>
        private void SpreadStep(Vector2Int move)
        {
            var stops = new List<(int index, RectTransform rt)> { (0, _spNote!) };
            stops.AddRange(_spLeftViews.Concat(_spRightViews).Where(v => v.Index > 0 && v.Root.gameObject.activeInHierarchy).Select(v => (v.Index, v.Root)));
            stops = stops.OrderBy(s => s.index).ToList();
            int from = stops.FindIndex(s => s.index == _spreadView.Cursor);
            if (from < 0) { MoveCursor(0, animate: false); return; }
            var points = stops.Select(s => StopPoint(s.rt)).ToList();
            int to = ArrowNav.Step(points, from, move, 12);
            if (to < 0 && move.x != 0)
            {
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
            if (to >= 0) MoveCursor(stops[to].index);
        }

        // ---- The pockets' looks (pages and grid) ------------------------------------------------------------------------

        /// <summary>An empty spread pocket (BindPocketTo): a rule slot's ghost sleeve with its rule in words, or a named card's ghost.</summary>
        private void BindSpreadPocket(PocketView v, Pocket p)
        {
            var T = UiTheme.Current;
            var sp = p.Sp!;
            if (sp.Gone) { BindRoadGone(v, p); return; }
            v.Sleeve.color = T.Well;
            v.Ghost.gameObject.SetActive(true);
            v.Outline.SetActive(true);
            v.LipLeft.rectTransform.sizeDelta = new Vector2(80, 16);
            v.LipLeft.text = $"<color={T.TextDimHex}>Missing</color>";
            v.GNumber.color = T.TextQuiet;
            v.GNumber.text = $"{sp.Slot + 1}";
            Ui.OneLine(v.GNumber, UiTheme.Floor);
            v.GName.color = T.TextMuted;
            v.GName.fontSize = UiTheme.Size(TextRole.Small);
            v.GRarity.text = "";
            if (p.Code != 0)
            {
                // A single-card slot: v1's ghost (name, where to get it), its kind's edge and the wishlist star.
                var info = Info(p.Code);
                v.KindEdge.enabled = true;
                v.KindEdge.color = PlainCards.KindColor(info).WithAlpha(0.7f);
                v.GName.rectTransform.sizeDelta = new Vector2(124, 60);
                v.GName.text = info?.Name ?? "";
                FitLines(v.GName);
                // The slot's own words when they say more than the name ("Vera's signature card", "Dark Magician (Ultra Rare card)").
                var words = PocketWords(sp);
                v.GRarity.rectTransform.sizeDelta = new Vector2(124, 36);
                v.GRarity.color = T.TextSoft;
                v.GRarity.text = words.Length > 0 && words != info?.Name ? words : "";
                v.GRarity.fontSize = UiTheme.Size(TextRole.Caption);
                FitLines(v.GRarity);
                v.GWhere.text = GhostWhere(p.Code);
                v.GWhere.fontSize = UiTheme.Size(TextRole.Caption);
                FitLines(v.GWhere);
                v.LipRight.text = Profile.Wishlist.ContainsKey(p.Code) ? $"<color={T.GoldHex}>★</color>" : $"<color={T.TextDimHex}>☆</color>";
                return;
            }
            // A rule slot: the rule in words, 5 lines in the name box (no kind edge, no where-to-get: many cards fit).
            v.KindEdge.enabled = false;
            v.GName.rectTransform.sizeDelta = new Vector2(124, 100);
            v.GName.text = PocketWords(sp);
            FitLines(v.GName);
            v.GWhere.text = "";
        }

        /// <summary>A sealed spread pocket: nothing named ("Not in the shop yet", "A rival you haven't met", "{rival}'s signature card").</summary>
        private void BindSealedSpreadPocket(PocketView v, Pocket p)
        {
            var T = UiTheme.Current;
            v.Sleeve.color = T.Well;
            v.Ghost.gameObject.SetActive(true);
            v.Outline.SetActive(false);
            v.KindEdge.enabled = false;
            v.GNumber.color = T.TextDim;
            v.GNumber.text = "?";
            v.GName.color = T.TextDim;
            v.GName.rectTransform.sizeDelta = new Vector2(124, 100);
            v.GName.fontSize = UiTheme.Size(TextRole.Small);
            v.GName.text = PocketWords(p.Sp!);
            FitLines(v.GName);
            v.GRarity.text = v.GWhere.text = "";
            v.LipLeft.rectTransform.sizeDelta = new Vector2(80, 16);
            v.LipLeft.text = $"<color={T.TextDimHex}>Sealed</color>";
        }

        /// <summary>The grid's tiles for a spread: the note card as an index card, empty and sealed pockets as words.</summary>
        private void BindSpreadTile(GridTile g, Pocket p)
        {
            var T = UiTheme.Current;
            switch (p.Kind)
            {
                case PocketKind.Note:
                {
                    var s = _openSpread;
                    var page = PageOfSpread(s);
                    g.Divider.gameObject.SetActive(true);
                    g.DCaption.text = s == null ? "" : CuratorName(s.Curator).ToUpperInvariant();
                    g.DName.text = s?.Title ?? "";
                    g.DName.fontSize = UiTheme.Size(TextRole.Subhead);
                    FitLines(g.DName);
                    g.DCount.text = page == null ? "" : $"{page.Filled} of {page.Pockets.Count}";
                    Ui.OneLine(g.DCount, UiTheme.Floor);
                    break;
                }
                case PocketKind.Spread:
                    g.Fill.color = T.Well;
                    g.Name.text = p.Code != 0 ? Info(p.Code)?.Name ?? "" : PocketWords(p.Sp!);
                    g.Name.color = T.TextMuted;
                    FitLines(g.Name);
                    g.Key.text = $"<color={T.TextDimHex}>Missing</color>";
                    g.Star.text = p.Code != 0 && Profile.Wishlist.ContainsKey(p.Code) ? "★" : "";
                    break;
                default: // sealed
                    g.Fill.color = T.Well;
                    g.Name.text = $"<color={T.TextDimHex}>{PocketWords(p.Sp!)}</color>";
                    FitLines(g.Name);
                    g.Rarity.text = $"<color={T.TextDimHex}>?</color>";
                    g.Key.text = $"<color={T.TextDimHex}>Sealed</color>";
                    break;
            }
        }

        // ---- The panel ----------------------------------------------------------------------------------------------

        /// <summary>The spread header (UI 9.4): the title, "{Curator} · {slots} pockets · Finished {date}", the count and its bar.</summary>
        private void SpreadHeader()
        {
            var T = UiTheme.Current;
            var s = _openSpread!;
            var page = PageOfSpread(s);
            var head = Ui.Box(_panel, 0, 0, 780, 96);
            Ui.Pane(head, T.PanelDeep).raycastTarget = false;
            Line(head, 20, 10, 520, 34, s.Title, TextRole.Heading, T.Text);
            if (page == null) return;
            int n = page.Pockets.Count;
            var finished = FinishedWords(page);
            Line(head, 20, 46, 520, 22, $"{CuratorName(s.Curator)} · {n} pockets" + (finished.Length > 0 ? $" · {finished}" : ""), TextRole.Small, T.TextMuted);
            Typography.Counter(Line(head, 540, 10, 220, 30, $"{page.Filled} of {n}", TextRole.Subhead, n > 0 && page.Filled >= n ? T.Good : T.Text, TextAnchor.MiddleRight));
            Bar(head, 540, 46, 220, n == 0 ? 0 : (float)page.Filled / n);
        }

        /// <summary>The note card selected: the curator's note, then every slot as a list ("3. Any Secret rarity ✓").</summary>
        private void NotePanel()
        {
            var T = UiTheme.Current;
            var s = _openSpread;
            var page = PageOfSpread(s);
            _panelCaption.text = "THIS SPREAD";
            if (s == null || page == null) return;
            Lines(_panel, 20, 116, 740, 72, $"{CuratorName(s.Curator)}: {s.Note}", TextRole.Body, T.TextBody);
            for (int i = 0; i < page.Pockets.Count; i++)
            {
                var sp = page.Pockets[i];
                string words = sp.Copy != null ? NameOf(sp.Copy.Code) : sp.Sealed ? PocketWords(sp) : sp.NamedCode != 0 ? NameOf(sp.NamedCode) : PocketWords(sp);
                var color = sp.Sealed ? T.TextDim : sp.Copy != null ? T.Text : T.TextSoft;
                bool unrevealed = RoadUnrevealed(sp); // JAK-45: a Road card not revealed yet reads as sealed
                if (unrevealed) { words = AlbumRoad.SealedWords(sp.RoadRank); color = T.TextDim; }
                Line(_panel, 20, 200 + 32 * i, 740, 30, $"{sp.Slot + 1}. {words}" + (sp.Copy != null && !unrevealed ? $"<color={T.GoodHex}> ✓</color>" : ""), TextRole.Small, color).name = "SlotRow";
            }
        }

        /// <summary>An empty spread pocket's panel (UI 8.3): its rule in words, whether anything you own fits, a named card's where-to-get.</summary>
        private void SpreadPocketPanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            var sp = p.Sp!;
            if (sp.Gone) { RoadGonePanel(p, top); return; }
            var face = Ui.Box(_panel, 20, top + 20, 260, 379);
            Ui.Well(face, T.Well).raycastTarget = false;
            Stitch(face, 260, 379, T.TextDim.WithAlpha(0.35f), 0);
            if (p.Code != 0) Ui.Image(Ui.Box(face, 2, 2, 5, 375), PlainCards.KindColor(Info(p.Code)).WithAlpha(0.7f)).raycastTarget = false;
            Line(face, 20, 20, 220, 34, $"{sp.Slot + 1}", TextRole.Heading, T.TextQuiet);
            var rule = PocketWords(sp);
            if (p.Code != 0)
            {
                var info = Info(p.Code);
                Lines(_panel, 300, top + 20, 460, 56, info?.Name ?? "", TextRole.Subhead, T.Text, TextAnchor.UpperLeft, strong: true);
                Line(_panel, 300, top + 80, 460, 22, TypeLine(info), TextRole.Small, T.TextMuted);
                if (rule.Length > 0 && rule != info?.Name) Line(_panel, 300, top + 104, 460, 22, rule, TextRole.Small, T.TextSoft);
            }
            else Lines(_panel, 300, top + 20, 460, 84, rule, TextRole.Subhead, T.Text, TextAnchor.UpperLeft, strong: true);
            Line(_panel, 300, top + 132, 460, 22, FitsElsewhere(sp) ? "What fits is already in another pocket here." : "Nothing you own fits yet.", TextRole.Small, T.TextDim).name = "FitsLine";
            if (p.Code == 0) return;
            // A single-card slot: v1's where-to-get (packs on sale by name; later packs as one line; the Trader), Find in packs.
            float y = top + 414;
            Line(_panel, 20, y, 740, 22, "WHERE TO GET IT", TextRole.Caption, T.Caption);
            y += 24;
            int rows = 0;
            var offers = Offers(p.Code);
            foreach (var o in offers.Where(o => o.State == OfferState.OnSale))
            {
                if (rows >= 4) break;
                var odds = o.Odds.Count > 0 ? o.Odds.OrderByDescending(x => x.PerPack).First().Text : "";
                Line(_panel, 20, y + 32 * rows, 740, 30, $"{o.Set.Info.Name} · {odds}<color={T.GoodHex}> · on sale</color>", TextRole.Small, T.TextBody);
                rows++;
            }
            if (offers.Any(o => o.State != OfferState.OnSale)) { Line(_panel, 20, y + 32 * rows, 740, 30, LaterLine, TextRole.Small, T.TextDim); rows++; }
            if (_state.Printings != null)
            {
                int cost = CardTrader.Cost(p.Code, _state.Printings, _cards);
                if (cost > 0) Line(_panel, 20, y + 32 * rows, 740, 30, $"Card Trader · {cost} token{(cost == 1 ? "" : "s")}", TextRole.Small, T.TextBody);
            }
            Actions(p.Code, top, related: false);
        }

        /// <summary>Whether a copy you own fits this slot alone (so the match put it in another pocket): the slot matched on its own.</summary>
        private bool FitsElsewhere(SpreadPocket sp)
        {
            var s = _openSpread;
            if (s == null || _index == null || _spCtx == null || sp.Slot < 0 || sp.Slot >= s.Slots.Count) return false;
            var one = new Spread { Id = s.Id, Title = s.Title, Curator = s.Curator, Counts = s.Counts, Slots = new List<SpreadSlot> { s.Slots[sp.Slot] } };
            return AlbumSpreads.Match(Profile, one, _index, _spCtx).Filled > 0;
        }

        /// <summary>A sealed spread pocket's panel: its sealed words only (no name, number, set or year).</summary>
        private void SpreadSealedPanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            var sp = p.Sp!;
            var face = Ui.Box(_panel, 20, top + 20, 260, 379);
            Ui.Well(face, T.Well).raycastTarget = false;
            Line(face, 20, 20, 220, 34, "?", TextRole.Heading, T.TextDim);
            Lines(_panel, 300, top + 20, 460, 60, PocketWords(sp), TextRole.Subhead, T.TextMuted);
            var s = _openSpread;
            bool sig = s != null && sp.Slot >= 0 && sp.Slot < s.Slots.Count && s.Slots[sp.Slot].Rules.Any(r => r.Kind == SpreadRuleKind.Sig);
            // An unmet rival's pocket says all it may in its name line; a card not on sale yet arrives later.
            if (sp.Text != AlbumSpreads.UnmetWords)
                Lines(_panel, 300, top + 86, 460, 50, sig ? "Its name shows once it's on sale or yours." : "It arrives with a later set.", TextRole.Small, T.TextSoft);
        }

        // ---- The COMPLETE stamp landing (ART 4.2-4.3, UI 9.5 P3) --------------------------------------------------------

        private string? _spLandFor;
        private float _spLandT0 = -1, _spLandStart = -1;
        private int _spLandFrame = -10;
        private RectTransform? _spLandStamp;
        private Image? _spLandPool;
        private CanvasGroup? _spLandGroup;
        private Vector2 _spLandRest;
        /// <summary>When this landing's `stamp` played (-1: not yet) and when its `burst` is due (-1: none). Played here, only
        /// while the Album is open, so nothing sounds after it closes (Sounds.PlayLater can't be taken back).</summary>
        private float _spStampAt = -1, _spBurstDue = -1;
        /// <summary>Done lines a landing finished at the Album's close left for the next open's status queue.</summary>
        private readonly List<(string who, string line)> _spCarry = new List<(string, string)>();
        /// <summary>The frame a key finished a landing: its queued lines wait for the frame after (the key acts first).</summary>
        private int _spQueueHeld = -10;
        /// <summary>For checks: drive the landing's clock (seconds since its start) instead of the real time; null: real time.</summary>
        public static float? DebugLandAt;

        /// <summary>
        /// The open spread's stamp waits: it lands now (marked landed and saved at once, so a quit replays nothing). Not while
        /// Find in packs (or a pack bought from it, or the Trader's question) is over the pages: it lands when that closes
        /// (<see cref="CloseFindPanel"/>), so the one-time stamp is never played behind a scrim.
        /// </summary>
        private void MaybeLandSpread()
        {
            // The Road page (JAK-45): its reveals first; the stamp lands after the last one has ended (EndRoadReveal).
            MaybeRevealRoad();
            if (RoadRevealing) return;
            var s = _openSpread;
            if (s == null || _spLandFor != null || DebugHoldSpreads || _state.Profile == null || !IsOpen || _closing || !StampWaits(s)) return;
            if (FindOpen || Buying || !SpreadPagesShown) return;
            if (PageOfSpread(s)?.FinishedDate.Length is null or 0) return;
            AlbumStamps.Land(Profile, SpreadStampId(s.Id));
            _state.SaveProgress();
            _spLandFor = s.Id;
            _spLandT0 = -1;
            _spLandStart = Time.unscaledTime;
            _spLandFrame = Time.frameCount;
            _spStampAt = -1;
            _spBurstDue = -1;
            DebugSpreadLandings++;
            DebugSpreadLanded.Add(s.Id);
            BuildTabs();
            // The curator stamps their own note: the cursor goes to it.
            _spreadView.Cursor = 0;
            BindNoteCard();
            PlaceSpreadCursor();
            PanelChanged();
            if (FxSettings.ReducedMotion) FinishSpreadLanding();
        }

        /// <summary>A modal over the pages closed (Find in packs): a stamp that waited for it lands now.</summary>
        private void LandAfterModal()
        {
            if (IsOpen && !_closing && SpreadPagesShown) MaybeLandSpread();
        }

        /// <summary>The contact: `stamp` now, `burst` 0.06 s later (audio doc 3.2).</summary>
        private void SpreadContact()
        {
            if (_spStampAt >= 0) return;
            _spStampAt = Time.unscaledTime;
            Sounds.Play("stamp");
            _spBurstDue = _spStampAt + 0.06f;
        }

        /// <summary>Each frame the Album is open: a landing's `burst` when it's due.</summary>
        private void PumpSpreadSounds()
        {
            if (_spBurstDue < 0 || Time.unscaledTime < _spBurstDue) return;
            _spBurstDue = -1;
            Sounds.Play("burst");
        }

        /// <summary>Scale 1.6 to 1 and alpha 0 to 1 by the contact (0.18 s), the press, the pooling ink, a 2 px shake to 0.26 s.</summary>
        private void PoseSpreadStamp(float t)
        {
            if (_spLandStamp == null || _spLandGroup == null) return;
            if (t < 0.18f)
            {
                float k = 1 - (1 - t / 0.18f) * (1 - t / 0.18f);
                _spLandStamp.localScale = Vector3.one * Mathf.Lerp(1.6f, 1, k);
                _spLandGroup.alpha = k;
                if (_spLandPool != null) _spLandPool.gameObject.SetActive(false);
                return;
            }
            _spLandGroup.alpha = 1;
            if (_spLandPool != null) _spLandPool.gameObject.SetActive(true);
            float press = t < 0.22f ? Mathf.Lerp(0.96f, 1, (t - 0.18f) / 0.04f) : 1;
            _spLandStamp.localScale = Vector3.one * press;
            float shake = t < 0.26f ? Mathf.Sin(t * 140) * 2 * (1 - (t - 0.18f) / 0.08f) : 0;
            _spLandStamp.anchoredPosition = _spLandRest + new Vector2(shake, 0);
        }

        private void AnimateSpreadLanding()
        {
            if (_spLandFor == null) return;
            if (_spLandT0 < 0 && Time.frameCount <= _spLandFrame) return;
            if (_spLandT0 < 0) _spLandT0 = Time.unscaledTime;
            float t = DebugLandAt ?? Time.unscaledTime - _spLandT0;
            if (t >= 0.18f) SpreadContact();
            PoseSpreadStamp(t);
            if (t >= 0.3f) EndSpreadLanding();
        }

        /// <summary>Any input (or reduced motion): the stamp drawn landed at once; its sounds play from now, once each.</summary>
        private void FinishSpreadLanding(bool byInput = false)
        {
            if (_spLandFor == null) return;
            SpreadContact();
            PoseSpreadStamp(1);
            EndSpreadLanding(byInput);
        }

        /// <summary>
        /// The Album closes mid-landing. Before the contact (no `stamp` heard yet): the stamp goes back to waiting (saved), so
        /// it lands the next time the spread opens. After it: the landing finishes properly (First Pages' tip marked seen, the
        /// done line kept for the next open). Either way nothing sounds after the close.
        /// </summary>
        private void CloseSpreadLanding()
        {
            DropRoadReveal(); // JAK-45: a reveal was saved at its start; closing just ends it
            if (_spLandFor == null) return;
            if (_spStampAt < 0)
            {
                if (Profile.Stamps.TryGetValue(SpreadStampId(_spLandFor), out var rec)) rec.Landed = false;
                _state.SaveProgress();
                _spLandFor = null;
                _spLandStamp = null;
                _spLandPool = null;
                _spLandGroup = null;
                DebugSpreadLandingsUndone++;
            }
            else
            {
                PoseSpreadStamp(1);
                EndSpreadLanding();
            }
            _spBurstDue = -1;
        }

        private void EndSpreadLanding(bool byInput = false)
        {
            var s = _spLandFor == null ? null : SpreadCat.Get(_spLandFor);
            _spLandFor = null;
            _spLandStamp = null;
            _spLandPool = null;
            _spLandGroup = null;
            if (s == null) return;
            // The curator's done line (spread-done:<id>); First Pages on its first visit: Gus's tip first, the line after it.
            var lines = new List<(string who, string line)>();
            if (s.Id == "first-pages" && Profile.Seen.Add("album-tip:first-pages"))
                lines.Add(("Gus", "See that? Your starter deck filled a page already. They all work like that."));
            lines.Add((CuratorName(s.Curator), s.Done));
            DebugSpreadDoneLines.Add($"{CuratorName(s.Curator)}: {s.Done}");
            if (_closing) { _spCarry.AddRange(lines); return; }
            // A line already on the status line (the Trader's news, say) stays, and a key that finished the landing acts first
            // (Tab's tab may say its own line): these wait their turn in the queue, on any tab.
            bool wait = byInput || FinishedByInput;
            if (wait) _spQueueHeld = Time.frameCount; // not shown before that key has acted (next frame at the soonest)
            foreach (var (who, line) in lines)
            {
                if (_statusLine.Length == 0 && !wait) Say(who, line);
                else Enqueue(who, line);
            }
        }

        /// <summary>An open: the lines a landing finished at the last close left, first in the queue.</summary>
        private void EnqueueCarried()
        {
            foreach (var (who, line) in _spCarry) Enqueue(who, line);
            _spCarry.Clear();
        }

        // ---- For checks ---------------------------------------------------------------------------------------------

        public int DebugSpreadLandings { get; private set; }
        public int DebugSpreadLandingsUndone { get; private set; }
        /// <summary>For checks: when the last spread landing started (unscaled time).</summary>
        public float DebugSpreadLandStart => _spLandStart;
        public List<string> DebugSpreadLanded { get; } = new List<string>();
        public List<string> DebugSpreadDoneLines { get; } = new List<string>();
        public bool DebugSpreadLanding => _spLandFor != null;
        public bool DebugSpreadsOn => SpreadsOn;
        public int DebugShelfKind => ShelfKind;
        public string? DebugOpenSpreadId => _openSpread?.Id;
        public void DebugSpreadShelf()
        {
            if (_tab != Tab.Sets) ShowTab(Tab.Sets);
            if (_openSet != null) CloseSet();
            if (_openSpread != null) CloseSpread();
            SwitchShelfTo(2);
        }
        public void DebugCycleShelf(int delta) => CycleShelf(delta);
        public bool DebugOpenSpread(string id) { var s = SpreadCat.Get(id); if (s == null || !_spPages.ContainsKey(id)) return false; OpenSpread(s); return true; }
        public void DebugCloseSpread() => CloseSpread();
        /// <summary>For checks: every spine on the Spreads shelf (kind, its words without markup).</summary>
        public List<(string kind, string words)> DebugSpreadSpines => _spAllSpines.Where(s => s.rt != null).Select(s => (s.kind, string.Join(" | ", s.rt.GetComponentsInChildren<Text>()
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0)))).ToList();
        /// <summary>For checks: the open spread's pockets as drawn (kind, card code, words, slot).</summary>
        public List<(string kind, uint code, string words, int slot)> DebugSpreadPockets => _spreadView.Pockets
            .Select(p => (p.Kind.ToString(), p.Copy?.Code ?? p.Code, p.Sp == null ? "" : PocketWords(p.Sp), p.Sp?.Slot ?? -1)).ToList();
        /// <summary>For checks: every word on the spread's pages (the note card and the pockets).</summary>
        public string DebugSpreadPageText => _spL == null ? "" : string.Join("\n", new[] { _spL, _spR! }.SelectMany(r => r.GetComponentsInChildren<Text>())
            .Where(t => t.isActiveAndEnabled).Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
        /// <summary>For checks: the note card's stamp (shown, its scale and alpha) and its count line.</summary>
        public (bool shown, float scale, float alpha, string count) DebugNoteStamp
        {
            get
            {
                var stamp = _spNoteBody == null ? null : _spNoteBody.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "NoteStamp");
                var inner = stamp?.Find("Stamp");
                var count = _spNoteBody == null ? "" : _spNoteBody.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "NoteCount")?.text ?? "";
                return (stamp != null && stamp.gameObject.activeInHierarchy, inner == null ? 0 : inner.localScale.x, inner?.GetComponent<CanvasGroup>()?.alpha ?? 0, count);
            }
        }
        /// <summary>For checks: card faces requested on the spread's pages (RawImages with a texture).</summary>
        public int DebugSpreadFaces => _spL == null ? 0 : new[] { _spL, _spR! }.Sum(r => r.GetComponentsInChildren<RawImage>().Count(i => i.isActiveAndEnabled && i.texture != null && i.GetComponent<CardFoil>() != null));
        public void DebugSpreadSelectSlot(int slot) { int at = _spreadView.Pockets.FindIndex(p => p.Sp?.Slot == slot); if (at >= 0) MoveCursor(at, animate: false); if (_panelDirty) DrawPanel(); }
        public SpreadContext? DebugSpreadContext => _spCtx;
        /// <summary>For checks: the toolbar's buttons by name (active ones), and whether the shelf search shows.</summary>
        public List<string> DebugToolbarButtons => _toolbarDyn.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy).Select(b => b.name).ToList();
        public bool DebugShelfSearchShown => _shelfSearch.gameObject.activeInHierarchy;
        public int DebugSpreadCursor => _spreadView.Cursor;
    }
}
