// The World View's space (F13.5): the black behind the globe (one quad over the viewport, _WVFade.y) and the original's 1,000
// stars (in the original: seed 123456789, 16 parallax layers shifted by the spin at (0x2000 + i·0x600) / 65536 of it, 8
// shades). In Resources so builds keep it.
Shader "Populous/WorldViewSpace"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Space"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldView.hlsl"

            float2 _StarShift;   // pixels the surface moved since entering

            struct Attributes
            {
                float4 positionOS : POSITION;   // xy: place 0 … 1 in the viewport; z: 0 the black quad, 1 a star
                float4 star : TEXCOORD0;        // xy: corner offset px; z: layer 0 … 15; w: shade 0 … 1
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 colour : COLOR;
                float2 px : TEXCOORD0;          // pixels from the globe's centre
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float2 viewport = _WVViewport.xy;
                if (input.positionOS.z < 0.5)
                {
                    o.px = (input.positionOS.xy - 0.5) * viewport;
                    o.positionCS = WVSpaceClip(float3(o.px, -_WVGlobe.x), -0.001);
                    o.colour = half4(0, 0, 0, _WVFade.y);
                    return o;
                }

                float speed = (8192.0 + input.star.z * 1536.0) / 65536.0;
                float2 place = frac(input.positionOS.xy + _StarShift * speed / viewport);
                float twinkle = _WVViewport.w > 0.5 ? 0.8 + 0.2 * sin(_WVFade.w * (1.3 + input.star.z * 0.21) + input.positionOS.x * 91.0) : 1.0;
                o.px = (place - 0.5) * viewport + input.star.xy;
                o.positionCS = WVSpaceClip(float3(o.px, -_WVGlobe.x), -0.001);
                o.colour = half4(input.star.www * twinkle, _WVFade.y * _WVFade.y); // the stars come with the black
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = input.colour;
                if (_WVStage.x > 0.5)
                {
                    // While the 3D view lies under it, space only fills what lies outside the globe's outline (soft edge).
                    c.a *= smoothstep(_WVStage.z, _WVStage.z + 2.0 * _WVStage.w, length(input.px));
                }

                return c;
            }
            ENDHLSL
        }
    }
}
