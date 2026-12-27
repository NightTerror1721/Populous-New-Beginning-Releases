// Cloud layers of the hardware sky of Populous Reborn. Drawn through the 1.5's 31-point cloud mesh (SkyMesh): the vertices
// carry their screen position, both layers' texture coordinates (the sky's projection computed per vertex) and the alpha ramp
// 255 − 160 · y / h. Positions are already on the screen, so the GPU interpolates the coordinates linearly, as the 1.5 does
// with its pre-transformed vertices: that is what keeps its clouds large and soft. Layer 2 goes over layer 1, both over the
// backdrop: one premultiplied pass.
Shader "Populous/SkyClouds"
{
    Properties
    {
        [NoScaleOffset] _SkyClouds1 ("Cloud layer 1 (512 x 512)", 2D) = "black" {}
        [NoScaleOffset] _SkyClouds2 ("Cloud layer 2 (512 x 512)", 2D) = "black" {}
        _SkyFlash ("Defeat flash: colour (rgb) and share (a)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background+1" "PreviewType" = "Plane" }

        Pass
        {
            Name "SkyClouds"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SkyClouds1);
            TEXTURE2D(_SkyClouds2);
            SAMPLER(sampler_linear_repeat);

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyFlash;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;   // x 0 … 1 from the left, y 0 … 1 from the top of the screen
                float2 layer1 : TEXCOORD0;
                float2 layer2 : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 layer1 : TEXCOORD0;
                float2 layer2 : TEXCOORD1;
                float alpha : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // Screen y up = 1 − 2 · rows from the top; _ProjectionParams.x flips it when the target is upside down.
                float y = (1.0 - 2.0 * input.positionOS.y) * _ProjectionParams.x;
                output.positionCS = float4(2.0 * input.positionOS.x - 1.0, y, UNITY_RAW_FAR_CLIP_VALUE, 1);
                output.layer1 = input.layer1;
                output.layer2 = input.layer2;
                output.alpha = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 cloud1 = SAMPLE_TEXTURE2D(_SkyClouds1, sampler_linear_repeat, input.layer1);
                half4 cloud2 = SAMPLE_TEXTURE2D(_SkyClouds2, sampler_linear_repeat, input.layer2);
                half a1 = cloud1.a * input.alpha;
                half a2 = cloud2.a * input.alpha;
                // lerp(lerp(backdrop, c1, a1), c2, a2) = backdrop · (1 − a1)(1 − a2) + c1 · a1 · (1 − a2) + c2 · a2
                half3 colour = cloud1.rgb * a1 * (1.0 - a2) + cloud2.rgb * a2;
                half alpha = 1.0 - (1.0 - a1) * (1.0 - a2);
                // The defeat flash tints the clouds as the backdrop under them: premultiplied, so a share of 1 leaves only the
                // tribe's colour and ½ blends the whole sky half way.
                colour = lerp(colour, (half3)_SkyFlash.rgb * alpha, (half)_SkyFlash.a);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
