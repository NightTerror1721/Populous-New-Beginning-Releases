// The World View's planet (F13.5): a polar mesh over the front half of the sphere (x = 0 … 1 from the front to the rim, y = the
// angle round), each vertex placed at its map offset from the centre (WorldView.hlsl), raised by the map's height, so turning
// the globe only moves the centre: no seams, no poles. The world's ground colours (palette indices) and the sea's animated
// picture, the coast as the 3D map draws it (open sea cells show the water, the rest the ground image); lit modern globe:
// normals from the heights, a sun at the upper left, glint on the sea, a slow cloud layer, blended from the map's own look
// while it bends (_WVStage.y) so the swap from the 3D view does not show; classic: the original's flat disc (lit ground
// texture, no relief). The buildings' body cells in their tribe's colour, surface circles (tower sight, ranges) and the
// hovered cell painted on top. In Resources so builds keep it.
Shader "Populous/WorldViewGlobe"
{
    Properties
    {
        [NoScaleOffset] _Ground ("Ground indices (R8)", 2D) = "black" {}
        [NoScaleOffset] _Palette ("Palette (256 x 1)", 2D) = "white" {}
        [NoScaleOffset] _WaterTex ("Water indices (R8, 256²)", 2D) = "black" {}
        [NoScaleOffset] _Clouds ("Cloud noise (R8)", 2D) = "black" {}
        [NoScaleOffset] _MapGround ("Ground indices as the map lights them (R8)", 2D) = "black" {}
        [NoScaleOffset] _SeaMask ("Open sea cells (R8)", 2D) = "black" {}
        [NoScaleOffset] _Footprint ("Building cells: 1 + colour (R8)", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay+2" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite On
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Globe"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WorldView.hlsl"

            TEXTURE2D(_Ground);
            TEXTURE2D(_Palette);
            TEXTURE2D(_WaterTex);
            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            TEXTURE2D(_MapGround);
            TEXTURE2D(_SeaMask);
            TEXTURE2D(_Footprint);

            float _GroundTexels;      // texels per cell of _Ground
            float4 _Hover;            // xy: hovered cell; z: 1 when shown
            float4 _HoverColour;
            int _CircleCount;
            float4 _Circles[64];      // xy: centre cells; z: radius cells; w: style (0 disc, 1 ring, 2 pulse, 3 blink, 4 reach)
            float4 _CircleColours[64];
            float _CloudAmount;
            float4 _FootColours[11];

            struct Attributes
            {
                float4 positionOS : POSITION;   // x: 0 front … 1 rim (θ / 90°); y: angle round, radians
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 offset : TEXCOORD0;      // map offset from the centre, cells
            };

            Varyings Vert(Attributes input)
            {
                float theta = input.positionOS.x * HALF_PI;
                float d = _WVCentre.w * tan(0.5 * theta);
                float2 offset = d * float2(cos(input.positionOS.y), sin(input.positionOS.y));
                float h = _WVViewport.w > 0.5 ? WVHeight(_WVCentre.xy + offset) : 0.0;
                Varyings o;
                o.positionCS = WVClip(WVPlace(offset, h), 0.0);
                o.offset = offset;
                return o;
            }

            int GroundIndex(int2 t)
            {
                int side = (int)(_WVCentre.z * _GroundTexels);
                return (int)round(LOAD_TEXTURE2D(_Ground, t & (side - 1)).r * 255.0);
            }

            int MapGroundIndex(int2 t)
            {
                int side = (int)(_WVCentre.z * _GroundTexels);
                return (int)round(LOAD_TEXTURE2D(_MapGround, t & (side - 1)).r * 255.0);
            }

            int CellByte(TEXTURE2D(map), int2 c)
            {
                int mask = (int)_WVCentre.z - 1;
                return (int)round(LOAD_TEXTURE2D(map, c & mask).r * 255.0);
            }

            // How open-sea the place is, blended across cells (the glint fades out over the coast instead of stepping per cell).
            float SeaShare(float2 cell)
            {
                float2 p = cell - 0.5;
                int2 c = (int2)floor(p);
                float2 f = p - c;
                float a = CellByte(_SeaMask, c) > 191 ? 1.0 : 0.0;
                float b = CellByte(_SeaMask, c + int2(1, 0)) > 191 ? 1.0 : 0.0;
                float d = CellByte(_SeaMask, c + int2(0, 1)) > 191 ? 1.0 : 0.0;
                float e = CellByte(_SeaMask, c + int2(1, 1)) > 191 ? 1.0 : 0.0;
                return lerp(lerp(a, b, f.x), lerp(d, e, f.x), f.y);
            }

            int WaterIndex(int2 t)
            {
                return (int)round(LOAD_TEXTURE2D(_WaterTex, t & 255).r * 255.0);
            }

            half3 PaletteColour(int index)
            {
                return LOAD_TEXTURE2D(_Palette, int2(index & 255, 0)).rgb;
            }

            // Four texels blended in colour (indices cannot be filtered), as the map's default filter.
            half3 GroundColour(float2 cell)
            {
                float2 p = cell * _GroundTexels - 0.5;
                int2 t0 = (int2)floor(p);
                float2 f = p - t0;
                half3 c00 = PaletteColour(GroundIndex(t0));
                half3 c10 = PaletteColour(GroundIndex(t0 + int2(1, 0)));
                half3 c01 = PaletteColour(GroundIndex(t0 + int2(0, 1)));
                half3 c11 = PaletteColour(GroundIndex(t0 + int2(1, 1)));
                return lerp(lerp(c00, c10, f.x), lerp(c01, c11, f.x), f.y);
            }

            half3 MapGroundColour(float2 cell)
            {
                float2 p = cell * _GroundTexels - 0.5;
                int2 t0 = (int2)floor(p);
                float2 f = p - t0;
                half3 c00 = PaletteColour(MapGroundIndex(t0));
                half3 c10 = PaletteColour(MapGroundIndex(t0 + int2(1, 0)));
                half3 c01 = PaletteColour(MapGroundIndex(t0 + int2(0, 1)));
                half3 c11 = PaletteColour(MapGroundIndex(t0 + int2(1, 1)));
                return lerp(lerp(c00, c10, f.x), lerp(c01, c11, f.x), f.y);
            }

            // The buildings' body cells in their tribe's colour, a darker line where the footprint ends.
            half3 Footprints(half3 colour, float2 cell)
            {
                int2 c = (int2)floor(cell);
                int v = CellByte(_Footprint, c);
                if (v == 0)
                {
                    return colour;
                }

                float2 f = cell - c;
                float edge = 1.0;
                edge = CellByte(_Footprint, c + int2(-1, 0)) != v ? min(edge, f.x) : edge;
                edge = CellByte(_Footprint, c + int2(1, 0)) != v ? min(edge, 1.0 - f.x) : edge;
                edge = CellByte(_Footprint, c + int2(0, -1)) != v ? min(edge, f.y) : edge;
                edge = CellByte(_Footprint, c + int2(0, 1)) != v ? min(edge, 1.0 - f.y) : edge;
                half3 tribe = _FootColours[min(v - 1, 10)].rgb;
                half3 painted = lerp(tribe * 0.45, tribe, smoothstep(0.06, 0.14, edge));
                return lerp(colour, painted, 0.8 * _WVFade.z);
            }

            // The sea's picture stretched to 4 texels a cell (its 32 would shimmer at the globe's scale); it animates as in the 3D view.
            half3 WaterColour(float2 cell)
            {
                float2 p = cell * 4.0 - 0.5;
                int2 t0 = (int2)floor(p);
                float2 f = p - t0;
                half3 c00 = PaletteColour(WaterIndex(t0));
                half3 c10 = PaletteColour(WaterIndex(t0 + int2(1, 0)));
                half3 c01 = PaletteColour(WaterIndex(t0 + int2(0, 1)));
                half3 c11 = PaletteColour(WaterIndex(t0 + int2(1, 1)));
                return lerp(lerp(c00, c10, f.x), lerp(c01, c11, f.x), f.y);
            }

            half3 Circles(half3 colour, float2 cell)
            {
                float t = _WVFade.w;
                for (int i = 0; i < _CircleCount; i++)
                {
                    float4 c = _Circles[i];
                    half4 cc = _CircleColours[i];
                    float dist = length(WVWrap(cell - c.xy));
                    float r = c.z;
                    float a = 0;
                    if (c.w < 0.5)
                    {
                        a = (dist < r ? 0.26 : 0.0) + 0.55 * (1.0 - smoothstep(0.0, 0.2, abs(dist - r)));
                    }
                    else if (c.w < 1.5)
                    {
                        a = 0.85 * (1.0 - smoothstep(0.06, 0.2, abs(dist - r)));
                    }
                    else if (c.w < 2.5)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            float grow = frac(t * 0.8 + k * 0.5);
                            a += (1.0 - grow) * 0.9 * (1.0 - smoothstep(0.05, 0.2, abs(dist - r * grow)));
                        }
                    }
                    else if (c.w > 3.5)
                    {
                        // The band in the colour, half way to white, between dark edges: it reads over the disc and any ground.
                        float off = abs(dist - r);
                        a = 0.95 * (1.0 - smoothstep(0.32, 0.45, off));
                        cc.rgb = lerp(lerp(cc.rgb, half3(1, 1, 1), 0.5), half3(0.03, 0.03, 0.05), smoothstep(0.14, 0.24, off));
                    }
                    else
                    {
                        a = 0.9 * (1.0 - smoothstep(0.06, 0.2, abs(dist - r)));
                        cc.rgb = fmod(floor(t * 6.0), 2.0) < 0.5 ? cc.rgb : half3(0.05, 0.05, 0.08); // every 2 world updates
                    }

                    colour = lerp(colour, cc.rgb, saturate(a) * cc.a * _WVFade.z);
                }

                return colour;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 offset = input.offset;
                float d = length(offset);
                clip(_WVGlobe.w - d);
                float2 cell = _WVCentre.xy + offset;
                // The coast as the map draws it: open sea cells show the water, every other cell the ground image.
                bool seaCell = CellByte(_SeaMask, (int2)floor(cell)) > 191;
                // The glint's water: open sea, and the shallows of the coast cells (low ground), fading out as the land rises.
                float sea = max(SeaShare(cell), 1.0 - smoothstep(0.0, 64.0, WVHeight(cell)));
                half3 water = WaterColour(cell);
                half3 colour = seaCell ? water : GroundColour(cell);
                half3 mapColour = seaCell ? water : MapGroundColour(cell);
                half4 fog = FogColumn(cell); // F13.12: the black fog as the 3D view draws it, lit with the globe
                colour = DarkenUnexplored(GreyOut(colour, cell), cell) * fog.a;
                // On the globe the fog's light also varies over wide patches, so the noise cube's repeats do not read as a grid.
                half3 fogLight = fog.rgb * (0.5 + FogCloudNoise(cell, 3.1, 24.0));
                mapColour = DarkenUnexplored(GreyOut(mapColour, cell), cell) * fog.a + fog.rgb;
                sea = _FogOn > 0.5 ? 0.0 : sea; // no glint with the black fog: the explored sea's edge would cut it to a white patch

                if (_WVViewport.w > 0.5)
                {
                    float bend = _WVGlobe.y;
                    float theta = 2.0 * atan(d / _WVCentre.w) * bend;
                    float2 dir = d > 1e-5 ? offset / d : float2(1, 0);
                    float st = sin(theta), ct = cos(theta);
                    float3 up = float3(dir * st, ct);
                    float3 eTheta = float3(dir * ct, -st);
                    float3 ePhi = float3(-dir.y, dir.x, 0);
                    float3 tx = dir.x * eTheta - dir.y * ePhi;   // the map's +x on the sphere
                    float3 tz = dir.y * eTheta + dir.x * ePhi;   // the map's +z
                    // Slopes in heights per cell (256 a cell), steepened so the relief reads at the globe's scale.
                    float gx = (WVHeight(cell + float2(0.5, 0)) - WVHeight(cell - float2(0.5, 0))) / 256.0 * 5.0;
                    float gz = (WVHeight(cell + float2(0, 0.5)) - WVHeight(cell - float2(0, 0.5))) / 256.0 * 5.0;
                    float3 n = normalize(up - gx * tx - gz * tz);
                    float3 sun = normalize(_WVSun.xyz);
                    float day = smoothstep(-0.2, 0.35, dot(up, sun));
                    float diffuse = saturate(dot(n, sun));
                    colour *= (0.25 + 0.9 * diffuse) * lerp(0.3, 1.0, day);
                    // The fog is lit as the round planet, not by the slope of the land sinking under it.
                    colour += fogLight * (0.25 + 0.9 * saturate(dot(up, sun))) * lerp(0.3, 1.0, day);

                    // Glint on the sea: the sun's highlight on a softly waving surface.
                    float2 waveUv = cell / _WVCentre.z * 8.0 + _WVFade.w * 0.01;
                    float wx = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, waveUv, 0).r - 0.5;
                    float wz = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, waveUv.yx + 0.37, 0).r - 0.5;
                    float3 sn = normalize(up + (tx * wx + tz * wz) * 0.25);
                    float3 halfway = normalize(sun + float3(0, 0, 1));
                    colour += sea * day * 0.75 * pow(saturate(dot(sn, halfway)), 70.0);

                    // A thin, slow cloud layer with its shadow.
                    if (_CloudAmount > 0 && _FogOn < 0.5) // none under the black fog: white patches cut at its edge
                    {
                        float2 drift = float2(_WVFade.w * 0.0025, _WVFade.w * 0.001);
                        float2 uv = cell / _WVCentre.z * 2.0 + drift;
                        float cloud = smoothstep(0.56, 0.8, SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, uv, 0).r) * _CloudAmount;
                        float shade = smoothstep(0.56, 0.8, SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, uv - sun.xy * 0.006, 0).r) * _CloudAmount;
                        colour *= 1.0 - 0.3 * shade;
                        half3 cloudColour = (0.35 + 0.75 * saturate(dot(up, sun))) * lerp(0.35, 1.0, day);
                        colour = lerp(colour, cloudColour, cloud * bend);
                    }

                    colour = lerp(colour, mapColour, _WVStage.y); // the map's own look while it is still flat
                }
                else
                {
                    colour = mapColour;
                }

                colour = Footprints(colour, cell);
                colour = Circles(colour, cell);

                if (_Hover.z > 0.5)
                {
                    float2 inCell = WVWrap(cell - _Hover.xy - 0.5);
                    float edge = max(abs(inCell.x), abs(inCell.y));
                    if (edge < 0.5)
                    {
                        colour = lerp(colour, _HoverColour.rgb, 0.35 + 0.5 * smoothstep(0.38, 0.5, edge));
                    }
                }

                return half4(colour, _WVFade.x);
            }
            ENDHLSL
        }
    }
}
