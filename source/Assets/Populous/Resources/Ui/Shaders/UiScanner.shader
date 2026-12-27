// The scanner's map (F13.5, D10): the uGUI default shader cut to a disc in texture space (the round view; the map quad turns
// with the camera, the disc does not move in it). _Disc = centre u, v and radius in texture units. In Resources so builds keep it.
// F13.12: the fog of war's globals (FogOfWarView) cover the unexplored cells with the clouds' dark tone; the texture's uv is
// the map's (cell = uv × side), as the fog texture's.
Shader "Populous/UI/Scanner"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Disc ("Disc (u, v, radius)", Vector) = (0.5, 0.5, 0.5, 0)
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
            fixed4 _Color;
            float4 _Disc;
            float4 _ClipRect;
            sampler2D _FogTex;
            float _FogOn;
            float4 _FogGrey;
            float4 _FogCloudDark;
            float4 _FogCloudLight;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 d = i.texcoord - _Disc.xy;
                clip(_Disc.z * _Disc.z - dot(d, d));
                fixed4 c = tex2D(_MainTex, i.texcoord) * i.color;
                if (_FogGrey.x > 0.5)
                {
                    float away = 1.0 - smoothstep(0.1, 0.9, tex2D(_FogTex, i.texcoord).g); // GreyOut's twin
                    c.rgb = lerp(c.rgb, lerp(c.rgb, dot(c.rgb, float3(0.2126, 0.7152, 0.0722)).xxx, _FogGrey.y) * _FogGrey.z, away);
                }

                if (_FogOn > 0.5)
                {
                    float explored = smoothstep(0.35, 0.65, tex2D(_FogTex, i.texcoord).r);
                    c.rgb = lerp(lerp(_FogCloudDark.rgb, _FogCloudLight.rgb, 0.25), c.rgb, explored);
                }
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
