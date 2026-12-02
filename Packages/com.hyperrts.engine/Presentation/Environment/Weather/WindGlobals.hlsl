/** Wind globals, set each frame by the scene's Wind. */
#ifndef HYPERRTS_WIND_GLOBALS_INCLUDED
#define HYPERRTS_WIND_GLOBALS_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

/** Unit downwind direction in xz. */
float4 _HyperRTSWindDirection;
/** The wind zone's main strength. */
float _HyperRTSWindStrength;
/** x gust amount, y turbulence, z gust map tiles per metre. */
float4 _HyperRTSWindGust;
/** Gust map scroll in tiles: xy this frame, zw last frame. */
float4 _HyperRTSWindGustOffset;
/** Wind quality: 0 none, 1 trunk sway, 2 adds branches, 3 adds leaf flutter. */
float _HyperRTSWindDetail;

#define HYPERRTS_MAX_GUSTS 8
/** Local pushes from rotor downwash and blasts: xy centre, z radius (m), w push at the centre. */
float4 _HyperRTSGusts[HYPERRTS_MAX_GUSTS];
float _HyperRTSGustCount;

/** Scrolling noise whose red channel is the passing gust, 0 in a lull and 1 at its peak. */
TEXTURE2D(_HyperRTSWindGustMap);
SAMPLER(sampler_HyperRTSWindGustMap);

#endif
