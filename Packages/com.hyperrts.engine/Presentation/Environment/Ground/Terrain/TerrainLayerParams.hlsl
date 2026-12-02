// HyperRTS/Terrain per-layer parameters (one _LayerParams column per layer, one row per group of fields below) and the
// triplanar sides for the slope layer: extra world x and z projections on steep ground, so ravine walls keep their
// texel size instead of stretching downhill. Normals use Golus's whiteout blend with flipped sides.
#ifndef HYPERRTS_TERRAIN_LAYER_PARAMS_INCLUDED
#define HYPERRTS_TERRAIN_LAYER_PARAMS_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainInput.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/RotateUV.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/HexGrid.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundSurface.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Triplanar.hlsl"

struct TerrainLayerParams
{
    float2 rotation;   // row 0: (cos, sin) of the clockwise UV rotation
    float2 tiling;     // row 0: 1 / tile size (m) along u and v
    half3 tint;        // row 1: RGB
    half tintStrength; // row 1
    half4 mask;        // row 2: smoothness scale, offset; occlusion scale, offset
    half heightWeight; // row 3: height-blend weight
    half normalStrength; // row 3
    half grass;        // row 4: grass cover 0..1, which sheds rain
    half triplanar;    // row 4: 1 for the slope layer, projected sideways (triplanar) on steep ground
    float4 hex;        // xy row 3: hex rotation (fraction of a turn), 0 for row layers else 1;
                       // zw: row line direction in UV, set below
};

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

float2 RotateAndTile(float2 xz, TerrainLayerParams params)
{
    return RotateUV(xz, params.rotation) * params.tiling;
}

struct TerrainSides
{
    float2 uv[2];      // x projection on (z, y), z projection on (x, y)
    float2 dx[2];
    float2 dy[2];
    half2 weights;     // each projection's share of the layer
    half3 axisSign;
    float slice;
};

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

// The sides' weighted sum.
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

// The sides' weighted normals in terrain tangent space.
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

// The top projection's sample with the sides mixed in by their share.
half4 WithSides(half4 top, TEXTURE2D_ARRAY_PARAM(layers, samplerLayers), TerrainSides sides)
{
    half share = sides.weights.x + sides.weights.y;
    [branch] if (share > 0.0)
    {
        top = top * (1.0 - share) + SampleSides(TEXTURE2D_ARRAY_ARGS(layers, samplerLayers), sides);
    }

    return top;
}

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
