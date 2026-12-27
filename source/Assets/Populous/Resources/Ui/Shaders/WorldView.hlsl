// The World View's projection (GlobeProjection.cs mirrors it): a map offset d (cells) from the globe centre lies at θ =
// 2·atan(|d| / C) from the front; screen pixels from the viewport centre, z towards the viewer. The pieces draw with the 3D
// view's camera but place themselves in clip space (pixels), at depths just behind the near plane, so the globe covers the
// scene. Globals set by GlobeRenderer every frame.
#ifndef POPULOUS_WORLD_VIEW_INCLUDED
#define POPULOUS_WORLD_VIEW_INCLUDED

#include "Assets/Populous/Game/Presentation/Shaders/FogOfWar.hlsl"

TEXTURE2D(_WVHeights);
SAMPLER(sampler_WVHeights);

float4 _WVCentre;        // xy: the cell at the front; z: map side; w: C (cells)
float4 _WVGlobe;         // x: radius px; y: bend 0 flat … 1 sphere; z: flat px per cell; w: drawn disc, cells from the centre
float4 _WVViewport;      // xy: viewport px; z: relief (share of the radius per height unit); w: lit (1) or classic (0)
float4 _WVFade;          // x: globe; y: space; z: effects; w: time, seconds
float4 _WVSun;           // xyz: towards the sun (view space); w: marker scale
float4 _WVStage;         // x: 1 = the 3D view shows under space (space only outside the globe outline); y: map look 0 … 1; z: outline px; w: soft edge px

float2 WVWrap(float2 v)
{
    float side = _WVCentre.z;
    return v - floor(v / side + 0.5) * side;
}

// The height at cell as the 3D map draws it: land under the black fog is flat (F13.12).
float WVHeight(float2 cell)
{
    float2 uv = (cell + 0.5) / _WVCentre.z;
    return FogSunkHeight(SAMPLE_TEXTURE2D_LOD(_WVHeights, sampler_WVHeights, uv, 0).r, cell);
}

// The unit sphere direction of offset d (cells).
float3 WVSphere(float2 offset)
{
    float d = length(offset);
    float theta = 2.0 * atan(d / _WVCentre.w);
    float2 dir = d > 1e-5 ? offset / d : float2(0, 0);
    return float3(dir * sin(theta), cos(theta));
}

// Pixels from the viewport centre (z towards the viewer) of offset d at height h, bent by _WVGlobe.y.
float3 WVPlace(float2 offset, float height)
{
    float radius = _WVGlobe.x;
    float3 sphere = WVSphere(offset);
    // With the black fog all round it is flat, so explored land at the rim must not stick out of the sphere.
    float relief = _FogOn > 0.5 ? smoothstep(0.0, 0.5, sphere.z) : 1.0;
    sphere *= radius * (1.0 + height * relief * _WVViewport.z);
    float3 flat = float3(offset * _WVGlobe.z, radius);
    return lerp(flat, sphere, _WVGlobe.y);
}

// Clip position of pixel point p; bias moves it towards the viewer.
float4 WVClip(float3 p, float bias)
{
    float2 xy = p.xy / (0.5 * _WVViewport.xy);
    xy.y *= _ProjectionParams.x;
    float n = 0.0004 + (1.5 - p.z / max(_WVGlobe.x, 1.0)) * 0.0002 - bias;
    n = clamp(n, 1e-6, 0.01);
#if UNITY_REVERSED_Z
    float z = 1.0 - n;
#else
    float z = UNITY_NEAR_CLIP_VALUE + n * (1.0 - UNITY_NEAR_CLIP_VALUE);
#endif
    return float4(xy, z, 1.0);
}

// Clip position of space's pixel point p: behind the 3D view while it shows through (_WVStage.x), else over it.
float4 WVSpaceClip(float3 p, float bias)
{
    float4 c = WVClip(p, bias);
    if (_WVStage.x > 0.5)
    {
#if UNITY_REVERSED_Z
        c.z = 1e-6;
#else
        c.z = 1.0 - 1e-6;
#endif
    }

    return c;
}

#endif
