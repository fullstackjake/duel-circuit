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
        private const float SegmentWidth = 33, SegmentGap = 4, SegmentHeight = 12, SegmentSlant = 6;
        private static readonly Color Amber = Ui.Hex("#F0B429"), Danger = Ui.Hex("#FF4A4A");
        /// <summary>The opponent's healthy bar: a light coral, so red on their panel only ever means danger.</summary>
        private static readonly Color OpponentHealthy = Ui.Hex("#FF9AA2");

        private readonly Image[][] _segFill = new Image[2][], _segTrail = new Image[2][];
        private readonly RawImage[][] _segStripes = new RawImage[2][];
        private readonly Text[] _lpTag = new Text[2];
        private readonly UiPolygon[] _lpTagEdge = new UiPolygon[2];
        private readonly RectTransform[] _chip = new RectTransform[2];
        private readonly CanvasGroup[] _chipFade = new CanvasGroup[2];
        private readonly UiPolygon[] _chipBack = new UiPolygon[2];
        private readonly RawImage[] _chipIcon = new RawImage[2];
        private readonly Text[] _chipText = new Text[2];
        private readonly float[] _chipUntil = new float[2];
        private readonly UiPolygon[] _nameTab = new UiPolygon[2];
        private readonly GameObject[] _turnTag = new GameObject[2];
        private readonly Text[] _turnText = new Text[2];
        private readonly CanvasGroup[] _plateFade = new CanvasGroup[2];
        private readonly RectTransform[] _partnerChip = new RectTransform[2];
        private readonly Text[] _partnerName = new Text[2];
        private readonly string[] _partnerId = { "", "" };
        private readonly GameObject[] _crack = new GameObject[2];
        private readonly RectTransform[] _pane = new RectTransform[2];
        private int _activePanel = -1;
        private static Texture2D? _stripes;

        /// <summary>Whose panel is lit (the turn player's), -1 before the first turn.</summary>
        public int ActivePanel => _activePanel;
        /// <summary>For checks: what a panel's change chip says (empty when it's hidden), and its LP tag.</summary>
        public string ChangeChip(int p) => _chipFade[p] != null && _chipFade[p].alpha > 0.01f ? _chipText[p].text : "";
        public string LifePointTag(int p) => _lpTag[p]?.text ?? "";
        /// <summary>For checks: the LP bar's segments (lit share of each) and the bar's color.</summary>
        public (float[] lit, Color color) LifePointBar(int p) =>
            (Array.ConvertAll(_segFill[p], f => f.rectTransform.sizeDelta.x / SegmentWidth), _segFill[p][0].color);

        private void BuildPanels()
        {
            for (int p = 0; p < 2; p++)
            {
                var accent = p == 0 ? Ui.Hex("#4FA3FF") : Ui.Hex("#FF4F5E");
                var plate = Ui.Placed($"Plate{p}", _field, new Vector2(-760, p == 0 ? -295 : 295), new Vector2(PanelSize.x, PanelSize.y));
                _plateFade[p] = plate.gameObject.AddComponent<CanvasGroup>();
                _plateFade[p].blocksRaycasts = false;
                // Frame: a dark pane, a bright edge (it pulses in danger: the Outline below), an inner line, two shards.
                var shape = UiPolygon.Chamfered(380, 300, 46, 30, 56, 18);
                _pane[p] = Poly("Pane", plate, shape, new Vector2(0, -40), new Vector2(380, 300), new Color(0.03f, 0.05f, 0.1f, 0.88f), 0).rectTransform;
                var glow = Ui.Placed("Glow", plate, new Vector2(-20, 40), new Vector2(360, 360)).gameObject.AddComponent<RawImage>();
                glow.texture = BoardFx.Textures.Glow;
                glow.color = new Color(accent.r, accent.g, accent.b, 0.28f);
                glow.raycastTarget = false;
                // The frame comes before the character, so the character stands over its edge; the name, LP and bar
                // come after, over the character.
                var edgePoly = Poly("Edge", plate, shape, new Vector2(0, -40), new Vector2(380, 300), accent, 4);
                var frame = edgePoly.gameObject.AddComponent<Outline>();
                frame.effectColor = new Color(accent.r, accent.g, accent.b, 0.8f);
                frame.effectDistance = new Vector2(2, -2);
                Poly("Inner", plate, UiPolygon.Chamfered(356, 276, 38, 24, 48, 12), new Vector2(0, -40), new Vector2(380, 300),
                    new Color(accent.r, accent.g, accent.b, 0.4f), 1.5f);
                for (int k = 0; k < 2; k++)
                {
                    var shard = Ui.Placed("Shard", plate, new Vector2(186 + k * 12, 106 + k * 12), new Vector2(8, 30 - k * 10));
                    shard.localRotation = Quaternion.Euler(0, 0, 45);
                    Ui.Image(shard, new Color(accent.r, accent.g, accent.b, 0.9f - k * 0.35f)).raycastTarget = false;
                }
                // Portrait: the character stands in the frame, head and shoulders above its top edge (no mask).
                var window = Ui.Placed("Portrait", plate, new Vector2(-30, 50), new Vector2(300, 320));
                _plates[p] = window;
                // Behind the text, a shadow over the character's lower half keeps the name and LP readable.
                var shade = Ui.Placed("Shade", plate, new Vector2(0, -128), new Vector2(372, 120)).gameObject.AddComponent<RawImage>();
                shade.texture = BoardFx.Textures.Glow;
                shade.color = new Color(0, 0, 0, 0.75f);
                shade.raycastTarget = false;

                // Name: dark text on a slanted tab in the side's color (sized to the name when it's drawn).
                _nameTab[p] = Poly("NameTab", plate, Slanted(0, 36, 10), new Vector2(-176, -60), new Vector2(10, 36), accent, 0);
                _nameTab[p].rectTransform.pivot = new Vector2(0, 0.5f);
                _nameTab[p].rectTransform.anchoredPosition = new Vector2(-176, -60);
                _plateName[p] = Ui.Text(Ui.Placed("Name", plate, Vector2.zero, new Vector2(260, 34)), "", TextRole.Heading, Ui.Hex("#06101F"), TextAnchor.MiddleLeft);
                _plateName[p].rectTransform.pivot = new Vector2(0, 0.5f);
                _plateName[p].rectTransform.anchoredPosition = new Vector2(-162, -60);
                Typography.Strong(_plateName[p]);
                _plateName[p].supportRichText = true;
                _plateName[p].horizontalOverflow = HorizontalWrapMode.Overflow;
                // "Your turn" / "Their turn": a light slanted tag at the right of the name row, on the active panel only.
                var turn = Ui.Placed("TurnTag", plate, new Vector2(140, -60), new Vector2(96, 26));
                Poly("Back", turn, Slanted(96, 26, 8), Vector2.zero, new Vector2(96, 26), Ui.Hex("#E9F1FF"), 0);
                _turnText[p] = Ui.Text(Ui.Stretched("Label", turn, Vector2.zero, Vector2.one), "", TextRole.Caption, Ui.Hex("#06101F"));
                Typography.Strong(_turnText[p]);
                _turnText[p].resizeTextForBestFit = true; // a partner's name ("Ryo's turn") still fits the tag
                _turnText[p].resizeTextMinSize = UiTheme.Floor;
                _turnText[p].resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
                _turnTag[p] = turn.gameObject;
                turn.gameObject.SetActive(false);

                // LP: an outlined slanted tag ("LP", or "! Low" in danger), the number, then the last change.
                var tag = Ui.Placed("LPTag", plate, new Vector2(-155, -102), new Vector2(44, 26));
                _lpTagEdge[p] = Poly("Edge", tag, Slanted(44, 26, 6), Vector2.zero, new Vector2(44, 26), accent, 1.6f);
                _lpTag[p] = Ui.Text(Ui.Stretched("Label", tag, Vector2.zero, Vector2.one), "LP", TextRole.Small, accent);
                Typography.Strong(_lpTag[p]);
                _lpTag[p].supportRichText = true;
                // The number starts right after the tag (its pivot at its left edge: the danger pulse grows from there).
                var lpBox = Ui.Placed("LP", plate, Vector2.zero, new Vector2(200, 60));
                lpBox.pivot = new Vector2(0, 0.5f);
                lpBox.anchoredPosition = new Vector2(-122, -102);
                _lifePoints[p] = Ui.Text(lpBox, "", 50, Color.white, TextAnchor.MiddleLeft); // a hero number: its literal size (below)
                _lifePoints[p].supportRichText = true;
                Typography.Hero(Typography.Counter(Typography.Strong(_lifePoints[p])));
                _lifePoints[p].horizontalOverflow = HorizontalWrapMode.Overflow;
                var chip = Ui.Placed("Change", plate, Vector2.zero, new Vector2(96, 26));
                chip.pivot = new Vector2(0, 0.5f);
                _chip[p] = chip;
                _chipFade[p] = chip.gameObject.AddComponent<CanvasGroup>();
                _chipFade[p].alpha = 0;
                _chipFade[p].blocksRaycasts = false;
                _chipBack[p] = Poly("Back", chip, Slanted(96, 26, 8), new Vector2(48, 0), new Vector2(96, 26), Color.black, 0);
                _chipIcon[p] = Ui.Placed("Icon", chip, new Vector2(18, 0), new Vector2(16, 16)).gameObject.AddComponent<RawImage>();
                _chipIcon[p].raycastTarget = false;
                _chipText[p] = Ui.Text(Ui.Placed("Amount", chip, new Vector2(58, 0), new Vector2(70, 26)), "", TextRole.Small, Color.white, TextAnchor.MiddleLeft);
                Typography.Counter(Typography.Strong(_chipText[p]));

                // The bar: eight slanted segments of 1,000 LP, each a mask over its trail (white) and its fill.
                _segFill[p] = new Image[Segments];
                _segTrail[p] = new Image[Segments];
                _segStripes[p] = new RawImage[Segments];
                for (int i = 0; i < Segments; i++)
                {
                    float x = -170 + i * (SegmentWidth + SegmentGap) + SegmentWidth / 2;
                    var seg = Poly($"Segment{i}", plate, Slanted(SegmentWidth, SegmentHeight, SegmentSlant), new Vector2(x, -138),
                        new Vector2(SegmentWidth, SegmentHeight), new Color(0.1f, 0.13f, 0.21f, 1), 0);
                    seg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                    Image Layer(string name, Color color)
                    {
                        var rt = Ui.Rect(name, seg.rectTransform);
                        rt.anchorMin = new Vector2(0, 0);
                        rt.anchorMax = new Vector2(0, 1);
                        rt.pivot = new Vector2(0, 0.5f);
                        rt.offsetMin = rt.offsetMax = Vector2.zero;
                        rt.sizeDelta = new Vector2(SegmentWidth, 0);
                        var img = Ui.Image(rt, color);
                        img.raycastTarget = false;
                        return img;
                    }
                    _segTrail[p][i] = Layer("Trail", new Color(1, 1, 1, 0.9f));
                    _segFill[p][i] = Layer("Fill", accent);
                    var stripes = Ui.Stretched("Stripes", _segFill[p][i].rectTransform, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    stripes.texture = Stripes;
                    stripes.uvRect = new Rect(0, 0, SegmentWidth / 12f, 1);
                    stripes.raycastTarget = false;
                    stripes.enabled = false;
                    _segStripes[p][i] = stripes;
                }
                _plateRoot[p] = plate;
                _plateHome[p] = plate.anchoredPosition;
                _plateFrame[p] = frame;
                _plateAccent[p] = accent;
                var emblem = Ui.Placed("Emblem", plate, new Vector2(-157, -167), new Vector2(26, 26)).gameObject.AddComponent<RawImage>();
                emblem.texture = Icons.For("shield");
                emblem.color = accent;
                emblem.raycastTarget = false;
                _plateDeck[p] = Ui.Text(Ui.Placed("Deck", plate, new Vector2(7, -167), new Vector2(290, 30)), "", TextRole.Label, new Color(0.82f, 0.86f, 0.94f), TextAnchor.MiddleLeft);

                // A tag duel's partner: a small round portrait at the frame's right edge, with their name under it.
                var partner = Ui.Placed("Partner", plate, new Vector2(150, 22), new Vector2(66, 66));
                Ui.Image(partner, accent).sprite = HudShapes.Circle;
                var face = Ui.Placed("Face", partner, Vector2.zero, new Vector2(60, 60));
                var faceMask = Ui.Image(face, new Color(0.11f, 0.15f, 0.25f, 1));
                faceMask.sprite = HudShapes.Circle;
                face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                _partnerName[p] = Ui.Text(Ui.Placed("Name", partner, new Vector2(0, -45), new Vector2(130, 22)), "", TextRole.Small, new Color(0.9f, 0.93f, 0.98f));
                Typography.Strong(_partnerName[p]);
                // A dark edge so the name reads over the mat and the character art.
                var partnerEdge = _partnerName[p].gameObject.AddComponent<Outline>();
                partnerEdge.effectColor = new Color(0, 0, 0, 0.9f);
                partnerEdge.effectDistance = new Vector2(1.5f, -1.5f);
                _partnerChip[p] = partner;
                partner.gameObject.SetActive(false);

                // Defeat: a crack across the panel (three jagged strokes), shown at 0 LP.
                var crack = Ui.Rect("Crack", plate);
                crack.sizeDelta = new Vector2(380, 300);
                crack.anchoredPosition = new Vector2(0, -40);
                foreach (var (from, to) in new[] { (new Vector2(-150, 120), new Vector2(-60, 20)), (new Vector2(-60, 20), new Vector2(10, 60)), (new Vector2(10, 60), new Vector2(120, -110)) })
                {
                    var line = Ui.Placed("Stroke", crack, (from + to) / 2, new Vector2(Vector2.Distance(from, to), 4));
                    line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
                    Ui.Image(line, new Color(1f, 0.92f, 0.9f, 0.9f)).raycastTarget = false;
                }
                _crack[p] = crack.gameObject;
                crack.gameObject.SetActive(false);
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
            if (string.IsNullOrEmpty(characterId)) return;
            var face = (RectTransform)chip.Find("Face");
            for (int i = face.childCount - 1; i >= 0; i--) Destroy(face.GetChild(i).gameObject);
            if (!Portraits.PlaceHead(face, characterId!, mirror: player == 1))
                Typography.Strong(Ui.Text(Ui.Stretched("Initial", face, Vector2.zero, Vector2.one), name.Length > 0 ? name.Substring(0, 1) : "?", TextRole.Heading, Color.white));
            _partnerName[player].text = name;
        }

        /// <summary>The last LP change on a panel: its amount and why (a sword, a flame, a coin, a heart), for a few seconds.</summary>
        private void ShowChange(int p, int delta, LpChange why)
        {
            if (_chip[p] == null || delta == 0) return;
            var (icon, back, ink) = why switch
            {
                LpChange.Battle => ("attack", Ui.Hex("#5A1018"), Ui.Hex("#FFD0D4")),
                LpChange.Cost => ("coin", Ui.Hex("#4A3205"), Ui.Hex("#FFE3A8")),
                LpChange.Gain => ("heart", Ui.Hex("#0F4021"), Ui.Hex("#C9F5D6")),
                _ => delta > 0 ? ("heart", Ui.Hex("#0F4021"), Ui.Hex("#C9F5D6")) : ("activate", Ui.Hex("#5A1018"), Ui.Hex("#FFD0D4")),
            };
            _chipBack[p].color = back;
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
        // A hit's number is born big on its plate, where the change chip sits, and settles into the chip: never two numbers
        // for one hit, and a new hit (or a new attack arrow) clears the old one. A child of the plate, drawn over the rest of
        // it, so it follows the plate's jolt and scale; placed each frame at the chip's x (with Reduced motion, where it began).

        private sealed class LpHit
        {
            public int Player;
            public RectTransform Rt = null!;
            public Text Text = null!;
            public float Start, Duration;
            /// <summary>The chip's x as the hit began: with Reduced motion the number holds there (it never moves).</summary>
            public float StillX = float.NaN;
            public int Size, Amount;
            public DuelEventKind Kind;
            public LpChange Why;
            public float Scale = 1, Slide;
            /// <summary>The lowest point of its glyphs below its pivot at scale 1, in plate units (negative).</summary>
            public float GlyphBottom;
            /// <summary>How far its outline and shadow draw below its glyphs at scale 1 (plate units).</summary>
            public float EffectBelow;
        }

        private readonly List<LpHit> _hits = new List<LpHit>();
        /// <summary>The reason each plate's chip shows (its icon: Battle the sword, Effect, Cost, Gain).</summary>
        private readonly LpChange[] _chipWhy = { LpChange.None, LpChange.None };

        /// <summary>For checks: the reason plate <paramref name="p"/>'s chip shows (None when it's hidden).</summary>
        public LpChange ChangeChipReason(int p) => _chipFade[p] != null && _chipFade[p].alpha > 0.01f ? _chipWhy[p] : LpChange.None;

        /// <summary>
        /// The board jumps (Fx.Clear: a replay skip, a skip's end, a new duel): the numbers in flight and the chips held for
        /// them go, so nothing lands later on the new board. The chip already up stays (the jump's redraw replaces it).
        /// </summary>
        public void DropHitsInFlight()
        {
            if (DebugStage1Mutant == "keephits") return; // a check's mutant: the old numbers land on the new board
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Rt != null) Destroy(_hits[i].Rt.gameObject);
            _hits.Clear();
            _chipPending[0] = _chipPending[1] = null;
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
                if (_chipPending[p] is not { } held) continue;
                _chipPending[p] = null;
                if (_hitSerial[p] == _heldHitSerial[p]) ShowChange(p, held.delta, held.why);
            }
        }
        private const float HitHold = 0.70f, HitEnd = 0.90f, HitPop = 0.12f, HitY = -104, HitSlide = 23;
        /// <summary>The top of the LP bar in plate units (its segments sit at y -138, 12 high), and the gap a number keeps above it.</summary>
        private const float BarTop = -138 + SegmentHeight / 2, BarGap = 1;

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
        internal static Rect DrawnRect(Text text)
        {
            var g = GlyphRect(text);
            var (l, r, d, u) = EffectReach(text);
            var t = text.rectTransform;
            float sx = t.TransformVector(Vector3.right).magnitude, sy = t.TransformVector(Vector3.up).magnitude;
            return Rect.MinMaxRect(g.xMin - l * sx, g.yMin - d * sy, g.xMax + r * sx, g.yMax + u * sy);
        }

        /// <summary>How far a text's glyphs reach below its pivot (plate units at scale 1), laid out once, as the text draws it.</summary>
        private static float GlyphBottom(Text text)
        {
            var gen = new TextGenerator();
            gen.Populate(text.text, text.GetGenerationSettings(text.rectTransform.rect.size));
            if (gen.vertexCount == 0) return -text.fontSize * 0.5f;
            float min = float.MaxValue;
            foreach (var v in gen.verts) min = Mathf.Min(min, v.position.y);
            return min / Mathf.Max(0.0001f, text.pixelsPerUnit);
        }

        /// <summary>
        /// A hit (Damage, Cost or Recover) reaches player <paramref name="p"/>'s plate: its number, big at the chip's place,
        /// holds, then shrinks onto the chip (all x <paramref name="tempo"/>); the chip shows it when it lands (<see cref="LandHit"/>).
        /// </summary>
        public void StartHit(int p, DuelEventKind kind, int amount, LpChange why, float tempo)
        {
            if (p is not (0 or 1) || amount <= 0 || _plateRoot[p] == null) return;
            if (DebugStage1Mutant != "keepold") ClearLpNumbers(p); // the new hit is the news: the old number and chip go
            why = HitReason(p, kind, why);
            _hitSerial[p]++;
            var color = kind == DuelEventKind.Recover ? Ui.Hex("#7CE38B") : kind == DuelEventKind.Cost ? Ui.Hex("#FFB347") : Ui.Hex("#FF4D4D");
            int size = kind == DuelEventKind.Damage ? Mathf.RoundToInt(Mathf.Lerp(44, 62, Mathf.Clamp01(amount / 4000f))) : 44;
            // On the plate, over everything in it (under the field's effects layer the plate's pane would dim it); the
            // `midfield` mutant puts it back where the old floater stood.
            var rt = Ui.Placed($"LpHit{p}", DebugStage1Mutant == "midfield" ? _fxLayer : _plateRoot[p], Vector2.zero, new Vector2(260, 90));
            rt.SetAsLastSibling();
            rt.pivot = new Vector2(0, 0.5f);
            var text = Ui.Text(rt, kind == DuelEventKind.Recover ? $"+{amount}" : $"−{amount}", size, color, TextAnchor.MiddleLeft);
            Typography.Hero(Typography.Strong(text));
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);
            var hit = new LpHit
            {
                Player = p, Rt = rt, Text = text, Start = Time.unscaledTime, Duration = HitEnd * Mathf.Max(0.05f, tempo),
                Size = size, Amount = amount, Kind = kind, Why = why,
            };
            hit.GlyphBottom = GlyphBottom(text);
            hit.EffectBelow = EffectReach(text).down;
            _hits.Add(hit);
            _arrow.HideReadout(); // the prediction is over: the number is the news (A7)
            StepHit(hit, Time.unscaledTime); // on screen this frame, in place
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
        }

        /// <summary>
        /// The step's batch starts (BoardFx.Play): a player whose LP changed with no Damage, Cost or Recover event in it gets
        /// the chip now, as before; the others get it when their number lands. All of them when nothing animates.
        /// </summary>
        public void FlushChips(IReadOnlyList<DuelEvent>? events)
        {
            for (int p = 0; p < 2; p++)
            {
                if (_chipPending[p] is not { } pending) continue;
                _chipPending[p] = null;
                bool hit = false;
                if (events != null)
                    for (int i = 0; i < events.Count && !hit; i++)
                        hit = events[i].Player == p && events[i].Amount > 0
                              && events[i].Kind is DuelEventKind.Damage or DuelEventKind.Cost or DuelEventKind.Recover;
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
                LandHit(hit.Player, hit.Kind, hit.Amount, hit.Why);
            }
        }

        /// <summary>Places a number for time <paramref name="now"/>: 0-0.12 pop 1.5 to 1, hold, 0.70-0.90 shrink onto the chip.</summary>
        private void StepHit(LpHit hit, float now)
        {
            float u = Mathf.Clamp01((now - hit.Start) / Mathf.Max(0.0001f, hit.Duration)) * HitEnd; // the design's seconds at tempo 1
            bool calm = FxSettings.ReducedMotion && DebugStage1Mutant != "motion";
            float scale = 1, slide = 0;
            if (!calm)
            {
                if (u < HitPop) scale = Mathf.LerpUnclamped(1.5f, 1f, EaseOutBack(u / HitPop));
                else if (u > HitHold)
                {
                    float k = Mathf.Clamp01((u - HitHold) / (HitEnd - HitHold));
                    scale = Mathf.Lerp(1f, 16f / hit.Size, k);
                    slide = HitSlide * k;
                }
            }
            hit.Scale = scale;
            hit.Slide = slide;
            if (DebugStage1Mutant == "midfield")
            {
                // As the old floater stood: mid-field on the player's side.
                hit.Rt.anchoredPosition = PlayerSide(hit.Player) + new Vector2(0, hit.Player == 0 ? 40 : -40);
                hit.Rt.localScale = Vector3.one * scale;
                return;
            }
            // Its left edge at the chip's (read each frame: the LP number's width changes as it rolls), centred at y -104.
            // With Reduced motion it stays where it began instead (no drift as the number rolls).
            if (float.IsNaN(hit.StillX)) hit.StillX = _chip[hit.Player].anchoredPosition.x;
            float x = calm ? hit.StillX : _chip[hit.Player].anchoredPosition.x;
            // The pop grows it about its middle: lifted as much as it grows past the LP bar's top, so nothing it draws (glyphs,
            // outline, shadow) touches the bar (JAK-126; at 1920x1080 the 1.5 pop grazed it). `grazebar`: a check's mutant leaves it where it was.
            // While it pops, its outline and shadow count too. Settled (from the pop's end) only its glyphs do: at scale 1 a
            // 62-size number with its shadow is taller than the room between the bar and the name tab, and the name tab wins.
            // Reduced motion: no pop, so it never moves (it stays where it settles).
            float effects = u < HitPop && !calm ? Mathf.Clamp01((HitPop - u) / (HitPop * 0.25f)) : 0;
            float lift = DebugStage1Mutant == "grazebar" ? 0 : Mathf.Max(0, BarTop + BarGap - (HitY + scale * (hit.GlyphBottom - effects * hit.EffectBelow)));
            hit.Rt.anchoredPosition = new Vector2(x + slide, HitY + lift); // plate space, as the chip's
            hit.Rt.localScale = Vector3.one * scale;
        }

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
                if (hit.Player == p && hit.Rt != null && hit.Text.color.a > 0.01f)
                    list.Add(("big", hit.Text.text, GlyphRect(hit.Text), hit.Text.color.a, hit.Scale));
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
        /// 0: the pop's peak, scale 1.5), laid out now, with what they draw on screen (glyphs, outline, shadow) and scale. The next frame carries on from there.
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
        }

        /// <summary>For checks: plate <paramref name="p"/>'s pane, LP number (its glyphs), name tab and turn tag, on screen.</summary>
        public (Rect pane, Rect lp, Rect nameTab, Rect turnTag) DebugPlateRects(int p) =>
            (ScreenRect(_pane[p]), GlyphRect(_lifePoints[p]), ScreenRect(_nameTab[p].rectTransform), ScreenRect((RectTransform)_turnTag[p].transform));

        /// <summary>A rect's box on screen (the board's canvas is an overlay: world space is screen space).</summary>
        internal static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(Mathf.Min(corners[0].x, corners[2].x), Mathf.Min(corners[0].y, corners[2].y),
                Mathf.Max(corners[0].x, corners[2].x), Mathf.Max(corners[0].y, corners[2].y));
        }

        /// <summary>The glyphs a text drew, on screen (its rect when it has drawn none yet).</summary>
        internal static Rect GlyphRect(Text text)
        {
            var verts = text.cachedTextGenerator.verts;
            if (verts.Count == 0) return ScreenRect(text.rectTransform);
            float unit = 1f / Mathf.Max(0.0001f, text.pixelsPerUnit);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var v in verts)
            {
                var w = text.rectTransform.TransformPoint(v.position * unit);
                min = Vector2.Min(min, w);
                max = Vector2.Max(max, w);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Draws a panel's name tab, LP tag, number, bar and defeat state from the LP shown now.</summary>
        private void DrawPanel(int p, string lp)
        {
            // The name: the duelist in play (in a tag duel, the partner waits in the round chip).
            var name = _names[p];
            var amp = name.IndexOf(" & ", StringComparison.Ordinal);
            var who = amp > 0 ? name.Substring(0, amp) : name;
            if (DebugStage1Mutant == "longname") // the name as it was: sized by its length, never cut (a long one left the plate)
                _plateName[p].text = who.Length > 18 ? $"<size=18>{who}</size>" : who.Length > 13 ? $"<size=22>{who}</size>" : who;
            else FitPlateName(p, who);
            float tab = Mathf.Min(_plateName[p].preferredWidth + 30, 260);
            _nameTab[p].rectTransform.sizeDelta = new Vector2(tab, 36);
            _nameTab[p].SetPoints(Slanted(tab, 36, 10));
            _nameTab[p].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _nameTab[p].rectTransform.anchoredPosition = new Vector2(-176 + tab / 2, -60);
            _lifePoints[p].text = lp;

            float shown = Mathf.Max(0, _lpShown[p]);
            float trail = Mathf.Max(_lpTrail[p], shown);
            // A full bar is the duel's starting LP, in eight equal segments (1,000 each from 8,000).
            float scale = Mathf.Max(1, _lpScale[p]), segment = scale / Segments;
            float frac = Mathf.Clamp01(_lpTarget[p] / scale);
            // Danger steps: the side's color above half, amber at half or less, red with stripes at a quarter or less.
            var color = frac > 0.5f ? (p == 1 ? OpponentHealthy : _plateAccent[p]) : frac > 0.25f ? Amber : Danger;
            bool quarter = frac <= 0.25f && _lpTarget[p] > 0;
            for (int i = 0; i < Segments; i++)
            {
                float lit = Mathf.Clamp01((shown - i * segment) / segment), behind = Mathf.Clamp01((trail - i * segment) / segment);
                _segFill[p][i].rectTransform.sizeDelta = new Vector2(SegmentWidth * lit, 0);
                _segTrail[p][i].rectTransform.sizeDelta = new Vector2(SegmentWidth * behind, 0);
                _segFill[p][i].color = new Color(color.r, color.g, color.b, _segFill[p][i].color.a);
                _segStripes[p][i].enabled = quarter;
            }
            // At 1,000 or less the tag says so (with a mark, not only a color); elsewhere it reads "LP" in the bar's color.
            bool low = _lpTarget[p] > 0 && _lpTarget[p] <= 1000;
            _lpTag[p].text = low ? "! Low" : "LP";
            float tagWidth = low ? 64 : 44;
            var tagRt = (RectTransform)_lpTag[p].transform.parent;
            tagRt.sizeDelta = new Vector2(tagWidth, 26);
            tagRt.anchoredPosition = new Vector2(-177 + tagWidth / 2, -102);
            _lpTagEdge[p].rectTransform.sizeDelta = new Vector2(tagWidth, 26);
            _lpTagEdge[p].SetPoints(Slanted(tagWidth, 26, 6));
            _lpTag[p].color = low ? Danger : color;
            _lpTagEdge[p].color = low ? Danger : color;
            ((RectTransform)_lifePoints[p].transform).anchoredPosition = new Vector2(-177 + tagWidth + 10, -102);
            _chip[p].anchoredPosition = new Vector2(-177 + tagWidth + 10 + TabularDigits.PreferredWidth(_lifePoints[p]) + 4, -102);
            // Defeat: the portrait greys and the panel cracks.
            bool defeated = _lpTarget[p] <= 0 && _lpShown[p] <= 0.5f;
            _crack[p].SetActive(defeated);
            if (_portraitBase[p] is RawImage portrait && portrait != null)
                portrait.color = defeated ? new Color(0.42f, 0.42f, 0.46f, 1) : Color.white;
        }

        /// <summary>The room for a plate's name: from x -162 to 68, so its tab (+30) ends before the Turn tag (x 92).</summary>
        private const float NameRoom = 230;
        private readonly string?[] _plateNameFitted = new string?[2];

        /// <summary>
        /// A plate's name on one line in its room: its size by length as before (Heading, 22 past 13 letters, 18 past 18), then
        /// smaller to the floor, then cut with "…" (JAK-127: a 52-letter name ran past the plate and under the Turn tag).
        /// Fitted once per name (DrawPanel runs every frame of an LP roll).
        /// </summary>
        private void FitPlateName(int p, string who)
        {
            var t = _plateName[p];
            if (_plateNameFitted[p] == who && t.rectTransform.sizeDelta.x == NameRoom) return;
            _plateNameFitted[p] = who;
            t.rectTransform.sizeDelta = new Vector2(NameRoom, t.rectTransform.sizeDelta.y);
            int heading = UiTheme.Size(TextRole.Heading);
            t.resizeTextForBestFit = false;
            t.fontSize = who.Length > 18 ? Mathf.Min(heading, 18) : who.Length > 13 ? Mathf.Min(heading, 22) : heading;
            t.text = who;
            Ui.OneLine(t, UiTheme.Floor);
        }

        /// <summary>Each frame: the change chip fades, low LP pulses, and the active panel is lit while the other dims.</summary>
        private void UpdatePanels()
        {
            bool calm = FxSettings.ReducedMotion;
            for (int p = 0; p < 2; p++)
            {
                if (_plateRoot[p] == null) continue;
                if (_chipFade[p].alpha > 0 && Time.unscaledTime > _chipUntil[p])
                    _chipFade[p].alpha = Mathf.MoveTowards(_chipFade[p].alpha, 0, Time.unscaledDeltaTime * 3);
                bool low = _lpTarget[p] > 0 && _lpTarget[p] <= 1000;
                float pulse = low && !calm ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.5f)) : 1;
                foreach (var fill in _segFill[p]) { var c = fill.color; c.a = pulse; fill.color = c; }
                bool active = _activePanel == p;
                _turnTag[p].SetActive(active);
                if (active) _turnText[p].text = HumanSeat < 0 ? "Turn" : p == HumanSeat ? YourSideTurn(p) : "Their turn";
                float target = _activePanel < 0 || active ? 1 : 0.8f;
                _plateFade[p].alpha = calm ? target : Mathf.MoveTowards(_plateFade[p].alpha, target, Time.unscaledDeltaTime * 2);
            }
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
