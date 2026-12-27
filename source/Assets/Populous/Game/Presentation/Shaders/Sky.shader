// Sky of Populous Reborn. The original draws the sky in screen space, not as a 3D object: each pixel of the top of the screen
// looks up at a sky plane. With the pixel measured on a 640 × 480 screen (u = −320 … 320 across, v = 0 at the top, 200 at the
// horizon row): w = v − u² / 4096 (the plane bends down at the sides), T = 269 / (269 − w), sky texel = offset +
// rotate(skyAngle) · (u·T / 2, 256·T). Wider screens keep square pixels (u is scaled by the height). Only rows 0 … horizon are
// drawn, as in the original (its clip rectangle). The sky texture already holds the world palette.
Shader "Populous/Sky"
{
    Properties
    {
        [NoScaleOffset] _SkyTex ("Sky (512 x 512, palette applied)", 2D) = "black" {}
        _SkyState ("Offset U, V (texels), angle (radians), horizon row (of 480)", Vector) = (0, 0, 0, 222)
        _SkyFill ("1 = fill below the horizon with its colour (F3.26), 0 = stop there (original)", Float) = 0
        _SkyFlash ("Defeat flash: colour (rgb) and share (a)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "PreviewType" = "Skybox" }

        Pass
        {
            Name "Sky"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SkyTex);
            SAMPLER(sampler_point_repeat);

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyState;
                float _SkyFill;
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

            static const float ReferenceHeight = 480.0;
            static const float HorizonDepth = 269.0;   // the original's constant 0x10d
            static const float HorizonV = 200.0;       // v at the horizon row

            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUv = GetNormalizedScreenSpaceUV(input.positionCS);
                float scale = ReferenceHeight / _ScreenParams.y;
                float u = (screenUv.x - 0.5) * _ScreenParams.x * scale;
                float rowFromTop = (1.0 - screenUv.y) * ReferenceHeight;
                float v = rowFromTop * HorizonV / max(_SkyState.w, 1.0);
                // Like the original, the sky covers only the rows down to the horizon row; below it the planet (or the
                // camera's clear colour) shows. Fitted to the rim (F3.26), the horizon's colour goes on behind the planet.
                if (_SkyFill > 0.5)
                {
                    v = min(v, HorizonV);
                }

                clip(HorizonV - v);
                float w = v - (u * u) / 4096.0;
                float t = HorizonDepth / (HorizonDepth - w);
                float lateral = u * t * 0.5;
                float forward = 256.0 * t;
                float s = sin(_SkyState.z);
                float c = cos(_SkyState.z);
                float texelU = _SkyState.x + lateral * c + forward * s;
                float texelV = _SkyState.y - lateral * s + forward * c;
                // Row 0 of the original's sky file is the top row of the texture.
                float2 uv = float2(floor(texelU) + 0.5, -(floor(texelV) + 0.5)) / 512.0;
                half3 sky = SAMPLE_TEXTURE2D(_SkyTex, sampler_point_repeat, uv).rgb;
                // A tribe's defeat: the sky takes the tribe's colour, solid or half.
                return half4(lerp(sky, (half3)_SkyFlash.rgb, (half)_SkyFlash.a), 1);
            }
            ENDHLSL
        }
    }
}
