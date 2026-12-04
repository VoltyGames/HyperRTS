/**
 * URP's fog then the fog of war, the order the full-screen passes lay them on the opaques. Needs URP Core.hlsl and
 * "#pragma multi_compile_fragment _ _FOG_VOLUMETRIC" first.
 */
#ifndef HYPERRTS_SCENE_FOG_INCLUDED
#define HYPERRTS_SCENE_FOG_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/VolumetricFog.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Fog/FogOfWar.hlsl"

/** Both fogs over one world point. */
struct SceneFog
{
    /** URP's fog as exposed in-scattered light (rgb) and opacity (a). */
    half4 atmosphere;
    /** The fog of war as colour (rgb) and amount (a). */
    half4 war;
};

/**
 * URP's fog between the camera and a point seen at uv and eye depth in metres, read from its fog columns as its apply
 * pass reads them. Clear where URP's fog feature didn't run this camera.
 */
half4 AtmosphereFogAt(float2 uv, float eyeDepth)
{
#if defined(_FOG_VOLUMETRIC)
    float4 fog = SampleFogColumns(uv, eyeDepth, false);
    return half4(fog.rgb * GetPreExposureMultiplier(), fog.a);
#else
    return 0.0;
#endif
}

/** Both fogs at a fragment. positionCS is its SV_Position, whose w is its eye depth in perspective. */
SceneFog SceneFogAt(float3 positionWS, float4 positionCS)
{
    SceneFog fog;
    fog.atmosphere = AtmosphereFogAt(GetNormalizedScreenSpaceUV(positionCS), positionCS.w);
    fog.war = FogOfWarAt(positionWS);
    return fog;
}

/** Lays URP's fog over a colour. */
half3 ApplyAtmosphereFog(half3 color, half4 fog)
{
    return color * (1.0 - fog.a) + fog.rgb;
}

/**
 * Undoes URP's fog already in a colour, for transparents that sample the fogged opaque texture and fog again. The gain
 * stops at 4, so a point deep in fog isn't brightened past what its fog let through.
 */
half3 RemoveAtmosphereFog(half3 color, half4 fog)
{
    return max(color - fog.rgb, 0.0) / max(1.0 - fog.a, 0.25);
}

/** Lays URP's fog and then the fog of war over a colour. */
half3 ApplySceneFog(half3 color, SceneFog fog)
{
    return ApplyFogOfWar(ApplyAtmosphereFog(color, fog.atmosphere), fog.war);
}

#endif
