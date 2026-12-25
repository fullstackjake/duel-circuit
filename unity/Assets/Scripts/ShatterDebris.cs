using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-23's glass chips and sparks (docs/dev/FINAL-BLOW-SPEC-2026-12-25.md, section 4): a port of the design's
    /// fracture.js buildGlass(), seed 9193. Its LCG is called in fracture.js's exact order (spokes and their branches,
    /// cross-links and facets, then the debris and the dust); only the 102 chips and 156 sparks are kept, as the cracks are
    /// drawn from Broken-glass.png. Built once, on first use. Presentation only: this RNG is its own and never touches the
    /// duel's, UnityEngine.Random or the response log. Positions are plate units (top-left origin, 400 x 400, y down).
    /// `fbrandom`: a check's build-time mutant seeds it from the clock instead.
    /// </summary>
    public static class ShatterDebris
    {
        public const uint Seed = 9193;
        public struct Chip { public Vector2 At, Velocity; public float Z, Spin, Rz, Ry, Tilt, Delay, Life, Size, Ratio, Bright; public bool Rim; }
        public struct Spark { public Vector2 At, Velocity; public float Delay, Life, Width; }

        private static Chip[]? _chips;
        private static Spark[]? _sparks;

        public static IReadOnlyList<Chip> Chips => ChipArray;     // 102, fracture.js order
        public static IReadOnlyList<Spark> Sparks => SparkArray;  // 156
        // Callers index these with `for` (never `foreach`: an IReadOnlyList enumerator boxes, which FB-14 would catch).

        internal static Chip[] ChipArray { get { if (_chips == null) Build(); return _chips!; } }
        internal static Spark[] SparkArray { get { if (_sparks == null) Build(); return _sparks!; } }

        /// <summary>fracture.js rng(): <c>seed = 1664525 x seed + 1013904223</c> (mod 2^32), returned over 2^32.</summary>
        public static double Next(ref uint state)
        {
            state = unchecked(1664525u * state + 1013904223u);
            return state / 4294967296.0;
        }

        /// <summary>For checks: the LCG's first <paramref name="count"/> outputs from <see cref="Seed"/> (0.798837, 0.118280, 0.342681, ...).</summary>
        public static double[] DebugFirstOutputs(int count)
        {
            var o = new double[count];
            uint s = Seed;
            for (int i = 0; i < count; i++) o[i] = Next(ref s);
            return o;
        }

        private const double X = 288, Y = 176, Tau = Math.PI * 2;
        private static readonly double[] Dirs = { -.34, .04, .48, .96, 1.46, 1.92, 2.36, 2.74, 3.08, 3.29, 4.21, 4.6, 5.14, 5.45 };
        private const int Radii = 12;   // fracture.js's [8, 16, 27, 44, 62, 83, 112, 143, 184, 227, 290, 380]
        /// <summary>Where the rim chips and a third of the sparks leave from: the glass's edge and the broken seam.</summary>
        private static readonly Vector2[] Roots =
        {
            new Vector2(13, 104), new Vector2(66, 56), new Vector2(371, 141), new Vector2(366, 228), new Vector2(302, 225),
            new Vector2(131, 210), new Vector2(380, 324), new Vector2(50, 378), new Vector2(335, 366), new Vector2(273, 62),
        };

        private static void Build()
        {
            uint seed = BoardView.BuildMutant == "fbrandom" ? unchecked((uint)Environment.TickCount) : Seed;
            uint s = seed;
            double Rand() => Next(ref s);

            // The cracks (fracture.js lines 17-50). Their geometry lives in Broken-glass.png; only the LCG's calls are kept,
            // in order, so the debris below draws the same numbers. No branch below depends on geometry, only on draws.
            for (int i = 0; i < Dirs.Length; i++)
            {
                Rand();                                             // the spoke's delay
                for (int k = 0; k < Radii; k++)
                {
                    Rand();                                         // the spoke point's angle jitter
                    Rand();                                         // its radius jitter
                    if (k > 1 && k < 10 && Rand() < .61)            // a branch (the draw only happens for k 2..9)
                    {
                        Rand(); Rand();                             // its side, then its turn
                        for (int j = 0; j < 3; j++) { Rand(); Rand(); }   // each piece's length, then its bend
                    }
                }
            }
            for (int i = 0; i < Dirs.Length; i++)
            {
                for (int k = 1; k < 10; k++)
                {
                    if (Rand() < (k == 1 ? .9 : k < 4 ? .45 : .145))
                    {
                        Rand();                                     // which point of the next spoke
                        Rand(); Rand();                             // the midpoint's x and y jitter
                    }
                    if (Rand() < .43) Rand();                      // a facet, and its lightness
                }
            }

            // The debris (fracture.js lines 53-62): 44 from the impact, then 58 from the rim roots.
            var chips = new Chip[102];
            for (int i = 0; i < chips.Length; i++)
            {
                bool rim = i >= 44;
                Vector2 at = rim ? Roots[i % Roots.Length] : new Vector2((float)X, (float)Y);
                double angle = rim ? Math.Atan2(at.y - 210, at.x - 194) + (Rand() - .5) * 1.8 : Rand() * Tau;
                double r = Rand();
                double size = 3 + r * r * 17;
                double speed = 75 + Rand() * 245;
                double delay = rim ? .4 + Rand() * .26 : .07 + Rand() * .16;
                var c = new Chip
                {
                    At = at,
                    Velocity = new Vector2((float)(speed * Math.Cos(angle)), (float)(speed * Math.Sin(angle) - 95)),
                    Rim = rim,
                };
                // The object literal's order: z, spin, rz, ry, tilt, (delay), life, (size), ratio, bright.
                c.Z = (float)((Rand() - .34) * 210);
                c.Spin = (float)((Rand() - .5) * 13);
                c.Rz = (float)(Rand() * Tau);
                c.Ry = (float)(Rand() * Tau);
                c.Tilt = (float)(3 + Rand() * 12);
                c.Delay = (float)delay;
                c.Life = (float)(.53 + Rand() * .85);
                c.Size = (float)size;
                c.Ratio = (float)(.14 + Rand() * .56);
                c.Bright = (float)Rand();
                chips[i] = c;
            }

            // The dust (fracture.js lines 63-67): every third from a root, the rest from the impact.
            var sparks = new Spark[156];
            for (int i = 0; i < sparks.Length; i++)
            {
                double a = Rand() * Tau, v = 118 + Rand() * 457;
                bool root = i % 3 == 0;
                var sp = new Spark
                {
                    At = root ? Roots[i % 10] : new Vector2((float)X, (float)Y),
                    Velocity = new Vector2((float)(Math.Cos(a) * v), (float)(Math.Sin(a) * v - 80)),
                };
                sp.Delay = (float)(root ? .4 + Rand() * .28 : Rand() * .16);
                sp.Life = (float)(.26 + Rand() * .71);
                sp.Width = (float)(.45 + Rand() * 1.15);
                sparks[i] = sp;
            }
            _chips = chips;
            _sparks = sparks;
        }
    }

    /// <summary>
    /// Live chips (or sparks) as one mesh, plate units (fracture.js fragments()). Rebuilt only when <see cref="T"/> changes.
    /// Each chip is its four projected corners (a quad in its face's colour), the lit triangle over it, its bright rim
    /// (a-b-c) and its hot edge (m-c); each spark a thin quad. The graphic's rect is the plate's 400 x 400, centred.
    /// `fballoc`: a check's mutant allocates a vertex list each rebuild.
    /// </summary>
    public sealed class GlassChips : MaskableGraphic
    {
        public enum Layer { Back, Front, Sparks }
        public Layer Which;
        public bool Gentle;
        private float _t = -1;
        /// <summary>Design seconds since contact; set by PlateShatter. A change marks the mesh dirty.</summary>
        public float T
        {
            get => _t;
            set { if (value == _t) return; _t = value; SetVerticesDirty(); }
        }
        internal PlateShatter.Colours Colours;
        private static readonly Color SideOn = new Color32(0x20, 0x28, 0x3C, 0xFF), Ember = new Color32(0xFF, 0xD5, 0x97, 0xFF);
        private List<UIVertex>? _mutantJunk;

        /// <summary>For checks: draw nothing (the band outside the plate compared with and without the chips, FB-13b).</summary>
        internal bool DebugHidden
        {
            get => _hidden;
            set { if (value == _hidden) return; _hidden = value; SetVerticesDirty(); }
        }
        private bool _hidden;

        /// <summary>
        /// The share of Bold's travel and size the chips move with: Gentle a third. `fbgentlefar`: a check's mutant gives
        /// Gentle's every fourth chip Bold's travel and size.
        /// </summary>
        private float Reach => Gentle && BoardView.DebugStage1Mutant != "fbgentlefar" ? .33f : 1f;

        /// <summary>For checks: the indexes (into <see cref="ShatterDebris.Chips"/>) this layer draws at <see cref="T"/>, added to <paramref name="into"/>.</summary>
        internal void DebugLiveIndexes(List<int> into)
        {
            if (Which == Layer.Sparks || _t < 0 || _t > 2.1f) return;
            var chips = ShatterDebris.ChipArray;
            for (int i = 0; i < chips.Length; i++)
                if (Drawn(i, _t, Which == Layer.Back, Gentle, Reach, out _, out _, out _)) into.Add(i);
        }

        /// <summary>
        /// For checks: chip <paramref name="index"/> as this layer draws it at design second <paramref name="t"/>: its travel
        /// (fracture.js's distance factor, before perspective and gravity) and its size before perspective. False when this
        /// layer doesn't draw it then.
        /// </summary>
        internal bool DebugChipAt(int index, float t, out float travel, out float size)
        {
            travel = size = 0;
            if (Which == Layer.Sparks || index < 0 || index >= ShatterDebris.ChipArray.Length) return false;
            return Drawn(index, t, Which == Layer.Back, Gentle, Reach, out travel, out size, out _);
        }

        /// <summary>For checks: Bold's travel and size for chip <paramref name="index"/> at <paramref name="t"/> (the reference Gentle is a third of).</summary>
        internal static void DebugBoldChipAt(int index, float t, out float travel, out float size)
        {
            var s = ShatterDebris.ChipArray[index];
            float u = Mathf.Max(0, t - s.Delay);
            travel = (1 - Mathf.Exp(-1.2f * u)) / 1.2f;
            size = s.Size;
        }

        /// <summary>Whether chip <paramref name="i"/> is drawn at <paramref name="t"/> (its depth side, Gentle's every fourth, alive, on screen, not faded out).</summary>
        private static bool Drawn(int i, float t, bool behind, bool gentle, float v, out float travel, out float size, out float alpha)
        {
            ref readonly var s = ref ShatterDebris.ChipArray[i];
            travel = size = alpha = 0;
            if ((s.Z < 0) != behind || gentle && i % 4 != 0) return false;
            float u = t - s.Delay;
            if (u < 0 || u > s.Life) return false;
            float k = u / s.Life;
            travel = (1 - Mathf.Exp(-1.2f * u)) / 1.2f * v;
            size = s.Size * v;
            float z = 1 / (1 - s.Z * travel / 520);
            float x = 200 + (s.At.x + s.Velocity.x * travel - 200) * z;
            float y = 190 + (s.At.y + s.Velocity.y * travel + v * 224 * u * u - 190) * z;
            if (x < -165 || x > 565 || y < -75 || y > 482) return false;
            float labelClear = 1 - Ramp(204, 239, y) * (1 - Ramp(357, 391, y)) * Ramp(0, 36, x) * (1 - Ramp(329, 368, x));
            alpha = labelClear * (1 - Ramp(.4f, 1, k)) * Ramp(0, .04f, u) * (.56f + .44f * s.Bright);
            return alpha > 0.002f;
        }

        /// <summary>How many chips (or sparks) this layer draws at <see cref="T"/>.</summary>
        public int Live { get { uint h = 0; return Emit(null, ref h); } }

        /// <summary>FNV-1a of the drawn chips' four corners (plate units, rounded to 0.01), continuing <paramref name="hash"/> (start it at 2166136261).</summary>
        internal void Hash(ref uint hash) => Emit(null, ref hash, hashing: true);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (BoardView.DebugStage1Mutant == "fballoc") { _mutantJunk = new List<UIVertex>(256); _mutantJunk.Add(default); }
            uint h = 0;
            Emit(vh, ref h);
        }

        private static float Ramp(float a, float b, float t) => FinalBlowTiming.Ramp(a, b, t);
        /// <summary>A plate point (top-left, y down) in the graphic's own space (centre origin, y up).</summary>
        private static Vector2 P(float x, float y) => new Vector2(x - 200, 200 - y);

        private int Emit(VertexHelper? vh, ref uint hash, bool hashing = false)
        {
            float t = _t;
            if (t < 0 || t > 2.1f || _hidden && vh != null) return 0;
            return Which == Layer.Sparks ? EmitSparks(vh, t) : EmitChips(vh, t, Which == Layer.Back, ref hash, hashing);
        }

        private int EmitChips(VertexHelper? vh, float t, bool behind, ref uint hash, bool hashing)
        {
            var chips = ShatterDebris.ChipArray;
            var pal = Colours;
            int live = 0;
            float v = Reach;
            for (int i = 0; i < chips.Length; i++)
            {
                if (!Drawn(i, t, behind, Gentle, v, out float travel, out _, out float alpha)) continue;
                live++;
                if (vh == null && !hashing) continue;
                ref readonly var s = ref chips[i];
                float u = t - s.Delay;
                float z = 1 / (1 - s.Z * travel / 520);
                float x = 200 + (s.At.x + s.Velocity.x * travel - 200) * z;
                float y = 190 + (s.At.y + s.Velocity.y * travel + v * 224 * u * u - 190) * z;

                float angle = s.Rz + s.Spin * u, pitch = s.Ry + u * s.Tilt;
                float sx = Mathf.Sin(angle), cx = Mathf.Cos(angle), cy = Mathf.Cos(pitch), sy = Mathf.Sin(pitch);
                float d = s.Size * v * z, w = s.Ratio * d;
                // Rotate the chip about its local Y and Z axes, then project its corners (fracture.js project()).
                Vector2 Project(float hh, float j)
                {
                    float f = 500 / (500 + hh * sy);
                    return P(x + f * (hh * cx * cy - j * sx), y + f * (hh * sx * cy + j * cx));
                }
                Vector2 a = Project(-d, -w * .4f), b = Project(.25f * d, -w), c = Project(d, .6f * w), m = Project(-.17f * d, .95f * w);
                if (hashing) { Fnv(ref hash, a); Fnv(ref hash, b); Fnv(ref hash, c); Fnv(ref hash, m); continue; }

                float face = Mathf.Abs(cy);
                bool shine = face > .925f;
                Color body = shine ? pal.Light : face > .45f ? pal.Deep : SideOn;
                Color lit = shine ? new Color(1, 1, 1, 0xCD / 255f) : new Color(pal.Edge.r, pal.Edge.g, pal.Edge.b, 0xA0 / 255f);
                Color rim = shine ? Color.white : pal.Light;
                Quad(vh!, a, b, c, m, Fade(body, alpha));
                Tri(vh!, a, b, m, Fade(lit, alpha));
                Polyline(vh!, a, b, c, shine ? 1.5f : 1f, Fade(rim, alpha));
                Line(vh!, m, c, 1f, Fade(pal.Hot, alpha));
            }
            return live;
        }

        private int EmitSparks(VertexHelper? vh, float t)
        {
            if (Gentle) return 0;
            var sparks = ShatterDebris.SparkArray;
            var pal = Colours;
            int live = 0;
            for (int i = 0; i < sparks.Length; i++)
            {
                ref readonly var s = ref sparks[i];
                float u = t - s.Delay;
                if (u <= 0 || u >= s.Life) continue;
                float v = (1 - Mathf.Exp(-2.4f * u)) / 2.4f;
                float x = s.At.x + s.Velocity.x * v, y = s.At.y + s.Velocity.y * v + u * u * 132;
                float q = 1 - u / s.Life, l = .042f * q * q;
                if (x > 26 && x < 365 && y > 232 && y < 369) continue;   // never over the readout
                float alpha = 1 - Ramp(.12f, 1, u / s.Life);
                if (alpha <= 0.002f) continue;
                live++;
                if (vh == null) continue;
                Line(vh, P(x, y), P(x - l * s.Velocity.x, y - l * (s.Velocity.y + u * 260)), s.Width, Fade(i % 4 != 0 ? pal.Light : Ember, alpha));
            }
            return live;
        }

        private Color32 Fade(Color c, float alpha)
        {
            var tint = color;
            return new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a * alpha * tint.a);
        }

        private static void Fnv(ref uint hash, Vector2 p)
        {
            int xi = Mathf.RoundToInt(p.x * 100), yi = Mathf.RoundToInt(p.y * 100);
            for (int i = 0; i < 4; i++) { hash = unchecked((hash ^ (uint)((xi >> (8 * i)) & 0xFF)) * 16777619u); }
            for (int i = 0; i < 4; i++) { hash = unchecked((hash ^ (uint)((yi >> (8 * i)) & 0xFF)) * 16777619u); }
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            int n = vh.currentVertCount;
            vh.AddVert(a, col, Vector4.zero);
            vh.AddVert(b, col, Vector4.zero);
            vh.AddVert(c, col, Vector4.zero);
            vh.AddVert(d, col, Vector4.zero);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n, n + 2, n + 3);
        }

        private static void Tri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            int n = vh.currentVertCount;
            vh.AddVert(a, col, Vector4.zero);
            vh.AddVert(b, col, Vector4.zero);
            vh.AddVert(c, col, Vector4.zero);
            vh.AddTriangle(n, n + 1, n + 2);
        }

        private static Vector2 Normal(Vector2 from, Vector2 to)
        {
            var e = to - from;
            float len = e.magnitude;
            return len < 1e-4f ? Vector2.zero : new Vector2(-e.y / len, e.x / len);
        }

        /// <summary>A straight stroke, <paramref name="width"/> wide, centred on the line (canvas lineCap butt).</summary>
        internal static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color32 col)
        {
            var n = Normal(a, b) * (width / 2);
            Quad(vh, a + n, b + n, b - n, a - n, col);
        }

        /// <summary>A two-piece stroke a-b-c as one strip, mitred at b (the mitre capped at twice the width).</summary>
        private static void Polyline(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, float width, Color32 col)
        {
            float h = width / 2;
            var n1 = Normal(a, b);
            var n2 = Normal(b, c);
            var mid = n1 + n2;
            float ml = mid.magnitude;
            Vector2 nb;
            if (ml < 1e-3f) nb = n1 * h;
            else
            {
                mid /= ml;
                float cos = Mathf.Max(0.5f, Mathf.Abs(Vector2.Dot(mid, n1)));
                nb = mid * (h / cos);
            }
            int i = vh.currentVertCount;
            vh.AddVert(a + n1 * h, col, Vector4.zero);
            vh.AddVert(a - n1 * h, col, Vector4.zero);
            vh.AddVert(b + nb, col, Vector4.zero);
            vh.AddVert(b - nb, col, Vector4.zero);
            vh.AddVert(c + n2 * h, col, Vector4.zero);
            vh.AddVert(c - n2 * h, col, Vector4.zero);
            vh.AddTriangle(i, i + 2, i + 3);
            vh.AddTriangle(i, i + 3, i + 1);
            vh.AddTriangle(i + 2, i + 4, i + 5);
            vh.AddTriangle(i + 2, i + 5, i + 3);
        }
    }
}
