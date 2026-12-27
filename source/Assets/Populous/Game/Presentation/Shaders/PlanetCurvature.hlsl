// Planet curvature of Populous Reborn. The map is flat; every world-space shader bends its vertices here so the planet looks
// round. The original's rule: take the vertex relative to the pivot (the camera focus at sea level), measure it along the
// camera's right and forward axes, and lower it along the camera's up axis by d² / (2R). PlanetCurvature.cs is the CPU twin;
// TerrainView sets the globals every frame.
#ifndef POPULOUS_PLANET_CURVATURE_INCLUDED
#define POPULOUS_PLANET_CURVATURE_INCLUDED

// Focus in cells (x, z in .xz; .y = 0, the sea level), set by TerrainView (F3.8).
float4 _PlanetFocus;
// Radius of curvature in cells for the current map; 0 = flat.
float _PlanetRadius;

float3 BendVertex(float3 positionWS)
{
    if (_PlanetRadius <= 0)
    {
        return positionWS;
    }

    float3 fromPivot = positionWS - float3(_PlanetFocus.x, 0, _PlanetFocus.z);
    float3 right = UNITY_MATRIX_V[0].xyz;
    float3 up = UNITY_MATRIX_V[1].xyz;
    float3 forward = UNITY_MATRIX_V[2].xyz;
    float x = dot(fromPivot, right);
    float z = dot(fromPivot, forward);
    float drop = (x * x + z * z) / (2 * _PlanetRadius);
    return positionWS - up * drop;
}

// Camera depth of a flat world position from the pivot, in cells: negative nearer the camera, positive beyond the pivot (the
// original's camera-space z from the pivot, 256 units a cell).
float PivotDepth(float3 positionWS)
{
    // UNITY_MATRIX_V's third row points back at the camera.
    return -dot(positionWS - float3(_PlanetFocus.x, 0, _PlanetFocus.z), UNITY_MATRIX_V[2].xyz);
}

#endif
