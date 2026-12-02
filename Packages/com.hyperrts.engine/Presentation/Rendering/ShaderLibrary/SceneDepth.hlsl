/** Eye depth for perspective and orthographic cameras. Include after URP's Core.hlsl and DeclareDepthTexture.hlsl. */
#ifndef HYPERRTS_SCENE_DEPTH_INCLUDED
#define HYPERRTS_SCENE_DEPTH_INCLUDED

/** Eye depth in metres from a raw depth buffer value. */
float EyeDepth(float rawDepth)
{
    return unity_OrthoParams.w == 0 ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
}

/** 0 where a surface at eyeDepth meets the scene behind it, rising to 1 over distance metres in front of it. */
float DepthFade(float2 screenUV, float eyeDepth, float distance)
{
    return saturate((EyeDepth(SampleSceneDepth(screenUV)) - eyeDepth) / max(distance, 0.001));
}

#endif
