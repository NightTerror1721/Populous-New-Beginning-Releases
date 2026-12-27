// Hover outline of buildings and scenery: the 1.5 rings the model under the pointer with a line a few pixels wide, white for
// the player's own and neutral ones, red for an enemy's. ModelOutlineView draws the model's mesh twice with this shader, bent
// with the planet like EntityModel:
// - the mask material (_Mode 0) writes the stencil bit where the model shows, without colour;
// - the outline material (_Mode 1) draws the mesh again, moved _OutlinePixels in one of eight screen directions per
//   draw (_OutlineOffset), in _OutlineColour, only where the stencil bit is clear: what is left is the ring outside the
//   silhouette. Faces keyed by the atlas (palette 0) and the flames are left out, as the model does not draw them.
Shader "Populous/ModelOutline"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("World model atlas", 2D) = "white" {}
        _OutlineColour ("Colour", Color) = (1, 1, 1, 1)
        _OutlineOffset ("Screen direction of this draw (xy)", Vector) = (0, 0, 0, 0)
        _OutlinePixels ("Width in pixels", Float) = 2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil compare", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil pass", Float) = 2
        _ColourMask ("Colour mask (0 or 15)", Float) = 0
        _StencilBit ("Stencil bit", Float) = 128
        _PreBent ("Positions already bent (sprites)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull [_Cull]
            ZWrite Off
            ZTest [_ZTest]
            ColorMask [_ColourMask]
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref [_StencilBit]
                ReadMask [_StencilBit]
                WriteMask [_StencilBit]
                Comp [_StencilComp]
                Pass [_StencilPass]
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PlanetCurvature.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_point_clamp);

            float4 _OutlineColour;
            float4 _OutlineOffset;
            float _OutlinePixels;
            float _PreBent;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float keyed : TEXCOORD1;
                float blended : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // A sprite's quad (ModelOutlineView) comes already bent and screen-aligned, as EntitySprite draws it.
                float4 positionCS = TransformWorldToHClip(_PreBent > 0.5 ? positionWS : BendVertex(positionWS));
                // Pixels to clip space: 2 / size per pixel, times w so the move survives the perspective divide.
                positionCS.xy += _OutlineOffset.xy * _OutlinePixels * 2.0 * positionCS.w / _ScreenParams.xy;
                output.positionCS = positionCS;
                output.uv = input.uv;
                output.keyed = input.colour.r;
                output.blended = input.colour.g;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(0.5 - input.blended);
                half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.uv);
                clip(texel.a - 0.5 * step(0.5, input.keyed));
                return half4(_OutlineColour);
            }
            ENDHLSL
        }
    }
}
