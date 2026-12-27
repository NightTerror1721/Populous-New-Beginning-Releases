// The people of Populous Reborn drawn as one batch a sheet: the same billboard as Populous/EntitySprite, but each person is an
// instance read from _Instances (PersonBatch) instead of a renderer with its own property block, and its quad is built from
// SV_VertexID (6 vertices, corners 0 2 1, 1 2 3). See EntitySprite.shader for the drawing itself: the quad stands
// screen-aligned on the bent foot, grows with depth under PersonSizing.Original, takes its foot's depth pulled towards the eye,
// and loses what has sunk under the sea line. Two passes: the opaque cut-out writing depth, then the translucent black shadow
// pixels blended (their order inside a batch does not matter: black over black multiplies).
Shader "Populous/EntitySpriteBatch"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Sheet", 2D) = "white" {}
        [NoScaleOffset] _MaskTex ("Shade mask", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PlanetCurvature.hlsl"
            #include "FogOfWar.hlsl"
            #include "TribeRecolour.hlsl"

            TEXTURE2D(_MainTex);
            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_point_clamp);

            // One person (PersonBatch.Instance): 64 bytes.
            struct PersonInstance
            {
                float4 foot;   // xyz = the foot, world space before the bend; w = fade (0 solid … 1 gone)
                float4 quad;   // x = left, y = bottom (Unity units from the foot), z = width, w = height
                float4 uvRect; // xy = lower-left uv, zw = size in uv
                float4 extra;  // x = sea line along the camera's up from the foot (0 = none), y = depth pull towards the eye, cells,
                               // z = raw tribe whose colours it is drawn in (plan F19.4.4)
            };

            StructuredBuffer<PersonInstance> _Instances;

            CBUFFER_START(UnityPerMaterial)
            int _InstanceBase; // the batch's first instance of this sheet
            CBUFFER_END

            // Set by TerrainView for the whole frame.
            float _ViewRadius;
            float _RimCells;

            // Set by the people views for the whole frame: eye-to-focus distance (0 = keep the world size).
            float _PeopleFocusDepth;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float coverage : TEXCOORD1;
                float lift : TEXCOORD2; // along the camera's up from the foot, Unity units
                nointerpolation float fade : TEXCOORD3;
                nointerpolation float waterCut : TEXCOORD4;
                nointerpolation float tribe : TEXCOORD5;
            };

            Varyings Vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                static const uint corners[6] = { 0, 2, 1, 1, 2, 3 };
                PersonInstance person = _Instances[_InstanceBase + instanceID];
                uint c = corners[vertexID];
                float2 at = float2(c & 1, c >> 1);

                Varyings output;
                float3 foot = person.foot.xyz;
                float3 footBent = BendVertex(foot);
                float2 corner = person.quad.xy + at * person.quad.zw;
                if (_PeopleFocusDepth > 0)
                {
                    float depth = max(-TransformWorldToView(footBent).z, 0.01);
                    corner *= depth / _PeopleFocusDepth;
                }

                float3 bent = footBent + UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;
                float4 positionCS = TransformWorldToHClip(bent);
                float3 toEye = normalize(GetCameraPositionWS() - footBent);
                float4 pulled = TransformWorldToHClip(footBent + toEye * person.extra.y);
                positionCS.z = pulled.z / max(pulled.w, 1e-5) * positionCS.w;
                output.positionCS = positionCS;
                output.uv = person.uvRect.xy + at * person.uvRect.zw;
                output.lift = corner.y;
                output.fade = person.foot.w;
                output.waterCut = person.extra.x;
                output.tribe = person.extra.z;

                float coverage = 1;
                if (_RimCells > 0 && _ViewRadius > 0)
                {
                    float distance = length(foot.xz - _PlanetFocus.xz);
                    coverage = saturate((_ViewRadius - distance) / _RimCells);
                }

                output.coverage = coverage * FogMoverCoverage(foot.xz); // F13.12: people show only in the viewer's sight
                return output;
            }

            float Bayer4(float2 pixel)
            {
                static const float pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                uint2 p = (uint2)pixel & 3u;
                return (pattern[p.y * 4 + p.x] + 0.5) / 16.0;
            }

            half4 FragOpaque(Varyings input) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.uv);
                colour.rgb = TribeRecolour(colour.rgb, SAMPLE_TEXTURE2D(_MaskTex, sampler_point_clamp, input.uv).r, input.tribe);
                colour.a *= 1 - input.fade;
                clip(colour.a - 0.99);
                clip(input.waterCut > 0 ? input.lift - input.waterCut : 1);
                clip(input.coverage - Bayer4(input.positionCS.xy));
                return half4(colour.rgb, 1);
            }

            half4 FragShadow(Varyings input) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.uv);
                // A faded person (a soul, a ghost or an invisible one seen by its own tribe) is drawn whole by this pass: its tribe
                // pixels take its tribe's colours here too, not the art's (tribe 1's blue).
                colour.rgb = TribeRecolour(colour.rgb, SAMPLE_TEXTURE2D(_MaskTex, sampler_point_clamp, input.uv).r, input.tribe);
                colour.a *= 1 - input.fade;
                clip(0.99 - colour.a);
                clip(colour.a - 0.001);
                clip(input.waterCut > 0 ? input.lift - input.waterCut : 1);
                clip(input.coverage - Bayer4(input.positionCS.xy));
                return half4(colour.rgb, colour.a);
            }
        ENDHLSL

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
