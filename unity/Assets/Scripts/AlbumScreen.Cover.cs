using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Album's covers and stamps (JAK-41, JAK-42; docs/dev/ALBUM-NEXT-UI-2026-11-29.md sections 2.3, 2.7-2.9, 6, 7, 8.4,
    /// ALBUM-NEXT-ART sections 1, 4, 6): the worn cover drawn round the open book (<see cref="CoverView"/>), the spine's
    /// stamp pips, the 15 stamp cells on the bookplate and their landing, the closed cover on a session's first open (and
    /// after wearing a new cover), the cover drawer with its buy confirm (the only DP the Album shows), the stamp and cover
    /// panels, and Gus's page: progress, the keepsake in its slab and its reveal. Nothing here waits on an animation: any
    /// input finishes what runs (drawn at its end) and then acts; Reduced motion draws every end state at once.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        /// <summary>Gus's Old Album's row, for a game without covers.txt (the cover is data; this is its fallback).</summary>
        private const string FallbackLook = "leather #3B2A1F | binding full | spine leather #2B2118 | thread #B8862B@0.35 | metal none | corners none | ornament rule | title blind | extras worn";
        private static readonly Color GusInk = Ui.Hex("#D9433F"), HollisInk = Ui.Hex("#2F4F3A"), KitInk = Ui.Hex("#1F2E62");

        /// <summary>For checks: hold the closed cover (a step asks for it) and the stamp landings (older rows' saves meet stamps).</summary>
        public static bool DebugSkipCoverMoment, DebugHoldStamps;

        private readonly Dictionary<string, CoverLook> _looks = new Dictionary<string, CoverLook>();
        private RectTransform _coverBack = null!, _coverTop = null!, _pips = null!;
        private string _frameCover = "";
        private CoverCatalog Covers => _state.Covers;

        private Cover? WornCover => _state.Profile == null || Covers.All.Count == 0 ? Covers.Default : AlbumCovers.Worn(Profile, Covers);

        private CoverLook LookOf(Cover? c)
        {
            var id = c?.Id ?? CoverCatalog.DefaultId;
            if (!_looks.TryGetValue(id, out var look))
                _looks[id] = look = CoverLook.Parse(c?.Look ?? FallbackLook, c?.Tier == CoverTier.Premium, id);
            return look;
        }

        private CoverLook WornLook => LookOf(WornCover);
        private string WornName => WornCover?.Name ?? "Gus's Old Album";

        /// <summary>A voice's ink (ART 4.1): Gus red, Odile violet, Hollis green-black, Kit blue-black.</summary>
        private static Color InkOf(string voice) => voice switch
        {
            "odile" => AlbumLook.OdileInk, "hollis" => HollisInk, "kit" => KitInk, _ => GusInk,
        };

        private static string SpeakerOf(string voice) => voice switch { "odile" => "Odile", "hollis" => "Hollis", "kit" => "Kit", _ => "Gus" };

        // ---- The frame round the pages, the spine's pips ----------------------------------------------------------------

        /// <summary>Under the pages (BuildBook, before the pages): the open frame's holder.</summary>
        private void BuildCoverBack()
        {
            _coverBack = Ui.Box(_book, 0, 0, 1044, 736);
            _coverBack.name = "CoverBack";
            if (!PaletteMutant.Is("stale")) _frameCover = ""; // (nothing on it yet: the book built again after a change of palette)
        }

        /// <summary>Over the pages (BuildBook, after them, under the leaf): corners, page edges, ribbon, foot mark; the pips.</summary>
        private void BuildCoverTop()
        {
            _coverTop = Ui.Box(_book, 0, 0, 1044, 736);
            _coverTop.name = "CoverTop";
            _pips = Ui.Box(_book, 512, 0, 20, 736);
            _pips.name = "Pips";
            var hit = Ui.Image(_pips, new Color(0, 0, 0, 0.001f));
            hit.raycastTarget = true;
            _pips.gameObject.AddComponent<HoverTip>().Tip = () =>
            {
                int k = _state.Profile == null ? 0 : Profile.Stamps.Values.Count(s => s.Landed && AlbumStamps.Get(s.Id) != null);
                return ("Album stamps", k == 1 ? "1 stamp" : $"{k} stamps");
            };
        }

        /// <summary>The worn cover on the open book (built again only when the worn cover changed); the pips.</summary>
        private void ApplyCover()
        {
            var look = WornLook;
            if (_frameCover != look.Id)
            {
                _frameCover = look.Id;
                Clear(_coverBack);
                Clear(_coverTop);
                CoverView.Build(_coverBack, look, CoverFace.OpenFrame);
                DebugFrameElements = CoverView.DebugLastElements;
                CoverView.BuildOpenTop(_coverTop, look);
                DebugFrameElements += CoverView.DebugLastElements;
                foreach (var g in _coverTop.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            }
            RefreshPips();
        }

        /// <summary>For checks: the worn cover's open frame drawn this many times more, one over the other (0: as it is).</summary>
        internal void DebugCoverCopies(int extra)
        {
            _frameCover = "";
            ApplyCover();
            for (int i = 0; i < extra; i++) CoverView.Build(_coverBack, WornLook, CoverFace.OpenFrame);
        }

        /// <summary>One 12 px ink roundel per landed stamp, in its voice's ink, down the spine from y 24 (ART 4.3).</summary>
        private void RefreshPips()
        {
            for (int i = _pips.childCount - 1; i >= 0; i--) Destroy(_pips.GetChild(i).gameObject);
            int n = 0;
            if (_state.Profile != null)
                foreach (var def in AlbumStamps.All)
                {
                    if (!Profile.Stamps.TryGetValue(def.Id, out var rec) || !rec.Landed || _landing.Any(l => l.id == def.Id)) continue;
                    Pip(_pips, 4, 24 + 22 * n, 12, def.Voice);
                    n++;
                }
            DebugPips = n;
        }

        private static void Pip(RectTransform parent, float x, float y, float size, string voice)
        {
            var img = Ui.Image(Ui.Box(parent, x, y, size, size), InkOf(voice).WithAlpha(0.85f));
            img.sprite = AlbumMaterials.Disc;
            img.material = AlbumMaterials.Ink(false);
            img.raycastTarget = false;
            img.name = "Pip";
        }

        /// <summary>The endpaper on a bookplate or back-cover page: the worn cover's deep paper, or its marbling, at 0.55.</summary>
        private void EndpaperFill(FrontHolder h, bool on)
        {
            var look = WornLook;
            if (on) h.Fill.color = CoverView.EndpaperColor(look);
            bool marbled = on && look.Marbled;
            if (marbled && h.Marble == null)
            {
                h.Marble = Ui.Box(h.Root, 0, 0, 502, 702).gameObject.AddComponent<RawImage>();
                h.Marble.raycastTarget = false;
                h.Marble.transform.SetSiblingIndex(1);
            }
            if (h.Marble != null)
            {
                h.Marble.gameObject.SetActive(marbled);
                if (marbled)
                {
                    h.Marble.texture = AlbumMaterials.Marbled(look.Id, look.EndA, look.EndB, look.EndC);
                    // Behind the hero: darker still, so the marbling stays a surface, not a picture.
                    h.Marble.color = new Color(0.36f, 0.36f, 0.36f, 1);
                }
            }
        }

        /// <summary>The bookplate's 10 px border in the worn cover (built again when the cover changed).</summary>
        private void BindBorder(BookplatePart b)
        {
            var look = WornLook;
            if (b.BorderCover == look.Id) return;
            b.BorderCover = look.Id;
            Clear(b.Border);
            CoverView.Build(b.Border, look, CoverFace.BookplateBorder);
        }

        // ---- Stamp cells on the bookplate (UI doc 2.3) ----------------------------------------------------------------------

        private const int StopStamp = 5000, StopCover = 6000, StopGusRow = 7000;

        private sealed class StampCell
        {
            public RectTransform Root = null!, Stamp = null!;
            public Image Border = null!, Pool = null!, Outline = null!;
            public Text Ink = null!, Words = null!, Caption = null!;
            public CanvasGroup Group = null!;
            public string Id = "";
            public Vector2 Rest;
            public float Angle;
        }

        /// <summary>The 15 cells (rows of 6, 6, 3) under the bookplate's lines, and the Cover button.</summary>
        private void MakeStampGrid(BookplatePart b, RectTransform parchment)
        {
            var T = UiTheme.Current;
            var cover = Ui.BoxButton(parchment, 342, 8, 102, 36, "Cover", () => { FinishMoments(); OpenDrawer(); }, TextRole.Label);
            cover.name = "CoverButton";
            b.CoverButton = (RectTransform)cover.transform;
            Ui.OneLine(cover.GetComponentInChildren<Text>(), UiTheme.Floor);
            for (int i = 0; i < AlbumStamps.All.Count; i++)
            {
                var def = AlbumStamps.All[i];
                int c = i % 6, r = i / 6;
                var cell = new StampCell { Id = def.Id };
                cell.Root = Ui.Box(parchment, 17 + 72 * c, 60 + 60 * r, 64, 58);
                cell.Root.name = "StampCell";
                Ui.Image(cell.Root, new Color(0, 0, 0, 0.001f));
                int seed = 0;
                foreach (char ch in def.Id) seed = seed * 31 + ch;
                var rng = new System.Random(seed);
                cell.Angle = -9 + 6 * (float)rng.NextDouble();
                cell.Rest = new Vector2(-2 + 4 * (float)rng.NextDouble(), 8 + -2 + 4 * (float)rng.NextDouble());
                cell.Stamp = Ui.Placed("Stamp", cell.Root, cell.Rest, new Vector2(64, 42));
                cell.Stamp.localRotation = Quaternion.Euler(0, 0, cell.Angle);
                cell.Group = cell.Stamp.gameObject.AddComponent<CanvasGroup>();
                cell.Group.blocksRaycasts = false;
                // Pooling: a 1 px larger copy of the border at 0.25 (the ink spreading at the stroke's edge), on at contact.
                cell.Pool = Ui.Image(Ui.Placed("Pool", cell.Stamp, Vector2.zero, new Vector2(66, 44)), Color.white);
                cell.Pool.sprite = AlbumMaterials.StampBorder;
                cell.Pool.type = Image.Type.Sliced;
                cell.Pool.material = AlbumMaterials.Ink(false);
                cell.Pool.raycastTarget = false;
                cell.Border = Ui.Image(Ui.Stretched("Border", cell.Stamp, Vector2.zero, Vector2.one), Color.white);
                cell.Border.sprite = AlbumMaterials.StampBorder;
                cell.Border.type = Image.Type.Sliced;
                cell.Border.material = AlbumMaterials.Ink(false);
                cell.Border.raycastTarget = false;
                cell.Ink = StampWords(cell.Stamp, def.Face, Color.white);
                cell.Ink.material = AlbumMaterials.Ink(false);
                // Not yet: a dashed outline in the house brown at 0.5, the words in the house brown (5.7:1 on parchment).
                cell.Outline = Ui.Image(Ui.Box(cell.Root, 0, 0, 64, 42), AlbumLook.House.WithAlpha(0.5f));
                cell.Outline.sprite = AlbumMaterials.DashedStamp;
                cell.Outline.raycastTarget = false;
                cell.Words = StampWords((RectTransform)cell.Outline.transform, def.Face, AlbumLook.House);
                cell.Caption = Line(cell.Root, -6, 42, 76, 16, "", TextRole.Caption, AlbumLook.House, TextAnchor.MiddleCenter);
                int index = i;
                Ui.Clickable(cell.Root, () => ClickFrontStop(StopStamp + index));
                UiHover.Add(cell.Root, HoverStyle.Tile);
                cell.Root.gameObject.AddComponent<HoverTip>().Tip = () => StampTip(index);
                b.Stamps.Add(cell);
            }
        }

        /// <summary>A stamp's words in two lines, Condensed Bold 14 (the face split at its first space).</summary>
        private static Text StampWords(RectTransform parent, string face, Color color)
        {
            int at = face.IndexOf(' ');
            var words = at > 0 ? face.Substring(0, at) + "\n" + face.Substring(at + 1) : face;
            var t = Ui.Text(Ui.Stretched("Words", parent, Vector2.zero, Vector2.one), words, TextRole.Caption, color);
            t.font = Typography.Font(Face.CondensedBold);
            t.lineSpacing = 0.86f;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private (string title, string body) StampTip(int i)
        {
            if (_state.Profile == null || i >= AlbumStamps.All.Count) return ("", "");
            var def = AlbumStamps.All[i];
            return (def.Face, StampLine(def));
        }

        /// <summary>The stamp's dated line ("500 cards · 29 November 2026") or its outline line ("500 cards · 431 of 500").</summary>
        private string StampLine(StampDef def)
        {
            if (Profile.Stamps.TryGetValue(def.Id, out var rec)) return def.Done.Replace("{date}", LongDate(rec.Date));
            if (def.Id == AlbumStamps.GusLastPage) return "Turn to Gus's page.";
            var (have, _) = StampProgress(def);
            return AlbumStamps.RequirementText(def, have);
        }

        private PackCatalog? Catalog => _state.Shop;

        /// <summary>A stamp's (have, step): the engine's, but the spread stamps count finished spreads (the catalog is the Album's).</summary>
        private (int have, int step) StampProgress(StampDef def)
        {
            return AlbumStamps.Progress(Profile, _index, Catalog!, def.Id, SpreadCat);
        }

        private static string LongDate(string date) =>
            DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("d MMMM yyyy", CultureInfo.InvariantCulture) : date;

        private static string MonthYear(string date) =>
            DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("MMM yyyy", CultureInfo.InvariantCulture) : date;

        /// <summary>Each cell as its stamp stands: inked (with its month), or outlined with its count; the landing's cells as it draws them.</summary>
        private void BindStamps(BookplatePart b)
        {
            if (_state.Profile == null) return;
            var T = UiTheme.Current;
            foreach (var cell in b.Stamps)
            {
                var def = AlbumStamps.Get(cell.Id)!;
                bool earned = Profile.Stamps.TryGetValue(def.Id, out var rec) && rec.Landed;
                if (!_landing.Any(l => l.id == def.Id)) cell.Caption.enabled = true;
                cell.Stamp.gameObject.SetActive(earned);
                cell.Outline.gameObject.SetActive(!earned);
                var ink = InkOf(def.Voice).WithAlpha(0.9f);
                cell.Border.color = ink;
                cell.Ink.color = ink;
                cell.Pool.color = InkOf(def.Voice).WithAlpha(0.25f);
                if (earned)
                {
                    var landing = _landing.FirstOrDefault(l => l.id == def.Id);
                    if (landing.id == null) RestStamp(cell);
                    // A cell still waiting for its contact is drawn at its start (clear, 1.6x, no date): no flash of ink.
                    else if (_landingT0 < 0 || MomentNow - _landingT0 < landing.start + 0.18f)
                    {
                        cell.Group.alpha = 0;
                        cell.Stamp.localScale = Vector3.one * 1.6f;
                        cell.Pool.gameObject.SetActive(false);
                        cell.Caption.enabled = false;
                    }
                    cell.Caption.text = MonthYear(rec!.Date);
                    cell.Caption.color = AlbumLook.Umber;
                }
                else
                {
                    bool gus = def.Id == AlbumStamps.GusLastPage;
                    cell.Words.gameObject.SetActive(!gus);
                    cell.Caption.color = AlbumLook.House;
                    if (gus || def.Step <= 1) cell.Caption.text = "";
                    else
                    {
                        var (have, step) = StampProgress(def);
                        cell.Caption.text = step < 1000 ? $"{have}/{step}" : have.ToString("N0", CultureInfo.InvariantCulture);
                    }
                }
                Ui.OneLine(cell.Caption, UiTheme.Floor);
            }
        }

        private static void RestStamp(StampCell cell)
        {
            cell.Caption.enabled = true;
            cell.Stamp.localScale = Vector3.one;
            cell.Stamp.anchoredPosition = cell.Rest;
            cell.Group.alpha = 1;
            cell.Pool.gameObject.SetActive(true);
        }

        // ---- Landing (UI doc 2.7, ART 4.2) ----------------------------------------------------------------------------------

        private readonly List<(string id, float start)> _landing = new List<(string, float)>();
        private float _landingEnd, _landingT0 = -1;
        private int _landingLastStop = -1;
        private (string who, string line)? _landingLine;

        /// <summary>How many of the landing's `stamp` sounds have been played or set off, and whether its chime has.</summary>
        private int _landingStamps;
        private bool _landingChimed;

        private void StartLandingClock()
        {
            if (_landingT0 >= 0) return;
            _landingT0 = MomentNow;
            _landingStamps = 0;
            _landingChimed = false;
        }

        /// <summary>
        /// The landing's sounds by its own clock: `stamp` at each contact, the chime 0.08 s after the first. With
        /// <paramref name="all"/> (the landing ends early) those still to come are set off for when they were due.
        /// </summary>
        private void LandingSounds(float now, bool all)
        {
            while (_landingStamps < _landing.Count && (all || now >= _landing[_landingStamps].start + 0.18f))
                Sounds.PlayLater(_landing[_landingStamps++].start + 0.18f - now, "stamp");
            if (_landingChimed || !all && now < 0.26f) return;
            _landingChimed = true;
            Sounds.PlayLater(0.26f - now, "rare", 0.7f);
        }

        /// <summary>For checks: stamps landed by the last landing, and whether one is running.</summary>
        public List<string> DebugLanded { get; private set; } = new List<string>();
        public bool DebugLanding => _landing.Count > 0;
        public int DebugPips { get; private set; }

        /// <summary>
        /// Every waiting stamp lands on its cell, oldest first, 0.4 s apart (scale 1.6 to 1, the press, the shake); `stamp` at each
        /// contact and the chime once after the first; the cursor ends on the last; the status shows its line (+n more). They
        /// are marked landed (and saved) now, so the Album button's mark clears and a quit mid-landing replays nothing.
        /// </summary>
        private void StartLandings()
        {
            if (_state.Profile == null || DebugHoldStamps || _landing.Count > 0 || _closed != null) return;
            var waiting = AlbumStamps.Waiting(Profile).Where(r => AlbumStamps.Get(r.Id) != null).ToList();
            if (waiting.Count == 0) return;
            DebugLanded = waiting.Select(w => w.Id).ToList();
            // Starts are offsets until the first frame draws them (the open's own frame can be long).
            for (int k = 0; k < waiting.Count; k++)
            {
                _landing.Add((waiting[k].Id, 0.4f * k));
                AlbumStamps.Land(Profile, waiting[k].Id);
            }
            _landingT0 = -1;
            _landingEnd = 0.4f * (waiting.Count - 1) + 0.3f;
            _state.SaveProgress();
            BuildTabs();
            _landingFrame = Time.frameCount;
            var last = waiting[waiting.Count - 1];
            _landingLastStop = StopStamp + AlbumStamps.All.ToList().FindIndex(s => s.Id == last.Id);
            if (_tab != Tab.Front) { _fSpread = 0; ShowTab(Tab.Front); }
            else if (_fSpread != 0) { _fSpread = 0; DrawFrontSpread(); }
            else { RebindPlates(); RefreshPips(); }
            // The status (the last one's line, "+n more stamps") and the panel wait for the last stamp to land.
            var def = AlbumStamps.Get(last.Id)!;
            int more = waiting.Count - 1;
            _landingLine = (SpeakerOf(def.Voice), def.Line + (more > 0 ? more == 1 ? " +1 more stamp" : $" +{more} more stamps" : ""));
            if (FxSettings.ReducedMotion) FinishLandings();
            else AnimateLandings();
        }

        private StampCell? VisibleCell(string id)
        {
            foreach (var h in new[] { _fL, _fR })
                if (h?.Plate != null && h.Plate.Root.gameObject.activeInHierarchy)
                    foreach (var c in h.Plate.Stamps) if (c.Id == id) return c;
            return null;
        }

        private void AnimateLandings()
        {
            if (_landing.Count == 0) return;
            if (_landingT0 < 0 && Time.frameCount <= _landingFrame) return;
            StartLandingClock();
            float now = MomentNow - _landingT0;
            LandingSounds(now, all: false);
            foreach (var (id, start) in _landing)
            {
                var cell = VisibleCell(id);
                if (cell == null) continue;
                cell.Stamp.gameObject.SetActive(true);
                cell.Outline.gameObject.SetActive(false);
                float t = now - start;
                // Its date shows from the contact on.
                cell.Caption.enabled = t >= 0.18f;
                if (t < 0) { cell.Group.alpha = 0; cell.Pool.gameObject.SetActive(false); continue; }
                if (t < 0.18f)
                {
                    float k = 1 - (1 - t / 0.18f) * (1 - t / 0.18f);
                    cell.Stamp.localScale = Vector3.one * Mathf.Lerp(1.6f, 1, k);
                    cell.Group.alpha = k;
                    cell.Stamp.anchoredPosition = cell.Rest;
                    cell.Pool.gameObject.SetActive(false);
                    continue;
                }
                cell.Group.alpha = 1;
                cell.Pool.gameObject.SetActive(true);
                // The press: a dip to 0.96 for 0.04 s; then a 2 px shake to 0.26 s.
                float press = t < 0.22f ? Mathf.Lerp(0.96f, 1, (t - 0.18f) / 0.04f) : 1;
                cell.Stamp.localScale = Vector3.one * press;
                float shake = t < 0.26f ? Mathf.Sin(t * 140) * 2 * (1 - (t - 0.18f) / 0.08f) : 0;
                cell.Stamp.anchoredPosition = cell.Rest + new Vector2(shake, 0);
            }
            if (now >= _landingEnd) EndLandings();
        }

        /// <summary>Any input during a landing: every stamp drawn landed at once (its sounds still play, once each, when they were due).</summary>
        private void FinishLandings()
        {
            StartLandingClock(); // (reduced motion, or a key before the first frame)
            LandingSounds(MomentNow - _landingT0, all: true);
            foreach (var (id, _) in _landing)
                if (VisibleCell(id) is StampCell cell) { cell.Stamp.gameObject.SetActive(true); cell.Outline.gameObject.SetActive(false); RestStamp(cell); }
            EndLandings();
        }

        private void EndLandings()
        {
            bool gus = _landing.Any(l => l.id == AlbumStamps.GusLastPage);
            _landing.Clear();
            RefreshPips();
            RebindPlates();
            // The last stamp has landed: the cursor on it (its panel) and its line, after the vanished-copy notes, before the tips.
            if (_landingLine is { } ll && !_closing)
            {
                _landingLine = null;
                if (_tab == Tab.Front && _fStops.Any(s => s.code == _landingLastStop)) SetFrontCursor(_landingLastStop);
                int at = 0;
                while (at < _queue.Count && _queue[at].who.Length == 0) at++;
                _queue.Insert(at, (ll.who, ll.line, null, Tab.Front));
                _statusLine = "";
                ShowNextQueued();
            }
            else if (_closing && _landingLine is { } cl)
            {
                _landingLine = null;
                _queue.Insert(0, (cl.who, cl.line, null, Tab.Front));
            }
            // Gus's stamp: the book goes to his page, where the keepsake's reveal plays.
            if (gus && _tab == Tab.Front && !_closing && GusSceneSeen) FrontJump(SpreadOf(FrontPage.Gus));
            // Gus's page on show (the jump, or it already was): its reveal, now that the landings are done.
            if (!_closing) MaybeReveal();
        }

        private void RebindPlates()
        {
            foreach (var h in new[] { _fL, _fR })
                if (h?.Plate != null && PageAt(h.Page).kind == FrontPage.Bookplate && h.Plate.Root.gameObject.activeInHierarchy) BindStamps(h.Plate);
        }

        // ---- Moments: the closed cover, landings, the reveal (any input finishes them) ----------------------------------------

        /// <summary>
        /// The moments' clock: each frame adds its own time, but never more than 0.05 s. Opening the Album takes one long frame
        /// (about half a second), and Unity counts it in the next frame's time or in the one after: on the real clock an
        /// animation just started would jump to its end (JAK-227, JAK-202). Every moment and its sounds run on this clock.
        /// </summary>
        private float MomentNow
        {
            get
            {
                if (DebugOldClock) return Time.unscaledTime;
                if (_momentFrame == Time.frameCount) return _momentNow;
                _momentFrame = Time.frameCount;
                return _momentNow += Mathf.Min(Time.unscaledDeltaTime, LongestMomentStep);
            }
        }
        internal const float LongestMomentStep = 0.05f;
        private float _momentNow;
        private int _momentFrame = -1;
        /// <summary>For `-albummutant oldclock` (JAK-227): the moments run on the real clock, so a long frame skips them.</summary>
        internal static bool DebugOldClock;

        /// <summary>The Album is closing: a moment it finishes starts nothing after it.</summary>
        private bool _closing;
        private bool MomentRunning => _closed != null || _landing.Count > 0 || _revealAt >= 0 || _spLandFor != null;
        /// <summary>The frame a moment started (the key or click that opened the Album doesn't finish it).</summary>
        private int _closedFrame = -10, _landingFrame = -10, _revealFrame = -10;
        /// <summary>The frame an input last finished a moment: that input then acts, but never clears the line the moment set.</summary>
        private int _finishedFrame = -10;

        /// <summary>
        /// An input: the moments already running when it came are drawn at their end, this frame (then the input acts). A
        /// moment started this frame (by the one an input just finished: the landings after the closed cover, the reveal after
        /// the landings) is left to play: each gets at least its own frames. True when one finished.
        /// </summary>
        private bool FinishMoments()
        {
            int f = Time.frameCount;
            bool any = false;
            if (_closed != null && _closedFrame < f) { EndClosed(finished: true); any = true; }
            if (_landing.Count > 0 && _landingFrame < f) { FinishLandings(); any = true; }
            if (_revealAt >= 0 && _revealFrame < f) { FinishReveal(); any = true; }
            if (_spLandFor != null && _spLandFrame < f) { FinishSpreadLanding(byInput: true); any = true; }
            if (any) { _finishedFrame = f; DebugMomentsFinished++; }
            return any;
        }

        /// <summary>For checks: inputs that finished a moment.</summary>
        public int DebugMomentsFinished { get; private set; }

        /// <summary>The Album closes: the cover and the landings end (drawn); a reveal that never drew a frame waits for the next open.</summary>
        private void CloseMoments()
        {
            _closing = true;
            if (_closed != null) EndClosed(finished: true);
            if (_landing.Count > 0) FinishLandings();
            CloseSpreadLanding();
            if (_revealAt >= 0)
            {
                if (_revealT0 < 0) { _revealAt = -1; _revealPart = null; }
                else FinishReveal();
            }
            _closing = false;
        }

        /// <summary>Whether an input this frame finished a moment (the input acts, but keeps the status line).</summary>
        private bool FinishedByInput => _finishedFrame == Time.frameCount;

        /// <summary>Each frame: the moments' animations; any key, click or pad button finishes the ones running first.</summary>
        private void AnimateMoments()
        {
            if (!MomentRunning) return;
            if (AnyInputThisFrame() && FinishMoments()) return;
            if (_closed != null) AnimateClosed();
            if (_landing.Count > 0) AnimateLandings();
            if (_revealAt >= 0) AnimateReveal();
            if (_spLandFor != null) AnimateSpreadLanding();
        }

        private static bool AnyInputThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!device.enabled) continue;
                if (device is UnityEngine.InputSystem.Keyboard k && EnterKey.AnyDown(k)) return true;
                if (device is UnityEngine.InputSystem.Mouse m && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
                if (device is UnityEngine.InputSystem.Gamepad g)
                    foreach (var c in g.allControls)
                        if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame && !b.synthetic) return true;
            }
            return false;
