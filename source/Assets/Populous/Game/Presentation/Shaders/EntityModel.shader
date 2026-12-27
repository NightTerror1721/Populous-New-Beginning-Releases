// Scenery and buildings of Populous Reborn (plan F5.8): the original's 3D objects, textured from the world's model atlas (BL320
// / BL321 on the left half, flat palette colours on the right), bent with the planet (BendVertex) like the terrain and the
// people. Back faces: the original's plain draw emits a face only when its screen winding test is positive, while the masked
// draw of a building being built (stage 0–3) emits both windings, so the inside of a half-built building shows. _CullBack = 1
// (ModelViewContext) clips back faces unless _Stage is 0–3; the raster state stays two-sided (_Cull off) because the stage is
// per renderer. Faces in modes 4 and 7 do not draw palette index 0 (alpha 0 in the atlas): the mesh marks them in the vertex
// colour's red channel. The rim of the view disc fades them with the same ordered dither as the terrain's.
//
// Ghost faces (modes 0x13-0x16, vertex alpha 0) go with the flames: the world's ghost table mixes about 35 % of the face
// colour over the screen (measured on ghost0-0.dat), so they are drawn at _GhostAlpha.
//
// The flames (mode 0x20, vertex green) are not drawn by the opaque material: a second material of this shader with
// _FlamePass = 1 draws only them, alpha blended without writing depth in the transparent queue. Their texels come from
// the atlas's flame frames (premixed through the world's al table by the importer); the faces that animate (vertex
// blue, tile 92 of the original) point at frame 0 and move to the global _ModelFlameFrame (8 frames a row of 32 texels),
// plus the renderer's _FlamePhase (a fire's own starting frame), modulo the global _ModelFlameFrames.
//
// Light and distance darkening (DistanceShade.hlsl): a face's light level is the original's object light from its flat normal
// (28 … 43; 32 neutral, more adds white); it loses a level per step of camera depth past the start, so near faces keep their
// light and far objects go almost black like the 1.5's.
Shader "Populous/EntityModel"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("World model atlas", 2D) = "white" {}
        [NoScaleOffset] _MaskTex ("Shade mask of the atlas", 2D) = "black" {}
        _Tribe ("Raw tribe whose colours the faces take (0 = the art's own)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 0
        _ZWrite ("Depth write (0 or 1)", Float) = 1
        _FlamePass ("Draws the flames only (0 or 1)", Float) = 0
        _FlamePhase ("First flame frame of this entity (set per renderer)", Float) = 0
        _GhostAlpha ("Share of a ghost face's colour over the screen", Range(0, 1)) = 0.35
        _CullBack ("Clips back faces outside the construction stages (0 or 1)", Float) = 0
        _Stage ("Construction stage of a building, 0 … 3 (set per renderer); 4 = finished and -1 = not a building: every face whole", Float) = -1
        _Jolt ("Blast jolt: centre x, z (cells), shift 1 … 3 (0 = none), units a height step (set per renderer)", Vector) = (0, 0, 0, 1)
        _JoltShape ("Blast jolt: push at full height and reach, half world units (set per renderer)", Vector) = (20, 1024, 0, 0)
        _FogMover ("Drawn only where the viewer sees now (0 or 1: vehicles, wrecks, hunters, flying faces)", Float) = 0
        _CoverageAtVertex ("Horizon fade from each vertex, not the object's origin (0 or 1: one mesh of many things, the flying faces)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PlanetCurvature.hlsl"
            #include "DistanceShade.hlsl"
            #include "TribeRecolour.hlsl"
            #include "FogOfWar.hlsl"

            TEXTURE2D(_MainTex);
            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_point_clamp);

            // Every material property in UnityPerMaterial (SRP Batcher compatible); the globals stay outside.
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_TexelSize;
            float _FlamePass;
            float _FlamePhase;
            float _GhostAlpha;
            float _Stage;
            float _CullBack;
            float4 _Jolt;
            float4 _JoltShape;
            float _CoverageAtVertex;
            float _FogMover;
            float _Tribe;
            CBUFFER_END

            // Set by TerrainView for the whole frame.
            float _ViewRadius;
            float _RimCells;

            // Set by ModelViews: the flame frame of this turn and the number of frames.
            float _ModelFlameFrame;
            float _ModelFlameFrames;

            static const float FlameColumns = 8;
            static const float FlameTexels = 32;
            static const float TileColumns = 8; // the textured half of the atlas: 8 tiles of 32 texels a row
            static const float FrameTile = 250; // the wooden mesh, atlas tile 0xfa (the original's tile 0xfb, page 7)
            static const float SortBiasZero = 192; // vertex alpha of a face with sort bias 0 (ModelImporter.SortBiasZero)
            static const float SortBucketCells = 1.0 / 16; // one of the 1.5's depth buckets (16 of its 256 units a cell)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 stage : TEXCOORD1;
                float4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float coverage : TEXCOORD1;
                float keyed : TEXCOORD2;
                float blended : TEXCOORD3;
                float ghost : TEXCOORD4;
                float staged : TEXCOORD5;
                float2 frameUv : TEXCOORD6; // the wooden mesh's texel when the face is drawn as its frame
                float lost : TEXCOORD7; // light levels lost to depth
                float3 positionWS : TEXCOORD8; // flat, unbent: the face's normal comes from its derivatives
                float fogClear : TEXCOORD9; // flames: what the black fog in front lets through
            };

            // The face's stage bits as the original draws a building being built or rebuilt: at stage s (0–3) a face without
            // bit s is not drawn, a mask of 0 included; with bit s + 4 too it is drawn whole with the wooden mesh instead of
            // its own texture. A finished building (4) and any other model (stage < 0) go through the plain draw: every face
            // whole. 0 hidden, 1 whole, 2 frame. Mirrored by BuildingStageLook.
            float StageVisible(float maskValue, float stage)
            {
                if (stage < -0.5 || stage > 3.5)
                {
                    return 1;
                }

                uint mask = (uint)(maskValue + 0.5);
                uint s = (uint)(stage + 0.5);
                if (((mask >> s) & 1u) == 0u)
                {
                    return 0;
                }

                return ((mask >> (s + 4u)) & 1u) != 0u ? 2 : 1;
            }

            // Corner c of a face (+ 4 on a quad) on the wooden mesh: the original's fixed uv table puts corners 0 … 3 at the
            // tile's (0.5, 0.5) (31.5, 0.5) (31.5, 31.5) (0.5, 31.5) texels, a triangle taking the first three.
            float2 FrameUv(float code)
            {
                uint c = ((uint)(code + 0.5)) & 3u;
                float2 texel = c == 0u ? float2(0.5, 0.5) : c == 1u ? float2(31.5, 0.5) : c == 2u ? float2(31.5, 31.5) : float2(0.5, 31.5);
                float2 origin = float2(fmod(FrameTile, TileColumns), floor(FrameTile / TileColumns)) * FlameTexels;
                return float2((origin.x + texel.x) * _MainTex_TexelSize.x, 1 - ((origin.y + texel.y) * _MainTex_TexelSize.y));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Jolt.z > 0)
                {
                    // A blast's jolt: vertices above the base move away from the blast cell's centre by ((reach² − min(d²,
                    // reach²)) · floor(min(h, 256) · strength / 256) / reach²) >> shift half units.
                    float baseY = TransformObjectToWorld(float3(0, 0, 0)).y;
                    float h = (positionWS.y - baseY) / max(_Jolt.w, 1e-6);
                    float2 away = (positionWS.xz - _Jolt.xy) * 256.0;
                    float reach2 = _JoltShape.y * _JoltShape.y;
                    float d2 = min(dot(away, away), reach2);
                    float push = h > 0 ? (reach2 - d2) * floor(min(h, 256.0) * _JoltShape.x / 256.0) / reach2 / exp2(_Jolt.z) : 0;
                    positionWS.xz += push > 0 && dot(away, away) > 0 ? normalize(away) * (push / 256.0) : float2(0, 0);
                }

                // The face's sort bias (vertex alpha SortBiasZero + bias, ModelImporter): the 1.5 paints faces by 1/16-cell
                // depth buckets with no depth test between them, the bias moving a face that many buckets nearer, so a roof
                // with a larger bias covers the wall tips and slits behind it. Here the vertex slides that far along its ray to
                // the eye: same pixel, nearer depth, still tested per pixel.
                float3 bent = BendVertex(positionWS);
                float alpha8 = round(input.colour.a * 255);
                float bias = alpha8 >= 128 && alpha8 < 255 ? alpha8 - SortBiasZero : 0; // 255: a mesh made before the bias rode here
                if (bias != 0)
                {
                    // Along the ray, by the share that moves its depth on the view axis (the 1.5's buckets) by bias buckets.
                    float3 toEye = _WorldSpaceCameraPos - bent;
                    float viewDepth = max(dot(toEye, UNITY_MATRIX_V[2].xyz), 1e-4);
                    bent += toEye * clamp(bias * SortBucketCells / viewDepth, -0.9, 0.9);
                }

                output.positionCS = TransformWorldToHClip(bent);
                output.uv = input.uv;
                output.keyed = input.colour.r;
                output.blended = input.colour.g;
                output.ghost = input.colour.a < 0.5 ? 1 : 0; // a ghost face has alpha 0, the rest SortBiasZero ± bias
                output.staged = StageVisible(input.stage.x, _Stage);
                output.frameUv = FrameUv(input.stage.y);
                if (input.colour.b > 0.5)
                {
                    // Frame f sits f % 8 tiles right and f / 8 rows down of frame 0 (the atlas's v runs upwards).
                    // A fire scenery starts at its own phase (plan F6.9); the buildings' phase is 0.
                    float frame = floor(_ModelFlameFrame) + floor(_FlamePhase);
                    frame = FogMoverCoverage(TransformObjectToWorld(float3(0, 0, 0)).xz) < 0.5 ? floor(_FlamePhase) : frame; // F13.12: a remembered flame is still
                    frame = _ModelFlameFrames > 0 ? fmod(frame, _ModelFlameFrames) : frame;
                    float column = fmod(frame, FlameColumns);
                    float row = floor(frame / FlameColumns);
                    output.uv += float2(column * FlameTexels * _MainTex_TexelSize.x, -row * FlameTexels * _MainTex_TexelSize.y);
                }

                float coverage = 1;
                // A batch of many things (the flying faces, drawn at the world's origin) fades each vertex by its own place.
                float3 origin = _CoverageAtVertex > 0.5 ? positionWS : TransformObjectToWorld(float3(0, 0, 0));
                if (_RimCells > 0 && _ViewRadius > 0)
                {
                    float distance = length(origin.xz - _PlanetFocus.xz);
                    coverage = saturate((_ViewRadius - distance) / _RimCells);
                }

                coverage *= _FogMover > 0.5 ? FogMoverCoverage(origin.xz) : FogObjectCoverage(origin.xz); // F13.12: nothing stands in the clouds

                output.coverage = coverage;
                output.lost = DistanceLevelsLost(positionWS, _DistanceShade.x);
                output.positionWS = positionWS;
                output.fogClear = _FlamePass > 0.5 ? FogClearTo(bent) : 1; // F13.12: they draw after the fog's pass
                return output;
            }

            // The face's colour at its light: object light from the flat normal (turned to the camera), less depth's levels.
            half3 Lit(half3 texel, Varyings input)
            {
                float3 normal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                float3 toEye = _WorldSpaceCameraPos - input.positionWS;
                normal = dot(normal, toEye) < 0 ? -normal : normal;
                return LightColour(texel, DistanceLose(FaceLightLevel(normal), input.lost));
            }

            // A blended face (flames, ghosts: modes 0x20, 0x13-0x16) is not lit at all: the original mixes it through the
            // world's al / ghost table, which knows no light level, and the 1.5 draws it from the same decoded texels with a
            // white vertex colour. So neither the object light nor the depth darkening touches it: far fires keep their colour
            // (taking depth levels off neutral 32 turned distant fires dark maroon).
            half3 Unlit(half3 texel)
            {
                return texel;
            }

            float Bayer4(float2 pixel)
            {
                static const float pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                uint2 p = (uint2)pixel & 3u;
                return (pattern[p.y * 4 + p.x] + 0.5) / 16.0;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.uv);
                colour.rgb = TribeRecolour(colour.rgb, SAMPLE_TEXTURE2D(_MaskTex, sampler_point_clamp, input.uv).r, _Tribe);
                clip(input.staged - 0.5);
                bool building = _Stage > -0.5 && _Stage < 3.5;
                clip(front || building || _CullBack < 0.5 ? 1 : -1);
                if (input.staged > 1.5)
                {
                    // The wooden frame of a face being built: the face whole, textured with the wooden mesh, its texel 0 cut
                    // (the original draws it keyed; Krampus's 1.5 capture of 2026-11-29 shows the lattice, not edges).
                    half4 wood = SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, input.frameUv);
                    wood.rgb = TribeRecolour(wood.rgb, SAMPLE_TEXTURE2D(_MaskTex, sampler_point_clamp, input.frameUv).r, _Tribe);
                    clip(_FlamePass > 0.5 ? -1 : 1);
                    clip(wood.a - 0.5);
                    clip(input.coverage - Bayer4(input.positionCS.xy));
                    return half4(GreyOut(Lit(wood.rgb, input), input.positionWS.xz), 1);
                }

                clip(input.coverage - Bayer4(input.positionCS.xy));
                if (_FlamePass > 0.5)
                {
                    clip(input.blended - 0.5);
                    if (input.ghost > 0.5)
                    {
                        // Ghost faces: the world's ghost table mixes about a third of the face over the screen.
                        clip(colour.a - 0.5 * step(0.5, input.keyed));
                        return half4(GreyOut(Unlit(colour.rgb), input.positionWS.xz), _GhostAlpha * input.fogClear);
                    }

                    clip(colour.a - (0.5 / 255.0));
                    return half4(GreyOut(Unlit(colour.rgb), input.positionWS.xz), colour.a * input.fogClear);
                }

                clip(0.5 - input.blended);
                clip(colour.a - 0.5 * step(0.5, input.keyed));
                return half4(GreyOut(Lit(colour.rgb, input), input.positionWS.xz), 1);
            }
            ENDHLSL
        }
    }
}
