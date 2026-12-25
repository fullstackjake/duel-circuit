using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// A vertical two-colour gradient over a graphic's mesh (JAK-163: the LP digits and the LP bar's segments). Each
    /// vertex's colour is multiplied by the gradient at its height, top colour at the mesh's top, bottom at its bottom. On
    /// a text, glyphs in a rich-text colour (the LP rolling red or green) keep that colour: only the text's own colour
    /// takes the gradient.
    /// </summary>
    public sealed class UiGradient : BaseMeshEffect
    {
        private static readonly List<UIVertex> Stream = new List<UIVertex>();
        private Color _top = Color.white, _bottom = Color.white;
        /// <summary>Across instead of down: <see cref="Set"/>'s first colour at the mesh's left, its second at its right (the turn badge).</summary>
        public bool Horizontal;

        public void Set(Color top, Color bottom)
        {
            if (_top == top && _bottom == bottom) return;
            _top = top;
            _bottom = bottom;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>For checks: the gradient's two colours.</summary>
        public (Color top, Color bottom) Colors => (_top, _bottom);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            Stream.Clear();
            vh.GetUIVertexStream(Stream);
            float min = float.MaxValue, max = float.MinValue;
            foreach (var v in Stream) { float at = Horizontal ? -v.position.x : v.position.y; min = Mathf.Min(min, at); max = Mathf.Max(max, at); }
            float span = Mathf.Max(0.0001f, max - min);
            Color32 own = graphic.color;
            bool text = graphic is Text;
            for (int i = 0; i < Stream.Count; i++)
            {
                var v = Stream[i];
                // A rich-text colour (not the text's own): left as it is.
                if (text && (Mathf.Abs(v.color.r - own.r) > 2 || Mathf.Abs(v.color.g - own.g) > 2 || Mathf.Abs(v.color.b - own.b) > 2)) continue;
                var g = Color.Lerp(_bottom, _top, ((Horizontal ? -v.position.x : v.position.y) - min) / span);
                Color c = v.color;
                v.color = new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
                Stream[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Stream);
        }
    }

    /// <summary>A shear that leans a text's glyphs forward (x += y × <see cref="Amount"/>), as the panels' condensed type does.</summary>
    public sealed class UiSkew : BaseMeshEffect
    {
        private static readonly List<UIVertex> Stream = new List<UIVertex>();
        public float Amount = 0.06f;

        /// <summary>Where a point of the graphic's own mesh is drawn once leaned (checks measure glyphs with it).</summary>
        public Vector3 Lean(Vector3 p) => new Vector3(p.x + p.y * Amount, p.y, p.z);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0 || Amount == 0) return;
            Stream.Clear();
            vh.GetUIVertexStream(Stream);
            for (int i = 0; i < Stream.Count; i++)
            {
                var v = Stream[i];
                v.position = Lean(v.position);
                Stream[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Stream);
        }
    }

    /// <summary>
    /// The additive UI material for the panels' glints and flares (YgoCampaign/UiAdditive, in Resources): a glow brightens what is
    /// under it, as the design's 'lighter' does. Null when the shader is missing or unsupported (they then blend normally).
    /// </summary>
    public static class UiGlow
    {
        private static Material? _material;
        private static bool _missing;

        public static Material? Material
        {
            get
            {
                if (_material != null || _missing) return _material;
                var shader = Resources.Load<Shader>("UiAdditive");
                _missing = shader == null || !shader.isSupported;
                if (_missing) { Debug.LogWarning("UiAdditive shader is missing or unsupported; the panels' glints blend normally."); return null; }
                _material = new Material(shader!) { name = "UI additive (panels)" };
                return _material;
            }
        }
    }

    /// <summary>
    /// UI materials that draw a graphic with less colour (YgoCampaign/UiSaturation, in Resources): <see cref="For"/>(0) is fully
    /// grey, 1 as drawn. One shared material per saturation (hundredths), so many graphics can use one. Stencil-aware: a
    /// masked graphic (the duelist portrait) keeps its mask. Null when the shader is missing or unsupported (with a warning
    /// once): callers then fall back to a plain tint. The defeated portrait uses it (JAK-163); JAK-23's shatter can too.
    /// </summary>
    public static class UiSaturation
    {
        private static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();
        private static Shader? _shader;
        private static bool _missing;

        public static Material? For(float saturation)
        {
            if (_missing) return null;
            int key = Mathf.RoundToInt(Mathf.Clamp01(saturation) * 100);
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            if (_shader == null)
            {
                _shader = Resources.Load<Shader>("UiSaturation");
                _missing = _shader == null || !_shader.isSupported;
                if (_missing) { Debug.LogWarning("UiSaturation shader is missing or unsupported; greyed graphics are only tinted."); return null; }
            }
            var material = new Material(_shader!) { name = $"UI saturation {key}%" };
            material.SetFloat("_Saturation", key / 100f);
            Cache[key] = material;
            return material;
        }

        private static Material? _driven;

        /// <summary>One shared material that reads saturation and brightness per vertex (uv1), set by UiSaturationLevel (JAK-23).
        /// At levels (1, 1) it draws as UI/Default does. Null when the shader is missing or unsupported.</summary>
        public static Material? Driven
        {
            get
            {
                if (_driven != null) return _driven;
                var any = For(1);   // loads the shader (and warns once when it is missing)
                if (any == null || _shader == null) return null;
                _driven = new Material(_shader) { name = "UI saturation (per vertex)" };
                _driven.SetFloat("_Saturation", 1);
                _driven.SetFloat("_VertexLevels", 1);
                return _driven;
            }
        }
    }

    /// <summary>
    /// Writes a graphic's saturation and brightness into its vertices' uv1 (JAK-23), read by <see cref="UiSaturation.Driven"/>:
    /// the defeated plate's colour drains without swapping materials (a masked graphic would get a new stencil copy each time).
    /// Levels are quantised to 1/64, so an unchanged frame dirties nothing. No allocations per rebuild (a shared vertex list).
    /// </summary>
    public sealed class UiSaturationLevel : BaseMeshEffect
    {
        private const float Step = 1f / 64;
        private float _saturation = 1, _brightness = 1;

        /// <summary>Sets both (1, 1: as drawn). Marks the mesh dirty only when a value changes by 1/64 or more.</summary>
        public void Set(float saturation, float brightness)
        {
            float s = Mathf.Round(Mathf.Clamp01(saturation) / Step) * Step;
            float b = Mathf.Round(Mathf.Clamp01(brightness) / Step) * Step;
            if (Mathf.Approximately(s, _saturation) && Mathf.Approximately(b, _brightness)) return;
            _saturation = s;
            _brightness = b;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public (float saturation, float brightness) Levels => (_saturation, _brightness);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var uv = new Vector4(_saturation, _brightness, 0, 0);
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.uv1 = uv;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
