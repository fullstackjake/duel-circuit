using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>Where a cover is drawn (docs/dev/ALBUM-NEXT-ART-2026-11-29.md section 1.2).</summary>
    public enum CoverFace
    {
        /// <summary>The closed book's front board, 522x736.</summary>
        Front,
        /// <summary>The closed book's spine, 44x736.</summary>
        Spine,
        /// <summary>The open book's frame round the pages (1044x736): board rim and foot band, spine strip, corners, stitch.
        /// Its top layer (page edges, ribbon, foot mark) is <see cref="CoverView.BuildOpenTop"/>.</summary>
        OpenFrame,
        /// <summary>The bookplate's 10 px border (any size; the parchment goes on top).</summary>
        BookplateBorder,
        /// <summary>The inside of the cover (the bookplate's page): plain paper in the cover's deep hex, or its marbling, at 0.55.</summary>
        Endpaper,
        /// <summary>The closed book (spine + front, 566x736) fitted to the parent's width: the drawer tile and the cover panel.</summary>
        Thumb,
        /// <summary>A thumb's silhouette: an earned cover not yet earned (board in <c>T.Locked</c>, no foil, no corners).</summary>
        Silhouette,
    }

    /// <summary>
    /// A cover's look, parsed from its <c>look:</c> row in <c>campaign/covers.txt</c> (ART 1.4): one row drives every part of
    /// the drawing (a cover is data, not code). Words this build doesn't know are kept in <see cref="Unknown"/> (the check
    /// fails on any) and drawn as nothing. <see cref="Floored"/> applies the tier rule: a premium row is raised to a floor and
    /// an earned row capped, so no earned cover outshines a premium one whatever its data says.
    /// </summary>
    public sealed class CoverLook
    {
        public string Id = "";
        public bool Premium;
        public AlbumMaterials.Kind Board = AlbumMaterials.Kind.Leather;
        public Color BoardHex = new Color(0.231f, 0.165f, 0.122f);
        public string Binding = "full";
        public AlbumMaterials.Kind Spine = AlbumMaterials.Kind.Leather;
        public Color SpineHex = new Color(0.169f, 0.129f, 0.094f);
        public bool SpineGiven;
        public Color? Thread;
        public string Metal = "none";
        public Color MetalHex = new Color(0.788f, 0.627f, 0.29f);
        public string Corners = "none";
        public Color? CornerHex;
        public readonly List<string> Ornaments = new List<string>();
        public string Title = "blind";
        public Color? TitleHex;
        public int Bands;
        public string Edges = "paper";
        public bool Marbled;
        public Color EndA, EndB, EndC;
        public Color? EndPlain;
        public bool Worn, Zip, Strap, Bookplate, Quilt;
        public Color? Ribbon;
        public readonly List<Color> Patches = new List<Color>();
        /// <summary>Words of the row this build doesn't draw (each is a check failure).</summary>
        public readonly List<string> Unknown = new List<string>();
        /// <summary>The lettering on the front (decoration: the cover's real name is ordinary UI text beside it).</summary>
        public string Lettering = "ALBUM";

        public static readonly string[] OrnamentWords = { "rule", "rule2", "frame", "lattice", "hexgauge", "ring", "rays", "stars", "cartouche", "quilt", "patch" };

        public static Color MetalColor(string metal) => metal switch
        {
            "brass" => Ui.Hex("#C9A04A"), "silver" => Ui.Hex("#C9D2DE"), "gold" => Ui.Hex("#E6C27A"), "copper" => Ui.Hex("#B87333"),
            "gunmetal" => Ui.Hex("#6E747C"), "holo" => Ui.Hex("#D8DCE6"), _ => Ui.Hex("#C9A04A"),
        };

        /// <summary>The cover's deep colour (the endpaper's, the shelf's back wall): the spine's when it has one, else the board's darkened.</summary>
        public Color Deep => SpineGiven ? SpineHex : BoardHex * 0.75f;

        private static bool TryHex(string word, out Color color, out float alpha)
        {
            color = default;
            alpha = 1;
            if (!word.StartsWith("#")) return false;
            var hex = word;
            int at = word.IndexOf('@');
            if (at > 0)
            {
                hex = word.Substring(0, at);
                if (!float.TryParse(word.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out alpha)) return false;
            }
            if (hex.Length != 7 || !ColorUtility.TryParseHtmlString(hex, out color)) return false;
            color.a = alpha;
            return true;
        }

        /// <summary>Parses a <c>look:</c> row (tokens between '|'; each segment starts with its key, or a material for the board).</summary>
        public static CoverLook Parse(string look, bool premium = false, string id = "")
        {
            var L = new CoverLook { Id = id, Premium = premium };
            foreach (var seg in (look ?? "").Split('|'))
            {
                var words = seg.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                if (words.Count == 0) continue;
                var key = words[0].ToLowerInvariant();
                var rest = words.Skip(1).ToList();
                // "board <kind> #hex" names the board explicitly; "board #hex" is the pressboard kind itself.
                if (key == "board" && rest.Count > 0 && AlbumMaterials.KindOf(rest[0]) != null) { key = rest[0].ToLowerInvariant(); rest = rest.Skip(1).ToList(); }
                if (AlbumMaterials.KindOf(key) is AlbumMaterials.Kind board && L._boardSet == false)
                {
                    L._boardSet = true;
                    L.Board = board;
                    foreach (var w in rest)
                        if (TryHex(w, out var c, out _)) L.BoardHex = c;
                        else L.Unknown.Add(w);
                    if (!L.SpineGiven) { L.Spine = board; L.SpineHex = L.BoardHex * 0.75f; L.SpineHex.a = 1; }
                    continue;
                }
                switch (key)
                {
                    case "binding":
                        foreach (var w in rest)
                            if (w == "full" || w == "quarter" || w == "half") L.Binding = w;
                            else L.Unknown.Add(w);
                        break;
                    case "spine":
                        L.SpineGiven = true;
                        L.Spine = L.Board;
                        foreach (var w in rest)
                            if (AlbumMaterials.KindOf(w) is AlbumMaterials.Kind k) L.Spine = k;
                            else if (TryHex(w, out var c, out _)) L.SpineHex = c;
                            else L.Unknown.Add(w);
                        break;
                    case "thread":
                        foreach (var w in rest)
                            if (w == "none") L.Thread = null;
                            else if (TryHex(w, out var c, out _)) L.Thread = c;
                            else L.Unknown.Add(w);
                        break;
                    case "metal":
                        foreach (var w in rest)
                            if (new[] { "none", "brass", "silver", "gold", "copper", "gunmetal", "holo" }.Contains(w)) { L.Metal = w; L.MetalHex = MetalColor(w); }
                            else if (TryHex(w, out var c, out _)) L.MetalHex = c;
                            else L.Unknown.Add(w);
                        break;
                    case "corners":
                        foreach (var w in rest)
                            if (new[] { "none", "cloth", "cap", "filigree", "riveted", "leather" }.Contains(w)) L.Corners = w;
                            else if (TryHex(w, out var c, out _)) L.CornerHex = c;
                            else L.Unknown.Add(w);
                        break;
                    case "ornament":
                    case "ornaments":
                        foreach (var w in rest)
                            if (OrnamentWords.Contains(w)) { if (w == "quilt") L.Quilt = true; L.Ornaments.Add(w); }
                            else L.Unknown.Add(w);
                        break;
                    case "title":
                        foreach (var w in rest)
                            if (w == "blind" || w == "foil" || w == "plate" || w == "label") L.Title = w;
                            else if (TryHex(w, out var c, out _)) L.TitleHex = c;
                            else L.Unknown.Add(w);
                        break;
                    case "bands":
                        if (rest.Count > 0 && int.TryParse(rest[0], out int n)) L.Bands = Mathf.Clamp(n, 0, 6);
                        foreach (var w in rest.Skip(1)) L.Unknown.Add(w);
                        if (rest.Count == 0 || !int.TryParse(rest[0], out _)) L.Unknown.Add(string.Join(" ", rest));
                        break;
                    case "edges":
                        foreach (var w in rest)
                            if (w == "paper" || w == "gilt" || w == "holo") L.Edges = w;
                            else L.Unknown.Add(w);
                        break;
                    case "endpaper":
                    {
                        var cols = new List<Color>();
                        string mode = "plain";
                        foreach (var w in rest)
                            if (w == "plain" || w == "marbled") mode = w;
                            else if (TryHex(w, out var c, out _)) cols.Add(c);
                            else L.Unknown.Add(w);
                        if (mode == "marbled" && cols.Count >= 3) { L.Marbled = true; L.EndA = cols[0]; L.EndB = cols[1]; L.EndC = cols[2]; }
                        else if (mode == "marbled") L.Unknown.Add("marbled needs three colours");
                        else if (cols.Count > 0) L.EndPlain = cols[0];
                        break;
                    }
                    case "extras":
                        for (int i = 0; i < rest.Count; i++)
                        {
                            var w = rest[i];
                            switch (w)
                            {
                                case "worn": L.Worn = true; break;
                                case "zip": L.Zip = true; break;
                                case "strap": L.Strap = true; break;
                                case "bookplate": L.Bookplate = true; break;
                                case "quilt": L.Quilt = true; break;
                                case "ribbon":
                                    L.Ribbon = L.MetalHex;
                                    if (i + 1 < rest.Count && TryHex(rest[i + 1], out var c, out _)) { L.Ribbon = c; i++; }
                                    break;
                                default: L.Unknown.Add(w); break;
                            }
                        }
                        break;
                    case "patches":
                        foreach (var w in rest)
                            if (TryHex(w, out var c, out _)) L.Patches.Add(c);
                            else L.Unknown.Add(w);
                        break;
                    case "lettering":
                        L.Lettering = string.Join(" ", rest).ToUpperInvariant();
                        break;
                    default:
                        L.Unknown.Add(seg.Trim());
                        break;
                }
            }
            if (!L._boardSet) L.Unknown.Add("no board material");
            if (L.Ornaments.Contains("patch") && L.Patches.Count == 0)
                L.Patches.AddRange(new[] { Ui.Hex("#4A2323"), Ui.Hex("#23392C"), Ui.Hex("#22304A"), Ui.Hex("#3A2A1E") });
            return L.Floored();
        }

        private bool _boardSet;

        /// <summary>The tier rule (ART 1.1): premium raised to a floor (padded bevel, metal corners, marbling, a ribbon, mirror
        /// foil, foil lines on the bands); earned and default capped (no ribbon, no marbling, no holo, corners at most a cap).</summary>
        private CoverLook Floored()
        {
            if (Premium)
            {
                if (Metal == "none") { Metal = "gold"; MetalHex = MetalColor("gold"); }
                if (Corners == "none" || Corners == "cloth" || Corners == "leather") Corners = Corners == "leather" ? "leather" : "cap";
                Ribbon ??= TitleHex ?? MetalHex;
                if (!Marbled) { Marbled = true; EndA = BoardHex; EndB = Deep; EndC = MetalHex; }
            }
            else
            {
                Ribbon = null;
                Marbled = false;
                if (Metal == "holo") { Metal = "silver"; MetalHex = MetalColor("silver"); }
                if (Edges == "holo") Edges = "gilt";
                if (Corners == "filigree" || Corners == "riveted") Corners = "cap";
                if (Board == AlbumMaterials.Kind.Leaf) Board = AlbumMaterials.Kind.Cloth;
            }
            return this;
        }

        /// <summary>The bevel's width: 6 px padded on premium, 3 on the rest.</summary>
        public int BevelWidth => Premium ? 6 : 3;
    }

    /// <summary>
    /// Builds a cover from its <see cref="CoverLook"/>: one function for every cover, a stack of shared parts (board,
    /// second material, turn-in bevel, wear, stitch, blind emboss, foil, labels and plates, corners, extras; ART 1.1). No
    /// cover has code or a picture of its own. Lettering is decoration (<see cref="Decor"/>): the cover's name always shows as
    /// real UI text beside it. Material parts use <see cref="AlbumMaterials"/>; everything else is plain UI.
    /// </summary>
    public static class CoverView
    {
        public static readonly Vector2 FrontSize = new Vector2(522, 736), SpineSize = new Vector2(44, 736), ClosedSize = new Vector2(566, 736),
            OpenSize = new Vector2(1044, 736);

        /// <summary>For checks: elements (Graphics) in the last build.</summary>
        public static int DebugLastElements { get; private set; }

        /// <summary>Builds <paramref name="face"/> of a cover under <paramref name="parent"/> (placed at its top left); returns its root.</summary>
        public static RectTransform Build(RectTransform parent, CoverLook look, CoverFace face)
        {
            RectTransform root;
            switch (face)
            {
                case CoverFace.Front:
                    root = Root(parent, "CoverFront", FrontSize);
                    Front(root, look, 1);
                    break;
                case CoverFace.Spine:
                    root = Root(parent, "CoverSpine", SpineSize);
                    SpineFace(root, look, 1, SpineSize.x);
                    break;
                case CoverFace.OpenFrame:
                    root = Root(parent, "CoverFrame", OpenSize);
                    OpenFrame(root, look);
                    break;
                case CoverFace.BookplateBorder:
                {
                    var size = parent.rect.size;
                    root = Root(parent, "CoverBorder", size);
                    Border(root, look, size);
                    break;
                }
                case CoverFace.Endpaper:
                {
                    var size = parent.rect.size;
                    root = Root(parent, "CoverEndpaper", size);
                    Endpaper(root, look);
                    break;
                }
                default:
                {
                    // The closed book at full size, scaled to the parent's width.
                    float scale = parent.rect.width > 1 ? parent.rect.width / ClosedSize.x : 0.2f;
                    root = Root(parent, face == CoverFace.Silhouette ? "CoverSilhouette" : "CoverThumb", ClosedSize);
                    root.localScale = new Vector3(scale, scale, 1);
                    if (face == CoverFace.Silhouette) Silhouette(root);
                    else
                    {
                        var spine = Ui.Box(root, 0, 0, SpineSize.x, SpineSize.y);
                        spine.name = "Spine";
                        SpineFace(spine, look, scale, SpineSize.x);
                        var front = Ui.Box(root, SpineSize.x, 0, FrontSize.x, FrontSize.y);
                        front.name = "Front";
                        Front(front, look, scale);
                    }
                    break;
                }
            }
            DebugLastElements = root.GetComponentsInChildren<Graphic>(true).Length;
            return root;
        }

        private static RectTransform Root(RectTransform parent, string name, Vector2 size)
        {
            var rt = Ui.Box(parent, 0, 0, size.x, size.y);
            rt.name = name;
            return rt;
        }

        // ---- Parts -------------------------------------------------------------------------------------------------

        private static Image Surf(RectTransform parent, float x, float y, float w, float h, AlbumMaterials.Kind kind, Color color, float scale, Sprite? sprite = null)
        {
            var img = Ui.Image(Ui.Box(parent, x, y, w, h), color);
            img.raycastTarget = false;
            if (sprite != null) img.sprite = sprite;
            img.material = AlbumMaterials.Surface(kind, scale);
            return img;
        }

        private static Image Foil(RectTransform parent, float x, float y, float w, float h, Color metal, bool mirror, Sprite? sprite = null, bool holo = false)
        {
            var img = Ui.Image(Ui.Box(parent, x, y, w, h), metal);
            img.raycastTarget = false;
            if (sprite != null) img.sprite = sprite;
            img.material = AlbumMaterials.Foil(mirror, holo);
            return img;
        }

        private static Image Flat(RectTransform parent, float x, float y, float w, float h, Color color, Sprite? sprite = null)
        {
            var img = Ui.Image(Ui.Box(parent, x, y, w, h), color);
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                if (sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            }
            return img;
        }

        /// <summary>Marks lettering as decoration: the text rule judges it as card art (no floor), and its name is UI text elsewhere.</summary>
        public static Text Decor(Text t)
        {
            var mark = t.gameObject.AddComponent<CardText>();
            mark.FloorPx = 0;
            mark.Fitting = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static Text Letters(RectTransform parent, float x, float y, float w, float h, string text, int size, Color color, float tracking)
        {
            var t = Ui.Text(Ui.Box(parent, x, y, w, h), text, size, color);
            t.font = Typography.Font(Face.CondensedBold);
            Decor(t);
            if (tracking > 0) t.gameObject.AddComponent<CoverTracking>().Spacing = tracking;
            return t;
        }

        /// <summary>A stitch round a rect placed at (x, y) in the parent.</summary>
        private static void Stitch(RectTransform parent, float x, float y, float w, float h, float inset, Color thread)
        {
            var box = Ui.Box(parent, x, y, w, h);
            box.name = "Stitched";
            Stitch(box, w, h, inset, thread);
        }

        /// <summary>A tiled stitch round a rect at <paramref name="inset"/> (four dashed lines in the thread's colour).</summary>
        private static void Stitch(RectTransform parent, float w, float h, float inset, Color thread)
        {
            void Line(float x, float y, float len, bool vertical)
            {
                var rt = Ui.Rect("Stitch", parent);
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(len, 4);
                rt.anchoredPosition = new Vector2(x, -y);
                if (vertical) rt.localRotation = Quaternion.Euler(0, 0, 90);
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = AlbumMaterials.StitchDash;
                raw.uvRect = new Rect(0, 0, len / 6f, 1);
                raw.color = thread;
                raw.raycastTarget = false;
            }
            Line(w / 2, inset, w - 2 * inset, false);
            Line(w / 2, h - inset, w - 2 * inset, false);
            Line(inset, h / 2, h - 2 * inset, true);
            Line(w - inset, h / 2, h - 2 * inset, true);
        }

        /// <summary>Blind tooling: the shape three times (a light edge below, a dark one above, the shape in the board darkened 12%).</summary>
        private static void Blind(RectTransform parent, float x, float y, float w, float h, Color board, Sprite? sprite)
        {
            Flat(parent, x + 1, y + 1, w, h, new Color(1, 1, 1, 0.10f), sprite);
            Flat(parent, x - 1, y - 1, w, h, new Color(0, 0, 0, 0.35f), sprite);
            var c = board * 0.88f;
            c.a = 1;
            Flat(parent, x, y, w, h, c, sprite);
        }

        private static void BlindText(RectTransform parent, float x, float y, float w, float h, string text, int size, Color board, float tracking)
        {
            // Pressed deep enough to read at a thumb's size: a light lip below, a dark wall above, the floor well under the board.
            float luma = 0.2126f * board.r + 0.7152f * board.g + 0.0722f * board.b;
            Letters(parent, x + 1.5f, y + 1.5f, w, h, text, size, new Color(1, 1, 1, luma > 0.3f ? 0.30f : 0.16f), tracking);
            Letters(parent, x - 1, y - 1, w, h, text, size, new Color(0, 0, 0, 0.55f), tracking);
            var c = board * (luma > 0.3f ? 0.55f : 0.68f);
            c.a = 1;
            Letters(parent, x, y, w, h, text, size, c, tracking);
        }

        private static Text FoilText(RectTransform parent, float x, float y, float w, float h, string text, int size, Color metal, bool mirror, float tracking)
        {
            var t = Letters(parent, x, y, w, h, text, size, metal, tracking);
            t.material = AlbumMaterials.Foil(mirror);
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.55f);
            shadow.effectDistance = new Vector2(1, -1);
            return t;
        }

        private static void Bevel(RectTransform parent, float w, float h, int width) => Flat(parent, 0, 0, w, h, Color.white, AlbumMaterials.Bevel(width));

        /// <summary>A corner piece at a corner of a w x h rect: <paramref name="cx"/>, <paramref name="cy"/> 1 for the right / bottom side.</summary>
        private static void CornerPiece(RectTransform parent, CoverLook L, float w, float h, int cx, int cy, float size, float scale)
        {
            if (L.Corners == "none") return;
            float x = cx == 1 ? w - size : 0, y = cy == 1 ? h - size : 0;
            Image img;
            if (L.Corners == "cloth" || L.Corners == "leather")
            {
                var kind = L.Corners == "leather" ? L.Spine : AlbumMaterials.Kind.Cloth;
                img = Surf(parent, x, y, size, size, kind, L.CornerHex ?? L.SpineHex, scale, AlbumMaterials.Corner("cloth"));
            }
            else img = Foil(parent, x, y, size, size, L.CornerHex ?? L.MetalHex, L.Premium, AlbumMaterials.Corner(L.Corners), L.Metal == "holo");
            // The sprite's right angle is at the top right: mirror it into the other corners.
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = new Vector2(x + size / 2, -(y + size / 2));
            img.rectTransform.localScale = new Vector3(cx == 1 ? 1 : -1, cy == 1 ? -1 : 1, 1);
            img.name = "Corner";
        }

        private static bool Shines(CoverLook L) => L.Metal != "none" || L.Title == "foil";

        // ---- The front board ------------------------------------------------------------------------------------------

        private static void Front(RectTransform root, CoverLook L, float scale)
        {
            float W = FrontSize.x, H = FrontSize.y;
            // 1. The board (or the patchwork's panels).
            if (L.Patches.Count > 0)
            {
                // A seeded 3x4 grid of panels, each a patch colour, stitched along every seam.
                int seed = L.Id.Length;
                float pw = W / 3, ph = H / 4;
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        var col = L.Patches[(c * 7 + r * 3 + seed) % L.Patches.Count];
                        Surf(root, c * pw, r * ph, pw + 0.5f, ph + 0.5f, L.Board, col, scale);
                    }
                var thread = L.Thread ?? Ui.Hex("#F2E6B8");
                for (int c = 1; c < 3; c++) Seam(root, c * pw, H / 2, H, true, thread);
                for (int r = 1; r < 4; r++) Seam(root, W / 2, r * ph, W, false, thread);
            }
            else Surf(root, 0, 0, W, H, L.Board, L.BoardHex, scale).name = "Board";
            // 2. The second material: a quarter or half binding's spine strip (and a half binding's corners).
            float strip = L.Binding == "full" ? 0 : 108;
            if (strip > 0)
            {
                Surf(root, 0, 0, strip, H, L.Spine, L.SpineHex, scale).name = "Binding";
                Flat(root, strip, 0, 2, H, new Color(0, 0, 0, 0.35f));
                Flat(root, strip + 2, 0, 1, H, new Color(1, 1, 1, 0.08f));
                if (L.Binding == "half")
                {
                    var tri = AlbumMaterials.Corner("cloth");
                    foreach (int cy in new[] { 0, 1 })
                    {
                        var img = Surf(root, W - 124, cy == 0 ? 0 : H - 124, 124, 124, L.Spine, L.SpineHex, scale, tri);
                        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                        img.rectTransform.anchoredPosition = new Vector2(W - 62, cy == 0 ? -62 : -(H - 62));
                        img.rectTransform.localScale = new Vector3(1, cy == 0 ? 1 : -1, 1);
                    }
                }
            }
            float left = strip, cx = (left + W) / 2, aw = W - left;
            bool foil = Shines(L);
            // With no metal, a foil title's own colour stamps the ornaments too (Green Baize's silver rules).
            var metal = L.Metal == "none" && L.TitleHex is Color th && L.Title == "foil" ? th : L.MetalHex;
            // 3. Quilting (padded, Zip Folio): a blind diamond lattice over the board.
            if (L.Quilt)
            {
                foreach (var (dy, c) in new[] { (1f, new Color(1, 1, 1, 0.07f)), (-1f, new Color(0, 0, 0, 0.42f)) })
                {
                    var raw = Ui.Box(root, left + 14, 14 + dy, aw - 28, H - 28).gameObject.AddComponent<RawImage>();
                    raw.texture = AlbumMaterials.Lattice;
                    raw.uvRect = new Rect(0, 0, (aw - 28) / 52f, (H - 28) / 52f);
                    raw.color = c;
                    raw.raycastTarget = false;
                }
            }
            // 4. Ornaments.
            float titleY = 236;
            foreach (var o in L.Ornaments)
                switch (o)
                {
                    case "rule":
                    case "rule2":
                        foreach (float y in new[] { 70f, H - 74 })
                        {
                            if (foil) Foil(root, left + 44, y, aw - 88, 3, metal, L.Premium);
                            else Blind(root, left + 44, y, aw - 88, 3, L.BoardHex, null);
                            if (o == "rule2")
                            {
                                if (foil) Foil(root, left + 44, y + 7, aw - 88, 1.5f, metal, L.Premium);
                                else Blind(root, left + 44, y + 7, aw - 88, 2, L.BoardHex, null);
                            }
                        }
                        break;
                    case "frame":
                    {
                        float fx = left + 38, fy = 38, fw = aw - 76, fh = H - 76;
                        foreach (var (x, y, w, h) in new[] { (fx, fy, fw, 3f), (fx, fy + fh - 3, fw, 3f), (fx, fy, 3f, fh), (fx + fw - 3, fy, 3f, fh) })
                            if (foil) Foil(root, x, y, w, h, metal, L.Premium); else Blind(root, x, y, w, h, L.BoardHex, null);
                        foreach (var (x, y, w, h) in new[] { (fx + 9, fy + 9, fw - 18, 1.5f), (fx + 9, fy + fh - 10.5f, fw - 18, 1.5f), (fx + 9, fy + 9, 1.5f, fh - 18), (fx + fw - 10.5f, fy + 9, 1.5f, fh - 18) })
                            if (foil) Foil(root, x, y, w, h, metal, L.Premium); else Blind(root, x, y, w, h, L.BoardHex, null);
                        foreach (var (x, y) in new[] { (fx, fy), (fx + fw, fy), (fx, fy + fh), (fx + fw, fy + fh) })
                            if (foil) Foil(root, x - 20, y - 20, 40, 40, metal, L.Premium, AlbumMaterials.Fleuron);
                            else Blind(root, x - 20, y - 20, 40, 40, L.BoardHex, AlbumMaterials.Fleuron);
                        break;
                    }
                    case "lattice":
                    {
                        float pw = Mathf.Min(300, aw - 120), ph = 380, px = cx - pw / 2, py = 300;
                        foreach (var (d, c) in new[] { (1f, new Color(1, 1, 1, 0.09f)), (-1f, new Color(0, 0, 0, 0.36f)) })
                        {
                            var raw = Ui.Box(root, px, py + d, pw, ph).gameObject.AddComponent<RawImage>();
                            raw.texture = AlbumMaterials.Lattice;
                            raw.uvRect = new Rect(0, 0, pw / 40f, ph / 40f);
                            raw.color = c;
                            raw.raycastTarget = false;
                        }
                        foreach (var (x, y, w, h) in new[] { (px, py, pw, 2f), (px, py + ph - 2, pw, 2f), (px, py, 2f, ph), (px + pw - 2, py, 2f, ph) })
                            if (foil) Foil(root, x, y, w, h, metal, L.Premium); else Blind(root, x, y, w, h, L.BoardHex, null);
                        break;
                    }
                    case "hexgauge":
                    {
                        var hexSprite = SlabTextures.Hexagon;
                        Foil(root, cx - 64, 420, 128, 110, metal, L.Premium, hexSprite);
                        Flat(root, cx - 56, 427, 112, 96, L.BoardHex * 0.9f + new Color(0, 0, 0, 1), hexSprite);
                        FoilText(root, cx - 60, 425, 120, 100, "10", 54, metal, L.Premium, 0);
                        break;
                    }
                    case "ring":
                        if (foil) Foil(root, cx - 80, 400, 160, 160, metal, L.Premium, AlbumMaterials.Ring);
                        else Blind(root, cx - 80, 400, 160, 160, L.BoardHex, AlbumMaterials.Ring);
                        break;
                    case "rays":
                        Blind(root, cx - 170, 330, 340, 340, L.BoardHex, AlbumMaterials.Rays);
                        break;
                    case "stars":
                        foreach (var (x, y) in new[] { (left + 60f, 60f), (W - 60, 60f), (left + 60, H - 60), (W - 60, H - 60) })
                            if (foil) Foil(root, x - 12, y - 12, 24, 24, metal, L.Premium, AlbumMaterials.Star);
                            else Blind(root, x - 12, y - 12, 24, 24, L.BoardHex, AlbumMaterials.Star);
                        break;
                    case "cartouche":
                    {
                        float bw = 300, bh = 96, bx = cx - bw / 2, by = titleY - 18;
                        foreach (var (x, y, w, h) in new[] { (bx, by, bw, 2f), (bx, by + bh - 2, bw, 2f), (bx, by, 2f, bh), (bx + bw - 2, by, 2f, bh) })
                            if (foil) Foil(root, x, y, w, h, metal, L.Premium); else Blind(root, x, y, w, h, L.BoardHex, null);
                        break;
                    }
                }
            // 5. Extras under the title: Hollis's pasted bookplate.
            if (L.Bookplate)
            {
                float bw = 200, bh = 124, bx = cx - bw / 2, by = 420;
                Flat(root, bx + 2, by + 3, bw, bh, new Color(0, 0, 0, 0.35f));
                Flat(root, bx, by, bw, bh, Ui.Hex("#EFE6D2"));
                foreach (var (x, y, w, h) in new[] { (bx + 8, by + 8, bw - 16, 2f), (bx + 8, by + bh - 10, bw - 16, 2f), (bx + 8, by + 8, 2f, bh - 16), (bx + bw - 10, by + 8, 2f, bh - 16) })
                    Foil(root, x, y, w, h, L.Metal != "none" ? metal : Ui.Hex("#A8823A"), false);
                Letters(root, bx, by + 30, bw, 40, "EX LIBRIS", 26, Ui.Hex("#2F4F3A"), 4);
                Letters(root, bx, by + 72, bw, 24, "REFERENCE", 16, Ui.Hex("#6B5226"), 3);
            }
            // 6. The title.
            Title(root, L, cx, titleY, aw, metal, scale);
            // 7. The zip round three sides, its pull at the top right.
            if (L.Zip)
            {
                var zipColor = L.Metal != "none" ? metal : Ui.Hex("#8A9099");
                foreach (var (x, y, len, vertical) in new[] { (cx, 12f, aw - 30, false), (cx, H - 12, aw - 30, false), (W - 12, H / 2, H - 24, true) })
                {
                    Flat(root, (vertical ? x - 8 : x - len / 2), (vertical ? y - len / 2 : y - 8), vertical ? 16 : len, vertical ? len : 16, new Color(0.06f, 0.06f, 0.08f, 0.85f));
                    var rt = Ui.Rect("Zip", root);
                    rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(len, 10);
                    rt.anchoredPosition = new Vector2(x, -y);
                    if (vertical) rt.localRotation = Quaternion.Euler(0, 0, 90);
                    var raw = rt.gameObject.AddComponent<RawImage>();
                    raw.texture = AlbumMaterials.ZipTeeth;
                    raw.uvRect = new Rect(0, 0, len / 8f, 1);
                    raw.color = zipColor;
                    raw.material = AlbumMaterials.Foil(L.Premium);
                    raw.raycastTarget = false;
                }
                Foil(root, W - 34, 4, 22, 40, zipColor, L.Premium, SlabTextures.RoundRect(5, 0, Color.white));
                Foil(root, W - 31, 30, 16, 16, zipColor, L.Premium, AlbumMaterials.Ring);
            }
            // 8. The strap with its snap, across the fore-edge.
            if (L.Strap)
            {
                Surf(root, W - 70, H / 2 - 30, 70, 60, AlbumMaterials.Kind.Leather, L.SpineHex, scale);
                Foil(root, W - 52, H / 2 - 12, 24, 24, metal, L.Premium, AlbumMaterials.Disc);
            }
            // 9. Corners at the fore-edge (top right, bottom right); on a half binding, over its leather corners.
            CornerPiece(root, L, W, H, 1, 0, 30, scale);
            CornerPiece(root, L, W, H, 1, 1, 30, scale);
            // 10. Stitch, bevel, wear.
            if (L.Thread is Color thread2 && L.Patches.Count == 0) Stitch(root, W, H, 5, thread2);
            Bevel(root, W, H, L.BevelWidth);
            if (L.Worn) Wear(root, W, H, L.Id);
            // 11. The ribbon's tail below the board, near the spine.
            if (L.Ribbon is Color ribbon)
            {
                Surf(root, left + 30, H - 6, 12, 22, AlbumMaterials.Kind.Cloth, ribbon, scale).name = "Ribbon";
                var end = Flat(root, left + 30, H + 16, 12, 12, ribbon, AlbumMaterials.RibbonEnd);
                end.type = Image.Type.Simple;
            }
        }

        private static void Seam(RectTransform root, float x, float y, float len, bool vertical, Color thread)
        {
            Flat(root, vertical ? x - 1 : x - len / 2, vertical ? y - len / 2 : y - 1, vertical ? 2 : len, vertical ? len : 2, new Color(0, 0, 0, 0.45f));
            var rt = Ui.Rect("Seam", root);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(len, 4);
            rt.anchoredPosition = new Vector2(vertical ? x + 4 : x, -(vertical ? y : y + 4));
            if (vertical) rt.localRotation = Quaternion.Euler(0, 0, 90);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = AlbumMaterials.StitchDash;
            raw.uvRect = new Rect(0, 0, len / 6f, 1);
            raw.color = thread;
            raw.raycastTarget = false;
        }

        private static void Title(RectTransform root, CoverLook L, float cx, float y, float aw, Color metal, float scale)
        {
            string text = L.Lettering;
            const int size = 50;
            float tw = Mathf.Min(aw - 40, 360);
            switch (L.Title)
            {
                case "foil":
                {
                    // Pale foil on a pale board (Frosted Acrylic) is etched instead: the metal taken down so it reads.
                    var foilHex = L.TitleHex ?? metal;
                    float lb = 0.2126f * L.BoardHex.r + 0.7152f * L.BoardHex.g + 0.0722f * L.BoardHex.b;
                    float lf = 0.2126f * foilHex.r + 0.7152f * foilHex.g + 0.0722f * foilHex.b;
                    if (Mathf.Abs(lf - lb) < 0.3f && lb > 0.5f) { foilHex = Color.Lerp(foilHex, new Color(0.25f, 0.29f, 0.34f), 0.65f); foilHex.a = 1; }
                    FoilText(root, cx - tw / 2, y, tw, 64, text, size, foilHex, L.Premium, 9);
                    break;
                }
                case "plate":
                {
                    float pw = 228, ph = 66, px = cx - pw / 2, py = y - 2;
                    var plateMetal = L.TitleHex ?? metal;
                    Flat(root, px + 2, py + 3, pw, ph, new Color(0, 0, 0, 0.45f), SlabTextures.RoundRect(4, 0, Color.white));
                    Foil(root, px, py, pw, ph, plateMetal, L.Premium, SlabTextures.RoundRect(4, 0, Color.white));
                    Foil(root, px + 6, py + 6, pw - 12, ph - 12, plateMetal * 0.92f + new Color(0, 0, 0, 1), L.Premium, SlabTextures.RoundRect(2, 0, Color.white, new Color(0.5f, 0.4f, 0.2f, 1), 1));
                    foreach (var (sx, sy) in new[] { (px + 10f, py + ph / 2), (px + pw - 10, py + ph / 2) })
                        Flat(root, sx - 3, sy - 3, 6, 6, new Color(0.2f, 0.16f, 0.1f, 0.8f), AlbumMaterials.Disc);
                    Letters(root, px, py + 2, pw, ph, text, 38, new Color(1, 1, 1, 0.25f), 6).rectTransform.anchoredPosition += new Vector2(0, -1);
                    Letters(root, px, py, pw, ph, text, 38, Ui.Hex("#2B2118"), 6);
                    break;
                }
                case "label":
                {
                    float pw = 236, ph = 74, px = cx - pw / 2, py = y - 5;
                    var labelHex = L.TitleHex ?? Ui.Hex("#7A1E1E");
                    Flat(root, px + 2, py + 3, pw, ph, new Color(0, 0, 0, 0.45f));
                    Surf(root, px, py, pw, ph, AlbumMaterials.Kind.Leather, labelHex, scale).name = "Label";
                    Flat(root, px, py, pw, ph, Color.white, AlbumMaterials.Bevel(2));
                    foreach (var (x, yy, w, h) in new[] { (px + 6, py + 6, pw - 12, 1.5f), (px + 6, py + ph - 7.5f, pw - 12, 1.5f) })
                        Foil(root, x, yy, w, h, L.Metal != "none" ? metal : Ui.Hex("#6B5226"), L.Premium);
                    // A pale label with no metal (Library Buckram's parchment) takes engraved dark letters; the rest foil.
                    if (L.Metal == "none" && (labelHex.r + labelHex.g + labelHex.b) / 3 > 0.6f) Letters(root, px, py + 4, pw, ph - 8, text, 42, Ui.Hex("#2B2118"), 7);
                    else FoilText(root, px, py + 4, pw, ph - 8, text, 42, metal, L.Premium, 7);
                    break;
                }
                default:
                    if (L.Patches.Count > 0)
                    {
                        // Patchwork's title sits on a parchment patch (ART 1.5), stitched on, blind-tooled into it.
                        float pw = 250, ph = 78, px = cx - pw / 2, py = y - 7;
                        Flat(root, px + 2, py + 3, pw, ph, new Color(0, 0, 0, 0.4f));
                        var parch = Ui.Hex("#E2D6B8");
                        Surf(root, px, py, pw, ph, AlbumMaterials.Kind.Cloth, parch, scale).name = "TitlePatch";
                        Stitch(root, px, py, pw, ph, 4, L.Thread ?? Ui.Hex("#F2E6B8"));
                        BlindText(root, cx - tw / 2, y, tw, 64, text, size, parch, 9);
                    }
                    else BlindText(root, cx - tw / 2, y, tw, 64, text, size, L.BoardHex, 9);
                    break;
            }
        }

        /// <summary>Wear: a lighter rub on the edges and corners (the base lightened, 0.35) and a few seeded scuffs.</summary>
        private static void Wear(RectTransform root, float w, float h, string seed)
        {
            var rub = Flat(root, 0, 0, w, h, new Color(1, 1, 1, 0.30f), AlbumMaterials.EdgeRub);
            rub.name = "Wear";
            int s = 0;
            foreach (char c in seed) s = s * 31 + c;
            var rng = new System.Random(s);
            for (int i = 0; i < 5; i++)
            {
                float x = 40 + (float)rng.NextDouble() * (w - 80), y = 40 + (float)rng.NextDouble() * (h - 80), len = 18 + (float)rng.NextDouble() * 40;
                var rt = Ui.Rect("Scuff", root);
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(len, 1.2f);
                rt.anchoredPosition = new Vector2(x, -y);
                rt.localRotation = Quaternion.Euler(0, 0, -30 + (float)rng.NextDouble() * 60);
                var img = rt.gameObject.AddComponent<Image>();
                img.color = new Color(1, 0.95f, 0.88f, 0.10f + 0.08f * (float)rng.NextDouble());
                img.raycastTarget = false;
            }
        }

        // ---- The spine ----------------------------------------------------------------------------------------------------

        private static void SpineFace(RectTransform root, CoverLook L, float scale, float w)
        {
            float H = SpineSize.y;
            Surf(root, 0, 0, w, H, L.Spine, L.SpineHex, scale).name = "SpineBoard";
            // The joint's shade where the spine meets the front.
            Flat(root, w - 3, 0, 3, H, new Color(0, 0, 0, 0.35f));
            // Raised bands: a light top edge, a dark fall below; a foil line on each for premium.
            int bands = L.Bands;
            for (int i = 0; i < bands; i++)
            {
                float y = 120 + i * (H - 240) / Mathf.Max(1, bands - 1);
                if (bands == 1) y = H / 2;
                var bandColor = L.SpineHex * 1.12f;
                bandColor.a = 1;
                Surf(root, 0, y - 6, w, 12, L.Spine, bandColor, scale);
                Flat(root, 0, y - 6, w, 1.5f, new Color(1, 1, 1, 0.18f));
                Flat(root, 0, y + 5, w, 2.5f, new Color(0, 0, 0, 0.45f));
                if (L.Premium) Foil(root, 2, y - 1, w - 4, 1.5f, L.MetalHex, true);
            }
            if (L.Worn) Flat(root, 0, 0, w, H, new Color(1, 1, 1, 0.22f), AlbumMaterials.EdgeRub);
            Bevel(root, w, H, 2);
        }

        // ---- The open book's frame ----------------------------------------------------------------------------------------

        private static void OpenFrame(RectTransform root, CoverLook L)
        {
            float W = OpenSize.x, H = OpenSize.y;
            // The board round the pages: the rim (10 px) and the foot band (24 px) show.
            if (L.Patches.Count > 0)
            {
                for (int i = 0; i < 6; i++)
                    Surf(root, i * W / 6, 0, W / 6 + 0.5f, H, L.Board, L.Patches[(i * 3 + 1) % L.Patches.Count], 1);
            }
            else Surf(root, 0, 0, W, H, L.Board, L.BoardHex, 1).name = "Board";
            // A quarter or half binding: the spine material either side of the spine (it shows in the rim and foot band).
            if (L.Binding != "full")
            {
                Surf(root, 452, 0, 140, H, L.Spine, L.SpineHex, 1).name = "Binding";
            }
            if (L.Thread is Color thread) Stitch(root, W, H, 3, thread);
            Bevel(root, W, H, L.BevelWidth);
            if (L.Worn) Flat(root, 0, 0, W, H, new Color(1, 1, 1, 0.30f), AlbumMaterials.EdgeRub);
            // The spine strip: its material, bands as short raised bars, the gutters' shade.
            var spine = Ui.Box(root, 512, 0, 20, H);
            spine.name = "SpineStrip";
            Surf(spine, 0, 0, 20, H, L.Spine, L.SpineHex, 1);
            Flat(spine, 0, 0, 2, H, new Color(0, 0, 0, 0.35f));
            Flat(spine, 18, 0, 2, H, new Color(0, 0, 0, 0.35f));
            for (int i = 0; i < L.Bands; i++)
            {
                float y = 400 + i * 70;
                if (y > H - 60) break;
                Flat(spine, 0, y, 20, 1.5f, new Color(1, 1, 1, 0.16f));
                Flat(spine, 0, y + 6, 20, 2, new Color(0, 0, 0, 0.45f));
                if (L.Premium) Foil(spine, 2, y + 3, 16, 1.5f, L.MetalHex, true);
            }
        }

        /// <summary>
        /// The open book's top layer, over the pages (under the turning leaf): the corners (22x22 at the book's four outer
        /// corners), the page edges (2 px along each page's outer top, bottom and side: paper, or gilt), the premium ribbon
        /// across the foot band, and the foot mark (the cover's small title between the page numbers).
        /// </summary>
        public static RectTransform BuildOpenTop(RectTransform parent, CoverLook L)
        {
            var root = Root(parent, "CoverTop", OpenSize);
            float W = OpenSize.x, H = OpenSize.y;
            // Page edges: inside each page where no pocket sits (pockets start 8 px down, 14 px in).
            var edge = L.Edges == "gilt" ? L.Metal != "none" ? L.MetalHex : Ui.Hex("#E6C27A") : Ui.Hex("#CFC6B0");
            bool gilt = L.Edges == "gilt" || L.Edges == "holo";
            foreach (var (px, outer) in new[] { (10f, 0), (532f, 1) })
            {
                var parts = new List<(float x, float y, float w, float h)> { (px, 10, 502, 2), (px, 710, 502, 2), (outer == 0 ? px : px + 500, 10, 2, 702) };
                foreach (var (x, y, w, h) in parts)
                {
                    if (gilt) Foil(root, x, y, w, h, edge, L.Premium, holo: L.Edges == "holo");
                    else Flat(root, x, y, w, h, new Color(edge.r, edge.g, edge.b, 0.25f));
                }
            }
            foreach (var (cx, cy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) CornerPiece(root, L, W, H, cx, cy, 22, 1);
            if (L.Ribbon is Color ribbon)
            {
                Surf(root, 552, 700, 10, 28, AlbumMaterials.Kind.Cloth, ribbon, 1).name = "Ribbon";
                var end = Flat(root, 552, 728, 10, 8, ribbon, AlbumMaterials.RibbonEnd);
                end.type = Image.Type.Simple;
            }
            // The foot mark: the cover's small title, decoration.
            var mark = L.Title == "blind" || L.Metal == "none" && L.Title != "foil"
                ? Letters(root, 300, 712, 436, 24, L.Lettering, 16, L.BoardHex * 0.62f + new Color(0, 0, 0, 1), 5)
                : FoilText(root, 300, 712, 436, 24, L.Lettering, 16, L.TitleHex ?? L.MetalHex, L.Premium, 5);
            mark.name = "FootMark";
            DebugLastElements = root.GetComponentsInChildren<Graphic>(true).Length;
            return root;
        }

        // ---- The bookplate's border, the endpaper, the silhouette ---------------------------------------------------------

        private static void Border(RectTransform root, CoverLook L, Vector2 size)
        {
            Surf(root, 0, 0, size.x, size.y, L.Board, L.Patches.Count > 0 ? L.Patches[0] : L.BoardHex, 1).name = "Board";
            if (L.Thread is Color thread) Stitch(root, size.x, size.y, 3, thread);
            Bevel(root, size.x, size.y, 2);
            if (L.Worn) Flat(root, 0, 0, size.x, size.y, new Color(1, 1, 1, 0.25f), AlbumMaterials.EdgeRub);
            foreach (var (cx, cy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) CornerPiece(root, L, size.x, size.y, cx, cy, 22, 1);
        }

        /// <summary>The endpaper's colour at the page's darkness (0.55): the cover's deep hex, or its own plain paper.</summary>
        public static Color EndpaperColor(CoverLook L)
        {
            var c = Color.Lerp(Color.black, L.EndPlain ?? L.BoardHex, 0.55f);
            c.a = 1;
            return c;
        }

        private static void Endpaper(RectTransform root, CoverLook L)
        {
            if (L.Marbled)
            {
                var raw = root.gameObject.AddComponent<RawImage>();
                raw.texture = AlbumMaterials.Marbled(L.Id, L.EndA, L.EndB, L.EndC);
                raw.color = new Color(0.42f, 0.42f, 0.42f, 1);
                raw.raycastTarget = false;
            }
            else Ui.Image(root, EndpaperColor(L)).raycastTarget = false;
        }

        private static void Silhouette(RectTransform root)
        {
            var T = UiTheme.Current;
            Flat(root, 0, 0, SpineSize.x, SpineSize.y, T.Locked * 0.85f + new Color(0, 0, 0, 1));
            Flat(root, SpineSize.x, 0, FrontSize.x, FrontSize.y, T.Locked);
            Flat(root, SpineSize.x + 40, 220, FrontSize.x - 80, 80, T.Locked * 0.9f + new Color(0, 0, 0, 1));
            Flat(root, 0, 0, ClosedSize.x, ClosedSize.y, Color.white, AlbumMaterials.Bevel(3));
        }
    }

    /// <summary>Letter spacing for cover lettering (ART 1.3's <c>Tracking</c>): offsets each glyph's quad, keeping the line centred.</summary>
    public sealed class CoverTracking : BaseMeshEffect
    {
        public float Spacing;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Spacing == 0) return;
            int quads = vh.currentVertCount / 4;
            if (quads < 2) return;
            var v = new UIVertex();
            float shift = -(quads - 1) * Spacing / 2;
            for (int q = 0; q < quads; q++)
                for (int k = 0; k < 4; k++)
                {
                    int i = q * 4 + k;
                    vh.PopulateUIVertex(ref v, i);
                    v.position.x += shift + q * Spacing;
                    vh.SetUIVertex(v, i);
                }
        }
    }
}
