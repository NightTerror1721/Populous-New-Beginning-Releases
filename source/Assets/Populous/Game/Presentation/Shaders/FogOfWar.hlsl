// Fog of war of Populous Reborn (almost black, truly volumetric, unexplored land flattened). The grey fog: land out of sight
// loses colour and light (GreyOut), what moves is drawn only in sight (FogMoverCoverage). FogOfWarView sets the globals every
// frame: _FogTex holds one RG8 texel a cell (bilinear, repeating; R = explored, G = shown, both fading), _FogOn = 1 while the
// black fog is drawn. Here, what every world shader needs: the terrain flattens unexplored points to the fog's floor
// (ApplyDeck, vertex) and blackens that ground (DarkenUnexplored); objects multiply their coverage by their cell's R
// (FogObjectCoverage). The fog itself is a screen pass after the opaque world (FogVolume.shader, FogVolumePass): a ray march
// through a body of animated 3D noise that fills the unexplored land.
#ifndef POPULOUS_FOG_OF_WAR_INCLUDED
#define POPULOUS_FOG_OF_WAR_INCLUDED

#include "PlanetCurvature.hlsl"

TEXTURE2D(_FogTex);
SAMPLER(sampler_FogTex);
float _FogOn;
float4 _FogGrey;    // the grey fog (F13.12 PR C): x = 1 while it is on, y = colour lost out of sight, z = what is left of the light there
float _FogMapSide;
float4 _FogDeck;    // x = the floor unexplored points sink or rise to (Unity units); y = the same, raw height units; z = billow size (cells); w = drift (cells / s)
float4 _FogVolume;  // x = top of the fog (Unity units), y = density (per cell of path), z = longest march (cells), w = steps
float4 _FogVolume2; // x = what is left of the colour of the ground under the fog (0 = black); y = highest rise of the top over a slope;
                    // z = layer over the slopes (Unity units); w = 1 while the fog's body is drawn (0: only the black land)
float4 _FogEdge;    // x = noise on the edge (cells), y = width of the edge's blend (share of a cell)
float4 _FogCloudDark;
float4 _FogCloudLight;
float4 _FogDrift;   // xy = the fog's drift, cells, each wrapped to the map; z = its slow churn (noise units)

