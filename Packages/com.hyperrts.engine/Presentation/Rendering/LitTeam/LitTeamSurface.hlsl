// Surface setup: URP Lit's InitializeStandardLitSurfaceData without detail maps or specular workflow, plus the team
// tint. Included by LitTeamInput.hlsl.
#ifndef HYPERRTS_LIT_TEAM_SURFACE_INCLUDED
#define HYPERRTS_LIT_TEAM_SURFACE_INCLUDED

inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    half4 albedoAlpha = SampleBaseMap(uv);
    outSurfaceData = (SurfaceData)0;
    outSurfaceData.alpha = AlphaDiscard(albedoAlpha.a * GetBaseColor().a, GetCutoff());
    outSurfaceData.albedo = albedoAlpha.rgb * GetBaseColor().rgb;

    half4 specGloss = SampleMetallicSpecGloss(uv, albedoAlpha.a);
    outSurfaceData.metallic = specGloss.r;
    outSurfaceData.smoothness = specGloss.a;
    outSurfaceData.normalTS = SampleNormal(uv);
    outSurfaceData.occlusion = SampleOcclusion(uv);
#if !defined(_INTERIOR)
    outSurfaceData.emission = SampleEmission(uv) * _LightLevel;
#endif
}

#define TEAM_STRIP_SOFTNESS 0.025

// x: where team colour goes, the mask's R inside the band of object-space heights _TeamStrip.x..y.
// y: where fabric is, the mask's G, which takes the figure's tint.
half2 TeamMasks(float2 uv0, float objectY)
{
    half2 painted = SAMPLE_TEXTURE2D(_TeamMask, sampler_TeamMask, uv0).rg;
    half aboveBottom = smoothstep(_TeamStrip.x - TEAM_STRIP_SOFTNESS, _TeamStrip.x + TEAM_STRIP_SOFTNESS, objectY);
    half belowTop = 1.0 - smoothstep(_TeamStrip.y - TEAM_STRIP_SOFTNESS, _TeamStrip.y + TEAM_STRIP_SOFTNESS, objectY);
    return half2(painted.r * aboveBottom * belowTop, painted.g);
}

// Moves the fabric's value and turns its hue about the grey axis by _FabricTint, so no two soldiers of a squad wear
// quite the same shade. Untinted renderers skip it.
half3 ApplyFabricTint(half3 albedo, half fabric)
{
    float2 tint = _FabricTint;
    if (fabric <= 0.0 || !any(tint))
    {
        return albedo;
    }

    float angle = tint.y * TWO_PI;
    float turnCos = cos(angle);
    float3 grey = float3(0.57735, 0.57735, 0.57735);
    float3 turned = albedo * turnCos + cross(grey, albedo) * sin(angle) + grey * dot(grey, albedo) * (1.0 - turnCos);
    return lerp(albedo, half3(saturate(turned * (1.0 + tint.x))), fabric);
}

// Paint reads as a worn coat, not a flat fill: a little duller and darker than the pure colour, with some of the
// surface under it showing through.
#define TEAM_PAINT_CHROMA 0.92
#define TEAM_PAINT_VALUE 0.9
#define TEAM_PAINT_COVER 0.9

// Repaints albedo under teamMask in the team colour, keeping its shading; _TeamColor.a 0 (neutral) leaves it untouched.
half3 ApplyTeamColor(half3 albedo, half teamMask)
{
    half amount = teamMask * half(_TeamColor.a);
    half3 team = half3(_TeamColor.rgb);
    half3 coat = lerp(Luminance(team).xxx, team, half(TEAM_PAINT_CHROMA)) * half(TEAM_PAINT_VALUE);
    half3 painted = coat * saturate(Luminance(albedo) * half(2.2));
    return lerp(albedo, painted, amount * half(TEAM_PAINT_COVER));
}

#endif
