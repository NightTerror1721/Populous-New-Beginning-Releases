// The World View's markers (F13.5): one small screen-facing shape per person, building and tree, resting on the globe's surface
// (WorldView.hlsl), drawn in one call from a buffer of GlobeMarker (12 bytes: x, z cells; shape | colour << 8 | flags << 16),
// six vertices each. Buildings, vehicles, heads and fights as the original's icons (_Icons, icon index << 24), shrunk towards
// the rim as the original does (full size inside half the disc's area, half at the rim). Fades towards the rim. In Resources so
// builds keep it.
Shader "Populous/WorldViewMarkers"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay+4" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Markers"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldView.hlsl"

            struct Marker
            {
                float x;
                float z;
                uint packed;
            };

            StructuredBuffer<Marker> _Markers;
            float4 _MarkerColours[11];
            float4 _IconSizes[64];       // xy: pixels; zw: share of the slice
            float _HasIcons;
            TEXTURE2D_ARRAY(_Icons);
            SAMPLER(sampler_Icons);

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;       // pixels from the marker's centre, before the scale (icons: 0 … 1 in the sprite)
                nointerpolation uint packed : TEXCOORD1;
                float fade : TEXCOORD2;
            };

            static const float2 Corners[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };

            float HalfSize(uint shape)
            {
                // brave, warrior, preacher, spy, firewarrior, shaman, angel, icon (unused), tree, pillar
                static const float sizes[10] = { 4.5, 5.0, 5.5, 5.5, 5.5, 5.5, 7.5, 6.5, 4.5, 4.5 };
                return sizes[min(shape, 9u)];
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                Marker m = _Markers[input.vertexID / 6];
                float2 corner = Corners[input.vertexID % 6];
                uint shape = m.packed & 0xff;
                float2 offset = WVWrap(float2(m.x, m.z) - _WVCentre.xy);
                float d = length(offset);
                float halfSize = HalfSize(shape);
                float2 extent = float2(halfSize, halfSize);
                o.local = corner * halfSize;
                if (shape == 7u)
                {
                    float4 size = _IconSizes[min(m.packed >> 24, 63u)];
                    extent = _HasIcons > 0.5 ? size.xy * 0.5 : float2(6.5, 6.5);
                    o.local = corner * 0.5 + 0.5;
                }

                o.packed = m.packed;
                if (d > min(_WVGlobe.w, _WVCentre.w * 0.98))
                {
                    o.positionCS = float4(4, 4, 0, 1); // off the screen
                    o.fade = 0;
                    return o;
                }

                float h = _WVViewport.w > 0.5 ? WVHeight(float2(m.x, m.z)) : 0.0;
                float3 p = WVPlace(offset, h);
                float scale = max(_WVSun.w, 0.5);
                if (shape == 7u)
                {
                    // The original: icons at full size within half the disc's area, shrinking to half at the rim.
                    float r2 = dot(p.xy, p.xy) / max(_WVGlobe.x * _WVGlobe.x, 1.0);
                    scale *= clamp(1.5 - r2, 0.5, 1.0);
                    uint fit = (m.packed >> 12) & 0xfu;
                    if (fit > 0u)
                    {
                        // A building's icon fills its area (the box of its footprint, as the globe shows the cells there).
                        float2 east = WVPlace(offset + float2(1, 0), h).xy - p.xy;
                        float2 north = WVPlace(offset + float2(0, 1), h).xy - p.xy;
                        float cell = min(length(east), length(north));
                        scale = 0.42 * fit * cell / max(max(extent.x, extent.y), 1.0);
                    }

                    p.xy += corner * extent * scale;
                }
                else
                {
                    p.xy += o.local * scale;
                }
                o.positionCS = WVClip(p, 0.00002);
                float facing = WVSphere(offset).z;
                o.fade = saturate(facing * 4.0) * _WVFade.z;
                return o;
            }

            float Box(float2 p, float2 b)
            {
                float2 q = abs(p) - b;
                return length(max(q, 0)) + min(max(q.x, q.y), 0);
            }

            float Triangle(float2 p, float r)
            {
                const float k = 1.7320508;
                p.x = abs(p.x) - r;
                p.y = p.y + r / k;
                if (p.x + k * p.y > 0.0)
                {
                    p = float2(p.x - k * p.y, -k * p.x - p.y) / 2.0;
                }

                p.x -= clamp(p.x, -2.0 * r, 0.0);
                return -length(p) * sign(p.y);
            }

            float Shape(uint shape, float2 q)
            {
                switch (shape)
                {
                    case 1: return (abs(q.x) + abs(q.y)) - 3.6;                                 // warrior: diamond 6 × 6
                    case 2: return min(Box(q, float2(4, 2)), Box(q, float2(2, 4)));           // preacher: plus
                    case 3: return Triangle(q, 4.0);                                          // spy: triangle 8 wide
                    case 4: return Box(q, float2(3.6, 3.6));                                  // firewarrior: square 8
                    case 5: return length(q) - 4.0;                                           // shaman: r 4
                    case 6: return length(q) - 6.0;                                           // angel of death: r 6
                    case 7: return Box(q, float2(5, 5));                                      // icon (no pictures)
                    case 8: return Triangle(q + float2(0, 0.5), 3.5);                         // tree
                    case 9: return abs(length(q) - 3.0) - 0.6;                                // pillar: ring
                    default: return length(q) - 3.0;                                          // brave: r 3
                }
            }

            half4 Frag(Varyings input) : SV_Target
            {
                uint shape = input.packed & 0xff;
                uint colourIndex = (input.packed >> 8) & 0xf;
                uint flags = (input.packed >> 16) & 0xff;
                bool blinkOff = (flags & 1u) != 0 && frac(_WVFade.w * 2.0) > 0.5;
                if (shape == 7u && _HasIcons > 0.5)
                {
                    uint icon = min(input.packed >> 24, 63u);
                    float2 uv = input.local * _IconSizes[icon].zw;
                    half4 texel = SAMPLE_TEXTURE2D_ARRAY(_Icons, sampler_Icons, uv, icon); // mipmapped when smooth
                    return half4(texel.rgb, texel.a * input.fade * (blinkOff ? 0.15 : 1.0));
                }

                float2 q = input.local;
                float sd = Shape(shape, q);
                float fill = saturate(0.5 - sd);
                float outline = saturate(0.5 - (sd - 1.0));
                half3 colour = _MarkerColours[min(colourIndex, 10u)].rgb;
                bool own = (flags & 2u) != 0;
                half3 rim = own ? half3(0.02, 0.02, 0.04) : half3(0.1, 0.1, 0.12);
                half alpha = max(fill, outline * (own ? 1.0 : 0.6));
                colour = lerp(rim, colour, fill / max(alpha, 1e-3));
                if (blinkOff)
                {
                    alpha *= 0.2;
                }

                return half4(colour, alpha * input.fade);
            }
            ENDHLSL
        }
    }
}
