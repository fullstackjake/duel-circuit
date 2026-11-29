// The Album's covers, ink and metal (docs/dev/ALBUM-NEXT-ART-2026-11-29.md sections 1.3 and 4.1; AlbumMaterials.cs makes
// the materials and paints the tiles). One UI shader, three modes chosen by a local keyword:
//   ALBUM_SURFACE  a cover material (leather, cloth, board...): the vertex colour is the row's hex; the tile (R height,
//                  G cavity, B fibre variation) is sampled in canvas space, so parts of one cover continue into each other
//                  and nothing stretches; a second sample turned 37 degrees at 0.37 scale breaks the repeat; a normal from
//                  the height lights the grain from _AlbumLight, and a sheen follows it.
//   ALBUM_FOIL     foil stamping and metal (titles, rules, corners, plates): the vertex colour is the metal; a highlight band
//                  through the light, faint brushing; HOLO adds a rainbow by angle. Works on sprites and on Text.
//   ALBUM_INK      a rubber stamp's ink: breakup, voids and an uneven press from a speckle tile sampled in canvas space.
// _AlbumLight is one global (xy: the light on the screen, 0..1 from the bottom left; z: 0..1 how near the pointer is;
// w: 1 foils on, 0 off) set once a frame: a moving light rebuilds no canvas. Stencil, RectMask2D clip and alpha clip as
// CardFoil.shader. No textures but the tile and the sprite; no grab pass.
Shader "YgoCampaign/AlbumPrint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite or font", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Tile ("Surface tile (R height, G cavity, B fibre) or ink voids", 2D) = "gray" {}
        _TilePx ("Layout px one tile spans", Float) = 256
        _WorldScale ("The cover's own scale (thumbs: 0.2)", Float) = 1
        _Surf ("Relief, height tone, cavity tone, fibre tone", Vector) = (2, 0.2, 0.3, 0.2)
        _Spec ("Sheen, shininess, velvet, repeat breakup", Vector) = (0.2, 16, 0, 0.15)
        _Foil ("Band width, band strength, brushing, base low", Vector) = (0.35, 0.45, 0.5, 0.78)
        _Ink ("Void cut, void floor, press low, fine low", Vector) = (0.88, 0.55, 0.8, 0.86)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            // multi_compile, not shader_feature: the materials are made at runtime, so a feature would be stripped.
            #pragma multi_compile_local ALBUM_SURFACE ALBUM_FOIL ALBUM_INK
            #pragma multi_compile_local _ ALBUM_HOLO

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 world : TEXCOORD1;
                float4 screen : TEXCOORD2;
            };

            sampler2D _MainTex;
            sampler2D _Tile;
            float4 _Tile_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _TilePx, _WorldScale;
            float4 _Surf, _Spec, _Foil, _Ink;
            float4 _AlbumLight;
            float _FoilIntensity;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float3 Rainbow(float t)
            {
                return 0.5 + 0.5 * cos(6.2831853 * (t + float3(0, 0.33, 0.67)));
            }

            // The light's direction at this pixel: from the pixel toward the light, a little above the page.
            float3 LightAt(float2 sp)
            {
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1);
                float2 d = (_AlbumLight.xy - sp) * float2(aspect, 1);
                return normalize(float3(d, 0.55));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 sp = i.screen.xy / max(i.screen.w, 1e-5);
                fixed4 tex = tex2D(_MainTex, i.uv) + _TextureSampleAdd;
                float alpha = tex.a * i.color.a;
                float3 rgb = i.color.rgb;

                #if defined(ALBUM_SURFACE)
                {
                    float2 w = i.world.xy / max(_TilePx * _WorldScale, 1e-3);
                    float4 t = tex2D(_Tile, w);
                    // A second, larger sample turned 37 degrees: its fibre channel breaks the tile's repeat.
                    float2 w2 = mul(float2x2(0.7986, -0.6018, 0.6018, 0.7986), w) * 0.37 + float2(0.31, 0.17);
                    float b2 = tex2D(_Tile, w2).b;
                    float2 e = float2(_Tile_TexelSize.x, 0);
                    float hx = tex2D(_Tile, w + e.xy).r - tex2D(_Tile, w - e.xy).r;
                    float hy = tex2D(_Tile, w + e.yx).r - tex2D(_Tile, w - e.yx).r;
                    float3 N = normalize(float3(-hx * _Surf.x, -hy * _Surf.x, 1));
                    float3 L = LightAt(sp);
                    // Relief only: a flat patch keeps its hex; slopes facing the light lighten, the others darken.
                    float relief = dot(N, L) - L.z;
                    float tone = (1 + _Surf.y * (t.r - 0.5) * 2) * (1 - _Surf.z * (1 - t.g)) * (1 + _Surf.w * (t.b - 0.5) * 2)
                                 * (1 + _Spec.w * (b2 - 0.5) * 2) * saturate(1 + relief * 1.3);
                    rgb *= tone;
                    float3 H = normalize(L + float3(0, 0, 1));
                    float spec = pow(saturate(dot(N, H)), _Spec.y) * _Spec.x * t.g * (0.55 + 0.45 * _AlbumLight.z);
                    // Velvet: light at grazing slopes (a nap catching the light), not at the peak.
                    float velvet = _Spec.z * (1 - N.z) * 4;
                    rgb += (spec + velvet * 0.25) * float3(1, 0.96, 0.9);
                }
                #elif defined(ALBUM_FOIL)
                {
                    float3 metal = rgb;
                    float aspect = _ScreenParams.x / max(_ScreenParams.y, 1);
                    float2 d = (sp - _AlbumLight.xy) * float2(aspect, 1);
                    float near = saturate(1 - length(d) * 0.8);
                    // An anisotropic band through the light, turned like a sheet catching it.
                    float q = dot(d, float2(0.781, -0.625));
                    float band = exp(-(q * q) / max(_Foil.x * _Foil.x, 1e-4));
                    // Brushing: fine streaks across, fixed to the canvas.
                    float streak = frac(sin(floor(i.world.y * 0.9) * 12.9898 + floor(i.world.x * 0.05) * 3.7) * 43758.5453);
                    float3 col = metal * (_Foil.w + (1.08 - _Foil.w) * near) * (1 + _Foil.z * 0.10 * (streak - 0.5));
                    col += band * _Foil.y * max(_FoilIntensity, 0.25) * lerp(metal, float3(1, 1, 1), 0.55);
                    #if defined(ALBUM_HOLO)
                    col = lerp(col, Rainbow(q * 1.6 + d.y * 0.8 + 0.1) * (0.75 + 0.35 * band), 0.38 * max(_FoilIntensity, 0.25));
                    #endif
                    // Foils off: flat metal.
                    rgb = _AlbumLight.w > 0.5 ? col : metal * 0.9;
                }
                #else
                {
                    // Ink: breakup and voids from the speckle tile, fixed to the canvas (no two stamps share a pattern), and an
                    // uneven press over a larger scale.
                    float2 cw = i.world.xy / 128.0;
                    float4 t = tex2D(_Tile, cw);
                    float fine = tex2D(_Tile, cw * 2.7 + 0.37).g;
                    float press = tex2D(_Tile, i.world.xy / 1400.0 + 0.11).b;
                    float voids = smoothstep(_Ink.x, _Ink.x + 0.05, t.r);
                    alpha *= lerp(1, _Ink.y, voids) * lerp(_Ink.w, 1, fine) * lerp(_Ink.z, 1, press);
                }
                #endif

                fixed4 o = fixed4(rgb, alpha);
                #ifdef UNITY_UI_CLIP_RECT
                o.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(o.a - 0.001);
                #endif
                return o;
            }
            ENDCG
        }
    }
}
