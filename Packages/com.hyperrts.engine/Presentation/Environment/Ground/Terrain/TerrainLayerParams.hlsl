/**
 * Per-layer parameters (one _LayerParams column per layer, one row per group of fields) and the triplanar sides for
 * the slope layer: extra world x and z projections on steep ground, so ravine walls keep their texel size instead of
 * stretching downhill. Normals use Golus's whiteout blend with flipped sides.
 */
#ifndef HYPERRTS_TERRAIN_LAYER_PARAMS_INCLUDED
#define HYPERRTS_TERRAIN_LAYER_PARAMS_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainInput.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/RotateUV.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/HexGrid.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundSurface.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Triplanar.hlsl"

/** One layer's settings from _LayerParams; the comment on each field names its row. */
struct TerrainLayerParams
{
    /** Row 0: (cos, sin) of the clockwise UV rotation. */
    float2 rotation;
    /** Row 0: 1 / tile size (m) along u and v. */
    float2 tiling;
    /** Row 1: RGB. */
    half3 tint;
    /** Row 1. */
    half tintStrength;
    /** Row 2: smoothness scale, offset; occlusion scale, offset. */
    half4 mask;
    /** Row 3: height-blend weight. */
    half heightWeight;
    /** Row 3. */
    half normalStrength;
    /** Row 4: grass cover 0..1, which sheds rain. */
    half grass;
    /** Row 4: 1 for the slope layer, projected sideways on steep ground. */
    half triplanar;
    /**
     * The hex parameters of GetHexCell: xy from row 3 (rotation as a fraction of a turn, 0 for row layers else 1), zw
     * the row line direction in UV.
     */
    float4 hex;
};

/** Reads a layer's parameters, turning row layers by the field's rowTurn. */
TerrainLayerParams LoadLayerParams(uint layer, float2 rowTurn)
{
    float4 mapping = LOAD_TEXTURE2D(_LayerParams, uint2(layer, 0));
    float4 colour = LOAD_TEXTURE2D(_LayerParams, uint2(layer, 1));
    float4 surface = LOAD_TEXTURE2D(_LayerParams, uint2(layer, 3));
    float4 cover = LOAD_TEXTURE2D(_LayerParams, uint2(layer, 4));
    TerrainLayerParams params;
    params.rotation = mapping.xy;
    params.tiling = mapping.zw;
    params.tint = colour.rgb;
    params.tintStrength = colour.a;
    params.mask = LOAD_TEXTURE2D(_LayerParams, uint2(layer, 2));
    params.heightWeight = surface.x;
    params.normalStrength = surface.y;
    params.grass = cover.x;
    params.triplanar = cover.y;
    params.hex = float4(surface.zw, 1.0, 0.0);
    // Row layers add the field's turn to their own, so their lines run along each field's rows. Their own turn
    // of u, tiled, is where the lines lie in UV, and the only way hex cells may slide.
    [flatten] if (params.hex.y == 0.0)
    {
        params.hex.zw = normalize(params.rotation * params.tiling);
        params.rotation = RotateUV(params.rotation, rowTurn);
    }

    return params;
}

/** xz in the layer's own rotated, tiled UV space. */
float2 RotateAndTile(float2 xz, TerrainLayerParams params)
{
    return RotateUV(xz, params.rotation) * params.tiling;
}

/** The two side projections of a pixel. */
struct TerrainSides
{
    /** x projection on (z, y), z projection on (x, y). */
    float2 uv[2];
    float2 dx[2];
    float2 dy[2];
    /** Each projection's share of the layer. */
    half2 weights;
    half3 axisSign;
    float slice;
};

/** The side projections' UVs and shares for a layer; zero shares below the high detail tier. */
TerrainSides GetSides(GroundPixel pixel, TerrainLayerParams params, float slice)
{
    TerrainSides sides;
    sides.axisSign = AxisSigns(pixel.frame[2]);
    [unroll] for (uint i = 0; i < 2; i++)
    {
        sides.uv[i] = SideProjection(pixel.positionWS, i, sides.axisSign) * params.tiling;
        sides.dx[i] = SideProjection(pixel.dPdx, i, sides.axisSign) * params.tiling;
        sides.dy[i] = SideProjection(pixel.dPdy, i, sides.axisSign) * params.tiling;
    }
    #ifdef TERRAIN_HIGH_DETAIL
        sides.weights = pixel.side * params.triplanar * pixel.sideWeights;
    #else
        sides.weights = 0.0;
    #endif
    sides.slice = slice;
    return sides;
}

/** The sides' weighted sum. */
half4 SampleSides(TEXTURE2D_ARRAY_PARAM(layers, samplerLayers), TerrainSides sides)
{
    half4 value = 0.0;
    [unroll] for (uint i = 0; i < 2; i++)
    {
        [branch] if (sides.weights[i] > HEX_MIN_WEIGHT)
        {
            value += sides.weights[i] * SAMPLE_TEXTURE2D_ARRAY_GRAD(layers, samplerLayers, sides.uv[i], sides.slice,
                sides.dx[i], sides.dy[i]);
        }
    }

    return value;
}

/** The sides' weighted normals in terrain tangent space. */
half3 SampleSideNormals(TerrainSides sides, GroundPixel pixel, half strength)
{
    half3 world = 0.0;
    [unroll] for (uint i = 0; i < 2; i++)
    {
        [branch] if (sides.weights[i] > HEX_MIN_WEIGHT)
        {
            half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY_GRAD(_NormalArray, sampler_AlbedoArray, sides.uv[i],
                sides.slice, sides.dx[i], sides.dy[i]), strength);
            world += sides.weights[i] * SideNormal(t, i, sides.axisSign, pixel.frame[2]);
        }
    }

    return mul(pixel.frame, world);
}

/** The top projection's sample with the sides mixed in by their share. */
half4 WithSides(half4 top, TEXTURE2D_ARRAY_PARAM(layers, samplerLayers), TerrainSides sides)
{
    half share = sides.weights.x + sides.weights.y;
    [branch] if (share > 0.0)
    {
        top = top * (1.0 - share) + SampleSides(TEXTURE2D_ARRAY_ARGS(layers, samplerLayers), sides);
    }

    return top;
}

/** The top projection's normal with the sides' normals mixed in by their share. */
half3 NormalWithSides(half3 top, TerrainSides sides, GroundPixel pixel, half strength)
{
    half share = sides.weights.x + sides.weights.y;
    [branch] if (share > 0.0)
    {
        top = normalize(top * (1.0 - share) + SampleSideNormals(sides, pixel, strength));
    }

    return top;
}

#endif
