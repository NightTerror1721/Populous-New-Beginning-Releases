// The World View's air and sun (F13.5, modern globe): a lavender-to-sky rim (fresnel inside the limb, a soft halo outside, like
// the 1.5's ring), brighter on the sun's side. One quad over the viewport, added. In Resources so builds keep it.
Shader "Populous/WorldViewAtmosphere"
{
    Properties
    {
        _Inner ("Rim colour", Color) = (0.74, 0.66, 1.0, 1)
        _Outer ("Sky colour", Color) = (0.52, 0.76, 1.0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay+3" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One One

        Pass
        {
            Name "Atmosphere"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldView.hlsl"

            half4 _Inner;
            half4 _Outer;

            struct Attributes
            {
                float4 positionOS : POSITION;   // xy: corner 0 … 1 of the viewport
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 pixel : TEXCOORD0;       // from the viewport centre
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.pixel = (input.positionOS.xy - 0.5) * _WVViewport.xy;
                o.positionCS = WVClip(float3(o.pixel, 2.0 * _WVGlobe.x), 0.001);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = max(_WVGlobe.x, 1.0);
                float2 p = input.pixel / radius;
                float r = length(p);
                float2 sun2 = normalize(_WVSun.xy);
                float facing = saturate(dot(p / max(r, 1e-4), sun2) * 0.5 + 0.5);
                half3 tint = lerp(_Outer.rgb, _Inner.rgb, facing);
                float light = 0.35 + 0.65 * facing;
                float glow;
                if (r < 1.0)
                {
                    float z = sqrt(1.0 - r * r);
                    glow = pow(1.0 - z, 3.0) * 0.75;
                }
                else
                {
                    glow = exp(-(r - 1.0) * 30.0) * 0.6;
                }

                half3 colour = tint * glow * light;

                return half4(colour * _WVFade.z, 1);
            }
            ENDHLSL
        }
    }
}
