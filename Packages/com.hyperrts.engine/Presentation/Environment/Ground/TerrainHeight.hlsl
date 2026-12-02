/** Terrain height from its heightmap. Include after sampler_LinearClamp is declared. */
#ifndef HYPERRTS_TERRAIN_HEIGHT_INCLUDED
#define HYPERRTS_TERRAIN_HEIGHT_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/WorldRect.hlsl"

Texture2D<float> _Height;
/** Terrain rect: x min, z min, 1 / size x, 1 / size z. */
float4 _HeightArea;
/** Terrain base height, metres per unit sample, heightmap texels across. */
float4 _HeightScale;

/** World height of the terrain at xz. */
float GroundHeight(float2 xz)
{
    return SampleHeightmap(_Height, sampler_LinearClamp, _HeightArea, _HeightScale, xz);
}

#endif
