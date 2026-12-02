/**
 * Grime (dust, mud, wet and soot per ground vehicle, and a squad figure's dust) and rain wetness on every unit and
 * building.
 */
#ifndef HYPERRTS_LIT_TEAM_GRIME_INCLUDED
#define HYPERRTS_LIT_TEAM_GRIME_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Hash.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wetness.hlsl"

/** How much rain darkens paint and how glossy it makes it: less than soil, and wet metal not at all. */
#define RAIN_DARKENING 0.3
#define RAIN_GLOSS 0.7

/** Dust opacity at the foot of the model and at the top of its band, thin enough that camouflage still shows. */
#define DUST_FILM_FOOT 0.55
#define DUST_FILM_TOP 0.2

/** Colours of dust and mud. */
float4 _HyperRTSDustColor;
float4 _HyperRTSMudColor;

/**
 * Dust, thinner with height and broken up by the noise. Team paint stays clean of it, as it does of weathering, so a
 * dusty hull still shows its owner. Returns the dust, which thins the metal.
 */
half ApplyGrimeDust(float coarse, float height, float dustTop, half teamMask, inout SurfaceData surface)
{
    float dustReach = 1.0 - smoothstep(0.0, dustTop, height);
    float dustCut = 1.0 - smoothstep(dustTop * 0.8, dustTop, height);
    half dust = saturate((_Grime.x * (0.4 + dustReach * 0.9) + (coarse - 0.5) * 0.5 - 0.25) * 4.0) * dustCut;
    dust *= 1.0 - teamMask;
    surface.albedo = lerp(surface.albedo, _HyperRTSDustColor.rgb, dust * lerp(DUST_FILM_TOP, DUST_FILM_FOOT, dustReach));
    surface.smoothness = lerp(surface.smoothness, surface.smoothness * 0.35, dust);
    return dust;
}

/** Mud thick at the foot and broken up by the noise. Returns the mud, which thins the metal. */
half ApplyGrimeMud(float coarse, float fine, float height, float mudTop, inout SurfaceData surface)
{
    float mudReach = 1.0 - smoothstep(0.5 * mudTop, mudTop, height);
    float mudCut = 1.0 - smoothstep(0.75 * mudTop, mudTop, height);
    half mud = saturate((_Grime.y * (0.5 + mudReach) + (fine * 0.6 + coarse * 0.4 - 0.5) * 0.7 - 0.36) * 5.0) * mudCut;
    surface.albedo = lerp(surface.albedo, _HyperRTSMudColor.rgb, mud * 0.95);
    surface.smoothness = lerp(surface.smoothness, 0.3, mud);
    return mud;
}

/** Darkens and glosses the surface near the ground. */
void ApplyGrimeWet(float height, float mudTop, inout SurfaceData surface)
{
    half wet = _Grime.z * (1.0 - smoothstep(0.0, mudTop * 1.5, height));
    surface.albedo *= lerp(1.0, 0.6, wet);
    surface.smoothness = saturate(surface.smoothness + wet * 0.25);
}

/** Soot over the whole surface, broken up by noise. */
void ApplyGrimeSoot(float3 positionOS, inout SurfaceData surface)
{
    half soot = 0.0;
    if (_Grime.w > 0.0)
    {
        soot = saturate((_Grime.w * 1.1 + (ValueNoise(positionOS * 3.0) - 0.5) * 0.8 - 0.42) * 3.0);
    }
    surface.albedo *= lerp(1.0, 0.25, soot * 0.85);
    surface.smoothness *= lerp(1.0, 0.4, soot);
}

/** All grime. positionOS is the vertex as modelled, so the noise and band stay put on a skinned or moving surface. */
void ApplyGrime(float3 positionOS, half teamMask, inout SurfaceData surface)
{
    // Clean units skip every noise sample.
    if (!any(_Grime))
    {
        return;
    }

    float height = positionOS.y - _GrimeBand.x;
    float mudTop = _GrimeBand.y;
    float dustTop = _GrimeBand.z;
    float coarse = ValueNoise(positionOS * 7.0);
    // Without mud or soot their noise alone stays below the threshold, so it is not sampled.
    float fine = 0.0;
    if (_Grime.y > 0.0)
    {
        fine = ValueNoise(positionOS * 29.0);
    }
    half metallic = surface.metallic;

    half dust = ApplyGrimeDust(coarse, height, dustTop, teamMask, surface);
    half mud = ApplyGrimeMud(coarse, fine, height, mudTop, surface);
    ApplyGrimeWet(height, mudTop, surface);
    ApplyGrimeSoot(positionOS, surface);
    surface.metallic = metallic * (1.0 - max(dust, mud));
}

/** After rain every unit and building is wet where the sky reaches it, as the ground is: tops fully, sides half. */
void ApplyRain(half3 normalWS, inout SurfaceData surface)
{
    if (!RainWet())
    {
        return;
    }

    half wetness = _HyperRTSWetness * saturate(normalWS.y * 0.5 + 0.5);
    Wet(surface.albedo, surface.smoothness, surface.normalTS, wetness, RAIN_DARKENING * (1.0 - surface.metallic),
        RAIN_GLOSS);
}

#endif
