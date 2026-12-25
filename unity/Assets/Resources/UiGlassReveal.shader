// The final blow's crack reveal (JAK-23, docs/dev/FINAL-BLOW-SPEC-2026-12-25.md, section 4): UI/Default's vertex,
// texture and alpha blending over Broken-glass.png (the settled cracks), revealed outward from the impact at plate
// (288, 176) by distance, as fracture.js reveals each crack segment (start = 0.045 + d x 0.00125 s). A freshly revealed
// crack glows white for about 0.23 s, then cools; while the glass is hot (to 1.28 s) it leans toward the side's lens
// colour. _T is design seconds since contact (PlateShatter sets it each frame; no mesh rebuild). The still state draws
// the same texture with the plain UI material. Stencil- and clip-rect-aware, like UiSaturation.
Shader "YgoCampaign/UiGlassReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _T ("Design seconds since contact", Float) = 10
        _Lens ("The side's lens colour", Color) = (1,1,1,1)
        _Calm ("Calm (no fresh glow)", Range(0, 1)) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float _T;
            fixed4 _Lens;
            half _Calm;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) + _TextureSampleAdd;
                // Plate units from the texture's UV (the whole 800 x 800 texture over the 400 x 400 plate, y down).
                float2 p = float2(i.uv.x * 400.0, (1.0 - i.uv.y) * 400.0);
                float d = distance(p, float2(288.0, 176.0));
                float r = 0.045 + d * 0.00125;
                float shown = saturate((_T - r) / 0.03);
                float g = saturate(1.0 - (_T - r) * 4.3) * (1.0 - _Calm);
                c.rgb = lerp(c.rgb, fixed3(1.0, 0.992, 0.973), g);      // #FFFDF8
                float h = 1.0 - smoothstep(0.33, 1.28, _T);
                c.rgb = lerp(c.rgb, _Lens.rgb, 0.35 * h * c.a);
                c *= i.color;
                c.a *= shown;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
