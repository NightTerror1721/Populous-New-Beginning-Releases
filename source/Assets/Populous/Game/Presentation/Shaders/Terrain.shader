// Terrain of Populous Reborn (plan F3.5 – F3.9, F3.15). The ground's colour is the original's: an N × N-texel-per-cell
// texture of palette indices (TerrainTexture, built from the world's colour tables, light and noise), looked up in
// the world's 256-colour palette. The look (TerrainLook) picks N and the filter: point (the software renderer) or
// bilinear on colours inside each cell (the hardware renderer, which clamps each cell's tile half a texel from its
// edges). With _TexelSource = 1 (F3.19) the land's index is generated per pixel instead, from the same tables.
// Without a world (_UseWorld = 0) it falls back to a colour by height.
Shader "Populous/Terrain"
{
    Properties
    {
        [NoScaleOffset] _IndexTex ("Palette indices (R8)", 2D) = "black" {}
        [NoScaleOffset] _PaletteTex ("Palette (256 x 1)", 2D) = "white" {}
        _MapSide ("Cells per map side", Float) = 128
        _TexelsPerCell ("Index texels per cell side", Float) = 8
        _Filter ("0 = point, 1 = bilinear per cell, 2 = bilinear across cells", Float) = 0
        _TexelSource ("0 = CPU index image, 1 = generated per pixel (F3.19)", Float) = 0
        _Relief ("0 = software disp, 1 = diagonal bump", Float) = 0
        [NoScaleOffset] _HeightColoursTex ("Height colours (R8, 256 x 1152)", 2D) = "black" {}
        [NoScaleOffset] _SlopeColoursTex ("Slope colours (R8, 128 x 64)", 2D) = "black" {}
        [NoScaleOffset] _NoiseTex ("Noise (RFloat, 256 x 256, mipmapped)", 2D) = "black" {}
        [NoScaleOffset] _PointDataTex ("Per point: light, colour height, slope (RGBAHalf)", 2D) = "black" {}
        _Lighting ("0 = none, 1 = fade table, 2 = diffuse + specular", Float) = 0
        [NoScaleOffset] _FadeTex ("Fade table (R8, 256 x 64)", 2D) = "black" {}
        _Footprints ("1 = draw the footprints", Float) = 0
        [NoScaleOffset] _FootprintAtlas ("Footprint levels (R8, tiles of 32 x 32 texels)", 2D) = "black" {}
        [NoScaleOffset] _FootprintTiles ("Footprint tile of each cell (R16, 0 = none)", 2D) = "black" {}
        _UseWorld ("Use the world's colours", Float) = 0
        [NoScaleOffset] _SeaMask ("Sea cells (R8, one texel per cell)", 2D) = "black" {}
        [NoScaleOffset] _DynamicLight ("Effects' terrain light (R8, one texel per point, 0 … 31)", 2D) = "black" {}
        [NoScaleOffset] _WaterTex ("Water indices (R8, 256 x 256)", 2D) = "black" {}
        [NoScaleOffset] _WaveTex ("Wave map (R8, 256 x 256)", 2D) = "black" {}
        _WaterStep ("Water animation step", Integer) = 0
        _WaterFraction ("Fraction towards the next water step (0 = whole steps)", Float) = 0
        _UnitsPerHeight ("Unity units per height unit", Float) = 0.00390625
        _SeaColour ("Fallback: sea", Color) = (0.10, 0.22, 0.40, 1)
        _LowColour ("Fallback: low ground", Color) = (0.35, 0.50, 0.20, 1)
        _HighColour ("Fallback: high ground", Color) = (0.55, 0.45, 0.30, 1)
        _PeakColour ("Fallback: peaks", Color) = (0.95, 0.95, 0.95, 1)
        _PeakHeight ("Fallback: height of the peaks (Unity units)", Float) = 3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "PlanetCurvature.hlsl"
            #include "DistanceShade.hlsl"
            #include "FogOfWar.hlsl"

            TEXTURE2D(_IndexTex);
            TEXTURE2D(_PaletteTex);
            TEXTURE2D(_FadeTex);
            TEXTURE2D(_SeaMask);
            TEXTURE2D(_DynamicLight);
            TEXTURE2D(_WaterTex);
            TEXTURE2D(_WaveTex);
            TEXTURE2D(_HeightColoursTex);
            TEXTURE2D(_SlopeColoursTex);
            TEXTURE2D(_NoiseTex);
            TEXTURE2D(_PointDataTex);
            TEXTURE2D(_FootprintAtlas);
            TEXTURE2D(_FootprintTiles);
            SAMPLER(sampler_NoiseTex);

            // Set by TerrainView every frame (F3.8): the view disc radius (the focus is in PlanetCurvature.hlsl).
            float _ViewRadius;
            // F3.22: width in cells of the outer ring that fades into the sky (0 = hard edge).
            float _RimCells;

            CBUFFER_START(UnityPerMaterial)
                float _MapSide;
                float _TexelsPerCell;
                float _Filter;
                float _TexelSource;
                float _Relief;
                float _Lighting;
                float _Footprints;
                float _UseWorld;
                int _WaterStep;
                float _WaterFraction;
                float _UnitsPerHeight;
                half4 _SeaColour;
                half4 _LowColour;
                half4 _HighColour;
                half4 _PeakColour;
                float _PeakHeight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                // x = the vertex light L (32 = neutral) for the fade table, interpolated per pixel; y, z = the hardware
                // renderer's diffuse and specular grey, worked out per vertex and interpolated (Gouraud).
                float3 light : TEXCOORD1;
            };

            int MapMask() { return (int)_MapSide - 1; }

            bool IsSeaCell(int x, int z)
            {
                int mask = MapMask();
                return LOAD_TEXTURE2D(_SeaMask, int2(x & mask, z & mask)).r > 0.75;   // 255: open sea
            }

            // The point (x, z) swells when its own cell is not land (128 or 255 in the mask).
            bool IsWaterPoint(int x, int z)
            {
                int mask = MapMask();
                return LOAD_TEXTURE2D(_SeaMask, int2(x & mask, z & mask)).r > 0.25;
            }

            int Wave(int k)
            {
                k &= 65535;
                return (int)round(LOAD_TEXTURE2D(_WaveTex, int2(k & 255, k >> 8)).r * 255.0);
            }

            // The original's swell: two copies of the wave map scrolling in opposite diagonal directions. Applied, as the
            // original does, to every point whose own cell is not land: the rule depends on the point alone, so every cell
            // sharing it moves it alike (no cracks), and the coast's sea-side points swell and take the swell's light too
            // (§6.1). Returns false for other points. F4.11: the sums at the current step and at the next one (the smooth
            // motion blends them).
            bool SwellSums(float3 positionWS, out int sum, out int next)
            {
                sum = 0;
                next = 0;
                int x = (int)round(positionWS.x);
                int z = (int)round(positionWS.z);
                if (!IsWaterPoint(x, z))
                {
                    return false;
                }

                int mask = MapMask();
                int k = (((z & mask) * 4096) + ((x & mask) * 16)) & 65535;
                int t = _WaterStep * 257;
                sum = Wave(t + k) + Wave(-t + k + 76);
                next = Wave(t + 257 + k) + Wave(-t - 257 + k + 76);
                return true;
            }

            // The vertex light value: 32 on land, (sum / 16) + 16 on swelled sea points (the swell's own sum, so troughs darken
            // and crests brighten), within 1 … 63.
            float VertexLight(bool swelled, int sum)
            {
                return swelled ? clamp((sum >> 4) + 16, 1, 63) : 32;
            }

            // The hardware renderer's light (§2.2): below 32 a grey 8·L darkens the colour; from 32 it is white and
            // (L − 32)·5 / 256 of white is added.
            float2 DiffuseSpecular(float L)
            {
                return L < 32 ? float2(8.0 * L / 255.0, 0.0) : float2(1.0, min((L - 32.0) * 5.0, 256.0) / 256.0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float L = 32;
                bool swelled = false;
                if (_UseWorld > 0.5)
                {
                    int sum;
                    int next;
                    swelled = SwellSums(positionWS, sum, next);
                    // Fraction 0 (Software 1998, or a whole step) gives exactly the original's stepped swell.
                    float height = lerp((float)(sum >> 3), (float)(next >> 3), _WaterFraction);
                    positionWS.y = swelled ? height * _UnitsPerHeight : positionWS.y;
                    L = lerp(VertexLight(swelled, sum), VertexLight(swelled, next), _WaterFraction);
                    if (!swelled)
                    {
                        // Land: 32 + the dynamic light the effects raise, 0 … 31.
                        int mask = MapMask();
                        L += round(LOAD_TEXTURE2D(_DynamicLight, int2((int)round(positionWS.x) & mask, (int)round(positionWS.z) & mask)).r * 255.0) * FogAt(positionWS.xz).g; // F13.12: no light out of sight
                    }
                }

                // By depth: sea points brighten their crests far away; land darkens like the models when the shade covers the
                // terrain. Troughs keep their light.
                L = swelled ? SeaCrestLevel(L, positionWS) : TerrainShadeLevel(L, positionWS);

                // F13.12: unexplored points go to the fog's floor (colours still read the flat xz).
                ApplyDeck(positionWS);

                // Colours, the sea mask and the view disc use the flat position; only the drawn position is bent (F3.9).
                output.positionWS = positionWS;
                output.light = float3(L, DiffuseSpecular(L));
                output.positionCS = TransformWorldToHClip(BendVertex(positionWS));
                return output;
            }

            #define FOOTPRINT_TEXELS_PER_CELL 32
            #define FOOTPRINT_TILES_PER_SIDE 64
            // Marks covered by one pixel from which the footprints start to go, and where they are gone (they have no mips).
            #define FOOTPRINT_FAR_START 2.0
            #define FOOTPRINT_FAR_END 8.0

            // Levels of the light table the footprints add to this pixel's ground, 0 … 12 (set once by WorldColour).
            static int s_footprintLevel = 0;

            // Level of the footprint texel t (32 per cell, wrapping the map).
            float FootprintTexel(int2 t)
            {
                t &= (int)_MapSide * FOOTPRINT_TEXELS_PER_CELL - 1;
                int tile = (int)round(LOAD_TEXTURE2D(_FootprintTiles, t / FOOTPRINT_TEXELS_PER_CELL).r * 65535.0);
                if (tile == 0)
                {
                    return 0.0;
                }

                int2 corner = int2(tile % FOOTPRINT_TILES_PER_SIDE, tile / FOOTPRINT_TILES_PER_SIDE) * FOOTPRINT_TEXELS_PER_CELL;
                return round(LOAD_TEXTURE2D(_FootprintAtlas, corner + (t & (FOOTPRINT_TEXELS_PER_CELL - 1))).r * 255.0);
            }

            // The footprints at the flat position xz: the texel itself, or in the bilinear looks the four nearest blended.
            int FootprintLevel(float2 xz, float texelsPerPixel)
            {
                float strength = saturate((FOOTPRINT_FAR_END - texelsPerPixel) / (FOOTPRINT_FAR_END - FOOTPRINT_FAR_START));
                if (_Footprints < 0.5 || strength <= 0.0)
                {
                    return 0;
                }

                float2 p = xz * FOOTPRINT_TEXELS_PER_CELL;
                float level;
                if (_Filter < 0.5)
                {
                    level = FootprintTexel((int2)floor(p));
                }
                else
                {
                    p -= 0.5;
                    int2 t = (int2)floor(p);
                    float2 f = p - t;
                    level = lerp(lerp(FootprintTexel(t), FootprintTexel(t + int2(1, 0)), f.x),
                        lerp(FootprintTexel(t + int2(0, 1)), FootprintTexel(t + int2(1, 1)), f.x), f.y);
                }

                return (int)round(level * strength);
            }

            // Colour of a palette index; footprints first go through the fade table (in the original: row 32 + level, before
            // the light, as the original bakes them into the ground's image), and in the software look through it again at
            // light L.
            half3 PaletteColour(int index, float L)
            {
                index &= 255;
                if (s_footprintLevel > 0)
                {
                    index = (int)round(LOAD_TEXTURE2D(_FadeTex, int2(index, 32 + s_footprintLevel)).r * 255.0);
                }

                if (_Lighting > 0.5 && _Lighting < 1.5)
                {
                    int level = clamp((int)round(L), 0, 63);
                    index = (int)round(LOAD_TEXTURE2D(_FadeTex, int2(index, level)).r * 255.0);
                }

                return LOAD_TEXTURE2D(_PaletteTex, int2(index, 0)).rgb;
            }

            // Palette index of texel t of the ground image (the map once, wrapping) or of the water image (256², it
            // covers 8 × 8 cells and repeats).
            int TexelIndex(bool water, int2 t)
            {
                int side = (int)_MapSide * (int)_TexelsPerCell;
                float value = water
                    ? LOAD_TEXTURE2D(_WaterTex, t & 255).r
                    : LOAD_TEXTURE2D(_IndexTex, t & (side - 1)).r;
                return (int)round(value * 255.0);
            }

            // The four texels nearest to local (texel units from the cell's origin) blended in colour: clamped inside the
            // cell (each cell its own tile, the hardware renderer) or, with across = true, reaching into the neighbours
            // (both images wrap, so the indices stay valid).
            half3 BlendedCellColour(bool water, int n, int2 origin, float2 local, float L, bool across)
            {
                float2 p = across ? local - 0.5 : clamp(local - 0.5, 0.0, n - 1.0);
                int2 t0 = (int2)floor(p);
                float2 f = p - t0;
                int2 t1 = across ? t0 + 1 : min(t0 + 1, n - 1);
                half3 c00 = PaletteColour(TexelIndex(water, origin + t0), L);
                half3 c10 = PaletteColour(TexelIndex(water, origin + int2(t1.x, t0.y)), L);
                half3 c01 = PaletteColour(TexelIndex(water, origin + int2(t0.x, t1.y)), L);
                half3 c11 = PaletteColour(TexelIndex(water, origin + t1), L);
                return lerp(lerp(c00, c10, f.x), lerp(c01, c11, f.x), f.y);
            }

            // Colour at the flat position xz from an image of n texels per cell: the nearest texel, or the four nearest
            // blended in colour, clamped inside the cell (each cell is its own tile, as in the hardware renderer).
            half3 CellTexelColour(bool water, int n, float2 xz, float L)
            {
                float2 cellXZ = floor(xz);
                int2 origin = (int2)cellXZ * n;
                float2 local = (xz - cellXZ) * n;
                if (_Filter < 0.5)
                {
                    return PaletteColour(TexelIndex(water, origin + min((int2)local, n - 1)), L);
                }
                else
                {
                    return BlendedCellColour(water, n, origin, local, L, _Filter > 1.5);
                }
            }

            // Noise samples per pixel above which the land uses the averaged (mipmapped) noise instead of the exact samples.
            #define FAR_NOISE_SAMPLES_PER_PIXEL 2.0
            // Coarsest density the per-pixel land falls back to far away (the software renderer's).
            #define MIN_GPU_TEXELS_PER_CELL 8

            // Signed noise of the 256² map (it covers 8 × 8 cells) at sample s, exact.
            float NoiseSample(uint2 s)
            {
                return LOAD_TEXTURE2D(_NoiseTex, s & 255u).r;
            }

            // Noise of texel t of the ground at n texels per cell (t wraps every 8 cells), as the 1.5 GPU tiles: up to 32
            // texels the sample itself; at 64 the nearest sample (each one twice); above, the samples interpolated in 32nds
            // with a floor at each stage. Far away (distant = true) the averaged noise of the mip chain, floored, so fine grain
            // does not shimmer.
            float DispOfTexel(uint2 t, uint n, bool distant, float2 ddxN, float2 ddyN)
            {
                uint2 scaled = (t & (8u * n - 1u)) * 32u;
                uint2 s0 = scaled / n;
                float d;
                if (distant)
                {
                    float2 position = (float2)scaled / n;
                    d = floor(SAMPLE_TEXTURE2D_GRAD(_NoiseTex, sampler_NoiseTex, (position + 0.5) / 256.0, ddxN / 256.0, ddyN / 256.0).r);
                }
                else
                {
                    float2 w = n > 64u ? (float2)(((scaled - s0 * n) * 32u) / n) : float2(0, 0);
                    float d00 = NoiseSample(s0), d10 = NoiseSample(s0 + uint2(1, 0));
                    float d01 = NoiseSample(s0 + uint2(0, 1)), d11 = NoiseSample(s0 + uint2(1, 1));
                    float d0 = d00 + floor((d10 - d00) * w.x / 32.0);
                    float d1 = d01 + floor((d11 - d01) * w.x / 32.0);
                    d = d0 + floor((d1 - d0) * w.y / 32.0);
                }

                return d;
            }

            // Corner values c00, c10, c01, c11 interpolated at texel (i, j) of n per cell, exactly (the 1.5's 16.16
            // bilinear with its cross term, floored once).
            float CornerLerp(float c00, float c10, float c01, float c11, int2 ij, int n)
            {
                int a = (int)c00, b = (int)c10, c = (int)c01, d = (int)c11;
                int sum = (b - a) * ij.x * n + (c - a) * ij.y * n + ((d - c) - (b - a)) * ij.x * ij.y;
                return a + floor(sum / (float)(n * n));
            }

            // The land's palette index of texel t (global, n texels per cell, wrapping the map), generated per pixel
            // (plan F3.19): the tile generator's rule (TerrainTextureGenerator) with the 1.5's GPU tile arithmetic.
            int GpuLandIndex(int2 texel, uint n, bool distant, float2 ddxN, float2 ddyN)
            {
                uint side = (uint)_MapSide;
                uint2 t = (uint2)texel & (side * n - 1u);
                uint2 c = t / n;
                int2 ij = (int2)(t - c * n);

                float4 p00 = LOAD_TEXTURE2D(_PointDataTex, c);
                float4 p10 = LOAD_TEXTURE2D(_PointDataTex, (c + uint2(1, 0)) & (side - 1u));
                float4 p01 = LOAD_TEXTURE2D(_PointDataTex, (c + uint2(0, 1)) & (side - 1u));
                float4 p11 = LOAD_TEXTURE2D(_PointDataTex, (c + uint2(1, 1)) & (side - 1u));
                float shade = CornerLerp(p00.r, p10.r, p01.r, p11.r, ij, (int)n);
                int h = (int)CornerLerp(p00.g, p10.g, p01.g, p11.g, ij, (int)n);
                int slopeRow = (int)floor(CornerLerp(p00.b, p10.b, p01.b, p11.b, ij, (int)n) / 4.0);

                // The bump compares the texel's disp with that of the texel one step further diagonally.
                float d = DispOfTexel(t, n, distant, ddxN, ddyN);
                float relief = _Relief > 0.5 ? floor((DispOfTexel(t + 1u, n, distant, ddxN, ddyN) - d) / 4.0) : floor(d / 4.0);
                int lightLevel = (int)clamp(relief + shade, 0.0, 255.0);

                float amplitude = h < 128 ? 320.0 : h <= 362 ? 3.0 * h - 64.0 : 1024.0;
                int row = clamp(h + (int)floor(amplitude * d / 1024.0), 0, 1151);
                int code = (int)round(LOAD_TEXTURE2D(_HeightColoursTex, int2(lightLevel, row)).r * 255.0);
                return (int)round(LOAD_TEXTURE2D(_SlopeColoursTex, int2(code & 127, clamp(slopeRow, 0, 63))).r * 255.0);
            }

            // Colour of the land at n texels per cell at the flat position xz, sampled as the look's filter says: the
            // nearest texel, or the four nearest blended in colour (inside the cell, as the 1.5 draws its tiles, or
            // across cells, the smooth default).
            half3 GpuLandColourAt(uint n, float2 xz, float L, bool distant, float2 ddxN, float2 ddyN)
            {
                float2 cellXZ = floor(xz);
                int2 origin = (int2)cellXZ * (int)n;
                float2 local = (xz - cellXZ) * n;
                half3 colour;
                if (_Filter < 0.5)
                {
                    colour = PaletteColour(GpuLandIndex(origin + min((int2)local, (int)n - 1), n, distant, ddxN, ddyN), L);
                }
                else
                {
                    bool across = _Filter > 1.5;
                    float2 p = across ? local - 0.5 : clamp(local - 0.5, 0.0, n - 1.0);
                    int2 t0 = (int2)floor(p);
                    float2 f = p - t0;
                    int2 t1 = across ? t0 + 1 : min(t0 + 1, (int)n - 1);
                    half3 c00 = PaletteColour(GpuLandIndex(origin + t0, n, distant, ddxN, ddyN), L);
                    half3 c10 = PaletteColour(GpuLandIndex(origin + int2(t1.x, t0.y), n, distant, ddxN, ddyN), L);
                    half3 c01 = PaletteColour(GpuLandIndex(origin + int2(t0.x, t1.y), n, distant, ddxN, ddyN), L);
                    half3 c11 = PaletteColour(GpuLandIndex(origin + t1, n, distant, ddxN, ddyN), L);
                    colour = lerp(lerp(c00, c10, f.x), lerp(c01, c11, f.x), f.y);
                }

                return colour;
            }

            // The land generated per pixel, mipmapped like a texture would be: where one pixel covers more than one texel
            // of the look's density, the colour comes from a coarser density (halved per level, down to 8 texels per
            // cell) and two levels are blended, so far ground neither shimmers nor shows a seam between levels. Where
            // the texels are larger than pixels it is the look's density, exactly.
            half3 GpuLandColour(float2 xz, float L, float2 ddxN, float2 ddyN)
            {
                float n = _TexelsPerCell;
                float cellsPerPixel = max(length(ddxN), length(ddyN)) / 32.0;
                float maxLevel = log2(n / MIN_GPU_TEXELS_PER_CELL);
                float lod = clamp(log2(max(cellsPerPixel * n, 1e-6)), 0.0, max(0.0, maxLevel));
                float level = floor(lod);
                float blend = lod - level;
                uint n0 = (uint)n >> (uint)level;
                uint n1 = max((uint)MIN_GPU_TEXELS_PER_CELL, n0 >> 1);
                bool distant = max(length(ddxN), length(ddyN)) > FAR_NOISE_SAMPLES_PER_PIXEL;
                half3 colour = GpuLandColourAt(n0, xz, L, distant, ddxN, ddyN);
                if (blend > 0.01 && n1 != n0)
                {
                    colour = lerp(colour, GpuLandColourAt(n1, xz, L, distant, ddxN, ddyN), blend);
                }

                return colour;
            }

            half3 WorldColour(float3 positionWS, float3 light)
            {
                // Open sea: the water picture, 32 texels per cell; anything else: the ground (an image or, F3.19, per pixel).
                bool water = IsSeaCell((int)floor(positionWS.x), (int)floor(positionWS.z));
                // Noise gradients outside the branch (32 noise texels per cell), so the mip choice is well defined.
                float2 ddxN = ddx(positionWS.xz) * 32.0;
                float2 ddyN = ddy(positionWS.xz) * 32.0;
                if (!water)
                {
                    s_footprintLevel = FootprintLevel(positionWS.xz, max(length(ddxN), length(ddyN)));
                }

                half3 colour;
                if (!water && _TexelSource > 0.5)
                {
                    colour = GpuLandColour(positionWS.xz, light.x, ddxN, ddyN);
                }
                else
                {
                    colour = CellTexelColour(water, water ? 32 : (int)_TexelsPerCell, positionWS.xz, light.x);
                }
                if (_Lighting < 1.5)
                {
                    return colour;
                }

                // The 1.5 multiplies by the diffuse grey and adds the specular grey on gamma-encoded 8-bit values; light.y and
                // light.z are those greys. In a linear project the texel comes linear (sRGB palette textures), so the math runs
                // on its sRGB value and goes back (HardwareLight.ApplyLinear).
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    return SRGBToLinear(saturate(LinearToSRGB(colour) * light.y + light.z));
                #else
                    return saturate(colour * light.y + light.z);
                #endif
            }

            half3 FallbackColour(float3 positionWS)
            {
                float3 normal = normalize(cross(ddy(positionWS), ddx(positionWS)));
                normal *= normal.y < 0 ? -1 : 1;
                half light = saturate(0.55 + 0.45 * dot(normal, normalize(float3(-0.4, 0.8, -0.3))));
                float t = saturate(positionWS.y / _PeakHeight);
                half3 ground = t < 0.5 ? lerp(_LowColour.rgb, _HighColour.rgb, t * 2) : lerp(_HighColour.rgb, _PeakColour.rgb, t * 2 - 1);
                return (positionWS.y <= 0.001 ? _SeaColour.rgb : ground) * light;
            }

            // The original's view disc (ViewDisc.cs), built from grid points: rows dz = 1 - r … r - 1 hold the points -w … w
            // with w = floor(sqrt(r² - dz²)) (0 when below 3), row -r copies row 1 - r, and a cell is drawn when its four
            // corners are in.
            bool PointInDisc(int dx, int dz, int r)
            {
                if (dz < -r || dz >= r)
                {
                    return false;
                }

                int row = dz == -r ? 1 - r : dz;
                int room = r * r - row * row;
                int w = (int)sqrt((float)room);
                w -= w * w > room ? 1 : 0;
                w += (w + 1) * (w + 1) <= room ? 1 : 0;
                w = w < 3 ? 0 : w;
                return dx >= -w && dx <= w;
            }

            bool InViewDisc(float3 positionWS)
            {
                int r = (int)_ViewRadius;
                if (r <= 0)
                {
                    return true;
                }

                int2 cell = (int2)floor(positionWS.xz);
                int2 focus = (int2)floor(_PlanetFocus.xz);
                int dx = cell.x - focus.x;
                int dz = cell.y - focus.y;
                return PointInDisc(dx, dz, r) && PointInDisc(dx + 1, dz, r) && PointInDisc(dx, dz + 1, r) && PointInDisc(dx + 1, dz + 1, r);
            }

            // F3.22: the outer ring of the disc fades into the sky behind it with an ordered dither (the terrain stays
            // opaque, so no sorting): fully drawn RimCells inside the edge, gone at the edge.
            float RimCoverage(float3 positionWS)
            {
                float coverage = 1;
                if (_RimCells > 0)
                {
                    float distance = length(positionWS.xz - _PlanetFocus.xz);
                    coverage = saturate((_ViewRadius - distance) / _RimCells);
                }

                return coverage;
            }

            float Bayer4(float2 pixel)
            {
                static const float pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                uint2 p = (uint2)pixel & 3u;
                return (pattern[p.y * 4 + p.x] + 0.5) / 16.0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(InViewDisc(input.positionWS) ? 1 : -1);
                clip(RimCoverage(input.positionWS) - Bayer4(input.positionCS.xy));
                half3 colour = _UseWorld > 0.5 ? WorldColour(input.positionWS, input.light) : FallbackColour(input.positionWS);
                // F13.12: the unexplored ground blackened, the land out of sight greyed (the black fog itself is a screen pass, FogVolume.shader).
                colour = DarkenUnexplored(GreyOut(colour, input.positionWS.xz), input.positionWS.xz);

                // Scorched land and lava are in the land texture: their code byte picks the slope table's dark and red rows
                // (DestroyedLandChanges).
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
