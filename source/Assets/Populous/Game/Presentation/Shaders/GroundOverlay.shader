// A translucent surface draped on the terrain (plan F6.4): the selection box's floor. The mesh is the terrain's own
// triangles under the box (GroundOverlayCells), cut here to the box's rectangle (_BoxOrigin, _BoxAxes); the vertices are bent with the planet like the land (BendVertex), drawn after the terrain with a depth bias
// so slopes do not hide it, and blended in one colour (_Colour), or with _Tiled the world's box tile from the model atlas
// once per cell, decoded like the plan highlights (the 1.5's look). With _CellLines on (a box longer than two cells on
// both sides, as the original, F6.7) the map's cell edges inside it are drawn in _LineColour, one pixel wide. The view
// disc's rim fades it like the terrain.
Shader "Populous/GroundOverlay"
{
    Properties
    {
        _Colour ("Colour", Color) = (1, 1, 1, 0.35)
        _LineColour ("Cell line colour", Color) = (1, 1, 1, 0.6)
        _CellLines ("Cell lines", Float) = 0
        _MainTex ("World model atlas (tiled floor)", 2D) = "white" {}
        _TileRect ("Tile uv rect (left, bottom, width, height)", Vector) = (0, 0, 1, 1)
        _Tiled ("Tiled floor", Float) = 0
        _BoxOrigin ("Box corner (cells, xy)", Vector) = (0, 0, 0, 0)
        _BoxAxes ("Box sides (cells: right xy, forward zw)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -2
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PlanetCurvature.hlsl"
            #include "FogOfWar.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_linear_clamp);

            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half4 _LineColour;
                float _CellLines;
                float4 _MainTex_ST;
                float4 _TileRect;
                float _Tiled;
                float4 _BoxOrigin;
                float4 _BoxAxes;
            CBUFFER_END

            // Set by TerrainView for the whole frame.
            float _ViewRadius;
            float _RimCells;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float coverage : TEXCOORD0;
                float2 cells : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(BendVertex(positionWS));
                float coverage = 1;
                if (_RimCells > 0 && _ViewRadius > 0)
                {
                    float distance = length(positionWS.xz - _PlanetFocus.xz);
                    coverage = saturate((_ViewRadius - distance) / _RimCells);
                }

                output.coverage = coverage * FogGroundCoverage(positionWS.xz); // F13.12: not over the clouds
                output.cells = positionWS.xz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Only inside the box: the mesh covers whole cells.
                float2 offset = input.cells - _BoxOrigin.xy;
                float rightLength = dot(_BoxAxes.xy, _BoxAxes.xy);
                float forwardLength = dot(_BoxAxes.zw, _BoxAxes.zw);
                if (rightLength <= 0 || forwardLength <= 0)
                {
                    discard;
                }

                float2 uv = float2(dot(offset, _BoxAxes.xy) / rightLength, dot(offset, _BoxAxes.zw) / forwardLength);
                clip(min(uv, 1 - uv));

                half4 colour = _Colour;
                if (_Tiled > 0.5)
                {
                    // The 1.5's box floor: the world's box tile once per cell, al tint at alpha (index & 15) · 17, filtered
                    // and alpha-blended like the plan highlights (alpha^1.4: its gamma-space blend in our linear pipeline).
                    half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, _TileRect.xy + (frac(input.cells) * _TileRect.zw));
                    colour = half4(texel.rgb, pow(texel.a, 1.4));
                }

                if (_CellLines > 0.5)
                {
                    // Distance to the nearest cell edge in pixels: under one pixel, the line.
                    float2 edge = abs(frac(input.cells - 0.5) - 0.5) / max(fwidth(input.cells), 1e-5);
                    half onLine = 1 - saturate(min(edge.x, edge.y)); // not "line": an HLSL keyword
                    colour = lerp(colour, _LineColour, onLine);
                }

                return half4(colour.rgb, colour.a * input.coverage);
            }
            ENDHLSL
        }
    }
}
