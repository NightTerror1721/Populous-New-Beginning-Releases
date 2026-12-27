// The buildings' smoke, dust and debris (plan F9.12) and the effect sprites (plan F10.3: additive or blended by _DstBlend):
// unlit particles, the texture's alpha times the particle's colour, blended over the scene, tested against depth but not
// written, so hills and buildings hide them. Not bent: the emitters are placed on the bent planet each frame and the particles
// live a few seconds near them. An effect sprite on the sea (foot.w > 0 in the batch's vertices, EffectQuad) is drawn whole as
// the 1.5 paints a sprite in the depth bucket of its point: every vertex takes the depth of the quad's foot pulled its depth
// pull in cells towards the eye, so neither the swell nor the sea in front of its lower part cuts it (the splash's foam,
// Krampus's video 2026-11-28), while land nearer than that still hides it.
Shader "Populous/EffectParticle"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Atlas pages (EffectAtlas)", 2DArray) = "" {}
        [HideInInspector] _SrcBlend ("Source blend", Float) = 5
        [HideInInspector] _DstBlend ("Destination blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma require 2darray
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FogOfWar.hlsl"

            TEXTURE2D_ARRAY(_MainTex);
            SAMPLER(sampler_MainTex);


            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 uv : TEXCOORD0; // xy in the page, z = the page
                half4 colour : COLOR;
                // Per quad (EffectBatch): the bent point the sprite stands on (xyz) and its depth pull, cells (w; 0 = per pixel).
                float4 foot : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0; // xy in the page, z = the page
                half4 colour : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                if (input.foot.w > 0)
                {
                    float3 toEye = normalize(GetCameraPositionWS() - input.foot.xyz);
                    float4 pulled = TransformWorldToHClip(input.foot.xyz + toEye * input.foot.w);
                    output.positionCS.z = pulled.z / max(pulled.w, 1e-5) * output.positionCS.w;
                }
                output.uv = input.uv;
                output.colour = input.colour;
                // F13.12: an effect shows where the viewer sees: at the point it stands on, a segment (no foot) at each end.
                float3 at = any(input.foot.xyz != 0) ? input.foot.xyz : TransformObjectToWorld(input.positionOS.xyz);
                output.colour.a *= FogMoverCoverage(FogUnbend(at).xz)
                    * FogClearTo(TransformObjectToWorld(input.positionOS.xyz)); // drawn after the black fog's pass
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D_ARRAY(_MainTex, sampler_MainTex, input.uv.xy, input.uv.z) * input.colour;
            }
            ENDHLSL
        }
    }
}
