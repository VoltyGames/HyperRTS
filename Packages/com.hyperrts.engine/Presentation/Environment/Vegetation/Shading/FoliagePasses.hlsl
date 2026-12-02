/** HyperRTS/Foliage vertex passes, all placing vertices through FoliageInput so every pass sees the same plant. */
#ifndef HYPERRTS_FOLIAGE_PASSES_INCLUDED
#define HYPERRTS_FOLIAGE_PASSES_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/FoliageInput.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/PlantShading.hlsl"

/** Tint of leaves in fully burnt ground: green scorches to dark brown as the ash share rises. */
#define SCORCH_TINT half3(1.3, 0.45, 0.4)

/** Per-cluster tint of a tree's leaves, a little lighter or darker and a few drier, so a crown reads as many clumps. */
half3 ClusterTint(Attributes input)
{
#if defined(_TREE_WIND)
    float3 cardPivot = float3(input.uv3.y, input.uv4.xy);
    half value = Random(cardPivot) * 2.0 - 1.0;
    half dry = saturate(Random(cardPivot + 17.0) * 2.0 - 1.4);
    half3 straw = lerp(half3(1.0, 1.0, 1.0), half3(1.1, 1.03, 0.75), dry);
    return straw * (1.0 + value * _ClusterVariation);
#else
    return half3(1.0, 1.0, 1.0);
#endif
}

/**
 * Tint in rgb and occlusion in a: straw-dry patches and per-plant shade, and for scattered grass its own tints and the
 * ground's.
 */
half4 FoliageTint(Attributes input, float3 origin)
{
#if defined(_GRASS_INSTANCES)
    GrassInstance grass = GrassAt(input);
    half random = grass.shade;
#else
    half random = Random(float3(origin.x, 0.0, origin.z));
#endif
    half dry = saturate(DryPatch(origin.xz) * 0.65 + random * 0.35);
    half3 tint = PlantTint(dry, random) * ClusterTint(input);
#if !defined(_GRASS_INSTANCES)
    tint *= lerp(half3(1.0, 1.0, 1.0), SCORCH_TINT, BurntShare(origin.xz));
#endif
    half occlusion = lerp(1.0, input.color.r, _VertexOcclusion);
#if defined(_GRASS_INSTANCES)
    tint *= lerp(_GrassHealthy.rgb, _GrassDry.rgb, dry) * grass.ground;
    // UV v runs up the plant: bases sit in the sward's shade, and some plants' tips have dried to straw.
    occlusion *= lerp(1.0 - _BaseOcclusion, 1.0, smoothstep(0.0, 0.4, input.uv.y));
    half tips = smoothstep(0.55, 1.0, input.uv.y) * _TipDry * Random(grass.position + 5.0);
    tint *= lerp(half3(1.0, 1.0, 1.0), half3(1.18, 1.05, 0.7), tips);
#endif
    return half4(tint, occlusion);
}

/** Vertex stage of the forward pass. */
ForwardVaryings ForwardVert(Attributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    float3 origin;
    float3 world = FoliagePosition(input, WindThisFrame(), UNITY_MATRIX_M, origin);
    ForwardVaryings output = PlantForwardVaryings(world, origin, input.uv, input.uv.y, FoliageNormal(input),
        FoliageTint(input, origin));
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    return output;
}

/** Hook DisplacedPasses.hlsl calls to place a vertex at the given frame's wind pose. */
void Displace(Attributes input, WindFrame frame, float4x4 objectToWorld, out float3 positionWS, out half3 normalWS,
    out float2 uv)
{
    float3 origin;
    positionWS = FoliagePosition(input, frame, objectToWorld, origin);
    normalWS = FoliageNormal(input);
    uv = TRANSFORM_TEX(input.uv, _BaseMap);
}

/** Leaf cards are two-sided: SSAO and reflections need the side facing the camera. */
#define DISPLACED_FACING_NORMALS
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/DisplacedPasses.hlsl"

#endif
