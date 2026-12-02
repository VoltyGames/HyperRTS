/**
 * Near-camera detail. Micro: the soil grain, sampled twice at turned scales so its tile never lines up; rough ground
 * takes it fully, and the layers' low texels take its grit shadow most. Parallax: bumps shift with the view angle,
 * marched on the dominant layer's heaviest hex cell; one xz offset then shifts every layer, so the height blend and hex
 * cells stay consistent.
 */
#ifndef HYPERRTS_TERRAIN_MICRO_INCLUDED
#define HYPERRTS_TERRAIN_MICRO_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainInput.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/RotateUV.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/HexGrid.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundSurface.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainHexTiling.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainLayerParams.hlsl"

/** (cos, sin) of one radian: the second sample's turn. */
#define MICRO_TURN float2(0.54030231, 0.84147098)
/** The golden ratio: the second sample's scale. */
#define MICRO_SECOND_SCALE 1.618034

/** Adds the soil grain's normal, cavity occlusion and albedo variation, fading out with distance. */
void ApplyMicro(inout GroundSurface surface, GroundPixel pixel)
{
    half fade = saturate((_MicroEnd - pixel.distance) / (_MicroEnd - _MicroStart));
    float2 st = pixel.xz / _MicroTiling;
    float2 dx = pixel.dPdx.xz / _MicroTiling;
    float2 dy = pixel.dPdy.xz / _MicroTiling;
    [branch] if (fade > 0.0)
    {
        half4 first = SAMPLE_TEXTURE2D_GRAD(_MicroMap, sampler_LinearRepeat, st, dx, dy);
        half4 second = SAMPLE_TEXTURE2D_GRAD(_MicroMap, sampler_LinearRepeat,
            RotateUV(st, MICRO_TURN) / MICRO_SECOND_SCALE, RotateUV(dx, MICRO_TURN) / MICRO_SECOND_SCALE,
            RotateUV(dy, MICRO_TURN) / MICRO_SECOND_SCALE);
        half2 slope = first.rg * 2.0 - 1.0 + RotateUV(second.rg * 2.0 - 1.0, MICRO_TURN * float2(1.0, -1.0));
        // Soil crumbs: grass covers them.
        half grain = fade * (1.0 - surface.smoothness) * (1.0 - surface.grass);
        surface.normalTS = normalize(half3(surface.normalTS.xy + slope * 0.5 * _MicroNormal * grain,
            surface.normalTS.z));
        half cavity = (first.b + second.b) * 0.5;
        surface.occlusion *= lerp(1.0, cavity, saturate(_MicroOcclusion * grain * (1.5 - surface.height)));
        surface.albedo *= 1.0 + (first.a + second.a - 1.0) * _MicroAlbedo * grain;
    }
}

/** Height samples along the view ray. */
#define PARALLAX_STEPS 8
/** Metres over which parallax fades out before _ParallaxEnd. */
#define PARALLAX_FADE 10.0
/** Smallest view cosine used, which caps the offset at grazing views to about 2.7 times the depth. */
#define PARALLAX_MIN_COSINE 0.35

/** The hex cell with the most weight. */
TerrainHexCell HeaviestCell(TerrainHex hex)
{
    float3 w = hex.weights;
    if (w.x >= w.y && w.x >= w.z)
    {
        return hex.cells[0];
    }

    if (w.y >= w.z)
    {
        return hex.cells[1];
    }

    return hex.cells[2];
}

/** The layer's height texel in a cell's gradients at uv. */
half ParallaxHeight(TerrainHexCell cell, float slice, float2 uv)
{
    return SAMPLE_TEXTURE2D_ARRAY_GRAD(_AlbedoArray, sampler_AlbedoArray, uv, slice, cell.dx, cell.dy).a;
}

/** Where the view ray first meets the layer's height, as a fraction of the way down, refined between the last steps. */
float ParallaxHit(TerrainHexCell cell, float slice, float2 reach)
{
    float t = 0.0;
    float gap = 1.0 - ParallaxHeight(cell, slice, cell.uv);
    float previousT = 0.0;
    float previousGap = gap;
    [loop] for (uint i = 0; i < PARALLAX_STEPS && gap > 0.0; i++)
    {
        previousT = t;
        previousGap = gap;
        t += 1.0 / PARALLAX_STEPS;
        gap = 1.0 - ParallaxHeight(cell, slice, cell.uv + reach * t) - t;
    }

    return lerp(previousT, t, saturate(previousGap / max(previousGap - gap, 1e-5)));
}

/**
 * The xz shift in metres of what this pixel shows, centred on mid height so the ground doesn't swim against roads and
 * units.
 */
float2 ParallaxOffset(GroundPixel pixel, uint layer)
{
    half fade = saturate((_ParallaxEnd - pixel.distance) / PARALLAX_FADE);
    float2 offset = 0.0;
    [branch] if (fade > 0.0)
    {
        TerrainLayerParams params = LoadLayerParams(layer, pixel.rowTurn);
        float2 st = RotateAndTile(pixel.xz, params);
        TerrainHex hex = GetHex(st, RotateAndTile(pixel.dPdx.xz, params), RotateAndTile(pixel.dPdy.xz, params), layer,
            params.hex);
        TerrainHexCell cell = HeaviestCell(hex);
        float3 view = mul(pixel.frame, normalize(GetCameraPositionWS() - pixel.positionWS));
        float2 reach = -view.xy / max(view.z, PARALLAX_MIN_COSINE) * _ParallaxDepth * fade;
        float2 reachXZ = (pixel.frame[0] * reach.x + pixel.frame[1] * reach.y).xz;
        float2 reachCell = RotateUV(RotateAndTile(reachXZ, params), float2(cell.rotation.x, -cell.rotation.y));
        offset = (ParallaxHit(cell, layer, reachCell) - 0.5) * reachXZ;
    }

    return offset;
}

#endif
