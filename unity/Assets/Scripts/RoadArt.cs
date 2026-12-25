using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Borrowed Road's pictures, all drawn in code (no image files, no card pictures, nothing shaped like an official card
    /// back or logo): deck pins (an enamel pin per deck: the colour of its style, a glyph for its summon mechanic, its year),
    /// the stand's card backs, mat tints and poster frames from road.txt's look words (<c>bg=#hex fg=#hex accent=#hex
    /// motif=id</c>), and Kit's bus, retired from route 9, its sign stuck on "9 DEPOT", fixed up stage by stage.
    /// </summary>
    public static class RoadArt
    {
        // ---- Look words ---------------------------------------------------------------------------------------------------

        /// <summary>A souvenir's look: its colours (fg and accent fall back to bg's light or dark side) and motif.</summary>
        public sealed class Look
        {
            public Color Bg = new Color(0.4f, 0.4f, 0.4f), Fg = Color.white, Accent = Color.white;
            public bool HasAccent;
            public string Motif = "";
        }

        public static Look Parse(string words)
        {
            var look = new Look();
            bool fg = false;
            foreach (var w in (words ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = w.IndexOf('=');
                if (eq <= 0) continue;
                var key = w.Substring(0, eq);
                var value = w.Substring(eq + 1);
                switch (key)
                {
                    case "bg": look.Bg = Hex(value, look.Bg); break;
                    case "fg": look.Fg = Hex(value, look.Fg); fg = true; break;
                    case "accent": look.Accent = Hex(value, look.Accent); look.HasAccent = true; break;
                    case "motif": look.Motif = value; break;
                }
            }
            if (!fg) look.Fg = Luma(look.Bg) > 0.5f ? Mul(look.Bg, 0.45f) : Color.Lerp(look.Bg, Color.white, 0.7f);
            if (!look.HasAccent) look.Accent = look.Fg;
            return look;
        }

        /// <summary>"#RRGGBB" parsed without Unity's parser (painting may run anywhere).</summary>
        private static Color Hex(string hex, Color fallback)
        {
            var h = hex.TrimStart('#');
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return fallback;
            return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1);
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        private static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // ---- A tiny painter -------------------------------------------------------------------------------------------------

        /// <summary>Pixels y down from the top-left, shapes edged a pixel soft, turned into a texture at the end.</summary>
        private sealed class Px
        {
            public readonly int W, H;
            public readonly Color[] C;

            public Px(int w, int h, Color fill)
            {
                W = w; H = h;
                C = new Color[w * h];
                for (int i = 0; i < C.Length; i++) C[i] = fill;
            }

            private void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                a = Mathf.Clamp01(a * c.a);
                if (a <= 0) return;
                int i = y * W + x;
                var p = C[i];
                float outA = a + p.a * (1 - a);
                if (outA <= 0) return;
                C[i] = new Color((c.r * a + p.r * p.a * (1 - a)) / outA, (c.g * a + p.g * p.a * (1 - a)) / outA, (c.b * a + p.b * p.a * (1 - a)) / outA, outA);
            }

            /// <summary>Every pixel of a box, its coverage from a signed distance (negative inside).</summary>
            private void Shape(float x0, float y0, float x1, float y1, Color c, Func<float, float, float> dist, float alpha = 1)
            {
                for (int y = Mathf.Max(0, (int)y0 - 1); y <= Mathf.Min(H - 1, (int)y1 + 1); y++)
                    for (int x = Mathf.Max(0, (int)x0 - 1); x <= Mathf.Min(W - 1, (int)x1 + 1); x++)
                    {
                        float d = dist(x + 0.5f, y + 0.5f);
                        Blend(x, y, c, Mathf.Clamp01(0.5f - d) * alpha);
                    }
            }

            public void Rect(float x, float y, float w, float h, Color c, float alpha = 1) =>
                Shape(x, y, x + w, y + h, c, (px, py) => Mathf.Max(Mathf.Max(x - px, px - (x + w)), Mathf.Max(y - py, py - (y + h))), alpha);

            public void Round(float x, float y, float w, float h, float r, Color c, float alpha = 1)
            {
                float cx = x + w / 2, cy = y + h / 2, hx = w / 2 - r, hy = h / 2 - r;
                Shape(x, y, x + w, y + h, c, (px, py) =>
                {
                    float qx = Mathf.Abs(px - cx) - hx, qy = Mathf.Abs(py - cy) - hy;
                    return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
                }, alpha);
            }

            public void Disc(float cx, float cy, float r, Color c, float alpha = 1) =>
                Shape(cx - r, cy - r, cx + r, cy + r, c, (px, py) => new Vector2(px - cx, py - cy).magnitude - r, alpha);

            public void Ring(float cx, float cy, float r, float width, Color c, float alpha = 1) =>
                Shape(cx - r - width, cy - r - width, cx + r + width, cy + r + width, c, (px, py) => Mathf.Abs(new Vector2(px - cx, py - cy).magnitude - r) - width / 2, alpha);

            public void Line(float x0, float y0, float x1, float y1, float width, Color c, float alpha = 1)
            {
                var a = new Vector2(x0, y0); var ab = new Vector2(x1 - x0, y1 - y0);
                float len2 = Mathf.Max(0.0001f, ab.sqrMagnitude);
                Shape(Mathf.Min(x0, x1) - width, Mathf.Min(y0, y1) - width, Mathf.Max(x0, x1) + width, Mathf.Max(y0, y1) + width, c, (px, py) =>
                {
                    var p = new Vector2(px, py) - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p, ab) / len2);
                    return (p - ab * t).magnitude - width / 2;
                }, alpha);
            }

            public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col, float alpha = 1)
            {
                float Edge(Vector2 p, Vector2 u, Vector2 v)
                {
                    var e = v - u; var n = new Vector2(e.y, -e.x).normalized;
                    return Vector2.Dot(p - u, n);
                }
                float sign = Mathf.Sign(Edge(c, a, b));
                Shape(Mathf.Min(a.x, Mathf.Min(b.x, c.x)), Mathf.Min(a.y, Mathf.Min(b.y, c.y)), Mathf.Max(a.x, Mathf.Max(b.x, c.x)), Mathf.Max(a.y, Mathf.Max(b.y, c.y)), col, (px, py) =>
                {
                    var p = new Vector2(px, py);
                    return Mathf.Max(-sign * Edge(p, a, b), Mathf.Max(-sign * Edge(p, b, c), -sign * Edge(p, c, a)));
                }, alpha);
            }

            public Texture2D Texture(string name)
            {
                var px = new Color[W * H];
                for (int y = 0; y < H; y++) Array.Copy(C, y * W, px, (H - 1 - y) * W, W);
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                t.SetPixels(px);
                t.Apply(false, true);
                return t;
            }
        }

        // ---- Deck pins ----------------------------------------------------------------------------------------------------

        /// <summary>A style's enamel colour.</summary>
        public static Color StyleColor(string style) => style switch
        {
            "combo" => Hex("#2F6FB8", Color.gray),
            "control" => Hex("#6A4FA8", Color.gray),
            "midrange" => Hex("#1F8A5A", Color.gray),
            "beatdown" => Hex("#B8432F", Color.gray),
            "graveyard" => Hex("#4A5A6E", Color.gray),
            "stun" => Hex("#C8901E", Color.gray),
            "burn" => Hex("#D0602A", Color.gray),
            _ => Hex("#6A6F78", Color.gray),
        };

        private static readonly Color Cream = new Color(0.96f, 0.93f, 0.86f), Silver = new Color(0.78f, 0.8f, 0.84f), GoldRim = new Color(0.9f, 0.72f, 0.25f);
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>A pin's picture (128 px): a round enamel badge in the style's colour, its mechanic's glyph, a silver or gold rim.</summary>
        public static Texture2D PinTexture(string style, string mechanic, bool gold)
        {
            var key = $"pin|{style}|{mechanic}|{gold}";
            if (Cache.TryGetValue(key, out var done) && done != null) return done;
            const int n = 128;
            var p = new Px(n, n, new Color(0, 0, 0, 0));
            var enamel = StyleColor(style);
            var rim = gold ? GoldRim : Silver;
            p.Disc(64, 67, 58, new Color(0, 0, 0, 0.35f));                 // its shadow
            p.Disc(64, 64, 58, rim);
            p.Disc(64, 62, 56, Color.Lerp(rim, Color.white, 0.35f), 0.6f);   // the rim's light
            p.Disc(64, 64, 50, Mul(rim, 0.7f));
            p.Disc(64, 64, 48, enamel);
            p.Disc(56, 50, 30, Color.white, 0.10f);                         // the enamel's shine
            p.Ring(64, 64, 42, 2, Mul(rim, 0.9f), 0.8f);
            Glyph(p, mechanic, 64, 58, Cream);
            if (gold) for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                p.Disc(64 + Mathf.Cos(a) * 53, 64 + Mathf.Sin(a) * 53, 2.2f, Color.white, 0.8f);
            }
            return Cache[key] = p.Texture("pin " + key);
        }

        /// <summary>The summon mechanic's glyph, about 40 px, centred at (cx, cy).</summary>
        private static void Glyph(Px p, string mechanic, float cx, float cy, Color c)
        {
            switch (mechanic)
            {
                case "synchro":
                    p.Ring(cx, cy, 13, 5, c);
                    p.Line(cx - 21, cy, cx + 21, cy, 4, c);
                    break;
                case "xyz":
                    p.Line(cx - 15, cy - 15, cx + 15, cy + 15, 6, c);
                    p.Line(cx - 15, cy + 15, cx + 15, cy - 15, 6, c);
                    p.Disc(cx, cy, 5, c);
                    break;
                case "fusion":
                    p.Ring(cx - 7, cy, 11, 4.5f, c);
                    p.Ring(cx + 7, cy, 11, 4.5f, c);
                    break;
                case "link":
                    p.Line(cx - 16, cy + 12, cx + 10, cy - 14, 5, c);
                    p.Line(cx - 2, cy - 15, cx + 12, cy - 15, 5, c);
                    p.Line(cx + 11, cy - 16, cx + 11, cy - 1, 5, c);
                    break;
                case "ritual":
                    p.Line(cx, cy - 17, cx - 16, cy + 12, 5, c);
                    p.Line(cx, cy - 17, cx + 16, cy + 12, 5, c);
                    p.Line(cx - 16, cy + 12, cx + 16, cy + 12, 5, c);
                    break;
                case "pendulum":
                    p.Line(cx - 14, cy - 16, cx + 14, cy - 16, 4, c);
                    p.Line(cx, cy - 16, cx + 6, cy + 6, 3.5f, c);
                    p.Disc(cx + 7, cy + 10, 7, c);
                    break;
                case "tribute":
                    p.Line(cx - 16, cy + 10, cx + 16, cy + 10, 5, c);
                    p.Line(cx - 16, cy + 10, cx - 14, cy - 10, 4, c);
                    p.Line(cx - 14, cy - 10, cx - 4, cy + 2, 4, c);
                    p.Line(cx - 4, cy + 2, cx, cy - 14, 4, c);
                    p.Line(cx, cy - 14, cx + 4, cy + 2, 4, c);
                    p.Line(cx + 4, cy + 2, cx + 14, cy - 10, 4, c);
                    p.Line(cx + 14, cy - 10, cx + 16, cy + 10, 4, c);
                    break;
                default: // a main-deck engine: a cut gem
                    p.Tri(new Vector2(cx, cy - 16), new Vector2(cx + 14, cy), new Vector2(cx - 14, cy), c);
                    p.Tri(new Vector2(cx - 14, cy), new Vector2(cx + 14, cy), new Vector2(cx, cy + 16), Mul(c, 0.82f));
                    break;
            }
        }

        /// <summary>
        /// A deck's pin in a box (size × size) at (x, y): its badge, and its year on a ribbon across the bottom ('05). Dim: a
        /// pin you can't see yet (grey and faint). A null deck draws an empty socket.
        /// </summary>
        public static RectTransform Pin(Transform parent, float x, float y, float size, RoadDeck? deck, bool gold, bool dim = false)
        {
            var box = Ui.Box(parent, x, y, size, size);
            var raw = box.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            if (deck == null)
            {
                raw.texture = PinTexture("", "", false);
                raw.color = new Color(1, 1, 1, 0.25f);
                return box;
            }
            raw.texture = PinTexture(dim ? "" : deck.Style, deck.Mechanic, gold && !dim);
            if (dim) raw.color = new Color(1, 1, 1, 0.35f);
            if (deck.Era > 0 && size >= 90)
            {
                var ribbon = Ui.Box(box, size * 0.22f, size * 0.74f, size * 0.56f, size * 0.24f);
                Ui.Image(ribbon, dim ? new Color(0.2f, 0.2f, 0.22f, 0.6f) : new Color(0.1f, 0.09f, 0.08f, 0.92f)).raycastTarget = false;
                var t = Ui.Text(ribbon, "'" + (deck.Era % 100).ToString("00"), UiTheme.Floor, gold && !dim ? GoldRim : Cream);
                t.fontSize = Mathf.Max(UiTheme.Floor, Mathf.RoundToInt(size * 0.2f));
                Typography.Strong(t);
            }
            return box;
        }

        // ---- Card backs ---------------------------------------------------------------------------------------------------

        /// <summary>A card back from its look (200 × 290): the colour field, a border set in, the motif in the middle.</summary>
        public static Texture2D BackTexture(string id, string lookWords)
        {
            var key = "back|" + id + "|" + lookWords;
            if (Cache.TryGetValue(key, out var done) && done != null) return done;
            var look = Parse(lookWords);
            const int w = 200, h = 290;
            var p = new Px(w, h, look.Bg);
            var fg = look.Fg; var ac = look.Accent;
            switch (look.Motif)
            {
                case "roadmap":
                    for (int k = 0; k < 4; k++)
                    {
                        float x0 = 20 + k * 45, prev = 30;
                        for (float yy = 30; yy < 260; yy += 23)
                        {
                            float xx = x0 + Mathf.Sin(yy * 0.03f + k) * 14;
                            p.Line(x0 + Mathf.Sin(prev * 0.03f + k) * 14, prev, xx, yy, 2, fg, 0.55f);
                            prev = yy;
                        }
                    }
                    p.Line(30, 240, 170, 50, 4, ac);
                    foreach (var (sx, sy) in new[] { (30f, 240f), (77f, 177f), (123f, 113f), (170f, 50f) }) { p.Disc(sx, sy, 7, ac); p.Disc(sx, sy, 3, look.Bg); }
                    break;
                case "ticket-punch":
                    for (int k = 0; k < 5; k++)
                    {
                        float yy = 34 + k * 46;
                        p.Round(36, yy, 128, 34, 4, fg, 0.85f);
                        p.Line(120, yy + 4, 120, yy + 30, 1.5f, look.Bg, 0.7f);
                        p.Disc(140, yy + 17, 6, ac);
                    }
                    break;
                case "wavy-cancel":
                    for (int k = 0; k < 7; k++)
                    {
                        float yy = 70 + k * 22;
                        for (float xx = 18; xx < 182; xx += 6)
                            p.Line(xx, yy + Mathf.Sin(xx * 0.09f) * 5, xx + 6, yy + Mathf.Sin((xx + 6) * 0.09f) * 5, 2.4f, fg, 0.8f);
                    }
                    p.Ring(100, 145, 46, 5, ac);
                    p.Ring(100, 145, 34, 2, ac);
                    break;
                case "grid":
                    for (float xx = 20; xx <= 180; xx += 20) p.Line(xx, 20, xx, 270, 1.2f, fg, 0.6f);
                    for (float yy = 25; yy <= 265; yy += 20) p.Line(20, yy, 180, yy, 1.2f, fg, 0.6f);
                    for (int k = 0; k < 7; k++) p.Disc(20 + (k * 47 % 160), 25 + (k * 83 % 240), 4, ac);
                    break;
                case "dotted-line":
                    for (int k = -6; k < 10; k++)
                        for (float t = 0; t < 1; t += 0.06f)
                            p.Disc(k * 30 + t * 140, 290 - t * 290, 2.6f, ac, 0.9f);
                    p.Ring(100, 145, 30, 3, fg, 0.9f);
                    break;
                case "stamp-ring":
                    for (int r = 18; r <= 70; r += 13) p.Ring(100, 145, r, 3, r % 2 == 0 ? fg : ac, 0.9f);
                    for (float xx = 10; xx < 200; xx += 16) { p.Disc(xx, 6, 5, fg); p.Disc(xx, 284, 5, fg); }
                    for (float yy = 10; yy < 290; yy += 16) { p.Disc(6, yy, 5, fg); p.Disc(194, yy, 5, fg); }
                    break;
                case "doodle-bus":
                    p.Line(20, 205, 180, 205, 3, ac);
                    p.Round(44, 110, 112, 78, 12, fg, 0.9f);
                    for (int k = 0; k < 3; k++) p.Round(54 + k * 32, 122, 24, 24, 3, look.Bg);
                    p.Disc(72, 190, 12, fg); p.Disc(130, 190, 12, fg);
                    p.Disc(72, 190, 5, look.Bg); p.Disc(130, 190, 5, look.Bg);
                    for (int k = 0; k < 6; k++) p.Disc(30 + k * 28, 60 + (k % 2) * 12, 3, ac, 0.7f);
                    break;
                case "winding-road":
                    {
                        float prevX = 100 + Mathf.Sin(0) * 50;
                        for (float yy = 0; yy <= 290; yy += 5)
                        {
                            float xx = 100 + Mathf.Sin(yy * 0.025f) * 50;
                            p.Line(prevX, yy - 5, xx, yy, 34, fg, 0.95f);
                            prevX = xx;
                        }
                        prevX = 100;
                        for (float yy = 0; yy <= 290; yy += 5)
                        {
                            float xx = 100 + Mathf.Sin(yy * 0.025f) * 50;
                            if ((int)(yy / 15) % 2 == 0) p.Line(prevX, yy - 5, xx, yy, 3, ac);
                            prevX = xx;
                        }
                        break;
                    }
                default:
                    p.Ring(100, 145, 40, 6, fg);
                    break;
            }
            // The border, set in from the edge.
            p.Rect(8, 8, w - 16, 3, fg); p.Rect(8, h - 11, w - 16, 3, fg);
            p.Rect(8, 8, 3, h - 16, fg); p.Rect(w - 11, 8, 3, h - 16, fg);
            return Cache[key] = p.Texture("road back " + id);
        }

        // ---- Mat tints ----------------------------------------------------------------------------------------------------

        /// <summary>A tint's wash over your half of the mat (64 × 64, stretched): stronger at the edge, faint in the middle; a bunting's accent along the top.</summary>
        public static Texture2D TintTexture(string id, string lookWords)
        {
            var key = "tint|" + id + "|" + lookWords;
            if (Cache.TryGetValue(key, out var done) && done != null) return done;
            var look = Parse(lookWords);
            const int n = 64;
            var p = new Px(n, n, new Color(0, 0, 0, 0));
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                    float a = 0.20f + 0.24f * Mathf.Clamp01((u * u + v * v) * 3.2f);
                    p.C[y * n + x] = new Color(look.Bg.r, look.Bg.g, look.Bg.b, a);
                }
            if (look.HasAccent)
                for (int k = 0; k < 8; k++) p.Tri(new Vector2(k * 8, 0), new Vector2(k * 8 + 8, 0), new Vector2(k * 8 + 4, 7), look.Accent, 0.65f);
            var t = p.Texture("road tint " + id);
            t.filterMode = FilterMode.Bilinear;
            return Cache[key] = t;
        }

        // ---- Poster frames ------------------------------------------------------------------------------------------------

        /// <summary>A poster frame (276 × 356 around a 240 × 320 poster, its middle clear).</summary>
        public static Texture2D FrameTexture(string id, string lookWords)
        {
            var key = "frame|" + id + "|" + lookWords;
            if (Cache.TryGetValue(key, out var done) && done != null) return done;
            var look = Parse(lookWords);
            const int w = 276, h = 356, b = 18;
            var p = new Px(w, h, new Color(0, 0, 0, 0));
            var bg = look.Bg; var fg = look.Fg;
            void Band(Color c, float alpha = 1)
            {
                p.Rect(0, 0, w, b, c, alpha); p.Rect(0, h - b, w, b, c, alpha);
                p.Rect(0, b, b, h - 2 * b, c, alpha); p.Rect(w - b, b, b, h - 2 * b, c, alpha);
            }
            switch (look.Motif)
            {
                case "scalloped-edge":
                    Band(bg);
                    for (float x = 6; x < w; x += 14) { p.Disc(x, 2, 6, fg); p.Disc(x, h - 2, 6, fg); }
                    for (float y = 6; y < h; y += 14) { p.Disc(2, y, 6, fg); p.Disc(w - 2, y, 6, fg); }
                    break;
                case "beveled":
                    Band(bg);
                    p.Rect(0, 0, w, 5, Color.Lerp(bg, Color.white, 0.45f)); p.Rect(0, 0, 5, h, Color.Lerp(bg, Color.white, 0.35f));
                    p.Rect(0, h - 5, w, 5, Mul(bg, 0.55f)); p.Rect(w - 5, 0, 5, h, Mul(bg, 0.6f));
                    p.Rect(b - 3, b - 3, w - 2 * b + 6, 3, fg); p.Rect(b - 3, h - b, w - 2 * b + 6, 3, fg);
                    p.Rect(b - 3, b - 3, 3, h - 2 * b + 6, fg); p.Rect(w - b, b - 3, 3, h - 2 * b + 6, fg);
                    break;
                case "wood-grain":
                    Band(bg);
                    for (int k = 0; k < 4; k++)
                    {
                        float o = 3 + k * 4;
                        for (float x = 0; x < w; x += 6) { p.Line(x, o + Mathf.Sin(x * 0.07f + k) * 1.5f, x + 6, o + Mathf.Sin((x + 6) * 0.07f + k) * 1.5f, 1, fg, 0.6f); p.Line(x, h - o + Mathf.Sin(x * 0.05f + k), x + 6, h - o + Mathf.Sin((x + 6) * 0.05f + k), 1, fg, 0.6f); }
                        for (float y = 0; y < h; y += 6) { p.Line(o + Mathf.Sin(y * 0.06f + k) * 1.5f, y, o + Mathf.Sin((y + 6) * 0.06f + k) * 1.5f, y + 6, 1, fg, 0.6f); p.Line(w - o + Mathf.Sin(y * 0.05f + k), y, w - o + Mathf.Sin((y + 6) * 0.05f + k), y + 6, 1, fg, 0.6f); }
                    }
                    break;
                case "glow-tube":
                    Band(bg);
                    float m = b / 2f;
                    foreach (var (width, alpha, col) in new[] { (9f, 0.25f, look.Accent), (5f, 0.55f, fg), (2.2f, 1f, Color.Lerp(fg, Color.white, 0.6f)) })
                    {
                        p.Line(m, m, w - m, m, width, col, alpha); p.Line(m, h - m, w - m, h - m, width, col, alpha);
                        p.Line(m, m, m, h - m, width, col, alpha); p.Line(w - m, m, w - m, h - m, width, col, alpha);
                    }
                    break;
                case "leaf-corners":
                    Band(bg);
                    p.Rect(b - 3, b - 3, w - 2 * b + 6, 2, fg); p.Rect(b - 3, h - b + 1, w - 2 * b + 6, 2, fg);
                    p.Rect(b - 3, b - 3, 2, h - 2 * b + 6, fg); p.Rect(w - b + 1, b - 3, 2, h - 2 * b + 6, fg);
                    foreach (var (cx, cy, sx, sy) in new[] { (0f, 0f, 1f, 1f), ((float)w, 0f, -1f, 1f), (0f, (float)h, 1f, -1f), ((float)w, (float)h, -1f, -1f) })
                        for (int k = 0; k < 3; k++)
                        {
                            float a = k * 0.6f + 0.2f;
                            p.Disc(cx + sx * (14 + Mathf.Cos(a) * 16), cy + sy * (14 + Mathf.Sin(a) * 16), 8, fg);
                            p.Disc(cx + sx * (14 + Mathf.Cos(a) * 16), cy + sy * (14 + Mathf.Sin(a) * 16), 4, Color.Lerp(fg, Color.white, 0.4f));
                        }
                    break;
                default:
                    Band(bg);
                    break;
            }
            return Cache[key] = p.Texture("road frame " + id);
        }

        // ---- A souvenir as a thumbnail ------------------------------------------------------------------------------------

        /// <summary>
        /// A stand item drawn in a box (w × h at x, y): a pin as its badge, a back as a small card, a tint over a sample of mat,
        /// a frame round a blank sheet. Dim: locked.
        /// </summary>
        public static void Thumb(Transform parent, float x, float y, float w, float h, Souvenir item, Road road, bool dim)
        {
            var box = Ui.Box(parent, x, y, w, h);
            switch (item.Kind)
            {
                case "pin":
                {
                    float s = Mathf.Min(w, h);
                    Pin(box, (w - s) / 2, (h - s) / 2, s, road.Deck(item.Deck), item.GoldRim, dim);
                    break;
                }
                case "back":
                {
                    float ch = h, cw = ch * 200f / 290f;
                    if (cw > w) { cw = w; ch = cw * 290f / 200f; }
                    var card = Ui.Box(box, (w - cw) / 2, (h - ch) / 2, cw, ch);
                    var raw = card.gameObject.AddComponent<RawImage>();
                    raw.texture = BackTexture(item.Id, item.Look);
                    raw.raycastTarget = false;
                    if (dim) raw.color = new Color(1, 1, 1, 0.35f);
                    break;
                }
                case "tint":
                {
                    var mat = Ui.Box(box, 0, 0, w, h);
                    var raw = mat.gameObject.AddComponent<RawImage>();
                    raw.texture = Playmat.Painted(Playmat.SpaceYou, 0, "space");
                    raw.raycastTarget = false;
                    var over = Ui.Stretched("Tint", mat, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    over.texture = TintTexture(item.Id, item.Look);
                    over.raycastTarget = false;
                    if (dim) { raw.color = new Color(1, 1, 1, 0.35f); over.color = new Color(1, 1, 1, 0.35f); }
                    break;
                }
                case "frame":
                {
                    float fh = h, fw = fh * 276f / 356f;
                    if (fw > w) { fw = w; fh = fw * 356f / 276f; }
                    var holder = Ui.Box(box, (w - fw) / 2, (h - fh) / 2, fw, fh);
                    var sheet = Ui.Stretched("Sheet", holder, new Vector2(18f / 276, 18f / 356), new Vector2(1 - 18f / 276, 1 - 18f / 356));
                    Ui.Image(sheet, new Color(0.94f, 0.9f, 0.82f, dim ? 0.3f : 1)).raycastTarget = false;
                    var band = Ui.Stretched("Band", sheet, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.92f));
                    Ui.Image(band, new Color(0.25f, 0.3f, 0.4f, dim ? 0.3f : 1)).raycastTarget = false;
                    var raw = Ui.Stretched("Frame", holder, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    raw.texture = FrameTexture(item.Id, item.Look);
                    raw.raycastTarget = false;
                    if (dim) raw.color = new Color(1, 1, 1, 0.35f);
                    break;
                }
            }
        }

        // ---- The equipped ones, as the duel and the poster wall ask ------------------------------------------------------

        /// <summary>The equipped card back's picture, or null (none equipped, or the Road isn't loaded).</summary>
        public static Texture2D? EquippedBack(Road road, RoadState state) =>
            Equipped(road, state, "back") is Souvenir s ? BackTexture(s.Id, s.Look) : null;

        /// <summary>The equipped mat tint's wash, or null.</summary>
        public static Texture2D? EquippedTint(Road road, RoadState state) =>
            Equipped(road, state, "tint") is Souvenir s ? TintTexture(s.Id, s.Look) : null;

        /// <summary>The equipped poster frame's picture, or null.</summary>
        public static Texture2D? EquippedFrame(Road road, RoadState state) =>
            Equipped(road, state, "frame") is Souvenir s ? FrameTexture(s.Id, s.Look) : null;

        private static Souvenir? Equipped(Road road, RoadState state, string slot)
        {
            if (!state.Equipped.TryGetValue(slot, out var id)) return null;
            foreach (var s in Souvenirs.Catalogue(road, state))
                if (s.Id == id && s.Kind == slot && s.Owned) return s;
            return null;
        }

        // ---- Kit's bus ----------------------------------------------------------------------------------------------------

        /// <summary>The 5×7 dots of the sign's letters.</summary>
        private static readonly Dictionary<char, string[]> Dots = new Dictionary<char, string[]>
        {
            ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" },
            ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
        };

        // The six PNGs share one blank sign. Draw on the loaded copy before StoryBackdrops uploads it.
        internal static void PrintBusSign(Texture2D picture)
        {
            float step = Mathf.Min(picture.width / 1920f, picture.height / 1080f) * 7;
            float cx = picture.width * (1002f / 1920), cy = picture.height * (1 - 241f / 1080);
            int radius = Mathf.RoundToInt(step * 0.4f);
            var amber = Hex("#FFCA56", Color.yellow);
            const string sign = "9 DEPOT";
            for (int i = 0; i < sign.Length; i++)
            {
                var rows = Dots[sign[i]];
                for (int r = 0; r < 7; r++)
                    for (int k = 0; k < 5; k++)
                    {
                        if (rows[r][k] != '1') continue;
                        int x = Mathf.RoundToInt(cx + (6 * i + k - 20) * step);
                        int y = Mathf.RoundToInt(cy + (3 - r) * step);
                        for (int dy = -radius; dy <= radius; dy++)
                            for (int dx = -radius; dx <= radius; dx++)
                                if (dx * dx + dy * dy <= radius * radius)
                                    picture.SetPixel(x + dx, y + dy, amber);
                    }
            }
        }

        /// <summary>
        /// Kit's bus at a restoration stage (0-5; 960 × 540, the story's backdrop size): a retired route bus at a dusk stop, its
        /// sign stuck on "9 DEPOT". Stage 1 puts poster frames in the windows, 2 lights the sign, 3 new tyres, 4 the Pilot's Log
        /// wall in the back windows, 5 fresh paint, bunting and the photo's flash.
        /// </summary>
        internal static BackdropCanvas Bus(int stage)
        {
            stage = Mathf.Clamp(stage, 0, Road.MaxBusStage);
            var c = new BackdropCanvas(StoryBackdrops.Width, StoryBackdrops.Height, Hex("#1E2538", Color.black));
            Color H(string hex) => Hex(hex, Color.magenta);
            // Dusk sky, low hills, the road.
            c.Band(0, 330, H("#27304A"), H("#B87A55"));
            c.Glow(760, 300, 220, H("#F2B15A"), 0.25f);
            c.Poly(H("#3A3A48"), 1, new Vector2(0, 330), new Vector2(0, 280), new Vector2(160, 250), new Vector2(330, 290), new Vector2(520, 245), new Vector2(720, 285), new Vector2(960, 255), new Vector2(960, 330));
            c.Band(330, 540, H("#4A4A50"), H("#2A2A30"));
            c.Rect(0, 330, 960, 4, H("#8A8A80"), 0.6f);
            for (float x = 20; x < 960; x += 90) c.Rect(x, 470, 50, 6, H("#C8B878"), 0.5f);
            // The bus stop's post and timetable.
            c.Rect(866, 180, 6, 230, H("#8A8F96"));
            c.Rect(838, 170, 62, 44, H("#2F6F8A"));
            c.Disc(869, 192, 14, H("#E8E1CF"));
            // The body: faded and rusty at first, cream and teal once painted.
            bool painted = stage >= 5;
            var body = painted ? H("#EDE3C8") : stage >= 3 ? H("#C9BFA4") : H("#9A9580");
            var stripe = painted ? H("#2F7F86") : H("#5E6F6A");
            float bx = 150, by = 170, bw = 650, bh = 230;
            c.Shadow(bx + bw / 2, by + bh + 14, bw / 2 + 20, 22, 0.55f);
            c.Rect(bx, by + 16, bw, bh - 16, body, Mul(body, 0.82f));
            c.Rect(bx + 16, by, bw - 32, 18, body);
            c.Disc(bx + 16, by + 16, 16, body);
            c.Disc(bx + bw - 16, by + 16, 16, body);
            c.Rect(bx, by + 150, bw, 22, stripe);
            c.Rect(bx, by + bh - 10, bw, 10, Mul(body, 0.55f));
            if (!painted)
            {
                var rng = new System.Random(9 + stage);
                int spots = stage >= 3 ? 6 : 16;
                for (int i = 0; i < spots; i++)
                    c.Disc(bx + 20 + (float)rng.NextDouble() * (bw - 40), by + 30 + (float)rng.NextDouble() * (bh - 60), 3 + (float)rng.NextDouble() * 7, H("#7A4A2A"), 0.55f);
            }
            // The front: windscreen, the sign box over it, the door.
            c.Rect(bx + bw - 120, by + 50, 110, 92, H("#1A2230"), H("#2E3A4C"));
            c.Line(bx + bw - 116, by + 56, bx + bw - 60, by + 136, 3, Color.white, 0.12f);
            c.Rect(bx + bw - 150, by + 14, 140, 32, H("#0B0B0E"));
            var amber = H("#FFB43A");
            float lit = stage >= 2 ? 1f : 0f;
            float dx = bx + bw - 143, dy = by + 19;
            foreach (char ch in "9 DEPOT")
            {
                if (Dots.TryGetValue(ch, out var rows))
                    for (int r = 0; r < 7; r++)
                        for (int k = 0; k < 5; k++)
                            if (rows[r][k] == '1') c.Disc(dx + k * 3.4f, dy + r * 3.2f, 1.25f, amber, lit);
                dx += 19;
            }
            if (stage >= 2) c.Glow(bx + bw - 80, by + 30, 70, amber, 0.18f);
            c.Rect(bx + bw - 190, by + 52, 56, 166, H("#2A2E36"));
            c.Line(bx + bw - 162, by + 56, bx + bw - 162, by + 214, 2, Color.black, 0.5f);
            // The side windows: dark glass; posters framed in them from stage 1; the Log wall's pins at the back from stage 4.
            for (int i = 0; i < 6; i++)
            {
                float wx = bx + 22 + i * 70, wy = by + 52;
                c.Rect(wx, wy, 60, 84, H("#17202C"), H("#2A3646"));
                c.Line(wx + 4, wy + 6, wx + 30, wy + 70, 3, Color.white, 0.08f);
                if (stage >= 1 && i >= 2)
                {
                    c.Rect(wx + 10, wy + 10, 40, 56, H("#B8862F"));
                    c.Rect(wx + 13, wy + 13, 34, 50, H("#EFE6D2"));
                    c.Rect(wx + 15, wy + 17, 30, 9, Color.HSVToRGB(i * 0.17f % 1, 0.55f, 0.6f));
                }
                if (stage >= 4 && i < 2)
                    for (int k = 0; k < 9; k++)
                        c.Disc(wx + 12 + (k % 3) * 18, wy + 16 + (k / 3) * 24, 6, Color.HSVToRGB((k * 0.13f + i * 0.3f) % 1, 0.6f, 0.7f), 0.9f);
            }
            // Wheels: worn and grey, then new tyres with bright hubs.
            foreach (var wx in new[] { bx + 120, bx + bw - 140 })
            {
                c.Disc(wx, by + bh + 2, 40, stage >= 3 ? H("#121214") : H("#3A3A3C"));
                c.Disc(wx, by + bh + 2, 20, stage >= 3 ? H("#D8DCE2") : H("#6A6A66"));
                c.Disc(wx, by + bh + 2, 7, stage >= 3 ? H("#8A9096") : H("#4A4A46"));
            }
            // Stage 5: bunting along the roof and the photo's flash.
            if (stage >= 5)
            {
                for (int i = 0; i < 16; i++)
                {
                    float x0 = bx + 10 + i * 40;
                    c.Poly(Color.HSVToRGB(i * 0.13f % 1, 0.6f, 0.85f), 1, new Vector2(x0, by - 6), new Vector2(x0 + 30, by - 6), new Vector2(x0 + 15, by + 16));
                }
                c.Line(bx, by - 6, bx + bw, by - 6, 2, H("#3A3A3A"));
                c.Glow(110, 120, 160, Color.white, 0.22f);
            }
            c.Grain(0, 0, 960, 540, 0.03f, 2.2f, 7);
            c.Finish(0.35f, 0.92f);
            return c;
        }
    }
}
