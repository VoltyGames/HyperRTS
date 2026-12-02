// HyperRTS ground stains: the rubble, ash, fuel and wet mud a match leaves (_HyperRTSStains), over the layered
// ground or a road. Rubble, ash and mud are tiled textures (albedo, normal, mask with G occlusion, A smoothness).
// The includer declares _NoiseMap and the _Stain* tiles, smoothnesses and _StainCharColor.
#ifndef HYPERRTS_GROUND_STAINS_INCLUDED
#define HYPERRTS_GROUND_STAINS_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/HexGrid.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/RotateUV.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundSurface.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/Trample.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wetness.hlsl"

#define STAIN_NOISE_SIZE 3.0 // metres
#define STAIN_EDGE 0.45      // how far the noise eats into thin cover
#define STAIN_FRINGE 0.3
#define FUEL_ALBEDO half3(0.018, 0.016, 0.014)
#define FUEL_SMOOTHNESS 0.88
#define FUEL_SHEEN 0.08
#define MUD_DARKENING 0.35
#define MUD_GLOSS 0.35
#define CHAR_START 0.6       // ash from which the ground turns to char: field fires, not craters
#define CHAR_PATCH_SIZE 11.0 // metres over which the char shades lighter or darker
#define CHAR_DARKENING 0.6   // share of the ash stain's brightness char keeps
#define CHAR_SMOOTHNESS 0.08
#define SCORCH_CHAR 0.9     // share of the char colour full scorch burns in
#define ASH_DRIFT_SIZE 19.0  // metres across the drifts ash lies in
#define ASH_DRIFT_DETAIL 4.3 // metres across the smaller breaks in a drift
#define ASH_BARE 0.38        // drift noise below which the ash lies thin
#define ASH_THIN 0.2         // share of its cover thin ash keeps, so the burnt ground under it shows
#define SLIDE_START 0.85     // normal y below which ash and rubble start to slide off a slope, about 32 degrees
#define SLIDE_FULL 0.6       // and from which none stays, about 53 degrees

TEXTURE2D(_StainRubbleAlbedo);
TEXTURE2D(_StainRubbleNormal);
TEXTURE2D(_StainRubbleMask);
TEXTURE2D(_StainAshAlbedo);
TEXTURE2D(_StainAshNormal);
TEXTURE2D(_StainAshMask);
TEXTURE2D(_StainMudAlbedo);
TEXTURE2D(_StainMudNormal);
TEXTURE2D(_StainMudMask);

// Any turn and any slide per hex cell, so a burnt field's ash never shows its tile. Mud and rubble stay in small
// patches.
#define STAIN_HEX float4(1.0, 1.0, 0.0, 0.0)

void MixStain(inout GroundSurface surface, half cover, half smoothness, half3 albedo, half3 normal, half4 mask)
{
    surface.albedo = lerp(surface.albedo, albedo, cover);
    surface.normalTS = normalize(lerp(surface.normalTS, normalize(normal), cover));
    surface.smoothness = lerp(surface.smoothness, mask.a * smoothness, cover);
    surface.occlusion *= lerp(1.0, mask.g, cover);
}

// Explicit gradients (texture detail level), as it runs inside a branch. One plain sample per texture.
void BlendStain(inout GroundSurface surface, GroundPixel pixel, half cover, float tile, half smoothness,
    TEXTURE2D_PARAM(albedoMap, albedoSampler), TEXTURE2D_PARAM(normalMap, normalSampler),
    TEXTURE2D_PARAM(maskMap, maskSampler))
{
    float2 st = pixel.xz / tile;
    float2 dx = pixel.dPdx.xz / tile;
    float2 dy = pixel.dPdy.xz / tile;
    half3 albedo = SAMPLE_TEXTURE2D_GRAD(albedoMap, albedoSampler, st, dx, dy).rgb;
    half3 normal = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(normalMap, normalSampler, st, dx, dy));
    half4 mask = SAMPLE_TEXTURE2D_GRAD(maskMap, maskSampler, st, dx, dy);
    MixStain(surface, cover, smoothness, albedo, normal, mask);
}