#else
            return Input.anyKeyDown;
#endif
        }

        // ---- The closed cover (UI doc 2.9, ART 1.2) ---------------------------------------------------------------------------

        private RectTransform? _closed, _closedFront, _closedLeaf, _closedVeil, _closedBase, _closedShadow, _closedSpine;
        private Image? _closedShade;
        private float _closedStart;
        private bool _coverDue;
        /// <summary>For checks: closed covers shown, and the moment's x-scale of the front (-1 when none).</summary>
        public int DebugClosedShown { get; private set; }
        public float DebugClosedFrontScale => _closedFront != null && _closedFront.gameObject.activeSelf ? _closedFront.localScale.x : -1;
        public bool DebugClosedOpen => _closed != null;

        /// <summary>
        /// The worn cover, closed, in the book's box (the spine and front; the left half bare, the panel empty): hold 0.25 s,
        /// then the front swings on the spine like the page-turn leaf (0.15 s to edge-on, the endpaper shows, 0.15 s over the
        /// left page): 0.55 s in all, one `pageturn` at the swing. Not under Reduced motion. Waiting stamps land after it.
        /// </summary>
        private void StartClosedCover()
        {
            if (FxSettings.ReducedMotion || DebugSkipCoverMoment || _closed != null || _tab != Tab.Front || DrawerOpen) return;
            var T = UiTheme.Current;
            var look = WornLook;
            _closed = Ui.Box(_zone, -4, -4, 1044, 736);
            _closed.name = "ClosedCover";
            // The left half bare (the open book under it shows once the front swings); a soft shadow under the spine and front.
            _closedBase = Ui.Box(_closed, 0, 0, 478, 736);
            Ui.Image(_closedBase, T.Base);
            var shadow = Ui.Image(Ui.Box(_closed, 466, -6, 590, 760), Color.white);
            _closedShadow = shadow.rectTransform;
            shadow.sprite = AlbumMaterials.Shadow;
            shadow.type = Image.Type.Sliced;
            shadow.color = new Color(1, 1, 1, 0.55f);
            shadow.raycastTarget = false;
            var spine = Ui.Box(_closed, 478, 0, 44, 736);
            _closedSpine = spine;
            CoverView.Build(spine, look, CoverFace.Spine);
            int n = 0;
            if (_state.Profile != null)
                foreach (var def in AlbumStamps.All)
                    if (Profile.Stamps.TryGetValue(def.Id, out var rec) && rec.Landed) Pip(spine, 14, 40 + 26 * n++, 16, def.Voice);
            _closedFront = Ui.Box(_closed, 522, 0, 522, 736);
            _closedFront.name = "Front";
            CoverView.Build(_closedFront, look, CoverFace.Front);
            _closedShade = Ui.Image(Ui.Stretched("Shade", _closedFront, Vector2.zero, Vector2.one), new Color(0, 0, 0, 0));
            _closedShade.raycastTarget = false;
            // The inside of the cover, swinging over the left page: its pivot on the spine side.
            _closedLeaf = Ui.Box(_closed, 0, 0, 522, 736);
            _closedLeaf.pivot = new Vector2(1, 1);
            _closedLeaf.anchoredPosition = new Vector2(522, 0);
            CoverView.Build(_closedLeaf, look, CoverFace.Endpaper);
            _closedLeaf.gameObject.SetActive(false);
            _closedVeil = Ui.Box(_root, 40, 214, 1840, 34);
            Ui.Image(_closedVeil, T.Base);
            var panelVeil = Ui.Box(_closedVeil, 1060, 34, 780, 728);
            Ui.Pane(panelVeil, T.Panel);
            _closedVeil.SetAsLastSibling();
            // Its clock starts on the first frame it draws (the open's own frame can be long: the index, the cover).
            _closedStart = -1;
            _closedSwung = false;
            _closedFrame = Time.frameCount;
            _status.text = "";
            DebugClosedShown++;
            _coverDue = false;
        }

        private bool _closedSwung;

        /// <summary>For `-albummutant stuckcover` (JAK-207): the closed cover never opens by itself.</summary>
        internal static bool DebugStuckCover;

        private void AnimateClosed()
        {
            if (DebugStuckCover) return;
            // The clock starts the frame after the one that opened it; a long frame counted later can't skip it (MomentNow).
            if (_closedStart < 0) { if (Time.frameCount <= _closedFrame) return; _closedStart = MomentNow; }
            float t = MomentNow - _closedStart;
            if (t < 0.25f) return;
            if (!_closedSwung) { _closedSwung = true; Sounds.Play("pageturn"); _closedShadow?.gameObject.SetActive(false); }
            if (t < 0.40f)
            {
                float k = (t - 0.25f) / 0.15f;
                _closedFront!.localScale = new Vector3(1 - k * k, 1, 1);
                _closedShade!.color = new Color(0, 0, 0, 0.45f * k);
                return;
            }
            if (t < 0.55f)
            {
                float k = (t - 0.40f) / 0.15f;
                _closedFront!.gameObject.SetActive(false);
                _closedBase?.gameObject.SetActive(false);
                _closedSpine?.gameObject.SetActive(false);
                _closedLeaf!.gameObject.SetActive(true);
                _closedLeaf.localScale = new Vector3(1 - (1 - k) * (1 - k), 1, 1);
                return;
            }
            EndClosed(finished: false);
        }

        private void EndClosed(bool finished)
        {
            if (_closed != null) Destroy(_closed.gameObject);
            if (_closedVeil != null) Destroy(_closedVeil.gameObject);
            _closed = _closedFront = _closedLeaf = _closedVeil = _closedBase = _closedShadow = _closedSpine = null;
            _closedShade = null;
            _status.text = _statusLine;
            // Then the stamps (UI 13.1: the closed cover, the landings, Gus's reveal, the status queue); not while closing.
            if (_closing) return;
            if (_tab == Tab.Front) StartLandings();
            if (_landing.Count == 0) MaybeReveal();
        }

        // ---- The cover drawer (UI doc 7) --------------------------------------------------------------------------------------

        private RectTransform? _drawer;
        private readonly List<(Cover cover, RectTransform rt)> _drawerTiles = new List<(Cover, RectTransform)>();
        private int _drawerCursor;
        private RectTransform? _drawerMark;
        private bool DrawerOpen => _drawer != null;
        /// <summary>For checks: the drawer's tiles (id, status words), and the confirm's state.</summary>
        public List<(string id, string status)> DebugDrawerTiles => _drawerTiles.Select(t => (t.cover.Id, TileStatus(t.cover).text)).ToList();
        public bool DebugDrawerOpen => DrawerOpen;
        public int DebugDrawerElements { get; private set; }
        public int DebugFrameElements { get; private set; }
        /// <summary>For checks: what the open frame's two holders hold now.</summary>
        internal int DebugFrameParts => _coverBack.childCount + _coverTop.childCount;

        /// <summary>The drawer replaces the book (the Sets shelf's way), in the book's box; the panel shows the selected cover.</summary>
        private void OpenDrawer()
        {
            if (_state.Profile == null || _tab != Tab.Front || _placing != null) return;
            FinishTurn();
            CloseDrawer(redraw: false);
            var T = UiTheme.Current;
            Flip();
            HideBook();
            _drawer = Ui.Box(_zone, -4, -4, 1044, 736);
            _drawer.name = "CoverDrawer";
            Ui.Pane(_drawer, T.PanelDeep);
            var edge = _drawer.gameObject.AddComponent<Outline>();
            edge.effectColor = T.Focus;
            edge.effectDistance = new Vector2(1, -1);
            Line(_drawer, 24, 14, 500, 22, "COVERS", TextRole.Caption, T.Caption);
            Line(_drawer, 520, 14, 500, 22, "Enter wear · Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            _drawerTiles.Clear();
            var listed = AlbumCovers.Listed(Profile, Covers);
            // Row A: Gus's Old Album, then the earned ones in stamp order; row B (once the Library opens): Gus's stock by price.
            var earned = listed.Where(c => c.Tier != CoverTier.Premium)
                .OrderBy(c => c.Tier == CoverTier.Default ? -1 : StampOrder(c.Unlock)).ToList();
            var premium = listed.Where(c => c.Tier == CoverTier.Premium).OrderBy(c => c.Price).ToList();
            Line(_drawer, 24, 48, 500, 22, "EARNED", TextRole.Caption, T.Caption);
            for (int i = 0; i < earned.Count; i++) DrawerTile(earned[i], 24 + 124 * i, 76);
            if (premium.Count > 0)
            {
                Line(_drawer, 24, 310, 500, 22, "GUS'S STOCK", TextRole.Caption, T.Caption);
                for (int i = 0; i < premium.Count; i++) DrawerTile(premium[i], 24 + 124 * i, 338);
            }
            DebugDrawerElements = _drawer.GetComponentsInChildren<Graphic>(true).Length;
            _drawerCursor = Math.Max(0, _drawerTiles.FindIndex(t => t.cover.Id == WornLook.Id));
            _panel.gameObject.SetActive(true);
            MarkDrawer();
            DrawPanel();
            Hints();
            DebugDrawerOpens++;
        }

        public int DebugDrawerOpens { get; private set; }

        private static int StampOrder(string id)
        {
            var all = AlbumStamps.All;
            for (int i = 0; i < all.Count; i++) if (all[i].Id == id) return i;
            return all.Count + (id.StartsWith("spread:") ? 1 : 2);
        }

        private (string text, Color color) TileStatus(Cover c)
        {
            var T = UiTheme.Current;
            if (c.Id == WornLook.Id) return ("Wearing", T.Gold);
            if (AlbumCovers.Owns(Profile, Covers, c.Id)) return ("", T.TextMuted);
            return c.Tier == CoverTier.Premium ? ("For sale", T.TextMuted) : ("Not yet", T.TextDim);
        }

        private void DrawerTile(Cover c, float x, float y)
        {
            var T = UiTheme.Current;
            var tile = Ui.Box(_drawer!, x, y, 116, 214);
            tile.name = "CoverTile";
            Ui.Pane(tile, T.PanelDeep); // opaque: the key highlight sits behind it, so only its border shows
            bool owned = AlbumCovers.Owns(Profile, Covers, c.Id);
            bool silhouette = !owned && c.Tier != CoverTier.Premium;
            var book = Ui.Box(tile, 1, 0, 113, 146);
            CoverView.Build(book, LookOf(c), silhouette ? CoverFace.Silhouette : CoverFace.Thumb);
            if (c.Id == WornLook.Id)
            {
                var frame = Ui.Box(tile, -1, -2, 117, 150);
                foreach (var (fx, fy, fw, fh) in new[] { (0f, 0f, 117f, 2f), (0f, 148f, 117f, 2f), (0f, 0f, 2f, 150f), (115f, 0f, 2f, 150f) })
                    Ui.Image(Ui.Box(frame, fx, fy, fw, fh), T.Gold).raycastTarget = false;
            }
            Lines(tile, 0, 152, 116, 40, c.Name, TextRole.Small, T.Text, TextAnchor.UpperCenter);
            var (status, color) = TileStatus(c);
            Line(tile, 0, 194, 116, 18, status, TextRole.Caption, color, TextAnchor.MiddleCenter);
            int index = _drawerTiles.Count;
            Ui.Clickable(tile, () =>
            {
                if (_confirm != null) return;
                bool again = _drawerCursor == index && Time.frameCount - _clickFrame > 1 && Time.unscaledTime - _tileClickAt < 0.5f;
                _clickFrame = Time.frameCount;
                _tileClickAt = Time.unscaledTime;
                _drawerCursor = index;
                MarkDrawer();
                DrawPanel();
                if (again) DrawerAct();
            });
            UiHover.Add(tile, HoverStyle.Tile);
            _drawerTiles.Add((c, tile));
        }

        private float _tileClickAt = -10;

        private void MarkDrawer()
        {
            if (_drawer == null || _drawerTiles.Count == 0) return;
            _drawerCursor = Mathf.Clamp(_drawerCursor, 0, _drawerTiles.Count - 1);
            ArrowNav.Mark(ref _drawerMark, _drawer, _drawerTiles[_drawerCursor].rt, 2);
        }

        private void CloseDrawer(bool redraw = true)
        {
            if (_drawer == null) return;
            Destroy(_drawer.gameObject);
            _drawer = null;
            _drawerMark = null;
            _drawerTiles.Clear();
            if (redraw) Redraw();
        }

        /// <summary>Enter / A / a double-click: Wear (an owned cover) or Buy… (a premium one for sale).</summary>
        private void DrawerAct()
        {
            if (_drawerTiles.Count == 0) return;
            var c = _drawerTiles[_drawerCursor].cover;
            if (AlbumCovers.Owns(Profile, Covers, c.Id)) Wear(c);
            else if (c.Tier == CoverTier.Premium) OpenConfirm(c);
            else Sounds.Play("error");
        }

        private void Wear(Cover c)
        {
            bool changed = c.Id != WornLook.Id;
            var refused = AlbumCovers.WearCover(Profile, Covers, c.Id);
            if (refused != null) { Note(refused); Sounds.Play("error"); return; }
            _state.Save();
            Sounds.Play("click");
            CloseCovers(changed);
        }

        /// <summary>After wearing or buying: the drawer closes onto spread 1 and, when the cover changed, the closed cover of the new one swings open.</summary>
        private void CloseCovers(bool changed)
        {
            CloseDrawer(redraw: false);
            ApplyCover();
            _fSpread = 0;
            _fCursor = -1;
            Redraw();
            if (changed) StartClosedCover();
        }

        private void DrawerKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (k.Esc || k.C || k.PadX) { Flip(); CloseDrawer(); return; }
            if (k.Tab || k.LT || k.RT)
            {
                CloseDrawer();
                int delta = k.LT || (k.Tab && k.Shift) ? -1 : 1;
                SwitchTab((Tab)(((int)_tab + delta + 4) % 4));
                return;
            }
            if (move != Vector2Int.zero && _drawerTiles.Count > 0)
            {
                var points = _drawerTiles.Select(t => { var c = _drawer!.InverseTransformPoint(t.rt.TransformPoint(t.rt.rect.center)); return new Vector2(c.x, -c.y); }).ToList();
                int to = ArrowNav.Step(points, _drawerCursor, move, 12);
                if (to >= 0) { _drawerCursor = to; MarkDrawer(); DrawPanel(); }
                return;
            }
            if (k.Home) { _drawerCursor = 0; MarkDrawer(); DrawPanel(); return; }
            if (k.End) { _drawerCursor = _drawerTiles.Count - 1; MarkDrawer(); DrawPanel(); return; }
            if (arrows.Enter) DrawerAct();
        }

        /// <summary>The selected cover in the panel (UI doc 7.2): the closed book at 0.75, its tier, name, drawer line, status, button.</summary>
        private void CoverPanel(Cover? c, bool inDrawer)
        {
            var T = UiTheme.Current;
            _panelCaption.text = "THIS COVER";
            if (c == null) return;
            bool owned = AlbumCovers.Owns(Profile, Covers, c.Id);
            bool silhouette = !owned && c.Tier != CoverTier.Premium;
            var book = Ui.Box(_panel, 20, 20, 424, 546);
            CoverView.Build(book, LookOf(c), silhouette ? CoverFace.Silhouette : CoverFace.Thumb);
            Line(_panel, 462, 20, 298, 20, c.Tier == CoverTier.Default ? "ALWAYS YOURS" : c.Tier == CoverTier.Premium ? "GUS'S STOCK" : "EARNED", TextRole.Caption, T.Caption);
            Lines(_panel, 462, 44, 298, 64, c.Name, TextRole.Heading, T.Text);
            // A cover a sealed spread pays: its drawer line names the spread, so it waits until the spread opens.
            if (!SealedSpreadCover(c)) Lines(_panel, 462, 112, 298, 72, c.Drawer, TextRole.Small, T.TextSoft);
            string status = "";
            if (!owned && c.Tier == CoverTier.Earned) status = EarnedAt(c);
            Lines(_panel, 462, 188, 298, 48, status, TextRole.Small, T.TextMuted);
            if (!inDrawer)
            {
                var open = Ui.BoxButton(_panel, 462, 244, 200, 44, "Covers…", OpenDrawer, TextRole.Label);
                open.name = "CoversButton";
                return;
            }
            if (c.Id == WornLook.Id)
            {
                var b = Ui.BoxButton(_panel, 462, 244, 200, 44, "Wearing", () => { }, TextRole.Label);
                b.interactable = false;
                b.name = "WearButton";
            }
            else if (owned)
            {
                var b = Ui.BoxButton(_panel, 462, 244, 200, 44, "Wear", () => Wear(c), TextRole.Label);
                b.targetGraphic.color = T.Primary;
                b.name = "WearButton";
            }
            else if (c.Tier == CoverTier.Premium)
            {
                var b = Ui.BoxButton(_panel, 462, 244, 200, 44, "Buy…", () => OpenConfirm(c), TextRole.Label);
                b.targetGraphic.color = T.Primary;
                b.name = "BuyButton";
            }
        }

        /// <summary>Whether a cover is paid by a spread that isn't open yet (named nowhere until it opens).</summary>
        private bool SealedSpreadCover(Cover c) => c.Unlock.StartsWith(AlbumSpreads.StampPrefix) && !Profile.Stamps.ContainsKey(c.Unlock)
            && PageOfSpread(SpreadCat.Get(c.Unlock.Substring(AlbumSpreads.StampPrefix.Length))) == null;

        /// <summary>An earned cover's way to it: "Earned at 500 cards · 431 of 500" (its stamp's outline line), or Hollis's lecture.</summary>
        private string EarnedAt(Cover c)
        {
            if (c.Unlock.StartsWith(AlbumSpreads.StampPrefix))
            {
                // A spread's cover (Library Buckram: Hollis's Lecture): its pockets now, or done.
                var sp = SpreadCat.Get(c.Unlock.Substring(AlbumSpreads.StampPrefix.Length));
                var page = PageOfSpread(sp);
                // A spread not open yet is named nowhere (the sealed spine's rule): no title, no count.
                if (SealedSpreadCover(c)) return "Earned by finishing a spread for later";
                int of = sp?.Slots.Count ?? 8, got = Profile.Stamps.ContainsKey(c.Unlock) ? of : page?.Filled ?? 0;
                return $"Earned by finishing {sp?.Title ?? "Hollis's Lecture"} · {got} of {of}";
            }
            var def = AlbumStamps.Get(c.Unlock);
            if (def == null) return "";
            var (have, step) = StampProgress(def);
            string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
            return def.Measure switch
            {
                StampMeasure.Cards => $"Earned at {N(step)} cards · {N(have)} of {N(step)}",
                StampMeasure.Sets => $"Earned with {step} sets complete · {have} of {step}",
                StampMeasure.MasterSets => "Earned with every rarity of one set",
                StampMeasure.GemSlabs => "Earned with a Gem Mint slab",
                StampMeasure.Spreads => $"Earned with {step} spreads · {have} of {step}",
                _ => AlbumStamps.RequirementText(def, have),
            };
        }

        // ---- The buy confirm (UI doc 7.3: the only DP shown in the Album) ----------------------------------------------------

        private RectTransform? _confirm, _confirmMark;
        private Cover? _confirmCover;
        private int _confirmFocus;
        private Button? _confirmBuy, _confirmNo;
        public bool DebugConfirmOpen => _confirm != null;
        public string DebugConfirmText => _confirm == null ? "" : string.Join(" | ", _confirm.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled).Select(t => t.text));
        public bool DebugConfirmBuyEnabled => _confirmBuy != null && _confirmBuy.interactable;
        /// <summary>For checks: the Buy button's drawn fill (its colour times the button's tint now) and its words' colour.</summary>
        public (Color fill, Color words) DebugConfirmBuyLook => _confirmBuy == null ? (Color.clear, Color.clear)
            : (_confirmBuy.targetGraphic.color * (_confirmBuy.interactable ? _confirmBuy.colors.normalColor : _confirmBuy.colors.disabledColor), _confirmBuy.GetComponentInChildren<Text>().color);

        private void OpenConfirm(Cover c)
        {
            CloseConfirm();
            var T = UiTheme.Current;
            _confirmCover = c;
            _confirm = Ui.Box(_root, 0, 0, 1920, 1080);
            _confirm.name = "CoverConfirm";
            Ui.Image(_confirm, T.Scrim.WithAlpha(0.6f));
            Ui.Clickable(_confirm, CloseConfirm);
            var dialog = Ui.Box(_confirm, 560, 390, 800, 300);
            Ui.Pane(dialog, T.PanelDeep);
            Ui.Clickable(dialog, () => { });
            var edge = dialog.gameObject.AddComponent<Outline>();
            edge.effectColor = T.Focus;
            edge.effectDistance = new Vector2(1, -1);
            string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);
            int dp = Profile.Dp, short_ = Math.Max(0, c.Price - dp);
            Line(dialog, 32, 24, 736, 34, c.Name, TextRole.Heading, T.Text);
            Lines(dialog, 32, 70, 736, 80, $"Buy the {c.Name} cover for {N(c.Price)} DP? You have {N(dp)} DP. You'll wear it at once. This can't be sold back.", TextRole.Body, T.TextBody);
            if (short_ > 0) Line(dialog, 32, 156, 736, 24, $"You need {N(short_)} more DP.", TextRole.Small, T.Bad);
            _confirmBuy = Ui.BoxButton(dialog, 32, 220, 240, 48, $"Buy · {N(c.Price)} DP", Buy, TextRole.Label);
            _confirmBuy.name = "ConfirmBuy";
            _confirmBuy.interactable = short_ == 0;
            if (short_ == 0) _confirmBuy.targetGraphic.color = T.Primary;
            else
            {
                // The house's disabled button (the shop's locked Buy): the plain fill under the disabled tint, dim words.
                _confirmBuy.targetGraphic.color = T.Button;
                _confirmBuy.GetComponentInChildren<Text>().color = T.TextDim;
            }
            _confirmNo = Ui.BoxButton(dialog, 284, 220, 160, 48, "Not now", CloseConfirm, TextRole.Label);
            _confirmNo.name = "ConfirmNo";
            Line(dialog, 460, 232, 308, 24, short_ == 0 ? "Enter buy · Esc not now" : "Enter or Esc not now", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            _confirmFocus = short_ == 0 ? 0 : 1;
            MarkConfirm();
            Hints();
        }

        private void MarkConfirm()
        {
            if (_confirm == null) return;
            var target = _confirmFocus == 0 ? _confirmBuy : _confirmNo;
            ArrowNav.Mark(ref _confirmMark, _confirm, target != null ? (RectTransform)target.transform : null, 3);
        }

        private void CloseConfirm()
        {
            if (_confirm == null) return;
            Destroy(_confirm.gameObject);
            _confirm = _confirmMark = null;
            _confirmBuy = _confirmNo = null;
            _confirmCover = null;
            Hints();
        }

        /// <summary>Buy: Profile.Spend("album.cover", price) through AlbumCovers.BuyCover, saved at once, worn; `token`, or `error`.</summary>
        private void Buy()
        {
            var c = _confirmCover;
            if (c == null) return;
            CloseConfirm();
            if (!AlbumCovers.BuyCover(Profile, Covers, c.Id))
            {
                Sounds.Play("error");
                Note(AlbumCovers.CoverBlocked(Profile, Covers, c.Id) ?? "That cover can't be bought now.");
                return;
            }
            _state.Save();
            Sounds.Play("token");
            DebugCoversBought++;
            // The line first: the closed cover keeps the status line empty while it shows, then puts it back.
            Note($"Bought the {c.Name} cover for {c.Price.ToString("N0", CultureInfo.InvariantCulture)} DP. You're wearing it.");
            CloseCovers(changed: true);
        }

        public int DebugCoversBought { get; private set; }

        private void ConfirmKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            if (k.Esc) { CloseConfirm(); return; }
            if (arrows.Move.x != 0) { _confirmFocus = _confirmFocus == 0 ? 1 : 0; MarkConfirm(); return; }
            if (arrows.Enter)
            {
                if (_confirmFocus == 0 && _confirmBuy != null && _confirmBuy.interactable) Buy();
                else if (_confirmFocus == 1) CloseConfirm();
            }
        }

        // ---- The stamp panel (UI doc 8.4) ------------------------------------------------------------------------------------

        private void StampPanel(int i)
        {
            var T = UiTheme.Current;
            _panelCaption.text = "THIS STAMP";
            if (i < 0 || i >= AlbumStamps.All.Count) return;
            var def = AlbumStamps.All[i];
            bool earned = Profile.Stamps.TryGetValue(def.Id, out var rec) && rec.Landed;
            bool gusWaiting = def.Id == AlbumStamps.GusLastPage && !earned;
            var swatch = Ui.Box(_panel, 20, 20, 260, 180);
            Ui.Image(swatch, AlbumLook.Parchment);
            var stamp = Ui.Placed("BigStamp", swatch, Vector2.zero, new Vector2(200, 120));
            stamp.localRotation = Quaternion.Euler(0, 0, earned ? -5 : 0);
            var ink = InkOf(def.Voice).WithAlpha(0.85f);
            if (earned)
            {
                var border = Ui.Image(Ui.Stretched("Border", stamp, Vector2.zero, Vector2.one), ink);
                border.sprite = AlbumMaterials.StampBorder;
                border.type = Image.Type.Sliced;
                border.material = AlbumMaterials.Ink(true);
                border.pixelsPerUnitMultiplier = 0.5f;
                var words = Ui.Text(Ui.Stretched("Words", stamp, Vector2.zero, Vector2.one), def.Face, TextRole.Subhead, ink);
                words.font = Typography.Font(Face.CondensedBold);
                words.material = AlbumMaterials.Ink(true);
            }
            else if (!gusWaiting)
            {
                var outline = Ui.Image(Ui.Stretched("Outline", stamp, Vector2.zero, Vector2.one), AlbumLook.House.WithAlpha(0.5f));
                outline.sprite = AlbumMaterials.DashedStamp;
                Ui.Text(Ui.Stretched("Words", stamp, Vector2.zero, Vector2.one), def.Face, TextRole.Subhead, AlbumLook.House).font = Typography.Font(Face.CondensedBold);
            }
            var line = StampLine(def);
            int dot = line.IndexOf(" · ", StringComparison.Ordinal);
            string name = gusWaiting ? "Gus's page" : dot > 0 ? line.Substring(0, dot) : line;
            Lines(_panel, 300, 20, 460, 34, name, TextRole.Heading, T.Text);
            Line(_panel, 300, 60, 460, 22, line, TextRole.Small, T.TextSoft);
            if (earned) Lines(_panel, 300, 90, 460, 66, $"{SpeakerOf(def.Voice)}: {def.Line}", TextRole.Small, T.TextBody);
            var cover = def.CoverId.Length > 0 ? Covers.Get(def.CoverId) : null;
            if (cover != null) Line(_panel, 300, 162, 460, 22, $"Comes with the {cover.Name} cover.", TextRole.Small, T.GoldSoft);
        }

        // ---- Gus's page (UI doc 6) ----------------------------------------------------------------------------------------------

        private sealed class GusPart
        {
            public RectTransform Root = null!, Pocket = null!, Slip = null!, SealL = null!, SealR = null!, Bar = null!, BarFill = null!;
            public Text Note = null!, Sign = null!, Question = null!, Missing = null!, Progress = null!, After = null!;
            public SlabView.SlabPocket Slab = null!;
            public Text? KeepRow;
            public CanvasGroup SlipGroup = null!, SealGroup = null!;
            public readonly List<(RectTransform rt, Text name, Text count, PackSet? set, bool open)> Rows = new List<(RectTransform, Text, Text, PackSet?, bool)>();
        }

        private GusPart MakeGusPart(RectTransform parent)
        {
            var T = UiTheme.Current;
            var g = new GusPart { Root = Ui.Box(parent, 0, 0, 502, 702) };
            g.Root.name = "GusPage";
            g.Note = Lines(g.Root, 24, 20, 454, 56, "My first ten sets, every common. Finish them and this pocket's yours. Don't ask me what's in it.", TextRole.Body, T.TextBody);
            g.Sign = Line(g.Root, 24, 78, 454, 20, "— Gus", TextRole.Caption, T.GoldSoft, TextAnchor.MiddleRight);
            g.After = Line(g.Root, 24, 34, 454, 26, "", TextRole.Small, T.Text, strong: true);
            g.Pocket = Ui.Box(g.Root, 128, 108, 245, 345);
            g.Pocket.name = "GusPocket";
            Ui.Image(g.Pocket, T.Text.WithAlpha(0.03f));
            Stitch(g.Pocket, 245, 345, T.Text.WithAlpha(0.12f), 0);
            Notch(g.Pocket, 245);
            // The keepsake in its slab at the Case size (the one live glass on the page when it's the cursor).
            g.Slab = SlabView.Pocketed(g.Pocket, new Vector2(13 + 109 - 122.5f, 172.5f - (6 + 159)), SlabView.Size.Case);
            // The sealed slip over it: a dark sleeve, a sheen band, "?????" and Gus's wax seal (two halves for the reveal).
            g.Slip = Ui.Box(g.Pocket, 13, 6, 218, 318);
            g.Slip.name = "Slip";
            g.SlipGroup = g.Slip.gameObject.AddComponent<CanvasGroup>();
            g.SlipGroup.blocksRaycasts = false;
            var slipFill = Ui.Image(g.Slip, Ui.Hex("#141418"));
            slipFill.raycastTarget = false;
            var sheen = Ui.Image(Ui.Box(g.Slip, 0, 48, 218, 34), Color.white);
            sheen.sprite = SlabTextures.RimBand;
            sheen.color = new Color(1, 1, 1, 0.5f * 0.1f);
            sheen.raycastTarget = false;
            Stitch(g.Slip, 218, 318, T.Text.WithAlpha(0.10f), 0);
            g.Question = Line(g.Slip, 0, 104, 218, 34, "?????", TextRole.Heading, T.TextDim, TextAnchor.MiddleCenter);
            g.Missing = Line(g.Slip, 0, 250, 218, 24, "Gus will find it.", TextRole.Small, T.TextSoft, TextAnchor.MiddleCenter);
            var seal = Ui.Box(g.Slip, 91, 150, 36, 36);
            g.SealGroup = seal.gameObject.AddComponent<CanvasGroup>();
            g.SealL = Ui.Box(seal, 0, 0, 18, 36);
            g.SealR = Ui.Box(seal, 18, 0, 18, 36);
            foreach (var (half, left) in new[] { (g.SealL, true), (g.SealR, false) })
            {
                half.pivot = new Vector2(left ? 1 : 0, 0.5f);
                half.anchoredPosition = new Vector2(left ? 18 : 18, -18);
                var mask = half.gameObject.AddComponent<RectMask2D>();
                var disc = Ui.Box(half, left ? 0 : -18, 0, 36, 36);
                var img = Ui.Image(disc, Ui.Hex("#7A1E1E"));
                img.sprite = AlbumMaterials.Disc;
                img.material = AlbumMaterials.Surface(AlbumMaterials.Kind.Lacquer);
                img.raycastTarget = false;
                var ring = Ui.Image(Ui.Box(disc, 3, 3, 30, 30), new Color(0, 0, 0, 0.35f));
                ring.sprite = AlbumMaterials.Ring;
                ring.raycastTarget = false;
                var letter = Ui.Text(disc, "G", TextRole.Label, Ui.Hex("#E8C9A0"));
                Typography.Strong(letter);
                letter.raycastTarget = false;
            }
            g.Progress = Line(g.Root, 24, 470, 454, 24, "", TextRole.Small, T.Text, strong: true);
            g.Bar = Ui.Box(g.Root, 24, 498, 454, 8);
            Ui.Well(g.Bar, T.Well).raycastTarget = false;
            g.BarFill = Ui.Box(g.Bar, 0, 0, 0, 8);
            Ui.Image(g.BarFill, T.Gold).raycastTarget = false;
            Ui.Clickable(g.Pocket, () => ClickFrontStop(StopGus));
            for (int i = 0; i < 10; i++)
            {
                var rt = Ui.Box(g.Root, 24 + 232 * (i / 5), 516 + 32 * (i % 5), 222, 30);
                rt.name = "GusRow";
                Ui.Image(rt, new Color(0, 0, 0, 0.001f));
                var name = Line(rt, 0, 0, 150, 30, "", TextRole.Small, T.Text);
                var count = Line(rt, 150, 0, 72, 30, "", TextRole.Small, T.TextMuted, TextAnchor.MiddleRight);
                int index = i;
                Ui.Clickable(rt, () => ClickFrontStop(StopGusRow + index), style: HoverStyle.Row);
                g.Rows.Add((rt, name, count, null, false));
            }
            return g;
        }

        /// <summary>Whether the story knows a scene (DuelController wires it): Gus's reveal waits for his scene, when the story has it.</summary>
        public Func<string, bool>? HasScene;
        private const string GusScene = "album-gus-card";
        private bool GusSceneSeen => _state.Profile != null && (HasScene?.Invoke(GusScene) != true || Profile.Seen.Contains(GusScene));

        private IReadOnlyList<PackSet> GusTen => Catalog == null ? Array.Empty<PackSet>() : Keepsakes.GusTen(Catalog);
        private CardCopy? GusKeepsake => _state.Profile == null ? null : Keepsakes.Find(Profile, Keepsakes.GusAlbum);
        private const string GusRevealKey = "album-reveal:" + Keepsakes.GusAlbum;

        private void BindGusPart(GusPart g)
        {
            var T = UiTheme.Current;
            var ten = GusTen;
            var (done, of) = Keepsakes.GusProgress(Profile, ten);
            var keep = GusKeepsake;
            bool stamped = Profile.Stamps.TryGetValue(AlbumStamps.GusLastPage, out var rec);
            bool revealed = keep != null && (Profile.Seen.Contains(GusRevealKey) || _revealAt >= 0);
            // The slab under the slip (bound once given; hidden behind the slip until the reveal).
            var info = keep != null ? Info(keep.Code) : null;
            SlabView.Bind(g.Slab, keep, info, keep?.Set ?? "", GusSweepKey);
            if (keep != null) KeepsakeRow(g, keep);
            g.Slip.gameObject.SetActive(!revealed || _revealAt >= 0);
            if (!revealed) { g.SlipGroup.alpha = 1; g.Slip.anchoredPosition = new Vector2(13, -6); g.SealGroup.alpha = 1; ResetSeal(g); }
            g.Missing.gameObject.SetActive(stamped && keep == null);
            g.Note.gameObject.SetActive(!revealed);
            g.Sign.gameObject.SetActive(!revealed);
            g.After.gameObject.SetActive(revealed);
            if (revealed && rec != null) g.After.text = $"Gus's first ten · {LongDate(rec.Date)}";
            g.Progress.text = $"Gus's first ten: {done} of {Math.Max(of, Keepsakes.GusSets)} sets complete";
            g.Progress.color = done >= Keepsakes.GusSets ? T.Good : T.Text;
            g.BarFill.sizeDelta = new Vector2(454f * done / Keepsakes.GusSets, 8);
            // The ten sets in two columns: owned/total or ✓; a set the shop hasn't opened, "a set for later" (not a stop).
            // Ten pooled rows, rebound (never rebuilt: the cursor and the stops may hold them).
            for (int i = 0; i < g.Rows.Count; i++)
            {
                var (rt, name, count, _, _) = g.Rows[i];
                if (i >= ten.Count) { rt.gameObject.SetActive(false); g.Rows[i] = (rt, name, count, null, false); continue; }
                var set = ten[i];
                rt.gameObject.SetActive(true);
                var list = _index?.Sets.FirstOrDefault(s => s.Set.Info.Code == set.Info.Code);
                bool open = list != null && !list.Sealed;
                if (!open)
                {
                    name.rectTransform.sizeDelta = new Vector2(222, 30);
                    name.text = "a set for later";
                    name.color = T.TextDim;
                    count.text = "";
                }
                else
                {
                    name.rectTransform.sizeDelta = new Vector2(150, 30);
                    name.text = set.Info.Name;
                    name.color = T.Text;
                    bool complete = Profile.SetsDone.ContainsKey(set.Info.Code);
                    count.text = complete ? "✓" : $"{list!.Owned}/{list.Total}";
                    count.color = complete ? T.Good : T.TextMuted;
                }
                name.fontSize = UiTheme.Size(TextRole.Small);
                Ui.OneLine(name, UiTheme.Floor);
                g.Rows[i] = (rt, name, count, set, open);
            }
        }

        /// <summary>The keepsake's label row, "FROM GUS'S ALBUM" (11 bold, the house brown), above the name; the house mark drops.</summary>
        private static void KeepsakeRow(GusPart g, CardCopy keep)
        {
            var p = g.Slab;
            if (g.KeepRow == null)
            {
                g.KeepRow = Ui.Text(Ui.Placed("Keepsake", p.Label, Vector2.zero, new Vector2(p.Name.rectTransform.sizeDelta.x, 13)), "", 11, AlbumLook.House, TextAnchor.MiddleLeft);
                Typography.Strong(g.KeepRow);
                g.KeepRow.raycastTarget = false;
                g.KeepRow.horizontalOverflow = HorizontalWrapMode.Overflow;
                g.KeepRow.verticalOverflow = VerticalWrapMode.Overflow;
                g.KeepRow.gameObject.AddComponent<CardText>();
            }
            g.KeepRow.text = keep.Keepsake == Keepsakes.GusAlbum ? Keepsakes.GusLabel : "A ROAD KEEPSAKE";
            // Three rows in the label well: the grade, the keepsake line, the name.
            var grade = p.Grade.rectTransform;
            var name = p.Name.rectTransform;
            float x = name.anchoredPosition.x;
            grade.anchoredPosition = new Vector2(grade.anchoredPosition.x, 10.5f);
            g.KeepRow.rectTransform.anchoredPosition = new Vector2(x, -0.5f);
            name.anchoredPosition = new Vector2(x, -11);
            p.Name.fontSize = 11;
            p.House.gameObject.SetActive(false);
        }

        private static void ResetSeal(GusPart g)
        {
            foreach (var half in new[] { g.SealL, g.SealR })
            {
                half.localRotation = Quaternion.identity;
                half.anchoredPosition = new Vector2(18, -18);
            }
        }

        // ---- The reveal (UI doc 6.3, ART 6) ----------------------------------------------------------------------------------

        private float _revealAt = -1, _revealT0 = -1;
        private GusPart? _revealPart;
        public int DebugReveals { get; private set; }
        /// <summary>For checks: the reveal's sweeps started (one per reveal, with motion and foils on).</summary>
        public int DebugGusSweeps { get; private set; }
        /// <summary>For `-albummutant nosweep` (JAK-162): no reveal sweep on Gus's keepsake and no luster on a Road pocket.</summary>
        internal static bool DebugNoSweep;
        /// <summary>The cover key of Gus's keepsake slab (in the Album's reserved range).</summary>
        private const uint GusSweepKey = CardFoil.AlbumKeys | 0xFF00;
        public bool DebugRevealing => _revealAt >= 0;

        /// <summary>Gus's page on show, his keepsake given and never revealed: the reveal plays (once, a Seen key).</summary>
        private void MaybeReveal()
        {
            if (_state.Profile == null || _revealAt >= 0 || _closed != null || _landing.Count > 0 || _tab != Tab.Front) return;
            if (GusKeepsake == null || Profile.Seen.Contains(GusRevealKey) || !GusSceneSeen) return;
            GusPart? part = null;
            foreach (var h in new[] { _fL, _fR })
                if (h?.Gus != null && PageAt(h.Page).kind == FrontPage.Gus && h.Gus.Root.gameObject.activeInHierarchy) part = h.Gus;
            if (part == null) return;
            // Seen only when it has shown (FinishReveal): a close before its first frame leaves it for the next open.
            _revealPart = part;
            _revealAt = 0; // its clock starts on the first frame it draws
            _revealT0 = -1;
            _revealFrame = Time.frameCount;
            part.Slip.gameObject.SetActive(true);
            if (FxSettings.ReducedMotion) { Sounds.Play("prize_glint"); FinishReveal(); }
        }

        private void AnimateReveal()
        {
            var g = _revealPart;
            if (g == null) { _revealAt = -1; return; }
            if (_revealT0 < 0) { if (Time.frameCount <= _revealFrame) return; _revealT0 = MomentNow; }
            float t = MomentNow - _revealT0;
            if (t < 0.12f)
            {
                float k = t / 0.12f;
                g.SealL.localRotation = Quaternion.Euler(0, 0, 12 * k);
                g.SealR.localRotation = Quaternion.Euler(0, 0, -12 * k);
                g.SealL.anchoredPosition = g.SealR.anchoredPosition = new Vector2(18, -18 - 6 * k);
                return;
            }
            if (t < 0.24f) { g.SealGroup.alpha = 1 - (t - 0.12f) / 0.12f; return; }
            g.SealGroup.alpha = 0;
            if (t < 0.5f)
            {
                float k = (t - 0.24f) / 0.26f;
                g.Slip.anchoredPosition = new Vector2(13, -6 + 60 * k * k);
                g.SlipGroup.alpha = 1 - k;
                return;
            }
            FinishReveal();
        }

        /// <summary>The reveal's end (any input jumps here): the slip gone, the keepsake shown, the page's words after.</summary>
        private void FinishReveal()
        {
            // Its glint: now at the reveal's own end, or when it was due if an input ends it early.
            if (_revealPart != null && !FxSettings.ReducedMotion) Sounds.PlayLater(_revealT0 < 0 ? 0 : 0.5f - (MomentNow - _revealT0), "prize_glint");
            _revealT0 = 0;
            var g = _revealPart;
            _revealAt = -1;
            _revealPart = null;
            if (g != null && _state.Profile != null)
            {
                Profile.Seen.Add(GusRevealKey);
                _state.SaveProgress();
                DebugReveals++;
                BindGusPart(g);
                // The keepsake's arrival: the Album's sweep over the slab's card (not with foils off or reduced motion).
                var keep = GusKeepsake;
                if (keep != null && CardFoil.Mode != CardFoil.Display.Off && !FxSettings.ReducedMotion && !DebugNoSweep)
                {
                    var color = CardFoil.PrizeColor(keep.Rarity);
                    color.a = Mathf.Max(0.18f, CardFoil.SweepStrength(keep.Rarity));
                    CardFoil.Prizes[GusSweepKey] = new CardFoil.PrizeRun { Start = Time.unscaledTime, Duration = 0.48f, Kind = CardFoil.PrizeKind.Sweep, Color = color };
                    DebugGusSweeps++;
                }
                // The page's stops again (its rows are pooled, never rebuilt; the cursor stays on a live stop).
                if (_tab == Tab.Front && !_closing) { CollectStops(); if (!_fStops.Any(s => s.code == _fCursor)) _fCursor = StopGus; PlaceFrontCursor(); }
            }
            PanelChanged();
        }

        // ---- Gus's pocket in the panel (UI doc 6.2) ------------------------------------------------------------------------

        private void GusPocketPanel(float top)
        {
            var T = UiTheme.Current;
            var keep = GusKeepsake;
            if (keep != null && Profile.Seen.Contains(GusRevealKey) && _revealAt < 0)
            {
                // G3: the keepsake as an owned card (its Where line and worth line say what it is).
                _panelCaption.text = "GUS'S POCKET";
                var p = PocketOf(keep)!;
                _panelPocket = p;
                CardPanel(p, top);
                return;
            }
            _panelCaption.text = "GUS'S POCKET";
            var (done, of) = Keepsakes.GusProgress(Profile, GusTen);
            var face = Ui.Box(_panel, 20, top + 20, 260, 379);
            Ui.Image(face, Ui.Hex("#141418")).raycastTarget = false;
            Line(face, 0, 150, 260, 40, "?????", TextRole.Heading, T.TextDim, TextAnchor.MiddleCenter);
            Line(_panel, 300, top + 20, 460, 34, "?????", TextRole.Subhead, T.TextMuted);
            Line(_panel, 300, top + 60, 460, 22, $"Gus's first ten: {done} of {Math.Max(of, Keepsakes.GusSets)} sets complete", TextRole.Small, T.TextSoft);
            if (Profile.Stamps.ContainsKey(AlbumStamps.GusLastPage) && keep == null)
                Line(_panel, 300, top + 86, 460, 22, "Gus will find it.", TextRole.Small, T.TextSoft);
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------------

        public string DebugWornCover => WornLook.Id;
        public List<string> DebugLookUnknown(string id) => LookOf(Covers.Get(id)).Unknown.ToList();
        public void DebugOpenDrawer() => OpenDrawer();
        public void DebugDrawerSelect(string id) { int i = _drawerTiles.FindIndex(t => t.cover.Id == id); if (i >= 0) { _drawerCursor = i; MarkDrawer(); DrawPanel(); } }
        public void DebugDrawerAct() => DrawerAct();
        public void DebugConfirmBuy() => Buy();
        public void DebugCloseConfirm() => CloseConfirm();
        public void DebugFinishMoments() => FinishMoments();
        /// <summary>For checks: the Album's path after a Find in packs buy (the index again, the tab again).</summary>
        public void DebugAfterBuy() { Rebuild(); ShowTab(_tab); }
        /// <summary>For checks: every recorded stamp marked landed (a clean start for the button's mark).</summary>
        public void DebugLandAll() { if (_state.Profile != null) foreach (var st in Profile.Stamps.Values) st.Landed = true; }
        /// <summary>For checks: the shown bookplate's stamp cells (id, inked, caption).</summary>
        public List<(string id, bool inked, string caption)> DebugStampCells => ShownHolders.Where(h => h.Plate != null && h.Plate.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Plate!.Stamps).Select(c => (c.Id, c.Stamp.gameObject.activeSelf, c.Caption.text)).ToList();
        /// <summary>For checks: each shown stamp cell's ink alpha as drawn (its group alpha when inked, 0 when outlined).</summary>
        public List<(string id, float alpha)> DebugStampAlpha => ShownHolders.Where(h => h.Plate != null && h.Plate.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Plate!.Stamps).Select(c => (c.Id, c.Stamp.gameObject.activeSelf ? c.Group.alpha : 0f)).ToList();
        /// <summary>For checks: whether the Front cursor frame sits on a live stop (or is hidden).</summary>
        public bool DebugCursorLive => _cursorFrame != null && (!_cursorFrame.gameObject.activeSelf || _fStops.Any(s => s.rt != null && _cursorFrame.parent == s.rt));
        public bool DebugGusSceneSeen => GusSceneSeen;
        /// <summary>For checks: the shown Gus page's words (progress, rows, slip) and whether the slip covers the pocket.</summary>
        public (bool slip, string words) DebugGusPage
        {
            get
            {
                var g = ShownHolders.Select(h => h.Gus).FirstOrDefault(x => x != null && x.Root.gameObject.activeInHierarchy);
                if (g == null) return (false, "");
                return (g.Slip.gameObject.activeSelf && g.SlipGroup.alpha > 0.5f, string.Join("\n", g.Root.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled).Select(t => t.text)));
            }
        }

        /// <summary>A hover tooltip from a function (the spine's stamp count, a stamp's line).</summary>
        private sealed class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Func<(string title, string body)>? Tip;

            public void OnPointerEnter(PointerEventData e)
            {
                var (title, body) = Tip?.Invoke() ?? ("", "");
                if (title.Length > 0 || body.Length > 0) TermTooltip.Show(this, title, body, e.position, e.enterEventCamera);
            }

            public void OnPointerExit(PointerEventData e) => TermTooltip.Hide();
            private void OnDisable() => TermTooltip.Hide();
        }
    }
}
