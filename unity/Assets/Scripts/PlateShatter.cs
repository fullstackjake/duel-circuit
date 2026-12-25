using System;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// One plate's broken-glass layers (JAK-23, docs/dev/FINAL-BLOW-SPEC-2026-12-25.md, sections 3 and 4): built once,
    /// shown and hidden, never rebuilt per hit.
    /// <list type="bullet">
    /// <item><c>GlassChipsBack</c> (the plate's first child): its own canvas and a plate-sized RectMask2D, holding the chips
    /// whose depth is behind the plate.</item>
    /// <item><c>ShatterLight</c> (right after LowGlow, under the glass): its own canvas and a plate-sized RectMask2D, holding
    /// the soft hot light (<c>Light</c>) and the seam flare (<c>SeamHalo</c>, <c>SeamStar</c>), which fracture.js draws
    /// before the cracks.</item>
    /// <item><c>Glass</c>: Broken-glass.png over the whole plate. The reveal material while shattering (cracks outward from
    /// the impact by distance), the plain UI material when still. Its <c>Fallback</c> child holds the old crack strokes,
    /// shown instead when the texture is missing.</item>
    /// <item><c>ShatterClip</c>: its own canvas and a plate-sized RectMask2D, holding <c>Shock</c> (the impact's heat, the ring,
    /// the hot glow and its star flares), the front <c>GlassChips</c> and <c>GlassDust</c> (the sparks).</item>
    /// </list>
    /// Times are design seconds from contact (fracture.js), multiplied by the scale given to <see cref="Begin"/>. Nothing
    /// here allocates per frame: the chips' meshes rebuild only when their time changes.
    /// </summary>
    internal sealed class PlateShatter
    {
        internal readonly struct Colours
        {
            public readonly Color Hot, Light, Lens, Deep, Edge;
            public Colours(Color hot, Color light, Color lens, Color deep, Color edge) { Hot = hot; Light = light; Lens = lens; Deep = deep; Edge = edge; }
        }

        private static readonly Vector2 PlateSize = new Vector2(400, 400);
        private static readonly int RevealT = Shader.PropertyToID("_T"), RevealLens = Shader.PropertyToID("_Lens"), RevealCalm = Shader.PropertyToID("_Calm");
        private static readonly Color StarColour = Ui.Hex("#FFF3B2"), Amber = Ui.Hex("#FFCC86");
        private const float StarBold = 166, StarGentle = 48, LightFlare = 66, SeamFlare = 43;

        private readonly int _seat;
        private readonly Colours _colours;
        private GameObject? _back, _under, _clip;
        private RawImage? _glass;
        private Transform? _fallback;
        private Material? _reveal;
        private GlassChips? _chipsBack, _chipsFront, _dust;
        private RectTransform? _shock;
        private RawImage? _light, _core, _hot, _amber, _starHalo, _lightHalo, _seamHalo;
        private RectTransform? _star, _lightStar, _seamStar, _seamHaloRect;
        private UiPolygon[] _starParts = Array.Empty<UiPolygon>(), _lightParts = Array.Empty<UiPolygon>(), _seamParts = Array.Empty<UiPolygon>();
        private ShockRing? _ring;

        private bool _begun, _running, _gentle;
        private float _scale = 1, _start;

        internal PlateShatter(int seat, Colours colours) { _seat = seat; _colours = colours; }

        internal bool TransientActive => _back != null && _back.activeSelf || _under != null && _under.activeSelf || _clip != null && _clip.activeSelf;
        internal RawImage Glass => _glass!;
        internal Transform? Fallback => _fallback;
        /// <summary>Chips drawn now, behind and in front of the plate (0 when the transient is off).</summary>
        internal int LiveChips => _running ? (_chipsBack != null ? _chipsBack.Live : 0) + (_chipsFront != null ? _chipsFront.Live : 0) : 0;
        /// <summary>Sparks drawn now (0 in Gentle and when the transient is off).</summary>
        internal int LiveSparks => _running && _dust != null && _dust.isActiveAndEnabled ? _dust.Live : 0;

        /// <summary>GlassChipsBack, as the plate's first child (behind FrameRear).</summary>
        internal void BuildBack(RectTransform plate)
        {
            var back = Ui.Placed("GlassChipsBack", plate, Vector2.zero, PlateSize);
            back.SetAsFirstSibling();
            OwnCanvas(back.gameObject);
            back.gameObject.AddComponent<RectMask2D>();
            _chipsBack = Chips("GlassChips", back, GlassChips.Layer.Back, null);
            _back = back.gameObject;
            _back.SetActive(false);
        }

        /// <summary>Glass (with its Fallback: <paramref name="fallback"/> builds the old crack strokes under it) and ShatterClip.</summary>
        internal void BuildFront(RectTransform plate, Texture? glass, Action<RectTransform> fallback)
        {
            // 9. Under the cracks (fracture.js drawDuelist draws them before paneCracks): the soft hot light and the seam flare.
            // Its own canvas (it changes every frame) and a plate-sized clip: the 161 light reaches x 449, past the plate's 400.
            var under = Ui.Placed("ShatterLight", plate, Vector2.zero, PlateSize);
            OwnCanvas(under.gameObject);
            under.gameObject.AddComponent<RectMask2D>();
            BuildUnder(under);
            _under = under.gameObject;
            _under.SetActive(false);

            // 9a. The glass: the whole texture on the whole plate, never mirrored, taking no pointer.
            var rt = Ui.Placed("Glass", plate, Vector2.zero, PlateSize);
            _glass = rt.gameObject.AddComponent<RawImage>();
            _glass.raycastTarget = BoardView.BuildMutant == "fbraycast";   // a check's mutant: the glass catches the pointer
            _glass.uvRect = new Rect(0, 0, 1, 1);
            var fb = Ui.Placed("Fallback", rt, Vector2.zero, PlateSize);
            fallback(fb);
            _fallback = fb;
            var shader = Resources.Load<Shader>("UiGlassReveal");
            if (shader != null && shader.isSupported)
            {
                _reveal = new Material(shader) { name = $"UI glass reveal {_seat}" };
                _reveal.SetColor(RevealLens, _colours.Lens);
                _reveal.SetFloat(RevealCalm, 0);
                _reveal.SetFloat(RevealT, 10);
            }
            else Debug.LogWarning("UiGlassReveal shader is missing or unsupported; the final blow's glass shows whole at contact.");
            SetTexture(glass);
            rt.gameObject.SetActive(false);

            // 9b. The transient's clip: everything that moves stays on the plate.
            var clip = Ui.Placed("ShatterClip", plate, Vector2.zero, PlateSize);
            OwnCanvas(clip.gameObject);
            // (`fbnoclip`: a check's build-time mutant leaves its clip off, so chips and sparks leave the plate.)
            if (BoardView.BuildMutant != "fbnoclip") clip.gameObject.AddComponent<RectMask2D>();
            _clip = clip.gameObject;
            BuildShock(clip);
            _chipsFront = Chips("GlassChips", clip, GlassChips.Layer.Front, null);
            _dust = Chips("GlassDust", clip, GlassChips.Layer.Sparks, UiGlow.Material);
            _clip.SetActive(false);
        }

        /// <summary>
        /// The glass's texture (null: the fallback strokes instead, never a white quad), as ApplyFrame does for the frames.
        /// BuildFront calls it once; BoardView may set Glass.texture, Glass.enabled and Fallback itself instead. Begin, ShowStill
        /// and Hide never touch Glass.enabled or Fallback.
        /// </summary>
        internal void SetTexture(Texture? glass)
        {
            if (_glass == null) return;
            _glass.texture = glass!;
            _glass.enabled = glass != null;
            if (_fallback != null) _fallback.gameObject.SetActive(glass == null);
            if (glass == null) _glass.material = null!;
            else if (_running && _reveal != null) _glass.material = _reveal;
        }

        /// <summary>Starts the transient at <paramref name="now"/> (unscaled seconds). Reduced is never passed (A goes to Still).</summary>
        internal void Begin(DefeatLook look, float scale, float now)
        {
            if (_glass == null) return;
            // Reduced, if ever passed, plays Bold. (`fbgentlebold` is BoardView's: it passes Bold for Gentle.)
            _gentle = look == DefeatLook.Gentle;
            _scale = Mathf.Max(0.01f, scale);
            _start = now;
            _begun = _running = true;

            _glass.gameObject.SetActive(true);
            if (_glass.texture != null && _reveal != null) _glass.material = _reveal;
            if (_back != null) _back.SetActive(true);
            if (_under != null) _under.SetActive(true);
            if (_clip != null) _clip.SetActive(true);
            if (_chipsBack != null) _chipsBack.Gentle = _gentle;
            if (_chipsFront != null) _chipsFront.Gentle = _gentle;
            if (_dust != null) { _dust.Gentle = _gentle; _dust.gameObject.SetActive(!_gentle); }
            if (_ring != null) _ring.Gentle = _gentle;
            float star = _gentle ? StarGentle : StarBold;
            if (_star != null) _star.localScale = Vector3.one * (star / StarBold);
            if (_starHalo != null) _starHalo.rectTransform.sizeDelta = Vector2.one * (2 * 0.47f * star);
            Apply(0);
        }

        /// <summary>Advances to <paramref name="now"/>. Returns false once the transient is over (A then calls ShowStill).</summary>
        internal bool Step(float now)
        {
            if (!_running) return false;
            float t = Elapsed(now);
            if (t >= FinalBlowTiming.End) { _running = false; return false; }
            Apply(t);
            return true;
        }

        /// <summary>Design seconds since Begin (-1 before the first Begin).</summary>
        internal float Elapsed(float now) => _begun ? (now - _start) / _scale : -1;

        /// <summary>Glass whole, plain material; transient layers inactive.</summary>
        internal void ShowStill()
        {
            _running = false;
            if (_glass != null)
            {
                _glass.material = null!;
                _glass.gameObject.SetActive(true);
            }
            SetTransient(false);
        }

        /// <summary>Everything off.</summary>
        internal void Hide()
        {
            _running = false;
            if (_glass != null)
            {
                _glass.material = null!;
                _glass.gameObject.SetActive(false);
            }
            SetTransient(false);
        }

        // Checks

        /// <summary>Puts the transient at <paramref name="designSeconds"/> from contact (Begin must have run; it starts it again if over).</summary>
        internal void DebugSetElapsed(float designSeconds, float now)
        {
            if (!_begun || _glass == null) return;
            _start = now - designSeconds * _scale;
            if (!_running)
            {
                _running = true;
                _glass.gameObject.SetActive(true);
                if (_glass.texture != null && _reveal != null) _glass.material = _reveal;
                if (_back != null) _back.SetActive(true);
                if (_under != null) _under.SetActive(true);
                if (_clip != null) _clip.SetActive(true);
            }
            Apply(Mathf.Max(0, designSeconds));
        }

        /// <summary>FNV-1a of the live chips' vertex positions (rounded to 0.01, plate units) this frame; 0 when none.</summary>
        internal int DebugChipHash()
        {
            if (!_running) return 0;
            uint h = 2166136261u;
            _chipsBack?.Hash(ref h);
            _chipsFront?.Hash(ref h);
            return h == 2166136261u ? 0 : unchecked((int)h);
        }

        private void SetTransient(bool on)
        {
            if (_back != null && _back.activeSelf != on) _back.SetActive(on);
            if (_under != null && _under.activeSelf != on) _under.SetActive(on);
            if (_clip != null && _clip.activeSelf != on) _clip.SetActive(on);
        }

        /// <summary>Every moving layer at design second <paramref name="t"/> (fracture.js drawDuelist, shock, fragments).</summary>
        private void Apply(float t)
        {
            if (_reveal != null) _reveal.SetFloat(RevealT, t);

            // The soft hot light under the cracks (drawDuelist): 161 at 0.24, gone by 0.51, drawn while t < 0.7.
            float lit = t > 0 && t < 0.7f ? FinalBlowTiming.LightAlpha * (1 - FinalBlowTiming.Ramp(0.06f, FinalBlowTiming.LightEnd, t)) : 0;
            Alpha(_light, _colours.Hot, lit);
            // The impact's own heat (paneCracks): 45 at 0.55, cooling to 1.28.
            Alpha(_core, _colours.Hot, 0.55f * (1 - FinalBlowTiming.Ramp(0.33f, FinalBlowTiming.HeatEnd, t)));

            // The seam flare: from (345, 228) to (19, 199) between 0.05 and 0.66, shown while t < 0.7.
            bool seam = t > 0 && t < 0.7f;
            if (seam)
            {
                float f = FinalBlowTiming.Ramp(FinalBlowTiming.SeamFlareStart, FinalBlowTiming.SeamFlareEnd, t);
                var at = P(345 - f * 326, 228 - f * 29);
                if (_seamHaloRect != null) _seamHaloRect.anchoredPosition = at;
                if (_seamStar != null) _seamStar.anchoredPosition = at;
            }
            Alpha(_seamHalo, _colours.Light, seam ? 0.6f : 0);
            Parts(_seamParts, seam ? 1 : 0);

            // The shock (fracture.js shock()): the ring grows and fades by 0.57; the hot glow and its flares fade by 0.50.
            bool shock = t >= 0 && t <= 0.68f;
            float e = Ease(t / FinalBlowTiming.ShockEnd);
            if (_ring != null)
            {
                _ring.Radius = 14 + e * (_gentle ? 118 : 243);
                float ringAlpha = shock ? (1 - e) * 0.83f * (_gentle ? 0.36f : 1) : 0;
                _ring.color = new Color(1, 1, 1, ringAlpha);
            }
            float hot = shock ? (1 - FinalBlowTiming.Ramp(0.02f, FinalBlowTiming.FlareEnd, t)) * (_gentle ? FinalBlowTiming.GentleHotAlpha : FinalBlowTiming.HotAlpha) : 0;
            Alpha(_hot, _colours.Hot, hot);
            Alpha(_amber, Amber, hot);
            Alpha(_starHalo, StarColour, 0.6f * hot);
            Alpha(_lightHalo, _colours.Light, 0.6f * hot);
            Parts(_starParts, hot);
            Parts(_lightParts, hot);
            if (_ring != null) { _ring.DebugStarRadius = _gentle ? StarGentle : StarBold; _ring.DebugHotAlpha = hot; }

            if (_chipsBack != null) _chipsBack.T = t;
            if (_chipsFront != null) _chipsFront.T = t;
            if (_dust != null) _dust.T = t;
        }

        /// <summary>fracture.js ease(), taken as an ease-out cubic of t clamped to 0..1 (its definition is outside fracture.js).</summary>
        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1 - t;
            return 1 - u * u * u;
        }

        private static void Alpha(Graphic? g, Color c, float a)
        {
            if (g == null) return;
            g.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
        }

        /// <summary>A flare's star (its streak, cross and core) at <paramref name="k"/> of their own alphas.</summary>
        private static void Parts(UiPolygon[] parts, float k)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                // Streak and cross #FFF9F0 at 0.67, the core white (JAK-163's Flare, plate.js flare()).
                var c = i < 2 ? new Color(1f, 0.976f, 0.941f, 0.67f * k) : new Color(1, 1, 1, k);
                parts[i].color = c;
            }
        }

        /// <summary>A plate point (top-left, y down) as the plate's own (centre origin, y up).</summary>
        private static Vector2 P(float x, float y) => new Vector2(x - 200, 200 - y);

        private static void OwnCanvas(GameObject layer)
        {
            var canvas = layer.AddComponent<Canvas>();
            canvas.overrideSorting = false;
        }

        private GlassChips Chips(string name, RectTransform parent, GlassChips.Layer which, Material? material)
        {
            var rt = Ui.Placed(name, parent, Vector2.zero, PlateSize);
            var g = rt.gameObject.AddComponent<GlassChips>();
            g.Which = which;
            g.Colours = _colours;
            g.raycastTarget = false;
            if (material != null) g.material = material;
            return g;
        }

        private static RawImage Glow(string name, RectTransform parent, Vector2 at, float radius, Material? material)
        {
            var img = Ui.Placed(name, parent, at, Vector2.one * (2 * radius)).gameObject.AddComponent<RawImage>();
            img.texture = BoardFx.Textures.Glow;
            img.raycastTarget = false;
            img.color = new Color(1, 1, 1, 0);
            if (material != null) img.material = material;
            return img;
        }

        /// <summary>
        /// A flare's star (plate.js flare(), as JAK-163's BoardView.Flare): a 2 r streak 3 high, a cross of 0.29 r spikes 4 wide
        /// and a white core 0.86 r long, tilted by <paramref name="canvasTilt"/> radians (the design's, y down). Its halo is
        /// built apart (drawn with the other glows, so the layer batches).
        /// </summary>
        private static RectTransform Star(string name, RectTransform parent, Vector2 at, float r, float canvasTilt, Material? glow, out UiPolygon[] parts)
        {
            var root = Ui.Placed(name, parent, at, Vector2.one * (2 * r));
            root.localRotation = Quaternion.Euler(0, 0, -canvasTilt * Mathf.Rad2Deg);
            parts = new UiPolygon[3];
            parts[0] = Poly("Streak", root, new[] { new Vector2(-r, 0), new Vector2(0, 1.5f), new Vector2(r, 0), new Vector2(0, -1.5f) }, r, glow);
            parts[1] = Poly("Cross", root, new[] { new Vector2(0, 0.29f * r), new Vector2(2, 0), new Vector2(0, -0.29f * r), new Vector2(-2, 0) }, r, glow);
            parts[2] = Poly("Core", root, new[] { new Vector2(-0.43f * r, 0), new Vector2(0, 1.5f), new Vector2(0.43f * r, 0), new Vector2(0, -1.5f) }, r, glow);
            return root;
        }

        private static UiPolygon Poly(string name, RectTransform parent, Vector2[] points, float r, Material? material)
        {
            var poly = Ui.Placed(name, parent, Vector2.zero, Vector2.one * (2 * r)).gameObject.AddComponent<UiPolygon>();
            poly.SetPoints(points);
            poly.color = new Color(1, 1, 1, 0);
            poly.raycastTarget = false;
            if (material != null) poly.material = material;
            return poly;
        }

        /// <summary>
        /// Shock, back to front: the impact's heat (normal blend), then the additive glows (the hot glow 100 and 53, the flares'
        /// halos), then the additive ring and stars: grouped by material and texture to batch.
        /// </summary>
        private void BuildShock(RectTransform clip)
        {
            var shock = Ui.Placed("Shock", clip, Vector2.zero, PlateSize);
            _shock = shock;
            var add = UiGlow.Material;
            var impact = P(FinalBlowTiming.Impact.x, FinalBlowTiming.Impact.y);
            _core = Glow("Heat", shock, impact, 45, null);
            _hot = Glow("Hot", shock, impact, 100, add);
            _amber = Glow("Amber", shock, impact, 53, add);
            _starHalo = Glow("StarHalo", shock, impact, 0.47f * StarBold, add);
            _lightHalo = Glow("FlareHalo", shock, impact, 0.47f * LightFlare, add);

            var ringRt = Ui.Placed("Ring", shock, Vector2.zero, PlateSize);
            _ring = ringRt.gameObject.AddComponent<ShockRing>();
            _ring.Colours = _colours;
            _ring.raycastTarget = false;
            _ring.color = new Color(1, 1, 1, 0);
            if (add != null) _ring.material = add;

            _star = Star("Star", shock, impact, StarBold, -0.5f, add, out _starParts);
            _lightStar = Star("FlareStar", shock, impact, LightFlare, 0.95f, add, out _lightParts);
        }

        /// <summary>
        /// ShatterLight, back to front: the soft hot light (normal blend), the seam flare's halo, then its star (both additive).
        /// fracture.js draws them before paneCracks, so they sit under the glass.
        /// </summary>
        private void BuildUnder(RectTransform under)
        {
            var add = UiGlow.Material;
            var impact = P(FinalBlowTiming.Impact.x, FinalBlowTiming.Impact.y);
            var seamStart = P(345, 228);
            _light = Glow("Light", under, impact, FinalBlowTiming.LightRadius, null);
            _seamHalo = Glow("SeamHalo", under, seamStart, 0.47f * SeamFlare, add);
            _seamHaloRect = _seamHalo.rectTransform;
            // The seam flare's tilt: fracture.js's 0.086 rad, along the seam (its fifth argument is flare()'s tilt).
            _seamStar = Star("SeamStar", under, seamStart, SeamFlare, 0.086f, add, out _seamParts);
        }
    }

    /// <summary>
    /// fracture.js shock()'s ring, one mesh: about the impact, turned -0.49 rad and squashed to 0.84 high, a lens ring 2 wide at
    /// <see cref="Radius"/>, two hot rings 6 wide at 4 and 8 inside it, and two light arcs (1.22 r from 0.55 to 2.91 rad,
    /// 1.12 r from 3.5 to 5.98). The graphic's colour alpha fades it all. Rebuilt only when the radius or the colour changes.
    /// </summary>
    internal sealed class ShockRing : MaskableGraphic
    {
        internal PlateShatter.Colours Colours;
        internal bool Gentle;
        /// <summary>For checks: the star flare's radius (Bold 166, Gentle 48) and the hot glow's alpha now (Bold 0.89, Gentle 0.22 at most).</summary>
        internal float DebugStarRadius, DebugHotAlpha;
        private float _radius = 14;
        internal float Radius
        {
            get => _radius;
            set { if (value == _radius) return; _radius = value; SetVerticesDirty(); }
        }

        private const float Turn = -0.49f, Squash = 0.84f, X = 288, Y = 176;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float a = color.a;
            if (a <= 0.002f) return;
            float r = _radius;
            const float Tau = Mathf.PI * 2;
            Arc(vh, r, 0, Tau, 2, Colours.Lens, a);
            Arc(vh, r - 4, 0, Tau, 6, Colours.Hot, a);
            Arc(vh, r - 8, 0, Tau, 6, Colours.Hot, a);
            Arc(vh, r * 1.22f, 0.55f, 2.91f, 1.5f, Colours.Light, a);
            Arc(vh, r * 1.12f, 3.5f, 5.98f, 2, Colours.Light, a);
        }

        /// <summary>A stroked arc of the squashed, turned ellipse (canvas angles, y down), as a strip.</summary>
        private static void Arc(VertexHelper vh, float r, float from, float to, float width, Color c, float alpha)
        {
            if (r <= 0) return;
            var col = (Color32)new Color(c.r, c.g, c.b, c.a * alpha);
            int steps = Mathf.Max(8, Mathf.CeilToInt(64 * (to - from) / (Mathf.PI * 2)));
            float inner = Mathf.Max(0, r - width / 2), outer = r + width / 2;
            float ct = Mathf.Cos(Turn), st = Mathf.Sin(Turn);
            int start = vh.currentVertCount;
            for (int i = 0; i <= steps; i++)
            {
                float th = from + (to - from) * i / steps;
                float cs = Mathf.Cos(th), sn = Mathf.Sin(th) * Squash;
                vh.AddVert(Point(inner * cs, inner * sn, ct, st), col, Vector4.zero);
                vh.AddVert(Point(outer * cs, outer * sn, ct, st), col, Vector4.zero);
                if (i > 0)
                {
                    int v = start + 2 * i;
                    vh.AddTriangle(v - 2, v - 1, v + 1);
                    vh.AddTriangle(v - 2, v + 1, v);
                }
            }
        }

        /// <summary>An ellipse point (y down, about the impact) turned, then in the plate's own space (centre origin, y up).</summary>
        private static Vector3 Point(float x, float y, float ct, float st)
        {
            float px = X + x * ct - y * st, py = Y + x * st + y * ct;
            return new Vector3(px - 200, 200 - py, 0);
        }
    }
}