struct StainSample
{
    half3 albedo;
    half3 normal;
    half4 mask;
};

// Hex tiled like the layers from above, for a stain that spreads over fields.
StainSample SampleHexStain(GroundPixel pixel, float tile, TEXTURE2D_PARAM(albedoMap, albedoSampler),
    TEXTURE2D_PARAM(normalMap, normalSampler), TEXTURE2D_PARAM(maskMap, maskSampler))
{
    float2 st = pixel.xz / tile;
    float2 dx = pixel.dPdx.xz / tile;
    float2 dy = pixel.dPdy.xz / tile;
    TerrainHex hex = GetHex(st, dx, dy, 0.0, STAIN_HEX);
    half3 albedo = 0.0;
    half3 normal = 0.0;
    half4 mask = 0.0;
    [unroll] for (uint i = 0; i < 3; i++)
    {
        TerrainHexCell cell = hex.cells[i];
        [branch] if (hex.weights[i] > HEX_MIN_WEIGHT)
        {
            albedo += hex.weights[i] * SAMPLE_TEXTURE2D_GRAD(albedoMap, albedoSampler, cell.uv, cell.dx, cell.dy).rgb;
            half3 cellNormal = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(normalMap, normalSampler, cell.uv, cell.dx, cell.dy));
            cellNormal.xy = RotateUV(cellNormal.xy, cell.rotation);
            normal += hex.weights[i] * cellNormal;
            mask += hex.weights[i] * SAMPLE_TEXTURE2D_GRAD(maskMap, maskSampler, cell.uv, cell.dx, cell.dy);
        }
    }

    // Skipped cells leave the weights short of one.
    half total = max(dot(half3(hex.weights), half3(hex.weights > HEX_MIN_WEIGHT)), 1e-3h);
    StainSample stain;
    stain.albedo = albedo / total;
    stain.normal = normalize(normal);
    stain.mask = mask / total;
    return stain;
}

void BlendHexStain(inout GroundSurface surface, GroundPixel pixel, half cover, float tile, half smoothness,
    TEXTURE2D_PARAM(albedoMap, albedoSampler), TEXTURE2D_PARAM(normalMap, normalSampler),
    TEXTURE2D_PARAM(maskMap, maskSampler))
{
    StainSample stain = SampleHexStain(pixel, tile, TEXTURE2D_ARGS(albedoMap, albedoSampler),
        TEXTURE2D_ARGS(normalMap, normalSampler), TEXTURE2D_ARGS(maskMap, maskSampler));
    MixStain(surface, cover, smoothness, stain.albedo, stain.normal, stain.mask);
}

// A thin film's colours shift with the view angle and the slick's thickness, faintly and mostly at grazing angles.
void ApplyFuel(inout GroundSurface surface, GroundPixel pixel, half cover, half noise)
{
    half facing = saturate(dot(GetWorldSpaceNormalizeViewDir(pixel.positionWS), pixel.frame[2]));
    half grazing = Sq(1.0 - facing);
    half3 film = 0.5 + 0.5 * cos(TWO_PI * (facing * 2.5 + noise * 1.5 + half3(0.0, 0.33, 0.67)));
    surface.albedo = lerp(surface.albedo, FUEL_ALBEDO + film * (FUEL_SHEEN * grazing), cover);
    surface.smoothness = lerp(surface.smoothness, FUEL_SMOOTHNESS, cover);
    surface.normalTS = normalize(lerp(surface.normalTS, half3(0.0, 0.0, 1.0), cover * 0.8));
}

half CharNoise(GroundPixel pixel, float2 size)
{
    return SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_LinearRepeat, pixel.xz / size, pixel.dPdx.xz / size, pixel.dPdy.xz / size).g;
}

// Heavy ash is a burnt field: the ash stain darkened, keeping its grain and relief.
void ApplyChar(inout GroundSurface surface, GroundPixel pixel, half ash, half cover)
{
    half patch = CharNoise(pixel, CHAR_PATCH_SIZE);
    half darkening = CHAR_DARKENING * lerp(0.8h, 1.2h, patch);
    half charred = smoothstep(CHAR_START, 1.0, ash) * cover;
    surface.albedo *= lerp(1.0h, darkening, charred);
    surface.smoothness = lerp(surface.smoothness, CHAR_SMOOTHNESS, charred);
}

