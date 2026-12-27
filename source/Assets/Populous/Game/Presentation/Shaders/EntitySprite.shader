// People of Populous Reborn (plan F5.6): a screen-aligned billboard standing on its foot point. The quad is built in the vertex
// stage from the object's origin (the foot, on the ground), bent with the planet (BendVertex) like the terrain, then x along
// the camera's right and y along the camera's up, as the original draws its sprites on screen. With _PeopleFocusDepth > 0 the
// quad grows with its distance from the eye, so a person keeps the size on screen it has at the view's focus, as the original
// draws people at their stored pixel size at every depth (PersonSizing.Original). Two passes: the opaque pixels as a cut-out
// that writes depth (people never need sorting), then the shadow pixels blended as translucent black over what is already
// drawn, without writing depth. The rim of the view disc fades both with an ordered dither, the same way as the terrain's.
// Depth as the original's painter (at its foot): the whole quad takes the depth of its foot, pulled towards the eye by
// _DepthBias cells (about a bucket of 1/16 cell), so the slope under a person never cuts it, while nearer ground and the walls
// of a building it walks into hide it. A drowning body (_WaterCut > 0) is drawn whole at the surface and loses from its bottom
// the part that has gone under the sea line, as the 1.5 shows it (Krampus's video, 2026-11-28); its renderer pulls its depth
// further towards the eye so the swell in front does not cut it.
Shader "Populous/EntitySprite"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sheet", 2D) = "white" {}
        _DepthBias ("Foot depth pulled towards the eye, cells (the original's buckets are 1/16 cell)", Range(0, 1)) = 0.125
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PlanetCurvature.hlsl"
            #include "FogOfWar.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_point_clamp);

            // Every material property in UnityPerMaterial (SRP Batcher compatible); the globals stay outside.
            CBUFFER_START(UnityPerMaterial)
            // Per renderer (MaterialPropertyBlock): the cell in the sheet and the quad around the foot.
            float4 _UvRect;     // xy = lower-left uv, zw = size in uv
            float4 _Quad;       // x = left, y = bottom (Unity units from the foot), z = width, w = height
            float _Fade;        // 0 = solid … 1 = gone (a soul: the 1.5 draws flag 8 at alpha 0x55, so 170 / 255)
            // How far towards the eye the foot's depth is taken, cells.
            float _DepthBias;
            // Per renderer: how far up from the foot, along the camera's up (Unity units), the sea line is (0 = none).
            float _WaterCut;
            CBUFFER_END

            // Set by TerrainView for the whole frame.
            float _ViewRadius;
            float _RimCells;

            // Set by the people views for the whole frame: eye-to-focus distance (0 = keep the world size).
            float _PeopleFocusDepth;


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
                float lift : TEXCOORD2; // along the camera's up from the foot, Unity units
                nointerpolation float2 foot : TEXCOORD3; // the flat foot, cells
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 foot = TransformObjectToWorld(float3(0, 0, 0));
                float3 footBent = BendVertex(foot);
                float2 corner = _Quad.xy + input.uv * _Quad.zw;
                float grow = 1;
                if (_PeopleFocusDepth > 0)
                {
                    float depth = max(-TransformWorldToView(footBent).z, 0.01);
                    grow = depth / _PeopleFocusDepth;
                    corner *= grow;
                }

                // Screen-aligned, as both originals draw sprites: the quad lies in the view plane through the bent foot, x
                // along the camera's right and y along the camera's up (research EntitiesAndPeople §4.8).
                float3 bent = footBent + UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
                float4 positionCS = TransformWorldToHClip(bent);
                // The original draws a sprite whole in the depth bucket of its foot: every vertex takes the foot's depth,
                // pulled a little towards the eye, so the upright quad never cuts into the slope it stands on.
                float3 toEye = normalize(GetCameraPositionWS() - footBent);
                float4 pulled = TransformWorldToHClip(footBent + toEye * _DepthBias);
                positionCS.z = pulled.z / max(pulled.w, 1e-5) * positionCS.w;
                output.positionCS = positionCS;
                output.uv = _UvRect.xy + input.uv * _UvRect.zw;
                output.lift = corner.y;

                float coverage = 1;
                if (_RimCells > 0 && _ViewRadius > 0)
                {
                    float distance = length(foot.xz - _PlanetFocus.xz);
                    coverage = saturate((_ViewRadius - distance) / _RimCells);
                }

                output.foot = foot.xz;
                output.coverage = coverage * FogObjectCoverage(foot.xz); // F13.12: nothing stands in the clouds
                return output;
            }

            float Bayer4(float2 pixel)
            {
                static const float pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                uint2 p = (uint2)pixel & 3u;
                return (pattern[p.y * 4 + p.x] + 0.5) / 16.0;
            }

            // Opaque pixels have alpha 1; shadows are partly transparent black.
            half4 FragOpaque(Varyings input) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.uv);
                colour.a *= 1 - _Fade; // a faded body leaves the opaque pass and is blended by the second one
                clip(colour.a - 0.99);
                clip(_WaterCut > 0 ? input.lift - _WaterCut : 1);
                clip(input.coverage - Bayer4(input.positionCS.xy));
                return half4(GreyOut(colour.rgb, input.foot), 1);
            }

            half4 FragShadow(Varyings input) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.uv);
                colour.a *= 1 - _Fade;
                clip(0.99 - colour.a);
                clip(colour.a - 0.001);
                clip(_WaterCut > 0 ? input.lift - _WaterCut : 1);
                clip(input.coverage - Bayer4(input.positionCS.xy));
                return half4(colour.rgb, colour.a);
            }
        ENDHLSL

        // The person: opaque cut-out, depth written.
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOpaque
            ENDHLSL
        }

        // Its shadow: translucent black, blended, no depth written (drawn after the opaque pass of the same person).
        Pass
        {
            Name "Shadow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragShadow
            ENDHLSL
        }
    }
}
