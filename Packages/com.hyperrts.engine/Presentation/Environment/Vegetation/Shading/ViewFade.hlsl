/**
 * Dithers away tree pixels near the match camera and on the line from it to its focus, so units behind trees show.
 * Include after URP's Core.hlsl. Call TreeViewFade from a colour or depth fragment, never the shadow caster.
 */
#ifndef HYPERRTS_VIEW_FADE_INCLUDED
#define HYPERRTS_VIEW_FADE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Dither.hlsl"

/** Match camera: xyz position, w radius (m) of the faded ball around it. */
float4 _HyperRTSFadeCamera;
/** Camera focus: xyz point, w radius (m) of the faded line to it. */
float4 _HyperRTSFadeFocus;
/** Metres the line runs on past the focus, so trees over the ground in view fade too. */
float _HyperRTSFadeReach;
/** Overall fade strength, 0 for no fade. */
float _HyperRTSFadeAmount;

/** Fade for a world point, 0 solid to 1 gone: full inside half the radius, eased out to the radius. */
half ViewFadeAt(float3 positionWS)
{
    float3 camera = _HyperRTSFadeCamera.xyz;
    float3 toFocus = _HyperRTSFadeFocus.xyz - camera;
    float span = max(length(toFocus), 1e-2);
    float along = clamp(dot(positionWS - camera, toFocus) / (span * span), 0.0, 1.0 + _HyperRTSFadeReach / span);
    float lineDistance = distance(positionWS, camera + toFocus * along);
    half aroundCamera = 1.0 - smoothstep(_HyperRTSFadeCamera.w * 0.5, _HyperRTSFadeCamera.w, distance(positionWS, camera));
    half between = 1.0 - smoothstep(_HyperRTSFadeFocus.w * 0.5, _HyperRTSFadeFocus.w, lineDistance);
    return max(aroundCamera, between) * _HyperRTSFadeAmount;
}

/**
 * Clips a fragment by its view fade, given its SV_POSITION. Scene views and capture cameras sit elsewhere and don't
 * fade.
 */
void TreeViewFade(float4 positionCS)
{
    if (_HyperRTSFadeAmount <= 0.0 || distance(_WorldSpaceCameraPos, _HyperRTSFadeCamera.xyz) > 0.05)
    {
        return;
    }

    float2 uv = positionCS.xy / _ScaledScreenParams.xy;
    float3 positionWS = ComputeWorldSpacePosition(uv, positionCS.z, UNITY_MATRIX_I_VP);
    clip(1.0 - ViewFadeAt(positionWS) - (TemporalDither(positionCS.xy) * 0.98 + 0.01));
}

#endif
