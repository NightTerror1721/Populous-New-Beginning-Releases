// The plan outline (plan F9.6 / F9.12 D28): the world's highlight pieces drawn on the terrain cells of a plan or a build
// preview. As in the 1.5's hardware path (overlay item mode 0x1f) each texel is the al tint at alpha (index & 15) · 17,
// alpha-blended over the land and sampled bilinearly like the terrain. The mesh follows the ground and is bent with the planet
// like the land (BendVertex), drawn after the terrain with a depth bias. The view disc's rim fades it like the terrain.
Shader "Populous/PlanOutline"
{
    Properties
    {
        _MainTex ("World model atlas", 2D) = "white" {}
        _Opacity ("Opacity", Range(0, 1)) = 1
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
            Offset -1, -2
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PlanetCurvature.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_linear_clamp);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Opacity;
            CBUFFER_END

            // Set by TerrainView for the whole frame.
            float _ViewRadius;
            float _RimCells;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float coverage : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(BendVertex(positionWS));
                float coverage = 1;
                if (_RimCells > 0 && _ViewRadius > 0)
                {
                    float distance = length(positionWS.xz - _PlanetFocus.xz);
                    coverage = saturate((_ViewRadius - distance) / _RimCells);
                }

                output.coverage = coverage;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, input.uv);
                // The 1.5 blends in gamma space; the project renders in linear space, where the same alpha looks much
                // stronger over the dark land. a^1.4 gives back the original's mix for land of a typical brightness.
                half alpha = pow(texel.a, 1.4);
                return half4(texel.rgb, alpha * _Opacity * input.coverage);
            }
            ENDHLSL
        }
    }
}
