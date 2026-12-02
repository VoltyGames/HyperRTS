/** The screen-space dither every engine fade and stochastic trace clips against. Include after URP's Core.hlsl. */
#ifndef HYPERRTS_DITHER_INCLUDED
#define HYPERRTS_DITHER_INCLUDED

/** Frame counter that moves the dither pattern, stepped once per rendered frame. */
float _HyperRTSDitherSeed;

/**
 * A [0, 1) threshold per pixel that moves every frame, so the temporal upscaler averages a dithered fade into a smooth
 * one. Shadow casters shouldn't use it: a moving pattern shimmers in shadows.
 */
float TemporalDither(float2 pixel)
{
    return InterleavedGradientNoise(pixel, (int)_HyperRTSDitherSeed);
}

#endif
