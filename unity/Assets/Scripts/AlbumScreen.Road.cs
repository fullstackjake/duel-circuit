using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Album's Road page (JAK-45; docs/dev/ROAD-PAGE-SPEC-2026-11-30.md Part U, ALBUM-NEXT-ART 6, ALBUM-NEXT-UI 9 and 9.6):
    /// the `the-road` spread's spine (Kit's ink, a dashed route, "RR"), its dashed route on the page stock, the locked slip
    /// (<see cref="PocketKind.Mystery"/>: no face, no picture, no card data: "?????" and the lip "Road Rank {n}"), a Gone
    /// pocket's ghost, and the one-time reveal (keyhole turn, escutcheon fade, slip slide, sweep, `prize_glint`, staggered
    /// 0.3 s). The reveal is marked (<see cref="AlbumRoad.MarkRevealed"/>) and saved when it starts, so a quit never replays or
    /// loses it; any input jumps to its end; the finished stamp lands after it. A filled pocket is the Album's own card pocket.
    /// Nothing here moves DP, a card or a ledger line.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        /// <summary>The locked slip's parts in a pocket object (ART 6: 6 elements, built the first time a Road pocket binds there).</summary>
        private sealed class RoadSlip
        {
            public RectTransform Slip = null!, Lock = null!, Keyhole = null!;
            public CanvasGroup SlipGroup = null!, LockGroup = null!;
            public Text Question = null!;
        }

        private bool IsRoadSpread(Spread? s) => s != null && s.Id == AlbumRoad.SpreadId;

        // ---- The locked slip -----------------------------------------------------------------------------------------

        private RoadSlip SlipOf(PocketView v)
        {
            if (v.Road != null) return v.Road;
            var T = UiTheme.Current;
            var r = new RoadSlip();
            r.Slip = Ui.Box(v.Root, 5, 5, CardSize.x, CardSize.y);
            r.Slip.name = "RoadSlip";
            r.SlipGroup = r.Slip.gameObject.AddComponent<CanvasGroup>();
            r.SlipGroup.blocksRaycasts = false;
            var fill = Ui.Image(r.Slip, Ui.Hex("#141418"));
            fill.sprite = AlbumMaterials.SlipCard;
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            var edge = r.Slip.gameObject.AddComponent<Outline>();
            edge.effectColor = T.Text.WithAlpha(0.10f);
            edge.effectDistance = new Vector2(1, -1);
            var sheen = Ui.Image(Ui.Box(r.Slip, 0, 36, CardSize.x, 30), Color.white);
            sheen.sprite = SlabTextures.RimBand;
            sheen.color = new Color(1, 1, 1, 0.5f * 0.1f);
            sheen.raycastTarget = false;
            r.Question = Line(r.Slip, 0, 44, CardSize.x, 34, "?????", TextRole.Heading, T.TextDim, TextAnchor.MiddleCenter);
            r.Lock = Ui.Box(r.Slip, 53, 92, 34, 44);
            r.Lock.name = "Lock";
            r.LockGroup = r.Lock.gameObject.AddComponent<CanvasGroup>();
            var plate = Ui.Image(r.Lock, T.Brass);
            plate.sprite = AlbumMaterials.Escutcheon;
            if (AlbumMaterials.Foil(false) is Material brass) plate.material = brass;
            plate.raycastTarget = false;
            var hole = Ui.Image(Ui.Box(r.Lock, 10, 12, 14, 22), Ui.Hex("#0B0B0E"));
            hole.sprite = AlbumMaterials.Keyhole;
            hole.raycastTarget = false;
            r.Keyhole = hole.rectTransform;
            r.Keyhole.pivot = new Vector2(0.5f, 0.5f);
            r.Keyhole.anchoredPosition = new Vector2(17, -23);
            r.Slip.gameObject.SetActive(false);
            return v.Road = r;
        }

        /// <summary>BindPocketTo's reset: the slip hidden (a pocket object shows it only for a Road pocket).</summary>
        private static void HideRoadSlip(PocketView v)
        {
            if (v.Road != null) v.Road.Slip.gameObject.SetActive(false);
        }

        /// <summary>The slip at time <paramref name="t"/> of its reveal (below 0: sealed; 0.5 and on: gone).</summary>
        private static void PoseSlip(RoadSlip r, float t)
        {
            r.Slip.gameObject.SetActive(t < 0.5f);
            float turn = t <= 0 ? 0 : Mathf.Clamp01(t / 0.12f);
            r.Keyhole.localRotation = Quaternion.Euler(0, 0, -90 * turn);
            r.LockGroup.alpha = t < 0.12f ? 1 : 1 - Mathf.Clamp01((t - 0.12f) / 0.12f);
            float k = t < 0.24f ? 0 : Mathf.Clamp01((t - 0.24f) / 0.26f);
            r.Slip.anchoredPosition = new Vector2(5, -5 + 60 * k * k);
            r.SlipGroup.alpha = 1 - k;
        }

        /// <summary>A sealed Road pocket (R2): the slip, "?????" over the lock, the lip "Road Rank {n}". No face is requested.</summary>
        private void BindMystery(PocketView v, Pocket p)
        {
            var T = UiTheme.Current;
            var r = SlipOf(v);
            PoseSlip(r, -1);
            r.Slip.SetAsLastSibling();
            v.LipLeft.rectTransform.sizeDelta = new Vector2(140, 16);
            v.LipLeft.text = $"<color={T.Tag(T.TextMuted)}>{AlbumRoad.LipWords(p.Sp!.RoadRank)}</color>";
            Ui.OneLine(v.LipLeft, UiTheme.Floor);
        }

        /// <summary>A filled Road pocket (R3): the ordinary card pocket, its lip "Road Rank {n} · ×{n}", the slip over it until its reveal ends.</summary>
        private void BindRoadCard(PocketView v, Pocket p)
        {
            int rank = p.Sp!.RoadRank;
            v.LipRight.text = $"{AlbumRoad.LipWords(rank)} · {LipKey(p)}";
            Ui.OneLine(v.LipRight, UiTheme.Floor);
            if (!RoadSlipUp(rank)) return;
            var r = SlipOf(v);
            PoseSlip(r, SlipTime(rank));
            r.Slip.SetAsLastSibling();
        }

        /// <summary>A Gone pocket (R4: only a mod or an edited save): a ghost with its words, no face.</summary>
        private void BindRoadGone(PocketView v, Pocket p)
        {
            var T = UiTheme.Current;
            var sp = p.Sp!;
            v.Sleeve.color = T.Well;
            v.Ghost.gameObject.SetActive(true);
            v.Outline.SetActive(true);
            v.KindEdge.enabled = false;
            v.GNumber.text = "";
            v.GName.color = T.TextMuted;
            v.GName.rectTransform.sizeDelta = new Vector2(124, 100);
            v.GName.fontSize = UiTheme.Size(TextRole.Small);
            v.GName.text = sp.Text;
            FitLines(v.GName);
            v.GRarity.text = v.GWhere.text = "";
            v.LipLeft.rectTransform.sizeDelta = new Vector2(140, 16);
            v.LipLeft.text = $"<color={T.TextDimHex}>{AlbumRoad.LipWords(sp.RoadRank)}</color>";
        }

        // ---- The panels -------------------------------------------------------------------------------------------------

        /// <summary>A sealed Road pocket's panel (R2): the slip at panel size, "Road Rank {n} · ?????", no actions.</summary>
        private void RoadSealedPanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            var face = Ui.Box(_panel, 20, top + 20, 260, 379);
            var fill = Ui.Image(face, Ui.Hex("#141418"));
            fill.sprite = AlbumMaterials.SlipCard;
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            Line(face, 0, 110, 260, 40, "?????", TextRole.Heading, T.TextDim, TextAnchor.MiddleCenter);
            var plate = Ui.Image(Ui.Box(face, 113, 166, 34, 44), T.Brass);
            plate.sprite = AlbumMaterials.Escutcheon;
            if (AlbumMaterials.Foil(false) is Material brass) plate.material = brass;
            plate.raycastTarget = false;
            var hole = Ui.Image(Ui.Box(face, 123, 178, 14, 22), Ui.Hex("#0B0B0E"));
            hole.sprite = AlbumMaterials.Keyhole;
            hole.raycastTarget = false;
            Line(_panel, 300, top + 20, 460, 34, AlbumRoad.SealedWords(p.Sp!.RoadRank), TextRole.Subhead, T.TextMuted).name = "RoadSealedName";
        }

        /// <summary>A Gone pocket's panel: the ghost's words, no actions.</summary>
        private void RoadGonePanel(Pocket p, float top)
        {
            var T = UiTheme.Current;
            var face = Ui.Box(_panel, 20, top + 20, 260, 379);
            Ui.Image(face, T.Well).raycastTarget = false;
            Stitch(face, 260, 379, T.TextDim.WithAlpha(0.35f), 0);
            Lines(_panel, 300, top + 20, 460, 60, p.Sp!.Text, TextRole.Subhead, T.TextMuted);
        }

        // ---- The spine (UI 9.2's Road spine) ---------------------------------------------------------------------------

        private void RoadSpine(RectTransform spine, Spread s, SpreadPage page)
        {
            var T = UiTheme.Current;
            Ui.Image(spine, KitInk);
            // A 2 px dashed route along it.
            var route = Ui.Box(spine, 124, 57, 672, 2).gameObject.AddComponent<RawImage>();
            route.texture = AlbumMaterials.RouteDash;
            route.uvRect = new Rect(0, 0, 672 / 18f, 1);
            route.color = T.Text.WithAlpha(0.25f);
            route.raycastTarget = false;
            var plaque = Ui.Box(spine, 14, 10, 96, 40);
            Ui.Image(plaque, T.Text.WithAlpha(0.12f)).raycastTarget = false;
            Line(plaque, 2, 0, 92, 40, "RR", TextRole.Caption, T.Text, TextAnchor.MiddleCenter, strong: true);
            Line(spine, 124, 6, 460, 28, s.Title, TextRole.Body, T.Text);
            int n = page.Pockets.Count;
            var finished = FinishedWords(page);
            Line(spine, 124, 32, 460, 22, $"{CuratorName(s.Curator)} · {n} pockets" + (finished.Length > 0 ? $" · {finished}" : ""), TextRole.Caption, T.TextMuted);
            bool full = n > 0 && page.Filled >= n;
            Typography.Counter(Line(spine, 596, 6, 200, 24, full ? $"{n} of {n} ✓" : $"{page.Filled} of {n}", TextRole.Small, full ? T.Good : T.Text, TextAnchor.MiddleRight));
            var bar = Ui.Box(spine, 596, 38, 200, 8);
            Ui.Image(bar, T.Text.WithAlpha(0.15f)).raycastTarget = false;
            float frac = n == 0 ? 0 : (float)page.Filled / n;
            Ui.Image(Ui.Box(bar, 0, 0, 200 * Mathf.Clamp01(frac), 8), frac >= 1 ? T.Good : T.Meter).raycastTarget = false;
            if (finished.Length == 0) return;
            // Kit's ink on Kit's ink can't be read: the stamp in a lifted Kit ink.
            if (StampLanded(s) && _spLandFor != s.Id) InkStamp(spine, 808, 8, 84, 44, "COMPLETE", "", Color.Lerp(KitInk, Color.white, 0.55f), false, s.Id, out _, out _).name = "SpineStamp";
            else
            {
                var fresh = Ui.Box(spine, 825, 19, 50, 22);
                fresh.name = "Fresh";
                Ui.Image(fresh, AlbumLook.NewTag).raycastTarget = false;
                Typography.Strong(Line(fresh, 0, 0, 50, 22, "NEW", TextRole.Caption, T.Text, TextAnchor.MiddleCenter));
            }
        }

        // ---- The route on the page stock (ART 6: 3 px, T.TextDim 0.25, dashes 10 / 8) -----------------------------------

        private RectTransform? _roadRouteL, _roadRouteR;

        private void BindRoadRoute()
        {
            bool show = IsRoadSpread(_openSpread) && _spreadView.Pockets.Count == 12;
            if (!show) { HideRoadRoute(); return; }
            if (_roadRouteL == null)
            {
                _roadRouteL = Ui.Box(_spL!, 0, 0, 502, 702);
                _roadRouteL.name = "RoadRoute";
                _roadRouteR = Ui.Box(_spR!, 0, 0, 502, 702);
                _roadRouteR.name = "RoadRoute";
                var places = SpreadSlotPlaces(11);
                // Centres in the left page's coordinates (the right page starts 522 px further on).
                var centres = places.Select(p => new Vector2(p.at.x + (p.left ? 0 : 522) + SleeveSize.x / 2, p.at.y + SleeveSize.y / 2)).ToList();
                for (int i = 0; i + 1 < centres.Count; i++)
                {
                    var a = centres[i];
                    var b = centres[i + 1];
                    var d = (b - a).normalized;
                    float exit = Mathf.Min(Mathf.Abs(d.x) < 1e-4f ? float.MaxValue : SleeveSize.x / 2 / Mathf.Abs(d.x), Mathf.Abs(d.y) < 1e-4f ? float.MaxValue : SleeveSize.y / 2 / Mathf.Abs(d.y)) + 4;
                    a += d * exit;
                    b -= d * exit;
                    // Split where it crosses the gutter: each page draws its own part.
                    if (a.x < 502 && b.x > 522)
                    {
                        float ta = (502 - a.x) / (b.x - a.x), tb = (522 - a.x) / (b.x - a.x);
                        Dash(_roadRouteL, a, Vector2.Lerp(a, b, ta));
                        Dash(_roadRouteR, Vector2.Lerp(a, b, tb) - new Vector2(522, 0), b - new Vector2(522, 0));
                    }
                    else if (b.x <= 502) Dash(_roadRouteL, a, b);
                    else Dash(_roadRouteR, a - new Vector2(522, 0), b - new Vector2(522, 0));
                }
            }
            _roadRouteL.gameObject.SetActive(true);
            _roadRouteR!.gameObject.SetActive(true);
            _roadRouteL.SetAsFirstSibling();
            _roadRouteR.SetAsFirstSibling();
        }

        /// <summary>One dashed segment from <paramref name="a"/> to <paramref name="b"/> (page coordinates, y down).</summary>
        private static void Dash(RectTransform parent, Vector2 a, Vector2 b)
        {
            float len = Vector2.Distance(a, b);
            if (len < 2) return;
            var rt = Ui.Box(parent, 0, 0, len, 3);
            rt.name = "RouteDash";
            rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(a.x, -a.y);
            rt.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = AlbumMaterials.RouteDash;
            img.uvRect = new Rect(0, 0, len / 18f, 1);
            img.color = UiTheme.Current.TextDim.WithAlpha(0.25f);
            img.raycastTarget = false;
        }

        private void HideRoadRoute()
        {
            if (_roadRouteL != null) _roadRouteL.gameObject.SetActive(false);
            if (_roadRouteR != null) _roadRouteR.gameObject.SetActive(false);
        }

        // ---- The reveal (ART 6, UI 9.6 R3) -------------------------------------------------------------------------------

        /// <summary>The ranks revealing now, each with its delay (0.3 s apart); empty: none.</summary>
        private readonly Dictionary<int, float> _roadDelay = new Dictionary<int, float>();
        /// <summary>Ranks whose `prize_glint` has played in this reveal.</summary>
        private readonly HashSet<int> _roadGlinted = new HashSet<int>();
        private float _roadT0 = -1;
        private int _roadFrame = -10;
        private bool RoadRevealing => _roadDelay.Count > 0;
        /// <summary>A reveal is being started (its marks and save): no second start from inside it.</summary>
        private bool _roadStarting;

        /// <summary>For checks: drive the reveal's clock (seconds since its first frame) instead of the real time; null: real time.</summary>
        public static float? DebugRoadAt;

        /// <summary>The slip still covers this rank: its reveal is running (before 0.5 s) or hasn't started (no reveal key yet).</summary>
        private bool RoadSlipUp(int rank) => _roadDelay.ContainsKey(rank) ? SlipTime(rank) < 0.5f : _state.Profile != null && !Profile.Seen.Contains(AlbumRoad.RevealKey(rank));

        /// <summary>A rank's time into its own reveal (below 0: waiting its turn, or no reveal running).</summary>
        private float SlipTime(int rank)
        {
            if (!_roadDelay.TryGetValue(rank, out var delay)) return -1;
            float t = DebugRoadAt ?? (_roadT0 < 0 ? 0 : Time.unscaledTime - _roadT0);
            return t - delay;
        }

        /// <summary>
        /// A filled Road pocket whose reveal hasn't started (no reveal key, not revealing): it still reads as sealed everywhere but
        /// under its slip (the panel, the grid, the note card's list, the card keys).
        /// </summary>
        private bool RoadUnrevealed(SpreadPocket? sp) => sp != null && sp.RoadRank >= 0 && sp.Copy != null && !_roadDelay.ContainsKey(sp.RoadRank)
            && _state.Profile != null && !Profile.Seen.Contains(AlbumRoad.RevealKey(sp.RoadRank));
        private bool RoadUnrevealed(Pocket? p) => p != null && p.Kind == PocketKind.Card && RoadUnrevealed(p.Sp);

        /// <summary>A grid tile for a Road pocket that still reads as sealed: its sealed words, no face.</summary>
        private void BindRoadSealedTile(GridTile g, Pocket p)
        {
            var T = UiTheme.Current;
            g.Fill.color = T.Well;
            g.Name.text = $"<color={T.TextDimHex}>{AlbumRoad.SealedWords(p.Sp!.RoadRank)}</color>";
            FitLines(g.Name);
            g.Rarity.text = $"<color={T.TextDimHex}>?</color>";
            g.Key.text = $"<color={T.TextDimHex}>Sealed</color>";
        }

        /// <summary>A Road pocket waiting for or in its reveal (the arrival sweep leaves it alone).</summary>
        private bool RoadPending(Pocket? p) => p?.Sp != null && p.Sp.RoadRank >= 0 && p.Kind == PocketKind.Card && RoadSlipUp(p.Sp.RoadRank);

        /// <summary>
        /// The Road page on show with copies not revealed yet: each one's reveal starts now (marked and saved first). The first
        /// ever: Kit's tip. Reduced motion: drawn revealed at once, the calm luster and the sound.
        /// </summary>
        private void MaybeRevealRoad()
        {
            if (RoadRevealing || _state.Profile == null || !IsOpen || _closing || !SpreadPagesShown || !IsRoadSpread(_openSpread)) return;
            if (FindOpen || Buying || _roadStarting) return;
            // Only the ranks drawn on the pages now (a filter or the grid may hide one: it waits, unmarked, for a later showing);
            // a rank joins the reveal only when MarkRevealed records it, so a disagreement can never restart or recurse.
            var shown = new HashSet<int>(RoadViews().Select(x => x.rank));
            var ranks = AlbumRoad.ToReveal(Profile).Where(shown.Contains).ToList();
            if (ranks.Count == 0) return;
            _roadStarting = true;
            int n = 0;
            foreach (var rank in ranks)
                if (AlbumRoad.MarkRevealed(Profile, rank)) _roadDelay[rank] = 0.3f * n++;
            if (n == 0) { _roadStarting = false; return; }
            ranks = _roadDelay.Keys.OrderBy(r => r).ToList();
            bool tip = Profile.Seen.Add(AlbumRoad.FirstTip);
            _state.SaveProgress();
            _roadGlinted.Clear();
            _roadT0 = -1;
            _roadFrame = Time.frameCount;
            DebugRoadReveals++;
            DebugRoadRevealed.AddRange(ranks);
            if (tip)
            {
                if (_statusLine.Length == 0) Say("Kit", AlbumRoad.FirstTipLine);
                else Enqueue("Kit", AlbumRoad.FirstTipLine);
            }
            if (FxSettings.ReducedMotion)
            {
                // No frame between sealed and revealed: the slips go now, a calm luster on each face, one sound.
                Sounds.Play("prize_glint");
                foreach (var v in RoadViews())
                {
                    if (!_roadDelay.ContainsKey(v.rank)) continue;
                    if (v.view.Road != null) PoseSlip(v.view.Road, 1);
                    Luster(v.view, v.rank, calm: true);
                }
                _roadStarting = false;
                EndRoadReveal();
                return;
            }
            _roadStarting = false;
            PoseRoad();
        }

        /// <summary>The shown Road pockets (pages mode) and their ranks.</summary>
        private IEnumerable<(PocketView view, int rank, Pocket pocket)> RoadViews()
        {
            foreach (var v in _spLeftViews.Concat(_spRightViews))
            {
                if (v.Index <= 0 || v.Index >= _spreadView.Pockets.Count || !v.Root.gameObject.activeInHierarchy) continue;
                var p = _spreadView.Pockets[v.Index];
                if (p.Sp != null && p.Sp.RoadRank >= 0) yield return (v, p.Sp.RoadRank, p);
            }
        }

        /// <summary>Each frame the Album is open: the reveal's poses; any input (after its first frame) jumps to its end.</summary>
        /// <returns>True when an input ended the reveal this frame (that input then does nothing else).</returns>
        private bool AnimateRoad()
        {
            if (!RoadRevealing) return false;
            if (_roadFrame < Time.frameCount && AnyInputThisFrame()) { FinishRoadReveal(byInput: true); return true; }
            if (_roadT0 < 0) { if (Time.frameCount <= _roadFrame) return false; _roadT0 = Time.unscaledTime; }
            PoseRoad();
            return false;
        }

        private void PoseRoad()
        {
            if (!SpreadPagesShown || !IsRoadSpread(_openSpread)) return;
            bool done = true;
            foreach (var (v, rank, p) in RoadViews())
            {
                if (!_roadDelay.ContainsKey(rank) || v.Road == null) continue;
                float t = SlipTime(rank);
                PoseSlip(v.Road, t);
                if (t >= 0.5f && _roadGlinted.Add(rank))
                {
                    Sounds.Play("prize_glint");
                    Luster(v, rank, calm: false);
                }
                if (t < 0.5f) done = false;
            }
            if (done && _roadDelay.Keys.All(r => SlipTime(r) >= 0.5f)) EndRoadReveal();
        }

        /// <summary>The face's slow sweep (prize kind 0, 0.9 s, the rarity's colour) or, under reduced motion, the calm luster (0.6 s).</summary>
        private void Luster(PocketView v, int rank, bool calm)
        {
            var copy = AlbumRoad.CopyOf(Profile, rank);
            if (copy == null || CardFoil.Mode == CardFoil.Display.Off || DebugNoSweep) return;
            CardFoil.Prizes[v.Key] = new CardFoil.PrizeRun
            {
                Start = Time.unscaledTime, Duration = calm ? 0.6f : 0.9f, Kind = calm ? CardFoil.PrizeKind.Glint : CardFoil.PrizeKind.Full, Calm = calm,
                Color = CardFoil.PrizeColor(copy.Rarity),
            };
            DebugRoadLusters++;
        }

        /// <summary>Any input: every slip gone at once (sweeps dropped); one `prize_glint` if a pocket's hadn't played yet.</summary>
        private void FinishRoadReveal(bool byInput)
        {
            if (!RoadRevealing) return;
            if (_roadDelay.Keys.Any(r => !_roadGlinted.Contains(r))) Sounds.Play("prize_glint");
            foreach (var (v, rank, _) in RoadViews())
            {
                if (!_roadDelay.ContainsKey(rank)) continue;
                if (v.Road != null) PoseSlip(v.Road, 1);
                CardFoil.Prizes.Remove(v.Key);
            }
            if (byInput)
            {
                _finishedFrame = Time.frameCount; // the input acts, but keeps Kit's line
                DebugRoadFinishedByInput++;
            }
            EndRoadReveal();
        }

        /// <summary>The reveal's end: the slips gone; a finished stamp waiting lands now (never during a reveal).</summary>
        private void EndRoadReveal()
        {
            _roadDelay.Clear();
            _roadT0 = -1;
            DebugRoadEnded = Time.unscaledTime;
            LandAfterModal();
        }

        /// <summary>The Album closes (or the pages hide) mid-reveal: it was saved at its start, so it simply ends, unplayed.</summary>
        private void DropRoadReveal()
        {
            if (!RoadRevealing) return;
            foreach (var (v, rank, _) in RoadViews())
                if (_roadDelay.ContainsKey(rank) && v.Road != null) PoseSlip(v.Road, 1);
            _roadDelay.Clear();
            _roadT0 = -1;
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------

        public int DebugRoadReveals { get; private set; }
        public List<int> DebugRoadRevealed { get; } = new List<int>();
        public int DebugRoadLusters { get; private set; }
        public int DebugRoadFinishedByInput { get; private set; }
        public float DebugRoadEnded { get; private set; } = -1;
        public bool DebugRoadRevealing => RoadRevealing;
        /// <summary>For checks: the Road pockets drawn (rank, kind, their words without markup, a face shown, the slip covering it).</summary>
        public List<(int rank, string kind, string words, bool face, bool slip)> DebugRoadPockets => RoadViews().OrderBy(x => x.rank).Select(x =>
        {
            var words = string.Join(" | ", x.view.Root.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && t.text.Length > 0)
                .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(t => t.Length > 0));
            bool face = x.view.Card.gameObject.activeInHierarchy && x.view.Card.texture != null;
            bool slip = x.view.Road != null && x.view.Road.Slip.gameObject.activeInHierarchy && x.view.Road.SlipGroup.alpha > 0.5f;
            return (x.rank, x.pocket.Kind.ToString(), words, face, slip);
        }).ToList();
        /// <summary>For checks: a pocket's slip as posed (shown, its alpha, its lift in px, the keyhole's turn in degrees, the lock's alpha).</summary>
        public (bool shown, float alpha, float lift, float turn, float lockAlpha) DebugRoadSlip(int rank)
        {
            var v = RoadViews().FirstOrDefault(x => x.rank == rank).view;
            var r = v?.Road;
            if (r == null || !r.Slip.gameObject.activeInHierarchy) return (false, 0, 0, 0, 0);
            return (true, r.SlipGroup.alpha, r.Slip.anchoredPosition.y + 5, Mathf.Abs(Mathf.DeltaAngle(0, r.Keyhole.localEulerAngles.z)), r.LockGroup.alpha);
        }
        /// <summary>For checks: the route's dashes on show.</summary>
        public int DebugRoadRoute => new[] { _roadRouteL, _roadRouteR }.Where(r => r != null && r.gameObject.activeInHierarchy).Sum(r => r!.childCount);
        /// <summary>For checks: whether a pocket object of the spread pages has its slip built (the element budget: only Road pockets).</summary>
        public int DebugRoadSlipsShown => _pool.Concat(_spLeftViews).Concat(_spRightViews).Count(v => v.Road != null && v.Road.Slip.gameObject.activeInHierarchy);
        /// <summary>For checks: the shown grid tiles' words (index, name line without markup, a face shown).</summary>
        public List<(int index, string name, bool face)> DebugGridTiles => (_tiles ?? Array.Empty<GridTile>()).Where(t => t.Root.gameObject.activeInHierarchy)
            .Select(t => (t.Index, System.Text.RegularExpressions.Regex.Replace(t.Name.text, "<.*?>", ""), t.Card.gameObject.activeInHierarchy)).ToList();
        public void DebugToggleGrid() => ToggleLayout();
        public int DebugRoadSlipsBuilt => _pool.Concat(_spLeftViews).Concat(_spRightViews).Count(v => v.Road != null);
    }
}
