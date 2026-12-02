// The map's top-down ground colour (GroundColor.cs); the rect is zero where a map has none. Rect: x min, z min,
// 1 / width, 1 / depth.
#ifndef HYPERRTS_GROUND_COLOR_INCLUDED
#define HYPERRTS_GROUND_COLOR_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

TEXTURE2D(_HyperRTSGroundColor);
SAMPLER(sampler_HyperRTSGroundColor);
float4 _HyperRTSGroundRect;

#endif
