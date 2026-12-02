/** The trample, tracks, wake and stain map globals. Channel layouts are noted on each. */
#ifndef HYPERRTS_TRAMPLE_GLOBALS_INCLUDED
#define HYPERRTS_TRAMPLE_GLOBALS_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/WorldRect.hlsl"

/** Metres the tracks alpha spans across 0 to 1. Mirrors TrampleStamps.GroundRange. */
#define HYPERRTS_GROUND_RANGE 10.0
/**
 * The tracks alpha of untouched ground: above it the ground sank and below it a rim lifted it. Mirrors
 * TrampleStamps.GroundLevelBias.
 */
#define HYPERRTS_GROUND_LEVEL_BIAS (40.0 / 255.0)

/** How level a building's footprint makes the ground: 1 inside the half extents, easing to 0 over the skirt. */
float LevelSkirtWeight(float2 local, float2 halfExtent, float skirt)
{
    float gap = length(max(abs(local) - halfExtent, 0.0));
    return smoothstep(0.0, 1.0, 1.0 - gap / skirt);
}

/** How steeply the stamped rut ramp rises across the rut. */
#define RUT_RAMP 1.5
/** Ramp height from which the ground reads rut, so the edge sits at 1 - RUT_EDGE / RUT_RAMP of the half width. */
#define RUT_EDGE 0.1
/** Ramp height from which the rut is fully dark. */
#define RUT_FULL 0.4

/**
 * A lone pass stores its depth times this, leaving room for repeat passes; R saturates at the same ceiling for every
 * vehicle. Readers divide by it. Mirrors TrampleStamps.RutLoneShare.
 */
#define RUT_LONE_SHARE 0.4

/** Plant trampling: RG heading in world xz packed 0 to 1, B flatten, A crop damage. */
TEXTURE2D(_HyperRTSTrample);
/** Ground wear: R rut ramp, G churned soil, B scorch, A ground level. */
TEXTURE2D(_HyperRTSTracks);
/** Boat wake in R. */
TEXTURE2D(_HyperRTSWake);
/** R rubble, G ash, B fuel, A wet mud. */
TEXTURE2D(_HyperRTSStains);
/** World rect of the maps: x min, z min, 1 / width, 1 / depth; zero when there are none. */
float4 _HyperRTSTrampleRect;
/** Tracks map size: texels in x and z, then metres per texel in x and z. */
float4 _HyperRTSTracksTexel;

/** Metres the ground sank for a tracks alpha; negative on a rim. */
float GroundSunk(float alpha)
{
    return (alpha - HYPERRTS_GROUND_LEVEL_BIAS) * HYPERRTS_GROUND_RANGE;
}

/** Whether the maps exist. */
bool HasTrampleMaps()
{
    return _HyperRTSTrampleRect.z > 0.0;
}

/** UV on the trample maps; outside 0 to 1 is off them. */
float2 TrampleUV(float2 positionXZ)
{
    return RectUV(_HyperRTSTrampleRect, positionXZ);
}

/** Whether uv lies on the maps. */
bool OnTrampleMaps(float2 uv)
{
    return HasTrampleMaps() && all(uv == saturate(uv));
}

#endif