float FogHash(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

// Value noise (0 … 1) with a lattice of `period` steps across the map, so it repeats with the map's copies.
float FogValueNoise(float2 q, float period)
{
    float2 i = floor(q);
    float2 f = q - i;
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 i0 = i - period * floor(i / period);
    float2 i1 = (i0 + 1.0) - period * floor((i0 + 1.0) / period);
    float a = FogHash(i0);
    float b = FogHash(float2(i1.x, i0.y));
    float c = FogHash(float2(i0.x, i1.y));
    float d = FogHash(i1);
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Two octaves of drifting noise at the flat position xz (cells) with blobs of about `size` cells, 0 … 1; tiles with the map.
float FogCloudNoise(float2 xz, float seed, float size)
{
    float side = max(_FogMapSide, 1.0);
    float period = max(1.0, round(side / max(size, 0.25)));
    float2 q = (xz + _FogDrift.xy) / side * period + seed;
    float n = FogValueNoise(q, period) * 0.65;
    n += FogValueNoise(q * 2.0 + 17.0, period * 2.0) * 0.35;
    return n;
}

// The fog texture at the flat position xz (bilinear between cell centres): (explored, shown); (1, 1) without fog.
float2 FogAt(float2 xz)
{
    return _FogOn > 0.5 || _FogGrey.x > 0.5 ? SAMPLE_TEXTURE2D_LOD(_FogTex, sampler_FogTex, xz / _FogMapSide, 0).rg : float2(1, 1);
}

// 1 when grid point xz keeps its height: at a point the bilinear sample is the mean of its four cells, so any explored one
// (≥ 0.25) holds the point where it is (that cell's land is drawn true); 0 on the fog's floor. FogMask.PointExplored is the twin.
float FogPointExplored(float2 xz)
{
    return saturate(FogAt(xz).r * 4.0);
}

// The ground texture (FogOfWarView): R = the drawn land under the fog (Unity units), G = how much of its height grid point
// xz keeps (FogMask.PointLift: 1 explored, down over four cells into the fog), both from the same frame's mask.
TEXTURE2D(_FogGround);
SAMPLER(sampler_FogGround);

float2 FogGroundAt(float2 xz)
{
    return SAMPLE_TEXTURE2D_LOD(_FogGround, sampler_FogGround, (xz + 0.5) / max(_FogMapSide, 1.0), 0).rg;
}

// Vertex stage of the terrain: unexplored points sink to the fog's floor, so the relief cannot be read through the fog.
void ApplyDeck(inout float3 positionWS)
{
    if (_FogOn > 0.5)
    {
        positionWS.y = lerp(_FogDeck.x, positionWS.y, FogGroundAt(positionWS.xz).y);
    }
}

// The colour of something standing or lying at xz, out of the viewer's sight: drained and dimmed.
half3 GreyOut(half3 colour, float2 xz)
{
    if (_FogGrey.x < 0.5)
    {
        return colour;
    }

    half away = 1.0 - smoothstep(0.1, 0.9, FogAt(xz).g);
    half grey = dot(colour, half3(0.2126, 0.7152, 0.0722));
    return lerp(colour, lerp(colour, grey.xxx, _FogGrey.y) * _FogGrey.z, away);
}

// How much of the land at xz is explored (0 … 1), the edge moved by the noise and blended over _FogEdge.y.
float FogLandShare(float2 xz)
{
    if (_FogOn < 0.5)
    {
        return 1;
    }

    float2 jitter = float2(FogCloudNoise(xz, 7.3, _FogDeck.z / 3.0), FogCloudNoise(xz, 11.9, _FogDeck.z / 3.0)) * 2.0 - 1.0;
    float explored = FogAt(xz + jitter * _FogEdge.x).r;
    float w = max(_FogEdge.y, 0.005);
    return smoothstep(0.5 - w, 0.5 + w, explored);
}

// The ground under the fog takes the fog's dark tone (_FogVolume2.x = what is left of its own colour), so where the fog is thin
// (the walls down to the floor at its edge) it reads as fog, not as a black hole.
half3 DarkenUnexplored(half3 colour, float2 xz)
{
    if (_FogOn < 0.5)
    {
        return colour;
    }

    float share = FogLandShare(xz);
    return lerp(lerp(_FogCloudDark.rgb, colour, _FogVolume2.x), colour, share);
}

// The fog's body, shared by the screen pass (FogVolume.shader) and the globe (FogColumn), so both show the same billows.
TEXTURE3D(_FogNoise3D); // the tiling noise cube, a global set by FogVolumePass
SAMPLER(sampler_FogNoise3D);

// The noise cube at flat point f (cells; y Unity units): one cube spans _FogDeck.z × 4 cells across and as much up,
// scaled so a whole number of cubes covers the map (the fog repeats with the map's copies).
float FogBillow(float3 f, float scale)
{
    float side = max(_FogMapSide, 1.0);
    float cubes = max(1.0, round(side / max(_FogDeck.z * 4.0 * scale, 1.0)));
    float span = side / cubes;
    float3 p = float3(f.x + _FogDrift.x, f.y * 2.0 + _FogDrift.z, f.z + _FogDrift.y) / span;
    return SAMPLE_TEXTURE3D_LOD(_FogNoise3D, sampler_FogNoise3D, p, 0).r;
}

// Density per cell of path at flat point f, and the shade of the fog there (0 dark … 1 its light tone).
// The fog's floor rises with the drawn land under f (the slope down from the edge, the ground texture), so it lies on
// the slope as thick as on the floor; continuous in space (a texture, not the pixel's hit), so it has no seams.
float FogDensity(float3 f, out float shade)
{
    shade = 0;
    // Over raised land only a layer of _FogVolume2.z covers it, so the slope at the edge is not a wall hiding the land behind.
    float floorY = max(_FogDeck.x, FogGroundAt(f.xz).x);
    float top = max(_FogVolume.x, floorY + _FogVolume2.z);
    float h = (f.y - floorY) / max(top - floorY, 1e-3);
    // Nothing below the land either: a ray past the edge of the drawn land (the camera high up) must not fill the void.
    if (h > 1.0 || f.y < floorY - 0.3 || FogAt(f.xz).r >= 0.999)
    {
        return 0;
    }

    // The edge: the explored value moved by a coarse noise, so the fog's border wanders and curls.
    float2 wobble = float2(FogBillow(f + float3(13.1, 0, 0), 0.5), FogBillow(f + float3(0, 0, 29.7), 0.5)) * 2.0 - 1.0;
    float explored = FogAt(f.xz + wobble * _FogEdge.x).r;
    float unexplored = 1.0 - smoothstep(0.5 - _FogEdge.y, 0.5 + _FogEdge.y, explored);
    if (unexplored <= 0.001)
    {
        return 0;
    }

    float big = FogBillow(f, 1.0);
    float fine = FogBillow(f * 2.3 + 7.0, 0.45);
    float n = big * 0.65 + fine * 0.35;
    // Solid low down; higher up only the billows hold, so the top is torn and the gaps let the eye in a little.
    float coverage = saturate(1.3 - h * 1.4);
    float body = saturate((n - (1.0 - coverage)) * 8.0);
    // Near the edge the fog thins towards the explored side and rises a little less.
    body *= smoothstep(0.0, 0.5, unexplored - h * 0.2);
    if (body <= 0.001)
    {
        return 0;
    }

    // Light from above: a billow with less fog over it is lit, the folds under another are in its shadow, so the
    // body shows its relief even near black.
    float over = FogBillow(f + float3(0.0, 0.45, 0.0), 1.0) * 0.65 + fine * 0.35;
    shade = saturate(0.25 + h * 0.45 + (n - over) * 4.0 + (fine - 0.5) * 0.6);
    return body * _FogVolume.y;
}

// Flat maps (the globe): the fog at xz as the screen pass draws it seen from straight above, a march down the column at xz, so
// the swap between the 3D view and the globe does not show: its light, and in .a what of the ground passes.
half4 FogColumn(float2 xz)
{
    if (_FogOn < 0.5 || _FogVolume2.w < 0.5)
    {
        return half4(0, 0, 0, 1);
    }

    float floorY = max(_FogDeck.x, FogGroundAt(xz).x);
    float top = max(_FogVolume.x, floorY + _FogVolume2.z);
    const int steps = 12;
    float ds = (top - floorY) / steps;
    float transmit = 1;
    half3 light = 0;
    [loop]
    for (int i = 0; i < steps; i++)
    {
        float shade;
        float density = FogDensity(float3(xz.x, top - (i + 0.5) * ds, xz.y), shade);
        float a = 1.0 - exp(-density * ds);
        light += transmit * a * lerp(_FogCloudDark.rgb, _FogCloudLight.rgb, shade);
        transmit *= 1.0 - a;
    }

    return half4(light, transmit);
}

// The land's height at xz as drawn, from its own (raw height units): sunk to the floor where it is not explored (ApplyDeck's
// twin for the globe).
float FogSunkHeight(float height, float2 xz)
{
    return _FogOn > 0.5 ? lerp(_FogDeck.y, height, FogGroundAt(xz).y) : height;
}

// Coverage of ground drawn at xz (an overlay laid on the land): the bilinear explored value, 1 without fog.
float FogGroundCoverage(float2 xz)
{
    return _FogOn > 0.5 ? saturate((FogAt(xz).r - 0.25) * 2.0) : 1;
}

// Coverage of an object standing at xz: its cell's explored value (fading), 1 without fog.
float FogObjectCoverage(float2 xz)
{
    if (_FogOn < 0.5)
    {
        return 1;
    }

    int side = max((int)_FogMapSide, 1);
    int2 cell = (int2)floor(xz);
    cell = cell - side * (int2)floor((float2)cell / side);
    return LOAD_TEXTURE2D_LOD(_FogTex, cell, 0).r;
}

// Coverage of what moves or happens at xz (people, vehicles, effects): its cell's shown value, 1 without fog. Without the grey
// fog shown is explored.
float FogMoverCoverage(float2 xz)
{
    if (_FogOn < 0.5 && _FogGrey.x < 0.5)
    {
        return 1;
    }

    int side = max((int)_FogMapSide, 1);
    int2 cell = (int2)floor(xz);
    cell = cell - side * (int2)floor((float2)cell / side);
    return LOAD_TEXTURE2D_LOD(_FogTex, cell, 0).g;
}

// The flat point under drawn point p: the inverse of BendVertex (the bend only moves along the camera's up).
float3 FogUnbend(float3 p)
{
    if (_PlanetRadius <= 0)
    {
        return p;
    }

    float3 fromPivot = p - float3(_PlanetFocus.x, 0, _PlanetFocus.z);
    float x = dot(fromPivot, UNITY_MATRIX_V[0].xyz);
    float z = dot(fromPivot, UNITY_MATRIX_V[2].xyz);
    return p + UNITY_MATRIX_V[1].xyz * ((x * x + z * z) / (2 * _PlanetRadius));
}

// The fog along the ray from the eye (drawn space) up to `reach` cells: its light, and in .a what of the scene behind passes.
half4 FogRay(float3 eye, float3 dir, float reach, int steps, float jitter)
{
    // Start where the ray can first be inside the fog (its top, or up to _FogVolume2.y higher over the edge's slopes): the
    // bend only lowers what is drawn, so the drawn height reaching the top is never later than the flat one.
    float top = _FogVolume.x + _FogVolume2.y;
    float start = 0;
    if (eye.y > top)
    {
        if (dir.y >= -1e-4)
        {
            return half4(0, 0, 0, 1);
        }

        start = (eye.y - top) / -dir.y;
    }

    // At most _FogVolume.z cells of path from where the ray enters the fog (however far the camera is), up to the drawn point.
    float far = min(start + _FogVolume.z, reach);
    if (start >= far)
    {
        return half4(0, 0, 0, 1);
    }

    float ds = (far - start) / steps;
    float transmit = 1;
    half3 light = 0;
    [loop]
    for (int i = 0; i < steps; i++)
    {
        float3 f = FogUnbend(eye + dir * (start + (i + jitter) * ds));
        float shade;
        float density = FogDensity(f, shade);
        if (density <= 0)
        {
            continue;
        }

        float a = 1.0 - exp(-density * ds);
        light += transmit * a * lerp(_FogCloudDark.rgb, _FogCloudLight.rgb, shade);
        transmit *= 1.0 - a;
        if (transmit < 0.005)
        {
            transmit = 0;
            break;
        }
    }

    return half4(light, transmit);
}

// What the black fog lets through between the eye and drawn point p. For what is drawn after the fog's pass (flames, effects),
// a vertex at a time.
float FogClearTo(float3 p)
{
    if (_FogOn < 0.5 || _FogVolume2.w < 0.5)
    {
        return 1;
    }

    float3 ray = p - _WorldSpaceCameraPos;
    float reach = length(ray);
    return FogRay(_WorldSpaceCameraPos, ray / max(reach, 1e-4), reach, 24, 0.5).a;
}

#endif
