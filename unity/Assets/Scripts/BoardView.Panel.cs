using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Presentation;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The duelist panels (docs/dev/DUELIST-PANEL-UX.md): an angular HUD frame per duelist at the field's left edge, the
    /// character standing over it, then a slanted name tab, the LP (a tag and a large number, with the last change and its
    /// reason beside it) and a bar of eight segments of 1,000 LP, with the deck underneath.
    /// The bar warns in steps, each with a shape as well as a color: amber below half, red with stripes at a quarter, and
    /// at 1,000 or less pulsing with "Low" on the LP tag. The active duelist's panel is lit and tagged with whose turn it
    /// is; the other dims. In a tag duel the partner waits in a small round portrait at the panel's edge. At 0 LP the
    /// portrait greys and a crack runs across the panel.
    /// </summary>
    public sealed partial class BoardView
    {
        private const int Segments = 8;
        /// <summary>
        /// The LP bar (JAK-163, plate.js): eight slanted segments, the first's top edge from (39, 326) in the design's
        /// top-left plate units, 36 wide, 13 high, the bottom edge 6 to the left, one every 39.
        /// </summary>
        private const float SegmentWidth = 36, SegmentGap = 3, SegmentHeight = 13, SegmentSlant = 6;
        /// <summary>A segment's whole width, its slanted tips included: its fill and trail run across all of it.</summary>
        private const float SegmentSpan = SegmentWidth + SegmentSlant;
        private static readonly Color Amber = Ui.Hex("#FFB629"), Danger = Ui.Hex("#FF4A4A");
        /// <summary>The opponent's healthy bar: a light coral, so red on their panel only ever means danger.</summary>
        private static readonly Color OpponentHealthy = Ui.Hex("#FF9AA2");

        /// <summary>A side's colours (plate.js's palettes): seat 0 blue, seat 1 red.</summary>
        private readonly struct FramePalette
        {
            public readonly Color Hot, Light, Edge, Deep, Lens, Ink;
            public FramePalette(string hot, string light, string edge, string deep, string lens, string ink)
            {
                Hot = Ui.Hex(hot); Light = Ui.Hex(light); Edge = Ui.Hex(edge); Deep = Ui.Hex(deep); Lens = Ui.Hex(lens); Ink = Ui.Hex(ink);
            }
        }
        private static readonly FramePalette[] Palettes =
        {
            new FramePalette("#118AFF", "#75EFFF", "#22CAFF", "#133EAF", "#D9FFFF", "#061B45"), // seat 0: blue
            new FramePalette("#FF315A", "#FF9294", "#FF4B54", "#930627", "#FFE0BB", "#280919"), // seat 1: red
        };

        /// <summary>
        /// A point given in the design's top-left plate units (plate.js) as the plate's own (centre origin, y up). A constant, not
        /// <see cref="PanelSize"/>: the static points below are set before BoardView.cs's statics (partial files' order).
        /// </summary>
        private static Vector2 L(float x, float y) => new Vector2(x - PlateHalf, PlateHalf - y);
        private const float PlateHalf = 200;

        // Where the panel's words sit (plate.js, top-left units): baselines and left edges.
        private static readonly Vector2 NameAt = L(36, 263), LpTagAt = L(38, 309), LowTagAt = L(35, 308), LpAt = L(81, 318),
            LpLowAt = L(90, 318), DeckAt = L(72, 364), TurnAt = L(274, 262);
        /// <summary>
        /// The name's room: to the turn badge's left edge (x 204) on the active panel, to the design's 291 on the other; either way
        /// no further than the foreground's slanted top edge allows at the size it is drawn (<see cref="UnderTopEdge"/>).
        /// </summary>
        private const float NameRoomActive = 164, NameRoomIdle = 291;
        private const float DeckRoom = 232;
        /// <summary>Where a single-line text's baseline sits below its box's middle, as a share of its font size (Barlow, middle-aligned).</summary>
        private const float BaselineDrop = 0.4f;

        /// <summary>
        /// The portrait's clip (plate.js line 155): from the plate's top down to the glowing divider, which runs from (16, 207)
        /// to (345, 231) and kinks up to (364, 246). Listed from the kink, so the fill's fan covers the shape exactly.
        /// </summary>
        private static readonly Vector2[] PortraitClip = { L(345, 231), L(16, 207), L(15, 0), L(364, 0), L(364, 246) };
        /// <summary>The foreground's dark inner face (plate.js infoPanel): every word of the panel stays inside it.</summary>
        internal static readonly Vector2[] Foreground =
            { L(24, 215), L(339, 242), L(369, 272), L(369, 320), L(315, 373), L(45, 373), L(24, 352) };
        /// <summary>The seam the active panel's glint runs along, start to end, and its period (plate.js: 0.29 a second).</summary>
        private static readonly Vector2 SeamFrom = L(15, 198), SeamTo = L(346, 227);
        private const float GlintPeriod = 1 / 0.29f, GlintPhase = 0.39f;

        /// <summary>
        /// The portrait's crop, the same for every character and every face they make: 350 wide, hung 4 below the plate's top,
        /// centred at x 195 on your plate. The opponent's is mirrored about the whole plate (plate.js: translate(400, 0),
        /// scale(-1, 1)), so it centres at 400 - 195 = 205. `facecentre`: a check's mutant centres both at 195.
        /// </summary>
        private const float FaceWidth = 350;
        private static Vector2 FaceTopFor(int seat) => seat == 1 && DebugStage1Mutant != "facecentre" ? L(400 - 195, 4) : L(195, 4);

        private readonly Image[][] _segFill = new Image[2][], _segTrail = new Image[2][];
        private readonly UiGradient[][] _segShade = new UiGradient[2][];
        private readonly RawImage[][] _segStripes = new RawImage[2][];
        private readonly Color[] _barColor = new Color[2];
        private readonly Text[] _lpTag = new Text[2];
        private readonly UiGradient[] _lpShade = new UiGradient[2];
        private readonly RectTransform[] _chip = new RectTransform[2];
        private readonly CanvasGroup[] _chipFade = new CanvasGroup[2];
        private readonly UiPolygon[] _chipBack = new UiPolygon[2];
        private readonly Image[] _chipLine = new Image[2];
        private readonly RawImage[] _chipIcon = new RawImage[2];
        private readonly Text[] _chipText = new Text[2];
        private readonly float[] _chipUntil = new float[2];
        private readonly GameObject[] _turnTag = new GameObject[2];
        private readonly Text[] _turnText = new Text[2];
        private readonly CanvasGroup[] _plateFade = new CanvasGroup[2];
        private readonly RectTransform[] _partnerChip = new RectTransform[2];
        private readonly Text[] _partnerName = new Text[2];
        private readonly string[] _partnerId = { "", "" };
        /// <summary>The foreground's bounds (the dark face the words sit on), for checks and the big hit numbers.</summary>
        private readonly RectTransform[] _pane = new RectTransform[2];
        private readonly RawImage[] _frameRear = new RawImage[2], _frameFront = new RawImage[2];
        private readonly RawImage[] _activeLight = new RawImage[2], _hitLight = new RawImage[2];
        private readonly RectTransform[] _glint = new RectTransform[2];
        private readonly CanvasGroup[] _glintFade = new CanvasGroup[2];
        private readonly GameObject[] _seamLine = new GameObject[2];
        private readonly RectTransform[] _flareTop = new RectTransform[2], _flareFoot = new RectTransform[2];
        private readonly CanvasGroup[] _lowGlow = new CanvasGroup[2];
        private readonly RectTransform[] _titleRoot = new RectTransform[2];
        /// <summary>A heal's teal flash on the portrait (1 when it starts), as a hit's red one follows the jolt.</summary>
        private readonly float[] _heal = { 0, 0 };
        private int _activePanel = -1;
        private static Texture2D? _stripes;

        /// <summary>
        /// Reduced motion for the panels' own movement (the active light's breathing, the low-LP pulse, the hit and heal
        /// flashes, the LP number's beat and swell, the plate's shake, the portrait's mood flash, shake and lean): all held
        /// still. `calmmoves`: a check's mutant lets them move anyway (the glint has its own, `glintcalm`).
        /// </summary>
        private readonly Canvas?[] _plateCanvas = new Canvas?[2];
        private readonly bool?[] _flaresActive = new bool?[2];
        private float _plateCanvasScale = -1;

        private static bool PanelCalm => FxSettings.ReducedMotion && DebugStage1Mutant != "calmmoves";

        /// <summary>Whose panel is lit (the turn player's), -1 before the first turn.</summary>
        public int ActivePanel => _activePanel;
        /// <summary>For checks: what a panel's change chip says (empty when it's hidden), and its LP tag.</summary>
        public string ChangeChip(int p) => _chipFade[p] != null && _chipFade[p].alpha > 0.01f ? _chipText[p].text : "";
        public string LifePointTag(int p) => _lpTag[p]?.text ?? "";
        /// <summary>For checks: the LP bar's segments (lit share of each) and the bar's color.</summary>
        public (float[] lit, Color color) LifePointBar(int p) =>
            (Array.ConvertAll(_segFill[p], f => f.rectTransform.sizeDelta.x / SegmentSpan), _barColor[p]);

        /// <summary>
        /// The plates' smallest word size in plate units: the type floor at 1080 divided by the plate's scale, so the 0.6 scale
        /// developer layout still draws every word at <see cref="UiTheme.Floor"/> or more (24 there, 14 in the play layout).
        /// `devfloor`: a check's mutant keeps the play layout's sizes.
        /// </summary>
        private int PlateFloor
        {
            get
            {
                float s = _plateRoot[0] != null ? _plateRoot[0].localScale.x : 1;
                if (DebugStage1Mutant == "devfloor" || s >= 0.999f) return UiTheme.Floor;
                return Mathf.CeilToInt(UiTheme.Floor / Mathf.Max(0.1f, s) - 0.001f);
            }
        }

        /// <summary>
        /// A `-boardmutant` read from the command line itself (with `-boardcheck`): the board's panels are built before the check
        /// sets <see cref="DebugStage1Mutant"/>, so the frames' build-time mutants (`frameorder`, `smallframes`) read it here.
        /// </summary>
        internal static string BuildMutant
        {
            get
            {
                if (_buildMutant != null) return _buildMutant;
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-boardmutant");
                return _buildMutant = Array.IndexOf(args, "-boardcheck") >= 0 && at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
            }
        }
        private static string? _buildMutant;

        /// <summary>A word of the panel: its design size, raised to the plate's floor.</summary>
        private int PlateSize(int design) => Mathf.Max(design, PlateFloor);

        /// <summary>A one-line word of the panel: its box's left edge at <paramref name="x"/>, its baseline at <paramref name="baseline"/>.</summary>
        private static Text PanelWord(string name, RectTransform parent, float x, float baseline, float width, int size, Color color, Face face)
        {
            var rt = Ui.Placed(name, parent, Vector2.zero, new Vector2(width, size + 12));
            rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(x, baseline + BaselineDrop * size);
            var t = Ui.Text(rt, "", size, color, TextAnchor.MiddleLeft);
            t.font = Typography.Font(face);
            Typography.Strong(t); // Barlow Condensed Bold, or Barlow SemiBold
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow; // never truncated to nothing when the floor raises its size
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A word's box moved so its baseline stays at <paramref name="baseline"/> at its size now.</summary>
        private static void SitOn(Text t, float x, float baseline)
        {
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, t.fontSize + 12);
            rt.anchoredPosition = new Vector2(x, baseline + BaselineDrop * t.fontSize);
        }

        private static RawImage Layer(string name, RectTransform parent, Texture? texture, Vector2 at, Vector2 size, Color color)
        {
            var image = Ui.Placed(name, parent, at, size).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Puts a frame PNG on its layer, or with none (a missing or unreadable file) hides the layer's picture and shows its plain
        /// fallback instead: never Unity's white texture. `whiteframes`: a check's mutant draws the missing frame as it once was.
        /// </summary>
        private static void ApplyFrame(RawImage layer, Texture? texture)
        {
            layer.texture = texture;
            bool white = DebugStage1Mutant == "whiteframes";
            layer.enabled = texture != null || white;
            var fallback = layer.transform.Find("Fallback");
            if (fallback != null) fallback.gameObject.SetActive(texture == null && !white);
        }

        /// <summary>
        /// The rear frame's plain stand-in (plate.js shell(), simplified): the dark hull, its screen and its glowing rim. A child of
        /// the rear layer, shown only when its PNG is missing.
        /// </summary>
        private static void RearFallback(RawImage layer, FramePalette pal)
        {
            var root = Ui.Placed("Fallback", layer.rectTransform, Vector2.zero, PanelSize);
            var hull = Design(14, 103, 56, 61, 295, 61, 374, 140, 374, 317, 314, 377, 44, 377, 14, 347);
            Poly("Hull", root, hull, Vector2.zero, PanelSize, Ui.Hex("#03081A"), 0);
            var screen = Poly("Screen", root, Design(23, 108, 64, 69, 291, 69, 363, 143, 363, 285, 26, 285), Vector2.zero, PanelSize, Color.white, 0);
            screen.gameObject.AddComponent<UiGradient>().Set(pal.Deep, Ui.Hex("#050C1C"));
            for (int i = 0; i < hull.Length; i++)
            {
                Stroke("Rim", root, hull[i], hull[(i + 1) % hull.Length], 5, new Color(pal.Hot.r, pal.Hot.g, pal.Hot.b, 0.35f));
                Stroke("Edge", root, hull[i], hull[(i + 1) % hull.Length], 2, pal.Light);
            }
            root.gameObject.SetActive(false);
        }

        /// <summary>The front frame's plain stand-in (plate.js infoPanel(), simplified): the foot, the dark foreground and the seam.</summary>
        private static void FrontFallback(RawImage layer, FramePalette pal)
        {
            var root = Ui.Placed("Fallback", layer.rectTransform, Vector2.zero, PanelSize);
            Poly("Foot", root, Design(16, 204, 344, 233, 378, 266, 378, 324, 321, 381, 40, 381, 16, 357), Vector2.zero, PanelSize, Ui.Hex("#020513"), 0);
            var face = Poly("Face", root, Foreground, Vector2.zero, PanelSize, Color.white, 0);
            face.gameObject.AddComponent<UiGradient>().Set(Ui.Hex("#0B1228"), Ui.Hex("#080B1C"));
            // (Kept inside the hull's sides at x 14 and 374, less half a stroke: plate.js runs it to 384.)
            Stroke("SeamGlow", root, L(18, 198.5f), L(350, 228), 6, new Color(pal.Hot.r, pal.Hot.g, pal.Hot.b, 0.5f));
            Stroke("Seam", root, L(16, 198.4f), L(350, 228), 1.8f, pal.Lens);
            Stroke("SeamEnd", root, L(350, 228), L(371, 249), 1.8f, pal.Lens);
            root.gameObject.SetActive(false);
        }

        /// <summary>The front layer (after the portrait): the PNG, or its fallback.</summary>
        private void FrontLayer(int p, RectTransform plate, FramePalette pal)
        {
            _frameFront[p] = Layer("FrameFront", plate, null, Vector2.zero, PanelSize, Color.white);
            FrontFallback(_frameFront[p], pal);
            ApplyFrame(_frameFront[p], DuelFrames.For(p, front: true));
        }

        /// <summary>
        /// A nested canvas for a layer that changes every frame (the active light's breathing, the glint's run, the low glow's
        /// pulse): its changes rebuild only its own few graphics, not the whole plate's batch. Drawn in its place in the
        /// hierarchy (no sorting of its own), taking no pointer.
        /// </summary>
        private static void OwnCanvas(GameObject layer)
        {
            var canvas = layer.AddComponent<Canvas>();
            canvas.overrideSorting = false;
        }

        /// <summary>plate.js points (x, y pairs, top-left) as the plate's own.</summary>
        private static Vector2[] Design(params float[] xy)
        {
            var v = new Vector2[xy.Length / 2];
            for (int i = 0; i < v.Length; i++) v[i] = L(xy[2 * i], xy[2 * i + 1]);
            return v;
        }

        /// <summary>For checks: draw both plates without their frame PNGs (their fallbacks), or with them again.</summary>
        public void DebugFramesMissing(bool missing)
        {
            for (int p = 0; p < 2; p++)
            {
                if (_frameRear[p] == null) continue;
                ApplyFrame(_frameRear[p], missing ? null : DuelFrames.For(p, front: false));
                ApplyFrame(_frameFront[p], missing ? null : DuelFrames.For(p, front: true));
                _shatter[p]?.SetTexture(missing ? null : DuelFrames.Glass); // the broken glass too (JAK-23): its Fallback, never a white quad
            }
        }

        /// <summary>
        /// The deck's two cards (plate.js deckIcon()) at (51, 357): the back one turned 0.22 rad left, filled with the side's deep
        /// colour and lit on its left and top edges; the front one turned 0.12 rad right, filled with its ink, outlined in its
        /// light, a small diamond on it. (plate.js's y runs down: its angles and y are mirrored here.)
        /// </summary>
        private static void DeckIcon(RectTransform plate, FramePalette pal)
        {
            var icon = Ui.Placed("DeckIcon", plate, L(51, 357), new Vector2(40, 40));
            var back = Ui.Placed("Back", icon, Vector2.zero, new Vector2(40, 40));
            back.localRotation = Quaternion.Euler(0, 0, 0.22f * Mathf.Rad2Deg);
            Poly("Card", back, new[] { new Vector2(-12, 9), new Vector2(1, 9), new Vector2(1, -8), new Vector2(-12, -8) }, Vector2.zero, new Vector2(40, 40), pal.Deep, 0);
            Stroke("Left", back, new Vector2(-12, -8), new Vector2(-12, 9), 1.4f, pal.Light);
            Stroke("Top", back, new Vector2(-12, 9), new Vector2(1, 9), 1.4f, pal.Light);
            var front = Ui.Placed("Front", icon, Vector2.zero, new Vector2(40, 40));
            front.localRotation = Quaternion.Euler(0, 0, -0.12f * Mathf.Rad2Deg);
            Poly("Card", front, new[] { new Vector2(-5, 10), new Vector2(8, 10), new Vector2(8, -9), new Vector2(-5, -9) }, Vector2.zero, new Vector2(40, 40), pal.Ink, 0);
            var edge = new[] { new Vector2(-5, 10), new Vector2(8, 10), new Vector2(8, -9), new Vector2(-5, -9) };
            for (int i = 0; i < 4; i++) Stroke("Edge", front, edge[i], edge[(i + 1) % 4], 1.6f, pal.Light);
            Poly("Mark", front, new[] { new Vector2(1, 6), new Vector2(5, 1), new Vector2(1, -4), new Vector2(-2, 1) }, Vector2.zero, new Vector2(40, 40), pal.Light, 0);
        }

        /// <summary>A straight stroke from <paramref name="from"/> to <paramref name="to"/>, <paramref name="width"/> wide.</summary>
        private static Image Stroke(string name, RectTransform parent, Vector2 from, Vector2 to, float width, Color color)
        {
            var line = Ui.Placed(name, parent, (from + to) / 2, new Vector2(Vector2.Distance(from, to), width));
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
            var image = Ui.Image(line, color);
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// A small lens flare (plate.js flare()): a soft round glow, a long thin streak and a short cross, all from the board's glow
        /// texture (no camera bloom). Drawn at radius 75; scale it for another size.
        /// </summary>
        private static RectTransform Flare(string name, RectTransform parent, Vector2 at, Color color, float tiltDegrees)
        {
            var root = Ui.Placed(name, parent, at, new Vector2(150, 150));
            root.localRotation = Quaternion.Euler(0, 0, tiltDegrees);
            // Added to what is under it (the design's 'lighter'), as light is, when the additive shader is there. plate.js at
            // r = 75: a soft light of radius 0.47 r in the colour at 0.6, a four-point star (a 2 r streak, 0.29 r spikes) in
            // #FFF9F0 at 0.67, and a white core 0.86 r long.
            const float R = 75;
            var glow = UiGlow.Material;
            Layer("Halo", root, BoardFx.Textures.Glow, Vector2.zero, new Vector2(2 * 0.47f * R, 2 * 0.47f * R), new Color(color.r, color.g, color.b, 0.6f)).material = glow;
            var star = new Color(1f, 0.976f, 0.941f, 0.67f);
            Poly("Streak", root, new[] { new Vector2(-R, 0), new Vector2(0, 1.5f), new Vector2(R, 0), new Vector2(0, -1.5f) }, Vector2.zero, new Vector2(2 * R, 2 * R), star, 0).material = glow;
            Poly("Cross", root, new[] { new Vector2(0, 0.29f * R), new Vector2(2, 0), new Vector2(0, -0.29f * R), new Vector2(-2, 0) }, Vector2.zero, new Vector2(2 * R, 2 * R), star, 0).material = glow;
            Poly("Core", root, new[] { new Vector2(-0.43f * R, 0), new Vector2(0, 1.5f), new Vector2(0.43f * R, 0), new Vector2(0, -1.5f) }, Vector2.zero, new Vector2(2 * R, 2 * R), Color.white, 0).material = glow;
            return root;
        }

        /// <summary>
        /// The duelist panels (JAK-163, docs/dev/DUEL-FRAMES-SPEC-2026-12-24.md), back to front: the rear frame PNG, the active
        /// light, the portrait clip (its container, which SetPortrait fills, holds the mood light and the portrait, poster or
        /// crest), the hit light, the tag partner's badge, the front frame PNG, the glint, the low-LP glow, then the words, the
        /// change chip, the bar, the deck and the title. Every decoration ignores the pointer (the plate blocks no raycasts).
        /// </summary>
        private void BuildPanels()
        {
            for (int p = 0; p < 2; p++)
            {
                var pal = Palettes[p];
                var accent = pal.Edge;
                var plate = Ui.Placed($"Plate{p}", _field, new Vector2(-760, p == 0 ? -295 : 295), new Vector2(PanelSize.x, PanelSize.y));
                // Its own nested canvas (no sorting or raycaster of its own: it draws in its place, and the plate takes no
                // pointer), so the glint and the lights that change every frame rebuild this plate's batch, not the board's.
                var plateCanvas = _plateCanvas[p] = plate.gameObject.AddComponent<Canvas>();
                if (_field.GetComponentInParent<Canvas>() is Canvas boardCanvas) plateCanvas.additionalShaderChannels = boardCanvas.rootCanvas.additionalShaderChannels;
                // The driven saturation (JAK-23) reads each vertex's levels from uv1.
                plateCanvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                _plateFade[p] = plate.gameObject.AddComponent<CanvasGroup>();
                _plateFade[p].blocksRaycasts = false;
                _plateFade[p].interactable = false;
                bool swap = BuildMutant == "frameorder"; // a check's mutant: the front frame drawn behind the portrait
                // 0. The glass chips that fly behind the plate (JAK-23), first of all.
                BuildDefeatBack(p, plate);

                // 1. The rear frame: bevels, the screen behind the character, static glows (the whole 800 x 800 canvas at 400 x 400).
                _frameRear[p] = Layer("FrameRear", plate, null, Vector2.zero, PanelSize, Color.white);
                RearFallback(_frameRear[p], pal);
                ApplyFrame(_frameRear[p], DuelFrames.For(p, front: false));
                if (swap) FrontLayer(p, plate, pal);
                // 2. The active panel's light behind the character (it breathes; still in Reduced motion).
                _activeLight[p] = Layer("ActiveGlow", plate, BoardFx.Textures.Glow, L(185, 137), new Vector2(302, 302), new Color(pal.Hot.r, pal.Hot.g, pal.Hot.b, 0));
                OwnCanvas(_activeLight[p].gameObject);
                // 3. The portrait: clipped to the top part, from the plate's top (over the rear rim) down to the divider.
                var clip = Poly("PortraitClip", plate, PortraitClip, Vector2.zero, PanelSize, Color.white, 0);
                // (`nomask`: a check's mutant leaves the mask off, so the portrait runs over the foreground.)
                if (BuildMutant != "nomask") clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var window = Ui.Placed("Portrait", clip.rectTransform, Vector2.zero, PanelSize);
                _plates[p] = window;
                // The hit's red (or a heal's teal) flash over the character.
                _hitLight[p] = Layer("HitGlow", plate, BoardFx.Textures.Glow, L(205, 153), new Vector2(322, 322), new Color(1, 0.22f, 0.22f, 0));

                // 4. A tag duel's partner: a round badge at the screen's right edge, their name over it.
                var partner = Ui.Placed("Partner", plate, L(328, 178), new Vector2(70, 70));
                Ui.Image(partner, accent).sprite = HudShapes.Circle;
                var face = Ui.Placed("Face", partner, Vector2.zero, new Vector2(64, 64));
                var faceMask = Ui.Image(face, new Color(0.02f, 0.04f, 0.1f, 1));
                faceMask.sprite = HudShapes.Circle;
                face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                // (Its name is the plate's own, over the glass: PartnerName, after the words.)
                _partnerChip[p] = partner;
                partner.gameObject.SetActive(false);

                // 5. The front frame: the divider and the solid dark foreground the words sit on.
                if (!swap) FrontLayer(p, plate, pal);
                // The foreground's bounds (checks; the big hit numbers stay inside it).
                _pane[p] = Ui.Placed("Foreground", plate, (L(16, 204) + L(378, 381)) / 2, new Vector2(362, 177));

                // 6. The glint: a flare running along the seam on the active panel, a bright stroke on the seam's left part, and
                // the two corner sparkles (bigger on the active panel).
                _seamLine[p] = Ui.Placed("SeamLine", plate, Vector2.zero, Vector2.zero).gameObject;
                Stroke("Glow", (RectTransform)_seamLine[p].transform, L(22, 197), L(144, 208), 5, new Color(accent.r, accent.g, accent.b, 0.55f));
                Stroke("Line", (RectTransform)_seamLine[p].transform, L(36, 200), L(155, 211), 1.5f, Ui.Hex("#FFF9FD"));
                _seamLine[p].SetActive(false);
                float seamTilt = Mathf.Atan2(SeamTo.y - SeamFrom.y, SeamTo.x - SeamFrom.x) * Mathf.Rad2Deg;
                _glint[p] = Flare("Glint", plate, SeamFrom, pal.Light, seamTilt);
                _glintFade[p] = _glint[p].gameObject.AddComponent<CanvasGroup>();
                _glintFade[p].alpha = 0;
                _glintFade[p].blocksRaycasts = false;
                OwnCanvas(_glint[p].gameObject);
                _glint[p].gameObject.SetActive(false);
                _flareTop[p] = Flare("FlareTop", plate, L(14, 100), pal.Light, 39);
                _flareFoot[p] = Flare("FlareFoot", plate, L(383, 324), accent, 41);

                // At 1,000 LP or less: a red glow along the foreground's lower left corner, under the LP.
                var low = Ui.Placed("LowGlow", plate, Vector2.zero, Vector2.zero);
                OwnCanvas(low.gameObject);
                _lowGlow[p] = low.gameObject.AddComponent<CanvasGroup>();
                _lowGlow[p].blocksRaycasts = false;
                Layer("Light", low, BoardFx.Textures.Glow, L(97, 300), new Vector2(162, 162), new Color(1f, 0.16f, 0.21f, 0.33f));
                var corner = new[] { L(24, 321), L(24, 351), L(44, 371), L(94, 371) };
                for (int i = 0; i + 1 < corner.Length; i++)
                {
                    Stroke("Glow", low, corner[i], corner[i + 1], 9, new Color(1f, 0.2f, 0.16f, 0.3f));
                    Stroke("Line", low, corner[i], corner[i + 1], 3.5f, Ui.Hex("#FF3229"));
                }
                low.gameObject.SetActive(false);

                // The broken glass and the shatter's layers (JAK-23), over the frames and under the words. `fbabove` and
                // `fbinportrait`: a check's mutants build the glass after the name, or inside the portrait container.
                if (BuildMutant == "fbinportrait") BuildDefeatFront(p, window, pal);
                else if (BuildMutant != "fbabove") BuildDefeatFront(p, plate, pal);

                // 7. The words. The name (white, leaning), on the active panel cut short of the turn badge.
                _plateName[p] = PanelWord("Name", plate, NameAt.x, NameAt.y, NameRoomIdle, UiTheme.Size(TextRole.Title), Color.white, Face.Condensed);
                _plateName[p].supportRichText = true;
                _plateName[p].gameObject.AddComponent<UiSkew>().Amount = 0.06f;
                if (BuildMutant == "fbabove") BuildDefeatFront(p, plate, pal);
                // "YOUR TURN" / "THEIR TURN": the light badge at the right of the name row, on the active panel only.
                var turn = Ui.Placed("TurnTag", plate, (L(204, 242) + L(360, 268)) / 2, new Vector2(156, 26));
                var badge = Poly("Back", turn, new[] { new Vector2(-55, 13), new Vector2(78, 13), new Vector2(78, 4), new Vector2(64, -13), new Vector2(-68, -13) },
                    Vector2.zero, new Vector2(156, 26), Color.white, 0);
                var badgeShade = badge.gameObject.AddComponent<UiGradient>();
                badgeShade.Horizontal = true; // across, light to lens (plate.js)
                badgeShade.Set(pal.Light, pal.Lens);
                Poly("Tick", turn, new[] { new Vector2(-58, 13), new Vector2(-65, 13), new Vector2(-78, -13), new Vector2(-71, -13) }, Vector2.zero, new Vector2(156, 26), accent, 0);
                _turnText[p] = Ui.Text(Ui.Placed("Label", turn, new Vector2(TurnAt.x - turn.anchoredPosition.x, 0), new Vector2(104, 26)), "", TextRole.Label, Ui.Hex("#06101C"));
                Typography.Strong(_turnText[p]);
                _turnText[p].raycastTarget = false;
                _turnText[p].verticalOverflow = VerticalWrapMode.Overflow; // the floor's 24 is a taller line than the badge's 26
                _turnText[p].horizontalOverflow = HorizontalWrapMode.Overflow; // (cut to the box by OneLine)
                _turnText[p].gameObject.AddComponent<UiSkew>().Amount = 0.04f;
                _turnTag[p] = turn.gameObject;
                turn.gameObject.SetActive(false);

                // LP: the tag ("LP", or "! LOW" in danger), the number (its colours a gradient), then the last change.
                _lpTag[p] = PanelWord("LPTag", plate, LpTagAt.x, LpTagAt.y, 60, UiTheme.Size(TextRole.Heading), pal.Light, Face.Condensed);
                _lpTag[p].text = "LP";
                _lpTag[p].gameObject.AddComponent<UiSkew>().Amount = 0.08f;
                // The number: its pivot at its left edge (the danger pulse grows from there).
                var lpBox = Ui.Placed("LP", plate, Vector2.zero, new Vector2(250, 70));
                lpBox.pivot = new Vector2(0, 0.5f);
                lpBox.anchoredPosition = new Vector2(LpAt.x, LpAt.y + BaselineDrop * 57);
                _lifePoints[p] = Ui.Text(lpBox, "", 57, Color.white, TextAnchor.MiddleLeft); // a hero number: its literal size
                _lifePoints[p].supportRichText = true;
                Typography.Hero(Typography.Counter(Typography.Strong(_lifePoints[p])));
                _lifePoints[p].horizontalOverflow = HorizontalWrapMode.Overflow;
                _lifePoints[p].raycastTarget = false;
                _lpShade[p] = _lifePoints[p].gameObject.AddComponent<UiGradient>();
                _lpShade[p].Set(pal.Lens, pal.Light);
                _lifePoints[p].gameObject.AddComponent<UiSkew>().Amount = 0.065f;
                // The last change: where the design's decorative arrows were, right after the number.
                var chip = Ui.Placed("Change", plate, Vector2.zero, new Vector2(124, 28));
                chip.pivot = new Vector2(0, 0.5f); // placed by its left end; its parts sit about its middle (their anchor)
                _chip[p] = chip;
                _chipFade[p] = chip.gameObject.AddComponent<CanvasGroup>();
                _chipFade[p].alpha = 0;
                _chipFade[p].blocksRaycasts = false;
                _chipBack[p] = Poly("Back", chip, Slanted(118, 28, 12), Vector2.zero, new Vector2(124, 28), Color.black, 0);
                _chipLine[p] = Stroke("Edge", chip, new Vector2(-50, 14), new Vector2(62, 14), 1.2f, Color.white);
                _chipIcon[p] = Ui.Placed("Icon", chip, new Vector2(-40, 0), new Vector2(18, 18)).gameObject.AddComponent<RawImage>();
                _chipIcon[p].raycastTarget = false;
                _chipText[p] = Ui.Text(Ui.Placed("Amount", chip, new Vector2(12, 0), new Vector2(82, 28)), "", TextRole.Heading, Color.white, TextAnchor.MiddleCenter);
                _chipText[p].fontSize = 24; // Barlow Condensed (the Heading role's face), at the design's 24
                Typography.Counter(Typography.Strong(_chipText[p]));
                _chipText[p].raycastTarget = false;
                // A line of 24 is taller than the chip's 28 with the face's spacing: truncated, it would draw nothing.
                _chipText[p].verticalOverflow = VerticalWrapMode.Overflow;
                _chipText[p].horizontalOverflow = HorizontalWrapMode.Overflow;
                // DEFEATED, in the chip's place at 0 LP (JAK-23).
                BuildDefeatTag(p, plate);
                // A tag duel's partner's name: one line, its right end at the plate's x 394, growing left over the portrait; shrunk
                // to the floor, then cut. The plate's own (not the badge's), so it draws over the glass.
                _partnerName[p] = Ui.Text(Ui.Placed("PartnerName", plate, PartnerNameAt, new Vector2(190, 26)), "", TextRole.Small, new Color(0.9f, 0.93f, 0.98f), TextAnchor.MiddleRight);
                Typography.Strong(_partnerName[p]);
                _partnerName[p].verticalOverflow = VerticalWrapMode.Overflow; // 24 at the floor is a taller line than 26
                _partnerName[p].horizontalOverflow = HorizontalWrapMode.Overflow; // never wraps (FitPartnerName cuts it)
                var partnerEdge = _partnerName[p].gameObject.AddComponent<Outline>(); // reads over the character art
                partnerEdge.effectColor = new Color(0, 0, 0, 0.9f);
                partnerEdge.effectDistance = new Vector2(1.5f, -1.5f);
                _partnerName[p].gameObject.SetActive(false);

                // The bar: eight slanted segments of 1,000 LP, each a mask over its trail (white) and its fill (a gradient).
                _segFill[p] = new Image[Segments];
                _segTrail[p] = new Image[Segments];
                _segShade[p] = new UiGradient[Segments];
                _segStripes[p] = new RawImage[Segments];
                for (int i = 0; i < Segments; i++)
                {
                    // Centred between its top edge (x .. x + 36) and its bottom edge (x - 6 .. x + 30).
                    var at = L(39 + i * (SegmentWidth + SegmentGap) + (SegmentWidth - SegmentSlant) / 2, 326 + SegmentHeight / 2);
                    var seg = Poly($"Segment{i}", plate, Slanted(SegmentWidth, SegmentHeight, SegmentSlant), at,
                        new Vector2(SegmentSpan, SegmentHeight), Ui.Hex("#232E45"), 0);
                    seg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                    Image SegLayer(string name, Color color)
                    {
                        var rt = Ui.Rect(name, seg.rectTransform);
                        rt.anchorMin = new Vector2(0, 0);
                        rt.anchorMax = new Vector2(0, 1);
                        rt.pivot = new Vector2(0, 0.5f);
                        rt.offsetMin = rt.offsetMax = Vector2.zero;
                        rt.sizeDelta = new Vector2(SegmentSpan, 0);
                        var img = Ui.Image(rt, color);
                        img.raycastTarget = false;
                        return img;
                    }
                    _segTrail[p][i] = SegLayer("Trail", new Color(0.98f, 1f, 0.99f, 0.92f));
                    _segFill[p][i] = SegLayer("Fill", Color.white);
                    _segShade[p][i] = _segFill[p][i].gameObject.AddComponent<UiGradient>();
                    var stripes = Ui.Stretched("Stripes", _segFill[p][i].rectTransform, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    stripes.texture = Stripes;
                    stripes.uvRect = new Rect(0, 0, SegmentSpan / 12f, 1);
                    stripes.raycastTarget = false;
                    stripes.enabled = false;
                    _segStripes[p][i] = stripes;
                }
                // The seam over the empty bar at defeat (JAK-23).
                BuildDefeatSeam(p, plate);
                _plateRoot[p] = plate;
                _plateHome[p] = plate.anchoredPosition;
                _plateAccent[p] = accent;

                // The deck: two cards, then its name.
                DeckIcon(plate, pal);
                _plateDeck[p] = PanelWord("Deck", plate, DeckAt.x, DeckAt.y, DeckRoom, UiTheme.Size(TextRole.Body), Ui.Hex("#E6F1FF"), Face.Body);

                // Your title (Gus's Scorebook) sits on the divider's left end, over the portrait's foot: a holder of its own, so
                // SetPortrait's clearing of the portrait leaves it (PlateTitle fills it).
                _titleRoot[p] = Ui.Placed("TitleRoot", plate, Vector2.zero, PanelSize);
                // (JAK-163's defeat crack is the glass's Fallback now: under the words, shown only without broken-glass.png.)
            }
            ApplyPanelFloor();
        }

        /// <summary>
        /// The words' sizes for the plate's scale now (the developer layout's 0.6 raises the small ones to <see cref="PlateFloor"/>),
        /// then a redraw. Called when the panels are built and whenever the layout changes their scale.
        /// </summary>
        private void ApplyPanelFloor()
        {
            for (int p = 0; p < 2; p++)
            {
                if (_plateRoot[p] == null) continue;
                _turnText[p].fontSize = PlateSize(UiTheme.Size(TextRole.Label));
                _turnWords[p] = null;
                FitPartnerName(p);
                SizeDefeatWord(p); // DEFEATED follows the floor too (JAK-23)
                _plateNameFitted[p] = null;
                _plateDeckFitted[p] = ("", -1);
                if (_plateTitle != null && p == 0) PlateTitle(_titleRoot[0], _plateTitleWords);
                DrawLifePoints(p);
            }
        }

        private static UiPolygon Poly(string name, RectTransform parent, Vector2[] points, Vector2 at, Vector2 size, Color color, float thickness)
        {
            var rt = Ui.Placed(name, parent, at, size);
            var poly = rt.gameObject.AddComponent<UiPolygon>();
            poly.Thickness = thickness;
            poly.SetPoints(points);
            poly.color = color;
            poly.raycastTarget = false;
            return poly;
        }

        /// <summary>A parallelogram leaning right, <paramref name="width"/> by <paramref name="height"/>, centered.</summary>
        private static Vector2[] Slanted(float width, float height, float slant) => new[]
        {
            new Vector2(-width / 2 + slant / 2, height / 2), new Vector2(width / 2 + slant / 2, height / 2),
            new Vector2(width / 2 - slant / 2, -height / 2), new Vector2(-width / 2 - slant / 2, -height / 2),
        };

        /// <summary>Diagonal warning stripes (dark over transparent), tiled across a red bar at a quarter of the LP or less.</summary>
        private static Texture2D Stripes
        {
            get
            {
                if (_stripes != null) return _stripes;
                const int size = 16;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = (x + y) % size < 6 ? new Color(0.28f, 0.03f, 0.06f, 0.85f) : new Color(0, 0, 0, 0);
                tex.SetPixels(px);
                tex.Apply();
                return _stripes = tex;
            }
        }

        /// <summary>A tag duel's waiting partner on a panel (null or "" hides the chip).</summary>
        public void SetPartner(int player, string? characterId, string name = "")
        {
            _partnerId[player] = characterId ?? "";
            var chip = _partnerChip[player];
            if (chip == null) return;
            chip.gameObject.SetActive(!string.IsNullOrEmpty(characterId));
            _partnerName[player].gameObject.SetActive(!string.IsNullOrEmpty(characterId));
            if (string.IsNullOrEmpty(characterId)) return;
            var face = (RectTransform)chip.Find("Face");
            int old = face.childCount; // (destroyed at the frame's end: the new face's graphics come after them)
            for (int i = face.childCount - 1; i >= 0; i--) Destroy(face.GetChild(i).gameObject);
            if (!Portraits.PlaceHead(face, characterId!, mirror: player == 1))
                Typography.Strong(Ui.Text(Ui.Stretched("Initial", face, Vector2.zero, Vector2.one), name.Length > 0 ? name.Substring(0, 1) : "?", TextRole.Heading, Color.white));
            _partnerFull[player] = name;
            FitPartnerName(player);
            // The badge greys with the plate at defeat (JAK-23): its accent ring, its face's disc and the face.
            var levels = _greyPartner[player];
            levels.Clear();
            if (chip.GetComponent<Graphic>() is Graphic ring) AddDrain(ring, levels);
            if (face.GetComponent<Graphic>() is Graphic disc) AddDrain(disc, levels);
            AddDrain(face, old, levels);
            ApplyDefeatLook(player);
        }

        /// <summary>The partner's badge, and its name's box over it (right end at the plate's x 394), in plate units.</summary>
        private static readonly Vector2 PartnerBadgeAt = L(328, 178), PartnerNameAt = L(328, 178) + new Vector2(394 - 328 - 95, 48);

        /// <summary>The partner's whole name (the badge may draw it cut).</summary>
        private readonly string[] _partnerFull = { "", "" };

        /// <summary>
        /// The partner's name on one line: Small, shrunk to the plate's floor, then cut with "…". `partnerwrap`: a check's mutant
        /// lets it wrap as it once did.
        /// </summary>
        private void FitPartnerName(int p)
        {
            var t = _partnerName[p];
            if (t == null) return;
            t.fontSize = PlateSize(UiTheme.Size(TextRole.Small));
            t.text = _partnerFull[p];
            if (DebugStage1Mutant == "partnerwrap")
            {
                // The mutant: as it was, a 150-wide centred box that wraps a long name onto a second line.
                t.rectTransform.anchoredPosition = PartnerBadgeAt + new Vector2(0, 48);
                t.rectTransform.sizeDelta = new Vector2(150, 26);
                t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            else Ui.OneLine(t, PlateFloor);
        }

        /// <summary>The last LP change on a panel: its amount and why (a sword, a flame, a coin, a heart), for a few seconds.</summary>
        private void ShowChange(int p, int delta, LpChange why)
        {
            if (_chip[p] == null || delta == 0) return;
            if (DefeatShown(p)) return; // DEFEATED is in the chip's place (JAK-23)
            var (icon, back, ink) = why switch
            {
                LpChange.Battle => ("attack", Ui.Hex("#5A1018"), Ui.Hex("#FFD0D4")),
                LpChange.Cost => ("coin", Ui.Hex("#4A3205"), Ui.Hex("#FFE3A8")),
                LpChange.Gain => ("heart", Ui.Hex("#0F4021"), Ui.Hex("#C9F5D6")),
                _ => delta > 0 ? ("heart", Ui.Hex("#0F4021"), Ui.Hex("#C9F5D6")) : ("activate", Ui.Hex("#5A1018"), Ui.Hex("#FFD0D4")),
            };
            _chipBack[p].color = back;
            _chipLine[p].color = new Color(ink.r, ink.g, ink.b, 0.85f);
            _chipIcon[p].texture = Icons.For(icon);
            _chipIcon[p].color = ink;
            _chipText[p].color = ink;
            _chipText[p].text = delta > 0 ? $"+{delta}" : $"−{-delta}";
            _chipWhy[p] = why == LpChange.None && delta < 0 ? LpChange.Effect : why;
            _chipFade[p].alpha = 1;
            _chipUntil[p] = Time.unscaledTime + 4f;
            // A number is up: the attack arrow's prediction beside it goes (JAK-94 A7; the chevrons stay until the attack is over).
            if (DebugStage1Mutant != "twonumbers" && _arrow != null) _arrow.HideReadout();
        }

        // ---- One damage number per hit (JAK-94 item 2, design note A) ----------------------------------------------------
        // A hit's number is born big on its plate, over the lower portrait (JAK-98), and flies into the change chip: never two
        // numbers for one hit, and a new hit (or a new attack arrow) clears the old one. A child of the plate, drawn over the
        // rest of it, so it follows the plate's jolt and scale.

        private sealed class LpHit
        {
            public int Player;
            public RectTransform Rt = null!;
            public Text Text = null!;
            public float Start, Duration;
            /// <summary>`helane`: the chip's x as the hit began (with Reduced motion it holds there).</summary>
            public float StillX = float.NaN;
            public int Size, Amount;
            public DuelEventKind Kind;
            public LpChange Why;
            /// <summary>Its scale now, and how far along its flight into the chip (0 to 1).</summary>
            public float Scale = 1, Slide;
            /// <summary>The final blow's number (JAK-23): it fades where it stands instead of settling into the chip.</summary>
            public bool Lethal;
            public CanvasGroup? Fade;
            /// <summary>Its glyphs about its pivot at scale 1 (plate units), and what its outline and shadow add each side.</summary>
            public Rect Glyphs;
            public (float left, float right, float down, float up) Reach;
            /// <summary>Where its glyphs' centre is born (plate space, centre origin): over the portrait (JAK-98).</summary>
            public Vector2 Birth;
            /// <summary>`helane`: a check's mutant: born at the chip's place, as the old lane.</summary>
            public bool Lane;
        }

        private readonly List<LpHit> _hits = new List<LpHit>();
        /// <summary>The reason each plate's chip shows (its icon: Battle the sword, Effect, Cost, Gain).</summary>
        private readonly LpChange[] _chipWhy = { LpChange.None, LpChange.None };

        /// <summary>For checks: the reason plate <paramref name="p"/>'s chip shows (None when it's hidden).</summary>
        public LpChange ChangeChipReason(int p) => _chipFade[p] != null && _chipFade[p].alpha > 0.01f ? _chipWhy[p] : LpChange.None;

        // ---- Hit effects (JAK-98, docs/dev/HIT-EFFECTS-SPEC-2026-12-25.md) ------------------------------------------------

        /// <summary>The latest board's turn (0 before a duel).</summary>
        public int Turn => _lastBoard?.Turn ?? 0;

        /// <summary>The plates' right edge (the wider of the two) as an x in <paramref name="space"/>'s local units.</summary>
        public float PlatesRightEdgeIn(RectTransform space)
        {
            float edge = float.MinValue;
            for (int p = 0; p < 2; p++)
            {
                if (_plateRoot[p] == null) continue;
                var r = ScreenRect(_plateRoot[p]);
                edge = Mathf.Max(edge, space.InverseTransformPoint(new Vector3(r.xMax, r.center.y, 0)).x);
            }
            return edge == float.MinValue ? 0 : edge;
        }

        /// <summary>For checks: plate <paramref name="p"/>'s newest number as born: its size after the fit, its glyphs on
        /// screen, the plate point (top-left plate units) of its centre.</summary>
        public (int size, Rect glyphs, Vector2 platePoint) DebugHitBirth(int p)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                var hit = _hits[i];
                if (hit.Player != p || hit.Rt == null) continue;
                // At rest (scale 1) where it was born: over the portrait, or (`helane`) at the chip's place.
                var parent = (RectTransform)hit.Rt.parent;
                Vector2 pivot = hit.Lane ? new Vector2(float.IsNaN(hit.StillX) ? _chip[p].anchoredPosition.x : hit.StillX, HitY)
                    : hit.Birth - hit.Glyphs.center;
                Vector2 a = parent.TransformPoint(pivot + hit.Glyphs.min), b = parent.TransformPoint(pivot + hit.Glyphs.max);
                var glyphs = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                var centre = pivot + hit.Glyphs.center;
                return (hit.Size, glyphs, new Vector2(PlateHalf + centre.x, PlateHalf - centre.y));
            }
            return (0, default, new Vector2(float.NaN, float.NaN));
        }

        /// <summary>For checks: Reduced motion's colour change is on (drawn) for plate <paramref name="p"/> now.</summary>
        public bool DebugLpHitColour(int p) => p is 0 or 1 && _hitColourDrawn[p];

        /// <summary>For checks: unscaled time plate <paramref name="p"/>'s latest LP roll started; -1 none.</summary>
        public float DebugRollStartedAt(int p) => p is 0 or 1 ? _rollStartedAt[p] : -1;

        /// <summary>Reduced motion: the hit whose colour the LP digits and tag take, from contact until its number's end.</summary>
        private readonly (DuelEventKind kind, float from, float until)[] _hitColour = new (DuelEventKind, float, float)[2];
        private readonly bool[] _hitColourDrawn = new bool[2];

        private bool HitColourOn(int p)
        {
            float now = Time.unscaledTime;
            return now >= _hitColour[p].from && now < _hitColour[p].until && _lpTarget[p] > 0;
        }

        /// <summary>Test-only (FB-11d keeps JAK-23's Pending case): the roll and jolt start at the redraw, as before JAK-98.</summary>
        internal static bool DebugRollAtRender;

        /// <summary>
        /// The board jumps (Fx.Clear: a replay skip, a skip's end, a new duel): the numbers in flight and the chips held for
        /// them go, so nothing lands later on the new board. The chip already up stays (the jump's redraw replaces it).
        /// </summary>
        public void DropHitsInFlight()
        {
            SettleDefeat(); // a shatter pending or running stops on this frame; the LP shown decides again (JAK-23)
            StartRoll(0); // a roll waiting for its hit starts now (JAK-98)
            StartRoll(1);
            if (DebugStage1Mutant == "keephits") return; // a check's mutant: the old numbers land on the new board
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Rt != null) Destroy(_hits[i].Rt.gameObject);
            _hits.Clear();
            _chipPending[0] = _chipPending[1] = null;
            _hitColour[0].until = _hitColour[1].until = 0;
        }
        /// <summary>The step's render (deferred): each player's LP change waiting for its batch (BoardFx.Play shows it or its hit does).</summary>
        private readonly (int delta, LpChange why)?[] _chipPending = new (int, LpChange)?[2];
        private bool _deferChips;
        /// <summary>Hits started per plate, and the count when a redraw was held for a card press (see RenderHeld).</summary>
        private readonly int[] _hitSerial = new int[2], _heldHitSerial = new int[2];
        private bool _renderPendingDefer;

        /// <summary>
        /// A redraw held while a card was pressed, drawn on release (BoardView.Clicks). A duel step's redraw stays deferred
        /// (the turn shown is the banners'); its animations already played on the press's frame, so a chip it holds shows
        /// now, unless a hit for that plate started since (its number shows the chip when it lands, or already did).
        /// </summary>
        private void RenderHeld(BoardState board)
        {
            bool defer = _renderPendingDefer;
            _renderPendingDefer = false;
            Render(board, deferTurnDisplay: defer);
            for (int p = 0; p < 2; p++)
            {
                StartRoll(p); // its batch already played on the press's frame (JAK-98)
                if (_chipPending[p] is not { } held) continue;
                _chipPending[p] = null;
                if (_hitSerial[p] == _heldHitSerial[p]) ShowChange(p, held.delta, held.why);
            }
        }
        private const float HitHold = 0.70f, HitEnd = 0.90f, HitPop = 0.12f, HitY = -100, HitSlide = 23;

        /// <summary>How far a text's Outline and Shadow effects draw past its glyphs (local units at scale 1), each side.</summary>
        internal static (float left, float right, float down, float up) EffectReach(Text text)
        {
            float l = 0, r = 0, d = 0, u = 0;
            foreach (var s in text.GetComponents<Shadow>())
            {
                if (!s.enabled) continue;
                var v = s.effectDistance;
                if (s is Outline) { l = Mathf.Max(l, Mathf.Abs(v.x)); r = Mathf.Max(r, Mathf.Abs(v.x)); d = Mathf.Max(d, Mathf.Abs(v.y)); u = Mathf.Max(u, Mathf.Abs(v.y)); }
                else { l = Mathf.Max(l, -v.x); r = Mathf.Max(r, v.x); d = Mathf.Max(d, -v.y); u = Mathf.Max(u, v.y); }
            }
            return (l, r, d, u);
        }

        /// <summary>What a text draws on screen: its glyphs grown by its Outline and Shadow (scaled as it is).</summary>
        /// <summary>For checks: what a text draws (glyphs, outline, shadow) as the quad it is on screen, turned with it (corners in
        /// order); its rect's when it has no glyphs yet.</summary>
        internal static Vector2[] DrawnQuad(Text text)
        {
            var t = text.rectTransform;
            var verts = text.cachedTextGenerator.verts;
            Rect local;
            if (verts.Count == 0) local = t.rect;
            else
            {
                float unit = 1f / Mathf.Max(0.0001f, text.pixelsPerUnit);
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                foreach (var v in verts)
                {
                    Vector2 p = v.position * unit;
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                var (l, r, d, u) = EffectReach(text);
                local = Rect.MinMaxRect(min.x - l, min.y - d, max.x + r, max.y + u);
            }
            var quad = new[] { new Vector2(local.xMin, local.yMin), new Vector2(local.xMax, local.yMin), new Vector2(local.xMax, local.yMax), new Vector2(local.xMin, local.yMax) };
            for (int i = 0; i < 4; i++) quad[i] = t.TransformPoint(quad[i]);
            return quad;
        }

        /// <summary>For checks: true when two convex quads on screen (corners in order) overlap (separating axes).</summary>
        internal static bool QuadsOverlap(Vector2[] a, Vector2[] b)
        {
            if (a.Length < 3 || b.Length < 3) return false;
            foreach (var poly in new[] { a, b })
                for (int i = 0; i < poly.Length; i++)
                {
                    var e = poly[(i + 1) % poly.Length] - poly[i];
                    var axis = new Vector2(-e.y, e.x);
                    float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;
                    foreach (var p in a) { float d = Vector2.Dot(p, axis); aMin = Mathf.Min(aMin, d); aMax = Mathf.Max(aMax, d); }
                    foreach (var p in b) { float d = Vector2.Dot(p, axis); bMin = Mathf.Min(bMin, d); bMax = Mathf.Max(bMax, d); }
                    if (aMax <= bMin || bMax <= aMin) return false;
                }
            return true;
        }

        internal static Rect DrawnRect(Text text)
        {
            var g = GlyphRect(text);
            var (l, r, d, u) = EffectReach(text);
            var t = text.rectTransform;
            float sx = t.TransformVector(Vector3.right).magnitude, sy = t.TransformVector(Vector3.up).magnitude;
            return Rect.MinMaxRect(g.xMin - l * sx, g.yMin - d * sy, g.xMax + r * sx, g.yMax + u * sy);
        }

        /// <summary>For checks (JAK-23's FB-11e): the next <see cref="StartHit"/> throws a NullReferenceException (as a hit
        /// drawn on a board redrawn underneath it can), once; the switch clears itself.</summary>
        internal static bool DebugHitThrows;

        /// <summary>
        /// A hit (Damage, Cost or Recover) reaches player <paramref name="p"/>'s plate: its number, sized by the damage, is born
        /// over the lower portrait, holds, then flies into the chip (all x <paramref name="tempo"/>); the chip shows it when it
        /// lands (<see cref="LandHit"/>). The seat's LP roll and jolt waiting for this moment start now (JAK-98).
        /// </summary>
        public void StartHit(int p, DuelEventKind kind, int amount, LpChange why, float tempo)
        {
            if (p is 0 or 1 && amount > 0) StartRoll(p, flash: true); // contact: before anything here can throw
            if (DebugHitThrows) { DebugHitThrows = false; throw new NullReferenceException("DebugHitThrows (a check's)"); }
            if (p is not (0 or 1) || amount <= 0 || _plateRoot[p] == null) return;
            if (DebugStage1Mutant != "keepold") ClearLpNumbers(p); // the new hit is the news: the old number and chip go
            why = HitReason(p, kind, why);
            _hitSerial[p]++;
            var color = kind == DuelEventKind.Recover ? Ui.Hex("#7CE38B") : kind == DuelEventKind.Cost ? Ui.Hex("#FFB347") : Ui.Hex("#FF4D4D");
            // 44 to 84 by the damage (`hesmallnumber`: a check's mutant keeps the old 44 to 62).
            int size = DebugStage1Mutant == "hesmallnumber"
                ? (kind == DuelEventKind.Damage ? Mathf.RoundToInt(Mathf.Lerp(44, 62, Mathf.Clamp01(amount / 4000f))) : 44)
                : HitTiming.NumberSize(kind, amount);
            bool lane = DebugStage1Mutant == "helane";
            // On the plate, over everything in it (under the field's effects layer the plate's pane would dim it); the
            // `midfield` mutant puts it back where the old floater stood.
            var rt = Ui.Placed($"LpHit{p}", DebugStage1Mutant == "midfield" ? _fxLayer : _plateRoot[p], Vector2.zero, new Vector2(400, 140));
            rt.SetAsLastSibling();
            rt.pivot = lane ? new Vector2(0, 0.5f) : new Vector2(0.5f, 0.5f);
            var text = Ui.Text(rt, kind == DuelEventKind.Recover ? $"+{amount}" : $"−{amount}", size, color, lane ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            Typography.Hero(Typography.Strong(text));
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);
            // The fit: a number wider than the plate's room ("−10000" at 110) steps down by 2 until it fits, never under 44.
            var glyphs = GlyphBox(text);
            while (glyphs.width > HitTiming.NumberWidthMax && size > HitTiming.NumberMin)
            {
                size = Mathf.Max(HitTiming.NumberMin, size - 2);
                text.fontSize = size;
                glyphs = GlyphBox(text);
            }
            // Laid out now, as it will draw: its glyphs measure where they are from this frame on (not its box until a rebuild).
            text.cachedTextGenerator.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size));
            var hit = new LpHit
            {
                Player = p, Rt = rt, Text = text, Start = Time.unscaledTime, Duration = HitEnd * Mathf.Max(0.05f, tempo),
                Size = size, Amount = amount, Kind = kind, Why = why, Glyphs = glyphs, Reach = EffectReach(text), Lane = lane,
                Birth = DebugStage1Mutant == "heface" ? L(HitBirth.x, 150) : L(HitBirth.x, HitBirth.y), // (`heface`: a check's mutant, born at JAK-98's y 150, over the face)
            };
            _hits.Add(hit);
            _arrow.HideReadout(); // the prediction is over: the number is the news (A7)
            // Reduced motion: the LP digits and tag take the hit's colour while its number is up (not at 0: the grey plate's).
            if (FxSettings.ReducedMotion && DebugStage1Mutant != "henocolour")
            {
                _hitColour[p] = (kind, hit.Start, hit.Start + hit.Duration);
                DrawLifePoints(p);
            }
            StepHit(hit, Time.unscaledTime); // on screen this frame, in place
        }

        /// <summary>Where a hit's number is born (plate.js top-left units): low on the portrait, under the face and clear of the
        /// divider (JAK-192: y 180, was 150; HE-3 keeps its drawn box below the face zone, plate y 135).</summary>
        private static readonly Vector2 HitBirth = new Vector2(196, 180);

        /// <summary>A text's glyphs about its pivot at scale 1 (plate units), laid out once, as the text draws it.</summary>
        private static Rect GlyphBox(Text text)
        {
            var gen = new TextGenerator();
            gen.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size));
            if (gen.vertexCount == 0) return new Rect(-text.fontSize * 0.5f, -text.fontSize * 0.5f, text.fontSize, text.fontSize);
            float unit = 1f / Mathf.Max(0.0001f, text.pixelsPerUnit);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var v in gen.verts) { min = Vector2.Min(min, v.position * unit); max = Vector2.Max(max, v.position * unit); }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// Damage with no reason from its batch: the board's (an attack's damage arrives in the batch after the attack, the
        /// board still in its battle: the sword). `nosword`: a check's mutant loses it.
        /// </summary>
        private LpChange HitReason(int p, DuelEventKind kind, LpChange why)
        {
            if (why == LpChange.None && kind == DuelEventKind.Damage && _lastBoard != null && DebugStage1Mutant != "nosword"
                && _lastBoard.Players[p].LastLpChange is LpChange.Battle or LpChange.Effect)
                return _lastBoard.Players[p].LastLpChange;
            return why;
        }

        /// <summary>
        /// Nothing animates (fast-forward, BoardFx.Play at Tempo 0): each player's chip shows the damage dealt, the last Damage,
        /// Cost or Recover event of the batch for them (its amount and reason, as when its number lands at normal speed), not
        /// the LP change the render showed ("−1200" with the sword at 300 LP, not "−300"). JAK-126. `lpdelta`: a check's mutant.
        /// </summary>
        public void LandHitsNow(IReadOnlyList<DuelEvent> events)
        {
            if (DebugStage1Mutant == "lpdelta") return;
            bool inBattle = false;
            var last = new (DuelEventKind kind, int amount, LpChange why)?[2];
            foreach (var e in events)
            {
                if (e.Kind == DuelEventKind.Attack) inBattle = true;
                else if (e.Kind is DuelEventKind.AttackOver or DuelEventKind.Phase or DuelEventKind.NewTurn) inBattle = false;
                else if (e.Kind is DuelEventKind.Damage or DuelEventKind.Cost or DuelEventKind.Recover && e.Amount > 0 && e.Player is 0 or 1)
                    last[e.Player] = (e.Kind, e.Amount, e.Kind == DuelEventKind.Damage && inBattle ? LpChange.Battle : LpChange.None);
            }
            for (int p = 0; p < 2; p++)
                if (last[p] is { } hit)
                {
                    ClearLpNumbers(p); // a number still in flight from a batch before: it would land later with the old amount
                    LandHit(p, hit.kind, hit.amount, HitReason(p, hit.kind, hit.why));
                }
        }

        /// <summary>
        /// A hit's number has landed: the chip shows its amount and reason (several hits in one batch: one at a time, each
        /// replacing the last), for 4 s, then fades as before.
        /// </summary>
        public void LandHit(int player, DuelEventKind kind, int amount, LpChange why = LpChange.None)
        {
            if (player is not (0 or 1) || amount <= 0) return;
            var reason = why != LpChange.None ? why
                : kind == DuelEventKind.Cost ? LpChange.Cost : kind == DuelEventKind.Recover ? LpChange.Gain : LpChange.Effect;
            ShowChange(player, kind == DuelEventKind.Recover ? amount : -amount, reason);
        }

        /// <summary>Clears plate <paramref name="p"/>'s numbers at once: the big one in flight goes and the chip hides.</summary>
        public void ClearLpNumbers(int p)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Player == p)
                {
                    if (_hits[i].Rt != null) Destroy(_hits[i].Rt.gameObject);
                    _hits.RemoveAt(i);
                }
            if (_chipFade[p] != null) _chipFade[p].alpha = 0;
            _hitColour[p].until = 0; // its number is gone: so is Reduced motion's colour (UpdatePanels redraws)
        }

        /// <summary>
        /// The step's batch starts (BoardFx.Play): a player whose LP changed with no Damage, Cost or Recover event in it gets
        /// the chip and the LP roll now, as before; the others get them when their number lands. All of them when nothing animates.
        /// </summary>
        public void FlushChips(IReadOnlyList<DuelEvent>? events)
        {
            for (int p = 0; p < 2; p++)
            {
                bool hit = false;
                if (events != null)
                    for (int i = 0; i < events.Count && !hit; i++)
                        hit = events[i].Player == p && events[i].Amount > 0
                              && events[i].Kind is DuelEventKind.Damage or DuelEventKind.Cost or DuelEventKind.Recover;
                if (!hit) StartRoll(p);
                else _rollClaimed[p] = true; // its number starts it (StartHit)
                if (_chipPending[p] is not { } pending) continue;
                _chipPending[p] = null;
                if (!hit) ShowChange(p, pending.delta, pending.why);
            }
        }

        /// <summary>Each frame (after the plates moved): the numbers in flight follow their plates, pop, hold and settle.</summary>
        private void UpdateHits()
        {
            if (_hits.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (i >= _hits.Count) continue;
                var hit = _hits[i];
                if (hit.Rt == null) { _hits.RemoveAt(i); continue; } // its plate was rebuilt (a new duel's plates)
                if (now - hit.Start < hit.Duration) { StepHit(hit, now); continue; }
                Destroy(hit.Rt.gameObject);
                _hits.RemoveAt(i);
                if (!hit.Lethal) LandHit(hit.Player, hit.Kind, hit.Amount, hit.Why); // the final blow's: DEFEATED takes its place
                else ShowWaitingTag(hit.Player); // (Reduced motion: on this same frame, JAK-23)

            }
        }

        /// <summary>
        /// Places a number for time <paramref name="now"/> (JAK-98): 0-0.12 pop 1.2 to 1 over the portrait, hold, 0.70-0.90 fly
        /// into the chip, shrinking to its size. Reduced motion: at rest at once, still, then gone. The final blow's fades where
        /// it stands (JAK-23).
        /// </summary>
        private void StepHit(LpHit hit, float now)
        {
            float u = Mathf.Clamp01((now - hit.Start) / Mathf.Max(0.0001f, hit.Duration)) * HitEnd; // the design's seconds at tempo 1
            bool calm = FxSettings.ReducedMotion && DebugStage1Mutant != "motion";
            float scale = 1, fly = 0;
            if (!calm)
            {
                // `hepeak`: a check's mutant pops the plate's number from 1.5 (born at its place, its peak into the face zone).
                if (u < HitPop) scale = Mathf.LerpUnclamped(hit.Lane || DebugStage1Mutant == "hepeak" ? 1.5f : 1.2f, 1f, EaseOutBack(u / HitPop));
                else if (u > HitHold && !hit.Lethal) // (the final blow's number fades where it stands, below)
                {
                    float k = Mathf.Clamp01((u - HitHold) / (HitEnd - HitHold));
                    fly = k * k * (3 - 2 * k); // eased in and out
                    scale = Mathf.Lerp(1f, (hit.Lane ? 16f : 24f) / hit.Size, fly);
                }
            }
            hit.Scale = scale;
            hit.Slide = fly;
            if (hit.Lethal)
            {
                // 0.70 to 0.90 (the number's own clock): it fades out where it stands. Reduced motion: it holds, then goes.
                // (A CanvasGroup's alpha: no text rebuild per frame.)
                float a = calm ? 1 : 1 - Mathf.Clamp01((u - HitHold) / (HitEnd - HitHold));
                if (hit.Fade != null && hit.Fade.alpha != a) hit.Fade.alpha = a;
            }
            if (DebugStage1Mutant == "midfield")
            {
                // As the old floater stood: mid-field on the player's side.
                hit.Rt.anchoredPosition = PlayerSide(hit.Player) + new Vector2(0, hit.Player == 0 ? 40 : -40);
                hit.Rt.localScale = Vector3.one * scale;
                return;
            }
            if (hit.Lane)
            {
                // `helane`: its left edge at the chip's (read each frame), centred at y -100, sliding onto it as it shrinks.
                if (float.IsNaN(hit.StillX)) hit.StillX = _chip[hit.Player].anchoredPosition.x;
                float lx = calm ? hit.StillX : _chip[hit.Player].anchoredPosition.x;
                hit.Rt.anchoredPosition = new Vector2(lx + HitSlide * fly, HitY);
                hit.Rt.localScale = Vector3.one * scale;
                return;
            }
            // Its glyphs' centre: born at (196, 180), then to the chip's amount (read each frame: the chip moves as the LP rolls).
            var to = ChipAmountAt(hit.Player);
            var at = Vector2.Lerp(hit.Birth, to, fly);
            if (fly > 0) at.x = Mathf.Max(at.x, ClearOfLp(hit, at, scale)); // never into the rolling LP number (JAK-188)
            hit.Rt.anchoredPosition = at - hit.Glyphs.center * scale; // plate space, as the chip's
            hit.Rt.localScale = Vector3.one * scale;
        }

        /// <summary>The chip's amount's centre (plate space): where a number lands at the chip's size.</summary>
        private Vector2 ChipAmountAt(int p) => _chip[p].anchoredPosition + new Vector2(_chip[p].sizeDelta.x * 0.5f + 12, 0);

        /// <summary>
        /// The least x for a number's glyph centre at <paramref name="at"/> and <paramref name="scale"/> that keeps what it draws
        /// (outline and shadow too) a gap right of the LP number's glyphs where the two share a row (JAK-188).
        /// </summary>
        private float ClearOfLp(LpHit hit, Vector2 at, float scale)
        {
            var plate = _plateRoot[hit.Player];
            var lpScreen = GlyphRect(_lifePoints[hit.Player]);
            Vector2 a = plate.InverseTransformPoint(lpScreen.min), b = plate.InverseTransformPoint(lpScreen.max);
            float lpTop = Mathf.Max(a.y, b.y), lpBottom = Mathf.Min(a.y, b.y), lpRight = Mathf.Max(a.x, b.x);
            var g = hit.Glyphs;
            float top = at.y + (g.yMax - g.center.y + hit.Reach.up) * scale, bottom = at.y + (g.yMin - g.center.y - hit.Reach.down) * scale;
            if (bottom > lpTop + LpGap || top < lpBottom - LpGap) return float.MinValue;
            return lpRight + LpGap + (g.center.x - g.xMin + hit.Reach.left) * scale;
        }

        /// <summary>The room a flying number keeps from the LP number's glyphs (plate units).</summary>
        private const float LpGap = 6;

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }

        /// <summary>
        /// For checks: plate <paramref name="p"/>'s LP numbers on screen (alpha above 0.01): the big one in flight ("big"), the
        /// old mid-field floater when a mutant brings it back ("big"), and the chip ("chip"), each with its text, its rect on
        /// screen (the drawn glyphs for the big one), alpha and scale.
        /// </summary>
        public List<(string kind, string text, Rect rect, float alpha, float scale)> DebugLpNumbers(int p)
        {
            var list = new List<(string, string, Rect, float, float)>();
            foreach (var hit in _hits)
            {
                float alpha = hit.Rt != null ? hit.Text.color.a * (hit.Fade != null ? hit.Fade.alpha : 1) : 0; // (the final blow's fades: JAK-23)
                if (hit.Player == p && hit.Rt != null && alpha > 0.01f)
                    list.Add(("big", hit.Text.text, GlyphRect(hit.Text), alpha, hit.Scale));
            }
            for (int i = 0; i < _fxLayer.childCount; i++)
            {
                var child = _fxLayer.GetChild(i);
                if (child.name != $"LpChange{p}" || child.GetComponentInChildren<Text>() is not Text old || old.color.a <= 0.01f) continue;
                list.Add(("big", old.text, GlyphRect(old), old.color.a, child.localScale.x));
            }
            if (_chipFade[p] != null && _chipFade[p].alpha > 0.01f)
                list.Add(("chip", _chipText[p].text, ScreenRect(_chip[p]), _chipFade[p].alpha, 1));
            return list;
        }

        /// <summary>
        /// For checks: plate <paramref name="p"/>'s big numbers placed as at <paramref name="u"/> seconds into their hit (tempo 1;
        /// 0: the pop's peak, scale 1.2), laid out now, with what they draw on screen (glyphs, outline, shadow) and scale. The next frame carries on from there.
        /// </summary>
        public List<(string text, Rect rect, float scale)> DebugHitsAt(int p, float u)
        {
            float now = Time.unscaledTime;
            foreach (var hit in _hits)
                if (hit.Player == p && hit.Rt != null)
                {
                    hit.Start = now - u / HitEnd * hit.Duration;
                    StepHit(hit, now);
                }
            Canvas.ForceUpdateCanvases();
            var list = new List<(string, Rect, float)>();
            foreach (var hit in _hits)
                if (hit.Player == p && hit.Rt != null) list.Add((hit.Text.text, DrawnRect(hit.Text), hit.Scale));
            return list;
        }

        /// <summary>For checks: plate <paramref name="p"/>'s LP bar (its eight segments) on screen.</summary>
        public Rect DebugLpBarRect(int p)
        {
            var r = ScreenRect((RectTransform)_segFill[p][0].transform.parent);
            foreach (var fill in _segFill[p]) { var s = ScreenRect((RectTransform)fill.transform.parent); r = Rect.MinMaxRect(Mathf.Min(r.xMin, s.xMin), Mathf.Min(r.yMin, s.yMin), Mathf.Max(r.xMax, s.xMax), Mathf.Max(r.yMax, s.yMax)); }
            return r;
        }

        /// <summary>For checks: plate <paramref name="p"/>'s name as drawn (its text, font size and glyphs on screen).</summary>
        public (string text, int size, Rect glyphs) DebugPlateName(int p) => (_plateName[p].text, _plateName[p].fontSize, GlyphRect(_plateName[p]));

        /// <summary>For checks: both plates at these LP at once (as a duel starts), with no number or chip up.</summary>
        public void DebugResetLp(int lp0, int lp1)
        {
            _snapLifePoints = true;
            SetLifePoints(0, lp0);
            SetLifePoints(1, lp1); // (seat 1 ends the snap)
            _chipPending[0] = _chipPending[1] = null;
            ClearLpNumbers(0);
            ClearLpNumbers(1);
            _jolt[0] = _jolt[1] = 0;
            _heal[0] = _heal[1] = 0;
        }

        /// <summary>
        /// For checks: plate <paramref name="p"/>'s pane (the foreground's bounds), LP number (its glyphs), the name's box (where
        /// the old name tab was) and turn tag, on screen.
        /// </summary>
        public (Rect pane, Rect lp, Rect nameTab, Rect turnTag) DebugPlateRects(int p) =>
            (ScreenRect(_pane[p]), GlyphRect(_lifePoints[p]), ScreenRect(_plateName[p].rectTransform), ScreenRect((RectTransform)_turnTag[p].transform));

        /// <summary>For checks: the whole plate (frame and portrait) on screen.</summary>
        public Rect DebugFrameRect(int p) => ScreenRect(_plateRoot[p]);

        /// <summary>For checks: the foreground's inner face (<see cref="Foreground"/>) on screen, corner by corner.</summary>
        public Vector2[] DebugForeground(int p) => Array.ConvertAll(Foreground, v => (Vector2)_plateRoot[p].TransformPoint(v));

        /// <summary>
        /// For checks: the plate's layers in drawing order (its children's names, the portrait clip's own children after it as
        /// "PortraitClip/…"), and each frame texture as drawn: seat, layer, its size, filter and whether it is the seat's colour.
        /// </summary>
        public List<string> DebugPlateLayers(int p)
        {
            var list = new List<string>();
            foreach (Transform child in _plateRoot[p])
            {
                list.Add(child.name);
                if (child.name == "PortraitClip")
                    foreach (Transform inner in child) list.Add("PortraitClip/" + inner.name);
            }
            return list;
        }

        /// <summary>For checks: a frame layer's texture as the plate draws it (null when it has none), and the rect it fills (plate units).</summary>
        public (Texture? texture, Vector2 size, Vector2 at, bool raycast) DebugFrameLayer(int p, bool front)
        {
            var image = front ? _frameFront[p] : _frameRear[p];
            return image == null ? (null, Vector2.zero, Vector2.zero, false) : (image.texture, image.rectTransform.sizeDelta, image.rectTransform.anchoredPosition, image.raycastTarget);
        }

        /// <summary>For checks: the glint now: whether it is drawn, its centre in plate units, its alpha.</summary>
        public (bool shown, Vector2 at, float alpha) DebugGlint(int p) =>
            (_glint[p] != null && _glint[p].gameObject.activeInHierarchy && _glintFade[p].alpha > 0.01f, _glint[p].anchoredPosition, _glint[p].gameObject.activeInHierarchy ? _glintFade[p].alpha : 0);

        /// <summary>For checks: the panel's words as drawn now (name, LP tag, LP, deck, turn badge, chip, partner, title), each Text.</summary>
        public List<Text> DebugPanelWords(int p)
        {
            var list = new List<Text>();
            foreach (var t in _plateRoot[p].GetComponentsInChildren<Text>())
                if (t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)) list.Add(t);
            return list;
        }

        /// <summary>
        /// For checks: the portrait as drawn: whether its clip masks it, its x scale (negative: mirrored), its drawn height over
        /// width and the texture's, and its centre's x in plate units (top-left, 0 to 400). Empty when the plate has no portrait.
        /// </summary>
        public (bool masked, float scaleX, float drawnAspect, float textureAspect, float centreX)? DebugPortrait(int p)
        {
            if (_portraitBase[p] is not RawImage face || face == null || face.texture == null) return null;
            var clip = _plates[p].parent;
            bool masked = clip != null && clip.GetComponent<Mask>() is Mask m && m.isActiveAndEnabled;
            var rt = face.rectTransform;
            var plateCentre = _plates[p].InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            return (masked, rt.localScale.x, rt.sizeDelta.y / Mathf.Max(0.0001f, rt.sizeDelta.x), face.texture.height / (float)Mathf.Max(1, face.texture.width),
                PlateHalf + plateCentre.x);
        }

        /// <summary>
        /// For checks: everything on a plate that moves on its own (Reduced motion holds it all still): the active light's,
        /// low-LP glow's, hit/heal flash's and mood flash's alpha, the LP number's scale, the plate's place, and the portrait's
        /// place and scale.
        /// </summary>
        public (float active, float low, float hit, float mood, float lpScale, Vector2 plateAt, Vector2 faceAt, Vector3 faceScale) DebugPanelMotion(int p)
        {
            var face = _portraitBase[p] as RawImage;
            return (_activeLight[p].color.a, _lowGlow[p].gameObject.activeSelf ? _lowGlow[p].alpha : -1, _hitLight[p].color.a, _mood[p] != null ? _mood[p]!.color.a : 0,
                _lifePoints[p].rectTransform.localScale.x, _plateRoot[p].anchoredPosition,
                face != null ? face.rectTransform.anchoredPosition : Vector2.zero, face != null ? face.rectTransform.localScale : Vector3.one);
        }

        /// <summary>For checks: whether a frame layer draws its picture, and whether its plain fallback shows instead.</summary>
        public (bool picture, bool fallback) DebugFrameDrawn(int p, bool front)
        {
            var image = front ? _frameFront[p] : _frameRear[p];
            var fallback = image.transform.Find("Fallback");
            return (image.isActiveAndEnabled, fallback != null && fallback.gameObject.activeInHierarchy);
        }

        /// <summary>For checks: the LP digits' gradient (top, bottom).</summary>
        public (Color top, Color bottom) DebugLpShade(int p) => _lpShade[p].Colors;

        /// <summary>For checks: whether the LP digits' gradient is on (drawn), and its colours.</summary>
        public (bool on, Color top, Color bottom) DebugLpGradient(int p) => (_lpShade[p].isActiveAndEnabled, _lpShade[p].Colors.top, _lpShade[p].Colors.bottom);

        /// <summary>For checks: the plate's own canvas (null if none) and every canvas inside it that sorts on its own.</summary>
        public (Canvas? plate, List<string> sorting) DebugPlateCanvases(int p)
        {
            var sorting = new List<string>();
            foreach (var c in _plateRoot[p].GetComponentsInChildren<Canvas>(true))
                if (c.overrideSorting) sorting.Add($"{c.name} (order {c.sortingOrder})");
            return (_plateCanvas[p], sorting);
        }

        /// <summary>For checks: the plate's scale now (1 in the play layout, 0.6 in the developer layout).</summary>
        public float DebugPlateScale(int p) => _plateRoot[p].localScale.x;

        /// <summary>For checks: a plate.js point (top-left plate units) on screen.</summary>
        public Vector2 DebugPlatePoint(int p, float x, float y) => _plateRoot[p].TransformPoint(L(x, y));

        /// <summary>For checks: the turn badge's words as drawn (empty when it is hidden).</summary>
        public string DebugTurnWords(int p) => _turnTag[p].activeInHierarchy ? _turnText[p].text : "";

        /// <summary>A rect's box on screen (the board's canvas is an overlay: world space is screen space).</summary>
        internal static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(Mathf.Min(corners[0].x, corners[2].x), Mathf.Min(corners[0].y, corners[2].y),
                Mathf.Max(corners[0].x, corners[2].x), Mathf.Max(corners[0].y, corners[2].y));
        }

        /// <summary>The foreground's right edge at the LP row, less a margin: the chip ends there at the latest.</summary>
        private static readonly float ChipRight = L(365, 0).x;

        /// <summary>
        /// How wide a number draws with tabular digits (each the widest), from its plain text: rich-text tags (the roll's
        /// colours) are left out, so their hex digits don't count.
        /// </summary>
        private static float NumberWidth(Text t)
        {
            var plain = System.Text.RegularExpressions.Regex.Replace(t.text ?? "", "<[^>]*>", "");
            if (t.font == null || plain.Length == 0) return 0;
            var settings = t.GetGenerationSettings(new Vector2(float.MaxValue, float.MaxValue));
            settings.richText = false;
            return t.cachedTextGeneratorForLayout.GetPreferredWidth(TabularDigits.AsDrawn(plain, t.font), settings) / Mathf.Max(0.0001f, t.pixelsPerUnit);
        }

        /// <summary>The glyphs a text drew, on screen (its rect when it has drawn none yet).</summary>
        internal static Rect GlyphRect(Text text)
        {
            var verts = text.cachedTextGenerator.verts;
            if (verts.Count == 0) return ScreenRect(text.rectTransform);
            float unit = 1f / Mathf.Max(0.0001f, text.pixelsPerUnit);
            // The lean of a skewed text (UiSkew) moves its glyphs' tops right and their feet left: measured where they are drawn.
            var skew = text.GetComponent<UiSkew>();
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var v in verts)
            {
                var local = v.position * unit;
                if (skew != null && skew.isActiveAndEnabled) local = skew.Lean(local);
                var w = text.rectTransform.TransformPoint(local);
                min = Vector2.Min(min, w);
                max = Vector2.Max(max, w);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Draws a panel's name, LP tag, number, bar and defeat state from the LP shown now.</summary>
        private void DrawPanel(int p, string lp)
        {
            var pal = Palettes[p];
            // The name: the duelist in play (in a tag duel, the partner waits in the round badge).
            var name = _names[p];
            var amp = name.IndexOf(" & ", StringComparison.Ordinal);
            var who = amp > 0 ? name.Substring(0, amp) : name;
            if (DebugStage1Mutant == "longname") // the name as it was: sized by its length, never cut (a long one left the plate)
                _plateName[p].text = who.Length > 18 ? $"<size=18>{who}</size>" : who.Length > 13 ? $"<size=22>{who}</size>" : who;
            else FitPlateName(p, who);
            _lifePoints[p].text = lp;

            float shown = Mathf.Max(0, _lpShown[p]);
            float trail = Mathf.Max(_lpTrail[p], shown);
            // A full bar is the duel's starting LP, in eight equal segments (1,000 each from 8,000).
            float scale = Mathf.Max(1, _lpScale[p]), segment = scale / Segments;
            float frac = Mathf.Clamp01(_lpTarget[p] / scale);
            // Danger steps (plate.js): the side's color at half or more, amber below half, red with stripes at a quarter or less.
            var color = frac >= 0.5f ? (p == 1 ? OpponentHealthy : _plateAccent[p]) : frac > 0.25f ? Amber : Danger;
            var bright = frac >= 0.5f ? (p == 1 ? Ui.Hex("#FFD2D5") : pal.Light) : frac > 0.25f ? Ui.Hex("#FFE889") : Ui.Hex("#FFC2B1");
            _barColor[p] = color;
            bool quarter = frac <= 0.25f && _lpTarget[p] > 0;
            for (int i = 0; i < Segments; i++)
            {
                float lit = Mathf.Clamp01((shown - i * segment) / segment), behind = Mathf.Clamp01((trail - i * segment) / segment);
                _segFill[p][i].rectTransform.sizeDelta = new Vector2(SegmentSpan * lit, 0);
                _segTrail[p][i].rectTransform.sizeDelta = new Vector2(SegmentSpan * behind, 0);
                _segShade[p][i].Set(bright, color);
                _segStripes[p][i].enabled = quarter;
            }
            // At 1,000 or less the tag says so (with a mark, not only a color); at 0 it greys; elsewhere "LP" in the side's light.
            bool low = _lpTarget[p] > 0 && _lpTarget[p] <= 1000, zero = _lpTarget[p] <= 0;
            _lpTag[p].text = low ? "! LOW" : "LP";
            _lpTag[p].fontSize = PlateSize(low ? 22 : UiTheme.Size(TextRole.Heading));
            var tagAt = low ? LowTagAt : LpTagAt;
            SitOn(_lpTag[p], tagAt.x, tagAt.y);
            _lpTag[p].color = low ? Ui.Hex("#FF625E") : zero ? Ui.Hex("#BBC6DC") : pal.Light;
            // The number: its gradient (the side's lens to its light; peach to red when low; grey at 0). `nogradient`: a check's
            // mutant switches it off (flat white digits).
            _lpShade[p].enabled = DebugStage1Mutant != "nogradient";
            if (low) _lpShade[p].Set(Ui.Hex("#FFE6CD"), Ui.Hex("#FF5F73"));
            else if (zero) _lpShade[p].Set(Ui.Hex("#D9E0EC"), Ui.Hex("#8E9AB2"));
            else _lpShade[p].Set(pal.Lens, pal.Light);
            // Reduced motion (JAK-98): while a hit's number is up, the digits and tag take its colour: one switch on, one off.
            _hitColourDrawn[p] = HitColourOn(p);
            if (_hitColourDrawn[p])
            {
                var (top, bottom) = _hitColour[p].kind switch
                {
                    DuelEventKind.Cost => (Ui.Hex("#FFF1D6"), Ui.Hex("#FFB347")),
                    DuelEventKind.Recover => (Ui.Hex("#E6FFE9"), Ui.Hex("#7CE38B")),
                    _ => (Ui.Hex("#FFE6CD"), Ui.Hex("#FF5F73")),
                };
                _lpShade[p].Set(top, bottom);
                _lpTag[p].color = bottom;
            }
            // After a wide "! LOW" (or a tag the floor made bigger) the number moves right to stay clear of it.
            float lpX = Mathf.Max(low ? LpLowAt.x : LpAt.x, tagAt.x + _lpTag[p].preferredWidth + 8);
            var lpRt = (RectTransform)_lifePoints[p].transform;
            lpRt.anchoredPosition = new Vector2(lpX, LpAt.y + BaselineDrop * _lifePoints[p].fontSize);
            // The last change sits right after the number, centred on the LP row (where the design's decorative arrows were).
            // (Measured on the number's plain digits: a roll's colour tags would count as digits. Kept left of the right chamfer.)
            _chip[p].anchoredPosition = new Vector2(Mathf.Min(lpX + NumberWidth(_lifePoints[p]) + 6, ChipRight - _chip[p].sizeDelta.x), HitY);
            // Defeat (JAK-23, BoardView.Defeat.cs): at 0 LP shown the still state (the glass, the grey plate, DEFEATED), unless a
            // lethal hit is on its way (it starts the shatter at contact); back above 0, all off.
            DefeatFromLp(p);
        }

        private readonly string?[] _plateNameFitted = new string?[2];
        private readonly float[] _plateNameRoom = new float[2];
        private readonly string?[] _turnWords = new string?[2];

        /// <summary>The name's room now: short of the turn badge on the active panel, to the foreground's edge on the other.</summary>
        private float NameRoom(int p) => _activePanel == p ? NameRoomActive : DebugStage1Mutant == "nameslope" ? 300 : NameRoomIdle;

        private static readonly TextGenerator EdgeGen = new TextGenerator();

        /// <summary>
        /// Whether every glyph of <paramref name="t"/>, as set now and leaned by its skew, stays one unit under the foreground's
        /// slanted top edge, (24, 215) to (339, 242) (the name's tall letters meet it first at the right). `nameslope`: a check's
        /// mutant ignores the edge (and gives the idle name its old 300).
        /// </summary>
        private static bool UnderTopEdge(Text t)
        {
            if (DebugStage1Mutant == "nameslope") return true;
            var rt = t.rectTransform;
            if (!EdgeGen.Populate(t.text, t.GetGenerationSettings(rt.rect.size))) return true;
            float unit = 1f / Mathf.Max(0.0001f, t.pixelsPerUnit);
            var skew = t.GetComponent<UiSkew>();
            foreach (var v in EdgeGen.verts)
            {
                var local = v.position * unit;
                if (skew != null) local = skew.Lean(local);
                float x = PlateHalf + rt.anchoredPosition.x + local.x, y = PlateHalf - (rt.anchoredPosition.y + local.y);
                if (x > 24 && y < 215 + (x - 24) * 27f / 315f + 1) return false;
            }
            return true;
        }

        /// <summary>
        /// A plate's name on one line in its room: Title size (34), smaller to the plate's floor, then cut with "…" (JAK-127: a
        /// 52-letter name ran past the plate and under the Turn tag). Fitted once per name, room and floor (DrawPanel runs every
        /// frame of an LP roll).
        /// </summary>
        private void FitPlateName(int p, string who)
        {
            var t = _plateName[p];
            float room = NameRoom(p);
            if (_plateNameFitted[p] == who && _plateNameRoom[p] == room) return;
            _plateNameFitted[p] = who;
            _plateNameRoom[p] = room;
            t.resizeTextForBestFit = false;
            // The largest size that holds the whole name in its room and under the slanted edge; at the floor, cut (shorter
            // still while its last letters would touch the edge).
            int floor = PlateFloor;
            for (int size = PlateSize(UiTheme.Size(TextRole.Title)); size >= floor; size--)
            {
                t.rectTransform.sizeDelta = new Vector2(room, t.rectTransform.sizeDelta.y);
                t.fontSize = size;
                t.text = who;
                Ui.OneLine(t, size);
                SitOn(t, NameAt.x, NameAt.y);
                if (t.text == who && UnderTopEdge(t)) break;
                if (size > floor) continue;
                for (float cut = room - 4; cut > 40 && !UnderTopEdge(t); cut -= 4)
                {
                    t.rectTransform.sizeDelta = new Vector2(cut, t.rectTransform.sizeDelta.y);
                    t.text = who;
                    Ui.OneLine(t, floor);
                }
            }
        }

        /// <summary>The glint's place along the seam at time <paramref name="t"/> (0 to 1; plate.js: 0.39 + 0.29 t), and its alpha.</summary>
        private static (float pos, float alpha) GlintAt(float t, bool calm)
        {
            if (calm) return (GlintPhase, 0.66f); // Reduced motion: it holds still, part way along, a steady mark
            float pos = Mathf.Repeat(GlintPhase + t / GlintPeriod, 1);
            return (pos, 0.85f * Mathf.Sin(Mathf.PI * pos));
        }

        /// <summary>
        /// Each frame: the change chip fades, low LP pulses, the active panel is lit (its light breathes, its glint runs along the
        /// seam, its badge shows) while the other dims. Reduced motion: every state shows the same, held still.
        /// </summary>
        private void UpdatePanels()
        {
            // The window's scale changed: the plates' own canvases don't pass that on to their texts, which would keep glyphs
            // made at the old scale (blurred, or measured wrong), so they are remade.
            float scale = _plateCanvas[0] != null ? _plateCanvas[0].rootCanvas.scaleFactor : 1;
            if (scale != _plateCanvasScale)
            {
                _plateCanvasScale = scale;
                for (int p = 0; p < 2; p++)
                    if (_plateRoot[p] != null)
                        foreach (var g in _plateRoot[p].GetComponentsInChildren<Graphic>(true)) g.SetAllDirty();
            }
            bool calm = PanelCalm;
            float now = Time.unscaledTime;
            for (int p = 0; p < 2; p++)
            {
                if (_plateRoot[p] == null) continue;
                var pal = Palettes[p];
                if (_chipFade[p].alpha > 0 && now > _chipUntil[p])
                    _chipFade[p].alpha = Mathf.MoveTowards(_chipFade[p].alpha, 0, Time.unscaledDeltaTime * 3);
                bool low = _lpTarget[p] > 0 && _lpTarget[p] <= 1000;
                float pulse = low && !calm ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 4.5f)) : 1;
                foreach (var fill in _segFill[p]) { var c = fill.color; c.a = pulse; fill.color = c; }
                bool active = _activePanel == p;
                // A defeated plate (JAK-23): no turn badge, glint, seam line or active light; its corner flares fade with the colour.
                bool dead = DefeatShown(p);
                // The name's room follows the badge (refitted only when it changes).
                if (_plateNameRoom[p] != NameRoom(p) && DebugStage1Mutant != "longname") { _plateNameFitted[p] = null; DrawLifePoints(p); }
                _turnTag[p].SetActive(active && !dead);
                if (active && !dead)
                {
                    var words = (HumanSeat < 0 ? "Turn" : p == HumanSeat ? YourSideTurn(p) : "Their turn").ToUpperInvariant();
                    if (_turnWords[p] != words || _turnText[p].fontSize < PlateFloor)
                    {
                        _turnWords[p] = words;
                        FitTurnWords(_turnText[p], words);
                    }
                }
                float target = _activePanel < 0 || active ? 1 : 0.8f;
                _plateFade[p].alpha = calm ? target : Mathf.MoveTowards(_plateFade[p].alpha, target, Time.unscaledDeltaTime * 2);
                // The active light behind the character breathes (held at its middle in Reduced motion).
                float lightA = active ? (calm ? 0.18f : 0.18f + 0.055f * Mathf.Sin(now * 3)) * _defeatDrain[p] : 0;
                if (dead && _defeatPhase[p] == DefeatPhase.Still) lightA = 0;
                _activeLight[p].color = new Color(pal.Hot.r, pal.Hot.g, pal.Hot.b, lightA);
                // The glint: on the active panel only, left to right along the seam (`glintboth`, a check's mutant: on both;
                // `glintcalm`: it runs in Reduced motion too; `glintreverse`: right to left). Off (not drawn, not moved) elsewhere.
                bool glinting = (active || DebugStage1Mutant == "glintboth") && !dead;
                if (_glint[p].gameObject.activeSelf != glinting) _glint[p].gameObject.SetActive(glinting);
                if (glinting)
                {
                    var (pos, alpha) = GlintAt(now, FxSettings.ReducedMotion && DebugStage1Mutant != "glintcalm");
                    _glint[p].anchoredPosition = DebugStage1Mutant == "glintreverse" ? Vector2.Lerp(SeamTo, SeamFrom, pos) : Vector2.Lerp(SeamFrom, SeamTo, pos);
                    _glintFade[p].alpha = alpha;
                }
                else _glintFade[p].alpha = 0;
                _seamLine[p].SetActive(active && !dead);
                // The corner sparkles: larger on the active panel (set when that changes).
                if (_flaresActive[p] != active)
                {
                    _flaresActive[p] = active;
                    _flareTop[p].localScale = Vector3.one * ((active ? 28 : 13) / 75f);
                    _flareFoot[p].localScale = Vector3.one * ((active ? 32 : 15) / 75f);
                }
                // (`oversort`: a check's mutant gives the plate's canvas a sorting order of its own.)
                if (DebugStage1Mutant == "oversort" && _plateCanvas[p] is Canvas sorted && !sorted.overrideSorting) { sorted.overrideSorting = true; sorted.sortingOrder = 1; }
                // Low LP: the red corner glow, pulsing (steady in Reduced motion).
                _lowGlow[p].gameObject.SetActive(low);
                if (low) _lowGlow[p].alpha = calm ? 0.7f : 0.6f + 0.38f * Mathf.Cos(now * 4);
                // A hit's red flash over the character follows its jolt; a heal's teal one fades in 0.36 s. None in Reduced motion.
                _heal[p] = Mathf.Max(0, _heal[p] - Time.unscaledDeltaTime / 0.36f);
                // JAK-98: the red one only when its flash got a slot (FlashLimiter), at most 0.25 in Gentle.
                // The teal one likewise (a slot of its own, the same cap).
                float hit = calm || !_hitGlowOk[p] ? 0 : _jolt[p], heal = calm || !_healGlowOk[p] ? 0 : _heal[p];
                float hitAlpha = 0.5f * hit, healAlpha = 0.5f * heal;
                if (FinalBlowTiming.LookNow() == DefeatLook.Gentle)
                {
                    hitAlpha = Mathf.Min(HitTiming.FlashGentleMax, hitAlpha);
                    if (DebugStage1Mutant != "hehealglow") healAlpha = Mathf.Min(HitTiming.FlashGentleMax, healAlpha);
                }
                _hitLight[p].color = heal > hit ? B.HealFlash.WithAlpha(healAlpha) : (DebugStage1Mutant == "inkhitlight" ? BoardTheme.Classic : B).PlateHitFlash.WithAlpha(hitAlpha); // (`inkhitlight`, `inkhurt`, `inkdanger`: a check's mutants, the old red)
                if (HitColourOn(p) != _hitColourDrawn[p]) DrawLifePoints(p); // Reduced motion's colour switches off with the number
            }
        }

        /// <summary>
        /// The turn badge's words on one line in its box: their size, smaller to the plate's floor; then a partner's name
        /// ("ASH HOLLOW'S TURN") is shortened with "…" ("ASH HOL…'S TURN") so "'S TURN" always shows whole. Other words are cut
        /// at the end. `badgecut`: a check's mutant cuts at the end as it once did ("ASH HOLLOW'S TU…").
        /// </summary>
        private void FitTurnWords(Text t, string words)
        {
            const string Suffix = "'S TURN";
            t.text = words;
            t.fontSize = PlateSize(UiTheme.Size(TextRole.Label));
            int floor = PlateFloor;
            bool named = words.EndsWith(Suffix, StringComparison.Ordinal) && words.Length > Suffix.Length && DebugStage1Mutant != "badgecut";
            if (!named) { Ui.OneLine(t, floor); return; }
            Ui.OneLine(t, floor);
            if (t.text == words) return; // it fits at some size down to the floor
            var name = words.Substring(0, words.Length - Suffix.Length);
            t.fontSize = floor;
            for (int n = name.Length - 1; n >= 1; n--)
            {
                var candidate = name.Substring(0, n).TrimEnd(' ', '.', ',', '-') + "…" + Suffix;
                t.text = candidate;
                Ui.OneLine(t, floor);
                if (t.text == candidate) return;
            }
            t.text = "…" + Suffix;
            Ui.OneLine(t, floor);
        }

        /// <summary>
        /// Your side's turn tag: "Your turn", or in a tag duel on your partner's turn (they're the one on your plate, you
        /// wait in the round chip) "{Partner}'s turn".
        /// </summary>
        private string YourSideTurn(int p)
        {
            var who = PlayerName(p);
            bool partnerUp = who.Length > 0 && who != "You" && _partnerChip[p] != null && _partnerChip[p].gameObject.activeSelf;
            return partnerUp ? $"{who}'s turn" : "Your turn";
        }

        /// <summary>The turn player's panel is lit (called on each render).</summary>
        private void SetActivePanel(int turnPlayer) => _activePanel = turnPlayer is 0 or 1 ? turnPlayer : -1;
    }
}
