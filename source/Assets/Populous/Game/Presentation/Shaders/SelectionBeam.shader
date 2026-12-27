// The beam of light over a selection box: the original fans 16 translucent textured triangles from above the top of the screen
// down to the box. ScreenMesh gives the strip in screen space; uv.y runs from the sky (0) to the ground (1) and uv.x across the
// beam. The light is strongest at the ground and fades towards the sky and the sides, a soft stand-in for the original's
// texture.
Shader "Populous/SelectionBeam"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 colour : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.colour = input.colour;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float down = input.uv.y;
                float across = input.uv.x;
                float edges = smoothstep(0.0, 0.3, across) * smoothstep(0.0, 0.3, 1.0 - across);
                float alpha = input.colour.a * (0.15 + 0.85 * down * down) * (0.4 + 0.6 * edges);
                return half4(input.colour.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