// Scorch is the same char a burnt field leaves.
void ApplyScorch(inout GroundSurface surface, half scorch)
{
    surface.albedo = lerp(surface.albedo, _StainCharColor.rgb, SCORCH_CHAR * scorch);
    surface.smoothness = lerp(surface.smoothness, CHAR_SMOOTHNESS, scorch);
}

// Ash lies in drifts, thick here and thin there, so a wide burn is char with grey over it and never one colour.
half AshDrift(GroundPixel pixel)
{
    half drift = lerp(CharNoise(pixel, ASH_DRIFT_SIZE), CharNoise(pixel, ASH_DRIFT_DETAIL), 0.35h);
    return lerp(ASH_THIN, 1.0h, smoothstep(ASH_BARE, ASH_BARE + 0.25h, drift));
}

// Returns the wet mud's cover, where puddles gather too. ashShare thins the ash on a surface that holds less of it.
half ApplyStains(inout GroundSurface surface, GroundPixel pixel, half ashShare)
{
    UNITY_BRANCH
    if (!HasTrampleMaps())
    {
        return 0.0;
    }

    half4 stains = SAMPLE_TEXTURE2D_LOD(_HyperRTSStains, sampler_LinearClamp, TrampleUV(pixel.xz), 0);
    UNITY_BRANCH
    if (!any(stains > 0.0))
    {
        return 0.0;
    }

    // Noise eats into thin cover, so a disc's fringe breaks up instead of reading as a circle.
    half noise = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_LinearRepeat, pixel.xz / STAIN_NOISE_SIZE,
        pixel.dPdx.xz / STAIN_NOISE_SIZE, pixel.dPdy.xz / STAIN_NOISE_SIZE).b;
    half edge = noise * STAIN_EDGE;
    half4 cover = smoothstep(edge, edge + STAIN_FRINGE, stains);
    cover.g *= ashShare;
    cover.rg *= smoothstep(SLIDE_FULL, SLIDE_START, pixel.frame[2].y);

    UNITY_BRANCH
    if (cover.a > 0.0)
    {
        BlendStain(surface, pixel, cover.a, _StainMudTile, _StainMudSmoothness,
            TEXTURE2D_ARGS(_StainMudAlbedo, sampler_LinearRepeat), TEXTURE2D_ARGS(_StainMudNormal, sampler_LinearRepeat),
            TEXTURE2D_ARGS(_StainMudMask, sampler_LinearRepeat));
        Wet(surface.albedo, surface.smoothness, surface.normalTS, cover.a, MUD_DARKENING, MUD_GLOSS);
    }

    UNITY_BRANCH
    if (cover.g > 0.0)
    {
        cover.g *= AshDrift(pixel);
        BlendHexStain(surface, pixel, cover.g, _StainAshTile, _StainAshSmoothness,
            TEXTURE2D_ARGS(_StainAshAlbedo, sampler_LinearRepeat), TEXTURE2D_ARGS(_StainAshNormal, sampler_LinearRepeat),
            TEXTURE2D_ARGS(_StainAshMask, sampler_LinearRepeat));
        ApplyChar(surface, pixel, stains.g, cover.g);
    }

    UNITY_BRANCH
    if (cover.r > 0.0)
    {
        BlendStain(surface, pixel, cover.r, _StainRubbleTile, _StainRubbleSmoothness,
            TEXTURE2D_ARGS(_StainRubbleAlbedo, sampler_LinearRepeat),
            TEXTURE2D_ARGS(_StainRubbleNormal, sampler_LinearRepeat), TEXTURE2D_ARGS(_StainRubbleMask, sampler_LinearRepeat));
    }

    UNITY_BRANCH
    if (cover.b > 0.0)
    {
        ApplyFuel(surface, pixel, cover.b, noise);
    }
    return cover.a;
}

#endif
