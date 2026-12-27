// The info popups on the HUD: uGUI quads of the HUD atlas, point sampled, with RectMask2D clipping (cut at the side panel). Per
// vertex uv1 = (level, pattern, origin x, origin y): the original's 1-bit dissolve over 8 × 8 cells, _Level how much shows (0 …
// 1), the pattern (1 … 13) picks the mask [P: folded onto five shapes], the origin is the popup's top-left in screen pixels.
// The original blends its translucent modules in gamma-encoded palette values; a linear-space blend of the same alpha shows far
// lighter over a dark landscape, so the alpha of translucent texels is raised (1 − (1 − a)^2.2) to land near the original's
// look. In Resources so builds keep it.
Shader "Populous/UI/InfoPopup"
{
    Properties
    {
        [PerRendererData] _MainTex ("Atlas", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }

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

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 dissolve : TEXCOORD1;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float4 dissolve : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color;
                o.dissolve = v.dissolve;
                return o;
            }

            float Order(float2 pixel, float pattern, float2 origin)
            {
                uint2 c = (uint2)fmod(abs(pixel - origin), 8.0);
                float2 d = (float2)c - 3.5;
                uint shape = ((uint)max(pattern, 1.0) - 1u) % 5u;
                if (shape == 0u)
                {
                    uint x = c.x;
                    uint y = c.y;
                    uint xy = x ^ y;
                    uint v = ((xy & 1u) << 5) | ((y & 1u) << 4) | ((xy & 2u) << 2) | ((y & 2u) << 1) | ((xy & 4u) >> 1) | ((y & 4u) >> 2);
                    return v / 64.0;
                }

                if (shape == 1u)
                {
                    return (atan2(d.y, d.x) + UNITY_PI) / (2.0 * UNITY_PI);
                }

                if (shape == 2u)
                {
                    return max(abs(d.x), abs(d.y)) / 4.0;
                }

                if (shape == 3u)
                {
                    return (min((float)c.x, 7.0 - c.x) + ((c.y & 1u) * 0.5)) / 4.5;
                }

                return frac(((float)c.x + c.y) / 15.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float level = i.dissolve.x;
                if (level < 0.999 && Order(i.vertex.xy, i.dissolve.y, i.dissolve.zw) >= level)
                {
                    discard;
                }

                fixed4 c = tex2D(_MainTex, i.texcoord) * i.color;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                c.a = 1.0 - pow(saturate(1.0 - c.a), 2.2);
            #endif
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                clip(c.a - 0.001);
                return c;
            }
            ENDCG
        }
    }
}
