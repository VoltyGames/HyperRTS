/** Screen-space anchoring for overlays of a fixed pixel size. Include after URP's Core.hlsl. */
#ifndef HYPERRTS_SCREEN_ANCHOR_INCLUDED
#define HYPERRTS_SCREEN_ANCHOR_INCLUDED

/** The clip position of a world point pushed by a pixel offset on screen. */
float4 AnchorOffsetPixels(float3 world, float2 pixels)
{
    float4 anchor = TransformWorldToHClip(world);
    anchor.xy += pixels * 2.0 / _ScreenParams.xy * anchor.w * float2(1.0, _ProjectionParams.x);
    return anchor;
}

#endif
