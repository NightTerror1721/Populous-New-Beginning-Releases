// Model face light, distance darkening and sea highlights of Populous Reborn, shared by the terrain and the models.
// DistanceShade.cs sets the globals and holds the same rules on the CPU.
#ifndef POPULOUS_DISTANCE_SHADE_INCLUDED
#define POPULOUS_DISTANCE_SHADE_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "PlanetCurvature.hlsl"

// x = the models' start depth (cells), y = cells per level (0 = off), z = darkest level.
float4 _DistanceShade;
// x = 1 when the land darkens too, y = its start depth (cells).
float4 _DistanceShadeTerrain;
// x = a face's ambient light, y = its sun intensity (0, 0: every face neutral).
float4 _FaceLight;
// xyz = unit direction towards the sun.
float4 _FaceSun;
// x = depth where the sea's crests start to brighten (cells), y = gain per cell² (0 = off).
float4 _SeaHighlight;

static const float ShadeNeutralLevel = 32;

// Light levels lost at this flat world position past start (whole levels, like the original's).
float DistanceLevelsLost(float3 positionWS, float start)
{
    if (_DistanceShade.y <= 0)
    {
        return 0;
    }

    return max(0, floor((PivotDepth(positionWS) - start) / _DistanceShade.y));
}

// Light level L after losing lost levels.
float DistanceLose(float L, float lost)
{
    return lost > 0 ? max(_DistanceShade.z, L - lost) : L;
}

// The land's light level L at this position (unchanged when the land does not darken).
float TerrainShadeLevel(float L, float3 positionWS)
{
    return _DistanceShadeTerrain.x > 0.5 ? DistanceLose(L, DistanceLevelsLost(positionWS, _DistanceShadeTerrain.y)) : L;
}

// A model face's light level from its world normal (the original's object light table).
float FaceLightLevel(float3 normalWS)
{
    float ambient = _FaceLight.x > 0 ? _FaceLight.x : ShadeNeutralLevel;
    return ambient + _FaceLight.y * max(0, dot(normalWS, _FaceSun.xyz));
}

// The colour of light level L (the 1.5's renderer): below neutral texture × 8L/256, from neutral texture + white. The 1.5
// does it on gamma-encoded values (D3D9, no sRGB), so a linear project converts the texel to sRGB and back around it.
static const float ShadeDarkStep = 8.0;    // DistanceShade.DarkStep
static const float ShadeBrightStep = 5.0;  // DistanceShade.BrightStep
static const float ShadeColourRange = 256.0;

half3 LightColour(half3 texel, float L)
{
#if !defined(UNITY_COLORSPACE_GAMMA)
    texel = LinearToSRGB(texel);
#endif
    half3 lit = L < ShadeNeutralLevel
        ? texel * (ShadeDarkStep * L / ShadeColourRange)
        : saturate(texel + min((L - ShadeNeutralLevel) * ShadeBrightStep, ShadeColourRange) / ShadeColourRange);
#if !defined(UNITY_COLORSPACE_GAMMA)
    lit = SRGBToLinear(lit);
#endif
    return lit;
}

// A sea crest (L above neutral) past the start has its brightening scaled by gain · d²: faint near, bright far.
float SeaCrestLevel(float L, float3 positionWS)
{
    float d = PivotDepth(positionWS) - _SeaHighlight.x;
    if (_SeaHighlight.y <= 0 || L <= ShadeNeutralLevel || d <= 0)
    {
        return L;
    }

    return clamp((L - ShadeNeutralLevel) * d * d * _SeaHighlight.y + ShadeNeutralLevel, 0, 63);
}

#endif
