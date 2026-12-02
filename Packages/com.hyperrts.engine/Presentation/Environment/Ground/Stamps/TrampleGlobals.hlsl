// The trample map globals TrampleSurfaces publishes. Channel layout: docs/presentation/environment.md, Trample maps.
#ifndef HYPERRTS_TRAMPLE_GLOBALS_INCLUDED
#define HYPERRTS_TRAMPLE_GLOBALS_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/WorldRect.hlsl"

// The tracks alpha is the ground's level: HYPERRTS_GROUND_LEVEL_BIAS is untouched ground, above it the ground sank
// and below it a rim lifted it, HYPERRTS_GROUND_RANGE metres across 0 to 1. Match TrampleStamps.GroundLevelBias
// and GroundRange.
#define HYPERRTS_GROUND_RANGE 10.0
#define HYPERRTS_GROUND_LEVEL_BIAS (40.0 / 255.0)

// How level a building's footprint makes the ground: 1 inside the half extents, easing to 0 over the skirt.
float LevelSkirtWeight(float2 local, float2 halfExtent, float skirt)
{
    float gap = length(max(abs(local) - halfExtent, 0.0));
    return smoothstep(0.0, 1.0, 1.0 - gap / skirt);
}

// The rut ramp the brush stamps rises by RUT_RAMP across the rut; the ground reads it as rut from RUT_EDGE and fully
// dark from RUT_FULL, so the edge sits at 1 - RUT_EDGE / RUT_RAMP of the half width.
#define RUT_RAMP 1.5
#define RUT_EDGE 0.1
#define RUT_FULL 0.4

// A lone pass stores its depth times RUT_LONE_SHARE, leaving room for repeat passes; R saturates at the same ceiling
// for every vehicle. Readers divide by it. Match TrampleStamps.RutLoneShare.
#define RUT_LONE_SHARE 0.4

TEXTURE2D(_HyperRTSTrample);
TEXTURE2D(_HyperRTSTracks);
TEXTURE2D(_HyperRTSWake);
TEXTURE2D(_HyperRTSStains);   // R rubble, G ash, B fuel, A wet mud
float4 _HyperRTSTrampleRect; // x min, z min, 1 / width, 1 / depth; zero = no maps
float4 _HyperRTSTracksTexel;     // texels in x and z, metres per texel in x and z

// Metres the ground sank for a tracks alpha; negative on a rim.
float GroundSunk(float alpha)
{
    return (alpha - HYPERRTS_GROUND_LEVEL_BIAS) * HYPERRTS_GROUND_RANGE;
}

bool HasTrampleMaps()
{
    return _HyperRTSTrampleRect.z > 0.0;
}

// UV on the trample maps; outside 0 to 1 is off them.
float2 TrampleUV(float2 positionXZ)
{
    return RectUV(_HyperRTSTrampleRect, positionXZ);
}

bool OnTrampleMaps(float2 uv)
{
    return HasTrampleMaps() && all(uv == saturate(uv));
}

#endif
