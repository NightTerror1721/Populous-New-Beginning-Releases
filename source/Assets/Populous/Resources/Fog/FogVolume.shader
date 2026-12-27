// The black fog of war as a volume (almost black, truly volumetric, animated). A full-screen pass (FogVolumePass) after the
// opaque world: per pixel the drawn point comes from the scene depth (the sky: the longest march), and the ray from the eye is
// marched front to back through the fog body. The body fills the unexplored land (the fog texture's R, its edge moved by noise)
// from the floor the terrain sinks to up to _FogVolume.x, shaped by a tiling Perlin-Worley cube (_FogNoise3D) that drifts and
// churns, so the top is torn into billows and wisps. Samples are taken on the flat world (the planet's bend undone per sample);
// floor and top follow the drawn land (_FogGround) over the edge's slope. Output: premultiplied light, alpha = transmittance.
// Pass 0 marches at half resolution, pass 1 blends that up (Blend One SrcAlpha), pass 2 marches at full resolution straight
// over the scene. In Resources so builds keep it.
Shader "Populous/FogVolume"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Assets/Populous/Game/Presentation/Shaders/FogOfWar.hlsl"

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    Varyings Vert(uint vertexID : SV_VertexID)
    {
        Varyings output;
        output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
        output.uv = GetFullScreenTriangleTexCoord(vertexID);
        return output;
    }

    float InterleavedGradientNoise(float2 pixel)
    {
        return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
    }

    half4 March(Varyings input)
    {
        if (_FogOn < 0.5)
        {
            return half4(0, 0, 0, 1);
        }

        float rawDepth = SampleSceneDepth(input.uv);
        #if UNITY_REVERSED_Z
            bool sky = rawDepth <= 1e-6;
            float depth = sky ? 1e-5 : rawDepth;
        #else
            bool sky = rawDepth >= 1.0 - 1e-6;
            float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, sky ? 1.0 - 1e-5 : rawDepth);
        #endif
        float3 eye = _WorldSpaceCameraPos;
        float3 drawn = ComputeWorldSpacePosition(input.uv, depth, UNITY_MATRIX_I_VP);
        float3 dir = normalize(drawn - eye);

        float reach = sky ? 1e6 : length(drawn - eye);
        return FogRay(eye, dir, reach, clamp((int)_FogVolume.w, 4, 128), InterleavedGradientNoise(input.positionCS.xy));
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        // 0: march into the half-size target (light, transmittance).
        Pass
        {
            Name "FogMarch"
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            half4 Frag(Varyings input) : SV_Target
            {
                return March(input);
            }
            ENDHLSL
        }

        // 1: blend the half-size target up over the scene (bilinear).
        Pass
        {
            Name "FogComposite"
            Blend One SrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            // The half target, bound by Blitter as _BlitTexture; an inline linear clamp sampler.
            TEXTURE2D_X(_BlitTexture);
            SAMPLER(sampler_FogLinearClamp);

            half4 Frag(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_FogLinearClamp, input.uv, 0);
            }
            ENDHLSL
        }

        // 2: march straight over the scene (full resolution).
        Pass
        {
            Name "FogMarchFull"
            Blend One SrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            half4 Frag(Varyings input) : SV_Target
            {
                return March(input);
            }
            ENDHLSL
        }
    }
}
