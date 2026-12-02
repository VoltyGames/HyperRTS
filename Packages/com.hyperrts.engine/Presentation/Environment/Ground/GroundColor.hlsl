/** The map's top-down ground colour. */
#ifndef HYPERRTS_GROUND_COLOR_INCLUDED
#define HYPERRTS_GROUND_COLOR_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

TEXTURE2D(_HyperRTSGroundColor);
SAMPLER(sampler_HyperRTSGroundColor);
/** World rect of the colour map: x min, z min, 1 / width, 1 / depth; zero where a map has none. */
float4 _HyperRTSGroundRect;

#endif
