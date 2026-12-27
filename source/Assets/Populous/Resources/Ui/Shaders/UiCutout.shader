// The HUD's sprites drawn without their translucent texels (the people sheets' shadows: black at alpha 96): the shaman
// portrait (F13). uGUI default shader with RectMask2D clipping and an alpha cut at 0.5. In Resources so builds keep it.
// Tribe colours as the world's people (TribeRecolour.hlsl, plan F19.4.4): a texel the shade mask marks (ramp · 8 + shade + 1)
// takes shade `shade` of _Tribe's row in the global _TribeRamps; no mask (black), tribe 0 or no ramps keep the art's colour.
Shader "Populous/UI/Cutout"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cut", Range(0,1)) = 0.5
        [NoScaleOffset] _MaskTex ("Shade mask", 2D) = "black" {}
        _Tribe ("Tribe (raw 1-8, 0 = art's colours)", Float) = 0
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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            sampler2D _TribeRamps;
            float _TribeRampsReady;
            float _Tribe;
            fixed4 _Color;
            fixed _Cutoff;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            half3 Recolour(half3 colour, float2 uv)
            {
                int m = (int)round(tex2D(_MaskTex, uv).r * 255.0);
                int t = (int)round(_Tribe);
                if (m <= 0 || m > 64 || t < 1 || t > 8 || _TribeRampsReady < 0.5)
                {
                    return colour;
                }

                int shade = (m - 1) & 7;
                return tex2Dlod(_TribeRamps, float4((shade + 0.5) / 8.0, (t - 0.5) / 8.0, 0, 0)).rgb;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.texcoord);
                c.rgb = Recolour(c.rgb, i.texcoord);
                c *= i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                clip(c.a - _Cutoff);
                return c;
            }
            ENDCG
        }
    }
}
