/** Plants burnt away where ash lies in the stain map. Declare sampler_LinearClamp before including. */
#ifndef HYPERRTS_BURNT_PLANTS_INCLUDED
#define HYPERRTS_BURNT_PLANTS_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/TrampleGlobals.hlsl"

/** Ash at which every plant is gone; a crater's lighter ash only thins them. */
#define ASH_CLEARS 0.7

/** Share of plants burnt away at a world point, 0 to 1 and none off the maps; compare it against a per-plant random. */
float BurntShare(float2 positionXZ)
{
    float2 uv = TrampleUV(positionXZ);
    bool onMaps = OnTrampleMaps(uv);
    float ash = SAMPLE_TEXTURE2D_LOD(_HyperRTSStains, sampler_LinearClamp, saturate(uv), 0).g;
    return onMaps ? saturate(ash / ASH_CLEARS) : 0.0;
}

#endif
