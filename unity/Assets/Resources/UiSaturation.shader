// A UI graphic drawn with less colour (JAK-163, docs/dev/DUEL-FRAMES-SPEC-2026-12-24.md): UI/Default's vertex, texture and
// alpha blending, with the texture's colour pulled toward its own grey by _Saturation (1 as drawn, 0 fully grey) before the
// vertex tint multiplies it (a neutral tint dims it without colouring it again). Stencil-aware, so it works under a Mask
// (the duelist portrait at 0 LP). See UiSaturation in PanelEffects.cs. JAK-23: with _VertexLevels 1 the saturation and a
// brightness come per vertex from uv1 (UiSaturationLevel), so one shared material drains a whole plate's colour over time.
Shader "YgoCampaign/UiSaturation"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Saturation ("Saturation (1 as drawn, 0 grey)", Range(0, 1)) = 1
        _VertexLevels ("Per-vertex levels (uv1: saturation, brightness)", Float) = 0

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

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 levels : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; half2 levels : TEXCOORD2; };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            half _Saturation;
            half _VertexLevels;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                // JAK-23: at _VertexLevels 1 the saturation and brightness come from uv1 (UiSaturationLevel). (No uv1 from the
                // canvas reads (0, 0): drawn as is then, never black.)
                o.levels = v.levels.y > 0.001 ? half2(v.levels) : half2(1, 1);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv) + _TextureSampleAdd;
                // _Saturation (JAK-163): the texture's colour is greyed, then the vertex tint multiplies it (a neutral tint dims it).
                fixed4 c = t;
                c.rgb = lerp(dot(c.rgb, fixed3(0.299, 0.587, 0.114)).xxx, c.rgb, _Saturation);
                c *= i.color;
                // Per vertex (JAK-23): the whole colour, the graphic's own tint included (a coloured ring, a poster's ink), is
                // greyed to uv1.x, then dimmed to uv1.y. At (1, 1) it draws as UI/Default does.
                fixed4 d = t * i.color;
                d.rgb = lerp(dot(d.rgb, fixed3(0.299, 0.587, 0.114)).xxx, d.rgb, i.levels.x) * i.levels.y;
                c = lerp(c, d, _VertexLevels);
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
