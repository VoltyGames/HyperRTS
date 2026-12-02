/** Surface setup: URP Lit's InitializeStandardLitSurfaceData without detail maps or specular, plus team paint. */
#ifndef HYPERRTS_LIT_TEAM_SURFACE_INCLUDED
#define HYPERRTS_LIT_TEAM_SURFACE_INCLUDED

/** Reads the base, mask, normal and emission maps into URP's SurfaceData. */
inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    half4 albedoAlpha = SampleBaseMap(uv);
    outSurfaceData = (SurfaceData)0;
    outSurfaceData.alpha = AlphaDiscard(albedoAlpha.a * GetBaseColor().a, GetCutoff());
    outSurfaceData.albedo = albedoAlpha.rgb * GetBaseColor().rgb;

#if defined(_METALLICSPECGLOSSMAP)
    half4 mask = SampleMetallicGlossMap(uv);
    outSurfaceData.metallic = mask.r;
    outSurfaceData.smoothness = mask.a * GetSmoothness();
    outSurfaceData.occlusion = LerpWhiteTo(mask.g, GetOcclusionStrength());
#else
    outSurfaceData.metallic = GetMetallic();
    outSurfaceData.smoothness = GetSmoothness();
    outSurfaceData.occlusion = 1.0;
#endif
    outSurfaceData.normalTS = SampleNormal(uv);
#if !defined(_INTERIOR)
    outSurfaceData.emission = SampleEmission(uv) * _LightLevel;
#endif
}

/** Metres over which the team strip's edges fade. */
#define TEAM_STRIP_SOFTNESS 0.025

/**
 * x: where team colour goes, the mask's R inside the band of object-space heights from _TeamStrip.x to _TeamStrip.y.
 * y: where fabric is, the mask's G, which takes the figure's tint.
 */
half2 TeamMasks(float2 uv0, float objectY)
{
    half2 painted = SAMPLE_TEXTURE2D(_TeamMask, sampler_TeamMask, uv0).rg;
    half aboveBottom = smoothstep(_TeamStrip.x - TEAM_STRIP_SOFTNESS, _TeamStrip.x + TEAM_STRIP_SOFTNESS, objectY);
    half belowTop = 1.0 - smoothstep(_TeamStrip.y - TEAM_STRIP_SOFTNESS, _TeamStrip.y + TEAM_STRIP_SOFTNESS, objectY);
    return half2(painted.r * aboveBottom * belowTop, painted.g);
}

/**
 * Moves the fabric's value and turns its hue about the grey axis by _FabricTint, so no two soldiers of a squad wear
 * quite the same shade.
 */
half3 ApplyFabricTint(half3 albedo, half fabric)
{
    float4 tint = _FabricTint;
    if (fabric <= 0.0 || !any(tint))
    {
        return albedo;
    }

    float3 grey = float3(0.57735, 0.57735, 0.57735);
    float3 turned = albedo * (1.0 - tint.z) + cross(grey, albedo) * tint.y + grey * dot(grey, albedo) * tint.z;
    return lerp(albedo, half3(saturate(turned * (1.0 + tint.x))), fabric);
}

/**
 * Team paint reads as a worn coat, not a flat fill: a little duller and darker than the pure colour, with some of the
 * surface showing through.
 */
#define TEAM_PAINT_CHROMA 0.92
#define TEAM_PAINT_VALUE 0.9
#define TEAM_PAINT_COVER 0.9

/** Repaints albedo under teamMask in the team colour, keeping its shading; a neutral _TeamColor.a of 0 leaves it. */
half3 ApplyTeamColor(half3 albedo, half teamMask)
{
    half amount = teamMask * half(_TeamColor.a);
    half3 team = half3(_TeamColor.rgb);
    half3 coat = lerp(Luminance(team).xxx, team, half(TEAM_PAINT_CHROMA)) * half(TEAM_PAINT_VALUE);
    half3 painted = coat * saturate(Luminance(albedo) * half(2.2));
    return lerp(albedo, painted, amount * half(TEAM_PAINT_COVER));
}

/**
 * Drops a growing share of pixels in a 4 by 4 ordered pattern as _Reveal falls, so a unit fading into the fog thins
 * out instead of popping. 1 keeps every pixel.
 */
void ClipReveal(float4 positionCS)
{
    static const float pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    uint2 pixel = uint2(positionCS.xy) & 3;
    clip(_Reveal - (pattern[pixel.y * 4 + pixel.x] + 0.5) / 16.0);
}

#endif
