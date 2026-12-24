using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// A Gauge &amp; Gilt slab: two clear halves round the card, the card in a recessed well and the parchment label in its
    /// own well at the bottom, with the grade in a flat-top hexagonal gauge on the label's left, our hologram sticker on its
    /// right (docs/dev/SLAB-LOOK-SPEC-2026-11-07.md). Back to front: a soft drop shadow, the wells' floors, the card, the
    /// label, then the glass (<see cref="SlabGlass"/>): the case's edges, reflections and side, drawn over everything.
    /// Full (the reading view, the desk's and van's detail panes at 0.62, the reveal), Reveal and Compact (the harness
    /// only so far). Grid tiles get a static case instead (<see cref="Rim"/> under the card, <see cref="RimGlass"/> over it).
    /// Never on the board.
    /// </summary>
    public static class SlabView
    {
        /// <summary>Full, Compact and Reveal are built one at a time (<see cref="Create"/>); Shelf (a stand on the Champion's
        /// shelf) and Case (a slab case page) are pooled (<see cref="Pocketed"/>), with a shared static glass.</summary>
        public enum Size { Full, Compact, Reveal, Shelf, Case }

        /// <summary>The reveal's stages: the label sealed, then the number stamped into the gauge, then printed.</summary>
        public enum LabelStage { Sealed, Number, Printed }

        /// <summary>A size's measures (layout px at the 1920x1080 reference, from the case's centre, y up).</summary>
        private sealed class Shape
        {
            public Vector2 Case, Card, CardAt, LabelWell, LabelWellAt;
            public float Radius, Bevel, Margin, LabelInset, LabelRadius;
            public Vector2 ShadowOffset, SideOffset;
            public float ShadowBlur, ShadowAlpha, Crest, WellBand, Contact, Pad;
            public bool Fringe, Bands, RidgeDark;
            public int Scuffs;
            public float CardRadius => 0.028f * Card.y; // the card's own rounded corners (CardFoil)
        }

        private static readonly Shape FullShape = new Shape
        {
            Case = new Vector2(360, 586), Radius = 12, Bevel = 6, Card = new Vector2(332, 484), CardAt = new Vector2(0, 37), Margin = 4,
            LabelWell = new Vector2(340, 68), LabelWellAt = new Vector2(0, -249), LabelInset = 2, LabelRadius = 3,
            ShadowOffset = new Vector2(0, -10), ShadowBlur = 18, ShadowAlpha = 0.5f, SideOffset = new Vector2(3, -4),
            Crest = 1.5f, WellBand = 2, Contact = 3, Pad = 6, Fringe = true, Bands = true, RidgeDark = true, Scuffs = 7,
        };

        private static readonly Shape RevealShape = new Shape
        {
            Case = new Vector2(184, 268), Radius = 8, Bevel = 4, Card = new Vector2(143, 208), CardAt = new Vector2(0, 19), Margin = 3,
            LabelWell = new Vector2(168, 33), LabelWellAt = new Vector2(0, -109.5f), LabelInset = 2, LabelRadius = 2,
            ShadowOffset = new Vector2(0, -6), ShadowBlur = 10, ShadowAlpha = 0.45f, SideOffset = new Vector2(2, -3),
            Crest = 1, WellBand = 1.5f, Contact = 2, Pad = 4, Fringe = true, Bands = true, RidgeDark = true, Scuffs = 4,
        };

        private static readonly Shape CompactShape = new Shape
        {
            Case = new Vector2(121, 176), Radius = 6, Bevel = 3, Card = new Vector2(94, 137), CardAt = new Vector2(0, 13.5f), Margin = 2,
            LabelWell = new Vector2(113, 24), LabelWellAt = new Vector2(0, -72), LabelInset = 1, LabelRadius = 1.5f,
            ShadowOffset = new Vector2(0, -4), ShadowBlur = 6, ShadowAlpha = 0.4f, SideOffset = new Vector2(1, -2),
            Crest = 1, WellBand = 1, Contact = 1.5f, Pad = 3, Fringe = false, Bands = false, RidgeDark = false, Scuffs = 0,
        };

        /// <summary>A slab case page's slab (ALBUM-NEXT-ART 2.1): the Reveal shape x 1.185, no scuffs.</summary>
        private static readonly Shape CaseShape = new Shape
        {
            Case = new Vector2(218, 318), Radius = 9, Bevel = 5, Card = new Vector2(170, 246), CardAt = new Vector2(0, 22), Margin = 3.5f,
            LabelWell = new Vector2(199, 39), LabelWellAt = new Vector2(0, -130), LabelInset = 2, LabelRadius = 2.5f,
            ShadowOffset = new Vector2(0, -7), ShadowBlur = 12, ShadowAlpha = 0.45f, SideOffset = new Vector2(2, -3),
            Crest = 1.2f, WellBand = 1.8f, Contact = 2.4f, Pad = 5, Fringe = true, Bands = true, RidgeDark = true, Scuffs = 0,
        };

        /// <summary>A stand's slab on the Champion's shelf (ALBUM-NEXT-ART 2.4): case 152x222, no name on the label.</summary>
        private static readonly Shape ShelfShape = new Shape
        {
            Case = new Vector2(152, 222), Radius = 7, Bevel = 3.5f, Card = new Vector2(118, 172), CardAt = new Vector2(0, 15.5f), Margin = 2.5f,
            LabelWell = new Vector2(142, 28), LabelWellAt = new Vector2(0, -91), LabelInset = 1.5f, LabelRadius = 2,
            ShadowOffset = new Vector2(0, -5), ShadowBlur = 9, ShadowAlpha = 0.42f, SideOffset = new Vector2(2, -2),
            Crest = 1, WellBand = 1.3f, Contact = 1.8f, Pad = 4, Fringe = true, Bands = false, RidgeDark = true, Scuffs = 0,
        };

        private static Shape ShapeOf(Size size) => size switch
        {
            Size.Full => FullShape, Size.Reveal => RevealShape, Size.Case => CaseShape, Size.Shelf => ShelfShape, _ => CompactShape,
        };

        /// <summary>A size's case (layout px), for callers that lay pockets out round it.</summary>
        public static Vector2 CaseSize(Size size) => ShapeOf(size).Case;

        // House colours: parchment and umber, gilt rules; the label never changes colour by grade.
        private static readonly Color Parchment = Ui.Hex("#EFE6D2"), Rule = Ui.Hex("#A8823A"), Ring = Ui.Hex("#C9A04A"), RingFlash = Ui.Hex("#F6DE8E");
        private static readonly Color Umber = Ui.Hex("#2B2118"), Brown = Ui.Hex("#4A3B28"), House = Ui.Hex("#6B5226"), Numeral = Ui.Hex("#F3E3B5");

        /// <summary>The certificate number on a Full label, from the copy's seed (stable per copy): "No. 4417-0293".</summary>
        public static string CertNumber(CardCopy copy)
        {
            uint h = Hash.Mix(copy.Seed, 0xCE47u, (uint)copy.Code);
            return $"No. {h % 10000:0000}-{h / 10000 % 10000:0000}";
        }

        /// <summary>
        /// The label's words, for checks and screen readers: "GAUGE &amp; GILT · GRADE 9 MINT · Pot of Greed · LOB-119", and
        /// the cert number where it's printed (Full).
        /// </summary>
        public static string LabelText(CardCopy copy, CardInfo? info, string setCode, Size size = Size.Full) =>
            $"GAUGE & GILT · GRADE {copy.Slab} {Grades.Word(copy.Slab).ToUpperInvariant()} · {info?.Name ?? copy.Code.ToString()}"
            + (setCode.Length > 0 ? $" · {setCode}" : "") + (size == Size.Full ? $" · {CertNumber(copy)}" : "");

        /// <summary>Builds a slab centered at <paramref name="center"/>. <paramref name="sealedLabel"/>: the label not yet printed (the reveal stamps it).</summary>
        /// <paramref name="scale"/>: the case's own scale (set before its card and label are drawn, so both fit their size
        /// on screen from the start).
        public static RectTransform Create(Transform parent, Vector2 center, Size size, CardCopy copy, CardInfo? info, string setCode, bool sealedLabel = false,
            float scale = 1, uint cover = 0)
        {
            var s = ShapeOf(size);
            var root = Ui.Placed("Slab", parent, center, s.Case);
            root.localScale = new Vector3(scale, scale, 1);
            var black = new Color(0, 0, 0, s.ShadowAlpha);
            // The room's overhead light: a soft shadow under the case (static; it doesn't follow the pointer).
            Sliced(root, "Shadow", s.ShadowOffset, s.Case + 2 * s.ShadowBlur * Vector2.one, SlabTextures.RoundRect(s.Radius, s.ShadowBlur, black));
            // The wells' floors: only the margin ring shows round the card (the recess, dark through its rounded corners).
            var well = s.Card + 2 * s.Margin * Vector2.one;
            Sliced(root, "WellFloor", s.CardAt, well, SlabTextures.RoundRect(s.CardRadius + s.Margin, 0, new Color(0.024f, 0.031f, 0.047f, 0.6f)));
            Sliced(root, "LabelWellFloor", s.LabelWellAt, s.LabelWell, SlabTextures.RoundRect(s.LabelRadius, 0, new Color(0.024f, 0.031f, 0.047f, 0.45f)));

            // The card.
            var art = Ui.Placed("Art", root, s.CardAt, s.Card).gameObject.AddComponent<RawImage>();
            art.raycastTarget = false;
            // The picture (Full is big enough for the whole one), else the plain card at the slab's size.
            // (At its size on screen: CardFace.Draw reads the case's scale; LabelFit draws it again when that settles elsewhere.)
            CardFace.Draw(art, copy.Code, info, s.Card, full: size == Size.Full);
            CardFoil.Apply(art, info, copy.Rarity, 1f, copy.Look, cover); // cover: a key for a prize run (the Album's sweep)

            // The label, flat print in its well.
            var label = Ui.Placed("Label", root, s.LabelWellAt, s.LabelWell - 2 * s.LabelInset * Vector2.one);
            Ui.Image(label, Parchment).raycastTarget = false;

            // The glass over it all, the case's side included (the quad reaches a little past the case for it).
            var glassRt = Ui.Placed("Glass", root, Vector2.zero, s.Case + 2 * s.Pad * Vector2.one);
            var glass = glassRt.gameObject.AddComponent<RawImage>();
            glass.raycastTarget = false;
            glass.texture = SlabTextures.Sticker;
            var slabGlass = glassRt.gameObject.AddComponent<SlabGlass>();
            slabGlass.Size = size;
            if (SlabGlass.LoadShader() is Shader shader)
            {
                var material = new Material(shader) { name = "Slab glass" };
                Measure(material, s, size);
                slabGlass.Init(size, glass, (RectTransform)art.transform, s.Case, material, copy.Seed);
                slabGlass.Follow(art.GetComponent<CardFoil>());
            }
            else glass.enabled = false;
            SetLabel(root, copy, info, setCode, sealedLabel ? LabelStage.Sealed : LabelStage.Printed);
            var fitter = root.GetComponent<LabelFit>();
            fitter.CardSize = s.Card;
            fitter.FullPicture = size == Size.Full;
            return root;
        }

        /// <summary>The case's measures into its glass material (case px from the centre).</summary>
        private static void Measure(Material m, Shape s, Size size)
        {
            Vector4 Rect(Vector2 at, Vector2 size) => new Vector4(at.x - size.x / 2, at.y - size.y / 2, at.x + size.x / 2, at.y + size.y / 2);
            m.SetVector("_CaseSize", new Vector4(s.Case.x, s.Case.y, s.Radius, s.Bevel));
            m.SetVector("_CardRect", Rect(s.CardAt, s.Card));
            m.SetVector("_CardWell", Rect(s.CardAt, s.Card + 2 * s.Margin * Vector2.one));
            m.SetVector("_LabelWell", Rect(s.LabelWellAt, s.LabelWell));
            // The card's name bar: 4.5% to 12.5% of the card's height from its top, the card's width.
            float top = s.CardAt.y + s.Card.y / 2;
            m.SetVector("_NameStrip", new Vector4(s.CardAt.x - s.Card.x / 2, top - 0.125f * s.Card.y, s.CardAt.x + s.Card.x / 2, top - 0.045f * s.Card.y));
            // The label's text column (the grade, the house, the cert and the name): glare and scuffs never cross it.
            var l = LayoutOf(size);
            float labelHalf = (s.LabelWell.y - 2 * s.LabelInset) / 2;
            m.SetVector("_LabelText", new Vector4(s.LabelWellAt.x + l.From, s.LabelWellAt.y - labelHalf, s.LabelWellAt.x + l.To, s.LabelWellAt.y + labelHalf));
            m.SetVector("_Radii", new Vector4(s.CardRadius, s.CardRadius + s.Margin, s.LabelRadius, s.Crest));
            m.SetVector("_Bands", new Vector4(s.WellBand, s.Contact, s.Fringe ? 1 : 0, s.Bands ? 1 : 0));
            m.SetVector("_Side", new Vector4(s.Pad, s.SideOffset.x, s.SideOffset.y, 0));
            m.SetFloat("_ScuffCount", s.Scuffs);
            m.SetFloat("_RidgeDark", s.RidgeDark ? 1 : 0);
            m.SetVector("_StickerRect", Vector4.zero);
            m.SetFloat("_Glint", -1);
            m.SetFloat("_StickerFlash", 0);
        }

        // ---- The label --------------------------------------------------------------------------------------

        /// <summary>
        /// A size's label layout: the gauge (size, ring width, x), the number's size, the text column (x from, x to), the
        /// sticker (size, x; zero: none) and the rules' width.
        /// </summary>
        private readonly struct LabelLayout
        {
            public readonly Vector2 Gauge, Sticker;
            public readonly float Ring, GaugeX, From, To, StickerX, Rules;
            public readonly int Number;

            public LabelLayout(Vector2 gauge, float ring, float gaugeX, int number, float from, float to, Vector2 sticker, float stickerX, float rules)
            {
                Gauge = gauge; Ring = ring; GaugeX = gaugeX; Number = number; From = from; To = to; Sticker = sticker; StickerX = stickerX; Rules = rules;
            }
        }

        private static LabelLayout LayoutOf(Size size) => size switch
        {
            Size.Full => new LabelLayout(new Vector2(58, 50), 2.5f, -132, 28, -95, 121, new Vector2(34, 39), 145, 2),
            Size.Reveal => new LabelLayout(new Vector2(29, 25), 1.5f, -63.5f, 15, -44, 56, new Vector2(17, 20), 69.5f, 1),
            Size.Case => new LabelLayout(new Vector2(34, 30), 1.8f, -77.5f, 18, -57, 70, new Vector2(20, 24), 84, 1),
            Size.Shelf => new LabelLayout(new Vector2(28, 24), 1.5f, -53.5f, 19, -37, 66, Vector2.zero, 0, 1),
            _ => new LabelLayout(new Vector2(23, 20), 1.5f, -42, 11, -26, 52, Vector2.zero, 0, 1),
        };

        private static float Need(int least) => Mathf.Ceil(least * 1.22f);

        /// <summary>The label's rows, top to bottom: (name, words, max, min, colour, strong, keep: higher drops first).</summary>
        private static List<(string name, string text, int max, int min, Color color, bool strong, int keep)> Rows(Size size, LabelStage stage, CardCopy copy, CardInfo? info, string setCode)
        {
            string word = Grades.Word(copy.Slab).ToUpperInvariant();
            var rows = new List<(string name, string text, int max, int min, Color color, bool strong, int keep)>();
            if (stage != LabelStage.Printed)
            {
                var (seal, max, min) = size switch { Size.Full => ("SEALED · GAUGE & GILT", 14, 10), Size.Reveal => ("SEALED", 11, 9), _ => ("SEALED", 9, 8) };
                rows.Add(("Seal", seal, max, min, House, true, 0));
            }
            else if (size == Size.Full)
            {
                // The house drops first, then the grade (the gauge still shows its number); the name never drops: it cuts.
                rows.Add(("House", "GAUGE & GILT", 10, 10, House, true, 2));
                rows.Add(("Grade", $"{word} {Grades.Glyph(copy.Slab)}", 18, 13, Umber, true, 1));
                rows.Add(("Name", (info?.Name ?? "") + (setCode.Length > 0 ? $" · {setCode}" : ""), 12, 9, Brown, false, 0));
            }
            else if (size == Size.Reveal)
            {
                rows.Add(("Grade", $"{word} {Grades.Glyph(copy.Slab)}", 12, 9, Umber, true, 0));
                rows.Add(("House", "GAUGE & GILT", 9, 9, House, true, 2));
            }
            else rows.Add(("Grade", word, 10, 8, Umber, true, 0));
            return rows;
        }

        /// <summary>The rows that fit the label at the floor (each row's least size and its line's height; the highest keep
        /// drops first, the last never), with their least and largest sizes, and how much the largest squeeze to fit.</summary>
        private static List<((string name, string text, int max, int min, Color color, bool strong, int keep) r, int min, int max)> KeptRows(
            List<(string name, string text, int max, int min, Color color, bool strong, int keep)> rows, int floor, float avail, out float squeeze)
        {
            var kept = rows.Select(r => (r, min: Mathf.Max(r.min, floor), max: Mathf.Max(r.max, floor))).ToList();
            while (kept.Count > 1 && kept.Sum(k => Need(k.min)) > avail) kept.Remove(kept.OrderByDescending(k => k.r.keep).First());
            float total = kept.Sum(k => Need(k.max));
            squeeze = Mathf.Min(1, avail / Mathf.Max(1, total));
            return kept;
        }

        private static string KeptKey<T>(List<(T r, int min, int max)> kept) where T : struct =>
            string.Join(",", kept.Select(k => $"{k.min}-{k.max}"));

        /// <summary>The label's layout at <paramref name="pxPerUnit"/>: which rows, at which sizes (LabelFit lays it out
        /// again only when this changes; otherwise each text fits itself).</summary>
        internal static string LabelKey(RectTransform slab, CardCopy copy, CardInfo? info, string setCode, LabelStage stage, float pxPerUnit)
        {
            var label = (RectTransform)slab.Find("Label");
            var glass = slab.GetComponentInChildren<SlabGlass>();
            var size = glass != null ? glass.Size : Size.Full;
            var l = LayoutOf(size);
            var kept = KeptRows(Rows(size, stage, copy, info, setCode), CardText.LeastFor(pxPerUnit, CardText.NameFloor), label.sizeDelta.y - 2 * l.Rules - 2, out _);
            return string.Join(",", kept.Select(k => k.r.name)) + "|" + KeptKey(kept);
        }

        /// <summary>
        /// Prints a slab's label at a stage (rebuilding only the label's children, so the glass and its light run on):
        /// Sealed (the gauge empty), Number (stamped into the gauge, the label still sealed), Printed (the grade, the house,
        /// the cert and the card's name, and the sticker). Text never leaves its row: each row shrinks to its minimum size,
        /// and the name row then ends in "…".
        /// </summary>
        public static void SetLabel(RectTransform slab, CardCopy copy, CardInfo? info, string setCode, LabelStage stage)
        {
            var label = (RectTransform)slab.Find("Label");
            var glass = slab.GetComponentInChildren<SlabGlass>();
            var size = glass != null ? glass.Size : Size.Full;
            // The label is drawn at the case's scale, like a card face: its words keep the card's floor of 7 px on screen
            // (docs/dev/TYPE-AND-FONTS-SPEC-2026-11-21.md section 2); a row that can't is dropped (the cert, then the house),
            // the grade and the name cut with "…". Fitted again when the case's size on screen changes (LabelFit).
            if (!slab.TryGetComponent<LabelFit>(out var fit)) fit = slab.gameObject.AddComponent<LabelFit>();
            fit.Copy = copy;
            fit.Info = info;
            fit.SetCode = setCode;
            fit.Stage = stage;
            float pxPerUnit = LabelFit.PxPerUnit(label);
            fit.Fitted = pxPerUnit;
            int floor = CardText.LeastFor(pxPerUnit, CardText.NameFloor);
            // What's there already is moved and resized, not built again (a rescale keeps its texts); what's no longer
            // needed goes at the end.
            var old = new Dictionary<string, RectTransform>();
            foreach (RectTransform c in label) old[c.name] = c;
            RectTransform Spot(string name, Vector2 at, Vector2 sz)
            {
                if (!old.Remove(name, out var rt)) return Ui.Placed(name, label, at, sz);
                rt.gameObject.SetActive(true);
                rt.anchoredPosition = at;
                rt.sizeDelta = sz;
                return rt;
            }
            void Plate(string name, Vector2 at, Vector2 sz, Color color, Sprite? sprite = null)
            {
                var rt = Spot(name, at, sz);
                var image = rt.GetComponent<Image>();
                if (image == null) image = Ui.Image(rt, color);
                image.color = color;
                image.raycastTarget = false;
                if (sprite != null) image.sprite = sprite;
            }
            Text Row(string name, Vector2 at, Vector2 sz, string text, int max, int min, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
            {
                var rt = Spot(name, at, sz);
                var t = rt.GetComponent<Text>();
                if (t == null) t = Text(rt, text, max, min, color, anchor);
                t.text = text;
                t.color = color;
                t.alignment = anchor;
                return t;
            }
            var l = LayoutOf(size);
            var w = label.sizeDelta.x;
            float half = label.sizeDelta.y / 2;
            Plate("RuleTop", new Vector2(0, half - l.Rules / 2), new Vector2(w, l.Rules), Rule);
            Plate("RuleBottom", new Vector2(0, -half + l.Rules / 2), new Vector2(w, l.Rules), Rule);
            // The gauge: a flat-top hexagon, a gold ring round a dark centre, the number on it.
            var at = new Vector2(l.GaugeX, 0);
            Plate("Gauge", at, l.Gauge, Ring, SlabTextures.Hexagon);
            Plate("GaugeInner", at, new Vector2(l.Gauge.x - 2 * l.Ring * 1.155f, l.Gauge.y - 2 * l.Ring), Umber, SlabTextures.Hexagon);
            int numberSize = Mathf.Max(l.Number, Mathf.Min(floor, Mathf.FloorToInt(l.Gauge.y / 1.2f)));
            var number = Row("Number", at, l.Gauge, stage == LabelStage.Sealed ? "" : copy.Slab.ToString(), numberSize, numberSize, Numeral, TextAnchor.MiddleCenter);
            Typography.Strong(number);

            float colW = l.To - l.From, colX = (l.From + l.To) / 2;
            var kept = KeptRows(Rows(size, stage, copy, info, setCode), floor, label.sizeDelta.y - 2 * l.Rules - 2, out float squeeze);
            fit.Rows = string.Join(",", kept.Select(k => k.r.name)) + "|" + KeptKey(kept);
            float y = (label.sizeDelta.y - 2 * l.Rules - 2) / 2;
            foreach (var (r, min, max) in kept)
            {
                float h = Mathf.Max(Need(min), Need(max) * squeeze);
                var t = Row(r.name, new Vector2(colX, y - h / 2), new Vector2(colW, h), r.text, max, min, r.color);
                if (r.strong) Typography.Strong(t);
                // Text on a slab: the card's floor on screen, fitted again by itself as the case's size on screen changes;
                // a row too long ends in "…" (the name row, the last one kept, never drops).
                var rowFit = CardView.CardTextFit(t, max, cut: true);
                rowFit.MinSize = r.min;
                rowFit.DropWhenShort = r.name != "Name";
                rowFit.Refit(force: true);
                // The cert number shares the house's row, right-aligned, when there's room for both.
                if (r.name == "House" && size == Size.Full)
                {
                    var cert = Row("Cert", new Vector2(colX, y - h / 2), new Vector2(colW, h), CertNumber(copy), max, min, House, TextAnchor.MiddleRight);
                    // The long number sits at its least size, and best fit sets that in whole pixels before the case's own scale,
                    // so the fitter's least could draw a fraction under the card's floor (6.8 px at 1600x1000): its least here
                    // is the first whose whole pixels, scaled, are the floor (JAK-160 fix round).
                    int certMin = CertLeast(cert, Mathf.Max(r.min, CardText.LeastFor(pxPerUnit, CardText.NameFloor)), CardText.NameFloor);
                    float both = WidthAt(t, t.text, min) + WidthAt(cert, cert.text, Mathf.Max(min, certMin)) + 8;
                    cert.gameObject.SetActive(both <= colW);
                    var certFit = CardView.CardTextFit(cert, max, cut: false);
                    certFit.MinSize = certMin;
                    certFit.Refit(force: true);
                }
                y -= h;
            }
            CardView.CardTextFit(number, numberSize, cut: false).Refit(force: true);
            foreach (var gone in old.Values)
            {
                gone.SetParent(null, false);
                Object.Destroy(gone.gameObject);
            }

            // The sticker (in the glass, so it takes the light): printed labels at Full and Reveal only.
            if (glass != null)
                glass.SetSticker(stage == LabelStage.Printed && l.Sticker.x > 0 ? StickerRect(slab, label, l, 1) : Vector4.zero);
        }

        /// <summary>
        /// The least font size (layout units) at which a label text draws at <paramref name="floorPx"/> screen pixels or more:
        /// best fit picks whole pixels at fontSize × pixelsPerUnit, then the text's scale against its canvas shrinks them.
        /// </summary>
        private static int CertLeast(Text t, int least, float floorPx)
        {
            var canvas = t.canvas != null ? t.canvas.rootCanvas : null;
            if (canvas == null) return least;
            float ppu = t.pixelsPerUnit, rel = canvas.transform.lossyScale.y > 0 ? t.rectTransform.lossyScale.y / canvas.transform.lossyScale.y : 1;
            while (least < 200 && Mathf.Floor(least * ppu + 0.0001f) * rel < floorPx - 0.01f) least++;
            return least;
        }

        /// <summary>A slab's label fitted again when the case's size on screen changes (a scaled detail, a reveal growing).</summary>
        public sealed class LabelFit : MonoBehaviour
        {
            public CardCopy Copy = null!;
            public CardInfo? Info;
            public string SetCode = "";
            public LabelStage Stage;
            public float Fitted;
            /// <summary>The rows laid out and their sizes (see <see cref="LabelKey"/>).</summary>
            public string Rows = "";
            private float _seen, _since;

            /// <summary>Screen pixels per label unit: the canvas's scale times the case's own.</summary>
            public static float PxPerUnit(RectTransform label)
            {
                var canvas = label.GetComponentInParent<Canvas>();
                if (canvas == null) return 1;
                var root = canvas.rootCanvas;
                float rel = root.transform.lossyScale.y > 0 ? label.lossyScale.y / root.transform.lossyScale.y : 1;
                return root.scaleFactor * rel;
            }

            /// <summary>The card's size in the case and whether it shows the whole picture (to draw a plain face again).</summary>
            public Vector2 CardSize;
            public bool FullPicture;

            private void LateUpdate()
            {
                if (Copy == null || transform.Find("Label") is not RectTransform label) return;
                float now = PxPerUnit(label);
                // Only once the scale has settled (a reveal growing, a panel sliding in): a quarter second unchanged.
                if (Mathf.Abs(now - _seen) > 0.001f * Mathf.Max(0.01f, now)) { _seen = now; _since = Time.unscaledTime; return; }
                if (Time.unscaledTime - _since < 0.25f) return;
                if (Mathf.Abs(now - Fitted) <= 0.02f * Mathf.Max(0.01f, Fitted)) return;
                Fitted = now;
                // A plain card in the case is drawn again for its size on screen (a scaled detail: its variant and floors,
                // section 2). A picture stays as it is.
                if (CardSize.x > 0 && transform.Find("Art") is Transform artT && artT.TryGetComponent<RawImage>(out var art) && CardFace.IsPlain(art.texture))
                {
                    CardFace.Draw(art, Copy.Code, Info, CardSize, full: FullPicture);
                    CardFoil.Apply(art, Info, Copy.Rarity, 1f, Copy.Look, art.GetComponent<CardFoil>()?.Cover ?? 0); // a prize run's key kept
                }
                // The label is laid out again only when its rows or their sizes change; else its texts (CardText) have
                // fitted themselves already.
                if (LabelKey((RectTransform)transform, Copy, Info, SetCode, Stage, now) != Rows)
                    SetLabel((RectTransform)transform, Copy, Info, SetCode, Stage);
            }
        }

        /// <summary>The sticker's rect in case px, scaled about its centre (the reveal pops it in from 1.15).</summary>
        private static Vector4 StickerRect(RectTransform slab, RectTransform label, LabelLayout l, float scale)
        {
            var c = label.anchoredPosition + new Vector2(l.StickerX, 0);
            var h = l.Sticker * scale / 2;
            return new Vector4(c.x - h.x, c.y - h.y, c.x + h.x, c.y + h.y);
        }

        /// <summary>Scales a printed slab's sticker (the reveal), 1 at rest.</summary>
        public static void ScaleSticker(RectTransform slab, float scale)
        {
            var glass = slab.GetComponentInChildren<SlabGlass>();
            if (glass == null || glass.Size == Size.Compact) return;
            glass.SetSticker(StickerRect(slab, (RectTransform)slab.Find("Label"), LayoutOf(glass.Size), scale));
        }

        /// <summary>The gauge ring's colour, from the stamp's flash (1) back to gold (0).</summary>
        public static void FlashGauge(RectTransform slab, float flash)
        {
            if (slab.Find("Label/Gauge")?.GetComponent<Image>() is Image ring) ring.color = Color.Lerp(Ring, RingFlash, flash);
        }

        private static void Bar(RectTransform parent, string name, Vector2 at, Vector2 size, Color color) =>
            Ui.Image(Ui.Placed(name, parent, at, size), color).raycastTarget = false;

        private static void Hex(RectTransform parent, string name, Vector2 at, Vector2 size, Color color)
        {
            var image = Ui.Image(Ui.Placed(name, parent, at, size), color);
            image.sprite = SlabTextures.Hexagon;
            image.raycastTarget = false;
        }

        private static void Sliced(RectTransform parent, string name, Vector2 at, Vector2 size, Sprite sprite)
        {
            var image = Ui.Image(Ui.Placed(name, parent, at, size), Color.white);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
        }

        /// <summary>
        /// A label row: wraps (so best fit works) and truncates, shrinking from <paramref name="max"/> to
        /// <paramref name="min"/> to stay on its one line.
        /// </summary>
        private static Text Text(RectTransform parent, string name, Vector2 center, Vector2 size, string text, int max, int min, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft) => Text(Ui.Placed(name, parent, center, size), text, max, min, color, anchor);

        private static Text Text(RectTransform rt, string text, int max, int min, Color color, TextAnchor anchor)
        {
            var t = Ui.Text(rt, text, max, color, anchor);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            if (min < max)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = min;
                t.resizeTextMaxSize = max;
            }
            return t;
        }

        /// <summary>A text's width on one line at a font size (layout units).</summary>
        private static float WidthAt(Text t, string text, int size)
        {
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.fontSize = size;
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t.cachedTextGeneratorForLayout.GetPreferredWidth(text, settings) / t.pixelsPerUnit;
        }

        /// <summary><paramref name="text"/>, or as many of its words as fit on one line at the row's minimum size, then "…".</summary>
        private static string FitOneLine(Text t, string text)
        {
            float room = ((RectTransform)t.transform).sizeDelta.x;
            int min = t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize;
            if (WidthAt(t, text, min) <= room) return text;
            var words = new List<string>(text.Split(' '));
            while (words.Count > 1)
            {
                words.RemoveAt(words.Count - 1);
                var cut = string.Join(" ", words).TrimEnd('·', ' ') + "…";
                if (WidthAt(t, cut, min) <= room) return cut;
            }
            return "…";
        }

        /// <summary>
        /// For the label fit check: each of a slab's label texts, the size best fit settles on (the largest from its max
        /// down that fits on one line) and whether it fits at all: (child, size, width, room, ok).
        /// </summary>
        public static List<(string child, int size, float width, float room, bool ok)> Fit(RectTransform slab)
        {
            var result = new List<(string, int, float, float, bool)>();
            foreach (var t in slab.Find("Label").GetComponentsInChildren<Text>())
            {
                if (t.text.Length == 0) continue;
                float room = ((RectTransform)t.transform).sizeDelta.x;
                int max = t.resizeTextForBestFit ? t.resizeTextMaxSize : t.fontSize, min = t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize;
                int used = min;
                for (int size = max; size >= min; size--)
                    if (WidthAt(t, t.text, size) <= room) { used = size; break; }
                float width = WidthAt(t, t.text, used);
                result.Add((t.name, used, width, room, width <= room + 0.5f));
            }
            return result;
        }

        // ---- Pooled slabs: the Champion's shelf and the slab case (ALBUM-NEXT-ART 2.2) ----------------------------

        /// <summary>
        /// A pooled slab (Shelf or Case size): built once, rebound per copy, never destroyed. Its label is static (plain
        /// Images and Texts sized once per bind for the canvas scale; no <see cref="LabelFit"/>) and its glass uses one
        /// material shared by every pocket of its size (the idle light, no Update). The selected one gets the live glass
        /// (<see cref="SetLive"/>): one <see cref="SlabGlass"/> with its own material, following the card's light.
        /// </summary>
        public sealed class SlabPocket
        {
            public RectTransform Root = null!, Label = null!, ArtRt = null!;
            public RawImage Art = null!, Glass = null!;
            public Text Number = null!, Grade = null!, Name = null!, House = null!;
            public Size Size;
            public CardCopy? Copy;
            public CanvasGroup Group = null!;
            public bool Live;
        }

        private static readonly Dictionary<Size, Material> SharedGlasses = new Dictionary<Size, Material>();
        private static readonly Dictionary<Size, Material> LiveGlasses = new Dictionary<Size, Material>();

        /// <summary>For checks: pockets now holding the live glass (at most 1).</summary>
        public static int DebugLiveGlasses { get; private set; }

        /// <summary>The one static glass material for a pooled size (its measures, the sticker, the idle light), made once.</summary>
        public static Material? SharedGlass(Size size)
        {
            if (SharedGlasses.TryGetValue(size, out var m) && m != null) return m;
            if (SlabGlass.LoadShader() is not Shader shader) return null;
            m = new Material(shader) { name = $"Slab glass ({size}, shared)" };
            MeasurePooled(m, size);
            var s = ShapeOf(size);
            var idle = CardFoil.IdleLight;
            var cardMin = s.CardAt - s.Card / 2;
            m.SetVector("_Light", new Vector4((cardMin.x + idle.x * s.Card.x + s.Case.x / 2) / s.Case.x, (cardMin.y + idle.y * s.Card.y + s.Case.y / 2) / s.Case.y, 0, 0));
            m.SetFloat("_Seed", 0);
            SharedGlasses[size] = m;
            return m;
        }

        private static Material? LiveGlass(Size size)
        {
            if (LiveGlasses.TryGetValue(size, out var m) && m != null) return m;
            if (SlabGlass.LoadShader() is not Shader shader) return null;
            m = new Material(shader) { name = $"Slab glass ({size}, live)" };
            MeasurePooled(m, size);
            LiveGlasses[size] = m;
            return m;
        }

        private static void MeasurePooled(Material m, Size size)
        {
            var s = ShapeOf(size);
            Measure(m, s, size);
            var l = LayoutOf(size);
            if (l.Sticker.x > 0)
            {
                var c = s.LabelWellAt + new Vector2(l.StickerX, 0);
                var h = l.Sticker / 2;
                m.SetVector("_StickerRect", new Vector4(c.x - h.x, c.y - h.y, c.x + h.x, c.y + h.y));
            }
        }

        /// <summary>A pooled slab at <paramref name="center"/> (from the parent's centre), empty until <see cref="Bind"/>.</summary>
        public static SlabPocket Pocketed(Transform parent, Vector2 center, Size size)
        {
            var s = ShapeOf(size);
            var l = LayoutOf(size);
            var p = new SlabPocket { Size = size };
            p.Root = Ui.Placed("PocketSlab", parent, center, s.Case);
            p.Group = p.Root.gameObject.AddComponent<CanvasGroup>();
            p.Group.blocksRaycasts = false;
            Sliced(p.Root, "Shadow", s.ShadowOffset, s.Case + 2 * s.ShadowBlur * Vector2.one, SlabTextures.RoundRect(s.Radius, s.ShadowBlur, new Color(0, 0, 0, s.ShadowAlpha)));
            var well = s.Card + 2 * s.Margin * Vector2.one;
            Sliced(p.Root, "WellFloor", s.CardAt, well, SlabTextures.RoundRect(s.CardRadius + s.Margin, 0, new Color(0.024f, 0.031f, 0.047f, 0.6f)));
            Sliced(p.Root, "LabelWellFloor", s.LabelWellAt, s.LabelWell, SlabTextures.RoundRect(s.LabelRadius, 0, new Color(0.024f, 0.031f, 0.047f, 0.45f)));
            p.ArtRt = Ui.Placed("Art", p.Root, s.CardAt, s.Card);
            p.Art = p.ArtRt.gameObject.AddComponent<RawImage>();
            p.Art.raycastTarget = false;
            p.Label = Ui.Placed("Label", p.Root, s.LabelWellAt, s.LabelWell - 2 * s.LabelInset * Vector2.one);
            Ui.Image(p.Label, Parchment).raycastTarget = false;
            var lw = p.Label.sizeDelta;
            Bar(p.Label, "RuleTop", new Vector2(0, lw.y / 2 - l.Rules / 2), new Vector2(lw.x, l.Rules), Rule);
            Bar(p.Label, "RuleBottom", new Vector2(0, -lw.y / 2 + l.Rules / 2), new Vector2(lw.x, l.Rules), Rule);
            var at = new Vector2(l.GaugeX, 0);
            Hex(p.Label, "Gauge", at, l.Gauge, Ring);
            Hex(p.Label, "GaugeInner", at, new Vector2(l.Gauge.x - 2 * l.Ring * 1.155f, l.Gauge.y - 2 * l.Ring), Umber);
            Text StaticText(string name, Vector2 c, Vector2 sz, int fontSize, Color color, TextAnchor anchor, bool strong)
            {
                var t = Ui.Text(Ui.Placed(name, p.Label, c, sz), "", fontSize, color, anchor);
                t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                if (strong) Typography.Strong(t);
                // Judged by the layout rule at a card's floor in screen pixels (7 px), never refitted (no per-frame work).
                t.gameObject.AddComponent<CardText>();
                return t;
            }
            p.Number = StaticText("Number", at, l.Gauge, l.Number, Numeral, TextAnchor.MiddleCenter, true);
            float colW = l.To - l.From, colX = (l.From + l.To) / 2;
            if (size == Size.Case)
            {
                // Row 1: the grade (left) and the house (right, dropped first); row 2: the card's name, cut with "…".
                float inner = lw.y - 2 * l.Rules - 2;
                p.Grade = StaticText("Grade", new Vector2(colX, inner / 2 - 8), new Vector2(colW, 16), 14, Umber, TextAnchor.MiddleLeft, true);
                p.House = StaticText("House", new Vector2(colX, inner / 2 - 8), new Vector2(colW, 16), 10, House, TextAnchor.MiddleRight, true);
                p.Name = StaticText("Name", new Vector2(colX, inner / 2 - 16 - 7), new Vector2(colW, 14), 12, Brown, TextAnchor.MiddleLeft, false);
            }
            else
            {
                p.Grade = StaticText("Grade", new Vector2(colX, 0), new Vector2(colW, 14), 11, Umber, TextAnchor.MiddleLeft, true);
                p.House = StaticText("House", new Vector2(colX, 0), new Vector2(colW, 12), 10, House, TextAnchor.MiddleRight, true);
                p.Name = StaticText("Name", new Vector2(colX, 0), new Vector2(colW, 12), 12, Brown, TextAnchor.MiddleLeft, false);
                p.House.gameObject.SetActive(false);
                p.Name.gameObject.SetActive(false);
            }
            var glassRt = Ui.Placed("Glass", p.Root, Vector2.zero, s.Case + 2 * s.Pad * Vector2.one);
            p.Glass = glassRt.gameObject.AddComponent<RawImage>();
            p.Glass.raycastTarget = false;
            p.Glass.texture = SlabTextures.Sticker;
            var shared = SharedGlass(size);
            if (shared != null) p.Glass.material = shared;
            else p.Glass.enabled = false;
            p.Root.gameObject.SetActive(false);
            return p;
        }

        /// <summary>
        /// Shows <paramref name="copy"/> in a pooled slab (null hides it): its face and finish, its label for the canvas
        /// scale now (a text under the 7 px card floor on screen drops: the house first; the name is cut with "…").
        /// </summary>
        public static void Bind(SlabPocket p, CardCopy? copy, CardInfo? info, string setCode, uint cover = 0)
        {
            // Another copy: its live glass (if any) is set up again for it by the caller's next SetLive.
            if (p.Live && !ReferenceEquals(p.Copy, copy)) SetLive(p, false);
            p.Copy = copy;
            if (copy == null) { SetLive(p, false); p.Root.gameObject.SetActive(false); return; }
            p.Root.gameObject.SetActive(true);
            var s = ShapeOf(p.Size);
            CardFace.Draw(p.Art, copy.Code, info, s.Card);
            CardFoil.Apply(p.Art, info, copy.Rarity, 0.6f, copy.Look, cover); // cover: a key for a prize run (the Album's reveal sweep)
            int g = copy.IsSlab ? copy.Slab : copy.Floor;
            float ppu = LabelFit.PxPerUnit(p.Label);
            bool Reads(Text t) => t.fontSize * ppu >= CardText.NameFloor - 0.01f;
            p.Number.text = g > 0 ? g.ToString() : "";
            var word = g > 0 ? Grades.Word(g).ToUpperInvariant() : "";
            // Under about 9 px on screen (a stand's label at 720p) the font's space rounds away ("GEMMINT"): two spaces then.
            if (p.Grade.fontSize * ppu < 9f) word = word.Replace(" ", "  ");
            p.Grade.text = p.Size == Size.Case ? $"{word} {(g > 0 ? Grades.Glyph(g) : "")}".Trim() : word;
            p.Grade.enabled = Reads(p.Grade);
            if (p.Size == Size.Case)
            {
                p.House.text = "GAUGE & GILT";
                float room = p.Grade.rectTransform.sizeDelta.x;
                bool both = WidthAt(p.Grade, p.Grade.text, p.Grade.fontSize) + WidthAt(p.House, p.House.text, p.House.fontSize) + 6 <= room;
                p.House.gameObject.SetActive(Reads(p.House) && both);
                var name = info?.Name ?? copy.Code.ToString();
                p.Name.text = CutTo(p.Name, name, p.Name.rectTransform.sizeDelta.x);
                p.Name.enabled = Reads(p.Name);
            }
        }

        /// <summary>For checks: a pocketed slab's grade words and the space between them on screen in px (0 for one word).</summary>
        public static (string text, float gapPx) DebugGradeGap(SlabPocket p)
        {
            if (p.Grade == null || !p.Grade.enabled || !p.Grade.text.Contains(" ")) return (p.Grade?.text ?? "", 0);
            float ppu = LabelFit.PxPerUnit(p.Label);
            var t = p.Grade.text;
            return (t, (WidthAt(p.Grade, t, p.Grade.fontSize) - WidthAt(p.Grade, t.Replace(" ", ""), p.Grade.fontSize)) * ppu);
        }

        /// <summary><paramref name="text"/> on one line at the text's size, cut with "…" to <paramref name="room"/>.</summary>
        private static string CutTo(Text t, string text, float room)
        {
            if (WidthAt(t, text, t.fontSize) <= room) return text;
            for (int n = text.Length - 1; n > 0; n--)
            {
                var cut = text.Substring(0, n).TrimEnd() + "…";
                if (WidthAt(t, cut, t.fontSize) <= room) return cut;
            }
            return "…";
        }

        /// <summary>
        /// Gives a pooled slab the live glass (its own material, following the card's light and the pointer) or puts it back
        /// on the shared static one. The caller keeps one live at a time.
        /// </summary>
        public static void SetLive(SlabPocket p, bool live)
        {
            if (p.Live == live) return;
            var glass = p.Glass.GetComponent<SlabGlass>();
            if (!live)
            {
                p.Live = false;
                DebugLiveGlasses = Mathf.Max(0, DebugLiveGlasses - 1);
                if (glass != null) glass.enabled = false;
                if (SharedGlass(p.Size) is Material shared) p.Glass.material = shared;
                return;
            }
            if (p.Copy == null || LiveGlass(p.Size) is not Material material) return;
            if (glass == null) glass = p.Glass.gameObject.AddComponent<SlabGlass>();
            glass.enabled = true;
            glass.Init(p.Size, p.Glass, p.ArtRt, ShapeOf(p.Size).Case, material, p.Copy.Seed, ownsMaterial: false);
            glass.Follow(p.Art.GetComponent<CardFoil>());
            p.Live = true;
            DebugLiveGlasses++;
        }

        // ---- Grid tiles -------------------------------------------------------------------------------------

        /// <summary>The ring's width round a grid tile (4 on cards 100 tall or more, 2 on the small list thumbs).</summary>
        private static int RimRing(Vector2 cardSize) => cardSize.y >= 100 ? 4 : 2;

        /// <summary>
        /// The case under a grid tile (the collection grid, the market, the shelves): its soft shadow and its side. Call it
        /// before the card, and <see cref="RimGlass"/> after.
        /// </summary>
        public static void Rim(Transform parent, Vector2 center, Vector2 cardSize)
        {
            int ring = RimRing(cardSize);
            var outer = cardSize + 2 * (ring + 1) * Vector2.one;
            var rim = Ui.Placed("SlabRim", parent, center, outer);
            rim.SetAsFirstSibling();
            bool big = cardSize.y >= 100;
            Sliced(rim, "Shadow", new Vector2(0, -2), outer + (big ? 6 : 4) * Vector2.one, SlabTextures.RoundRect(4, big ? 3 : 2, new Color(0, 0, 0, 0.35f)));
            Sliced(rim, "Side", new Vector2(1, -1), outer, SlabTextures.RoundRect(4, 0, new Color(0.42f, 0.48f, 0.55f, 0.55f), new Color(0, 0, 0, 0.5f), 1));
        }

        /// <summary>
        /// The case over a grid tile: a static glass (shared sprites, so no material and no Update) with a dark rim, a veil,
        /// the crest lit on the top and left, the house's gilt line at the card's edge and one faint reflection band. Call
        /// it right after the card is made, and pass the card (a <see cref="CardView"/>) so its bright owner border turns
        /// into the case's dark well and the gilt reads round it.
        /// </summary>
        public static void RimGlass(Transform parent, Vector2 center, Vector2 cardSize, Component? card = null)
        {
            if (card != null && card.GetComponent<CardView>() is CardView view) view.QuietBorder(new Color(0.024f, 0.031f, 0.047f, 0.85f));
            int ring = RimRing(cardSize);
            var outer = cardSize + 2 * (ring + 1) * Vector2.one;
            var glass = Ui.Placed("SlabRimGlass", parent, center, outer);
            Sliced(glass, "Ring", Vector2.zero, outer, SlabTextures.RimRing(ring));
            var band = Ui.Image(Ui.Placed("Band", glass, Vector2.zero, cardSize), Color.white);
            band.sprite = SlabTextures.RimBand;
            band.raycastTarget = false;
        }
    }
}
