// Backdrop of the hardware sky of Populous Reborn. The 1.5 patch stretches the world's 128 × 128 backdrop over the whole sky
// rectangle: as tall as the screen mode's clear lines, most of it hidden behind the planet. The two cloud layers go over it
// through the cloud mesh (SkyClouds.shader). When the planet's rim is lower than the rectangle (our distance zoom and tilt,
// which the 1.5 does not have), the backdrop's bottom row goes on down to the rim, so no gap shows (F3.26).
Shader "Populous/SkyLayers"
{
    Properties
    {
        [NoScaleOffset] _SkyBackground ("Backdrop (128 x 128)", 2D) = "black" {}
        _SkyRect ("Rectangle rows, rows covered (screen pixels)", Vector) = (600, 600, 0, 0)
        _SkyFlash ("Defeat flash: colour (rgb) and share (a)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "PreviewType" = "Skybox" }

        Pass
        {
            Name "SkyBackdrop"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SkyBackground);
            SAMPLER(sampler_linear_clamp);

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyRect;
                float4 _SkyFlash;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = float4(input.positionOS.xy, UNITY_RAW_FAR_CLIP_VALUE, 1);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUv = GetNormalizedScreenSpaceUV(input.positionCS);
                float row = (1.0 - screenUv.y) * _ScreenParams.y;
                clip(_SkyRect.y - row);
                float y = min(row / max(_SkyRect.x, 1.0), 1.0);   // 0 at the top, 1 at the rectangle's bottom and below
                half3 sky = SAMPLE_TEXTURE2D(_SkyBackground, sampler_linear_clamp, float2(screenUv.x, 1.0 - y)).rgb;
                // A tribe's defeat: the sky takes the tribe's colour, solid or half.
                return half4(lerp(sky, (half3)_SkyFlash.rgb, (half)_SkyFlash.a), 1);
            }
            ENDHLSL
        }
    }
}
